using AispaStudio.Api.MailIntake;
using AispaStudio.Api.Online;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Demo.Cases;

/// <summary>
/// Sonderfälle im Kalender: vier Personen als zwei Paare, nur Sauna, Serie, Reservierungen aus dem Posteingang, die Zustände eines Termins, Absagen,
/// Sperrzeit, Notizen und die Warteliste. „Heute“ heißt: heute, sonst der nächste bzw. letzte Tag, an dem es zur Uhrzeit passt.
/// </summary>
internal static class CalendarCases
{
    private const string AreaName = "Finnische Sauna";
    private const int LateMinutes = 20;

    /// <summary>Dieser Raum ist ab übermorgen gesperrt (<see cref="DemoClosures"/>).</summary>
    private const string ClosedRoom = "Lotus";

    /// <summary>Je zwei Behandlungen für ein Paar: eine Massage mit Maniküre, eine Gesichtsbehandlung mit Massage.</summary>
    private static readonly string[] GroupTreatments = ["Rückenmassage Express", "Maniküre mit Lack", "Gesichtsbehandlung Klassik", "Klassische Massage"];

    /// <summary>
    /// Wer für die zwei Paare länger bleibt, wenn sonst in der Woche nichts frei ist. Marco Berger hat montags frei, dann sind auch die
    /// Massageräume am Abend sicher frei.
    /// </summary>
    private static readonly string[] GroupStaff = ["Elif Demir", "Lena Huber", "Malee Chaiyasit", "Marco Berger", "Sophie Gruber"];

    public static IReadOnlyList<DemoCase> All { get; } =
    [
        new("Vier Personen als zwei Paare", GroupOfFourAsync),
        new("Nur Sauna", SaunaOnlyAsync),
        new("Terminserie", SeriesAsync),
        new("Reservierung offen", (c, ct) => HoldAsync(c, "Olga", "Reserviert-Offen", "aus dem Posteingang vorgemerkt, Antwort steht aus", ct)),
        new("Reservierung bestätigt", ConfirmedHoldAsync),
        new("Reservierung freigegeben", ReleasedHoldAsync),
        new("Gast verspätet", LateGuestAsync),
        new("Behandlung begonnen", BegunAsync),
        new("Behandlung fertig", FinishedAsync),
        new("Vom Spa abgesagt", CancelledByBusinessAsync),
        new("Absage zurückgenommen", RestoredAsync),
        new("Späte Absage", LateCancellationAsync),
        new("Außerhalb der Öffnungszeiten", OutsideHoursAsync),
        new("Warteliste gebucht", WaitlistBookedAsync),
        new("Warteliste storniert", WaitlistCancelledAsync),
        new("Warteliste abgelaufen", WaitlistExpiredAsync),
        new("Kalendernotizen", NotesAsync),
        new("Sperrzeit", BlockAsync),
    ];

    private static async Task GroupOfFourAsync(DemoCaseContext context, CancellationToken ct)
    {
        var booker = await context.NewCustomerAsync("Gudrun", "Vierergruppe", "bucht für vier Personen", ct);
        List<Guid> guests = [booker.Id];
        foreach (var firstName in new[] { "Hanna", "Ida", "Jutta" })
        {
            guests.Add((await context.NewCustomerAsync(firstName, $"Viererrunde-{firstName}", "Begleitung von Gudrun Vierergruppe", ct)).Id);
        }

        var byName = await context.Db.Treatments.AsNoTracking().Where(t => GroupTreatments.Contains(t.Name)).ToDictionaryAsync(t => t.Name, t => t.Id, ct);
        List<GroupBookingItem> Pair(int first) =>
            [new(byName[GroupTreatments[first]], guests[first], 0), new(byName[GroupTreatments[first + 1]], guests[first + 1], 0)];

        // Gebucht werden nur Einzel- und Paarbuchungen (Auftraggeber, 18.12.2026): die Rezeption bucht zwei Paare, das zweite möglichst
        // zur selben Zeit am selben Tag.
        var firstPair = await BookPairAsync(context, Pair(0), context.Days(3, 4, 5, 6, 7, 2, 1),
            slots => slots.Where(s => s.Start > context.Now).OrderByDescending(s => s.Start), ct);
        var start = firstPair.Appointments.Min(a => a.Start);
        var day = LocalTime.LocalDate(start, context.Zone);
        await BookPairAsync(context, Pair(2), [day, .. context.Days(3, 4, 5, 6, 7, 2, 1).Where(d => d != day)],
            slots => slots.Where(s => s.Start > context.Now).OrderBy(s => Math.Abs((s.Start - start).Ticks)), ct);
    }

