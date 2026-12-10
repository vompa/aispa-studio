using System.Globalization;
using System.Text;
using System.Text.Json;

namespace I18nMigrateCs;

/// <summary>Ein neuer Katalogeintrag (Felder wie in <c>i18n/de.json</c>).</summary>
internal sealed record CatalogEntry(string Key, string Text, string Note, bool Mandatory);

/// <summary>Liest den Katalog und hängt neue Einträge im Stil der Datei an, ein Eintrag je Zeile wie das AXAML-Skript.</summary>
internal static class Catalog
{
    public static Dictionary<string, string> ReadTexts(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetProperty("text").GetString() ?? "", StringComparer.Ordinal);
    }

    public static string Append(string json, IReadOnlyList<CatalogEntry> entries)
    {
        var old = json.TrimEnd();
        if (!old.EndsWith('}'))
        {
            throw new InvalidOperationException("Der Katalog endet nicht mit }.");
        }

        var lines = entries.Select(e =>
            $"  {Quote(e.Key)}: {{ \"text\": {Quote(e.Text)}, \"note\": {Quote(e.Note)}, \"area\": \"app\", \"mandatory\": {(e.Mandatory ? "true" : "false")} }}");
        return old[..^1].TrimEnd() + ",\n" + string.Join(",\n", lines) + "\n}\n";
    }

    /// <summary>Wie Pythons <c>json.dumps(…, ensure_ascii=False)</c>: nur Anführungszeichen, Backslash und Steuerzeichen werden maskiert.</summary>
    public static string Quote(string value)
    {
        var builder = new StringBuilder("\"");
        foreach (var c in value)
        {
            builder.Append(c switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",
                '\b' => "\\b",
                '\f' => "\\f",
                < ' ' => "\\u" + ((int)c).ToString("x4", CultureInfo.InvariantCulture),
                _ => c.ToString(),
            });
        }

        return builder.Append('"').ToString();
    }
}
