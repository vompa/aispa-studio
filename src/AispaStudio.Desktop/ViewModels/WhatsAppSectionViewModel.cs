using System.Collections.ObjectModel;
using System.ComponentModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Eine WhatsApp-Verbindung in der Liste (T-448): Stand der Prüfung und Schalter; „Prüfen“ und „Bearbeiten“ reicht sie an den Abschnitt weiter.</summary>
public sealed partial class WhatsAppRowViewModel : LocalizedViewModel
{
    private static readonly string[] AllTexts =
    [
        nameof(ProviderLabel), nameof(StateText), nameof(LastReceivedLine), nameof(SendProblem), nameof(RejectedProblem), nameof(CheckedLine), nameof(CheckText), nameof(SwitchName), nameof(CheckName), nameof(EditName), nameof(Summary),
    ];

    private readonly TimeZoneInfo _zone;
    private readonly Func<WhatsAppRowViewModel, bool, Task> _setEnabled;
    private bool _applying;

    public WhatsAppRowViewModel(WhatsAppAccountDto account, TimeZoneInfo zone, Func<WhatsAppRowViewModel, bool, Task> setEnabled, Func<WhatsAppRowViewModel, Task> check,
        Func<WhatsAppRowViewModel, Task> edit, ITranslator? translator = null)
        : base(translator, AllTexts)
    {
        _zone = zone;
        _setEnabled = setEnabled;
        Dto = account;
        CheckCommand = new AsyncRelayCommand(() => check(this), () => !IsChecking);
        EditCommand = new AsyncRelayCommand(() => edit(this));
        CloseNoticeCommand = new RelayCommand(() => Notify(null));
        SetSwitch(account.Enabled);
    }

    public WhatsAppAccountDto Dto { get; private set; }

    public Guid Id => Dto.Id;

    public string Name => Dto.Name;

    public string Number => FormatNumber(Dto.PhoneNumber);

    [ObservableProperty]
    public partial string Location { get; private set; } = "";

    public string ProviderLabel => T(Dto.Provider == WhatsAppProvider.Meta ? TextKeys.Keys.Intake.Whatsapp.Provider.Meta : TextKeys.Keys.Intake.Whatsapp.Provider.Twilio);

    /// <summary>Noch nicht geprüft oder geprüft und in Ordnung; einen Fehler zeigt <see cref="Problem"/>.</summary>
    public string? CheckedLine => Dto.LastCheckOk switch
    {
        null => T(TextKeys.Keys.Intake.Whatsapp.NotChecked),
        true when Dto.LastCheckedAt is { } at => T(TextKeys.Keys.Intake.Whatsapp.CheckedAt, new { time = Time(at) }),
        _ => null,
    };

    public bool HasCheckedLine => CheckedLine is not null;

    public string? Problem => Dto.LastCheckOk == false && Dto.LastError != Dto.LastSendError ? Dto.LastError : null;

    public bool HasProblem => !string.IsNullOrEmpty(Problem);

    public string LastReceivedLine => Dto.LastReceivedAt is { } at
        ? T(TextKeys.Keys.Intake.Whatsapp.LastReceived, new { time = Time(at) })
        : T(TextKeys.Keys.Intake.Whatsapp.NothingReceived);

    /// <summary>Der feste Satz des letzten Versands mit Zeitpunkt; denselben Satz der Prüfung zeigt <see cref="Problem"/> dann nicht.</summary>
    public string? SendProblem => Dto is { LastSendError: { } error, LastSendErrorAt: { } at }
        ? T(TextKeys.Keys.Intake.Whatsapp.SendError, new { time = Time(at), error })
        : null;

    public bool HasSendProblem => SendProblem is not null;

    /// <summary>Wie die Meldungen der API: Eine später angenommene Nachricht zeigt, dass der Weg wieder geht.</summary>
    public string? RejectedProblem => Dto.LastRejectedAt is { } rejected && !(Dto.LastReceivedAt >= rejected)
        ? T(Dto.Provider == WhatsAppProvider.Meta ? TextKeys.Keys.Intake.Whatsapp.RejectedMeta : TextKeys.Keys.Intake.Whatsapp.RejectedTwilio, new { time = Time(rejected) })
        : null;

    public bool HasRejectedProblem => RejectedProblem is not null;

    public bool IsStateOff => !Dto.Enabled;