    /// <summary>Bucht ein Paar an den Tagen in der Reihenfolge; ist die Woche voll, bleiben die Behandelnden der Gruppe einen Tag länger.</summary>
    private static async Task<GroupBookingResult> BookPairAsync(DemoCaseContext context, List<GroupBookingItem> pair, IEnumerable<DateOnly> days,
        Func<IEnumerable<GroupSlot>, IEnumerable<GroupSlot>> prefer, CancellationToken ct)
    {
        Task<GroupBookingResult?> TryBookAsync(IEnumerable<DateOnly> on) => context.TryBookGroupAsync(on, [pair[0].TreatmentId], _ => (pair, []), prefer, ct);

        if (await TryBookAsync(days) is { } booked)
        {
            return booked;
        }

        foreach (var date in context.Days([.. Enumerable.Range(1, 21)]))
        {
            if (await PlaceholderGuestCases.BookWithFullDayShiftsAsync(context, date, GroupStaff, "Länger da: vier Personen als zwei Paare",
                () => TryBookAsync([date]), ct) is { } extra)
            {
                return extra;
            }
        }

        throw new InvalidOperationException("Keine freie Zeit für ein Paar der vier Personen.");
    }

    private static async Task SaunaOnlyAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Selma", "Nursauna", "kommt nur in die Sauna, ohne Behandlung", ct);
        var sauna = await context.Db.Rooms.AsNoTracking()
            .Where(r => r.LocationId == context.Location.Id && r.IsArea && r.Name == AreaName).Select(r => r.Id).FirstAsync(ct);
        var service = ActivatorUtilities.CreateInstance<AreaVisitService>(context.Services, context.Clock);
        context.Clock.Now = context.Now;
        foreach (var (date, opens, closes) in await OpenDaysAsync(context, context.AheadDays(1, 2, 3, 4, 5, 6, 7), ct))
        {
            var from = LocalTime.ToUtc(date, closes.AddHours(-4) > opens ? closes.AddHours(-4) : opens, context.Zone);
            var request = new AreaVisitRequest(context.Location.Id, sauna, customer.Id, from, from.AddHours(2));
            if (await service.BookAsync(request, ct) is BookingOutcome.AreaVisitBooked)
            {
                return;
            }
        }

