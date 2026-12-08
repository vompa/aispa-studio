using AispaStudio.Api.Access;
using AispaStudio.Api.CalendarSubscriptions;
using AispaStudio.Api.Closures;
using AispaStudio.Api.Data;
using AispaStudio.Api.Online;
using AispaStudio.Api.Operations;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Roster;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Scheduling;

/// <summary>
/// Liest einen oder mehrere aufeinanderfolgende Kalendertage eines Standorts (ADR 0113, Punkt 7.2). Termine, Kassenzeilen, Sperrzeiten, Notizen, Vorbereitung,
/// Gruppenbereiche, Serien, Schließzeiten und Raumsperren kommen in je einer Abfrage über die ganze Spanne und werden im Speicher nach Ortstag geteilt, mit denselben
/// Regeln wie für einen einzelnen Tag (ein Termin über Mitternacht gehört zu beiden Tagen). Dienste, Abwesenheiten, Raumpflege, „Woanders“ und Tagesfakten
/// rechnen weiter je Tag. Der Endpunkt für einen Tag nutzt denselben Weg mit <c>days = 1</c>, damit beide Antworten gleich bleiben.
/// </summary>
internal sealed class CalendarDayReader(AispaDbContext db, OnlineDbContext online, RosterService roster, RoomCareService roomCare, HolidayCalendar holidays,
    AccessService access, TimeProvider time)
{
    /// <summary>So viele Tage liefert ein Aufruf höchstens (wie die Lückenvorschläge: die 7-Tage-Ansicht).</summary>
    public const int MaxDays = 7;

    /// <summary>Die Tage ab <paramref name="first"/>, je Ortstag ein <see cref="CalendarDay"/>; <c>null</c>, wenn es den Standort nicht gibt.</summary>
    public async Task<List<CalendarDay>?> LoadAsync(Guid locationId, DateOnly first, int days, CancellationToken ct)
    {
        var location = await db.Locations.AsNoTracking().Include(l => l.OpeningHours)
            .FirstOrDefaultAsync(l => l.Id == locationId, ct);
        if (location is null)
        {
            return null;
        }

        var zone = LocalTime.Zone(location.TimeZone);
        var dates = Enumerable.Range(0, Math.Clamp(days, 1, MaxDays)).Select(first.AddDays).ToList();
        var bounds = dates.ToDictionary(d => d, d => LocalTime.Day(d, zone));
        var (spanFrom, spanUntil) = (bounds[dates[0]].From, bounds[dates[^1]].Until);
        var now = time.GetUtcNow();

        var appointments = await db.Appointments.AsNoTracking().Include(a => a.Customer).Include(a => a.Treatment)
            .Where(a => a.LocationId == locationId && a.Start < spanUntil && spanFrom < a.End)
            .OrderBy(a => a.Start)
            .ToListAsync(ct);
        var appointmentsOn = dates.ToDictionary(d => d, d => appointments.Where(a => a.Start < bounds[d].Until && bounds[d].From < a.End).ToList());

        var shifts = new Dictionary<DateOnly, List<EmployeeShift>>();
        foreach (var date in dates)
        {
            shifts[date] = await roster.ShiftsAsync(locationId, date, zone, ct);
        }

        // Kassiert: eine Kassenzeile zum Termin (auch auf offener Rechnung); dann gibt es kein „Einchecken zurücknehmen“ mehr (Ä97).
        var appointmentIds = appointments.Select(a => a.Id).ToList();
        var billed = (await db.BillLines.AsNoTracking()
                .Where(l => l.Kind == BillLineKind.Appointment && l.AppointmentId != null && appointmentIds.Contains(l.AppointmentId.Value))
                .Select(l => l.AppointmentId!.Value).Distinct().ToListAsync(ct))
            .ToHashSet();
        var settled = (await PosDayList.SettledAppointmentIdsAsync(db, appointmentIds, ct)).ToHashSet();

        // Sperrzeiten der Personen im Dienst eines der Tage, der Räume und der Geräte; je Tag zählen nur die Personen mit Dienst an diesem Tag.
        var rooms = db.Rooms.Where(r => r.LocationId == locationId).Select(r => r.Id);
        var equipment = db.Equipment.Where(e => e.LocationId == locationId).Select(e => e.Id);
        var employees = shifts.Values.SelectMany(s => s).Select(s => s.EmployeeId).Distinct().ToList();
        var blocks = await db.ResourceBookings.AsNoTracking()
            .Where(b => b.AppointmentId == null && b.From < spanUntil && spanFrom < b.Until)
            .Where(b => employees.Contains(b.ResourceId) || rooms.Contains(b.ResourceId) || equipment.Contains(b.ResourceId))
            .ToListAsync(ct);

        var guests = await GuestFactsAsync(appointments, bounds[dates[^1]].From, ct);
        var rules = await roster.RulesAsync(ct);
        var (firstDate, lastDate) = (dates[0], dates[^1]);
        var notes = await db.CalendarNotes.AsNoTracking().Where(n => n.LocationId == locationId && n.Date >= firstDate && n.Date <= lastDate)
            .OrderBy(n => n.At).ThenBy(n => n.CreatedAt).ToListAsync(ct);
        var treatments = appointments.Select(a => a.TreatmentId).Distinct().ToList();
        var steps = await db.TreatmentPreparationSteps.AsNoTracking().Where(p => treatments.Contains(p.TreatmentId))
            .OrderBy(p => p.Position).Select(p => new { p.TreatmentId, p.Text }).ToListAsync(ct);
        var groupAreas = await db.AreaVisits.AsNoTracking().Include(v => v.Customer)
            .Where(v => v.LocationId == locationId && v.GroupId != null && !v.IsCancelled && v.From < spanUntil && spanFrom < v.Until)
            .OrderBy(v => v.From).ToListAsync(ct);
        var series = await BookingService.SeriesInfosAsync(db,
            [.. appointments.Where(a => a.SeriesId is not null).Select(a => a.SeriesId!.Value).Distinct()], ct);
        var closed = await ClosureService.InAsync(db, locationId, spanFrom, spanUntil, zone, ct);
        var openInClosures = await ClosureService.OpenCountsAsync(db, closed, zone, now, ct);
        var waitingInClosures = await ClosureService.WaitlistCountsAsync(db, online, closed, zone, now, ct);
        var closuresDue = await ClosureService.DueAsync(db, online, locationId, zone, now, ct);
        var roomClosed = await RoomClosureService.InAsync(db, locationId, spanFrom, spanUntil, zone, ct);
        var openInRoomClosures = await RoomClosureService.OpenCountsAsync(db, roomClosed, zone, now, ct);
        var roomClosureNames = await RoomClosureService.RoomNamesAsync(db, roomClosed, ct);
        var roomClosuresDue = await RoomClosureService.DueAsync(db, locationId, zone, now, ct);
        var userId = (await access.CurrentAsync(ct))?.UserId;

        var result = new List<CalendarDay>(dates.Count);
        foreach (var date in dates)
        {
            var (from, until) = bounds[date];
            var dayAppointments = appointmentsOn[date];
            var dayShifts = shifts[date];
            var onDuty = dayShifts.Select(s => s.EmployeeId).ToHashSet();
            // Eine Sperrzeit einer Person zählt nur an Tagen mit ihrem Dienst; Räume und Geräte sind nie unter den Personen (eigene Ids).
            var dayBlocks = blocks.Where(b => b.From < until && from < b.Until && (onDuty.Contains(b.ResourceId) || !employees.Contains(b.ResourceId))).ToList();
            var breaks = CalendarBreaks.For(dayShifts,
                [.. dayAppointments.Where(a => a.Status != AppointmentStatus.Cancelled).Select(a => (a.EmployeeId, a.BlockedFrom, a.BlockedUntil)),
                    .. dayBlocks.Where(b => b.Kind == ResourceKind.Employee).Select(b => (b.ResourceId, b.From, b.Until))],
                [.. dayBlocks.Where(b => b.Kind == ResourceKind.Employee && CalendarBreaks.IsBreak(b.Reason)).Select(b => (b.ResourceId, b.From, b.Until))],
                rules);
            var dayTreatments = dayAppointments.Select(a => a.TreatmentId).ToHashSet();
            var daySeries = dayAppointments.Where(a => a.SeriesId is not null).Select(a => a.SeriesId!.Value).ToHashSet();
            var dayClosed = closed.Where(c => c.StartsAt(zone) < until && from < c.EndsAt(zone)).ToList();
            var dayRoomClosed = roomClosed.Where(c => c.StartsAt(zone) < until && from < c.EndsAt(zone)).ToList();

            result.Add(new CalendarDay(
                locationId,
                date,
                location.TimeZone,
                [.. location.OpeningHours.Where(o => o.Day == date.DayOfWeek).OrderBy(o => o.Opens)
                    .Select(o => new TimeRange(LocalTime.ToUtc(date, o.Opens, zone), LocalTime.ToUtc(date, o.Closes, zone)))],
                dayShifts,
                [.. dayAppointments.Select(a => BookingService.ToDto(a, a.Treatment.Name))],
                [.. dayBlocks.Select(CalendarEndpoints.ToDto)],
                guests.For(dayAppointments, from, zone),
                await AbsencesAsync(locationId, date, ct),
                breaks,
                [.. notes.Where(n => n.Date == date).Select(CalendarEndpoints.ToDto)],
                [.. steps.Where(p => dayTreatments.Contains(p.TreatmentId)).DistinctBy(p => p.TreatmentId).Select(p => new CalendarPreparation(p.TreatmentId, p.Text))],
                [.. series.Where(s => daySeries.Contains(s.Id))],
                [.. groupAreas.Where(v => v.From < until && from < v.Until).Select(AreaVisitService.ToDto)],
                await roomCare.DayAsync(locationId, date, zone, dayAppointments, ct),
                await ElsewhereAsync(locationId, date, ct),
                [.. dayClosed.Select(c => ClosureService.ToBand(c, zone, openInClosures[c.Id], waitingInClosures[c.Id], now))],
                closuresDue,
                await holidays.FactsAsync(locationId, date, userId, ct),
                [.. dayRoomClosed.Select(c => RoomClosureService.ToBand(c, roomClosureNames, zone, openInRoomClosures[c.Id], now))],
                roomClosuresDue,
                // In der Reihenfolge der Termine, damit die Antwort für denselben Stand immer gleich ist.
                [.. dayAppointments.Select(a => a.Id).Where(billed.Contains)],
                [.. dayAppointments.Select(a => a.Id).Where(settled.Contains)]));
        }

        return result;
    }

    /// <summary>
    /// Wer laut Dienstplan heute nicht da ist (ohne Dienst am Standort, mit Urlaub, Krankenstand, Schulung oder frei), mit dem letzten Tag
    /// in Folge derselben Art. Wer heute an einem anderen Standort arbeitet, ist nicht abwesend.
    /// </summary>
    private async Task<List<CalendarAbsence>> AbsencesAsync(Guid locationId, DateOnly date, CancellationToken ct)
    {
        var employees = await roster.EmployeesAt(locationId, date).AsNoTracking().Include(e => e.WorkingHours).ToListAsync(ct);
        var today = await roster.PlansAsync(employees, date, date, ct);
        var absent = employees
            .Select(e => (Employee: e, Plan: today[(e.Id, date)]))
            .Where(x => !x.Plan.Shifts.Any() && x.Plan.Entries.Any(r => r.Kind != RosterKind.Work))
            .ToList();
        if (absent.Count == 0)
        {
            return [];
        }

        const int LookAhead = 60;
        var ahead = await roster.PlansAsync([.. absent.Select(x => x.Employee)], date.AddDays(1), date.AddDays(LookAhead), ct);
        return [.. absent.Select(x =>
        {
            var kind = x.Plan.Entries.First(r => r.Kind != RosterKind.Work).Kind;
            var until = date;
            while (until < date.AddDays(LookAhead) && ahead[(x.Employee.Id, until.AddDays(1))].Entries.Any(r => r.Kind == kind))
            {
                until = until.AddDays(1);
            }

            // Beim Krankenstand bleibt die Notiz weg: sie kann einen Befund nennen, und der gehört nicht in den Kalender.
            var note = kind == RosterKind.Sick || string.IsNullOrWhiteSpace(x.Plan.Note) ? null : x.Plan.Note.Trim();
            return new CalendarAbsence(x.Employee.Id, kind, until, note);
        })];
    }

    /// <summary>
    /// Wer zum Team des Standorts gehört, heute dort keinen Dienst hat, aber an einem anderen Standort arbeitet (für „Alle Mitarbeitenden“ im Kalender).
    /// Die Zeiten rechnet die Zeitzone des anderen Standorts.
    /// </summary>
    private async Task<List<CalendarElsewhere>> ElsewhereAsync(Guid locationId, DateOnly date, CancellationToken ct)
    {
        var employees = await roster.EmployeesAt(locationId, date).AsNoTracking().Include(e => e.WorkingHours).ToListAsync(ct);
        var plans = await roster.PlansAsync(employees, date, date, ct);
        var away = new List<(Guid Employee, RosterEntry Shift)>();
        foreach (var employee in employees)
        {
            var plan = plans[(employee.Id, date)];
            if (!plan.Shifts.Any(s => s.LocationId == locationId))
            {
                away.AddRange(plan.Shifts.Where(s => s.LocationId is not null).Select(s => (employee.Id, s)));
            }
        }

        if (away.Count == 0)
        {
            return [];
        }

        var ids = away.Select(a => a.Shift.LocationId!.Value).Distinct().ToList();
        var locations = await db.Locations.AsNoTracking().Where(l => ids.Contains(l.Id)).ToDictionaryAsync(l => l.Id, ct);
        return [.. away
            .Where(a => locations.ContainsKey(a.Shift.LocationId!.Value))
            .OrderBy(a => a.Shift.Start)
            .Select(a =>
            {
                var other = locations[a.Shift.LocationId!.Value];
                var zone = LocalTime.Zone(other.TimeZone);
                return new CalendarElsewhere(a.Employee, other.Name, LocalTime.ToUtc(date, a.Shift.Start!.Value, zone), LocalTime.ToUtc(date, a.Shift.End!.Value, zone));
            })];
    }

    /// <summary>
    /// Was der Kalender über die Gäste der Spanne braucht: Besuche und Nicht-Erscheinen vor dem letzten Tag, Vorlieben, Pakete und Kennzeichen.
    /// Je Tag zählen davon nur die Besuche vor diesem Tag (<see cref="GuestFacts.For"/>).
    /// </summary>
    private async Task<GuestFacts> GuestFactsAsync(List<Appointment> appointments, DateTimeOffset lastDayStart, CancellationToken ct)
    {
        var ids = appointments.Select(a => a.CustomerId).Distinct().ToList();
        var history = await db.Appointments.AsNoTracking()
            .Where(a => ids.Contains(a.CustomerId) && a.Start < lastDayStart
                && (a.Status == AppointmentStatus.Completed || a.Status == AppointmentStatus.NoShow))
            .Select(a => new GuestVisit(a.Id, a.CustomerId, a.GroupId, a.Start, a.Status))
            .ToListAsync(ct);
        var likes = (await db.CustomerPreferences.AsNoTracking().Where(p => ids.Contains(p.CustomerId)).ToListAsync(ct))
            .ToDictionary(p => p.CustomerId, Likes);
        // Gekaufte Pakete mit offenem Rest (an der Kassa verkauft, siehe Pos/PosService).
        var packages = (await db.Vouchers.AsNoTracking()
                .Where(v => v.CustomerId != null && ids.Contains(v.CustomerId.Value) && v.Units != null && v.Status == VoucherStatus.Active)
                .Join(db.Treatments, v => v.TreatmentId, t => t.Id,
                    (v, t) => new { CustomerId = v.CustomerId!.Value, Package = new GuestPackage(t.Id, t.Name, v.Units!.Value, v.UnitsLeft ?? 0, v.ValidUntil) })
                .ToListAsync(ct))
            .ToLookup(p => p.CustomerId, p => p.Package);
        var flags = (await db.CustomerFlags.AsNoTracking()
                .Where(f => ids.Contains(f.CustomerId) && f.RemovedAt == null && f.Kind != CustomerFlagKind.NotWithMe)
                .Select(f => new { f.CustomerId, f.Kind }).ToListAsync(ct))
            .ToLookup(f => f.CustomerId, f => f.Kind);
        return new GuestFacts(history.ToLookup(a => a.CustomerId), likes, packages, flags);
    }

    /// <summary>Vorlieben zur Behandlung in einer Zeile für die Hover-Karte; „nicht behandeln“ steht bewusst mit dabei.</summary>
    private static string? Likes(Reporting.CustomerPreference p)
    {
        var parts = new[]
        {
            p.Pressure is { } pressure ? $"Druck: {pressure}" : null,
            p.Scent is { } scent ? $"Duft: {scent}" : null,
            p.RoomTemperature is { } temperature ? $"Raum: {temperature}" : null,
            p.Music is { } music ? $"Musik: {music}" : null,
            p.PrefersQuiet == true ? "wenig Gespräch" : null,
            p.FocusAreas is { } focus ? $"Fokus: {focus}" : null,
            p.AvoidAreas is { } avoid ? $"nicht behandeln: {avoid}" : null,
        }.OfType<string>().ToList();
        return parts.Count == 0 ? null : string.Join(" · ", parts);
    }

    private sealed record GuestVisit(Guid Id, Guid CustomerId, Guid? GroupId, DateTimeOffset Start, AppointmentStatus Status);

    /// <summary>Die geladenen Fakten zu den Gästen; <see cref="For"/> rechnet daraus die Gäste eines Tages, gezählt über alle Standorte und nur vor diesem Tag.</summary>
    private sealed record GuestFacts(ILookup<Guid, GuestVisit> History, Dictionary<Guid, string?> Likes, ILookup<Guid, GuestPackage> Packages,
        ILookup<Guid, CustomerFlagKind> Flags)
    {
        public List<CalendarGuest> For(List<Appointment> appointments, DateTimeOffset dayStart, TimeZoneInfo zone)
        {
            var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(dayStart, zone).DateTime);
            var yearAgo = dayStart.AddYears(-1);
            return [.. appointments.Select(a => a.Customer).DistinctBy(c => c.Id).Select(c =>
            {
                var past = History[c.Id].Where(a => a.Start < dayStart).ToList();
                var visits = past.Where(a => a.Status == AppointmentStatus.Completed).ToList();
                var last = visits.Count == 0 ? (DateTimeOffset?)null : visits.Max(a => a.Start);
                return new CalendarGuest(
                    c.Id,
                    visits.Select(a => a.GroupId ?? a.Id).Distinct().Count(),
                    visits.Where(a => a.Start >= yearAgo).Select(a => a.GroupId ?? a.Id).Distinct().Count(),
                    past.Count(a => a.Status == AppointmentStatus.NoShow),
                    last is { } at ? DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, zone).DateTime) : null,
                    string.IsNullOrWhiteSpace(c.Note) ? null : c.Note.Trim(),
                    CustomerEndpoints.BookingPreferences(c),
                    Likes.GetValueOrDefault(c.Id),
                    Packages[c.Id].Any() ? [.. Packages[c.Id].OrderBy(p => p.ValidUntil ?? DateOnly.MaxValue)] : null,
                    Flags[c.Id].Any() ? [.. Flags[c.Id].Distinct().Order()] : null,
                    c.Language,
                    c.Salutation,
                    c.BirthDate is { } birth ? Birthdays.Near(birth, day) : null);
            })];
        }
    }
}
