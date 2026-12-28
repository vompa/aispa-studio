using System.Buffers.Text;
using System.Security.Cryptography;
using AispaStudio.Api.Data;
using AispaStudio.Api.Online;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AispaStudio.Api.MailIntake.Channels;

/// <summary>Eine WhatsApp-Verbindung eines Spas (Meta oder Twilio). Zugänge liegen nur verschlüsselt in der Datenbank.</summary>
public sealed class WhatsAppAccount
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Name { get; set; }

    /// <summary>Standort für Anfragen, die keinen nennen.</summary>
    public Guid? LocationId { get; set; }

    public WhatsAppProvider Provider { get; set; }

    /// <summary>E.164; eindeutig über alle Spas, damit eine eingehende Nachricht genau einem Spa gehört.</summary>
    public required string PhoneNumber { get; set; }

    /// <summary>Nur Meta.</summary>
    public string? PhoneNumberId { get; set; }

    /// <summary>Nur Twilio.</summary>
    public string? AccountSid { get; set; }

    /// <summary>Meta: Zugangstoken; Twilio: Auth-Token.</summary>
    public string? ProtectedAccessToken { get; set; }

    /// <summary>Nur Meta.</summary>
    public string? ProtectedAppSecret { get; set; }

    /// <summary>Nur Meta: vom Programm erzeugt, das Spa trägt ihn beim Webhook ein.</summary>
    public string? ProtectedVerifyToken { get; set; }

    public bool Enabled { get; set; } = true;
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? LastCheckedAt { get; set; }
    public bool? LastCheckOk { get; set; }
    public string? LastError { get; set; }

    /// <summary>Wann zuletzt eine Nachricht eines Gasts angenommen wurde.</summary>
    public DateTimeOffset? LastReceivedAt { get; set; }

    /// <summary>Fester Satz zum letzten gescheiterten Versand; leer nach einem Erfolg.</summary>
    public string? LastSendError { get; set; }

    public DateTimeOffset? LastSendErrorAt { get; set; }

    /// <summary>Wann zuletzt ein Aufruf des Anbieters mit falscher Signatur abgewiesen wurde.</summary>
    public DateTimeOffset? LastRejectedAt { get; set; }
}

internal static class WhatsAppAccountModel
{
    public static void Configure(ModelBuilder builder) =>
        builder.Entity<WhatsAppAccount>(e =>
        {
            e.Property(a => a.Id).ValueGeneratedNever();
            e.Property(a => a.Name).HasMaxLength(80);
            e.HasOne<Location>().WithMany().HasForeignKey(a => a.LocationId).OnDelete(DeleteBehavior.SetNull);
            e.Property(a => a.Provider).HasConversion<string>().HasMaxLength(16);
            e.Property(a => a.PhoneNumber).HasMaxLength(16);
            e.HasIndex(a => a.PhoneNumber).IsUnique();
            e.Property(a => a.PhoneNumberId).HasMaxLength(100);
            e.Property(a => a.AccountSid).HasMaxLength(100);
            e.Property(a => a.ProtectedAccessToken).HasMaxLength(8000);
            e.Property(a => a.ProtectedAppSecret).HasMaxLength(8000);
            e.Property(a => a.ProtectedVerifyToken).HasMaxLength(500);
            e.Property(a => a.LastError).HasMaxLength(500);
            e.Property(a => a.LastSendError).HasMaxLength(500);
        });
}

/// <summary>Verschlüsselt die Zugänge einer WhatsApp-Verbindung, gebunden an Spa und Verbindung.</summary>
internal sealed class WhatsAppAccountSecrets(IDataProtectionProvider protection)
{
    private IDataProtector Protector(Guid tenantId, Guid accountId) =>
        protection.CreateProtector("AispaStudio.WhatsAppAccount.Secret", tenantId.ToString(), accountId.ToString());

    public string Protect(Guid tenantId, Guid accountId, string secret) => Protector(tenantId, accountId).Protect(secret);

