using AispaStudio.Api.Data;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.Stock;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Demo.Cases;

/// <summary>
/// Was ein Beispiel-Fall braucht: Dienste mit gestellter Uhr (ohne Queue, die Folgeschritte ruft der Fall selbst auf), der Standort Wien und
/// Hilfen für Kunden, Tage, Buchung und Kassa. Ein Ergebnis mit Fehler wirft, damit der Fall als gescheitert gilt.
/// </summary>
internal sealed class DemoCaseContext
{
    /// <summary>Anfang jeder Notiz der buchenden Personen; darüber findet man alle Beispiel-Fälle.</summary>
    public const string NotePrefix = "Beispiel-Fall: ";

    private const string RegisterCode = "WIEN-1";
    private static readonly TimeSpan SlotStep = TimeSpan.FromMinutes(15);

    private readonly Guid _tenantId;
    private readonly DemoDataOptions _options;

    private DemoCaseContext(IServiceProvider services, Guid tenantId, DateTimeOffset now, DemoDataOptions options, Location vienna, string receptionUserId)
    {
        _tenantId = tenantId;
        _options = options;
        ReceptionUserId = receptionUserId;
        Services = services;
        Now = now;
        Location = vienna;
        Zone = LocalTime.Zone(vienna.TimeZone);
        Today = LocalTime.LocalDate(now, Zone);
        Clock = new DemoClock(now);
        Db = services.GetRequiredService<AispaDbContext>();
        Booking = ActivatorUtilities.CreateInstance<BookingService>(services, Clock, SilentMessageBus.Create());
        Pos = ActivatorUtilities.CreateInstance<PosService>(services, Clock);
        Stock = ActivatorUtilities.CreateInstance<StockService>(services, Clock);
    }

    /// <summary>Der Scope des Falls, für Dienste, die nur einzelne Fälle brauchen.</summary>
    public IServiceProvider Services { get; }
    public string ReceptionUserId { get; }
    public AispaDbContext Db { get; }
    public BookingService Booking { get; }
    public PosService Pos { get; }
    public StockService Stock { get; }
    public DemoClock Clock { get; }
    public DateTimeOffset Now { get; }
    /// <summary>Wien, außer der Fall zieht um (<see cref="MoveToAsync"/>).</summary>
    public Location Location { get; private set; }
    public TimeZoneInfo Zone { get; }
    public DateOnly Today { get; }

    /// <summary>Letzter Tag, an dem ein Beispiel-Termin liegen darf.</summary>
    public DateOnly LastDay => Today.AddDays(7 * _options.WeeksAhead);

    public static async Task<DemoCaseContext> CreateAsync(IServiceProvider services, Guid tenantId, DateTimeOffset now, DemoDataOptions options,
        CancellationToken ct)
    {
        var db = services.GetRequiredService<AispaDbContext>();
        var vienna = await db.Locations.AsNoTracking().FirstAsync(l => l.Name.StartsWith("Wien"), ct);
        var reception = await db.Users.AsNoTracking().Where(u => u.Email == DemoAccounts.Email("empfang.wien")).Select(u => u.Id).FirstAsync(ct);
        return new DemoCaseContext(services, tenantId, now, options, vienna, reception);
    }

    /// <summary>Alle weiteren Buchungen des Falls laufen am Standort, dessen Name so beginnt (gleiche Zeitzone wie Wien).</summary>
    public async Task MoveToAsync(string namePrefix, CancellationToken ct) =>
        Location = await Db.Locations.AsNoTracking().FirstAsync(l => l.Name.StartsWith(namePrefix), ct);

    /// <summary>Neuer Gast ohne Mailadresse und Telefon (so greift ihn kein anderer Schritt des Einspielens auf), mit der Notiz zum Fall.</summary>
    public async Task<Customer> NewCustomerAsync(string firstName, string lastName, string note, CancellationToken ct)
    {
        var customer = new Customer { FirstName = firstName, LastName = lastName, Note = NotePrefix + note, CreatedAt = Now };
        Db.Customers.Add(customer);
        await Db.SaveChangesAsync(ct);
        return customer;
    }

