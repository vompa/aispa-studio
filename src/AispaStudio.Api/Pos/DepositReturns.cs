using AispaStudio.Api.Data;
using AispaStudio.Api.Online;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Pos;

/// <summary>
/// Anzahlung retournieren (ADR 0073, Nachtrag zu Ä47): das Geld geht nie an der Kassa vorbei zurück, sondern über den Storno-Beleg des Anzahlungsbelegs
/// (<see cref="PosService.VoidAsync"/>, mit Signatur und im Tagesabschluss). Der Storno-Beleg spiegelt die Zahlung der Einzahlung (Karte, Bar, Gutschein), also geht
/// das Geld auf demselben Weg zurück; eine Online-Zahlung erstattet danach der Zahlungsanbieter über das Ereignis <see cref="ReceiptVoided"/>, ein Kartenterminal der
/// Standort wie bei jedem Storno. Die Wahl „Anzahlung zurückgeben“ der Storno-Rückfrage (T-274) ist die Rückgabe von Hand, nach der Absage. Zwei Wege führen hierher: die Absage wegen einer Schließzeit retourniert automatisch, in allen anderen Fällen retourniert
/// ein Manager oder der Inhaber von Hand, mit Grund (<see cref="DepositReturnRequest"/>). „Spa sagt ab“ am einzelnen Termin (ADR 0047) geht nicht hierher:
/// eine online bezahlte Anzahlung erstattet die Queue (<see cref="RefundOnlineDepositHandler"/>), eine an der Kassa bezahlte bleibt zum Retournieren von Hand.
/// </summary>
internal sealed class DepositReturns(AispaDbContext db, PosService pos)
{
    /// <summary>Warum ein Anzahlungsbeleg mit weiteren Positionen oder Trinkgeld nicht von selbst storniert wird.</summary>
    public const string MixedReceiptMessage = "Auf dem Anzahlungsbeleg steht noch anderes. Den Beleg an der Kassa mit „Stornieren“ aufheben und den Rest neu kassieren.";

    /// <summary>Die verlangte Anzahlung ist schon zurückgegeben, z. B. von einer anderen Person.</summary>
    public static readonly PosError AlreadyReturned = new(PosErrorKind.Conflict, "appointmentId", "Diese Anzahlung ist schon zurückgegeben.");

    /// <summary>Das Ergebnis: der zurückgezahlte Betrag und der Storno-Beleg.</summary>
    public sealed record Returned(decimal Amount, ReceiptDto VoidReceipt)
    {
        /// <summary>Der Zahlungsweg der Rückzahlung, wie der der Einzahlung: „Bar“, „Karte“, „Bar + Karte“.</summary>
        public string Way => PaymentMethods.Way(VoidReceipt.Payments.Select(p => p.Method));

        /// <summary>Die Anzahlung war ganz bar bezahlt: der Gast bekommt das Geld bar zurück (Ä53).</summary>
        public bool Cash => VoidReceipt.Payments.Count > 0 && VoidReceipt.Payments.All(p => p.Method == PaymentMethod.Cash);
    }

    /// <summary>Die offenen Anzahlungen eines Termins: bezahlt, beim Beleg der Behandlung noch nicht verrechnet und der Anzahlungsbeleg nicht storniert. Höchstens eine je Termin.</summary>
    public async Task<List<AppointmentDeposit>> OpenAsync(Guid appointmentId, CancellationToken ct) =>
        await db.AppointmentDeposits.AsNoTracking()
            .Where(d => d.AppointmentId == appointmentId && d.VoidedAt == null && d.SettledOnReceiptId == null)
            .OrderBy(d => d.CreatedAt).ThenBy(d => d.Id)
            .ToListAsync(ct);

