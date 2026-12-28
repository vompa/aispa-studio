using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.RegularExpressions;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Eine Kategorie der Betriebsinformationen.</summary>
public sealed record BusinessCategoryChoice(BusinessContactCategory? Value, string Name)
{
    public override string ToString() => Name;
}

/// <summary>Ein Eintrag der Liste; <c>GroupHeader</c> steht über dem ersten Eintrag einer Kategorie.</summary>
public sealed record BusinessContactRow(Guid Id, string Designation, string Detail, string? GroupHeader, bool IsArchived, bool IsManagementOnly,
    string ArchivedText, string ManagementOnlyText)
{
    public bool HasGroupHeader => GroupHeader is not null;

    public bool HasDetail => Detail.Length > 0;

    public string SpokenName => string.Join(", ", new[] { Designation, Detail, IsArchived ? ArchivedText : "", IsManagementOnly ? ManagementOnlyText : "" }.Where(p => p.Length > 0));

    public override string ToString() => Designation;
}

/// <summary>Ein Weg zum Kontakt: anrufen oder schreiben per Link, und kopieren.</summary>
public sealed class BusinessReachEntry
{
    private readonly ITranslator _translator;

    public BusinessReachEntry(string label, string value, Uri? link, Func<Uri, Task> launch, Func<string, string, Task> copy, ITranslator? translator = null)
    {
        _translator = translator ?? Translations.German;
        Label = label;
        Value = value;
        LaunchCommand = new AsyncRelayCommand(() => link is null ? Task.CompletedTask : launch(link));
        CopyCommand = new AsyncRelayCommand(() => copy(value, label));
    }

    public string Label { get; }

    public string Value { get; }

    public string LaunchName => $"{Label} {Value}";

    public string CopyName => _translator.Translate(TextKeys.Keys.Business.Reach.CopyName, new { label = Label, value = Value });

    public IAsyncRelayCommand LaunchCommand { get; }

    public IAsyncRelayCommand CopyCommand { get; }
}

/// <summary>Eine Angabe beim Nachschlagen.</summary>
public sealed record BusinessDetailLine(string Label, string Value);

/// <summary>Ein Standort zum Ankreuzen.</summary>
public sealed partial class BusinessLocationChoice(Guid id, string name) : ObservableObject
{
    public Guid Id { get; } = id;

    public string Name { get; } = name;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}

/// <summary>
/// Betriebsinformationen (R05 Slice 102, ADR 0074), native Maske nach <c>BusinessInfoPage.tsx</c>: links die Liste nach Kategorie mit Suche, rechts der Eintrag, für alle zum Nachschlagen (anrufen,
/// schreiben, kopieren), wer ihn ändern darf (<c>CanEdit</c> der API) sieht das Formular. Die Maske prüft vorab dieselben Regeln wie der Server, damit der Fehler am Feld steht.
/// Einträge der Stufe „Leitung“ schickt der Server nur an die Leitung.
/// </summary>
public sealed partial class BusinessInfoViewModel(IWorkstationApi api, CurrentUser user, ToastState? toast = null, ITranslator? translator = null) : LocalizedViewModel(translator, nameof(Title), nameof(EmptyText), nameof(PlaceholderText), nameof(HeadingText), nameof(VisibilityHint), nameof(CountText)), INativeArea, IFocusTarget
{
    public const string NewEntryField = "NewBusinessContactButton";

    public const string SearchField = "BusinessSearchField";

    public const string DesignationField = "BusinessDesignationField";

    public const string PhoneField = "BusinessPhoneField";

    public const string MobileField = "BusinessMobileField";

    public const string EmailField = "BusinessEmailField";

    public const string HotlineField = "BusinessHotlineField";

    public const string CompanyField = "BusinessCompanyField";

    public const string SomeLocationsField = "BusinessSomeLocationsOption";

    private static readonly string[] Inputs =
    [
        nameof(Category), nameof(Designation), nameof(Company), nameof(ContactPerson), nameof(Responsibility), nameof(Phone), nameof(Mobile), nameof(Email), nameof(Address), nameof(Insurer),
        nameof(PolicyNumber), nameof(ClaimsHotline), nameof(Coverage), nameof(IsTeamVisible), nameof(AllLocations), nameof(CustomerNumber), nameof(Notes),
    ];

    private readonly SynchronizationContext? _ui = SynchronizationContext.Current;
    private List<BusinessContactDto> _all = [];
    private List<LocationDto> _places = [];
    private BusinessContactDto? _current;
    private string? _savedSignature;
    private string? _pendingField;
    private Guid? _pendingOpen;
    private Task? _loading;
    private bool _applying;
    private bool _switching;
    private bool _reverting;
    private IReadOnlyList<BusinessCategoryChoice>? _categoryFilters;
    private IReadOnlyList<BusinessCategoryChoice>? _categoryChoices;
    private BusinessCategoryChoice? _categoryFilter;
    private BusinessCategoryChoice? _category;

