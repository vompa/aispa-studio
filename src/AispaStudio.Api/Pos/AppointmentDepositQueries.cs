using AispaStudio.Api.Data;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Pos;

/// <summary>
/// Ob es für einen Termin schon eine Anzahlung gibt, gleich auf welchem Weg (Kassa oder online). Eine Regel für die Kassa und den Kundenbereich,
/// damit niemand ein zweites Mal zur Zahlung aufgefordert wird. Im Hintergrund vorher <c>TenantContext.Use</c> aufrufen: ohne gesetzten Mandanten sucht die Abfrage über alle Mandanten.
/// </summary>
internal static class AppointmentDepositQueries
{
    /// <summary>Bezahlt: der Anzahlungsbeleg ist nicht storniert; auch eine schon verrechnete Anzahlung zählt.</summary>
    public static Task<bool> IsDepositPaidAsync(AispaDbContext db, Guid appointmentId, CancellationToken ct) =>
        db.AppointmentDeposits.AnyAsync(d => d.AppointmentId == appointmentId && d.VoidedAt == null, ct);

    /// <summary>Welche der Termine eine bezahlte Anzahlung haben (<see cref="IsDepositPaidAsync"/>).</summary>
    public static async Task<HashSet<Guid>> WithPaidDepositAsync(AispaDbContext db, IReadOnlyCollection<Guid> appointmentIds, CancellationToken ct) =>
        (await db.AppointmentDeposits.AsNoTracking()
            .Where(d => appointmentIds.Contains(d.AppointmentId) && d.VoidedAt == null)
            .Select(d => d.AppointmentId)
            .ToListAsync(ct)).ToHashSet();

    /// <summary>Text der Zeile, mit der die Kassa eine Anzahlung auf dem Beleg der Behandlung abzieht.</summary>
    public static string SettledDescription(string registerPrefix, long receiptNumber) => $"Anzahlung verrechnet (Beleg {registerPrefix} Nr. {receiptNumber})";

    /// <summary>Bezahlte, noch nicht verrechnete Anzahlungen je Termin, älteste zuerst; dieselben zieht das Kassieren ab.</summary>
    public static async Task<ILookup<Guid, OpenDepositDto>> OpenAsync(AispaDbContext db, IReadOnlyCollection<Guid> appointmentIds, CancellationToken ct) =>
        (await db.AppointmentDeposits.AsNoTracking()
            .Where(d => appointmentIds.Contains(d.AppointmentId) && d.SettledOnReceiptId == null && d.VoidedAt == null)
            .Join(db.Receipts, d => d.ReceiptId, r => r.Id, (d, r) => new { d.AppointmentId, d.Amount, d.CreatedAt, r.Number, r.RegisterId })
            .Join(db.CashRegisters, d => d.RegisterId, r => r.Id, (d, r) => new { d.AppointmentId, d.Amount, d.CreatedAt, d.Number, r.Code, r.FiscalId })
            .OrderBy(d => d.CreatedAt)
            .ToListAsync(ct)).ToLookup(d => d.AppointmentId, d => new OpenDepositDto(SettledDescription(RegisterCodes.DocumentPrefix(d.Code, d.FiscalId), d.Number), d.Amount));

    /// <summary>
    /// Welche der Belege außer der Anzahlung noch anderes enthalten: Trinkgeld oder Zeilen zu mehr als einer Rechnungsposition. Zeilen ohne Position (Rundung,
    /// Barzahlungsrabatt) zählen nicht. Das System storniert solche Belege nicht selbst: es ginge mehr zurück als die Anzahlung (T-295).
    /// </summary>
    public static async Task<HashSet<Guid>> MixedReceiptsAsync(AispaDbContext db, IReadOnlyCollection<Guid> receiptIds, CancellationToken ct) =>
        (await db.Receipts.AsNoTracking()
            .Where(r => receiptIds.Contains(r.Id)
                && (r.Tip != 0 || r.Lines.Where(l => l.BillLineId != null).Select(l => l.BillLineId).Distinct().Count() > 1))
            .Select(r => r.Id)
            .ToListAsync(ct)).ToHashSet();

    /// <summary>Schon vorhanden: bezahlt oder als unbezahlte Anzahlungszeile auf einer offenen Rechnung.</summary>
    public static async Task<bool> HasDepositAsync(AispaDbContext db, Guid appointmentId, CancellationToken ct) =>
        await IsDepositPaidAsync(db, appointmentId, ct)
        || await db.BillLines.AnyAsync(l => l.AppointmentId == appointmentId && l.Kind == BillLineKind.Deposit && l.PaidAmount == 0, ct);
}
