using System.Collections.ObjectModel;
using System.Globalization;
using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Eintrag in der Navigation links; <c>Badge</c> zeigt eine Zahl am Symbol (z. B. offene Nachrichten).</summary>
public sealed partial class NavItem(string key, string titleKey, string icon, ViewModelBase page, ITranslator? translator = null)
    : LocalizedViewModel(translator, nameof(Title), nameof(AccessibleName))
{
    /// <summary>Kennung der Seite für Hilfe und KI, z. B. „geraete“ oder „im-netz“; unabhängig von der Sprache.</summary>
    public string Key { get; } = key;

    public string Title => T(titleKey);

    public string Icon { get; } = icon;

    public ViewModelBase Page { get; } = page;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBadge))]
    [NotifyPropertyChangedFor(nameof(AccessibleName))]
    public partial string? Badge { get; set; }

    public bool HasBadge => Badge is not null;

    /// <summary>Name der Zeile für den Screenreader: „Posteingang, 3 offen“; ohne Zahl nur die Seite.</summary>
    public string AccessibleName => Badge is null ? Title : T(TextKeys.Keys.Shell.Nav.Badge, new { title = Title, open = Badge });
}

/// <summary>
/// Rahmen nach der Anmeldung: Navigation links (Kalender und weitere Bereiche), unten Farbschema, Verbindung und Abmelden.
/// Die Bereiche bleiben beim Wechseln erhalten, damit Tag, Standort und Auswahl nicht verloren gehen.
/// </summary>
public partial class ShellViewModel : LocalizedViewModel, IDisposable
{
    private readonly ThemeController _theme;
    private readonly ITypeScaleController _typeScale;
    private readonly Func<Task> _signOut;
    private readonly IWorkstationApi _api;
    private readonly TimeProvider _time;
    private readonly TimeSpan _checkInterval;
    private readonly ILocalServer? _local;
    private readonly SynchronizationContext? _ui = SynchronizationContext.Current;
    private readonly CancellationTokenSource _stop = new();
    private DateTimeOffset _lastPrefetch = DateTimeOffset.MinValue;
    private Task? _loop;
    private Task? _deviceInitialization;

    internal Func<Func<Task>, Task>? SignOutScope { private get; init; }

    /// <summary>So lange gleicht „Abmelden“ höchstens ab, bevor es trotzdem abmeldet; Vorgemerktes bleibt dann für die nächste Anmeldung.</summary>
    internal TimeSpan SignOutSyncLimit { get; set; } = TimeSpan.FromSeconds(10);

    internal Action<Exception>? LogDeviceLoadFailure { private get; init; }

    public ShellViewModel(IWorkstationApi api, CurrentUser user, ILiveUpdates? live, TimeProvider time, ThemeController theme,
        string connection, Func<Task> signOut, TimeSpan? checkInterval = null, SystemModules? modules = null,
        SharedDeviceDto? device = null, Action<SharedDeviceDto?>? deviceChanged = null, ILocalServer? local = null, IConfirmDialogs? dialogs = null,
        ServerLinkViewModel? serverLink = null, Action? closeApp = null, ITypeScaleController? typeScale = null, ITranslator? translator = null,
        ILogFileReader? logs = null, IAppLogSignal? logSignal = null, OpenPayments? openPayments = null)
        : base(translator, nameof(ConnectionText), nameof(ConnectionTip), nameof(OfflineBanner), nameof(LongOutageHint), nameof(FailedMessage),
            nameof(Banners), nameof(SignOutText), nameof(PinLabel), nameof(PinHelp), nameof(PinState), nameof(PendingHint), nameof(UserRole), nameof(UserText), nameof(AccountName), nameof(ThemeText),
            nameof(ThemeAccessibleName), nameof(ThemeTip), nameof(TextSizeOptions), nameof(TextSizeText), nameof(TextSizeAccessibleName))
    {
        _typeScale = typeScale ?? new TypeScaleController(SystemTextScale.Default);
        _demoDialogs = dialogs;
        _closeApp = closeApp;
        _runsLocally = local is not null;
        _local = local;
        IsDemo = modules?.Demo == true;
        Device = device;
        _theme = theme;
        _signOut = signOut;
        _api = api;
        _time = time;
        _checkInterval = checkInterval ?? TimeSpan.FromSeconds(15);
        User = user;
        HasInbox = user.Rights.Contains(AccessRight.Book) && modules?.BookingIntake != false;
        Connection = connection;
        Confirmation = new ToastState(time);
        Calendar = new CalendarViewModel(api, user, live, time, theme.Store, Confirmation, _typeScale, Translator) { CanAskAssistant = modules?.Assistant != false, OnlineBookingOn = modules?.OnlineBooking != false };
        Customers = new CustomersViewModel(api, time, Confirmation, Translator) { User = user, BookRequested = BookForCustomer };
        Activity = new ActivityViewModel(api, user, time, Confirmation, Translator) { LocationSource = () => Calendar.Location, LocationsSource = () => Calendar.Locations };
        Pos = new PosViewModel(api, time, theme.Store, toast: Confirmation, translator: Translator, openPayments: openPayments) { OwnerLevel = user.Access?.Role is StaffRole.Owner or StaffRole.GeneralManager, MaySuperviseCash = user.Rights.Contains(AccessRight.SuperviseCash), MaySeeAmountReports = user.Rights.Contains(AccessRight.ViewAmountReports), MayManageCatalog = user.Rights.Contains(AccessRight.ManageCatalog), OnlineBookingOn = modules?.OnlineBooking != false };
        HasPin = user.HasPin;
        PinLength = user.PinLength;
        Devices = new DevicesViewModel(api, theme.Store, translator: Translator)
        {
            CanManageDevice = user.Rights.Contains(AccessRight.ManageStaff),
            CanManageTerminals = user.Rights.Contains(AccessRight.ManageLocation),
            DashboardOn = modules?.Dashboard != false,
            SharedDevice = device,
            DeviceChanged = d =>
            {
                Device = d;
                deviceChanged?.Invoke(d);
            },
            AutoLockChanged = minutes => AutoLockChanged?.Invoke(minutes),
        };
        Inbox = new InboxViewModel(api, live, time, translator: Translator, toast: Confirmation);
        Calendar.Dialogs = Customers.Dialogs = Activity.Dialogs = Pos.Dialogs = Devices.Dialogs = Inbox.Dialogs = dialogs;
        // Das Backoffice (ADR 0070) hat weder Kalender noch Kunden; es arbeitet in der Verwaltung.
        List<NavItem> pages = HasCalendar
            ? [Nav("kalender", TextKeys.Keys.Shell.Nav.Calendar, Icons.Calendar, Calendar), Nav("kunden", TextKeys.Keys.Shell.Nav.Customers, Icons.Users, Customers),
                Nav("verlauf", TextKeys.Keys.Shell.Nav.Activity, Icons.History, Activity)]
            : [];
        if (user.Rights.Contains(AccessRight.Book))
        {
            if (HasInbox)
            {
                var inbox = Nav("anfragen", TextKeys.Keys.Shell.Nav.Inbox, Icons.Mail, Inbox);
                pages.Add(inbox);
                Inbox.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(InboxViewModel.OpenCount))
                    {
                        inbox.Badge = Inbox.OpenCount > 0 ? Inbox.OpenCount.ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
                    }
                };
            }

