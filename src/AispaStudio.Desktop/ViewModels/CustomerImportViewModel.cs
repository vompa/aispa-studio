using System.Collections.ObjectModel;
using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Die vier Schritte des Kunden-Imports (Export/Import, Aufgabe E).</summary>
public enum CustomerImportStep
{
    File,
    Mapping,
    Review,
    Run,
}

/// <summary>Ein Feld des Gastes in der Auswahl rechts neben einer Spalte; <c>Field = null</c> heißt „nicht importieren“.</summary>
public sealed record ImportFieldChoice(CustomerImportField? Field, string Label)
{
    public static IReadOnlyList<ImportFieldChoice> All(ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        return
        [
            new(null, texts.Translate(TextKeys.Keys.Customers.Import.Field.Skip)),
            new(CustomerImportField.FirstName, texts.Translate(TextKeys.Keys.Customers.Import.Field.FirstName)),
            new(CustomerImportField.LastName, texts.Translate(TextKeys.Keys.Customers.Import.Field.LastName)),
            new(CustomerImportField.Email, texts.Translate(TextKeys.Keys.Customers.Import.Field.Email)),
            new(CustomerImportField.Phone, texts.Translate(TextKeys.Keys.Customers.Import.Field.Phone)),
            new(CustomerImportField.BirthDate, texts.Translate(TextKeys.Keys.Customers.Import.Field.BirthDate)),
            new(CustomerImportField.Salutation, texts.Translate(TextKeys.Keys.Customers.Import.Field.Salutation)),
            new(CustomerImportField.Street, texts.Translate(TextKeys.Keys.Customers.Import.Field.Street)),
            new(CustomerImportField.PostalCode, texts.Translate(TextKeys.Keys.Customers.Import.Field.PostalCode)),
            new(CustomerImportField.City, texts.Translate(TextKeys.Keys.Customers.Import.Field.City)),
            new(CustomerImportField.Country, texts.Translate(TextKeys.Keys.Customers.Import.Field.Country)),
            new(CustomerImportField.MarketingConsent, texts.Translate(TextKeys.Keys.Customers.Import.Field.MarketingConsent)),
        ];
    }

    public static ImportFieldChoice For(CustomerImportField? field, ITranslator? translator = null) => All(translator).First(c => c.Field == field);

    public override string ToString() => Label;
}

/// <summary>Das Datumsformat der Datei in der Auswahl von Schritt 2.</summary>
public sealed record ImportDateFormatChoice(ImportDateFormat Format, string Label)
{
    public static IReadOnlyList<ImportDateFormatChoice> All(ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        return
        [
            new(ImportDateFormat.Auto, texts.Translate(TextKeys.Keys.Customers.Import.DateFormat.Auto)),
            new(ImportDateFormat.DayMonthYear, texts.Translate(TextKeys.Keys.Customers.Import.DateFormat.DayMonthYear)),
            new(ImportDateFormat.YearMonthDay, texts.Translate(TextKeys.Keys.Customers.Import.DateFormat.YearMonthDay)),
            new(ImportDateFormat.MonthDayYear, texts.Translate(TextKeys.Keys.Customers.Import.DateFormat.MonthDayYear)),
        ];
    }

    public static ImportDateFormatChoice For(ImportDateFormat format, ITranslator? translator = null) => All(translator).First(c => c.Format == format);

    public override string ToString() => Label;
}

/// <summary>Eine Spalte der Datei in Schritt 2: Kopf und Beispielwerte links, das gewählte Feld von AISPA rechts.</summary>
public sealed partial class ImportColumnRow : ObservableObject
{
    private Action<ImportColumnRow>? _changed;

    public ImportColumnRow(ImportColumn column, CustomerImportField? field, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        Index = column.Index;
        Header = string.IsNullOrWhiteSpace(column.Header) ? texts.Translate(TextKeys.Keys.Customers.Import.Column.FallbackHeader, new { number = column.Index + 1 }) : column.Header;
        SamplesText = column.Samples.Count == 0 ? texts.Translate(TextKeys.Keys.Customers.Import.Column.NoSamples) : string.Join(" · ", column.Samples);
        Choices = ImportFieldChoice.All(texts);
        Choice = Choices.First(c => c.Field == field);
    }

    public int Index { get; }

    public string Header { get; }

    public string SamplesText { get; }

    public IReadOnlyList<ImportFieldChoice> Choices { get; }

    [ObservableProperty]
    public partial ImportFieldChoice Choice { get; set; }

    /// <summary>Meldet jede Änderung der Auswahl; erst nach dem Aufbau der Zeile gesetzt.</summary>
    public void Watch(Action<ImportColumnRow> changed) => _changed = changed;

