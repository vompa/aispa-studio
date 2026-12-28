using System.Text;
using AispaStudio.Api.Data;
using AispaStudio.Api.Mail;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Wolverine;

namespace AispaStudio.Api.Online;

/// <summary>Ergebnis einer Aktion im Kundenbereich; die Endpunkte machen daraus die passende HTTP-Antwort.</summary>
internal abstract record PortalOutcome
{
    public sealed record Done(OnlineAppointment Appointment) : PortalOutcome;

    public sealed record NotFound : PortalOutcome;

    /// <summary>Fachlich nicht möglich, z. B. Stornofrist vorbei.</summary>
    public sealed record Refused(string Message) : PortalOutcome;
}

/// <summary>
/// Gemeinsame Logik für Online-Buchung, „Meine Termine“ und Links aus Mails. Termine bucht und storniert weiterhin der
/// <see cref="BookingService"/> des Kalenders; hier kommen nur die Regeln des Kundenbereichs dazu (Vorlauf, Stornofrist).
/// </summary>
internal sealed class OnlinePortal(
    AispaDbContext db,
    OnlineDbContext online,
    BookingService booking,
    AccessLinks links,
    IMessageBus bus,
    TenantContext tenants,
    SpaMailSender mails,
    TimeProvider time,
    OnlineRules rules,
    CardGuarantees guarantees,
    Deposits deposits,
    ICancellationDeadlines cancellationDeadlines,
    IOptions<OnlineBookingOptions> options)
{
    private OnlineBookingOptions Options => options.Value;

    /// <summary>
    /// Beginnt ein Termin davor, ist die Frist für eine kostenlose Absage schon abgelaufen (Beginn minus Frist liegt vor jetzt; bei Gleichstand
    /// ist sie noch kostenlos). Die Oberfläche vergleicht nur.
    /// </summary>
    public async Task<DateTimeOffset> ShortNoticeBeforeAsync(Guid locationId, CancellationToken ct) =>
        time.GetUtcNow().AddHours((await rules.ForAsync(locationId, ct)).CancellationDeadlineHours);

    /// <summary>
    /// Erster und letzter online buchbarer Kalendertag am Standort nach seinen Regeln (Vorlauf, Buchungshorizont).
    /// Ist die Online-Buchung am Standort ausgeschaltet, liegt der letzte Tag vor dem ersten.
    /// </summary>
    public async Task<(DateOnly First, DateOnly Last, DateTimeOffset Earliest)> BookableRangeAsync(Guid locationId, TimeZoneInfo zone, CancellationToken ct)
    {
        var rule = await rules.ForAsync(locationId, ct);
        var now = time.GetUtcNow();
        var earliest = now.AddMinutes(rule.MinLeadMinutes);
        var first = LocalTime.LocalDate(earliest, zone);
        return (first, rule.BookingEnabled ? LocalTime.LocalDate(now, zone).AddDays(rule.MaxDaysAhead) : first.AddDays(-1), earliest);
    }

    /// <summary>
    /// Freie Startzeiten eines Tages ab <paramref name="earliest"/>. Je Startzeit genügt eine freie Kombination; welche Person
    /// und welcher Raum, entscheidet die Buchung. <c>null</c>, wenn Standort oder Behandlung nicht passen.
    /// </summary>
    public async Task<IReadOnlyList<DateTimeOffset>?> FreeTimesAsync(
        Guid locationId, Guid treatmentId, DateOnly date, DateTimeOffset earliest, CancellationToken ct, TherapistGender? wish = null)
    {
        var context = await booking.LoadContextAsync(locationId, treatmentId, date, null, ct);
        if (context is null)
        {
            return null;
        }

        // Wunsch „Therapeutin“ oder „Therapeut“ für diese Buchung: nur Zeiten, zu denen eine passende Person frei ist (ohne Angabe passt sie).
        context = TherapistWish(wish).Apply(context);

        var step = TimeSpan.FromMinutes((await rules.ForAsync(locationId, ct)).SlotStepMinutes);
        return new ResourcePlanner(context).FreeSlots(date, step, null)
            .Select(s => s.Start).Where(s => s >= earliest).Distinct().Order().ToList();
    }

    /// <summary>Der Wunsch des Gastes für eine Online-Buchung als Planungsregel; ohne Wunsch ändert sie nichts.</summary>
    public static CustomerRules TherapistWish(TherapistGender? wish) =>
        wish is null ? CustomerRules.None : new CustomerRules(0, new HashSet<Guid>(), false, wish);

    public async Task<IReadOnlyList<OnlineAppointment>> ToOnlineAsync(IReadOnlyList<Appointment> appointments, CancellationToken ct)
    {
        if (appointments.Count == 0)
        {
            return [];
        }

        var locationIds = appointments.Select(a => a.LocationId).Distinct().ToList();
        var locations = await db.Locations.AsNoTracking().Where(l => locationIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id, ct);
        var customerIds = appointments.Select(a => a.CustomerId).Distinct().ToList();
        var validFrom = time.GetUtcNow().AddMonths(-Options.AnamnesisValidMonths);
        var deadlines = await cancellationDeadlines.HoursForAsync([.. appointments.Select(a => (a.Id, a.LocationId))], ct);
        var withAnamnesis = (await online.AnamnesisRecords.AsNoTracking()
            .Where(r => customerIds.Contains(r.CustomerId) && r.SubmittedAt >= validFrom)
            .Select(r => r.CustomerId).Distinct().ToListAsync(ct)).ToHashSet();
        var ids = appointments.Select(a => a.Id).ToList();
        var cards = await guarantees.ForAppointmentsAsync(ids, ct);
        var paid = await deposits.ForAppointmentsAsync(ids, ct);
        var atSpa = await deposits.PaidAtRegisterAsync(ids, ct);

        return [.. appointments.Select(a => ToOnline(a, locations[a.LocationId], deadlines[a.Id],
            withAnamnesis.Contains(a.CustomerId), cards.GetValueOrDefault(a.Id), paid.GetValueOrDefault(a.Id), atSpa.Contains(a.Id)))];
    }

    public async Task<OnlineAppointment> ToOnlineAsync(Appointment appointment, CancellationToken ct) =>
        (await ToOnlineAsync([appointment], ct))[0];

    /// <summary>
    /// Zahlt jemand anderes als der Gast des Termins Karte oder Anzahlung: die buchende Person einer Gruppe für ihre Gäste ohne Namen, auch nachdem
    /// deren Namen nachgetragen sind (Auftraggeber, 18.11.2026).
    /// </summary>
    public async Task<bool> IsPayerAsync(Guid appointmentId, Guid customerId, CancellationToken ct) =>
        await online.CardGuarantees.AnyAsync(g => g.AppointmentId == appointmentId && g.CustomerId == customerId, ct)
        || await online.Deposits.AnyAsync(d => d.AppointmentId == appointmentId && d.CustomerId == customerId, ct);

    /// <summary>Darf, wer den Link hat, Karte hinterlegen oder Anzahlung bezahlen: der Gast des Termins oder wer zahlt.</summary>
    public async Task<bool> MayPayAsync(Appointment appointment, Guid linkCustomerId, CancellationToken ct) =>
        appointment.CustomerId == linkCustomerId || await IsPayerAsync(appointment.Id, linkCustomerId, ct);

    /// <summary>
    /// Der Termin, wie ihn der Link zeigt. Wer nur zahlt, sieht ihn mit Karte und Anzahlung, aber ohne Absagen, Verschieben und Verspätung:
    /// das bleibt beim Gast des Termins. Gehört der Link weder dem Gast noch der zahlenden Person, <c>null</c>.
    /// </summary>
    public async Task<OnlineAppointment?> ForLinkAsync(Appointment appointment, Guid linkCustomerId, CancellationToken ct)
    {
        if (appointment.CustomerId == linkCustomerId)
        {
            return await ToOnlineAsync(appointment, ct);
        }

        return await IsPayerAsync(appointment.Id, linkCustomerId, ct)
            ? await ToOnlineAsync(appointment, ct) with { CanCancel = false, CanMove = false, CanCancelLate = false, CanReportLate = false }
            : null;
    }

    /// <summary>Hängt an den Hinweis für das Team an, dass die buchende Person zahlt, wenn der Termin inzwischen einem anderen Gast gehört.</summary>
    internal static string? WithPayerNote(string? hint, Guid payerId, Appointment appointment) =>
        payerId == appointment.CustomerId ? hint
        : string.Join(" ", new[] { hint, "Zahlt die buchende Person der Gruppe." }.Where(t => !string.IsNullOrEmpty(t)));

    private OnlineAppointment ToOnline(Appointment a, Location location, int cancellationDeadlineHours, bool anamnesis, OnlineCardGuarantee? card,
        OnlineDeposit? deposit, bool depositPaidAtSpa)
    {
        var now = time.GetUtcNow();
        var state = a.Status switch
        {
            AppointmentStatus.Cancelled => OnlineAppointmentState.Cancelled,
            AppointmentStatus.Booked when a.End > now => OnlineAppointmentState.Booked,
            _ => OnlineAppointmentState.Past,
        };
        // Die Frist ist die beim Buchen zugesagte (ICancellationDeadlines), wie bei Gebühr und Rückgabe der Anzahlung.
        var savedCard = card is { Status: CardGuaranteeStatus.Saved };
        var cancellableUntil = a.Start.AddHours(-cancellationDeadlineHours);
        var canCancel = state == OnlineAppointmentState.Booked && now <= cancellableUntil;
        // Nach der Frist darf der Gast nur selbst absagen, wenn eine hinterlegte Karte die Gebühr deckt; sonst bleibt der Anruf.
        // Auch mit bezahlter Anzahlung: Sie bliebe beim Spa, und die Gebühr käme dazu.
        var lateFee = savedCard && card!.FeeAmount > 0 ? card.FeeAmount : (decimal?)null;
        var depositPaid = depositPaidAtSpa || deposit is { Status: OnlineDepositStatus.Paid or OnlineDepositStatus.Receipted };
        var canCancelLate = state == OnlineAppointmentState.Booked && !canCancel && now < a.Start && lateFee is not null && !depositPaid;
        return new OnlineAppointment(
            a.Id, a.LocationId, location.Name, location.TimeZone, a.Treatment.Name, a.Start, a.End, a.Price, location.Currency,
            state, cancellableUntil, canCancel, anamnesis,
            MasterDataEndpoints.ContactOf(location), card, deposit, a.ConfirmedAt, a.Treatment.GuestHint, a.TreatmentId,
            canCancel && a.GroupId is null && a.GuestMoves < Options.MaxGuestMoves, lateFee, canCancelLate,
            a.LateMinutes, CanReportLate(a, now), now > cancellableUntil, depositPaidAtSpa, a.PlaceholderGuest);
    }

    public Task<Appointment?> LoadAppointmentAsync(Guid appointmentId, CancellationToken ct) =>
        db.Appointments.AsNoTracking().Include(a => a.Treatment).Include(a => a.Customer)
            .FirstOrDefaultAsync(a => a.Id == appointmentId, ct);

    /// <summary>
    /// Nach einer erfolgreichen Buchung: Herkunft festhalten, Links anlegen, Bestätigung über die Queue verschicken (nur mit Mailversand). Verlangt der
    /// Standort eine Anzahlung, wird sie angelegt und die Zahlung begonnen; sonst bei einer Ausfallgebühr die Kartenhinterlegung
    /// (der Gast hat beim Buchen zugestimmt).
    /// </summary>
    public async Task<OnlineBookingConfirmation> ConfirmAsync(
        Guid appointmentId, Guid? accountId, string email, string language, CancellationToken ct)
    {
        var appointment = await LoadAppointmentAsync(appointmentId, ct)
            ?? throw new InvalidOperationException("Gebuchter Termin nicht gefunden.");
        var now = time.GetUtcNow();
        online.OnlineBookings.Add(new OnlineBooking
        {
            AppointmentId = appointment.Id,
            CustomerId = appointment.CustomerId,
            CustomerAccountId = accountId,
            CreatedAt = now,
            PrivacyAcceptedAt = now,
            PrivacyNoticeVersion = await PrivacyNotice.VersionAsync(db, appointment.LocationId, Options.PrivacyNoticeVersion, ct),
            Language = language,
        });
        var manageToken = links.Create(AccessLinkPurpose.ManageAppointment, appointment.CustomerId, appointment.Id, appointment.End.AddDays(30));
        var anamnesisToken = links.Create(AccessLinkPurpose.Anamnesis, appointment.CustomerId, appointment.Id, appointment.End.AddDays(1));
        var location = await db.Locations.AsNoTracking().FirstAsync(l => l.Id == appointment.LocationId, ct);
        var locationRules = await rules.ForAsync(location.Id, ct);
        var deposit = await deposits.AddAsync(appointment, location.Currency, locationRules, email, language, ct);
        var card = deposit is null ? await guarantees.AddAsync(appointment, location.Currency, locationRules, email, language, ct) : null;
        await online.SaveChangesAsync(ct);
        if (deposit is not null)
        {
            await deposits.StartAsync(deposit, appointment.Treatment.Name, location.Name, Url($"termin/{manageToken}"), ct);
        }
        else if (card is not null)
        {
            await guarantees.StartAsync(card, appointment.Treatment.Name, location.Name, Url($"termin/{manageToken}"), ct);
        }

        var dto = await ToOnlineAsync(appointment, ct);
        var mailSent = await SendAsync(OnlineMails.Confirmation(
            email, GuestName.Of(appointment.Customer, dto.TimeZone), dto, Url($"termin/{manageToken}"), Url($"anamnese/{anamnesisToken}"), language).At(dto.LocationId), ct);
        return new OnlineBookingConfirmation(dto, manageToken, anamnesisToken, mailSent);
    }

    /// <summary>Reiht die Mail an den Gast nur ein, wenn sie auch hinausgeht; das Ergebnis sagt der Seite, ob sie eine Mail ankündigen darf.</summary>
    private async Task<bool> SendAsync(OutgoingMail mail, CancellationToken ct)
    {
        if (!await mails.CanDeliverAsync(ct))
        {
            return false;
        }

        await bus.PublishGuestMailAsync(tenants, mail);
        return true;
    }

    /// <summary>
    /// Storno durch die Kundin oder den Kunden selbst: bis zur Stornofrist frei, danach nur mit hinterlegter Karte und ausdrücklicher
    /// Zustimmung zur Gebühr. Belastet wird nicht hier, sondern erst durch die Kassenaufsicht (<see cref="CardGuarantees.ChargeAsync"/>).
    /// </summary>
    public async Task<PortalOutcome> CancelAsync(Guid appointmentId, Guid customerId, bool acceptFee, CancellationToken ct)
    {
        var appointment = await LoadAppointmentAsync(appointmentId, ct);
        if (appointment is null || appointment.CustomerId != customerId)
        {
            return new PortalOutcome.NotFound();
        }

        var current = await ToOnlineAsync(appointment, ct);
        if (current.State == OnlineAppointmentState.Cancelled)
        {
            return new PortalOutcome.Done(current);
        }

        if (!current.CanCancel && !(current.CanCancelLate && acceptFee))
        {
            return new PortalOutcome.Refused(current.CanCancelLate
                ? "Nach der Stornofrist fällt eine Gebühr an. Bitte stimmen Sie ihr zu oder rufen Sie uns an."
                : "Dieser Termin kann online nicht mehr storniert werden. Bitte rufen Sie uns an.");
        }

        var reason = current.CanCancel ? "Online durch Kundin/Kunden storniert" : "Online nach der Stornofrist storniert, Gebühr bestätigt";
        if (await booking.CancelAsync(appointmentId, reason, ct) is not BookingOutcome.Success)
        {
            return new PortalOutcome.Refused("Der Termin wurde gerade geändert. Bitte laden Sie die Seite neu.");
        }

        var record = await online.OnlineBookings.FirstOrDefaultAsync(b => b.AppointmentId == appointmentId, ct);
        if (record is not null)
        {
            record.CancelledAt = time.GetUtcNow();
            await online.SaveChangesAsync(ct);
        }

        // Rechtzeitig abgesagt: eine bezahlte Anzahlung geht über Storno des Anzahlungsbelegs zurück.
        await deposits.RefundAfterCancellationAsync(appointmentId, ct);

        var cancelled = await ToOnlineAsync((await LoadAppointmentAsync(appointmentId, ct))!, ct);
        var mailSent = appointment.Customer.Email is { } email
            && await SendAsync(OnlineMails.Cancelled(email, GuestName.Of(appointment.Customer, cancelled.TimeZone), cancelled, record?.Language).At(cancelled.LocationId), ct);
        return new PortalOutcome.Done(cancelled with { MailSent = mailSent });
    }

    /// <summary>
    /// Der Gast sagt zu, dass er kommt (Link aus Bestätigung oder Erinnerung). Nur für bevorstehende gebuchte Termine; eine zweite
    /// Zusage ändert nichts. Der Kalender bekommt den neuen Stand live.
    /// </summary>
    public async Task<PortalOutcome> ConfirmAttendanceAsync(Guid appointmentId, Guid customerId, CancellationToken ct)
    {
        var appointment = await db.Appointments.Include(a => a.Treatment).Include(a => a.Customer)
            .FirstOrDefaultAsync(a => a.Id == appointmentId, ct);
        if (appointment is null || appointment.CustomerId != customerId)
        {
            return new PortalOutcome.NotFound();
        }

        var now = time.GetUtcNow();
        if (appointment.Status != AppointmentStatus.Booked || appointment.Start <= now)
        {
            return new PortalOutcome.Refused("Dieser Termin lässt sich nicht mehr bestätigen.");
        }

        if (appointment.ConfirmedAt is null)
        {
            // Auf Mikrosekunden wie in PostgreSQL, damit die Antwort denselben Zeitpunkt nennt wie jeder spätere Abruf.
            appointment.ConfirmedAt = now.AddTicks(-(now.Ticks % 10));
            appointment.UpdatedAt = now;
            await db.SaveChangesAsync(ct);
            await bus.PublishAsync(new AppointmentChangedMessage(BookingService.ToDto(appointment, appointment.Treatment.Name)));
        }

        return new PortalOutcome.Done(await ToOnlineAsync(appointment, ct));
    }

    /// <summary>So lange vor dem Termin kann der Gast frühestens melden, dass er später kommt.</summary>
    public static readonly TimeSpan LateFrom = TimeSpan.FromHours(3);

    /// <summary>So lange nach Beginn nimmt die Seite die Meldung noch an; danach ruft der Gast an.</summary>
    public static readonly TimeSpan LateUntil = TimeSpan.FromMinutes(15);

    /// <summary>Was der Gast zur Wahl hat; die Rezeption kann bis <see cref="BookingService.MaxLateMinutes"/> eintragen.</summary>
    public static readonly int[] LateChoices = [5, 10, 15, 20, 30];

    private static bool CanReportLate(Appointment a, DateTimeOffset now) =>
        a.Status == AppointmentStatus.Booked && now >= a.Start - LateFrom && now <= a.Start + LateUntil;

    /// <summary>
    /// Der Gast meldet über seinen Termin-Link oder sein Konto, dass er später kommt. Der Termin bleibt an seiner Zeit; der Kalender
    /// zeigt die Verspätung live, wie wenn die Rezeption sie einträgt. 0 Minuten nimmt die Meldung zurück.
    /// </summary>
    public async Task<PortalOutcome> ReportLateAsync(Guid appointmentId, Guid customerId, int minutes, CancellationToken ct)
    {
        var appointment = await db.Appointments.Include(a => a.Treatment).Include(a => a.Customer)
            .FirstOrDefaultAsync(a => a.Id == appointmentId, ct);
        if (appointment is null || appointment.CustomerId != customerId)
        {
            return new PortalOutcome.NotFound();
        }

        var now = time.GetUtcNow();
        if (!CanReportLate(appointment, now))
        {
            return new PortalOutcome.Refused("Eine Verspätung lässt sich hier nur kurz vor dem Termin melden. Bitte rufen Sie uns an.");
        }

        if (minutes != 0 && !LateChoices.Contains(minutes))
        {
            return new PortalOutcome.Refused("Bitte eine der angebotenen Zeiten wählen. Wenn Sie später kommen, rufen Sie uns bitte an.");
        }

        var late = minutes == 0 ? (int?)null : minutes;
        if (appointment.LateMinutes != late)
        {
            appointment.LateMinutes = late;
            appointment.UpdatedAt = now;
            await db.SaveChangesAsync(ct);
            await bus.PublishAsync(new AppointmentChangedMessage(BookingService.ToDto(appointment, appointment.Treatment.Name)));
        }

        return new PortalOutcome.Done(await ToOnlineAsync(appointment, ct));
    }

    /// <summary>
    /// Der Gast verschiebt selbst, innerhalb der Stornofrist und höchstens <see cref="OnlineBookingOptions.MaxGuestMoves"/>-mal. Die
    /// neue Zeit muss eine der online angebotenen freien Zeiten sein. Person, Raum und Gerät bleiben, wenn sie frei sind; Preis,
    /// Karte und Anzahlung bleiben beim Termin. Paar und Spa-Tag nur über die Rezeption, weil alle Teile zusammen wandern. Der alte Link
    /// kann vor dem neuen Termin ablaufen, deshalb steht der neue in der Mail und in der Antwort.
    /// </summary>
    public async Task<PortalOutcome> MoveAsync(Guid appointmentId, Guid customerId, DateTimeOffset start, CancellationToken ct)
    {
        var appointment = await LoadAppointmentAsync(appointmentId, ct);
        if (appointment is null || appointment.CustomerId != customerId)
        {
            return new PortalOutcome.NotFound();
        }

        var current = await ToOnlineAsync(appointment, ct);
        if (!current.CanMove)
        {
            return new PortalOutcome.Refused(current.CanCancel && appointment.GroupId is null && Options.MaxGuestMoves > 0
                ? "Dieser Termin wurde schon so oft verschoben, wie es online geht. Bitte rufen Sie uns an."
                : "Dieser Termin kann online nicht verschoben werden. Bitte rufen Sie uns an.");
        }

        var location = await db.Locations.AsNoTracking().FirstAsync(l => l.Id == appointment.LocationId, ct);
        var zone = LocalTime.Zone(location.TimeZone);
        var (first, last, earliest) = await BookableRangeAsync(location.Id, zone, ct);
        var date = LocalTime.LocalDate(start, zone);
        if (date < first || date > last
            || await FreeTimesAsync(location.Id, appointment.TreatmentId, date, earliest, ct) is not { } free || !free.Contains(start))
        {
            return new PortalOutcome.Refused("Diese Zeit ist nicht mehr frei. Bitte wählen Sie eine andere.");
        }

        if (await booking.MoveAsync(appointmentId, new MoveAppointmentRequest(start, null, null, null), ct) is not BookingOutcome.Success)
        {
            return new PortalOutcome.Refused("Diese Zeit ist nicht mehr frei. Bitte wählen Sie eine andere.");
        }

        await db.Appointments.Where(a => a.Id == appointmentId).ExecuteUpdateAsync(u => u.SetProperty(a => a.GuestMoves, a => a.GuestMoves + 1), ct);
        var moved = await ToOnlineAsync((await LoadAppointmentAsync(appointmentId, ct))!, ct);
        var language = await online.OnlineBookings.AsNoTracking().Where(b => b.AppointmentId == appointmentId).Select(b => b.Language)
            .FirstOrDefaultAsync(ct);
        var token = links.Create(AccessLinkPurpose.ManageAppointment, appointment.CustomerId, appointment.Id, moved.End.AddDays(30));
        await online.SaveChangesAsync(ct);
        var mailSent = appointment.Customer.Email is { } email
            && await SendAsync(OnlineMails.Moved(email, GuestName.Of(appointment.Customer, moved.TimeZone), moved, Url($"termin/{token}"), language).At(moved.LocationId), ct);
        return new PortalOutcome.Done(moved with { MailSent = mailSent, ManageToken = token });
    }

    /// <summary>Eigener Termin als .ics; jeder fremde Termin ist „nicht gefunden“.</summary>
    public async Task<Results<FileContentHttpResult, NotFound>> CalendarFileAsync(Guid appointmentId, Guid customerId, DateTimeOffset now, CancellationToken ct)
    {
        var appointment = await LoadAppointmentAsync(appointmentId, ct);
        if (appointment is null || appointment.CustomerId != customerId)
        {
            return TypedResults.NotFound();
        }

        var file = AppointmentCalendarFile.Create(await ToOnlineAsync(appointment, ct), now);
        return TypedResults.File(Encoding.UTF8.GetBytes(file), AppointmentCalendarFile.ContentType, AppointmentCalendarFile.FileName);
    }

    /// <summary>Eigene Gutscheine: Pakete des Gastes und online bestellte; an der Kasse anonym verkaufte kennt das Konto nicht.</summary>
    public async Task<IReadOnlyList<OnlineOwnedVoucher>> OwnedVouchersAsync(Guid customerId, CancellationToken ct)
    {
        var ordered = await online.VoucherOrders.AsNoTracking()
            .Where(o => o.CustomerId == customerId && o.VoucherId != null).Select(o => o.VoucherId!.Value).ToListAsync(ct);
        return await (
            from v in db.Vouchers.AsNoTracking()
            where v.CustomerId == customerId || ordered.Contains(v.Id)
            join r in db.Receipts.AsNoTracking() on v.SoldOnReceiptId equals r.Id
            join c in db.CashRegisters.AsNoTracking() on r.RegisterId equals c.Id
            join l in db.Locations.AsNoTracking() on c.LocationId equals l.Id
            join t in db.Treatments.AsNoTracking() on v.TreatmentId equals t.Id into treatments
            from t in treatments.DefaultIfEmpty()
            orderby v.CreatedAt descending
            select new OnlineOwnedVoucher(v.Code, v.Kind, v.InitialValue, v.Balance, l.Currency, v.Status, v.ValidUntil, t == null ? null : t.Name, v.Units, v.UnitsLeft))
            .ToListAsync(ct);
    }

    /// <summary>Adresse eines öffentlichen Endpunkts der API unter der Adresse des Kundenbereichs, z. B. für das Abmelden mit einem Klick.</summary>
    public string ApiUrl(string path) => $"{Options.PublicUrl.TrimEnd('/')}/{path.TrimStart('/')}";

    /// <summary>Link in den Kundenbereich (Hash-Route, damit der Code nicht in Server-Logs landet).</summary>
    /// <param name="spa">Mandant für Links, die ohne Kundin funktionieren müssen (z. B. Buchung aus der Warteliste).</param>
    public string Url(string route, Guid? spa = null) =>
        $"{Options.PublicUrl.TrimEnd('/')}/buchen/{(spa is { } id ? $"?{OnlineTenant.Query}={id}" : "")}#/{route}";
}
