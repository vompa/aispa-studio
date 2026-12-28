using AispaStudio.Api.Pos.Terminals;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Pos;

// ---------- Kartenzahlungen: jede Änderung unter der Sperre der Kasse, wie Kassieren und Verwerfen (T-235) ----------
internal sealed partial class PosService
{
    /// <summary>
    /// Stände einer Karte ohne Beleg, bei denen Geld liegt oder noch fließen kann: am Gerät, genehmigt oder im Storno. Sie sperren Verwerfen, eine weitere Karte und das
    /// Kassieren ohne sie und stehen an der Rechnung. Ausweg je Stand: Abbrechen, mit ihr kassieren, stornieren oder von Hand vermerken.
    /// </summary>
    internal static readonly CardPaymentStatus[] UnsettledCardStatuses =
    [
        CardPaymentStatus.Pending, CardPaymentStatus.PaymentSent, CardPaymentStatus.Approved, CardPaymentStatus.ReversalPending,
        CardPaymentStatus.ReversalSent,
    ];

    /// <summary>
    /// Kartenzahlungen der Kasse, bei denen noch etwas offen ist: ohne Beleg genehmigt, Storno unterwegs, am Gerät ohne Ergebnis oder an der Kassa
    /// abgebrochen, während das Gerät den Auftrag hatte; dazu Gutschriften, die noch nicht durch oder gescheitert sind.
    /// </summary>
    private IQueryable<CardPayment> OpenCards(Guid registerId) => db.CardPayments.AsNoTracking()
        .Where(c => (c.Status == CardPaymentStatus.RefundPending || c.Status == CardPaymentStatus.RefundSent || c.Status == CardPaymentStatus.RefundFailed
                || (c.ReceiptId == null && (c.Status == CardPaymentStatus.Approved || c.Status == CardPaymentStatus.ReversalPending
                    || c.Status == CardPaymentStatus.ReversalSent || c.Status == CardPaymentStatus.PaymentSent
                    || (c.Status == CardPaymentStatus.Cancelled && c.CompletedAt == null))))
            && db.Bills.Any(b => b.Id == c.BillId && b.RegisterId == registerId));

    public async Task<List<OpenCardPaymentDto>> OpenCardPaymentsAsync(Guid registerId, CancellationToken ct) =>
        await OpenCards(registerId)
            .Join(db.PaymentTerminals, c => c.TerminalId, t => t.Id, (c, t) => new { c, t.Name })
            .OrderBy(x => x.c.CreatedAt)
            .Select(x => new OpenCardPaymentDto(x.c.Id, x.c.Amount, x.c.Currency, x.c.CreatedAt, x.Name, x.c.Status, x.c.Message))
            .ToListAsync(ct);

    /// <summary>Legt die Zahlung unter der Sperre der Kasse an; der Auftrag an das Terminal geht in derselben Transaktion in die Queue.</summary>
    internal async Task<PosResult<CardPaymentDto>> StartCardPaymentAsync(Guid registerId, Func<Task<CardPayment>> create, CancellationToken ct)
    {
        CardPaymentDto? started = null;
        var (_, error) = await InRegisterAsync(registerId, async _ =>
        {
            var payment = await create();
            started = CardTerminalService.ToDto(payment);
            return payment.Id;
        }, ct, announce: async (queue, id) => await queue.PublishAsync(new SendToCardTerminal(id)), claimSite: false);
        return error ?? new PosResult<CardPaymentDto>(started, null);
    }

    /// <summary>
    /// Ändert eine Kartenzahlung unter der Sperre ihrer Kasse. Liefert <paramref name="change"/> <c>true</c>, geht in derselben Transaktion ein Auftrag
    /// an das Terminal in die Queue.
    /// </summary>
    internal async Task<PosResult<CardPaymentDto>> ChangeCardPaymentAsync(Guid cardPaymentId, Func<CardPayment, Task<bool>> change, CancellationToken ct)
    {
        CardPaymentDto? changed = null;
        var send = false;
        bool moved;
        PosError? error;
        do
        {
            var registerId = await db.CardPayments.Where(c => c.Id == cardPaymentId)
                .Join(db.Bills, c => c.BillId, b => b.Id, (_, b) => b.RegisterId).FirstOrDefaultAsync(ct);
            if (registerId == Guid.Empty)
            {
                return new PosError(PosErrorKind.NotFound, "cardPaymentId", "Kartenzahlung nicht gefunden.");
            }

            moved = false;
            // Ohne Standortprüfung: was das Gerät meldet, darf nie abgewiesen werden.
            (_, error) = await InRegisterAsync(registerId, async register =>
            {
                var payment = await db.CardPayments.FirstAsync(c => c.Id == cardPaymentId, ct);
                // Die Rechnung ist vor der Sperre an eine andere Kassa umgezogen: dort neu ansetzen.
                moved = await RegisterOfBillAsync(payment.BillId, ct) != register.Id;
                send = !moved && await change(payment);
                changed = CardTerminalService.ToDto(payment);
                return payment.Id;
            }, ct, announce: async (queue, id) =>
            {
                if (send)
                {
                    await queue.PublishAsync(new SendToCardTerminal(id));
                }
            }, claimSite: false);
        }
        while (moved && error is null);

        return error ?? new PosResult<CardPaymentDto>(changed, null);
    }

    /// <summary>Anfang jedes Vermerks von Hand; bei Geräten ohne Übernahme zählt daran eine spätere Ablehnung.</summary>
    internal const string ManualCardNote = "Von Hand vermerkt";

    /// <summary>
    /// Der Ausweg, wenn das Terminal nicht (mehr) antwortet oder nicht stornieren kann: nach der Prüfung am Gerät mit Grund und Person vermerken.
    /// </summary>
    public async Task<PosResult<CardPaymentDto>> MarkCardReversedAsync(Guid cardPaymentId, string? reason, string? userName, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(reason)
            ? new PosError(PosErrorKind.Invalid, nameof(reason), "Für den Vermerk ist ein Grund Pflicht.")
            : await ChangeCardPaymentAsync(cardPaymentId, payment =>
            {
                var uncertain = payment.Status == CardPaymentStatus.PaymentSent
                    || (payment.Status == CardPaymentStatus.Cancelled && payment.CompletedAt is null);
                var target = payment.Status switch
                {
                    CardPaymentStatus.RefundPending or CardPaymentStatus.RefundSent or CardPaymentStatus.RefundFailed => CardPaymentStatus.Refunded,
                    // Bleibt „abgebrochen“: meldet das Gerät doch noch „genehmigt“, zählt das weiterhin.
                    _ when payment.ReceiptId is null && uncertain => CardPaymentStatus.Cancelled,
                    CardPaymentStatus.Approved or CardPaymentStatus.ReversalPending or CardPaymentStatus.ReversalSent
                        when payment.ReceiptId is null => CardPaymentStatus.Reversed,
                    _ => throw PosFailure.Conflict("Diese Zahlung ist inzwischen erledigt. Bitte neu laden."),
                };
                var note = $"{ManualCardNote} ({userName}): {reason.Trim()}";
                payment.Status = target;
                payment.Message = note.Length > 500 ? note[..500] : note;
                payment.CompletedAt = time.GetUtcNow();
                return Task.FromResult(false);
            }, ct);
}