    public bool IsStateFailed => Dto.Enabled && (Dto.LastCheckOk == false || Dto.LastSendError is not null || HasRejectedProblem);

    public bool IsStateWaiting => Dto.Enabled && !IsStateFailed && Dto.LastReceivedAt is null;

    public bool IsStateOk => Dto.Enabled && !IsStateFailed && !IsStateWaiting;

    public string StateText => T(IsStateOff ? TextKeys.Keys.Intake.State.Off
        : IsStateFailed ? TextKeys.Keys.Intake.State.Failed
        : IsStateWaiting ? TextKeys.Keys.Intake.State.NothingReceived
        : TextKeys.Keys.Intake.State.Ok);

    /// <summary>Meldung zu Schalter oder Prüfung dieser Karte.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotice))]
    public partial string? Notice { get; private set; }

    public bool HasNotice => Notice is not null;

    [ObservableProperty]
    public partial InfoBarSeverity NoticeSeverity { get; private set; }

    public IAsyncRelayCommand CheckCommand { get; }

    public IAsyncRelayCommand EditCommand { get; }

    public IRelayCommand CloseNoticeCommand { get; }

    [ObservableProperty]
    public partial bool IsCurrent { get; set; }

    /// <summary>Schalter „Beantworten“: eine Änderung der Person wirkt sofort.</summary>
    [ObservableProperty]
    public partial bool IsOn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CheckText), nameof(CheckName))]
    public partial bool IsChecking { get; set; }

    public string CheckText => T(IsChecking ? TextKeys.Keys.Intake.Whatsapp.Checking : TextKeys.Keys.Intake.Whatsapp.Check);

    public string SwitchName => T(TextKeys.Keys.Intake.Whatsapp.SwitchName, new { name = Name });

    public string CheckName => T(TextKeys.Keys.Intake.Whatsapp.CheckName, new { name = Name });

    public string EditName => T(TextKeys.Keys.Intake.Overview.EditName, new { name = Name });

    /// <summary>Name der Karte für den Screenreader.</summary>
    public string Summary => string.Join(", ", new[] { Number, Name, Location, ProviderLabel, StateText, LastReceivedLine, CheckedLine ?? Problem, SendProblem, RejectedProblem }.Where(p => !string.IsNullOrEmpty(p)));

    /// <summary>Die Nummer lesbar; was sich nicht deuten lässt, bleibt wie gespeichert.</summary>
    public static string FormatNumber(string number) => PhoneNumbers.Format(number) is { Length: > 0 } formatted ? formatted : number;

    public void Update(WhatsAppAccountDto account, string location)
    {
        Dto = account;
        Location = location;
        SetSwitch(account.Enabled);
        OnPropertyChanged(string.Empty);
    }

    private string Time(DateTimeOffset at) => $"{DisplayFormats.Current.Date(DayLayout.Local(at, _zone))}, {DisplayFormats.Time(DayLayout.Local(at, _zone))}";

    public void Notify(string? text, InfoBarSeverity severity = InfoBarSeverity.Error)
    {
        NoticeSeverity = severity;
        Notice = text;
    }

    /// <summary>Stellt den Schalter ohne Aufruf der API.</summary>
    public void SetSwitch(bool on)
    {
        _applying = true;
        IsOn = on;
        _applying = false;
    }

    partial void OnIsOnChanged(bool value)
    {
        if (!_applying)
        {
            _ = _setEnabled(this, value);
        }
    }

    partial void OnIsCheckingChanged(bool value) => CheckCommand?.NotifyCanExecuteChanged();
}

/// <summary>
/// Das Formular einer WhatsApp-Verbindung in der Seitenleiste. Zugangstoken und Geheimnisse werden nur geschrieben, nie angezeigt; leer heißt „unverändert“.
/// </summary>
public sealed partial class WhatsAppEditorViewModel : LocalizedViewModel
{
    public const string NameField = "WhatsAppNameField";

    private static readonly string[] Inputs =
    [
        nameof(Name), nameof(SelectedLocation), nameof(Provider), nameof(Number), nameof(PhoneNumberId), nameof(AccountSid), nameof(AccessToken), nameof(AppSecret),
    ];

    private WhatsAppAccountDto? _account;
    private string _saved = "";
    private bool _applying;

    public WhatsAppEditorViewModel(ITranslator? translator = null)
        : base(translator, nameof(TokenLabel), nameof(TokenPlaceholder), nameof(AppSecretPlaceholder))
    {
    }

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial IReadOnlyList<MailboxLocationOption> LocationOptions { get; private set; } = [];

