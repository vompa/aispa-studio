using System.Net;
using AispaStudio.Contracts;
using Microsoft.Extensions.Options;

namespace AispaStudio.Api.MailIntake.Channels;

/// <summary>Kurznachricht an einen Gast. <c>To</c> ist eine Telefonnummer im Format E.164.</summary>
/// <param name="Template">
/// Nur WhatsApp: freigegebene Vorlage statt freiem Text (nötig außerhalb von 24 Stunden nach der letzten Nachricht des Gastes).
/// <c>Text</c> bleibt die lesbare Fassung fürs Log.
/// </param>
/// <param name="From">Absendernummer (E.164), z. B. die Nummer des Spas, an die der Gast geschrieben hat; leer: die konfigurierte.</param>
/// <param name="SenderId">Kennung des Absenders beim Anbieter, falls er sie statt der Nummer braucht (Meta: Phone-Number-ID).</param>
public sealed record OutgoingText(
    BookingChannel Channel, string To, string Text, TextTemplate? Template = null, string? From = null, string? SenderId = null);

/// <param name="Name">Meta: Name der Vorlage; Twilio: Content-SID (HX…).</param>
/// <param name="Parameters">Werte für {{1}}, {{2}} … in dieser Reihenfolge.</param>
public sealed record TextTemplate(string Name, string Language, IReadOnlyList<string> Parameters);

/// <summary>
/// Für eine Kurznachricht gibt es keinen Versandweg. Der Satz steht auch bei Absagen und Erinnerungen als Fehler im Protokoll.
/// </summary>
public sealed class TextChannelUnavailableException() : InvalidOperationException("Für diese Nachricht ist kein Versandweg eingerichtet.");

/// <summary>Versand von SMS und WhatsApp. Gesendet wird immer aus der Queue, nie im HTTP-Aufruf.</summary>
public interface ITextMessageSender
{
    Task SendAsync(OutgoingText message, CancellationToken ct);
}

/// <summary>Ein Anbieter für einen oder mehrere Kanäle (Twilio für SMS und WhatsApp, Meta für WhatsApp).</summary>
public interface ITextChannelProvider
{
    string Name { get; }

    Task SendAsync(OutgoingText message, CancellationToken ct);
}

/// <summary>Ein Anbieter, der auch mit den Zugängen der WhatsApp-Verbindung eines Spas senden kann.</summary>
internal interface IAccountChannelProvider : ITextChannelProvider
{
    Task SendAsync(OutgoingText message, WhatsAppCredentials credentials, CancellationToken ct);
}

/// <summary>
/// Abschnitt <c>TextChannels</c>: welcher Anbieter welchen Kanal bedient. Ohne Angabe werden Nachrichten nur ins Log
/// geschrieben (Entwicklung); im Betrieb scheitert der Versand (<see cref="TextChannelUnavailableException"/>).
/// </summary>
public sealed class TextChannelOptions
{
    public const string Section = "TextChannels";

    /// <summary>„Twilio“ oder leer.</summary>
    public string? SmsProvider { get; set; }

    /// <summary>„Twilio“, „Meta“ (WhatsApp Cloud API) oder leer.</summary>
    public string? WhatsAppProvider { get; set; }
}

/// <summary>
/// WhatsApp geht über die Verbindung des Spas, wenn es eine passende hat; sonst und für SMS über den je Kanal konfigurierten
/// Anbieter des Betreibers.
/// </summary>
internal sealed partial class TextMessageRouter(
    IEnumerable<ITextChannelProvider> providers,
    IOptions<TextChannelOptions> options,
    IHostEnvironment env,
    ILogger<TextMessageRouter> log,
    IWhatsAppCredentials whatsApp,
    IWhatsAppAccountRepository accounts,
    TimeProvider time) : ITextMessageSender
{
    public Task SendAsync(OutgoingText message, CancellationToken ct) =>
        message.Channel == BookingChannel.WhatsApp ? SendWhatsAppAsync(message, ct) : SendByServerAsync(message, ct);

    private async Task SendWhatsAppAsync(OutgoingText message, CancellationToken ct)
    {
        if (await whatsApp.ForSenderAsync(message.From, ct) is not { } credentials)
        {
            await SendByServerAsync(message, ct);
            return;
        }

        var name = credentials.Provider.ToString();
        var provider = providers.OfType<IAccountChannelProvider>().First(p => p.Name == name);
        string? error = null;
        var sent = false;
        try
        {
            await provider.SendAsync(message, credentials, ct);
            sent = true;
        }
        catch (TextProviderException ex)
        {
            LogRejected(log, credentials.AccountId, ex.Raw);
            // Ein Fehler, der nur diesen Gast betrifft, macht die Verbindung nicht zur Störung.
            error = ex.ConcernsGuestOnly ? null : ex.Message;
            throw;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // Netz und Zeitgrenze; alles andere steht mit Wortlaut im Log der Queue.
            error = ex is HttpRequestException or OperationCanceledException
                ? WhatsAppErrors.Unreachable(credentials.Provider)
                : WhatsAppErrors.Unsent(credentials.Provider);
            throw;
        }
        finally
        {
            if (error is not null || (sent && credentials.HasSendError))
            {
                await accounts.SetSendResultAsync(credentials.AccountId, error, time.GetUtcNow(), CancellationToken.None);
            }
        }
    }

    private async Task SendByServerAsync(OutgoingText message, CancellationToken ct)
    {
        var name = message.Channel == BookingChannel.WhatsApp ? options.Value.WhatsAppProvider : options.Value.SmsProvider;
        var provider = providers.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        if (provider is not null)
        {
            try
            {
                await provider.SendAsync(message, ct);
            }
            catch (TextProviderException ex)
            {
                LogServerRejected(log, provider.Name, ex.StatusCode, ex.Raw);
                throw;
            }

            return;
        }

        if (!env.IsDevelopment())
        {
            throw new TextChannelUnavailableException();
        }

        LogMessage(log, message.Channel, message.To, message.Text);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{Channel} an {To}:\n{Text}")]
    private static partial void LogMessage(ILogger logger, BookingChannel channel, string to, string text);

    [LoggerMessage(Level = LogLevel.Warning, Message = "WhatsApp-Verbindung {AccountId}: Versand abgelehnt: {Answer}")]
    private static partial void LogRejected(ILogger logger, Guid accountId, string answer);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Provider}: Versand abgelehnt ({Status}): {Answer}")]
    private static partial void LogServerRejected(ILogger logger, string provider, HttpStatusCode? status, string answer);
}
