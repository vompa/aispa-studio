using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Ein Vorschlag des Ausfall-Assistenten; ohne Ersatz lässt er sich nicht übernehmen.</summary>
public partial class AbsenceRow : LocalizedViewModel
{
    public AbsenceRow(AbsenceProposalItem item, TimeZoneInfo zone, bool withDate = false, ITranslator? translator = null)
        : base(translator)
    {
        Item = item;
        Guest = item.Appointment.CustomerName;
        // Eine Raumsperre reicht über mehrere Tage: dann gehört der Tag zum Termin.
        var day = withDate ? DayLayout.ShortDay(DateOnly.FromDateTime(DayLayout.Local(item.Appointment.Start, zone))) + " " : "";
        Before = $"{day}{DayLayout.TimeText(item.Appointment.Start, item.Appointment.End, zone)} · {item.Appointment.TreatmentName}";
        After = item.Option switch
        {
            AbsenceOption.SameTime => T(TextKeys.Keys.Absence.Row.After, new { employeeName = item.EmployeeName, roomName = item.RoomName }),
            AbsenceOption.OtherTime => AtTime($"{DayLayout.Local(item.Start!.Value, zone):HH:mm}", item),
            AbsenceOption.OtherLocation => item.Start == item.Appointment.Start
                ? T(TextKeys.Keys.Absence.Row.After2, new { locationName = item.LocationName, employeeName = item.EmployeeName, roomName = item.RoomName })
                : T(TextKeys.Keys.Absence.Row.OtherLocationAt, new { location = item.LocationName, time = $"{DayLayout.Local(item.Start!.Value, zone):HH:mm}", employee = item.EmployeeName, room = item.RoomName }),
            AbsenceOption.OtherDay => AtTime(DayLayout.ShortDayTime(item.Start!.Value, zone), item),
            _ => withDate ? T(TextKeys.Keys.Absence.Row.After3) : T(TextKeys.Keys.Absence.Row.After4),
        };
        CanApply = item.Option != AbsenceOption.None;

        // Ein anderer Standort oder Tag ist ein größerer Einschnitt für den Gast: erst mit ihm sprechen, dann anhaken.
        IsChosen = CanApply && !IsOtherLocation && !IsOtherDay;
    }

    private string AtTime(string time, AbsenceProposalItem item) =>
        T(TextKeys.Keys.Absence.Row.AtTime, new { time, employee = item.EmployeeName, room = item.RoomName });

    public AbsenceProposalItem Item { get; }

    public bool IsOtherLocation => Item.Option == AbsenceOption.OtherLocation;

    public bool IsOtherDay => Item.Option == AbsenceOption.OtherDay;

    public string Guest { get; }

    public string Before { get; }

    public string After { get; }

    public string Explanation => Item.Explanation;

    public bool CanApply { get; }

    public bool NeedsCall => !CanApply;

    [ObservableProperty]
    public partial bool IsChosen { get; set; }

    /// <summary>Nach dem Übernehmen: verschoben oder warum nicht.</summary>
    [ObservableProperty]
    public partial string? Outcome { get; set; }
}

/// <summary>
/// Ausfall-Assistent im Kalender: schlägt für die offenen Termine einer abwesenden Person Ersatz vor (gleiche Zeit bei jemand anderem,
/// sonst die nächste freie Zeit am selben Tag). Geht hier gar nichts, zeigt der Abschnitt „Andere Standorte“ Vorschläge von dort, und geht es an diesem Tag
/// nirgends, der Abschnitt „Andere Tage“ den nächsten freien Termin der folgenden zwei Wochen; beide sind nicht vorausgewählt, weil der Gast zustimmen muss. Die Rezeption wählt aus und übernimmt; verschoben wird über den Server.
/// Dasselbe Fenster dient als Umbuchungshilfe für eine Raumsperre (ADR 0076): für die offenen Termine im gesperrten Raum ein anderer Raum zur gleichen Zeit,
/// sonst die nächste freie Zeit am selben Tag; übernommen wird über denselben Weg.
/// </summary>
public partial class AbsenceAssistantViewModel : LocalizedViewModel
{
    private readonly IWorkstationApi _api;
    private readonly Guid _locationId;
    private readonly Guid _employeeId;
    private readonly DateOnly _date;
    private readonly Guid? _roomClosureId;
    private readonly Func<ITranslator, string>? _closurePeriod;
    private readonly TimeZoneInfo _zone;
    private readonly Func<IReadOnlyList<AppointmentDto>, Task> _moved;
    private readonly Action _close;

