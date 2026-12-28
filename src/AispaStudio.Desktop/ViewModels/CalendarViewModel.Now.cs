using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

// ---------- Leiste „Jetzt“: aktuelle Behandlungen und was drängt (T-526) ----------
public partial class CalendarViewModel
{
    private const string NoPersonColor = "#2f6f5e";

    private NowPanelViewModel? _now;
    private NowBoard? _board;
    private readonly HashSet<Guid> _checkingIn = [];
    private bool _showsToday;
    private DayOverview? _todayShown;

    /// <summary>Die Seitenleiste „Jetzt“, solange sie offen ist.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPanel), nameof(IsNowOpen))]
    public partial NowPanelViewModel? NowPanel { get; private set; }

    public bool IsNowOpen => NowPanel is not null;

    /// <summary>„Jetzt“ gibt es nur für heute am gewählten Standort; dann ersetzt sie den Zähler mit dem Tagesüberblick.</summary>
    public bool IsNowAvailable => IsToday;

    public bool NowHasOverdue => _board?.Overdue.Count > 0;

    /// <summary>„Jetzt · 5 in Behandlung · 2 warten · 4 überfällig“; was 0 ist, fehlt.</summary>
    public string NowChip => IsDayHidden || _board is not { } board
        ? T(TextKeys.Keys.Calendar.Now.Title)
        : string.Join(" · ", new[]
        {
            T(TextKeys.Keys.Calendar.Now.Title),
            board.InTreatment.Count > 0 && !IsCompactHeader ? T(TextKeys.Keys.Calendar.Now.ChipRunning, new { running = board.InTreatment.Count }) : null,
            board.Waiting.Count > 0 && !IsCompactHeader ? T(TextKeys.Keys.Calendar.Now.ChipWaiting, new { count = board.Waiting.Count }) : null,
            board.Overdue.Count > 0 ? T(TextKeys.Keys.Calendar.Now.ChipOverdue, new { overdue = board.Overdue.Count }) : null,
        }.OfType<string>());

    [RelayCommand]
    private void ToggleNow()
    {
        if (!IsNowAvailable)
        {
            return;
        }

        if (NowPanel is not null)
        {
            CloseActivePanel();
            Reselect();
            return;
        }

        var panel = _now ??= new NowPanelViewModel(this, () => CloseActivePanel(), Translator);
        ClosePanels();
        Ghost = null;
        NowPanel = panel;
        Rebuild();
    }

    /// <summary>
    /// Rechnet die Einteilung aus dem geladenen heutigen Tag neu; läuft vor jedem Aufbau des Kalenders, also auch mit seinem Takt.
    /// Zurück kommt, was die Terminkarten davon zeigen. Eingeteilt wird immer über alle Termine, gezeigt nur, was zum Filter passt.
    /// </summary>
    private IReadOnlyDictionary<Guid, NowOverdue>? RefreshNowBoard(CalendarDay day)
    {
        var today = DateOnly.FromDateTime(_time.GetLocalNow().DateTime);
        var loaded = _week is not null && Filter is not null ? WeekDays().FirstOrDefault(d => d.Date == today) : day.Date == today ? day : null;
        _showsToday = loaded is not null;
        var board = loaded is null ? null : NowBoard.Build(loaded, _resources!.Rooms, _areaVisits, _time.GetUtcNow());
        _board = !IsNowAvailable || loaded?.Date != Date ? null
            : Filter is not { } filter ? board
            : board!.Only(filter.Matches, room => !filter.ByRoom || room.Id == filter.Id);
        _todayShown = _board is null ? null : DayLayout.Overview(Scoped(loaded!), Location?.Currency, _time.GetUtcNow());
        return board?.Late;
    }

    /// <summary>Nach dem Aufbau: Knopf und Leiste auf den neuen Stand bringen.</summary>
    private void ShowNowBoard()
    {
        if (!IsNowAvailable)
        {
            DropNowPanel();
        }

        NotifyNow();
        ShowBoard();
    }

    /// <summary>Beim Standortwechsel steht vom alten Standort nichts mehr da, bis der neue Tag geladen ist, auch wenn das Laden scheitert.</summary>
    private void ClearNowBoard()
    {
        _board = null;
        _todayShown = null;
        NotifyNow();
        ShowBoard();
    }

