using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Eintrag der Standortliste: ein Standort oder „Standort anlegen“ (ohne Id). Der Titel folgt dem gespeicherten Namen.</summary>
public sealed partial class LocationChoice(Guid? id, string title) : ObservableObject
{
    public Guid? Id { get; } = id;

    [ObservableProperty]
    public partial string Title { get; set; } = title;

    /// <summary>Zweite Zeile in der Liste, z. B. „geschlossen ab 01.12.2026“; leer für einen offenen Standort.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNote))]
    public partial string? Note { get; set; }

    public bool HasNote => !string.IsNullOrEmpty(Note);

    public override string ToString() => Title;
}

/// <summary>Bundesland oder Kanton in der Auswahl: ohne Kürzel heißt „nur landesweite Feiertage“.</summary>
public sealed record RegionOption(string? Code, string Label)
{
    public static RegionOption None(ITranslator? translator = null) => new(null, (translator ?? Translations.German).Translate(TextKeys.Keys.Locations.Region.None));

    public override string ToString() => Label;
}

/// <summary>
/// Standorte &amp; Räume (R05 Slice 95): native Maske nach <c>web/src/admin/LocationsTab.tsx</c>. Links die Standorte (und „Standort anlegen“, nur mit ManageOrganization),
/// rechts das Formular des gewählten Standorts mit Name, Zeitzone, Währung, Bundesland/Kanton, Anschrift und Kontakt, Anreise, eigener Gesellschaft und Öffnungszeiten
/// (<c>PUT api/locations/{id}</c>, Strg+S). Darunter stehen die Abschnitte wie im Web mit eigenem Speichern: Online-Buchung (<see cref="OnlineRules"/>), Räume
/// (<see cref="Rooms"/>, je Zeile), Tagesstart-Kontrolle (<see cref="Checklist"/>) und Geräte. Sie zählen nicht zu den ungespeicherten Änderungen der Maske. Prüfen und
/// Speichern macht die API; hier wird nur der Pflichtname vorab geprüft, damit der Fehler am Feld steht.
/// </summary>
public sealed partial class LocationsViewModel : LocalizedViewModel, IEditableArea, ITargetedArea
{
    /// <summary>Feldkennung des Namens, für den Fokus nach einem Fehler.</summary>
    public const string NameField = "name";

    /// <summary>Feldkennung der Öffnungszeiten aus „Jetzt ergänzen“ des Assistenten (<c>FieldMasks</c>); der Fokus liegt auf dem ersten Wochentag.</summary>
    public const string OpeningHoursField = "location.openingHours";

    public const string StreetField = "location.street";
    public const string PhoneField = "location.phone";
    public const string EmailField = "location.email";
    public const string DirectionsField = "location.directions";
    public const string RegionField = "location.region";
    public const string RoomsField = "location.rooms";

    public const string EquipmentField = "location.equipment";
    public const string AreasField = "location.areas";
    public const string CancellationPolicyField = "location.cancellationPolicy";

    private static readonly DayOfWeek[] Weekdays = OpeningDayViewModel.Weekdays;

    private static readonly string[] Inputs =
    [
        nameof(Name), nameof(TimeZone), nameof(Currency), nameof(Region), nameof(Street), nameof(PostalCode), nameof(City), nameof(Phone), nameof(Email),
        nameof(Directions), nameof(LegalName), nameof(VatId), nameof(RegisterNumber), nameof(RegisterCourt),
    ];

    private readonly IWorkstationApi _api;
    private readonly CurrentUser _user;
    private readonly SynchronizationContext? _ui = SynchronizationContext.Current;
    private readonly List<LocationDto> _locations = [];
    private readonly Dictionary<Guid, LocationResources> _resources = [];
    private readonly LocationChoice? _createChoice;
    private IReadOnlyList<ArticleDto> _articles = [];
    private string? _savedSnapshot;
    private AdminTarget? _pending;
    private Task? _loading;
    private bool _applying;
    /// <summary>Ohne das Modul Online-Buchung kennt der Server keine Regeln dafür; der Abschnitt fehlt dann (T-435).</summary>
    private readonly bool _onlineBookingOn;
    private bool _reverting;
    private bool _switching;

    public LocationsViewModel(IWorkstationApi api, CurrentUser user, ToastState? toast = null, ITranslator? translator = null, bool onlineBookingOn = true)
        : base(translator, nameof(Title), nameof(HeadingText), nameof(CloseMenuText), nameof(ClosedText))
    {
        _api = api;
        _articles = [];
        Regions.Add(RegionOption.None(Translator));
        Region = Regions[0];
        Toast = toast ?? new ToastState(TimeProvider.System);
        _user = user;
        _onlineBookingOn = onlineBookingOn;
        CanCreate = user.Rights.Contains(AccessRight.ManageOrganization);
        _createChoice = CanCreate ? new LocationChoice(null, T(TextKeys.Keys.Locations.View.LocationChoiceTitle)) : null;
        Days = [.. Weekdays.Select(day => new OpeningDayViewModel(day))];
        foreach (var day in Days)
        {
            day.PropertyChanged += (_, _) => FormChanged();
        }
    }

