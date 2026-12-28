using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels.Pos;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Was die Maske der Behandlungen zum Auswählen braucht: Qualifikationen, Standorte mit Räumen und Geräten, Team und Lager. Material (Kosten je Behandlung)
/// gibt es nur mit dem Recht auf Berichte mit Beträgen, wie der Endpunkt es verlangt.
/// </summary>
public sealed record TreatmentCatalog(
    IReadOnlyList<QualificationDto> Qualifications,
    IReadOnlyList<LocationDto> Locations,
    IReadOnlyList<RoomDto> Rooms,
    IReadOnlyList<EquipmentDto> Equipment,
    IReadOnlyList<EmployeeDto> Employees,
    IReadOnlyList<StockItemDto> StockItems,
    bool ShowsMaterial = true);

/// <summary>Bereich der Behandlung in der Reiterschiene; höchstens vier (masken.md R15).</summary>
public sealed partial class TreatmentSection(string id, string labelKey, Action<string> select, ITranslator? translator = null)
    : LocalizedViewModel(translator, nameof(Label))
{
    public string Id => id;

    public string Label => T(labelKey);

    [ObservableProperty]
    public partial bool IsOn { get; set; }

    [RelayCommand]
    private void Select() => select(id);
}

/// <summary>
/// Eine Behandlung in der nativen Verwaltung (R05 Slice 94): dieselben Felder, Grenzen und Texte wie <c>web/src/admin/TreatmentsTab.tsx</c>, seit ADR 0098 in
/// drei Bereichen unter den Kennzahl-Kacheln (seit T-109 über jedem Bereich): Grunddaten und Preis (mit „Passt dazu“ und, aufklappbar, Preis je Standort, Preisen nach Zeit, Ausfallgebühr und
/// Anzahlung), Durchführung (Ablauf mit Vorbereitungsschritten, Material, Zum Termin bereitstellen) und Qualifikationen/Räume/Geräte. Der Verlauf steht in einer
/// Seitenleiste. Eine nicht mehr angebotene Behandlung lässt sich ansehen, aber nicht ändern; „Wieder anbieten“ holt sie zurück.
/// Anders als im Web speichert ein „Speichern“ alles gemeinsam: die Behandlung und danach jede geänderte Teil-Liste. Prüfen und Rechnen macht die API; hier
/// stehen nur die Pflichtfelder vorab am Feld und der Hinweis auf eine fehlende Qualifikation.
/// </summary>
public sealed partial class TreatmentEditorViewModel : LocalizedViewModel, IEditableArea
{
    public string PriceLabel => WithCurrency(TextKeys.Keys.Treatment.Editor.FormField4.Label);

    /// <summary>Recht, den Standort zu verwalten: nur dann zeigt die Materialzeile Preise.</summary>
    public bool ShowsCosts { get; init; } = true;

    public string UnitCostHeading => WithCurrency(TextKeys.Keys.Treatment.Editor.TextBlock21.Text);

    private string UnitCostPlaceholder => WithCurrency(TextKeys.Keys.Treatment.Editor.NumberField4.PlaceholderText);

    // Bei verschiedenen Währungen bleibt die Klammer leer und fällt weg.
    private string WithCurrency(string key) =>
        T(key, new { currency = Money.Symbol(CommonCurrency(_catalog.Locations)) }).Replace(" ()", "", StringComparison.Ordinal).Trim();

    public const string NameField = "name";
    public const string PriceField = "treatment.price";
    public const string DurationField = "treatment.duration";
    public const string QualificationsField = "qualifications";
    public const string RecommendedArticleField = "sales.article";

    /// <summary>Bis T-109 der Bereich „Übersicht“; die Kacheln stehen jetzt über jedem Bereich, als Sprungziel führt die Adresse in „Grunddaten und Preis“.</summary>
    public const string Overview = "uebersicht";

    // Die drei Bereiche der Schiene (masken.md R15, ADR 0098 mit Nachtrag vom 17.11.2026, T-109).
    public const string Basics = "grunddaten";
    public const string Execution = "durchfuehrung";
    public const string Resources = "ressourcen";

    /// <summary>Bis zum Nachtrag zu ADR 0098 ein eigener Bereich „Preise und Verkauf“; als Sprungziel gilt er weiter und führt in „Grunddaten und Preis“.</summary>
    public const string Offer = "preise-und-verkauf";

    // Gruppen in „Grunddaten und Preis“ und „Durchführung“. Bis ADR 0098 waren es eigene Reiter; die Namen bleiben als Sprungziel gültig.
    public const string Process = "ablauf";
    public const string Material = "material";
    public const string Provide = "bereitstellen";
    public const string Prices = "preise";
    public const string Sales = "verkauf";

    /// <summary>Mehr Vorschläge liest an der Rezeption niemand; die API lehnt mehr ab.</summary>
    public const int MaxRecommendedArticles = 5;

    private static readonly (string Id, string LabelKey)[] AllSections =
    [
        (Basics, TextKeys.Keys.Treatment.Section.Basics), (Execution, TextKeys.Keys.Treatment.Section.Execution), (Resources, TextKeys.Keys.Treatment.Section.Resources),
    ];

    private static readonly string[] Inputs =
    [
        nameof(Name), nameof(Duration), nameof(Price), nameof(Category), nameof(NoShowFeePercent), nameof(DepositPercent), nameof(GuestHint),
        nameof(CheckAnamnesis), nameof(PreparationMinutes), nameof(FollowUpMinutes), nameof(HandsOnMinutes), nameof(ProcessingMinutes),
    ];

    private readonly IWorkstationApi _api;
    private readonly TreatmentCatalog _catalog;
    private readonly TimeZoneInfo _zone;
    private readonly IReadOnlyList<Choice> _stock;
    private readonly IReadOnlyList<Choice> _ruleLocations;
    private TreatmentDto? _saved;
    private List<TreatmentPriceRuleDto> _savedRules = [];
    private List<PreparationStepDto> _savedSteps = [];
    private List<MaterialLine> _savedMaterials = [];
    private List<TreatmentExtraDto> _savedExtras = [];
    private List<Guid> _savedRecommended = [];
    private List<ArticleDto> _articles = [];
    private string _treatmentState = "";
    private string _rulesState = "";
    private string _stepsState = "";
    private string _materialsState = "";
    private string _extrasState = "";
    private string _recommendedState = "";
    private bool _applying;

