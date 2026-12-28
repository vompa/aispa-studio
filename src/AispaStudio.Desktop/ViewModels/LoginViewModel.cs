using System.Collections.ObjectModel;
using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using Avalonia.Utilities;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Person in der Auswahl „Wer meldet sich an?“ am Empfangsgerät.</summary>
/// <param name="color">Kalenderfarbe der Person; <c>null</c>, wenn sie keine hat.</param>
/// <param name="isLocked">Ihre App ist gerade gesperrt: Die Kachel führt zu ihrer eigenen PIN-Abfrage.</param>
public sealed partial class QuickSwitchChoice(QuickSwitchPerson person, string? color = null, bool isLocked = false) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Name), nameof(Role), nameof(Initials), nameof(AccessibleName))]
    public partial QuickSwitchPerson Person { get; private set; } = person;

    public string Name => Person.DisplayName;

    /// <summary>Zweite Zeile der Kachel: die Rolle, an der gesperrten Person „Gesperrt“.</summary>
    public string Role => IsLocked ? Translations.Current.Translate(TextKeys.Keys.Login.QuickSwitch.LockedPerson) : ShellViewModel.RoleText(Person.Role);

    public string Initials => DayLayout.Initials(Name);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasColor))]
    public partial string? Color { get; private set; } = color;

    public bool HasColor => Color is not null;

    public bool IsLocked { get; } = isLocked;

    /// <summary>Name der Kachel für den Screenreader: „Rita Steiner, Rezeption“.</summary>
    public string AccessibleName => AccessibleNames.Join(Name, Role);

    /// <summary>Neue Angaben zu derselben Person: Die Kachel bleibt dieselbe und behält den Fokus.</summary>
    internal void Update(QuickSwitchChoice current) => (Person, Color) = (current.Person, current.Color);
}

/// <summary>Die drei Schritte von „Spa einrichten“ (ADR 0104, Entscheidung 3).</summary>
public enum SetupStep
{
    Spa,
    Location,
    Account,
}

