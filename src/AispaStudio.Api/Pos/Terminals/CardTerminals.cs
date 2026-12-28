using System.Globalization;
using AispaStudio.Api.Data;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Wolverine;
using Wolverine.Attributes;

namespace AispaStudio.Api.Pos.Terminals;

/// <summary>Kartenterminal an einem Standort.</summary>
public sealed class PaymentTerminal
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid LocationId { get; init; }
    public required string Name { get; set; }
    public TerminalProvider Provider { get; init; }
    public string? Address { get; set; }

    /// <summary>Wie die Windows-App mit einem Gerät im Netz spricht.</summary>
    public TerminalProtocol Protocol { get; set; }

    public bool IsActive { get; set; } = true;
}

/// <summary>
/// Eine Zahlung am Terminal für eine offene Rechnung. Sie wird beim Kassieren genau einem Beleg zugeordnet;
/// genehmigt, aber ohne Beleg, sperrt sie den Tagesabschluss, weil Geld geflossen ist.
/// </summary>
public sealed class CardPayment
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid BillId { get; init; }
    public Guid TerminalId { get; init; }
    public decimal Amount { get; init; }
    public required string Currency { get; init; }
    public CardPaymentStatus Status { get; set; }
    public string? Message { get; set; }
    public string? CardBrand { get; set; }
    public string? MaskedPan { get; set; }
    public string? AuthorizationCode { get; set; }
    public string? Reference { get; set; }
    public Guid? ReceiptId { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? CompletedAt { get; set; }
    public string? UserId { get; init; }

    /// <summary>Kennung der Übernahme durch die Windows-App, solange ihr Ergebnis noch nicht gebucht ist.</summary>
    public Guid? ClaimId { get; set; }
}

/// <summary>
/// Anbindung an ein Terminal. Ein Ergebnis gleich beim Start (Testterminal, Cloud-Schnittstellen) oder null, wenn es später
/// gemeldet wird (Gerät im Netz am Empfang über die Windows-App). ZVT, OPI und Cloud-Anbieter kommen als weitere Umsetzungen dazu.
/// </summary>
public interface ICardTerminal
{
    TerminalProvider Provider { get; }

    Task<CardTerminalResult?> PayAsync(PaymentTerminal terminal, CardPayment payment, CancellationToken ct);

    Task<CardTerminalResult?> ReverseAsync(PaymentTerminal terminal, CardPayment payment, CancellationToken ct);

    /// <summary>Gutschrift auf die Karte, nachdem der Beleg storniert wurde (auch nach dem Kassenschnitt des Terminals möglich).</summary>
    Task<CardTerminalResult?> RefundAsync(PaymentTerminal terminal, CardPayment payment, CancellationToken ct);
}

/// <summary>Testterminal ohne Gerät. Beträge auf ,13 werden abgelehnt, damit sich auch der Fehlerfall vorführen lässt.</summary>
internal sealed class TestCardTerminal : ICardTerminal
{
    public TerminalProvider Provider => TerminalProvider.Test;

    public Task<CardTerminalResult?> PayAsync(PaymentTerminal terminal, CardPayment payment, CancellationToken ct) =>
        Task.FromResult<CardTerminalResult?>(payment.Amount * 100 % 100 == 13
            ? new(false, "Abgelehnt (Testbetrag endet auf 13 Cent).", null, null, null, null)
            : new(true, "Genehmigt (Testterminal).", "Testkarte", "**** **** **** 0000",
                $"{payment.Id.GetHashCode() & 0xFFFFF:000000}"[..6], $"TEST-{payment.Id:N}"[..17]));

    public Task<CardTerminalResult?> ReverseAsync(PaymentTerminal terminal, CardPayment payment, CancellationToken ct) =>
        Task.FromResult<CardTerminalResult?>(new(true, "Storniert (Testterminal).", null, null, null, null));

    public Task<CardTerminalResult?> RefundAsync(PaymentTerminal terminal, CardPayment payment, CancellationToken ct) =>
        Task.FromResult<CardTerminalResult?>(new(true, "Gutgeschrieben (Testterminal).", null, null, null, null));
}