    /// <summary>
    /// Tage in der Reihenfolge der Abstände zu heute, beschränkt auf den eingespielten Zeitraum: ein späterer Termin ließe die Beispieldaten
    /// länger als frisch gelten (<see cref="StaleDemoData"/>). An geschlossenen Tagen findet der Planer nichts, dann kommt der nächste dran.
    /// </summary>
    public IEnumerable<DateOnly> Days(params int[] offsets) =>
        offsets.Where(o => o >= -7 * _options.WeeksBack && o <= 7 * _options.WeeksAhead).Select(Today.AddDays);

    /// <summary>Wie <see cref="Days"/>; ist die Woche voll, folgen die Tage bis drei Wochen voraus.</summary>
    public IEnumerable<DateOnly> AheadDays(params int[] first) => Days([.. first, .. Enumerable.Range(7, 15).Except(first)]);

    /// <summary>Wie <see cref="Days"/>; ist die Woche voll, folgen die Tage bis drei Wochen zurück.</summary>
    public IEnumerable<DateOnly> BackDays(params int[] first) => Days([.. first, .. Enumerable.Range(7, 15).Select(day => -day).Except(first)]);

    /// <summary>
    /// Führt eine Änderung zur Zeit <paramref name="at"/> aus. Den Änderungsverlauf schreibt die Datenbank mit ihrer eigenen Uhr und ohne Person;
    /// die neuen Einträge der Termine bekommen deshalb die Zeit des Falls und die Rezeption, wie der übrige Verlauf der Beispieldaten.
    /// </summary>
    public async Task<T> AtAsync<T>(DateTimeOffset at, Func<Task<T>> change, CancellationToken ct)
    {
        Clock.Now = at;
        var last = await Db.Database.SqlQuery<long>($"SELECT coalesce(max(seq), 0) AS \"Value\" FROM sync.history").SingleAsync(ct);
        var result = await change();
        await Db.Database.ExecuteSqlAsync($"""
            UPDATE sync.history SET changed_at = {at}, user_id = {ReceptionUserId}, channel = 'Team'
             WHERE tenant_id = {_tenantId} AND seq > {last} AND table_name = 'Appointments'
            """, ct);
        return result;
    }

    /// <summary>Wie <see cref="TryBookGroupAsync"/>; ohne passende Zeit scheitert der Fall.</summary>
    public async Task<GroupBookingResult> BookGroupAsync(IEnumerable<DateOnly> days, IReadOnlyList<Guid> treatments,
        Func<Guid, (List<GroupBookingItem> Items, List<GroupAreaItem> Areas)> parts, Func<IEnumerable<GroupSlot>, IEnumerable<GroupSlot>> prefer,
        CancellationToken ct) =>
        await TryBookGroupAsync(days, treatments, parts, prefer, ct) ?? throw new InvalidOperationException("Keine freie Zeit für die gemeinsame Buchung.");

