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

    /// <summary>Schon vorhanden: bezahlt oder als unbezahlte Anzahlungszeile auf einer offenen Rechnung.</summary>
    public static async Task<bool> HasDepositAsync(AispaDbContext db, Guid appointmentId, CancellationToken ct) =>
        await IsDepositPaidAsync(db, appointmentId, ct)
        || await db.BillLines.AnyAsync(l => l.AppointmentId == appointmentId && l.Kind == BillLineKind.Deposit && l.PaidAmount == 0, ct);
}
