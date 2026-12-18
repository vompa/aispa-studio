using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Reiter „Mein Tag“ nach web/src/reports/DayPlanView.tsx: Tagesplan einer Person mit einer Behandlungskarte je Termin.</summary>
public sealed partial class DayPlanReportViewModel(IWorkstationApi api, TimeProvider time, Guid? ownEmployeeId, ITranslator? translator = null) : ReportTabViewModel(api, time, translator)
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChoosePerson))]
    public partial IReadOnlyList<ReportPersonChoice> People { get; private set; } = [];

    [ObservableProperty]
    public partial ReportPersonChoice? SelectedPerson { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoPerson))]
    public partial Guid? EmployeeId { get; private set; } = ownEmployeeId;

    [ObservableProperty]
    public partial string Heading { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoCards))]
    public partial IReadOnlyList<TreatmentCardRow> Cards { get; private set; } = [];

    public bool CanChoosePerson => People.Count > 0;

    public bool HasNoPerson => EmployeeId is null;

    public bool NoCards => IsLoaded && Cards.Count == 0;

    public bool HasUnsavedNotes => Cards.Any(c => c.HasUnsavedNote);

    /// <summary>Personenwahl nur mit dem Recht „Buchen“; sonst sieht jede Person ihren eigenen Tag.</summary>
    public void SetPeople(IReadOnlyList<EmployeeDto> employees)
    {
        People = [.. employees.Select(e => new ReportPersonChoice(e.Id, e.InHouseName()))];
        EmployeeId ??= People.Count > 0 ? People[0].Id : null;
        SelectedPerson = People.FirstOrDefault(p => p.Id == EmployeeId);
    }

    public async Task<bool> SaveNotesAsync()
    {
        var saved = true;
        foreach (var card in Cards.Where(c => c.HasUnsavedNote))
        {
            saved &= await card.SaveNoteAsync().ConfigureAwait(true);
        }

        return saved;
    }

    public void DiscardNotes()
    {
        foreach (var card in Cards)
        {
            card.DiscardNote();
        }
    }

    protected override async Task ReloadAsync()
    {
        if (Location is not { } location || EmployeeId is not { } employeeId)
        {
            return;
        }

        var version = NextVersion();
        LoadError = null;
        var result = await Api.GetAsync<DayPlanDto>($"api/reports/locations/{location.Id}/day-plan?date={Iso(Date)}&employeeId={employeeId}").ConfigureAwait(true);
        if (version != Version)
        {
            return;
        }

        if (result.Value is not { } plan)
        {
            LoadError = result.Error ?? T(TextKeys.Keys.Day.PlanReport.LoadError);
            Heading = "";
            Cards = [];
            ClearOverview();
            return;
        }

        Heading = $"{plan.EmployeeName}, {StockFormat.Date(plan.Date)}";
        var notes = Cards.Where(c => c.HasUnsavedNote).ToDictionary(c => c.AppointmentId, c => c.Note);
        IsLoaded = true;
        Cards = [.. plan.Cards.Select(card => new TreatmentCardRow(card, Api, Clock, Day, ReloadAsync, notes.GetValueOrDefault(card.AppointmentId), Translator))];
        ApplyOverview(plan);
    }

    /// <summary>Status, Werte und Liste (R07 Slice 144): die Hinweise der API zuerst, dann Behandlungen, offene Vorbereitung und Dienst.</summary>
    private void ApplyOverview(DayPlanDto plan)
    {
        var points = plan.Hints.ToList();
        var open = Cards.Sum(c => c.OpenCount);
        var parts = new List<string>();
        if (open > 0)
        {
            parts.Add(T(TextKeys.Keys.Treatment.DayPlan.OpenPreparations, new { count = open }));
        }

        if (points.Count > 0)
        {
            parts.Add(T(TextKeys.Keys.Treatment.DayPlan.Hints, new { count = points.Count }));
        }

        var (status, ok) = (parts.Count, plan.Cards.Count) switch
        {
            (0, 0) => (T(TextKeys.Keys.Treatment.DayPlan.NoTreatments), true),
            (0, _) => (T(TextKeys.Keys.Treatment.DayPlan.NothingUrgent), true),
            _ => (string.Join(", ", parts), false),
        };
        SetOverview(
            status,
            ok,
            points,
            [
                new(T(TextKeys.Keys.Treatment.DayPlan.Treatments), Cards.Count.ToString(CultureInfo.InvariantCulture)),
                new(T(TextKeys.Keys.Treatment.DayPlan.OpenTile, new { count = open }), open.ToString(CultureInfo.InvariantCulture)),
                new(T(TextKeys.Keys.Treatment.DayPlan.Shift), plan.Shifts.Count == 0 ? T(TextKeys.Keys.Treatment.DayPlan.NoShift) : string.Join(", ", plan.Shifts.Select(s => $"{Clock(s.Start)}–{Clock(s.End)}"))),
            ]);
    }

    partial void OnSelectedPersonChanged(ReportPersonChoice? value)
    {
        if (value is not null && value.Id != EmployeeId)
        {
            EmployeeId = value.Id;
            _ = ReloadAsync();
        }
    }
}

