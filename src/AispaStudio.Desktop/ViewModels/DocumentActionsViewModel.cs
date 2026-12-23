using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Ein Dokument der API für den Knopfblock (ADR 0092): Titel für die Rückfrage („Rechnung K1-142“), Pfad des PDF, Pfad des Versands (ohne: kein Knopf „Per Mail senden“),
/// das Recht und der Hinweis, wenn es fehlt (<c>ui:DisabledHint</c>). <paramref name="AlternativePdfPath"/>: ein zweites Format zum Speichern, z. B. der Beleg im Bon-Format (im Menü an „PDF speichern“);
/// <paramref name="PrintLabel"/>: Beschriftung des Druckknopfs, wo ein zweiter „Drucken“ steht (Kassa: Bondrucker);
/// <paramref name="PrintedPath"/>: Pfad, an den die App ein POST schickt, sobald der Druckdialog offen ist, damit der Druck als Vermerk dokumentiert ist (Gutschein, Gutscheinliste; ADR 0101).
/// </summary>
public sealed record DocumentSource(string Title, string PdfPath, string? SendPath = null, bool IsAllowed = true, string? DisabledHint = null,
    string? AlternativePdfPath = null, string? AlternativeLabel = null, string? PrintLabel = null, string? PrintedPath = null);

/// <summary>
/// Der Knopfblock „Drucken · PDF speichern · Per Mail senden“ (ADR 0092): lädt das PDF von der API, speichert es über den Dialog des Fensters mit dem Dateinamen
/// der API, öffnet dafür den Druckdialog von Windows (ADR 0101) oder sendet es nach einer Rückfrage mit Adresse, Betreff und Text (<see cref="SendDocumentDialogViewModel"/>).
/// Erfolge sagt die Maske als Toast, Fehler stehen unter den Knöpfen. Der Server rechnet, die App zeigt: Inhalt, Dateiname und Mailtext kommen von der API.
/// </summary>
public sealed partial class DocumentActionsViewModel(DocumentSource source, IAispaApi api, IConfirmDialogs? dialogs, IDocumentPrinter? printer = null, ITranslator? translator = null)
    : LocalizedViewModel(translator, nameof(AlternativeLabel), nameof(PrintLabel), nameof(DisabledHint)), ISavesFiles
{
    private string FileTypeName => T(TextKeys.Keys.Document.Actions.FileType);

    private readonly IDocumentPrinter _printer = printer ?? new WindowsPrintDialogPrinter(translator);

    public DocumentSource Source => source;

    public IFileSaver? Files { get; set; }

    /// <summary>Meldung unten (Toast, ohne Punkt): „Gespeichert: Beleg-K1-142.pdf“, „Gesendet an anna@…“, „Druckdialog geöffnet“.</summary>
    public Action<string>? ShowToast { get; init; }

    /// <summary>Wird nach einem erfolgreichen Senden aufgerufen, z. B. damit die Maske den neuen Vermerk „Gesendet am … an …“ lädt.</summary>
    public Action? Sent { get; init; }

    public bool IsAllowed => source.IsAllowed;

    public bool HasSend => source.SendPath is not null;

    public bool HasAlternative => source.AlternativePdfPath is not null;

    public string AlternativeLabel => source.AlternativeLabel ?? T(TextKeys.Keys.Document.Actions.SaveReceiptFormat);

    public string PrintLabel => source.PrintLabel ?? T(TextKeys.Keys.Document.Actions.Print);

    public string? DisabledHint => source.IsAllowed ? null : source.DisabledHint ?? T(TextKeys.Keys.Document.Actions.MissingRight);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PrintCommand), nameof(SaveCommand), nameof(SaveAlternativeCommand), nameof(SendCommand))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    [RelayCommand(CanExecute = nameof(CanWork))]
    private async Task PrintAsync()
    {
        if (await LoadAsync(source.PdfPath).ConfigureAwait(true) is not { } file)
        {
            return;
        }

        // Gesperrt, bis der Dialog offen ist: ein zweiter Klick lüde das PDF sonst in denselben Druck-Browser (ADR 0101).
        string? problem;
        IsBusy = true;
        try
        {
            problem = await AppLog.Current.WatchPrintAsync("Druckdialog", _printer.PrintAsync(NameOf(file), file.Content, CancellationToken.None))
                .ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }

        // Windows meldet nicht, ob danach gedruckt oder abgebrochen wird; der Vermerk gilt dem geöffneten Dialog (ADR 0101).
        ShowToast?.Invoke(problem ?? T(TextKeys.Keys.Document.Actions.PrintDialogOpen));
        if (problem is null)
        {
            await ConfirmExportAsync(file).ConfigureAwait(true);
        }

        if (problem is null && source.PrintedPath is { } printedPath)
        {
            var noted = await api.PostAsync<object>(printedPath, null).ConfigureAwait(true);
            Error = noted.Ok ? Error : T(TextKeys.Keys.Document.Actions.PrintNotNoted, new { error = noted.Error });
        }
    }

    [RelayCommand(CanExecute = nameof(CanWork))]
    private Task SaveAsync() => SaveFromAsync(source.PdfPath);

    /// <summary>Das zweite Format, z. B. der Beleg schmal wie ein Bon.</summary>
    [RelayCommand(CanExecute = nameof(CanSaveAlternative))]
    private Task SaveAlternativeAsync() => SaveFromAsync(source.AlternativePdfPath!);

    private async Task SaveFromAsync(string path)
    {
        if (await LoadAsync(path).ConfigureAwait(true) is not { } file || Files is null)
        {
            return;
        }

        try
        {
            if (await Files.SaveAsync(NameOf(file), FileTypeName, ["*.pdf"], file.Content).ConfigureAwait(true))
            {
                ShowToast?.Invoke(T(TextKeys.Keys.Document.Actions.Saved, new { file = Files.SavedName(NameOf(file)) }));
                await ConfirmExportAsync(file).ConfigureAwait(true);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Error = T(TextKeys.Keys.Document.Actions.NotSaved, new { error = e.Message });
        }
    }

    [RelayCommand(CanExecute = nameof(CanSend))]
    private async Task SendAsync()
    {
        if (source.SendPath is not { } path || dialogs is null)
        {
            return;
        }

        IsBusy = true;
        try
        {
            Error = null;
            var draft = await api.GetAsync<DocumentMailDraft>(path).ConfigureAwait(true);
            if (draft.Value is null)
            {
                Error = draft.Error ?? T(TextKeys.Keys.Document.Actions.DraftMissing);
                return;
            }

            SendDocumentDialogViewModel? dialog = null;
            var answer = await dialogs.ShowAsync(reply => dialog = new SendDocumentDialogViewModel(source.Title, draft.Value, reply, Translator)).ConfigureAwait(true);
            if (!answer.IsConfirmed || dialog is null)
            {
                return;
            }

            var to = dialog.To.Trim();
            var sent = await api.PostAsync<object>(path, new SendDocumentRequest(to, dialog.Subject.Trim(), dialog.Text)).ConfigureAwait(true);
            if (sent.Ok)
            {
                ShowToast?.Invoke(T(TextKeys.Keys.Document.Actions.SentTo, new { to }));
                Sent?.Invoke();
            }
            else
            {
                Error = sent.Error;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void CloseError() => Error = null;

    private bool CanWork() => source.IsAllowed && !IsBusy;

    private bool CanSaveAlternative() => CanWork() && HasAlternative;

    private bool CanSend() => source.IsAllowed && HasSend && !IsBusy;

    /// <summary>Der Dateiname aus der API; fehlt er, heißt die Datei „Dokument.pdf“.</summary>
    private static string NameOf(ApiFile file) => file.FileName ?? "Dokument.pdf";

    private async Task ConfirmExportAsync(ApiFile file)
    {
        if (await api.ConfirmExportAsync(file).ConfigureAwait(true) is { } error)
        {
            Error = T(TextKeys.Keys.Export.File.NotLogged, new { error });
        }
    }

    private async Task<ApiFile?> LoadAsync(string path)
    {
        IsBusy = true;
        try
        {
            Error = null;
            var result = await api.GetFileToConfirmAsync(path).ConfigureAwait(true);
            if (result.Value is null)
            {
                Error = result.Error ?? T(TextKeys.Keys.Document.Actions.DocumentMissing);
            }

            return result.Value;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
