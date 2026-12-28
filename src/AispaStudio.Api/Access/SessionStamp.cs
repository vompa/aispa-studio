using System.Security.Claims;
using AispaStudio.Api.Data;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Access;

/// <summary>
/// Ob der Sicherheitsstempel einer Sitzung noch der des Kontos ist. Geprüft wird bei jeder Anfrage (eine Abfrage über den Schlüssel),
/// nicht erst nach einer halben Stunde wie bei Identity: Nach einem neuen Anmeldelink, Passwort oder einer Sperre liest und schreibt
/// die alte Sitzung nichts mehr. Das Cookie bleibt stehen: Die späte Antwort eines alten Fensters soll kein frisches Cookie löschen.
/// </summary>
internal static class SessionStamp
{
    public static string? Of(ClaimsPrincipal principal) => principal.FindFirstValue(new ClaimsIdentityOptions().SecurityStampClaimType);

    public static async Task<bool> IsCurrentAsync(AispaDbContext db, ClaimsPrincipal principal, CancellationToken ct)
    {
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var stamp = Of(principal);
        return stamp is not null && await db.Users.AsNoTracking().AnyAsync(u => u.Id == userId && u.SecurityStamp == stamp, ct);
    }

    /// <summary>Beim Sperren: Laufende Anmeldungen und offene Einmal-Codes enden für immer, auch nach einem Freigeben.</summary>
    public static async Task EndSessionsAsync(AispaDbContext db, string userId, CancellationToken ct)
    {
        await db.Set<DeviceSignInCode>().Where(c => c.UserId == userId).ExecuteDeleteAsync(ct);
        await db.Users.Where(u => u.Id == userId)
            // Beide zusammen: Sonst schreibt ein gleichzeitiges Speichern der Person ihren alten Sicherheitsstempel zurück.
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.SecurityStamp, Guid.NewGuid().ToString())
                .SetProperty(u => u.ConcurrencyStamp, Guid.NewGuid().ToString()), ct);
    }

    /// <summary>
    /// Wer gesperrt, herabgestuft oder aus dem Team genommen wird, dessen offene Einladungen und Anmeldelinks gelten nicht mehr.
    /// </summary>
    public static Task<int> RevokeIssuedAsync(AispaDbContext db, string userId, DateTimeOffset now, CancellationToken ct) =>
        db.Invitations.Where(i => i.CreatedByUserId == userId && i.AcceptedAt == null && i.RevokedAt == null && i.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.RevokedAt, now), ct);

    /// <summary>Ein Cookie, das die Prüfung gleich abweist, wird nicht verlängert; gefragt wird nur, wenn eine Verlängerung anstünde.</summary>
    public static async Task DoNotRenewRejectedAsync(CookieSlidingExpirationContext context)
    {
        if (context.ShouldRenew)
        {
            await using var scope = context.HttpContext.RequestServices.CreateAsyncScope();
            context.ShouldRenew = await IsCurrentAsync(
                scope.ServiceProvider.GetRequiredService<AispaDbContext>(), context.Principal!, context.HttpContext.RequestAborted);
        }
    }

    /// <summary>Für das Cookie des Teams, anstelle der Prüfung von Identity, die bei Abweichung auch das Cookie löscht.</summary>
    public static async Task ValidateCookieAsync(CookieValidatePrincipalContext context)
    {
        // Eigener Bereich: Ein hier schon erzeugter DbContext der Anfrage kennte den Mandanten noch nicht.
        await using (var scope = context.HttpContext.RequestServices.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
            if (!await IsCurrentAsync(db, context.Principal!, context.HttpContext.RequestAborted))
            {
                context.RejectPrincipal();
                return;
            }
        }

        await SecurityStampValidator.ValidatePrincipalAsync(context);
    }

    /// <summary>
    /// Der eine Weg für Änderungen an Zugängen und Zugangsmitteln: eigene Transaktion, zuerst die Sperre je Spa (wenn angegeben), dann
    /// die Sperren der beteiligten Personen in fester Reihenfolge. Jeder Versuch beginnt mit leerem ChangeTracker; alles, was
    /// <paramref name="action"/> braucht, lädt sie selbst, sonst schreibt eine Wiederholung nichts. Festgeschrieben wird nur, wenn
    /// <paramref name="keep"/> das Ergebnis gelten lässt.
    /// </summary>
    public static Task<T> UnderLockAsync<T>(
        AispaDbContext db, Guid? spaId, IEnumerable<string> persons, Func<Task<T>> action, CancellationToken ct, Func<T, bool>? keep = null) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            if (spaId is { } spa)
            {
                await LockAsync(db, "spa:" + spa, ct);
            }

            foreach (var person in persons.Distinct().Order(StringComparer.Ordinal))
            {
                await LockAsync(db, person, ct);
            }

            var result = await action();
            if (keep?.Invoke(result) != false)
            {
                await transaction.CommitAsync(ct);
            }

            return result;
        });

    public static Task<T> UnderPersonLockAsync<T>(
        AispaDbContext db, string userId, Func<Task<T>> action, CancellationToken ct, Func<T, bool>? keep = null) =>
        UnderLockAsync(db, null, [userId], action, ct, keep);

    /// <summary>
    /// Ändern von Zugängen durch eine angemeldete Person: Sperre je Spa, der handelnden und der betroffenen Personen; danach wird der
    /// Zugang der handelnden Person neu gelesen. Ist er weg, fehlt das Recht oder gilt ihre Sitzung nicht mehr, kommt
    /// <paramref name="denied"/>.
    /// </summary>
    public static Task<T> UnderAccessLockAsync<T>(
        AispaDbContext db, Guid spaId, AccessService accessService, ClaimsPrincipal principal, AccessRight right, IEnumerable<string> persons,
        Func<UserAccess, Task<T>> action, T denied, CancellationToken ct, Func<T, bool>? keep = null) =>
        UnderLockAsync(db, spaId, [.. persons, principal.FindFirstValue(ClaimTypes.NameIdentifier)!], async () =>
        {
            accessService.Forget();
            var actor = await accessService.GetAsync(principal, ct);
            return actor is not null && actor.Has(right) && await IsCurrentAsync(db, principal, ct) ? await action(actor) : denied;
        }, ct, keep);

    /// <summary>Nimmt in der laufenden Transaktion die Sperre zu einem Konto oder, solange es noch keines gibt, zu einem Teammitglied.</summary>
    public static Task LockAsync(AispaDbContext db, string key, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"person:" + key}, 0))", ct);

    /// <summary>Legt aus einer Sitzung etwas an: nur, wenn ihr Stempel nach dem Nehmen der Sperre noch gilt, sonst <paramref name="stale"/>.</summary>
    public static Task<T> UnderSessionAsync<T>(AispaDbContext db, ClaimsPrincipal principal, Func<Task<T>> action, T stale, CancellationToken ct) =>
        UnderPersonLockAsync(db, principal.FindFirstValue(ClaimTypes.NameIdentifier)!,
            async () => await IsCurrentAsync(db, principal, ct) ? await action() : stale, ct);
}