    /// <summary>Der Hinweis auf die fehlende Qualifikation wurde gezeigt; das nächste Speichern speichert ohne.</summary>
    private bool _qualificationNoticed;

    public TreatmentEditorViewModel(IWorkstationApi api, TreatmentCatalog catalog, TreatmentDto? treatment, TimeZoneInfo zone, ToastState toast, ITranslator? translator = null)
        : base(translator, nameof(Title), nameof(PriceLabel), nameof(UnitCostHeading))
    {
        _api = api;
        Toast = toast;
        PosSettings = new TreatmentPosSettingsViewModel(api, Changed, Translator);
        _catalog = catalog;
        _zone = zone;
        _stock = [new Choice(null, T(TextKeys.Keys.Treatment.Editor.ChoiceLabel)), .. catalog.StockItems.Select(s => new Choice(s.Id, s.Name))];
        _ruleLocations = [new Choice(null, T(TextKeys.Keys.Treatment.Editor.ChoiceLabel2)), .. catalog.Locations.Select(l => new Choice(l.Id, l.Name))];
        Apply(treatment);
        ApplyLists([], [], [], []);
        ApplyRecommended([]);
        MoreOpen = NoShowFeePercent is not null || DepositPercent is not null || LocationPrices.Any(p => p.Price is not null);

        SelectSection(Basics);

        // Eine neue Behandlung hat keine Teil-Listen; eine gespeicherte lädt sie (LoadAsync).
        IsLoaded = treatment is null;
    }

    /// <summary>Steuersatz und Erlöskonto an der Kassa (T-373). Die Maske gibt es nur mit dem Recht auf den Katalog (ManageCatalog).</summary>
    public TreatmentPosSettingsViewModel PosSettings { get; }

    /// <summary>Id der gespeicherten Behandlung; leer für eine neue.</summary>
    public Guid? Id => _saved?.Id;

    public bool IsNew => _saved is null;

    /// <summary>Die Behandlung wird nicht mehr angeboten: die Karte zeigt sie nur noch, „Wieder anbieten“ holt sie zurück.</summary>
    public bool IsInactive => _saved?.IsActive == false;

    /// <summary>„Nicht mehr anbieten“ im Menü „⋯“ gibt es nur für eine gespeicherte, angebotene Behandlung.</summary>
    public bool CanDeactivate => !IsNew && !IsInactive;

    /// <summary>Speichern und Verwerfen gibt es, solange die Behandlung angeboten wird.</summary>
    public bool CanEdit => !IsInactive;

    /// <summary>Das Menü „⋯“ der Karte: das Modell der Liste setzt, was „Nicht mehr anbieten“ und „Wieder anbieten“ tun (Rückfrage, API, Liste).</summary>
    public Action? DeactivateAction { get; init; }

    public Action? ReactivateAction { get; init; }

    /// <summary>Läuft nach dem erfolgreichen Speichern, bevor die Karte „Gespeichert“ meldet: die Liste lädt neu.</summary>
    public Func<TreatmentEditorViewModel, Task>? AfterSaveAsync { get; init; }

    [RelayCommand(CanExecute = nameof(CanDeactivate))]
    private void Deactivate() => DeactivateAction?.Invoke();

    [RelayCommand]
    private void Reactivate() => ReactivateAction?.Invoke();

    /// <summary>Name in der Rückfrage und Überschrift: wie gespeichert, für eine neue „Neue Behandlung“.</summary>
    public string Title => _saved?.Name ?? T(TextKeys.Keys.Treatment.Editor.Title);

    /// <summary>Mehrere Standorte: dann gibt es Preise je Standort und die Standort-Auswahl der Preisregeln.</summary>
    public bool HasSeveralLocations => _catalog.Locations.Count > 1;

