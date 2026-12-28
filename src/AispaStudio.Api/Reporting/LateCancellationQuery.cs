using AispaStudio.Api.Data;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Reporting;

/// <summary>Stornos durch Gäste nach dem Zeitpunkt der Absage. Gezählt wird am Wechsel des Status im Verlauf (<c>sync.history</c>).</summary>
internal interface ILateCancellationQuery
{
    /// <summary>
    /// Stornierte Termine des Standorts mit Beginn in [<paramref name="start"/>, <paramref name="end"/>), ohne Absagen durch den Betrieb und ohne bereinigte
    /// Treatwell-Dubletten. Automatische Freigaben und vom Team freigegebene Vormerkungen (<see cref="SystemCancelReasons"/>) zählen getrennt. Es gilt der jüngste
    /// Wechsel auf „storniert“.
    /// </summary>
    Task<LateCancellationSummary> ByGuestsAsync(Guid locationId, DateTimeOffset start, DateTimeOffset end, CancellationToken ct);
}

internal sealed class LateCancellationQuery(AispaDbContext db) : ILateCancellationQuery
{
    /// <summary>Kurzfristig ist eine Absage weniger als so lange vor dem Beginn; fest, unabhängig von der Stornofrist des Standorts.</summary>
    private static readonly TimeSpan ShortNotice = TimeSpan.FromHours(24);

    public async Task<LateCancellationSummary> ByGuestsAsync(Guid locationId, DateTimeOffset start, DateTimeOffset end, CancellationToken ct)
    {
        var all = await db.Appointments.AsNoTracking()
            .Where(a => a.LocationId == locationId && a.Start >= start && a.Start < end && a.Status == AppointmentStatus.Cancelled && !a.CancelledByBusiness
                && (a.CancelReason == null || (!a.CancelReason.StartsWith(SystemCancelReasons.TreatwellDuplicate)
                    && !a.CancelReason.StartsWith(SystemCancelReasons.PortalDuplicate))))
            .Select(a => new
            {
                a.Id,
                a.Start,
                Automatic = a.CancelReason == SystemCancelReasons.DepositUnpaid || a.CancelReason == SystemCancelReasons.CardMissing
                    || a.CancelReason == SystemCancelReasons.HoldReleased,
            })
            .ToListAsync(ct);
        var cancelled = all.Where(a => !a.Automatic).ToList();
        var moments = await CancelledAtAsync([.. cancelled.Select(a => a.Id)], ct);

        int late = 0, earlier = 0, afterStart = 0, unknown = 0;
        foreach (var appointment in cancelled)
        {
            if (!moments.TryGetValue(appointment.Id, out var at))
            {
                unknown++;
            }
            else if (at > appointment.Start)
            {
                afterStart++;
            }
            else if (appointment.Start - at < ShortNotice)
            {
                late++;
            }
            else
            {
                earlier++;
            }
        }

        return new LateCancellationSummary(late, earlier, afterStart, unknown, all.Count - cancelled.Count);
    }

    /// <summary>Die Termine kommen aus der mandantengefilterten Abfrage; nur ihre Schlüssel werden im Verlauf gesucht.</summary>
    private async Task<Dictionary<Guid, DateTimeOffset>> CancelledAtAsync(IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var keys = ids.Select(id => $$"""{"Id":"{{id}}"}""").ToArray();
        var rows = await db.Database.SqlQuery<CancellationMoment>($"""
            SELECT CAST(h.row_key ->> 'Id' AS uuid) AS "AppointmentId", max(h.changed_at) AS "At"
              FROM sync.history h
             WHERE h.table_schema = 'aispa' AND h.table_name = 'Appointments' AND h.row_key = ANY (CAST({keys} AS jsonb[]))
               AND h.changes -> 'Status' ->> 1 = 'Cancelled'
             GROUP BY h.row_key
            """).ToListAsync(ct);
        return rows.ToDictionary(r => r.AppointmentId, r => r.At);
    }

    private sealed record CancellationMoment(Guid AppointmentId, DateTimeOffset At);
}
