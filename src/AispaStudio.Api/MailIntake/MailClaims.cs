using AispaStudio.Api.Data;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.MailIntake;

/// <summary>Sorgt dafür, dass dieselbe Nachricht immer nur einer verarbeitet; im Mandanten der Nachricht.</summary>
internal interface IMailClaims
{
    /// <summary>Übernimmt eine wartende Nachricht und liefert das Ende der Übernahme; <c>null</c>, wenn sie nicht wartet oder gerade jemand anderem gehört.</summary>
    Task<DateTimeOffset?> TryClaimAsync(Guid mailId, CancellationToken ct);

    /// <summary>Ob eine noch wartende Nachricht gerade jemandem gehört.</summary>
    Task<bool> IsClaimedAsync(Guid mailId, CancellationToken ct);

    /// <summary>Ob die Nachricht noch auf die Verarbeitung wartet, gleich ob übernommen oder nicht.</summary>
    Task<bool> IsWaitingAsync(Guid mailId, CancellationToken ct);

    Task ReleaseAsync(Guid mailId, DateTimeOffset until);
}

internal sealed class MailClaims(AispaDbContext db, TimeProvider time) : IMailClaims
{
    /// <summary>So lange gehört eine Nachricht ihrem Bearbeiter; danach ist sie wieder frei, falls er hängt oder der Prozess endete.</summary>
    public static readonly TimeSpan Duration = TimeSpan.FromSeconds(75);

    /// <summary>So lange darf das Verarbeiten einer eingegangenen Mail dauern; knapp unter <see cref="Duration"/>.</summary>
    public static readonly TimeSpan WorkLimit = TimeSpan.FromSeconds(60);

    public async Task<DateTimeOffset?> TryClaimAsync(Guid mailId, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        // Ganze Millisekunden: PostgreSQL speichert gröber als .NET, und die Freigabe vergleicht den Wert.
        var until = now + Duration;
        until = until.AddTicks(-(until.Ticks % TimeSpan.TicksPerMillisecond));
        var claimed = await Waiting(mailId).Where(m => m.ClaimedUntil == null || m.ClaimedUntil <= now)
            .ExecuteUpdateAsync(u => u.SetProperty(m => m.ClaimedUntil, until), ct);
        return claimed == 1 ? until : null;
    }

    public Task<bool> IsClaimedAsync(Guid mailId, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        return Waiting(mailId).AnyAsync(m => m.ClaimedUntil > now, ct);
    }

    public Task<bool> IsWaitingAsync(Guid mailId, CancellationToken ct) => Waiting(mailId).AnyAsync(ct);

    // Ohne Abbruchmarke: Auch nach einem abgebrochenen Auftrag soll die Nachricht gleich wieder frei sein.
    public Task ReleaseAsync(Guid mailId, DateTimeOffset until) =>
        db.InboundMails.Where(m => m.Id == mailId && m.ClaimedUntil == until)
            .ExecuteUpdateAsync(u => u.SetProperty(m => m.ClaimedUntil, (DateTimeOffset?)null), CancellationToken.None);

    private IQueryable<InboundMail> Waiting(Guid mailId) => db.InboundMails
        .Where(m => m.Id == mailId && (m.Status == InboundMailStatus.Received || m.Status == InboundMailStatus.AwaitingAi));
}
