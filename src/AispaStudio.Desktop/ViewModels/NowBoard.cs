using AispaStudio.Contracts;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Warum ein Eintrag unter „Überfällig“ steht.</summary>
public enum NowDelay
{
    /// <summary>Gebucht, begonnen, nicht eingecheckt (wie <see cref="CalendarItem.IsOverdue"/>).</summary>
    NotArrived,

    /// <summary>Die Behandlung hätte schon zu Ende sein sollen.</summary>
    OverTime,

    /// <summary>Eingecheckt, der Beginn ist vorbei, die Person ist noch bei einem früheren Gast.</summary>
    Waiting,
}

/// <summary>Woran die Leiste eine laufende Behandlung erkennt.</summary>
public enum NowRun
{
    /// <summary>Die Person hat „begonnen“ gemeldet.</summary>
    Running,

    /// <summary>Eingecheckt und die Zeit läuft; ein echter Beginn ist nicht gemeldet.</summary>
    Planned,

    /// <summary>Einwirkzeit: die Person ist frei.</summary>
    Processing,
}

public sealed record NowOverdue(AppointmentDto Appointment, NowDelay Delay, int Minutes);

public sealed record NowTreatment(AppointmentDto Appointment, NowRun Run, DateTimeOffset Until, bool IsApproximate, int MinutesLeft, double Progress);

public sealed record NowWaiting(AppointmentDto Appointment, int MinutesUntil);

/// <summary><c>PersonFreeAt</c>: die Person ist über den Beginn hinaus noch bei einem anderen Gast.</summary>
public sealed record NowComing(AppointmentDto Appointment, DateTimeOffset? PersonFreeAt);

/// <summary>
/// Ein Raum jetzt. <c>Occupied</c>: belegte Plätze; <c>BusyUntil</c> fehlt, wenn eine Behandlung darin über der Zeit ist.
/// <c>Care</c>: fällige Raumpflege. <c>Next</c>: der nächste Termin, der den Raum braucht.
/// Ist er belegt geführt, aber niemand darin: <c>ReservedFor</c> ist der erwartete Gast, der ihn hält, sonst sagt <c>ReservedUntil</c>, bis wann.
/// </summary>
public sealed record NowRoom(RoomDto Room, int Occupied, DateTimeOffset? BusyUntil, bool IsApproximate, AppointmentDto? Next,
    RoomCareTaskDto? Care, bool IsCareOverdue, bool IsClosed, bool IsReserved)
{
    public AppointmentDto? ReservedFor { get; init; }

    public DateTimeOffset? ReservedUntil { get; init; }

    /// <summary>Ein Raum, der kein Bereich ist, ist schon mit einem Gast belegt und dort, wo ihn der Kalender belegt führt (<see cref="DayLayout.IsOccupied"/>).</summary>
    public bool IsFree => !IsClosed && !IsReserved && Care is null && (Room.IsArea ? Occupied < Room.Places : Occupied == 0);
}

