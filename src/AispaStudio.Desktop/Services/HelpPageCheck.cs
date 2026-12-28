using System.Globalization;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.Services;

/// <summary>
/// Prüft die Hilfe-Seite eines Servers, bevor der eingebettete Browser sie lädt (Ä155): Antwortet dort etwas anderes als eine Seite
/// (404 der API, JSON, kein Server), steht ein Satz in der Hilfe statt der rohen Antwort.
/// </summary>
public static class HelpPageCheck
{
    /// <summary>Der Satz zum Problem; <c>null</c>, wenn die Adresse eine HTML-Seite liefert.</summary>
    public static async Task<string?> ProblemAsync(Uri page, HttpMessageHandler? handler = null, ITranslator? translator = null,
        CancellationToken cancellationToken = default)
    {
        var texts = translator ?? Translations.German;
        using var client = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        client.Timeout = TimeSpan.FromSeconds(5);
        try
        {
            using var response = await client.GetAsync(page, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return texts.Translate(TextKeys.Keys.Help.Page.NotDelivered,
                    new { server = page.Authority, status = ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture) });
            }

            return response.Content.Headers.ContentType?.MediaType is "text/html" ? null
                : texts.Translate(TextKeys.Keys.Help.Page.NoPage, new { server = page.Authority });
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return texts.Translate(TextKeys.Keys.Help.Page.Unreachable, new { server = page.Authority });
        }
    }
}
