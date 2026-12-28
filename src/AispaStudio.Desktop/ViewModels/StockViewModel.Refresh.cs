using System.ComponentModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Buchungen von anderen Geräten (T-419): Die Seite lädt beim erneuten Öffnen und nach Live-Meldungen im Hintergrund neu. Eingaben gehen vor: solange etwas in Arbeit ist, bleibt
/// alles stehen, und der neue Stand kommt, sobald es fertig oder abgebrochen ist.
/// </summary>
public sealed partial class StockViewModel
{
    /// <summary>So lange ruhen die Meldungen, bevor geladen wird; eine Buchung am Handy löst oft mehrere aus.</summary>
    internal static readonly TimeSpan LivePause = TimeSpan.FromSeconds(1);

    /// <summary>Reißen die Meldungen nicht ab, wird trotzdem so oft geladen.</summary>
    internal static readonly TimeSpan LiveMaximum = TimeSpan.FromSeconds(5);

    /// <summary>Zählt, was sich seit dem Start geändert haben kann; <see cref="_shownChanges"/> ist der Stand, den die Seite zeigt.</summary>
    private long _changes;
    private long _shownChanges;

    /// <summary>Auch Material, Artikel und Lieferanten sind fällig (erneutes Öffnen); Live-Meldungen betreffen nur den Bestand.</summary>
    private bool _itemsDue;

    /// <summary>Bewegungen, Bedarf oder Verbrauch zeigen nach einem stillen Fehler noch den alten Stand.</summary>
    private bool _restDue;

    private bool _refreshing;
    private int _busy;
    private int _livePause;
    private DateTimeOffset? _liveSince;

    private bool IsRefreshDue => _itemsDue || _restDue || _changes != _shownChanges;

    /// <summary>Hängt die Ansicht im Fenster? Live-Meldungen laden nur dann; sonst holt das nächste Öffnen sie nach. Setzt die Ansicht.</summary>
    internal bool IsShown
    {
        get;
        set
        {
            field = value;
            CatchUp();
        }
    }

    /// <summary>Etwas, das ein Neuladen stören würde: Eingaben, eine laufende Zählung, ein offenes Materialformular, eine Buchung mit Eingaben, eine Rückfrage oder ein laufender Befehl.</summary>
    private bool HasWorkInProgress => _busy > 0 || Count.HasWorkInProgress(Tab == StockTab.Count) || Tasks.Document?.IsBusy == true || RightPanel is StockSidePanel.Item || ItemForm.IsDirty
        || (RightPanel is StockSidePanel.Booking && (Booking.HasUnsavedChanges || Booking.IsBusy))
        || PlacesAdmin.HasWorkInProgress(IsPlacesSetup && CanManage) || SuppliersAdmin.HasUnsavedChanges || SuppliersAdmin.IsSaving || Orders.HasWorkInProgress;

    /// <summary>Während <paramref name="work"/> lädt nichts im Hintergrund; danach wird nachgeholt.</summary>
    internal async Task WhileBusyAsync(Func<Task> work)
    {
        _busy++;
        try
        {
            await work().ConfigureAwait(true);
        }
        finally
        {
            _busy--;
            CatchUp();
        }
    }

    private async Task ReopenAsync()
    {
        _changes++;
        _itemsDue = true;
        await RefreshInBackgroundAsync().ConfigureAwait(true);
    }

    /// <summary>Am Standort wurde Ware gebucht oder gezählt, hier oder an einem anderen Gerät.</summary>
    private void OnOperationsLive(Guid locationId, OperationsChangeKind kind)
    {
        if (kind != OperationsChangeKind.Stock || (Location is { } location && location.Id != locationId))
        {
            return;
        }

        _changes++;
        if (IsLoaded && IsShown)
        {
            _ = RefreshAfterPauseAsync();
        }
    }

    private async Task RefreshAfterPauseAsync()
    {
        var since = _liveSince ??= Time.GetUtcNow();
        var version = ++_livePause;
        var rest = since + LiveMaximum - Time.GetUtcNow();
        await Task.Delay(rest < TimeSpan.Zero ? TimeSpan.Zero : rest < LivePause ? rest : LivePause, Time).ConfigureAwait(true);
        if (version != _livePause)
        {
            return;
        }

        _liveSince = null;
        if (!IsShown)
        {
            return;
        }

        if (HasWorkInProgress && CanManage)
        {
            // Eine neue Zählung vom Handy stört keine Eingabe und erscheint sofort; alles andere wartet.
            await Count.LoadHandySessionsAsync().ConfigureAwait(true);
        }

        await RefreshInBackgroundAsync().ConfigureAwait(true);
    }

    /// <summary>Etwas ist fertig (Eingabe, Leiste, Zählung, anderes Laden): holt nach, was seitdem fällig ist.</summary>
    internal void CatchUp()
    {
        if (IsShown && _liveSince is null)
        {
            _ = RefreshInBackgroundAsync();
        }
    }

