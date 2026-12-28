using AispaStudio.Api.Data;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.MailIntake;

/// <summary>Nachrichten, deren Aufbewahrung abgelaufen ist (ADR 0132).</summary>
internal interface IExpiredMailQuery
{
    /// <summary>
    /// Abgeschlossene Nachrichten ohne Gast, deren Abschluss spätestens <paramref name="cutoff"/> war und die noch Inhalt haben: erledigt oder aussortiert,
    /// eingetragen oder storniert ohne offenen Antwortentwurf. Als Zeitpunkt zählt das Spätere aus Verarbeitung (ohne sie: Eingang) und Antwort.
    /// </summary>
    Task<List<Guid>> ClosedWithoutCustomerBeforeAsync(DateTimeOffset cutoff, CancellationToken ct);
}

internal sealed class ExpiredMailQuery(AispaDbContext db) : IExpiredMailQuery
{
    public Task<List<Guid>> ClosedWithoutCustomerBeforeAsync(DateTimeOffset cutoff, CancellationToken ct) => db.InboundMails
        .Where(m => m.CustomerId == null && (m.From != "" || m.Subject != "" || m.Body != ""))
        .Where(m => m.Status == InboundMailStatus.Ignored || m.Status == InboundMailStatus.SortedOut
            || ((m.Status == InboundMailStatus.Booked || m.Status == InboundMailStatus.Cancelled)
                && m.ReplyStatus != ReplyStatus.Draft && m.ReplyStatus != ReplyStatus.Sending))
        .Where(m => (m.ProcessedAt ?? m.ReceivedAt) <= cutoff && (m.RepliedAt == null || m.RepliedAt <= cutoff))
        .Select(m => m.Id)
        .ToListAsync(ct);
}
