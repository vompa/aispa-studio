using System.ComponentModel;
using System.Security.Cryptography;
using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Sperre der App (Design-Brief 5.37): liegt über dem ganzen Fenster, die Arbeitsfläche dahinter bleibt mit allen Eingaben stehen.</summary>
public partial class MainViewModel
{
    /// <summary>Kennung der gesperrten Person, solange die App gesperrt ist: Ein Neustart hebt die Sperre nicht auf.</summary>
    public ISessionStore LockStore { get; init; } = new MemorySessionStore();

    public Action<Exception>? LogLockFailure { get; init; }

    /// <summary>Gesetzt, solange die Sperre oder ihr Dialog „PIN festlegen“ offen ist.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLocked), nameof(IsBehindLock), nameof(CanShowDialogs))]
    public partial LockViewModel? Lock { get; private set; }

    /// <summary>Das Sperrbild deckt das Fenster; alles dahinter ist verborgen, auch für Screenreader.</summary>
    public bool IsLocked => Lock?.IsLocked == true;

    /// <summary>Sperrbild oder Dialog „PIN festlegen“ stehen über der App.</summary>
    public bool IsBehindLock => Lock is not null;

    partial void OnLockChanged(LockViewModel? oldValue, LockViewModel? newValue)
    {
        oldValue?.PropertyChanged -= OnLockStageChanged;
        newValue?.PropertyChanged += OnLockStageChanged;
        oldValue?.Close();
    }

