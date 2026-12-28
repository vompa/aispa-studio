using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Reporting;

/// <summary>
/// Gäste im Management-Bericht: beste Gäste des Zeitraums und abwandernde Stammgäste. Namen stehen nur in der Antwort an die App (Recht wie die Kundenliste),
/// nie in den Fakten für die KI (<see cref="ManagementSummaries.FactsText"/>) und nie in der Mail.
/// </summary>
internal sealed partial class ManagementReports
{
    /// <summary>So viele beste Gäste zeigt der Bericht.</summary>
    internal const int TopGuestCount = 10;

    /// <summary>Ab so vielen Besuchen am Standort ist ein Gast Stammgast.</summary>
    internal const int RegularVisits = 3;

    /// <summary>Seit so vielen Tagen ohne Besuch gilt ein Stammgast als abwandernd.</summary>
    internal const int LapsingDays = 90;

    /// <summary>Höchstens so viele abwandernde Stammgäste stehen in der Liste (die mit den meisten Besuchen); die Kennzahl zählt alle.</summary>
    internal const int LapsingListLimit = 50;

    /// <summary>
    /// Abwandernde Stammgäste, Stand <paramref name="now"/>: mindestens <see cref="RegularVisits"/> stattgefundene Termine am Standort, der letzte (an irgendeinem Standort)
    /// vor über <see cref="LapsingDays"/> Tagen, und kein stattfindender Termin danach. Weil der späteste Termin vor der Grenze liegt, gibt es auch keinen in der Zukunft.
    /// Gelöschte Gäste fehlen. Liefert die Anzahl und die Liste, nach Besuchen geordnet.
    /// </summary>
    private async Task<(int Count, List<LapsingGuest> List)> LapsingGuestsAsync(Guid locationId, TimeZoneInfo zone, DateTimeOffset now, CancellationToken ct)
    {
        var cutoff = now.AddDays(-LapsingDays);
        var lapsing = await db.Appointments.AsNoTracking()
            .Where(a => a.Status != AppointmentStatus.Cancelled && a.Status != AppointmentStatus.NoShow).OwnVisits()
            .GroupBy(a => a.CustomerId)
            .Select(g => new { CustomerId = g.Key, Visits = g.Sum(a => a.LocationId == locationId ? 1 : 0), Latest = g.Max(a => a.Start) })
            .Where(g => g.Visits >= RegularVisits && g.Latest < cutoff)
            .ToListAsync(ct);
        var ids = lapsing.Select(g => g.CustomerId).ToList();
        var names = (await db.Customers.AsNoTracking().Where(c => ids.Contains(c.Id) && c.DeletedAt == null).ToListAsync(ct))
            .ToDictionary(c => c.Id, c => c.InHouseName);
        var guests = lapsing.Where(g => names.ContainsKey(g.CustomerId))
            .Select(g => new LapsingGuest(g.CustomerId, names[g.CustomerId], LocalTime.LocalDate(g.Latest, zone), g.Visits))
            .OrderByDescending(g => g.Visits).ThenBy(g => g.LastVisit).ThenBy(g => g.Name, StringComparer.Ordinal)
            .ToList();
        return (guests.Count, [.. guests.Take(LapsingListLimit)]);
    }

    /// <summary>Höchstens so viele Gäste stehen in den Listen „Verlorene Gäste“ und „Gäste ohne Folgetermin“.</summary>
    internal const int GuestListLimit = 50;

