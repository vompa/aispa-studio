using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using Avalonia.Utilities;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Gruppe im Balken der Verwaltung (R05 Slice 125, Brief 6): die erlaubten Masken, von denen <see cref="LastArea"/> beim Zurückkehren wieder gewählt wird.</summary>
public sealed record AdminGroup(string Key, string Title, string Icon, IReadOnlyList<AdminArea> Areas)
{
    /// <summary>Titel in der gewählten Sprache; wechselt mit ihr.</summary>
    public string Title { get; set; } = Title;

    public AdminArea LastArea { get; set; } = Areas[0];

    /// <summary>Die Reiterzeile steht nur bei mehreren Masken.</summary>
    public bool HasTabs => Areas.Count > 1;
}

/// <summary>
/// Ein Bereich der Verwaltung (docs/umsetzung/masken-inventar.md) mit seiner nativen Maske. Seite und Reiter sind die Schlüssel, mit denen Kalender und Assistent
/// dorthin springen (<c>masterData</c>/<c>treatments</c>, <c>stock</c>).
/// </summary>
public sealed record AdminArea(string Title, string Page, string? Tab)
{
    /// <summary>Titel in der gewählten Sprache; wechselt mit ihr.</summary>
    public string Title { get; set; } = Title;

    /// <summary>Gleich ist ein Bereich über Seite und Reiter: der Titel wechselt mit der Sprache und darf kein Nachschlagen brechen.</summary>
    public bool Equals(AdminArea? other) => other is not null && Page == other.Page && Tab == other.Tab;

    public override int GetHashCode() => HashCode.Combine(Page, Tab);

    /// <summary>Sprachunabhängige Kennung: der Reiter, sonst die Seite.</summary>
    public string Key => Tab ?? Page;

    public override string ToString() => Title;
}

/// <summary>
/// Seite „Verwaltung“ (R05 Slice 93, ADR 0084; Slice 125: Balken statt Liste): oben die Gruppen der Bereiche, die die angemeldete Person sehen darf, darunter der gewählte Bereich. Native Masken (zuerst
/// Firmendaten, Standorte, Schließzeiten, Raumsperren, Kalender-Abos, Behandlungen; jede setzt <see cref="INativeArea"/> um) zeigt die App selbst. Seit Slice 103 gibt es keine
/// eingebettete Verwaltung mehr: ein Sprung ohne Recht oder ohne Ziel öffnet die erste erlaubte Maske mit einem Hinweis (<see cref="Notice"/>). Wer eine Maske mit ungespeicherten Änderungen verlässt, wird gefragt (<see cref="UnsavedChanges"/>). Der Balken blendet nur aus; die Rechte prüft die API.
/// </summary>
public sealed partial class AdminPageViewModel : ViewModelBase, IWeakEventSubscriber<EventArgs>
{
    /// <summary>
    /// Alle Bereiche (<c>Title</c> ist hier der Katalogschlüssel des Titels) in der Reihenfolge des Inventars, mit den Rechten, von denen eines reicht, damit der Balken den Bereich zeigt, und dem Webmodul, das dafür eingeschaltet sein muss
    /// (<c>null</c>: der Bereich braucht kein Modul). T-081: ohne das Modul antwortet die API mit 404, der Bereich steht dann gar nicht im Balken.
    /// </summary>
    private static readonly (AdminArea Area, AccessRight[] AnyOf, Func<SystemModules, bool>? Module)[] All =
    [
        (new(TextKeys.Keys.Admin.Area.Company, "masterData", "company"), [AccessRight.ManageOrganization], null),
        (new(TextKeys.Keys.Admin.Area.Locations, "masterData", "locations"), [AccessRight.ManageLocation], null),
        (new(TextKeys.Keys.Admin.Area.Closures, "masterData", ClosuresPageViewModel.ClosuresSection), [AccessRight.ManageLocation], null),
        (new(TextKeys.Keys.Admin.Area.Subscriptions, "masterData", "subscriptions"), [AccessRight.ManageLocation], null),
        (new(TextKeys.Keys.Admin.Area.Handbook, "masterData", "handbook"), [AccessRight.ManageLocation], null),
        (new(TextKeys.Keys.Admin.Area.Treatments, "masterData", "treatments"), [AccessRight.ManageCatalog], null),
        (new(TextKeys.Keys.Admin.Area.Team, "masterData", "team"),
            [AccessRight.ManageCatalog, AccessRight.ManageStaff, AccessRight.ViewCalendar, AccessRight.ManageLocation, AccessRight.ViewStaffRecords], null),
        (new(TextKeys.Keys.Admin.Area.Reminders, "masterData", "reminders"), [AccessRight.ManageOrganization], m => m.Reminders || m.Rebooking),
        (new(TextKeys.Keys.Admin.Area.Intake, "masterData", "intake"), [AccessRight.ManageOrganization], m => m.BookingIntake),
        (new(TextKeys.Keys.Admin.Area.Payments, "masterData", "payments"), [AccessRight.ManageOrganization], m => m.OnlineBooking),
        (new(TextKeys.Keys.Admin.Area.Kassa, "masterData", "kassa"), [AccessRight.ManageOrganization], null),
        (new(TextKeys.Keys.Admin.Area.Registers, "masterData", "registers"), [AccessRight.ManageLocation], null),
        (new(TextKeys.Keys.Admin.Area.Ai, "masterData", "ai"), [AccessRight.ManageOrganization], null),
        (new(TextKeys.Keys.Admin.Area.Stock, "stock", null), [AccessRight.Book], null),
        (new(TextKeys.Keys.Admin.Area.Promotions, "promotions", null), [AccessRight.ManageCatalog], null),
        (new(TextKeys.Keys.Admin.Area.Reports, "reports", null), [AccessRight.ViewCalendar, AccessRight.ViewFinance], null),
        (new(TextKeys.Keys.Admin.Area.Costs, "costs", null), [AccessRight.ViewAmountReports], null),
        (new(TextKeys.Keys.Admin.Area.Accounting, "accounting", null), [AccessRight.ViewAmountReports], null),
    ];

