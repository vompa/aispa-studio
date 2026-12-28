using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Online;

/// <summary>
/// Die Stornofrist eines Termins (T-274): die beim Buchen zugesagte (Online-Anzahlung, sonst Kartenhinterlegung), ohne eine solche die heutige Regel des Standorts.
/// Anzeige, Angebot und Prüfung der Rückgabe rechnen mit dieser Antwort.
/// </summary>
internal interface ICancellationDeadlines
{
    /// <summary>Frist in Stunden je Termin; <paramref name="appointments"/>: Termin und Standort.</summary>
    Task<IReadOnlyDictionary<Guid, int>> HoursForAsync(IReadOnlyCollection<(Guid AppointmentId, Guid LocationId)> appointments, CancellationToken ct);
}

internal sealed class CancellationDeadlines(OnlineDbContext online, OnlineRules rules) : ICancellationDeadlines
{
    public async Task<IReadOnlyDictionary<Guid, int>> HoursForAsync(IReadOnlyCollection<(Guid AppointmentId, Guid LocationId)> appointments, CancellationToken ct)
    {
        var ids = appointments.Select(a => a.AppointmentId).ToList();
        var deposits = (await online.Deposits.AsNoTracking().Where(d => ids.Contains(d.AppointmentId)).Select(d => new { d.AppointmentId, d.DeadlineHours })
            .ToListAsync(ct)).ToLookup(d => d.AppointmentId, d => d.DeadlineHours);
        var guarantees = (await online.CardGuarantees.AsNoTracking().Where(g => ids.Contains(g.AppointmentId)).Select(g => new { g.AppointmentId, g.DeadlineHours })
            .ToListAsync(ct)).ToLookup(g => g.AppointmentId, g => g.DeadlineHours);

        var hours = new Dictionary<Guid, int>();
        foreach (var (appointmentId, locationId) in appointments)
        {
            hours[appointmentId] = deposits[appointmentId].Concat(guarantees[appointmentId]).Cast<int?>().FirstOrDefault()
                ?? (await rules.ForAsync(locationId, ct)).CancellationDeadlineHours;
        }

        return hours;
    }
}
