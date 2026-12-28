using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Besetzung eines Tages in der letzten Zeile des Wochenplans (Brief 5.32): Spalte <c>Index</c>, das Profil aus der Zeitachse und ob der Tag heute ist;
/// <c>Plan</c> liefert Achse und gewählte Stunde, die alle Tage teilen.
/// </summary>
public sealed record RosterStaffingDay(int Index, RosterTimelineDay Day, bool IsToday, RosterPlanViewModel Plan)
{
    public bool IsFirst => Index == 0;

    public bool IsClosed => Day.IsClosed;

    public bool HasProfile => !Day.IsClosed;

    /// <summary>Die Stundenlinien des Tages hinter dem Profil, wie hinter den Zeilen.</summary>
    public IReadOnlyList<RosterAxisMark> Lines => Index < Plan.Heads.Count ? Plan.Heads[Index].Lines : [];
}

public sealed partial class RosterPlanViewModel
{
    /// <summary>Besetzung je Tag (Zahlen vom Server, <c>RosterWeek.HourlyStaffing</c>), in derselben Spaltenteilung wie die Zeilen darüber.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<RosterStaffingDay> StaffingDays { get; private set; } = [];

    /// <summary>Die Besetzung steht nur im Wochenplan des Teams (nie auf der Personenkarte) und nur mit Personen im Plan.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStaffingSection))]
    public partial bool ShowsStaffing { get; private set; }

    /// <summary>Es gibt Dienste, aber keine Öffnungszeiten in der Woche: unter der Besetzung steht der Weg zur Einstellung.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStaffingSection))]
    public partial bool ShowsStaffingHint { get; private set; }

    /// <summary>Ohne Personen entfällt der ganze Abschnitt.</summary>
    public bool HasStaffingSection => ShowsStaffing || ShowsStaffingHint;

    /// <summary>Zeitachse der Woche (Brief 5.32): Achse, Marken, geschlossene Tage und das Besetzungsprofil je Tag; ohne geladene Woche <c>null</c>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ClosedDays))]
    public partial RosterTimeline? Timeline { get; private set; }

    /// <summary>Je Tag, ob er geschlossen und darum schmal ist; für <c>RosterDayColumns.ClosedDays</c> in Kopf und Besetzung.</summary>
    public IReadOnlyList<bool> ClosedDays => Timeline?.ClosedDays ?? [];

    /// <summary>Stand unter dem Wochentitel: „KW 51 · Veröffentlicht am 12.12., 16:20“, mit Entwürfen „KW 51 · 3 Entwürfe, noch nicht veröffentlicht“, sonst „KW 51“.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDraftStatus))]
    public partial string StatusLine { get; private set; } = string.Empty;

    /// <summary>Tooltip am Stand: die Zeile, mit Entwürfen dazu „Zuletzt veröffentlicht am …“.</summary>
    [ObservableProperty]
    public partial string StatusTip { get; private set; } = string.Empty;

    /// <summary>Mit Entwürfen steht der Stand in accent 600.</summary>
    public bool HasDraftStatus => DraftCount > 0;

    /// <summary>Die Jetzt-Linie, nur heute und innerhalb der Achse; <see cref="Tick"/> rechnet sie neu.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNow), nameof(NowDay), nameof(NowOffset), nameof(NowText))]
    public partial RosterNow? Now { get; private set; }

    public bool HasNow => Now is not null;

    /// <summary>Spalte der Jetzt-Linie, ohne Linie −1.</summary>
    public int NowDay => Now?.Day ?? -1;

    public double NowOffset => Now?.Offset ?? 0;

    public string NowText => Now?.Text ?? string.Empty;

    /// <summary>Tag der gewählten Stunde (0 bis 6), ohne Wahl -1.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHourSelection))]
    public partial int SelectedDay { get; private set; } = -1;

    /// <summary>Gewählte Stunde (Beginn, 0 bis 23), ohne Wahl -1.</summary>
    [ObservableProperty]
    public partial int SelectedHour { get; private set; } = -1;

    public bool HasHourSelection => SelectedDay >= 0;

    /// <summary>Lage der gewählten Stunde als Anteil der Achse, für die Hervorhebung im ganzen Tag.</summary>
    [ObservableProperty]
    public partial double SelectedHourStart { get; private set; }

    [ObservableProperty]
    public partial double SelectedHourEnd { get; private set; }

    /// <summary>Zeile unter „Besetzung“: „Di. 15.12., 11–12 Uhr: 4 Personen“ oder „… niemand im Dienst“; ohne Wahl leer.</summary>
    [ObservableProperty]
    public partial string HourReading { get; private set; } = string.Empty;

