using System.Globalization;
using System.Text.RegularExpressions;

namespace AispaStudio.Api.MailIntake.Assistant;

/// <summary>Text eines Absenders steht im Prompt zwischen <c>&lt;mail&gt;</c> bzw. <c>&lt;vorher&gt;</c> und dem Ende der Markierung.</summary>
internal static partial class PromptMarkers
{
    /// <summary>Nimmt den Markierungen im Text die spitze Klammer, damit er seinen Abschnitt nicht schließen und keinen vortäuschen kann.</summary>
    public static string? Neutralize(string? text) => text is null ? null : Marker().Replace(text, "‹");

    /// <summary>Bezugszeit einer Nachricht für „morgen“ oder „nächsten Dienstag“.</summary>
    public static string Arrival(DateTimeOffset receivedAt, string timeZone)
    {
        var local = TimeZoneInfo.ConvertTime(receivedAt, TimeZoneInfo.FindSystemTimeZoneById(timeZone));
        return string.Create(CultureInfo.InvariantCulture, $"Eingang der Mail (Ortszeit {timeZone}): {local:yyyy-MM-dd HH:mm}, {local:dddd}.");
    }

    // Adressen wie <mail@example.com> bleiben, wie sie sind.
    [GeneratedRegex(@"<(?=\s*(?:/\s*)?(?:mail|vorher)(?:[\s/>]|$))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Marker();
}