    partial void OnChoiceChanged(ImportFieldChoice value) => _changed?.Invoke(this);
}

/// <summary>Eine Zeile der Vorschau in Schritt 3.</summary>
public sealed record ImportPreviewRow(int Row, string Status, string Name, string Contact, string? Reason, ITranslator? Translator = null)
{
    public static ImportPreviewRow From(ImportRowPreview row, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        return new(
            row.Row,
            texts.Translate(row.Status switch
            {
                ImportRowStatus.New => TextKeys.Keys.Customers.Import.Row.New,
                ImportRowStatus.Duplicate => TextKeys.Keys.Customers.Import.Row.Duplicate,
                _ => TextKeys.Keys.Customers.Import.Row.Invalid,
            }),
            string.IsNullOrWhiteSpace(row.Name) ? texts.Translate(TextKeys.Keys.Customers.Import.Row.NoName) : row.Name,
            string.Join(" · ", new[] { row.Email, row.Phone }.Where(v => !string.IsNullOrWhiteSpace(v))),
            row.Reason,
            texts);
    }

    public string Title => (Translator ?? Translations.German).Translate(TextKeys.Keys.Customers.Import.Row.Title, new { row = Row, name = Name });

    public bool HasReason => !string.IsNullOrWhiteSpace(Reason);
}

/// <summary>Eine Dublette in Schritt 3 mit der Wahl „überspringen“ (Vorgabe) oder „ergänzen“.</summary>
public sealed partial class ImportDuplicateRow(ImportPreviewRow row) : ObservableObject
{
    public ImportPreviewRow Row { get; } = row;

    public string Title => Row.Title;

    public string? Reason => Row.Reason;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSkip))]
    public partial bool IsMerge { get; set; }

    public bool IsSkip
    {
        get => !IsMerge;
        set => IsMerge = !value;
    }

    public ImportDuplicateDecision Decision => new(Row.Row, IsMerge ? ImportDuplicateAction.Merge : ImportDuplicateAction.Skip);
}

/// <summary>
/// Kunden-Import in vier Schritten als Dialog (Export/Import, Aufgabe E): (1) Datei wählen, (2) Spalten zuordnen, (3) Vorschau und Prüfung mit Entscheidung je Dublette, (4) Probelauf
/// und Import. Die API hält nichts zwischen den Schritten; jeder Aufruf schickt die Datei neu mit. „Abbrechen“ ruft nichts auf. Nach einem echten Import schließt der Dialog mit
/// „bestätigt“ und <see cref="Outcome"/>; ein Probelauf zeigt das Ergebnis im Dialog und ändert nichts.
/// </summary>
public sealed partial class CustomerImportViewModel : ConfirmDialogViewModel
{
    public const long MaxBytes = 10L * 1024 * 1024;

    private static readonly string[] FilePatterns = ["*.xlsx", "*.csv"];
    private static readonly string[] Extensions = [".xlsx", ".csv"];

    private readonly IAispaApi _api;
    private readonly IFilePicker? _picker;
    private readonly Func<IFileSaver?> _saver;
    private readonly ITranslator _translator;
    private byte[] _bytes = [];
    private string _fileName = "";

    public CustomerImportViewModel(IAispaApi api, IFilePicker? picker, Func<IFileSaver?> saver, Action<ConfirmResult> answer, ITranslator? translator = null)
        : base(Question(translator ?? Translations.German), answer)
    {
        _translator = translator ?? Translations.German;
        DateFormats = ImportDateFormatChoice.All(_translator);
        SelectedDateFormat = DateFormats[0];
        _api = api;
        _picker = picker;
        _saver = saver;
    }

    private static ConfirmRequest Question(ITranslator translator) => new(
        translator.Translate(TextKeys.Keys.Customers.Import.Dialog.Title), translator.Translate(TextKeys.Keys.Customers.Import.Dialog.Text), translator.Translate(TextKeys.Keys.Customers.Import.Dialog.Confirm), IsDestructive: false);

    public IReadOnlyList<ImportDateFormatChoice> DateFormats { get; }

    public ObservableCollection<ImportColumnRow> Columns { get; } = [];

    public ObservableCollection<ImportPreviewRow> SampleRows { get; } = [];

    public ObservableCollection<ImportDuplicateRow> DuplicateRows { get; } = [];

