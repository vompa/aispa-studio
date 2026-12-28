using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Rahmen der App: Verbindung prüfen, dann Anmeldung oder die Arbeitsfläche mit Navigation.</summary>
/// <param name="local">Einzelplatz-Betrieb: Datenbank und API auf diesem PC, die App startet sie selbst (ADR 0041).</param>
public partial class MainViewModel(IWorkstationApi api, Func<ILiveUpdates>? liveFactory = null, TimeProvider? time = null, ThemeController? theme = null,
    ILocalServer? local = null, ISystemFacts? facts = null, ITypeScaleController? typeScale = null, ITranslator? translator = null)
    : LocalizedViewModel(translator, nameof(IdleText), nameof(IdleActionText))
{
    /// <summary>Je Arbeitsplatz, über Personenwechsel und Sperre hinweg.</summary>
    private readonly OpenPayments _openPayments = new();

    /// <summary>So lange vor dem Abmelden ohne Eingabe warnt die App (wie im Browser).</summary>
    public const int IdleWarningSeconds = 30;

    /// <summary>Der eine Rückfragedialog des Fensters (Design-Brief 5.27); die Arbeitsfläche stellt ihre Rückfragen darüber.</summary>
    [ObservableProperty]
    public partial ConfirmDialogHost DialogHost { get; private set; } = new();

    /// <summary>Schließt die App (nach dem Löschen der Beispieldaten im Einzelplatz); sie beendet dabei API und Datenbank geordnet.</summary>
    public Action? CloseApp { get; init; }

    public Action<Exception>? LogDeviceLoadFailure { get; init; }

    /// <summary>Schreibt den Grund ins Protokoll, wenn der Einzelplatz an Dateien oder Programmen dieses PCs scheitert.</summary>
    public Action<Exception>? LogStartFailure { get; init; }

    private readonly ThemeController _theme = theme ?? new ThemeController(new MemorySettingsStore());
    private readonly ITypeScaleController _typeScale = typeScale ?? new TypeScaleController(SystemTextScale.Default);
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private DateTimeOffset _lastActivity;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanShowContent), nameof(IsOffline), nameof(IsIdleWarning), nameof(IdleText), nameof(IdleActionText))]
    public partial bool IsIdleSigningOut { get; private set; }

    /// <summary>Gesetzt, wenn dieser PC ein Empfangsgerät ist: dann meldet die App nach der Leerlaufzeit ab (ADR 0042).</summary>
    [ObservableProperty]
    public partial SharedDeviceDto? Device { get; private set; }

    /// <summary>Sekunden bis zum Abmelden ohne Eingabe; nur in den letzten 30 Sekunden gesetzt.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdleWarning), nameof(IdleText))]
    public partial int? IdleSecondsLeft { get; private set; }

    public bool IsIdleWarning => IsIdleSigningOut || IdleSecondsLeft is not null;

    public string IdleText => IsIdleSigningOut ? T(TextKeys.Keys.Startup.Session.SigningOut)
        : IdleSecondsLeft is { } s ? T(TextKeys.Keys.Startup.Session.IdleCountdown, new { count = s }) : "";

    public string? IdleActionText => IsIdleSigningOut ? null : T(TextKeys.Keys.Startup.Session.KeepWorking);

    /// <summary>
    /// Maus, Tastatur oder Berührung: der Leerlauf beginnt neu. Ist die Zeit schon um (der PC kommt etwa aus dem Ruhezustand), sperrt oder meldet die App zuerst ab.
    /// </summary>
    public void NoteActivity()
    {
        if (IsTimedLockPending)
        {
            _activityWhileLockDue = true;
            _ = LockWhenDueAsync();
        }
        else if (IdleTimeLeft is not <= 0)
        {
            RestartIdle();
        }
    }

    private void RestartIdle()
    {
        if (IsIdleSigningOut || IsDeviceAccessBlocked)
        {
            return;
        }

        _lastActivity = _time.GetUtcNow();
        IdleSecondsLeft = null;
    }

    [RelayCommand]
    private void KeepWorking() => NoteActivity();

    /// <summary>
    /// Jede Sekunde aus dem Fenster: nach der Zeit aus „Geräte“ ohne Eingabe oder nach dem Kassieren sperren (T-477); am Empfangsgerät nach der eingestellten Zeit ohne Eingabe abmelden, damit die nächste
    /// Buchung nicht unter falschem Namen landet. Die letzten 30 Sekunden warnt ein Hinweis mit „Weiter arbeiten“.
    /// </summary>
    public async Task TickAsync()
    {
        Lock?.RefreshClock();
        (Content as LoginViewModel)?.PinEntry.RefreshLockout();
        if (IsIdleSigningOut)
        {
            return;
        }

        if (_openFileDialogs > 0)
        {
            RestartIdle();
        }

        // Zuerst das Abmelden: Es darf nicht auf die Antwort des Servers zur Sperre warten.
        await SignOutWhenIdleAsync().ConfigureAwait(true);
        await LockWhenDueAsync().ConfigureAwait(true);
        await _lockAfterStep.ConfigureAwait(true);
    }

    /// <summary>Sekunden bis zum Abmelden ohne Eingabe am Empfangsgerät; <c>null</c>, wo die App nicht abmeldet.</summary>
    private int? IdleTimeLeft => Device is { } device && Content is ShellViewModel
        ? (int)Math.Ceiling(device.IdleMinutes * 60 - (_time.GetUtcNow() - _lastActivity).TotalSeconds)
        : null;

    private async Task SignOutWhenIdleAsync()
    {
        if (IdleTimeLeft is not { } left || Content is not ShellViewModel shell)
        {
            IdleSecondsLeft = null;
            return;
        }

        if (left > 0)
        {
            IdleSecondsLeft = left <= IdleWarningSeconds ? left : null;
            return;
        }

        IsIdleSigningOut = true;
        try
        {
            await shell.SignOutCommand.ExecuteAsync(null).ConfigureAwait(true);
        }
        finally
        {
            IsIdleSigningOut = false;
        }
    }

    /// <summary>Nur für den XAML-Designer.</summary>
    public MainViewModel()
        : this(new ApiClient(new Uri("http://localhost:5086"), new MemorySessionStore()))
    {
    }

    public string ApiAddress => api.BaseAddress.ToString();

    public bool IsLocal => local is not null;

    /// <summary>Einzelplatz: aus der täglichen Sicherung wiederherstellen, am Startbildschirm und bei der Einrichtung.</summary>
    public RestoreViewModel? Restore => local is null ? null : _restore ??= new RestoreViewModel(local, StartAsync, Translator);

    private RestoreViewModel? _restore;

    /// <summary>Einzelplatz, neuer PC eines bestehenden Spas: mit der zentralen Datenbank verbinden statt einzurichten.</summary>
    public JoinViewModel? Join => local is null ? null : _join ??= new JoinViewModel(local, ShowLoginAsync);

    private JoinViewModel? _join;

    /// <summary>Server-Betrieb ohne Verbindung: mit einem im Netz freigegebenen Haupt-PC verbinden (Mehrplatz).</summary>
    public NetworkConnectViewModel? Connect { get; init; }

    /// <summary>Server-Betrieb ohne Verbindung: die Adresse eines Servers eintragen (Verwalten von zu Hause).</summary>
    public ServerConnectViewModel? ServerConnect { get; init; }

    /// <summary>Server-Betrieb: Seite „Netz“ in der Seitenleiste.</summary>
    public ServerLinkViewModel? ServerLink { get; init; }

    /// <summary>Liest die Protokolle dieses PCs für die Seite „Protokolle“; ohne Leser gibt es die Seite nicht.</summary>
    public ILogFileReader? LogReader { get; init; }

    /// <summary>Meldet neue Einträge der App an die Live-Anzeige der Protokolle.</summary>
    public IAppLogSignal? LogSignal { get; init; }

    private string NoConnectionTitle => T(TextKeys.Keys.Startup.Connection.None);

    /// <summary>Unter dem Titel der Karte „Keine Verbindung zum Server“: der Weg, nicht der Befund noch einmal (meldungen.md M5); die technische Ursache steht im Absturzprotokoll.</summary>
    private string ServerUnreachableAdvice => T(TextKeys.Keys.Startup.Status.ServerUnreachable);

    private string StartingTitle => T(TextKeys.Keys.Startup.Connection.Starting);

    private string NoAnswerText => T(TextKeys.Keys.Startup.Status.NoAnswer);

    /// <summary>Überschrift, solange keine Verbindung besteht.</summary>
    [ObservableProperty]
    public partial string ConnectionTitle { get; private set; } =
        (translator ?? Translations.German).Translate(local is null ? TextKeys.Keys.Startup.Connection.None : TextKeys.Keys.Startup.Connection.Starting);

    [ObservableProperty]
    public partial string StatusText { get; set; } = (translator ?? Translations.German).Translate(TextKeys.Keys.Startup.Status.NotChecked);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanShowContent), nameof(IsOffline), nameof(IsBrandPanelShown))]
    public partial bool IsConnected { get; set; }

    partial void OnIsConnectedChanged(bool value)
    {
        if (value)
        {
            StartChoice?.MarkMade();
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UserText), nameof(IsSignedIn))]
    public partial CurrentUser? User { get; private set; }

    /// <summary>Anmeldung oder Arbeitsfläche.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AreHintsShown), nameof(CanShowContent), nameof(IsOffline), nameof(CanShowDialogs), nameof(IsBrandPanelShown))]
    public partial ViewModelBase? Content { get; private set; }

    private bool _startsLocked;

    // Die Schriftgröße gehört zur angemeldeten Person; ohne Arbeitsfläche (Abmeldung, Anmeldeseite) gilt „Wie Windows“.
    partial void OnContentChanged(ViewModelBase? value)
    {
        // Abmeldung, Personenwechsel oder verlorene Sitzung: Die Sperre gehört zu genau dieser Arbeitsfläche.
        // Nach einem Neustart steht sie schon, bevor die Ansicht von der Arbeitsfläche erfährt; so blitzt kein Inhalt auf.
        Lock = _startsLocked && value is ShellViewModel shell ? CreateLock(shell, resumed: true) : null;
        if (value is not ShellViewModel)
        {
            _typeScale.Choose(null);
        }
    }

    public bool IsSignedIn => User is not null;

    public string UserText => User?.Access is { } access ? $"{User.DisplayName} · {access.TenantName}" : "";

    /// <summary>
    /// Zeitlimit je Anfrage beim Start. Ein Server, der gerade hochfährt, nimmt die Verbindung an und antwortet nicht gleich; die 20 Sekunden des
    /// <see cref="HttpApiClient"/> ließen den Startbildschirm dann minutenlang stehen (Ä68). Danach folgt der nächste Versuch.
    /// </summary>
    public TimeSpan ProbeTimeout { get; init; } = TimeSpan.FromSeconds(3);

    /// <summary>Pause zwischen den Versuchen, solange der Server nicht antwortet oder noch migriert.</summary>
    public TimeSpan ProbeInterval { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>So lange wird ein Server versucht, der gar nicht antwortet, bevor „keine Verbindung“ steht (er fährt vielleicht gerade hoch).</summary>
    public TimeSpan ProbeWindow { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>So lange wartet der Start auf einen Server, der antwortet, aber noch die Datenbank migriert oder das Beispiel-Spa einspielt.</summary>
    public TimeSpan StartupWindow { get; init; } = TimeSpan.FromMinutes(3);

    /// <summary>
    /// Zeitlimit je Versuch, die gemerkte Anmeldung zu laden. Der erste Aufruf braucht im Debug-Build länger (Datenmodell, Wolverine-Code); danach folgt
    /// der nächste Versuch, bis <see cref="StartupWindow"/> um ist.
    /// </summary>
    public TimeSpan SignInTimeout { get; init; } = TimeSpan.FromSeconds(20);

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task CheckStatusAsync()
    {
        StatusText = T(TextKeys.Keys.Startup.Status.Connecting);
        var started = _time.GetTimestamp();
        while (CanStart)
        {
            SystemStatus? status;
            try
            {
                using var attempt = new CancellationTokenSource(ProbeTimeout, _time);
                status = await api.StatusAsync(attempt.Token).ConfigureAwait(true);
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
            {
                if (!CanStart)
                {
                    return;
                }
                // Der Server nimmt die Verbindung nicht an, antwortet nicht oder noch mit einem Fehler (er fährt vielleicht noch hoch): kurz warten und
                // es noch einmal versuchen. Mit lokalem Stand (ADR 0005) gibt es nichts zu warten, die App arbeitet gleich ohne Verbindung weiter.
                ShowStartupStep(ConnectingStep, ServerStartingText);
                if (api.Offline?.Get("api/auth/me") is null && await WaitForServerAsync(started, ProbeWindow, T(TextKeys.Keys.Startup.Status.NoAnswerYet)).ConfigureAwait(true))
                {
                    continue;
                }

                IsConnected = false;
                ConnectionTitle = local is null ? NoConnectionTitle : StartingTitle;
                StatusText = ex is HttpRequestException && local is null ? ServerUnreachableAdvice : NoAnswerText;
                return;
            }

            if (!CanStart)
            {
                return;
            }
            IsConnected = status is not null;
            if (status?.Startup is { Phase: StartupPhase.Migrating or StartupPhase.Seeding } startup)
            {
                // Der Server antwortet, aber seine Datenbank ist noch nicht bereit: Anfragen an sie liefen in das Zeitlimit; hier steht stattdessen der Stand.
                IsConnected = false;
                ShowStartupStep(startup.Phase.ToString(), startup.Phase == StartupPhase.Migrating ? T(TextKeys.Keys.Startup.Status.PreparingDatabase) : $"{startup.Text} …");
                if (await WaitForServerAsync(started, StartupWindow, startup.Text).ConfigureAwait(true))
                {
                    continue;
                }

                IsConnected = true;
            }

            StatusText = status is null ? T(TextKeys.Keys.Startup.Status.EmptyResponse) : ConnectedText(status);
            return;
        }
    }

    /// <summary>Zeigt „Verbindung wird aufgebaut …“ mit dem Grund und wartet bis zum nächsten Versuch; <c>false</c>, wenn die Wartezeit <paramref name="limit"/> um ist.</summary>
    private async Task<bool> WaitForServerAsync(long started, TimeSpan limit, string reason)
    {
        if (!CanStart || _time.GetElapsedTime(started) >= limit)
        {
            return false;
        }

        ConnectionTitle = T(TextKeys.Keys.Startup.Connection.Waiting);
        StatusText = reason;
        await Task.Delay(ProbeInterval, _time).ConfigureAwait(true);
        return true;
    }

    private string ConnectedText(SystemStatus status) =>
        T(TextKeys.Keys.Startup.Status.Connected, new { version = status.Version.Split('+')[0], environment = status.Environment });

    /// <summary>Beim Start: mit gemerkter Anmeldung direkt in den Kalender, sonst zur Anmeldung. Solange steht der Startbildschirm.</summary>
    [RelayCommand(CanExecute = nameof(CanStart))]
    public async Task StartAsync()
    {
        if (!CanStart)
        {
            return;
        }

        ObserveDeviceAccess();
        using var startup = BeginStartup();
        try
        {
            await StartCoreAsync().ConfigureAwait(true);
        }
        finally
        {
            EndStartup(startup);
        }
    }

    private async Task StartCoreAsync()
    {
        if (!CheckRequirements())
        {
            return;
        }

        if (local is not null && !await StartLocalAsync().ConfigureAwait(true))
        {
            return;
        }

        if (!CanStart || await ShowStartChoiceIfNoServerAsync().ConfigureAwait(true) || !CanStart)
        {
            return;
        }

        await CheckStatusAsync().ConfigureAwait(true);
        if (!CanStart)
        {
            return;
        }

        // Ohne Verbindung, aber mit lokalem Stand: mit der zuletzt angemeldeten Person weiterarbeiten (ADR 0005).
        if (!IsConnected && api.Offline?.Get("api/auth/me") is null)
        {
            Content = null;
            if (!api.HasConfirmedOfflineDeviceState && (api.HasDeviceCookie || api.HasUnresolvedDeviceChange))
            {
                BlockDeviceAccess();
            }
            return;
        }

        var signIn = await LoadSignInAsync().ConfigureAwait(true);
        if (!CanStart)
        {
            return;
        }
        if (signIn.CachedAt is not null)
        {
            IsConnected = false;
            if (!api.HasConfirmedOfflineDeviceState)
            {
                StatusText = T(TextKeys.Keys.Startup.Status.OfflineDeviceState);
                BlockDeviceAccess();
                return;
            }
        }

        if (signIn.Value is { Access: not null, MustChangePassword: false } user && (signIn.CachedAt is null || !string.IsNullOrWhiteSpace(api.SessionCookie)))
        {
            await ShowShellAsync(user, resumed: true).ConfigureAwait(true);
        }
        else if (signIn.Status == 0)
        {
            // Der Server antwortet auf die Anmeldung nicht: „keine Verbindung“ statt der Anmeldeseite, die eine gültige Anmeldung nur verdecken würde.
            ShowConnectionFailure(NoAnswerText);
        }
        else
        {
            // Scheitert nur die Abfrage, gilt die Anmeldung beim nächsten Start weiter; dann muss auch die Sperre noch gelten.
            if (api.SessionCookie is null)
            {
                ForgetLock();
            }

            await ShowLoginAsync().ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Lädt die gemerkte Anmeldung. Antwortet der Server darauf noch nicht, versucht es die App sichtbar weiter, bis <see cref="StartupWindow"/> um ist;
    /// ohne Verbindung liefert <see cref="ApiClient.GetAsync{T}"/> den lokalen Stand (ADR 0005), dann wird nicht gewartet.
    /// </summary>
    private async Task<ApiResult<CurrentUser>> LoadSignInAsync()
    {
        ShowStartupStep(T(TextKeys.Keys.Startup.Step.SignIn), T(TextKeys.Keys.Startup.Status.LoadingSignIn));
        var started = _time.GetTimestamp();
        while (true)
        {
            ApiResult<CurrentUser> result;
            try
            {
                using var attempt = new CancellationTokenSource(SignInTimeout, _time);
                result = await api.GetAsync<CurrentUser>("api/auth/me", attempt.Token).ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
                if (api.Offline?.Read<CurrentUser>("api/auth/me") is { } cached)
                {
                    return cached;
                }

                result = new(null, NoAnswerText, 0);
            }

            if (!CanStart || result.Status != 0 || result.Value is not null
                || !await WaitForServerAsync(started, StartupWindow, T(TextKeys.Keys.Startup.Status.WaitingSignIn)).ConfigureAwait(true))
            {
                return result;
            }
        }
    }

    /// <summary>Einzelplatz: Datenbank und API starten; der Fortschritt steht im Statustext.</summary>
    private async Task<bool> StartLocalAsync()
    {
        IsConnected = false;
        ConnectionTitle = StartingTitle;
        try
        {
            await local!.StartAsync(new Progress<string>(step =>
            {
                StatusText = step;
                ShowStartupStep(T(TextKeys.Keys.Startup.Step.Standalone), step);
            })).ConfigureAwait(true);
            return true;
        }
        catch (Exception ex) when (ex is LocalServerException or IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            ConnectionTitle = T(TextKeys.Keys.Startup.Connection.StandaloneFailed);
            if (ex is LocalServerException)
            {
                StatusText = ex.Message;
            }
            else
            {
                // Der Systemtext ist je nach Windows englisch; er steht im Protokoll.
                StatusText = T(TextKeys.Keys.Startup.Connection.StandaloneFiles);
                LogStartFailure?.Invoke(ex);
            }

            return false;
        }
        catch (OperationCanceledException)
        {
            // Die App schließt gerade.
            return false;
        }
    }

    private Task _endingShell = Task.CompletedTask;

    [RelayCommand]
    private Task SignOutAsync() => Content is ShellViewModel shell
        ? shell.SignOutCommand.ExecuteAsync(null)
        : CompleteSignOutAsync(() => api.SignOutAsync());

    /// <param name="user">Wessen Arbeitsfläche sich abmeldet. Ist inzwischen eine andere Anmeldung zu sehen, geschieht nichts: Der Widerruf träfe sonst sie.</param>
    private async Task CompleteSignOutAsync(Func<Task> signOut, CurrentUser? user = null)
    {
        if (!CanStart || (user is not null && !ReferenceEquals(User, user)))
        {
            return;
        }
        // Bei Leerlauf umfasst die äußere Sperre auch den noch laufenden Geräteabbau der Shell.
        var idleSignOut = IsIdleSigningOut;
        IsIdleSigningOut = true;
        CloseSessionUi();
        try
        {
            _endingShell = signOut();
            await _endingShell.ConfigureAwait(true);
            ForgetLock();
            await ShowLoginAsync().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or AggregateException)
        {
            ShowLocalSessionFailure(T(TextKeys.Keys.Startup.Session.SignOutFailed.Title), T(TextKeys.Keys.Startup.Session.SignOutFailed.Text));
            throw;
        }
        finally
        {
            IsIdleSigningOut = idleSignOut;
        }
    }

    public async Task EndConnectionContextAsync(Action revoke)
    {
        CanStart = false;
        if (_observingDeviceAccess)
        {
            api.DeviceAccessChanged -= OnDeviceAccessChangedAsync;
            _observingDeviceAccess = false;
        }
        var shell = Content as ShellViewModel;
        CloseSessionUi();
        Device = null;
        await ShellViewModel.EndSessionAsync(() =>
        {
            revoke();
            return Task.CompletedTask;
        }, shell, forgetHistory: false, _endingShell).ConfigureAwait(true);
    }

    private void CloseSessionUi()
    {
        IdleSecondsLeft = null;
        User = null;
        Content = null;
        var dialog = DialogHost.Current;
        DialogHost = new();
        if (dialog?.CancelCommand.CanExecute(null) == true)
        {
            dialog.CancelCommand.Execute(null);
        }
    }

    public void ShowLocalSessionFailure(string title, string message)
    {
        CanStart = false;
        LocalFailureMessage = message;
        LocalFailureTitle = title;
    }

    private Task ShowLoginAsync() => ShowLoginAsync(deviceRecovery: false);

    private async Task ShowLoginAsync(bool deviceRecovery)
    {
        if (!CanStart)
        {
            return;
        }
        if (IsDeviceAccessBlocked && !deviceRecovery)
        {
            return;
        }

        ObserveDeviceAccess();
        LoginViewModel? login = null;
        login = new LoginViewModel(api, user => ReferenceEquals(Content, login)
            ? (deviceRecovery ? CompleteDeviceRecoveryAsync(user) : ShowShellAsync(user))
            : Task.CompletedTask, Translator, _time)
        {
            IsDeviceRecovery = deviceRecovery,
            Restore = deviceRecovery ? null : Restore,
            Join = deviceRecovery ? null : Join,
        };
        Content = login;
        var result = await login.LoadAsync().ConfigureAwait(true);
        if (!CanStart || !ReferenceEquals(Content, login))
        {
            return;
        }
        if (!deviceRecovery && api.HasUnresolvedDeviceChange && !api.DeviceAccess.IsConfirmed)
        {
            Content = null;
            BlockDeviceAccess();
            return;
        }

        IsConnected = result.Value is not null;
        if (result.Value is { } status)
        {
            StatusText = ConnectedText(status);
        }
        else
        {
            ConnectionTitle = local is null ? NoConnectionTitle : StartingTitle;
            StatusText = result.Error ?? T(TextKeys.Keys.Startup.Status.EmptyResponse);
            if (deviceRecovery)
            {
                DeviceAccessMessage = T(TextKeys.Keys.Startup.Device.OnlineRequired);
            }
        }

        Device = api.DeviceAccess.Device;
    }

    /// <param name="shown">Läuft, sobald die Arbeitsfläche steht, noch bevor der Kalender lädt.</param>
    /// <param name="resumed">Die gemerkte Anmeldung beim Start; nur dann gilt eine Sperre von vor dem Neustart weiter.</param>
    private async Task ShowShellAsync(CurrentUser user, Action? shown = null, bool resumed = false)
    {
        if (!CanStart)
        {
            return;
        }
        var newSpa = Content is LoginViewModel { SetupJustCompleted: true } login ? login.SpaName.Trim() : null;
        ObserveDeviceAccess();
        var from = Content;
        // Ohne Antwort (älterer Server) alles zeigen wie bisher; ausgeschaltete Module antworten ohnehin mit 404 (ADR 0041).
        var modules = (await api.GetAsync<SystemModules>("api/system/modules").ConfigureAwait(true)).Value;
        if (!CanStart || !ReferenceEquals(Content, from))
        {
            return;
        }
        var deviceResult = await api.GetAsync<QuickSwitchState>("api/auth/quick-switch").ConfigureAwait(true);
        if (!CanStart || !ReferenceEquals(Content, from))
        {
            return;
        }
        if (!api.DeviceAccess.IsConfirmed || (!IsConnected && !api.HasConfirmedOfflineDeviceState))
        {
            User = null;
            Content = null;
            if (!deviceResult.Ok && deviceResult.Status != 0)
            {
                StatusText = T(TextKeys.Keys.Startup.Status.DeviceStateMissing, new { status = (int)deviceResult.Status });
            }
            BlockDeviceAccess(!deviceResult.Ok && deviceResult.Status != 0 ? StatusText : null);
            return;
        }

        Device = api.DeviceAccess.Device;
        IsDeviceAccessBlocked = false;
        User = user;
        _typeScale.Choose(user.TextSize);
        _autoLockMinutes = _theme.Store.Load().AutoLockMinutes;
        RestartIdle();
        var shell = new ShellViewModel(api, user, liveFactory?.Invoke(), _time, _theme, StatusText, () => api.SignOutAsync(),
            modules: modules, device: Device, deviceChanged: device =>
            {
                if (CanStart && ReferenceEquals(User, user))
                {
                    Device = device;
                }
            }, local: local, dialogs: DialogHost, serverLink: ServerLink, closeApp: CloseApp, typeScale: _typeScale, translator: Translator, logs: LogReader, logSignal: LogSignal, openPayments: _openPayments)
        { SignOutScope = end => CompleteSignOutAsync(end, user), LogDeviceLoadFailure = LogDeviceLoadFailure, LockRequested = LockApp, AutoLockChanged = minutes => _autoLockMinutes = minutes, ActivityNoted = NoteActivity };
        WatchCheckout(shell);
        _startsLocked = resumed && WasLockedFor(user);
        if (!_startsLocked)
        {
            ForgetLock();
        }

        Content = shell;
        _startsLocked = false;
        shown?.Invoke();
        var loading = shell.InitializeAsync();
        if (newSpa is not null)
        {
            // Vor dem Laden: Die Shell darf bis zum Abschluss nicht kurz bedienbar sein, ein offenes Menü läge sonst darüber.
            await shell.FinishSetupAsync(newSpa, loading).ConfigureAwait(true);
        }

        await loading.ConfigureAwait(true);
    }

    private void ShowConnectionFailure(string message)
    {
        User = null;
        Content = null;
        IsConnected = false;
        ConnectionTitle = NoConnectionTitle;
        StatusText = message;
    }

    /// <summary>
    /// Ein Fehler im UI-Thread ist protokolliert (Program, UnhandledExceptionLogger); nach der Anmeldung meldet ihn die Shell unten (T-055).
    /// Vor der Anmeldung gibt es keine Meldungsfläche: Start und Anmeldung zeigen ihre eigenen Fehler.
    /// </summary>
    public void ReportUiError() => (Content as ShellViewModel)?.ReportUnexpectedError();
}
