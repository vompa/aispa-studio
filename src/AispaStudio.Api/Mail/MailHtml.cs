using System.Net;
using System.Text.RegularExpressions;

namespace AispaStudio.Api.Mail;

/// <summary>HTML-Fassung einer Textmail mit dem Logo des Spas im Kopf (ADR 0120); das Bild hängt als eingebettete Anlage an der Mail, es gibt keine Adresse im Netz.</summary>
internal static partial class MailHtml
{
    /// <summary>Bei vorhandenem HTML steht das Logo davor; bei einer reinen Textmail entsteht das HTML aus dem Text (Zeilenumbrüche bleiben, Adressen werden Links).</summary>
    public static string WithLogo(string? html, string text, string contentId, string altText)
    {
        var header = $"<p style=\"margin:0 0 20px\"><img src=\"cid:{contentId}\" alt=\"{WebUtility.HtmlEncode(altText)}\" style=\"max-width:240px;height:auto;border:0\"></p>";
        if (html is not null)
        {
            return header + html;
        }

        var body = Link().Replace(WebUtility.HtmlEncode(text.ReplaceLineEndings("\n")), "<a href=\"$0\">$0</a>").Replace("\n", "<br>\n", StringComparison.Ordinal);
        return $"<!DOCTYPE html><html><body style=\"font-family:sans-serif;font-size:15px;line-height:1.5;color:#222\">{header}<div>{body}</div></body></html>";
    }

    [GeneratedRegex(@"https?://[^\s<]*[^\s<.,;:!?)]")]
    private static partial Regex Link();
}
