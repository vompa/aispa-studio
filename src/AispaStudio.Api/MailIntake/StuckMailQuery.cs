using AispaStudio.Api.Data;
using AispaStudio.Api.System;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AispaStudio.Api.MailIntake;

/// <summary>Eine gespeicherte Mail, die noch auf die Verarbeitung wartet, und ihr Spa.</summary>
internal sealed record StuckMail(Guid MailId, Guid TenantId, bool AwaitingAi);

/// <summary>Mails aller Spas, die auf die Verarbeitung warten.</summary>
internal interface IStuckMailQuery
{
    /// <summary>
    /// Die ältesten Mails im Stand „Received“ oder „Wartet auf KI“, die vor <paramref name="queuedBefore"/> gespeichert oder zuletzt eingereiht wurden und die gerade
    /// niemand verarbeitet (beim Warten auf die KI erst, wenn der letzte Versuch mehr als zwei Abstände her ist), aus Spas, deren Abo-Stufe die Terminannahme enthält (ADR 0015); höchstens <paramref name="limit"/>.
    /// </summary>
    Task<List<StuckMail>> LeftBehindAsync(DateTimeOffset queuedBefore, DateTimeOffset now, int limit, CancellationToken ct);

    /// <summary>Merkt für die Mails eines Spas, dass sie eben wieder eingereiht wurden.</summary>
    Task MarkQueuedAsync(IReadOnlyCollection<Guid> mailIds, DateTimeOffset now, CancellationToken ct);
}

internal sealed class StuckMailQuery(AispaDbContext db, IOptions<MailIntakeOptions> options) : IStuckMailQuery
{
    public Task<List<StuckMail>> LeftBehindAsync(DateTimeOffset queuedBefore, DateTimeOffset now, int limit, CancellationToken ct)
    {
        var plans = Plans.With(AppModule.BookingIntake);
        // Deutlich länger als der Abstand der geplanten Versuche, damit ein noch ausstehender Auftrag nicht überholt wird.
        var triedBefore = now - TimeSpan.FromSeconds(2 * options.Value.AiRetrySeconds) - TimeSpan.FromMinutes(1);
        return db.InboundMails.IgnoreQueryFilters().AsNoTracking()
            .Where(m => (m.Status == InboundMailStatus.Received
                    || (m.Status == InboundMailStatus.AwaitingAi && (m.ProcessedAt ?? m.ReceivedAt) < triedBefore))
                && (m.QueuedAt ?? m.ReceivedAt) < queuedBefore
                && (m.ClaimedUntil == null || m.ClaimedUntil <= now))
            .Where(m => db.Tenants.Any(t => t.Id == EF.Property<Guid>(m, TenantModel.Property) && plans.Contains(t.Plan)))
            .OrderBy(m => m.QueuedAt ?? m.ReceivedAt)
            .Take(limit)
            .Select(m => new StuckMail(m.Id, EF.Property<Guid>(m, TenantModel.Property), m.Status == InboundMailStatus.AwaitingAi))
            .ToListAsync(ct);
    }

    public Task MarkQueuedAsync(IReadOnlyCollection<Guid> mailIds, DateTimeOffset now, CancellationToken ct) =>
        db.InboundMails.Where(m => mailIds.Contains(m.Id)).ExecuteUpdateAsync(u => u.SetProperty(m => m.QueuedAt, now), ct);
}
