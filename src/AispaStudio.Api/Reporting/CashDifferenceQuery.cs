using System.Text.Json;
using AispaStudio.Api.Data;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Reporting;

/// <summary>Kassendifferenzen aus den festgeschriebenen Tagesabschlüssen; gelesen, nie nachgerechnet.</summary>
internal interface ICashDifferenceQuery
{
    /// <summary>Je Tag (Ortszeit des Abschlusses) die Differenzen aller Kassen des Standorts mit Abschluss in [<paramref name="start"/>, <paramref name="end"/>), älteste zuerst.</summary>
    Task<IReadOnlyList<CashDifferenceDay>> ByDayAsync(Guid locationId, DateTimeOffset start, DateTimeOffset end, TimeZoneInfo zone, CancellationToken ct);
}

internal sealed class CashDifferenceQuery(AispaDbContext db) : ICashDifferenceQuery
{
    public async Task<IReadOnlyList<CashDifferenceDay>> ByDayAsync(Guid locationId, DateTimeOffset start, DateTimeOffset end, TimeZoneInfo zone, CancellationToken ct)
    {
        var closings = await db.DayClosings.AsNoTracking()
            .Where(c => db.CashRegisters.Any(r => r.Id == c.RegisterId && r.LocationId == locationId) && c.Until >= start && c.Until < end)
            .Select(c => new { c.Until, c.Report })
            .ToListAsync(ct);
        return [.. closings
            .Select(c => (Day: LocalTime.LocalDate(c.Until, zone), JsonSerializer.Deserialize<DayClosingDto>(c.Report, PosJson.Options)!.Difference))
            .GroupBy(c => c.Day)
            .OrderBy(g => g.Key)
            .Select(g => new CashDifferenceDay(g.Key, g.Count(), g.Sum(c => Math.Max(c.Difference, 0)), g.Sum(c => Math.Min(c.Difference, 0)), g.Sum(c => c.Difference)))];
    }
}
