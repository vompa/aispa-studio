namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Deutscher Ländername zu einem ISO-Code mit zwei Buchstaben, aus einer festen Liste und unabhängig von der Sprache des Rechners.
/// Ein unbekannter, formal gültiger Code kommt in Großbuchstaben zurück (lieber ein sichtbarer Code als ein stilles Inland); nur null und leer ergeben einen leeren Text.
/// </summary>
public static class CountryNames
{
    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AT"] = "Österreich",
        ["DE"] = "Deutschland",
        ["CH"] = "Schweiz",
        ["LI"] = "Liechtenstein",
        ["IT"] = "Italien",
        ["SI"] = "Slowenien",
        ["HU"] = "Ungarn",
        ["SK"] = "Slowakei",
        ["CZ"] = "Tschechien",
        ["BE"] = "Belgien",
        ["BG"] = "Bulgarien",
        ["CY"] = "Zypern",
        ["DK"] = "Dänemark",
        ["EE"] = "Estland",
        ["ES"] = "Spanien",
        ["FI"] = "Finnland",
        ["FR"] = "Frankreich",
        ["GR"] = "Griechenland",
        ["HR"] = "Kroatien",
        ["IE"] = "Irland",
        ["LT"] = "Litauen",
        ["LU"] = "Luxemburg",
        ["LV"] = "Lettland",
        ["MT"] = "Malta",
        ["NL"] = "Niederlande",
        ["PL"] = "Polen",
        ["PT"] = "Portugal",
        ["RO"] = "Rumänien",
        ["SE"] = "Schweden",
    };

    public static string NameOf(string? code)
    {
        var trimmed = code?.Trim() ?? "";
        if (Names.TryGetValue(trimmed, out var name))
        {
            return name;
        }

        return trimmed.Length == 2 && trimmed.All(char.IsAsciiLetter) ? trimmed.ToUpperInvariant() : "";
    }
}
