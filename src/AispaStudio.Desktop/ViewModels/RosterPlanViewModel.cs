using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Eine Zelle im Dienstplan: ein Tag einer Person mit Diensten, Entwurf und Warnungen; ein Klick öffnet den Tag zum Planen.</summary>
public sealed partial class RosterCellViewModel : ObservableObject
{
    public RosterCellViewModel(RosterRowViewModel row, RosterCell cell, IReadOnlyList<string> lines, IReadOnlyList<RosterChipViewModel> chips, Action<RosterRowViewModel, RosterCellViewModel> open, bool canOpen,
        ITranslator? translator = null)
    {
        _texts = translator ?? Translations.German;
        Row = row;
        Cell = cell;
        Lines = lines;
        Warnings = cell.Warnings;
        IsDraft = cell.Draft;
        IsPlanned = cell.Source == RosterSource.Plan;
        HasLines = lines.Count > 0;
        IsAbsence = cell.Entries.Count > 0 && cell.Entries.All(e => e.Kind != RosterKind.Work);
        Chips = ShowsChips ? chips : [];
        CanOpen = canOpen;
        OpenCommand = new RelayCommand(() => open(row, this), () => canOpen);
    }

    private readonly ITranslator _texts;

    public RosterRowViewModel Row { get; }

    public RosterCell Cell { get; }

    public IReadOnlyList<string> Lines { get; }

    public IReadOnlyList<string> Warnings { get; }

    public bool HasLines { get; }

    /// <summary>Ein freier Tag ohne Eintrag: die Zelle zeigt ein schwaches „frei“ statt eines leeren Kastens.</summary>
    public bool IsFree => !HasLines;

    /// <summary>Urlaub, Krank, Frei oder Schulung den ganzen Tag: der Balken der Zeile zeichnet ihn über die Tage, die Zelle selbst bleibt leer.</summary>
    public bool IsAbsence { get; }

    /// <summary>Dienste als Chips; Abwesenheiten zeichnet der Balken.</summary>
    public bool ShowsChips => HasLines && !IsAbsence;

    public IReadOnlyList<RosterChipViewModel> Chips { get; }

    /// <summary>Die Spalte von heute (am Standort), nur in der Woche, die heute enthält.</summary>
    public bool IsToday { get; init; }

    public bool HasWarnings => Warnings.Count > 0;

    public bool IsDraft { get; }

    /// <summary>Für diesen Tag geplant, sonst gilt die Wochenarbeitszeit.</summary>
    public bool IsPlanned { get; }

    public bool CanOpen { get; }

    public string AutomationName => string.Join(". ", Warnings.Select(w => _texts.Translate(TextKeys.Keys.Roster.Cell.Warning, new { warning = w })).Prepend(DayName));

    private string DayName => _texts.Translate((IsToday, IsDraft) switch
    {
        (true, true) => TextKeys.Keys.Roster.Cell.NameTodayDraft,
        (true, false) => TextKeys.Keys.Roster.Cell.NameToday,
        (false, true) => TextKeys.Keys.Roster.Cell.NameDraft,
        _ => TextKeys.Keys.Roster.Cell.Name,
    }, new
    {
        name = Row.Name,
        day = DayLayout.ShortDay(Cell.Date),
        plan = HasLines ? string.Join(", ", Lines) : _texts.Translate(TextKeys.Keys.Roster.Cell.NotPlanned),
    });

    public IRelayCommand OpenCommand { get; }

    /// <summary>Der Tag ist im Editor offen.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; set; }
}

/// <summary>
/// Ein Dienst als Chip (Brief 5.8): Zeit und, bei einem Dienst an einem anderen Standort, dessen Name als zweite Zeile; <c>IsPlanned</c> hebt Dienste hervor, die für genau diesen Tag geplant sind
/// (sonst gilt die Wochenarbeitszeit). Die Farbe der Person trägt der Chip nicht, sie steht als Punkt vor dem Namen.
/// </summary>
public sealed record RosterChipViewModel(string Time, string Location, bool IsPlanned)
{
    public bool IsElsewhere => Location.Length > 0;

    /// <summary>Zeit und Standort in einer Zeile, für die Namen der Zelle (Screenreader) und <c>Lines</c>.</summary>
    public string Text => IsElsewhere ? $"{Time} {Location}" : Time;
}