    public string Unprotect(Guid tenantId, Guid accountId, string protectedSecret) => Protector(tenantId, accountId).Unprotect(protectedSecret);
}

/// <summary>WhatsApp-Verbindungen des aktuellen Spas in der Datenbank.</summary>
internal interface IWhatsAppAccountRepository
{
    Task<List<WhatsAppAccount>> AllByNameAsync(CancellationToken ct);

    Task<WhatsAppAccount?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>Für die Webhooks, ohne Mandantenfilter: Der Mandant ist ja gerade gesucht.</summary>
    Task<(Guid TenantId, WhatsAppAccount Account)?> FindAcrossSpasAsync(Guid id, CancellationToken ct);

    Task<WhatsAppAccount?> FindByNumberAsync(string phoneNumber, CancellationToken ct);

    /// <summary>Meta-Verbindung des aktuellen Spas zur Phone-Number-ID, eingeschaltete zuerst.</summary>
    Task<WhatsAppAccount?> FindByPhoneNumberIdAsync(string phoneNumberId, CancellationToken ct);

    /// <summary>Die älteste eingeschaltete Verbindung, mit Standort zuerst die älteste dieses Standorts.</summary>
    Task<WhatsAppAccount?> FindSenderAsync(Guid? locationId, CancellationToken ct);

    /// <summary>Ein Erfolg löscht auch den Sendefehler.</summary>
    Task SetCheckResultAsync(Guid id, DateTimeOffset checkedAt, string? error, CancellationToken ct);

    /// <summary>Ohne <paramref name="error"/> war der Versand erfolgreich.</summary>
    Task SetSendResultAsync(Guid id, string? error, DateTimeOffset at, CancellationToken ct);

    Task SetReceivedAsync(Guid id, DateTimeOffset at, CancellationToken ct);

    /// <summary>Ohne <paramref name="rejectedAt"/> passt die Signatur wieder.</summary>
    Task SetRejectedAsync(Guid id, DateTimeOffset? rejectedAt, CancellationToken ct);

    /// <summary>Ob irgendein Spa die Nummer schon verbunden hat oder sie einem anderen Spa zugeordnet ist.</summary>
    Task<bool> IsNumberTakenAsync(string phoneNumber, Guid exceptId, Guid tenantId, CancellationToken ct);

    Task<bool> HasLocationAsync(Guid locationId, CancellationToken ct);

    /// <summary>Ob ein anderes Spa die Nummer als eigene Verbindung führt.</summary>
    Task<bool> IsNumberConnectedElsewhereAsync(string phoneNumber, Guid tenantId, CancellationToken ct);

    /// <summary>false, wenn die Nummer gleichzeitig anderswo verbunden wurde.</summary>
    Task<bool> SaveAsync(WhatsAppAccount account, CancellationToken ct);

    Task<bool> SetEnabledAsync(Guid id, bool enabled, CancellationToken ct);

    Task<bool> DeleteAsync(Guid id, CancellationToken ct);
}

internal sealed class WhatsAppAccountRepository(AispaDbContext db) : IWhatsAppAccountRepository
{
    private const string UniqueViolation = "23505";

    public Task<List<WhatsAppAccount>> AllByNameAsync(CancellationToken ct) =>
        db.WhatsAppAccounts.AsNoTracking().OrderBy(a => a.Name).ThenBy(a => a.Id).ToListAsync(ct);

    public Task<WhatsAppAccount?> FindAsync(Guid id, CancellationToken ct) => db.WhatsAppAccounts.FirstOrDefaultAsync(a => a.Id == id, ct);

    public async Task<(Guid TenantId, WhatsAppAccount Account)?> FindAcrossSpasAsync(Guid id, CancellationToken ct)
    {
        var found = await db.WhatsAppAccounts.IgnoreQueryFilters().AsNoTracking().Where(a => a.Id == id)
            .Select(a => new { Account = a, TenantId = EF.Property<Guid>(a, TenantModel.Property) })
            .FirstOrDefaultAsync(ct);
        return found is null ? null : (found.TenantId, found.Account);
    }