    private void NotifyNow()
    {
        OnPropertyChanged(nameof(IsNowAvailable));
        OnPropertyChanged(nameof(NowChip));
        OnPropertyChanged(nameof(NowHasOverdue));
    }

    private void DropNowPanel()
    {
        // Wie beim Kreuz: nur „Jetzt“ schließt, der nächste Reiter wird gewählt.
        if (NowPanel is not null)
        {
            ClosePanels();
            RemoveTabAndShowNext(PanelKind.Now);
        }

        if (OpenPanels.FirstOrDefault(t => t.Kind == PanelKind.Now) is { } tab)
        {
            OpenPanels.Remove(tab);
            RefreshVisibleTabs();
        }
    }

    private void ShowBoard()
    {
        if (NowPanel is not { } panel)
        {
            return;
        }

        if (IsDayHidden || _board is not { } board || _todayShown is not { } today)
        {
            panel.Update(() =>
            {
                panel.Unavailable = IsDayLoading ? T(TextKeys.Keys.Calendar.View.DayLoading) : "–";
                panel.PanelSubtitle = null;
                panel.HasComing = false;
                foreach (var group in panel.Groups)
                {
                    Sync(group, []);
                }
            });
            return;
        }

        panel.Update(() =>
        {
            panel.Unavailable = null;
            var subtitle = T(TextKeys.Keys.Calendar.Now.Subtitle,
                new { time = Clock(_time.GetUtcNow()), count = today.Appointments, done = today.Done });
            panel.PanelSubtitle = Filter is { } filter ? Dots(T(TextKeys.Keys.Calendar.Now.Filtered, new { name = filter.Title }), subtitle) : subtitle;
            panel.DayHeading = T(Filter is null ? TextKeys.Keys.Calendar.Now.Day : TextKeys.Keys.Calendar.Now.Week);
            panel.IsQuiet = board.IsQuiet;
            Sync(panel.Overdue, board.Overdue.Select(OverdueRow));
            Sync(panel.InTreatment, board.InTreatment.Select(TreatmentRow));
            Sync(panel.Waiting, board.Waiting.Select(WaitingRow));
            Sync(panel.Coming, board.Soon.Select(c => ComingRow(c, checkIn: true)));
            Sync(panel.Later, board.LaterShown.Select(c => ComingRow(c, checkIn: false)));
            Sync(panel.Rooms, board.Rooms.Select(RoomRow));
            panel.HasComing = panel.Coming.HasRows || panel.Later.HasRows;
            panel.RoomsHint = T(TextKeys.Keys.Calendar.Now.RoomsHint,
                new { free = board.Rooms.Count(r => r.IsFree), care = board.Rooms.Count(r => r.Care is not null) });
        });
        ReselectNow();
    }

    private void ReselectNow()
    {
        var selected = Selected?.Appointment.Id ?? MarkedId;
        foreach (var row in NowPanel?.AllRows ?? [])
        {
            row.IsSelected = row.AppointmentId is { } id && id == selected;
        }
    }

    private void Sync(NowGroup group, IEnumerable<(Guid Id, Guid? Appointment, NowRowData Data)> rows) =>
        group.Sync([.. rows], (id, data) => new NowRow(id, data, OpenFromNow, CheckInFromNow));

    private void OpenFromNow(Guid id)
    {
        if (_day?.Appointments.FirstOrDefault(a => a.Id == id) is { } appointment)
        {
            OpenAppointment(appointment);
        }
    }

    private void CheckInFromNow(Guid id)
    {
        if (_day?.Appointments.FirstOrDefault(a => a.Id == id) is not { } appointment)
        {
            return;
        }

        if (!CanCheckIn(appointment))
        {
            OpenAppointment(appointment);
            return;
        }

        _ = CheckInOnceAsync(appointment);
    }

    /// <summary>Ein zweiter Klick, solange die Antwort aussteht, sendet nichts.</summary>
    private async Task CheckInOnceAsync(AppointmentDto appointment)
    {
        if (!_checkingIn.Add(appointment.Id))
        {
            return;
        }

        try
        {
            await RunOnAppointmentAsync(appointment, p => p.CheckInCommand.ExecuteAsync(null), T(TextKeys.Keys.Calendar.Keyboard.CheckedIn, new { name = GuestText(appointment) }))
                .ConfigureAwait(true);
        }
        finally
        {
            _checkingIn.Remove(appointment.Id);
        }
    }

