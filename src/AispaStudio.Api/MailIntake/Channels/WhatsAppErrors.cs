using System.Net;
using System.Text.Json;
using AispaStudio.Contracts;

namespace AispaStudio.Api.MailIntake.Channels;

/// <summary>
/// Ein Anbieter hat abgelehnt. <see cref="Exception.Message"/> ist ein fester Satz und darf gespeichert und gezeigt werden;
/// <see cref="Raw"/> ist die Antwort des Anbieters und gehört nur ins Log.
/// </summary>
internal sealed class TextProviderException(string message, HttpStatusCode status, string raw) : HttpRequestException(message, null, status)
{
    public string Raw { get; } = raw;

    /// <summary>Der Fehler betrifft nur diesen einen Gast (24-Stunden-Fenster), nicht die Verbindung.</summary>
    public bool ConcernsGuestOnly => Message == WhatsAppErrors.OutsideWindow;
}

/// <summary>Fehler von Meta und Twilio als wenige feste Sätze mit Ursache und Weg.</summary>
internal static class WhatsAppErrors
{
    private const int MaxRaw = 500;

    public static string Unreachable(WhatsAppProvider provider) => $"{provider} ist nicht erreichbar. Später erneut versuchen.";

    public static string Unsent(WhatsAppProvider provider) => $"Der Versand über {provider} ist gescheitert. Die Verbindung prüfen.";

    /// <summary>Wirft <see cref="TextProviderException"/>, wenn die Antwort kein Erfolg ist.</summary>
    public static async Task EnsureSuccessAsync(WhatsAppProvider provider, HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var raw = await response.Content.ReadAsStringAsync(ct);
        var (code, subcode) = Codes(provider, raw);
        throw new TextProviderException(Describe(provider, response.StatusCode, code, subcode), response.StatusCode,
            raw.Length > MaxRaw ? raw[..MaxRaw] : raw);
    }

    // Zuerst der Fehlercode des Anbieters, sonst der HTTP-Status.
    private static string Describe(WhatsAppProvider provider, HttpStatusCode status, int? code, int? subcode)
    {
        if (status is HttpStatusCode.TooManyRequests or >= HttpStatusCode.InternalServerError)
        {
            return Unreachable(provider);
        }

        return provider == WhatsAppProvider.Meta ? Meta(status, code, subcode) : Twilio(status, code);
    }

    private static string Meta(HttpStatusCode status, int? code, int? subcode) => (code, subcode, status) switch
    {
        (190, _, _) => TokenRejected,
        (133010, _, _) => "Die Nummer ist bei Meta nicht registriert. Die Registrierung im WhatsApp-Manager abschließen.",
        (131047, _, _) => OutsideWindow,
        (100, 33, _) or (_, _, HttpStatusCode.NotFound) => "Meta kennt die Phone-Number-ID nicht. Die ID prüfen.",
        (_, _, HttpStatusCode.Unauthorized) => TokenRejected,
        (_, _, HttpStatusCode.Forbidden) => "Dem Zugangstoken fehlt die Berechtigung für diese Nummer. Die Berechtigungen bei Meta prüfen.",
        _ => "Meta hat die Anfrage abgelehnt. Die Angaben prüfen.",
    };

    private static string Twilio(HttpStatusCode status, int? code) => (code, status) switch
    {
        (63007, _) => "Die Nummer ist bei Twilio kein WhatsApp-Absender. Den Absender in der Twilio-Konsole prüfen.",
        (63016, _) => OutsideWindow,
        (20003, _) or (_, HttpStatusCode.Unauthorized) or (_, HttpStatusCode.NotFound) =>
            "Twilio lehnt die Anmeldung ab. Account SID und Auth-Token prüfen.",
        _ => "Twilio hat die Anfrage abgelehnt. Die Angaben prüfen.",
    };

    private const string TokenRejected = "Meta lehnt das Zugangstoken ab. Neues Token eintragen.";

    internal const string OutsideWindow =
        "Die letzte Nachricht des Gasts ist älter als 24 Stunden. WhatsApp lässt dann nur eine freigegebene Vorlage zu.";

    // Meta: {"error":{"code":190,"error_subcode":33}}, Twilio: {"code":20003}.
    private static (int? Code, int? Subcode) Codes(WhatsAppProvider provider, string raw)
    {
        try
        {
            using var document = JsonDocument.Parse(raw);
            var error = document.RootElement;
            if (provider == WhatsAppProvider.Meta && !(error.ValueKind == JsonValueKind.Object && error.TryGetProperty("error", out error)))
            {
                return default;
            }

            return (Number(error, "code"), Number(error, "error_subcode"));
        }
        catch (JsonException)
        {
            return default;
        }
    }

    private static int? Number(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)
            ? number
            : null;
}
