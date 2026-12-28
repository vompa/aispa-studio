using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Achse des Wochenplans in ganzen Stunden, für alle Tage gleich (Brief 5.32); ein Schluss um 23:59 zählt als 24 Uhr.</summary>
public sealed record RosterAxis(int StartHour, int EndHour)
{
    public int Hours => EndHour - StartHour;

    /// <summary>Lage einer Uhrzeit (in Stunden) als Anteil 0 bis 1; was außerhalb liegt, klemmt an den Rand.</summary>
    public double OffsetOf(double hour) => Hours <= 0 ? 0 : Math.Clamp((hour - StartHour) / Hours, 0, 1);

    public double OffsetOf(TimeOnly time) => OffsetOf(HourOf(time));

    internal static double HourOf(TimeOnly time) => MinuteOf(time) / 60d;

    /// <summary>Ganze Minuten seit Mitternacht wie am Server; 23:59 gilt als Tagesende.</summary>
    internal static int MinuteOf(TimeOnly time) => time == new TimeOnly(23, 59) ? 24 * 60 : (time.Hour * 60) + time.Minute;
}

/// <summary>Eine Uhrzeit im Kopf eines Tages: <c>Offset</c> als Anteil der Achse, <c>Text</c> die Stunde („9“).</summary>
public sealed record RosterAxisMark(int Hour, double Offset)
{
    public string Text => Hour.ToString(CultureInfo.InvariantCulture);

    /// <summary>Die erste Marke steht linksbündig am Anfang der Achse, die letzte rechtsbündig am Ende, die übrigen mittig über ihrer Stunde.</summary>
    public bool IsStart => Offset <= 0;

    public bool IsEnd => Offset >= 1;
}

/// <summary>
/// Ein Dienst als Balken (Brief 5.8): <c>Start</c> und <c>End</c> als Anteil der Achse, <c>Text</c> „9–17“, <c>ToolTip</c> „09:00–17:00“ (an einem anderen Standort mit dessen Namen).
/// <c>Location</c> ist nur bei einem Dienst an einem anderen Standort gesetzt.
/// </summary>
public sealed record RosterShiftBar(double Start, double End, string Text, string ToolTip, bool IsPlanned, string Location)
{
    public bool IsElsewhere => Location.Length > 0;

    /// <summary>Der Tag ist ein Entwurf: der Balken trägt rundum eine gestrichelte Linie (Brief 5.32).</summary>
    public bool IsDraft { get; init; }
}

/// <summary>
/// Eine Stufe des Besetzungsprofils: gleiche Nachbarstunden <c>FromHour</c> bis <c>UntilHour</c>, Lage als Anteil der Achse, <c>Count</c> Personen,
/// <c>Height</c> relativ zum Höchstwert der Woche (0 bis 1); <c>IsGap</c>: geöffnet und niemand im Dienst.
/// </summary>
public sealed record StaffingStep(int FromHour, int UntilHour, double Start, double End, int Count, double Height, bool IsOpen)
{
    public bool IsGap => IsOpen && Count == 0;
}

/// <summary>Besetzung eines Tages: Stufen, „5 Personen“ und der Hinweis darunter („19–20 Uhr niemand“ oder „17–20 Uhr nur 1“, sonst leer).</summary>
public sealed record RosterDayProfile(IReadOnlyList<StaffingStep> Steps, string PeopleText, string NoteText)
{
    public bool HasGap => Steps.Any(s => s.IsGap);

    public bool HasNote => NoteText.Length > 0;
}

/// <summary>Ein Tag der Zeitachse; <c>IsClosed</c>: keine Öffnung und kein Eintrag, keine Abwesenheit, kein Entwurf (schmale Spalte 96).</summary>
public sealed record RosterTimelineDay(DateOnly Date, bool IsClosed, RosterDayProfile Profile, string AutomationName);

/// <summary>Die Jetzt-Linie: Spalte des Tages, Lage als Anteil der Achse und die Uhrzeit „14:20“.</summary>
public sealed record RosterNow(int Day, double Offset, string Text);