    /// <summary>
    /// Gäste mit No-Show oder Storno des Gastes im Zeitraum am Standort (wie <see cref="LossesAsync"/>, aber ohne Termine für Gäste ohne Namen, die nicht als Gast der buchenden Person zählen, und ohne Absagen durch den Betrieb),
    /// ein Eintrag je Termin, neueste zuerst, höchstens <see cref="GuestListLimit"/>. Gelöschte Gäste fehlen.
    /// </summary>
    private async Task<List<LostGuest>> LostGuestsAsync(Guid locationId, TimeZoneInfo zone, DateTimeOffset start, DateTimeOffset end, CancellationToken ct)
    {
        var lost = await (from a in db.Appointments.AsNoTracking()
                          join c in db.Customers.AsNoTracking() on a.CustomerId equals c.Id
                          where a.PlaceholderGuest == null && a.LocationId == locationId && a.Start >= start && a.Start < end && c.DeletedAt == null
                              && (a.Status == AppointmentStatus.NoShow || (a.Status == AppointmentStatus.Cancelled && !a.CancelledByBusiness))
                          orderby a.Start descending
                          select new { a.CustomerId, a.Start, a.TreatmentId, a.Status })
            .Take(GuestListLimit)
            .ToListAsync(ct);
        var names = await GuestNamesAsync(lost.Select(a => a.CustomerId), ct);
        var treatments = await TreatmentNamesAsync(lost.Select(a => a.TreatmentId), ct);
        return [.. lost.Select(a => new LostGuest(a.CustomerId, names[a.CustomerId], LocalTime.LocalDate(a.Start, zone),
            treatments.GetValueOrDefault(a.TreatmentId, "Unbekannt"), a.Status == AppointmentStatus.NoShow))];
    }

    /// <summary>
    /// Gäste mit mindestens einem stattgefundenen Termin (nicht storniert, nicht erschienen, Ende bis <paramref name="now"/>) im Zeitraum am Standort, die an keinem
    /// Standort einen künftigen Termin (Beginn nach <paramref name="now"/>, nicht storniert) haben. Besuch und Behandlung sind der letzte Termin im Zeitraum.
    /// Gelöschte Gäste fehlen. Liefert die Anzahl aller und die Liste (zuletzt Besuchte zuerst, dann nach Name), begrenzt auf <see cref="GuestListLimit"/>.
    /// </summary>
    private async Task<(int Count, List<GuestWithoutFollowUp> List)> GuestsWithoutFollowUpAsync(
        Guid locationId, TimeZoneInfo zone, DateTimeOffset start, DateTimeOffset end, DateTimeOffset now, CancellationToken ct)
    {
        var visits = await (from a in db.Appointments.AsNoTracking()
                            join c in db.Customers.AsNoTracking() on a.CustomerId equals c.Id
                            where a.PlaceholderGuest == null && a.LocationId == locationId && a.Start >= start && a.Start < end && c.DeletedAt == null && a.End <= now
                                && a.Status != AppointmentStatus.Cancelled && a.Status != AppointmentStatus.NoShow
                            select new { a.CustomerId, a.Start, a.TreatmentId })
            .ToListAsync(ct);
        var ids = visits.Select(v => v.CustomerId).Distinct().ToList();
        var returning = await db.Appointments.AsNoTracking()
            .Where(a => ids.Contains(a.CustomerId) && a.Start > now && a.Status != AppointmentStatus.Cancelled).OwnVisits()
            .Select(a => a.CustomerId).Distinct().ToListAsync(ct);
        var last = visits.Where(v => !returning.Contains(v.CustomerId)).GroupBy(v => v.CustomerId)
            .Select(g => g.OrderByDescending(v => v.Start).First())
            .ToList();
        var names = await GuestNamesAsync(last.Select(v => v.CustomerId), ct);
        var treatments = await TreatmentNamesAsync(last.Select(v => v.TreatmentId), ct);
        var guests = last.Select(v => new GuestWithoutFollowUp(v.CustomerId, names[v.CustomerId], LocalTime.LocalDate(v.Start, zone),
                treatments.GetValueOrDefault(v.TreatmentId, "Unbekannt")))
            .OrderByDescending(g => g.LastVisit).ThenBy(g => g.Name, StringComparer.Ordinal)
            .ToList();
        return (guests.Count, [.. guests.Take(GuestListLimit)]);
    }

    private async Task<Dictionary<Guid, string>> GuestNamesAsync(IEnumerable<Guid> customerIds, CancellationToken ct)
    {
        var ids = customerIds.Distinct().ToList();
        return (await db.Customers.AsNoTracking().Where(c => ids.Contains(c.Id)).ToListAsync(ct)).ToDictionary(c => c.Id, c => c.InHouseName);
    }

    private async Task<Dictionary<Guid, string>> TreatmentNamesAsync(IEnumerable<Guid> treatmentIds, CancellationToken ct)
    {
        var ids = treatmentIds.Distinct().ToList();
        return await db.Treatments.AsNoTracking().Where(t => ids.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.Name, ct);
    }
}
