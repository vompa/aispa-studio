using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

// ---------- Import der Lagerartikel für die Leitung (Export/Import, Aufgabe E) ----------
public sealed partial class StockViewModel
{
    /// <summary>Der Dateidialog des Fensters für die Importdatei; die Ansicht setzt ihn beim Einhängen.</summary>
    public IFilePicker? FilePicker { get; set; }

    /// <summary>„Importieren“ steht wie „Exportieren“ nur der Leitung zur Verfügung; der Server prüft dasselbe.</summary>
    public bool CanImport => _isLeadership;

    /// <summary>Öffnet den Dialog; der Standort ist der gewählte, dort werden Anfangsbestände gebucht. Nach einem echten Import lädt die Maske neu, auch wenn der Dialog erst danach geschlossen wird.</summary>
    [RelayCommand(CanExecute = nameof(CanImport))]
    private Task OpenImportAsync() => WhileBusyAsync(OpenImportCoreAsync);

    private async Task OpenImportCoreAsync()
    {
        if (SelectedLocation is not { } location || Dialogs is not { } dialogs)
        {
            return;
        }

        StockItemImportViewModel? dialog = null;
        await dialogs.ShowAsync(done => dialog = new StockItemImportViewModel(Api, FilePicker, () => Files, location.Id, location.Name, done, Translator)).ConfigureAwait(true);
        if (dialog is { IsDone: true })
        {
            await ReloadAsync(T(TextKeys.Keys.Stock.ItemImport.Reloaded, new { result = dialog.ResultText })).ConfigureAwait(true);
        }
    }
}