/// <summary>Eine gewählte Stunde in der Besetzung; ohne Wahl übergibt das Profil <c>null</c>.</summary>
public sealed record RosterHourPick(int Day, int Hour);

/// <summary>
/// Zeitachse einer Woche (Brief 5.32): Achse, Marken, Balken je Dienst, Besetzungsprofil je Tag und die Jetzt-Linie. Rechnet nur aus dem, was der Server liefert
/// (<see cref="RosterWeek"/>): Profil und Lesezeile nehmen die Zahlen aus <c>HourlyStaffing</c>; selbst gezählt werden nur die Personen je Tag (wie die Zeile „Besetzung“)
/// und, für das Dimmen, wer in einer Stunde mindestens 30 Minuten Dienst hat (dieselbe Regel wie der Server).
/// </summary>
public sealed class RosterTimeline
{
    /// <summary>Ohne Öffnung und ohne Dienst gilt 8 bis 20 Uhr.</summary>
    private static readonly RosterAxis FallbackAxis = new(8, 20);

    /// <summary>Eine Marke je drei Stunden; näher als zwei Stunden an der ersten oder drei an der letzten entfällt sie, damit sich die Zahlen nicht überdecken.</summary>
    private const int MarkStep = 3;

    private const int MarkGap = 2;

    /// <summary>Wie der Server: eine Person zählt in einer Stunde mit mindestens 30 Minuten Dienst.</summary>
    private const double MinutesOnDuty = 30;

    private readonly RosterWeek _week;
    private readonly Guid _locationId;

    private RosterTimeline(RosterWeek week, Guid locationId, RosterAxis axis)
    {
        _week = week;
        _locationId = locationId;
        Axis = axis;
    }

    public RosterAxis Axis { get; }

    /// <summary>Uhrzeiten im Kopf jedes Tages.</summary>
    public IReadOnlyList<RosterAxisMark> Marks { get; private init; } = [];

    public IReadOnlyList<RosterTimelineDay> Days { get; private init; } = [];

    /// <summary>Je Tag, ob er geschlossen und darum schmal ist; für <c>RosterDayColumns.ClosedDays</c>.</summary>
    public IReadOnlyList<bool> ClosedDays => [.. Days.Select(d => d.IsClosed)];

    public static RosterTimeline Of(RosterWeek week, Guid locationId, ITranslator texts)
    {
        var axis = AxisOf(week, locationId);
        var hourly = week.HourlyStaffing ?? [];
        var highest = Math.Max(1, hourly.Select(h => h.Count).DefaultIfEmpty(0).Max());
        return new RosterTimeline(week, locationId, axis)
        {
            Marks = MarksOf(axis),
            Days =
            [
                .. week.Dates.Select((date, day) =>
                {
                    var closed = IsClosed(week, date, day);
                    var profile = closed ? new RosterDayProfile([], string.Empty, string.Empty) : ProfileOf(week, locationId, date, day, axis, highest, texts);
                    return new RosterTimelineDay(date, closed, profile, NameOf(date, profile, texts));
                }),
            ],
        };
    }

    /// <summary>Die Balken eines Tages, ein Balken je Dienst; Dienste an anderen Standorten klemmen an den Rand der Achse.</summary>
    public IReadOnlyList<RosterShiftBar> BarsOf(RosterCell cell, bool isPlanned, Func<Guid?, string> locationName) =>
    [
        .. cell.Entries.Where(e => e.Kind == RosterKind.Work && e.Start is not null && e.End is not null).OrderBy(e => e.Start).Select(e =>
        {
            var location = e.LocationId == _locationId ? string.Empty : locationName(e.LocationId);
            var times = $"{e.Start:HH:mm}–{e.End:HH:mm}";
            return new RosterShiftBar(Axis.OffsetOf(e.Start!.Value), Axis.OffsetOf(e.End!.Value), $"{Short(e.Start.Value)}–{Short(e.End.Value)}",
                location.Length > 0 ? $"{times}, {location}" : times, isPlanned, location) { IsDraft = cell.Draft };
        }),
    ];

