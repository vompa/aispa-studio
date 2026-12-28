using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Dialog „Lagerartikel importieren“ (Export/Import, Aufgabe E): Vorlage speichern, Datei wählen, prüfen, importieren, Ergebnisdatei speichern. Die API hält nichts zwischen den Schritten;
/// jeder Aufruf schickt die Datei neu mit. „Importieren“ gibt es erst nach einem Prüfen ohne Fehler, die Vorschau ist die Bestätigung. Nach dem Import bleibt der Dialog mit dem Ergebnis offen;
/// <see cref="IsDone"/> sagt der Maske beim Schließen, dass sie neu laden muss.
/// </summary>
public sealed partial class StockItemImportViewModel : ConfirmDialogViewModel
{
    public const long MaxBytes = 10L * 1024 * 1024;

    private static readonly string[] FilePatterns = ["*.xlsx", "*.csv"];
    private static readonly string[] Extensions = [".xlsx", ".csv"];

    private readonly IAispaApi _api;
    private readonly IFilePicker? _picker;
    private readonly Func<IFileSaver?> _saver;
    private readonly Guid _locationId;
    private readonly ITranslator _translator;
    private byte[] _bytes = [];
    private string _fileName = "";
    private byte[]? _resultFile;

    public StockItemImportViewModel(IAispaApi api, IFilePicker? picker, Func<IFileSaver?> saver, Guid locationId, string locationName, Action<ConfirmResult> answer, ITranslator? translator = null)
        : base(RequestFor(translator ?? Translations.German), answer)
    {
        _api = api;
        _picker = picker;
        _saver = saver;
        _locationId = locationId;
        _translator = translator ?? Translations.German;
        LocationText = T(TextKeys.Keys.Stock.ItemImport.Location, new { location = locationName });
    }

    private static ConfirmRequest RequestFor(ITranslator translator) => new(translator.Translate(TextKeys.Keys.Stock.ItemImport.Title), translator.Translate(TextKeys.Keys.Stock.ItemImport.Message),
        translator.Translate(TextKeys.Keys.Stock.ItemImport.Confirm), IsDestructive: false, CancelText: translator.Translate(TextKeys.Keys.Stock.ItemImport.Close));

