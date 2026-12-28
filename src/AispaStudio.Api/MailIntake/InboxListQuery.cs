using AispaStudio.Api.Data;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.MailIntake;

/// <summary>Die Liste des Posteingangs.</summary>
internal interface IInboxListQuery
{
    /// <summary>
    /// Alle offenen Nachrichten (Prüfen, Vorschlag, Fehler, Wartet auf KI sowie Eingetragen oder Storniert mit ungesendetem Entwurf), die neuesten 100
    /// aussortierten und die neuesten 100 übrigen, zusammen neueste zuerst; mit <paramref name="onlyOpen"/> nur die offenen, mit <paramref name="status"/> nur diesen Stand. Nachrichten ohne erkannten Standort sind immer dabei, sonst nur die von <paramref name="locationIds"/>, außer bei <paramref name="allLocations"/>.
    /// Mit <paramref name="mailboxId"/> nur die Nachrichten dieses Postfachs.
    /// </summary>
    Task<List<InboundMailSummary>> ListAsync(InboundMailStatus? status, bool onlyOpen, Guid? mailboxId, bool allLocations,
        IReadOnlyCollection<Guid> locationIds, CancellationToken ct);

    /// <summary>
    /// Zahl der offenen Nachrichten, wartende Nachrichten und offene Anfragen, deren Wunschtag oder zugeordneter Termin heute oder morgen ist; Sichtbarkeit wie bei der Liste.
    /// </summary>
    Task<InboxAlerts> AlertsAsync(bool allLocations, IReadOnlyCollection<Guid> locationIds, CancellationToken ct);
}

internal sealed class InboxListQuery(AispaDbContext db, TimeProvider time) : IInboxListQuery
{
    private const int MaximumClosed = 100;

    public async Task<List<InboundMailSummary>> ListAsync(InboundMailStatus? status, bool onlyOpen, Guid? mailboxId, bool allLocations,
        IReadOnlyCollection<Guid> locationIds, CancellationToken ct)
    {
        var visible = locationIds.ToList();
        var mails = db.InboundMails.AsNoTracking()
            .Where(m => allLocations || m.LocationId == null || visible.Contains(m.LocationId.Value));
        if (status is { } wanted)
        {
            mails = mails.Where(m => m.Status == wanted);
        }

        if (mailboxId is { } box)
        {
            mails = mails.Where(m => m.MailboxId == box);
        }

        var open = await Summaries(mails.Where(OpenMail.IsOpen)).ToListAsync(ct);
        if (onlyOpen)
        {
            return open;
        }

        var closed = await Summaries(mails.Where(OpenMail.IsNotOpen).Where(m => m.Status != InboundMailStatus.SortedOut))
            .Take(MaximumClosed).ToListAsync(ct);
        // Eigener Deckel: Erledigte dürfen Aussortierte nicht verdrängen, sonst lassen diese sich nicht zurückholen.
        var sortedOut = await Summaries(mails.Where(m => m.Status == InboundMailStatus.SortedOut)).Take(MaximumClosed).ToListAsync(ct);
        return [.. open.Concat(closed).Concat(sortedOut).OrderByDescending(m => m.ReceivedAt)];
    }

    public async Task<InboxAlerts> AlertsAsync(bool allLocations, IReadOnlyCollection<Guid> locationIds, CancellationToken ct)
    {
        var visible = locationIds.ToList();
        var mails = db.InboundMails.AsNoTracking()
            .Where(m => allLocations || m.LocationId == null || visible.Contains(m.LocationId.Value));
        var waiting = await mails.Where(m => m.Status == InboundMailStatus.AwaitingAi)
            .OrderBy(m => m.ReceivedAt).Select(m => m.Id).ToListAsync(ct);

        // Ein Spa arbeitet in einer Zeitzone; ohne Standort gilt Österreich (ADR 0019: Österreich zuerst).
        var zone = LocalTime.Zone(await db.Locations.AsNoTracking().OrderBy(l => l.Name).Select(l => l.TimeZone).FirstOrDefaultAsync(ct) ?? "Europe/Vienna");
        var today = LocalTime.LocalDate(time.GetUtcNow(), zone);
        var tomorrow = today.AddDays(1);
        var from = LocalTime.ToUtc(today, TimeOnly.MinValue, zone);
        var until = LocalTime.ToUtc(today.AddDays(2), TimeOnly.MinValue, zone);
        var candidates = await mails
            .Where(m => (m.Status == InboundMailStatus.NeedsReview || m.Status == InboundMailStatus.Proposed)
                && (m.Kind == InboundMailKind.BookingRequest || m.Kind == InboundMailKind.Cancellation || m.Kind == InboundMailKind.Reschedule))
            .Select(m => new
            {
                m.Id,
                Sender = m.FromName ?? m.From,
                m.Kind,
                m.RequestedOn,
                Appointment = db.Appointments.Where(a => a.Id == m.AppointmentId && a.Start >= from && a.Start < until)
                    .Select(a => (DateTimeOffset?)a.Start).FirstOrDefault(),
            })
            .ToListAsync(ct);
        var urgent = candidates
            .Select(c => (Mail: c, Date: c.Appointment is { } start ? LocalTime.LocalDate(start, zone)
                : c.RequestedOn is { } wish && (wish == today || wish == tomorrow) ? wish : (DateOnly?)null))
            .Where(c => c.Date is not null)
            .OrderBy(c => c.Date)
            .Select(c => new UrgentInboundMail(c.Mail.Id, c.Mail.Sender, c.Mail.Kind, c.Date!.Value));
        return new InboxAlerts(waiting.Count, waiting.Count > 0 ? waiting[0] : null, [.. urgent], await mails.CountAsync(OpenMail.IsOpen, ct));
    }

    private static IQueryable<InboundMailSummary> Summaries(IQueryable<InboundMail> mails) => mails
        .OrderByDescending(m => m.ReceivedAt)
        .Select(m => new InboundMailSummary(m.Id, m.Channel, m.From, m.FromName, m.Subject, m.ReceivedAt,
            m.Status, m.Kind, m.ReplyStatus, m.Summary, m.AppointmentId,
            m.ReplyStatus == ReplyStatus.Draft && OpenMail.ClosedStatuses.Contains(m.Status)));
}
