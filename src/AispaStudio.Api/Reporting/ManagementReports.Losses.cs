using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Reporting;

/// <summary>Ausfälle im Management-Bericht: entgangener Umsatz durch No-Show und durch Storno, getrennt ausgewiesen, und die Ausfälle je Person und Behandlung.</summary>
internal sealed partial class ManagementReports
{
    /// <summary>Entgangener Umsatz ist die Summe der Terminpreise (brutto) der nicht erschienenen bzw. stornierten Termine; weniger ist besser.</summary>
    private static IEnumerable<Kpi> LossKpis(Period current, Period previous)
    {
        yield return new("lostRevenueNoShow", "Entgangen durch No-Show", current.LostNoShow, previous.LostNoShow, "€", false);
        yield return new("lostRevenueCancellation", "Entgangen durch Storno", current.LostCancellation, previous.LostCancellation, "€", false);
    }

    /// <summary>
    /// No-Shows und Stornos des Zeitraums je Person und je Behandlung (dieselbe Terminmenge wie die Kennzahlen). Stornos teilen sich in Absagen des Gastes und des Betriebs;
    /// der entgangene Umsatz zählt nur No-Shows und Gast-Stornos. Nur Zeilen mit mindestens einem Ausfall, nach No-Shows plus Gast-Stornos absteigend, dann nach Name.
    /// </summary>
    private async Task<(List<LossBreakdown> ByEmployee, List<LossBreakdown> ByTreatment, int CancelledByBusiness)> LossesAsync(
        Guid locationId, DateTimeOffset start, DateTimeOffset end, CancellationToken ct)
    {
        var lost = (await db.Appointments.AsNoTracking()
                .Where(a => a.LocationId == locationId && a.Start >= start && a.Start < end
                    && (a.Status == AppointmentStatus.Cancelled || a.Status == AppointmentStatus.NoShow))
                .Select(a => new { a.EmployeeId, a.TreatmentId, a.Status, a.CancelledByBusiness, a.Price })
                .ToListAsync(ct))
            .Select(a => new Loss(a.EmployeeId, a.TreatmentId, a.Status == AppointmentStatus.NoShow, a.Status == AppointmentStatus.Cancelled && a.CancelledByBusiness, a.Price))
            .ToList();
        var employeeIds = lost.Select(a => a.EmployeeId).Distinct().ToList();
        var treatmentIds = lost.Select(a => a.TreatmentId).Distinct().ToList();
        var employeeNames = (await db.Employees.AsNoTracking().Where(e => employeeIds.Contains(e.Id)).ToListAsync(ct)).ToDictionary(e => e.Id, e => e.InHouseName);
        var treatmentNames = await db.Treatments.AsNoTracking().Where(t => treatmentIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.Name, ct);
        return (Breakdown(lost, a => a.EmployeeId, employeeNames), Breakdown(lost, a => a.TreatmentId, treatmentNames), lost.Count(a => a.ByBusiness));
    }

    private static List<LossBreakdown> Breakdown(List<Loss> lost, Func<Loss, Guid> key, Dictionary<Guid, string> names) =>
        [.. lost.GroupBy(key)
            .Select(g => new LossBreakdown(g.Key, names.GetValueOrDefault(g.Key, "Unbekannt"), g.Count(a => a.NoShow), g.Count(a => !a.NoShow && !a.ByBusiness),
                g.Count(a => a.ByBusiness), g.Where(a => !a.ByBusiness).Sum(a => a.Price)))
            .OrderByDescending(l => l.NoShows + l.Cancellations)
            .ThenBy(l => l.Name, StringComparer.Ordinal)];

    /// <summary>Ein ausgefallener Termin: nicht erschienen, oder storniert (<c>ByBusiness</c>: vom Betrieb abgesagt).</summary>
    private sealed record Loss(Guid EmployeeId, Guid TreatmentId, bool NoShow, bool ByBusiness, decimal Price);
}