    public Task<WhatsAppAccount?> FindByNumberAsync(string phoneNumber, CancellationToken ct) =>
        db.WhatsAppAccounts.AsNoTracking().FirstOrDefaultAsync(a => a.PhoneNumber == phoneNumber, ct);

    public Task<WhatsAppAccount?> FindByPhoneNumberIdAsync(string phoneNumberId, CancellationToken ct) =>
        db.WhatsAppAccounts.AsNoTracking().Where(a => a.Provider == WhatsAppProvider.Meta && a.PhoneNumberId == phoneNumberId)
            .OrderByDescending(a => a.Enabled).ThenBy(a => a.CreatedAt).ThenBy(a => a.Id)
            .FirstOrDefaultAsync(ct);

    public Task<WhatsAppAccount?> FindSenderAsync(Guid? locationId, CancellationToken ct) =>
        db.WhatsAppAccounts.AsNoTracking().Where(a => a.Enabled)
            .OrderByDescending(a => locationId != null && a.LocationId == locationId).ThenBy(a => a.CreatedAt).ThenBy(a => a.Id)
            .FirstOrDefaultAsync(ct);

    public Task SetCheckResultAsync(Guid id, DateTimeOffset checkedAt, string? error, CancellationToken ct) =>
        db.WhatsAppAccounts.Where(a => a.Id == id).ExecuteUpdateAsync(u => u
            .SetProperty(a => a.LastCheckedAt, checkedAt)
            .SetProperty(a => a.LastCheckOk, error == null)
            .SetProperty(a => a.LastError, error)
            .SetProperty(a => a.LastSendError, a => error == null ? null : a.LastSendError)
            .SetProperty(a => a.LastSendErrorAt, a => error == null ? null : a.LastSendErrorAt), ct);

    public Task SetSendResultAsync(Guid id, string? error, DateTimeOffset at, CancellationToken ct)
    {
        DateTimeOffset? errorAt = error is null ? null : at;
        return db.WhatsAppAccounts.Where(a => a.Id == id).ExecuteUpdateAsync(u => u
            .SetProperty(a => a.LastSendError, error)
            .SetProperty(a => a.LastSendErrorAt, errorAt), ct);
    }

    public Task SetReceivedAsync(Guid id, DateTimeOffset at, CancellationToken ct) =>
        db.WhatsAppAccounts.Where(a => a.Id == id).ExecuteUpdateAsync(u => u.SetProperty(a => a.LastReceivedAt, at), ct);

    public Task SetRejectedAsync(Guid id, DateTimeOffset? rejectedAt, CancellationToken ct) =>
        db.WhatsAppAccounts.Where(a => a.Id == id && (rejectedAt != null || a.LastRejectedAt != null))
            .ExecuteUpdateAsync(u => u.SetProperty(a => a.LastRejectedAt, rejectedAt), ct);

    public async Task<bool> IsNumberTakenAsync(string phoneNumber, Guid exceptId, Guid tenantId, CancellationToken ct) =>
        await db.WhatsAppAccounts.IgnoreQueryFilters().AnyAsync(a => a.Id != exceptId && a.PhoneNumber == phoneNumber, ct)
        || await db.IntakeRoutes.IgnoreQueryFilters().AnyAsync(r => r.Address == phoneNumber && r.Channel != BookingChannel.Email
            && EF.Property<Guid>(r, TenantModel.Property) != tenantId, ct);

    public Task<bool> HasLocationAsync(Guid locationId, CancellationToken ct) => db.Locations.AnyAsync(l => l.Id == locationId, ct);

    public Task<bool> IsNumberConnectedElsewhereAsync(string phoneNumber, Guid tenantId, CancellationToken ct) =>
        db.WhatsAppAccounts.IgnoreQueryFilters()
            .AnyAsync(a => a.PhoneNumber == phoneNumber && EF.Property<Guid>(a, TenantModel.Property) != tenantId, ct);

