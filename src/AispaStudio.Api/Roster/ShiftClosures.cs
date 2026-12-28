using AispaStudio.Api.Closures;
using AispaStudio.Api.Data;
using AispaStudio.Api.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Roster;

/// <summary>
/// Dienste, die in einer Schließzeit ihres Standorts liegen (T-427). Nur ein Hinweis am Tag, er sperrt nichts. Der übliche Ruhetag laut Öffnungszeiten zählt nicht,
/// er ist keine Schließzeit.
/// </summary>
internal sealed class ShiftClosures
{
    private readonly Dictionary<Guid, LocationClosures> _byLocation = [];

    private ShiftClosures()
    {
    }

    /// <summary>Lädt die Schließzeiten einmal je Standort, an dem die Tage einen Dienst haben, über den ganzen Zeitraum der Tage.</summary>
    public static async Task<ShiftClosures> LoadAsync(AispaDbContext db, IReadOnlyCollection<DayPlan> days, CancellationToken ct)
    {
        var result = new ShiftClosures();
        var worked = days.Where(d => d.Shifts.Any()).ToList();
        if (worked.Count == 0)
        {
            return result;
        }

        var ids = worked.SelectMany(d => d.Shifts).Select(s => s.LocationId!.Value).Distinct().ToList();
        var locations = await db.Locations.AsNoTracking().Where(l => ids.Contains(l.Id)).Select(l => new { l.Id, l.Name, l.TimeZone, l.ClosedFrom }).ToListAsync(ct);
        foreach (var location in locations)
        {
            var zone = LocalTime.IsKnownZone(location.TimeZone) ? LocalTime.Zone(location.TimeZone) : TimeZoneInfo.Utc;
            var closures = await ClosureService.InAsync(
                db, location.Id, LocalTime.Day(worked.Min(d => d.Date), zone).From, LocalTime.Day(worked.Max(d => d.Date), zone).Until, zone, ct);
            result._byLocation[location.Id] = new LocationClosures(location.Name, zone, location.ClosedFrom, closures);
        }

        return result;
    }

    /// <summary>Je Schließzeit, die ein Dienst des Tages ganz oder teilweise trifft, ein Satz mit dem Standort: „Salzburg geschlossen: Betriebsurlaub bis 2.1.“</summary>
    public IReadOnlyList<string> Warnings(DayPlan day) =>
        [.. day.Shifts.SelectMany(s => _byLocation.TryGetValue(s.LocationId!.Value, out var location) ? location.Hits(day.Date, s.Start!.Value, s.End!.Value) : []).Distinct()];

    private sealed record LocationClosures(string Name, TimeZoneInfo Zone, DateOnly? ClosedFrom, IReadOnlyList<Closure> Closures)
    {
        public IEnumerable<string> Hits(DateOnly date, TimeOnly start, TimeOnly end)
        {
            if (ClosedFrom is { } closedFrom && closedFrom <= date)
            {
                return [$"{Name} ab {closedFrom:dd.MM.yyyy} geschlossen."];
            }

            var (from, until) = (LocalTime.ToUtc(date, start, Zone), LocalTime.ToUtc(date, end, Zone));
            return Closures.Where(c => c.StartsAt(Zone) < until && from < c.EndsAt(Zone))
                .Select(c => ClosureText.Sentence($"{Name} geschlossen: {ClosureText.Describe(c, date)}"));
        }
    }
}
