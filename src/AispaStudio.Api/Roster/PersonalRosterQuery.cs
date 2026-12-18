using AispaStudio.Api.Access;
using AispaStudio.Api.Data;
using AispaStudio.Api.Documents;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Roster;

/// <summary>Eine Person im Versand der persönlichen Dienstpläne; ohne <paramref name="Email"/> bekommt sie keine Mail.</summary>
internal sealed record RosterCandidate(Employee Employee, string? Email);

/// <summary>
/// Wer die persönlichen Dienstpläne per Mail bekäme, samt den Plänen aller dieser Personen (veröffentlichter Stand, alle Standorte), den Standorten und dem Stand der Veröffentlichung.
/// </summary>
internal sealed record RosterRecipientSet(
    Location Location, DateOnly Start, IReadOnlyList<RosterCandidate> Candidates, IReadOnlyDictionary<Guid, IReadOnlyList<DayPlan>> Plans,
    IReadOnlyDictionary<Guid, Location> Locations, DateTimeOffset? PublishedAt);

/// <summary>Lesende Abfragen für die persönlichen Dienstpläne, „Dienste am Tag“ und den Versand per Mail (veröffentlichter Stand).</summary>
internal interface IPersonalRosterQuery
{
    /// <summary>Die Pläne aller eingeteilten Personen eines Standorts, nur mit Einträgen an Standorten, die <paramref name="access"/> sieht; null, wenn der Standort fehlt.</summary>
    Task<PersonalRosterDocument.Data?> PlansOfLocationAsync(Guid locationId, DateOnly from, int weeks, UserAccess access, CancellationToken ct);

    /// <summary>
    /// Der Plan einer Person; null, wenn die Person fehlt oder (für jemand anderen als sie selbst) an keinem Standort, den <paramref name="access"/> verwaltet, regelmäßig arbeitet
    /// oder im Zeitraum eingeteilt ist (veröffentlicht oder als Entwurf).
    /// </summary>
    Task<PersonalRosterDocument.Data?> PlanOfPersonAsync(Guid employeeId, DateOnly from, int weeks, UserAccess access, CancellationToken ct);

    /// <summary>„Dienste am Tag“ eines Standorts; null, wenn der Standort fehlt.</summary>
    Task<DutyDayDocument.Data?> DutyDayAsync(Guid locationId, DateOnly day, UserAccess access, CancellationToken ct);

    /// <summary>
    /// Die Empfänger für den Zeitraum; null, wenn der Standort fehlt oder die gewählte Person nicht zum Standort gehört. Mit <paramref name="employeeId"/> gehört auch eine Person dazu,
    /// die dort nur als Entwurf eingeteilt ist; der Inhalt bleibt der veröffentlichte Stand.
    /// </summary>
    Task<RosterRecipientSet?> RecipientsAsync(Guid locationId, DateOnly from, int weeks, Guid? employeeId, UserAccess access, CancellationToken ct);
}

/// <inheritdoc cref="IPersonalRosterQuery"/>
internal sealed class PersonalRosterQuery(AispaDbContext db, RosterService roster, TimeProvider time) : IPersonalRosterQuery
{
    public async Task<PersonalRosterDocument.Data?> PlansOfLocationAsync(Guid locationId, DateOnly from, int weeks, UserAccess access, CancellationToken ct)
    {
        if (await db.Locations.AsNoTracking().FirstOrDefaultAsync(l => l.Id == locationId, ct) is not { } location)
        {
            return null;
        }

        var start = RosterDocument.MondayOf(from);
        var employees = await roster.EmployeesAt(locationId, start).AsNoTracking().Include(e => e.WorkingHours).ToListAsync(ct);
        var plans = await PlansAsync(employees, start, weeks, access.CanSee, ct);
        var people = employees.OrderBy(e => e.InHouseName, StringComparer.CurrentCultureIgnoreCase)
            .Select(e => new PersonalRosterDocument.Person(e.InHouseName, plans[e.Id]))
            .Where(p => p.Days.Any(d => d.Entries.Count > 0))
            .ToList();
        return new PersonalRosterDocument.Data(
            $"{location.Name}-persönlich", location.Id, location.Name, start, weeks, people, await LocationNamesAsync(ct), await PublishedAsync(location.Id, ct));
    }

    public async Task<PersonalRosterDocument.Data?> PlanOfPersonAsync(Guid employeeId, DateOnly from, int weeks, UserAccess access, CancellationToken ct)
    {
        if (await db.Employees.AsNoTracking().Include(e => e.WorkingHours).FirstOrDefaultAsync(e => e.Id == employeeId, ct) is not { } employee)
        {
            return null;
        }

        var start = RosterDocument.MondayOf(from);
        if (access.EmployeeId != employeeId && !await IsAtManagedLocationAsync(employee, start, start.AddDays((7 * weeks) - 1), access, ct))
        {
            return null;
        }

        var plans = await PlansAsync([employee], start, weeks, access.CanSee, ct);
        var names = await LocationNamesAsync(ct);
        var home = HomeLocation(employee, plans[employee.Id], access.CanSee, names);
        return new PersonalRosterDocument.Data(
            employee.InHouseName, home, home is { } id ? names[id] : null, start, weeks, [new(employee.InHouseName, plans[employee.Id])], names,
            home is { } place ? await PublishedAsync(place, ct) : null);
    }