/// <summary>
/// Teilt den schon geladenen Tag für die Leiste „Jetzt“ ein (T-526). Rechnet nur mit dem, was hereinkommt, auch ohne Verbindung.
/// Was „überfällig“, das Ende einer Behandlung und „Raumpflege fällig“ heißen, steht in <see cref="DayLayout"/>, wie bei Terminkarte und Meldungen.
/// Jeder Termin steht in höchstens einer Gruppe.
/// </summary>
public sealed record NowBoard(
    IReadOnlyList<NowOverdue> Overdue,
    IReadOnlyList<NowTreatment> InTreatment,
    IReadOnlyList<NowWaiting> Waiting,
    IReadOnlyList<NowComing> Soon,
    IReadOnlyList<NowComing> Later,
    IReadOnlyList<NowRoom> Rooms)
{
    /// <summary>„Kommt in 45 Min.“</summary>
    public static readonly TimeSpan SoonWindow = TimeSpan.FromMinutes(45);

    /// <summary>So viele erwartete Termine sind mindestens zu sehen (mit den nicht eingecheckten), wie bisher unter „Als Nächstes“.</summary>
    public const int ExpectedShown = 6;

    /// <summary>Über der Zeit oder über den Termin hinaus wartend, je Termin: Das zeigt auch die Terminkarte („nicht eingecheckt“ rechnet sie selbst, mit derselben Regel).</summary>
    public IReadOnlyDictionary<Guid, NowOverdue> Late => Overdue.Where(o => o.Delay != NowDelay.NotArrived).ToDictionary(o => o.Appointment.Id);

    /// <summary>Nur die gezeigten Termine (Gast-, Personen- oder Raumfilter); eingeteilt wurde schon über alle.</summary>
    public NowBoard Only(Func<AppointmentDto, bool> shown, Func<RoomDto, bool> room) => new(
        [.. Overdue.Where(o => shown(o.Appointment))],
        [.. InTreatment.Where(t => shown(t.Appointment))],
        [.. Waiting.Where(w => shown(w.Appointment))],
        [.. Soon.Where(c => shown(c.Appointment))],
        [.. Later.Where(c => shown(c.Appointment))],
        [.. Rooms.Where(r => room(r.Room))]);

    /// <summary>„Später“ gekürzt auf <see cref="ExpectedShown"/>; erst hier, also nach dem Filtern.</summary>
    public IEnumerable<NowComing> LaterShown => Later.Take(Math.Max(0, ExpectedShown - Soon.Count - Overdue.Count(o => o.Delay == NowDelay.NotArrived)));

    public bool IsQuiet => Overdue.Count + InTreatment.Count + Waiting.Count + Soon.Count + Later.Count == 0;

    public static NowBoard Build(CalendarDay day, IReadOnlyList<RoomDto> rooms, IReadOnlyList<AreaVisitDto> areaVisits, DateTimeOffset now)
    {
        var overdue = new List<NowOverdue>();
        var running = new List<NowTreatment>();
        var waiting = new List<NowWaiting>();
        var expected = new List<AppointmentDto>();
        var checkedIn = day.Appointments.Where(a => a.Status == AppointmentStatus.CheckedIn).ToList();
        foreach (var a in day.Appointments.OrderBy(a => a.Start))
        {
            if (a.Status == AppointmentStatus.Booked)
            {
                var late = DayLayout.OverdueMinutes(a, now);
                if (late > 0)
                {
                    overdue.Add(new(a, NowDelay.NotArrived, late));
                }
                else if (DayLayout.BookedUntil(a) > now)
                {
                    expected.Add(a);
                }
            }
            else if (a.Status == AppointmentStatus.CheckedIn)
            {
                var begun = a.StartedAt is not null || a.Start <= now;
                if (!begun || (a.StartedAt is null && checkedIn.Any(other => Binds(other, a, now))))
                {
                    var past = (int)Math.Floor((now - a.Start).TotalMinutes);
                    if (past > 0)
                    {
                        overdue.Add(new(a, NowDelay.Waiting, past));
                    }
                    else
                    {
                        waiting.Add(new(a, (int)Math.Ceiling((a.Start - now).TotalMinutes)));
                    }

                    continue;
                }

                var until = DayLayout.ExpectedEnd(a);
                var over = (int)Math.Floor((now - until).TotalMinutes);
                if (over > 0)
                {
                    overdue.Add(new(a, NowDelay.OverTime, over));
                    continue;
                }

                running.Add(Treatment(a, until, now));
            }
        }

        var soon = expected.Where(a => a.Start.AddMinutes(a.LateMinutes ?? 0) <= now + SoonWindow).ToList();
        var later = expected.Except(soon);
        NowComing Coming(AppointmentDto a) => new(a, running
            .Where(r => r.Appointment.EmployeeId == a.EmployeeId && r.Run != NowRun.Processing && r.Until > a.Start)
            .Select(r => (DateTimeOffset?)r.Until).Max());

        var occupants = running.Select(r => (r.Appointment, Until: (DateTimeOffset?)r.Until, r.IsApproximate))
            .Concat(overdue.Where(o => o.Delay == NowDelay.OverTime).Select(o => (o.Appointment, Until: (DateTimeOffset?)null, IsApproximate: false)))
            .ToList();
        var states = rooms.Select(room =>
        {
            var inside = occupants.Where(o => o.Appointment.RoomId == room.Id).ToList();
            var persons = room.IsArea
                ? areaVisits.Where(v => v.RoomId == room.Id && !v.IsCancelled && v.From <= now && now < v.Until).Sum(v => v.Persons)
                : inside.Count;
            var care = (day.RoomCare?.Tasks ?? []).Where(t => t.RoomId == room.Id && DayLayout.IsCareDue(t, now)).OrderBy(t => t.From).FirstOrDefault();
            var next = day.Appointments
                .Where(a => a.RoomId == room.Id && DayLayout.BookedUntil(a) > now && a.Status is AppointmentStatus.Booked or AppointmentStatus.CheckedIn
                    && inside.All(o => o.Appointment.Id != a.Id))
                .OrderBy(a => a.Start).FirstOrDefault();
            var until = inside.Count == 0 || inside.Any(o => o.Until is null) ? null : inside.Max(o => o.Until);
            // Was den Raum hält, ohne dass jemand darin ist: ein Termin samt Vor- und Nachbereitung.
            var holding = persons > 0 ? [] : day.Appointments
                .Where(a => a.RoomId == room.Id && a.Status != AppointmentStatus.Cancelled && a.BlockedFrom <= now && now < a.BlockedUntil)
                .OrderBy(a => a.Start).ToList();
            var guest = holding.FirstOrDefault(a => a.Status is AppointmentStatus.Booked or AppointmentStatus.CheckedIn && DayLayout.BookedUntil(a) > now);
            return new NowRoom(room, persons, until, inside.Any(o => o.IsApproximate), next, care,
                care is not null && DayLayout.IsCareOverdue(care, now),
                DayLayout.IsBlocked(day, byRoom: true, room.Id, now, now.AddTicks(1)),
                !room.IsArea && DayLayout.IsOccupied(day, byRoom: true, room.Id, now, now.AddTicks(1)))
            {
                ReservedFor = guest,
                ReservedUntil = guest is null && holding.Count > 0 ? holding.Max(a => a.BlockedUntil) : null,
            };
        });

        return new(
            [.. overdue.OrderByDescending(o => o.Minutes)],
            [.. running.OrderBy(r => r.Until).ThenBy(r => r.Appointment.Start)],
            waiting,
            [.. soon.Select(Coming)],
            [.. later.Select(Coming)],
            [.. states.OrderByDescending(r => r.IsCareOverdue).ThenByDescending(r => r.Care is not null).ThenBy(r => r.IsFree)
                .ThenBy(r => r.BusyUntil ?? DateTimeOffset.MaxValue)]);
    }

    /// <summary>Hält ein früher begonnener, eingecheckter Termin dieselbe Person noch fest? In seiner Einwirkzeit ist sie frei.</summary>
    private static bool Binds(AppointmentDto earlier, AppointmentDto later, DateTimeOffset now) =>
        earlier.Id != later.Id && earlier.EmployeeId == later.EmployeeId && earlier.Start < later.Start
        && (earlier.StartedAt is not null || (earlier.Start <= now && now < earlier.End))
        && !IsFreedFor(earlier, later, now);

    /// <summary>
    /// Während des Einwirkens beim früheren Gast ist die Person frei. Danach bleibt sie es nur für einen, dessen Beginn im geplanten Einwirken lag: Ein verspäteter
    /// Beginn schiebt das Einwirken über den Beginn des nächsten Gasts, der dann trotzdem wartet.
    /// </summary>
    private static bool IsFreedFor(AppointmentDto earlier, AppointmentDto later, DateTimeOffset now)
    {
        if (ProcessingWindow(earlier) is not { } window || now < window.From)
        {
            return false;
        }

        var (handsOn, processing) = DayLayout.ProcessingOf(earlier);
        return now < window.Until || later.Start < earlier.Start.AddMinutes(handsOn + processing);
    }

    private static bool IsProcessing(AppointmentDto a, DateTimeOffset now) =>
        ProcessingWindow(a) is { } window && window.From <= now && now < window.Until;

    private static (DateTimeOffset From, DateTimeOffset Until)? ProcessingWindow(AppointmentDto a)
    {
        var (handsOn, processing) = DayLayout.ProcessingOf(a);
        var from = (a.StartedAt ?? a.Start).AddMinutes(handsOn);
        return processing > 0 ? (from, from.AddMinutes(processing)) : null;
    }

    private static NowTreatment Treatment(AppointmentDto a, DateTimeOffset until, DateTimeOffset now)
    {
        var from = a.StartedAt ?? a.Start;
        var total = (until - from).TotalMinutes;
        var run = IsProcessing(a, now) ? NowRun.Processing : a.StartedAt is null ? NowRun.Planned : NowRun.Running;
        return new(a, run, until, a.StartedAt is { } started && (started - a.Start).TotalMinutes >= 1,
            Math.Max(0, (int)Math.Ceiling((until - now).TotalMinutes)), total <= 0 ? 0 : Math.Clamp((now - from).TotalMinutes / total, 0, 1));
    }
}