        throw new InvalidOperationException("Kein Platz in der Sauna.");
    }

    /// <summary>Wöchentlich seit einem vergangenen Besuch bis zum Ende des eingespielten Zeitraums.</summary>
    private static async Task SeriesAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Serena", "Serientermin", "kommt jede Woche (Terminserie)", ct);
        var first = await FirstOfSeriesAsync(context, customer.Id, ct);
        var rule = new SeriesInput(1, SeriesMode.Weekly, Until: context.LastDay);
        context.Clock.Now = context.Now;
        if (await context.Booking.PreviewSeriesAsync(first.Id, rule, ct) is not BookingOutcome.SeriesPreviewed preview)
        {
            throw new InvalidOperationException("Keine Vorschau der Serie.");
        }

        // Muss es eine andere Person zu anderer Zeit sein, wählt sie die Buchung: die Vorschau nimmt bei Gleichstand irgendeine.
        List<SeriesPick> picks = [.. preview.Occurrences.Where(o => o.State != SeriesOccurrenceState.Conflict)
            .Select(o => new SeriesPick(o.Start, o.State == SeriesOccurrenceState.OtherTimeAndEmployee ? null : o.EmployeeId))];
        // Angelegt am Tag des ersten Besuchs; was inzwischen vorbei ist, wird danach abgeschlossen.
        if (await context.AtAsync(first.Start, () => context.Booking.CreateSeriesAsync(first.Id, new SeriesCreate(rule, picks), ct), ct)
            is not BookingOutcome.SeriesChanged changed || !changed.Result.Changed.Any(a => a.Start > context.Now))
        {
            throw new InvalidOperationException("Kein künftiger Termin in der Serie.");
        }

        await context.SettleAsync(changed.Result.Changed.Where(a => a.Id != first.Id), ct);
    }

    /// <summary>
    /// Der erste Besuch, ein oder zwei Wochen vor einem Tag, an dem zur selben Uhrzeit noch frei ist; sonst hätte die Serie keinen
    /// künftigen Termin.
    /// </summary>
    private static async Task<AppointmentDto> FirstOfSeriesAsync(DemoCaseContext context, Guid customerId, CancellationToken ct)
    {
        TimeOnly TimeOfDay(DateTimeOffset at) => TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, context.Zone).DateTime);
        var treatments = await PlaceholderGuestCases.TreatmentsAsync(context, ct);
        foreach (var treatment in treatments)
        {
            foreach (var offset in new[] { 3, 4, 5, 6, 2, 7, 1 })
            {
                foreach (var next in context.Days(offset))
                {
                    var free = (await context.FreeSlotsAsync(treatment, next, ct)).Select(s => TimeOfDay(s.Start)).ToHashSet();
                    if (free.Count > 0 && await context.TryBookOpenAsync(customerId, context.Days(offset - 14, offset - 7), [treatment],
                            slot => slot.End < context.Now && free.Contains(TimeOfDay(slot.Start)), null, ct) is { } first)
                    {
                        await context.SettleAsync([first], ct);
                        return first;
                    }
                }
            }
        }

        throw new InvalidOperationException("Keine Zeit, die eine Woche später noch frei ist.");
    }

    /// <summary>Eine Anfrage per Mail mit vorgemerktem Termin, so wie „Vormerken“ im Posteingang sie hinterlässt.</summary>
    private static async Task<Guid> HoldAsync(DemoCaseContext context, string firstName, string lastName, string note, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync(firstName, lastName, note, ct);
        var appointment = await BookUpcomingAsync(context, customer.Id, context.Days(2, 3, 4, 5, 6, 7, 1), ct);
        var mail = new InboundMail
        {
            MessageId = $"<beispiel-fall-{customer.Id:N}@example.at>",
            From = $"{DemoText.Ascii(firstName)}@example.at",
            FromName = $"{firstName} {lastName}",
            To = "termine@example.at",
            Subject = $"Terminanfrage {firstName}",
            Body = "Grüß Gott, hätten Sie nächste Woche einen Termin für mich? Danke!",
            ReceivedAt = context.Now.AddHours(-5),
            ProcessedAt = context.Now.AddHours(-5),
            Kind = InboundMailKind.BookingRequest,
            Status = InboundMailStatus.Proposed,
            Language = "de",
            LocationId = context.Location.Id,
            TreatmentId = appointment.TreatmentId,
            CustomerId = customer.Id,
            CustomerConfirmed = true,
            AppointmentId = appointment.Id,
            HeldStart = appointment.Start,
        };
        context.Db.InboundMails.Add(mail);
        await context.Db.SaveChangesAsync(ct);
        DemoCaseContext.Require(await context.AtAsync(context.Now, () => context.Booking.MarkHeldAsync(appointment.Id, mail.Id, ct), ct));
        return appointment.Id;
    }

    private static async Task ConfirmedHoldAsync(DemoCaseContext context, CancellationToken ct)
    {
        var id = await HoldAsync(context, "Berta", "Reserviert-Bestätigt", "Vormerkung bestätigt", ct);
        DemoCaseContext.Require(await context.AtAsync(context.Now, async () => (await context.Booking.ConfirmHoldAsync(id, ct)).Outcome, ct));
    }

    private static async Task ReleasedHoldAsync(DemoCaseContext context, CancellationToken ct)
    {
        var id = await HoldAsync(context, "Frieda", "Reserviert-Freigegeben", "Vormerkung freigegeben, Gast hat sich nicht gemeldet", ct);
        DemoCaseContext.Require(await context.AtAsync(context.Now, () => context.Booking.ReleaseHoldAsync(id, ct), ct));
    }

    private static async Task LateGuestAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Vera", "Verspätet", "hat gemeldet, dass sie später kommt", ct);
        var appointment = await BookUpcomingAsync(context, customer.Id, context.Days(0, 1, 2, 3, 4), ct);
        DemoCaseContext.Require(await context.AtAsync(context.Now, () => context.Booking.ReportLateAsync(appointment.Id, LateMinutes, ct), ct));
    }

    /// <summary>Läuft gerade; außerhalb der Öffnungszeit der letzte Termin davor, bei dem „fertig“ noch fehlt.</summary>
    private static async Task BegunAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Bettina", "Begonnen", "Behandlung begonnen, noch nicht fertig gemeldet", ct);
        var treatments = await PlaceholderGuestCases.TreatmentsAsync(context, ct);
        var appointment = await context.TryBookOpenAsync(customer.Id, context.Days(0), treatments,
                slot => slot.Start <= context.Now && slot.End > context.Now, null, ct)
            ?? await context.BookOpenAsync(customer.Id, context.Days(0, -1, -2, -3, -4, -5, -6), treatments, slot => slot.Start <= context.Now, null, ct);

        DemoCaseContext.Require(await context.AtAsync(appointment.Start, () => context.Booking.BeginAsync(appointment.Id, ct), ct));
    }

    private static async Task FinishedAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Franz", "Fertig", "Behandlung in der Handy-App begonnen und fertig gemeldet", ct);
        var appointment = await context.BookOpenAsync(customer.Id, context.BackDays(0, -1, -2, -3, -4, -5, -6),
            await PlaceholderGuestCases.TreatmentsAsync(context, ct), slot => slot.End < context.Now, null, ct);
        DemoCaseContext.Require(await context.AtAsync(appointment.Start, () => context.Booking.BeginAsync(appointment.Id, ct), ct));
        DemoCaseContext.Require(await context.AtAsync(appointment.End, () => context.Booking.FinishAsync(appointment.Id, ct), ct));
        context.Clock.Now = context.Now;
        await context.Stock.ReconcileAppointmentAsync(appointment.Id, ct);
    }

    private static async Task CancelledByBusinessAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Hugo", "Spaabsage", "das Spa hat abgesagt", ct);
        var appointment = await BookUpcomingAsync(context, customer.Id, context.AheadDays(2, 3, 4, 5, 6, 7, 1), ct);
        DemoCaseContext.Require(await context.AtAsync(context.Now,
            () => context.Booking.CancelAsync(appointment.Id, "Therapeutin verhindert", ct, byBusiness: true), ct));
    }

    private static async Task RestoredAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Resi", "Absagezurück", "hatte abgesagt und kommt doch", ct);
        var appointment = await BookUpcomingAsync(context, customer.Id, context.AheadDays(3, 4, 5, 6, 7, 2, 1), ct);
        DemoCaseContext.Require(await context.AtAsync(context.Now, () => context.Booking.CancelAsync(appointment.Id, "Kann doch nicht", ct), ct));
        DemoCaseContext.Require(await context.AtAsync(context.Now, () => context.Booking.RestoreAsync(appointment.Id, null, ct), ct));
    }

    /// <summary>Drei Stunden vor Beginn, also nach der Absagefrist von 24 Stunden in Wien.</summary>
    private static async Task LateCancellationAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Sven", "Spätabsage", "drei Stunden vor dem Termin abgesagt", ct);
        var appointment = await context.BookOpenAsync(customer.Id, context.BackDays(-1, -2, -3, -4, -5, -6),
            await PlaceholderGuestCases.TreatmentsAsync(context, ct), slot => slot.End < context.Now, null, ct);
        DemoCaseContext.Require(await context.AtAsync(appointment.Start.AddHours(-3),
            () => context.Booking.CancelAsync(appointment.Id, "Krank geworden", ct), ct));
    }

    /// <summary>„Trotzdem buchen“: beginnt, wenn das Spa schließt.</summary>
    private static async Task OutsideHoursAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Nadja", "Nachöffnung", "Termin nach der Öffnungszeit („Trotzdem buchen“)", ct);
        var treatments = await PlaceholderGuestCases.TreatmentsAsync(context, ct);
        context.Clock.Now = context.Now;
        foreach (var (date, _, closes) in await OpenDaysAsync(context, context.AheadDays(2, 3, 4, 5, 6, 7, 1), ct))
        {
            foreach (var treatment in treatments)
            {
                var request = new AppointmentRequest(context.Location.Id, treatment, customer.Id, LocalTime.ToUtc(date, closes, context.Zone),
                    null, null, null, "Nach der Öffnungszeit vereinbart", OutsideHoursConfirmed: true);
                if (await context.AtAsync(context.Now, () => context.Booking.BookAsync(request, ct), ct) is BookingOutcome.Success)
                {
                    return;
                }
            }
        }

        throw new InvalidOperationException("Kein Termin nach der Öffnungszeit möglich.");
    }

    private static async Task WaitlistBookedAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Wanda", "Warteliste-Gebucht", "stand auf der Warteliste und hat jetzt einen Termin", ct);
        var appointment = await BookUpcomingAsync(context, customer.Id, context.Days(1, 2, 3, 4, 5, 6, 7, 8, 9, 10), ct);
        var entry = await AddWaitlistEntryAsync(context, customer.Id, appointment.TreatmentId, context.Today, context.Today.AddDays(10), ct);
        if (await Waitlist(context).CloseAsync(entry, WaitlistCloseReason.Arranged, _ => true, ct) is null)
        {
            throw new InvalidOperationException("Eintrag der Warteliste nicht gefunden.");
        }
    }

    private static async Task WaitlistCancelledAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Willi", "Warteliste-Storniert", "hat sich von der Warteliste ausgetragen", ct);
        var treatment = (await PlaceholderGuestCases.TreatmentsAsync(context, ct))[0];
        var entry = await AddWaitlistEntryAsync(context, customer.Id, treatment, context.Today, context.Today.AddDays(14), ct);
        if (await Waitlist(context).CancelAsync(entry, customer.Id, ct) is null)
        {
            throw new InvalidOperationException("Eintrag der Warteliste nicht gefunden.");
        }
    }

    /// <summary>„Abgelaufen“ wird nur berechnet: ein wartender Eintrag, dessen Zeitraum vorbei ist.</summary>
    private static async Task WaitlistExpiredAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Wilma", "Warteliste-Abgelaufen", "auf der Warteliste, Zeitraum vorbei", ct);
        var treatment = (await PlaceholderGuestCases.TreatmentsAsync(context, ct))[0];
        await AddWaitlistEntryAsync(context, customer.Id, treatment, context.Today.AddDays(-12), context.Today.AddDays(-2), ct);
    }

    private static Waitlist Waitlist(DemoCaseContext context)
    {
        context.Clock.Now = context.Now;
        return ActivatorUtilities.CreateInstance<Waitlist>(context.Services, context.Clock, SilentMessageBus.Create());
    }

    private static async Task<Guid> AddWaitlistEntryAsync(DemoCaseContext context, Guid customerId, Guid treatmentId, DateOnly from, DateOnly until,
        CancellationToken ct)
    {
        var online = context.Services.GetRequiredService<OnlineDbContext>();
        var createdAt = LocalTime.ToUtc(from, new TimeOnly(8, 0), context.Zone).AddDays(-3);
        var entry = new WaitlistEntry
        {
            CustomerId = customerId,
            LocationId = context.Location.Id,
            TreatmentId = treatmentId,
            From = from,
            Until = until,
            DayPart = DayPart.Any,
            Language = "de",
            CreatedAt = createdAt,
            PrivacyAcceptedAt = createdAt,
            PrivacyNoticeVersion = context.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<OnlineBookingOptions>>().Value.PrivacyNoticeVersion,
            Status = WaitlistStatus.Waiting,
        };
        online.WaitlistEntries.Add(entry);
        await online.SaveChangesAsync(ct);
        return entry.Id;
    }

    /// <summary>Eine Tagesnotiz für heute und ein Zettel in einer Raumspalte.</summary>
    private static async Task NotesAsync(DemoCaseContext context, CancellationToken ct)
    {
        var room = await context.Db.Rooms.AsNoTracking().Where(r => r.LocationId == context.Location.Id && !r.IsArea && r.IsActive)
            .OrderBy(r => r.Name).Select(r => r.Id).FirstAsync(ct);
        var at = LocalTime.ToUtc(context.Today, new TimeOnly(14, 0), context.Zone);
        context.Db.CalendarNotes.AddRange(
            new CalendarNote
            {
                LocationId = context.Location.Id,
                Date = context.Today,
                Text = DemoCaseContext.NotePrefix + "Wäscherei kommt heute früher.",
                CreatedAt = context.Now,
                UpdatedAt = context.Now,
            },
            new CalendarNote
            {
                LocationId = context.Location.Id,
                Date = context.Today,
                Kind = ResourceKind.Room,
                ResourceId = room,
                At = at,
                Until = at.AddMinutes(30),
                Text = DemoCaseContext.NotePrefix + "Duftlampe nachfüllen.",
                CreatedAt = context.Now,
                UpdatedAt = context.Now,
            });
        await context.Db.SaveChangesAsync(ct);
    }

    /// <summary>Zwei Stunden Wartung in der ersten freien Lücke eines Raums.</summary>
    private static async Task BlockAsync(DemoCaseContext context, CancellationToken ct)
    {
        var rooms = await context.Db.Rooms.AsNoTracking()
            .Where(r => r.LocationId == context.Location.Id && !r.IsArea && r.IsActive && !r.Name.Contains(ClosedRoom))
            .OrderBy(r => r.Name).Select(r => r.Id).ToListAsync(ct);
        context.Clock.Now = context.Now;
        foreach (var (date, opens, closes) in await OpenDaysAsync(context, context.AheadDays(5, 6, 4, 3, 2, 7, 1), ct))
        {
            for (var start = opens; start < closes.AddHours(-1); start = start.AddHours(1))
            {
                var from = LocalTime.ToUtc(date, start, context.Zone);
                foreach (var room in rooms)
                {
                    var input = new BlockInput(ResourceKind.Room, room, from, from.AddHours(2), DemoCaseContext.NotePrefix + "Wartung der Behandlungsliege");
                    if ((await context.Booking.AddBlockAsync(input, ct)).Block is not null)
                    {
                        return;
                    }
                }
            }
        }

        throw new InvalidOperationException("Keine freie Lücke für eine Sperrzeit.");
    }

    private static async Task<AppointmentDto> BookUpcomingAsync(DemoCaseContext context, Guid customerId, IEnumerable<DateOnly> days, CancellationToken ct) =>
        await context.BookAsync(customerId, days, await PlaceholderGuestCases.TreatmentsAsync(context, ct),
            slot => slot.Start > context.Now, ct);

    /// <summary>Die Tage, an denen das Spa geöffnet hat, mit Öffnung und Schließung.</summary>
    private static async Task<List<(DateOnly Date, TimeOnly Opens, TimeOnly Closes)>> OpenDaysAsync(DemoCaseContext context, IEnumerable<DateOnly> days,
        CancellationToken ct)
    {
        var hours = await context.Db.Locations.AsNoTracking().Where(l => l.Id == context.Location.Id).SelectMany(l => l.OpeningHours).ToListAsync(ct);
        List<(DateOnly, TimeOnly, TimeOnly)> open = [];
        foreach (var date in days)
        {
            var ofDay = hours.Where(h => h.Day == date.DayOfWeek).ToList();
            if (ofDay.Count > 0)
            {
                open.Add((date, ofDay.Min(h => h.Opens), ofDay.Max(h => h.Closes)));
            }
        }

        return open;
    }
}
