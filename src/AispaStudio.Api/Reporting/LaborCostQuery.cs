using AispaStudio.Api.Data;
using AispaStudio.Api.TimeTracking;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Reporting;

/// <summary>Lohnkosten aus den eingetragenen Zeiten und den Kostensätzen. Geplante Dienste, Urlaub, Krankenstand und Feiertage zählen nicht.</summary>
internal interface ILaborCostQuery
{
    /// <summary>
    /// Je Person die abgeschlossenen Zeitabschnitte am Standort vom <paramref name="from"/> bis <paramref name="until"/> (Tag des Beginns) mal ihrem heutigen Stundensatz,
    /// nach Name.
    /// </summary>
    Task<IReadOnlyList<LaborCostRow>> ByEmployeeAsync(Guid locationId, DateOnly from, DateOnly until, CancellationToken ct);
}

internal sealed class LaborCostQuery(AispaDbContext db, TimeTrackingService times) : ILaborCostQuery
{
    public async Task<IReadOnlyList<LaborCostRow>> ByEmployeeAsync(Guid locationId, DateOnly from, DateOnly until, CancellationToken ct)
    {
        var candidates = await db.TimeRecords.AsNoTracking().Where(r => r.LocationId == locationId && !r.IsDeleted && r.End != null)
            .Select(r => r.EmployeeId).Distinct().ToListAsync(ct);
        var hours = (await times.DaysAsync(candidates, from, until, ct))
            .GroupBy(day => day.Key.EmployeeId)
            .Select(g => (EmployeeId: g.Key, Hours: Math.Round((decimal)TimeTrackingService.Hours(g.SelectMany(day => day.Value)
                .Where(s => !s.Running && s.Record.LocationId == locationId)), 2)))
            .Where(h => h.Hours > 0)
            .ToDictionary(h => h.EmployeeId, h => h.Hours);
        var ids = hours.Keys.ToList();
        var employees = await db.Employees.AsNoTracking().Where(e => ids.Contains(e.Id)).ToListAsync(ct);
        var rates = await db.EmployeeCosts.AsNoTracking().Where(c => ids.Contains(c.EmployeeId)).ToDictionaryAsync(c => c.EmployeeId, c => c.HourlyCost, ct);
        var standard = await db.LocationCostSettings.AsNoTracking().Where(s => s.LocationId == locationId).Select(s => s.DefaultStaffHourlyCost).FirstOrDefaultAsync(ct);

        return [.. employees.Select(e =>
            {
                var own = rates.TryGetValue(e.Id, out var rate);
                var hourly = own ? rate : standard > 0 ? standard : (decimal?)null;
                return new LaborCostRow(e.Id, e.InHouseName, hours[e.Id], hourly, !own && hourly is not null,
                    hourly is { } value ? Math.Round(hours[e.Id] * value, 2) : null);
            })
            .OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)];
    }
}