/// <summary>Ein Balken über mehrere Tage einer Zeile: „Urlaub Di–Fr“ (Spalte 0 bis 6, Breite in Tagen).</summary>
public sealed record RosterBarViewModel(int Column, int Span, string Text, RosterKind Kind)
{
    public bool IsVacation => Kind == RosterKind.Vacation;

    public bool IsSick => Kind == RosterKind.Sick;

    public bool IsTraining => Kind == RosterKind.Training;

    /// <summary>„Frei“ ist Text ohne Fläche (Brief 5.8).</summary>
    public bool IsDayOff => Kind == RosterKind.DayOff;

    /// <summary>Über einen Tag steht der Text zentriert, über mehrere Tage linksbündig.</summary>
    public bool IsSingleDay => Span == 1;
}

/// <summary>Kopf einer Tagesspalte; die Spalte von heute ist hervorgehoben.</summary>
public sealed record RosterHeadViewModel(string Text, bool IsToday)
{
    /// <summary>Was im Kopf steht: der Tag, für heute mit dem Wort davor; geschützte Leerzeichen halten Wochentag und Datum zusammen, damit eine schmale Spalte nach dem Punkt umbricht.</summary>
    public string Label => IsToday ? (Translator ?? Translations.German).Translate(TextKeys.Keys.Roster.Head.Today, new { date = Text.Replace(' ', '\u00A0') }) : Text;

    /// <summary>Übersetzer des Plans; ohne Angabe Deutsch.</summary>
    public ITranslator? Translator { private get; init; }

    /// <summary>Nur der Wochentag („Mo.“), als Spaltenkopf der Besetzungsmatrix.</summary>
    public string Weekday => Text.Split(' ')[0];
}

/// <summary>Besetzung eines Tages: die Zahl der Personen im Dienst am Standort.</summary>
public sealed record RosterCoverageViewModel(string Text, bool IsToday, ITranslator? Translator = null)
{
    private ITranslator Texts => Translator ?? Translations.German;

    /// <summary>Niemand im Dienst: die Zahl steht schwach (fg-2, Gewicht 400), die übrigen als Summe (14/600).</summary>
    public bool IsZero => Text == "0";

    public string AutomationName => IsToday
        ? Texts.Translate(TextKeys.Keys.Roster.Coverage.OnDutyToday, new { number = Text })
        : Texts.Translate(TextKeys.Keys.Roster.Coverage.OnDuty, new { number = Text });
}

/// <summary>Eine Zeile im Dienstplan: eine Person mit sieben Tagen, den Balken für Abwesenheiten und den Stunden der Woche gegen die Wochenarbeitszeit.</summary>
public sealed class RosterRowViewModel
{
    private readonly bool _hasTarget;
    private readonly ITranslator _texts;

    public RosterRowViewModel(RosterRow row, bool showsName, bool canOpenPerson, Action<Guid> openPerson, double? targetHours = null, ITranslator? translator = null)
    {
        _texts = translator ?? Translations.German;
        ShowsName = showsName;
        Id = row.EmployeeId;
        Name = row.DisplayName;
        Color = row.Color;
        var german = CultureInfo.GetCultureInfo("de-AT");
        var planned = row.PlannedHours.ToString("0.##", german);
        _hasTarget = targetHours is > 0;
        var target = targetHours is > 0 ? targetHours.Value.ToString("0.##", german) : null;
        HoursText = target is null ? $"{planned} h" : $"{planned} / {target} h";
        Warnings = row.Warnings;
        CanOpenPerson = canOpenPerson;
        OpenPersonCommand = new RelayCommand(() => openPerson(row.EmployeeId), () => canOpenPerson);
    }

    public Guid Id { get; }

    public string Name { get; }

    /// <summary>Farbe der Person, ein Hex-Wert; die Oberfläche bindet ihn an den Punkt vor dem Namen.</summary>
    public string Color { get; }

    public string HoursText { get; }

    /// <summary>Was „8 / 40 h“ heißt: geplant in dieser Woche, gegen die Wochenarbeitszeit (Soll), wenn die Person eine hat.</summary>
    public string HoursTip => _hasTarget
        ? _texts.Translate(TextKeys.Keys.Roster.Row.HoursOfTarget)
        : _texts.Translate(TextKeys.Keys.Roster.Row.Hours);

    public IReadOnlyList<string> Warnings { get; }

    public bool HasWarnings => Warnings.Count > 0;