    /// <summary>
    /// Die Gruppen des Balkens mit ihren Masken (Auftraggeber, 31.10.2026, Ä293; acht Gruppen seit dem Nachtrag zu ADR 0098 vom 17.11.2026: „Angebot“ ist in „Behandlungen“ und „Aktionen“ geteilt). Keine Gruppe hat mehr als fünf Masken (ADR 0098): Schließzeiten und Raumsperren stehen auf einer
    /// Seite.
    /// </summary>
    private static readonly (string Key, string TitleKey, string Icon, string[] Areas)[] GroupLayout =
    [
        ("operations", TextKeys.Keys.Admin.Group.Operations, Icons.Location, ["company", "locations", ClosuresPageViewModel.ClosuresSection, "subscriptions", "handbook"]),
        ("treatments", TextKeys.Keys.Admin.Group.Treatments, Icons.Steam, ["treatments"]),
        ("promotions", TextKeys.Keys.Admin.Group.Promotions, Icons.Gift, ["promotions"]),
        ("team", TextKeys.Keys.Admin.Group.Team, Icons.Users, ["team"]),
        ("stock", TextKeys.Keys.Admin.Group.Stock, Icons.Archive, ["stock"]),
        ("money", TextKeys.Keys.Admin.Group.Money, Icons.Register, ["kassa", "registers", "payments", "costs", "accounting"]),
        ("contact", TextKeys.Keys.Admin.Group.Contact, Icons.Chat, ["reminders", "intake", "ai"]),
        ("reports", TextKeys.Keys.Admin.Group.Reports, Icons.Percent, ["reports"]),
    ];

    /// <summary>Die native Maske je erlaubtem Bereich; angelegt in <see cref="CreateNative"/>.</summary>
    private readonly Dictionary<AdminArea, ViewModelBase> _native = [];
    private readonly SystemModules? _modules;
    private readonly ITranslator _texts;
    private bool _initialized;
    private bool _reverting;

    /// <summary>Hinweis, der mit dem nächsten Wechsel des Bereichs erscheint; nach einer Rückfrage zu ungespeicherten Änderungen gilt er erst dann.</summary>
    private string? _pendingNotice;