/// <summary>Gerät im Netz am Empfang: die Windows-App holt offene Aufträge ab und meldet das Ergebnis.</summary>
internal sealed class LocalCardTerminal : ICardTerminal
{
    public TerminalProvider Provider => TerminalProvider.Local;

    public Task<CardTerminalResult?> PayAsync(PaymentTerminal terminal, CardPayment payment, CancellationToken ct) =>
        Task.FromResult<CardTerminalResult?>(null);

    public Task<CardTerminalResult?> ReverseAsync(PaymentTerminal terminal, CardPayment payment, CancellationToken ct) =>
        Task.FromResult<CardTerminalResult?>(null);

    public Task<CardTerminalResult?> RefundAsync(PaymentTerminal terminal, CardPayment payment, CancellationToken ct) =>
        Task.FromResult<CardTerminalResult?>(null);
}

/// <summary>Nachricht in der Queue: Zahlung oder Storno an das Terminal schicken. So wartet kein HTTP-Aufruf auf das Gerät.</summary>
public sealed record SendToCardTerminal(Guid CardPaymentId);

// Nicht wiederholen: ein zweiter Lauf nach einem Fehler beim Speichern schickt Zahlung oder Gutschrift ein zweites Mal ans Gerät, ein Terminal kennt keinen Idempotenzschlüssel.
[MoveToErrorQueueOn(typeof(Exception))]
public static class SendToCardTerminalHandler
{
    public static async Task Handle(SendToCardTerminal message, IServiceScopeFactory scopes, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<AispaDbContext>();
        if (await TenantModel.TenantOfAsync(db.CardPayments.Where(c => c.Id == message.CardPaymentId), ct) is not { } tenantId)
        {
            return;
        }

        services.GetRequiredService<TenantContext>().Use(tenantId);
        await services.GetRequiredService<CardTerminalService>().SendAsync(message.CardPaymentId, ct);
    }
}

/// <summary>
/// Nach dem Storno eines Belegs: Kartenzahlungen, die über ein angebundenes Terminal liefen, auf die Karte gutschreiben.
/// Der Stornobeleg weist die Kartenzahlung schon negativ aus; hier fließt das Geld tatsächlich zurück.
/// </summary>
public static class CardRefundOnVoidHandler
{
    public static async Task Handle(ReceiptVoided message, IServiceScopeFactory scopes, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<AispaDbContext>();
        if (await TenantModel.TenantOfAsync(db.CardPayments.Where(c => c.ReceiptId == message.ReceiptId), ct) is not { } tenantId)
        {
            return;
        }

        services.GetRequiredService<TenantContext>().Use(tenantId);
        await services.GetRequiredService<CardTerminalService>().RefundAfterVoidAsync(message.ReceiptId, ct);
    }
}

internal sealed class CardTerminalService(AispaDbContext db, IEnumerable<ICardTerminal> terminals, IMessageBus bus, TimeProvider time, PosService pos)
{
    public async Task<PosResult<CardPaymentDto>> StartAsync(Guid billId, CardPaymentRequest request, string? userId, CancellationToken ct)
    {
        var bill = await db.Bills.AsNoTracking().FirstOrDefaultAsync(b => b.Id == billId, ct);
        if (bill is null)
        {
            return new PosError(PosErrorKind.NotFound, "billId", "Rechnung nicht gefunden.");
        }

        var register = await db.CashRegisters.AsNoTracking().FirstAsync(r => r.Id == bill.RegisterId, ct);
        var terminal = await db.PaymentTerminals.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == request.TerminalId && t.LocationId == register.LocationId && t.IsActive, ct);
        if (terminal is null)
        {
            return new PosError(PosErrorKind.Invalid, nameof(request.TerminalId), "Kein aktives Terminal an diesem Standort.");
        }

