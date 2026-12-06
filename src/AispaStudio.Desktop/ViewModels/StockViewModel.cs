using System.Collections.ObjectModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Orte des Lagers (ADR 0098, T-061). Die Schiene hat vier Reiter: <see cref="Overview"/> („Zu tun“, bis T-109 „Übersicht“), <see cref="Stock"/>, <see cref="Orders"/> (mit der Bedarfsprüfung) und <see cref="Count"/>.
/// <see cref="Tasks"/> (Chargen) und <see cref="Movements"/> sind Sichten im Bestand, <see cref="Places"/> und <see cref="Suppliers"/> die Seite „Einrichtung“, <see cref="Usage"/> ist ein
/// Abschnitt der Übersicht. Alle Werte bleiben Sprungadressen: <see cref="StockViewModel.SetTab"/> führt mit jedem an den heutigen Ort.
/// </summary>
public enum StockTab
{
    Overview,
    Stock,
    Movements,
    Count,
    Places,
    Tasks,
    Suppliers,
    Orders,
    Usage,
}

/// <summary>Standort in der Auswahl.</summary>
public sealed record StockLocationChoice(Guid Id, string Name)
{
    public override string ToString() => Name;
}

/// <summary>Lagerort-Filter von Bestand und Bewegungen; ohne Kennung steht der Eintrag für „Alle Lagerorte“.</summary>
public sealed record PlaceChoice(Guid? Id, string Name)
{
    public override string ToString() => Name;
}

/// <summary>
/// Lager (R05 Slice 101, ADR 0084; Aufbau seit ADR 0098), native Maske: über allen Reitern die Kennzahlen (T-109), die Reiter Zu tun („Was ist zu tun“, Verbrauch), Bestand (Sichten Material mit „Material anlegen“, Chargen und
/// Bewegungen), Bestellen und Inventur; Lagerorte und Lieferanten stehen auf der Seite „Einrichtung“. Verbrauch und Verkauf bucht das System selbst; von Hand kommen Wareneingang, Nachfüllen, Umbuchen,
/// Korrektur und die Inventur. Die Maske zeigt nur an und sendet; gerechnet wird in der API. Chargen, Inventur, Lagerorte und Bestellungen gibt es nur mit ManageLocation, Material und Lieferanten
/// nur mit ManageCatalog, den Verbrauch nur mit ViewFinance; die API prüft ohnehin.
/// Die Bedarfsprüfung steht im Reiter Bestellen (mit Book), die Chargen-Rückverfolgung in der Sicht Bewegungen (mit ManageLocation), die Lieferung in den Bestellungen.
/// </summary>
public sealed partial class StockViewModel : ViewModelBase, INativeArea
{
    private readonly SynchronizationContext? _ui = SynchronizationContext.Current;
    private List<LocationDto> _locations = [];
    private Guid? _pendingItem;
    private bool _switching;
    private bool _reverting;
    private int _locationVersion;
    private int _levelsVersion;
    private readonly bool _isLeadership;
    private readonly ISettingsStore _settings;
    private StockTab _tabBeforeSetup = StockTab.Overview;
    private bool _usageRequested;

