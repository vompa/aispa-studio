using System.Collections.Concurrent;
using System.Globalization;
using AispaStudio.Api.Data;
using AispaStudio.Api.Demo;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.Online;
using AispaStudio.Api.Roster;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AispaStudio.Api.Tests;

/// <summary>Beispiel-Fälle des Beispiel-Spas (docs/testdaten.md): jeder ist vorhanden, und beim Einspielen wird keiner übersprungen.</summary>
public sealed class DemoCasesTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Gast_ohne_Namen_steht_in_allen_fuenf_Faellen_in_den_Beispieldaten()
    {
        var seeded = await SeedAsync(TimeProvider.System.GetUtcNow(), new DemoDataOptions { WeeksBack = 2, WeeksAhead = 1 });
        await using var host = seeded.Host;

        var missing = await MissingCasesAsync(seeded);

        Assert.True(missing.Count == 0, "Fehlende Beispiel-Fälle: " + string.Join("; ", missing));
    }

    [Fact]
    public async Task Kundenfaelle_stehen_in_den_Beispieldaten()
    {
        var seeded = await SeedAsync(TimeProvider.System.GetUtcNow(), new DemoDataOptions { WeeksBack = 2, WeeksAhead = 1 });
        await using var host = seeded.Host;

        var missing = await MissingCustomerCasesAsync(seeded);

        Assert.True(missing.Count == 0, "Fehlende Beispiel-Fälle: " + string.Join("; ", missing));
    }

    [Fact]
    public async Task Kalenderfaelle_stehen_in_den_Beispieldaten()
    {
        var seeded = await SeedAsync(TimeProvider.System.GetUtcNow(), new DemoDataOptions { WeeksBack = 2, WeeksAhead = 1 });
        await using var host = seeded.Host;

        var missing = await MissingCalendarCasesAsync(seeded);

        Assert.True(missing.Count == 0, "Fehlende Beispiel-Fälle: " + string.Join("; ", missing));
    }

    [Fact]
    public async Task Personalfaelle_stehen_in_den_Beispieldaten()
    {
        var seeded = await SeedAsync(TimeProvider.System.GetUtcNow(), new DemoDataOptions { WeeksBack = 2, WeeksAhead = 1 });
        await using var host = seeded.Host;

        var missing = await MissingStaffCasesAsync(seeded);

        Assert.True(missing.Count == 0, "Fehlende Beispiel-Fälle: " + string.Join("; ", missing));
    }

    [Theory]
    [InlineData("Sonntag", "2026-10-18T10:00:00Z", 2)]
    [InlineData("Mittwoch", "2026-10-21T10:00:00Z", 2)]
    [InlineData("spät abends", "2026-10-22T21:30:00Z", 2)]
    [InlineData("Monatserster", "2026-12-01T06:00:00Z", 2)]
    [InlineData("eine Woche Verlauf", "2026-10-22T10:00:00Z", 1)]
    public async Task Kein_Beispiel_Fall_wird_uebersprungen(string situation, string at, int weeksBack)
    {
        var now = DateTimeOffset.Parse(at, CultureInfo.InvariantCulture);
        var seeded = await SeedAsync(now, new DemoDataOptions { WeeksBack = weeksBack, WeeksAhead = 1 });
        await using var host = seeded.Host;

        Assert.True(seeded.Warnings.Count == 0, $"{situation}: {string.Join("; ", seeded.Warnings)}");
        List<string> missing =
        [
            .. await MissingCasesAsync(seeded), .. await MissingCustomerCasesAsync(seeded), .. await MissingCalendarCasesAsync(seeded),
            .. await MissingStaffCasesAsync(seeded),
        ];
        Assert.True(missing.Count == 0, $"{situation}, fehlende Beispiel-Fälle: {string.Join("; ", missing)}");

        // Offene Termine liegen nicht in der Vergangenheit und keiner liegt hinter dem eingespielten Zeitraum (sonst gälten die Daten länger als frisch).
        await using var scope = Open(seeded);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var appointments = await db.Appointments.AsNoTracking().Where(a => a.Customer.Note!.StartsWith("Beispiel-Fall:")).ToListAsync(Ct);
        Assert.All(appointments.Where(a => a.Status == AppointmentStatus.Booked), a => Assert.True(a.End > now, $"{situation}: gebucht, aber vorbei: {a.Start:O}"));
        Assert.All(appointments, a => Assert.True(a.Start < now.AddDays(8), $"{situation}: nach dem Zeitraum: {a.Start:O}"));
    }

    private sealed record Seeded(WebApplicationFactory<Program> Host, Guid TenantId, DateTimeOffset Now, IReadOnlyCollection<string> Warnings);

    private async Task<Seeded> SeedAsync(DateTimeOffset now, DemoDataOptions options)
    {
        var connection = await fixture.CreateDatabaseAsync(Ct);
        var host = fixture.Factory.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:aispadb", connection));
        var logger = new CaseLogger();
        var tenantId = await DemoSeeder.SeedAsync(host.Services, now, options, logger, Ct);
        return new Seeded(host, tenantId, now, logger.Warnings);
    }

    private static AsyncServiceScope Open(Seeded seeded)
    {
        var scope = seeded.Host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(seeded.TenantId);
        return scope;
    }

    private static async Task<List<string>> MissingCasesAsync(Seeded seeded)
    {
        await using var scope = Open(seeded);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var customers = await db.Customers.AsNoTracking().Where(c => c.Note!.StartsWith("Beispiel-Fall:")).ToListAsync(Ct);
        var appointments = await db.Appointments.AsNoTracking().Include(a => a.Customer).ToListAsync(Ct);
        var visits = await db.AreaVisits.AsNoTracking().ToListAsync(Ct);
        var rooms = await db.Rooms.AsNoTracking().ToDictionaryAsync(r => r.Id, Ct);
        var receipts = await db.Receipts.AsNoTracking().Include(r => r.Lines).Where(r => r.Kind == ReceiptKind.Sale).ToListAsync(Ct);

        // Die Termine der Gruppe, die der Kunde mit diesem Nachnamen gebucht hat; leer, wenn es ihn nicht gibt.
        List<Appointment> Group(string lastName)
        {
            var booker = customers.SingleOrDefault(c => c.LastName == lastName);
            var groupId = appointments.FirstOrDefault(a => a.CustomerId == booker?.Id)?.GroupId;
            return groupId is null ? [] : [.. appointments.Where(a => a.GroupId == groupId)];
        }

        static bool NamedAndUnnamed(List<Appointment> group) =>
            group.Count == 2 && group.Count(a => a.PlaceholderGuest is null) == 1 && group.Select(a => a.CustomerId).Distinct().Count() == 1;

        var missing = new List<string>();
        var today = Group("Ohnename-Heute");
        if (!NamedAndUnnamed(today) || today.Any(a => a.Start < seeded.Now.AddHours(-24) || a.Status == AppointmentStatus.Cancelled))
        {
            missing.Add("Gruppe heute mit Gast ohne Namen");
        }

        var sauna = Group("Ohnename-Sauna");
        if (sauna is not [{ PlaceholderGuest: null, Status: AppointmentStatus.Booked } guest] || guest.Start <= seeded.Now
            || !visits.Any(v => v.GroupId == guest.GroupId && v.PlaceholderGuest != null))
        {
            missing.Add("künftig, zweiter Gast nur Sauna");
        }

        var paid = Group("Ohnename-Kassiert");
        if (!NamedAndUnnamed(paid) || paid.Any(a => a.End >= seeded.Now || a.Status != AppointmentStatus.Completed
            || !receipts.Any(r => r.Lines.Any(l => l.AppointmentId == a.Id))))
        {
            missing.Add("vergangen, abgeschlossen und kassiert");
        }

        var pair = Group("Ohnename-Paar");
        if (!NamedAndUnnamed(pair) || pair[0].Start <= seeded.Now || pair[0].Start != pair[1].Start || pair[0].RoomId != pair[1].RoomId || rooms[pair[0].RoomId].Places < 2)
        {
            missing.Add("Paar im Paarraum mit einem Gast ohne Namen");
        }

        var assigned = Group("Ohnename-Benannt");
        if (assigned.Count != 2 || assigned.Any(a => a.PlaceholderGuest != null) || assigned.Select(a => a.Customer.LastName).Order(StringComparer.Ordinal)
            .SequenceEqual(["Nachgetragen", "Ohnename-Benannt"]) is false)
        {
            missing.Add("Name nachträglich zugeordnet");
        }

        return missing;
    }

    private static async Task<List<string>> MissingCustomerCasesAsync(Seeded seeded)
    {
        await using var scope = Open(seeded);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var customers = await db.Customers.AsNoTracking().ToListAsync(Ct);
        var cases = customers.Where(c => c.Note?.StartsWith("Beispiel-Fall:", StringComparison.Ordinal) == true).ToList();
        var appointments = await db.Appointments.AsNoTracking().ToListAsync(Ct);
        var flags = await db.CustomerFlags.AsNoTracking().Where(f => f.RemovedAt == null).ToListAsync(Ct);
        var today = LocalTime.LocalDate(seeded.Now, LocalTime.Zone("Europe/Vienna"));

        var missing = new List<string>();
        void Expect(string name, bool present)
        {
            if (!present)
            {
                missing.Add(name);
            }
        }

        Customer? Named(string firstName, string lastName) => cases.SingleOrDefault(c => c.FirstName == firstName && c.LastName == lastName);
        bool Flagged(string firstName, string lastName, CustomerFlagKind kind) =>
            Named(firstName, lastName) is { } customer && flags.Any(f => f.CustomerId == customer.Id && f.Kind == kind
                && (kind != CustomerFlagKind.DoNotBook || f.Reason != null) && (kind == CustomerFlagKind.NotWithMe) == (f.EmployeeId != null));

        Expect("nur Vorname", Named("Ronja-Nurvorname", "") is not null);
        Expect("nur Nachname", Named("", "Nurnachname") is not null);
        Expect("ohne Telefon", Named("Tanja", "Ohnetelefon") is { Phone: null, Email: not null });
        Expect("ohne Mail und Telefon mit künftigem Termin", Named("Konrad", "Ohnekontakt") is { Phone: null, Email: null } silent
            && appointments.Any(a => a.CustomerId == silent.Id && a.Status == AppointmentStatus.Booked && a.Start > seeded.Now));

        var matches = await scope.ServiceProvider.GetRequiredService<CustomerMatcher>()
            .MatchAsync(new CustomerMatchRequest(null, null, null, "Dora", "Doppelt"), Ct);
        Expect("mögliche Dublette", cases.Count(c => c.LastName == "Doppelt") == 2 && matches.Everyone.Count == 2);

        Expect("minderjährig, 15 Jahre", Named("Mia", "Minderjährig") is { BirthDate: { } birth }
            && birth <= today.AddYears(-15) && birth > today.AddYears(-16));

        var anonymized = customers.Where(c => c.DeletedAt != null).ToList();
        Expect("anonymisiert mit vergangenem Termin", anonymized is [{ FirstName: "Gelöschter", LastName: "Gast" } gone]
            && appointments.Any(a => a.CustomerId == gone.Id && a.Status == AppointmentStatus.Completed && a.End < seeded.Now)
            && !appointments.Any(a => a.CustomerId == gone.Id && a.Status != AppointmentStatus.Cancelled && a.End > seeded.Now));

        Expect("„Nicht mehr buchen“", Flagged("Boris", "Nichtbuchen", CustomerFlagKind.DoNotBook));
        Expect("„Braucht mehr Zeit“", Flagged("Zita", "Mehrzeit", CustomerFlagKind.MoreTime));
        Expect("„Leitung informieren“", Flagged("Ingo", "Leitungsinfo", CustomerFlagKind.InformManagement));
        Expect("„Nicht bei mir“", Flagged("Nils", "Nichtbeimir", CustomerFlagKind.NotWithMe));
        Expect("abweichender Rechnungsempfänger",
            Named("Rita", "Firmenrechnung") is { BillingName: not null, BillingAddress: not null, BillingVatId: not null });

        return missing;
    }

    private static async Task<List<string>> MissingCalendarCasesAsync(Seeded seeded)
    {
        await using var scope = Open(seeded);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var online = scope.ServiceProvider.GetRequiredService<OnlineDbContext>();
        var customers = await db.Customers.AsNoTracking().Where(c => c.Note!.StartsWith("Beispiel-Fall:")).ToListAsync(Ct);
        var appointments = await db.Appointments.AsNoTracking().ToListAsync(Ct);
        var visits = await db.AreaVisits.AsNoTracking().ToListAsync(Ct);
        var mails = await db.InboundMails.AsNoTracking().ToListAsync(Ct);
        var waiting = await online.WaitlistEntries.AsNoTracking().ToListAsync(Ct);
        var vienna = await db.Locations.AsNoTracking().Include(l => l.OpeningHours).SingleAsync(l => l.Name.StartsWith("Wien"), Ct);
        var zone = LocalTime.Zone(vienna.TimeZone);
        var today = LocalTime.LocalDate(seeded.Now, zone);

        var missing = new List<string>();
        void Expect(string name, bool present)
        {
            if (!present)
            {
                missing.Add(name);
            }
        }

        List<Appointment> Of(string lastName) =>
            customers.SingleOrDefault(c => c.LastName == lastName) is { } customer ? [.. appointments.Where(a => a.CustomerId == customer.Id)] : [];
        bool Waitlisted(string lastName, Func<WaitlistEntry, bool> matches) =>
            customers.SingleOrDefault(c => c.LastName == lastName) is { } customer && waiting.Any(w => w.CustomerId == customer.Id && matches(w));
        bool Upcoming(Appointment a) => a.Status == AppointmentStatus.Booked && a.Start > seeded.Now;

        var four = Of("Vierergruppe") is [{ GroupId: { } groupId }] ? appointments.Where(a => a.GroupId == groupId).ToList() : [];
        Expect("Gruppe mit vier Personen", four.Count == 4 && four.Select(a => a.CustomerId).Distinct().Count() == 4 && four.All(Upcoming));
        Expect("nur Sauna", customers.SingleOrDefault(c => c.LastName == "Nursauna") is { } bather
            && visits.Any(v => v.CustomerId == bather.Id && !v.IsCancelled) && Of("Nursauna").Count == 0);
        var series = Of("Serientermin");
        Expect("Terminserie", series.Count >= 2 && series.All(a => a.SeriesId is not null) && series.Select(a => a.SeriesId).Distinct().Count() == 1
            && series.Any(Upcoming));
        Expect("Reservierung offen", Of("Reserviert-Offen") is [{ HeldSince: not null } held] && Upcoming(held)
            && mails.Any(m => m.Id == held.HoldMailId && m.AppointmentId == held.Id));
        Expect("Reservierung bestätigt", Of("Reserviert-Bestätigt") is [{ HeldSince: null, HoldMailId: not null } confirmed] && Upcoming(confirmed)
            && mails.Any(m => m.Id == confirmed.HoldMailId && m.Status == InboundMailStatus.Booked));
        Expect("Reservierung freigegeben", Of("Reserviert-Freigegeben") is [{ Status: AppointmentStatus.Cancelled } released]
            && released.CancelReason == SystemCancelReasons.HoldReleased);
        Expect("verspätet", Of("Verspätet") is [{ LateMinutes: > 0 } late] && Upcoming(late));
        Expect("begonnen", Of("Begonnen") is [{ Status: AppointmentStatus.CheckedIn, StartedAt: not null, FinishedAt: null }]);
        Expect("fertig", Of("Fertig") is [{ Status: AppointmentStatus.Completed, StartedAt: not null, FinishedAt: not null }]);
        Expect("vom Spa abgesagt", Of("Spaabsage") is [{ Status: AppointmentStatus.Cancelled, CancelledByBusiness: true }]);
        Expect("Absage zurückgenommen", Of("Absagezurück") is [var restored] && Upcoming(restored));
        Expect("späte Absage", Of("Spätabsage") is [{ Status: AppointmentStatus.Cancelled, CancelledByBusiness: false } shortly]
            && shortly.UpdatedAt < shortly.Start && shortly.UpdatedAt > shortly.Start.AddHours(-24));
        Expect("Sperrzeit", await db.ResourceBookings.AnyAsync(b => b.AppointmentId == null && b.AreaVisitId == null
            && b.Reason!.StartsWith("Beispiel-Fall:"), Ct));
        Expect("Kalendernotizen", await db.CalendarNotes.CountAsync(n => n.Text.StartsWith("Beispiel-Fall:"), Ct) == 2);
        Expect("außerhalb der Öffnungszeiten", Of("Nachöffnung") is [var evening] && Upcoming(evening)
            && TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(evening.Start, zone).DateTime)
                >= vienna.OpeningHours.Where(h => h.Day == LocalTime.LocalDate(evening.Start, zone).DayOfWeek).Max(h => h.Closes));
        Expect("Warteliste gebucht", Waitlisted("Warteliste-Gebucht", w => w.Status == WaitlistStatus.Booked) && Of("Warteliste-Gebucht").Any(Upcoming));
        Expect("Warteliste storniert", Waitlisted("Warteliste-Storniert", w => w.Status == WaitlistStatus.Cancelled));
        Expect("Warteliste abgelaufen", Waitlisted("Warteliste-Abgelaufen", w => w.Status == WaitlistStatus.Waiting && w.Until < today));

        return missing;
    }

    private static async Task<List<string>> MissingStaffCasesAsync(Seeded seeded)
    {
        await using var scope = Open(seeded);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var employees = await db.Employees.AsNoTracking().ToListAsync(Ct);
        var roster = await db.RosterDays.AsNoTracking().Include(d => d.Entries).ToListAsync(Ct);
        var appointments = await db.Appointments.AsNoTracking().ToListAsync(Ct);
        var requests = await db.AbsenceRequests.AsNoTracking().ToListAsync(Ct);
        var zone = LocalTime.Zone("Europe/Vienna");
        var today = LocalTime.LocalDate(seeded.Now, zone);

        var missing = new List<string>();
        void Expect(string name, bool present)
        {
            if (!present)
            {
                missing.Add(name);
            }
        }

        Employee? Person(string name) => employees.SingleOrDefault(e => e.DisplayName == name);
        List<RosterDay> DaysOf(string name) => Person(name) is { } person ? [.. roster.Where(d => d.EmployeeId == person.Id)] : [];
        List<Appointment> AppointmentsOf(string name) => Person(name) is { } person ? [.. appointments.Where(a => a.EmployeeId == person.Id)] : [];

        Expect("geteilter Dienst", DaysOf("Petra Teildienst").Any(d => d.Date >= today && d.Entries.Count(e => e.Kind == RosterKind.Work) == 2));

        var asked = Person("Anna Antrag") is { } applicant ? requests.Where(r => r.EmployeeId == applicant.Id).ToList() : [];
        Expect("Antrag offen", asked.Count(r => r.State == AbsenceRequestState.Open) == 1);
        Expect("Antrag genehmigt und im Dienstplan", asked.SingleOrDefault(r => r.State == AbsenceRequestState.Approved) is { } approved
            && DaysOf("Anna Antrag").Any(d => d.Date == approved.From && d.Entries.Any(e => e.Kind == approved.Kind)));
        Expect("Antrag abgelehnt", asked.Count(r => r.State == AbsenceRequestState.Rejected) == 1);

        var sick = DaysOf("Kerstin Krankgemeldet").Where(d => d.Entries.Any(e => e.Kind == RosterKind.Sick)).ToList();
        Expect("krank mit Terminen am selben Tag", sick is [var day] && day.Date >= today && AppointmentsOf("Kerstin Krankgemeldet")
            .Any(a => a.Status == AppointmentStatus.Booked && a.Start > seeded.Now && LocalTime.LocalDate(a.Start, zone) == day.Date));

        Expect("ausgeschieden mit vergangenem Termin", Person("Emma Ehemalig") is { IsActive: false }
            && AppointmentsOf("Emma Ehemalig") is { Count: > 0 } former && former.All(a => a.End < seeded.Now));

        var email = DemoAccounts.Email("aushilfe.sommer");
        var userId = await db.Users.AsNoTracking().Where(u => u.Email == email).Select(u => u.Id).SingleOrDefaultAsync(Ct);
        Expect("abgelaufenes befristetes Konto",
            await db.StaffAccess.AnyAsync(a => a.UserId == userId && a.IsActive && a.ExpiresAt < seeded.Now, Ct));

        return missing;
    }

    /// <summary>Sammelt die Warnungen zu übersprungenen Beispiel-Fällen.</summary>
    private sealed class CaseLogger : ILogger
    {
        private readonly ConcurrentQueue<string> _warnings = new();

        public IReadOnlyCollection<string> Warnings => _warnings;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var message = formatter(state, exception);
            if (logLevel >= LogLevel.Warning && message.Contains("Beispiel-Fall", StringComparison.Ordinal))
            {
                _warnings.Enqueue($"{message} {exception?.Message}");
            }
            else if (message.Contains("Beispiel-Fälle", StringComparison.Ordinal))
            {
                TestContext.Current.SendDiagnosticMessage(message);
                TestContext.Current.TestOutputHelper?.WriteLine(message);
            }
        }
    }
}
