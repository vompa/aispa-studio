using System.Collections.ObjectModel;
using System.ComponentModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Ein Schritt der Karte „Betrieb einrichten“: Titel, Hinweis, ob erledigt, und das Sprungziel in der Verwaltung.</summary>
public sealed record SetupStepItem(SetupStepDto Step, ITranslator? Texts = null)
{
    public string Title => Step.Title;

    public string Hint => Step.Hint;

    public bool IsDone => Step.Done;

    public bool IsOpen => !Step.Done;

    /// <summary>Name für den Screenreader: „Standort anlegen, erledigt“ bzw. „… , noch offen“.</summary>
    public string AccessibleName => $"{Step.Title}, {(Texts ?? Translations.German).Translate(Step.Done ? TextKeys.Keys.Company.SetupStep.Done : TextKeys.Keys.Company.SetupStep.Open)}";
}

/// <summary>Land des Unternehmenssitzes in der Auswahl: Kürzel für die API, Name für die Oberfläche.</summary>
public sealed record CountryOption(string Code, string Label)
{
    public static IReadOnlyList<CountryOption> For(ITranslator? translator = null)
    {
        var text = translator ?? Translations.German;
        return
        [
            new("AT", text.Translate(TextKeys.Keys.Company.Country.At)),
            new("DE", text.Translate(TextKeys.Keys.Company.Country.De)),
            new("CH", text.Translate(TextKeys.Keys.Company.Country.Ch)),
        ];
    }

    public override string ToString() => Label;
}

/// <summary>
/// Firmendaten des Spas (ADR 0052), die erste native Maske der Verwaltung (R05 Slice 93, Vorbild der übrigen): dieselben Felder, Prüfungen und Hilfetexte wie
/// <c>web/src/admin/CompanyTab.tsx</c>. Gespeichert wird alles gemeinsam (<c>PUT api/tenant</c>); leere Felder gehen als „keine Angabe“. Prüfen und Speichern
/// macht die API; hier wird nur der Pflichtname vorab geprüft, damit der Fehler am Feld steht.
/// </summary>
public sealed partial class CompanyViewModel : LocalizedViewModel, INativeArea
{
    /// <summary>Feldkennung aus „Jetzt ergänzen“ des Assistenten (<c>FieldMasks</c>).</summary>
    public const string WebsiteField = "company.website";

    /// <summary>Feldkennung der Adresse der Datenschutzerklärung.</summary>
    public const string PrivacyUrlField = "company.privacyUrl";

    /// <summary>Feldkennung des Namens, für den Fokus nach einem Fehler.</summary>
    public const string NameField = "name";

    /// <summary>Feldkennung der Websites, die den Kundenbereich einbetten dürfen.</summary>
    public const string EmbedField = "embed";

    private static readonly string[] Inputs =
    [
        nameof(Name), nameof(Country), nameof(LegalName), nameof(VatId), nameof(CompanyRegisterNumber), nameof(CompanyRegisterCourt), nameof(Street),
        nameof(PostalCode), nameof(City), nameof(Phone), nameof(Email), nameof(Website), nameof(PrivacyUrl), nameof(AccountHolder), nameof(Iban), nameof(Bic),
        nameof(BusinessPurpose), nameof(SupervisoryAuthority), nameof(ChamberAndRules), nameof(EmbedOrigins),
    ];

    private readonly IWorkstationApi _api;
    private TenantDto? _saved;
    private TenantInput? _savedInput;
    private string _savedEmbed = "";
    private string? _bookingUrl;
    private bool _applying;

    public CompanyViewModel(IWorkstationApi api, TimeZoneInfo zone, ToastState? toast = null, bool canManageRegisters = false, ITranslator? translator = null)
        : base(translator, nameof(Title), nameof(RegisterSetupState), nameof(EmbedCode))
    {
        Countries = CountryOption.For(Translator);
        Country = Countries[0];
        _api = api;
        Toast = toast ?? new ToastState(TimeProvider.System);
        History = new HistorySectionViewModel(api, "api/tenant/history", zone, T(TextKeys.Keys.Company.History.Tip), translator: Translator);
        HistorySections = [History];
        CanManageRegisters = canManageRegisters;
        Logo = new LogoFieldViewModel(api, null, canChange: true, Toast, Translator);
    }

    public string Title => T(TextKeys.Keys.Company.Title);