    public ObservableCollection<ImportPreviewRow> InvalidRows { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFileStep), nameof(IsMappingStep), nameof(IsReviewStep), nameof(IsRunStep), nameof(StepText), nameof(ContinueText), nameof(CanGoBack))]
    [NotifyCanExecuteChangedFor(nameof(ContinueCommand), nameof(BackCommand), nameof(CheckCommand))]
    public partial CustomerImportStep Step { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanGoBack))]
    [NotifyCanExecuteChangedFor(nameof(ContinueCommand), nameof(BackCommand), nameof(CheckCommand), nameof(SaveErrorsCommand), nameof(CancelCommand))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFile))]
    public partial string? FileName { get; private set; }

    /// <summary>Fehler am Feld „Datei“ (Schritt 1).</summary>
    [ObservableProperty]
    public partial string? FileError { get; private set; }

    /// <summary>Fehler des Servers in den Schritten 2 bis 4; bleibt stehen, nennt Problem und Weg.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    public partial ImportDateFormatChoice SelectedDateFormat { get; set; }

    [ObservableProperty]
    public partial CustomerImportPreview? Preview { get; private set; }

    /// <summary>„240 neu, 12 Dubletten, 3 fehlerhaft“ (Schritt 3 und 4).</summary>
    [ObservableProperty]
    public partial string Summary { get; private set; } = "";

    /// <summary>Ergebnis des Probelaufs („Probelauf: …“), solange es gilt.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDryRun))]
    public partial string? DryRunText { get; private set; }

    /// <summary>„Gespeichert: Importfehler_2026-11-09.xlsx“ nach dem Speichern der Fehlerzeilen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSaved))]
    public partial string? SavedText { get; private set; }

    /// <summary>Das Ergebnis des echten Imports; gesetzt, wenn der Dialog mit „bestätigt“ schließt.</summary>
    public CustomerImportResult? Outcome { get; private set; }

    public bool IsFileStep => Step == CustomerImportStep.File;

    public bool IsMappingStep => Step == CustomerImportStep.Mapping;

    public bool IsReviewStep => Step == CustomerImportStep.Review;

    public bool IsRunStep => Step == CustomerImportStep.Run;

    public bool HasFile => FileName is not null;

    public bool HasError => Error is not null;

    public bool HasDryRun => DryRunText is not null;

    public bool HasSaved => SavedText is not null;

    public bool HasDuplicates => DuplicateRows.Count > 0;

    public bool HasInvalid => InvalidRows.Count > 0;

    public string StepText => T(Step switch
    {
        CustomerImportStep.File => TextKeys.Keys.Customers.Import.Step.File,
        CustomerImportStep.Mapping => TextKeys.Keys.Customers.Import.Step.Mapping,
        CustomerImportStep.Review => TextKeys.Keys.Customers.Import.Step.Review,
        _ => TextKeys.Keys.Customers.Import.Step.Run,
    });

    public string ContinueText => T(Step switch
    {
        CustomerImportStep.File => TextKeys.Keys.Customers.Import.Continue.ChooseFile,
        CustomerImportStep.Run => TextKeys.Keys.Customers.Import.Continue.Run,
        _ => TextKeys.Keys.Customers.Import.Continue.Next,
    });

    public bool CanGoBack => Step != CustomerImportStep.File && !IsBusy;

    /// <summary>Fehler am Feld „Zuordnung“: ohne Nachname lässt sich kein Gast anlegen.</summary>
    public string? MappingError => Columns.Any(c => c.Choice.Field == CustomerImportField.LastName) ? null : T(TextKeys.Keys.Customers.Import.LastNameMissing);

    /// <summary>Solange ein Aufruf läuft, lässt sich der Dialog nicht schließen (ein halber Import bliebe sonst unbemerkt).</summary>
    protected override bool CanCancel() => !IsBusy;

    private bool CanContinue() => !IsBusy && (Step != CustomerImportStep.Mapping || MappingError is null);

    [RelayCommand(CanExecute = nameof(CanContinue))]
    private async Task ContinueAsync()
    {
        switch (Step)
        {
            case CustomerImportStep.File:
                await ChooseFileAsync().ConfigureAwait(true);
                break;
            case CustomerImportStep.Mapping:
                await ReviewAsync().ConfigureAwait(true);
                break;
            case CustomerImportStep.Review:
                Step = CustomerImportStep.Run;
                break;
            default:
                await RunAsync(dryRun: false).ConfigureAwait(true);
                break;
        }
    }

    private bool CanBack() => CanGoBack;

    [RelayCommand(CanExecute = nameof(CanBack))]
    private void Back()
    {
        Error = null;
        DryRunText = null;
        SavedText = null;
        Step = Step switch
        {
            CustomerImportStep.Run => CustomerImportStep.Review,
            CustomerImportStep.Review => CustomerImportStep.Mapping,
            _ => CustomerImportStep.File,
        };
    }

    // ---------- Schritt 1: Datei wählen ----------

    private async Task ChooseFileAsync()
    {
        FileError = null;
        Error = null;
        if (_picker is null)
        {
            FileError = T(TextKeys.Keys.Customers.Import.NoPicker);
            return;
        }

        PickedBytes? picked;
        try
        {
            picked = await _picker.PickFileAsync(T(TextKeys.Keys.Customers.Import.Pick.Title), T(TextKeys.Keys.Customers.Import.Pick.FileType), FilePatterns, MaxBytes).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            FileError = T(TextKeys.Keys.Customers.Import.ReadFailed);
            return;
        }

        if (picked is null)
        {
            return;
        }

        FileName = picked.Name;
        if (FileProblem(picked) is { } problem)
        {
            FileError = T(problem);
            return;
        }

        _bytes = picked.Content;
        _fileName = picked.Name;
        if (await LoadPreviewAsync(null).ConfigureAwait(true) is not { } preview)
        {
            FileError = Error;
            Error = null;
            return;
        }

        ShowColumns(preview);
        Step = CustomerImportStep.Mapping;
    }

    // Der Katalogschlüssel des Problems mit der Datei.
    private static string? FileProblem(PickedBytes file) => file switch
    {
        _ when !Extensions.Contains(Path.GetExtension(file.Name), StringComparer.OrdinalIgnoreCase) => TextKeys.Keys.Customers.Import.UnsupportedFile,
        { Size: > MaxBytes } => TextKeys.Keys.Customers.Import.TooBig,
        { Content.Length: 0 } => TextKeys.Keys.Customers.Import.EmptyFile,
        _ => null,
    };

    // ---------- Schritt 2: Spalten zuordnen ----------

    private void ShowColumns(CustomerImportPreview preview)
    {
        Columns.Clear();
        foreach (var column in preview.Columns)
        {
            var field = preview.Mapping.Columns.Where(m => m.Column == column.Index).Select(m => (CustomerImportField?)m.Field).FirstOrDefault();
            var row = new ImportColumnRow(column, field, _translator);
            row.Watch(OnColumnChanged);
            Columns.Add(row);
        }

        SelectedDateFormat = DateFormats.First(c => c.Format == preview.Mapping.DateFormat);
        OnPropertyChanged(nameof(MappingError));
        ContinueCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Ein Feld gehört nur einer Spalte: wer es wählt, nimmt es der Spalte weg, die es bisher hatte (sie steht dann auf „nicht importieren“).</summary>
    private void OnColumnChanged(ImportColumnRow changed)
    {
        if (changed.Choice.Field is { } field)
        {
            foreach (var other in Columns.Where(c => c != changed && c.Choice.Field == field))
            {
                other.Choice = ImportFieldChoice.For(null, _translator);
            }
        }

        OnPropertyChanged(nameof(MappingError));
        ContinueCommand.NotifyCanExecuteChanged();
    }

    private CustomerImportMapping CurrentMapping() => new(
        [.. Columns.Where(c => c.Choice.Field is not null).Select(c => new ImportColumnMapping(c.Index, c.Choice.Field!.Value))],
        SelectedDateFormat.Format);

    // ---------- Schritt 3: Vorschau und Prüfung ----------

    private async Task ReviewAsync()
    {
        Error = null;
        if (await LoadPreviewAsync(CurrentMapping()).ConfigureAwait(true) is not { } preview)
        {
            return;
        }

        SampleRows.Clear();
        foreach (var row in preview.Rows)
        {
            SampleRows.Add(ImportPreviewRow.From(row, _translator));
        }

        DuplicateRows.Clear();
        foreach (var row in preview.DuplicateRows)
        {
            DuplicateRows.Add(new ImportDuplicateRow(ImportPreviewRow.From(row, _translator)));
        }

        InvalidRows.Clear();
        foreach (var row in preview.InvalidRows)
        {
            InvalidRows.Add(ImportPreviewRow.From(row, _translator));
        }

        Summary = T(TextKeys.Keys.Customers.Import.Summary, new { @new = preview.New, count = preview.Duplicates, invalid = preview.Invalid });
        OnPropertyChanged(nameof(HasDuplicates));
        OnPropertyChanged(nameof(HasInvalid));
        SavedText = null;
        Step = CustomerImportStep.Review;
    }

    private async Task<CustomerImportPreview?> LoadPreviewAsync(CustomerImportMapping? mapping)
    {
        IsBusy = true;
        try
        {
            using var form = Form(mapping, decisions: null, dryRun: null);
            var result = await _api.PostAsync<CustomerImportPreview>("api/customers/import/preview", form).ConfigureAwait(true);
            if (result.Value is not { } preview)
            {
                Error = result.Error ?? T(TextKeys.Keys.Customers.Import.NotChecked);
                return null;
            }

            Preview = preview;
            return preview;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanSaveErrors() => !IsBusy;

    /// <summary>„Fehlerzeilen als Excel …“: die fehlerhaften Zeilen mit Zeile und Grund, zum Berichtigen und erneuten Importieren.</summary>
    [RelayCommand(CanExecute = nameof(CanSaveErrors))]
    private async Task SaveErrorsAsync()
    {
        Error = null;
        SavedText = null;
        IsBusy = true;
        try
        {
            using var form = Form(CurrentMapping(), decisions: null, dryRun: null);
            var result = await _api.PostFileAsync("api/customers/import/errors", form).ConfigureAwait(true);
            if (result.Value is not { } file)
            {
                Error = result.Error ?? T(TextKeys.Keys.Customers.Import.NotChecked);
                return;
            }

            var name = file.FileName ?? T(TextKeys.Keys.Customers.Import.Errors.FileName);
            if (_saver() is not { } saver)
            {
                Error = T(TextKeys.Keys.Customers.Import.NotSaved);
                return;
            }

            if (await saver.SaveAsync(name, T(TextKeys.Keys.Customers.Import.Errors.FileType), ["*.xlsx"], file.Content).ConfigureAwait(true))
            {
                SavedText = T(TextKeys.Keys.Customers.Import.Errors.Saved, new { name = saver.SavedName(name) });
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Error = T(TextKeys.Keys.Customers.Import.NotSaved);
        }
        finally
        {
            IsBusy = false;
        }
    }

    // ---------- Schritt 4: Probelauf und Import ----------

    private bool CanCheck() => !IsBusy && Step == CustomerImportStep.Run;

    /// <summary>„Probelauf starten“: derselbe Aufruf wie der Import mit <c>dryRun=true</c>; es wird nichts gespeichert.</summary>
    [RelayCommand(CanExecute = nameof(CanCheck))]
    private Task CheckAsync() => RunAsync(dryRun: true);

    private async Task RunAsync(bool dryRun)
    {
        Error = null;
        DryRunText = null;
        IsBusy = true;
        try
        {
            using var form = Form(CurrentMapping(), [.. DuplicateRows.Select(d => d.Decision)], dryRun);
            var result = await _api.PostAsync<CustomerImportResult>("api/customers/import", form).ConfigureAwait(true);
            if (result.Value is not { } import)
            {
                Error = result.Error ?? T(dryRun ? TextKeys.Keys.Customers.Import.NotChecked : TextKeys.Keys.Customers.Import.Failed);
                return;
            }

            if (dryRun)
            {
                DryRunText = T(TextKeys.Keys.Customers.Import.DryRun, new { outcome = ResultText(import, _translator) });
                return;
            }

            Outcome = import;
            Answer(new ConfirmResult(ConfirmChoice.Confirmed));
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>„240 neu, 12 ergänzt, 3 übersprungen“, bei Fehlern dazu „, 2 fehlerhaft“.</summary>
    public static string ResultText(CustomerImportResult result, ITranslator? translator = null) => (translator ?? Translations.German).Translate(
        result.Failed > 0 ? TextKeys.Keys.Customers.Import.Outcome.WithFailures : TextKeys.Keys.Customers.Import.Outcome.Done,
        new { created = result.Created, merged = result.Merged, skipped = result.Skipped, failed = result.Failed });

    private string T(string key, object? values = null) => _translator.Translate(key, values);

    // ---------- Formular ----------

    /// <summary>Die Felder, die die API erwartet: <c>file</c>, dazu <c>mapping</c>, <c>decisions</c> und <c>dryRun</c> (je nach Schritt).</summary>
    private MultipartFormDataContent Form(CustomerImportMapping? mapping, IReadOnlyList<ImportDuplicateDecision>? decisions, bool? dryRun)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(_bytes);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "file", _fileName);
        if (mapping is not null)
        {
            form.Add(new StringContent(JsonSerializer.Serialize(mapping, ApiJson.Options)), "mapping");
        }

        if (decisions is not null)
        {
            form.Add(new StringContent(JsonSerializer.Serialize(decisions, ApiJson.Options)), "decisions");
        }

        if (dryRun is { } value)
        {
            form.Add(new StringContent(value ? "true" : "false"), "dryRun");
        }

        return form;
    }
}