    public StockViewModel(IWorkstationApi api, CurrentUser user, TimeProvider time, ILiveUpdates? live = null, ISettingsStore? settings = null, ToastState? toast = null)
    {
        Toast = toast ?? new ToastState(time);
        _settings = settings ?? new MemorySettingsStore();
        Api = api;
        Time = time;
        CanViewUsage = user.Rights.Contains(AccessRight.ViewFinance);
        CanBook = user.Rights.Contains(AccessRight.Book);
        CanManage = user.Rights.Contains(AccessRight.ManageLocation);
        CanCatalog = user.Rights.Contains(AccessRight.ManageCatalog);
        _isLeadership = user.Access?.Role is StaffRole.Owner or StaffRole.GeneralManager;
        Todo = new StockTodoViewModel(this);
        Overview = new StockOverviewViewModel(this);
        ItemForm = new StockItemFormViewModel(this, api);
        Booking = new MovementBookingViewModel(this, api);
        Movements = new StockMovementsViewModel(this, time);
        Count = new StockCountViewModel(this);
        PlacesAdmin = new StoragePlacesViewModel(this);
        Tasks = new StockTasksViewModel(this);
        SuppliersAdmin = new StockSuppliersViewModel(this);
        Orders = new StockOrdersViewModel(this);
        Demand = new StockDemandViewModel(this, time);
        BatchTrace = new StockBatchTraceViewModel(this);
        Usage = new StockUsageViewModel(this, time);
        if (live is not null)
        {
            live.OperationsChanged += OnOperationsLive;
        }
    }

    public string Title => "Lager";

    internal IWorkstationApi Api { get; }

    internal TimeProvider Time { get; }

    /// <summary>Der Toast der Shell für Bestätigungen und das Speichern von Dateien („Ordner öffnen“).</summary>
    public ToastState Toast { get; }

    /// <summary>Der Abschnitt „Verbrauch“ der Übersicht (Soll und Ist) zeigt Kennzahlen der Leitung (ViewFinance).</summary>
    public bool CanViewUsage { get; }

    public bool CanBook { get; }

    /// <summary>Inventur und Lagerorte (ManageLocation).</summary>
    public bool CanManage { get; }

    /// <summary>„Material anlegen“ (ManageCatalog).</summary>
    public bool CanCatalog { get; }

    /// <summary>Reiter „Bestellen“: mit Lagerrecht ganz, mit Buchungsrecht nur die Bedarfsprüfung (T-025).</summary>
    public bool CanSeeOrdersTab => CanManage || CanBook;

    public StockTodoViewModel Todo { get; }

    /// <summary>Die Sicht „Material“ im Bestand mit der Liste, ihrer Suche und dem Seitenpanel einer Zeile.</summary>
    public StockOverviewViewModel Overview { get; }

    public StockItemFormViewModel ItemForm { get; }

    public MovementBookingViewModel Booking { get; }

    public StockMovementsViewModel Movements { get; }

    public StockCountViewModel Count { get; }

    public StoragePlacesViewModel PlacesAdmin { get; }

    public StockTasksViewModel Tasks { get; }

    public StockSuppliersViewModel SuppliersAdmin { get; }

    public StockOrdersViewModel Orders { get; }

    public StockDemandViewModel Demand { get; }

    public StockBatchTraceViewModel BatchTrace { get; }

    public StockUsageViewModel Usage { get; }

    public ObservableCollection<StockLocationChoice> Locations { get; } = [];

    public ObservableCollection<PlaceChoice> PlaceFilter { get; } = [];

    internal IReadOnlyList<StockItemDto> Items { get; private set; } = [];

    internal IReadOnlyList<StoragePlaceDto> Places { get; private set; } = [];

    internal IReadOnlyList<StockSupplierDto> Suppliers { get; private set; } = [];

    internal StockOverviewDto? OverviewData { get; private set; }

    internal StockBatchesDto? BatchData { get; private set; }

    internal StoragePlaceLevelsDto? LevelData { get; private set; }

    internal StoragePlaceDto? MainPlace => Places.FirstOrDefault(p => p.Kind == StoragePlaceKind.Main);

    internal LocationDto? Location => _locations.FirstOrDefault(l => l.Id == SelectedLocation?.Id);

    internal Guid? PlaceFilterId => SelectedPlace?.Id;

    [ObservableProperty]
    public partial StockLocationChoice? SelectedLocation { get; set; }

    [ObservableProperty]
    public partial PlaceChoice? SelectedPlace { get; set; }