    public string Title => T(TextKeys.Keys.Locations.View.Title);

    public static IReadOnlyList<string> Currencies { get; } = ["EUR", "CHF"];

    /// <summary>Wer Standorte anlegen darf (ManageOrganization); das Anpassen vorhandener braucht ManageLocation, das der Bereich ohnehin verlangt.</summary>
    public bool CanCreate { get; }

    /// <summary>Die Standorte; „Standort anlegen“ steht nicht in der Liste, sondern fest darüber (<see cref="NewLocationCommand"/>, ADR 0099).</summary>
    public ObservableCollection<LocationChoice> Choices { get; } = [];

    /// <summary>Der Eintrag „Standort anlegen“ (nur mit ManageOrganization); gewählt zeigt das Formular einen neuen Standort.</summary>
    public LocationChoice? CreateChoice => _createChoice;

    /// <summary>Zeitzonen wie im Web; die des Standorts steht immer dabei.</summary>
    public ObservableCollection<string> TimeZones { get; } = ["Europe/Vienna", "Europe/Berlin", "Europe/Zurich"];

    public ObservableCollection<RegionOption> Regions { get; } = [];

    public IReadOnlyList<OpeningDayViewModel> Days { get; }

    /// <summary>Die Räume des gewählten Standorts, eine Zeile je Raum; die neue Zeile steht in <see cref="NewRoom"/>.</summary>
    public ObservableCollection<RoomRowViewModel> Rooms { get; } = [];

    public ObservableCollection<EquipmentRowViewModel> Equipment { get; } = [];

    /// <summary>Die Standorte wurden gespeichert (auch Räume, Checkliste und Online-Regeln); die Leiste „KI und Hilfe“ bietet dann an, eine Frage zu wiederholen.</summary>
    public event Action? Saved;

