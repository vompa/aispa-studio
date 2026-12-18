using AispaStudio.Api.Roster;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Demo.Cases;

/// <summary>Gast ohne Namen („Gast 1 · Name folgt“): gibt es nur in einer gemeinsamen Buchung und läuft auf die buchende Person.</summary>
internal static class PlaceholderGuestCases
{
    private const string AreaName = "Finnische Sauna";
    private const int AreaMinutes = 60;
    private static readonly TimeOnly Afternoon = new(13, 0);
    private static readonly string[] BodyTherapists = ["Elif Demir", "Siriporn Kaewdee"];

    /// <summary>Beginnen in Wien erst am späten Vormittag oder haben montags bzw. samstags frei: vorher sind Räume frei.</summary>
    private static readonly string[] LateStarters = ["Malee Chaiyasit", "Marco Berger"];

    // Beginn der einstündigen Pause im Ganztagsdienst, in der Reihenfolge der Vorliebe.
    private static readonly int[] BreakHours = [13, 14, 12, 15, 16, 11, 17, 10];

    // Zuerst gängige Behandlungen, dann der Rest nach Name, falls an keinem Tag eine davon für zwei passt.
    private static readonly string[] Preferred = ["Klassische Massage", "Rückenmassage Express", "Gesichtsbehandlung Klassik"];

    public static IReadOnlyList<DemoCase> All { get; } =
    [
        new("Gast ohne Namen, heute", TodayAsync),
        new("Gast ohne Namen, nur Sauna", SaunaOnlyAsync),
        new("Gast ohne Namen, vergangen und kassiert", PaidAsync),
        new("Gast ohne Namen, Paar im Paarraum", PairAsync),
        new("Gast ohne Namen, später benannt", NamedLaterAsync),
    ];

    private static async Task TodayAsync(DemoCaseContext context, CancellationToken ct)
    {
        var booker = await context.NewCustomerAsync("Olivia", "Ohnename-Heute", "Gruppe heute mit einem Gast ohne Namen", ct);
        // Eine Zeit, die noch kommt; spät am Tag die letzte vergangene.
        await BookTwoGuestsAsync(context, booker.Id, [0, 1, 2, 3],
            slots => slots.OrderBy(s => s.Start <= context.Now).ThenBy(s => s.Start > context.Now ? s.Start - context.Now : context.Now - s.Start), ct);
    }

    private static async Task SaunaOnlyAsync(DemoCaseContext context, CancellationToken ct)
    {
        var booker = await context.NewCustomerAsync("Sandra", "Ohnename-Sauna", "zweiter Gast ohne Namen nur in der Sauna", ct);
        var sauna = await context.Db.Rooms.AsNoTracking()
            .Where(r => r.LocationId == context.Location.Id && r.IsArea && r.Name == AreaName).Select(r => r.Id).FirstAsync(ct);
        await context.BookGroupAsync(context.AheadDays(3, 4, 5, 6, 7, 2, 1), await TreatmentsAsync(context, ct),
            t => ([new(t, booker.Id, 0)], [new(sauna, booker.Id, 0, AreaMinutes, 1)]), slots => Upcoming(context, slots), ct);
    }

    private static async Task PaidAsync(DemoCaseContext context, CancellationToken ct)
    {
        var booker = await context.NewCustomerAsync("Karl", "Ohnename-Kassiert", "Gast ohne Namen, abgeschlossen und kassiert", ct);
        var booked = await BookTwoGuestsAsync(context, booker.Id, [-2, -3, -4, -5, -6, -1],
            slots => AfternoonFirst(context, slots.Where(s => s.End < context.Now)), ct);
        await context.CheckoutAsync(booker.Id, [.. booked.Appointments.Select(a => a.Id)], ct);
    }

    /// <summary>
    /// Die buchende Person und ein Gast ohne Namen an einem der Tage. In vollen Wochen sind nirgends zwei Personen zugleich frei; dann machen
    /// zwei, die sonst später kommen, an einem dieser Tage den ganzen Tag Dienst.
    /// </summary>
    internal static async Task<GroupBookingResult> BookTwoGuestsAsync(DemoCaseContext context, Guid booker, int[] offsets,
        Func<IEnumerable<GroupSlot>, IEnumerable<GroupSlot>> prefer, CancellationToken ct)
    {
        var treatments = await TreatmentsAsync(context, ct);
        Task<GroupBookingResult?> TryBookAsync(IEnumerable<DateOnly> days) =>
            context.TryBookGroupAsync(days, treatments, t => (TwoGuests(booker, t), []), prefer, ct);

        if (await TryBookAsync(context.Days(offsets)) is { } booked)
        {
            return booked;
        }

        foreach (var date in FullDayCandidates(context, offsets))
        {
            if (await BookWithFullDayShiftsAsync(context, date, LateStarters, "Länger da: Paar mit einem Gast ohne Namen",
                () => TryBookAsync([date]), ct) is { } extra)
            {
                return extra;
            }
        }

        throw new InvalidOperationException("Keine freie Zeit für die gemeinsame Buchung.");
    }