    /// <summary>Sprung in einen anderen nativen Bereich, der erst nach der Rückfrage zu ungespeicherten Änderungen gilt.</summary>
    private Action? _nativeJump;

    /// <param name="modules">Die eingeschalteten Webmodule; <c>null</c> (noch keine Antwort) heißt wie in der Shell: alle an.</param>
    public AdminPageViewModel(IWorkstationApi api, CurrentUser user, TimeProvider time, ILiveUpdates? live = null, SystemModules? modules = null,
        ToastState? toast = null, ITranslator? translator = null)
    {
        _modules = modules;
        _texts = translator ?? Translations.German;
        Areas = [.. All.Where(a => a.AnyOf.Any(user.Rights.Contains) && ModuleOn(a.Module)).Select(a => a.Area with { Title = _texts.Translate(a.Area.Title) })];
        Groups = [.. GroupLayout
            .Select(g => (g.Key, g.TitleKey, g.Icon, Areas: Areas.Where(a => g.Areas.Contains(a.Key)).OrderBy(a => Array.IndexOf(g.Areas, a.Key)).ToList()))
            .Where(g => g.Areas.Count > 0)
            .Select(g => new AdminGroup(g.Key, _texts.Translate(g.TitleKey), g.Icon, g.Areas))];
        foreach (var area in Areas)
        {
            _native[area] = CreateNative(area, api, user, time, live, _modules, toast ?? new ToastState(time), translator);
        }

        Company = _native.Values.OfType<CompanyViewModel>().SingleOrDefault();
        Locations = _native.Values.OfType<LocationsViewModel>().SingleOrDefault();
        ClosuresPage = _native.Values.OfType<ClosuresPageViewModel>().SingleOrDefault();
        Subscriptions = _native.Values.OfType<SubscriptionsViewModel>().SingleOrDefault();
        Treatments = _native.Values.OfType<TreatmentsViewModel>().SingleOrDefault();
        Reminders = _native.Values.OfType<RemindersViewModel>().SingleOrDefault();
        Payments = _native.Values.OfType<PaymentsViewModel>().SingleOrDefault();
        PosSettings = _native.Values.OfType<PosSettingsViewModel>().SingleOrDefault();
        Registers = _native.Values.OfType<RegistersViewModel>().SingleOrDefault();
        Team = _native.Values.OfType<TeamViewModel>().SingleOrDefault();
        Handbook = _native.Values.OfType<HandbookViewModel>().SingleOrDefault();
        Intake = _native.Values.OfType<IntakeViewModel>().SingleOrDefault();
        Ai = _native.Values.OfType<AiViewModel>().SingleOrDefault();
        Stock = _native.Values.OfType<StockViewModel>().SingleOrDefault();
        Promotions = _native.Values.OfType<PromotionsViewModel>().SingleOrDefault();
        Reports = _native.Values.OfType<ReportsViewModel>().SingleOrDefault();
        Accounting = _native.Values.OfType<AccountingViewModel>().SingleOrDefault();
        Costs = _native.Values.OfType<CostsViewModel>().SingleOrDefault();
        if (Company is not null)
        {
            // „Betrieb einrichten“ (ADR 0099): jeder Schritt springt in die passende Maske; fehlt dort das Recht, steht der Hinweis der Seite.
            Company.SetupStepRequested += step => Show(step.Page, step.Tab);
        }

        if (Locations is not null)
        {
            foreach (var area in _native.Values.OfType<ITakesNewLocation>())
            {
                Locations.LocationAdded += area.AddLocation;
            }
        }

        if (Treatments is not null)
        {
            Treatments.PersonRequested += id => Show("masterData", "team", id, area: PersonCardViewModel.QualificationsTab);
        }

        if (Costs is not null)
        {
            Costs.TreatmentRequested += id => Show("masterData", "treatments", id, "material");
        }

        SelectedArea = Areas.Count > 0 ? Areas[0] : null;
        Translations.LanguageChanged.Subscribe(_texts, this);
    }

