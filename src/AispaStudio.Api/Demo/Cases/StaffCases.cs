using AispaStudio.Api.Data;
using AispaStudio.Api.Roster;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.System;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Demo.Cases;

/// <summary>
/// Sonderfälle beim Personal: geteilter Dienst, Anträge auf Abwesenheit, Krankmeldung trotz Terminen, eine ausgeschiedene Person und ein
/// abgelaufenes befristetes Konto. Jeder Fall hat eine eigene neue Person, damit der Dienstplan der übrigen unverändert bleibt.
/// </summary>
internal static class StaffCases
{
    private const string Manager = "leitung.wien";

    /// <summary>Ohne „Körperbehandlung und Hamam“: sonst gäbe es an manchen Tagen eine Person mehr für den Paarraum.</summary>
    private static readonly string[] Qualifications = ["Massage", "Kosmetik"];

    public static IReadOnlyList<DemoCase> All { get; } =
    [
        new("Geteilter Dienst", SplitShiftAsync),
        new("Anträge auf Abwesenheit", AbsenceRequestsAsync),
        new("Krankmeldung mit Terminen am selben Tag", SickWithAppointmentsAsync),
        new("Ausgeschiedene Person", FormerEmployeeAsync),
        new("Abgelaufenes befristetes Konto", ExpiredAccountAsync),
    ];

    private static async Task SplitShiftAsync(DemoCaseContext context, CancellationToken ct)
    {
        var employee = await NewEmployeeAsync(context, "Petra Teildienst", "slate", ct);
        var date = context.Days(2, 3, 4, 5, 6, 7, 1).First(d => d.DayOfWeek != DayOfWeek.Sunday);
        await PublishAsync(context, employee, date,
        [
            new RosterEntry(RosterKind.Work, context.Location.Id, new TimeOnly(9, 0), new TimeOnly(12, 0)),
            new RosterEntry(RosterKind.Work, context.Location.Id, new TimeOnly(15, 0), new TimeOnly(19, 0)),
        ], "Geteilter Dienst", ct);
    }

    /// <summary>Drei Anträge einer Person; wie beim Genehmigen steht nur der genehmigte im Dienstplan.</summary>
    private static async Task AbsenceRequestsAsync(DemoCaseContext context, CancellationToken ct)
    {
        var employee = await NewEmployeeAsync(context, "Anna Antrag", "lilac", ct);
        var manager = await context.Db.Users.AsNoTracking().Where(u => u.Email == DemoAccounts.Email(Manager)).Select(u => u.Id).FirstAsync(ct);
        AbsenceRequest Request(RosterKind kind, int from, int until, string note, AbsenceRequestState state) => new()
        {
            EmployeeId = employee,
            Kind = kind,
            From = context.Today.AddDays(from),
            Until = context.Today.AddDays(until),
            Note = note,
            RequestedAt = context.Now.AddDays(-4),
            State = state,
            DecidedAt = state == AbsenceRequestState.Open ? null : context.Now.AddDays(-2),
            DecidedByUserId = state == AbsenceRequestState.Open ? null : manager,
        };

        var approved = Request(RosterKind.Vacation, 8, 10, "Verlängertes Wochenende", AbsenceRequestState.Approved);
        context.Db.AbsenceRequests.AddRange(
            approved,
            Request(RosterKind.Vacation, 30, 34, "Herbsturlaub", AbsenceRequestState.Open),
            Request(RosterKind.DayOff, 15, 15, "Zeitausgleich", AbsenceRequestState.Rejected));
        await context.Db.SaveChangesAsync(ct);
        for (var date = approved.From; date <= approved.Until; date = date.AddDays(1))
        {
            await PublishAsync(context, employee, date, [new RosterEntry(approved.Kind, null, null, null)], null, ct);
        }
    }

    /// <summary>Erst Dienst und Termine, dann die Krankmeldung: die Termine bleiben stehen und sind umzubuchen.</summary>
    private static async Task SickWithAppointmentsAsync(DemoCaseContext context, CancellationToken ct)
    {
        var employee = await NewEmployeeAsync(context, "Kerstin Krankgemeldet", "wine", ct);
        var treatments = await PlaceholderGuestCases.TreatmentsAsync(context, ct);
        var first = await context.NewCustomerAsync("Karin", "Umbuchen-Eins", "Therapeutin am Tag des Termins krank gemeldet", ct);
        var second = await context.NewCustomerAsync("Lukas", "Umbuchen-Zwei", "Therapeutin am Tag des Termins krank gemeldet", ct);
        foreach (var date in context.Days(0, 1, 2, 3, 4, 5, 6, 7))
        {
            if (!await AddShiftAsync(context, employee, date, ct))
            {
                continue;
            }

            if (await context.TryBookOpenAsync(first.Id, [date], treatments, slot => slot.Start > context.Now, employee, ct) is null)
            {
                await context.Db.RosterDays.Where(d => d.EmployeeId == employee && d.Date == date).ExecuteDeleteAsync(ct);
                context.Db.ChangeTracker.Clear();
                continue;
            }

            // Der zweite Termin ist Zugabe: spät am Tag ist oft nur noch für einen Platz.
            await context.TryBookOpenAsync(second.Id, [date], treatments, slot => slot.Start > context.Now, employee, ct);
            await PublishAsync(context, employee, date, [new RosterEntry(RosterKind.Sick, null, null, null)], "Krank gemeldet, Termine umbuchen", ct);
            return;
        }

        throw new InvalidOperationException("Kein Tag mit freier Zeit für einen Termin.");
    }