    private bool CanCheckIn(AppointmentDto a) => a.Status == AppointmentStatus.Booked && CanChangeStatus(a) && IsOnToday(a);

    private string Clock(DateTimeOffset at) => $"{DayLayout.Local(at, _zone):HH:mm}";

    private string ColorOf(Guid employeeId) => _resources!.Employees.FirstOrDefault(e => e.Id == employeeId)?.Color ?? NoPersonColor;

    private string RoomNameOf(Guid roomId) => _resources!.Rooms.FirstOrDefault(r => r.Id == roomId)?.Name ?? "";

    private static string Dots(params string?[] parts) => string.Join(" · ", parts.Where(p => !string.IsNullOrEmpty(p)));

    private (Guid, Guid?, NowRowData) OverdueRow(NowOverdue entry)
    {
        var a = entry.Appointment;
        var person = NameOfEmployee(a.EmployeeId);
        var (alert, line) = entry.Delay switch
        {
            NowDelay.NotArrived => (T(TextKeys.Keys.Calendar.Now.NotArrived, new { minutes = entry.Minutes }),
                Dots(a.LateMinutes is { } late ? T(TextKeys.Keys.Calendar.Now.ReportedLate, new { minutes = late }) : null,
                    T(TextKeys.Keys.Calendar.Now.TimeWith, new { time = Clock(a.Start), person }))),
            NowDelay.OverTime => (T(TextKeys.Keys.Calendar.Now.OverTime, new { minutes = entry.Minutes }), Dots(person, RoomNameOf(a.RoomId))),
            _ => (T(TextKeys.Keys.Calendar.Now.WaitsBeyond, new { minutes = entry.Minutes }), T(TextKeys.Keys.Calendar.Now.PersonBusy, new { person })),
        };
        var checkIn = entry.Delay == NowDelay.NotArrived && CanCheckIn(a);
        var action = T(checkIn ? TextKeys.Keys.Calendar.Keyboard.CheckIn : TextKeys.Keys.Calendar.Now.Open);
        return (a.Id, a.Id, new NowRowData(GuestText(a), ColorOf(a.EmployeeId)) { Treatment = a.TreatmentName, Alert = alert, Line = line, ActionText = action, CanCheckIn = checkIn, IsWarn = true });
    }

    private (Guid, Guid?, NowRowData) TreatmentRow(NowTreatment entry)
    {
        var a = entry.Appointment;
        var person = NameOfEmployee(a.EmployeeId);
        return (a.Id, a.Id, new NowRowData(GuestText(a), ColorOf(a.EmployeeId))
        {
            Treatment = a.TreatmentName,
            Sub = a.TreatmentName,
            Pill = entry.Run switch
            {
                NowRun.Running => CalendarItem.RunningName(Translator),
                NowRun.Planned => T(TextKeys.Keys.Calendar.Now.Planned),
                _ => T(TextKeys.Keys.Calendar.Now.Processing),
            },
            IsPillOk = entry.Run == NowRun.Running,
            IsPillOutline = entry.Run == NowRun.Planned,
            Line = Dots(entry.Run == NowRun.Processing ? T(TextKeys.Keys.Calendar.Now.PersonFree, new { person }) : person, RoomNameOf(a.RoomId)),
            Right = T(TextKeys.Keys.Calendar.Now.MinutesLeft, new { minutes = entry.MinutesLeft }),
            Until = T(entry.IsApproximate ? TextKeys.Keys.Calendar.Now.UntilAbout : TextKeys.Keys.Calendar.Now.Until, new { time = Clock(entry.Until) }),
            Progress = entry.Progress,
        });
    }

    private (Guid, Guid?, NowRowData) WaitingRow(NowWaiting entry)
    {
        var a = entry.Appointment;
        return (a.Id, a.Id, new NowRowData(GuestText(a), ColorOf(a.EmployeeId))
        {
            Treatment = a.TreatmentName,
            Line = Dots(T(TextKeys.Keys.Calendar.Now.With, new { person = NameOfEmployee(a.EmployeeId) }), RoomNameOf(a.RoomId)),
            Right = T(TextKeys.Keys.Calendar.Now.InMinutes, new { minutes = entry.MinutesUntil }),
            Until = Clock(a.Start),
        });
    }

