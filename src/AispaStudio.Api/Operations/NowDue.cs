using AispaStudio.Api.Data;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Operations;

/// <summary>Feste Zeitspannen von „Jetzt zu tun“: wie weit nach vorn fällige Einträge erscheinen und wie lange Versäumtes sichtbar bleibt.</summary>
internal static class NowDue
{
    public static readonly TimeSpan Horizon = TimeSpan.FromMinutes(15);

    /// <summary>Versäumtes bleibt bis so lange nach dem Terminende (Bereitstellen) bzw. nach dem Ende der Pflegezeit (Raumpflege) stehen.</summary>
    public static readonly TimeSpan MissedFor = TimeSpan.FromMinutes(60);

    public const int MaxHorizonMinutes = 60;
}

/// <summary>„Jetzt zu tun“ der Rezeption: Bereitstellen und Raumpflege eines Standorts von heute, die versäumt oder gleich fällig sind.</summary>
internal interface INowDueQuery
{
    /// <summary>Einträge zur Uhrzeit der API mit Blick <paramref name="horizon"/> nach vorn; <c>null</c>, wenn es den Standort nicht gibt.</summary>
    Task<NowDueDto?> ForLocationAsync(Guid locationId, TimeSpan horizon, CancellationToken ct);
}

/// <summary>Liest Bereitstellen und Raumpflege des heutigen Tages aus <see cref="ServingService"/> und <see cref="RoomCareService"/>, damit Zeitpunkte und Datenschutz an einer Stelle bleiben.</summary>
internal sealed class NowDueQuery(AispaDbContext db, ServingService servings, RoomCareService care, TimeProvider time) : INowDueQuery
{
    public async Task<NowDueDto?> ForLocationAsync(Guid locationId, TimeSpan horizon, CancellationToken ct)
    {
        var timeZone = await db.Locations.AsNoTracking().Where(l => l.Id == locationId).Select(l => l.TimeZone).FirstOrDefaultAsync(ct);
        if (timeZone is null)
        {
            return null;
        }

        var now = time.GetUtcNow();
        var zone = LocalTime.Zone(timeZone);
        var today = LocalTime.LocalDate(now, zone);
        if (await servings.DayAsync(locationId, today, ct) is not { } day)
        {
            return null;
        }

        var (from, until) = LocalTime.Day(today, zone);
        var appointments = await db.Appointments.AsNoTracking().Where(a => a.LocationId == locationId && a.Start >= from && a.Start < until).ToListAsync(ct);
        var byId = appointments.ToDictionary(a => a.Id);
        var tasks = (await care.DayAsync(locationId, today, zone, appointments, ct)).Tasks;

        var items = new List<NowDueItemDto>();
        foreach (var s in day.Items.Where(i => !i.Done))
        {
            var appointment = byId[s.AppointmentId];
            // Abgeschlossene Termine zählen mit: der Tee nach der Behandlung wird gerade dann vergessen; abgesagte hat ServingService schon weggelassen.
            if (StateOf(s.DueAt, now, horizon, appointment.End + NowDue.MissedFor) is { } state)
            {
                items.Add(new(NowDueKind.Serving, state, s.DueAt, s.Text, s.AppointmentId, s.RoomId, s.RoomName, s.CustomerId, s.CustomerName, s.ExtraId,
                    s.Wishes, s.AnamnesisOnFile));
            }
        }

        // Raumpflege fällt gerade nach abgeschlossenen Terminen an; abgesagte Termine hat RoomCareService schon weggelassen.
        foreach (var t in tasks.Where(t => t.State != RoomCareState.Done))
        {
            if (StateOf(t.Until, now, horizon, t.Until + NowDue.MissedFor) is { } state)
            {
                items.Add(new(NowDueKind.RoomCare, state, t.Until, t.Text, t.AppointmentId, t.RoomId, t.RoomName, null, null, null, null, false));
            }
        }

        return new([.. items.OrderBy(i => i.State).ThenBy(i => i.DueAt).ThenBy(i => i.Text, StringComparer.Ordinal)]);
    }

    /// <summary>Fällig: Zeitpunkt von jetzt bis jetzt plus Horizont. Versäumt: Zeitpunkt vorbei, aber höchstens bis <paramref name="missedUntil"/>.</summary>
    private static NowDueState? StateOf(DateTimeOffset dueAt, DateTimeOffset now, TimeSpan horizon, DateTimeOffset missedUntil) =>
        dueAt >= now && dueAt <= now + horizon ? NowDueState.Due
        : dueAt < now && now <= missedUntil ? NowDueState.Missed
        : null;
}