/// <summary>
/// Anmeldung. Im Server-Betrieb mit dem Einmal-Code, den man im Browser auf der Seite „Anmelden“ des Servers (<c>/anmelden/</c>) unter „Code für die Windows-App“ bekommt;
/// im Einzelplatz-Betrieb mit Benutzername und Passwort (ADR 0041), ein Startpasswort wird gleich hier geändert.
/// Ist dieser PC ein Empfangsgerät (ADR 0042), wählt man stattdessen seinen Namen und gibt die PIN ein.
/// Läuft die API in der Entwicklungsumgebung, gibt es zusätzlich die Testkonten des Beispiel-Spas zur Auswahl.
/// Die Texte kommen aus dem Katalog (ADR 0112); ohne Übersetzer gilt <see cref="Translations.German"/>.
/// </summary>
public partial class LoginViewModel(IWorkstationApi api, Func<CurrentUser, Task> signedIn, ITranslator? translator = null, TimeProvider? time = null)
    : ViewModelBase, IWeakEventSubscriber<EventArgs>
{
    /// <summary>Erst ab dieser Dauer steht der Ladezustand der Personenauswahl da (Design-Brief 5.37).</summary>
    public static readonly TimeSpan PeopleLoadingShownAfter = TimeSpan.FromMilliseconds(300);

    private readonly ITranslator _text = translator ?? Translations.German;
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private bool _followsLanguage;

    /// <summary>Text aus dem Katalog; ab dem ersten Text folgen die berechneten Texte dem Sprachwechsel.</summary>
    private string T(string key, object? values = null)
    {
        if (!_followsLanguage)
        {
            _followsLanguage = true;
            Translations.LanguageChanged.Subscribe(_text, this);
        }

        return _text.Translate(key, values);
    }

    void IWeakEventSubscriber<EventArgs>.OnEvent(object? sender, WeakEvent ev, EventArgs e)
    {
        foreach (var name in (string[])[nameof(DeviceText), nameof(CodeStep), nameof(OtherAccountText), nameof(StartupTitle),
            nameof(SetupStepText), nameof(SetupHint), nameof(SetupSignInHint), nameof(SetupStepNames), nameof(SetupQuestion)])
        {
            OnPropertyChanged(name);
        }
    }

    /// <summary>Einzelplatz: statt einzurichten aus einer Sicherung wiederherstellen (ADR 0041, Schritt 5).</summary>
    public RestoreViewModel? Restore
    {
        get;
        init
        {
            field = value;
            value?.PropertyChanged += (sender, e) => NotifyIfOpenChanged(sender, e);
        }
    }

    /// <summary>Einzelplatz: statt einzurichten mit einem bestehenden Spa verbinden (zentrale Datenbank und Schlüsselcode).</summary>
    public JoinViewModel? Join
    {
        get;
        init
        {
            field = value;
            value?.PropertyChanged += (sender, e) => NotifyIfOpenChanged(sender, e);
        }
    }

    /// <summary>Wiederherstellen und Verbinden sind zwei Wege statt der Einrichtung: Wer einen öffnet, klappt den anderen zu.</summary>
    private void NotifyIfOpenChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(RestoreViewModel.IsOpen))
        {
            return;
        }

        if (ReferenceEquals(sender, Restore) && Restore?.IsOpen == true)
        {
            Join?.CloseCommand.Execute(null);
        }
        else if (ReferenceEquals(sender, Join) && Join?.IsOpen == true)
        {
            Restore?.CloseCommand.Execute(null);
        }

        OnPropertyChanged(nameof(SetupContinueIsDefault));
    }

    /// <summary>Abstand, in dem der Startbildschirm beim Verbinden nachsieht, ob das Spa schon da ist; <c>Zero</c> schaltet das ab (Tests).</summary>
    public TimeSpan JoinPoll { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Abstand, in dem die Anmeldung in der Entwicklung nachsieht, ob das Beispiel-Spa fertig eingespielt ist; <c>Zero</c> schaltet das ab (Tests).</summary>
    public TimeSpan StartupPoll { get; init; } = TimeSpan.FromSeconds(3);

    internal bool IsDeviceRecovery { get; init; }

    /// <summary>Gesetzt, wenn dieser PC als Empfangsgerät angemeldet ist.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsQuickSwitch), nameof(DeviceText), nameof(ShowCodeForm), nameof(ShowPasswordLogin))]
    public partial SharedDeviceDto? Device { get; private set; }

    public bool IsQuickSwitch => Device is not null;

    public string DeviceText => Device is { } d ? T(TextKeys.Keys.Login.Device, new { name = d.Name, location = d.LocationName }) : "";

    public ObservableCollection<QuickSwitchChoice> People { get; } = [];

    /// <summary>Die gewählte Person, deren PIN gerade gefragt ist; <c>null</c> im Schritt „Personen“.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsChoosingPerson), nameof(IsPinStep))]
    public partial QuickSwitchChoice? Person { get; private set; }

    /// <summary>Wer zuletzt gewählt war: Auf dieser Kachel steht der Fokus nach dem Schritt zurück.</summary>
    public QuickSwitchChoice? LastPerson { get; private set; }

    public bool IsChoosingPerson => Person is null;

    public bool IsPinStep => Person is not null;

    /// <summary>PIN-Abfrage der gewählten Person.</summary>
    public PinEntryViewModel PinEntry => field ??= new(_time, QuickSwitchCommand, _text);

    /// <summary>Am Empfangsgerät ist die Anmeldung mit Code eingeklappt; „Mit Code anmelden“ klappt sie auf.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowCodeForm), nameof(ShowPasswordLogin))]
    public partial bool CodeRequested { get; set; }

    /// <summary>Anmeldung mit Code: nur im Server-Betrieb, am Empfangsgerät erst nach „Anderes Konto“.</summary>
    public bool ShowCodeForm => IsServer && (!IsQuickSwitch || CodeRequested);

    /// <summary>Wo es die Seite „Anmelden“ gibt (Slice 103); ohne bekannte Web-Adresse <c>null</c>, dann nennen die Texte die Seite ohne Adresse.</summary>
    private readonly ServerWeb _web = new(api);

    /// <summary>Seite „Anmelden“ im Browser mit „Code für die Windows-App“; geladen in <see cref="LoadAsync"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CodeStep), nameof(SetupSignInHint))]
    public partial Uri? SignInPage { get; private set; }

    /// <summary>Erster Schritt zum Code: die Seite „Anmelden“ im Browser.</summary>
    public string CodeStep => SignInPage is null
        ? T(TextKeys.Keys.Login.Code.StepOpenPage)
        : T(TextKeys.Keys.Login.Code.StepOpenUrl, new { url = SignInPage.ToString() });

    /// <summary>Weg aus „Der Code stimmt nicht“: wo es einen neuen Code gibt.</summary>
    private string NewCodeHint => SignInPage is null
        ? T(TextKeys.Keys.Login.Code.NewCodePage)
        : T(TextKeys.Keys.Login.Code.NewCodeUrl, new { url = SignInPage.ToString() });

    public string OtherAccountText => T(IsStandalone ? TextKeys.Keys.Login.QuickSwitch.OtherAccountPassword : TextKeys.Keys.Login.QuickSwitch.OtherAccountCode);

    /// <summary>Leere Personenauswahl: wie sich jemand vor der ersten PIN anmeldet.</summary>
    public string NoPinText => T(IsStandalone ? TextKeys.Keys.Login.QuickSwitch.NoPinPassword : TextKeys.Keys.Login.QuickSwitch.NoPin);

    /// <summary>Sperre der App: die gesperrte Person, die als erste Kachel zu ihrer eigenen PIN-Abfrage zurückführt.</summary>
    public QuickSwitchPerson? LockedPerson { get; init; }

    /// <summary>Sperre der App: Jemand hat die Kachel der gesperrten Person gewählt.</summary>
    internal Action? LockedPersonChosen { get; init; }

    /// <summary>Sperre der App: Die Liste nennt die gesperrte Person, mit der jetzigen Länge ihrer PIN.</summary>
    internal Action<QuickSwitchPerson>? LockedPersonRefreshed { get; init; }

    /// <summary>Kalenderfarbe zu einem Namen, soweit die App sie schon kennt.</summary>
    internal Func<string, string?>? PersonColor { get; init; }

    /// <summary>Läuft nach der PIN-Eingabe, unmittelbar bevor der Server die Anmeldung wechselt, in derselben Frist wie dessen Antwort; mit <c>false</c> unterbleibt der Wechsel.</summary>
    internal Func<CancellationToken, Task<bool>>? BeforeSwitch { get; init; }

    /// <summary>Die Personen sind unterwegs und noch keine zu sehen.</summary>
    [ObservableProperty]
    public partial bool IsLoadingPeople { get; private set; }

    /// <summary>Das Laden dauert spürbar: Jetzt sagt es die Ansicht.</summary>
    [ObservableProperty]
    public partial bool ShowsPeopleLoading { get; private set; }

    /// <summary>Warum die Personen fehlen; <c>null</c>, wenn der Server geantwortet hat (auch mit einer leeren Liste).</summary>
    [ObservableProperty]
    public partial string? PeopleError { get; private set; }

    /// <summary>Ob dieser PC ein Empfangsgerät ist und wer dort per PIN wechseln kann. Schon gezeigte Personen bleiben stehen, bis eine andere Liste da ist.</summary>
    [RelayCommand]
    public Task LoadQuickSwitchAsync() => LoadPeopleAsync(CancellationToken.None);

    private async Task LoadPeopleAsync(CancellationToken ct)
    {
        PeopleError = null;
        IsLoadingPeople = People.Count == 0;
        var request = api.GetAsync<QuickSwitchState>("api/auth/quick-switch", ct);
        await SlowWork.NoteAsync(request, PeopleLoadingShownAfter, _time, () => ShowsPeopleLoading = IsLoadingPeople).ConfigureAwait(true);
        ApiResult<QuickSwitchState> result;
        try
        {
            result = await request.ConfigureAwait(true);
        }
        finally
        {
            ShowsPeopleLoading = false;
            IsLoadingPeople = false;
        }

        Device = api.DeviceAccess.Device;
        if (result is { Ok: true, CachedAt: null, Value: { } state } && state.Device == Device)
        {
            ShowPeople(state.People);
        }
        else if (People.Count == 0)
        {
            PeopleError = T(TextKeys.Keys.Login.QuickSwitch.LoadFailed);
        }
    }

    /// <summary>Alphabetisch nach dem Anzeigenamen, damit jede Person ihren festen Platz hat; die gesperrte Person steht davor, sobald es andere gibt.</summary>
    private void ShowPeople(IReadOnlyList<QuickSwitchPerson> people)
    {
        List<QuickSwitchChoice> choices = [.. people.Where(p => p.UserId != LockedPerson?.UserId)
            .OrderBy(p => p.DisplayName, StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("de-AT"), ignoreCase: true))
            .Select(p => new QuickSwitchChoice(p, ColorOf(p)))];
        if (LockedPerson is { } locked && choices.Count > 0)
        {
            choices.Insert(0, new QuickSwitchChoice(locked, ColorOf(people.FirstOrDefault(p => p.UserId == locked.UserId) ?? locked), isLocked: true));
        }

        if (people.FirstOrDefault(p => p.UserId == LockedPerson?.UserId) is { } lockedNow)
        {
            LockedPersonRefreshed?.Invoke(lockedNow);
        }

        var choosesOnly = LockedPerson is null && Person is null && !choices.Select(c => c.Person.UserId).SequenceEqual(People.Select(p => p.Person.UserId));
        MatchPeople(choices);
        if (LastPerson is { } last && !People.Contains(last))
        {
            LastPerson = null;
        }

        if (Person is { } chosen)
        {
            if (People.Contains(chosen))
            {
                PinEntry.UpdateLength(chosen.Person.PinLength);
                PinEntry.Color = chosen.Color;
            }
            else
            {
                ChooseOtherPerson();
            }
        }
        else if (choosesOnly && People is [var only])
        {
            ChoosePerson(only);
        }
    }

    /// <summary>Kalenderfarbe aus der Personenliste des Servers; liefert er keine, die aus dem Kalender, soweit die App sie schon kennt.</summary>
    private string? ColorOf(QuickSwitchPerson person) => person.Color ?? PersonColor?.Invoke(person.DisplayName);

    /// <summary>Gleicht die Kacheln ab, statt sie neu aufzubauen: Wer bleibt, behält seine Kachel samt Fokus.</summary>
    private void MatchPeople(List<QuickSwitchChoice> choices)
    {
        foreach (var gone in People.Where(p => choices.All(c => c.Person.UserId != p.Person.UserId)).ToList())
        {
            People.Remove(gone);
        }

        for (var i = 0; i < choices.Count; i++)
        {
            var at = i;
            while (at < People.Count && People[at].Person.UserId != choices[i].Person.UserId)
            {
                at++;
            }

            if (at == People.Count)
            {
                People.Insert(i, choices[i]);
                continue;
            }

            if (at != i)
            {
                People.Move(at, i);
            }

            People[i].Update(choices[i]);
        }
    }

    [RelayCommand]
    private void ChoosePerson(QuickSwitchChoice choice)
    {
        if (choice.IsLocked)
        {
            LockedPersonChosen?.Invoke();
            return;
        }

        Error = null;
        CodeRequested = false;
        Person = LastPerson = choice;
        PinEntry.Ask(choice.Name, choice.Person.PinLength, _lockedUntil.GetValueOrDefault(choice.Person.UserId), choice.Color);
        if (LockedPerson is null)
        {
            // An der Sperre nennt „PIN vergessen?“ das Abmelden (LockViewModel); hier ist niemand angemeldet.
            PinEntry.OfferForgotWay(SignInWithoutPinCommand, OtherAccountText, OtherAccountText, IsStandalone);
        }
    }

    /// <summary>„PIN vergessen?“ an der Anmeldung: zurück zu den Personen und die Anmeldung ohne PIN aufklappen, wie „Anderes Konto“ dort.</summary>
    [RelayCommand]
    private void SignInWithoutPin()
    {
        if (PinEntry.IsChecking)
        {
            return;
        }

        ReturnToPeople();
        CodeRequested = true;
    }

    /// <summary>Von der PIN-Abfrage zurück zu den Personen.</summary>
    [RelayCommand]
    private void ChooseOtherPerson()
    {
        if (!PinEntry.IsChecking)
        {
            ReturnToPeople();
        }
    }

    private void ReturnToPeople()
    {
        PinEntry.Restart();
        Error = null;
        Person = null;
    }

    /// <summary>Esc in der PIN-Abfrage: erst der Hinweis „PIN vergessen?“ zu, dann die Ziffern weg, dann zurück zu den Personen.</summary>
    [RelayCommand]
    private void StepBack()
    {
        if (!PinEntry.IsChecking && !PinEntry.CloseForgotHint() && !PinEntry.ClearDigits())
        {
            ChooseOtherPerson();
        }
    }

    /// <summary>Sperrzeit je Person: Sie gilt weiter, wenn man inzwischen eine andere wählt.</summary>
    private readonly Dictionary<string, DateTimeOffset?> _lockedUntil = [];

    private bool CanQuickSwitch => !IsDeviceRecovery && Person is not null && PinEntry.Pin.Length >= 4;

    [RelayCommand(CanExecute = nameof(CanQuickSwitch))]
    private Task QuickSwitchAsync()
    {
        Error = null;
        var (userId, pin) = (Person!.Person.UserId, PinEntry.Pin);
        return PinEntry.CheckAsync(async () =>
        {
            if (await PinEntry.AnswerAsync(ct => SwitchAsync(userId, pin, ct)).ConfigureAwait(true) is not { } result)
            {
                return;
            }

            if (result.Status == HttpStatusCode.Locked)
            {
                PinEntry.RejectLocked(result.LockedMinutes);
            }
            else if (!result.Ok)
            {
                if (Person is { } chosen && People.Contains(chosen))
                {
                    PinEntry.Reject(result.Error);
                }
                else
                {
                    ReturnToPeople();
                }
            }
            else
            {
                PinEntry.Restart();
                await CompleteAsync(result).ConfigureAwait(true);
            }

            _lockedUntil[userId] = PinEntry.LockedUntil;
        });
    }

    /// <summary>Vorgemerktes, Wechsel und nach einer abgelehnten PIN die neue Liste teilen sich eine Frist; <c>null</c>, wenn der Wechsel unterbleibt.</summary>
    private async Task<ApiResult<CurrentUser>?> SwitchAsync(string userId, string pin, CancellationToken ct)
    {
        if (BeforeSwitch is { } before && !await before(ct).ConfigureAwait(true))
        {
            return null;
        }

        ct.ThrowIfCancellationRequested();
        var result = await api.QuickSwitchAsync(userId, pin, ct).ConfigureAwait(true);
        if (result.Status == HttpStatusCode.Unauthorized)
        {
            // Die PIN und ihre Länge können sich an einem anderen Gerät geändert haben. Das Feld nimmt bis dahin nichts an, sonst zählte der Rest der Eingabe als neuer Versuch.
            try
            {
                await LoadPeopleAsync(ct).ConfigureAwait(true);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                // Die Ablehnung steht fest; die Liste lädt mit dem nächsten Versuch.
            }
        }

        return result;
    }

    [RelayCommand]
    private void RequestCode() => CodeRequested = !CodeRequested;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    public partial string Code { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; set; }

    /// <summary>Einzelplatz-Betrieb: Anmeldung mit Benutzername und Passwort statt Einmal-Code.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsServer), nameof(ShowPasswordLogin), nameof(ShowCodeForm), nameof(OtherAccountText), nameof(NoPinText), nameof(ShowRecovery), nameof(HasDemoHint))]
    public partial bool IsStandalone { get; private set; }

    public bool IsServer => !IsStandalone;

    /// <summary>Beispiel-Spa in der eigenen Datenbank (ADR 0100): Die Konten haben alle das Passwort „demo“.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDemoHint), nameof(StartupTitle))]
    public partial bool IsDemo { get; private set; }

    /// <summary>Hinweis über dem Anmeldefeld (<c>login.demoHint</c>); die Passwort-Anmeldung gibt es nur im Einzelplatz.</summary>
    public bool HasDemoHint => IsDemo && IsStandalone;

    /// <summary>
    /// Überschrift der Startanzeige: im Beispiel-Spa meldet die API Production und das Einspielen dauert eine halbe Minute. Bei bereitem
    /// Start mit Hinweis (z. B. abgelaufene Beispieldaten, T-091) startet nichts mehr.
    /// </summary>
    public string StartupTitle => T(!_startupPending ? TextKeys.Keys.Login.Startup.Notice
        : IsDemo ? TextKeys.Keys.Login.Startup.Demo : TextKeys.Keys.Login.Startup.Development);

    /// <summary>Einzelplatz-Betrieb, noch kein Spa angelegt: Einrichtung gleich hier (oder im Browser über die lokale API).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPasswordLogin), nameof(ShowSetupForm), nameof(ShowSetupContinue), nameof(SetupContinueIsDefault), nameof(ShowSetupFinish), nameof(ShowRecovery))]
    public partial bool SetupRequired { get; private set; }

    /// <summary>Noch kein Spa, aber die zentrale Datenbank ist eingetragen: der erste Abgleich holt das bestehende Spa.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSetupForm), nameof(ShowSetupContinue), nameof(SetupContinueIsDefault), nameof(ShowSetupFinish))]
    public partial bool Joining { get; private set; }

    /// <summary>Warum das Verbinden zuletzt nicht geklappt hat, z. B. falscher Schlüsselcode.</summary>
    [ObservableProperty]
    public partial string? JoinError { get; private set; }

    public bool ShowSetupForm => SetupRequired && !Joining;

    /// <summary>Der Schritt von „Spa einrichten“; die eingegebenen Werte bleiben beim Wechsel erhalten.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSetupSpaStep), nameof(IsSetupLocationStep), nameof(IsSetupAccountStep), nameof(ShowSetupContinue), nameof(SetupContinueIsDefault),
        nameof(ShowSetupBack), nameof(ShowSetupFinish), nameof(SetupStepText), nameof(SetupStepIndex), nameof(SetupQuestion))]
    [NotifyCanExecuteChangedFor(nameof(SetupContinueCommand))]
    public partial SetupStep SetupStage { get; private set; }

    public bool IsSetupSpaStep => SetupStage == SetupStep.Spa;

    public bool IsSetupLocationStep => SetupStage == SetupStep.Location;

    public bool IsSetupAccountStep => SetupStage == SetupStep.Account;

    public bool ShowSetupContinue => ShowSetupForm && !IsSetupAccountStep;

    /// <summary>
    /// Enter löst <b>Weiter</b> in Schritt 1 nicht aus, solange „Wiederherstellen“ oder „Verbinden“ offen ist; sonst spränge Enter in deren Feldern zu Schritt 2 und blendete
    /// den offenen Bereich aus. Ab Schritt 2 sind beide Bereiche ausgeblendet und zählen nicht mehr.
    /// </summary>
    public bool SetupContinueIsDefault => ShowSetupContinue && !(IsSetupSpaStep && (Restore?.IsOpen == true || Join?.IsOpen == true));

    public bool ShowSetupBack => SetupStage != SetupStep.Spa;

    public bool ShowSetupFinish => ShowSetupForm && IsSetupAccountStep;

    public string SetupStepText => T(TextKeys.Keys.Login.Setup.Step, new { step = SetupStepIndex + 1, total = 3 });

    public int SetupStepIndex => (int)SetupStage;

    public IReadOnlyList<string> SetupStepNames => SetupSteps(_text);

    /// <summary>Die eine Frage des Schritts als Titel der Karte.</summary>
    public string SetupQuestion => SetupStage switch
    {
        SetupStep.Spa => T(TextKeys.Keys.Login.Setup.AskSpa),
        SetupStep.Location => T(TextKeys.Keys.Login.Setup.AskLocation),
        _ => T(TextKeys.Keys.Login.Setup.AskAccount),
    };

    /// <summary>Namen der drei Schritte von „Spa einrichten“ für die Schrittleiste, auch im Abschluss.</summary>
    internal static IReadOnlyList<string> SetupSteps(ITranslator translator) =>
        [translator.Translate(TextKeys.Keys.Login.Setup.StepSpa), translator.Translate(TextKeys.Keys.Login.Setup.StepLocation), translator.Translate(TextKeys.Keys.Login.Setup.StepAccount)];

    private bool CanSetupContinue => SetupStage switch
    {
        SetupStep.Spa => SpaName.Trim().Length > 0,
        SetupStep.Location => LocationName.Trim().Length > 0,
        _ => false,
    };

    [RelayCommand(CanExecute = nameof(CanSetupContinue))]
    private void SetupContinue()
    {
        Error = null;
        SetupStage++;
    }

    [RelayCommand]
    private void SetupBack()
    {
        Error = null;
        if (SetupStage != SetupStep.Spa)
        {
            SetupStage--;
        }
    }

    public bool ShowPasswordLogin => IsStandalone && !SetupRequired && !ChangePasswordRequired && !RecoveryRequested
        && (!IsQuickSwitch || CodeRequested);

    /// <summary>Passwort vergessen ohne Leitung: mit dem Wiederherstellungsschlüssel aus der Sicherung ein neues Passwort setzen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPasswordLogin), nameof(ShowRecovery))]
    public partial bool RecoveryRequested { get; private set; }

    public bool ShowRecovery => IsStandalone && !SetupRequired && !ChangePasswordRequired && RecoveryRequested;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RecoverPasswordCommand))]
    public partial string RecoveryCode { get; set; } = "";

    [RelayCommand]
    private void ToggleRecovery()
    {
        RecoveryRequested = !RecoveryRequested;
        Error = null;
        RecoveryCode = NewPassword = NewPasswordRepeat = "";
    }

    private bool CanRecoverPassword => UserName.Trim().Length > 0 && KeySeal.IsComplete(RecoveryCode) && NewPassword.Length >= 8
        && NewPasswordRepeat.Length > 0;

    [RelayCommand(CanExecute = nameof(CanRecoverPassword))]
    private async Task RecoverPasswordAsync()
    {
        Error = null;
        if (NewPassword != NewPasswordRepeat)
        {
            Error = T(TextKeys.Keys.Login.Error.NewPasswordsDiffer);
            return;
        }

        var result = await api.RecoverPasswordAsync(UserName.Trim(), RecoveryCode, NewPassword).ConfigureAwait(true);
        if (result.Ok)
        {
            RecoveryRequested = false;
            RecoveryCode = NewPassword = NewPasswordRepeat = "";
        }

        await CompleteAsync(result).ConfigureAwait(true);
    }

    public string SetupHint => T(TextKeys.Keys.Login.Setup.Hint);

    /// <summary>Adresse der Anmeldung im Browser, in eigener Zeile, damit sie nicht mitten in „http://“ umbricht; ohne Web-Oberfläche leer.</summary>
    public string? SetupSignInHint => SignInPage is { } page ? T(TextKeys.Keys.Login.Setup.HintSignInPage, new { url = page.ToString() }) : null;

    /// <summary>Länder zur Auswahl; die Namen stehen in der Sprache beim Öffnen der Anmeldung.</summary>
    public IReadOnlyList<CountryChoice> Countries { get; } = CountryChoice.All(translator ?? Translations.German);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CompleteSetupCommand), nameof(SetupContinueCommand))]
    public partial string SpaName { get; set; } = "";

    [ObservableProperty]
    public partial CountryChoice Country { get; set; } = CountryChoice.All(translator ?? Translations.German)[0];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CompleteSetupCommand), nameof(SetupContinueCommand))]
    public partial string LocationName { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CompleteSetupCommand))]
    public partial string OwnerName { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInWithPasswordCommand), nameof(CompleteSetupCommand), nameof(RecoverPasswordCommand))]
    public partial string UserName { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInWithPasswordCommand), nameof(CompleteSetupCommand))]
    public partial string Password { get; set; } = "";

    /// <summary>Das Startpasswort der Leitung gilt noch; ohne eigenes Passwort geht es nicht weiter.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPasswordLogin), nameof(ShowRecovery))]
    public partial bool ChangePasswordRequired { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ChangePasswordCommand), nameof(RecoverPasswordCommand))]
    public partial string NewPassword { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ChangePasswordCommand), nameof(CompleteSetupCommand), nameof(RecoverPasswordCommand))]
    public partial string NewPasswordRepeat { get; set; } = "";

    /// <summary>Testkonten; bleibt leer, wenn die API nicht in der Entwicklungsumgebung läuft.</summary>
    public ObservableCollection<DevAccount> TestAccounts { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInAsTestAccountCommand))]
    public partial DevAccount? TestAccount { get; set; }

    public bool HasTestAccounts => TestAccounts.Count > 0;

    /// <summary>
    /// Entwicklung: solange die API noch migriert oder das Beispiel-Spa einspielt (oder das scheiterte), steht hier der Stand,
    /// z. B. „Beispiel-Spa wird eingerichtet (seit 12 s)“. Sonst leer.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStartupNotice), nameof(StartupTitle))]
    public partial string? StartupNotice { get; private set; }

    public bool HasStartupNotice => StartupNotice is not null;

    private bool _signedIn;
    private bool _startupFailed;
    private bool _startupPending;

    /// <summary>Betriebsart, Einrichtungsstand, Empfangsgerät und Testkonten laden.</summary>
    public async Task<ApiResult<SystemStatus>> LoadAsync()
    {
        var modules = await api.GetAsync<SystemModules>("api/system/modules").ConfigureAwait(true);
        IsStandalone = modules.Value?.Standalone == true;
        IsDemo = modules.Value?.Demo == true;
        SignInPage = await _web.SignInPageAsync().ConfigureAwait(true);
        if (IsStandalone)
        {
            await RefreshSetupAsync().ConfigureAwait(true);
            if (Joining && JoinPoll > TimeSpan.Zero)
            {
                _ = WaitForSpaAsync();
            }
        }

        if (!IsDeviceRecovery)
        {
            await LoadQuickSwitchAsync().ConfigureAwait(true);
        }
        var status = await RefreshStartupAsync().ConfigureAwait(true);
        if (_startupPending && StartupPoll > TimeSpan.Zero)
        {
            _ = WaitForStartupAsync();
        }

        return status;
    }

    /// <summary>
    /// Startzustand der API lesen (nur in der Entwicklung relevant). Ist alles bereit, werden die Testkonten geladen; vorher wären sie
    /// leer, weil das Beispiel-Spa noch eingespielt wird. Auch bei bereitem Start kann ein Hinweis dastehen, z. B. abgelaufene
    /// Beispieldaten (T-091); die Testkonten laden dann trotzdem.
    /// </summary>
    public async Task<ApiResult<SystemStatus>> RefreshStartupAsync()
    {
        var result = await api.GetAsync<SystemStatus>("api/system/status").ConfigureAwait(true);
        var status = result.Value;
        var startup = status?.Environment == "Development" || IsDemo ? status?.Startup : null;
        _startupPending = startup is { Phase: not StartupPhase.Ready };
        StartupNotice = startup is null || startup is { Phase: StartupPhase.Ready, Text: StartupInfo.ReadyText } ? null : startup.Text;
        _startupFailed = startup?.Phase == StartupPhase.Failed;
        if (!_startupPending && !HasTestAccounts && !IsDeviceRecovery)
        {
            await LoadTestAccountsAsync().ConfigureAwait(true);
        }

        return result;
    }

    private async Task WaitForStartupAsync()
    {
        // Ein gescheitertes Einspielen ändert sich nicht mehr von selbst; die Anzeige bleibt, bis die API neu startet.
        while (!_signedIn && _startupPending && !_startupFailed)
        {
            await Task.Delay(StartupPoll).ConfigureAwait(true);
            await RefreshStartupAsync().ConfigureAwait(true);
        }
    }

    /// <summary>Einrichtungsstand neu lesen; beim Verbinden auch über „Neu prüfen“.</summary>
    [RelayCommand]
    public async Task RefreshSetupAsync()
    {
        var setup = (await api.GetAsync<StandaloneSetupState>("api/auth/standalone/setup").ConfigureAwait(true)).Value;
        SetupRequired = setup?.Required == true;
        Joining = setup?.Joining == true;
        JoinError = setup?.JoinError;
    }

    private async Task WaitForSpaAsync()
    {
        while (Joining)
        {
            await Task.Delay(JoinPoll).ConfigureAwait(true);
            await RefreshSetupAsync().ConfigureAwait(true);
        }
    }

    public async Task LoadTestAccountsAsync()
    {
        var result = await api.GetAsync<List<DevAccount>>("api/auth/dev/accounts").ConfigureAwait(true);
        foreach (var account in result.Value ?? [])
        {
            TestAccounts.Add(account);
        }

        // Inhaberin zuerst: beim Entwickeln und Ausprobieren sind damit alle Seiten samt Stammdaten erreichbar (Auftraggeber, 21.10.2026).
        TestAccount = TestAccounts.FirstOrDefault(a => a.Role == StaffRole.Owner) ?? TestAccounts.FirstOrDefault();
        OnPropertyChanged(nameof(HasTestAccounts));
        OnPropertyChanged(nameof(HasReceptionAccount));
        OnPropertyChanged(nameof(HasOwnerAccount));
    }

    private bool CanSignIn => Code.Count(char.IsLetterOrDigit) == 8;

    [RelayCommand(CanExecute = nameof(CanSignIn))]
    private async Task SignInAsync()
    {
        Error = null;
        var result = await api.SignInWithCodeAsync(Code).ConfigureAwait(true);
        await CompleteAsync(result.Status == System.Net.HttpStatusCode.Unauthorized ? result with { Error = $"{result.Error} {NewCodeHint}" } : result).ConfigureAwait(true);
    }

    private bool CanSignInWithPassword => UserName.Trim().Length > 0 && Password.Length > 0;

    [RelayCommand(CanExecute = nameof(CanSignInWithPassword))]
    private async Task SignInWithPasswordAsync()
    {
        Error = null;
        await CompleteAsync(await api.SignInWithPasswordAsync(UserName.Trim(), Password).ConfigureAwait(true)).ConfigureAwait(true);
    }

    private bool CanCompleteSetup => SpaName.Trim().Length > 0 && LocationName.Trim().Length > 0 && OwnerName.Trim().Length > 0
        && UserName.Trim().Length > 0 && Password.Length >= 8 && NewPasswordRepeat.Length > 0;

    /// <summary>
    /// „Spa einrichten“ ist in diesem Lauf gerade fertig geworden; die App öffnet danach einmal den Assistenten „Betrieb einrichten“ (ADR 0104).
    /// Nur im Speicher, nirgends gespeichert.
    /// </summary>
    public bool SetupJustCompleted { get; private set; }

    /// <summary>Einrichtung beim ersten Start; die Wiederholung des Passworts steht in <see cref="NewPasswordRepeat"/>.</summary>
    [RelayCommand(CanExecute = nameof(CanCompleteSetup))]
    private async Task CompleteSetupAsync()
    {
        Error = null;
        if (Password != NewPasswordRepeat)
        {
            Error = T(TextKeys.Keys.Login.Error.PasswordsDiffer);
            return;
        }

        var result = await api.CompleteStandaloneSetupAsync(new StandaloneSetup(SpaName.Trim(), Country.Code, LocationName.Trim(), OwnerName.Trim(),
            UserName.Trim(), Password)).ConfigureAwait(true);
        if (result.Ok)
        {
            SetupJustCompleted = true;
            SetupRequired = false;
            Password = NewPasswordRepeat = "";
        }

        await CompleteAsync(result).ConfigureAwait(true);
    }

    private bool CanChangePassword => NewPassword.Length >= 8 && NewPasswordRepeat.Length > 0;

    [RelayCommand(CanExecute = nameof(CanChangePassword))]
    private async Task ChangePasswordAsync()
    {
        Error = null;
        if (NewPassword != NewPasswordRepeat)
        {
            Error = T(TextKeys.Keys.Login.Error.NewPasswordsDiffer);
            return;
        }

        // Das bisherige Passwort ist das Startpasswort aus der Anmeldung eben.
        var result = await api.ChangePasswordAsync(Password, NewPassword).ConfigureAwait(true);
        if (!result.Ok || result.Value is null)
        {
            Error = result.Error ?? T(TextKeys.Keys.Login.Error.PasswordNotChanged);
            return;
        }

        ChangePasswordRequired = false;
        Password = "";
        _signedIn = true;
        await signedIn(result.Value).ConfigureAwait(true);
    }

    [RelayCommand(CanExecute = nameof(HasTestAccount))]
    private async Task SignInAsTestAccountAsync()
    {
        Error = null;
        await CompleteAsync(await api.SignInAsTestAccountAsync(TestAccount!.Email).ConfigureAwait(true)).ConfigureAwait(true);
    }

    private bool HasTestAccount => TestAccount is not null;

    /// <summary>Schnellanmeldung beim Entwickeln: die erste Rezeption bzw. die Inhaberin des Beispiel-Spas mit einem Klick.</summary>
    public bool HasReceptionAccount => TestAccountOf(StaffRole.Reception) is not null;

    public bool HasOwnerAccount => TestAccountOf(StaffRole.Owner) is not null;

    [RelayCommand]
    private Task SignInAsReceptionAsync() => SignInAsAsync(StaffRole.Reception);

    [RelayCommand]
    private Task SignInAsOwnerAsync() => SignInAsAsync(StaffRole.Owner);

    private DevAccount? TestAccountOf(StaffRole role) => TestAccounts.FirstOrDefault(a => a.Role == role);

    private async Task SignInAsAsync(StaffRole role)
    {
        if (TestAccountOf(role) is not { } account)
        {
            return;
        }

        TestAccount = account;
        Error = null;
        await CompleteAsync(await api.SignInAsTestAccountAsync(account.Email).ConfigureAwait(true)).ConfigureAwait(true);
    }

    private async Task CompleteAsync(ApiResult<CurrentUser> result)
    {
        if (!result.Ok || result.Value is null)
        {
            Error = result.Error ?? T(TextKeys.Keys.Login.Error.SignInFailed);
            return;
        }

        if (result.Value.Access is null)
        {
            Error = T(TextKeys.Keys.Login.Error.NoAccess);
            return;
        }

        if (result.Value.MustChangePassword)
        {
            ChangePasswordRequired = true;
            return;
        }

        _signedIn = true;
        await signedIn(result.Value).ConfigureAwait(true);
    }
}

/// <summary>Land zur Auswahl bei der Einrichtung.</summary>
public sealed record CountryChoice(string Code, string Label)
{
    public override string ToString() => Label;

    /// <summary>Österreich, Deutschland und Schweiz mit den Namen aus dem Katalog.</summary>
    internal static IReadOnlyList<CountryChoice> All(ITranslator text) =>
    [
        new("AT", text.Translate(TextKeys.Keys.Login.Setup.CountryAt)),
        new("DE", text.Translate(TextKeys.Keys.Login.Setup.CountryDe)),
        new("CH", text.Translate(TextKeys.Keys.Login.Setup.CountryCh)),
    ];
}