    [ObservableProperty]
    public partial MailboxLocationOption? SelectedLocation { get; set; }

    [ObservableProperty]
    public partial WhatsAppProvider Provider { get; set; }

    [ObservableProperty]
    public partial string Number { get; set; } = "";

    [ObservableProperty]
    public partial string PhoneNumberId { get; set; } = "";

    [ObservableProperty]
    public partial string AccountSid { get; set; } = "";

    [ObservableProperty]
    public partial string AccessToken { get; set; } = "";

    [ObservableProperty]
    public partial string AppSecret { get; set; } = "";

    [ObservableProperty]
    public partial string? NameError { get; private set; }

    [ObservableProperty]
    public partial string? LocationError { get; private set; }

    [ObservableProperty]
    public partial string? NumberError { get; private set; }

    [ObservableProperty]
    public partial string? PhoneNumberIdError { get; private set; }

    [ObservableProperty]
    public partial string? AccountSidError { get; private set; }

    [ObservableProperty]
    public partial string? AccessTokenError { get; private set; }

    [ObservableProperty]
    public partial string? AppSecretError { get; private set; }

    [ObservableProperty]
    public partial string? FocusTarget { get; set; }

    // Ein Optionsfeld wird nur durch die Wahl eines anderen abgewählt; „false“ ändert deshalb nichts.
    public bool IsMeta
    {
        get => Provider == WhatsAppProvider.Meta;
        set
        {
            if (value)
            {
                Provider = WhatsAppProvider.Meta;
            }
        }
    }

    public bool IsTwilio
    {
        get => Provider == WhatsAppProvider.Twilio;
        set
        {
            if (value)
            {
                Provider = WhatsAppProvider.Twilio;
            }
        }
    }

    public string TokenLabel => T(IsMeta ? TextKeys.Keys.Intake.Whatsapp.Form.AccessToken : TextKeys.Keys.Intake.Whatsapp.Form.AuthToken);

    /// <summary>Wie die API: Pflicht, solange für diesen Anbieter keines gespeichert ist.</summary>
    public bool TokenRequired => !(Stored is { HasAccessToken: true });

    public bool AppSecretRequired => !(Stored is { HasAppSecret: true });

    public string TokenPlaceholder => TokenRequired ? "" : T(TextKeys.Keys.Intake.Whatsapp.Form.KeepSecret);

    public string AppSecretPlaceholder => AppSecretRequired ? "" : T(TextKeys.Keys.Intake.Whatsapp.Form.KeepSecret);

    /// <summary>Adresse und Prüfschlüssel gehören zum gespeicherten Anbieter; nach einem Wechsel gelten sie erst nach dem Speichern wieder.</summary>
    public bool ShowWebhook => Stored is not null;

    public string WebhookUrl => Stored?.WebhookUrl ?? "";

    /// <summary>Ohne öffentliche Adresse steht statt der Webhook-Adresse ein Satz.</summary>
    public bool ShowNoPublicAddress => Stored is { HasPublicAddress: false };

    public bool ShowWebhookUrl => Stored is { HasPublicAddress: true };

    public string VerifyToken => Stored?.VerifyToken ?? "";

    public bool ShowVerifyToken => IsMeta && VerifyToken.Length > 0;

    public bool HasUnsavedChanges => Signature() != _saved;

    private WhatsAppAccountDto? Stored => _account?.Provider == Provider ? _account : null;

    /// <summary>Setzt die Felder auf eine gespeicherte Verbindung oder, ohne, auf die leere Vorgabe.</summary>
    public void Apply(WhatsAppAccountDto? account, IReadOnlyList<LocationDto> locations)
    {
        _applying = true;
        _account = account;
        Name = account?.Name ?? "";
        LocationOptions = Options(account?.LocationId, locations);
        SelectedLocation = LocationOptions.First(o => o.Id == account?.LocationId);
        Provider = account?.Provider ?? WhatsAppProvider.Meta;
        Number = account is null ? "" : WhatsAppRowViewModel.FormatNumber(account.PhoneNumber);
        PhoneNumberId = account?.PhoneNumberId ?? "";
        AccountSid = account?.AccountSid ?? "";
        AccessToken = "";
        AppSecret = "";
        _applying = false;
        _saved = Signature();
        ShowFieldErrors(null);
        OnPropertyChanged(string.Empty);
    }

