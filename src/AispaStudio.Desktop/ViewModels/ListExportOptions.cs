using System.Globalization;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Gemeinsames der Export-Menüs von Kassa, Lager, Personal und Berichten (Export/Import, Aufgabe D): je Liste ein Eintrag „… (Excel)“ und „… (CSV)“,
/// Datum im Pfad als <c>yyyy-MM-dd</c> unabhängig von der Sprache der App.
/// </summary>
internal static class ListExportOptions
{
    /// <summary>Die beiden Einträge einer Liste; <paramref name="path"/> bekommt „xlsx“ bzw. „csv“ und wird beim Klick ausgewertet.</summary>
    public static IEnumerable<ExportOption> Pair(string label, Func<string, string> path, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        return
        [
            ExportOption.For(AispaStudio.Contracts.ExportFormat.Xlsx, () => path("xlsx"), texts.Translate(TextKeys.Keys.Export.List.Excel, new { label }), translator),
            ExportOption.For(AispaStudio.Contracts.ExportFormat.Csv, () => path("csv"), texts.Translate(TextKeys.Keys.Export.List.Csv, new { label }), translator),
        ];
    }

    public static string Day(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string Month(DateOnly date) => date.ToString("yyyy-MM", CultureInfo.InvariantCulture);
}