        // Prüfen und Anlegen unter der Sperre der Kasse: sonst starten zwei Plätze denselben Betrag.
        return await pos.StartCardPaymentAsync(register.Id, async () =>
        {
            var current = await db.Bills.AsNoTracking().Include(b => b.Lines).FirstOrDefaultAsync(b => b.Id == billId, ct)
                ?? throw PosFailure.NotFound("Rechnung");
            if (current.Status != BillStatus.Open)
            {
                throw PosFailure.Conflict("Die Rechnung ist schon abgeschlossen.");
            }

            // Offen ist, was weder bezahlt noch durch eine Karte am Gerät, genehmigt oder im Storno gebunden ist: scheitert das Storno, liegt ihr Geld weiter da.
            var open = current.Lines.Sum(l => l.Amount - l.PaidAmount);
            var reserved = await db.CardPayments.Where(c => c.BillId == billId && c.ReceiptId == null && PosService.UnsettledCardStatuses.Contains(c.Status))
                .SumAsync(c => c.Amount, ct);
            if (request.Amount <= 0 || decimal.Round(request.Amount, 2) != request.Amount || request.Amount > open - reserved)
            {
                throw PosFailure.Invalid(nameof(request.Amount),
                    string.Create(CultureInfo.GetCultureInfo("de-AT"), $"Betrag zwischen 0,01 und {open - reserved:0.00}; mehr ist auf der Rechnung nicht offen."));
            }

            var location = await db.Locations.AsNoTracking().FirstAsync(l => l.Id == register.LocationId, ct);
            var payment = new CardPayment
            {
                BillId = billId,
                TerminalId = terminal.Id,
                Amount = request.Amount,
                Currency = location.Currency,
                Status = CardPaymentStatus.Pending,
                CreatedAt = time.GetUtcNow(),
                UserId = userId,
            };
            db.CardPayments.Add(payment);
            return payment;
        }, ct);
    }

    /// <summary>Aus der Queue: Auftrag an das Terminal; liefert es gleich ein Ergebnis, wird es gespeichert.</summary>
    public async Task SendAsync(Guid id, CancellationToken ct)
    {
        var payment = await db.CardPayments.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (payment?.Status is not (CardPaymentStatus.Pending or CardPaymentStatus.ReversalPending or CardPaymentStatus.RefundPending))
        {
            return;
        }

        var terminal = await db.PaymentTerminals.AsNoTracking().FirstAsync(t => t.Id == payment.TerminalId, ct);
        var driver = terminals.Single(t => t.Provider == terminal.Provider);
        var result = payment.Status switch
        {
            CardPaymentStatus.Pending => await driver.PayAsync(terminal, payment, ct),
            CardPaymentStatus.ReversalPending => await driver.ReverseAsync(terminal, payment, ct),
            _ => await driver.RefundAsync(terminal, payment, ct),
        };
        if (result is not null)
        {
            var job = payment.Status;
            // Das Gerät ohne Übernahme: derselbe Buchungsweg unter der Sperre.
            await pos.ChangeCardPaymentAsync(id, current =>
                StillCounts(current, job, result) ? BookAsync(current, job, result, ct) : Task.FromResult(false), ct);
        }
    }

    /// <summary>Genehmigte Kartenzahlungen eines stornierten Belegs zur Gutschrift an ihr Terminal schicken.</summary>
    public async Task RefundAfterVoidAsync(Guid receiptId, CancellationToken ct)
    {
        var payments = await db.CardPayments.Where(c => c.ReceiptId == receiptId && c.Status == CardPaymentStatus.Approved).ToListAsync(ct);
        foreach (var payment in payments)
        {
            payment.Status = CardPaymentStatus.RefundPending;
            payment.ClaimId = null;
            payment.Message = "Beleg storniert: Gutschrift am Terminal läuft.";
        }

        await db.SaveChangesAsync(ct);
        foreach (var payment in payments)
        {
            await bus.PublishAsync(new SendToCardTerminal(payment.Id));
        }
    }

    public Task<PosResult<CardPaymentDto>> CancelAsync(Guid id, CancellationToken ct) => pos.ChangeCardPaymentAsync(id, payment =>
    {
        switch (payment.Status)
        {
            case CardPaymentStatus.Pending:
                payment.Status = CardPaymentStatus.Cancelled;
                payment.Message = "An der Kassa abgebrochen.";
                payment.CompletedAt = time.GetUtcNow();
                return Task.FromResult(false);
            case CardPaymentStatus.PaymentSent:
                // Ohne Abschlusszeit: das Gerät hatte den Auftrag, der Ausgang ist ungewiss, bis es meldet.
                payment.Status = CardPaymentStatus.Cancelled;
                payment.Message = "An der Kassa abgebrochen, während die Zahlung am Gerät war.";
                payment.CompletedAt = null;
                return Task.FromResult(false);
            case CardPaymentStatus.Approved when payment.ReceiptId is null:
                // Geld ist geflossen: Storno am Terminal, nicht einfach verwerfen.
                payment.Status = CardPaymentStatus.ReversalPending;
                payment.ClaimId = null;
                return Task.FromResult(true);
            case CardPaymentStatus.Approved:
                throw PosFailure.Conflict("Die Zahlung steht schon auf einem Beleg; dafür den Beleg stornieren.");
            default:
                throw PosFailure.Conflict("Diese Zahlung ist schon abgeschlossen.");
        }
    }, ct);

    /// <summary>
    /// Vor dem Senden: merkt, dass der Auftrag am Gerät ist. Nur dann darf die Windows-App ihn schicken; nach einem Neustart steht er nicht mehr in den
    /// Aufträgen und geht nie ein zweites Mal ans Gerät.
    /// </summary>
    public Task<PosResult<CardPaymentDto>> ClaimAsync(Guid id, CardTerminalClaim claim, CancellationToken ct) => pos.ChangeCardPaymentAsync(id, async payment =>
    {
        if (claim.ClaimId == Guid.Empty || payment.Status != claim.Job || SentFor(claim.Job) is not { } sent)
        {
            throw PosFailure.Conflict("Dieser Auftrag ist nicht mehr offen.");
        }

        if (claim.Job == CardPaymentStatus.Pending && !await IsBillOpenAsync(payment, ct))
        {
            payment.Status = CardPaymentStatus.Cancelled;
            payment.Message = "Die Rechnung ist abgeschlossen: nicht an das Gerät geschickt.";
            payment.CompletedAt = time.GetUtcNow();
        }
        else
        {
            payment.Status = sent;
            payment.ClaimId = claim.ClaimId;
        }

        return false;
    }, ct);

    /// <summary>
    /// Ergebnis vom Gerät. Gebucht wird nur die Meldung mit der Kennung der laufenden Übernahme, und nur einmal: eine Wiederholung, eine fremde oder eine
    /// alte Meldung ändert nichts. Abbruch und Vermerk von Hand lassen die Kennung stehen, die späte Meldung zählt dann noch.
    /// </summary>
    public Task<PosResult<CardPaymentDto>> ReportAsync(Guid id, CardTerminalReport report, CancellationToken ct) => pos.ChangeCardPaymentAsync(id, payment =>
    {
        // Die Auftragsart muss zum Stand passen: am Gerät, Zahlung nach Abbruch oder von Hand vermerkt.
        var fits = payment.Status == SentFor(report.Job)
            || (report.Job == CardPaymentStatus.Pending && payment.Status == CardPaymentStatus.Cancelled)
            || IsMarked(payment, report.Job);
        if (payment.ClaimId != report.ClaimId || !fits)
        {
            return Task.FromResult(false);
        }

        payment.ClaimId = null;
        return BookAsync(payment, report.Job, report.Result, ct);
    }, ct);

    private static CardPaymentStatus? SentFor(CardPaymentStatus job) => job switch
    {
        CardPaymentStatus.Pending => CardPaymentStatus.PaymentSent,
        CardPaymentStatus.ReversalPending => CardPaymentStatus.ReversalSent,
        CardPaymentStatus.RefundPending => CardPaymentStatus.RefundSent,
        _ => null,
    };

    private Task<bool> IsBillOpenAsync(CardPayment payment, CancellationToken ct) =>
        db.Bills.AnyAsync(b => b.Id == payment.BillId && b.Status == BillStatus.Open, ct);

    /// <summary>Von Hand vermerkt, während der Auftrag am Gerät war.</summary>
    private static bool IsMarked(CardPayment payment, CardPaymentStatus job) =>
        (job, payment.Status) is (CardPaymentStatus.ReversalPending, CardPaymentStatus.Reversed)
            or (CardPaymentStatus.RefundPending, CardPaymentStatus.Refunded);

    /// <summary>
    /// Geräte ohne Übernahme haben keine Kennung: ihr Ergebnis zählt, solange der Auftrag offen ist, nach einem Abbruch der Zahlung und als Ablehnung
    /// nach einem Vermerk von Hand.
    /// </summary>
    private static bool StillCounts(CardPayment payment, CardPaymentStatus job, CardTerminalResult result) =>
        payment.Status == job
        || (job == CardPaymentStatus.Pending && payment.Status == CardPaymentStatus.Cancelled)
        || (!result.Approved && IsMarked(payment, job) && payment.Message?.StartsWith(PosService.ManualCardNote, StringComparison.Ordinal) == true);

    /// <returns><c>true</c>, wenn jetzt ein Storno an das Gerät muss.</returns>
    private async Task<bool> BookAsync(CardPayment payment, CardPaymentStatus job, CardTerminalResult result, CancellationToken ct)
    {
        var marked = IsMarked(payment, job);
        if (marked && result.Approved)
        {
            // Person und Grund des Vermerks bleiben.
            return false;
        }

        var cancelled = job == CardPaymentStatus.Pending && payment.Status == CardPaymentStatus.Cancelled;
        if (cancelled && !result.Approved)
        {
            // Der Ausgang ist geklärt: nicht belastet.
            payment.CompletedAt ??= time.GetUtcNow();
            return false;
        }

        // Ein Vermerk von Hand, während der Auftrag am Gerät war, bleibt mit Person und Grund im Text.
        var note = (marked || cancelled) && payment.Message?.StartsWith(PosService.ManualCardNote, StringComparison.Ordinal) == true
            ? payment.Message
            : null;
        Apply(payment, job, cancelled ? result with { Message = "Nach dem Abbruch an der Kassa doch genehmigt: kassieren oder stornieren." } : result);
        if (marked)
        {
            var reason = Trim(result.Message, 100) ?? "ohne Grund";
            payment.Message = job == CardPaymentStatus.RefundPending
                ? $"Nicht bestätigt ({reason}). Am Terminal prüfen: Nur gutschreiben, wenn dort keine Gutschrift steht, sonst erneut vermerken."
                : $"Nicht bestätigt ({reason}). Am Terminal prüfen: Steht dort kein Storno, erneut stornieren oder kassieren, sonst erneut vermerken.";
        }

        if (job != CardPaymentStatus.Pending || !result.Approved || await IsBillOpenAsync(payment, ct))
        {
            payment.Message = WithNote(note, payment.Message);
            return false;
        }

        // Verworfen oder anders bezahlt: kassieren geht nicht mehr, das Geld geht über das Gerät zurück.
        payment.Status = CardPaymentStatus.ReversalPending;
        payment.Message = WithNote(note, "Genehmigt, die Rechnung ist aber abgeschlossen: Storno am Terminal läuft.");
        return true;
    }

    /// <summary>Der Vermerk steht vorn; reicht die Länge nicht, kürzt sich sein Ende, nie der Hinweis dahinter.</summary>
    private static string? WithNote(string? note, string? message)
    {
        if (note is null)
        {
            return message;
        }

        var tail = Trim($" – Danach: {message}", 300)!;
        return note[..Math.Min(note.Length, 500 - tail.Length - 1)] + " " + tail;
    }

    /// <summary>Aufträge für ein Gerät im Netz am Empfang: zu bezahlen, zu stornieren oder gutzuschreiben.</summary>
    public async Task<List<CardPaymentDto>> JobsAsync(Guid terminalId, CancellationToken ct) =>
        (await db.CardPayments.AsNoTracking()
            .Where(c => c.TerminalId == terminalId && (c.Status == CardPaymentStatus.Pending || c.Status == CardPaymentStatus.ReversalPending
                || c.Status == CardPaymentStatus.RefundPending))
            .OrderBy(c => c.CreatedAt).ToListAsync(ct))
        .Select(ToDto).ToList();

    private void Apply(CardPayment payment, CardPaymentStatus job, CardTerminalResult result)
    {
        if (job == CardPaymentStatus.RefundPending)
        {
            payment.Status = result.Approved ? CardPaymentStatus.Refunded : CardPaymentStatus.RefundFailed;
            payment.Message = result.Approved
                ? result.Message ?? "Am Terminal gutgeschrieben."
                : $"Gutschrift am Terminal fehlgeschlagen ({result.Message ?? "ohne Grund"}). Bitte direkt am Terminal gutschreiben.";
        }
        else if (job == CardPaymentStatus.ReversalPending)
        {
            payment.Status = result.Approved ? CardPaymentStatus.Reversed : CardPaymentStatus.Approved;
            payment.Message = result.Message ?? (result.Approved ? "Am Terminal storniert." : "Storno am Terminal fehlgeschlagen.");
        }
        else
        {
            payment.Status = result.Approved ? CardPaymentStatus.Approved : CardPaymentStatus.Declined;
            payment.Message = result.Message;
            payment.CardBrand = Trim(result.CardBrand, 40);
            payment.MaskedPan = Trim(result.MaskedPan, 30);
            payment.AuthorizationCode = Trim(result.AuthorizationCode, 20);
            payment.Reference = Trim(result.Reference, 100);
        }

        payment.Message = Trim(payment.Message, 500);
        payment.CompletedAt = time.GetUtcNow();
    }

    private static string? Trim(string? value, int length) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim() is var t && t.Length > length ? t[..length] : t;

    public static CardPaymentDto ToDto(CardPayment c) => new(c.Id, c.BillId, c.TerminalId, c.Amount, c.Currency, c.Status, c.Message,
        c.CardBrand, c.MaskedPan, c.AuthorizationCode, c.Reference, c.ReceiptId, c.CreatedAt, c.CompletedAt);
}