    public string Title => T(TextKeys.Keys.Business.Info.AreaTitle);

    /// <summary>Öffnet Links und kopiert über das Fenster; die Ansicht setzt es.</summary>
    public IContactActions? ContactActions { get; set; }

    public bool CanManage => user.Rights.Contains(AccessRight.ManageLocation);

    public IReadOnlyList<BusinessCategoryChoice> CategoryFilters => _categoryFilters ??= [new(null, T(TextKeys.Keys.Business.Category.All)), .. CategoryChoices];

    public IReadOnlyList<BusinessCategoryChoice> CategoryChoices => CachedChoices(ref _categoryChoices, Categories);

    /// <summary>
    /// Beim Sprachwechsel entstehen beide Kategorielisten neu; die Wahl folgt dem Wert. Sie wird am Setter vorbei gesetzt, damit nichts als Eingabe gilt.
    /// Gruppenköpfe, Suche und die Zeilen zum Nachschlagen tragen ihren Text fest und werden neu gefüllt.
    /// </summary>
    protected override void RenewChoiceLists()
    {
        var (filter, category) = (CategoryFilter, Category);
        _categoryChoices = _categoryFilters = null;
        OnPropertyChanged(nameof(CategoryChoices));
        OnPropertyChanged(nameof(CategoryFilters));
        _categoryFilter = filter is null ? null : CategoryFilters.First(c => c.Value == filter.Value);
        _category = category is null ? null : CategoryChoices.First(c => c.Value == category.Value);
        OnPropertyChanged(nameof(CategoryFilter));
        OnPropertyChanged(nameof(Category));
        if (IsLoaded)
        {
            Rebuild();
            FillReach(_current);
            FillDetails(_current);
        }
    }

    public ObservableCollection<BusinessContactRow> Rows { get; } = [];

    public ObservableCollection<BusinessReachEntry> Reach { get; } = [];

    public ObservableCollection<BusinessDetailLine> Details { get; } = [];

    public ObservableCollection<BusinessLocationChoice> Locations { get; } = [];