    /// <summary>Der gezeigte Ort; <see cref="StockTab.Usage"/> steht hier nie, der Verbrauch ist ein Abschnitt der Übersicht.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOverviewTab), nameof(IsStockTab), nameof(IsOrdersTab), nameof(IsCountTab), nameof(IsItemsView), nameof(IsBatchesView), nameof(IsMovementsView),
        nameof(IsSetup), nameof(IsPlacesSetup), nameof(IsSuppliersSetup), nameof(ShowSetupButton), nameof(ShowPlaceFilter), nameof(ShowBookButton), nameof(ShowSearch))]
    public partial StockTab Tab { get; private set; } = StockTab.Overview;

    public bool IsOverviewTab => Tab == StockTab.Overview;

    /// <summary>Der Reiter „Bestand“ mit seinen drei Sichten.</summary>
    public bool IsStockTab => Tab is StockTab.Stock or StockTab.Tasks or StockTab.Movements;

    public bool IsOrdersTab => Tab == StockTab.Orders;

    public bool IsCountTab => Tab == StockTab.Count;

    /// <summary>Sicht „Material“ im Bestand: die Liste mit „Material anlegen“.</summary>
    public bool IsItemsView => Tab == StockTab.Stock;

    /// <summary>Sicht „Chargen“ im Bestand (ManageLocation).</summary>
    public bool IsBatchesView => Tab == StockTab.Tasks;

    /// <summary>Sicht „Bewegungen“ im Bestand, mit der Chargen-Rückverfolgung.</summary>
    public bool IsMovementsView => Tab == StockTab.Movements;

    /// <summary>Die Seite „Einrichtung“ (Lagerorte, Lieferanten) ersetzt die Schiene, bis „Zurück“ sie schließt.</summary>
    public bool IsSetup => Tab is StockTab.Places or StockTab.Suppliers;

    public bool IsPlacesSetup => Tab == StockTab.Places;

    public bool IsSuppliersSetup => Tab == StockTab.Suppliers;

    /// <summary>„Einrichtung“ gibt es mit dem Recht für den Standort (Lagerorte) oder für den Katalog (Lieferanten).</summary>
    public bool CanSetup => CanManage || CanCatalog;

    /// <summary>Mit beiden Rechten wechselt in der Einrichtung eine Schiene zwischen Lagerorten und Lieferanten; mit einem steht nur dessen Inhalt da.</summary>
    public bool HasSetupChoice => CanManage && CanCatalog;

    public bool ShowSetupButton => CanSetup && !IsSetup;

    /// <summary>Das Feld „Material suchen oder scannen“ steht, wo man scannen darf, sonst nur dort, wo es etwas zu suchen gibt; in der Einrichtung fehlt es.</summary>
    public bool ShowSearch => !IsSetup && (CanScan || Tab is StockTab.Overview or StockTab.Stock);

    /// <summary>Die Sicht „Chargen“ nennt, wie viele Chargen zu erledigen sind; die Zahl steht auch, während eine andere Sicht gewählt ist.</summary>
    public string BatchesViewLabel => Tasks.OpenCount > 0 ? $"Chargen ({Tasks.OpenCount})" : "Chargen";

    public bool HasSeveralLocations => Locations.Count > 1;

    /// <summary>Der Lagerort-Filter gilt für Bestand und Bewegungen und erscheint erst bei mehreren Lagerorten; die Inventur wählt ihren Lagerort selbst.</summary>
    public bool ShowPlaceFilter => Places.Count > 1 && Tab is StockTab.Stock or StockTab.Movements;

    /// <summary>„Bewegung buchen“ steht in der Übersicht und im Bestand.</summary>
    public bool ShowBookButton => CanBook && Tab is StockTab.Overview or StockTab.Stock;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmpty), nameof(ShowContent))]
    public partial bool IsLoaded { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoadError), nameof(ShowContent))]
    public partial string? LoadError { get; private set; }

    public bool HasLoadError => LoadError is not null;

    /// <summary>Es gibt keinen Standort, an dem ein Lager geführt werden könnte.</summary>
    public bool ShowEmpty => IsLoaded && Locations.Count == 0 && !HasLoadError;

    public bool ShowContent => IsLoaded && Location is not null && !HasLoadError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string? Message { get; private set; }

    public bool HasMessage => Message is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    public bool HasUnsavedChanges => ItemForm.IsDirty || PlacesAdmin.HasUnsavedChanges || Count.HasUnsavedChanges || SuppliersAdmin.HasUnsavedChanges || Orders.HasUnsavedChanges;

    [RelayCommand]
    public async Task LoadAsync()
    {
        LoadError = null;
        var locations = await Api.GetAsync<List<LocationDto>>("api/locations").ConfigureAwait(true);
        if (locations.Value is not { } known)
        {
            LoadError = locations.Error ?? "Das Lager wurde nicht geladen.";
            return;
        }

        _locations = known;
        _switching = true;
        Locations.Clear();
        foreach (var location in known)
        {
            Locations.Add(new StockLocationChoice(location.Id, location.Name));
        }

        SelectedLocation = Locations.FirstOrDefault();
        _switching = false;
        OnPropertyChanged(nameof(HasSeveralLocations));
        if (Location is null)
        {
            IsLoaded = true;
            return;
        }

        if (!await LoadItemsAsync().ConfigureAwait(true) || !await LoadLocationAsync(withRooms: true).ConfigureAwait(true))
        {
            return;
        }

        IsLoaded = true;
        OnPropertyChanged(nameof(ShowContent));
        ApplyPendingItem();
    }

    public Task EnsureLoadedAsync() => IsLoaded ? Task.CompletedTask : LoadAsync();

    /// <summary>
    /// Die Bestätigung einer eigenen Aktion, z. B. nach dem Speichern oder Senden eines PDFs (PDF-Ausgaben F), als Toast unten: eine Zeile, ohne Schlusspunkt, 5 Sekunden
    /// (design.md 5.10, meldungen.md M1). Ein Hinweis, der stehen bleiben soll, geht über <see cref="ShowNotice"/>.
    /// </summary>
    internal void ShowMessage(string message)
    {
        Message = null;
        Error = null;
        ShowToast(message.TrimEnd('.'), null);
    }

    /// <summary>Ein Hinweis zum Ergebnis, der stehen bleibt, bis man ihn schließt (z. B. „Es ist nichts zu bestellen“): die InfoBar „Erfolg“ der Maske.</summary>
    internal void ShowNotice(string message)
    {
        Message = message;
        Error = null;
    }

    /// <summary>
    /// Lädt Material und Bestand des Standorts neu (nach jeder Buchung); <paramref name="message"/> erscheint danach als Toast, mit <paramref name="isNotice"/> als stehender Hinweis.
    /// Eingaben in der Zählliste und in den Formularen bleiben stehen.
    /// </summary>
    public async Task ReloadAsync(string? message = null, bool isNotice = false)
    {
        if (message is not null)
        {
            if (isNotice)
            {
                ShowNotice(message);
            }
            else
            {
                ShowMessage(message);
            }
        }

        if (!await LoadItemsAsync().ConfigureAwait(true))
        {
            return;
        }

        await LoadLocationAsync(withRooms: false).ConfigureAwait(true);
    }

    private async Task<bool> LoadItemsAsync()
    {
        // Material, Artikel und Lieferanten gleichzeitig (ADR 0113, Punkt 7.2); ausgewertet wird wie bisher erst das Material.
        var itemsTask = Api.GetAsync<List<StockItemDto>>("api/stock/items");
        var articlesTask = CanCatalog ? Api.GetAsync<List<ArticleDto>>("api/pos/articles") : null;
        var suppliersTask = CanCatalog ? Api.GetAsync<List<StockSupplierDto>>("api/stock/suppliers") : null;
        await Task.WhenAll(itemsTask, articlesTask ?? Task.CompletedTask, suppliersTask ?? Task.CompletedTask).ConfigureAwait(true);
        var items = await itemsTask.ConfigureAwait(true);
        if (items.Value is not { } known)
        {
            LoadError = items.Error ?? "Das Material wurde nicht geladen.";
            return false;
        }

        Items = known;
        BatchTrace.RebuildItems(Items);
        if (articlesTask is not null && suppliersTask is not null)
        {
            var articles = await articlesTask.ConfigureAwait(true);
            ItemForm.SetArticles(articles.Value ?? []);
            var suppliers = await suppliersTask.ConfigureAwait(true);
            if (suppliers.Value is { } loaded)
            {
                Suppliers = loaded;
                ItemForm.SetSuppliers(Suppliers);
                SuppliersAdmin.Rebuild();
            }
            else
            {
                // Der alte Stand bleibt: eine leere Liste sähe aus, als gäbe es keine Lieferanten mehr.
                Error = suppliers.Error ?? "Die Lieferanten wurden nicht geladen.";
            }
        }

        return true;
    }

    /// <summary>Die Abfrage nur mit dem Recht dazu; sonst gleich <c>null</c>.</summary>
    private static async Task<ApiResult<T>?> IfAllowed<T>(bool allowed, Func<Task<ApiResult<T>>> load) =>
        allowed ? await load().ConfigureAwait(true) : null;

    private async Task<bool> LoadLocationAsync(bool withRooms)
    {
        if (Location is not { } location)
        {
            return false;
        }

        // Eine spätere Ladung (anderer Standort, neuer Stand) macht die Antworten dieser ungültig; sie werden verworfen.
        var version = ++_locationVersion;
        var path = $"api/stock/locations/{location.Id}";
        // Die sechs Abfragen des Standorts gleichzeitig (ADR 0113, Punkt 7.2); die Füllstände eines Lagerorts brauchen die Lagerorte und kommen danach.
        var overviewTask = Api.GetAsync<StockOverviewDto>(path);
        var batchesTask = Api.GetAsync<StockBatchesDto>($"{path}/batches");
        var placesTask = Api.GetAsync<List<StoragePlaceDto>>($"{path}/storage-places");
        var tasksTask = IfAllowed(CanManage, () => Api.GetAsync<StockExpiryTasksDto>($"{path}/expiry-tasks"));
        var ordersTask = IfAllowed(CanManage, () => Api.GetAsync<List<PurchaseOrderDto>>($"{path}/orders"));
        var reorderTask = IfAllowed(CanManage, () => Api.GetAsync<List<ReorderSuggestionDto>>($"{path}/reorder"));
        await Task.WhenAll(overviewTask, batchesTask, placesTask, tasksTask, ordersTask, reorderTask).ConfigureAwait(true);
        var overview = await overviewTask.ConfigureAwait(true);
        var batches = await batchesTask.ConfigureAwait(true);
        var places = await placesTask.ConfigureAwait(true);
        var tasks = await tasksTask.ConfigureAwait(true);
        var orders = await ordersTask.ConfigureAwait(true);
        var reorder = await reorderTask.ConfigureAwait(true);
        if (version != _locationVersion)
        {
            return false;
        }

        if (overview.Value is null || places.Value is null)
        {
            LoadError = "Der Bestand konnte nicht geladen werden.";
            return false;
        }

        LoadError = null;
        OverviewData = overview.Value;
        BatchData = batches.Value;
        Places = places.Value;
        RebuildPlaceFilter();
        if (PlaceFilterId is { } placeId)
        {
            var levelsVersion = ++_levelsVersion;
            var levels = await Api.GetAsync<StoragePlaceLevelsDto>($"{path}/storage-places/{placeId}/levels").ConfigureAwait(true);
            if (version != _locationVersion)
            {
                return false;
            }

            if (levelsVersion == _levelsVersion)
            {
                LevelData = levels.Value;
            }
        }
        else
        {
            _levelsVersion++;
            LevelData = null;
        }

        if (withRooms && CanManage)
        {
            await PlacesAdmin.LoadRoomsAsync().ConfigureAwait(true);
            if (version != _locationVersion)
            {
                return false;
            }
        }

        Overview.Refresh();
        Booking.Rebuild();
        Count.Rebuild();
        if (CanManage)
        {
            PlacesAdmin.Rebuild();
            Tasks.Apply(tasks?.Value);
            OnPropertyChanged(nameof(BatchesViewLabel));
            Orders.Apply(orders?.Value, reorder?.Value);
        }

        Todo.Refresh();

        if (Tab == StockTab.Movements || Movements.IsLoaded)
        {
            await Movements.LoadAsync().ConfigureAwait(true);
        }

        if (CanBook)
        {
            await Demand.LoadAsync().ConfigureAwait(true);
        }

        if (CanManage)
        {
            await Count.LoadHandySessionsAsync().ConfigureAwait(true);
        }

        if (CanViewUsage && Tab == StockTab.Overview)
        {
            // Der Verbrauch steht nur in der Übersicht; an einem anderen Ort lädt er beim nächsten Wechsel dorthin.
            await Usage.LoadAsync().ConfigureAwait(true);
        }

        OnPropertyChanged(nameof(ShowContent));
        return true;
    }

    /// <summary>Eine Zählung vom Handy ist abgeschickt oder geschlossen worden: die Liste in der Inventur folgt dem Stand.</summary>
    private void OnOperationsLive(Guid locationId, OperationsChangeKind kind)
    {
        if (kind == OperationsChangeKind.Stock && CanManage && IsLoaded && Location?.Id == locationId)
        {
            _ = Count.LoadHandySessionsAsync();
        }
    }

    private void RebuildPlaceFilter()
    {
        var keep = SelectedPlace?.Id;
        _switching = true;
        PlaceFilter.Clear();
        PlaceFilter.Add(new PlaceChoice(null, "Alle Lagerorte"));
        foreach (var place in Places)
        {
            PlaceFilter.Add(new PlaceChoice(place.Id, place.IsActive ? place.Name : $"{place.Name} (deaktiviert)"));
        }

        SelectedPlace = PlaceFilter.FirstOrDefault(p => p.Id == keep) ?? PlaceFilter[0];
        _switching = false;
        OnPropertyChanged(nameof(ShowPlaceFilter));
    }

    [RelayCommand]
    private void ShowOverview() => SetTab(StockTab.Overview);

    [RelayCommand]
    private void ShowStock() => SetTab(StockTab.Stock);

    [RelayCommand]
    private void ShowMovements() => SetTab(StockTab.Movements);

    [RelayCommand]
    private void ShowCount() => SetTab(StockTab.Count);

    [RelayCommand]
    private void ShowPlaces() => SetTab(StockTab.Places);

    [RelayCommand]
    private void ShowTasks() => SetTab(StockTab.Tasks);

    [RelayCommand]
    private void ShowSuppliers() => SetTab(StockTab.Suppliers);

    [RelayCommand]
    private void ShowOrders() => SetTab(StockTab.Orders);

    [RelayCommand]
    private void ShowUsage() => SetTab(StockTab.Usage);

    /// <summary>„Einrichtung“ öffnet die Lagerorte, ohne das Recht für den Standort die Lieferanten.</summary>
    [RelayCommand]
    private void OpenSetup() => SetTab(CanManage ? StockTab.Places : StockTab.Suppliers);

    /// <summary>„Zurück“ in der Einrichtung führt an den Ort, von dem man kam.</summary>
    [RelayCommand]
    private void CloseSetup()
    {
        if (IsSetup)
        {
            SetTab(_tabBeforeSetup);
        }
    }

    /// <summary>Die Ansicht soll den Abschnitt „Verbrauch“ ins Bild holen (Sprungziel <see cref="StockTab.Usage"/>).</summary>
    public event Action? UsageRequested;

    /// <summary>Nimmt den offenen Wunsch, den Verbrauch zu zeigen; eine Ansicht, die erst nach dem Sprung entsteht, fragt hier nach.</summary>
    internal bool TakeUsageRequest()
    {
        var requested = _usageRequested;
        _usageRequested = false;
        return requested;
    }

    /// <summary>
    /// Führt an einen Ort des Lagers; jeder Wert von <see cref="StockTab"/> bleibt gültig (ADR 0098): Chargen und Bewegungen öffnen ihre Sicht im Bestand, Lagerorte und Lieferanten die Einrichtung,
    /// Verbrauch die Übersicht mit ihrem Abschnitt. Chargen, Inventur und Lagerorte gibt es nur mit ManageLocation, Lieferanten nur mit ManageCatalog, den Verbrauch nur mit ViewFinance.
    /// „Bestellen“ öffnet schon, wer buchen darf (Bedarfsprüfung, T-025); Bestellvorschlag und Bestellungen darin bleiben bei ManageLocation.
    /// </summary>
    public void SetTab(StockTab tab)
    {
        if ((tab is StockTab.Count or StockTab.Places or StockTab.Tasks && !CanManage) || (tab == StockTab.Orders && !CanManage && !CanBook)
            || (tab == StockTab.Suppliers && !CanCatalog) || (tab == StockTab.Usage && !CanViewUsage))
        {
            return;
        }

        if (tab != StockTab.Stock)
        {
            // „Einem Material zuordnen“ gilt nur im Bestand, wo „Ändern“ steht.
            _barcodeToAssign = null;
        }

        var showUsage = tab == StockTab.Usage;
        if (showUsage)
        {
            tab = StockTab.Overview;
        }

        if (tab is StockTab.Places or StockTab.Suppliers && !IsSetup)
        {
            _tabBeforeSetup = Tab;
        }

        var entersOverview = tab == StockTab.Overview && Tab != StockTab.Overview;
        Tab = tab;
        if (tab == StockTab.Movements && Location is not null)
        {
            _ = Movements.LoadAsync();
        }

        if (CanViewUsage && Location is not null && (entersOverview || (showUsage && !Usage.IsLoaded)))
        {
            _ = Usage.LoadAsync();
        }

        if (showUsage)
        {
            _usageRequested = true;
            UsageRequested?.Invoke();
        }
    }

    [RelayCommand(CanExecute = nameof(CanBook))]
    private void OpenBookingPanel() => OpenBooking(new MovementPreset(PlaceId: PlaceFilterId));

    internal void OpenBooking(MovementPreset preset)
    {
        if (CanBook)
        {
            Booking.Open(preset);
        }
    }

    internal Task<ConfirmResult> Ask(ConfirmRequest request) => AskAsync(request);

    internal void ShowError(string text)
    {
        Error = text;
        Message = null;
    }

    internal void NotifyChanged() => OnPropertyChanged(nameof(HasUnsavedChanges));

    [RelayCommand]
    private void CloseMessage() => Message = null;

    [RelayCommand]
    private void CloseError() => Error = null;

    /// <summary>„Material anlegen“ über der Liste: fragt bei ungespeicherten Änderungen im Formular, leert es und setzt den Fokus auf die Bezeichnung.</summary>
    internal async Task StartNewItemAsync()
    {
        if (!CanCatalog || !await UnsavedChanges.ConfirmLeaveAsync(Dialogs, ItemForm).ConfigureAwait(true))
        {
            return;
        }

        ItemForm.Clear();
        ItemForm.FocusTarget = StockItemFormViewModel.NameField;
    }

    /// <summary>Ein Sprung aus Kalender oder Assistent: das Material im Bestand wählen. Steht die Maske noch nicht, gilt das Ziel nach dem Laden.</summary>
    public void Open(Guid? id, string? section, string? field)
    {
        SetTab(id is null ? StockTab.Overview : StockTab.Stock);
        _pendingItem = id;
        if (IsLoaded)
        {
            ApplyPendingItem();
        }
    }

    private void ApplyPendingItem()
    {
        if (_pendingItem is { } id)
        {
            _pendingItem = null;
            Overview.Select(id);
        }
    }

    public async Task<bool> SaveChangesAsync()
    {
        if (ItemForm.IsDirty && !await ItemForm.CreateItemAsync().ConfigureAwait(true))
        {
            return false;
        }

        if (PlacesAdmin.HasUnsavedChanges && !await PlacesAdmin.SaveChangesAsync().ConfigureAwait(true))
        {
            return false;
        }

        if (SuppliersAdmin.HasUnsavedChanges && !await SuppliersAdmin.SaveChangesAsync().ConfigureAwait(true))
        {
            return false;
        }

        if (Orders.HasUnsavedChanges && !await Orders.SaveChangesAsync().ConfigureAwait(true))
        {
            return false;
        }

        return !Count.HasUnsavedChanges || await Count.BookCountAsync().ConfigureAwait(true);
    }

    public void Discard()
    {
        ItemForm.Clear();
        PlacesAdmin.Discard();
        SuppliersAdmin.Discard();
        Orders.Discard();
        Count.Discard();
    }

    partial void OnSelectedLocationChanged(StockLocationChoice? oldValue, StockLocationChoice? newValue)
    {
        if (_reverting || _switching || newValue is null || oldValue is null)
        {
            return;
        }

        if (Count.HasUnsavedChanges || PlacesAdmin.HasUnsavedChanges || Orders.HasUnsavedChanges)
        {
            // Erst fragen, dann wechseln: die Auswahl bleibt beim alten Standort, bis die Antwort da ist.
            Revert(() => SelectedLocation = oldValue);
            _ = LeaveToLocationAsync(newValue);
            return;
        }

        _ = SwitchLocationAsync();
    }

    private async Task LeaveToLocationAsync(StockLocationChoice target)
    {
        if (await UnsavedChanges.ConfirmLeaveAsync(Dialogs, this).ConfigureAwait(true))
        {
            _switching = true;
            SelectedLocation = target;
            _switching = false;
            await SwitchLocationAsync().ConfigureAwait(true);
        }
    }

    private async Task SwitchLocationAsync()
    {
        Booking.Close();
        Count.Reset();
        Orders.Reset();
        Demand.Reset();
        Usage.Reset();
        SelectedPlace = null;
        OverviewData = null;
        Places = [];
        await LoadLocationAsync(withRooms: true).ConfigureAwait(true);
    }

    partial void OnSelectedPlaceChanged(PlaceChoice? value)
    {
        if (_switching || value is null)
        {
            return;
        }

        _ = ApplyPlaceFilterAsync(value);
    }

    private async Task ApplyPlaceFilterAsync(PlaceChoice value)
    {
        if (Location is not { } location)
        {
            return;
        }

        var version = ++_levelsVersion;
        LevelData = null;
        if (value.Id is { } placeId)
        {
            var levels = await Api.GetAsync<StoragePlaceLevelsDto>($"api/stock/locations/{location.Id}/storage-places/{placeId}/levels").ConfigureAwait(true);
            if (version != _levelsVersion)
            {
                return;
            }

            LevelData = levels.Value;
        }

        Overview.Refresh();
        Movements.Refresh();
    }

    private void Revert(Action restore)
    {
        void Restore()
        {
            _reverting = true;
            try
            {
                restore();
            }
            finally
            {
                _reverting = false;
            }
        }

        if (_ui is null)
        {
            Restore();
        }
        else
        {
            _ui.Post(_ => Restore(), null);
        }
    }
}
