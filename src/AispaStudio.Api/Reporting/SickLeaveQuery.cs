using AispaStudio.Api.Data;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Reporting;

/// <summary>Krankenstand für den Bericht: nur die Zahl der Tage, nie Personen, Notizen oder Gründe (Gesundheitsdatum).</summary>
internal interface ISickLeaveQuery
{
    /// <summary>
    /// Kalendertage mit Eintrag „Krankenstand“ im veröffentlichten Dienstplan vom <paramref name="from"/> bis <paramref name="until"/>, addiert über die Personen mit
    /// Arbeitszeit oder, im Zeitraum, Dienstplan am Standort.
    /// </summary>
    Task<int> DaysAsync(Guid locationId, DateOnly from, DateOnly until, CancellationToken ct);
}

internal sealed class SickLeaveQuery(AispaDbContext db) : ISickLeaveQuery
{
    public Task<int> DaysAsync(Guid locationId, DateOnly from, DateOnly until, CancellationToken ct) =>
        db.RosterDays.AsNoTracking().CountAsync(d => d.Date >= from && d.Date <= until && d.Entries.Any(x => x.Kind == RosterKind.Sick)
            && db.Employees.Any(e => e.Id == d.EmployeeId
                && (e.WorkingHours.Any(w => w.LocationId == locationId)
                    || db.RosterDays.Any(o => o.EmployeeId == e.Id && o.Date >= from && o.Date <= until && o.Entries.Any(x => x.LocationId == locationId)))), ct);
}