    /// <summary>Ist die Person in der Stunde <paramref name="hour"/> am Standort im Dienst? Wie der Server zählt die Summe aller Dienste der Stunde (mindestens 30 Minuten).</summary>
    public bool IsOnDuty(RosterCell cell, int hour) =>
        cell.Entries.Where(e => e.Kind == RosterKind.Work && e.LocationId == _locationId && e.Start is not null && e.End is not null)
            .Sum(e => Math.Max(0, Math.Min(RosterAxis.MinuteOf(e.End!.Value), (hour + 1) * 60) - Math.Max(RosterAxis.MinuteOf(e.Start!.Value), hour * 60))) >= MinutesOnDuty;

    /// <summary>Personen im Dienst laut Server am Tag <paramref name="day"/> in der Stunde <paramref name="hour"/>.</summary>
    public int CountAt(int day, int hour) =>
        day >= 0 && day < _week.Dates.Count ? (_week.HourlyStaffing ?? []).FirstOrDefault(h => h.Date == _week.Dates[day] && h.Hour == hour)?.Count ?? 0 : 0;

    /// <summary>Die Jetzt-Linie zur Ortszeit <paramref name="local"/>: nur an einem offenen Tag dieser Woche (ein geschlossener hat keine Uhrzeiten) und innerhalb der Achse, sonst <c>null</c>.</summary>
    public RosterNow? NowAt(DateTime local)
    {
        var day = _week.Dates.ToList().IndexOf(DateOnly.FromDateTime(local));
        var hour = local.TimeOfDay.TotalHours;
        return day < 0 || Days[day].IsClosed || hour < Axis.StartHour || hour > Axis.EndHour
            ? null
            : new RosterNow(day, Axis.OffsetOf(hour), local.ToString("HH:mm", CultureInfo.InvariantCulture));
    }

    /// <summary>Uhrzeit kurz: volle Stunden ohne Minuten („9“, „9:30“), 23:59 als „24“.</summary>
    internal static string Short(TimeOnly time) => time == new TimeOnly(23, 59)
        ? "24"
        : time.Minute == 0 ? time.Hour.ToString(CultureInfo.InvariantCulture) : time.ToString("H:mm", CultureInfo.InvariantCulture);

    private static RosterAxis AxisOf(RosterWeek week, Guid locationId)
    {
        var spans = (week.Openings ?? []).Select(o => (o.Start, o.End))
            .Concat(week.Employees.SelectMany(r => r.Days).SelectMany(c => c.Entries)
                .Where(e => e.Kind == RosterKind.Work && e.LocationId == locationId && e.Start is not null && e.End is not null)
                .Select(e => (Start: e.Start!.Value, End: e.End!.Value)))
            .ToList();
        return spans.Count == 0
            ? FallbackAxis
            : new RosterAxis((int)Math.Floor(spans.Min(s => RosterAxis.HourOf(s.Start))), (int)Math.Ceiling(spans.Max(s => RosterAxis.HourOf(s.End))));
    }

    private static List<RosterAxisMark> MarksOf(RosterAxis axis)
    {
        var hours = new List<int> { axis.StartHour };
        for (var hour = (axis.StartHour / MarkStep + 1) * MarkStep; hour < axis.EndHour; hour += MarkStep)
        {
            if (hour - axis.StartHour >= MarkGap && axis.EndHour - hour >= MarkStep)
            {
                hours.Add(hour);
            }
        }

        hours.Add(axis.EndHour);
        return [.. hours.Select(h => new RosterAxisMark(h, axis.OffsetOf(h)))];
    }

    private static bool IsClosed(RosterWeek week, DateOnly date, int day) =>
        !(week.Openings ?? []).Any(o => o.Date == date) && week.Employees.All(r => r.Days.Count <= day || (r.Days[day].Entries.Count == 0 && !r.Days[day].Draft));

