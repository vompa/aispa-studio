using System.Text.Json;
using System.Text.RegularExpressions;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Oberflächentexte für Tests (ADR 0112): Tests holen den Wortlaut über den Schlüssel, und Quelltextprüfungen lesen das AXAML
/// mit dem deutschen Katalogtext an der Stelle jedes <c>{loc:T …}</c>.
/// </summary>
internal static partial class UiText
{
    private static readonly Lazy<IReadOnlyDictionary<string, string>> Catalog = new(ReadCatalog);

    /// <summary>Der deutsche Text zu einem Schlüssel, mit Platzhaltern und Mehrzahl über <paramref name="values"/>.</summary>
    public static string T(string key, object? values = null) => Translations.German.Translate(key, values);

    /// <summary>Meldung eines Datumsfelds: wie <see cref="KeyOrText"/>, mit dem Beispiel in der festen Schreibweise der Tests.</summary>
    public static string DateError(string value) =>
        value.Contains(':') && !value.Contains(' ') ? T(value, new { example = value == Controls.DateInputParser.YearMissingErrorKey ? "14.03.1985" : "21.10.2026" }) : value;

    /// <summary>Erwarteter Text aus Testdaten: ein Schlüssel (<c>namensraum:name</c>) oder schon der Wortlaut.</summary>
    public static string KeyOrText(string value) => value.Contains(':') && !value.Contains(' ') ? T(value) : value;

    /// <summary>Der Inhalt einer AXAML-Datei, wie er vor der Umstellung auf Schlüssel gelesen würde.</summary>
    public static string Axaml(string path) => WithGermanTexts(File.ReadAllText(path));

    /// <summary>Setzt für jedes <c>{loc:T …}</c> den deutschen Text in der Schreibweise eines Attributwerts ein; ein fehlender Schlüssel ist ein Fehler.</summary>
    public static string WithGermanTexts(string xaml) => CatalogReference().Replace(xaml, m => AsAttributeValue(Catalog.Value[m.Groups["key"].Value]));

    private static string AsAttributeValue(string text)
    {
        // Ein Wert, der mit „{“ beginnt, braucht in AXAML das Escape-Präfix, sonst gälte er als Bindung.
        var value = text.StartsWith('{') ? "{}" + text : text;
        return value.Replace("&", "&amp;", StringComparison.Ordinal).Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace("\"", "&quot;", StringComparison.Ordinal).Replace("\r", "&#13;", StringComparison.Ordinal)
            .Replace("\n", "&#10;", StringComparison.Ordinal).Replace("\t", "&#9;", StringComparison.Ordinal);
    }

    private static Dictionary<string, string> ReadCatalog()
    {
        using var catalog = JsonDocument.Parse(File.ReadAllText(Path.Combine(ArchitectureScan.RepoRoot, "i18n", "de.json")));
        return catalog.RootElement.EnumerateObject().ToDictionary(e => e.Name, e => e.Value.GetProperty("text").GetString()!, StringComparer.Ordinal);
    }

    [GeneratedRegex(@"\{loc:T\s+(?<key>[^}\s]+)\s*\}")]
    private static partial Regex CatalogReference();
}