    void IWeakEventSubscriber<EventArgs>.OnEvent(object? sender, WeakEvent ev, EventArgs e)
    {
        foreach (var area in Areas)
        {
            area.Title = _texts.Translate(All.Single(a => a.Area.Equals(area)).Area.Title);
        }

        foreach (var group in Groups)
        {
            group.Title = _texts.Translate(GroupLayout.Single(g => g.Key == group.Key).TitleKey);
        }

        OnPropertyChanged(nameof(Groups));
        OnPropertyChanged(nameof(AreaName));
    }

    public IReadOnlyList<AdminArea> Areas { get; }

    /// <summary>Die Gruppen im Balken, in denen die Person mindestens eine Maske sehen darf.</summary>
    public IReadOnlyList<AdminGroup> Groups { get; }

    /// <summary>Die Gruppe der gewählten Maske; die Auswahl selbst bleibt <see cref="SelectedArea"/>, damit Sprünge und die Rückfrage nur einen Weg kennen.</summary>
    public AdminGroup? SelectedGroup => Groups.FirstOrDefault(g => SelectedArea is not null && g.Areas.Contains(SelectedArea));

    [RelayCommand]
    private void SelectGroup(AdminGroup group) => SelectedArea = group.LastArea;

    [RelayCommand]
    private void SelectArea(AdminArea area) => SelectedArea = area;

    /// <summary>Firmendaten; nur, wer sie pflegen darf (ManageOrganization).</summary>
    public CompanyViewModel? Company { get; }

    /// <summary>Standorte &amp; Räume; nur, wer Standorte verwalten darf (ManageLocation).</summary>
    public LocationsViewModel? Locations { get; }

    /// <summary>Seite „Schließzeiten“ mit Schließzeiten und Raumsperren in einer Liste (ADR 0098); nur, wer Standorte verwalten darf (ManageLocation).</summary>
    public ClosuresPageViewModel? ClosuresPage { get; }

    /// <summary>Kalender-Abos; nur, wer Standorte verwalten darf (ManageLocation).</summary>
    public SubscriptionsViewModel? Subscriptions { get; }

    /// <summary>Behandlungen (R05 Slice 94); nur, wer den Katalog pflegen darf (ManageCatalog).</summary>
    public TreatmentsViewModel? Treatments { get; }

    /// <summary>Terminerinnerungen und Wiederbuchungs-Hinweise (R05 Slice 96); nur mit ManageOrganization.</summary>
    public RemindersViewModel? Reminders { get; }

    /// <summary>Zahlungskonto für Online-Zahlungen (R05 Slice 96); nur mit ManageOrganization.</summary>
    public PaymentsViewModel? Payments { get; }

    /// <summary>Kassa-Einstellungen (R05 Slice 96); nur mit ManageOrganization.</summary>
    public PosSettingsViewModel? PosSettings { get; }

    public RegistersViewModel? Registers { get; }
    /// <summary>Handbuch (R05 Slice 97); nur, wer Standorte verwalten darf (ManageLocation).</summary>
    public HandbookViewModel? Handbook { get; }

    /// <summary>Postfach &amp; Nummern (R05 Slice 97); nur, wer die Organisation verwalten darf (ManageOrganization).</summary>
    public IntakeViewModel? Intake { get; }

    /// <summary>KI (R05 Slice 97); nur, wer die Organisation verwalten darf (ManageOrganization).</summary>
    public AiViewModel? Ai { get; }

    /// <summary>Lager (R05 Slice 101); nur, wer buchen darf (Book); Inventur und Lagerorte darin nur mit ManageLocation.</summary>
    public StockViewModel? Stock { get; }

    /// <summary>Aktionen (R05 Slice 101); nur, wer den Katalog pflegen darf (ManageCatalog).</summary>
    public PromotionsViewModel? Promotions { get; }

    /// <summary>Zahlen (R05 Slice 102, R07 Slice 144): Berichte und Betriebsinfo unter einer Reiterebene; mit ViewCalendar oder ViewFinance, die Reiter darin je nach Recht.</summary>
    public ReportsViewModel? Reports { get; }

    /// <summary>Buchhaltung mit DATEV-Export (R05 Slice 102); nur mit ViewAmountReports.</summary>
    public AccountingViewModel? Accounting { get; }