    /// <summary>„Anfangsbestände werden in Hauptlager gebucht.“</summary>
    public string LocationText { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFile))]
    [NotifyCanExecuteChangedFor(nameof(CheckCommand))]
    public partial string? FileName { get; private set; }

    /// <summary>Fehler am Feld „Datei“ (nicht lesbar, falsche Endung, zu groß).</summary>
    [ObservableProperty]
    public partial string? FileError { get; private set; }

    /// <summary>Fehler der API („Diese Datei wurde schon importiert.“); bleibt stehen, nennt Problem und Weg.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    public partial bool AllowDuplicateNames { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPreview), nameof(CanRun))]
    [NotifyCanExecuteChangedFor(nameof(ImportCommand))]
    public partial StockImportPreview? Preview { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDone), nameof(CanRun))]
    [NotifyCanExecuteChangedFor(nameof(ImportCommand), nameof(CheckCommand), nameof(SaveResultCommand))]
    public partial string? ResultText { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSaved))]
    public partial string? SavedText { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTemplateSaved))]
    public partial string? TemplateSavedText { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ChooseFileCommand), nameof(SaveTemplateCommand), nameof(CheckCommand), nameof(ImportCommand), nameof(SaveResultCommand), nameof(CancelCommand))]
    public partial bool IsBusy { get; private set; }

    public IReadOnlyList<ImportCounter> Counters { get; private set; } = [];

    public IReadOnlyList<string> Warnings { get; private set; } = [];

    public IReadOnlyList<ImportProblemLine> Problems { get; private set; } = [];

    public IReadOnlyList<ImportSampleLine> SampleLines { get; private set; } = [];

    public bool HasFile => FileName is not null;

    public bool HasError => Error is not null;

    public bool HasPreview => Preview is not null;

    public bool HasSaved => SavedText is not null;

    public bool HasTemplateSaved => TemplateSavedText is not null;

    /// <summary>Der echte Import ist gelaufen: die Maske lädt beim Schließen neu.</summary>
    public bool IsDone => ResultText is not null;

    /// <summary>Die Vorschau ist da und ohne Fehler: erst dann gilt „Importieren“.</summary>
    public bool CanRun => Preview is { Invalid: 0, Errors.Count: 0 } && !IsDone;

    /// <summary>Solange ein Aufruf läuft, lässt sich der Dialog nicht schließen.</summary>
    protected override bool CanCancel() => !IsBusy;

    partial void OnAllowDuplicateNamesChanged(bool value) => ClearPreview();

    // ---------- Vorlage ----------

    private bool CanTemplate() => !IsBusy;

    /// <summary>„Vorlage speichern“: die Kopfzeile des Artikelstamms mit einer Beispielzeile als Excel-Datei, an einem Ort nach Wahl.</summary>
    [RelayCommand(CanExecute = nameof(CanTemplate))]
    private async Task SaveTemplateAsync()
    {
        Error = null;
        TemplateSavedText = null;
        IsBusy = true;
        try
        {
            var result = await _api.GetFileToConfirmAsync("api/stock/items/export?format=xlsx&template=true").ConfigureAwait(true);
            if (result.Value is not { } file)
            {
                Error = result.Error ?? T(TextKeys.Keys.Stock.ItemImport.TemplateFailed);
                return;
            }

            TemplateSavedText = await SaveAsync(file, T(TextKeys.Keys.Stock.ItemImport.TemplateName)).ConfigureAwait(true);
            if (TemplateSavedText is not null && await _api.ConfirmExportAsync(file).ConfigureAwait(true) is { } error)
            {
                Error = T(TextKeys.Keys.Export.File.NotLogged, new { error });
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    // ---------- Datei wählen ----------

    private bool CanChoose() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanChoose))]
    private async Task ChooseFileAsync()
    {
        FileError = null;
        if (_picker is null)
        {
            FileError = T(TextKeys.Keys.Stock.ItemImport.NoPicker);
            return;
        }

        PickedBytes? picked;
        try
        {
            picked = await _picker.PickFileAsync(T(TextKeys.Keys.Stock.ItemImport.PickTitle), T(TextKeys.Keys.Stock.ItemImport.PickType), FilePatterns, MaxBytes).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            FileError = T(TextKeys.Keys.Stock.ItemImport.ReadFailed);
            return;
        }

        if (picked is null)
        {
            return;
        }

        FileName = picked.Name;
        ClearPreview();
        ResultText = null;
        SavedText = null;
        _resultFile = null;
        Error = null;
        if (FileProblem(picked) is { } problem)
        {
            FileError = T(problem);
            _bytes = [];
            CheckCommand.NotifyCanExecuteChanged();
            return;
        }

        _bytes = picked.Content;
        _fileName = picked.Name;

        // _bytes ist ein Feld: ohne diese Meldung bliebe „Prüfen“ grau, weil FileName den Knopf schon vor dem Inhalt neu angemeldet hat (Handtest T-312).
        CheckCommand.NotifyCanExecuteChanged();
    }

    private static string? FileProblem(PickedBytes file) => file switch
    {
        _ when !Extensions.Contains(Path.GetExtension(file.Name), StringComparer.OrdinalIgnoreCase) => TextKeys.Keys.Stock.ItemImport.UnsupportedFile,
        { Size: > MaxBytes } => TextKeys.Keys.Stock.ItemImport.TooBig,
        { Content.Length: 0 } => TextKeys.Keys.Stock.ItemImport.EmptyFile,
        _ => null,
    };

    // ---------- Prüfen ----------

    private bool CanCheck() => !IsBusy && _bytes.Length > 0 && !IsDone;

    /// <summary>„Prüfen“: die Vorschau der API; ändert nichts.</summary>
    [RelayCommand(CanExecute = nameof(CanCheck))]
    private async Task CheckAsync()
    {
        Error = null;
        ClearPreview();
        IsBusy = true;
        try
        {
            using var form = Form(dryRun: null);
            var result = await _api.PostAsync<StockImportPreview>("api/stock/items/import/preview", form).ConfigureAwait(true);
            if (result.Value is not { } preview)
            {
                Error = result.Error ?? T(TextKeys.Keys.Stock.ItemImport.NotChecked);
                return;
            }

            ShowPreview(preview);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ShowPreview(StockImportPreview preview)
    {
        Counters =
        [
            new ImportCounter(T(TextKeys.Keys.Stock.ItemImport.Status.New), Number(preview.New)),
            new ImportCounter(T(TextKeys.Keys.Stock.ItemImport.Status.Update), Number(preview.Updated)),
            new ImportCounter(T(TextKeys.Keys.Stock.ItemImport.Status.Unchanged), Number(preview.Unchanged)),
            new ImportCounter(T(TextKeys.Keys.Stock.ItemImport.Status.Invalid), Number(preview.Invalid)),
            new ImportCounter(T(TextKeys.Keys.Stock.ItemImport.Status.Opening), Number(preview.OpeningStocks)),
        ];
        Warnings = preview.Warnings;
        Problems = [.. preview.Errors.Select(ProblemLine)];
        SampleLines = [.. preview.Sample.Select(SampleLine)];
        RaiseLists();
        Preview = preview;
    }

    private ImportProblemLine ProblemLine(StockImportProblem problem) => new(
        T(TextKeys.Keys.Stock.ItemImport.Problem.Title, new { row = problem.Row, column = problem.Column }),
        string.IsNullOrEmpty(problem.Value)
            ? problem.Reason
            : T(TextKeys.Keys.Stock.ItemImport.Problem.Detail, new { value = problem.Value, reason = problem.Reason }));

    private ImportSampleLine SampleLine(StockImportRowPreview row) => new(
        T(row.Status switch
        {
            StockImportRowStatus.New => TextKeys.Keys.Stock.ItemImport.Status.New,
            StockImportRowStatus.Update => TextKeys.Keys.Stock.ItemImport.Status.Update,
            StockImportRowStatus.Unchanged => TextKeys.Keys.Stock.ItemImport.Status.Unchanged,
            _ => TextKeys.Keys.Stock.ItemImport.Status.Invalid,
        }),
        row.Name,
        string.Join(" · ", new[] { T(TextKeys.Keys.Stock.ItemImport.Problem.Row, new { row = row.Row }), row.Code, row.Reason }.Where(v => !string.IsNullOrWhiteSpace(v))));

    private void ClearPreview()
    {
        if (Preview is null && Counters.Count == 0)
        {
            return;
        }

        Counters = [];
        Warnings = [];
        Problems = [];
        SampleLines = [];
        RaiseLists();
        Preview = null;
    }

    private void RaiseLists()
    {
        OnPropertyChanged(nameof(Counters));
        OnPropertyChanged(nameof(Warnings));
        OnPropertyChanged(nameof(Problems));
        OnPropertyChanged(nameof(SampleLines));
    }

    // ---------- Importieren ----------

    private bool CanImportNow() => !IsBusy && CanRun;

    /// <summary>„Importieren“: derselbe Aufruf wie die Vorschau mit <c>dryRun=false</c>; die Vorschau war die Bestätigung.</summary>
    [RelayCommand(CanExecute = nameof(CanImportNow))]
    private async Task ImportAsync()
    {
        Error = null;
        IsBusy = true;
        try
        {
            using var form = Form(dryRun: false);
            var result = await _api.PostAsync<StockImportResult>("api/stock/items/import", form).ConfigureAwait(true);
            if (result.Value is not { } import)
            {
                Error = result.Error ?? T(TextKeys.Keys.Stock.ItemImport.Failed);
                return;
            }

            if (!import.Applied)
            {
                Error = T(TextKeys.Keys.Stock.ItemImport.NotApplied);
                return;
            }

            _resultFile = import.ResultFile;
            ResultText = OutcomeText(import);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>„12 neu, 3 geändert, 5 unverändert; 12 Codes vergeben“, mit Anfangsbeständen dazu „; 4 Anfangsbestände gebucht“.</summary>
    private string OutcomeText(StockImportResult result)
    {
        var text = T(TextKeys.Keys.Stock.ItemImport.Result.Counts, new { @new = result.New, updated = result.Updated, unchanged = result.Unchanged })
            + "; " + T(TextKeys.Keys.Stock.ItemImport.Result.Codes, new { count = result.AssignedCodes.Count });
        return result.OpeningBooked > 0 ? text + "; " + T(TextKeys.Keys.Stock.ItemImport.Result.Opening, new { count = result.OpeningBooked }) : text;
    }

    // ---------- Ergebnisdatei ----------

    private bool CanSaveResult() => !IsBusy && IsDone && _resultFile is not null;

    /// <summary>„Ergebnisdatei speichern“: die Datei, die der Lauf mitgeliefert hat, eine Zeile je Datenzeile mit Status, vergebenem Code und Meldung.</summary>
    [RelayCommand(CanExecute = nameof(CanSaveResult))]
    private async Task SaveResultAsync()
    {
        Error = null;
        SavedText = null;
        IsBusy = true;
        try
        {
            var name = T(TextKeys.Keys.Stock.ItemImport.ResultName);
            SavedText = await SaveAsync(new ApiFile(_resultFile!, name), name).ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    // „Gespeichert: …“ oder null, wenn der Speicherdialog abgebrochen wurde; ein Fehler beim Schreiben steht in Error.
    private async Task<string?> SaveAsync(ApiFile file, string fallbackName)
    {
        var name = file.FileName ?? fallbackName;
        if (_saver() is not { } saver)
        {
            Error = T(TextKeys.Keys.Stock.ItemImport.NotSaved);
            return null;
        }

        try
        {
            return await saver.SaveAsync(name, T(TextKeys.Keys.Stock.ItemImport.SaveType), ["*.xlsx"], file.Content).ConfigureAwait(true)
                ? T(TextKeys.Keys.Stock.ItemImport.Saved, new { name = saver.SavedName(name) })
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Error = T(TextKeys.Keys.Stock.ItemImport.NotSaved);
            return null;
        }
    }

    // ---------- Formular ----------

    /// <summary>Die Felder, die die API erwartet: <c>file</c>, <c>locationId</c>, <c>allowDuplicateNames</c> und beim Import <c>dryRun</c>.</summary>
    private MultipartFormDataContent Form(bool? dryRun)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(_bytes);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "file", _fileName);
        form.Add(new StringContent(_locationId.ToString()), "locationId");
        form.Add(new StringContent(AllowDuplicateNames ? "true" : "false"), "allowDuplicateNames");
        if (dryRun is { } value)
        {
            form.Add(new StringContent(value ? "true" : "false"), "dryRun");
        }

        return form;
    }

    private static string Number(int value) => value.ToString("N0", CultureInfo.CurrentCulture);

    private string T(string key, object? values = null) => _translator.Translate(key, values);
}