    /// <summary>Das Feld „Logo“ (ADR 0120): wirkt sofort und zählt nicht zu den ungespeicherten Änderungen. Wer die Firmendaten sieht, darf das Logo ändern (ManageOrganization wie der Bereich).</summary>
    public LogoFieldViewModel Logo { get; }

    /// <summary>Die Rückfragen des Fensters gelten auch für „Logo entfernen“.</summary>
    public override IConfirmDialogs? Dialogs
    {
        get => base.Dialogs;
        set
        {
            base.Dialogs = value;
            Logo.Dialogs = value;
        }
    }

    public IReadOnlyList<CountryOption> Countries { get; }

    /// <summary>Abschnitt „Verlauf“ (ADR 0082): wer die Firmendaten wann geändert hat.</summary>
    public HistorySectionViewModel History { get; }

    /// <summary>Was die Seitenleiste „Verlauf“ zeigt (ADR 0098: Der Verlauf ist eine Seitenleiste, kein Abschnitt am Ende des Formulars).</summary>
    public IReadOnlyList<HistorySectionViewModel> HistorySections { get; }

    /// <summary>Die Seitenleiste „Verlauf“ ist offen; beim Öffnen klappt der Abschnitt auf und lädt.</summary>
    [ObservableProperty]
    public partial bool IsHistoryOpen { get; set; }

    /// <summary>Die Firmendaten wurden gespeichert; die Leiste „KI und Hilfe“ bietet dann an, eine Frage zu wiederholen.</summary>
    public event Action? Saved;

    /// <summary>Ein Schritt der Karte „Betrieb einrichten“ wurde gewählt: die Verwaltung springt in die passende Maske (<c>Page</c> und <c>Tab</c> des Schritts).</summary>
    public event Action<SetupStepDto>? SetupStepRequested;

    /// <summary>„Assistent starten“ auf der Karte „Betrieb einrichten“ (ADR 0104): die Shell öffnet den Assistenten.</summary>
    public event Action? SetupWizardRequested;

    public event Action? RegisterWizardRequested;