    /// <summary>
    /// Die Angaben für den Knopf „Anzahlung retournieren“ am Termin; <c>null</c>, wenn es keine offene Anzahlung gibt. <paramref name="canReturn"/> ist das Recht der angemeldeten
    /// Person (nur Inhaber und Manager).
    /// </summary>
    public async Task<DepositReturnInfo?> InfoAsync(Guid appointmentId, bool canReturn, CancellationToken ct)
    {
        if (await OpenAsync(appointmentId, ct) is not [{ } deposit, ..])
        {
            return null;
        }

        var receipt = await db.Receipts.AsNoTracking().Include(r => r.Payments).FirstAsync(r => r.Id == deposit.ReceiptId, ct);
        var register = await db.CashRegisters.AsNoTracking().Where(c => c.Id == receipt.RegisterId).Select(c => new { c.Code, c.LocationId }).FirstAsync(ct);
        var currency = await db.Locations.AsNoTracking().Where(l => l.Id == register.LocationId).Select(l => l.Currency).FirstAsync(ct);
        var way = PaymentMethods.Way(receipt.Payments.Select(p => p.Method));
        var mixed = (await AppointmentDepositQueries.MixedReceiptsAsync(db, [receipt.Id], ct)).Count > 0;
        // Ein angebundenes Terminal schreibt nach dem Storno selbst gut (CardRefundOnVoidHandler).
        var terminal = await db.CardPayments.AsNoTracking().AnyAsync(c => c.ReceiptId == receipt.Id && c.Status == CardPaymentStatus.Approved, ct);
        return new DepositReturnInfo(receipt.Id, $"{register.Code} Nr. {receipt.Number}, {receipt.IssuedAt:dd.MM.yyyy}", deposit.Amount, way, receipt.IssuedAt, canReturn, currency,
            Mixed: mixed, Terminal: terminal);
    }

    /// <summary>
    /// Retourniert die offene Anzahlung des Termins: Storno-Beleg über die Kassa (als Kassenaufsicht des Systems, der Grund steht auf dem Beleg) und das Ereignis, auf
    /// das Online-Zahlung und Kartenterminal hören. Die Anzahlung bleibt nicht als offene Position auf der Rechnung. Ohne offene Anzahlung <see cref="PosErrorKind.NotFound"/>; schlägt das Storno fehl (z. B. Kassa außer Betrieb), steht der Fehler im Ergebnis
    /// und nichts hat sich geändert. Steht auf dem Anzahlungsbeleg noch anderes (weitere Positionen oder Trinkgeld), lehnt sie mit <see cref="PosErrorKind.Conflict"/> ab:
    /// das Storno würde mehr zurückzahlen als die Anzahlung und verkaufte Ware nicht ins Lager zurückbuchen (T-295).
    /// </summary>
    public async Task<PosResult<Returned>> ReturnAsync(Guid appointmentId, string reason, string? userId, CancellationToken ct, Guid? receiptId = null)
    {
        var deposit = (await OpenAsync(appointmentId, ct)).FirstOrDefault(d => receiptId is null || d.ReceiptId == receiptId);
        if (deposit is null)
        {
            if (receiptId is { } asked && await IsReturnedAsync(appointmentId, asked, ct))
            {
                return AlreadyReturned;
            }

            return new PosError(PosErrorKind.NotFound, "appointmentId", "Für diesen Termin gibt es keine offene Anzahlung.");
        }

        if ((await AppointmentDepositQueries.MixedReceiptsAsync(db, [deposit.ReceiptId], ct)).Count > 0)
        {
            return new PosError(PosErrorKind.Conflict, "appointmentId", MixedReceiptMessage);
        }

        // Z. B. erstattet der Kundenbereich daraufhin eine Online-Zahlung (ADR 0038).
        var voided = await pos.VoidAsync(deposit.ReceiptId, reason, userId, supervisor: true, ct, removeDepositLines: true,
            announce: (queue, voidId) => queue.PublishAsync(new ReceiptVoided(deposit.ReceiptId, voidId, reason, userId)));
        if (voided.Value is not { } receipt)
        {
            // Jemand war schneller: dasselbe Ergebnis wie oben.
            return await IsReturnedAsync(appointmentId, deposit.ReceiptId, ct) ? AlreadyReturned : voided.Error!;
        }

        return new PosResult<Returned>(new Returned(deposit.Amount, receipt), null);
    }

    private Task<bool> IsReturnedAsync(Guid appointmentId, Guid receiptId, CancellationToken ct) =>
        db.AppointmentDeposits.AsNoTracking().AnyAsync(d => d.AppointmentId == appointmentId && d.ReceiptId == receiptId && d.VoidedAt != null, ct);
}