    public async Task<bool> SaveAsync(WhatsAppAccount account, CancellationToken ct)
    {
        if (db.Entry(account).State == EntityState.Detached)
        {
            db.WhatsAppAccounts.Add(account);
        }

        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: UniqueViolation })
        {
            // Die Nummer ist der einzige eindeutige Wert neben der Id.
            db.ChangeTracker.Clear();
            return false;
        }
    }

    public async Task<bool> SetEnabledAsync(Guid id, bool enabled, CancellationToken ct) =>
        await db.WhatsAppAccounts.Where(a => a.Id == id).ExecuteUpdateAsync(u => u.SetProperty(a => a.Enabled, enabled), ct) > 0;

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct) =>
        await db.WhatsAppAccounts.Where(a => a.Id == id).ExecuteDeleteAsync(ct) > 0;
}

/// <summary>Ergebnis des Speicherns: die Verbindung oder die Fehler; beides leer, wenn das Spa die Verbindung nicht hat.</summary>
internal sealed record WhatsAppAccountSaveResult(WhatsAppAccountDto? Account = null, Errors? Errors = null);

/// <summary>Was ein Webhook über seine Verbindung wissen muss, mit entschlüsselten Zugängen (nur im Speicher).</summary>
internal sealed record WhatsAppHookAccount(
    Guid Id, Guid TenantId, string PhoneNumber, string? PhoneNumberId, string WebhookUrl, string AccessToken, string? AppSecret,
    string? VerifyToken, bool Enabled)
{
    // Damit die Zugänge nie über ein Log nach außen gelangen.
    public override string ToString() => $"WhatsApp-Verbindung {Id}";
}

/// <summary>WhatsApp-Verbindungen des aktuellen Spas verwalten.</summary>
internal interface IWhatsAppAccountService
{
    Task<List<WhatsAppAccountDto>> ListAsync(CancellationToken ct);

    Task<WhatsAppAccountDto?> FindAsync(Guid id, CancellationToken ct);

    Task<WhatsAppAccountSaveResult> CreateAsync(WhatsAppAccountInput input, CancellationToken ct);

    Task<WhatsAppAccountSaveResult> UpdateAsync(Guid id, WhatsAppAccountInput input, CancellationToken ct);

    Task<bool> DeleteAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Für die Webhooks, über alle Spas; null, wenn es die Verbindung nicht gibt oder sie zum anderen Anbieter gehört.
    /// Auch eine ausgeschaltete nimmt an.
    /// </summary>
    Task<WhatsAppHookAccount?> FindForHookAsync(Guid id, WhatsAppProvider provider, CancellationToken ct);

    /// <summary>null, wenn das Spa die Verbindung nicht hat.</summary>
    Task<WhatsAppAccountDto?> SetEnabledAsync(Guid id, bool enabled, CancellationToken ct);
}