    /// <summary>Solange ein PDF geholt, gedruckt oder gesendet wird, ruht das Laden.</summary>
    internal void CatchUpAfter(DocumentActionsViewModel? oldValue, DocumentActionsViewModel? newValue)
    {
        oldValue?.PropertyChanged -= OnDocumentChanged;
        newValue?.PropertyChanged += OnDocumentChanged;
    }

    private void OnDocumentChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DocumentActionsViewModel.IsBusy))
        {
            CatchUp();
        }
    }

    /// <summary>
    /// Holt zuerst alle Antworten und prüft dann noch einmal, ob inzwischen jemand etwas eingibt oder der Standort gewechselt hat; erst danach ändert sich etwas, ohne weiteres Warten.
    /// Fehlt eine Antwort, bleibt der alte Stand ohne Fehlerleiste stehen und ist weiter fällig.
    /// </summary>
    private async Task RefreshInBackgroundAsync()
    {
        if (!IsRefreshDue || _refreshing || !IsLoaded || HasWorkInProgress || Location is not { } location)
        {
            return;
        }

        // Bis nach dem Anwenden gesetzt: Schon das Aufbauen der Teile meldet Änderungen und würde sonst das nächste Laden anstoßen.
        _refreshing = true;
        bool? applied;
        try
        {
            applied = await FetchAndApplyAsync(location.Id).ConfigureAwait(true);
            if (applied == true)
            {
                await LoadRestAsync(quiet: true).ConfigureAwait(true);
            }
        }
        finally
        {
            _refreshing = false;
        }

        if (applied is not null && !_restDue)
        {
            CatchUp();
        }
    }

    /// <summary>Wahr: angewendet. Falsch: ein anderes Laden war schneller, fällig ist nur, was es nicht zeigt. Leer: Eingabe oder Fehler, das wartet auf den nächsten Anlass.</summary>
    private async Task<bool?> FetchAndApplyAsync(Guid locationId)
    {
        while (true)
        {
            var (changes, withItems, version, place) = (_changes, _itemsDue, _locationVersion, PlaceFilterId);
            var items = withItems ? await FetchItemsAsync().ConfigureAwait(true) : null;
            var state = items is { IsComplete: false } ? null : await FetchLocationAsync(locationId).ConfigureAwait(true);
            // Nach einem gescheiterten Standortwechsel stehen noch die Räume des alten da; ein Speichern löste sonst die Zuordnung.
            var needsRooms = CanManage && !PlacesAdmin.HasRoomsOf(locationId);
            var rooms = needsRooms && state is { IsComplete: true } ? await PlacesAdmin.FetchRoomsAsync(locationId).ConfigureAwait(true) : null;
            if (state is not { IsComplete: true } || (needsRooms && rooms is null) || HasWorkInProgress)
            {
                return null;
            }

            if (version != _locationVersion || Location?.Id != locationId)
            {
                return false;
            }

            if (place != PlaceFilterId)
            {
                continue; // Inzwischen gilt ein anderer Lagerort.
            }

            if (items is null && state.Overview!.Items.Any(row => Items.All(i => i.Id != row.ItemId)))
            {
                _itemsDue = true; // Ein anderes Gerät hat Material angelegt; ohne den Artikelstamm hätte seine Zeile weder Code noch Formular.
                continue;
            }

            if (items is not null)
            {
                _itemsDue = false;
                Apply(items);
            }

            _shownChanges = changes;
            if (Count.IsCounting)
            {
                Count.Reset(); // Begonnen, aber leer und verlassen: ihr Soll stimmt nicht mehr.
            }

            Apply(state);
            if (rooms is not null)
            {
                PlacesAdmin.ApplyRooms(rooms, locationId);
            }

            Rebuild(state);
            return true;
        }
    }

    // ---------- Holen und Anwenden, gemeinsam mit dem Laden im Vordergrund ----------

    private sealed record ItemsState(List<StockItemDto>? Items, List<ArticleDto>? Articles, List<StockSupplierDto>? Suppliers, bool WithCatalog, string? ItemsError, string? SuppliersError)
    {
        public bool IsComplete => Items is not null && (!WithCatalog || (Articles is not null && Suppliers is not null));
    }

    private sealed record LocationState(StockOverviewDto? Overview, StockBatchesDto? Batches, List<StoragePlaceDto>? Places, StockExpiryTasksDto? Tasks, List<PurchaseOrderDto>? Orders,
        List<ReorderSuggestionDto>? Reorder, Guid? PlaceId, StoragePlaceLevelsDto? Levels, bool WithManagement)
    {
        public bool IsComplete => Overview is not null && Batches is not null && Places is not null && (!WithManagement || (Tasks is not null && Orders is not null && Reorder is not null))
            && (PlaceId is null || Levels is not null);
    }

    private async Task<ItemsState> FetchItemsAsync()
    {
        var items = await Api.GetAsync<List<StockItemDto>>("api/stock/items").ConfigureAwait(true);
        if (items.Value is null || !CanCatalog)
        {
            return new ItemsState(items.Value, null, null, CanCatalog, items.Error, null);
        }

        var articles = await Api.GetAsync<List<ArticleDto>>("api/pos/articles").ConfigureAwait(true);
        var suppliers = await Api.GetAsync<List<StockSupplierDto>>("api/stock/suppliers").ConfigureAwait(true);
        return new ItemsState(items.Value, articles.Value, suppliers.Value, true, null, suppliers.Error);
    }

    private async Task<LocationState> FetchLocationAsync(Guid locationId)
    {
        var path = $"api/stock/locations/{locationId}";
        var overview = await Api.GetAsync<StockOverviewDto>(path).ConfigureAwait(true);
        var batches = await Api.GetAsync<StockBatchesDto>($"{path}/batches").ConfigureAwait(true);
        var places = await Api.GetAsync<List<StoragePlaceDto>>($"{path}/storage-places").ConfigureAwait(true);
        var tasks = CanManage ? await Api.GetAsync<StockExpiryTasksDto>($"{path}/expiry-tasks").ConfigureAwait(true) : null;
        var orders = CanManage ? await Api.GetAsync<List<PurchaseOrderDto>>($"{path}/orders").ConfigureAwait(true) : null;
        var reorder = CanManage ? await Api.GetAsync<List<ReorderSuggestionDto>>($"{path}/reorder").ConfigureAwait(true) : null;
        // Den gewählten Lagerort kann es inzwischen nicht mehr geben; dann fällt der Filter weg.
        var placeId = places.Value?.Any(p => p.Id == PlaceFilterId) == true ? PlaceFilterId : null;
        var levels = placeId is null ? null : await Api.GetAsync<StoragePlaceLevelsDto>($"{path}/storage-places/{placeId}/levels").ConfigureAwait(true);
        return new LocationState(overview.Value, batches.Value, places.Value, tasks?.Value, orders?.Value, reorder?.Value, placeId, levels?.Value, CanManage);
    }

    private void Apply(ItemsState state)
    {
        Items = state.Items!;
        _codes = Items.Where(i => !string.IsNullOrEmpty(i.Barcode)).ToDictionary(i => i.Id, i => i.Barcode!);
        BatchTrace.RebuildItems(Items);
        if (!state.WithCatalog)
        {
            return;
        }

        ItemForm.SetArticles(state.Articles ?? []);
        if (state.Suppliers is { } loaded)
        {
            Suppliers = loaded;
            ItemForm.SetSuppliers(Suppliers);
            SuppliersAdmin.Rebuild();
        }
        else
        {
            // Der alte Stand bleibt: eine leere Liste sähe aus, als gäbe es keine Lieferanten mehr.
            Error = state.SuppliersError ?? T(TextKeys.Keys.Stock.View.Error);
        }
    }

    private void Apply(LocationState state)
    {
        LoadError = null;
        OverviewData = state.Overview;
        BatchData = state.Batches;
        Places = state.Places!;
        RebuildPlaceFilter();
        if (state.PlaceId == PlaceFilterId)
        {
            // Sonst wurde inzwischen ein anderer Lagerort gewählt; dessen Antwort ist unterwegs.
            _levelsVersion++;
            LevelData = state.Levels;
        }
    }

    /// <summary>Ein stilles Laden ist gescheitert: der nächste Anlass holt es nach.</summary>
    internal void MarkRestDue() => _restDue = true;

    /// <summary>Alle Teile des Lagers aus dem neuen Stand aufbauen.</summary>
    private void Rebuild(LocationState state)
    {
        Overview.Refresh();
        Booking.Rebuild();
        Count.Rebuild();
        if (CanManage)
        {
            PlacesAdmin.Rebuild();
            Tasks.Apply(state.Tasks);
            OnPropertyChanged(nameof(BatchesViewLabel));
            Orders.Apply(state.Orders, state.Reorder);
        }

        Todo.Refresh();
    }

    /// <summary>Bewegungen, Bedarf, Zählungen vom Handy und Verbrauch laden auf ihrem eigenen Weg; mit <paramref name="quiet"/> behalten sie bei einem Fehler ihren Stand.</summary>
    private async Task LoadRestAsync(bool quiet)
    {
        _restDue = false;
        if (Tab == StockTab.Movements || Movements.IsLoaded)
        {
            await Movements.LoadAsync(quiet).ConfigureAwait(true);
        }

        if (CanBook)
        {
            await Demand.LoadAsync(quiet).ConfigureAwait(true);
        }

        if (CanManage)
        {
            await Count.LoadHandySessionsAsync().ConfigureAwait(true);
        }

        if (CanViewUsage && Tab == StockTab.Overview)
        {
            // Der Verbrauch steht nur in der Übersicht; an einem anderen Ort lädt er beim nächsten Wechsel dorthin.
            await Usage.LoadAsync(quiet).ConfigureAwait(true);
        }

        OnPropertyChanged(nameof(ShowContent));
    }
}