    /// <summary>Hinweis zur Person als Symbol neben dem Namen (R05 Slice 111).</summary>
    public string? NoteText { get; init; }

    public bool HasNote => NoteText is not null;

    public IReadOnlyList<RosterCellViewModel> Cells { get; set; } = [];

    /// <summary>Abwesenheiten über aufeinanderfolgende Tage derselben Art, je ein Balken.</summary>
    public IReadOnlyList<RosterBarViewModel> Bars { get; set; } = [];

    /// <summary>Im Wochenplan ist der Name ein Knopf, der die Personenkarte öffnet (wenn die Person Personen sehen darf), sonst nur Text.</summary>
    public bool CanOpenPerson { get; }

    /// <summary>Auf der Karte einer Person steht ihr Name schon darüber.</summary>
    public bool ShowsName { get; }

    /// <summary>Breite der Spalte links: mit Namen 160, auf der Karte nur Platz für die Stunden.</summary>
    public double NameColumnWidth => RosterPlanViewModel.NameColumnWidthFor(ShowsName);

    public bool IsPlainName => !CanOpenPerson;

    public string OpenPersonName => _texts.Translate(TextKeys.Keys.Roster.Row.OpenPerson, new { name = Name });

    public IRelayCommand OpenPersonCommand { get; }
}

/// <summary>
/// Dienstplan einer Woche (R05 Slice 99, Ä191, Ä250): Standort, Wochenwahl, Legende, eine Zeile je Person mit sieben Zellen und der Stundensumme, Entwürfe veröffentlichen oder
/// verwerfen und der geöffnete Tag (<see cref="RosterDayEditorViewModel"/>). Ohne <c>employeeId</c> ist es der Wochenplan für alle (im Bereich Team), mit ihr die Karte einer Person
/// (Reiter „Dienstplan und Abwesenheit“; die API liefert dann nur diese Person, auch ohne Dienst am Standort). Die App zeichnet nur: Regeln, Warnungen und Termine außerhalb eines
/// Dienstes kommen von der API. Vorbild: <c>web/src/roster/RosterPage.tsx</c>.
/// </summary>
public sealed partial class RosterPlanViewModel : LocalizedViewModel, IEditableArea
{
    private readonly TeamContext _context;
    private readonly Guid? _employeeId;
    private readonly SynchronizationContext? _ui = SynchronizationContext.Current;
    private RosterWeek? _week;
    private int _version;
    private bool _loaded;
    private bool _reverting;

    public RosterPlanViewModel(TeamContext context, Guid? employeeId, Guid? preferredLocation = null)
        : base(context.Translator, nameof(Title), nameof(EmptyText), nameof(DraftBandText), nameof(RequestsButtonName), nameof(WeekTitle))
    {
        _context = context;
        _employeeId = employeeId;
        Locations = [.. context.Data.Locations.Select(l => new Choice(l.Id, l.Name))];
        _reverting = true;
        SelectedLocation = Locations.FirstOrDefault(l => l.Id == preferredLocation) ?? (Locations.Count > 0 ? Locations[0] : null);
        _reverting = false;
        WeekStart = MondayOf(TodayAt(SelectedLocation?.Id));
    }

    /// <summary>Name der Maske in der Rückfrage.</summary>
    public string Title => T(TextKeys.Keys.Roster.Area.Title);

    /// <summary>Planen (und Entwürfe veröffentlichen) darf nur, wer Standorte verwaltet; alle anderen sehen den Plan.</summary>
    public bool IsEditable => _context.CanPlan;

    /// <summary>Auf der Personenkarte: nur diese Person, ohne Namen und ohne Veröffentlichen.</summary>
    public bool IsCard => _employeeId is not null;

    public bool ShowsNames => !IsCard;

    public double NameColumnWidth => NameColumnWidthFor(ShowsNames);

    internal static double NameColumnWidthFor(bool showsName) => showsName ? 160 : 72;

    public IReadOnlyList<Choice> Locations { get; }