    private void OnLockStageChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LockViewModel.IsLocked))
        {
            OnPropertyChanged(nameof(IsLocked));
            RememberLock();
        }
    }

    private void RememberLock()
    {
        if (Lock is { IsLocked: true } current)
        {
            TryLockStore(() => LockStore.Save(current.Shell.User.Id));
        }
    }

    private void ForgetLock() => TryLockStore(LockStore.Clear);

    /// <summary>War die App beim Schließen für diese Person gesperrt? Ein Vermerk, der sich nicht lesen lässt, gilt als gesperrt: Die PIN oder das Abmelden hilft weiter.</summary>
    private bool WasLockedFor(CurrentUser user)
    {
        var locked = true;
        TryLockStore(() => locked = LockStore.LoadStrict() == user.Id);
        return locked;
    }

    /// <summary>Ein Fehler des Speichers darf weder das Sperren noch das Entsperren oder Abmelden verhindern.</summary>
    private void TryLockStore(Action access)
    {
        try
        {
            access();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            LogLockFailure?.Invoke(ex);
        }
    }

    private LockViewModel CreateLock(ShellViewModel shell, bool resumed = false, bool silent = false) =>
        new(api, shell, _time, Unlock, user => SwitchPersonAsync(shell, user), Translator, resumed, silent);

    private void Unlock()
    {
        ForgetLock();
        Lock = null;
        // Gesperrte Zeit zählt nicht als Zeit ohne Eingabe, sonst sperrte sich die App gleich wieder.
        RestartIdle();
    }

    /// <summary>Die Arbeitsfläche, wenn sie bedienbar und noch nicht gesperrt ist.</summary>
    private ShellViewModel? LockableShell =>
        Lock is null && CanShowContent && Content is ShellViewModel { IsWorkspaceEnabled: true } shell ? shell : null;

    /// <summary>
    /// Sperrt die App, wenn jemand angemeldet ist. Die PIN prüft der Server, deshalb nicht ohne Verbindung; ohne eigene PIN fragt zuerst ein Dialog danach.
    /// </summary>
    private void LockApp()
    {
        if (LockableShell is not { } shell)
        {
            return;
        }

        if (api.IsOffline)
        {
            shell.ShowLockWarning(T(TextKeys.Keys.Shell.Lock.Offline));
            return;
        }

        if (!shell.HasPin && DialogHost.HasDialog)
        {
            // Nie ein Dialog auf einem Dialog (Design-Brief 5.27).
            shell.ShowLockWarning(T(TextKeys.Keys.Shell.Lock.DialogOpen));
            return;
        }

        LockShell(shell);
    }

    /// <summary>Was die App ohne Zutun der Person sperren darf (T-477): ohne eigene PIN oder ohne Verbindung bleibt sie offen, ohne Dialog und ohne Warnung.</summary>
    private ShellViewModel? SilentlyLockableShell => _openFileDialogs == 0 && LockableShell is { HasPin: true } shell && !api.IsOffline ? shell : null;

    /// <summary>
    /// Fragt vor einer stillen Sperre den Server: <c>IsOffline</c> kennt nur den letzten Aufruf, und ohne Server hebt auch die richtige PIN die
    /// Sperre nicht auf.
    /// </summary>
    private async Task<bool> ServerAnswersAsync()
    {
        try
        {
            using var limit = new CancellationTokenSource(ProbeTimeout, _time);
            return await api.StatusAsync(limit.Token).ConfigureAwait(true) is not null;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException)
        {
            return false;
        }
    }

    private void LockShell(ShellViewModel shell, bool silent = false)
    {
        shell.ShowLockWarning(null);
        // Jede Sperre erledigt die nach dem Kassieren; nach dem Entsperren folgt keine zweite.
        _paidAt = null;
        Lock = CreateLock(shell, silent: silent);
        RememberLock();
    }

    /// <summary>Minuten ohne Eingabe bis zur automatischen Sperre dieses PCs; 0 heißt aus.</summary>
    private int _autoLockMinutes;

    /// <summary>
    /// Die eingestellte Zeit ohne Eingabe ist um. Am Empfangsgerät gilt sie nur, wenn sie kürzer ist als die Leerlaufzeit: Sonst meldet die App dort schon ab.
    /// </summary>
    private bool IsIdleLockDue => _autoLockMinutes > 0 && (Device is null || _autoLockMinutes < Device.IdleMinutes)
        && _time.GetUtcNow() - _lastActivity >= TimeSpan.FromMinutes(_autoLockMinutes);

    /// <summary>Antwortet der Server nicht, fragt die App so lange nicht noch einmal.</summary>
    private static readonly TimeSpan LockRetryInterval = TimeSpan.FromSeconds(30);

    private DateTimeOffset _nextLockTry;

    private Task _dueLock = Task.CompletedTask;

    /// <summary>Während der Frage an den Server kam eine Eingabe: Bleibt die App offen, beginnt die Zeit neu.</summary>
    private bool _activityWhileLockDue;

    private bool IsTimedLockDue => SilentlyLockableShell is { } shell && (IsIdleLockDue || IsCheckoutLockDue(shell));

    /// <summary>Eine Zeit ist um, und die App fragt gerade den Server oder darf ihn fragen.</summary>
    private bool IsTimedLockPending => IsTimedLockDue && (!_dueLock.IsCompleted || _time.GetUtcNow() >= _nextLockTry);

    /// <summary>Sperrt, sobald die Zeit ohne Eingabe oder nach dem Kassieren um ist und der Server antwortet; eine laufende Frage geht nicht doppelt hinaus.</summary>
    private Task LockWhenDueAsync() => _dueLock.IsCompleted && IsTimedLockPending ? _dueLock = TryLockAsync() : _dueLock;

    private async Task TryLockAsync()
    {
        var answers = await ServerAnswersAsync().ConfigureAwait(true);
        if (answers && IsTimedLockDue && SilentlyLockableShell is { } shell)
        {
            LockShell(shell, silent: true);
        }
        else if (!answers)
        {
            _nextLockTry = _time.GetUtcNow() + LockRetryInterval;
            if (_activityWhileLockDue)
            {
                RestartIdle();
            }
        }

        _activityWhileLockDue = false;
    }

    private int _openFileDialogs;

    /// <summary>Solange ein Dateidialog von Windows offen ist, arbeitet jemand darin, ohne dass das Fenster davon etwas sieht: weder sperren noch abmelden.</summary>
    internal async Task<T> WhileFileDialogOpenAsync<T>(Func<Task<T>> dialog)
    {
        _openFileDialogs++;
        try
        {
            return await dialog().ConfigureAwait(true);
        }
        finally
        {
            _openFileDialogs--;
            RestartIdle();
        }
    }

    /// <summary>So lange bleiben Rückgeld und Beleg nach der letzten Eingabe höchstens offen.</summary>
    private static readonly TimeSpan CheckoutLockDelay = TimeSpan.FromSeconds(30);

    /// <summary>Zeitpunkt des Bezahlens, solange die Sperre danach noch aussteht.</summary>
    private DateTimeOffset? _paidAt;

    /// <summary>Hört auf die Kassa der neuen Arbeitsfläche; eine noch laufende Zahlung der vorigen zählt nicht mehr.</summary>
    private void WatchCheckout(ShellViewModel shell)
    {
        _paidAt = null;
        shell.Pos.SalePaid += () => _paidAt = ReferenceEquals(Content, shell) ? _time.GetUtcNow() : _paidAt;
        shell.Pos.PaidSaleEnded += () =>
        {
            if (_paidAt is not null && ReferenceEquals(Content, shell))
            {
                _paidAt = null;
                _lockAfterStep = LockAfterStepAsync(shell);
            }
        };
    }

    /// <summary>Spätestens 30 Sekunden nach dem Bezahlen und der letzten Eingabe danach.</summary>
    private bool IsCheckoutLockDue(ShellViewModel shell) => _paidAt is { } paidAt && LocksAfterCheckout(shell)
        && _time.GetUtcNow() - (_lastActivity > paidAt ? _lastActivity : paidAt) >= CheckoutLockDelay;

    /// <summary>„Nach dem Kassieren sperren“ gilt nur am Empfangsgerät.</summary>
    private bool LocksAfterCheckout(ShellViewModel shell) => Device is not null && shell.Pos.LocksAfterCheckout;

    private Task _lockAfterStep = Task.CompletedTask;

    /// <summary>Der nächste Schritt nach dem Kassieren ist getan; er wartet nicht auf die Antwort des Servers.</summary>
    private async Task LockAfterStepAsync(ShellViewModel shell)
    {
        if (MayLock() && await ServerAnswersAsync().ConfigureAwait(true) && MayLock())
        {
            LockShell(shell, silent: true);
        }

        bool MayLock() => ReferenceEquals(SilentlyLockableShell, shell) && LocksAfterCheckout(shell);
    }

    /// <summary>
    /// An der Sperre hat sich am Empfangsgerät eine andere Person angemeldet. Ihre Anmeldung hat die bisherige schon ersetzt: Die alte Arbeitsfläche endet ohne
    /// weiteren Widerruf, dann öffnet sich die der neuen Person wie nach jedem Schnellwechsel.
    /// </summary>
    private async Task SwitchPersonAsync(ShellViewModel shell, CurrentUser user)
    {
        if (!CanStart || !ReferenceEquals(Content, shell))
        {
            return;
        }

        IsIdleSigningOut = true;
        CloseSessionUi();
        try
        {
            _endingShell = ShellViewModel.EndSessionAsync(() => Task.CompletedTask, shell, forgetHistory: true);
            await _endingShell.ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or AggregateException)
        {
            ShowLocalSessionFailure(T(TextKeys.Keys.Startup.Session.SignOutFailed.Title), T(TextKeys.Keys.Startup.Session.SignOutFailed.Text));
            IsIdleSigningOut = false;
            throw;
        }

        try
        {
            await ShowShellAsync(user, EndSwitch).ConfigureAwait(true);
        }
        finally
        {
            IsIdleSigningOut = false;
        }

        void EndSwitch()
        {
            IsIdleSigningOut = false;
            RestartIdle();
        }
    }
}
