using System.ComponentModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Was die Sperre gerade zeigt.</summary>
public enum LockStage
{
    /// <summary>Noch nicht gesperrt: Dialog zum Festlegen der eigenen PIN.</summary>
    SetPin,

    /// <summary>Sperrbild mit Uhrzeit und Name.</summary>
    Cover,

    /// <summary>PIN-Abfrage der gesperrten Person.</summary>
    Pin,

    /// <summary>Empfangsgerät: eine andere Person meldet sich mit ihrer PIN an.</summary>
    People,
}

/// <summary>
/// Eine Sperre der App vom Auslösen bis zur Freigabe (Design-Brief 5.37). Die PIN prüft der Server; den Wechsel der Person macht dieselbe Logik wie auf der
/// Anmeldeseite (<see cref="LoginViewModel"/>), das Festlegen der PIN dieselbe wie im Konto-Menü (<see cref="ShellViewModel.TrySavePinAsync"/>).
/// </summary>
public sealed partial class LockViewModel : LocalizedViewModel
{
    /// <summary>Anteil des Vorgemerkten an <see cref="PinEntryViewModel.AnswerLimit"/>: Hängt nur der Abgleich, bleibt der PIN noch Zeit.</summary>
    private static readonly TimeSpan PendingLimit = PinEntryViewModel.AnswerLimit / 2;

    private readonly IWorkstationApi _api;
    private readonly TimeProvider _time;
    private readonly Action _release;
    private string? _listColor;
    private readonly Func<CurrentUser, Task> _switchPerson;

    /// <summary>Freigegeben, abgemeldet oder abgebrochen: Eine späte Antwort des Servers darf nichts mehr auslösen.</summary>
    private bool _closed;

    /// <summary>So lange nimmt eine stille Sperre keine Taste an: Ein Handscanner tippt weiter, seine Ziffern wären sonst Versuche für die PIN.</summary>
    private static readonly TimeSpan SilentPause = TimeSpan.FromSeconds(2);

    /// <summary>Zeitpunkt der stillen Sperre, bis ein Klick die PIN-Abfrage öffnet.</summary>
    private DateTimeOffset? _silentSince;

    /// <param name="silent">Die App hat sich selbst gesperrt; dann gilt <see cref="IgnoresKeys"/>.</param>
    /// <param name="resumed">Die App war schon vor dem Neustart gesperrt: Sie bleibt es auch, wenn der gemerkte Stand der Person keine PIN kennt.</param>
    public LockViewModel(IWorkstationApi api, ShellViewModel shell, TimeProvider time, Action release, Func<CurrentUser, Task> switchPerson, ITranslator? translator = null,
        bool resumed = false, bool silent = false)
        : base(translator, nameof(CoverName), nameof(CoverHelp), nameof(SignOutText), nameof(BackText))
    {
        _api = api;
        _time = time;
        _release = release;
        _switchPerson = switchPerson;
        _silentSince = silent ? time.GetUtcNow() : null;
        Shell = shell;
        PinEntry = new PinEntryViewModel(time, UnlockCommand, Translator);
        PinEntry.Ask(Name, shell.PinLength);
        NoteConnection();
        Shell.PropertyChanged += OnShellChanged;
        Stage = shell.HasPin || resumed ? LockStage.Cover : LockStage.SetPin;
        if (IsSetPin)
        {
            shell.ClearPinForm();
        }
        else
        {
            LoadPeople();
        }

        RefreshClock();
    }