    [ObservableProperty]
    public partial IReadOnlyList<TreatmentSection> Sections { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsBasics), nameof(ShowsExecution), nameof(ShowsResources))]
    public partial string SelectedSection { get; private set; } = Basics;

    /// <summary>Die Kacheln stehen über jedem Bereich (T-109); eine neue Behandlung hat keine, sie hätten nichts zu zeigen.</summary>
    public bool ShowsOverview => !IsNew;

    public bool ShowsBasics => SelectedSection == Basics;

    public bool ShowsExecution => SelectedSection == Execution;

    public bool ShowsResources => SelectedSection == Resources;

    /// <summary>Gruppe „Material je Termin“: nur mit dem Recht auf Berichte mit Beträgen und erst für eine gespeicherte Behandlung.</summary>
    public bool HasMaterial => _catalog.ShowsMaterial && !IsNew;

    /// <summary>
    /// Die Gruppe im gewählten Bereich, zu der ein Sprung oder ein Fehler führt (<see cref="Process"/>, <see cref="Material"/>, <see cref="Provide"/>,
    /// <see cref="Prices"/>, <see cref="Sales"/>); die Ansicht rollt dorthin, setzt den Fokus in ihr erstes Feld und leert die Angabe.
    /// </summary>
    [ObservableProperty]
    public partial string? GroupTarget { get; set; }

    /// <summary>
    /// Kennzahl-Kacheln der Übersicht (Preis, Dauer, Dürfen behandeln, Räume), aus den Daten der Karte; ein Klick springt in den Bereich, zu dem die Zahl gehört. Bei einem Sprung
    /// ändert sich nichts an den Daten.
    /// </summary>
    [ObservableProperty]
    public partial IReadOnlyList<OverviewTile> Tiles { get; private set; } = [];

    /// <summary>
    /// „Weitere Angaben“ in „Grunddaten und Preis“ (Preis je Standort, Preise nach Wochentag und Uhrzeit, Ausfallgebühr, Anzahlung): zu, solange alle leer sind
    /// (masken.md R2); ein Sprung zu einer dieser Angaben öffnet sie.
    /// </summary>
    [ObservableProperty]
    public partial bool MoreOpen { get; set; }

    /// <summary>Die Teil-Listen (Preisregeln, Vorbereitung, Material, Bereitstellen) sind geladen; eine neue Behandlung hat keine.</summary>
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
    public partial decimal? Duration { get; set; }

    [ObservableProperty]
    public partial decimal? Price { get; set; }

    [ObservableProperty]
    public partial string Category { get; set; } = "";

    /// <summary>Eigene Ausfallgebühr in Prozent; leer heißt Regel des Standorts.</summary>
    [ObservableProperty]
    public partial decimal? NoShowFeePercent { get; set; }

    /// <summary>Eigene Anzahlung in Prozent; leer heißt Regel des Standorts.</summary>
    [ObservableProperty]
    public partial decimal? DepositPercent { get; set; }

    [ObservableProperty]
    public partial string GuestHint { get; set; } = "";

    [ObservableProperty]
    public partial bool CheckAnamnesis { get; set; }

    [ObservableProperty]
    public partial decimal? PreparationMinutes { get; set; }

    [ObservableProperty]
    public partial decimal? FollowUpMinutes { get; set; }

    [ObservableProperty]
    public partial decimal? HandsOnMinutes { get; set; }

    [ObservableProperty]
    public partial decimal? ProcessingMinutes { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<CheckOption> Qualifications { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<LocationResourceGroup> LocationGroups { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<LocationPriceRow> LocationPrices { get; private set; } = [];

    public ObservableCollection<PriceRuleRow> PriceRules { get; } = [];

    public ObservableCollection<PreparationStepRow> PreparationSteps { get; } = [];

    public ObservableCollection<MaterialRow> Materials { get; } = [];

    public ObservableCollection<ExtraRow> Extras { get; } = [];

    /// <summary>„Passt dazu“ (Slice 115): Verkaufsartikel, die Kassa und Termin-Panel zu dieser Behandlung vorschlagen, in ihrer Reihenfolge.</summary>
    public ObservableCollection<RecommendedArticleRow> RecommendedArticles { get; } = [];

    /// <summary>Aktive Kassa-Artikel, die noch nicht in „Passt dazu“ stehen.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ArticleDto> ArticleChoices { get; private set; } = [];

    [ObservableProperty]
    public partial ArticleDto? ArticleToAdd { get; set; }

    /// <summary>Fehler am Feld „Artikel wählen“ (masken.md, R8); verschwindet mit der nächsten Wahl.</summary>
    [ObservableProperty]
    public partial string? ArticleToAddError { get; private set; }

    partial void OnArticleToAddChanged(ArticleDto? value) => ArticleToAddError = null;

    /// <summary>Die Kassa-Artikel wurden nicht geladen: „Passt dazu“ lässt sich dann nicht ändern.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddRecommendedArticleCommand))]
    public partial bool HasSalesLoadError { get; private set; }

    private bool CanAddRecommendedArticle => !HasSalesLoadError && RecommendedArticles.Count < MaxRecommendedArticles;

    [RelayCommand(CanExecute = nameof(CanAddRecommendedArticle))]
    private void AddRecommendedArticle()
    {
        if (ArticleToAdd is not { } article)
        {
            ArticleToAddError = T(TextKeys.Keys.Treatment.Editor.ArticleToAddError);
            FocusTarget = RecommendedArticleField;
            return;
        }

        if (RecommendedArticles.Any(r => r.Id == article.Id))
        {
            return;
        }

        RecommendedArticles.Add(new RecommendedArticleRow(article.Id, article.Name, Changed, Remove));
        ArticleToAdd = null;
        RecommendedChanged();
    }

    /// <summary>„Wer kann das?“: Personen mit allen gewählten Qualifikationen (dieselbe Regel, nach der der Kalender sie anbietet, <see cref="TreatmentFits.Suits"/>).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNobody))]
    public partial IReadOnlyList<PersonEntry> WhoCanDo { get; private set; } = [];

    public bool HasNobody => WhoCanDo.Count == 0;

    /// <summary>„Verlauf“ (ADR 0082) in der Seitenleiste (ADR 0098); erst für eine gespeicherte Behandlung.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHistory), nameof(HistorySections))]
    [NotifyCanExecuteChangedFor(nameof(ToggleHistoryCommand))]
    public partial HistorySectionViewModel? History { get; private set; }

    public bool HasHistory => History is not null;

    /// <summary>Was die Seitenleiste „Verlauf“ zeigt: den einen Verlauf der Behandlung.</summary>
    public IReadOnlyList<HistorySectionViewModel> HistorySections => History is { } history ? [history] : [];

    /// <summary>Die Seitenleiste „Verlauf“ ist offen; die Schaltfläche im Kopf der Karte schaltet um, Esc und das Kreuz schließen.</summary>
    [ObservableProperty]
    public partial bool IsHistoryOpen { get; set; }

    [RelayCommand(CanExecute = nameof(HasHistory))]
    private void ToggleHistory() => IsHistoryOpen = !IsHistoryOpen;

    /// <summary>In der Leiste ist der Verlauf aufgeklappt und bei jedem Öffnen frisch geladen.</summary>
    partial void OnIsHistoryOpenChanged(bool value)
    {
        if (!value || History is not { } history)
        {
            return;
        }

        if (history.IsOpen)
        {
            _ = history.LoadAsync();
        }
        else
        {
            history.IsOpen = true;
        }
    }

    [ObservableProperty]
    public partial string? NameError { get; private set; }

    [ObservableProperty]
    public partial string? PriceError { get; private set; }

    /// <summary>Hinweis am Feld „Nötige Qualifikationen“, wenn keine gewählt ist; ein zweites „Speichern“ speichert ohne.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasQualificationNotice))]
    public partial string? QualificationNotice { get; private set; }

    public bool HasQualificationNotice => QualificationNotice is not null;

    /// <summary>Fehler der API beim Speichern, über der Leiste.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    /// <summary>Die Bestätigung nach dem Speichern: der eine Toast der Shell.</summary>
    public ToastState Toast { get; }

    /// <summary>Das Feld, das den Fokus bekommen soll; die Ansicht setzt ihn und leert die Angabe.</summary>
    [ObservableProperty]
    public partial string? FocusTarget { get; set; }

    /// <summary>Eine Person aus „Wer kann das?“ soll im Bereich Team geöffnet werden.</summary>
    public event Action<Guid>? PersonRequested;

    // Die Grunddaten zählen auch, wenn eine Teil-Liste nicht geladen wurde; die Teil-Listen erst, wenn sie da sind.
    public bool HasUnsavedChanges =>
        TreatmentState() != _treatmentState || PosSettings.IsDirty || (IsLoaded && (RulesState() != _rulesState || StepsState() != _stepsState
            || MaterialsState() != _materialsState || ExtrasState() != _extrasState || RecommendedState() != _recommendedState));

    /// <summary>Lädt Preisregeln, Vorbereitung, Material und Bereitstellen der gespeicherten Behandlung.</summary>
    [RelayCommand]
    public async Task LoadAsync()
    {
        // Steuersatz und Erlöskonto laden für sich: ihr Fehler hält die Teil-Listen nicht auf, und auch eine neue Behandlung braucht die Erlöskonten.
        if (!PosSettings.IsLoaded)
        {
            await PosSettings.LoadAsync(Id).ConfigureAwait(true);
        }

        if (_saved is not { } treatment)
        {
            return;
        }

        LoadError = null;
        var id = treatment.Id;
        var rules = await _api.GetAsync<List<TreatmentPriceRuleDto>>($"api/treatments/{id}/price-rules").ConfigureAwait(true);
        var steps = await _api.GetAsync<List<PreparationStepDto>>($"api/reports/treatments/{id}/preparation").ConfigureAwait(true);
        var materials = _catalog.ShowsMaterial
            ? await _api.GetAsync<List<MaterialLine>>($"api/costs/treatments/{id}/materials").ConfigureAwait(true)
            : new ApiResult<List<MaterialLine>>([], null, System.Net.HttpStatusCode.OK);
        var extras = await _api.GetAsync<List<TreatmentExtraDto>>($"api/treatments/{id}/extras").ConfigureAwait(true);
        if (rules.Value is null || steps.Value is null || materials.Value is null || extras.Value is null)
        {
            LoadError = rules.Error ?? steps.Error ?? materials.Error ?? extras.Error ?? T(TextKeys.Keys.Treatment.Editor.LoadError);
            return;
        }

        ApplyLists(rules.Value, steps.Value, materials.Value, extras.Value);
        await LoadRecommendedAsync(id).ConfigureAwait(true);
        MoreOpen |= PriceRules.Count > 0;
        IsLoaded = true;
        RefreshTiles();
        OnPropertyChanged(nameof(HasUnsavedChanges));
    }

    /// <summary>„Erneut laden“ der Warnung unter „Passt dazu“: holt die Zuordnung und die Kassa-Artikel noch einmal.</summary>
    [RelayCommand]
    public async Task ReloadSalesAsync()
    {
        if (_saved is { } treatment)
        {
            await LoadRecommendedAsync(treatment.Id).ConfigureAwait(true);
            OnPropertyChanged(nameof(HasUnsavedChanges));
        }
    }

    /// <summary>„Passt dazu“ und die Kassa-Artikel; ohne sie bleibt die Liste leer und unverändert, der Rest der Behandlung lässt sich trotzdem bearbeiten.</summary>
    private async Task LoadRecommendedAsync(Guid id)
    {
        var recommended = await _api.GetAsync<List<Guid>>($"api/treatments/{id}/recommended-articles").ConfigureAwait(true);
        var articles = await _api.GetAsync<List<ArticleDto>>("api/pos/articles").ConfigureAwait(true);
        HasSalesLoadError = recommended.Value is null || articles.Value is null;
        // Ohne gespeicherte Liste bietet die Maske nichts an: ein Hinzufügen würde die Zuordnung beim Speichern überschreiben.
        _articles = HasSalesLoadError ? [] : articles.Value!;
        ApplyRecommended(HasSalesLoadError ? [] : recommended.Value!);
    }

    /// <summary>
    /// Wählt einen Bereich oder eine Gruppe darin (die Abschnittsnamen von vor ADR 0098 und der Bereich „Preise und Verkauf“ bleiben gültig): „material“ öffnet „Durchführung“
    /// bei der Gruppe Material, „preise“ „Grunddaten und Preis“ bei den aufgeklappten Preisen. Einen Bereich, den es für eine neue Behandlung nicht gibt, ersetzt „Grunddaten“;
    /// eine Gruppe, die es nicht gibt, der Anfang ihres Bereichs.
    /// </summary>
    public void SelectSection(string? section)
    {
        var area = AreaOf(section);
        SelectedSection = Sections.FirstOrDefault(s => s.Id == area)?.Id ?? Basics;
        foreach (var s in Sections)
        {
            s.IsOn = s.Id == SelectedSection;
        }

        var group = SelectedSection == area && area != section && HasGroup(section) ? section : null;
        if (group == Prices)
        {
            // Vor dem Sprungziel: die Ansicht rollt zur Gruppe, sobald sie es hört, und braucht sie dann sichtbar.
            MoreOpen = true;
        }

        GroupTarget = group;
        RefreshTiles();
    }

    private static string? AreaOf(string? section) => section switch
    {
        Process or Material or Provide => Execution,
        Prices or Sales or Offer or Overview => Basics,
        _ => section,
    };

    private bool HasGroup(string? group) => group switch
    {
        Process or Prices => true,
        Material => HasMaterial,
        Provide or Sales => !IsNew,
        _ => false,
    };

    /// <summary>Sprung an ein Feld: wählt dessen Abschnitt und setzt den Fokus, sobald die Maske steht.</summary>
    public void FocusField(string? field)
    {
        if (field is PriceField or DurationField or NameField)
        {
            SelectSection(Basics);
        }

        FocusTarget = field;
    }

    private bool CanSave => !IsSaving;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync() => await SaveChangesAsync().ConfigureAwait(true);

    public async Task<bool> SaveChangesAsync()
    {
        if (IsSaving || !Check())
        {
            return false;
        }

        Error = null;
        IsSaving = true;
        try
        {
            var wasNew = IsNew;
            if (wasNew || TreatmentState() != _treatmentState)
            {
                var result = wasNew
                    ? await _api.PostAsync<TreatmentDto>("api/treatments", Input()).ConfigureAwait(true)
                    : await _api.PutAsync<TreatmentDto>($"api/treatments/{_saved!.Id}", Input()).ConfigureAwait(true);
                if (result.Value is not { } saved)
                {
                    Error = result.Error ?? T(TextKeys.Keys.Treatment.Editor.Error);
                    return false;
                }

                Apply(saved);
            }

            // Nicht geladene Teil-Listen werden nicht gespeichert, sonst ersetzten leere Listen die gespeicherten.
            if (!wasNew && IsLoaded && !await SaveListsAsync(_saved!.Id).ConfigureAwait(true))
            {
                return false;
            }

            if (PosSettings.IsDirty && !await SavePosSettingsAsync(wasNew).ConfigureAwait(true))
            {
                return false;
            }

            if (AfterSaveAsync is { } after)
            {
                await after(this).ConfigureAwait(true);
            }

            Toast.ShowSaved(T(TextKeys.Keys.Common.State.Saved));
            if (IsHistoryOpen && History is not null)
            {
                await History.LoadAsync().ConfigureAwait(true);
            }

            return true;
        }
        finally
        {
            IsSaving = false;
            OnPropertyChanged(nameof(HasUnsavedChanges));
            RefreshTiles();
        }
    }

    [RelayCommand]
    public void Discard()
    {
        Apply(_saved);
        ApplyLists(_savedRules, _savedSteps, _savedMaterials, _savedExtras);
        ApplyRecommended(_savedRecommended);
        PosSettings.Discard();
        NameError = null;
        PriceError = null;
        QualificationNotice = null;
        Error = null;
        OnPropertyChanged(nameof(HasUnsavedChanges));
    }

    [RelayCommand]
    private void CloseError() => Error = null;

    [RelayCommand]
    private void AddPriceRule()
    {
        var rule = new TreatmentPriceRuleDto("", [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday],
            new TimeOnly(9, 0), new TimeOnly(12, 0), Price ?? 0);
        PriceRules.Add(new PriceRuleRow(rule, _ruleLocations, Changed, Remove, Translator) { PriceLabel = PriceLabel });
        Changed();
    }

    [RelayCommand]
    private void AddStep()
    {
        PreparationSteps.Add(new PreparationStepRow(new PreparationStepDto(Guid.Empty, "", null), _stock, Changed, Remove, Translator));
        Changed();
    }

    [RelayCommand]
    private void AddMaterial()
    {
        Materials.Add(new MaterialRow(new MaterialLine("", 1, "Stück", 0), MaterialChoices(), _catalog.StockItems, CommonCurrency(_catalog.Locations), Changed, Remove, ShowsCosts) { UnitCostPlaceholder = UnitCostPlaceholder });
        Changed();
    }

    [RelayCommand]
    private void AddExtra()
    {
        Extras.Add(new ExtraRow(new TreatmentExtraDto(Guid.Empty, "", ExtraTiming.OnArrival, null, null, null, null, 0), ExtraChoices(), Changed, Remove, Translator));
        Changed();
    }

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
        else if (name == nameof(Price))
        {
            PriceError = null;
        }

        Changed();
    }

    /// <summary>Pflichtfelder und der Hinweis auf die fehlende Qualifikation vor dem Speichern; die übrigen Regeln prüft die API.</summary>
    private bool Check()
    {
        if (Name.Trim().Length == 0)
        {
            NameError = T(TextKeys.Keys.Treatment.Editor.NameError);
            SelectSection(Basics);
            FocusTarget = NameField;
            return false;
        }

        if (Price is null)
        {
            PriceError = T(TextKeys.Keys.Treatment.Editor.PriceError, new { example = Money.Input(89m) });
            SelectSection(Basics);
            FocusTarget = PriceField;
            return false;
        }

        if (!Qualifications.Any(q => q.IsChecked) && (IsNew || _saved!.RequiredQualificationIds.Count > 0) && !_qualificationNoticed)
        {
            QualificationNotice =
                T(TextKeys.Keys.Treatment.Editor.QualificationNotice);
            _qualificationNoticed = true;
            SelectSection(Resources);
            FocusTarget = QualificationsField;
            return false;
        }

        if (PriceRules.Any(r => !r.IsComplete))
        {
            Error = T(TextKeys.Keys.Treatment.Editor.Error2);
            SelectSection(Prices);
            return false;
        }

        return true;
    }

    /// <summary>Speichert jede geänderte Teil-Liste; beim ersten Fehler bleibt der Rest ungespeichert und die Maske offen.</summary>
    private async Task<bool> SaveListsAsync(Guid id)
    {
        if (RulesState() != _rulesState)
        {
            var result = await _api.PutAsync<List<TreatmentPriceRuleDto>>($"api/treatments/{id}/price-rules", Rules()).ConfigureAwait(true);
            if (result.Value is not { } rules)
            {
                return Failed(result.Error, T(TextKeys.Keys.Treatment.Editor.FailedFallback), Prices);
            }

            ApplyLists(rules, null, null, null);
        }

        if (StepsState() != _stepsState)
        {
            var result = await _api.PutAsync<List<PreparationStepDto>>($"api/reports/treatments/{id}/preparation", Steps()).ConfigureAwait(true);
            if (result.Value is not { } steps)
            {
                return Failed(result.Error, T(TextKeys.Keys.Treatment.Editor.FailedFallback2), Process);
            }

            ApplyLists(null, steps, null, null);
        }

        if (MaterialsState() != _materialsState)
        {
            var result = await _api.PutAsync<List<MaterialLine>>($"api/costs/treatments/{id}/materials", Lines()).ConfigureAwait(true);
            if (result.Value is not { } lines)
            {
                return Failed(result.Error, T(TextKeys.Keys.Treatment.Editor.FailedFallback3), Material);
            }

            ApplyLists(null, null, lines, null);
        }

        if (ExtrasState() != _extrasState)
        {
            var result = await _api.PutAsync<List<TreatmentExtraDto>>($"api/treatments/{id}/extras", ExtraInputs()).ConfigureAwait(true);
            if (result.Value is not { } extras)
            {
                return Failed(result.Error, T(TextKeys.Keys.Treatment.Editor.FailedFallback4), Provide);
            }

            ApplyLists(null, null, null, extras);
        }

        if (RecommendedState() != _recommendedState)
        {
            var result = await _api.PutAsync<List<Guid>>($"api/treatments/{id}/recommended-articles", RecommendedIds()).ConfigureAwait(true);
            if (result.Value is not { } recommended)
            {
                return Failed(result.Error, T(TextKeys.Keys.Treatment.Editor.FailedFallback5), Sales);
            }

            ApplyRecommended(recommended);
        }

        return true;
    }

    /// <summary>Nach dem Anlegen oder Speichern der Behandlung: Steuersatz und Erlöskonto brauchen deren Id.</summary>
    private async Task<bool> SavePosSettingsAsync(bool wasNew)
    {
        if (await PosSettings.SaveAsync(_saved!.Id).ConfigureAwait(true) is not { } error)
        {
            return true;
        }

        if (wasNew && AfterSaveAsync is { } after)
        {
            // Die Behandlung ist schon angelegt: die Liste zeigt sie auch dann.
            await after(this).ConfigureAwait(true);
        }

        return Failed(error, error, Basics);
    }

    private bool Failed(string? error, string fallback, string section)
    {
        Error = error ?? fallback;
        SelectSection(section);
        return false;
    }

    private void Changed()
    {
        if (_applying)
        {
            return;
        }

        OnPropertyChanged(nameof(HasUnsavedChanges));
        RefreshTiles();
    }

    private void QualificationsChanged()
    {
        if (_applying)
        {
            return;
        }

        _qualificationNoticed = false;
        QualificationNotice = null;
        UpdateWhoCanDo();
        Changed();
    }

    private void Remove(EditorRow row)
    {
        switch (row)
        {
            case PriceRuleRow rule:
                PriceRules.Remove(rule);
                break;
            case PreparationStepRow step:
                PreparationSteps.Remove(step);
                break;
            case MaterialRow material:
                Materials.Remove(material);
                break;
            case ExtraRow extra:
                Extras.Remove(extra);
                break;
            case RecommendedArticleRow article:
                RecommendedArticles.Remove(article);
                RecommendedChanged();
                return;
        }

        Changed();
    }

    private void UpdateWhoCanDo()
    {
        var required = Qualifications.Where(q => q.IsChecked).Select(q => q.Id).ToList();
        WhoCanDo = [.. _catalog.Employees.Where(e => required.All(e.QualificationIds.Contains)).OrderBy(e => e.DisplayName, StringComparer.CurrentCulture)
            .Select(e => new PersonEntry(e.Id, e.DisplayName, new RelayCommand(() => PersonRequested?.Invoke(e.Id)), Translator))];
    }

    /// <summary>Der gespeicherte Stand der offenen Behandlung; bei einer neuen vor dem Anlegen leer.</summary>
    internal TreatmentDto? Saved => _saved;

    /// <summary>Setzt alle Felder der Behandlung auf <paramref name="treatment"/> (leer: Vorgaben einer neuen wie im Web).</summary>
    private void Apply(TreatmentDto? treatment)
    {
        _applying = true;
        var sectionsChange = Sections.Count == 0;
        _saved = treatment;
        // Der Hinweis gilt dem Stand vor dem Speichern; ein gespeicherter oder neu geladener Stand fängt ohne ihn an.
        _qualificationNoticed = false;
        QualificationNotice = null;
        Name = treatment?.Name ?? "";
        Duration = treatment?.DurationMinutes ?? 60;
        Price = treatment?.BasePrice ?? treatment?.Price ?? 0;
        Category = treatment?.Category ?? "";
        NoShowFeePercent = treatment?.NoShowFeePercent;
        DepositPercent = treatment?.DepositPercent;
        GuestHint = treatment?.GuestHint ?? "";
        CheckAnamnesis = treatment?.CheckAnamnesis ?? false;
        PreparationMinutes = treatment?.PreparationMinutes ?? 5;
        FollowUpMinutes = treatment?.FollowUpMinutes ?? 10;
        HandsOnMinutes = treatment?.HandsOnMinutes ?? 0;
        ProcessingMinutes = treatment?.ProcessingMinutes ?? 0;
        var required = treatment?.RequiredQualificationIds ?? [];
        Qualifications = [.. _catalog.Qualifications.Select(q => new CheckOption(q.Id, q.Name, required.Contains(q.Id), QualificationsChanged))];
        var rooms = treatment?.RoomIds ?? [];
        var equipment = treatment?.EquipmentIds ?? [];
        LocationGroups = [.. _catalog.Locations.Select(l => new LocationResourceGroup(l.Name,
            [.. _catalog.Rooms.Where(r => r.LocationId == l.Id && !r.IsArea).Select(r => new CheckOption(r.Id, r.Name, rooms.Contains(r.Id), Changed))],
            [.. _catalog.Equipment.Where(e => e.LocationId == l.Id).Select(e => new CheckOption(e.Id, e.Name, equipment.Contains(e.Id), Changed))]))];
        var prices = treatment?.LocationPrices ?? [];
        LocationPrices = HasSeveralLocations
            ? [.. _catalog.Locations.Select(l => new LocationPriceRow(l.Id, l.Name, prices.FirstOrDefault(p => p.LocationId == l.Id)?.Price, Changed))]
            : [];
        _treatmentState = TreatmentState();
        _qualificationNoticed = false;
        if (treatment is not null && History is null)
        {
            // Wie auf der Kundenkarte heißt der Abschnitt „Änderungen“: die Leiste darüber heißt schon „Verlauf“.
            History = new HistorySectionViewModel(_api, $"api/treatments/{treatment.Id}/history", _zone, T(TextKeys.Keys.Treatment.Editor.HistorySectionViewModelTip),
                T(TextKeys.Keys.Treatment.Editor.HistorySectionViewModelTitle), T(TextKeys.Keys.Treatment.Editor.HistorySectionViewModelNotLoadedMessage), translator: Translator);
        }

        if (sectionsChange)
        {
            Sections = [.. AllSections.Select(s => new TreatmentSection(s.Id, s.LabelKey, SelectSection, Translator))];
            SelectSection(SelectedSection);
        }

        UpdateWhoCanDo();
        _applying = false;
        OnPropertyChanged(nameof(Id));
        OnPropertyChanged(nameof(IsNew));
        OnPropertyChanged(nameof(ShowsOverview));
        OnPropertyChanged(nameof(HasMaterial));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(HasUnsavedChanges));
        OnPropertyChanged(nameof(IsInactive));
        OnPropertyChanged(nameof(CanDeactivate));
        OnPropertyChanged(nameof(CanEdit));
        DeactivateCommand.NotifyCanExecuteChanged();
        RefreshTiles();
    }

    /// <summary>Die Kacheln der Übersicht nach dem Stand der Felder (auch ungespeichert); die Zahlen kommen aus Daten, die die Karte schon hat.</summary>
    private void RefreshTiles()
    {
        if (IsNew || _applying)
        {
            return;
        }

        var rooms = LocationGroups.SelectMany(g => g.Rooms).Count(r => r.IsChecked);
        var locationsWithRoom = LocationGroups.Count(g => g.Rooms.Any(r => r.IsChecked));
        var chosen = Qualifications.Where(q => q.IsChecked).Select(q => q.Label).ToList();
        var priceHints = new List<string>();
        if (LocationPrices.Count(p => p.Price is not null) is > 0 and var different)
        {
            priceHints.Add(T(TextKeys.Keys.Treatment.Editor.DifferentPrices, new { count = different }));
        }

        if (PriceRules.Count > 0)
        {
            priceHints.Add(T(TextKeys.Keys.Treatment.Editor.PriceRules, new { count = PriceRules.Count }));
        }

        Tiles =
        [
            new OverviewTile(T(TextKeys.Keys.Treatment.Editor.PriceTile), PriceText(Price ?? 0, CommonCurrency(_catalog.Locations)), priceHints.Count == 0 ? T(TextKeys.Keys.Treatment.Editor.BasePrice) : string.Join(" · ", priceHints), StatTileState.None, new RelayCommand(() => FocusField(PriceField))),
            new OverviewTile(T(TextKeys.Keys.Treatment.Editor.DurationTile), T(TextKeys.Keys.Treatment.Editor.DurationValue, new { minutes = (int)(Duration ?? 0) }),
                KeepUnit(T(TextKeys.Keys.Treatment.Editor.BeforeAfter, new { before = (int)(PreparationMinutes ?? 0), after = (int)(FollowUpMinutes ?? 0) })), StatTileState.None,
                new RelayCommand(() => FocusField(DurationField))),
            new OverviewTile(T(TextKeys.Keys.Treatment.Editor.OverviewTileLabel), WhoCanDo.Count == 0 ? T(TextKeys.Keys.Treatment.Editor.Nobody) : T(TextKeys.Keys.Treatment.Editor.Persons, new { count = WhoCanDo.Count }),
                chosen.Count == 0 ? T(TextKeys.Keys.Treatment.Editor.OverviewTileHint) : string.Join(", ", chosen), WhoCanDo.Count == 0 ? StatTileState.Warn : StatTileState.None,
                new RelayCommand(() =>
                {
                    SelectSection(Resources);
                    FocusTarget = QualificationsField;
                })),
            new OverviewTile(T(TextKeys.Keys.Treatment.Editor.OverviewTileLabel2), T(TextKeys.Keys.Treatment.Editor.Rooms, new { count = rooms }),
                rooms == 0 ? T(TextKeys.Keys.Treatment.Editor.OverviewTileHint2) : locationsWithRoom == 1 ? T(TextKeys.Keys.Treatment.Editor.OverviewTileHint3) : T(TextKeys.Keys.Treatment.Editor.OverviewTileHint4, new { locationsWithRoom }),
                rooms == 0 ? StatTileState.Warn : StatTileState.None, new RelayCommand(() => SelectSection(Resources))),
        ];
    }

    /// <summary>Verbindet Zahl und Einheit am Ende („10 Min.“) geschützt, damit die Kachel nicht dazwischen umbricht.</summary>
    private static string KeepUnit(string text)
    {
        var space = text.LastIndexOf(' ');
        return space < 0 ? text : string.Concat(text.AsSpan(0, space), "\u00a0", text.AsSpan(space + 1));
    }

    /// <summary>
    /// Behandlungen und Materialpreise gelten für alle Standorte: die gemeinsame Währung, ohne Standort Euro; <c>null</c>, wenn die Standorte
    /// verschiedene Währungen haben. Dann steht der Betrag ohne Währung da, statt still als Euro.
    /// </summary>
    internal static string? CommonCurrency(IReadOnlyList<LocationDto> locations) =>
        locations.Select(l => l.Currency).Distinct().ToList() is [var only] ? only : locations.Count == 0 ? Money.Euro : null;

    /// <summary>„115 €“ oder „89,50 €“, in der Schweiz „CHF 115“: Cent nur, wenn der Preis welche hat (Liste und Übersicht).</summary>
    internal static string PriceText(decimal price, string? currency) =>
        currency is null ? price.ToString(price % 1 == 0 ? "N0" : "N2", DisplayFormats.Current.Numbers)
        : price % 1 == 0 ? Money.Whole(price, currency) : Money.Format(price, currency);

    /// <summary>Setzt die genannten Teil-Listen auf den gespeicherten Stand; <c>null</c> lässt eine Liste, wie sie ist.</summary>
    private void ApplyLists(List<TreatmentPriceRuleDto>? rules, List<PreparationStepDto>? steps, List<MaterialLine>? materials, List<TreatmentExtraDto>? extras)
    {
        _applying = true;
        if (rules is not null)
        {
            _savedRules = rules;
            Fill(PriceRules, rules.Select(r => new PriceRuleRow(r, _ruleLocations, Changed, Remove, Translator) { PriceLabel = PriceLabel }));
            _rulesState = RulesState();
        }

        if (steps is not null)
        {
            _savedSteps = steps;
            Fill(PreparationSteps, steps.Select(s => new PreparationStepRow(s, _stock, Changed, Remove, Translator)));
            _stepsState = StepsState();
        }

        if (materials is not null)
        {
            _savedMaterials = materials;
            Fill(Materials, materials.Select(m => new MaterialRow(m, MaterialChoices(), _catalog.StockItems, CommonCurrency(_catalog.Locations), Changed, Remove, ShowsCosts) { UnitCostPlaceholder = UnitCostPlaceholder }));
            _materialsState = MaterialsState();
        }

        if (extras is not null)
        {
            _savedExtras = extras;
            Fill(Extras, extras.Select(e => new ExtraRow(e, ExtraChoices(), Changed, Remove, Translator)));
            _extrasState = ExtrasState();
        }

        _applying = false;
    }

    /// <summary>Setzt „Passt dazu“ auf den gespeicherten Stand; Namen kommen aus den Kassa-Artikeln.</summary>
    private void ApplyRecommended(List<Guid> ids)
    {
        _applying = true;
        _savedRecommended = ids;
        Fill(RecommendedArticles, ids.Select(id => new RecommendedArticleRow(id,
            _articles.FirstOrDefault(a => a.Id == id)?.Name ?? T(TextKeys.Keys.Treatment.Editor.ArticleGone), Changed, Remove)));
        _recommendedState = RecommendedState();
        _applying = false;
        UpdateArticleChoices();
    }

    private void RecommendedChanged()
    {
        UpdateArticleChoices();
        Changed();
    }

    private void UpdateArticleChoices()
    {
        ArticleChoices = [.. _articles.Where(a => RecommendedArticles.All(r => r.Id != a.Id))];
        AddRecommendedArticleCommand.NotifyCanExecuteChanged();
    }

    private static void Fill<T>(ObservableCollection<T> list, IEnumerable<T> rows)
    {
        list.Clear();
        foreach (var row in rows)
        {
            list.Add(row);
        }
    }

    private IReadOnlyList<Choice> MaterialChoices() => [new Choice(null, T(TextKeys.Keys.Treatment.Editor.ChoiceLabel3)), .. _stock.Skip(1)];

    private IReadOnlyList<Choice> ExtraChoices() =>
        [new Choice(null, T(TextKeys.Keys.Treatment.Editor.ChoiceLabel4)), .. _catalog.StockItems.Select(s => new Choice(s.Id, $"{s.Name} ({s.Unit})"))];

    /// <summary>Was gespeichert würde; leere Felder heißen „Regel des Standorts“ bzw. „keine Angabe“ wie im Web.</summary>
    private TreatmentInput Input() => new(
        Name.Trim(), (int)(Duration ?? 0), (int)(PreparationMinutes ?? 0), (int)(FollowUpMinutes ?? 0), Price ?? 0,
        [.. Qualifications.Where(q => q.IsChecked).Select(q => q.Id)],
        [.. LocationGroups.SelectMany(g => g.Rooms).Where(r => r.IsChecked).Select(r => r.Id)],
        [.. LocationGroups.SelectMany(g => g.Equipment).Where(e => e.IsChecked).Select(e => e.Id)],
        Category.Trim().Length == 0 ? null : Category.Trim(),
        [.. LocationPrices.Where(p => p.Price is not null).Select(p => new TreatmentLocationPriceDto(p.LocationId, p.Price!.Value))],
        NoShowFeePercent is { } fee ? (int)fee : null,
        DepositPercent is { } deposit ? (int)deposit : null,
        GuestHint.Trim().Length == 0 ? null : GuestHint.Trim(),
        CheckAnamnesis,
        (int)(HandsOnMinutes ?? 0),
        (int)(ProcessingMinutes ?? 0));

    private List<TreatmentPriceRuleDto> Rules() => [.. PriceRules.Select(r => r.ToDto())];

    private List<PreparationStepInput> Steps() => [.. PreparationSteps.Select(s => s.ToInput())];

    private List<MaterialLine> Lines() => [.. Materials.Select(m => m.ToLine())];

    private List<TreatmentExtraInput> ExtraInputs() => [.. Extras.Select(e => e.ToInput())];

    private string TreatmentState() => JsonSerializer.Serialize(Input(), ApiJson.Options);

    private string RulesState() => JsonSerializer.Serialize(Rules(), ApiJson.Options);

    private string StepsState() => JsonSerializer.Serialize(Steps(), ApiJson.Options);

    private string MaterialsState() => JsonSerializer.Serialize(Lines(), ApiJson.Options);

    private string ExtrasState() => JsonSerializer.Serialize(ExtraInputs(), ApiJson.Options);

    private List<Guid> RecommendedIds() => [.. RecommendedArticles.Select(r => r.Id)];

    private string RecommendedState() => string.Join(",", RecommendedIds());
}