    public AbsenceAssistantViewModel(IWorkstationApi api, Guid locationId, Guid employeeId, string name, DateOnly date, TimeZoneInfo zone,
        Func<IReadOnlyList<AppointmentDto>, Task> moved, Action close, ITranslator? translator = null)
        : base(translator, nameof(PanelTitle), nameof(Title), nameof(Where), nameof(ISidePanel.PanelSubtitle), nameof(EmptyText), nameof(PanelTabText), nameof(PanelCloseTip))
    {
        _api = api;
        _locationId = locationId;
        _employeeId = employeeId;
        _date = date;
        _zone = zone;
        _moved = moved;
        _close = close;
        Name = name;
    }

    /// <summary>Umbuchungshilfe für eine Raumsperre: <paramref name="name"/> ist der Raum, <paramref name="period"/> liefert den Zeitraum der Sperre in Worten der gewählten Sprache.</summary>
    public AbsenceAssistantViewModel(IWorkstationApi api, Guid locationId, Guid roomClosureId, string name, Func<ITranslator, string> period, TimeZoneInfo zone,
        Func<IReadOnlyList<AppointmentDto>, Task> moved, Action close, ITranslator? translator = null)
        : this(api, locationId, Guid.Empty, name, default(DateOnly), zone, moved, close, translator)
    {
        _roomClosureId = roomClosureId;
        _closurePeriod = period;
    }

    public string Name { get; }

    /// <summary>Nur für diese Termine Ersatz vorschlagen (nach einem gekürzten Dienst); ohne Angabe für alle offenen Termine der Person.</summary>
    public IReadOnlyList<Guid>? AppointmentIds { get; init; }

    public bool IsRoomClosure => _roomClosureId is not null;

    public string Title => IsRoomClosure ? T(TextKeys.Keys.Absence.Assistant.Title, new { name = Name }) : T(TextKeys.Keys.Absence.Assistant.Title2, new { name = Name });

    public string Where => _closurePeriod?.Invoke(Translator) ?? DayLayout.DateText(_date);

    /// <summary>Text, wenn nichts umzubuchen ist.</summary>
    public string EmptyText => IsRoomClosure ? T(TextKeys.Keys.Absence.Assistant.EmptyText) : T(TextKeys.Keys.Absence.Assistant.EmptyText2);

    /// <summary>Vorschläge am eigenen Standort (und die Termine ohne Ersatz).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRows), nameof(IsEmpty), nameof(CanNotifyWithoutCover))]
    public partial IReadOnlyList<AbsenceRow> Rows { get; private set; } = [];

    /// <summary>Vorschläge von anderen Standorten: eigener Abschnitt, nicht vorausgewählt.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRows), nameof(HasOtherRows), nameof(IsEmpty))]
    public partial IReadOnlyList<AbsenceRow> OtherRows { get; private set; } = [];

    /// <summary>Vorschläge an einem der nächsten Tage, wenn es am Tag selbst nirgends Ersatz gibt: eigener Abschnitt, nicht vorausgewählt.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRows), nameof(HasDayRows), nameof(IsEmpty))]
    public partial IReadOnlyList<AbsenceRow> DayRows { get; private set; } = [];

    public bool HasRows => Rows.Count > 0 || OtherRows.Count > 0 || DayRows.Count > 0;

    public bool HasOtherRows => OtherRows.Count > 0;

    public bool HasDayRows => DayRows.Count > 0;

    public bool IsEmpty => !IsLoading && !HasRows && Error is null;