    /// <summary>Was gespeichert würde; nur die Felder des gewählten Anbieters, ein leeres Geheimnis heißt „unverändert“.</summary>
    public WhatsAppAccountInput Input() => new(
        Name.Trim(), SelectedLocation is { } location ? location.Id : _account?.LocationId, Provider, Number.Trim(), IsMeta ? PhoneNumberId.Trim() : null, IsMeta ? null : AccountSid.Trim(),
        Secret(AccessToken), IsMeta ? Secret(AppSecret) : null);

    /// <summary>Fehler der API am Feld; der Fokus geht ins erste davon (masken.md R8).</summary>
    public void ShowFieldErrors(IReadOnlyDictionary<string, string>? errors)
    {
        string? Of(string key) => errors?.GetValueOrDefault(key);

        NameError = Of("name");
        LocationError = Of("locationId");
        NumberError = Of("phoneNumber");
        PhoneNumberIdError = Of("phoneNumberId");
        AccountSidError = Of("accountSid");
        AccessTokenError = Of("accessToken");
        AppSecretError = Of("appSecret");
        FocusTarget = new (string? Error, string Field)[]
        {
            (NameError, NameField), (LocationError, "WhatsAppLocationField"), (NumberError, "WhatsAppNumberField"), (PhoneNumberIdError, "WhatsAppPhoneNumberIdField"),
            (AccountSidError, "WhatsAppAccountSidField"), (AccessTokenError, "WhatsAppTokenField"), (AppSecretError, "WhatsAppAppSecretField"),
        }.FirstOrDefault(e => e.Error is not null).Field;
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (_applying || e.PropertyName is not { } name || !Inputs.Contains(name))
        {
            return;
        }

        switch (name)
        {
            case nameof(Name): NameError = null; break;
            case nameof(SelectedLocation): LocationError = null; break;
            case nameof(Number): NumberError = null; break;
            case nameof(PhoneNumberId): PhoneNumberIdError = null; break;
            case nameof(AccountSid): AccountSidError = null; break;
            case nameof(AccessToken): AccessTokenError = null; break;
            case nameof(AppSecret): AppSecretError = null; break;
        }

        if (name == nameof(Provider))
        {
            // Ein eingetipptes Geheimnis gehört zum Anbieter.
            AccessToken = "";
            AppSecret = "";
            AccessTokenError = AppSecretError = PhoneNumberIdError = AccountSidError = null;
            OnPropertyChanged(string.Empty);
        }

        OnPropertyChanged(nameof(HasUnsavedChanges));
    }

    private static string? Secret(string value) => value.Trim().Length == 0 ? null : value.Trim();

    // Ein gespeicherter Standort, den die Liste nicht kennt, bleibt wählbar, damit Speichern ihn nicht still entfernt.
    private List<MailboxLocationOption> Options(Guid? saved, IReadOnlyList<LocationDto> locations)
    {
        List<MailboxLocationOption> options = [new(null, T(TextKeys.Keys.Intake.Location.All)), .. locations.Select(l => new MailboxLocationOption(l.Id, l.Name))];
        if (saved is { } id && options.All(o => o.Id != id))
        {
            options.Add(new(id, T(TextKeys.Keys.Intake.Location.Unknown)));
        }

        return options;
    }

    private string Signature() =>
        string.Join('\u001f', Name, SelectedLocation?.Id, Provider, Number, PhoneNumberId, AccountSid, AccessToken, AppSecret);
}

/// <summary>
/// Der Abschnitt „WhatsApp“ in „Postfach &amp; Nummern“ (T-448): die Verbindungen des Spas als Karten, das Formular in der Seitenleiste.
/// Vor dem Öffnen fragt er über <c>leave</c>, ob die Maske (auch ein offenes Postfach) verlassen werden darf.
/// </summary>
public sealed partial class WhatsAppSectionViewModel : LocalizedViewModel, IEditableArea
{
    private const string AccountsPath = "api/intake/whatsapp-accounts";

    private readonly IWorkstationApi _api;
    private readonly TimeZoneInfo _zone;
    private readonly TimeSpan _interval;
    private readonly Func<IConfirmDialogs?> _dialogs;
    private readonly Func<Task<bool>> _leave;
    private readonly ToastState _toast;