    /// <summary>Vollkosten je Behandlung (R05 Slice 102); nur mit ViewAmountReports, ändern nur mit ManageCatalog.</summary>
    public CostsViewModel? Costs { get; }

    /// <summary>Team mit Personenkarte (R05 Slice 98), Wochenplan und Anträgen (Slice 99); mit Stammdaten, Zugängen, Kalender, Standorten oder Personalunterlagen.</summary>
    public TeamViewModel? Team { get; }

    /// <summary>Die native Maske eines Bereichs, den die Person sehen darf.</summary>
    private INativeArea? NativeFor(AdminArea? area) => area is not null && _native.TryGetValue(area, out var native) ? native as INativeArea : null;

    /// <summary>Wird gesetzt, sobald die Dialoge des Fensters da sind; die nativen Masken fragen über dieselben.</summary>
    public new IConfirmDialogs? Dialogs
    {
        get => base.Dialogs;
        set
        {
            base.Dialogs = value;
            foreach (var native in _native.Values)
            {
                native.Dialogs = value;
            }
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedGroup), nameof(AreaName))]
    public partial AdminArea? SelectedArea { get; set; }

    /// <summary>Name des Inhaltsbereichs für den Screenreader: der gewählte Bereich, sonst „Verwaltung“.</summary>
    public string AreaName => SelectedArea?.Title ?? _texts.Translate(TextKeys.Keys.Shell.Nav.Admin);

    /// <summary>
    /// Hinweis über der Maske (InfoBar, Warnung) nach einem Sprung ohne Recht oder ohne Ziel (Slice 103); verschwindet mit dem nächsten Wechsel, der gelingt,
    /// oder über „Schließen“.
    /// </summary>
    [ObservableProperty]
    public partial string? Notice { get; private set; }

    [RelayCommand]
    private void CloseNotice() => Notice = null;

    /// <summary>Was unter Balken und Reitern steht: die native Maske des Bereichs.</summary>
    [ObservableProperty]
    public partial ViewModelBase? Content { get; private set; }

    /// <summary>Die offene Maske hat ungespeicherte Änderungen.</summary>
    public bool HasUnsavedChanges => Editing?.HasUnsavedChanges == true;

    private IEditableArea? Editing => Content as IEditableArea;

    /// <summary>
    /// Die Maske eines Bereichs. Erweiterungsstelle: ein Bereich bekommt seine Maske, indem er in <see cref="All"/> steht und
    /// hier eine Zeile steht (<c>"subscriptions" =&gt; new SubscriptionsViewModel(api, time)</c>), die <see cref="INativeArea"/> umsetzt; mehr braucht die Seite nicht.
    /// </summary>
    private static ViewModelBase CreateNative(AdminArea area, IWorkstationApi api, CurrentUser user, TimeProvider time, ILiveUpdates? live, SystemModules? modules, ToastState toast, ITranslator? translator) => area.Tab switch
    {
        "company" => new CompanyViewModel(api, time.LocalTimeZone, toast, user.Rights.Contains(AccessRight.ManageLocation), translator),
        "locations" => new LocationsViewModel(api, user, toast, translator, onlineBookingOn: modules?.OnlineBooking != false),
        ClosuresPageViewModel.ClosuresSection => new ClosuresPageViewModel(api, user, time, toast, translator),
        "subscriptions" => new SubscriptionsViewModel(api, time, toast, translator),
        "treatments" => new TreatmentsViewModel(api, time.LocalTimeZone, user.Rights.Contains(AccessRight.ViewAmountReports), toast, translator, user.Rights.Contains(AccessRight.ManageLocation)),
        "reminders" => new RemindersViewModel(api, time.LocalTimeZone, remindersOn: modules?.Reminders != false, rebookingOn: modules?.Rebooking != false, toast: toast, translator: translator),
        "payments" => new PaymentsViewModel(api, toast, translator),
        "kassa" => new PosSettingsViewModel(api, toast, translator),
        "registers" => new RegistersViewModel(api, toast, time, translator),
        "team" => new TeamViewModel(api, user, time, toast, translator),
        "handbook" => new HandbookViewModel(api, toast, translator),
        "intake" => new IntakeViewModel(api, time.LocalTimeZone, toast: toast, translator: translator, standalone: modules?.Standalone == true),
        "ai" => new AiViewModel(api, translator: translator),
        _ when area.Page == "stock" => new StockViewModel(api, user, time, live, FileSettingsStore.Default, toast, translator),
        _ when area.Page == "promotions" => new PromotionsViewModel(api, time, toast, translator),
        _ when area.Page == "reports" => new ReportsViewModel(api, user, time, toast, benchmarkOn: modules?.Benchmark != false, translator: translator),
        _ when area.Page == "accounting" => new AccountingViewModel(api, user, time, toast, translator),
        _ when area.Page == "costs" => new CostsViewModel(api, user, time, toast, translator),
        _ => throw new InvalidOperationException($"Der Bereich „{area.Title}“ hat keine native Maske."),
    };

    /// <summary>Was unter Balken und Reitern steht: die Maske des Bereichs. Die Maske fragt über denselben Dialog des Fensters wie die Seite.</summary>
    private ViewModelBase? ContentOf(AdminArea? area)
    {
        if (area is not null && _native.TryGetValue(area, out var native))
        {
            native.Dialogs = Dialogs;
            return native;
        }

        return null;
    }

    /// <summary>Beim Öffnen der Seite: den gewählten Bereich laden.</summary>
    public Task InitializeAsync()
    {
        _initialized = true;
        return LoadContentAsync();
    }

    /// <summary>Darf die Seite verlassen werden? Fragt bei ungespeicherten Änderungen „Änderungen speichern?“.</summary>
    public Task<bool> ConfirmLeaveAsync() => Editing is { } editing ? UnsavedChanges.ConfirmLeaveAsync(Dialogs, editing) : Task.FromResult(true);

    /// <summary>
    /// Öffnet die Verwaltung bei einer bestimmten Stelle (Kalender, Assistent): den Bereich mit dieser Seite und diesem Reiter; die Maske setzt den Fokus auf das
    /// genannte Feld. Ohne Recht auf das Ziel oder ohne dieses Ziel öffnet die erste erlaubte Maske mit einem Hinweis (<see cref="Notice"/>). Zurück kommt die
    /// Kurzform des Hinweises (Recht, Ziel oder Webmodul fehlt), damit die Shell ihn als Meldung zeigen kann, wenn die Person gar keinen Bereich hat;
    /// nach einem gelungenen Sprung <c>null</c>.
    /// </summary>
    public string? Show(string page, string? tab = null, Guid? id = null, string? area = null, Guid? location = null, DateOnly? from = null, DateOnly? until = null,
        string? field = null)
    {
        // R05 Slice 98: Zugänge und Qualifikationen stehen auf der Personenkarte im Bereich Team.
        (page, tab, area) = (page, tab) switch
        {
            ("staff", _) => ("masterData", "team", area ?? PersonCardViewModel.AccessTab),
            ("masterData", "qualifications") => ("masterData", "team", area ?? PersonCardViewModel.QualificationsTab),
            // R05 Slice 99: der Dienstplan ist der Wochenplan im Bereich Team.
            ("roster", _) => ("masterData", "team", area ?? TeamViewModel.RosterMode),
            // R05 Slice 99: die Zeiterfassung ist die Ansicht „Zeiten“ im Bereich Team.
            ("time", _) => ("masterData", "team", area ?? TeamViewModel.TimesMode),
            // R07 Slice 144: die Betriebsinfo ist ein Reiter in „Zahlen“.
            ("businessInfo", _) => ("reports", ReportsViewModel.BusinessInfoTab, area),
            // ADR 0098: die Raumsperren stehen in der Liste der Seite „Schließzeiten“.
            ("masterData", ClosuresPageViewModel.RoomClosuresSection) => ("masterData", ClosuresPageViewModel.ClosuresSection, ClosuresPageViewModel.RoomClosuresSection),
            _ => (page, tab, area),
        };
        var target = Find(Areas, page, tab);
        if (NativeFor(target) is not { } native)
        {
            var known = Find(All.Select(a => a.Area), page, tab);
            if (known is null)
            {
                return ShowNotice(TextKeys.Keys.Admin.Page.UnknownNotice, TextKeys.Keys.Admin.Page.UnknownToast);
            }

            var module = All.Single(a => a.Area == known).Module;
            return ModuleOn(module)
                ? ShowNotice(TextKeys.Keys.Admin.Page.NoRightNotice, TextKeys.Keys.Admin.Page.NoRightToast)
                : ShowNotice(TextKeys.Keys.Admin.Page.ModuleOffNotice, TextKeys.Keys.Admin.Page.ModuleOffToast);
        }

        void Jump()
        {
            if (native is ITargetedArea targeted)
            {
                targeted.Open(new AdminTarget(id, location, from, until, field, target!.Tab is null ? tab : area));
            }
            else
            {
                native.Open(id, area, field);
            }
        }

        _pendingNotice = null;
        if (target == SelectedArea)
        {
            Notice = null;
            Jump();
            _ = LoadContentAsync();
            return null;
        }

        if (HasUnsavedChanges)
        {
            _nativeJump = Jump;
        }
        else
        {
            Jump();
        }

        SelectedArea = target;
        return null;
    }

    /// <summary>Ist das Webmodul des Bereichs an? Ohne Angabe zu den Modulen gilt wie in der Shell: alle an.</summary>
    private bool ModuleOn(Func<SystemModules, bool>? module) => module is null || _modules is null || module(_modules);

    /// <summary>Der Bereich mit dieser Seite und diesem Reiter, sonst der Bereich der Seite ohne Reiter (<c>reports</c>/<c>management</c> → Berichte).</summary>
    private static AdminArea? Find(IEnumerable<AdminArea> areas, string page, string? tab)
    {
        var list = areas.ToList();
        return list.FirstOrDefault(a => a.Page == page && a.Tab == tab) ?? list.FirstOrDefault(a => a.Page == page && a.Tab is null);
    }

    /// <summary>Ziel ohne Recht oder unbekannt: die erste erlaubte Maske mit dem Hinweis; ohne jeden Bereich bleibt alles, wie es ist.</summary>
    private string ShowNotice(string textKey, string toastKey)
    {
        var (text, toast) = (_texts.Translate(textKey), _texts.Translate(toastKey));
        if (Areas.Count == 0)
        {
            return toast;
        }

        if (SelectedArea == Areas[0])
        {
            Notice = text;
            _ = LoadContentAsync();
        }
        else
        {
            _pendingNotice = text;
            SelectedArea = Areas[0];
        }

        return toast;
    }

    partial void OnSelectedAreaChanged(AdminArea? oldValue, AdminArea? newValue)
    {
        if (_reverting)
        {
            return;
        }

        if (oldValue is not null && HasUnsavedChanges)
        {
            // Erst fragen, dann wechseln: Balken und Reiter bleiben beim alten Bereich, bis die Antwort da ist.
            ReturnTo(oldValue);
            _ = LeaveAreaAsync(newValue);
            return;
        }

        if (SelectedGroup is { } group && newValue is not null)
        {
            group.LastArea = newValue;
        }

        Notice = _pendingNotice;
        _pendingNotice = null;
        Content = ContentOf(newValue);
        _ = LoadContentAsync();
    }

    private async Task LeaveAreaAsync(AdminArea? target)
    {
        var jump = _nativeJump;
        _nativeJump = null;
        if (await ConfirmLeaveAsync().ConfigureAwait(true))
        {
            jump?.Invoke();
            SelectedArea = target;
        }
        else
        {
            // Der Hinweis gehört zum abgebrochenen Sprung, nicht zu einem späteren Klick auf einen Bereich.
            _pendingNotice = null;
        }
    }

    private Task LoadContentAsync()
    {
        if (!_initialized)
        {
            return Task.CompletedTask;
        }

        return Content is INativeArea native ? native.EnsureLoadedAsync() : Task.CompletedTask;
    }

    /// <summary>Zurück zum Bereich, der gefragt hat. Der Fensterdialog antwortet immer später als dieser Aufruf, die Rückkehr kommt also vor der Antwort.</summary>
    private void ReturnTo(AdminArea area)
    {
        _reverting = true;
        SelectedArea = area;
        _reverting = false;
    }
}
