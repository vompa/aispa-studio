using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.Extensions.Options;

namespace AispaStudio.Api.MailIntake.Channels;

/// <summary>Queue: „Verbindung prüfen“ für eine WhatsApp-Verbindung.</summary>
public sealed record CheckWhatsAppAccount(Guid TenantId, Guid AccountId);

public static class WhatsAppAccountCheckHandler
{
    public static async Task Handle(CheckWhatsAppAccount message, IServiceScopeFactory scopes, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(message.TenantId);
        await scope.ServiceProvider.GetRequiredService<IWhatsAppAccountCheck>().RunAsync(message.AccountId, ct);
    }
}

/// <summary>Fragt beim Anbieter nach, ob die Zugänge gelten, und vermerkt das Ergebnis an der Verbindung.</summary>
internal interface IWhatsAppAccountCheck
{
    Task RunAsync(Guid accountId, CancellationToken ct);
}

internal sealed partial class WhatsAppAccountCheck(
    IWhatsAppAccountRepository accounts,
    WhatsAppAccountSecrets secrets,
    TenantContext tenants,
    IHttpClientFactory http,
    IOptions<MetaWhatsAppOptions> meta,
    IOptions<TwilioOptions> twilio,
    TimeProvider time,
    ILogger<WhatsAppAccountCheck> log) : IWhatsAppAccountCheck
{
    private const string Unreadable = "Die gespeicherten Zugangsdaten sind nicht lesbar. Bitte neu eingeben.";

    public async Task RunAsync(Guid accountId, CancellationToken ct)
    {
        if (await accounts.FindAsync(accountId, ct) is not { ProtectedAccessToken: { } protectedToken } account)
        {
            return;
        }

        string? error;
        try
        {
            var token = secrets.Unprotect(tenants.TenantId!.Value, account.Id, protectedToken);
            error = account.Provider == WhatsAppProvider.Meta
                ? await CheckMetaAsync(account, token, ct)
                : await CheckTwilioAsync(account, token, ct);
        }
        catch (CryptographicException)
        {
            error = Unreadable;
        }
        catch (TextProviderException ex)
        {
            LogRejected(log, account.Id, ex.Raw);
            error = ex.Message;
        }
        // Netz, Zeitgrenze, Unterbrecher, unlesbare Antwort: Der Text der Ausnahme gehört nicht an die Verbindung.
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            error = WhatsAppErrors.Unreachable(account.Provider);
        }

        await accounts.SetCheckResultAsync(account.Id, time.GetUtcNow(), error, ct);
    }

    private async Task<string?> CheckMetaAsync(WhatsAppAccount account, string token, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,
            new Uri(meta.Value.ApiBase, $"{Uri.EscapeDataString(account.PhoneNumberId!)}?fields=display_phone_number"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await http.CreateClient(MetaWhatsAppProvider.HttpClientName).SendAsync(request, ct);
        await WhatsAppErrors.EnsureSuccessAsync(account.Provider, response, ct);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        var number = body.TryGetProperty("display_phone_number", out var value) ? value.GetString() : null;
        return PhoneNumbers.Normalize(number ?? "") == account.PhoneNumber ? null : "Die Phone-Number-ID gehört zu einer anderen Nummer.";
    }

    private async Task<string?> CheckTwilioAsync(WhatsAppAccount account, string token, CancellationToken ct)
    {
        // Erst das Konto, dann: Gehört die Nummer dazu und ist sie für WhatsApp freigeschaltet?
        using var _ = await GetTwilioAsync(account, token,
            new Uri(twilio.Value.ApiBase, $"2010-04-01/Accounts/{Uri.EscapeDataString(account.AccountSid!)}.json"), ct);
        var next = new Uri(twilio.Value.MessagingBase, "v2/Channels/Senders?Channel=whatsapp&PageSize=100");
        while (next is not null)
        {
            using var response = await GetTwilioAsync(account, token, next, ct);
            var body = await response.Content.ReadFromJsonAsync<TwilioSenders>(ct);
            if (body?.Senders?.FirstOrDefault(s => s.SenderId == $"whatsapp:{account.PhoneNumber}") is { } sender)
            {
                return sender.Status?.StartsWith("ONLINE", StringComparison.Ordinal) == true
                    ? null
                    : "Die Nummer ist bei Twilio noch nicht für WhatsApp freigeschaltet. Den Stand in der Twilio-Konsole prüfen.";
            }

            // Die Zugänge gehen nur an den eingestellten Server.
            next = Uri.TryCreate(body?.Meta?.NextPageUrl, UriKind.Absolute, out var page) && page.Host == twilio.Value.MessagingBase.Host
                && page.Scheme == twilio.Value.MessagingBase.Scheme ? page : null;
        }

        return "Die Nummer ist in diesem Twilio-Konto kein WhatsApp-Absender. Nummer und Account SID prüfen.";
    }

    private async Task<HttpResponseMessage> GetTwilioAsync(WhatsAppAccount account, string token, Uri url, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"{account.AccountSid}:{token}")));
        var response = await http.CreateClient(TwilioProvider.HttpClientName).SendAsync(request, ct);
        await WhatsAppErrors.EnsureSuccessAsync(WhatsAppProvider.Twilio, response, ct);
        return response;
    }

    private sealed record TwilioSenders(
        [property: JsonPropertyName("senders")] List<TwilioSender>? Senders, [property: JsonPropertyName("meta")] TwilioPage? Meta);

    private sealed record TwilioSender(
        [property: JsonPropertyName("sender_id")] string? SenderId, [property: JsonPropertyName("status")] string? Status);

    private sealed record TwilioPage([property: JsonPropertyName("next_page_url")] string? NextPageUrl);

    [LoggerMessage(Level = LogLevel.Warning, Message = "WhatsApp-Verbindung {AccountId}: Prüfung abgelehnt: {Answer}")]
    private static partial void LogRejected(ILogger logger, Guid accountId, string answer);
}