    // Nur an der Oberfläche wird das Zurücksetzen nachgestellt; ohne sie (Modelltests) gilt es sofort.
    private readonly SynchronizationContext? _ui = SynchronizationContext.Current as AvaloniaSynchronizationContext;
    private IReadOnlyList<LocationDto> _locations = [];
    // Zählt hoch, wenn die Maske verlassen wird; ein älteres Nachfragen endet dann.
    private int _visit;
    private bool _internal;

    public WhatsAppSectionViewModel(IWorkstationApi api, TimeZoneInfo zone, TimeSpan interval, Func<IConfirmDialogs?> dialogs, Func<Task<bool>> leave, ToastState toast,
        ITranslator? translator = null)
        : base(translator, nameof(Title), nameof(PanelTitle))
    {
        _api = api;
        _zone = zone;
        _interval = interval;
        _dialogs = dialogs;
        _leave = leave;
        _toast = toast;
        Editor = new WhatsAppEditorViewModel(Translator);
        Editor.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(WhatsAppEditorViewModel.HasUnsavedChanges))
            {
                OnPropertyChanged(nameof(HasUnsavedChanges));
            }
        };
        UrlCopy = new CopyFeedback(TimeProvider.System, Translator);
        TokenCopy = new CopyFeedback(TimeProvider.System, Translator);
    }

    /// <summary>Name der Maske in der Rückfrage beim Verlassen.</summary>
    public string Title => T(TextKeys.Keys.Intake.View.Title);

    public WhatsAppEditorViewModel Editor { get; }

    /// <summary>Kopiert über das Fenster; die Ansicht setzt es.</summary>
    public IContactActions? ContactActions { get; set; }

    public CopyFeedback UrlCopy { get; }

    public CopyFeedback TokenCopy { get; }

    /// <summary>Die Verbindungen des Spas, nach Bezeichnung.</summary>
    public ObservableCollection<WhatsAppRowViewModel> Rows { get; } = [];

    public bool HasRows => Rows.Count > 0;

    public bool ShowEmpty => IsLoaded && Rows.Count == 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmpty))]
    public partial bool IsLoaded { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoadError))]
    public partial string? LoadError { get; private set; }

    public bool HasLoadError => LoadError is not null;

    /// <summary>Die Verbindung der Seitenleiste; bei einer neuen keine.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAccount), nameof(PanelTitle), nameof(PanelSubtitle))]
    public partial WhatsAppRowViewModel? Current { get; private set; }

    public bool HasAccount => Current is not null;

    [ObservableProperty]
    public partial bool IsPanelOpen { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PanelTitle))]
    public partial bool IsAdding { get; private set; }

    public string PanelTitle => IsAdding ? T(TextKeys.Keys.Intake.Whatsapp.AddButton) : Current?.Name ?? "";

    public string PanelSubtitle => Current?.Number ?? "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    [NotifyCanExecuteChangedFor(nameof(AddCommand))]
    public partial bool IsSaving { get; private set; }

    /// <summary>Speichern oder Entfernen in der Seitenleiste ist gescheitert.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    public bool HasUnsavedChanges => IsPanelOpen && Editor.HasUnsavedChanges;

    private bool CanSave => !IsSaving;

    [RelayCommand]
    public async Task LoadAsync() => await LoadAsync(_locations).ConfigureAwait(true);

    /// <summary>Lädt die Liste; ein offenes Formular bleibt, wie es ist.</summary>
    public async Task LoadAsync(IReadOnlyList<LocationDto> locations)
    {
        _locations = locations;
        LoadError = null;
        var accounts = await _api.GetAsync<List<WhatsAppAccountDto>>(AccountsPath).ConfigureAwait(true);
        if (accounts.Value is not { } list)
        {
            LoadError = accounts.Error ?? T(TextKeys.Keys.Intake.Whatsapp.LoadError);
            return;
        }

        foreach (var gone in Rows.Where(r => list.All(a => a.Id != r.Id)).ToList())
        {
            if (gone == Current)
            {
                Close();
            }

            Rows.Remove(gone);
        }

        foreach (var account in list)
        {
            Put(account).Notify(null);
        }

        IsLoaded = true;
        Counted();
    }

    /// <summary>Beim Verlassen der Maske endet das Nachfragen nach einer Prüfung.</summary>
    public void StopWaiting() => _visit++;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task AddAsync()
    {
        if (!await _leave().ConfigureAwait(true))
        {
            return;
        }

        Show(null, adding: true);
        FocusName();
    }

    // Sonst läge der Fokus auf dem Fragezeichen der ersten Gruppe.
    private void FocusName()
    {
        Editor.FocusTarget = null;
        Editor.FocusTarget = WhatsAppEditorViewModel.NameField;
    }

    private async Task EditAsync(WhatsAppRowViewModel row)
    {
        if ((row == Current && IsPanelOpen) || IsSaving || !await _leave().ConfigureAwait(true))
        {
            return;
        }

        Show(Rows.FirstOrDefault(r => r.Id == row.Id), adding: false);
        FocusName();
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync() => await SaveChangesAsync().ConfigureAwait(true);

    public async Task<bool> SaveChangesAsync()
    {
        if (IsSaving || !IsPanelOpen)
        {
            return false;
        }

        Error = null;
        Editor.ShowFieldErrors(null);
        IsSaving = true;
        var result = Current is { } row
            ? await _api.PutAsync<WhatsAppAccountDto>($"{AccountsPath}/{row.Id}", Editor.Input()).ConfigureAwait(true)
            : await _api.PostAsync<WhatsAppAccountDto>(AccountsPath, Editor.Input()).ConfigureAwait(true);
        IsSaving = false;
        if (result.Value is not { } saved)
        {
            Error = result.Error ?? T(TextKeys.Keys.Intake.Whatsapp.SaveError);
            Editor.ShowFieldErrors(result.FieldErrors);
            return false;
        }

        // Die Leiste bleibt offen: Jetzt stehen Adresse und Prüfschlüssel zum Eintragen beim Anbieter da.
        Show(Put(saved), adding: false);
        _toast.ShowSaved(T(TextKeys.Keys.Common.State.Saved));
        return true;
    }

    [RelayCommand]
    public void Discard()
    {
        if (IsAdding)
        {
            Close();
        }
        else
        {
            Editor.Apply(Current?.Dto, _locations);
        }

        Error = null;
    }

    [RelayCommand]
    private async Task RemoveAsync()
    {
        if (Current is not { } row || _dialogs() is not { } dialogs)
        {
            return;
        }

        var answer = await dialogs.AskAsync(new ConfirmRequest(T(TextKeys.Keys.Intake.Whatsapp.RemoveTitle),
            T(TextKeys.Keys.Intake.Whatsapp.RemoveText, new { number = row.Number }), T(TextKeys.Keys.Common.Action.Remove),
            AlternativeText: row.IsOn ? T(TextKeys.Keys.Intake.Overview.SwitchOffInstead) : null)).ConfigureAwait(true);
        if (answer.Choice == ConfirmChoice.Alternative)
        {
            row.SetSwitch(false);
            await SetEnabledAsync(row, false).ConfigureAwait(true);
            return;
        }

        if (!answer.IsConfirmed)
        {
            return;
        }

        var result = await _api.DeleteAsync<object>($"{AccountsPath}/{row.Id}").ConfigureAwait(true);
        if (!result.Ok)
        {
            Error = result.Error ?? T(TextKeys.Keys.Intake.Whatsapp.RemoveError);
            return;
        }

        Close();
        Rows.Remove(row);
        Counted();
        _toast.Show(T(TextKeys.Keys.Intake.Whatsapp.Removed));
    }

    [RelayCommand]
    private static void OpenConnectHelp() => HelpContent.Open("stammdaten-whatsapp-verbinden");

    [RelayCommand]
    private static void OpenNoAddressHelp() => HelpContent.Open("stammdaten-whatsapp-verbinden", "nichts-kommt-an");

    [RelayCommand]
    private Task CopyUrlAsync() => UrlCopy.CopyAsync(ContactActions, Editor.WebhookUrl);

    [RelayCommand]
    private Task CopyTokenAsync() => TokenCopy.CopyAsync(ContactActions, Editor.VerifyToken);

    [RelayCommand]
    private void CloseError() => Error = null;

    public void Close() => Show(null, adding: false);

    /// <summary>Schalter „Beantworten“: wirkt sofort und lässt das Formular, wie es ist.</summary>
    private async Task SetEnabledAsync(WhatsAppRowViewModel row, bool enabled)
    {
        row.Notify(null);
        var result = await _api.PutAsync<WhatsAppAccountDto>($"{AccountsPath}/{row.Id}/enabled", new MailboxEnabledInput(enabled)).ConfigureAwait(true);
        if (result.Value is not { } saved)
        {
            row.SetSwitch(!enabled);
            row.Notify(result.Error ?? T(TextKeys.Keys.Intake.Whatsapp.SwitchError));
            return;
        }

        Put(saved);
    }

    /// <summary>Die Prüfung läuft über die Queue, deshalb wird nachgefragt, bis eine neue da ist.</summary>
    private async Task CheckAsync(WhatsAppRowViewModel row)
    {
        var before = row.Dto.LastCheckedAt;
        var visit = _visit;
        row.Notify(null);
        row.IsChecking = true;
        var started = await _api.PostAsync<object>($"{AccountsPath}/{row.Id}/check", null).ConfigureAwait(true);
        var done = !started.Ok;
        if (done)
        {
            row.Notify(started.Error ?? T(TextKeys.Keys.Intake.Whatsapp.CheckError));
        }

        for (var attempt = 0; !done && attempt < 30 && visit == _visit; attempt++)
        {
            await Task.Delay(_interval).ConfigureAwait(true);
            var current = await _api.GetAsync<List<WhatsAppAccountDto>>(AccountsPath).ConfigureAwait(true);
            if (current.Value?.FirstOrDefault(a => a.Id == row.Id) is not { } account || !Rows.Contains(row))
            {
                continue;
            }

            // Speichern leert das Ergebnis; nur eine neue Prüfzeit zählt.
            done = account.LastCheckedAt is { } at && at != before;
            Put(account);
        }

        if (!done && visit == _visit)
        {
            row.Notify(T(TextKeys.Keys.Intake.View.NotifyText4), InfoBarSeverity.Info);
        }

        row.IsChecking = false;
    }

    private WhatsAppRowViewModel Put(WhatsAppAccountDto account)
    {
        var row = Rows.FirstOrDefault(r => r.Id == account.Id);
        var renamed = row is not null && row.Name != account.Name;
        row ??= new WhatsAppRowViewModel(account, _zone, SetEnabledAsync, CheckAsync, EditAsync, Translator);
        row.Update(account, LocationName(account.LocationId));
        if (!Rows.Contains(row) || renamed)
        {
            var index = Rows.Count(r => r != row && StringComparer.CurrentCultureIgnoreCase.Compare(r.Name, row.Name) <= 0);
            if (renamed)
            {
                Rows.Move(Rows.IndexOf(row), index);
            }
            else
            {
                Rows.Insert(index, row);
            }
        }

        Counted();
        if (row == Current)
        {
            OnPropertyChanged(nameof(PanelTitle));
            OnPropertyChanged(nameof(PanelSubtitle));
        }

        return row;
    }

    private void Counted()
    {
        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(ShowEmpty));
    }

    private string LocationName(Guid? id) => id is null
        ? T(TextKeys.Keys.Intake.Location.All)
        : _locations.FirstOrDefault(l => l.Id == id)?.Name ?? T(TextKeys.Keys.Intake.Location.Unknown);

    private void Show(WhatsAppRowViewModel? row, bool adding)
    {
        Error = null;
        Editor.Apply(row?.Dto, _locations);
        IsAdding = adding;
        Current = row;
        SetPanelOpen(row is not null || adding);
        foreach (var item in Rows)
        {
            item.IsCurrent = item == row;
        }

        OnPropertyChanged(nameof(HasUnsavedChanges));
    }

    private void SetPanelOpen(bool open)
    {
        _internal = true;
        IsPanelOpen = open;
        _internal = false;
    }

    partial void OnIsPanelOpenChanged(bool value)
    {
        if (_internal || value)
        {
            return;
        }

        if (Editor.HasUnsavedChanges)
        {
            // Esc und Kreuz schließen die Leiste sofort; mit ungespeicherten Änderungen fragt die Seite erst und öffnet sie bis dahin wieder.
            if (_ui is null)
            {
                SetPanelOpen(true);
            }
            else
            {
                _ui.Post(_ => SetPanelOpen(true), null);
            }

            _ = CloseAskAsync();
            return;
        }

        Close();
    }

    private async Task CloseAskAsync()
    {
        // Ohne Oberfläche steht die Leiste hier schon wieder offen; mit ihr erst nach dem nachgestellten Zurücksetzen.
        await Task.Yield();
        if (await UnsavedChanges.ConfirmLeaveAsync(_dialogs(), this, Translator).ConfigureAwait(true))
        {
            Close();
        }
    }
}
