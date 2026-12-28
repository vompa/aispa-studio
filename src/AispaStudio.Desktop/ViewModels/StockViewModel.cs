using System.Collections.ObjectModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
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

/// <summary>Wer den Platz für die rechte Seitenleiste des Lagers belegt; es ist höchstens eine offen (design.md 5.12, T-212).</summary>
public enum StockSidePanel
{
    None,
    Detail,
    Booking,
    Item,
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
public sealed partial class StockViewModel : LocalizedViewModel, INativeArea, ITakesNewLocation
{
    private readonly SynchronizationContext? _ui = SynchronizationContext.Current;
    private List<LocationDto> _locations = [];
    private Guid? _pendingItem;
    private bool _switching;
    private bool _reverting;
    private int _locationVersion;
    private Task _lastBooking = Task.CompletedTask;
    private int _levelsVersion;
    private readonly bool _isLeadership;
    private readonly ISettingsStore _settings;
    private StockTab _tabBeforeSetup = StockTab.Overview;
    private bool _usageRequested;

    /// <summary>Der Übersetzer für die Teile des Lagers, damit sie derselben Sprache folgen (ADR 0112).</summary>
    internal ITranslator PartTranslator => Translator;

    public StockViewModel(IWorkstationApi api, CurrentUser user, TimeProvider time, ILiveUpdates? live = null, ISettingsStore? settings = null, ToastState? toast = null,
        ITranslator? translator = null)
        : base(translator)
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
        Booking = new MovementBookingViewModel(this);
        Booking.PropertyChanged += (_, _) => CatchUp(); // Auch eine zurückgenommene Eingabe ist ein Ende.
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

    /// <summary>Die Sicht „Material“ im Bestand mit der Liste, ihrer Suche und der Detailleiste einer Zeile.</summary>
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

    private Dictionary<Guid, string> _codes = [];

