using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

// ---------- Inventurliste und Zählliste als PDF (PDF-Ausgaben F, ADR 0092) ----------
public sealed partial class StockCountViewModel
{
    private bool _documentOpen;

    /// <summary>
    /// Der Knopfblock „Drucken · PDF speichern“; null, solange er zu ist. Vor dem Zählen und während einer eigenen Zählung ist es die Zählliste des Lagerorts mit leerer Spalte „Gezählt“,
    /// bei einer übernommenen Zählung vom Handy die Inventurliste mit Soll, Gezählt, Differenz und Wert. Beides rechnet die API; ohne Senden.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDocumentOpen))]
    public partial DocumentActionsViewModel? Document { get; private set; }

    [ObservableProperty]
    public partial string? DocumentMessage { get; private set; }

    public bool IsDocumentOpen => Document is not null;

    public string DocumentButtonText => IsAdopted ? T(TextKeys.Keys.Stock.Count.DocumentButtonText) : T(TextKeys.Keys.Stock.Count.DocumentButtonText2);

    public string DocumentHint => IsAdopted
        ? T(TextKeys.Keys.Stock.Count.DocumentHint)
        : T(TextKeys.Keys.Stock.Count.DocumentHint2);

    partial void OnDocumentChanged(DocumentActionsViewModel? oldValue, DocumentActionsViewModel? newValue) => _owner.CatchUpAfter(oldValue, newValue);

    [RelayCommand]
    private void ToggleDocument()
    {
        _documentOpen = !_documentOpen;
        DocumentMessage = null;
        RefreshDocument();
    }

    /// <summary>Baut den Knopfblock für den Lagerort oder die übernommene Zählung neu, solange er offen ist; beim Wechsel von Lagerort oder Zählung.</summary>
    private void RefreshDocument()
    {
        OnPropertyChanged(nameof(DocumentButtonText));
        OnPropertyChanged(nameof(DocumentHint));
        var source = _documentOpen && _owner.Location is { } location && SelectedPlace is { } place
            ? DocumentSourceFor(location.Id, place, _adopted?.Id, _owner.CanManage, _owner.PartTranslator)
            : null;
        if (source == Document?.Source)
        {
            return; // Ein laufender Druck und seine Meldung bleiben am selben Knopfblock.
        }

        Document = source is null ? null
            : new DocumentActionsViewModel(source, _owner.Api, _owner.Dialogs, translator: _owner.PartTranslator) { ShowToast = text => DocumentMessage = text };
    }

    /// <summary>Pfad der Inventurliste der übernommenen Zählung, sonst der Zählliste des Lagerorts; die Inventur druckt nur die Leitung (wie die API).</summary>
    internal static DocumentSource DocumentSourceFor(Guid locationId, StockPlaceOption place, Guid? sessionId, bool isAllowed, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        var notAllowed = texts.Translate(TextKeys.Keys.Stock.CountDocument.NotAllowed);
        return sessionId is { } id
            ? new(texts.Translate(TextKeys.Keys.Stock.CountDocument.InventoryTitle, new { place = place.Name }), $"api/locations/{locationId}/stock-counts/{id}/pdf", IsAllowed: isAllowed, DisabledHint: notAllowed)
            : new(texts.Translate(TextKeys.Keys.Stock.CountDocument.CountSheetTitle, new { place = place.Name }), $"api/locations/{locationId}/storage-places/{place.Id}/count-sheet/pdf", IsAllowed: isAllowed, DisabledHint: notAllowed);
    }
}
