using AispaStudio.Api.Data;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.MailIntake;

/// <summary>Was in einem Postfach los ist: Zahlen von heute, auffällige Stille und die Zeitzone, in der beides gilt.</summary>
internal sealed record MailboxActivity(MailboxTodayDto Today, DateTimeOffset? QuietSince, TimeZoneInfo Zone);

internal interface IMailboxCountsQuery
{
    /// <summary>Je Postfach ein Eintrag; „heute“ in der Zeitzone seines Standorts, ohne Standort in der des ersten.</summary>
    Task<IReadOnlyDictionary<Guid, MailboxActivity>> ForAsync(IReadOnlyCollection<SpaMailbox> boxes, CancellationToken ct);
}

internal sealed class MailboxCountsQuery(AispaDbContext db, TimeProvider time) : IMailboxCountsQuery
{
    public async Task<IReadOnlyDictionary<Guid, MailboxActivity>> ForAsync(IReadOnlyCollection<SpaMailbox> boxes, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var locations = await db.Locations.AsNoTracking().OrderBy(l => l.Name).Select(l => new { l.Id, l.TimeZone }).ToListAsync(ct);
        var result = new Dictionary<Guid, MailboxActivity>();
        foreach (var box in boxes)
        {
            // Ein Spa ohne Standort arbeitet in Österreich (ADR 0019).
            var zone = LocalTime.Zone((locations.FirstOrDefault(l => l.Id == box.LocationId) ?? locations.FirstOrDefault())?.TimeZone
                ?? "Europe/Vienna");
            var midnight = LocalTime.ToUtc(LocalTime.LocalDate(now, zone), TimeOnly.MinValue, zone);
            var mails = db.InboundMails.AsNoTracking().Where(m => m.MailboxId == box.Id);
            var receivedToday = mails.Where(m => m.ReceivedAt >= midnight);
            var today = await receivedToday
                .GroupBy(m => m.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToListAsync(ct);
            var counts = new MailboxTodayDto(
                today.Sum(t => t.Count),
                today.Where(t => t.Status == InboundMailStatus.Booked).Sum(t => t.Count),
                await receivedToday.CountAsync(OpenMail.IsOpen, ct));
            result[box.Id] = new MailboxActivity(counts, await QuietSinceAsync(box, mails, now, ct), zone);
        }

        return result;
    }

    // Nur die Zeitpunkte der Tage vor der letzten Mail, auch wenn die lange zurückliegt.
    private static async Task<DateTimeOffset?> QuietSinceAsync(SpaMailbox box, IQueryable<InboundMail> mails, DateTimeOffset now, CancellationToken ct)
    {
        if (!box.Enabled || await mails.MaxAsync(m => (DateTimeOffset?)m.ReceivedAt, ct) is not { } last)
        {
            return null;
        }

        var from = last.AddDays(-MailboxSilence.WindowDays);
        var times = await mails.Where(m => m.ReceivedAt > from).Select(m => m.ReceivedAt).ToListAsync(ct);
        return MailboxSilence.QuietSince(times, now, box.EnabledAt);
    }
}