    /// <summary>Arbeitsfläche der gesperrten Person; der Dialog „PIN festlegen“ bindet ihre PIN-Felder.</summary>
    public ShellViewModel Shell { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLocked), nameof(IsSetPin), nameof(IsCover), nameof(IsPin), nameof(IsPeople))]
    public partial LockStage Stage { get; private set; }

    public bool IsLocked => Stage != LockStage.SetPin;

    /// <summary>Kurz nach einer stillen Sperre erreicht keine Taste die Sperre; ein Mausklick geht sofort.</summary>
    public bool IgnoresKeys => _silentSince is { } since && (_time.GetUtcNow() - since).Duration() < SilentPause;

    /// <summary>Verschluckt eine Taste in der Pause nach der stillen Sperre. Jede verschluckte Taste beginnt die Pause neu,
    /// damit eine längere Folge von Scans nicht in der PIN-Abfrage landet.</summary>
    public bool SwallowsKey()
    {
        if (!IgnoresKeys)
        {
            return false;
        }

        _silentSince = _time.GetUtcNow();
        return true;
    }

    public bool IsSetPin => Stage == LockStage.SetPin;

    public bool IsCover => Stage == LockStage.Cover;

    public bool IsPin => Stage == LockStage.Pin;

    public bool IsPeople => Stage == LockStage.People;

    public string Name => Shell.User.DisplayName;

    /// <summary>Name der PIN-Abfrage für den Screenreader.</summary>
    public string CoverName => T(TextKeys.Keys.Shell.Lock.Name, new { name = Name });

    /// <summary>Beschreibung des Knopfs auf dem Sperrbild: wer gesperrt ist und wie es weitergeht.</summary>
    public string CoverHelp => $"{CoverName}. {T(Shell.IsOffline ? TextKeys.Keys.Shell.Lock.UnlockOffline : TextKeys.Keys.Shell.Lock.Hint)}";

    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ShellViewModel.IsOffline))
        {
            OnPropertyChanged(nameof(CoverHelp));
            NoteConnection();
        }
        else if (e.PropertyName == nameof(ShellViewModel.Device) && IsLocked)
        {
            LoadPeople();
        }
    }

    /// <summary>Ohne Verbindung hilft keine PIN; das Feld sagt es.</summary>
    private void NoteConnection() => PinEntry.Obstacle = Shell.IsOffline ? T(TextKeys.Keys.Shell.Lock.UnlockOffline) : null;

    [ObservableProperty]
    public partial string TimeText { get; private set; } = "";

    [ObservableProperty]
    public partial string DateText { get; private set; } = "";

    /// <summary>Jede Sekunde aus dem Fenster.</summary>
    public void RefreshClock()
    {
        var now = DayLayout.Local(_time.GetUtcNow(), _time.LocalTimeZone);
        TimeText = DisplayFormats.Time(now);
        DateText = now.ToString("dddd, d. MMMM yyyy", DisplayFormats.Names);
        PinEntry.RefreshLockout();
        People?.PinEntry.RefreshLockout();
    }

    // ---------- PIN-Abfrage ----------

    /// <summary>PIN-Abfrage der gesperrten Person.</summary>
    public PinEntryViewModel PinEntry { get; }

    /// <summary>Vom Sperrbild zur PIN-Abfrage; eine dort getippte Ziffer ist schon die erste der PIN.</summary>
    [RelayCommand]
    private void ShowPin(string? firstDigit)
    {
        _silentSince = null;
        // Die Liste vom Sperren kann Stunden alt sein: PINs und ihre Längen ändern sich auch an anderen Geräten.
        LoadPeople();
        AskOwnPin(firstDigit ?? "");
    }

    private void AskOwnPin(string digits = "")
    {
        PinEntry.Restart(digits);
        OfferSignOut();
        // Erst hier: Nach einem gesperrten Neustart kennt der Kalender die Personen beim Anlegen der Sperre noch nicht.
        PinEntry.Color = _listColor ?? Shell.Calendar.ColorOfEmployee(Name);
        Stage = LockStage.Pin;
    }

    [RelayCommand]
    private Task UnlockAsync()
    {
        var pin = PinEntry.Pin;
        return PinEntry.CheckAsync(async () =>
        {
            if (await PinEntry.AnswerAsync<PinCheck>(ct => _api.VerifyPinAsync(pin, ct)!).ConfigureAwait(true) is not { } check || _closed)
            {
                return;
            }

            switch (check.Outcome)
            {
                case PinCheckOutcome.Correct:
                    PinEntry.Restart();
                    _release();
                    break;
                case PinCheckOutcome.SignedOut:
                    await SignOutAsync().ConfigureAwait(true);
                    break;
                case PinCheckOutcome.Locked:
                    PinEntry.RejectLocked(check.LockedMinutes);
                    break;
                case PinCheckOutcome.NoPin:
                    // Entfernt oder nach einer Beförderung zu kurz: Weiter führt nur der Weg aus „PIN vergessen?“.
                    PinEntry.Reject(T(TextKeys.Keys.Shell.Lock.PinNoLongerValid));
                    PinEntry.OpenForgotHint();
                    break;
                case PinCheckOutcome.Rejected:
                    PinEntry.Length = check.PinLength;
                    PinEntry.Reject(check.Error);
                    break;
                default:
                    PinEntry.Reject(check.Error);
                    break;
            }
        });
    }

    /// <summary>
    /// Esc geht je einen Schritt zurück: der Hinweis „PIN vergessen?“ zu, Ziffern weg, dann von der PIN einer anderen Person zu den Personen, von dort zur eigenen PIN-Abfrage und weiter zum Sperrbild;
    /// aus dem Dialog „PIN festlegen“ zurück in die App.
    /// </summary>
    [RelayCommand]
    private void Back()
    {
        if (PinEntry.IsChecking || People?.PinEntry.IsChecking == true || SetPinCommand.IsRunning || SignOutCommand.IsRunning)
        {
            return;
        }

        switch (Stage)
        {
            case LockStage.SetPin:
                Shell.ClearPinForm();
                _release();
                break;
            case LockStage.People when People is { IsPinStep: true } people:
                people.StepBackCommand.Execute(null);
                break;
            case LockStage.People:
                AskOwnPin();
                break;
            case LockStage.Pin when PinEntry.CloseForgotHint() || PinEntry.ClearDigits():
                break;
            default:
                PinEntry.Restart();
                Stage = LockStage.Cover;
                break;
        }
    }

    // ---------- Abmelden und andere Person ----------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SignOutText))]
    public partial bool IsSigningOut { get; private set; }

    /// <summary>Vor dem Abmelden geht eigenes Vorgemerktes an den Server; solange steht „Gleicht ab …“ wie im Konto-Menü.</summary>
    public string SignOutText => T(IsSigningOut ? TextKeys.Keys.Shell.Account.Syncing : TextKeys.Keys.Shell.Account.SignOut);

    partial void OnIsSigningOutChanged(bool value) => OfferSignOut();

    /// <summary>
    /// „PIN vergessen?“ nennt an jeder PIN-Abfrage der Sperre denselben Weg: abmelden mit dem Befehl und der Beschriftung des Knopfs der Karte, dann ohne PIN anmelden.
    /// Der Schritttext nennt den Knopf immer „Abmelden“, auch während er „Gleicht ab …“ zeigt. Solange das Abmelden läuft, nimmt kein PIN-Feld der Sperre etwas an.
    /// </summary>
    private void OfferSignOut()
    {
        foreach (var entry in (PinEntryViewModel?[])[PinEntry, People?.PinEntry])
        {
            entry?.OfferForgotWay(SignOutCommand, T(TextKeys.Keys.Shell.Account.SignOut), SignOutText, Shell.Help.Standalone);
            entry?.IsPaused = IsSigningOut;
        }
    }

    [RelayCommand]
    private async Task SignOutAsync()
    {
        IsSigningOut = true;
        try
        {
            await Shell.SignOutCommand.ExecuteAsync(null).ConfigureAwait(true);
        }
        finally
        {
            IsSigningOut = false;
        }
    }

    /// <summary>Personenwahl und PIN-Abfrage der anderen am Empfangsgerät; lädt schon beim Sperren. <c>null</c> an anderen PCs.</summary>
    [ObservableProperty]
    public partial LoginViewModel? People { get; private set; }

    /// <summary>Nur im Raster gehören Buchstaben der Sperre (Sprung zum Namen).</summary>
    public bool IsChoosingPerson => IsPeople && People?.IsChoosingPerson != false;

    /// <summary>Der Knopf nennt die gesperrte Person, damit klar ist, wohin er führt.</summary>
    public string BackText => T(TextKeys.Keys.Shell.Lock.Back, new { name = Name });

    /// <summary>Lädt die Personen des Empfangsgeräts oder frischt sie auf; an anderen PCs nichts.</summary>
    private void LoadPeople()
    {
        if (Shell.Device is null)
        {
            return;
        }

        People ??= new LoginViewModel(_api, _switchPerson, Translator, _time)
        {
            LockedPerson = new(Shell.User.Id, Name, Shell.User.Access?.Role ?? default, Shell.PinLength),
            LockedPersonChosen = () => AskOwnPin(),
            LockedPersonRefreshed = person =>
            {
                PinEntry.UpdateLength(person.PinLength);
                // Dieselbe Farbe wie auf der eigenen Kachel, auch wenn der Kalender die Person nicht kennt.
                _listColor = person.Color;
                PinEntry.Color = _listColor ?? PinEntry.Color;
            },
            PersonColor = Shell.Calendar.ColorOfEmployee,
            BeforeSwitch = SendPendingBeforeSwitchAsync,
        };
        if (!People.LoadQuickSwitchCommand.IsRunning)
        {
            People.LoadQuickSwitchCommand.Execute(null);
        }
    }

    /// <summary>
    /// Eigenes Vorgemerktes geht wie beim Abmelden zuerst hinaus: Nach dem Wechsel gilt die Anmeldung der gesperrten Person nicht mehr.
    /// Läuft das Abmelden schon, unterbleibt der Wechsel: Sein Abschluss träfe sonst die Anmeldung der neuen Person.
    /// </summary>
    private async Task<bool> SendPendingBeforeSwitchAsync(CancellationToken ct)
    {
        if (IsSigningOut)
        {
            return false;
        }

        using var share = new CancellationTokenSource(PendingLimit, _time);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct, share.Token);
        await Shell.SendOwnPendingBeforeSignOutAsync(limit.Token).ConfigureAwait(true);
        return !_closed && !IsSigningOut;
    }

    [RelayCommand]
    private void ChooseOther()
    {
        if (PinEntry.IsChecking)
        {
            return;
        }

        if (People is null or { PeopleError: not null })
        {
            LoadPeople();
        }

        PinEntry.Restart();
        OfferSignOut();
        People?.ChooseOtherPersonCommand.Execute(null);
        Stage = LockStage.People;
    }

    [RelayCommand]
    private void ReturnToOwnPin() => AskOwnPin();

    // ---------- Ohne eigene PIN ----------

    /// <summary>Speichert die neue PIN und sperrt; bei einem Fehler bleibt der Dialog mit dem Grund stehen.</summary>
    [RelayCommand]
    private async Task SetPinAsync()
    {
        if (await Shell.TrySavePinAsync().ConfigureAwait(true) && !_closed)
        {
            Shell.ClearPinForm();
            PinEntry.Length = Shell.PinLength;
            LoadPeople();
            Stage = LockStage.Cover;
        }
    }

    internal void Close()
    {
        _closed = true;
        Shell.PropertyChanged -= OnShellChanged;
        PinEntry.Restart();
        People?.PinEntry.Restart();
    }
}