    /// <summary>Gäste per Mail über neue Zeit oder neue Person informieren (nur wer eine Mailadresse hat).</summary>
    [ObservableProperty]
    public partial bool NotifyCustomers { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial bool IsLoading { get; private set; }

    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSummary))]
    public partial string? Summary { get; private set; }

    public bool HasSummary => Summary is not null;

    public async Task LoadAsync()
    {
        IsLoading = true;
        Error = null;
        try
        {
            var result = _roomClosureId is { } closureId
                ? await _api.GetAsync<AbsenceProposal>($"api/locations/{_locationId}/room-closures/{closureId}/rebooking").ConfigureAwait(true)
                : await _api.PostAsync<AbsenceProposal>($"api/locations/{_locationId}/absence/proposal", new AbsenceProposalRequest(_employeeId, _date, AppointmentIds)).ConfigureAwait(true);
            if (result.Value is null)
            {
                Error = result.Error;
                return;
            }

            var rows = result.Value.Items.Select(i => new AbsenceRow(i, _zone, IsRoomClosure, Translator)).ToList();
            Rows = [.. rows.Where(r => !r.IsOtherLocation && !r.IsOtherDay)];
            OtherRows = [.. rows.Where(r => r.IsOtherLocation)];
            DayRows = [.. rows.Where(r => r.IsOtherDay)];
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>Gewählte Vorschläge übernehmen; was der Server ablehnt, steht danach an der Zeile.</summary>
    [RelayCommand]
    public async Task ApplyAsync()
    {
        var chosen = Rows.Concat(OtherRows).Concat(DayRows).Where(r => r.IsChosen && r.CanApply).ToList();
        if (chosen.Count == 0)
        {
            Error = T(TextKeys.Keys.Absence.Assistant.Error);
            return;
        }

        IsBusy = true;
        Error = null;
        try
        {
            var moves = chosen.Select(r => new AbsenceMove(r.Item.Appointment.Id, r.Item.Start!.Value, r.Item.EmployeeId!.Value, r.Item.RoomId!.Value, r.Item.LocationId)).ToList();
            var result = await _api.PostAsync<AbsenceApplyResult>($"api/locations/{_locationId}/absence/apply",
                new AbsenceApplyRequest(moves, NotifyCustomers)).ConfigureAwait(true);
            if (result.Value is not { } applied)
            {
                Error = result.Error;
                return;
            }

            foreach (var row in chosen)
            {
                row.IsChosen = false;
                row.Outcome = applied.Failed.FirstOrDefault(f => f.AppointmentId == row.Item.Appointment.Id)?.Message is { } message
                    ? T(TextKeys.Keys.Absence.Assistant.Outcome, new { message })
                    : T(TextKeys.Keys.Absence.Assistant.Moved);
            }

            Summary = Sentence(
                T(TextKeys.Keys.Absence.Summary.Rebooked, new { count = applied.Moved.Count }),
                applied.Failed.Count > 0 ? T(TextKeys.Keys.Absence.Summary.NotRebooked, new { failed = applied.Failed.Count }) : null,
                applied.Notified > 0 ? T(TextKeys.Keys.Absence.Summary.Informed, new { count = applied.Notified }) : null,
                applied.ToCall > 0 ? T(TextKeys.Keys.Absence.Summary.ToCall, new { count = applied.ToCall }) : null);
            await _moved(applied.Moved).ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Termine ohne Ersatz, deren Gast noch nicht benachrichtigt ist. Bei einer Raumsperre gibt es das Angebot nicht: Der Text spricht vom Ausfall der Person.</summary>
    private List<AbsenceRow> WithoutCover => IsRoomClosure ? [] : [.. Rows.Where(r => r.NeedsCall && r.Outcome is null)];

    public bool CanNotifyWithoutCover => WithoutCover.Count > 0;

    /// <summary>
    /// Gäste ohne Ersatz benachrichtigen (Mail, sonst SMS): Der Termin kann nicht wie geplant stattfinden, das Team meldet sich.
    /// Fragt vorher nach, weil Nachrichten hinausgehen; storniert oder verschoben wird nichts.
    /// </summary>
    [RelayCommand]
    public async Task NotifyWithoutCoverAsync()
    {
        var rows = WithoutCover;
        if (rows.Count == 0)
        {
            return;
        }

        var answer = await AskAsync(new ConfirmRequest(
            T(TextKeys.Keys.Absence.Assistant.NotifyTitle, new { count = rows.Count }),
            T(TextKeys.Keys.Absence.Assistant.Text2),
            T(TextKeys.Keys.Absence.Assistant.NotifyConfirm), IsDestructive: false)).ConfigureAwait(true);
        if (!answer.IsConfirmed)
        {
            return;
        }

        IsBusy = true;
        Error = null;
        try
        {
            var result = await _api.PostAsync<AbsenceNotifyResult>($"api/locations/{_locationId}/absence/notify",
                new AbsenceNotifyRequest([.. rows.Select(r => r.Item.Appointment.Id)])).ConfigureAwait(true);
            if (result.Value is not { } sent)
            {
                Error = result.Error ?? T(TextKeys.Keys.Absence.Assistant.Error2);
                return;
            }

            foreach (var row in rows)
            {
                row.Outcome = sent.Failed.FirstOrDefault(f => f.AppointmentId == row.Item.Appointment.Id)?.Message is { } message
                    ? T(TextKeys.Keys.Absence.Assistant.Outcome2, new { message })
                    : T(TextKeys.Keys.Absence.Assistant.Outcome3);
            }

            Summary = Sentence(
                T(TextKeys.Keys.Absence.Summary.Notified, new { count = sent.Notified.Count }),
                sent.Failed.Count > 0 ? T(TextKeys.Keys.Absence.Summary.PleaseCall, new { failed = sent.Failed.Count }) : null);
            OnPropertyChanged(nameof(CanNotifyWithoutCover));
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static string Sentence(params string?[] parts) => string.Join(", ", parts.OfType<string>()) + ".";

    [RelayCommand]
    private void Close() => _close();
}