    /// <summary>„Heute“ bleibt bei seinen Tagen; alle anderen weichen in einer vollen Woche weiter aus.</summary>
    private static IEnumerable<DateOnly> FullDayCandidates(DemoCaseContext context, int[] offsets) =>
        offsets.Contains(0) ? context.Days(offsets) : offsets.Any(o => o < 0) ? context.BackDays(offsets) : context.AheadDays(offsets);

    private static async Task PairAsync(DemoCaseContext context, CancellationToken ct)
    {
        var booker = await context.NewCustomerAsync("Paula", "Ohnename-Paar", "Paar im Paarraum, Name der Begleitung folgt", ct);
        var treatments = await context.Db.Treatments.AsNoTracking()
            .Where(t => t.IsActive && context.Db.Rooms.Any(r => r.LocationId == context.Location.Id && r.Places >= 2 && !r.IsArea
                && t.Rooms.Any(tr => tr.Id == r.Id)))
            .OrderBy(t => t.DurationMinutes).ThenBy(t => t.Name).Select(t => t.Id).ToListAsync(ct);
        Task<GroupBookingResult?> TryBookAsync(IEnumerable<DateOnly> days) => context.TryBookGroupAsync(days, treatments,
            t => (TwoGuests(booker.Id, t), []),
            slots => Upcoming(context, slots.Where(s => s.SharedRoom)), ct);

        if (await TryBookAsync(context.Days(4, 5, 6, 3, 2, 7, 1)) is not null)
        {
            return;
        }

        // In den Paarraum passen nur Körperbehandlungen, und die zwei Personen dafür sind in einer Woche oft schon voll belegt. Dann machen
        // beide den ganzen Tag Dienst, an einem Tag, an dem eine von ihnen sonst frei hat und deshalb noch nichts gebucht ist:
        // samstags (Elif Demir), sonst montags (Siriporn Kaewdee).
        var spare = context.AheadDays(1, 2, 3, 4, 5, 6, 7).Where(d => d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Monday)
            .OrderBy(d => (d.DayNumber - context.Today.DayNumber - 1) / 7).ThenBy(d => d.DayOfWeek != DayOfWeek.Saturday);
        foreach (var date in spare)
        {
            if (await BookWithFullDayShiftsAsync(context, date, BodyTherapists, "Ganzer Tag: Paar in der Ritual-Suite",
                () => TryBookAsync([date]), ct) is not null)
            {
                return;
            }
        }

        throw new InvalidOperationException("Keine freie Zeit im Paarraum.");
    }

    /// <summary>
    /// Gibt den genannten Personen an dem Tag einen Ganztagsdienst und bucht; wer für den Tag schon im Dienstplan steht, behält seinen Eintrag.
    /// Gelingt die Buchung nicht, werden die neuen Dienste wieder entfernt. <c>null</c> auch, wenn das Spa an dem Tag zu hat.
    /// </summary>
    internal static async Task<GroupBookingResult?> BookWithFullDayShiftsAsync(DemoCaseContext context, DateOnly date, string[] names, string note,
        Func<Task<GroupBookingResult?>> bookAsync, CancellationToken ct)
    {
        var employees = await context.Db.Employees.AsNoTracking().Where(e => names.Contains(e.DisplayName))
            .OrderBy(e => e.DisplayName).Select(e => e.Id).ToListAsync(ct);
        var planned = await context.Db.RosterDays.Where(d => d.Date == date && employees.Contains(d.EmployeeId)).Select(d => d.EmployeeId)
            .ToListAsync(ct);
        var shifts = new List<RosterDay>();
        foreach (var id in employees.Except(planned))
        {
            if (await FullDayAsync(context, id, date, ct) is not { } parts)
            {
                return null;
            }

            shifts.Add(new RosterDay
            {
                EmployeeId = id,
                Date = date,
                Note = note,
                Entries = [.. parts.Select(p => new RosterDayEntry { Kind = RosterKind.Work, LocationId = context.Location.Id, Start = p.Start, End = p.End })],
                UpdatedAt = context.Now,
            });
        }

        context.Db.RosterDays.AddRange(shifts);
        await context.Db.SaveChangesAsync(ct);
        if (await bookAsync() is { } booked)
        {
            return booked;
        }

        context.Db.ChangeTracker.Clear();
        context.Db.RosterDays.RemoveRange(shifts);
        await context.Db.SaveChangesAsync(ct);
        return null;
    }