    private static RosterDayProfile ProfileOf(RosterWeek week, Guid locationId, DateOnly date, int day, RosterAxis axis, int highest, ITranslator texts)
    {
        var slots = (week.HourlyStaffing ?? []).Where(h => h.Date == date).ToDictionary(h => h.Hour);
        var steps = new List<StaffingStep>();
        for (var hour = axis.StartHour; hour < axis.EndHour; hour++)
        {
            var slot = slots.GetValueOrDefault(hour);
            var (open, count) = (slot?.Open == true, slot?.Count ?? 0);
            if (steps.Count > 0 && steps[^1].IsOpen == open && steps[^1].Count == count)
            {
                steps[^1] = steps[^1] with { UntilHour = hour + 1, End = axis.OffsetOf(hour + 1) };
                continue;
            }

            steps.Add(new StaffingStep(hour, hour + 1, axis.OffsetOf(hour), axis.OffsetOf(hour + 1), count, (double)count / highest, open));
        }

        // Ohne Profil und ohne Dienst (etwa ohne Öffnungszeiten) bleibt die Zeile leer: „0 Personen“ unter einem leeren Profil wirkte wie ein Fehler.
        var people = week.Employees.Count(r => r.Days.Count > day && r.Days[day].Entries.Any(e => e.Kind == RosterKind.Work && e.LocationId == locationId));
        var peopleText = people == 0 && !steps.Any(s => s.IsOpen || s.Count > 0) ? string.Empty : texts.Translate(TextKeys.Keys.Roster.Timeline.People, new { count = people });
        return new RosterDayProfile(steps, peopleText, NoteOf(steps, texts));
    }

    /// <summary>Lücken zuerst („11–12, 19–20 Uhr niemand“); ohne Lücke die Zeiten mit nur einer Person (höchstens zwei), sonst nichts.</summary>
    private static string NoteOf(List<StaffingStep> steps, ITranslator texts)
    {
        static string Hours(IEnumerable<StaffingStep> list) => string.Join(", ", list.Select(s => $"{s.FromHour}–{s.UntilHour}"));
        var gaps = steps.Where(s => s.IsGap).ToList();
        if (gaps.Count > 0)
        {
            return texts.Translate(TextKeys.Keys.Roster.Timeline.Gap, new { hours = Hours(gaps) });
        }

        var thin = steps.Where(s => s.IsOpen && s.Count == 1).Take(2).ToList();
        return thin.Count > 0 ? texts.Translate(TextKeys.Keys.Roster.Timeline.OnlyOne, new { hours = Hours(thin) }) : string.Empty;
    }

    /// <summary>Der Hinweis in gesprochener Form für den Screenreader (Brief 5.32): „19 bis 20 Uhr niemand im Dienst“ statt „19–20 Uhr niemand“.</summary>
    private static string SpokenNoteOf(IReadOnlyList<StaffingStep> steps, ITranslator texts)
    {
        string Hours(IEnumerable<StaffingStep> list) =>
            string.Join(", ", list.Select(s => texts.Translate(TextKeys.Keys.Roster.Staffing.Span, new { from = s.FromHour, until = s.UntilHour })));
        var gaps = steps.Where(s => s.IsGap).ToList();
        if (gaps.Count > 0)
        {
            return texts.Translate(TextKeys.Keys.Roster.Timeline.GapName, new { hours = Hours(gaps) });
        }

        var thin = steps.Where(s => s.IsOpen && s.Count == 1).Take(2).ToList();
        return thin.Count > 0 ? texts.Translate(TextKeys.Keys.Roster.Timeline.OnlyOneName, new { hours = Hours(thin) }) : string.Empty;
    }

    private static string NameOf(DateOnly date, RosterDayProfile profile, ITranslator texts) => profile.HasNote
        ? texts.Translate(TextKeys.Keys.Roster.Timeline.DayNameNote, new { day = DayLayout.ShortDay(date), people = profile.PeopleText, note = SpokenNoteOf(profile.Steps, texts) })
        : texts.Translate(TextKeys.Keys.Roster.Timeline.DayName, new { day = DayLayout.ShortDay(date), people = profile.PeopleText });
}
