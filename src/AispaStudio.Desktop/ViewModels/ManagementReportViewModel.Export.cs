using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

// ---------- Export der Kennzahlen des Zeitraums (Export/Import, Aufgabe D) ----------
public sealed partial class ManagementReportViewModel
{
    private ExportViewModel? _export;

    /// <summary>
    /// Die Export-Einträge im Menü „Ausgabe“ (T-104): der ganze Bericht als Excel-Arbeitsmappe und als Word-Datei (mit dem KI-Kommentar, wenn der Reiter ihn zeigt)
    /// und die Kennzahlen des Zeitraums als CSV. Drucken, PDF und Mail stehen darüber im selben Menü (<see cref="Document"/>). Wer den Reiter sieht, darf exportieren;
    /// ob Beträge und Gäste dabei sind, entscheidet die API nach dem Recht. Fehlt ein Datum (Feld geleert), geht es leer mit und die API antwortet mit dem Hinweis zum Zeitraum.
    /// </summary>
    public ExportViewModel Export => _export ??= new ExportViewModel(Api,
    [
        ExportOption.For(ExportFormat.Xlsx, () => ExportPath("xlsx") + "&content=report" + AnalysisQuery(Analysis.AdoptedId) + BenchmarkQuery(WithBenchmark), T(TextKeys.Keys.Management.Report.ForLabel)),
        ExportOption.For(ExportFormat.Docx, () => ExportPath("docx") + (HasAiSummary ? "&ai=true" : "") + AnalysisQuery(Analysis.AdoptedId) + BenchmarkQuery(WithBenchmark), T(TextKeys.Keys.Management.Report.ForLabel2)),
        ExportOption.For(ExportFormat.Csv, () => ExportPath("csv"), T(TextKeys.Keys.Management.Report.ForLabel3)),
    ], translator: Translator)
    {
        Files = Files,
        Saved = text =>
        {
            ExportSaved = text;
            _savedPath = _export?.SavedPath;
            OnPropertyChanged(nameof(HasSavedPath));
        },
        Failed = text =>
        {
            ExportSaved = null;
            _savedPath = null;
            OnPropertyChanged(nameof(HasSavedPath));
            Error = text;
        },
    };

    /// <summary>„Gespeichert: Kennzahlen_2026-10-01_bis_2026-10-31.xlsx“, klein unter der Kopfzeile.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasExportSaved))]
    public partial string? ExportSaved { get; private set; }

    public bool HasExportSaved => !string.IsNullOrEmpty(ExportSaved);

    private string? _savedPath;

    /// <summary>„Ordner öffnen“ gibt es, wenn der Speicherdialog den Ort der Datei genannt hat.</summary>
    public bool HasSavedPath => HasExportSaved && _savedPath is not null;

    [RelayCommand]
    private void OpenFolder()
    {
        if (_savedPath is { } path)
        {
            FolderOpener.Reveal(path);
        }
    }

    private string ExportPath(string format) =>
        $"api/reports/locations/{Location?.Id}/management/export?from={(From is { } from ? ListExportOptions.Day(from) : "")}&until={(Until is { } until ? ListExportOptions.Day(until) : "")}&format={format}&compare={Comparison.Key}";
}