    /// <summary>Unter „Später“ ohne „Einchecken“: Der Eintrag öffnet den Termin.</summary>
    private (Guid, Guid?, NowRowData) ComingRow(NowComing entry, bool checkIn)
    {
        var a = entry.Appointment;
        var person = NameOfEmployee(a.EmployeeId);
        return (a.Id, a.Id, new NowRowData($"{Clock(a.Start)} {GuestText(a)}", ColorOf(a.EmployeeId))
        {
            Treatment = a.TreatmentName,
            Line = entry.PersonFreeAt is { } free
                ? T(TextKeys.Keys.Calendar.Now.PersonFreeFrom, new { person, time = Clock(free) })
                : Dots(T(TextKeys.Keys.Calendar.Now.With, new { person }), RoomNameOf(a.RoomId),
                    a.LateMinutes is { } late ? T(TextKeys.Keys.Calendar.Now.ReportedLate, new { minutes = late }) : null),
            ActionText = checkIn && CanCheckIn(a) ? T(TextKeys.Keys.Calendar.Keyboard.CheckIn) : null,
            CanCheckIn = checkIn && CanCheckIn(a),
        });
    }

    private (Guid, Guid?, NowRowData) RoomRow(NowRoom state)
    {
        var pill = state.IsClosed ? TextKeys.Keys.Calendar.Now.PillClosed
            : state.IsCareOverdue ? TextKeys.Keys.Calendar.Now.PillOverdue
            : state.Care is not null ? TextKeys.Keys.Calendar.Now.PillCare
            : state.IsFree ? TextKeys.Keys.Calendar.Now.PillFree : TextKeys.Keys.Calendar.Now.PillBusy;
        // Neben „belegt“ wiederholt die Zeile das Wort nicht.
        var isBusy = pill == TextKeys.Keys.Calendar.Now.PillBusy;
        var reserved = state.IsClosed || state.Occupied > 0 ? null
            : state.ReservedFor is { } held ? T(TextKeys.Keys.Calendar.Now.ReservedFor, new { time = Clock(held.Start), guest = GuestText(held) })
            : state.ReservedUntil is { } free ? T(TextKeys.Keys.Calendar.Now.ReservedUntil, new { time = Clock(free) })
            : null;
        // Ein überfälliger Gast kommt nicht „danach“: der Raum wartet auf ihn.
        var next = state.Next is not { } a || a.Id == state.ReservedFor?.Id && reserved is not null ? null
            : T(DayLayout.OverdueMinutes(a, _time.GetUtcNow()) > 0 ? TextKeys.Keys.Calendar.Now.ReservedFor : TextKeys.Keys.Calendar.Now.Next,
                new { time = Clock(a.Start), guest = GuestText(a) });
        var places = state.Room.Places <= 1 || reserved is not null ? null
            : T(isBusy ? TextKeys.Keys.Calendar.Now.PlacesTaken : TextKeys.Keys.Calendar.Now.Places, new { occupied = state.Occupied, places = state.Room.Places });
        var busy = state.Room.IsArea || state.Occupied == 0 ? null
            : state.BusyUntil is not { } until ? T(TextKeys.Keys.Calendar.Now.BusyOverTime)
            : T((isBusy, state.IsApproximate) switch
            {
                (true, false) => TextKeys.Keys.Calendar.Now.Until,
                (true, true) => TextKeys.Keys.Calendar.Now.UntilAbout,
                (false, false) => TextKeys.Keys.Calendar.Now.BusyUntil,
                _ => TextKeys.Keys.Calendar.Now.BusyUntilAbout,
            }, new { time = Clock(until) });
        var care = state.Care is not { } task ? null
            : state.IsCareOverdue ? T(TextKeys.Keys.Calendar.Now.CareDueSince, new { time = Clock(task.Until) })
            : T(TextKeys.Keys.Calendar.Now.CareUntil, new { time = Clock(task.Until) });
        return (state.Room.Id, state.Next?.Id, new NowRowData(state.Room.Name, "Transparent")
        {
            Line = Dots(places, busy, reserved, care, next),
            Pill = T(pill),
            IsPillOk = state.IsFree,
            IsPillWarn = state.IsCareOverdue,
        });
    }
}
