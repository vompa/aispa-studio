using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Online;

/// <summary>Stellt die Zwischenstände der Anmeldung über Google oder Apple aus und entwertet sie, jeden höchstens einmal.</summary>
internal sealed class ExternalSignInTickets(OnlineDbContext online, TimeProvider time)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    private const string Item = "aispa.ticket";

    /// <summary>Legt einen Zwischenstand an und schreibt seine Zufallszahl in die Angaben des Cookies.</summary>
    public async Task IssueAsync(AuthenticationProperties properties, bool awaitsCode, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        await online.ExternalSignInTickets.Where(t => t.ExpiresAt <= now).ExecuteDeleteAsync(ct);
        var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        online.ExternalSignInTickets.Add(new ExternalSignInTicket
        {
            NonceHash = Hash(nonce),
            AwaitsCode = awaitsCode,
            // Ein Folge-Zwischenstand läuft mit dem Cookie ab, das er ersetzt.
            ExpiresAt = properties.ExpiresUtc ?? now + Lifetime,
        });
        await online.SaveChangesAsync(ct);
        properties.Items[Item] = nonce;
    }

    public Task<bool> IsAwaitingCodeAsync(AuthenticationProperties? properties, CancellationToken ct) =>
        Open(properties).AnyAsync(t => t.AwaitsCode, ct);

    /// <summary>Entwertet in einer Anweisung: Von gleichzeitigen Anfragen kommt nur eine durch.</summary>
    public async Task<bool> UseAsync(AuthenticationProperties? properties, bool awaitsCode, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        return await Open(properties).Where(t => t.AwaitsCode == awaitsCode)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, now), ct) != 0;
    }

    /// <summary>Der Gast ist auf anderem Weg angemeldet oder meldet sich ab: Der Zwischenstand gilt nicht mehr.</summary>
    public async Task DiscardAsync(AuthenticationProperties? properties, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        await Open(properties).ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, now), ct);
    }

    private IQueryable<ExternalSignInTicket> Open(AuthenticationProperties? properties)
    {
        var hash = properties?.Items.TryGetValue(Item, out var nonce) == true && nonce is not null ? Hash(nonce) : [];
        var now = time.GetUtcNow();
        return online.ExternalSignInTickets.Where(t => t.NonceHash == hash && t.UsedAt == null && t.ExpiresAt > now);
    }

    private static byte[] Hash(string nonce) => SHA256.HashData(Encoding.UTF8.GetBytes(nonce));
}