    /// <summary>Der Code (Barcode) des Materials für die Listen; leer, wenn es keinen hat.</summary>
    internal string CodeOf(Guid itemId) => _codes.GetValueOrDefault(itemId, "");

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
        nameof(IsSetup), nameof(IsPlacesSetup), nameof(IsSuppliersSetup), nameof(ShowSetupButton), nameof(ShowPlaceFilter), nameof(ShowBookButton), nameof(KeepsBookPlace), nameof(ShowSearch))]
    public partial StockTab Tab { get; private set; } = StockTab.Overview;

    public bool IsOverviewTab => Tab == StockTab.Overview;

    /// <summary>Die offene rechte Seitenleiste; eine neue ersetzt die offene.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDetailOpen))]
    public partial StockSidePanel RightPanel { get; private set; }

    /// <summary>Die Seitenleiste mit den Einzelheiten des gewählten Materials.</summary>
    public bool IsDetailOpen
    {
        get => RightPanel == StockSidePanel.Detail;
        set => SetRightPanel(StockSidePanel.Detail, value);
    }

    /// <summary>
    /// Öffnet <paramref name="panel"/> auf dem Platz rechts oder gibt ihn frei, wenn gerade diese Leiste ihn belegt. Verdrängt es eine Buchung oder ein Material mit eigenen Eingaben,
    /// wird erst gefragt. „Bewegung buchen“ und das Materialformular fragen schon vor dem Öffnen (<see cref="LeaveSidePanelAsync"/>), damit nie zwei Leisten offen stehen.
    /// </summary>
    internal void SetRightPanel(StockSidePanel panel, bool open)
    {
        if (open && panel != RightPanel && HasPanelEntries)
        {
            _ = ReplacePanelAsync(panel);
        }
        else if (open)
        {
            RightPanel = panel;
        }
        else if (RightPanel == panel)
        {
            RightPanel = StockSidePanel.None;
        }
    }

    /// <summary>In der offenen Leiste stehen eigene Eingaben.</summary>
    private bool HasPanelEntries => RightPanel switch
    {
        StockSidePanel.Booking => Booking.HasUnsavedChanges,
        StockSidePanel.Item => ItemForm.IsDirty,
        _ => false,
    };

    private async Task ReplacePanelAsync(StockSidePanel panel)
    {
        if (!await LeaveSidePanelAsync().ConfigureAwait(true))
        {
            return;
        }

        RightPanel = panel;
        if (panel == StockSidePanel.Detail)
        {
            Overview.RequestDetailFocus();
        }
    }

    /// <summary>
    /// Darf die offene Buchung weg? Ohne eigene Eingaben sofort, sonst nach der Rückfrage „Bewegung noch buchen?“; „Buchen“ bucht, „Abbrechen“ lässt sie unverändert. „Abbrechen“ hat den
    /// Anfangsfokus: ein gewohnheitsmäßiges Enter bucht nie.
    /// </summary>
    internal Task<bool> LeaveBookingAsync() =>
        UnsavedChanges.ConfirmLeaveAsync(Dialogs, Booking, Translator, T(TextKeys.Keys.Movement.BookingPanel.BookButton.Content), focusCancel: true,
            title: T(TextKeys.Keys.Movement.Booking.LeaveTitle), message: T(TextKeys.Keys.Movement.Booking.LeaveMessage, new { area = Booking.Title }));

    /// <summary>Darf das Materialformular weg? Wie <see cref="LeaveBookingAsync"/>; „Speichern“ legt an bzw. speichert.</summary>
    internal Task<bool> LeaveItemFormAsync() => UnsavedChanges.ConfirmLeaveAsync(Dialogs, ItemForm, Translator);

    /// <summary>Darf die rechte Seite neu belegt werden? Fragt nach den Eingaben in „Bewegung buchen“ bzw. im Materialformular; höchstens eines davon steht offen.</summary>
    internal async Task<bool> LeaveSidePanelAsync() => await LeaveBookingAsync().ConfigureAwait(true) && await LeaveItemFormAsync().ConfigureAwait(true);

    /// <summary>Die offene Buchung bzw. das offene Materialformular hat die Detailleiste ersetzt: nach dem Schließen gehört der Fokus auf die Materialzeile (5.12 Punkt 9).</summary>
    internal bool OpenedFromDetail { get; private set; }

    partial void OnRightPanelChanged(StockSidePanel oldValue, StockSidePanel newValue)
    {
        var backToRow = OpenedFromDetail && newValue == StockSidePanel.None;
        OpenedFromDetail = oldValue == StockSidePanel.Detail && newValue is StockSidePanel.Booking or StockSidePanel.Item;
        if (backToRow)
        {
            Overview.RequestRowReturn();
        }

        if (newValue != StockSidePanel.Booking)
        {
            Booking.Close();
        }

        if (oldValue == StockSidePanel.Item)
        {
            ItemForm.Clear();
        }

        Overview.NotifyDetailChanged();
        CatchUp();
    }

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

    /// <summary>Auf den Reitern ohne „Bewegung buchen“ bleibt der Platz des Knopfs frei, damit der Kopf gleich hoch bleibt.</summary>
    public bool KeepsBookPlace => CanBook && !ShowBookButton && !IsSetup;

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

    /// <summary>Hinweis der API zu einem gespeicherten Material (z. B. falsche Prüfziffer des Codes): bleibt stehen, bis man ihn schließt; gespeichert ist schon.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasItemWarning))]
    public partial string? ItemWarning { get; private set; }

    public bool HasItemWarning => ItemWarning is not null;

    internal void ShowItemWarning(IReadOnlyList<string>? warnings) => ItemWarning = warnings is { Count: > 0 } ? string.Join(' ', warnings) : null;

    internal void ClearItemWarning() => ItemWarning = null;

    [RelayCommand]
    private void CloseItemWarning() => ClearItemWarning();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    public bool HasUnsavedChanges => ItemForm.IsDirty || PlacesAdmin.HasUnsavedChanges || Count.HasUnsavedChanges || SuppliersAdmin.HasUnsavedChanges || Orders.HasUnsavedChanges;

    [RelayCommand]
    public Task LoadAsync() => WhileBusyAsync(LoadCoreAsync);

    private async Task LoadCoreAsync()
    {
        LoadError = null;
        var locations = await Api.GetAsync<List<LocationDto>>("api/locations").ConfigureAwait(true);
        if (locations.Value is not { } known)
        {
            LoadError = locations.Error ?? T(TextKeys.Keys.Stock.View.LoadError);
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

    public Task EnsureLoadedAsync() => IsLoaded ? ReopenAsync() : LoadAsync();

    public void AddLocation(LocationDto location)
    {
        if (!IsLoaded)
        {
            return;
        }

        if (Location is null)
        {
            IsLoaded = false; // Der erste Standort des Betriebs: Beim nächsten Öffnen lädt die Seite ihn ganz.
            return;
        }

        _locations.Add(location);
        Locations.Add(new StockLocationChoice(location.Id, location.Name));
        OnPropertyChanged(nameof(HasSeveralLocations));
    }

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

    /// <summary>Wie <see cref="ShowMessage"/> nach dem Speichern einer Maske mit Speichern-Leiste: die Bestätigung steht an der Leiste.</summary>
    internal void ShowSaved(string message)
    {
        Message = null;
        Error = null;
        Toast.ShowSaved(message);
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
    public Task ReloadAsync(string? message = null, bool isNotice = false) => WhileBusyAsync(() => ReloadCoreAsync(message, isNotice));

    /// <summary>
    /// Eigene Lagerbuchungen gehen nacheinander hinaus, auch „Inventur buchen“: Jene rechnen sich in die Zählung ein, diese sendet das Gezählte absolut.
    /// </summary>
    internal async Task<T> InOrderAsync<T>(Func<Task<T>> book)
    {
        var before = _lastBooking;
        var done = new TaskCompletionSource();
        _lastBooking = done.Task;
        await before.ConfigureAwait(true);
        try
        {
            return await book().ConfigureAwait(true);
        }
        finally
        {
            done.SetResult();
        }
    }

    /// <summary>Bucht Bewegungen und rechnet sie in eine laufende Zählung ein.</summary>
    internal Task<ApiResult<List<StockMovementDto>>> PostMovementsAsync(Guid locationId, StockMovementInput body) => InOrderAsync(async () =>
    {
        var result = await Api.PostAsync<List<StockMovementDto>>($"api/stock/locations/{locationId}/movements", body).ConfigureAwait(true);
        Count.Include(result.Value ?? []);
        if (result.Status == 0)
        {
            Count.MarkUnclear();
        }

        return result;
    });

    private async Task ReloadCoreAsync(string? message, bool isNotice)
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
        var state = await FetchItemsAsync().ConfigureAwait(true);
        if (state.Items is null)
        {
            LoadError = state.ItemsError ?? T(TextKeys.Keys.Stock.View.LoadError2);
            _itemsDue = true;
            return false;
        }

        Apply(state);
        _itemsDue = !state.IsComplete && _itemsDue;
        return true;
    }

    private async Task<bool> LoadLocationAsync(bool withRooms)
    {
        if (Location is not { } location)
        {
            return false;
        }

        // Eine spätere Ladung (anderer Standort, neuer Stand) macht die Antworten dieser ungültig; sie werden verworfen.
        var version = ++_locationVersion;
        var changes = _changes;
        var state = await FetchLocationAsync(location.Id).ConfigureAwait(true);
        if (version != _locationVersion)
        {
            return false;
        }

        if (state.Overview is null || state.Places is null)
        {
            LoadError = T(TextKeys.Keys.Stock.View.LoadError3);
            return false;
        }

        Apply(state);
        if (withRooms && CanManage)
        {
            await PlacesAdmin.LoadRoomsAsync().ConfigureAwait(true);
            if (version != _locationVersion)
            {
                return false;
            }
        }

        _shownChanges = changes;
        Rebuild(state);
        await LoadRestAsync(quiet: false).ConfigureAwait(true);
        return true;
    }

    private void RebuildPlaceFilter()
    {
        var keep = SelectedPlace?.Id;
        _switching = true;
        PlaceFilter.Clear();
        PlaceFilter.Add(new PlaceChoice(null, T(TextKeys.Keys.Stock.View.AllPlaces)));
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
        if (tab != Tab)
        {
            IsDetailOpen = false;
        }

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

        CatchUp();
    }

    [RelayCommand(CanExecute = nameof(CanBook))]
    private void OpenBookingPanel() => OpenBooking(new MovementPreset(PlaceId: PlaceFilterId));

    /// <summary>Öffnet „Bewegung buchen“ mit dieser Vorbelegung; eine offene Buchung mit eigenen Eingaben wird nicht ungefragt überschrieben.</summary>
    internal void OpenBooking(MovementPreset preset)
    {
        if (!CanBook)
        {
            return;
        }

        if (Booking.HasUnsavedChanges || ItemForm.IsDirty)
        {
            _ = ReplaceEntriesAsync(preset);
        }
        else
        {
            Booking.Open(preset);
        }
    }

    private async Task ReplaceEntriesAsync(MovementPreset preset)
    {
        if (await LeaveSidePanelAsync().ConfigureAwait(true))
        {
            Booking.Open(preset);
        }
    }

    internal async Task<ConfirmResult> Ask(ConfirmRequest request)
    {
        ConfirmResult? answer = null;
        await WhileBusyAsync(async () => answer = await AskAsync(request).ConfigureAwait(true)).ConfigureAwait(true);
        return answer!;
    }

    internal void ShowError(string text)
    {
        Error = text;
        Message = null;
    }

    internal void NotifyChanged()
    {
        OnPropertyChanged(nameof(HasUnsavedChanges));
        CatchUp();
    }

    [RelayCommand]
    private void CloseMessage() => Message = null;

    [RelayCommand]
    private void CloseError() => Error = null;

    /// <summary>„Material anlegen“ über der Liste: fragt bei eigenen Eingaben in der offenen Leiste und öffnet das leere Formular mit dem Fokus auf der Bezeichnung.</summary>
    internal async Task StartNewItemAsync()
    {
        if (!CanCatalog || !await LeaveSidePanelAsync().ConfigureAwait(true))
        {
            return;
        }

        ItemForm.StartNew();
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
        CatchUp();
    }

    partial void OnSelectedLocationChanged(StockLocationChoice? oldValue, StockLocationChoice? newValue)
    {
        if (_reverting || _switching || newValue is null || oldValue is null)
        {
            return;
        }

        if (Count.HasUnsavedChanges || PlacesAdmin.HasUnsavedChanges || Orders.HasUnsavedChanges || Booking.HasUnsavedChanges)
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
        // Die Buchung gehört zum Standort, zählt aber nicht zu den Änderungen der Maske (sonst buchte „Speichern“ beim Verlassen des Bereichs): sie wird für sich gefragt.
        if (await LeaveBookingAsync().ConfigureAwait(true) && await UnsavedChanges.ConfirmLeaveAsync(Dialogs, this).ConfigureAwait(true))
        {
            _switching = true;
            SelectedLocation = target;
            _switching = false;
            await SwitchLocationAsync().ConfigureAwait(true);
        }
    }

    private Task SwitchLocationAsync() => WhileBusyAsync(SwitchLocationCoreAsync);

    private async Task SwitchLocationCoreAsync()
    {
        IsDetailOpen = false;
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
        if (Tab == StockTab.Movements || Movements.IsLoaded)
        {
            await Movements.LoadAsync().ConfigureAwait(true);
        }
    }

    internal void Revert(Action restore)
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