public sealed record ReportPersonChoice(Guid Id, string Name)
{
    public override string ToString() => Name;
}

/// <summary>Eine Behandlungskarte: Vorbereitung abhaken, Vorlieben des Gastes und die Notiz für die nächste Behandlung bearbeiten.</summary>
public sealed partial class TreatmentCardRow : LocalizedViewModel
{
    private readonly IWorkstationApi _api;
    private readonly Func<Task> _reload;
    private readonly Guid _customerId;
    private readonly bool _isPlaceholder;
    private string _savedNote;

    public TreatmentCardRow(AispaStudio.Contracts.TreatmentCard card, IWorkstationApi api, Func<DateTimeOffset, string> clock, Func<DateTimeOffset, string> day, Func<Task> reload, string? unsavedNote,
        ITranslator? translator = null)
        : base(translator)
    {
        (_api, _reload, _customerId) = (api, reload, card.CustomerId);
        _isPlaceholder = card.PlaceholderGuest is not null;
        AppointmentId = card.AppointmentId;
        _clock = clock;
        Title = $"{clock(card.Start)} {card.DisplayName ?? card.TreatmentName}";
        DurationText = T(TextKeys.Keys.Treatment.Visit.Duration, new { minutes = card.DurationMinutes });
        RoomName = card.RoomName;
        var visit = card.VisitNumber == 1 ? T(TextKeys.Keys.Treatment.Visit.First) : T(TextKeys.Keys.Treatment.Visit.Number, new { number = card.VisitNumber });
        var last = card.LastVisit is { } lastVisit ? T(TextKeys.Keys.Treatment.Visit.LastOn, new { date = day(lastVisit) }) : "";
        var occasion = card.Occasion is { } text ? $" · {text}" : "";
        Guest = _isPlaceholder ? card.CustomerName : $"{card.CustomerName} · {visit}{last}{occasion}";
        Anamnesis = card.AnamnesisStatus;
        IsAnamnesisWarning = !card.AnamnesisStatus.StartsWith("Fragebogen vom", StringComparison.Ordinal);
        BookingNote = card.BookingNote is { } note ? T(TextKeys.Keys.Treatment.CardRow.BookingNote, new { note }) : null;
        Todo = [.. card.Todo.Where(t => t.StepId is not null || t.IsEquipment == true).Select(t => new ReportCheckRow(t.StepId ?? card.AppointmentId, t.IsEquipment == true ? ToggleEquipmentAsync : ToggleStepAsync)
        {
            Text = t.Text,
            Done = t.Done,
            Detail = t.DueAt is { } due ? T(TextKeys.Keys.Treatment.CardRow.DueFrom, new { time = clock(due) }) : null,
        })];
        _dueTimes = [.. card.Todo.Where(t => t.StepId is not null || t.IsEquipment == true).Select(t => t.DueAt)];
        foreach (var row in Todo)
        {
            row.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(ReportCheckRow.Done))
                {
                    RefreshStatus();
                }
            };
        }

        RefreshStatus();
        TodoNotes = [.. card.Todo.Where(t => t.StepId is null && t.IsEquipment != true && t.Source != PreferenceSource).Select(t => t.Text)];
        History = [.. card.History.Select(h => h.Note is { } n
            ? T(TextKeys.Keys.Treatment.DayPlan.HistoryWithNote, new { day = day(h.Start), treatment = h.TreatmentName, employee = h.EmployeeName, note = n })
            : T(TextKeys.Keys.Treatment.DayPlan.History, new { day = day(h.Start), treatment = h.TreatmentName, employee = h.EmployeeName }))];
        _savedNote = card.FollowUpNote ?? "";
        Note = unsavedNote ?? _savedNote;
        WishesHeading = T(TextKeys.Keys.Treatment.DayPlan.WishesHeading, new { name = FirstName(card.CustomerName) });
        LoadPreferences(card.Preferences);
    }

    private const string PreferenceSource = "Vorliebe";

    private readonly Func<DateTimeOffset, string> _clock;
    private readonly IReadOnlyList<DateTimeOffset?> _dueTimes;

    public string DurationText { get; }

    public string RoomName { get; }

    public string WishesHeading { get; }

    /// <summary>Offene Schritte der Vorbereitung inklusive Gerät.</summary>
    public int OpenCount => Todo.Count(t => !t.Done);

    [ObservableProperty]
    public partial string StatusText { get; private set; } = "";

    [ObservableProperty]
    public partial bool IsReady { get; private set; }

    /// <summary>Statuszeile des Termins: Zahl der offenen Schritte und die erste Frist, sonst „Bereit“.</summary>
    private void RefreshStatus()
    {
        var open = Todo.Select((row, index) => (row, due: _dueTimes[index])).Where(t => !t.row.Done).ToList();
        IsReady = open.Count == 0;
        OnPropertyChanged(nameof(OpenCount));
        if (IsReady)
        {
            StatusText = T(TextKeys.Keys.Treatment.CardRow.Ready);
            return;
        }

        // Die Zahl der offenen Schritte steht schon im Band und in der Kachel; die Pille nennt nur die Frist.
        var first = open.Where(t => t.due is not null).Select(t => t.due!.Value).Order().Cast<DateTimeOffset?>().FirstOrDefault();
        StatusText = first is { } due ? T(TextKeys.Keys.Treatment.DayPlan.FirstDue, new { time = _clock(due) }) : T(TextKeys.Keys.Treatment.DayPlan.OpenPreparations, new { count = open.Count });
    }

    private static string FirstName(string customerName) => customerName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? customerName;

    /// <summary>Die Vorlieben des Gastes als kurze Zeilen („Druck: fest“); sie ersetzen die frühere Doppelung in der Vorbereitung.</summary>
    public IReadOnlyList<string> Wishes { get; private set; } = [];

    public bool HasWishes => Wishes.Count > 0;

    public bool HasNoWishes => Wishes.Count == 0;

    public Guid AppointmentId { get; }

    public string Title { get; }

    public string Guest { get; }

    public string Anamnesis { get; }

    public bool IsAnamnesisWarning { get; }

    public string? BookingNote { get; }

    public bool HasBookingNote => BookingNote is not null;

    public IReadOnlyList<ReportCheckRow> Todo { get; }

    public IReadOnlyList<string> TodoNotes { get; }

    public IReadOnlyList<string> History { get; }

    public bool HasHistory => History.Count > 0;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveNoteCommand))]
    public partial string Note { get; set; } = "";

    public bool HasUnsavedNote => Note != _savedNote;

    /// <summary>Die Vorlieben beim Laden, so wie sie gespeichert würden; „Speichern“ gibt es erst, wenn eine Eingabe davon abweicht.</summary>
    private CustomerPreferences? _savedPreferences;

    private bool HasUnsavedPreferences => EnteredPreferences() != _savedPreferences;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotEditing), nameof(ShowWishes))]
    public partial bool IsEditingPreferences { get; set; }

    public bool IsNotEditing => !IsEditingPreferences;

    /// <summary>Ein Gast ohne Namen hat keine Vorlieben; <c>_customerId</c> ist bei ihm die buchende Person.</summary>
    public bool ShowWishes => !_isPlaceholder && IsNotEditing;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SavePreferencesCommand))]
    public partial string? Pressure { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SavePreferencesCommand))]
    public partial string? Scent { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SavePreferencesCommand))]
    public partial string? RoomTemperature { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SavePreferencesCommand))]
    public partial string? Music { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SavePreferencesCommand))]
    public partial string? FocusAreas { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SavePreferencesCommand))]
    public partial string? AvoidAreas { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SavePreferencesCommand))]
    public partial string? Other { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SavePreferencesCommand))]
    public partial bool PrefersQuiet { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string? Message { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; set; }

    public bool HasMessage => Message is not null;

    public bool HasError => Error is not null;

    public void DiscardNote() => Note = _savedNote;

    public async Task<bool> SaveNoteAsync()
    {
        (Message, Error) = (null, null);
        var result = await _api.PutAsync<object>($"api/reports/appointments/{AppointmentId}/follow-up", new FollowUpNote(Note)).ConfigureAwait(true);
        if (result.Error is { } error)
        {
            Error = error;
            return false;
        }

        _savedNote = Note;
        SaveNoteCommand.NotifyCanExecuteChanged();
        Message = T(TextKeys.Keys.Treatment.CardRow.Message);
        return true;
    }

    [RelayCommand(CanExecute = nameof(HasUnsavedNote))]
    private async Task SaveNote() => await SaveNoteAsync().ConfigureAwait(true);

    [RelayCommand]
    private void EditPreferences() => IsEditingPreferences = true;

    [RelayCommand]
    private void CancelPreferences() => IsEditingPreferences = false;

    [RelayCommand(CanExecute = nameof(HasUnsavedPreferences))]
    private async Task SavePreferencesAsync()
    {
        if (_isPlaceholder)
        {
            return;
        }

        (Message, Error) = (null, null);
        var preferences = EnteredPreferences();
        var result = await _api.PutAsync<CustomerPreferences>($"api/reports/customers/{_customerId}/preferences", preferences).ConfigureAwait(true);
        if (result.Value is null)
        {
            Error = result.Error ?? T(TextKeys.Keys.Treatment.CardRow.Error);
            return;
        }

        _savedPreferences = preferences;
        SavePreferencesCommand.NotifyCanExecuteChanged();
        IsEditingPreferences = false;
        Message = T(TextKeys.Keys.Treatment.CardRow.Message2);
        await _reload().ConfigureAwait(true);
    }

    private static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;

    private CustomerPreferences EnteredPreferences() =>
        new(Blank(Pressure), Blank(Scent), Blank(RoomTemperature), Blank(Music), PrefersQuiet, Blank(FocusAreas), Blank(AvoidAreas), Blank(Other));

    private void LoadPreferences(CustomerPreferences preferences)
    {
        (Pressure, Scent, RoomTemperature, Music) = (preferences.Pressure, preferences.Scent, preferences.RoomTemperature, preferences.Music);
        (FocusAreas, AvoidAreas, Other, PrefersQuiet) = (preferences.FocusAreas, preferences.AvoidAreas, preferences.Other, preferences.PrefersQuiet == true);
        Wishes = WishLines(preferences, Translator);
        _savedPreferences = EnteredPreferences();
        SavePreferencesCommand.NotifyCanExecuteChanged();
    }

    private static List<string> WishLines(CustomerPreferences preferences, ITranslator texts)
    {
        var lines = new List<string>();
        void Add(string key, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                lines.Add(texts.Translate(key, new { value = value.Trim() }));
            }
        }

        Add(TextKeys.Keys.Treatment.WishLine.Pressure, preferences.Pressure);
        Add(TextKeys.Keys.Treatment.WishLine.Scent, preferences.Scent);
        Add(TextKeys.Keys.Treatment.WishLine.RoomTemperature, preferences.RoomTemperature);
        Add(TextKeys.Keys.Treatment.WishLine.Music, preferences.Music);
        Add(TextKeys.Keys.Treatment.WishLine.Focus, preferences.FocusAreas);
        Add(TextKeys.Keys.Treatment.WishLine.Avoid, preferences.AvoidAreas);
        Add(TextKeys.Keys.Treatment.WishLine.Other, preferences.Other);
        if (preferences.PrefersQuiet == true)
        {
            lines.Add(texts.Translate(TextKeys.Keys.Treatment.WishLine.Quiet));
        }

        return lines;
    }

    private Task ToggleStepAsync(ReportCheckRow row) => SaveCheckAsync(row, $"api/reports/appointments/{AppointmentId}/preparation/{row.Id}");

    private Task ToggleEquipmentAsync(ReportCheckRow row) => SaveCheckAsync(row, $"api/reports/appointments/{AppointmentId}/equipment-prepared");

    private async Task SaveCheckAsync(ReportCheckRow row, string route)
    {
        Error = null;
        var result = await _api.PutAsync<object>(route, new PreparationCheck(row.Done)).ConfigureAwait(true);
        if (result.Error is { } error)
        {
            Error = error;
            row.Done = !row.Done;
        }
    }
}