internal static class TerminalModel
{
    public static void Configure(ModelBuilder builder)
    {
        builder.Entity<PaymentTerminal>(e =>
        {
            e.Property(t => t.Name).HasMaxLength(100);
            e.Property(t => t.Provider).HasConversion<string>().HasMaxLength(16);
            e.Property(t => t.Address).HasMaxLength(200);
            e.Property(t => t.Protocol).HasConversion<string>().HasMaxLength(8);
            e.HasOne<Location>().WithMany().HasForeignKey(t => t.LocationId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<CardPayment>(e =>
        {
            e.Property(c => c.Amount).HasPrecision(10, 2);
            e.Property(c => c.Currency).HasMaxLength(3).IsFixedLength();
            e.Property(c => c.Status).HasConversion<string>().HasMaxLength(16);
            e.Property(c => c.Message).HasMaxLength(500);
            e.Property(c => c.CardBrand).HasMaxLength(40);
            e.Property(c => c.MaskedPan).HasMaxLength(30);
            e.Property(c => c.AuthorizationCode).HasMaxLength(20);
            e.Property(c => c.Reference).HasMaxLength(100);
            e.Property(c => c.UserId).HasMaxLength(450);
            e.HasIndex(c => c.BillId);
            e.HasIndex(c => new { c.TerminalId, c.Status });
            e.HasOne<Bill>().WithMany().HasForeignKey(c => c.BillId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PaymentTerminal>().WithMany().HasForeignKey(c => c.TerminalId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Receipt>().WithMany().HasForeignKey(c => c.ReceiptId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
