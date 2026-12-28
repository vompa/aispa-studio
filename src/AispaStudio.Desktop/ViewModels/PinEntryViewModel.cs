using System.Windows.Input;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// PIN-Abfrage einer Person an einer Tür der App (Design-Brief 5.37), gemeinsam für das Entsperren und den Schnellwechsel: Ziffern, Zustand „wird geprüft“, Fehler am Feld
/// und Sperrzeit. Was die PIN auslöst und wer sie prüft, weiß nur der Verwender.
/// </summary>
public sealed partial class PinEntryViewModel(TimeProvider time, ICommand submit, ITranslator? translator = null)
    : LocalizedViewModel(translator, nameof(FieldName), nameof(Help), nameof(CheckingText), nameof(ForgotStepChoose), nameof(ForgotStepSignIn), nameof(ForgotAnnouncement))
{
    /// <summary>Erst ab dieser Dauer nennt die Ansicht die Prüfung; eine schnelle Antwort flackert nicht (Design-Brief 5.37).</summary>
    public static readonly TimeSpan CheckingShownAfter = TimeSpan.FromMilliseconds(400);

    /// <summary>So lange wartet die App auf die Antwort zur PIN, samt allem, was davor noch hinausgeht (Design-Brief 5.37).</summary>
    public static readonly TimeSpan AnswerLimit = TimeSpan.FromSeconds(10);

    private bool _rejected;

    /// <summary>Schickt die PIN ab (nach der letzten Ziffer bzw. mit Enter).</summary>
    public ICommand SubmitCommand { get; } = submit;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Initials), nameof(FieldName))]
    public partial string Name { get; private set; } = "";

    public string Initials => DayLayout.Initials(Name);

    /// <summary>Kalenderfarbe der Person wie auf ihrer Kachel; <c>null</c>, wenn die App sie nicht kennt.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasColor))]
    public partial string? Color { get; internal set; }

    public bool HasColor => Color is not null;

    /// <summary>Name des Felds für den Screenreader: Sichtbar steht der Name darüber.</summary>
    public string FieldName => T(TextKeys.Keys.Controls.PinEntry.Name, new { name = Name });

    [ObservableProperty]
    public partial string Pin { get; set; } = "";

    /// <summary>Anzahl der Ziffern; <c>null</c> bei einer PIN von früher, die Enter braucht.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Help))]
    public partial int? Length { get; set; }

    /// <summary>Abgelehnte oder gesperrte PIN am Feld; eine Ablehnung verschwindet mit der nächsten Ziffer.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(KeepsStatusRow))]
    public partial string? Error { get; private set; }

    /// <summary>Warum gerade keine PIN hilft (ohne Verbindung); geht dem Hinweis auf Enter vor.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Help))]
    public partial string? Obstacle { get; set; }

    /// <summary>Bei bekannter Länge steht hier nichts: Die letzte Ziffer schickt ab, das zeigt sich beim Tippen.</summary>
    public string? Help => ShowsChecking ? null : Obstacle ?? (Length is null ? T(TextKeys.Keys.Controls.PinEntry.Enter) : null);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReadOnly))]
    public partial bool IsChecking { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CheckingText), nameof(Help), nameof(KeepsStatusRow))]
    public partial bool ShowsChecking { get; private set; }

    public string? CheckingText => ShowsChecking ? T(TextKeys.Keys.Controls.PinEntry.Checking) : null;

    /// <summary>Die Zeile „PIN wird geprüft …“ behält ihren Platz, damit die Karte nicht springt; steht dort schon ein Hinweis oder Fehler, entfällt sie.</summary>
    public bool KeepsStatusRow => ShowsChecking || (Error is null && Help is null);

    /// <summary>Ende der Sperrzeit nach zu vielen Fehlversuchen, gerechnet aus den Minuten des Servers.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReadOnly), nameof(IsLockedOut))]
    public partial DateTimeOffset? LockedUntil { get; private set; }

    /// <summary>Die PIN ist gesperrt; „Noch einmal versuchen“ steht am Feld.</summary>
    public bool IsLockedOut => LockedUntil is not null;

    /// <summary>Der Verwender hält das Feld an, solange bei ihm etwas läuft, nach dem keine PIN mehr gelten darf (an der Sperre das Abmelden).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReadOnly))]
    public partial bool IsPaused { get; internal set; }

    /// <summary>Während der Prüfung, der Sperrzeit und solange der Verwender es anhält, nimmt das Feld nichts an; der Fokus darf bleiben.</summary>
    public bool IsReadOnly => IsChecking || IsPaused || LockedUntil is not null;

    /// <summary>
    /// Erster Schritt des Wegs zu einer neuen PIN, den „PIN vergessen?“ nennt: der Befehl des Verwenders, an der Sperre „Abmelden“, an der Anmeldung „Anderes Konto“.
    /// Ohne ihn fehlt der Link.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasForgotWay))]
    public partial ICommand? ForgotCommand { get; private set; }

    /// <summary>Beschriftung von <see cref="ForgotCommand"/>, genau wie sie der Verwender gerade an seinem eigenen Knopf zeigt, auch seinen laufenden Text („Gleicht ab …“).</summary>
    [ObservableProperty]
    public partial string? ForgotCommandText { get; private set; }

    /// <summary>Name von <see cref="ForgotCommand"/> im Schritttext: die ruhende Beschriftung des Knopfs.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ForgotStepChoose), nameof(ForgotAnnouncement))]
    public partial string? ForgotCommandName { get; private set; }

    /// <summary>Einzelplatz: Die Anmeldung ohne PIN geht mit Benutzername und Passwort.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ForgotStepSignIn), nameof(ForgotAnnouncement))]
    public partial bool ForgotWithPassword { get; private set; }

    public bool HasForgotWay => ForgotCommand is not null;

    /// <summary>Der Hinweis unter „PIN vergessen?“ ist aufgeklappt; er steht in der Karte und führt nicht an der PIN vorbei.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ForgotAnnouncement))]
    public partial bool ShowsForgotHint { get; private set; }

    public string ForgotStepChoose => T(TextKeys.Keys.Controls.PinEntry.Forgot.Choose, new { action = ForgotCommandName });

    public string ForgotStepSignIn => T(ForgotWithPassword ? TextKeys.Keys.Controls.PinEntry.Forgot.SignInPassword : TextKeys.Keys.Controls.PinEntry.Forgot.SignIn);

    /// <summary>Der aufgeklappte Hinweis in einem Stück für den Screenreader: Einleitung und die drei Schritte; zugeklappt nichts.</summary>
    public string? ForgotAnnouncement => ShowsForgotHint
        ? string.Join(' ', T(TextKeys.Keys.Controls.PinEntry.Forgot.Intro), ForgotStepChoose, ForgotStepSignIn, T(TextKeys.Keys.Controls.PinEntry.Forgot.SetPin))
        : null;

    /// <summary>Die Ansicht setzt den Fokus ins PIN-Feld (nach der Wahl der Person und nach einer Ablehnung).</summary>
    public event Action? FocusRequested;

    partial void OnPinChanged(string value)
    {
        if (LockedUntil is null)
        {
            Error = null;
        }
    }

    partial void OnLengthChanged(int? value) => OnPropertyChanged(nameof(KeepsStatusRow));

    partial void OnObstacleChanged(string? value) => OnPropertyChanged(nameof(KeepsStatusRow));

    /// <summary>Fragt ab jetzt nach der PIN dieser Person, mit leerem Feld.</summary>
    internal void Ask(string name, int? length, DateTimeOffset? lockedUntil = null, string? color = null)
    {
        Name = name;
        Color = color;
        Length = length;
        LockedUntil = lockedUntil;
        Restart();
        FocusRequested?.Invoke();
    }

    /// <summary>Neue Länge laut Server, etwa nach dem Auffrischen der Personen. Was nach der alten Länge getippt ist, passt nicht mehr; eine Ablehnung bleibt stehen.</summary>
    internal void UpdateLength(int? length)
    {
        if (Length == length)
        {
            return;
        }

        Length = length;
        ClearDigits();
    }

    /// <summary>
    /// Gibt das Feld vor dem Ende der Sperrzeit für einen Versuch frei: Eine neue PIN hebt die Sperre auf, auch an einem anderen Gerät. Ob sie noch gilt, entscheidet der
    /// Server; ein Versuch während der Sperre zählt dort nicht und erneuert hier die Restzeit.
    /// </summary>
    [RelayCommand]
    private void Retry()
    {
        LockedUntil = null;
        Restart();
        FocusRequested?.Invoke();
    }

    /// <summary>
    /// Legt fest, welchen Weg „PIN vergessen?“ nennt und anbietet: <paramref name="name"/> steht im Schritttext, <paramref name="text"/> auf dem Knopf.
    /// Der Verwender ruft erneut, wenn sich die Beschriftung seines Knopfs ändert.
    /// </summary>
    internal void OfferForgotWay(ICommand command, string name, string text, bool withPassword) =>
        (ForgotCommand, ForgotCommandName, ForgotCommandText, ForgotWithPassword) = (command, name, text, withPassword);

    [RelayCommand]
    private void ToggleForgotHint() => ShowsForgotHint = !ShowsForgotHint;

    /// <summary>Klappt den Hinweis auf, wenn die PIN nicht mehr hilft und nur sein Weg weiterführt.</summary>
    internal void OpenForgotHint() => ShowsForgotHint = HasForgotWay;

    /// <summary>Klappt den Hinweis zu; <c>false</c>, wenn er nicht offen war.</summary>
    internal bool CloseForgotHint()
    {
        var wasOpen = ShowsForgotHint;
        ShowsForgotHint = false;
        return wasOpen;
    }

    /// <summary>Leert das Feld samt Ablehnung und klappt den Hinweis „PIN vergessen?“ zu; <paramref name="digits"/> sind schon getippte Ziffern. Die Sperrzeit bleibt.</summary>
    internal void Restart(string digits = "")
    {
        ShowsForgotHint = false;
        Error = null;
        Pin = LockedUntil is null ? digits : "";
        RefreshLockout();
    }

    /// <summary>Leert ein angefangenes Feld; <c>false</c>, wenn nichts darin stand.</summary>
    internal bool ClearDigits()
    {
        var hadDigits = Pin.Length > 0;
        Pin = "";
        return hadDigits;
    }

    /// <summary>
    /// Hält das Feld für die Dauer von <paramref name="work"/> schreibgeschützt; nach einer Ablehnung steht der Fokus wieder darin. Eine Ausnahme leert das Feld und geht
    /// weiter ins Protokoll der App: Dieselbe PIN geht nie ein zweites Mal hinaus.
    /// </summary>
    internal async Task CheckAsync(Func<Task> work)
    {
        _rejected = false;
        IsChecking = true;
        try
        {
            var running = work();
            await SlowWork.NoteAsync(running, CheckingShownAfter, time, () => ShowsChecking = true).ConfigureAwait(true);
            await running.ConfigureAwait(true);
        }
        catch
        {
            Reject(T(TextKeys.Keys.Controls.PinEntry.Failed));
            throw;
        }
        finally
        {
            ShowsChecking = false;
            IsChecking = false;
            if (_rejected)
            {
                FocusRequested?.Invoke();
            }
        }
    }

    /// <summary>
    /// Fragt den Server und bricht den Aufruf nach <see cref="AnswerLimit"/> ab; dann steht der Grund am Feld und das Ergebnis ist <c>null</c>.
    /// Der Aufruf endet dabei wirklich: Ein aufgegebener Schnellwechsel tauscht die Anmeldung nicht später doch noch.
    /// </summary>
    internal async Task<TAnswer?> AnswerAsync<TAnswer>(Func<CancellationToken, Task<TAnswer?>> ask)
        where TAnswer : class
    {
        using var limit = new CancellationTokenSource(AnswerLimit, time);
        try
        {
            return await ask(limit.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested)
        {
            Reject(T(TextKeys.Keys.Controls.PinEntry.NoAnswer));
            return null;
        }
    }

    internal void Reject(string? error)
    {
        Pin = "";
        Error = error;
        _rejected = true;
    }

    /// <summary>Gesperrt nach zu vielen Fehlversuchen; nennt die Antwort keine Restzeit, bleibt das Feld bedienbar.</summary>
    internal void RejectLocked(int? minutes)
    {
        Reject(T(TextKeys.Keys.Controls.PinEntry.LockedUnknown));
        if (minutes is { } left)
        {
            LockedUntil = time.GetUtcNow() + TimeSpan.FromMinutes(left);
            RefreshLockout();
        }
    }

    /// <summary>Jede Sekunde aus dem Fenster: zählt die Minuten herunter und gibt das Feld nach der Sperrzeit frei, ohne den Server zu fragen.</summary>
    internal void RefreshLockout()
    {
        if (LockedUntil is not { } until)
        {
            return;
        }

        var minutes = (int)Math.Ceiling((until - time.GetUtcNow()).TotalMinutes);
        if (minutes > 0)
        {
            Error = T(TextKeys.Keys.Controls.PinEntry.Locked, new { count = minutes });
            return;
        }

        LockedUntil = null;
        Error = null;
    }
}
