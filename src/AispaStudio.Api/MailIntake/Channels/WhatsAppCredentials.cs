using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;

namespace AispaStudio.Api.MailIntake.Channels;

/// <summary>Zugänge für den Versand über eine WhatsApp-Verbindung, entschlüsselt (nur im Speicher).</summary>
internal sealed record WhatsAppCredentials(
    WhatsAppProvider Provider, string PhoneNumber, string? PhoneNumberId, string? AccountSid, string AccessToken,
    Guid AccountId, bool HasSendError)
{
    // Damit die Zugänge nie über ein Log nach außen gelangen.
    public override string ToString() => $"{Provider} {PhoneNumber}";
}

/// <summary>Womit das aktuelle Spa über WhatsApp sendet.</summary>
internal interface IWhatsAppCredentials
{
    /// <summary>
    /// Zugänge zur Absendernummer, ohne Nummer die der ältesten eingeschalteten Verbindung; null: Es sendet der Anbieter
    /// des Betreibers. Wirft <see cref="InvalidOperationException"/>, wenn die Verbindung zur Nummer ausgeschaltet ist.
    /// </summary>
    Task<WhatsAppCredentials?> ForSenderAsync(string? from, CancellationToken ct);

    /// <summary>
    /// Nummer für Nachrichten, die nicht antworten, mit Standort bevorzugt die dieses Standorts; null, wenn das Spa keine
    /// eingeschaltete Verbindung hat.
    /// </summary>
    Task<string?> SenderNumberAsync(Guid? locationId, CancellationToken ct);
}

internal sealed class WhatsAppCredentialsQuery(IWhatsAppAccountRepository accounts, WhatsAppAccountSecrets secrets, TenantContext tenants)
    : IWhatsAppCredentials
{
    public async Task<WhatsAppCredentials?> ForSenderAsync(string? from, CancellationToken ct)
    {
        // Ohne Mandant liefe die Suche über alle Spas.
        if (tenants.TenantId is not { } tenantId)
        {
            return null;
        }

        var account = string.IsNullOrEmpty(from)
            ? await accounts.FindSenderAsync(locationId: null, ct)
            : await accounts.FindByNumberAsync(from, ct);
        if (account is not { ProtectedAccessToken: { } token })
        {
            return null;
        }

        return account.Enabled
            ? new WhatsAppCredentials(account.Provider, account.PhoneNumber, account.PhoneNumberId, account.AccountSid,
                secrets.Unprotect(tenantId, account.Id, token), account.Id, account.LastSendError is not null)
            : throw new InvalidOperationException("Die WhatsApp-Verbindung ist ausgeschaltet.");
    }

    public async Task<string?> SenderNumberAsync(Guid? locationId, CancellationToken ct) =>
        (await accounts.FindSenderAsync(locationId, ct))?.PhoneNumber;
}