    [ObservableProperty]
    public partial Choice? SelectedLocation { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WeekTitle))]
    public partial DateOnly WeekStart { get; private set; }

    public string WeekTitle => T(TextKeys.Keys.Roster.Week.Title, new { day = DayLayout.ShortDay(WeekStart) });

    [ObservableProperty]
    public partial IReadOnlyList<RosterHeadViewModel> Heads { get; private set; } = [];

    /// <summary>Index der Spalte von heute (0 bis 6); die Ansicht legt den Streifen dorthin, wenn die Woche heute enthält (HasToday).</summary>
    [ObservableProperty]
    public partial int TodayColumn { get; private set; }

    [ObservableProperty]
    public partial bool HasToday { get; private set; }

    /// <summary>Zeile „Besetzung“: die Zahl der Personen im Dienst je Tag. Eine Warnung gibt es nicht, solange keine Mindestbesetzung hinterlegt werden kann.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<RosterCoverageViewModel> Coverage { get; private set; } = [];

    /// <summary>Auf der Karte einer Person gibt es nichts zu zählen.</summary>
    public bool ShowsCoverage => ShowsNames && Rows.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty), nameof(ShowsCoverage))]
    public partial IReadOnlyList<RosterRowViewModel> Rows { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial bool IsLoaded { get; private set; }

    public bool IsEmpty => IsLoaded && Rows.Count == 0 && !HasLoadError;

    public string EmptyText => SelectedLocation is null ? T(TextKeys.Keys.Roster.Plan.EmptyText) : T(TextKeys.Keys.Roster.Plan.EmptyText2);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoadError), nameof(IsEmpty))]
    public partial string? LoadError { get; private set; }

    public bool HasLoadError => LoadError is not null;

    /// <summary>Entwürfe dieser Woche am gewählten Standort (nur im Wochenplan veröffentlichen oder verwerfen).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanPublish), nameof(DraftBandText))]
    public partial int DraftCount { get; private set; }

    public bool CanPublish => IsEditable && !IsCard && DraftCount > 0;

    /// <summary>Text des Bandes über der Woche; „Veröffentlichen“ und „Verwerfen“ stehen als Knöpfe daneben.</summary>
    public string DraftBandText => DraftCount == 1 ? T(TextKeys.Keys.Roster.Plan.DraftBandText) : T(TextKeys.Keys.Roster.Plan.DraftBandText2, new { draftCount = DraftCount });

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLastPublished), nameof(ShowsLastPublishedLine), nameof(LastPublishedLine))]
    public partial string? LastPublishedText { get; private set; }

    public bool HasLastPublished => LastPublishedText is not null;

    /// <summary>Wer veröffentlichen darf, sieht Band und Zeile „Zuletzt veröffentlicht“ immer am selben Platz (T-121); ohne Entwurf bleiben sie leer, damit der Plan nicht um ihre Höhe springt.</summary>
    public bool ReservesDraftBand => IsEditable && !IsCard;

    public bool ShowsLastPublishedLine => HasLastPublished || ReservesDraftBand;

    /// <summary>Die Zeile, bei reserviertem Platz ohne Text ein geschütztes Leerzeichen, damit sie ihre Höhe behält.</summary>
    public string LastPublishedLine => LastPublishedText ?? " ";

    /// <summary>Ergebnis der Veröffentlichung: Tage, kurzfristige Änderungen und Termine außerhalb eines Dienstes.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPublishMessage))]
    public partial string? PublishMessage { get; private set; }

    public bool HasPublishMessage => PublishMessage is not null;

    [ObservableProperty]
    public partial InfoBarSeverity PublishSeverity { get; private set; } = InfoBarSeverity.Success;

    /// <summary>Fehler beim Veröffentlichen oder Verwerfen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    /// <summary>Der geöffnete Tag; ein Klick auf eine andere Zelle ersetzt ihn (nach der Rückfrage bei ungespeicherten Änderungen).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDay), nameof(HasUnsavedChanges))]
    public partial RosterDayEditorViewModel? Day { get; private set; }

    public bool HasDay => Day is not null;

    public bool HasUnsavedChanges => Day?.HasUnsavedChanges == true;

    /// <summary>
    /// Offene Abwesenheitsanträge als Seitenleiste „Anträge“ (ADR 0098): nur im Wochenplan des Teams und mit dem Recht, Standorte zu verwalten; sonst null, und die Schaltfläche fehlt.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRequests), nameof(OpenRequests), nameof(HasOpenRequests), nameof(RequestsButtonName))]
    public partial AbsenceRequestsViewModel? Requests { get; set; }

    public bool HasRequests => Requests is not null;

    /// <summary>Zahl der offenen Anträge am Knopf; die Zahl steht nur, wenn es welche gibt.</summary>
    public int OpenRequests => Requests?.Rows.Count ?? 0;

    public bool HasOpenRequests => OpenRequests > 0;

    /// <summary>Name des Knopfs für den Screenreader, mit der Zahl: „Anträge, 2 offene Anträge“.</summary>
    public string RequestsButtonName => HasOpenRequests ? T(TextKeys.Keys.Roster.Week.RequestsButton, new { requests = Requests!.CountText }) : T(TextKeys.Keys.Roster.Plan.RequestsButtonName);

    partial void OnRequestsChanged(AbsenceRequestsViewModel? oldValue, AbsenceRequestsViewModel? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.PropertyChanged -= OnRequestsPropertyChanged;
        }

        if (newValue is not null)
        {
            newValue.PropertyChanged += OnRequestsPropertyChanged;
        }
    }

    private void OnRequestsPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AbsenceRequestsViewModel.Rows))
        {
            OnPropertyChanged(nameof(OpenRequests));
            OnPropertyChanged(nameof(HasOpenRequests));
            OnPropertyChanged(nameof(RequestsButtonName));
        }
    }

    /// <summary>Die Seitenleiste „Anträge“ ist offen.</summary>
    [ObservableProperty]
    public partial bool IsRequestsOpen { get; set; }

    /// <summary>Die Schaltfläche „Anträge“ öffnet die Seitenleiste; ist sie offen, schließt ein zweiter Klick sie.</summary>
    [RelayCommand]
    private void ToggleRequests() => IsRequestsOpen = HasRequests && !IsRequestsOpen;

    /// <summary>Im Wochenplan: ein Klick auf einen Namen soll die Karte der Person öffnen.</summary>
    public event Action<Guid>? PersonRequested;

    /// <summary>Auf der Karte: ein als Entwurf gespeicherter Tag verweist auf den Wochenplan zum Veröffentlichen.</summary>
    public event Action? WeekPlanRequested;

    /// <summary>Ein Tag wurde geändert; wer den Plan einbettet (Karte), lädt dann nichts neu, aber andere Ansichten können reagieren.</summary>
    public event Action? Changed;

    public Task EnsureLoadedAsync() => _loaded ? Task.CompletedTask : LoadAsync();

    /// <summary>Eine andere Ansicht hat den Dienstplan geändert: beim nächsten Öffnen neu laden. Ein offener Tag ohne Änderungen zeigt einen alten Stand und schließt; Eingaben bleiben.</summary>
    public void MarkStale()
    {
        _loaded = false;
        if (!HasUnsavedChanges)
        {
            Day = null;
        }
    }

    /// <summary>Sprung von der Karte: zeigt deren Standort und Woche; geladen wird beim Öffnen der Ansicht.</summary>
    public void ShowWeek(Guid? locationId, DateOnly monday)
    {
        _reverting = true;
        SelectedLocation = Locations.FirstOrDefault(l => l.Id == locationId) ?? SelectedLocation;
        _reverting = false;
        WeekStart = monday;
        PublishMessage = null;
        Day = null;
        _loaded = false;
    }

    private DateOnly TodayAt(Guid? locationId) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_context.Now, _context.ZoneAt(locationId)).DateTime);

    [RelayCommand]
    public async Task LoadAsync()
    {
        _loaded = true;
        LoadError = null;
        if (SelectedLocation?.Id is not { } locationId)
        {
            Rows = [];
            ClearStaffing();
            IsLoaded = true;
            return;
        }

        var version = ++_version;
        var path = $"api/locations/{locationId}/roster?from={WeekStart:yyyy-MM-dd}" + (_employeeId is { } one ? $"&employeeId={one}" : "");
        var result = await _context.Api.GetAsync<RosterWeek>(path).ConfigureAwait(true);
        var symbols = await LoadNoteSymbolsAsync().ConfigureAwait(true);
        if (version != _version)
        {
            return;
        }

        if (result.Value is not { } week)
        {
            LoadError = result.Error ?? T(TextKeys.Keys.Roster.Plan.LoadError);
            Rows = [];
            ClearStaffing();
            _week = null;
            DraftCount = 0;
            LastPublishedText = null;
            IsLoaded = true;
            return;
        }

        Build(week, locationId, symbols);
        IsLoaded = true;
    }

    private void Build(RosterWeek week, Guid locationId, Dictionary<Guid, string> symbols)
    {
        _week = week;
        var today = TodayAt(locationId);
        Heads = [.. week.Dates.Select(d => new RosterHeadViewModel(DayLayout.ShortDay(d), d == today) { Translator = Translator })];
        var todayIndex = week.Dates.ToList().FindIndex(d => d == today);
        TodayColumn = Math.Max(0, todayIndex);
        HasToday = todayIndex >= 0;
        DraftCount = week.Drafts;
        LastPublishedText = week.LastPublishedAt is { } at
            ? T(TextKeys.Keys.Roster.Week.LastPublished, new { at = TimeZoneInfo.ConvertTime(at, _context.ZoneAt(locationId)).ToString("d.M.yyyy HH:mm", CultureInfo.CurrentCulture) })
            : null;
        var canOpenPerson = !IsCard && _context.CanPeople;
        var open = Day;
        Rows =
        [
            .. week.Employees.Select(row =>
            {
                var vm = new RosterRowViewModel(row, ShowsNames, canOpenPerson, id => PersonRequested?.Invoke(id), WeeklyTargetHours(row.EmployeeId), Translator) { NoteText = symbols.GetValueOrDefault(row.EmployeeId) };
                vm.Cells = [.. row.Days.Select(cell => new RosterCellViewModel(vm, cell, [.. cell.Entries.Select(e => EntryText(e, locationId))],
                    [.. cell.Entries.Select(e => ChipOf(e, locationId, cell.Source == RosterSource.Plan))], OpenDay, IsEditable, Translator)
                {
                    IsOpen = open is not null && open.EmployeeId == row.EmployeeId && open.Date == cell.Date,
                    IsToday = cell.Date == today,
                })];
                vm.Bars = BarsOf(vm.Cells, Translator);
                return vm;
            }),
        ];
        BuildStaffing(week, locationId);
        Coverage = [.. week.Dates.Select((date, day) => new RosterCoverageViewModel(Rows.Count(r => r.Cells[day].Cell.Entries.Any(e => e.Kind == RosterKind.Work && e.LocationId == locationId)).ToString(CultureInfo.InvariantCulture), date == today, Translator))];
    }

    /// <summary>Soll der Woche aus der regelmäßigen Wochenarbeitszeit der Person (alle Standorte); ohne sie gibt es kein Soll.</summary>
    private double? WeeklyTargetHours(Guid employeeId) =>
        _context.Data.Employees.FirstOrDefault(e => e.Id == employeeId) is { } employee
            ? employee.WorkingHours.Sum(h => Math.Max(0, (h.End - h.Start).TotalHours))
            : null;

    /// <summary>Aufeinanderfolgende Abwesenheitstage derselben Art werden ein Balken: „Urlaub Di–Fr“, ein einzelner Tag nur „Krank“.</summary>
    private static List<RosterBarViewModel> BarsOf(IReadOnlyList<RosterCellViewModel> cells, ITranslator translator)
    {
        var bars = new List<RosterBarViewModel>();
        for (var start = 0; start < cells.Count; start++)
        {
            if (!cells[start].IsAbsence)
            {
                continue;
            }

            var kind = cells[start].Cell.Entries[0].Kind;
            var end = start;
            while (end + 1 < cells.Count && cells[end + 1].IsAbsence && cells[end + 1].Cell.Entries[0].Kind == kind)
            {
                end++;
            }

            var label = KindLabel(kind, translator);
            var text = end == start ? label : $"{label} {WeekdayOf(cells[start].Cell.Date)}–{WeekdayOf(cells[end].Cell.Date)}";
            bars.Add(new RosterBarViewModel(start, end - start + 1, text, kind));
            start = end;
        }

        return bars;
    }

    private static string WeekdayOf(DateOnly date) => DayLayout.ShortDay(date).Split('.')[0];

    private string EntryText(RosterEntry entry, Guid locationId) => ChipOf(entry, locationId, false).Text;

    /// <summary>Ein Dienst am gewählten Standort trägt nur die Zeit, an einem anderen auch dessen Namen; dieselbe Unterscheidung wie die Zeile „Besetzung“.</summary>
    private RosterChipViewModel ChipOf(RosterEntry entry, Guid locationId, bool isPlanned)
    {
        if (entry.Kind != RosterKind.Work)
        {
            return new RosterChipViewModel(KindLabel(entry.Kind, Translator), string.Empty, isPlanned);
        }

        var times = $"{entry.Start:HH:mm}–{entry.End:HH:mm}";
        return entry.LocationId == locationId
            ? new RosterChipViewModel(times, string.Empty, isPlanned)
            : new RosterChipViewModel(times, Locations.FirstOrDefault(l => l.Id == entry.LocationId)?.Label ?? T(TextKeys.Keys.Roster.Week.OtherLocation), isPlanned);
    }

    public static string KindLabel(RosterKind kind, ITranslator? translator = null) => (translator ?? Translations.German).Translate(kind switch
    {
        RosterKind.Work => TextKeys.Keys.Roster.Kind.Work,
        RosterKind.Vacation => TextKeys.Keys.Roster.Kind.Vacation,
        RosterKind.Sick => TextKeys.Keys.Roster.Kind.Sick,
        RosterKind.DayOff => TextKeys.Keys.Roster.Kind.DayOff,
        _ => TextKeys.Keys.Roster.Kind.Training,
    });

    private static DateOnly MondayOf(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    // ---------- Woche und Standort ----------

    [RelayCommand]
    private Task PreviousWeekAsync() => MoveToAsync(WeekStart.AddDays(-7));

    [RelayCommand]
    private Task NextWeekAsync() => MoveToAsync(WeekStart.AddDays(7));

    [RelayCommand]
    private Task ThisWeekAsync() => MoveToAsync(MondayOf(TodayAt(SelectedLocation?.Id)));

    /// <summary>Wechselt die Woche; ein offener Tag mit Änderungen fragt vorher, denn der Editor gehört zur alten Woche.</summary>
    public async Task MoveToAsync(DateOnly monday)
    {
        if (monday == WeekStart || !await LeaveDayAsync().ConfigureAwait(true))
        {
            return;
        }

        Day = null;
        WeekStart = monday;
        PublishMessage = null;
        await LoadAsync().ConfigureAwait(true);
    }

    partial void OnSelectedLocationChanged(Choice? oldValue, Choice? newValue)
    {
        UpdateDocument();
        if (_reverting)
        {
            return;
        }

        if (HasUnsavedChanges)
        {
            // Erst fragen, dann wechseln: die Auswahl bleibt beim alten Standort, bis die Antwort da ist.
            ReturnTo(oldValue);
            _ = ChangeLocationAsync(newValue);
            return;
        }

        Day = null;
        PublishMessage = null;
        _ = LoadAsync();
    }

    private async Task ChangeLocationAsync(Choice? target)
    {
        if (!await LeaveDayAsync().ConfigureAwait(true))
        {
            return;
        }

        Day = null;
        _reverting = true;
        SelectedLocation = target;
        _reverting = false;
        PublishMessage = null;
        await LoadAsync().ConfigureAwait(true);
    }

    private void ReturnTo(Choice? location)
    {
        void Return()
        {
            _reverting = true;
            SelectedLocation = location;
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

    // ---------- Tag öffnen ----------

    private void OpenDay(RosterRowViewModel row, RosterCellViewModel cell) => _ = OpenDayAsync(row, cell);

    /// <summary>Öffnet einen Tag zum Planen; ein anderer offener Tag mit Änderungen fragt vorher „Änderungen speichern?“.</summary>
    public async Task OpenDayAsync(RosterRowViewModel row, RosterCellViewModel cell)
    {
        if (!IsEditable || SelectedLocation?.Id is not { } locationId)
        {
            return;
        }

        if (Day is { } open && open.EmployeeId == row.Id && open.Date == cell.Cell.Date)
        {
            return;
        }

        if (!await LeaveDayAsync().ConfigureAwait(true))
        {
            return;
        }

        var editor = new RosterDayEditorViewModel(_context, locationId, Locations, row.Id, row.Name, cell.Cell, IsCard, ReloadAfterSaveAsync, () => _ = CloseDayAsync())
        {
            Dialogs = Dialogs,
        };
        editor.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(RosterDayEditorViewModel.HasUnsavedChanges))
            {
                OnPropertyChanged(nameof(HasUnsavedChanges));
            }
        };
        editor.WeekPlanRequested += () => WeekPlanRequested?.Invoke();
        Day = editor;
        MarkOpen();
    }

    private void MarkOpen()
    {
        foreach (var row in Rows)
        {
            foreach (var cell in row.Cells)
            {
                cell.IsOpen = Day is { } day && day.EmployeeId == row.Id && day.Date == cell.Cell.Date;
            }
        }
    }

    private Task<bool> LeaveDayAsync() => Day is { } day ? UnsavedChanges.ConfirmLeaveAsync(Dialogs, day) : Task.FromResult(true);

    private async Task CloseDayAsync()
    {
        if (await LeaveDayAsync().ConfigureAwait(true))
        {
            Day = null;
            MarkOpen();
        }
    }

    /// <summary>Nach dem Speichern eines Tages: den Plan neu laden, der Tag bleibt offen und zeigt sein Ergebnis.</summary>
    private async Task ReloadAfterSaveAsync()
    {
        await LoadAsync().ConfigureAwait(true);
        MarkOpen();
        Changed?.Invoke();
    }

    // ---------- Veröffentlichen und Verwerfen ----------

    [RelayCommand]
    private async Task PublishAsync()
    {
        if (_week is null || SelectedLocation?.Id is not { } locationId || !CanPublish || !await LeaveDayAsync().ConfigureAwait(true))
        {
            return;
        }

        Error = null;
        var result = await _context.Api.PostAsync<RosterPublishResult>($"api/locations/{locationId}/roster/publish", RangeOf(_week)).ConfigureAwait(true);
        if (result.Value is not { } published)
        {
            Error = result.Error ?? T(TextKeys.Keys.Roster.Plan.Error);
            return;
        }

        var lines = new List<string>
        {
            T(TextKeys.Keys.Roster.Publish.Done, new { count = published.Days }),
        };
        lines.AddRange(published.ShortNotice.Select(w => T(TextKeys.Keys.Roster.Publish.ShortNotice, new { warning = w })));
        if (published.AppointmentsOutsideShift.Count > 0)
        {
            lines.Add(T(TextKeys.Keys.Roster.Publish.OutsideShift, new { count = published.AppointmentsOutsideShift.Count }));
        }

        PublishSeverity = lines.Count > 1 ? InfoBarSeverity.Warning : InfoBarSeverity.Success;
        PublishMessage = string.Join('\n', lines);
        Day = null;
        await LoadAsync().ConfigureAwait(true);
        Changed?.Invoke();
    }

    [RelayCommand]
    private async Task DiscardDraftsAsync()
    {
        if (_week is null || SelectedLocation?.Id is not { } locationId || !CanPublish || !await LeaveDayAsync().ConfigureAwait(true))
        {
            return;
        }

        var count = DraftCount;
        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Roster.Plan.Text),
            T(TextKeys.Keys.Roster.Publish.Discard, new { count }), T(TextKeys.Keys.Roster.Publish.DiscardConfirm))).ConfigureAwait(true);
        if (!answer.IsConfirmed)
        {
            return;
        }

        Error = null;
        var result = await _context.Api.PostAsync<object>($"api/locations/{locationId}/roster/discard", RangeOf(_week)).ConfigureAwait(true);
        if (result.Error is { } error)
        {
            Error = error;
            return;
        }

        PublishMessage = null;
        Day = null;
        await LoadAsync().ConfigureAwait(true);
        Changed?.Invoke();
    }

    private static RosterPublishRequest RangeOf(RosterWeek week) => new(week.From, week.Dates.Count > 0 ? week.Dates[^1] : week.From);

    [RelayCommand]
    private void ClosePublishMessage() => PublishMessage = null;

    [RelayCommand]
    private void CloseError() => Error = null;

    // ---------- IEditableArea ----------

    public async Task<bool> SaveChangesAsync() => Day is not { HasUnsavedChanges: true } day || await day.SaveChangesAsync().ConfigureAwait(true);

    public void Discard() => Day?.Discard();

    /// <summary>Gilt für heute, wenn die Woche heute enthält, sonst für den ersten Tag der Woche. Auf der Karte einer Person steht der Hinweis schon oben.</summary>
    private async Task<Dictionary<Guid, string>> LoadNoteSymbolsAsync()
    {
        if (!ShowsNames)
        {
            return [];
        }

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_context.Now, _context.Zone).DateTime);
        var on = today >= WeekStart && today <= WeekStart.AddDays(6) ? today : WeekStart;
        var result = await _context.Api.GetAsync<List<StaffNoteSymbolDto>>($"api/employee-notes/symbols?on={on:yyyy-MM-dd}").ConfigureAwait(true);
        return (result.Value ?? []).GroupBy(s => s.EmployeeId).ToDictionary(g => g.Key, g => string.Join("\n", g.Select(s => s.Text)));
    }
}