    /// <summary>
    /// Hat bis vor Kurzem gearbeitet und ist aus dem Team genommen. Künftige Termine kann sie nicht haben: das Programm lehnt das
    /// Ausscheiden ab, solange welche offen sind.
    /// </summary>
    private static async Task FormerEmployeeAsync(DemoCaseContext context, CancellationToken ct)
    {
        var employee = await NewEmployeeAsync(context, "Emma Ehemalig", "reed", ct);
        var customer = await context.NewCustomerAsync("Gerda", "Stammgast-Ehemalig", "war bei einer inzwischen ausgeschiedenen Therapeutin", ct);
        var treatments = await PlaceholderGuestCases.TreatmentsAsync(context, ct);
        foreach (var date in context.Days(-3, -4, -5, -6, -2, -1))
        {
            if (!await AddShiftAsync(context, employee, date, ct))
            {
                continue;
            }

            if (await context.TryBookOpenAsync(customer.Id, [date], treatments, slot => slot.End < context.Now, employee, ct) is { } visit)
            {
                await context.SettleAsync([visit], ct);
                await context.Db.Employees.Where(e => e.Id == employee).ExecuteUpdateAsync(s => s.SetProperty(e => e.IsActive, false), ct);
                return;
            }
        }

        throw new InvalidOperationException("Kein vergangener Termin möglich.");
    }

    /// <summary>Aushilfe an der Rezeption, deren Zugang vor fünf Tagen geendet hat.</summary>
    private static async Task ExpiredAccountAsync(DemoCaseContext context, CancellationToken ct) =>
        await DemoAccounts.AddUserAsync(context.Db, context.Services.GetRequiredService<UserManager<AispaUser>>(), "Timo Sommeraushilfe",
            DemoAccounts.Email("aushilfe.sommer"), StaffRole.Reception, [context.Location.Id], context.Now.AddDays(-90),
            DemoSpa.IsEnabled(context.Services.GetRequiredService<IConfiguration>()), ct, context.Now.AddDays(-5));

    /// <summary>
    /// Neue Person in Wien mit Wochenarbeitszeit am Mittwoch; weitere Dienste trägt der Fall in den Dienstplan ein.
    /// <paramref name="colorKey"/> ist der Schlüssel einer Farbe der Palette <see cref="PersonColors"/>.
    /// </summary>
    private static async Task<Guid> NewEmployeeAsync(DemoCaseContext context, string name, string colorKey, CancellationToken ct)
    {
        var employee = new Employee { DisplayName = name, Color = PersonColors.Palette.First(c => c.Key == colorKey).Code };
        employee.Qualifications.AddRange(await context.Db.Qualifications.Where(q => Qualifications.Contains(q.Name)).OrderBy(q => q.Name).ToListAsync(ct));
        employee.WorkingHours.Add(new EmployeeWorkingHours
        {
            EmployeeId = employee.Id,
            LocationId = context.Location.Id,
            Day = DayOfWeek.Wednesday,
            Start = new TimeOnly(9, 0),
            End = new TimeOnly(17, 0),
        });
        context.Db.Employees.Add(employee);
        await context.Db.SaveChangesAsync(ct);
        return employee.Id;
    }

    /// <summary>Dienst von Öffnung bis Schließung mit Pause; <c>false</c> an Tagen, an denen das Spa zu hat.</summary>
    private static async Task<bool> AddShiftAsync(DemoCaseContext context, Guid employeeId, DateOnly date, CancellationToken ct)
    {
        if (await PlaceholderGuestCases.FullDayAsync(context, employeeId, date, ct) is not { } parts)
        {
            return false;
        }

        await PublishAsync(context, employeeId, date,
            [.. parts.Select(p => new RosterEntry(RosterKind.Work, context.Location.Id, p.Start, p.End))], null, ct);
        return true;
    }

    /// <summary>Wie „sofort gültig“ im Dienstplan.</summary>
    private static async Task PublishAsync(DemoCaseContext context, Guid employeeId, DateOnly date, IReadOnlyList<RosterEntry> entries, string? note,
        CancellationToken ct)
    {
        var day = await context.Db.RosterDays.Include(d => d.Entries).FirstOrDefaultAsync(d => d.EmployeeId == employeeId && d.Date == date, ct);
        RosterEndpoints.Publish(context.Db, day, employeeId, date, entries, note, context.ReceptionUserId, context.Now);
        await context.Db.SaveChangesAsync(ct);
    }
}
