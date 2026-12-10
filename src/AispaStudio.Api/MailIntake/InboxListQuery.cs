using AispaStudio.Api.Data;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.MailIntake;

/// <summary>Die Liste des Posteingangs.</summary>
internal interface IInboxListQuery
{
    /// <summary>
    /// Alle offenen Nachrichten (prüfen, Vorschlag, Fehler) und die neuesten 100 übrigen, zusammen neueste zuerst; mit <paramref name="status"/> nur
    /// diesen Stand. Nachrichten ohne erkannten Standort sind immer dabei, sonst nur die von <paramref name="locationIds"/>, außer bei <paramref name="allLocations"/>.
    /// </summary>
    Task<List<InboundMailSummary>> ListAsync(InboundMailStatus? status, bool allLocations, IReadOnlyCollection<Guid> locationIds, CancellationToken ct);
}

internal sealed class InboxListQuery(AispaDbContext db) : IInboxListQuery
{
    private const int MaximumClosed = 100;

    private static readonly InboundMailStatus[] OpenStatuses = [InboundMailStatus.NeedsReview, InboundMailStatus.Proposed, InboundMailStatus.Failed];

    public async Task<List<InboundMailSummary>> ListAsync(InboundMailStatus? status, bool allLocations, IReadOnlyCollection<Guid> locationIds,
        CancellationToken ct)
    {
        var visible = locationIds.ToList();
        var mails = db.InboundMails.AsNoTracking()
            .Where(m => allLocations || m.LocationId == null || visible.Contains(m.LocationId.Value));
        if (status is { } wanted)
        {
            mails = mails.Where(m => m.Status == wanted);
        }

        var open = await Summaries(mails.Where(m => OpenStatuses.Contains(m.Status))).ToListAsync(ct);
        var closed = await Summaries(mails.Where(m => !OpenStatuses.Contains(m.Status))).Take(MaximumClosed).ToListAsync(ct);
        return [.. open.Concat(closed).OrderByDescending(m => m.ReceivedAt)];
    }

    private static IQueryable<InboundMailSummary> Summaries(IQueryable<InboundMail> mails) => mails
        .OrderByDescending(m => m.ReceivedAt)
        .Select(m => new InboundMailSummary(m.Id, m.Channel, m.From, m.FromName, m.Subject, m.ReceivedAt,
            m.Status, m.Kind, m.ReplyStatus, m.Summary, m.AppointmentId));
}