    [ObservableProperty]
    public partial bool IsLoaded { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoadError))]
    public partial string? LoadError { get; private set; }

    public bool HasLoadError => LoadError is not null;

    [ObservableProperty]
    public partial string Query { get; set; } = "";

    public BusinessCategoryChoice? CategoryFilter
    {
        get => _categoryFilter;
        set
        {
            if (SetChoice(ref _categoryFilter, value) && IsLoaded && !_switching)
            {
                Rebuild();
            }
        }
    }

    [ObservableProperty]
    public partial bool ShowArchived { get; set; }

    [ObservableProperty]
    public partial BusinessContactRow? SelectedRow { get; set; }

    public string EmptyText => _all.Count == 0 ? CanManage ? T(TextKeys.Keys.Business.Info.EmptyText) : T(TextKeys.Keys.Business.Info.EmptyText2) : IsCategoryEmpty
        ? CanManage ? T(TextKeys.Keys.Business.Info.EmptyCategoryStart, new { category = CategoryFilter!.Name }) : T(TextKeys.Keys.Business.Info.EmptyCategory, new { category = CategoryFilter!.Name }) : T(TextKeys.Keys.Business.Info.EmptyText3);

    /// <summary>Die gewählte Kategorie (zum Beispiel „Handwerker und Technik“) hat noch keinen Eintrag, und keine Suche schränkt ein: dasselbe Muster wie die leere Liste (ADR 0099).</summary>
    private bool IsCategoryEmpty => CategoryFilter?.Value is { } category && Query.Trim().Length == 0 && !_all.Any(c => c.Category == category);

    public bool ShowEmpty => IsLoaded && Rows.Count == 0;

    /// <summary>Suche oder Kategorie schränken die Liste ein. „Archivierte zeigen“ blendet ein und zählt nicht als Filter.</summary>
    public bool HasFilter => Query.Trim().Length > 0 || CategoryFilter?.Value is not null;

    /// <summary>Zählzeile über der Liste: ohne Suche und Kategorie die Gesamtzahl, sonst „x von y“; Archivierte zählen nur, wenn sie eingeblendet sind (dann liefert sie die API mit).</summary>
    public string CountText => ListCountText(TextKeys.Keys.Business.Info.Count, TextKeys.Keys.Business.Info.CountFiltered, Rows.Count, _all.Count, HasFilter);

    /// <summary>Leert Suche und Kategorie; der gewählte Eintrag und ungespeicherte Änderungen bleiben, der Fokus geht in die Suche.</summary>
    [RelayCommand]
    private void ResetFilters()
    {
        Query = "";
        CategoryFilter = CategoryFilters[0];
        FocusTarget = SearchField;
    }

    // ---------- Was rechts steht ----------

    /// <summary>Das Formular für einen neuen Eintrag.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowForm), nameof(ShowLookup), nameof(ShowPlaceholder), nameof(HeadingText), nameof(CanMenu))]
    public partial bool IsCreating { get; private set; }

    public bool ShowForm => IsLoaded && (IsCreating || _current is { CanEdit: true });

    public bool ShowLookup => IsLoaded && !IsCreating && _current is { CanEdit: false };

    public bool ShowPlaceholder => IsLoaded && !IsCreating && _current is null;

    public string PlaceholderText => _all.Count == 0 ? T(TextKeys.Keys.Business.Info.PlaceholderText) : T(TextKeys.Keys.Business.Info.PlaceholderText2);

    public string HeadingText => IsCreating ? T(TextKeys.Keys.Business.Info.HeadingText) : _current?.Designation ?? "";

    public bool IsArchived => _current?.IsArchived == true;

    public bool IsEditable => !IsArchived;

    public bool IsManagementOnly => _current?.Visibility == BusinessContactVisibility.Management;

    public bool CanMenu => !IsCreating && _current is { CanEdit: true };

    public bool CanArchive => CanMenu && !IsArchived;

    public bool CanUnarchive => CanMenu && IsArchived;

    public bool HasReach => Reach.Count > 0;

    // ---------- Formular ----------

    public BusinessCategoryChoice? Category
    {
        get => _category;
        set => SetChoice(ref _category, value);
    }

    public bool IsInsurance => Category?.Value == BusinessContactCategory.Insurance;

    [ObservableProperty]
    public partial string Designation { get; set; } = "";

    [ObservableProperty]
    public partial string Company { get; set; } = "";

    [ObservableProperty]
    public partial string ContactPerson { get; set; } = "";

    [ObservableProperty]
    public partial string Responsibility { get; set; } = "";

    [ObservableProperty]
    public partial string Phone { get; set; } = "";

    [ObservableProperty]
    public partial string Mobile { get; set; } = "";

    [ObservableProperty]
    public partial string Email { get; set; } = "";

    [ObservableProperty]
    public partial string Address { get; set; } = "";

    [ObservableProperty]
    public partial string Insurer { get; set; } = "";

    [ObservableProperty]
    public partial string PolicyNumber { get; set; } = "";

    [ObservableProperty]
    public partial string ClaimsHotline { get; set; } = "";

    [ObservableProperty]
    public partial string Coverage { get; set; } = "";

    [ObservableProperty]
    public partial string CustomerNumber { get; set; } = "";

    [ObservableProperty]
    public partial string Notes { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VisibilityHint))]
    public partial bool IsTeamVisible { get; set; } = true;

    [ObservableProperty]
    public partial bool IsManagementVisible { get; set; }

    public string VisibilityHint => IsTeamVisible ? T(TextKeys.Keys.Business.Info.VisibilityHint) : T(TextKeys.Keys.Business.Info.VisibilityHint2);

    [ObservableProperty]
    public partial bool AllLocations { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLocationList))]
    public partial bool SomeLocations { get; set; }

    public bool ShowLocationList => SomeLocations;

    [ObservableProperty]
    public partial string? DesignationError { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasReachError))]
    public partial string? ReachError { get; private set; }

    public bool HasReachError => ReachError is not null;

    [ObservableProperty]
    public partial string? PhoneError { get; private set; }

    [ObservableProperty]
    public partial string? MobileError { get; private set; }

    [ObservableProperty]
    public partial string? EmailError { get; private set; }

    [ObservableProperty]
    public partial string? HotlineError { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLocationsError))]
    public partial string? LocationsError { get; private set; }

    public bool HasLocationsError => LocationsError is not null;

    /// <summary>Das Feld, das nach einem Fehler oder Sprung den Fokus bekommen soll; die Ansicht setzt ihn und leert die Angabe.</summary>
    [ObservableProperty]
    public partial string? FocusTarget { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string? Message { get; private set; }

    public bool HasMessage => Message is not null;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool IsSaving { get; private set; }

    /// <summary>Der Toast der Shell für die Bestätigung nach dem Speichern.</summary>
    public ToastState Toast { get; } = toast ?? new ToastState(TimeProvider.System);

    public bool HasUnsavedChanges => _savedSignature is not null && ShowForm && Signature() != _savedSignature;

    // ---------- Laden ----------

    public void AddLocation(LocationDto location)
    {
        if (IsLoaded)
        {
            _places.Add(location);
            AddChoice(location, isSelected: false);
        }
    }

    private void AddChoice(LocationDto place, bool isSelected)
    {
        var choice = new BusinessLocationChoice(place.Id, place.Name) { IsSelected = isSelected };
        choice.PropertyChanged += OnLocationChanged;
        Locations.Add(choice);
    }

    public Task EnsureLoadedAsync() => IsLoaded ? Task.CompletedTask : _loading ??= LoadAsync();

    [RelayCommand]
    public async Task LoadAsync()
    {
        try
        {
            LoadError = null;
            var contacts = api.GetAsync<List<BusinessContactDto>>(ListPath);
            var places = api.GetAsync<List<LocationDto>>("api/locations");
            await Task.WhenAll(contacts, places).ConfigureAwait(true);
            if (contacts.Result.Value is not { } list || places.Result.Value is not { } locations)
            {
                LoadError = contacts.Result.Error ?? places.Result.Error ?? T(TextKeys.Keys.Business.Info.LoadError);
                return;
            }

            _all = list;
            _places = locations;
            _switching = true;
            CategoryFilter = CategoryFilters[0];
            _switching = false;
            IsLoaded = true;
            Rebuild();
            var wanted = _pendingOpen;
            _pendingOpen = null;
            Select(wanted ?? Rows.FirstOrDefault()?.Id);
            ApplyPendingField();
        }
        finally
        {
            _loading = null;
        }
    }

    private string ListPath => $"api/business-contacts?includeArchived={(CanManage && ShowArchived ? "true" : "false")}";

    private int _listVersion;

    private async Task<bool> ReloadAsync(Guid? select)
    {
        var version = ++_listVersion;
        var result = await api.GetAsync<List<BusinessContactDto>>(ListPath).ConfigureAwait(true);
        if (version != _listVersion)
        {
            return true;
        }

        if (result.Value is not { } list)
        {
            Error = result.Error ?? T(TextKeys.Keys.Business.Info.Error);
            return false;
        }

        _all = list;
        Rebuild();
        Select(select ?? Rows.FirstOrDefault()?.Id);
        return true;
    }

    public void Open(Guid? id, string? section, string? field)
    {
        if (!IsLoaded)
        {
            _pendingOpen = id;
            _pendingField = field;
            return;
        }

        if (id is { } wanted)
        {
            Select(wanted);
        }

        _pendingField = field;
        ApplyPendingField();
    }

    private void ApplyPendingField()
    {
        if (_pendingField == "businessInfo.contacts")
        {
            FocusTarget = NewEntryField;
        }

        _pendingField = null;
    }

    // ---------- Liste ----------

    private string CategoryName(BusinessContactCategory category) => CategoryChoices.First(c => c.Value == category).Name;

    private static IReadOnlyList<BusinessCategoryChoice> Categories(ITranslator texts) =>
    [
        new(BusinessContactCategory.Insurance, texts.Translate(TextKeys.Keys.Business.Category.Insurance)),
        new(BusinessContactCategory.Craftsman, texts.Translate(TextKeys.Keys.Business.Category.Craftsman)),
        new(BusinessContactCategory.Supplier, texts.Translate(TextKeys.Keys.Business.Category.Supplier)),
        new(BusinessContactCategory.Authority, texts.Translate(TextKeys.Keys.Business.Category.Authority)),
        new(BusinessContactCategory.Accounting, texts.Translate(TextKeys.Keys.Business.Category.Accounting)),
        new(BusinessContactCategory.Payroll, texts.Translate(TextKeys.Keys.Business.Category.Payroll)),
        new(BusinessContactCategory.TaxAdvisor, texts.Translate(TextKeys.Keys.Business.Category.TaxAdvisor)),
        new(BusinessContactCategory.TrustedPerson, texts.Translate(TextKeys.Keys.Business.Category.TrustedPerson)),
        new(BusinessContactCategory.Emergency, texts.Translate(TextKeys.Keys.Business.Category.Emergency)),
        new(BusinessContactCategory.Other, texts.Translate(TextKeys.Keys.Business.Category.Other)),
    ];

    private bool Matches(BusinessContactDto contact)
    {
        var query = Query.Trim();
        return query.Length == 0 || new[] { contact.Designation, contact.Company, contact.ContactPerson, contact.Responsibility, contact.Insurer, CategoryName(contact.Category) }
            .Any(text => text?.Contains(query, StringComparison.OrdinalIgnoreCase) == true);
    }

    private void Rebuild()
    {
        _switching = true;
        // Blendet die Suche den offenen Eintrag aus, bleibt er offen; kommt seine Zeile zurück, ist sie wieder gewählt.
        var keep = SelectedRow?.Id ?? (IsCreating ? null : _current?.Id);
        Rows.Clear();
        foreach (var category in CategoryChoices)
        {
            var group = _all.Where(c => c.Category == category.Value && (CategoryFilter?.Value is null || CategoryFilter.Value == c.Category) && Matches(c)).ToList();
            for (var i = 0; i < group.Count; i++)
            {
                var contact = group[i];
                Rows.Add(new BusinessContactRow(contact.Id, contact.Designation, string.Join(" · ", new[] { contact.Company, contact.ContactPerson }.Where(p => !string.IsNullOrEmpty(p))),
                    i == 0 ? $"{category.Name} ({group.Count})" : null, contact.IsArchived, contact.Visibility == BusinessContactVisibility.Management,
                    T(TextKeys.Keys.Business.Info.RowArchived), T(TextKeys.Keys.Business.Info.RowManagementOnly)));
            }
        }

        SelectedRow = Rows.FirstOrDefault(r => r.Id == keep);
        _switching = false;
        OnPropertyChanged(nameof(ShowEmpty));
        OnPropertyChanged(nameof(EmptyText));
        OnPropertyChanged(nameof(PlaceholderText));
        OnPropertyChanged(nameof(HasFilter));
        OnPropertyChanged(nameof(CountText));
    }

    partial void OnQueryChanged(string value)
    {
        if (IsLoaded)
        {
            Rebuild();
        }
    }

    partial void OnShowArchivedChanged(bool value)
    {
        if (!IsLoaded || _reverting)
        {
            return;
        }

        if (HasUnsavedChanges)
        {
            // Erst fragen, dann neu laden: Das Häkchen bleibt, wie es war, bis die Antwort da ist.
            RevertShowArchived(!value);
            _ = LeaveToShowArchivedAsync(value);
            return;
        }

        _ = ReloadAsync(_current?.Id);
    }

    private void RevertShowArchived(bool old)
    {
        void Restore()
        {
            _reverting = true;
            ShowArchived = old;
            _reverting = false;
        }

        if (_ui is null)
        {
            Restore();
        }
        else
        {
            _ui.Post(_ => Restore(), null);
        }
    }

    private async Task LeaveToShowArchivedAsync(bool target)
    {
        if (await UnsavedChanges.ConfirmLeaveAsync(Dialogs, this).ConfigureAwait(true))
        {
            ShowArchived = target;
        }
    }

    partial void OnSelectedRowChanged(BusinessContactRow? oldValue, BusinessContactRow? newValue)
    {
        if (_reverting || _switching || newValue is null)
        {
            return;
        }

        if (HasUnsavedChanges)
        {
            // Erst fragen, dann wechseln: die Liste bleibt beim alten Eintrag, bis die Antwort da ist.
            Revert(oldValue);
            _ = LeaveToRowAsync(newValue.Id);
            return;
        }

        Select(newValue.Id);
    }

    private async Task LeaveToRowAsync(Guid id)
    {
        if (await UnsavedChanges.ConfirmLeaveAsync(Dialogs, this).ConfigureAwait(true))
        {
            Select(id);
        }
    }

    private void Revert(BusinessContactRow? old)
    {
        void Restore()
        {
            _reverting = true;
            SelectedRow = old;
            _reverting = false;
        }

        if (_ui is null)
        {
            Restore();
        }
        else
        {
            _ui.Post(_ => Restore(), null);
        }
    }

    private void Select(Guid? id)
    {
        _switching = true;
        SelectedRow = id is { } wanted ? Rows.FirstOrDefault(r => r.Id == wanted) : null;
        _switching = false;
        IsCreating = false;
        Apply(id is { } known ? _all.FirstOrDefault(c => c.Id == known) : null);
    }

    [RelayCommand]
    private async Task NewAsync()
    {
        if (!await UnsavedChanges.ConfirmLeaveAsync(Dialogs, this).ConfigureAwait(true))
        {
            return;
        }

        _switching = true;
        SelectedRow = null;
        _switching = false;
        Message = null;
        IsCreating = true;
        Apply(null);
    }

    // ---------- Formular füllen ----------

    private void Apply(BusinessContactDto? contact)
    {
        _applying = true;
        _current = contact;
        var single = _places.Count == 1;
        Category = CategoryChoices.First(c => c.Value == (contact?.Category ?? CategoryFilter?.Value ?? BusinessContactCategory.Craftsman));
        Designation = contact?.Designation ?? "";
        Company = contact?.Company ?? "";
        ContactPerson = contact?.ContactPerson ?? "";
        Responsibility = contact?.Responsibility ?? "";
        Phone = contact?.Phone ?? "";
        Mobile = contact?.Mobile ?? "";
        Email = contact?.Email ?? "";
        Address = contact?.Address ?? "";
        Insurer = contact?.Insurer ?? "";
        PolicyNumber = contact?.PolicyNumber ?? "";
        ClaimsHotline = contact?.ClaimsHotline ?? "";
        Coverage = contact?.Coverage ?? "";
        CustomerNumber = contact?.CustomerNumber ?? "";
        Notes = contact?.Notes ?? "";
        IsTeamVisible = contact is null || contact.Visibility == BusinessContactVisibility.Team;
        IsManagementVisible = !IsTeamVisible;
        AllLocations = contact?.AllLocations ?? !single;
        SomeLocations = !AllLocations;
        Locations.Clear();
        foreach (var place in _places)
        {
            AddChoice(place, contact is null ? single : contact.LocationIds.Contains(place.Id));
        }

        FillReach(contact);
        FillDetails(contact);
        _applying = false;
        _savedSignature = Signature();
        DesignationError = ReachError = PhoneError = MobileError = EmailError = HotlineError = LocationsError = null;
        Error = null;
        foreach (var name in new[]
                 {
                     nameof(ShowForm), nameof(ShowLookup), nameof(ShowPlaceholder), nameof(HeadingText), nameof(IsArchived), nameof(IsEditable), nameof(IsManagementOnly), nameof(CanMenu), nameof(CanArchive),
                     nameof(CanUnarchive), nameof(HasReach), nameof(IsInsurance), nameof(HasUnsavedChanges),
                 })
        {
            OnPropertyChanged(name);
        }
    }

    private void OnLocationChanged(object? sender, PropertyChangedEventArgs e)
    {
        LocationsError = null;
        Touch();
    }

    private void FillReach(BusinessContactDto? contact)
    {
        Reach.Clear();
        if (contact is null)
        {
            return;
        }

        void Add(string label, string? value, Uri? link)
        {
            if (!string.IsNullOrEmpty(value))
            {
                Reach.Add(new BusinessReachEntry(label, value, link, LaunchAsync, CopyAsync, Translator));
            }
        }

        Add(T(TextKeys.Keys.Business.Reach.Phone), contact.Phone, PhoneLinks.Tel(contact.Phone));
        Add(T(TextKeys.Keys.Business.Reach.Mobile), contact.Mobile, PhoneLinks.Tel(contact.Mobile));
        if (contact.Category == BusinessContactCategory.Insurance)
        {
            Add(T(TextKeys.Keys.Business.Reach.ClaimsHotline), contact.ClaimsHotline, PhoneLinks.Tel(contact.ClaimsHotline));
        }

        Add(T(TextKeys.Keys.Business.Reach.Email), contact.Email, string.IsNullOrEmpty(contact.Email) ? null : new Uri($"mailto:{contact.Email}"));
    }

    private void FillDetails(BusinessContactDto? contact)
    {
        Details.Clear();
        if (contact is null)
        {
            return;
        }

        var lines = new (string Label, string? Value)[]
        {
            (T(TextKeys.Keys.Business.Field.Category), CategoryName(contact.Category)),
            (T(TextKeys.Keys.Business.Field.Company), contact.Company),
            (T(TextKeys.Keys.Business.Field.ContactPerson), contact.ContactPerson),
            (T(TextKeys.Keys.Business.Field.Address), contact.Address),
            (T(TextKeys.Keys.Business.Field.Responsibility), contact.Responsibility),
            (T(TextKeys.Keys.Business.Field.Insurer), contact.Insurer),
            (T(TextKeys.Keys.Business.Field.PolicyNumber), contact.PolicyNumber),
            (T(TextKeys.Keys.Business.Field.Coverage), contact.Coverage),
            (T(TextKeys.Keys.Business.Field.CustomerNumber), contact.CustomerNumber),
            (T(TextKeys.Keys.Business.Field.Places), PlacesLabel(contact)),
            (T(TextKeys.Keys.Business.Field.Visibility), contact.Visibility == BusinessContactVisibility.Team ? T(TextKeys.Keys.Business.Info.VisibleTeam) : T(TextKeys.Keys.Business.Info.VisibleManagement)),
            (T(TextKeys.Keys.Business.Field.Notes), contact.Notes),
        };
        foreach (var (label, value) in lines)
        {
            if (!string.IsNullOrEmpty(value))
            {
                Details.Add(new BusinessDetailLine(label, value));
            }
        }
    }

    private string PlacesLabel(BusinessContactDto contact)
    {
        if (contact.AllLocations)
        {
            return T(TextKeys.Keys.Business.Info.PlacesLabel);
        }

        var names = contact.LocationIds.Select(id => _places.FirstOrDefault(l => l.Id == id)?.Name ?? "?").ToList();
        return names.Count <= 2 ? string.Join(", ", names) : T(TextKeys.Keys.Common.Count.Locations, new { count = names.Count });
    }

    private Task LaunchAsync(Uri uri) => ContactActions?.LaunchAsync(uri) ?? Task.CompletedTask;

    private async Task CopyAsync(string text, string what)
    {
        if (ContactActions is null)
        {
            return;
        }

        await ContactActions.CopyAsync(text).ConfigureAwait(true);
        Message = T(TextKeys.Keys.Business.Info.Copied, new { what });
    }

    /// <summary>Eine Angabe je Zeile, alle befüllten Felder.</summary>
    public static string CopyText(BusinessContactDto contact, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        var lines = new (string Label, string? Value)[]
        {
            (texts.Translate(TextKeys.Keys.Business.Field.Designation), contact.Designation),
            (texts.Translate(TextKeys.Keys.Business.Field.Company), contact.Company),
            (texts.Translate(TextKeys.Keys.Business.Field.ContactPerson), contact.ContactPerson),
            (texts.Translate(TextKeys.Keys.Business.Field.Phone), contact.Phone),
            (texts.Translate(TextKeys.Keys.Business.Field.Mobile), contact.Mobile),
            (texts.Translate(TextKeys.Keys.Business.Field.Email), contact.Email),
            (texts.Translate(TextKeys.Keys.Business.Field.Address), contact.Address),
            (texts.Translate(TextKeys.Keys.Business.Field.Responsibility), contact.Responsibility),
            (texts.Translate(TextKeys.Keys.Business.Field.Insurer), contact.Insurer),
            (texts.Translate(TextKeys.Keys.Business.Field.PolicyNumber), contact.PolicyNumber),
            (texts.Translate(TextKeys.Keys.Business.Field.Coverage), contact.Coverage),
            (texts.Translate(TextKeys.Keys.Business.Field.ClaimsHotline), contact.ClaimsHotline),
            (texts.Translate(TextKeys.Keys.Business.Field.CustomerNumber), contact.CustomerNumber),
        };
        return string.Join('\n', lines.Where(l => !string.IsNullOrEmpty(l.Value)).Select(l => $"{l.Label}: {l.Value}"));
    }

    [RelayCommand]
    private Task CopyAllAsync() => _current is { } contact ? CopyAsync(CopyText(contact, Translator), T(TextKeys.Keys.Business.Info.CopyWhatAll)) : Task.CompletedTask;

    // ---------- Eingaben ----------

    partial void OnIsTeamVisibleChanged(bool value)
    {
        if (IsManagementVisible == value)
        {
            IsManagementVisible = !value;
        }
    }

    partial void OnIsManagementVisibleChanged(bool value)
    {
        if (IsTeamVisible == value)
        {
            IsTeamVisible = !value;
        }
    }

    partial void OnAllLocationsChanged(bool value)
    {
        if (SomeLocations == value)
        {
            SomeLocations = !value;
        }
    }

    partial void OnSomeLocationsChanged(bool value)
    {
        if (AllLocations == value)
        {
            AllLocations = !value;
        }
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is not { } name || !Inputs.Contains(name))
        {
            return;
        }

        switch (name)
        {
            case nameof(Designation):
                DesignationError = null;
                break;
            case nameof(Company) or nameof(ContactPerson):
                ReachError = null;
                break;
            case nameof(Phone):
                PhoneError = ReachError = null;
                break;
            case nameof(Mobile):
                MobileError = ReachError = null;
                break;
            case nameof(Email):
                EmailError = ReachError = null;
                break;
            case nameof(ClaimsHotline):
                HotlineError = null;
                break;
            case nameof(AllLocations):
                LocationsError = null;
                break;
            case nameof(Category):
                OnPropertyChanged(nameof(IsInsurance));
                break;
        }

        Touch();
    }

    private void Touch()
    {
        if (_applying)
        {
            return;
        }

        OnPropertyChanged(nameof(HasUnsavedChanges));
    }

    private string Signature() => string.Join('\u001f', Category?.Value, Designation, Company, ContactPerson, Responsibility, Phone, Mobile, Email, Address, Insurer, PolicyNumber, ClaimsHotline, Coverage,
        CustomerNumber, Notes, IsTeamVisible, AllLocations, string.Join(',', Locations.Where(l => l.IsSelected).Select(l => l.Id)));

    // ---------- Prüfen und Speichern ----------

    private static bool PhoneValid(string value)
    {
        var trimmed = value.Trim();
        return trimmed.Length == 0 || (trimmed.Length <= 40 && PhonePattern().IsMatch(trimmed) && trimmed.Count(char.IsAsciiDigit) >= 3);
    }

    [GeneratedRegex(@"^\+?[0-9 ()/.-]+$")]
    private static partial Regex PhonePattern();

    [GeneratedRegex(@"^[^\s@]+@[^\s@]+\.[^\s@]+$")]
    private static partial Regex EmailPattern();

    /// <summary>Dieselben Regeln wie am Server (BusinessContactService.ValidateAsync); der erste Fehler bekommt den Fokus.</summary>
    private bool Validate()
    {
        var designation = Designation.Trim();
        var email = Email.Trim();
        DesignationError = designation.Length is 0 or > 80 ? T(TextKeys.Keys.Business.Info.DesignationError) : null;
        PhoneError = PhoneValid(Phone) ? null : T(TextKeys.Keys.Business.Info.PhoneRule);
        MobileError = PhoneValid(Mobile) ? null : T(TextKeys.Keys.Business.Info.PhoneRule);
        HotlineError = !IsInsurance || PhoneValid(ClaimsHotline) ? null : T(TextKeys.Keys.Business.Info.PhoneRule);
        EmailError = email.Length > 0 && (!EmailPattern().IsMatch(email) || email.Length > 200) ? T(TextKeys.Keys.Business.Info.EmailError) : null;
        ReachError = new[] { Company, ContactPerson, Phone, Mobile, Email }.All(string.IsNullOrWhiteSpace) ? T(TextKeys.Keys.Business.Info.ReachError) : null;
        LocationsError = !AllLocations && Locations.All(l => !l.IsSelected) ? T(TextKeys.Keys.Business.Info.LocationsError) : null;
        var firstInvalid = DesignationError is not null ? DesignationField
            : ReachError is not null ? CompanyField
            : PhoneError is not null ? PhoneField
            : MobileError is not null ? MobileField
            : EmailError is not null ? EmailField
            : HotlineError is not null ? HotlineField
            : LocationsError is not null ? SomeLocationsField
            : null;
        FocusTarget = firstInvalid;
        return firstInvalid is null;
    }

    private static string? OrNull(string value) => value.Trim() is { Length: > 0 } text ? text : null;

    private BusinessContactInput InputOf() => new(Category!.Value!.Value, Designation.Trim(), OrNull(Company), OrNull(ContactPerson), OrNull(Phone), OrNull(Mobile), OrNull(Email), OrNull(Address),
        OrNull(Responsibility), OrNull(CustomerNumber), IsInsurance ? OrNull(Insurer) : null, IsInsurance ? OrNull(PolicyNumber) : null, IsInsurance ? OrNull(Coverage) : null,
        IsInsurance ? OrNull(ClaimsHotline) : null, AllLocations, AllLocations ? [] : [.. Locations.Where(l => l.IsSelected).Select(l => l.Id)], OrNull(Notes),
        IsTeamVisible ? BusinessContactVisibility.Team : BusinessContactVisibility.Management);

    private bool CanSave => !IsSaving;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync() => await SaveChangesAsync().ConfigureAwait(true);

    public async Task<bool> SaveChangesAsync()
    {
        if (IsSaving || !ShowForm || IsArchived || !Validate())
        {
            return false;
        }

        Error = null;
        IsSaving = true;
        var body = InputOf();
        var result = _current is { } contact
            ? await api.PutAsync<BusinessContactDto>($"api/business-contacts/{contact.Id}", body).ConfigureAwait(true)
            : await api.PostAsync<BusinessContactDto>("api/business-contacts", body).ConfigureAwait(true);
        IsSaving = false;
        if (result.Value is not { } saved)
        {
            Error = result.Error ?? T(TextKeys.Keys.Business.Info.Error2);
            return false;
        }

        Message = null;
        if (!await ReloadAsync(saved.Id).ConfigureAwait(true))
        {
            // Gespeichert ist gespeichert: der Eintrag gilt mit seiner Kennung weiter, sonst legt ein zweites Speichern einen neuen an.
            var reloadError = Error;
            _all = [.. _all.Where(c => c.Id != saved.Id), saved];
            Rebuild();
            Select(saved.Id);
            Error = reloadError;
        }

        Toast.ShowSaved(T(TextKeys.Keys.Common.State.Saved));
        return true;
    }

    [RelayCommand]
    public void Discard()
    {
        if (IsCreating)
        {
            IsCreating = false;
            Select(Rows.FirstOrDefault()?.Id);
        }
        else
        {
            Apply(_current);
        }
    }

    /// <summary>Archivieren löscht nichts; wie im Web trotzdem mit Rückfrage, weil der Assistent den Eintrag danach nicht mehr nennt.</summary>
    [RelayCommand]
    private async Task ArchiveAsync()
    {
        if (_current is not { IsArchived: false } contact || !await UnsavedChanges.ConfirmLeaveAsync(Dialogs, this).ConfigureAwait(true))
        {
            return;
        }

        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Business.Info.Text),
            T(TextKeys.Keys.Business.Info.Text2, new { designation = contact.Designation }), T(TextKeys.Keys.Common.Action.Archive), IsDestructive: false)).ConfigureAwait(true);
        if (answer.IsConfirmed)
        {
            await ChangeAsync(api.PostAsync<BusinessContactDto>($"api/business-contacts/{contact.Id}/archive", null), T(TextKeys.Keys.Common.State.Archived)).ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private async Task UnarchiveAsync()
    {
        if (_current is { IsArchived: true } contact)
        {
            await ChangeAsync(api.PostAsync<BusinessContactDto>($"api/business-contacts/{contact.Id}/unarchive", null), T(TextKeys.Keys.Business.Info.Restored)).ConfigureAwait(true);
        }
    }

    private async Task ChangeAsync(Task<ApiResult<BusinessContactDto>> call, string done)
    {
        var result = await call.ConfigureAwait(true);
        if (result.Value is not { } changed)
        {
            Error = result.Error ?? T(TextKeys.Keys.Business.Info.Error3);
            return;
        }

        await ReloadAsync(_all.Any(c => c.Id == changed.Id) && (ShowArchived || !changed.IsArchived) ? changed.Id : null).ConfigureAwait(true);
        Message = done;
    }

    [RelayCommand]
    private void CloseError() => Error = null;

    [RelayCommand]
    private void CloseMessage() => Message = null;
}
