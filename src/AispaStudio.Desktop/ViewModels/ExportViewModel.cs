using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Ein Eintrag im Menü „Exportieren“: Beschriftung, der API-Pfad mit den aktuellen Filtern der Liste (beim Klick ausgewertet) und der Dateityp des Speicherdialogs.</summary>
public sealed record ExportOption(string Label, Func<string> Path, string TypeName, IReadOnlyList<string> Patterns)
{
    /// <summary>
    /// Der Standard-Eintrag eines Formats: „Excel“, „CSV“, „Portal-CSV“, „vCard“, „Kalenderdatei (iCal)“. „Portal-CSV“ ohne Markennamen, weil keine Import-Vorlage eines
    /// Portals öffentlich belegt ist (PR-Protokoll, Aufgabe B).
    /// </summary>
    public static ExportOption For(ExportFormat format, Func<string> path, string? label = null, ITranslator? translator = null) => format switch
    {
        ExportFormat.Xlsx => new(label ?? "Excel", path, (translator ?? Translations.German).Translate(TextKeys.Keys.Export.File.ExcelType), ["*.xlsx"]),
        ExportFormat.Docx => new(label ?? "Word", path, (translator ?? Translations.German).Translate(TextKeys.Keys.Export.File.WordType), ["*.docx"]),
        ExportFormat.Portal => new(label ?? "Portal-CSV", path, (translator ?? Translations.German).Translate(TextKeys.Keys.Common.File.Csv), ["*.csv"]),
        ExportFormat.Vcf => new(label ?? "vCard", path, (translator ?? Translations.German).Translate(TextKeys.Keys.Export.File.VcardType), ["*.vcf"]),
        ExportFormat.Ics => new(label ?? (translator ?? Translations.German).Translate(TextKeys.Keys.Export.File.CalendarLabel), path, (translator ?? Translations.German).Translate(TextKeys.Keys.Export.File.CalendarType), ["*.ics"]),
        _ => new(label ?? "CSV", path, (translator ?? Translations.German).Translate(TextKeys.Keys.Common.File.Csv), ["*.csv"]),
    };

    public override string ToString() => Label;
}

/// <summary>
/// Der Knopf „Exportieren“ (Export/Import, Aufgabe A): holt die Datei vom Server (der rechnet Inhalt, Format und Dateinamen) und speichert sie Byte für Byte über den Dialog
/// des Fensters; danach „Gespeichert: Kunden_2026-11-09.xlsx“ als Meldung unten. Jede Liste gibt ihre Einträge mit den eigenen Filtern mit; ohne Recht legt die Seite kein Modell an.
/// </summary>
public sealed partial class ExportViewModel(IAispaApi api, IReadOnlyList<ExportOption> options, ITranslator? translator = null) : LocalizedViewModel(translator), ISavesFiles
{
    public IReadOnlyList<ExportOption> Options { get; } = options;

    public IFileSaver? Files { get; set; }

    /// <summary>Rückmeldung der Seite als Toast („Gespeichert: …“).</summary>
    public Action<string>? Saved { get; init; }

    /// <summary>Fehler als Hinweis der Seite (bleibt stehen, nennt Problem und Weg).</summary>
    public Action<string>? Failed { get; init; }

    /// <summary>Der Server gibt die Datei nicht frei (403). Ohne Angabe geht auch das an <see cref="Failed"/>.</summary>
    public Action? Denied { get; init; }

    /// <summary>Der Server lehnt die Anfrage ab (400, etwa wegen des Zeitraums). Ohne Angabe geht auch das an <see cref="Failed"/>.</summary>
    public Action<string>? Rejected { get; init; }

    /// <summary>Ort der zuletzt gespeicherten Datei, wenn der Speicherdialog ihn nennt (<see cref="IReportsSavedPath"/>); für „Ordner öffnen“. Gilt beim Aufruf von <see cref="Saved"/>.</summary>
    public string? SavedPath { get; private set; }

    /// <summary>Solange die Datei entsteht, ist der Knopf gesperrt und zeigt „Wird erstellt …“.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    public partial bool IsBusy { get; private set; }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private async Task ExportAsync(ExportOption option)
    {
        IsBusy = true;
        SavedPath = null;
        try
        {
            var result = await api.GetFileToConfirmAsync(option.Path()).ConfigureAwait(true);
            if (result.Status == HttpStatusCode.Forbidden && Denied is not null)
            {
                Denied();
                return;
            }

            if (result.Status == HttpStatusCode.BadRequest && result.Error is { } rejection && Rejected is not null)
            {
                Rejected(rejection);
                return;
            }

            if (result.Value is not { } file)
            {
                Failed?.Invoke(result.Error ?? T(TextKeys.Keys.Export.File.NotCreated));
                return;
            }

            var name = file.FileName ?? $"Export{option.Patterns[0][1..]}";
            if (Files is null)
            {
                Failed?.Invoke(T(TextKeys.Keys.Export.File.NotSaved));
                return;
            }

            if (await Files.SaveAsync(name, option.TypeName, option.Patterns, file.Content).ConfigureAwait(true))
            {
                SavedPath = (Files as IReportsSavedPath)?.LastSavedPath;
                Saved?.Invoke(T(TextKeys.Keys.Common.State.SavedFile, new { name = Files.SavedName(name) }));
                if (await api.ConfirmExportAsync(file).ConfigureAwait(true) is { } error)
                {
                    Failed?.Invoke(T(TextKeys.Keys.Export.File.NotLogged, new { error }));
                }
            }
        }
        catch (IOException)
        {
            Failed?.Invoke(T(TextKeys.Keys.Export.File.NotSaved));
        }
        catch (UnauthorizedAccessException)
        {
            Failed?.Invoke(T(TextKeys.Keys.Export.File.NotSaved));
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanExport(ExportOption? option) => !IsBusy && option is not null;
}