    /// <summary>
    /// Bucht die gemeinsame Buchung zur ersten passenden Zeit: Tag für Tag, je Tag die Behandlungen der Reihe nach, je Behandlung die Zeiten in
    /// der Reihenfolge von <paramref name="prefer"/>. Lehnt die Buchung eine angebotene Zeit ab, kommt die nächste dran. Was zur Zeit des
    /// Einspielens schon läuft oder vorbei ist, wird eingecheckt bzw. abgeschlossen und das Material abgebucht. <c>null</c>, wenn nichts passt.
    /// </summary>
    public async Task<GroupBookingResult?> TryBookGroupAsync(IEnumerable<DateOnly> days, IReadOnlyList<Guid> treatments,
        Func<Guid, (List<GroupBookingItem> Items, List<GroupAreaItem> Areas)> parts, Func<IEnumerable<GroupSlot>, IEnumerable<GroupSlot>> prefer,
        CancellationToken ct)
    {
        var treatmentIds = treatments.SelectMany(t => parts(t).Items.Select(i => i.TreatmentId)).Distinct().ToList();
        foreach (var date in days)
        {
            // Bis zur gelungenen Buchung ändert sich am Tag nichts: die Planungsdaten einmal für alle Behandlungen laden.
            var loaded = await Booking.LoadContextsAsync(Location.Id, treatmentIds, date, ct);
            foreach (var treatment in treatments)
            {
                var (items, areas) = parts(treatment);
                if (await Booking.GroupAvailabilityAsync(Location.Id, new GroupAvailabilityRequest(date, items, Areas: areas), ct, loaded)
                    is not BookingOutcome.GroupSlots found)
                {
                    continue;
                }

                foreach (var slot in prefer(found.Slots))
                {
                    var bookedAt = slot.Start > Now ? Now : slot.Start.AddDays(-2);
                    var request = new GroupBookingRequest(Location.Id, slot.Start, items, Areas: areas);
                    var outcome = await AtAsync(bookedAt, () => Booking.BookGroupAsync(request, ct), ct);
                    if (outcome is BookingOutcome.GroupBooked booked)
                    {
                        await SettleAsync(booked.Result.Appointments, ct);
                        return booked.Result;
                    }
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Bucht den Gast allein zur ersten freien Zeit, die <paramref name="fits"/> erfüllt; Reihenfolge und Folgeschritte wie bei
    /// <see cref="TryBookGroupAsync"/>. Ohne passende Zeit scheitert der Fall.
    /// </summary>
    public async Task<AppointmentDto> BookAsync(Guid customerId, IEnumerable<DateOnly> days, IReadOnlyList<Guid> treatments,
        Func<AvailableSlot, bool> fits, CancellationToken ct)
    {
        var appointment = await BookOpenAsync(customerId, days, treatments, fits, null, ct);
        await SettleAsync([appointment], ct);
        return appointment;
    }

    /// <summary>Wie <see cref="TryBookOpenAsync"/>; ohne passende Zeit scheitert der Fall.</summary>
    public async Task<AppointmentDto> BookOpenAsync(Guid customerId, IEnumerable<DateOnly> days, IReadOnlyList<Guid> treatments,
        Func<AvailableSlot, bool> fits, Guid? employeeId, CancellationToken ct) =>
        await TryBookOpenAsync(customerId, days, treatments, fits, employeeId, ct) ?? throw new InvalidOperationException("Keine freie Zeit für den Termin.");

    /// <summary>
    /// Wie <see cref="BookAsync"/>, aber der Termin bleibt „Gebucht“, auch wenn seine Zeit vorbei ist: den weiteren Verlauf bestimmt der Fall.
    /// <paramref name="employeeId"/> bucht bei dieser Person. <c>null</c>, wenn nichts passt.
    /// </summary>
    public Task<AppointmentDto?> TryBookOpenAsync(Guid customerId, IEnumerable<DateOnly> days, IReadOnlyList<Guid> treatments,
        Func<AvailableSlot, bool> fits, Guid? employeeId, CancellationToken ct) =>
        TryBookSlotAsync(customerId, days, treatments, fits, employeeId, null, ct);

    /// <summary>
    /// Wie <see cref="BookAsync"/>, aber erst <paramref name="notice"/> vor Beginn gebucht (kurzfristiger Termin).
    /// </summary>
    public async Task<AppointmentDto> BookShortNoticeAsync(Guid customerId, IEnumerable<DateOnly> days, IReadOnlyList<Guid> treatments,
        Func<AvailableSlot, bool> fits, TimeSpan notice, CancellationToken ct)
    {
        var appointment = await TryBookSlotAsync(customerId, days, treatments, fits, null, notice, ct)
            ?? throw new InvalidOperationException("Keine freie Zeit für den Termin.");
        await SettleAsync([appointment], ct);
        return appointment;
    }

    private async Task<AppointmentDto?> TryBookSlotAsync(Guid customerId, IEnumerable<DateOnly> days, IReadOnlyList<Guid> treatments,
        Func<AvailableSlot, bool> fits, Guid? employeeId, TimeSpan? notice, CancellationToken ct)
    {
        foreach (var date in days)
        {
            // Wie bei der gemeinsamen Buchung: einmal je Tag für alle Behandlungen.
            var loaded = await Booking.LoadContextsAsync(Location.Id, treatments, date, ct);
            foreach (var treatment in treatments)
            {
                if (loaded.GetValueOrDefault(treatment) is not { } planning)
                {
                    continue;
                }

                // Der Planer lädt die Personen ohne feste Reihenfolge: bei gleicher Zeit nach Name, damit beide Wege des Einspielens gleich wählen.
                var names = planning.Employees.ToDictionary(e => e.Id, e => e.DisplayName);
                foreach (var slot in new ResourcePlanner(planning).FreeSlots(date, SlotStep, employeeId).Where(fits)
                    .OrderBy(s => s.Start).ThenBy(s => names[s.EmployeeId], StringComparer.Ordinal))
                {
                    var bookedAt = notice is { } ahead ? slot.Start - ahead : slot.Start.AddDays(-2);
                    bookedAt = slot.Start > Now && (notice is null || bookedAt > Now) ? Now : bookedAt;
                    var request = new AppointmentRequest(Location.Id, treatment, customerId, slot.Start, slot.EmployeeId, slot.RoomId,
                        slot.EquipmentId, null);
                    if (await AtAsync(bookedAt, () => Booking.BookAsync(request, ct), ct) is BookingOutcome.Success booked)
                    {
                        return booked.Appointment;
                    }
                }
            }
        }

        return null;
    }

    /// <summary>Die freien Zeiten eines Tages für eine Behandlung.</summary>
    public async Task<IReadOnlyList<AvailableSlot>> FreeSlotsAsync(Guid treatmentId, DateOnly date, CancellationToken ct) =>
        await Booking.LoadContextAsync(Location.Id, treatmentId, date, null, ct) is { } planning
            ? [.. new ResourcePlanner(planning).FreeSlots(date, SlotStep, null)]
            : [];

    /// <summary>Die abgeschlossenen Termine auf eine Rechnung der buchenden Person, jetzt mit Karte bezahlt.</summary>
    public async Task CheckoutAsync(Guid customerId, IReadOnlyList<Guid> appointmentIds, CancellationToken ct)
    {
        var bill = await CreateBillAsync(customerId, appointmentIds, ct);
        await PayAsync(bill.Id, new CheckoutRequest(null, [Card(bill.Open)]), ct);
    }

    /// <summary>Neue Rechnung an der Kasse WIEN-1. Belege und Rechnungen der Fälle tragen immer die Zeit des Einspielens.</summary>
    public async Task<BillDto> CreateBillAsync(Guid customerId, IReadOnlyList<Guid> appointmentIds, CancellationToken ct)
    {
        Clock.Now = Now;
        return Require(await Pos.CreateBillAsync(new BillInput(await RegisterIdAsync(ct), customerId, appointmentIds), ct));
    }

    /// <summary>Kassiert an der Rezeption. Eine offene Online-Zahlungsseite (<c>CloseOnlineDeposit</c>) gibt es hier nie.</summary>
    public async Task<ReceiptDto> PayAsync(Guid billId, CheckoutRequest request, CancellationToken ct)
    {
        Clock.Now = Now;
        var receipt = Require(await Pos.CheckoutAsync(billId, request, ReceptionUserId, ct));
        // Im Betrieb bucht die Queue den Lagerabgang zum Beleg.
        await Stock.BookReceiptAsync(receipt.Id, ct);
        return receipt;
    }

    public static PaymentInput Card(decimal amount) => new(PaymentMethod.Card, amount, null, "Terminal 480112");

    public Task<Guid> RegisterIdAsync(CancellationToken ct) =>
        Db.CashRegisters.AsNoTracking().Where(r => r.Code == RegisterCode).Select(r => r.Id).FirstAsync(ct);

    public static void Require(BookingOutcome outcome)
    {
        if (outcome is not (BookingOutcome.Success or BookingOutcome.GroupBooked or BookingOutcome.AreaVisitBooked))
        {
            throw new InvalidOperationException(outcome.ToString());
        }
    }

    public static T Require<T>(PosResult<T> result) => result.Value ?? throw new InvalidOperationException(result.Error?.ToString());

    /// <summary>Was zur Zeit des Einspielens schon läuft oder vorbei ist, wird eingecheckt bzw. abgeschlossen und das Material abgebucht.</summary>
    public async Task SettleAsync(IEnumerable<AppointmentDto> appointments, CancellationToken ct)
    {
        foreach (var appointment in appointments.Where(a => a.Start <= Now))
        {
            Require(await AtAsync(appointment.Start.AddMinutes(-5),
                () => Booking.ChangeStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, ct), ct));
            if (appointment.End <= Now)
            {
                Require(await AtAsync(appointment.End, () => Booking.ChangeStatusAsync(appointment.Id, AppointmentStatus.Completed, ct), ct));
                Clock.Now = Now;
                await Stock.ReconcileAppointmentAsync(appointment.Id, ct);
            }
        }
    }
}
