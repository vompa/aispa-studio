using System.Text.Json;

namespace AispaStudio.Desktop.Tests;

/// <summary>Liest die JSON-Zeilen der Protokolldateien eines Temp-Ordners.</summary>
internal static class LogEntries
{
    public static IReadOnlyList<JsonElement> Read(string directory, string pattern) =>
        !Directory.Exists(directory) ? [] : [.. Directory.GetFiles(directory, pattern).Order(StringComparer.Ordinal)
            .SelectMany(File.ReadAllLines).Select(line => JsonElement.Parse(line))];

    public static string Text(this JsonElement entry, string name) => entry.TryGetProperty(name, out var value) ? value.ToString() : "";
}