internal sealed class WhatsAppAccountService(
    IWhatsAppAccountRepository accounts,
    TenantContext tenants,
    WhatsAppAccountSecrets secrets,
    OnlinePortal portal,
    TimeProvider time) : IWhatsAppAccountService
{
    private const int MaxName = 80;
    private const int MaxId = 100;
    private const int MaxSecretLength = 4000;
    private const string NumberTaken = "Diese Nummer ist schon verbunden.";

    private Guid Tenant => tenants.TenantId!.Value;

    public async Task<List<WhatsAppAccountDto>> ListAsync(CancellationToken ct) =>
        [.. (await accounts.AllByNameAsync(ct)).Select(ToDto)];

    public async Task<WhatsAppAccountDto?> FindAsync(Guid id, CancellationToken ct) =>
        await accounts.FindAsync(id, ct) is { } account ? ToDto(account) : null;

    public Task<WhatsAppAccountSaveResult> CreateAsync(WhatsAppAccountInput input, CancellationToken ct) =>
        SaveAsync(new WhatsAppAccount { Name = "", PhoneNumber = "", CreatedAt = time.GetUtcNow() }, input, ct);

    public async Task<WhatsAppAccountSaveResult> UpdateAsync(Guid id, WhatsAppAccountInput input, CancellationToken ct) =>
        await accounts.FindAsync(id, ct) is { } account ? await SaveAsync(account, input, ct) : new WhatsAppAccountSaveResult();

    public Task<bool> DeleteAsync(Guid id, CancellationToken ct) => accounts.DeleteAsync(id, ct);

    public async Task<WhatsAppHookAccount?> FindForHookAsync(Guid id, WhatsAppProvider provider, CancellationToken ct)
    {
        if (await accounts.FindAcrossSpasAsync(id, ct) is not ({ } tenantId, { ProtectedAccessToken: { } token } account)
            || account.Provider != provider)
        {
            return null;
        }

        string? Open(string? value) => value is null ? null : secrets.Unprotect(tenantId, id, value);
        return new WhatsAppHookAccount(id, tenantId, account.PhoneNumber, account.PhoneNumberId, WebhookUrl(account),
            secrets.Unprotect(tenantId, id, token), Open(account.ProtectedAppSecret), Open(account.ProtectedVerifyToken),
            account.Enabled);
    }

    public async Task<WhatsAppAccountDto?> SetEnabledAsync(Guid id, bool enabled, CancellationToken ct) =>
        await accounts.SetEnabledAsync(id, enabled, ct) ? await FindAsync(id, ct) : null;

    private async Task<WhatsAppAccountSaveResult> SaveAsync(WhatsAppAccount account, WhatsAppAccountInput input, CancellationToken ct)
    {
        var sameProvider = account.Provider == input.Provider;
        var number = PhoneNumbers.Normalize(input.PhoneNumber ?? "");
        var errors = Validate(input, number,
            keepsAccessToken: sameProvider && account.ProtectedAccessToken is not null,
            keepsAppSecret: sameProvider && account.ProtectedAppSecret is not null);
        errors.Check(!await accounts.IsNumberTakenAsync(number, account.Id, Tenant, ct), nameof(input.PhoneNumber), NumberTaken);
        errors.Check(input.LocationId is not { } location || await accounts.HasLocationAsync(location, ct), nameof(input.LocationId),
            "Den Standort gibt es nicht.");
        if (errors.Any)
        {
            return new WhatsAppAccountSaveResult(Errors: errors);
        }

        Apply(account, input, number);
        if (!await accounts.SaveAsync(account, ct))
        {
            errors.Add(nameof(input.PhoneNumber), NumberTaken);
            return new WhatsAppAccountSaveResult(Errors: errors);
        }

        return new WhatsAppAccountSaveResult(ToDto(account));
    }

    private void Apply(WhatsAppAccount account, WhatsAppAccountInput input, string number)
    {
        var meta = input.Provider == WhatsAppProvider.Meta;
        if (account.Provider != input.Provider)
        {
            // Die Zugänge des alten Anbieters gelten beim neuen nicht.
            account.ProtectedAccessToken = null;
            account.ProtectedAppSecret = null;
            account.ProtectedVerifyToken = null;
        }

        account.Name = input.Name!.Trim();
        account.LocationId = input.LocationId;
        account.Provider = input.Provider;
        account.PhoneNumber = number;
        account.PhoneNumberId = meta ? input.PhoneNumberId!.Trim() : null;
        account.AccountSid = meta ? null : input.AccountSid!.Trim();
        if (!string.IsNullOrWhiteSpace(input.AccessToken))
        {
            account.ProtectedAccessToken = secrets.Protect(Tenant, account.Id, input.AccessToken.Trim());
        }

        if (meta && !string.IsNullOrWhiteSpace(input.AppSecret))
        {
            account.ProtectedAppSecret = secrets.Protect(Tenant, account.Id, input.AppSecret.Trim());
        }

        if (meta)
        {
            // Bleibt beim Ändern gleich, sonst passt der bei Meta eingetragene Webhook nicht mehr.
            account.ProtectedVerifyToken ??= secrets.Protect(Tenant, account.Id, Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32)));
        }

        // Das Ergebnis einer früheren Prüfung gilt für die alten Angaben.
        account.LastCheckedAt = null;
        account.LastCheckOk = null;
        account.LastError = null;
        account.LastSendError = null;
        account.LastSendErrorAt = null;
        account.LastRejectedAt = null;
    }

    private static Errors Validate(WhatsAppAccountInput input, string number, bool keepsAccessToken, bool keepsAppSecret)
    {
        var errors = new Errors();
        errors.Require(nameof(input.Name), input.Name);
        errors.Check(input.Name is null || input.Name.Trim().Length <= MaxName, nameof(input.Name), "Höchstens 80 Zeichen.");
        // E.164: „+“ und höchstens 15 Ziffern.
        // Ohne Landesvorwahl („0660 …“) passt die Nummer nicht zu der, die der Anbieter meldet.
        errors.Check(number.Length is > 4 and <= 16 && !number.StartsWith("+0", StringComparison.Ordinal), nameof(input.PhoneNumber),
            "Nummer mit Landesvorwahl, zum Beispiel +43 660 1234567.");
        if (input.Provider == WhatsAppProvider.Meta)
        {
            errors.Require(nameof(input.PhoneNumberId), input.PhoneNumberId);
            errors.Check(input.PhoneNumberId is null || input.PhoneNumberId.Trim().Length <= MaxId, nameof(input.PhoneNumberId),
                "Höchstens 100 Zeichen.");
            errors.Check(keepsAccessToken || !string.IsNullOrWhiteSpace(input.AccessToken), nameof(input.AccessToken), "Zugangstoken fehlt.");
            errors.Check(keepsAppSecret || !string.IsNullOrWhiteSpace(input.AppSecret), nameof(input.AppSecret), "App-Geheimnis fehlt.");
            errors.Check(input.AppSecret is null || input.AppSecret.Length <= MaxSecretLength, nameof(input.AppSecret), "Zu lang.");
        }
        else
        {
            errors.Require(nameof(input.AccountSid), input.AccountSid);
            errors.Check(input.AccountSid is null || input.AccountSid.Trim().Length <= MaxId, nameof(input.AccountSid), "Höchstens 100 Zeichen.");
            errors.Check(keepsAccessToken || !string.IsNullOrWhiteSpace(input.AccessToken), nameof(input.AccessToken), "Auth-Token fehlt.");
        }

        errors.Check(input.AccessToken is null || input.AccessToken.Length <= MaxSecretLength, nameof(input.AccessToken), "Zu lang.");
        return errors;
    }

    // Angezeigte Adresse und die, über die Twilios Signatur geprüft wird, müssen dieselbe sein.
    private string WebhookUrl(WhatsAppAccount a) =>
        portal.ApiUrl(a.Provider == WhatsAppProvider.Meta ? $"api/hooks/whatsapp/{a.Id}" : $"api/hooks/twilio/messages/{a.Id}");

    private WhatsAppAccountDto ToDto(WhatsAppAccount a)
    {
        // Ein Anbieter erreicht nur eine HTTPS-Adresse, die nicht auf diesen Rechner zeigt.
        var url = WebhookUrl(a);
        var isPublic = Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && !uri.IsLoopback;
        return new(a.Id, a.Name, a.LocationId, a.Provider, a.PhoneNumber, a.PhoneNumberId, a.AccountSid,
            a.ProtectedAccessToken is not null, a.ProtectedAppSecret is not null,
            isPublic ? url : null,
            a.ProtectedVerifyToken is null ? null : secrets.Unprotect(Tenant, a.Id, a.ProtectedVerifyToken),
            a.Enabled, a.LastCheckedAt, a.LastCheckOk, a.LastError,
            a.LastReceivedAt, a.LastSendError, a.LastSendErrorAt, a.LastRejectedAt, isPublic);
    }
}
