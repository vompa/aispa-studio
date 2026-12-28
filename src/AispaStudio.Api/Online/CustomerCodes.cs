using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using AispaStudio.Api.Data;
using AispaStudio.Api.Mail;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.Tenancy;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace AispaStudio.Api.Online;

/// <summary>
/// Einmal-Codes des Kundenbereichs und die Mails dazu. Jeder Zweck zählt für sich: Ein Code für die Anmeldung bestätigt nichts anderes,
/// und fremde Anmeldeanfragen verbrauchen oder überholen keine Bestätigung.
/// </summary>
internal sealed class CustomerCodes(
    OnlineDbContext online,
    CustomerAccounts accounts,
    AispaDbContext db,
    IMessageBus bus,
    TenantContext tenants,
    SpaMailSender mails,
    IMailSender shared,
    TimeProvider time)
{
    public const string SignIn = "";
    public const string Link = "link";
    /// <summary>Code an die gespeicherte Adresse, bevor sie ersetzt wird.</summary>
    public const string CurrentAddress = "current:";
    /// <summary>Code an die neue Adresse; nur nach dem an die gespeicherte.</summary>
    public const string ContactAddress = "contact:";

    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    private const int MaxCodesPerWindow = 5;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    private const int MaxFailedAttempts = 5;

    /// <summary>Hängt nicht von der Adresse ab, damit die Antwort nichts über sie verrät.</summary>
    public async Task<bool> CanSendAsync(CancellationToken ct) =>
        await ViaSpaAsync(ct) ? await mails.CanDeliverAsync(ct) : SpaMailSender.CanDeliver(shared, []);

    // Codes und Kontomeldungen sind nicht an ein Spa gebunden: Bei mehreren Spas könnte sonst eines den Code eines fremden Gasts im
    // eigenen Postfach mitlesen.
    private async Task<bool> ViaSpaAsync(CancellationToken ct) => await OnlineTenant.SoleTenantAsync(db, ct) is not null;

    public async Task SendAsync(OutgoingMail mail, CancellationToken ct)
    {
        if (await ViaSpaAsync(ct))
        {
            await bus.PublishGuestMailAsync(tenants, mail);
        }
        else
        {
            await bus.PublishAsync(new SendMail(mail));
        }
    }

    /// <summary>Schickt einen Code an die Adresse; ist die Grenze je Adresse erreicht, geschieht still nichts.</summary>
    public async Task IssueAsync(string address, string purpose, Func<string, OutgoingMail> mail, CancellationToken ct)
    {
        var normalized = accounts.Normalize(address);
        var now = time.GetUtcNow();
        var windowStart = now - Window;
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        var entry = new SignInCode
        {
            NormalizedEmail = normalized,
            SentTo = address,
            Purpose = purpose,
            CodeHash = Hash(purpose, normalized, code),
            CreatedAt = now,
            ExpiresAt = now + Lifetime,
        };
        // Zählen und Anlegen nacheinander je Adresse und Zweck: sonst hielte die Grenze bei gleichzeitigen Anfragen nicht.
        var issued = await online.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await online.Database.BeginTransactionAsync(ct);
            var key = $"sign-in-code:{purpose}:{normalized}";
            await online.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", ct);
            if (await online.SignInCodes.CountAsync(
                c => c.NormalizedEmail == normalized && c.Purpose == purpose && c.CreatedAt > windowStart, ct) >= MaxCodesPerWindow)
            {
                return false;
            }

            online.SignInCodes.Add(entry);
            // Abgelaufene Codes räumt das nächste Ausstellen weg; was noch in die Drosselung zählt, bleibt.
            await online.SignInCodes.Where(c => c.ExpiresAt <= now && c.CreatedAt <= windowStart).ExecuteDeleteAsync(ct);
            await online.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return true;
        });
        if (issued)
        {
            await SendAsync(mail(code), ct);
        }
    }

    /// <summary>Löst den jüngsten Code der Adresse ein: höchstens fünf Versuche, jeder Code gilt einmal.</summary>
    /// <returns>Die Adresse, an die der eingelöste Code ging, sonst <c>null</c>.</returns>
    public async Task<string?> RedeemAsync(string address, string purpose, string? code, CancellationToken ct)
    {
        if (code is not { Length: 6 } || !code.All(char.IsAsciiDigit))
        {
            return null;
        }

        var normalized = accounts.Normalize(address);
        var now = time.GetUtcNow();
        // Nur der jüngste Code der Adresse zu diesem Zweck gilt: Ein älterer lebt nicht wieder auf, wenn der jüngste eingelöst oder verbraucht ist.
        var entry = await online.SignInCodes.AsNoTracking()
            .Where(c => c.NormalizedEmail == normalized && c.Purpose == purpose)
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new { c.Id, c.CodeHash, c.UsedAt, c.ExpiresAt, c.SentTo })
            .FirstOrDefaultAsync(ct);
        // Ohne Adresse ist der Code von vor einem Update und gilt wie ein falscher.
        if (entry is null || entry.UsedAt is not null || entry.ExpiresAt <= now || entry.SentTo.Length == 0)
        {
            return null;
        }

        // Der Versuch zählt vor dem Vergleich und in einer Anweisung: Gleichzeitige Anfragen prüfen zusammen höchstens fünf Codes.
        var open = online.SignInCodes.Where(c => c.Id == entry.Id && c.UsedAt == null);
        var reserved = await open.Where(c => c.FailedAttempts < MaxFailedAttempts)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.FailedAttempts, c => c.FailedAttempts + 1), ct);
        if (reserved == 0 || !CryptographicOperations.FixedTimeEquals(entry.CodeHash, Hash(purpose, normalized, code)))
        {
            return null;
        }

        // Nur eine von gleichzeitigen Anfragen löst den Code ein.
        return await open.ExecuteUpdateAsync(s => s.SetProperty(c => c.UsedAt, now), ct) != 0 ? entry.SentTo : null;
    }

    private static byte[] Hash(string purpose, string normalizedEmail, string code) =>
        SHA256.HashData(Encoding.UTF8.GetBytes($"{purpose}{normalizedEmail}:{code}"));
}
