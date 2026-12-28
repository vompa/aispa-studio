using System.Globalization;

namespace AispaStudio.Desktop.Localization;

/// <summary>
/// Schreibweise von Werten, die als Daten an den Server gehen (Pfad, Abfrageparameter, Schlüssel): immer ISO 8601, unabhängig von der Kultur des Threads
/// und von <see cref="DisplayFormats"/> (ADR 0112, Nachtrag vom 27.12.2026). Nichts davon liest eine Nutzerin.
/// </summary>
public static class WireFormat
{
    /// <summary>Tag als „2026-12-31“.</summary>
    public static string Date(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