    private bool CanManageRegisters { get; }
    private int _registerSetupRequest;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowRegisterSetup), nameof(ShowRegisterSetupButton), nameof(RegisterSetupState))]
    public partial PosSetupDto? RegisterSetup { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowRegisterSetup), nameof(ShowRegisterSetupButton))]
    public partial string? RegisterSetupError { get; private set; }

    public bool ShowRegisterSetup => RegisterSetup is not null || RegisterSetupError is not null;

    public bool ShowRegisterSetupButton => RegisterSetupError is null && RegisterSetup is { State: not FiscalReadinessState.Ready };

    public string RegisterSetupState => RegisterSetup?.State switch
    {
        FiscalReadinessState.Ready => T(TextKeys.Keys.Company.RegisterSetup.State.Ready),
        FiscalReadinessState.Practice => T(TextKeys.Keys.Company.RegisterSetup.State.Practice),
        FiscalReadinessState.NotReady => T(TextKeys.Keys.Company.RegisterSetup.State.NotReady),
        _ => T(TextKeys.Keys.Company.RegisterSetup.State.Unknown),
    };

    [RelayCommand]
    private void StartRegisterWizard()
    {
        if (CanManageRegisters && ShowRegisterSetupButton)
        {
            RegisterWizardRequested?.Invoke();
        }
    }

    [RelayCommand]
    internal async Task LoadRegisterSetupAsync()
    {
        if (!CanManageRegisters)
        {
            return;
        }

        var request = ++_registerSetupRequest;
        var setup = await _api.GetAsync<PosSetupDto>("api/pos/setup").ConfigureAwait(true);
        if (request != _registerSetupRequest)
        {
            return;
        }

        if (setup.Value is { } state)
        {
            RegisterSetup = state;
            RegisterSetupError = null;
        }
        else
        {
            RegisterSetupError = setup.Error ?? T(TextKeys.Keys.Company.RegisterSetup.Error.NotLoaded);
        }
    }

    /// <summary>Die Schritte der Ersteinrichtung mit ihrem Stand (<c>GET api/setup/progress</c>, ADR 0099); leer, wenn die API sie nicht lieferte.</summary>
    public ObservableCollection<SetupStepItem> SetupSteps { get; } = [];

    /// <summary>Die Karte steht oben auf der Maske, solange mindestens ein Schritt offen ist; danach verschwindet sie.</summary>
    [ObservableProperty]
    public partial bool ShowSetup { get; private set; }

    /// <summary>„2 von 5 Schritten erledigt“.</summary>
    [ObservableProperty]
    public partial string SetupSummary { get; private set; } = "";

    /// <summary>Anteil der erledigten Schritte von 0 bis 100 für den Fortschrittsbalken.</summary>
    [ObservableProperty]
    public partial double SetupPercent { get; private set; }

    [RelayCommand]
    private void StartSetupWizard() => SetupWizardRequested?.Invoke();

    [RelayCommand]
    private void OpenSetupStep(SetupStepItem? item)
    {
        if (item is not null)
        {
            SetupStepRequested?.Invoke(item.Step);
        }
    }

    /// <summary>Lädt den Stand der Ersteinrichtung; scheitert der Aufruf, bleibt die Karte beim letzten Stand (beim ersten Laden weg) und die Maske unberührt.</summary>
    public async Task LoadSetupAsync()
    {
        var progress = await _api.GetAsync<SetupProgressDto>(SetupWizardViewModel.ProgressPath).ConfigureAwait(true);
        if (progress.Value is not { } current)
        {
            return;
        }

        SetupSteps.Clear();
        foreach (var step in current.Steps)
        {
            SetupSteps.Add(new SetupStepItem(step, Translator));
        }

        var done = SetupSteps.Count(s => s.IsDone);
        ShowSetup = SetupSteps.Any(s => s.IsOpen);
        SetupSummary = T(TextKeys.Keys.Company.Setup.Summary, new { done, total = SetupSteps.Count });
        SetupPercent = SetupSteps.Count == 0 ? 0 : 100.0 * done / SetupSteps.Count;
    }

    [ObservableProperty]
    public partial bool IsLoaded { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoadError))]
    public partial string? LoadError { get; private set; }

    public bool HasLoadError => LoadError is not null;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool IsSaving { get; private set; }

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial CountryOption Country { get; set; }

    [ObservableProperty]
    public partial string LegalName { get; set; } = "";

    [ObservableProperty]
    public partial string VatId { get; set; } = "";

    [ObservableProperty]
    public partial string CompanyRegisterNumber { get; set; } = "";

    [ObservableProperty]
    public partial string CompanyRegisterCourt { get; set; } = "";

    [ObservableProperty]
    public partial string Street { get; set; } = "";

    [ObservableProperty]
    public partial string PostalCode { get; set; } = "";

    [ObservableProperty]
    public partial string City { get; set; } = "";

    [ObservableProperty]
    public partial string Phone { get; set; } = "";

    [ObservableProperty]
    public partial string Email { get; set; } = "";

    [ObservableProperty]
    public partial string Website { get; set; } = "";

    [ObservableProperty]
    public partial string PrivacyUrl { get; set; } = "";

    [ObservableProperty]
    public partial string AccountHolder { get; set; } = "";

    [ObservableProperty]
    public partial string Iban { get; set; } = "";

    [ObservableProperty]
    public partial string Bic { get; set; } = "";

    [ObservableProperty]
    public partial string BusinessPurpose { get; set; } = "";

    [ObservableProperty]
    public partial string SupervisoryAuthority { get; set; } = "";

    [ObservableProperty]
    public partial string ChamberAndRules { get; set; } = "";

    /// <summary>
    /// Websites, die den Kundenbereich einbetten dürfen (ADR 0080, Nachtrag), eine Adresse je Zeile; eigene Einstellung des Spas
    /// (<c>api/tenant/embedding</c>), im Web ein eigener Abschnitt unter den Firmendaten (<c>EmbedSection.tsx</c>).
    /// </summary>
    [ObservableProperty]
    public partial string EmbedOrigins { get; set; } = "";

    /// <summary>Der Code zum Einbetten des Kundenbereichs (iframe mit der Adresse, die die API nennt); leer, solange die Adresse fehlt.</summary>
    public string? EmbedCode => _bookingUrl is null
        ? null
        : T(TextKeys.Keys.Company.View.EmbedCode, new { bookingUrl = _bookingUrl });

    public bool HasEmbedCode => EmbedCode is not null;

    /// <summary>„Code kopiert.“ neben dem Knopf, bis die Maske neu geladen oder die Einbett-Eingabe geändert wird.</summary>
    [ObservableProperty]
    public partial string? EmbedStatus { get; set; }

    public void ConfirmEmbedCopied() => EmbedStatus = T(TextKeys.Keys.Company.Embed.Copied);

    /// <summary>Fehler am Feld der Websites (die API nennt Zeile und Grund).</summary>
    [ObservableProperty]
    public partial string? EmbedError { get; private set; }

    /// <summary>Fehler am Namensfeld (Pflichtfeld).</summary>
    [ObservableProperty]
    public partial string? NameError { get; private set; }

    /// <summary>Fehler der API beim Speichern (z. B. ungültige IBAN), über der Leiste.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    /// <summary>Die Bestätigung nach dem Speichern: der eine Toast der Shell.</summary>
    public ToastState Toast { get; }

    /// <summary>Das Feld, das den Fokus bekommen soll (<see cref="WebsiteField"/>, <see cref="NameField"/>); die Ansicht setzt ihn und leert die Angabe.</summary>
    [ObservableProperty]
    public partial string? FocusTarget { get; set; }

    public bool HasUnsavedChanges => _savedInput is not null && (!Equals(Input(), _savedInput) || EmbedOrigins != _savedEmbed);

    /// <summary>Lädt die Firmendaten, beim ersten Öffnen und über „Erneut laden“.</summary>
    [RelayCommand]
    public async Task LoadAsync()
    {
        LoadError = null;
        var result = await _api.GetAsync<TenantDto>("api/tenant").ConfigureAwait(true);
        if (result.Value is not { } tenant)
        {
            LoadError = result.Error ?? T(TextKeys.Keys.Company.Error.NotLoaded);
            return;
        }

        var embedding = await _api.GetAsync<EmbeddingSettings>("api/tenant/embedding").ConfigureAwait(true);
        if (embedding.Value is not { } settings)
        {
            LoadError = embedding.Error ?? T(TextKeys.Keys.Company.Error.NotLoaded);
            return;
        }

        Apply(tenant);
        ApplyEmbed(settings);
        await Task.WhenAll(LoadSetupAsync(), LoadRegisterSetupAsync(), Logo.LoadAsync()).ConfigureAwait(true);
        IsLoaded = true;
    }

    /// <summary>
    /// Beim Öffnen des Bereichs: die Firmendaten nur beim ersten Mal, damit Eingaben stehen bleiben; der Stand der Ersteinrichtung und der Kassa jedes Mal, weil sich die
    /// Schritte in anderen Bereichen erledigen (T-389).
    /// </summary>
    public Task EnsureLoadedAsync() => IsLoaded ? Task.WhenAll(LoadSetupAsync(), LoadRegisterSetupAsync()) : LoadAsync();

    private bool CanSave => !IsSaving;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync() => await SaveChangesAsync().ConfigureAwait(true);

    public async Task<bool> SaveChangesAsync()
    {
        if (IsSaving)
        {
            return false;
        }

        if (Name.Trim().Length == 0)
        {
            NameError = T(TextKeys.Keys.Company.Error.NameMissing);
            FocusTarget = NameField;
            return false;
        }

        NameError = null;
        Error = null;
        IsSaving = true;
        var result = await _api.PutAsync<TenantDto>("api/tenant", Input() with { Name = Name.Trim() }).ConfigureAwait(true);
        IsSaving = false;
        if (result.Value is not { } tenant)
        {
            Error = result.Error ?? T(TextKeys.Keys.Company.Error.NotSaved);
            return false;
        }

        Apply(tenant);
        if (EmbedOrigins != _savedEmbed)
        {
            var lines = EmbedOrigins.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
            var embedded = await _api.PutAsync<EmbeddingSettings>("api/tenant/embedding", new EmbeddingSettings(lines)).ConfigureAwait(true);
            if (embedded.Value is not { } settings)
            {
                EmbedError = embedded.Error ?? T(TextKeys.Keys.Company.Error.EmbedNotSaved);
                FocusTarget = EmbedField;
                return false;
            }

            ApplyEmbed(settings);
        }

        Toast.ShowSaved(T(TextKeys.Keys.Common.State.Saved));
        Saved?.Invoke();
        if (IsHistoryOpen && History.IsOpen)
        {
            await History.LoadAsync().ConfigureAwait(true);
        }

        return true;
    }

    [RelayCommand]
    public void Discard()
    {
        if (_saved is not null)
        {
            Apply(_saved);
        }

        _applying = true;
        EmbedOrigins = _savedEmbed;
        _applying = false;
        OnPropertyChanged(nameof(HasUnsavedChanges));
        NameError = null;
        EmbedError = null;
        Error = null;
    }

    [RelayCommand]
    private void CloseError() => Error = null;

    /// <summary>Schaltfläche „Verlauf“ im Kopf: öffnet oder schließt die Seitenleiste.</summary>
    [RelayCommand]
    private void ToggleHistory() => IsHistoryOpen = !IsHistoryOpen;

    partial void OnIsHistoryOpenChanged(bool value)
    {
        if (!value)
        {
            return;
        }

        // Der Abschnitt lädt beim Aufklappen; steht er von vorhin noch offen, lädt er hier neu, damit eigene Änderungen gleich dastehen.
        if (History.IsOpen)
        {
            _ = History.LoadAsync();
        }
        else
        {
            History.IsOpen = true;
        }
    }

    /// <summary>„Jetzt ergänzen“ des Assistenten: das Feld bekommt den Fokus, sobald die Maske steht.</summary>
    public void FocusField(string? field) => FocusTarget = field;

    /// <summary>Die Firmendaten haben nur einen Eintrag und keine Abschnitte; es zählt nur das Feld.</summary>
    public void Open(Guid? id, string? section, string? field) => FocusField(field);

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (_applying || e.PropertyName is not { } name || !Inputs.Contains(name))
        {
            return;
        }

        if (name == nameof(Name))
        {
            NameError = null;
        }
        else if (name == nameof(EmbedOrigins))
        {
            EmbedError = null;
            EmbedStatus = null;
        }

        OnPropertyChanged(nameof(HasUnsavedChanges));
    }

    private void Apply(TenantDto tenant)
    {
        _applying = true;
        _saved = tenant;
        var company = tenant.Company ?? CompanyProfile.Empty;
        Name = tenant.Name;
        Country = Countries.FirstOrDefault(c => c.Code == tenant.Country) ?? Countries[0];
        LegalName = company.LegalName ?? "";
        VatId = company.VatId ?? "";
        CompanyRegisterNumber = company.CompanyRegisterNumber ?? "";
        CompanyRegisterCourt = company.CompanyRegisterCourt ?? "";
        Street = company.Street ?? "";
        PostalCode = company.PostalCode ?? "";
        City = company.City ?? "";
        Phone = company.Phone ?? "";
        Email = company.Email ?? "";
        Website = company.Website ?? "";
        PrivacyUrl = company.PrivacyUrl ?? "";
        AccountHolder = company.AccountHolder ?? "";
        Iban = company.Iban ?? "";
        Bic = company.Bic ?? "";
        BusinessPurpose = company.BusinessPurpose ?? "";
        SupervisoryAuthority = company.SupervisoryAuthority ?? "";
        ChamberAndRules = company.ChamberAndRules ?? "";
        _savedInput = Input();
        _applying = false;
        OnPropertyChanged(nameof(HasUnsavedChanges));
    }

    private void ApplyEmbed(EmbeddingSettings settings)
    {
        EmbedStatus = null;
        _applying = true;
        _savedEmbed = string.Join('\n', settings.AllowedOrigins);
        EmbedOrigins = _savedEmbed;
        _applying = false;
        if (settings.BookingUrl is not null)
        {
            _bookingUrl = settings.BookingUrl;
            OnPropertyChanged(nameof(EmbedCode));
            OnPropertyChanged(nameof(HasEmbedCode));
        }

        OnPropertyChanged(nameof(HasUnsavedChanges));
    }

    /// <summary>Was gespeichert würde; leere Felder heißen „keine Angabe“ wie im Web (<c>e.target.value || null</c>).</summary>
    private TenantInput Input() => new(Name, Country.Code, new CompanyProfile(
        Value(LegalName), Value(Street), Value(PostalCode), Value(City), Value(Phone), Value(Email), Value(Website), Value(VatId), Value(CompanyRegisterNumber),
        Value(CompanyRegisterCourt), Value(AccountHolder), Value(Iban), Value(Bic), Value(BusinessPurpose), Value(SupervisoryAuthority), Value(ChamberAndRules), Value(PrivacyUrl)));

    private static string? Value(string text) => text.Length == 0 ? null : text;
}