    public async Task<DutyDayDocument.Data?> DutyDayAsync(Guid locationId, DateOnly day, UserAccess access, CancellationToken ct)
    {
        if (await db.Locations.AsNoTracking().Include(l => l.OpeningHours).FirstOrDefaultAsync(l => l.Id == locationId, ct) is not { } location)
        {
            return null;
        }

        var windows = (await RosterEndpoints.OpeningWindowsAsync(db, location, [day], ct))[0].Windows.Where(w => w.From < w.Until).ToList();
        var employees = await roster.EmployeesAt(location.Id, day).AsNoTracking().Include(e => e.WorkingHours).ToListAsync(ct);
        var plans = await roster.PlansAsync(employees, day, day, ct);
        var visible = employees.OrderBy(e => e.InHouseName, StringComparer.CurrentCultureIgnoreCase)
            .Select(e => (e.Id, e.InHouseName, Plan: plans[(e.Id, day)].VisibleTo(access.CanSee, absences: true)))
            .ToList();

        var onDuty = visible
            .Select(v => (v.Id, Lane: new DutyDayDocument.Lane(v.InHouseName, DutiesAt(v.Plan, location.Id))))
            .Where(l => l.Lane.Duties.Count > 0)
            .OrderBy(l => l.Lane.Duties.Min(d => d.From)).ThenBy(l => l.Lane.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        var lanes = onDuty.Select(l => l.Lane).ToList();
        var onDutyIds = onDuty.Select(l => l.Id).ToHashSet();
        var absent = visible.Where(v => PersonalRosterDocument.IsAbsent(v.Plan) && !onDutyIds.Contains(v.Id)).Select(v => v.InHouseName).ToList();

        // Ohne Öffnung, aber mit Diensten (z. B. ein Sonntag) bestimmen die Dienste die Achse, in vollen Stunden.
        var axis = AxisOf(windows, lanes);
        var counts = HourlyStaffingCalculator.Compute([new StaffingDay(day, axis, [.. lanes.Select(l => (IReadOnlyList<MinuteSpan>)[.. l.Duties.Select(d => new MinuteSpan(d.From, d.Until))])])]);
        var opening = windows.Count == 0 ? null : string.Join(", ", windows.Select(w => $"{Clock(w.From)}–{Clock(w.Until)}"));
        return new DutyDayDocument.Data(
            location.Name, day, opening, lanes, absent,
            counts.Count == 0 ? 0 : counts.Min(c => c.Hour), counts.Count == 0 ? 0 : counts.Max(c => c.Hour) + 1, [.. counts.OrderBy(c => c.Hour).Select(c => c.Count)]);
    }

    public async Task<RosterRecipientSet?> RecipientsAsync(Guid locationId, DateOnly from, int weeks, Guid? employeeId, UserAccess access, CancellationToken ct)
    {
        if (await db.Locations.AsNoTracking().FirstOrDefaultAsync(l => l.Id == locationId, ct) is not { } location)
        {
            return null;
        }

        var start = RosterDocument.MondayOf(from);
        var people = employeeId is { } one ? roster.EmployeesAt(locationId, start, drafts: true).Where(e => e.Id == one) : roster.EmployeesAt(locationId, start);
        var employees = await people.AsNoTracking().Include(e => e.WorkingHours).ToListAsync(ct);
        var plans = await PlansAsync(employees, start, weeks, _ => true, ct);
        var chosen = employeeId is null
            ? employees.Where(e => plans[e.Id].Any(d => d.VisibleTo(access.CanSee, absences: true).Entries.Count > 0)).ToList()
            : employees;
        if (employeeId is not null && chosen.Count == 0)
        {
            return null;
        }

        var addresses = await AddressesAsync(chosen, ct);
        var candidates = chosen.OrderBy(e => e.InHouseName, StringComparer.CurrentCultureIgnoreCase)
            .Select(e => new RosterCandidate(e, e.UserId is { } userId ? addresses.GetValueOrDefault(userId) : null))
            .ToList();
        return new RosterRecipientSet(
            location, start, candidates, plans, await db.Locations.AsNoTracking().ToDictionaryAsync(l => l.Id, ct), await PublishedAsync(locationId, ct));
    }

    /// <summary>Die Pläne je Person, ein Eintrag je Tag ab <paramref name="start"/>, nur mit Einträgen an Standorten, die <paramref name="canSee"/> zulässt.</summary>
    private async Task<Dictionary<Guid, IReadOnlyList<DayPlan>>> PlansAsync(
        IReadOnlyCollection<Employee> employees, DateOnly start, int weeks, Func<Guid, bool> canSee, CancellationToken ct)
    {
        var plans = await roster.PlansAsync(employees, start, start.AddDays((7 * weeks) - 1), ct);
        return employees.ToDictionary(
            e => e.Id,
            e => (IReadOnlyList<DayPlan>)[.. Enumerable.Range(0, 7 * weeks).Select(i => plans[(e.Id, start.AddDays(i))].VisibleTo(canSee, absences: true))]);
    }

    private Task<Dictionary<Guid, string>> LocationNamesAsync(CancellationToken ct) =>
        db.Locations.AsNoTracking().ToDictionaryAsync(l => l.Id, l => l.Name, ct);

    private Task<DateTimeOffset?> PublishedAsync(Guid locationId, CancellationToken ct) =>
        db.RosterPublications.AsNoTracking().Where(p => p.LocationId == locationId).MaxAsync(p => (DateTimeOffset?)p.PublishedAt, ct);

    /// <summary>Arbeitet die Person regelmäßig an einem Standort, den <paramref name="access"/> verwaltet, oder ist sie dort im Zeitraum eingeteilt (veröffentlicht oder Entwurf)?</summary>
    private async Task<bool> IsAtManagedLocationAsync(Employee employee, DateOnly from, DateOnly until, UserAccess access, CancellationToken ct)
    {
        var managed = access.Has(AccessRight.ManageLocation)
            ? (await db.Locations.AsNoTracking().Select(l => l.Id).ToListAsync(ct)).Where(access.CanSee).ToList()
            : [];
        return employee.WorkingHours.Any(w => managed.Contains(w.LocationId))
            || await db.RosterDays.AnyAsync(d => d.EmployeeId == employee.Id && d.Date >= from && d.Date <= until
                && d.Entries.Any(x => x.LocationId != null && managed.Contains(x.LocationId.Value)), ct)
            || await db.RosterDrafts.AnyAsync(d => d.EmployeeId == employee.Id && d.Date >= from && d.Date <= until
                && d.Entries.Any(x => x.LocationId != null && managed.Contains(x.LocationId.Value)), ct);
    }

    /// <summary>
    /// Der Standort, an dem die Person zu Hause ist: der erste ihrer regelmäßigen Standorte nach Namen, den die angemeldete Person sehen darf; sonst der Standort ihres ersten sichtbaren Dienstes.
    /// Dienste an anderen Standorten tragen im PDF deren Namen.
    /// </summary>
    private static Guid? HomeLocation(Employee employee, IReadOnlyList<DayPlan> days, Func<Guid, bool> canSee, Dictionary<Guid, string> names) =>
        employee.WorkingHours.Select(w => w.LocationId).Where(id => canSee(id) && names.ContainsKey(id)).Distinct()
            .OrderBy(id => names[id], StringComparer.CurrentCultureIgnoreCase).Select(id => (Guid?)id).FirstOrDefault()
        ?? days.SelectMany(d => d.Shifts).Select(s => s.LocationId).FirstOrDefault(id => id is { } place && names.ContainsKey(place));

    /// <summary>Adresse je Anmeldekonto, nur mit gültigem Zugang (aktiv und nicht abgelaufen); gesperrt oder abgelaufen zählt als „ohne Adresse“.</summary>
    private async Task<Dictionary<string, string>> AddressesAsync(IReadOnlyCollection<Employee> employees, CancellationToken ct)
    {
        var userIds = employees.Where(e => e.UserId is not null).Select(e => e.UserId!).ToList();
        var now = time.GetUtcNow();
        var rows = await (
                from a in db.StaffAccess.AsNoTracking()
                join u in db.Users.AsNoTracking() on a.UserId equals u.Id
                where userIds.Contains(a.UserId) && a.IsActive && (a.ExpiresAt == null || a.ExpiresAt > now) && u.Email != null
                select new { a.UserId, Email = u.Email! })
            .ToListAsync(ct);
        return rows.Where(r => DocumentMails.IsAddress(r.Email)).GroupBy(r => r.UserId).ToDictionary(g => g.Key, g => g.First().Email);
    }

    private static List<MinuteSpan> AxisOf(List<MinuteSpan> windows, List<DutyDayDocument.Lane> lanes)
    {
        if (windows.Count > 0 || lanes.Count == 0)
        {
            return windows;
        }

        var duties = lanes.SelectMany(l => l.Duties).ToList();
        return [new MinuteSpan(duties.Min(d => d.From) / 60 * 60, (duties.Max(d => d.Until) + 59) / 60 * 60)];
    }

    private static List<DutyDayDocument.Duty> DutiesAt(DayPlan plan, Guid locationId)
    {
        var duties = plan.Shifts.Where(s => s.LocationId == locationId).Select(s => new DutyDayDocument.Duty(Minute(s.Start!.Value), Minute(s.End!.Value)));
        return [.. duties.Where(d => d.From < d.Until)];
    }

    private static int Minute(TimeOnly time) => (time.Hour * 60) + time.Minute;

    private static string Clock(int minute) => minute >= 24 * 60 ? "24:00" : $"{minute / 60:00}:{minute % 60:00}";
}