    /// <summary>Ein neuer Standort ist angelegt; Bereiche, die ihre Standorte schon geladen haben, nehmen ihn auf (<see cref="ITakesNewLocation"/>).</summary>
    public event Action<LocationDto>? LocationAdded;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool IsLoaded { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoadError))]
    public partial string? LoadError { get; private set; }

    public bool HasLoadError => LoadError is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNew))]
    [NotifyPropertyChangedFor(nameof(HasLocation))]
    [NotifyPropertyChangedFor(nameof(CanRemoveLocation))]
    [NotifyCanExecuteChangedFor(nameof(StartCloseCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteLocationCommand))]
    [NotifyPropertyChangedFor(nameof(HeadingText))]
    [NotifyPropertyChangedFor(nameof(ListChoice))]
    public partial LocationChoice? SelectedChoice { get; set; }

    /// <summary>Auswahl der Liste. Der neue Standort steht nicht in ihr: Sie zeigt dann nichts an und darf die Auswahl nicht leeren.</summary>
    public LocationChoice? ListChoice
    {
        get => IsNew ? null : SelectedChoice;
        set
        {
            if (value is not null)
            {
                SelectedChoice = value;
            }
        }
    }

    /// <summary>„Standort anlegen“ ist gewählt.</summary>
    public bool IsNew => SelectedChoice is { Id: null };

    /// <summary>Ein gespeicherter Standort ist gewählt: nur dann gibt es die Abschnitte darunter.</summary>
    public bool HasLocation => SelectedChoice is { Id: not null };

    public string HeadingText => IsNew ? T(TextKeys.Keys.Locations.View.HeadingText) : SelectedChoice?.Title ?? "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool IsSaving { get; private set; }

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial string TimeZone { get; set; } = "Europe/Vienna";

    [ObservableProperty]
    public partial string Currency { get; set; } = "EUR";

    [ObservableProperty]
    public partial RegionOption Region { get; set; }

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

    /// <summary>Anreise und Parkplätze, höchstens 500 Zeichen.</summary>
    [ObservableProperty]
    public partial string Directions { get; set; } = "";

    [ObservableProperty]
    public partial string LegalName { get; set; } = "";

    [ObservableProperty]
    public partial string VatId { get; set; } = "";

    [ObservableProperty]
    public partial string RegisterNumber { get; set; } = "";

    [ObservableProperty]
    public partial string RegisterCourt { get; set; } = "";

    /// <summary>Fehler am Namensfeld (Pflichtfeld).</summary>
    [ObservableProperty]
    public partial string? NameError { get; private set; }

    /// <summary>Fehler unter den Öffnungszeiten: ein geöffneter Tag ohne lesbaren Beginn oder lesbares Ende.</summary>
    [ObservableProperty]
    public partial string? HoursError { get; private set; }

    /// <summary>Fehler der API beim Speichern, über der Leiste.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    /// <summary>Die Bestätigung nach dem Speichern: der eine Toast der Shell.</summary>
    public ToastState Toast { get; }

    /// <summary>Das Feld, das den Fokus bekommen soll (Feldkennung oder <c>room:{id}</c>); die Ansicht setzt ihn und leert die Angabe.</summary>
    [ObservableProperty]
    public partial string? FocusTarget { get; set; }

    /// <summary>Das Feld „Logo“ des gewählten Standorts (ADR 0120): eigenes Logo oder, wenn keines da ist, das des Betriebs; ändern darf es, wer die Firmendaten ändern darf.</summary>
    [ObservableProperty]
    public partial LogoFieldViewModel? Logo { get; private set; }

    [ObservableProperty]
    public partial OnlineRulesViewModel? OnlineRules { get; private set; }

    [ObservableProperty]
    public partial RoomRowViewModel? NewRoom { get; private set; }

    [ObservableProperty]
    public partial RoomChecklistViewModel? Checklist { get; private set; }

    /// <summary>Fehler beim Speichern oder Deaktivieren eines Raums.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRoomMessage))]
    public partial string? RoomMessage { get; private set; }

    public bool HasRoomMessage => RoomMessage is not null;

    [ObservableProperty]
    public partial string NewEquipmentName { get; set; } = "";

    /// <summary>Fehler am Feld „Neues Gerät“ (masken.md, R8); verschwindet mit der nächsten Eingabe.</summary>
    [ObservableProperty]
    public partial string? NewEquipmentError { get; private set; }

    partial void OnNewEquipmentNameChanged(string value) => NewEquipmentError = null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEquipmentMessage))]
    public partial string? EquipmentMessage { get; private set; }

    public bool HasEquipmentMessage => EquipmentMessage is not null;

    /// <summary>Standorte, deren Räume und Geräte sich nicht laden ließen; für sie steht kein „Noch kein Raum angelegt“.</summary>
    private readonly HashSet<Guid> _failedResources = [];

    public bool HasResourcesError => SelectedChoice?.Id is { } id && _failedResources.Contains(id);

    /// <summary>Lädt nur Räume und Geräte des gewählten Standorts neu; die übrige Maske samt Eingaben bleibt.</summary>
    [RelayCommand]
    private async Task ReloadResourcesAsync()
    {
        if (SelectedChoice?.Id is not { } id)
        {
            return;
        }

        var result = await _api.GetAsync<LocationResources>($"api/locations/{id}/resources").ConfigureAwait(true);
        if (result.Value is not { } resources)
        {
            return;
        }

        _resources[id] = resources;
        _failedResources.Remove(id);
        OnPropertyChanged(nameof(HasResourcesError));
        if (SelectedChoice?.Id == id)
        {
            FillSections(id);
        }
    }

    public bool HasUnsavedChanges => IsLoaded && _savedSnapshot is not null && Snapshot() != _savedSnapshot;

    /// <summary>Lädt Standorte, Räume und Geräte aller Standorte, Bundesländer und Artikel; beim ersten Öffnen und über „Erneut laden“.</summary>
    [RelayCommand]
    public async Task LoadAsync()
    {
        LoadError = null;
        var locations = await _api.GetAsync<List<LocationDto>>("api/locations").ConfigureAwait(true);
        if (locations.Value is not { } list)
        {
            LoadError = locations.Error ?? T(TextKeys.Keys.Locations.View.LoadError);
            return;
        }

        // Wie im Web: was fehlt (Bundesländer, Artikel, Räume eines Standorts), bleibt leer, der Rest der Maske steht trotzdem.
        var regions = await _api.GetAsync<List<HolidayRegionDto>>("api/holidays/regions").ConfigureAwait(true);
        var articles = await _api.GetAsync<List<ArticleDto>>("api/pos/articles").ConfigureAwait(true);
        var resources = await Task.WhenAll(list.Select(l => _api.GetAsync<LocationResources>($"api/locations/{l.Id}/resources"))).ConfigureAwait(true);

        _locations.Clear();
        _locations.AddRange(list);
        _resources.Clear();
        _failedResources.Clear();
        for (var i = 0; i < list.Count; i++)
        {
            _resources[list[i].Id] = resources[i].Value ?? Empty(list[i]);
            if (resources[i].Value is null)
            {
                _failedResources.Add(list[i].Id);
            }
        }

        _articles = articles.Value ?? [];
        Regions.Clear();
        Regions.Add(RegionOption.None(Translator));
        foreach (var region in regions.Value ?? [])
        {
            Regions.Add(new RegionOption(region.Code, $"{CountryName(region.Country)}: {region.Name}"));
        }

        Choices.Clear();
        foreach (var location in list)
        {
            Choices.Add(ChoiceOf(location));
        }

        IsLoaded = true;
        SelectWithoutAsking(Choices.FirstOrDefault());
        ApplyPending();
    }

    /// <summary>Lädt nur, wenn noch nichts geladen ist (beim Öffnen des Bereichs); ein vorgemerktes Sprungziel gilt danach.</summary>
    public async Task EnsureLoadedAsync()
    {
        if (IsLoaded)
        {
            ApplyPending();
            _ = OnlineRules?.LoadPrivacyUrlAsync();
            return;
        }

        // Die Seite und ein Sprung öffnen den Bereich fast gleichzeitig: ein zweiter Aufruf wartet auf das Laden des ersten.
        var load = _loading ??= LoadAsync();
        await load.ConfigureAwait(true);
        if (ReferenceEquals(_loading, load))
        {
            _loading = null;
        }
    }

    /// <summary>Sprung aus Kalender („Raum bearbeiten“: <c>Id</c> ist der Raum) oder Assistent (<c>Location</c> und <c>Field</c>).</summary>
    public void Open(AdminTarget target)
    {
        _pending = target;
        if (IsLoaded)
        {
            ApplyPending();
        }
    }

    /// <summary>Der Sprung ohne Standort und Zeitraum (die Schnittstelle aller nativen Bereiche).</summary>
    public void Open(Guid? id, string? section, string? field) => Open(new AdminTarget(id, null, null, null, field));

    private void ApplyPending()
    {
        if (_pending is not { } target || !IsLoaded)
        {
            return;
        }

        _pending = null;
        var locationId = target.Location;
        var focus = target.Field;
        if (target.Id is { } id)
        {
            if (_resources.FirstOrDefault(r => r.Value.Rooms.Any(room => room.Id == id)) is { Value: not null } byRoom)
            {
                locationId = byRoom.Key;
                focus = $"room:{id}";
            }
            else if (_locations.Any(l => l.Id == id))
            {
                locationId = id;
            }
        }

        if (locationId is { } wanted && Choices.FirstOrDefault(c => c.Id == wanted) is { } choice)
        {
            SelectedChoice = choice;
        }

        if (focus is not null)
        {
            FocusTarget = focus;
        }
    }

    /// <summary>„Standort anlegen“ über der Liste: wählt den leeren Standort (fragt bei ungespeicherten Änderungen wie jeder Wechsel).</summary>
    [RelayCommand(CanExecute = nameof(CanCreate))]
    private void NewLocation() => SelectedChoice = _createChoice;

    /// <summary>Ab diesem Tag ist der gewählte Standort geschlossen (<c>ClosedFrom</c> der API); leer, solange er offen ist.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsClosed))]
    [NotifyPropertyChangedFor(nameof(ClosedText))]
    [NotifyPropertyChangedFor(nameof(CloseMenuText))]
    public partial DateOnly? ClosedFrom { get; private set; }

    public bool IsClosed => ClosedFrom is not null;

    /// <summary>Hinweis über dem Formular eines geschlossenen Standorts.</summary>
    public string ClosedText => ClosedFrom is { } date
        ? T(TextKeys.Keys.Locations.View.ClosedHint, new { date = DisplayFormats.Current.Date(date) })
        : "";

    /// <summary>Erster Eintrag im Menü „⋯“ des Standorts: „Schließen ab Datum …“, bei einem geschlossenen „Wieder öffnen“.</summary>
    public string CloseMenuText => IsClosed ? T(TextKeys.Keys.Locations.View.CloseMenuText) : T(TextKeys.Keys.Locations.View.CloseMenuText2);

    /// <summary>Schließen und Löschen darf nur, wer Standorte anlegen darf (ManageOrganization), und nur bei einem gespeicherten Standort.</summary>
    public bool CanRemoveLocation => CanCreate && HasLocation;

    /// <summary>Die Zeile „Schließen ab“ ist offen (Menü „⋯“ › „Schließen ab Datum …“).</summary>
    [ObservableProperty]
    public partial bool IsClosing { get; private set; }

    [ObservableProperty]
    public partial DateOnly? CloseDate { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCloseDateError))]
    public partial string? CloseDateError { get; private set; }

    public bool HasCloseDateError => CloseDateError is not null;

    /// <summary>Menü „⋯“ › „Schließen ab Datum …“ öffnet die Zeile mit dem Datum; bei einem geschlossenen Standort heißt der Eintrag „Wieder öffnen“ und öffnet ihn gleich.</summary>
    [RelayCommand(CanExecute = nameof(CanRemoveLocation))]
    private async Task StartCloseAsync()
    {
        if (IsClosed)
        {
            await ReopenAsync().ConfigureAwait(true);
            return;
        }

        CloseDateError = null;
        CloseDate ??= DateOnly.FromDateTime(DateTime.Today);
        IsClosing = true;
    }

    [RelayCommand]
    private void CancelClose()
    {
        IsClosing = false;
        CloseDateError = null;
    }

    /// <summary>„Schließen“ in der Zeile: <c>POST api/locations/{id}/close</c>; die API lehnt ab, solange ab dem Tag noch Termine am Standort liegen oder es der letzte offene wäre, die Meldung steht an der Zeile.</summary>
    [RelayCommand]
    private async Task ConfirmCloseAsync()
    {
        if (SelectedChoice is not { Id: { } id } choice)
        {
            return;
        }

        if (CloseDate is not { } date)
        {
            CloseDateError = T(TextKeys.Keys.Locations.View.CloseDateError, new { example = DateInputParser.Format(new DateOnly(2026, 12, 1)) });
            return;
        }

        var result = await _api.PostAsync<LocationDto>($"api/locations/{id}/close", new LocationCloseInput(date)).ConfigureAwait(true);
        if (result.Value is not { } saved)
        {
            CloseDateError = result.Error ?? T(TextKeys.Keys.Locations.View.CloseDateError2);
            return;
        }

        IsClosing = false;
        CloseDateError = null;
        TakeClosedState(choice, saved);
    }

    private async Task ReopenAsync()
    {
        if (SelectedChoice is not { Id: { } id } choice)
        {
            return;
        }

        var result = await _api.PostAsync<LocationDto>($"api/locations/{id}/reopen", new { }).ConfigureAwait(true);
        if (result.Value is not { } saved)
        {
            Error = result.Error ?? T(TextKeys.Keys.Locations.View.Error);
            return;
        }

        TakeClosedState(choice, saved);
        Saved?.Invoke();
    }

    /// <summary>Übernimmt nur den Stand „geschlossen ab“ der API; die anderen Felder des Formulars bleiben, wie die Person sie gerade hat.</summary>
    private void TakeClosedState(LocationChoice choice, LocationDto saved)
    {
        var index = _locations.FindIndex(l => l.Id == saved.Id);
        _locations[index] = _locations[index] with { ClosedFrom = saved.ClosedFrom };
        _resources[saved.Id] = _resources[saved.Id] with { Location = _locations[index] };
        choice.Note = ClosedNote(saved.ClosedFrom);
        ClosedFrom = saved.ClosedFrom;
        Saved?.Invoke();
    }

    /// <summary>„Löschen …“ im Menü „⋯“ des Standorts (ADR 0099): die API zählt, was daran hängt; der Dialog nennt es und bietet „Schließen ab Datum …“ an.</summary>
    [RelayCommand(CanExecute = nameof(CanRemoveLocation))]
    private async Task DeleteLocationAsync()
    {
        if (SelectedChoice is not { Id: { } id } choice)
        {
            return;
        }

        Error = null;
        var outcome = await DeletionDialog.AskAsync(_api, Dialogs, $"api/locations/{id}/deletion-check", choice.Title).ConfigureAwait(true);
        if (outcome.Error is not null)
        {
            Error = outcome.Error;
        }
        else if (outcome.Choice == DeletionChoice.Alternative)
        {
            await StartCloseAsync().ConfigureAwait(true);
        }
        else if (outcome.Choice == DeletionChoice.Delete)
        {
            var result = await _api.DeleteAsync<object>($"api/locations/{id}").ConfigureAwait(true);
            if (!result.Ok)
            {
                Error = result.Error ?? T(TextKeys.Keys.Locations.View.Error2);
                return;
            }

            _locations.RemoveAll(l => l.Id == id);
            _resources.Remove(id);
            Choices.Remove(choice);
            SelectWithoutAsking(Choices.FirstOrDefault());
            Saved?.Invoke();
        }
    }

    private bool CanSave => !IsSaving && IsLoaded;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync() => await SaveChangesAsync().ConfigureAwait(true);

    public async Task<bool> SaveChangesAsync()
    {
        if (IsSaving || !IsLoaded || SelectedChoice is not { } choice)
        {
            return false;
        }

        if (Name.Trim().Length == 0)
        {
            NameError = T(TextKeys.Keys.Locations.View.NameError);
            FocusTarget = NameField;
            return false;
        }

        if (Days.Any(d => d.IsIncomplete))
        {
            HoursError = T(TextKeys.Keys.Locations.View.HoursError);
            FocusTarget = OpeningHoursField;
            return false;
        }

        NameError = null;
        HoursError = null;
        Error = null;
        IsSaving = true;
        var input = Input() with { Name = Name.Trim() };
        var result = choice.Id is { } id
            ? await _api.PutAsync<LocationDto>($"api/locations/{id}", input).ConfigureAwait(true)
            : await _api.PostAsync<LocationDto>("api/locations", input).ConfigureAwait(true);
        IsSaving = false;
        if (result.Value is not { } saved)
        {
            Error = result.Error ?? T(TextKeys.Keys.Locations.View.Error3);
            return false;
        }

        if (choice.Id is null)
        {
            AddLocation(saved);
        }
        else
        {
            _locations[_locations.FindIndex(l => l.Id == saved.Id)] = saved;
            choice.Title = saved.Name;
            _resources[saved.Id] = _resources[saved.Id] with { Location = saved };
            Apply(saved);
            OnPropertyChanged(nameof(HeadingText));
        }

        Toast.ShowSaved(T(TextKeys.Keys.Common.State.Saved));
        Saved?.Invoke();
        return true;
    }

    [RelayCommand]
    public void Discard()
    {
        if (SelectedChoice is not { } choice)
        {
            return;
        }

        if (choice.Id is { } id && _locations.Find(l => l.Id == id) is { } location)
        {
            Apply(location);
        }
        else
        {
            ApplyNew();
        }

        NameError = null;
        HoursError = null;
        Error = null;
    }

    [RelayCommand]
    private void CloseError() => Error = null;

    partial void OnSelectedChoiceChanged(LocationChoice? oldValue, LocationChoice? newValue)
    {
        if (_reverting || newValue is null)
        {
            return;
        }

        if (!_switching && oldValue is not null && HasUnsavedChanges)
        {
            // Erst fragen, dann wechseln: die Liste bleibt beim alten Standort, bis die Antwort da ist.
            ReturnTo(oldValue);
            _ = LeaveAsync(newValue);
            return;
        }

        ApplyChoice(newValue);
    }

    private async Task LeaveAsync(LocationChoice target)
    {
        if (await UnsavedChanges.ConfirmLeaveAsync(Dialogs, this).ConfigureAwait(true))
        {
            SelectWithoutAsking(target);
        }
    }

    private void SelectWithoutAsking(LocationChoice? choice)
    {
        _switching = true;
        try
        {
            if (SelectedChoice == choice && choice is not null)
            {
                ApplyChoice(choice);
            }
            else
            {
                SelectedChoice = choice;
            }
        }
        finally
        {
            _switching = false;
        }
    }

    /// <summary>
    /// Zurück zum Standort, der gefragt hat. Kam der Wechsel aus der Liste, übernimmt sie einen Wert, den das Modell noch während ihrer eigenen Auswahl zurücksetzt,
    /// nicht; deshalb erst danach (gepostet), dann sieht sie eine echte Änderung.
    /// </summary>
    private void ReturnTo(LocationChoice choice)
    {
        void Return()
        {
            _reverting = true;
            SelectedChoice = choice;
            _reverting = false;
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

    private void ApplyChoice(LocationChoice choice)
    {
        NameError = null;
        HoursError = null;
        Error = null;
        IsClosing = false;
        CloseDateError = null;
        CloseDate = null;
        RoomMessage = null;
        EquipmentMessage = null;
        NewEquipmentName = "";
        ResetFormer();
        OnPropertyChanged(nameof(HasResourcesError));
        Rooms.Clear();
        Equipment.Clear();
        if (choice.Id is { } id && _locations.Find(l => l.Id == id) is { } location)
        {
            Apply(location);
            Logo = new LogoFieldViewModel(_api, id, _user.Rights.Contains(AccessRight.ManageOrganization), Toast, Translator) { Dialogs = Dialogs };
            _ = Logo.LoadAsync();
            if (_onlineBookingOn)
            {
                OnlineRules = new OnlineRulesViewModel(_api, id, _user.Rights.Contains(AccessRight.ManageLocation), Toast) { Dialogs = Dialogs };
                OnlineRules.Saved += () => Saved?.Invoke();
                _ = OnlineRules.LoadAsync();
            }

            Checklist = new RoomChecklistViewModel(_api, Toast, Translator) { Dialogs = Dialogs };
            Checklist.Saved += () => Saved?.Invoke();
            FillSections(id);
        }
        else
        {
            ApplyNew();
            Logo = null;
            OnlineRules = null;
            Checklist = null;
            NewRoom = null;
        }
    }

    /// <summary>Baut Räume, neue Zeile, Checkliste und Geräte aus dem Stand des Standorts; Zeilen mit eigenen Änderungen behalten ihre Eingabe.</summary>
    private void FillSections(Guid locationId)
    {
        var resources = _resources[locationId];
        var currency = _locations.Find(l => l.Id == locationId)?.Currency;
        List<ArticleOption> articles = [ArticleOption.None(Translator), .. _articles.Select(a => ArticleOption.From(a, currency))];
        var wanted = resources.Rooms.Select(r => r.Id).ToHashSet();
        for (var i = Rooms.Count - 1; i >= 0; i--)
        {
            if (Rooms[i].Id is not { } id || !wanted.Contains(id))
            {
                Rooms.RemoveAt(i);
            }
        }

        foreach (var room in resources.Rooms)
        {
            if (Rooms.FirstOrDefault(r => r.Id == room.Id) is { } row)
            {
                row.Rebase(room);
            }
            else
            {
                Rooms.Add(new RoomRowViewModel(room, articles, SaveRoomAsync, DeactivateRoomAsync, DeleteRoomAsync, Translator));
            }
        }

        NewRoom = new RoomRowViewModel(null, articles, SaveRoomAsync, null, translator: Translator);
        Checklist?.SetRooms(resources.Rooms);
        Equipment.Clear();
        foreach (var item in resources.Equipment)
        {
            Equipment.Add(new EquipmentRowViewModel(item, RemoveEquipmentAsync, DeleteEquipmentAsync, Translator));
        }
    }

    private async Task SaveRoomAsync(RoomRowViewModel row)
    {
        if (SelectedChoice?.Id is not { } locationId)
        {
            return;
        }

        RoomMessage = null;
        if (row.Name.Trim().Length == 0)
        {
            row.NameError = T(TextKeys.Keys.Locations.View.NameError2);
            RoomMessage = T(TextKeys.Keys.Locations.View.RoomMessage3);
            FocusTarget = row.Id is { } roomId ? $"room:{roomId}" : RoomsField;
            return;
        }

        var result = row.Id is { } id
            ? await _api.PutAsync<RoomDto>($"api/rooms/{id}", row.Input()).ConfigureAwait(true)
            : await _api.PostAsync<RoomDto>($"api/locations/{locationId}/rooms", row.Input()).ConfigureAwait(true);
        if (result.Value is not { } saved)
        {
            RoomMessage = result.Error ?? T(TextKeys.Keys.Locations.View.RoomMessage4);
            return;
        }

        var rooms = _resources[locationId].Rooms.ToList();
        var index = rooms.FindIndex(r => r.Id == saved.Id);
        if (index >= 0)
        {
            rooms[index] = saved;
        }
        else
        {
            rooms.Add(saved);
        }

        _resources[locationId] = _resources[locationId] with { Rooms = rooms };
        FillSections(locationId);
        Saved?.Invoke();
    }

    private async Task DeactivateRoomAsync(RoomRowViewModel row)
    {
        if (SelectedChoice?.Id is not { } locationId || row.Id is not { } id)
        {
            return;
        }

        RoomMessage = null;
        var result = await _api.DeleteAsync<object>($"api/rooms/{id}").ConfigureAwait(true);
        if (!result.Ok)
        {
            RoomMessage = result.Error ?? T(TextKeys.Keys.Locations.View.RoomMessage5);
            return;
        }

        if (_resources[locationId].Rooms.FirstOrDefault(r => r.Id == id) is { } removed)
        {
            AddFormerRoom(removed);
        }

        _resources[locationId] = _resources[locationId] with { Rooms = [.. _resources[locationId].Rooms.Where(r => r.Id != id)] };
        FillSections(locationId);
    }

    /// <summary>„Löschen …“ am Raum (ADR 0099): Räume bleiben für Termine, Belege und Auswertungen im Stamm; der Dialog nennt, was daran hängt, und bietet „Nicht mehr verwenden“ an.</summary>
    private async Task DeleteRoomAsync(RoomRowViewModel row)
    {
        if (row.Id is not { } id)
        {
            return;
        }

        RoomMessage = null;
        var outcome = await DeletionDialog.AskAsync(_api, Dialogs, $"api/rooms/{id}/deletion-check", row.Name).ConfigureAwait(true);
        if (outcome.Error is not null)
        {
            RoomMessage = outcome.Error;
        }
        else if (outcome.Choice == DeletionChoice.Alternative)
        {
            await DeactivateRoomAsync(row).ConfigureAwait(true);
        }
    }

    /// <summary>„Löschen …“ am Gerät: wie beim Raum, ein Gerät bleibt für Termine im Stamm.</summary>
    private async Task DeleteEquipmentAsync(EquipmentRowViewModel row)
    {
        EquipmentMessage = null;
        var outcome = await DeletionDialog.AskAsync(_api, Dialogs, $"api/equipment/{row.Id}/deletion-check", row.Name).ConfigureAwait(true);
        if (outcome.Error is not null)
        {
            EquipmentMessage = outcome.Error;
        }
        else if (outcome.Choice == DeletionChoice.Alternative)
        {
            await RemoveEquipmentAsync(row).ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private async Task AddEquipmentAsync()
    {
        if (SelectedChoice?.Id is not { } locationId)
        {
            return;
        }

        if (NewEquipmentName.Trim().Length == 0)
        {
            NewEquipmentError = T(TextKeys.Keys.Locations.View.NewEquipmentError);
            FocusTarget = EquipmentField;
            return;
        }

        EquipmentMessage = null;
        var result = await _api.PostAsync<EquipmentDto>($"api/locations/{locationId}/equipment", new EquipmentInput(NewEquipmentName.Trim())).ConfigureAwait(true);
        if (result.Value is not { } saved)
        {
            EquipmentMessage = result.Error ?? T(TextKeys.Keys.Locations.View.EquipmentMessage3);
            return;
        }

        _resources[locationId] = _resources[locationId] with { Equipment = [.. _resources[locationId].Equipment, saved] };
        NewEquipmentName = "";
        Equipment.Add(new EquipmentRowViewModel(saved, RemoveEquipmentAsync, DeleteEquipmentAsync, Translator));
    }

    private async Task RemoveEquipmentAsync(EquipmentRowViewModel row)
    {
        if (SelectedChoice?.Id is not { } locationId)
        {
            return;
        }

        EquipmentMessage = null;
        var result = await _api.DeleteAsync<object>($"api/equipment/{row.Id}").ConfigureAwait(true);
        if (!result.Ok)
        {
            EquipmentMessage = result.Error ?? T(TextKeys.Keys.Locations.View.EquipmentMessage4);
            return;
        }

        if (_resources[locationId].Equipment.FirstOrDefault(e => e.Id == row.Id) is { } removed)
        {
            AddFormerEquipment(removed);
        }

        _resources[locationId] = _resources[locationId] with { Equipment = [.. _resources[locationId].Equipment.Where(e => e.Id != row.Id)] };
        Equipment.Remove(row);
    }

    private LocationChoice ChoiceOf(LocationDto location) => new(location.Id, location.Name) { Note = ClosedNote(location.ClosedFrom) };

    private string? ClosedNote(DateOnly? closedFrom) => closedFrom is { } date ? T(TextKeys.Keys.Locations.View.ClosedFromNote, new { date = DisplayFormats.Current.Date(date) }) : null;

    private string CountryName(FiscalCountry country) => country switch
    {
        FiscalCountry.AT => T(TextKeys.Keys.Locations.Country.Austria),
        FiscalCountry.DE => T(TextKeys.Keys.Locations.Country.Germany),
        FiscalCountry.CH => T(TextKeys.Keys.Locations.Country.Switzerland),
        _ => country.ToString(),
    };

    /// <summary>Ein neu angelegter Standort kommt ans Ende der Liste und ist gewählt; die Maske steht danach auf seinem gespeicherten Stand.</summary>
    private void AddLocation(LocationDto saved)
    {
        _locations.Add(saved);
        _resources[saved.Id] = Empty(saved);
        var choice = ChoiceOf(saved);
        Choices.Add(choice);
        SelectWithoutAsking(choice);
        if (_user.Access?.AllLocations == true)
        {
            // Wer nur einzelne Standorte sieht, bekommt den neuen auch vom Server nicht.
            LocationAdded?.Invoke(saved);
        }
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

        FormChanged();
    }

    private void FormChanged()
    {
        if (_applying)
        {
            return;
        }

        HoursError = null;
        OnPropertyChanged(nameof(HasUnsavedChanges));
    }

    private void Apply(LocationDto location)
    {
        _applying = true;
        if (!TimeZones.Contains(location.TimeZone))
        {
            TimeZones.Add(location.TimeZone);
        }

        if (location.Region is { } code && Regions.All(r => r.Code != code))
        {
            Regions.Add(new RegionOption(code, code));
        }

        var contact = location.Contact ?? LocationContact.Empty;
        var company = location.Company ?? LocationCompany.Empty;
        ClosedFrom = location.ClosedFrom;
        Name = location.Name;
        TimeZone = location.TimeZone;
        Currency = location.Currency;
        Region = Regions.FirstOrDefault(r => r.Code == location.Region) ?? RegionOption.None(Translator);
        Street = contact.Street ?? "";
        PostalCode = contact.PostalCode ?? "";
        City = contact.City ?? "";
        Phone = contact.Phone ?? "";
        Email = contact.Email ?? "";
        Directions = contact.Directions ?? "";
        LegalName = company.LegalName ?? "";
        VatId = company.VatId ?? "";
        RegisterNumber = company.CompanyRegisterNumber ?? "";
        RegisterCourt = company.CompanyRegisterCourt ?? "";
        foreach (var day in Days)
        {
            day.Apply(location.OpeningHours);
        }

        _savedSnapshot = Snapshot();
        _applying = false;
        OnPropertyChanged(nameof(HasUnsavedChanges));
    }

    /// <summary>Ein neuer Standort startet wie im Web: Wien, Euro, Montag bis Samstag 09:00 bis 20:00.</summary>
    private void ApplyNew() => Apply(new LocationDto(Guid.Empty, "", "Europe/Vienna", "EUR",
        [.. Weekdays.Take(6).Select(day => new OpeningHours(day, new TimeOnly(9, 0), new TimeOnly(20, 0)))], null, LocationContact.Empty, LocationCompany.Empty));

    /// <summary>Was gespeichert würde; leere Felder heißen „keine Angabe“ wie im Web (<c>e.target.value || null</c>).</summary>
    private LocationInput Input() => new(Name, TimeZone, Currency, [.. Days.SelectMany(d => d.Hours())], Region.Code,
        new LocationContact(Value(Street), Value(PostalCode), Value(City), Value(Phone), Value(Email), Value(Directions)),
        new LocationCompany(Value(LegalName), Value(VatId), Value(RegisterNumber), Value(RegisterCourt)));

    private string Snapshot() => JsonSerializer.Serialize(Input(), ApiJson.Options) + "|" + string.Join(';', Days.Select(d => d.Signature));

    private static LocationResources Empty(LocationDto location) => new(location, [], [], [], [], []);

    private static string? Value(string text) => text.Length == 0 ? null : text;
}

/// <summary>Ein Gerät des Standorts in der Liste; „Nicht mehr verwenden“ nimmt es aus der Planung, „Löschen …“ zeigt, was daran hängt (ADR 0099).</summary>
public sealed partial class EquipmentRowViewModel(EquipmentDto equipment, Func<EquipmentRowViewModel, Task> remove, Func<EquipmentRowViewModel, Task>? delete = null, ITranslator? translator = null)
    : LocalizedViewModel(translator, nameof(EquipmentRowViewModel.RemoveName))
{
    public Guid Id { get; } = equipment.Id;

    public string Name { get; } = equipment.Name;

    public string RemoveName => T(TextKeys.Keys.Locations.Equipment.RemoveName, new { name = Name });

    [RelayCommand]
    private Task RemoveAsync() => remove(this);

    [RelayCommand]
    private Task DeleteAsync() => delete is null ? Task.CompletedTask : delete(this);
}
