using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

// ---------- Ablaufliste als PDF (PDF-Ausgaben F, ADR 0092) ----------
public sealed partial class StockTasksViewModel
{
    private bool _documentOpen;

    /// <summary>Zeiträume der Ablaufliste in Tagen; die API nimmt 1 bis 365.</summary>
    public IReadOnlyList<int> DaysOptions { get; } = [7, 14, 30, 60, 90];

    /// <summary>Wie weit die Liste vorausschaut; die Wahl ersetzt den Pfad des Knopfblocks.</summary>
    [ObservableProperty]
    public partial int SelectedDays { get; set; } = 30;

    /// <summary>Der Knopfblock „Drucken · PDF speichern“ für die Chargen, die in den nächsten Tagen ablaufen; null, solange er zu ist. Die Liste rechnet die API; ohne Senden.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDocumentOpen))]
    public partial DocumentActionsViewModel? Document { get; private set; }

    [ObservableProperty]
    public partial string? DocumentMessage { get; private set; }

    public bool IsDocumentOpen => Document is not null;

    partial void OnDocumentChanged(DocumentActionsViewModel? oldValue, DocumentActionsViewModel? newValue) => _owner.CatchUpAfter(oldValue, newValue);

    [RelayCommand]
    private void ToggleDocument()
    {
        _documentOpen = !_documentOpen;
        DocumentMessage = null;
        UpdateDocument();
    }

    partial void OnSelectedDaysChanged(int value) => UpdateDocument();

    /// <summary>Baut den Knopfblock für den Standort und den gewählten Zeitraum neu, solange er offen ist; auch nach dem Laden, denn dann kann der Standort ein anderer sein.</summary>
    private void UpdateDocument()
    {
        var source = _documentOpen && _owner.Location is { } location
            ? DocumentSourceFor(location.Id, SelectedDays, _owner.CanManage, _owner.PartTranslator)
            : null;
        if (source == Document?.Source)
        {
            return; // Ein laufender Druck und seine Meldung bleiben am selben Knopfblock.
        }

        Document = source is null ? null
            : new DocumentActionsViewModel(source, _owner.Api, _owner.Dialogs, translator: _owner.PartTranslator) { ShowToast = text => DocumentMessage = text };
    }

    internal static DocumentSource DocumentSourceFor(Guid locationId, int days, bool isAllowed, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        return new(texts.Translate(TextKeys.Keys.Stock.ExpiryList.Title, new { count = days }), $"api/locations/{locationId}/stock/expiring/pdf?days={days}", IsAllowed: isAllowed,
            DisabledHint: texts.Translate(TextKeys.Keys.Stock.ExpiryList.NotAllowed));
    }
}