            pages.Add(Nav("kassa", TextKeys.Keys.Shell.Nav.Pos, Icons.Register, Pos));
            pages.Add(Nav("geraete", TextKeys.Keys.Shell.Nav.Devices, Icons.Printer, Devices));
            Calendar.CheckoutRequested = CheckoutAsync;
            Customers.CheckoutRequested = CheckoutAsync;
            Calendar.CheckoutWithArticleRequested = CheckoutAsync;
            Calendar.CheckoutVisitRequested = CheckoutVisitAsync;
            Activity.ReceiptRequested = ShowReceiptAsync;
            Activity.LocationSwitch = id => Calendar.Location = Calendar.Locations.FirstOrDefault(l => l.Id == id) ?? Calendar.Location;
        }

        if (local is not null)
        {
            NavItem? item = null;
            Sync = new SyncViewModel(api, local, time, Translator)
            {
                CanConfigure = user.Rights.Contains(AccessRight.ManageLocation),
                CanResolve = user.Rights.Contains(AccessRight.Book),
                ConflictsChanged = count => item!.Badge = count > 0 ? count.ToString(System.Globalization.CultureInfo.InvariantCulture) : null,
            };
            item = Nav("abgleich", TextKeys.Keys.Shell.Nav.Sync, Icons.Refresh, Sync);
            pages.Add(item);
            Backup = new BackupViewModel(local, theme.Store, time, WindowsBackupScheduler.ForThisPc(), Translator)
            {
                CanConfigure = user.Rights.Contains(AccessRight.ManageLocation),
                IsDemo = IsDemo,
                Dialogs = dialogs,
            };
            Backup.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(BackupViewModel.HasReminder))
                {
                    RefreshBanners();
                }
            };
            pages.Add(Nav("sicherung", TextKeys.Keys.Shell.Nav.Backup, Icons.Archive, Backup));
            Network = new NetworkViewModel(local, Translator) { CanConfigure = user.Rights.Contains(AccessRight.ManageLocation) };
        }
        else if (serverLink is not null)
        {
            // Verwalten von zu Hause (ADR 0084, Punkt 5): zeigt den Server und löst ihn wieder.
            ServerLink = serverLink;
        }

        // Verwaltung (ADR 0084): alle Bereiche nativ in der App (seit Slice 103 ohne eingebettete Team-Oberfläche).
        AdminPage = new AdminPageViewModel(api, user, time, live, modules, Confirmation, Translator) { Dialogs = dialogs };
        pages.Add(Nav("verwaltung", TextKeys.Keys.Shell.Nav.Admin, Icons.Sliders, AdminPage));
        // Protokolle dieses PCs (Einzelplatz und Server-Betrieb), darum außerhalb des Einzelplatz-Zweigs; nur wer den Betrieb verwaltet.
        if (logs is not null && user.Rights.Contains(AccessRight.ManageOrganization))
        {
            Logs = new LogViewModel(logs, time, Translator, toast: Confirmation, signal: logSignal);
            pages.Add(Nav("protokolle", TextKeys.Keys.Shell.Nav.Logs, Icons.Note, Logs));
        }

        _web = new ServerWeb(api);
        Help = new HelpViewModel(() => _web.Address, time: time, prepare: _web.LookUpAsync, typeScale: _typeScale, theme: theme, translator: Translator);
        Help.FollowTypeScale();
        Help.FollowTheme();
        pages.Add(Nav("hilfe", TextKeys.Keys.Shell.Nav.Help, Icons.Help, Help));
        // Unten, direkt über dem Farbschema (T-106): Netz gehört zur Verbindung, nicht zu den Fachbereichen.
        if (Network is not null)
        {
            pages.Add(Nav("im-netz", TextKeys.Keys.Shell.Nav.Network, Icons.Wifi, Network));
        }
        else if (serverLink is not null)
        {
            pages.Add(Nav("netz", TextKeys.Keys.Shell.Nav.ServerLink, Icons.Wifi, serverLink));
        }
        Help.Role = user.Access?.Role;
        Help.Standalone = modules?.Standalone == true;
        HelpContent.Standalone = modules?.Standalone == true;
        // Strg+Leertaste im eingebetteten Browser der Hilfe kommt als Nachricht der Seite (appShortcuts.ts); sie zählt nur, solange die Seite offen ist.
        Help.CompanionRequested += () => ToggleCompanionFromBrowser(Help);
        Help.KeyHelpRequested += () => HelpKeyRequested?.Invoke();
        HelpContent.ShowInApp = ShowHelpInPanel;
        HelpContent.ShowManualInApp = ShowHelp;
        // Hilfe in der Leiste (ADR 0079, Nachtrag): dieselbe Hilfe-Seite im Modus „ansicht=leiste“, mit eigenem eingebetteten Browser.
        var helpArea = new HelpViewModel(() => _web.Address, time: time, prepare: _web.LookUpAsync, typeScale: _typeScale, theme: theme, translator: Translator) { Role = user.Access?.Role, Standalone = modules?.Standalone == true, InPanel = true };
        helpArea.FollowTypeScale();
        helpArea.FollowTheme();
        Companion = new CompanionViewModel(api, theme.Store,
            // Das Backoffice hat keinen Kalender, aber Auswertungen (ADR 0072). Suche, Überblick und Hilfe hängen nicht am Modul „Assistent“.
            user.Rights.Contains(AccessRight.ViewCalendar) || user.Rights.Contains(AccessRight.ViewFinance),
            () => Calendar.Location?.Id, time: time, translator: Translator)
        {
            HistoryOwner = user.Id,
            LinkRequested = ShowAssistantLink,
            CanBook = user.Rights.Contains(AccessRight.Book),
            CustomerRequested = ShowCustomerAsync,
            AppointmentRequested = ShowAppointment,
            Booked = appointment => Calendar.ApplyBooked(appointment),
            CustomerAppointmentsRequested = ShowCustomerAppointmentsAsync,
            FreeTimeRequested = ShowFreeTimeAsync,
            RequestRequested = ShowRequest,
            WaitlistRequested = ShowWaitlist,
            MessagesRequested = ShowMessages,
            OrderRequested = OpenAssistantOrderAsync,
            ReferenceSource = OpenGuest,
            HelpArea = helpArea,
            ManualRequested = (topic, section) => ShowHelp(topic, section),
        };
        if (AdminPage.Company is { } company)
        {
            company.Saved += Companion.OnDataSaved;
            company.SetupWizardRequested += () => _ = OpenSetupWizardAsync();
            company.RegisterWizardRequested += () => _ = OpenRegisterWizardAsync();
        }

        if (AdminPage.Registers is { } registers)
        {
            registers.RegisterChanged += register =>
            {
                _ = Pos.ApplyRegisterChangeAsync(register);
                _ = AdminPage.Company?.LoadRegisterSetupAsync();
            };
            registers.RegisterWizardRequested += () => _ = OpenRegisterWizardAsync();
        }

        if (AdminPage.Locations is { } locations)
        {
            locations.Saved += Companion.OnDataSaved;
            locations.LocationAdded += Pos.AddLocation;
            locations.LocationAdded += Inbox.AddLocation;
            locations.LocationAdded += Customers.AddLocation;
            locations.LocationAdded += Devices.AddLocation;
        }

        if (AdminPage.ClosuresPage is { } closures)
        {
            closures.Saved += Companion.OnDataSaved;
            // Schließzeiten und Raumsperren zeichnet der Kalender als Band; ohne Neuladen fehlten sie bis zum nächsten Tageswechsel (T-156).
            closures.Saved += () => _calendarStale = true;
        }

        if (AdminPage.Subscriptions is { } subscriptions)
        {
            subscriptions.Saved += Companion.OnDataSaved;
        }

        if (AdminPage.Treatments is { } treatments)
        {
            treatments.Saved += Companion.OnDataSaved;
        }

        if (AdminPage.Reminders is { } reminders)
        {
            reminders.Saved += Companion.OnDataSaved;
        }

        if (AdminPage.Payments is { } payments)
        {
            payments.Saved += Companion.OnDataSaved;
        }

        if (AdminPage.PosSettings is { } posSettings)
        {
            posSettings.Saved += Companion.OnDataSaved;
            posSettings.Saved += () => Pos.ApplySettings(posSettings.Current!);
        }

        if (AdminPage.Team is { } team)
        {
            team.Saved += Companion.OnDataSaved;
            team.RosterChanged += () => _calendarStale = true;
        }

        // Esc und Strg+Leertaste in der Hilfe der Leiste kommen als Nachricht der Seite; nur eine Leiste rechts (SidePanelLayer).
        helpArea.CloseRequested += Companion.CloseHelp;
        helpArea.CompanionRequested += () =>
        {
            Companion.Presence.UsingKeyboard = true;
            Companion.Toggle();
        };
        helpArea.KeyHelpRequested += () => HelpKeyRequested?.Invoke();
        helpArea.ActivityNoted += () => ActivityNoted?.Invoke();
        Help.ActivityNoted += () => ActivityNoted?.Invoke();
        Panels.PanelOpened += Companion.CloseHelp;
        Companion.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CompanionViewModel.ShowsHelp))
            {
                Panels.IsCovered = Companion.ShowsHelp;
            }
        };

        // Im Kalender ist KI und Hilfe ein Reiter der Seitenleiste (Ä66): „offen“ heißt, der Reiter ist gewählt. Wählt man einen anderen Reiter,
        // bleibt der Assistent im Hintergrund offen; schließt man ihn, bleiben die übrigen Reiter stehen. Auf den anderen Seiten gilt die Leiste der Shell.
        Calendar.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CalendarViewModel.Location) && Companion.IsOpen)
            {
                _ = Companion.LoadOverviewAsync();
            }

            if (e.PropertyName == nameof(CalendarViewModel.CompanionPanel) && ShowsCalendar)
            {
                Companion.IsOpen = Calendar.CompanionPanel is not null;
            }
        };
        Companion.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CompanionViewModel.IsOpen) && ShowsCalendar)
            {
                SyncAssistantTab();
            }
        };

        Calendar.CustomerRequested = ShowCustomerAsync;
        Calendar.CancelledRequested = day => _ = ShowCancelledAsync(day);
        Activity.CustomerRequested = ShowCustomerAsync;
        Activity.AppointmentRequested = ShowAppointment;
        Activity.CancelledAppointmentRequested = ShowCancelledAppointment;
        Activity.NewTimeRequested = ShowRestoreAtNewTimeAsync;
        Activity.TreatmentRequested = ShowTreatment;
        Activity.RosterRequested = ShowRosterWeek;
        Activity.AccessRequested = ShowAccess;
        Calendar.AdminRequested = ShowAdmin;
        Calendar.InboxRequested = ShowInboxMailAsync;
        if (HasInbox && AdminPage.Intake is { } intake)
        {
            intake.InboxRequested = ShowMailboxInboxAsync;
        }
        Calendar.HrFileRequested = ShowHrFile;
        Calendar.PersonDutiesRequested = ShowPersonDuties;
        Inbox.CustomerRequested = ShowCustomerAsync;
        if (HasInbox)
        {
            Activity.RequestRequested = ShowInboxMailAsync;
        }

        Inbox.CustomerEditRequested = EditCustomerAsync;
        Calendar.CheckoutGroupRequested = CheckoutGroupAsync;
        Calendar.CollectDepositRequested = CollectDepositAsync;
        Pages = pages;
        SelectedPage = Pages[0];
        api.ConnectivityChanged += () => OnUi(() =>
        {
            RefreshOffline();
            Calendar.ConnectionChanged();
        });
        api.Synced += appointment => OnUi(() => Calendar.ApplyLive(appointment));
        if (api.Offline is { } offline)
        {
            // Vorgemerktes aus einer früheren Anmeldung im selben Spa geht mit dieser Anmeldung an den Server, soweit es dieser Person gehört (T-398).
            offline.User = new OfflineUser(user.Id, user.DisplayName);
            offline.Tenant = user.Access?.TenantId;
            offline.Changed += () => OnUi(RefreshOffline);
        }

        RefreshOffline();
        theme.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(ThemeText));
            OnPropertyChanged(nameof(ThemeAccessibleName));
            OnPropertyChanged(nameof(ThemeTip));
            OnPropertyChanged(nameof(ThemeIsLight));
            OnPropertyChanged(nameof(ThemeIsDark));
            OnPropertyChanged(nameof(ThemeIsSystem));
        };
    }

    private NavItem Nav(string key, string titleKey, string icon, ViewModelBase page) => new(key, titleKey, icon, page, Translator);

    public CurrentUser User { get; }

    private bool ShowsCalendar => SelectedPage?.Page == Calendar;

    /// <summary>Bezug für „sie“ und „der Gast“ im Assistenten (Ä315): der offene Termin im Kalender (auch wenn der Reiter des Assistenten ihn verdeckt), sonst die offene Kundenkarte.</summary>
    private AssistantReference? OpenGuest() =>
        ShowsCalendar && (Calendar.Selected?.Appointment.Id ?? Calendar.AssistantAppointmentId) is { } open ? new AssistantReference(open, null, null)
        : SelectedPage?.Page == Customers && Customers.Selected is { } card ? new AssistantReference(null, card.Id, null)
        : null;

    /// <summary>Der Reiter „KI und Hilfe“ im Kalender folgt dem Stand des Assistenten: gewählt, wenn er offen ist, sonst weg (oder im Hintergrund, wenn ein anderer Reiter gewählt wurde).</summary>
    private void SyncAssistantTab()
    {
        if (Companion.IsOpen)
        {
            Calendar.ShowAssistant(Companion);
        }
        else
        {
            Calendar.HideAssistant();
        }
    }

    /// <summary>Strg+Leertaste aus dem eingebetteten Browser der Hilfe: wie der Kurzbefehl der Shell, ohne Bewegung; eine Seite im Hintergrund schaltet nichts.</summary>
    private void ToggleCompanionFromBrowser(object page)
    {
        if (SelectedPage?.Page != page)
        {
            return;
        }

        Companion.Presence.UsingKeyboard = true;
        Companion.Toggle();
    }

    /// <summary>Hilfe zu allen Einstellungen (die Hilfe-Seite im eingebetteten Browser, ADR 0079); die Fragezeichen der Bereiche öffnen sie beim passenden Abschnitt.</summary>
    public HelpViewModel Help { get; }

    /// <summary>Woher die Hilfe kommt, wenn sie nicht neben der App liegt.</summary>
    private readonly ServerWeb _web;

    /// <summary>Immer nur eine Leiste rechts: die Hilfe in „KI und Hilfe“ blendet offene Leisten der Masken aus, solange sie steht.</summary>
    public SidePanelLayer Panels { get; } = new();

    /// <summary>F1 kam aus einem eingebetteten Browser der Hilfe: die Ansicht zeigt die Hilfe zum Fokus wie bei F1 in der App.</summary>
    public event Action? HelpKeyRequested;

    /// <summary>Fragezeichen: die Hilfe in der Leiste „KI und Hilfe“ (im Kalender deren Reiter), die Seite bleibt stehen; ein unbekanntes Thema zeigt die Seite „Hilfe“.</summary>
    internal bool ShowHelpInPanel(string? topic, string? section) => Companion.ShowHelp(topic, section) || ShowHelp(topic, section);

    /// <summary>Legt die Hilfe-Seite unsichtbar an, damit ihr Browser lädt, bevor jemand sie öffnet; wirkt nur einmal.</summary>
    internal void WarmUpHelp()
    {
        if (HelpHost is null)
        {
            HelpHost = Help;
            OnPropertyChanged(nameof(HelpHost));
        }
    }

    /// <summary>Die Seite „Hilfe“ beim Thema (das ganze Handbuch).</summary>
    internal bool ShowHelp(string? topic, string? section)
    {
        _ = ShowHelpAsync(topic, section);
        return true;
    }

    /// <summary>Öffnet die Seite Hilfe beim Thema; die Adresse steht, sobald die Web-Adresse des Servers bekannt ist.</summary>
    internal Task ShowHelpAsync(string? topic, string? section)
    {
        var shown = Help.ShowAsync(topic, section);
        SelectedPage = Pages.First(p => p.Page == Help);
        return shown;
    }

    public CalendarViewModel Calendar { get; }

    public CustomersViewModel Customers { get; }

    /// <summary>Die Seite „Verlauf“: was im Betrieb passiert ist (nur für Zugänge mit Kalender).</summary>
    public ActivityViewModel Activity { get; }

    public PosViewModel Pos { get; }

    /// <summary>Posteingang der KI-Terminannahme (nur mit Buchungsrecht).</summary>
    public InboxViewModel Inbox { get; }

    /// <summary>Die Person darf den Kalender und die Kunden sehen (nicht das Backoffice).</summary>
    public bool HasCalendar => User.Rights.Contains(AccessRight.ViewCalendar);

    /// <summary>Buchungsrecht und Terminannahme eingeschaltet (im Einzelplatz-Betrieb meist aus, ADR 0041).</summary>
    public bool HasInbox { get; }

    /// <summary>Bondrucker und Kartenterminal an diesem PC.</summary>
    public DevicesViewModel Devices { get; }

    /// <summary>Abgleich mit der zentralen Datenbank; nur im Einzelplatz-Betrieb (ADR 0041).</summary>
    public SyncViewModel? Sync { get; }

    /// <summary>Tägliche Sicherung der lokalen Datenbank; nur im Einzelplatz-Betrieb (ADR 0041, Schritt 5).</summary>
    public BackupViewModel? Backup { get; }

    /// <summary>Protokolle dieses PCs; nur mit dem Recht, den Betrieb zu verwalten.</summary>
    public LogViewModel? Logs { get; }

    /// <summary>Freigabe für die anderen PCs im Spa (Mehrplatz im Netz); nur im Einzelplatz-Betrieb (ADR 0041).</summary>
    public NetworkViewModel? Network { get; }

    /// <summary>Server-Betrieb: Seite „Netz“ mit dem eingetragenen Server.</summary>
    public ServerLinkViewModel? ServerLink { get; }

    /// <summary>Seite „Verwaltung“: oben Balken und Reiter, darunter die native Maske.</summary>
    public AdminPageViewModel AdminPage { get; }

    /// <summary>KI und Hilfe rechts, auf jeder Seite (Strg+Leertaste).</summary>
    public CompanionViewModel Companion { get; }

    public IReadOnlyList<NavItem> Pages { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageContent), nameof(ShowsHelpPage), nameof(ShowsHelpHost))]
    public partial NavItem? SelectedPage { get; set; }

    /// <summary>Der Inhalt der gewählten Seite im Seitenfenster; die Hilfe-Seite fehlt hier, sie steht in <see cref="HelpHost"/> (T-333).</summary>
    public object? PageContent => ShowsHelpPage ? null : SelectedPage?.Page;

    /// <summary>Die Seite „Hilfe“ ist gewählt.</summary>
    public bool ShowsHelpPage => SelectedPage?.Page == Help;

    /// <summary>Die Hilfe-Seite ist zu sehen: gewählt und kein Assistent darüber.</summary>
    public bool ShowsHelpHost => ShowsHelpPage && !IsWizardOpen;

    /// <summary>
    /// Die Hilfe-Seite, sobald sie angelegt ist: Sie bleibt danach bestehen und wird nur versteckt, damit ihr Browser (WebView2) beim Öffnen schon geladen ist,
    /// statt jedes Mal neu zu starten. <c>null</c> bis zum Vorwärmen (<see cref="WarmUpHelp"/>) oder zum ersten Öffnen.
    /// </summary>
    public HelpViewModel? HelpHost { get; private set; }

    public string Connection { get; }

    /// <summary>Der Server ist gerade nicht erreichbar.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConnectionText), nameof(ConnectionTip), nameof(OfflineBanner), nameof(PendingHint), nameof(HasPendingHint))]
    public partial bool IsOffline { get; private set; }

    /// <summary>Ohne Verbindung vorgemerkte Änderungen, die noch zum Server müssen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConnectionText), nameof(ConnectionTip), nameof(OfflineBanner), nameof(PendingHint), nameof(HasPendingHint))]
    public partial int PendingCount { get; private set; }

    /// <summary>Hinweis im Konto-Menü über „Abmelden“: ohne Verbindung wartet eigenes Vorgemerktes auf die nächste Anmeldung.</summary>
    public bool HasPendingHint => IsOffline && PendingCount > 0;

    public string? PendingHint => HasPendingHint ? T(TextKeys.Keys.Shell.Account.Pending, new { count = PendingCount }) : null;

    /// <summary>Vorgemerkte Änderungen, die der Server beim Abgleich abgelehnt hat; die Rezeption muss sie neu klären.</summary>
    public ObservableCollection<FailedChange> Failed { get; } = [];

    [ObservableProperty]
    public partial bool HasFailed { get; private set; }

    /// <summary>„Alle zeigen“ unter den Bannern: auch die dritte Meldung zeigen, bis wieder höchstens zwei anstehen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Banners))]
    public partial bool ShowAllBanners { get; private set; }

    /// <summary>Welche Banner gerade stehen (höchstens zwei, Abgleichfehler zuerst).</summary>
    public ShellBanners Banners => ShellBanners.For(HasFailed, IsOffline, ShowsBackupReminder, ShowAllBanners, Translator, HasWaiting);

    /// <summary>Das Sicherungs-Banner steht auf allen Seiten außer „Sicherung“: dort zeigt die Seite den Zustand selbst, und „Sicherung öffnen“ führte auf die eigene Seite.</summary>
    private bool ShowsBackupReminder => Backup?.HasReminder == true && SelectedPage?.Page != Backup;

    partial void OnIsOfflineChanged(bool value) => RefreshBanners();

    partial void OnHasFailedChanged(bool value) => RefreshBanners();

    private void RefreshBanners()
    {
        if (new[] { HasFailed, IsOffline, HasWaiting, ShowsBackupReminder }.Count(b => b) <= ShellBanners.MaxVisible)
        {
            ShowAllBanners = false;
        }

        OnPropertyChanged(nameof(Banners));
    }

    [RelayCommand]
    private void RevealBanners() => ShowAllBanners = true;

    /// <summary>Aktion „Sicherung öffnen“ am Sicherungs-Banner.</summary>
    [RelayCommand]
    private void OpenBackup() => SelectedPage = Pages.FirstOrDefault(p => p.Page == Backup && Backup is not null) ?? SelectedPage;

    /// <summary>
    /// Die Pille unten links in der Leiste. Läuft die API auf diesem PC (Einzelplatz), zeigte sie nur die Verbindung zum eigenen PC und fehlt (T-110);
    /// fällt die API dort aus, meldet das das Banner „Keine Verbindung“. An einem weiteren PC im Netz und mit Server bleibt sie.
    /// </summary>
    public bool ShowConnection => !_runsLocally;

    public string ConnectionText => T(IsOffline ? TextKeys.Keys.Shell.Connection.Offline : PendingCount > 0 ? TextKeys.Keys.Shell.Connection.Syncing : TextKeys.Keys.Shell.Connection.Online);

    public string ConnectionTip => (IsOffline, PendingCount) switch
    {
        (true, > 0) => T(TextKeys.Keys.Shell.Connection.OfflinePendingTip, new { count = PendingCount }),
        (true, _) => T(TextKeys.Keys.Shell.Connection.OfflineTip),
        (false, > 0) => T(TextKeys.Keys.Shell.Connection.PendingTip, new { count = PendingCount }),
        _ => Connection,
    };

    public string? OfflineBanner
    {
        get
        {
            if (!IsOffline)
            {
                return null;
            }

            // Der Einzelplatz hat keinen Offline-Speicher: dort wird weder vorgemerkt noch ein Ersatzbeleg ausgegeben.
            var key = _runsLocally ? TextKeys.Keys.Shell.Offline.BannerLocal
                : PendingCount > 0 ? TextKeys.Keys.Shell.Offline.BannerPending : TextKeys.Keys.Shell.Offline.Banner;
            var banner = T(key,
                new { seconds = $"{_checkInterval.TotalSeconds:0}", pending = PendingCount });
            return LongOutageHint is { } outage ? $"{banner} {outage}" : banner;
        }
    }

    /// <summary>
    /// Text unter „Beim Abgleich nicht übernommen“: wartet ein abgelehnter Ersatzbeleg seit mehr als 48 Stunden, steht die Erinnerung an die
    /// Meldung auch hier, denn mit Verbindung gibt es den Hinweis „Keine Verbindung“ nicht.
    /// </summary>
    public string FailedMessage => LongOutageHint is { } outage
        ? T(TextKeys.Keys.Shell.Failed.MessageWithHint, new { hint = outage })
        : T(TextKeys.Keys.Shell.Failed.Message);

    /// <summary>Ab dieser Dauer ohne Nacherfassung erinnert die App an die Meldung des Ausfalls (§ 17 RKSV, ADR 0096).</summary>
    public static readonly TimeSpan LongOutage = TimeSpan.FromHours(48);

    /// <summary>
    /// Liegt der älteste noch nicht nacherfasste Ersatzbeleg mehr als 48 Stunden zurück, nennt der Hinweis ihn und die Meldung über
    /// FinanzOnline; sonst null. Zählt vorgemerkte und abgelehnte Ersatzbelege.
    /// </summary>
    public string? LongOutageHint
    {
        get
        {
            var issued = (_api.Offline?.Pending.Select(p => p.Substitute) ?? []).Concat(_api.Offline?.Failed.Select(f => f.Substitute) ?? [])
                .Select(s => s?.SubstituteIssuedAt).OfType<DateTimeOffset>().ToList();
            return issued.Count > 0 && issued.Min() is var oldest && _time.GetUtcNow() - oldest > LongOutage
                ? T(TextKeys.Keys.Shell.Offline.LongOutage, new { issued = $"{DisplayFormats.Current.Date(DayLayout.Local(oldest, _time.LocalTimeZone))} {DisplayFormats.Time(DayLayout.Local(oldest, _time.LocalTimeZone))}" })
                : null;
        }
    }

    public string Initials => DayLayout.Initials(User.DisplayName);

    /// <summary>Vorname unter dem Initialenkreis in der Leiste: wer angemeldet ist, sieht man ohne Klick.</summary>
    public string FirstName => User.DisplayName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .FirstOrDefault(p => char.IsLetter(p[0]) && !p.EndsWith('.')) is { } first ? first.TrimEnd(',') : User.DisplayName;

    /// <summary>Zweite Zeile im Kopf des Konto-Menüs: Rolle und Betrieb.</summary>
    public string? UserRole => User.Access is { } access ? $"{RoleText(access.Role, Translator)} · {access.TenantName}" : null;

    // ---------- Schnellwechsel (ADR 0042) ----------

    /// <summary>Gesetzt, wenn dieser PC ein Empfangsgerät ist: „Abmelden“ heißt dann „Person wechseln“.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SignOutText))]
    public partial SharedDeviceDto? Device { get; private set; }

    internal void ApplyDeviceAccess(SharedDeviceDto? device)
    {
        Device = device;
        Devices.SharedDevice = device;
    }

    public string SignOutText => T(IsSyncingBeforeSignOut ? TextKeys.Keys.Shell.Account.Syncing
        : Device is null ? TextKeys.Keys.Shell.Account.SignOut : TextKeys.Keys.Shell.Account.SwitchPerson);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PinLabel), nameof(PinState))]
    [NotifyCanExecuteChangedFor(nameof(RemovePinCommand))]
    public partial bool HasPin { get; private set; }

    /// <summary>Anzahl der Ziffern der eigenen PIN; null ohne PIN oder bei einer PIN, deren Länge der Server nicht kennt.</summary>
    [ObservableProperty]
    public partial int? PinLength { get; private set; }

    /// <summary>Stand rechts in der PIN-Zeile des Konto-Menüs.</summary>
    public string PinState => T(HasPin ? TextKeys.Keys.Shell.Account.PinSet : TextKeys.Keys.Shell.Account.PinNone);

    /// <summary>Die PIN-Zeile im Konto-Menü ist aufgeklappt.</summary>
    [ObservableProperty]
    public partial bool IsPinOpen { get; set; }

    public string PinLabel => T(HasPin ? TextKeys.Keys.Shell.Pin.LabelNew : TextKeys.Keys.Shell.Pin.Label);

    public string PinHelp => T(PinMinimum == 6 ? TextKeys.Keys.Shell.Pin.HelpExact : TextKeys.Keys.Shell.Pin.Help);

    private int PinMinimum => User.Access?.Role is StaffRole.Owner or StaffRole.GeneralManager ? 6 : 4;

    [ObservableProperty]
    public partial string PinInput { get; set; } = "";

    /// <summary>Name des PIN-Felds (<c>x:Name</c>) für <see cref="FocusRequested"/>.</summary>
    public const string PinField = "PinBox";

    /// <summary>Die Ansicht setzt den Fokus in das Feld dieses Namens.</summary>
    public event Action<string>? FocusRequested;

    /// <summary>Fehler am PIN-Feld (masken.md, R8); verschwindet mit der nächsten Eingabe.</summary>
    [ObservableProperty]
    public partial string? PinError { get; private set; }

    /// <summary>Zweites Feld „PIN wiederholen“: ein Vertipper sperrte die Person sonst am Empfangsgerät aus.</summary>
    [ObservableProperty]
    public partial string PinRepeat { get; set; } = "";

    /// <summary>Name des Felds „PIN wiederholen“ (<c>x:Name</c>) für <see cref="FocusRequested"/>.</summary>
    public const string PinRepeatField = "PinRepeatBox";

    [ObservableProperty]
    public partial string? PinRepeatError { get; private set; }

    [ObservableProperty]
    public partial string? PinText { get; private set; }

    partial void OnPinInputChanged(string value) => PinError = PinRepeatError = null;

    partial void OnPinRepeatChanged(string value) => PinRepeatError = null;

    /// <summary>Eigene PIN festlegen oder ändern; sie gilt am Empfangsgerät und zum Aufheben der Sperre.</summary>
    [RelayCommand]
    private async Task SavePinAsync() => await TrySavePinAsync().ConfigureAwait(true);

    /// <summary>Speichert <see cref="PinInput"/>; bei <c>false</c> steht der Grund an den Feldern oder in <see cref="PinText"/>. Auch der Dialog der Sperre speichert darüber.</summary>
    internal async Task<bool> TrySavePinAsync()
    {
        if (PinInput.Length < PinMinimum)
        {
            PinError = T(TextKeys.Keys.Shell.Pin.TooShort, new { min = PinMinimum });
            FocusRequested?.Invoke(PinField);
            return false;
        }

        if (PinRepeat != PinInput)
        {
            PinRepeatError = T(TextKeys.Keys.Shell.Pin.RepeatDiffers);
            FocusRequested?.Invoke(PinRepeatField);
            return false;
        }

        var length = PinInput.Length;
        var result = await _api.PutAsync<object>("api/auth/pin", new QuickSwitchPin(PinInput)).ConfigureAwait(true);
        PinInput = PinRepeat = "";
        if (result.Status == HttpStatusCode.BadRequest)
        {
            PinText = null;
            PinError = result.Error;
            FocusRequested?.Invoke(PinField);
            return false;
        }

        if (!result.Ok)
        {
            PinText = result.Error;
            return false;
        }

        PinText = T(HasPin ? TextKeys.Keys.Shell.Pin.Changed : TextKeys.Keys.Shell.Pin.Set);
        HasPin = true;
        PinLength = length;
        return true;
    }

    /// <summary>Leert die PIN-Felder samt Fehlern und Meldung.</summary>
    internal void ClearPinForm()
    {
        PinInput = PinRepeat = "";
        PinError = PinRepeatError = PinText = null;
    }

    /// <summary>Eigene PIN entfernen; am Empfangsgerät geht der Wechsel zum eigenen Zugang danach nur noch mit voller Anmeldung.</summary>
    [RelayCommand(CanExecute = nameof(HasPin))]
    private async Task RemovePinAsync()
    {
        var result = await _api.DeleteAsync<object>("api/auth/pin").ConfigureAwait(true);
        PinInput = PinRepeat = "";
        if (!result.Ok)
        {
            PinText = result.Error;
            return;
        }

        PinText = T(TextKeys.Keys.Shell.Pin.Removed);
        HasPin = false;
        PinLength = null;
    }

    public string UserText => User.Access is { } access ? $"{User.DisplayName}\n{RoleText(access.Role, Translator)} · {access.TenantName}" : User.DisplayName;

    /// <summary>Name des Konto-Knopfs für den Screenreader: „Konto Eva Muster, Inhaberin · …“ statt der Initialen.</summary>
    public string AccountName => T(TextKeys.Keys.Shell.Account.Name, new { user = UserText.Replace("\n", ", ", StringComparison.Ordinal) });

    public string ThemeText => T(_theme.Choice switch
    {
        ThemeChoice.Light => TextKeys.Keys.Shell.Theme.Light,
        ThemeChoice.Dark => TextKeys.Keys.Shell.Theme.Dark,
        _ => TextKeys.Keys.Shell.Theme.System,
    });

    /// <summary>Name des Farbschema-Knopfs für den Screenreader: „Farbschema: Hell“.</summary>
    public string ThemeAccessibleName => T(TextKeys.Keys.Shell.Theme.Name, new { theme = ThemeText });

    public string ThemeTip => T(TextKeys.Keys.Shell.Theme.Tip, new { theme = ThemeText });

    public bool ThemeIsLight => _theme.Choice == ThemeChoice.Light;

    public bool ThemeIsDark => _theme.Choice == ThemeChoice.Dark;

    public bool ThemeIsSystem => _theme.Choice == ThemeChoice.System;

    /// <summary>Die vier Möglichkeiten im Menü „Schriftgröße“: „Wie Windows“ (mit der wirksamen Stufe dahinter) und die drei Stufen; die gewählte ist markiert.</summary>
    public IReadOnlyList<TextSizeOption> TextSizeOptions =>
    [
        new(null, T(TextKeys.Keys.Shell.TextSize.LikeWindows, new { size = TextSizeName(_typeScale.SystemSize) }), _typeScale.Choice is null),
        .. Enum.GetValues<TextSize>().Select(size => new TextSizeOption(size, TextSizeName(size), _typeScale.Choice == size)),
    ];

    /// <summary>Name des Knopfs in der Navigation für den Screenreader und die Kurzinfo: „Schriftgröße: Wie Windows (derzeit Groß)“.</summary>
    public string TextSizeText => _typeScale.Choice is null
        ? T(TextKeys.Keys.Shell.TextSize.LikeWindows, new { size = TextSizeName(_typeScale.Effective) })
        : TextSizeName(_typeScale.Effective);

    /// <summary>Name und Kurzinfo des Knopfs „Schrift“: „Schriftgröße: Groß“.</summary>
    public string TextSizeAccessibleName => T(TextKeys.Keys.Shell.TextSize.Name, new { size = TextSizeText });

    private string TextSizeName(TextSize size) => T(size switch
    {
        TextSize.Large => TextKeys.Keys.Shell.TextSize.Large,
        TextSize.ExtraLarge => TextKeys.Keys.Shell.TextSize.ExtraLarge,
        _ => TextKeys.Keys.Shell.TextSize.Normal,
    });

    /// <summary>Kalender laden; mit Buchungsrecht auch die Geräte, damit ein hier gewähltes Kartenterminal sofort angesteuert wird.</summary>
    public async Task InitializeAsync()
    {
        if (User.Rights.Contains(AccessRight.Book) && !_stop.IsCancellationRequested)
        {
            _deviceInitialization ??= ObserveDeviceInitializationAsync(_stop.Token);
        }

        if (HasInbox)
        {
            // Gleich anmelden, damit die Zahl offener Nachrichten in der Navigation stimmt, bevor jemand den Posteingang öffnet.
            _ = Inbox.InitializeAsync();
        }

        if (Sync is not null)
        {
            _ = Sync.RefreshAsync();
        }

        if (Backup is not null)
        {
            _ = Backup.RunIfDueAsync();
        }

        if (HasCalendar)
        {
            await Calendar.InitializeAsync().ConfigureAwait(true);
        }

        // Nach Dispose ist die Quelle freigegeben; ihr Token darf nicht mehr gelesen werden.
        _loop ??= _stop.IsCancellationRequested ? Task.CompletedTask : RunAsync(_stop.Token);
    }

    private async Task ObserveDeviceInitializationAsync(CancellationToken ct)
    {
        try
        {
            await Devices.InitializeForSessionAsync(ct).ConfigureAwait(true);
        }
        catch (OperationCanceledException ex) when (ct.IsCancellationRequested && ex.CancellationToken == ct && ex.InnerException is null)
        {
        }
        catch (Exception ex)
        {
            LogDeviceLoadFailure?.Invoke(ex);
            Toast = T(TextKeys.Keys.Shell.Toast.DevicesNotLoaded);
        }
    }

    /// <summary>Im Hintergrund: Verbindung prüfen, Vorgemerktes senden und den Stand für den Betrieb ohne Internet auffrischen.</summary>
    private async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(_checkInterval, ct).ConfigureAwait(true);
                await CheckInAsync(ct: ct).ConfigureAwait(true);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
        }
    }

    /// <summary>
    /// Ein Durchgang: ohne Verbindung oder mit Vorgemerktem den Server anfragen; ist er wieder da, Vorgemerktes senden und den Kalender neu laden.
    /// Alle zehn Minuten die nächsten Tage vorausladen.
    /// </summary>
    public async Task CheckInAsync(Action<bool>? connectionChecked = null, CancellationToken ct = default)
    {
        var checkedConnection = false;
        var wasOffline = _api.IsOffline || Calendar.IsOfflineView;
        if (wasOffline || PendingCount > 0)
        {
            var status = await _api.GetAsync<SystemStatus>("api/system/status", ct).ConfigureAwait(true);
            if (!status.Ok)
            {
                RefreshOffline();
                connectionChecked?.Invoke(!_api.IsOffline);
                if (_local is not null)
                {
                    // Einzelplatz: Hat sich die API beendet, startet sie sonst niemand, bis die App neu geöffnet wird.
                    await _local.EnsureApiRunningAsync(ct).ConfigureAwait(true);
                }

                return;
            }

            var sent = await _api.SyncAsync(ct).ConfigureAwait(true);
            RefreshOffline();
            checkedConnection = true;
            connectionChecked?.Invoke(!_api.IsOffline);
            if ((sent > 0 || wasOffline) && HasCalendar)
            {
                await Calendar.RefreshAsync().ConfigureAwait(true);
            }

            if (wasOffline && !_api.IsOffline)
            {
                // Wieder verbunden: was ohne Verbindung aus dem lokalen Stand kam, neu laden, ohne dass jemand „Verbindung prüfen“ drückt.
                await Customers.ReloadListAsync().ConfigureAwait(true);
                if (HasInbox)
                {
                    await Inbox.ReloadAfterOutageAsync().ConfigureAwait(true);
                }
            }
        }

        if (!checkedConnection)
        {
            connectionChecked?.Invoke(!_api.IsOffline);
            if (SelectedPage?.Page == Calendar && !_api.IsOffline)
            {
                // Scheiterte das Neulesen der Stammdaten beim Anzeigen, holt der Takt es nach; ohne Vormerkung tut das nichts.
                await Calendar.ReturnAsync(dayStale: false).ConfigureAwait(true);
            }
        }

        // Nach dem Abgleich, auch wenn ein anderer Aufruf die Verbindung zuerst bemerkt hat: das vorgemerkte Einchecken muss vor der Rechnung beim Server sein.
        await Pos.ResumeAfterOutageAsync().ConfigureAwait(true);

        if (HasInbox && !_api.IsOffline)
        {
            await Inbox.CheckInAsync().ConfigureAwait(true);
        }

        if (Sync is not null)
        {
            await Sync.RefreshAsync().ConfigureAwait(true);
        }

        if (Backup is not null)
        {
            await Backup.RunIfDueAsync().ConfigureAwait(true);
        }

        if (_api.Offline is not null && !_api.IsOffline && _time.GetUtcNow() - _lastPrefetch >= TimeSpan.FromMinutes(10))
        {
            await PrefetchAsync(ct).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Lädt, was die Rezeption bei einem Ausfall braucht: Stammdaten und Kalender der nächsten sieben Tage aller Standorte,
    /// die Kundenkarten der Gäste dieser Tage und die Kassa-Artikel. Die Antworten landen im lokalen Stand.
    /// </summary>
    public async Task PrefetchAsync(CancellationToken ct = default)
    {
        try
        {
            await PrefetchCoreAsync(ct).ConfigureAwait(true);
        }
        finally
        {
            _api.Offline?.Flush();
        }
    }

    private async Task PrefetchCoreAsync(CancellationToken ct)
    {
        _lastPrefetch = _time.GetUtcNow();
        await RemoveAnonymizedAsync(ct).ConfigureAwait(true);
        var customers = new HashSet<Guid>();
        foreach (var location in Calendar.Locations)
        {
            await _api.GetAsync<LocationResources>($"api/locations/{location.Id}/resources", ct).ConfigureAwait(true);
            var zone = TimeZoneInfo.FindSystemTimeZoneById(location.TimeZone);
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_time.GetUtcNow(), zone).DateTime);
            for (var i = 0; i < 7; i++)
            {
                var day = await _api.GetAsync<CalendarDay>($"api/locations/{location.Id}/calendar?date={WireFormat.Date(today.AddDays(i))}", ct)
                    .ConfigureAwait(true);
                if (day.Status == 0)
                {
                    return;
                }

                customers.UnionWith(day.Value?.Appointments.Select(a => a.CustomerId) ?? []);
                // Die Tagesliste der Kassa nennt bezahlte Anzahlungen; der Ersatzbeleg ohne Verbindung zieht sie ab (ADR 0096).
                if (User.Rights.Contains(AccessRight.Book)
                    && (await _api.GetAsync<PosDayListDto>(PosViewModel.DayListPath(location.Id, today.AddDays(i)), ct).ConfigureAwait(true)).Status == 0)
                {
                    return;
                }
            }
        }

        foreach (var id in customers.Take(300))
        {
            if ((await _api.GetAsync<CustomerDto>($"api/customers/{id}", ct).ConfigureAwait(true)).Status == 0)
            {
                return;
            }
        }

        if (User.Rights.Contains(AccessRight.Book))
        {
            await _api.GetAsync<List<CashRegisterDto>>("api/pos/registers", ct).ConfigureAwait(true);
            await _api.GetAsync<List<ArticleDto>>("api/pos/articles", ct).ConfigureAwait(true);
            foreach (var location in Calendar.Locations)
            {
                await _api.GetAsync<PosCatalogDto>($"api/pos/locations/{location.Id}/catalog", ct).ConfigureAwait(true);
            }
        }
    }

    /// <summary>
    /// Gäste, die inzwischen auf einem anderen Gerät anonymisiert wurden, aus dem lokalen Stand entfernen (ADR 0093). Das Fenster
    /// liegt einen Tag über <see cref="OfflineCache.MaxAge"/>: Älteres zeigt der Stand ohnehin nicht mehr, ein Merker je Gerät ist unnötig.
    /// </summary>
    private async Task RemoveAnonymizedAsync(CancellationToken ct)
    {
        if (_api.Offline is null)
        {
            return;
        }

        var since = _time.GetUtcNow() - OfflineCache.MaxAge - TimeSpan.FromDays(1);
        var result = await _api.GetAsync<AnonymizedCustomers>(AnonymizedSincePath(since), ct).ConfigureAwait(true);
        if (result.Value?.Ids.Where(_removedCustomers.Add).ToList() is { Count: > 0 } fresh)
        {
            _api.Offline?.RemoveCustomers(fresh);
        }
    }

    /// <summary>Der Zeitstempel geht an den Server und steht deshalb immer in ISO 8601, egal welche Kultur der Thread hat.</summary>
    internal static string AnonymizedSincePath(DateTimeOffset since) => $"{OfflineCache.AnonymizedPath}?since={since.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)}";

    // In dieser Sitzung schon Entferntes: spart die Suche durch den ganzen Stand bei jedem Lauf.
    private readonly HashSet<Guid> _removedCustomers = [];

    [RelayCommand]
    private void DismissFailed(FailedChange failed) => _api.Offline?.DismissFailed(failed.Id);

    /// <summary>Abgelehnten Ersatzbeleg erneut nacherfassen (ADR 0096).</summary>
    [RelayCommand]
    private async Task RetryFailedAsync(FailedChange failed)
    {
        _api.Offline?.Retry(failed.Id);
        await CheckInAsync().ConfigureAwait(true);
    }

    /// <summary>Aktion „Verbindung prüfen“ am Offline-Banner: denselben Durchgang wie im Hintergrund sofort laufen lassen und das Ergebnis als Toast melden.</summary>
    [RelayCommand]
    private async Task CheckConnectionAsync()
    {
        await CheckInAsync(connectionChecked: online => Confirmation.Show(T(online ? TextKeys.Keys.Shell.Offline.Connected : TextKeys.Keys.Shell.Offline.StillOffline))).ConfigureAwait(true);
    }

    private void RefreshOffline()
    {
        IsOffline = _api.IsOffline;
        // Nur was diese Anmeldung senden kann; Vorgemerktes anderer Personen nennt das eigene Banner (T-398).
        PendingCount = _api.Offline?.Sendable.Count ?? 0;
        Failed.Clear();
        foreach (var failed in _api.Offline?.Failed ?? [])
        {
            Failed.Add(failed);
        }

        HasFailed = Failed.Count > 0;
        RefreshWaiting();
        // Der Hinweis nach 48 Stunden hängt an der Uhr, nicht an einer Änderung: bei jedem Abgleich neu lesen.
        OnPropertyChanged(nameof(OfflineBanner));
        OnPropertyChanged(nameof(LongOutageHint));
        OnPropertyChanged(nameof(FailedMessage));
        Calendar.ShowPending();
    }

    /// <summary>Hintergrundabgleich beenden (beim Abmelden).</summary>
    public void Dispose()
    {
        if (HelpContent.ShowInApp == ShowHelpInPanel)
        {
            HelpContent.ShowInApp = null;
        }

        if (HelpContent.ShowManualInApp == ShowHelp)
        {
            HelpContent.ShowManualInApp = null;
        }

        Logs?.Dispose();
        Pos.Detach();
        Calendar.UnfollowTypeScale();
        Help.UnfollowTypeScale();
        Companion.HelpArea?.UnfollowTypeScale();
        Help.UnfollowTheme();
        Companion.HelpArea?.UnfollowTheme();
        Companion.Dispose();
        if (!_stop.IsCancellationRequested)
        {
            _stop.Cancel();
        }

        _stop.Dispose();
        GC.SuppressFinalize(this);
    }

    private void OnUi(Action action)
    {
        if (_ui is null || SynchronizationContext.Current == _ui)
        {
            action();
        }
        else
        {
            _ui.Post(_ => action(), null);
        }
    }

    /// <summary>Bereiche laden ihre Daten erst beim ersten Öffnen.</summary>
    partial void OnSelectedPageChanged(NavItem? value)
    {
        if (value?.Page == Help)
        {
            WarmUpHelp();
            // Die bestehende Seite sieht kein neues Anhängen: offene Fragen auffrischen und die Übersicht öffnen wie beim ersten Zeigen.
            Help.EnsureShown();
        }

        RefreshBanners();
        // Ohne Seite (die Leiste räumt die Auswahl) gibt es nichts zu laden; „Abgleich“ fehlt im Server-Betrieb,
        // dann wäre „value?.Page == Sync“ null == null gewesen und Sync!.RefreshAsync() abgestürzt.
        if (value is null || _returning)
        {
            return;
        }

        if (RegisterWizard is { IsBusy: true } && _shown is { } shown && value != shown)
        {
            ReturnTo(shown);
            return;
        }

        if (_shown?.Page == AdminPage && value != _shown && AdminPage.HasUnsavedChanges)
        {
            // Ungespeicherte Änderungen in der Verwaltung: erst fragen, dann wechseln; bis dahin bleibt die Seite stehen.
            ReturnTo(_shown);
            _ = LeaveAdminAsync(value);
            return;
        }

        if (_shown?.Page == AdminPage && value != _shown)
        {
            // Dort entstehen Personen, Räume, Behandlungen und Standorte; der Kalender liest sie beim nächsten Anzeigen neu (T-436).
            Calendar.MarkMasterDataStale();
        }

        // Die Live-Anzeige der Protokolle läuft nur, solange die Maske offen ist.
        if (Logs is not null && value.Page != Logs)
        {
            Logs.IsLive = false;
        }

        _shown = value;
        CloseSetupWizard();
        RegisterWizard?.Close();

        Companion.InCalendar = value.Page == Calendar;
        Companion.ShowPage(value.Key);
        if (Companion.InCalendar)
        {
            SyncAssistantTab();
        }

        // Wer in der Kassa war, hat dort vielleicht einen Termin abgerechnet; das offene Panel braucht den neuen Stand.
        if (value.Page == Pos)
        {
            _calendarStale = true;
        }

        if (value.Page == Calendar && !_showingProbe)
        {
            // Der Dienstplan bestimmt die Verfügbarkeit im Kalender. Offene Termine und Eingaben bleiben, wie bei jedem Neuladen des Tages.
            var dayStale = _calendarStale;
            _calendarStale = false;
            _ = Calendar.ReturnAsync(dayStale);
            // Eine Anzahlung ändert den Termin nicht, das offene Panel bliebe sonst beim Stand vor der Kassa (T-265).
            if (dayStale && Calendar.Selected is { IsEditingCard: false } panel)
            {
                _ = panel.LoadDepositAsync();
            }
        }
        else if (value.Page == Inbox)
        {
            _ = Inbox.RefreshAsync();
        }
        else if (Sync is not null && value.Page == Sync)
        {
            _ = Sync.RefreshAsync();
        }
        else if (value.Page == AdminPage)
        {
            _ = AdminPage.InitializeAsync();
        }
        else if (Logs is not null && value.Page == Logs)
        {
            _ = Logs.RefreshAsync();
        }
        else if (value.Page == Customers)
        {
            _ = Customers.InitializeAsync();
            _ = Customers.ReloadVisitsAsync();
        }
        else if (value.Page == Activity)
        {
            _ = Activity.OpenAsync();
        }
        else if (value.Page == Pos)
        {
            Pos.DevicesChanged();
            _ = Pos.OpenAsync(Calendar.Location?.Id);
        }

        // Auch wenn die Kassa schon vorher verlassen war: Die Antwort auf „Bezahlen“ kann danach gekommen sein.
        if (value.Page != Pos)
        {
            Pos.EndPaidSale();
        }
    }

    /// <summary>Die zuletzt gezeigte Seite; von ihr aus wird beim Verlassen der Verwaltung gefragt.</summary>
    private NavItem? _shown;

    /// <summary>Der Tag im Kalender ist veraltet (Dienstplan, Schließzeit, Kassa), seit er zuletzt offen war.</summary>
    private bool _calendarStale;

    private bool _showingProbe;

    private bool _returning;

    /// <summary>
    /// Zurück zur Seite, die gefragt hat. Kam der Wechsel aus der Navigationsleiste, übernimmt sie einen Wert, den das Modell noch während ihrer eigenen Auswahl
    /// zurücksetzt, nicht; deshalb erst danach (gepostet), dann sieht sie eine echte Änderung.
    /// </summary>
    private void ReturnTo(NavItem page)
    {
        void Return()
        {
            _returning = true;
            SelectedPage = page;
            _returning = false;
        }

        if (_ui is null)
        {
            Return();
        }
        else
        {
            _ui.Post(_ => Return(), null);
        }
    }

    private async Task LeaveAdminAsync(NavItem target)
    {
        if (await AdminPage.ConfirmLeaveAsync().ConfigureAwait(true))
        {
            SelectedPage = target;
        }
    }

    /// <summary>Vorschlag des Assistenten: zum Tag des Termins springen und ihn markieren.</summary>
    internal void ShowAppointment(Guid id, DateTimeOffset? start)
    {
        var zone = Calendar.Location is { } location ? TimeZoneInfo.FindSystemTimeZoneById(location.TimeZone) : TimeZoneInfo.Local;
        var date = start is { } s ? DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(s, zone).DateTime) : Calendar.Date;
        SelectedPage = Pages.First(p => p.Page == Calendar);
        Calendar.OpenSearchHit(new CalendarSearchHit("", "", date, id));
    }

    /// <summary>„Termin öffnen“ bei einem Storno im Verlauf: der Kalender springt auf den Tag und zeigt das Panel des stornierten Termins (wie über die Kundenkarte).</summary>
    internal void ShowCancelledAppointment(Guid id, DateTimeOffset start)
    {
        SelectedPage = Pages.First(p => p.Page == Calendar);
        Calendar.OpenAppointmentOn(id, start);
    }

    /// <summary>„Neue Zeit wählen“ im Verlauf: der Kalender zeigt den nächsten freien Tag und den stornierten Termin mit der Verschieben-Karte und den Freie-Zeit-Vorschlägen.</summary>
    internal async Task ShowRestoreAtNewTimeAsync(NewTimeRequest request)
    {
        SelectedPage = Pages.First(p => p.Page == Calendar);
        if (!await CalendarReadyAsync().ConfigureAwait(true))
        {
            return;
        }

        await Calendar.ShowRestoreAtNewTimeAsync(request).ConfigureAwait(true);
    }

    /// <summary>„Behandlung öffnen“ im Verlauf: die Behandlung in den Stammdaten der Verwaltung.</summary>
    internal void ShowTreatment(Guid treatmentId) => OpenAdmin(AdminPage.Show("masterData", "treatments", treatmentId));

    /// <summary>„Dienstplan öffnen“ im Verlauf: der Wochenplan im Bereich Team, die Woche des Tages am gewählten Standort.</summary>
    internal void ShowRosterWeek(DateOnly day, Guid? employeeId) => OpenAdmin(AdminPage.Show("roster", id: employeeId, location: Calendar.Location?.Id, from: day));

    /// <summary>„Zugang öffnen“ im Verlauf: der Zugang der Person auf ihrer Karte im Bereich Team.</summary>
    internal void ShowAccess(Guid? employeeId) => OpenAdmin(AdminPage.Show("staff", id: employeeId));

    /// <summary>„Storniert n“ in der Kopfzeile des Kalenders: der Verlauf zeigt die Stornos dieses Tages.</summary>
    internal async Task ShowCancelledAsync(DateOnly day)
    {
        // Die Filter setzt ShowDayAsync gleich beim Aufruf; der Wechsel der Seite lädt danach mit denselben Filtern.
        var shown = Activity.ShowDayAsync(day, ActivityKind.Cancelled);
        SelectedPage = Pages.First(p => p.Page == Activity);
        await shown.ConfigureAwait(true);
    }

    /// <summary>„Beleg anzeigen“ im Verlauf: Kassa, Reiter Belege, Tag des Belegs, Beleg gewählt.</summary>
    internal async Task ShowReceiptAsync(Guid receiptId, DateTimeOffset issuedAt)
    {
        if (!await Pos.ConfirmLeaveInvoiceAsync().ConfigureAwait(true))
        {
            return;
        }

        var zone = Calendar.Location is { } location ? TimeZoneInfo.FindSystemTimeZoneById(location.TimeZone) : TimeZoneInfo.Local;
        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(issuedAt, zone).DateTime);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_time.GetUtcNow(), zone).DateTime);
        SelectedPage = Pages.First(p => p.Page == Pos);
        Pos.Mode = PosMode.Receipts;
        Pos.ReceiptDaysBack = Math.Max(0, today.DayNumber - day.DayNumber);
        await Pos.InitializeAsync(Calendar.Location?.Id).ConfigureAwait(true);
        await Pos.LoadReceiptsAsync(receiptId).ConfigureAwait(true);
    }

    /// <summary>„Alle Termine von Steffi Huber“: der Kalender zeigt sie über sieben Tage.</summary>
    internal async Task ShowCustomerAppointmentsAsync(Guid customerId)
    {
        SelectedPage = Pages.First(p => p.Page == Calendar);
        await Calendar.FilterByCustomerAsync(customerId).ConfigureAwait(true);
    }

    /// <summary>„Freie Zeit suchen“ im Kalender, vorbelegt aus Assistent, Warteliste oder Posteingang; <paramref name="start"/> ist der Tag, ab dem gesucht wird.</summary>
    internal async Task ShowFreeTimeAsync(FreeTimePrefill prefill, DateTimeOffset? start)
    {
        var zone = Calendar.Location is { } location ? TimeZoneInfo.FindSystemTimeZoneById(location.TimeZone) : TimeZoneInfo.Local;
        var today = DateOnly.FromDateTime(_time.GetLocalNow().DateTime);
        var day = start is { } s ? DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(s, zone).DateTime) : (DateOnly?)null;
        SelectedPage = Pages.First(p => p.Page == Calendar);
        if (!await CalendarReadyAsync().ConfigureAwait(true))
        {
            return;
        }

        // Vergangene Tage haben keine freie Zeit: dann ab heute suchen.
        await Calendar.ShowFreeTimeAsync(prefill, day is { } d && d < today ? today : day).ConfigureAwait(true);
    }

    /// <summary>Aus der Meldung „Gast hat sich nicht gemeldet“: die Anfrage mit der Vormerkung im Posteingang öffnen.</summary>
    internal async Task ShowInboxMailAsync(Guid mailId)
    {
        SelectedPage = Pages.First(p => p.Page == Inbox);
        await Inbox.ShowMailAsync(mailId).ConfigureAwait(true);
    }

    /// <summary>Der Posteingang aus „Postfach &amp; Nummern“, mit Kennung nur die Nachrichten dieses Postfachs.</summary>
    private Task ShowMailboxInboxAsync(Guid? mailboxId, string? name)
    {
        SelectedPage = Pages.First(p => p.Page == Inbox);
        return Inbox.FilterMailboxAsync(mailboxId, name, onlyOpen: mailboxId is not null);
    }

    internal async void ShowRequest()
    {
        SelectedPage = Pages.First(p => p.Page == Calendar);
        if (!await CalendarReadyAsync().ConfigureAwait(true))
        {
            return;
        }

        Calendar.OpenRequestCommand.Execute(null);
    }

    private void ShowMessages()
    {
        SelectedPage = Pages.First(p => p.Page == Calendar);
        Calendar.OpenMessagesCommand.Execute(null);
    }

    internal void ShowWaitlist()
    {
        SelectedPage = Pages.First(p => p.Page == Calendar);
        Calendar.OpenWaitlistCommand.Execute(null);
    }

    /// <summary>Auftrag aus „KI und Hilfe“ (Ä319): „offene Rechnung“ öffnet die Rechnung in der Kassa, alle anderen die Maske im Kalender; gespeichert wird dort.</summary>
    internal async Task OpenAssistantOrderAsync(AssistantSuggestion order)
    {
        if (order.Kind == AssistantSuggestionKind.OpenBill)
        {
            if (order.TargetId is { } bill)
            {
                if (!await OpenCheckoutAsync(order.LocationId).ConfigureAwait(true))
                {
                    return;
                }

                await Pos.OpenBillByIdAsync(bill).ConfigureAwait(true);
            }

            return;
        }

        SelectedPage = Pages.First(p => p.Page == Calendar);
        if (!await CalendarReadyAsync().ConfigureAwait(true))
        {
            return;
        }

        await Calendar.OpenAssistantOrderAsync(order).ConfigureAwait(true);
    }

    /// <summary>
    /// Kassa mit einer Rechnung von außen öffnen (Kalender, Kundenkarte, Gruppe, Eintritt, Assistent): immer auf dem Reiter „Kassieren“, sonst läge die
    /// Rechnung unsichtbar hinter „Belege“ oder „Kassenlade &amp; Abschluss“ (T-032). Die Navigation über die Seitenleiste behält den Reiter.
    /// </summary>
    private async Task<bool> OpenCheckoutAsync(Guid? locationId)
    {
        // Getippte Eingaben zum Rechnungsempfänger gehen nur nach „Eingaben verwerfen?“ verloren; „Weiter bearbeiten“ lässt alles, wie es ist.
        if (!await Pos.ConfirmLeaveInvoiceAsync().ConfigureAwait(true))
        {
            return false;
        }

        SelectedPage = Pages.First(p => p.Page == Pos);
        Pos.Mode = PosMode.Checkout;
        await Pos.InitializeAsync(locationId).ConfigureAwait(true);
        return true;
    }

    public async Task CheckoutAsync(AppointmentDto appointment) => await TryCheckoutAsync(appointment).ConfigureAwait(true);

    private async Task<bool> TryCheckoutAsync(AppointmentDto appointment)
    {
        var paid = Pos.PaidBills;
        if (!await OpenCheckoutAsync(appointment.LocationId).ConfigureAwait(true))
        {
            return false;
        }

        return await Pos.AddAppointmentAsync(appointment, paid).ConfigureAwait(true);
    }

    /// <summary>„Mit kassieren“ im Termin-Panel: der Termin auf die Rechnung, danach der vorgeschlagene Artikel (Slice 115).</summary>
    public async Task CheckoutAsync(AppointmentDto appointment, Guid articleId)
    {
        var paid = Pos.PaidBills;
        if (!await OpenCheckoutAsync(appointment.LocationId).ConfigureAwait(true))
        {
            return;
        }

        var register = Pos.Register?.Id;
        var booked = await Pos.AddAppointmentAsync(appointment, paid).ConfigureAwait(true);
        await Pos.FollowWithArticleAsync(articleId, register, booked).ConfigureAwait(true);
    }

    /// <summary>Alle Teile einer gemeinsamen Buchung auf eine Rechnung; die Rechnung gehört zum Gast des ersten Teils.</summary>
    public async Task CheckoutGroupAsync(IReadOnlyList<AppointmentDto> parts)
    {
        if (parts.Count == 0)
        {
            return;
        }

        var paid = Pos.PaidBills;
        if (!await OpenCheckoutAsync(parts[0].LocationId).ConfigureAwait(true))
        {
            return;
        }

        // Alle zugleich in die Reihe: Sie bucht nacheinander und behält die Meldung jedes Teils.
        await Task.WhenAll(parts.Select(part => Pos.AddAppointmentAsync(part, paid))).ConfigureAwait(true);
    }

    /// <summary>Kassa öffnen und die Anzahlung auf den Termin kassieren (T-265).</summary>
    public async Task CollectDepositAsync(AppointmentDto appointment)
    {
        if (await OpenCheckoutAsync(appointment.LocationId).ConfigureAwait(true))
        {
            await Pos.AddDepositAsync(appointment).ConfigureAwait(true);
        }
    }

    public async Task CheckoutVisitAsync(AreaVisitDto visit)
    {
        var paid = Pos.PaidBills;
        if (!await OpenCheckoutAsync(visit.LocationId).ConfigureAwait(true))
        {
            return;
        }

        await Pos.AddVisitAsync(visit, paid).ConfigureAwait(true);
    }

    public async Task ShowCustomerAsync(Guid customerId)
    {
        SelectedPage = Pages.First(p => p.Page == Customers);
        await Customers.InitializeAsync().ConfigureAwait(true);
        await Customers.ShowAsync(customerId).ConfigureAwait(true);
    }

    /// <summary>
    /// Wartet nach einem Sprung zum Kalender, bis er neue Stammdaten kennt; antwortet der Server nicht, öffnet sich das Formular nach kurzer Zeit mit den bisherigen.
    /// </summary>
    /// <returns>Falsch, wenn inzwischen eine andere Seite gewählt ist; dann soll sich dort nichts mehr öffnen.</returns>
    private async Task<bool> CalendarReadyAsync()
    {
        if (Calendar.Ready.IsCompleted || _api.IsOffline)
        {
            return true;
        }

        if (Calendar.Columns.Count == 0)
        {
            // Ohne bisherige Spalten ließe sich nichts öffnen: dann ohne Frist warten.
            await Calendar.Ready.ConfigureAwait(true);
            return SelectedPage?.Page == Calendar;
        }

        try
        {
            await Calendar.Ready.WaitAsync(TimeSpan.FromSeconds(3), _time).ConfigureAwait(true);
        }
        catch (TimeoutException)
        {
            // Weiter mit den bisherigen Stammdaten; das Neulesen läuft im Hintergrund zu Ende.
        }

        return SelectedPage?.Page == Calendar;
    }

    /// <summary>„Anlegen und Termin buchen“ in den Kunden: der Kalender öffnet die Buchung mit dem neuen Gast.</summary>
    private async void BookForCustomer(CustomerDto guest)
    {
        SelectedPage = Pages.First(p => p.Page == Calendar);
        if (!await CalendarReadyAsync().ConfigureAwait(true))
        {
            return;
        }

        Calendar.OpenBookingFor(guest);
    }

    /// <summary>„Bearbeiten“ in der Kundenübersicht des Posteingangs: die Kundenkarte mit den Kundendaten zum Bearbeiten.</summary>
    public async Task EditCustomerAsync(Guid customerId)
    {
        await ShowCustomerAsync(customerId).ConfigureAwait(true);
        Customers.EditContactCommand.Execute(null);
    }

    /// <summary>„Zur Personalakte“ aus der Erinnerung an ein Folgegespräch (R05 Slice 110).</summary>
    internal void ShowHrFile(Guid employeeId) => OpenAdmin(AdminPage.Show("masterData", "team", employeeId, PersonCardViewModel.HrFileTab));

    internal void ShowPersonDuties(Guid employeeId) => OpenAdmin(AdminPage.Show("masterData", "team", employeeId, PersonCardViewModel.DutiesTab));

    /// <summary>Die Verwaltung bei einer bestimmten Stelle öffnen (z. B. eine Behandlung bearbeiten; dort gleich beim Ablauf).</summary>
    internal void ShowAdmin(string page, string? tab, Guid? id) => OpenAdmin(AdminPage.Show(page, tab, id, tab == "treatments" ? "ablauf" : null));

    /// <summary>
    /// Wechselt nach einem Sprung zur Verwaltung. Hat die Person dort gar keinen Bereich, bleibt die Seite stehen und der Hinweis aus
    /// <see cref="AdminPageViewModel.Show"/> erscheint als Meldung unten (Slice 103).
    /// </summary>
    private void OpenAdmin(string? problem)
    {
        if (problem is not null && AdminPage.Areas.Count == 0)
        {
            Toast = problem;
            return;
        }

        Toast = null;
        SelectedPage = Pages.First(p => p.Page == AdminPage);
    }

    /// <summary>Der Assistent „Betrieb einrichten“ (ADR 0104); er liegt über der gewählten Seite, solange er offen ist.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSetupWizardOpen), nameof(IsWizardOpen), nameof(ShowsHelpHost))]
    public partial SetupWizardViewModel? SetupWizard { get; private set; }

    public bool IsSetupWizardOpen => SetupWizard is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRegisterWizardOpen), nameof(IsWizardOpen), nameof(ShowsHelpHost))]
    public partial RegisterWizardViewModel? RegisterWizard { get; private set; }

    public bool IsRegisterWizardOpen => RegisterWizard is not null;

    public bool IsWizardOpen => IsSetupWizardOpen || IsRegisterWizardOpen;

    /// <summary>Abschluss von „Spa einrichten“ über der ganzen Shell; solange er offen ist, sind Leiste und Seiten gesperrt.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSetupDoneOpen), nameof(IsWorkspaceEnabled))]
    public partial SetupDoneViewModel? SetupDone { get; private set; }

    public bool IsSetupDoneOpen => SetupDone is not null;

    /// <summary>Leiste und Arbeitsfläche sind bedienbar: weder gleicht „Abmelden“ noch ab, noch liegt der Abschluss der Einrichtung darüber.</summary>
    public bool IsWorkspaceEnabled => !IsSyncingBeforeSignOut && !IsSetupDoneOpen;

    /// <summary>
    /// Einmal direkt nach „Spa einrichten“: im Einzelplatz zuerst der Abschluss mit dem Wiederherstellungsschlüssel, danach (und ohne lokale Sicherung sofort)
    /// der Assistent „Betrieb einrichten“.
    /// </summary>
    /// <param name="loading">Das Laden der Shell; der Assistent öffnet sich erst danach.</param>
    public Task FinishSetupAsync(string spaName, Task loading)
    {
        if (Backup is not { CanConfigure: true, IsDemo: false } backup)
        {
            return OpenWizardAfterAsync(loading);
        }

        SetupDone = new SetupDoneViewModel(backup, spaName, () =>
        {
            SetupDone = null;
            _ = OpenWizardAfterAsync(loading);
        }, Translator);
        return Task.CompletedTask;
    }

    private async Task OpenWizardAfterAsync(Task loading)
    {
        await loading.ConfigureAwait(true);
        if (!_stop.IsCancellationRequested)
        {
            await OpenSetupWizardAsync().ConfigureAwait(true);
        }
    }

    private async Task OpenRegisterWizardAsync()
    {
        if (IsWizardOpen || AdminPage.Registers is not { } registers || User.Access is not { } access)
        {
            return;
        }

        registers.Fiscal?.HideSecrets();
        var wizard = new RegisterWizardViewModel(_api, access, Calendar.Location?.Id, Confirmation, _time, Translator) { Dialogs = Pos.Dialogs };
        wizard.CloseRequested += () => RegisterWizard = null;
        wizard.RegisterCreated += register => Task.WhenAll(registers.RefreshAfterCreationAsync(register, wizard.Location?.Name),
            Pos.ApplyRegisterChangeAsync(register), AdminPage.Company?.LoadRegisterSetupAsync() ?? Task.CompletedTask);
        wizard.RegisterUpdated += registers.ApplyFiscalChange;
        RegisterWizard = wizard;
        await wizard.LoadAsync().ConfigureAwait(true);
    }

    /// <summary>Öffnet den Assistenten: auf der Karte „Betrieb einrichten“ und einmal nach „Spa einrichten“ (<see cref="FinishSetupAsync"/>).</summary>
    public async Task OpenSetupWizardAsync()
    {
        if (IsWizardOpen)
        {
            return;
        }

        var wizard = new SetupWizardViewModel(_api, Confirmation, _time, Translator);
        wizard.CloseRequested += () =>
        {
            CloseSetupWizard();
            if (SelectedPage?.Page == Calendar)
            {
                _ = Calendar.ReturnAsync(dayStale: false);
            }
        };
        wizard.AdminRequested += step =>
        {
            CloseSetupWizard();
            OpenAdmin(AdminPage.Show(step.Page, step.Tab));
        };
        wizard.CalendarRequested += slot =>
        {
            CloseSetupWizard();
            _ = ShowCalendarAtAsync(slot, wizard.DayOf(slot));
        };
        SetupWizard = wizard;
        await wizard.LoadAsync().ConfigureAwait(true);
    }

    /// <summary>„Probetermin im Kalender“ aus dem Assistenten: der Kalender liest die Stammdaten neu und zeigt den Tag des ersten freien Platzes an diesem Standort.</summary>
    private async Task ShowCalendarAtAsync(SetupFirstSlotDto slot, DateOnly day)
    {
        // ShowDayAsync liest selbst alles neu; der Seitenwechsel lädt deshalb nicht noch einmal.
        _showingProbe = true;
        SelectedPage = Pages.First(p => p.Page == Calendar);
        _showingProbe = false;
        _calendarStale = false;
        await Calendar.ShowDayAsync(slot.LocationId, day).ConfigureAwait(true);
    }

    private void CloseSetupWizard()
    {
        if (SetupWizard is null)
        {
            return;
        }

        SetupWizard = null;
        Calendar.MarkMasterDataStale();
        if (AdminPage.Company is { } company)
        {
            _ = company.LoadSetupAsync();
        }
    }

    /// <summary>Meldung unten (Warnung, bleibt bis „Schließen“, meldungen.md M1): ein Sprung in die Verwaltung ging nicht.</summary>
    [ObservableProperty]
    public partial string? Toast { get; private set; }

    [RelayCommand]
    private void CloseToast() => Toast = null;

    /// <summary>
    /// Der eine Toast der App für Bestätigungen („Gespeichert“, „Verschoben auf 14:30“ mit „Rückgängig“): die Seiten bekommen diese Instanz
    /// und zeigen darüber, die Shell stellt ihn unten mittig im Seitenbereich dar (design.md 5.10, meldungen.md M1).
    /// </summary>
    public ToastState Confirmation { get; }

    /// <summary>
    /// Ein Fehler im UI-Thread wurde protokolliert und die App läuft weiter (T-052). Ohne Meldung täte ein Klick still nichts;
    /// deshalb dieselbe Warnung unten, die bis „Schließen“ stehen bleibt (meldungen.md M1).
    /// </summary>
    /// <remarks>Der Fehler selbst steht in protokolle\errors-app-&lt;Datum&gt;.json (T-055).</remarks>
    internal void ReportUnexpectedError() => Toast = T(TextKeys.Keys.Shell.Toast.UnexpectedError);

    /// <summary>
    /// Eine Antwort des Assistenten verweist auf eine Einstellung oder einen Bericht („Im Bericht öffnen“): die Verwaltung öffnet bei dieser Seite und diesem Reiter,
    /// bei Berichten mit dem Standort und dem Zeitraum der Antwort. Der Assistent führt nichts aus; geöffnet wird erst nach dem Klick.
    /// </summary>
    internal void ShowAssistantLink(AssistantLink link) =>
        OpenAdmin(AdminPage.Show(link.Page, link.Tab, link.TargetId, null, link.LocationId, link.From, link.Until, link.Field));

    [RelayCommand]
    private void NextTheme() => _theme.Next();

    /// <summary>
    /// Wählt die Schriftgröße (null = „Wie Windows“); sie wirkt sofort, ohne Neustart, und wird je Person auf dem Server gespeichert.
    /// Scheitert das Speichern, bleibt die Größe für die Sitzung, und die Meldung nennt die Folge.
    /// </summary>
    [RelayCommand]
    private async Task SetTextSizeAsync(TextSizeOption option)
    {
        _typeScale.Choose(option.Size);
        OnPropertyChanged(nameof(TextSizeOptions));
        OnPropertyChanged(nameof(TextSizeText));
        OnPropertyChanged(nameof(TextSizeAccessibleName));
        var result = await _api.PutAsync<object>("api/auth/me/text-size", new TextSizeChoice(option.Size)).ConfigureAwait(true);
        if (!result.Ok)
        {
            Toast = T(TextKeys.Keys.Shell.TextSize.NotSaved);
            return;
        }

        if (Toast == T(TextKeys.Keys.Shell.TextSize.NotSaved))
        {
            Toast = null;
        }

        // Der Stand der Anmeldung im Offline-Speicher zieht nach, sonst startet die App ohne Verbindung mit der alten Stufe.
        await _api.GetAsync<CurrentUser>("api/auth/me").ConfigureAwait(true);
    }

    private Task? _signingOut;

    // Ein zweiter Aufruf während des Abmeldens (Leerlauf-Abmeldung ruft ExecuteAsync direkt) wartet auf das laufende, statt zweimal zu widerrufen.
    [RelayCommand]
    private Task SignOutAsync() => _signingOut is { IsCompleted: false } running ? running : _signingOut = RunSignOutAsync();

    private async Task RunSignOutAsync()
    {
        await SendOwnPendingBeforeSignOutAsync().ConfigureAwait(true);
        Task EndAsync() => EndSessionAsync(_signOut, this, forgetHistory: true);
        await (SignOutScope is { } scope ? scope(EndAsync) : EndAsync()).ConfigureAwait(true);
    }

    /// <summary>„Abmelden“ zeigt „Gleicht ab …“, solange eigenes Vorgemerktes vor dem Abmelden an den Server geht.</summary>
    /// <summary>Solange ist die übrige Oberfläche gesperrt: die nächste Person bucht nicht schon unter dem bisherigen Namen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SignOutText), nameof(IsWorkspaceEnabled))]
    public partial bool IsSyncingBeforeSignOut { get; private set; }

    // Ohne Spa (abgelehnte Sitzung) oder ohne Verbindung gibt es nichts zu senden; dann nicht bis zur Grenze warten.
    private bool CanSendBeforeSignOut(OfflineCache offline) => offline.Tenant is not null && offline.Sendable.Count > 0 && !_api.IsOffline;

    // Mit Verbindung geht das eigene Vorgemerkte vor dem Abmelden hinaus, damit es nicht auf die nächste Anmeldung derselben Person wartet.
    // Höchstens SignOutSyncLimit lang oder bis ct abbricht; was dann noch offen ist, bleibt vorgemerkt (Auftraggeber, 20.12.2026).
    internal async Task SendOwnPendingBeforeSignOutAsync(CancellationToken ct = default)
    {
        if (_api.Offline is not { } offline || offline.Sendable.Count == 0 || _api.IsOffline)
        {
            return;
        }

        IsSyncingBeforeSignOut = true;
        try
        {
            using var time = new CancellationTokenSource(SignOutSyncLimit, _time);
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(time.Token, ct);
            while (CanSendBeforeSignOut(offline) && !limit.IsCancellationRequested)
            {
                if (await _api.SyncAsync(limit.Token).ConfigureAwait(true) == 0 && CanSendBeforeSignOut(offline))
                {
                    // Nichts gesendet, aber noch sendbar: ein Abgleich im Hintergrund läuft schon. Kurz warten, dann nachsehen.
                    await Task.Delay(TimeSpan.FromMilliseconds(200), _time, limit.Token).ConfigureAwait(true);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Grenze erreicht: abmelden, das Übrige bleibt vorgemerkt.
        }
        catch (Exception ex)
        {
            // Etwa der lokale Speicher ist gesperrt: abgemeldet wird trotzdem, sonst bliebe die bisherige Person angemeldet.
            AppLog.Current.SignOutSyncFailed(ex);
        }
        finally
        {
            IsSyncingBeforeSignOut = false;
            RefreshOffline();
        }
    }

    // Der Widerruf läuft vor dem Speichern des Verlaufs und vor jedem Warten auf das Terminal.
    internal static async Task EndSessionAsync(Func<Task> revoke, ShellViewModel? shell, bool forgetHistory, Task? pending = null)
    {
        async Task RevokeAsync() => await revoke().ConfigureAwait(true);
        var revoking = RevokeAsync();
        var history = Task.CompletedTask;
        if (forgetHistory && shell is not null)
        {
            try
            {
                shell.Companion.ForgetHistory();
            }
            catch (Exception ex)
            {
                history = Task.FromException(ex);
            }
        }

        await AwaitAllAsync(revoking, history, shell?.StopAsync() ?? Task.CompletedTask, pending ?? Task.CompletedTask).ConfigureAwait(true);
    }

    private static async Task AwaitAllAsync(params Task[] tasks)
    {
        var ending = Task.WhenAll(tasks);
        try
        {
            await ending.ConfigureAwait(true);
        }
        catch when (ending.Exception is { InnerExceptions.Count: > 1 } failures)
        {
            throw failures;
        }
    }

    private async Task StopAsync()
    {
        Dispose();
        try
        {
            if (_deviceInitialization is not null)
            {
                await _deviceInitialization.ConfigureAwait(true);
            }
        }
        finally
        {
            await AwaitAllAsync(Devices.DisposeAsync().AsTask(), _loop ?? Task.CompletedTask).ConfigureAwait(true);
        }
    }

    internal static string RoleText(StaffRole role, ITranslator? translator = null) => (translator ?? Translations.German).Translate(role switch
    {
        StaffRole.Reception => TextKeys.Keys.Common.Role.Reception,
        StaffRole.Therapist => TextKeys.Keys.Common.Role.Therapist,
        StaffRole.Manager => TextKeys.Keys.Common.Role.Manager,
        StaffRole.GeneralManager => TextKeys.Keys.Common.Role.GeneralManager,
        StaffRole.Backoffice => TextKeys.Keys.Common.Role.Backoffice,
        _ => TextKeys.Keys.Common.Role.Owner,
    });
}
