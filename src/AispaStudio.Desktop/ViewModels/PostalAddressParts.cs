using System.Text.RegularExpressions;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Postanschrift in Einzelfeldern für die Eingabe (Rechnungsempfänger der Kassa); gesendet wird weiter ein Text mit Zeilen.
/// <see cref="Parse"/> zerlegt Freitext so gut es geht und verliert nie etwas: passt kein „PLZ Ort“, steht der ganze Text in „Straße“.
/// </summary>
public sealed partial record PostalAddressParts(string Extra, string Street, string PostalCode, string City, string Country)
{
    public static readonly PostalAddressParts Empty = new("", "", "", "", "");

    /// <summary>Zeilen der Anschrift: Zusatz, Straße, „PLZ Ort“, Land; leere Zeilen entfallen.</summary>
    public string ToText()
    {
        var cityLine = string.Join(' ', new[] { PostalCode.Trim(), City.Trim() }.Where(p => p.Length > 0));
        return string.Join('\n', new[] { Extra.Trim(), Street.Trim(), cityLine, Country.Trim() }.Where(l => l.Length > 0));
    }

    /// <summary>
    /// Freitext in Felder: letzte Zeile mit 4 bis 5 Ziffern und Text ist „PLZ Ort“, eine danach folgende Zeile ohne Ziffern das Land;
    /// die Zeile davor ist die Straße, davor der Zusatz. Ein Ländercode vor der PLZ („A-“, „D-“, „CH-“, „FL-“) wird ohne eigene Landzeile zum Ländernamen, ein unbekannter bleibt an der PLZ.
    /// Gibt <see cref="ToText"/> den Text nicht Zeile für Zeile wieder (etwa bei mehreren Zeilen vor der Straße), steht alles in der Straße.
    /// </summary>
    public static PostalAddressParts Parse(string? text)
    {
        var lines = Lines(text);
        if (lines.Count == 0)
        {
            return Empty;
        }

        var cityIndex = lines.FindLastIndex(l => PostalCity().IsMatch(l));
        if (cityIndex < 0 || cityIndex < lines.Count - 2 || (cityIndex == lines.Count - 2 && lines[^1].Any(char.IsDigit)))
        {
            return Whole(lines);
        }

        var match = PostalCity().Match(lines[cityIndex]);
        var prefix = match.Groups["prefix"].Value;
        var isKnownPrefix = CountryCodes.TryGetValue(prefix, out var code);
        var landLine = cityIndex < lines.Count - 1 ? lines[^1] : "";
        var before = lines.Take(cityIndex).ToList();
        var parts = new PostalAddressParts(
            string.Join(", ", before.Take(Math.Max(0, before.Count - 1))),
            before.Count > 0 ? before[^1] : "",
            prefix.Length > 0 && !isKnownPrefix ? $"{prefix}-{match.Groups["plz"].Value}" : match.Groups["plz"].Value,
            match.Groups["city"].Value,
            landLine);

        var expected = lines.ToList();
        expected[cityIndex] = $"{parts.PostalCode} {parts.City}";
        return Normalized(parts.ToText()) == Normalized(string.Join('\n', expected))
            ? parts with { Country = landLine.Length == 0 && isKnownPrefix ? CountryNames.NameOf(code) : landLine }
            : Whole(lines);
    }

    private static PostalAddressParts Whole(List<string> lines) => Empty with { Street = string.Join(", ", lines) };

    private static string Normalized(string text) => WhiteSpace().Replace(text, " ");

    private static readonly Dictionary<string, string> CountryCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["A"] = "AT",
        ["D"] = "DE",
        ["CH"] = "CH",
        ["FL"] = "LI",
    };

    private static List<string> Lines(string? text)
    {
        var lines = (text ?? "").Split(['\n', '\r'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
        return lines.Count == 1 ? [.. lines[0].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)] : lines;
    }

    [GeneratedRegex(@"^(?:(?<prefix>[A-Za-z]{1,2})-)?(?<plz>\d{4,5})\s+(?<city>\D.*)$")]
    private static partial Regex PostalCity();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhiteSpace();
}