    /// <summary>
    /// Von Öffnung bis Schließung mit einer Stunde Pause (in Wien 10 Stunden Arbeitszeit, mehr ist nicht erlaubt), in der die Person keinen
    /// Termin hat. <c>null</c>, wenn das Spa an dem Tag zu hat.
    /// </summary>
    internal static async Task<(TimeOnly Start, TimeOnly End)[]?> FullDayAsync(DemoCaseContext context, Guid employeeId, DateOnly date,
        CancellationToken ct)
    {
        var hours = await context.Db.Locations.AsNoTracking().Where(l => l.Id == context.Location.Id).SelectMany(l => l.OpeningHours)
            .Where(h => h.Day == date.DayOfWeek).ToListAsync(ct);
        if (hours.Count == 0)
        {
            return null;
        }

        var from = LocalTime.ToUtc(date, TimeOnly.MinValue, context.Zone);
        var until = from.AddDays(1);
        var busy = await context.Db.Appointments.AsNoTracking()
            .Where(a => a.EmployeeId == employeeId && a.Status != AppointmentStatus.Cancelled && a.BlockedFrom < until && a.BlockedUntil > from)
            .Select(a => new { a.BlockedFrom, a.BlockedUntil }).ToListAsync(ct);
        bool Free(int hour)
        {
            var start = LocalTime.ToUtc(date, new TimeOnly(hour, 0), context.Zone);
            return !busy.Any(b => b.BlockedFrom < start.AddHours(1) && b.BlockedUntil > start);
        }

        // Ist keine Stunde frei, bleibt es bei der ersten Wahl.
        var pause = new TimeOnly(BreakHours.Where(Free).DefaultIfEmpty(BreakHours[0]).First(), 0);
        return [(hours.Min(h => h.Opens), pause), (pause.AddHours(1), hours.Max(h => h.Closes))];
    }

    private static async Task NamedLaterAsync(DemoCaseContext context, CancellationToken ct)
    {
        var booker = await context.NewCustomerAsync("Nora", "Ohnename-Benannt", "Name der Begleitung nachträglich eingetragen", ct);
        var booked = await BookTwoGuestsAsync(context, booker.Id, [2, 3, 4, 5, 6, 1, 7], slots => Upcoming(context, slots), ct);
        var guest = await context.NewCustomerAsync("Felix", "Nachgetragen", "Begleitung von Nora Ohnename-Benannt, später eingetragen", ct);
        var unnamed = await context.Db.Appointments.AsNoTracking()
            .Where(a => a.GroupId == booked.GroupId && a.PlaceholderGuest != null).Select(a => a.Id).FirstAsync(ct);
        DemoCaseContext.Require(await context.AtAsync(context.Now, () => context.Booking.AssignGuestAsync(unnamed, guest.Id, ct), ct));
    }

    /// <summary>Die buchende Person und ein Gast ohne Namen, gleichzeitig mit derselben Behandlung.</summary>
    internal static List<GroupBookingItem> TwoGuests(Guid booker, Guid treatment) =>
        [new(treatment, booker, 0), new(treatment, booker, 0, PlaceholderGuest: 1)];

    internal static IEnumerable<GroupSlot> Upcoming(DemoCaseContext context, IEnumerable<GroupSlot> slots) =>
        AfternoonFirst(context, slots.Where(s => s.Start > context.Now));

    internal static IEnumerable<GroupSlot> AfternoonFirst(DemoCaseContext context, IEnumerable<GroupSlot> slots) =>
        slots.OrderBy(s => TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(s.Start, context.Zone).DateTime) < Afternoon).ThenBy(s => s.Start);

    internal static async Task<List<Guid>> TreatmentsAsync(DemoCaseContext context, CancellationToken ct)
    {
        var treatments = await context.Db.Treatments.AsNoTracking()
            .Where(t => t.IsActive && t.Rooms.Any(r => r.LocationId == context.Location.Id))
            .OrderBy(t => t.Name).Select(t => new { t.Id, t.Name }).ToListAsync(ct);
        return [.. treatments.OrderBy(t => Array.IndexOf(Preferred, t.Name) is var i && i < 0 ? Preferred.Length : i).Select(t => t.Id)];
    }
}