    /// <summary>Stunde aus dem Besetzungsprofil: <c>null</c> hebt die Wahl auf.</summary>
    [RelayCommand]
    private void PickHour(RosterHourPick? pick)
    {
        if (pick is null)
        {
            ClearHour();
        }
        else
        {
            SelectHour(pick.Day, pick.Hour);
        }
    }

    /// <summary>Wählt eine Stunde eines Tages: Personen, die dann am Standort nicht im Dienst sind (mindestens 30 Minuten), stehen gedimmt.</summary>
    public void SelectHour(int dayIndex, int hour)
    {
        if (Timeline is not { } timeline || dayIndex < 0 || dayIndex >= timeline.Days.Count || hour < timeline.Axis.StartHour || hour >= timeline.Axis.EndHour)
        {
            ClearHour();
            return;
        }

        SelectedDay = dayIndex;
        SelectedHour = hour;
        SelectedHourStart = timeline.Axis.OffsetOf(hour);
        SelectedHourEnd = timeline.Axis.OffsetOf(hour + 1);
        var count = timeline.CountAt(dayIndex, hour);
        HourReading = T(TextKeys.Keys.Roster.Timeline.Reading, new
        {
            day = DayLayout.ShortDay(timeline.Days[dayIndex].Date),
            from = hour,
            until = hour + 1,
            state = count == 0 ? T(TextKeys.Keys.Roster.Staffing.Nobody) : T(TextKeys.Keys.Roster.Timeline.People, new { count }),
        });
        foreach (var row in Rows)
        {
            row.IsDimmed = !timeline.IsOnDuty(row.Cells[dayIndex].Cell, hour);
        }
    }

    public void ClearHour()
    {
        SelectedDay = -1;
        SelectedHour = -1;
        HourReading = string.Empty;
        foreach (var row in Rows)
        {
            row.IsDimmed = false;
        }
    }

    /// <summary>Rechnet die Jetzt-Linie neu; die Ansicht ruft es zur vollen Minute auf, solange sie angezeigt wird (wie der Kalender).</summary>
    public void Tick() => Now = Timeline is { } timeline && SelectedLocation?.Id is { } locationId
        ? timeline.NowAt(TimeZoneInfo.ConvertTime(_context.Now, _context.ZoneAt(locationId)).DateTime)
        : null;

    private void BuildTimeline(RosterWeek week, Guid locationId, RosterTimeline timeline)
    {
        Timeline = timeline;
        var number = new { week = ISOWeek.GetWeekOfYear(week.From.ToDateTime(TimeOnly.MinValue)) };
        var published = week.LastPublishedAt is { } at && DayLayout.Local(at, _context.ZoneAt(locationId)) is var local ? $"{DisplayFormats.Current.DayMonth(local)}, {DisplayFormats.Time(local)}" : null;
        StatusLine = week.Drafts > 0
            ? T(TextKeys.Keys.Roster.Timeline.StatusDrafts, new { number.week, count = week.Drafts })
            : published is not null
                ? T(TextKeys.Keys.Roster.Timeline.StatusPublished, new { number.week, at = published })
                : T(TextKeys.Keys.Roster.Timeline.Status, new { number.week });

        // Mit Entwürfen nennt der Tooltip auch die letzte Veröffentlichung, die die Zeile dann nicht zeigt.
        StatusTip = week.Drafts > 0 && published is not null
            ? $"{StatusLine} · {T(TextKeys.Keys.Roster.Timeline.LastPublished, new { at = published })}"
            : StatusLine;
        ClearHour();
        Tick();
    }

    private void ClearStaffing()
    {
        Timeline = null;
        StatusLine = string.Empty;
        StatusTip = string.Empty;
        Now = null;
        ClearHour();
        StaffingDays = [];
        ShowsStaffing = false;
        ShowsStaffingHint = false;
    }

    private void BuildStaffing(RosterWeek week, Guid locationId, DateOnly today, RosterTimeline timeline)
    {
        StaffingDays = [.. timeline.Days.Select((day, index) => new RosterStaffingDay(index, day, day.Date == today, this))];
        var hasDutyHere = Rows.Any(r => r.Cells.Any(c => c.Cell.Entries.Any(e => e.Kind == RosterKind.Work && e.LocationId == locationId)));
        ShowsStaffing = ShowsNames && Rows.Count > 0;
        ShowsStaffingHint = ShowsStaffing && hasDutyHere && !(week.HourlyStaffing ?? []).Any(h => h.Open);
    }
}
