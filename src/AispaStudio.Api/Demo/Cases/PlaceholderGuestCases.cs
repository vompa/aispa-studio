using AispaStudio.Api.Roster;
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
        await context.BookGroupAsync(context.Days(0, 1, 2, 3), await TreatmentsAsync(context, ct), t => (TwoGuests(booker.Id, t), []),
            slots => slots.OrderBy(s => s.Start <= context.Now).ThenBy(s => s.Start > context.Now ? s.Start - context.Now : context.Now - s.Start), ct);
    }

    private static async Task SaunaOnlyAsync(DemoCaseContext context, CancellationToken ct)
    {
        var booker = await context.NewCustomerAsync("Sandra", "Ohnename-Sauna", "zweiter Gast ohne Namen nur in der Sauna", ct);
        var sauna = await context.Db.Rooms.AsNoTracking()
            .Where(r => r.LocationId == context.Location.Id && r.IsArea && r.Name == AreaName).Select(r => r.Id).FirstAsync(ct);
        await context.BookGroupAsync(context.Days(3, 4, 5, 6, 7, 2, 1), await TreatmentsAsync(context, ct),
            t => ([new(t, booker.Id, 0)], [new(sauna, booker.Id, 0, AreaMinutes, 1)]), slots => Upcoming(context, slots), ct);
    }

    private static async Task PaidAsync(DemoCaseContext context, CancellationToken ct)
    {
        var booker = await context.NewCustomerAsync("Karl", "Ohnename-Kassiert", "Gast ohne Namen, abgeschlossen und kassiert", ct);
        var booked = await context.BookGroupAsync(context.Days(-2, -3, -4, -5, -6, -1), await TreatmentsAsync(context, ct),
            t => (TwoGuests(booker.Id, t), []), slots => AfternoonFirst(context, slots.Where(s => s.End < context.Now)), ct);
        await context.CheckoutAsync(booker.Id, [.. booked.Appointments.Select(a => a.Id)], ct);
    }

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
        // beide die ganze Öffnungszeit Dienst, an einem Tag, an dem eine von ihnen sonst frei hat und deshalb noch nichts gebucht ist:
        // samstags (Elif Demir), sonst montags (Siriporn Kaewdee).
        var spare = context.Days(1, 2, 3, 4, 5, 6, 7).Where(d => d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Monday)
            .OrderBy(d => d.DayOfWeek != DayOfWeek.Saturday);
        foreach (var date in spare)
        {
            if (await AddFullDayShiftsAsync(context, date, BodyTherapists, "Ganzer Tag: Paar in der Ritual-Suite", ct)
                && await TryBookAsync([date]) is not null)
            {
                return;
            }
        }

        throw new InvalidOperationException("Keine freie Zeit im Paarraum.");
    }

    /// <summary>
    /// Dienst der genannten Personen von Öffnung bis Schließung; <c>false</c>, wenn das Spa an dem Tag zu hat oder für eine
    /// von ihnen schon etwas im Dienstplan steht.
    /// </summary>
    internal static async Task<bool> AddFullDayShiftsAsync(DemoCaseContext context, DateOnly date, string[] names, string note, CancellationToken ct)
    {
        var hours = await context.Db.Locations.AsNoTracking().Where(l => l.Id == context.Location.Id).SelectMany(l => l.OpeningHours)
            .Where(h => h.Day == date.DayOfWeek).ToListAsync(ct);
        var employees = await context.Db.Employees.AsNoTracking().Where(e => names.Contains(e.DisplayName))
            .OrderBy(e => e.DisplayName).Select(e => e.Id).ToListAsync(ct);
        if (hours.Count == 0 || await context.Db.RosterDays.AnyAsync(d => d.Date == date && employees.Contains(d.EmployeeId), ct))
        {
            return false;
        }

        context.Db.RosterDays.AddRange(employees.Select(id => new RosterDay
        {
            EmployeeId = id,
            Date = date,
            Note = note,
            Entries =
            [
                new RosterDayEntry
                {
                    Kind = RosterKind.Work,
                    LocationId = context.Location.Id,
                    Start = hours.Min(h => h.Opens),
                    End = hours.Max(h => h.Closes),
                },
            ],
            UpdatedAt = context.Now,
        }));
        await context.Db.SaveChangesAsync(ct);
        return true;
    }

    private static async Task NamedLaterAsync(DemoCaseContext context, CancellationToken ct)
    {
        var booker = await context.NewCustomerAsync("Nora", "Ohnename-Benannt", "Name der Begleitung nachträglich eingetragen", ct);
        var booked = await context.BookGroupAsync(context.Days(2, 3, 4, 5, 6, 1, 7), await TreatmentsAsync(context, ct),
            t => (TwoGuests(booker.Id, t), []), slots => Upcoming(context, slots), ct);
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
