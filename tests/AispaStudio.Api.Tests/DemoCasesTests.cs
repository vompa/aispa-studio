using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.Demo;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.Online;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Roster;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.Stock;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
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

    [Fact]
    public async Task Kassafaelle_stehen_in_den_Beispieldaten()
    {
        var seeded = await SeedAsync(TimeProvider.System.GetUtcNow(), new DemoDataOptions { WeeksBack = 2, WeeksAhead = 1 });
        await using var host = seeded.Host;

        var missing = await MissingCashDeskCasesAsync(seeded);

        Assert.True(seeded.Warnings.Count == 0, string.Join("; ", seeded.Warnings));
        Assert.True(missing.Count == 0, "Fehlende Beispiel-Fälle: " + string.Join("; ", missing));
    }

    [Fact]
    public async Task Lager_und_Einkaufsfaelle_stehen_in_den_Beispieldaten()
    {
        var seeded = await SeedAsync(TimeProvider.System.GetUtcNow(), new DemoDataOptions { WeeksBack = 2, WeeksAhead = 1 });
        await using var host = seeded.Host;

        var missing = await MissingStockCasesAsync(seeded);

        Assert.True(seeded.Warnings.Count == 0, string.Join("; ", seeded.Warnings));
        Assert.True(missing.Count == 0, "Fehlende Beispiel-Fälle: " + string.Join("; ", missing));
    }

    [Fact]
    public async Task Online_Faelle_stehen_mit_der_Testzahlung_in_den_Beispieldaten()
    {
        var seeded = await SeedAsync(TimeProvider.System.GetUtcNow(), new DemoDataOptions { WeeksBack = 2, WeeksAhead = 1 });
        await using var host = seeded.Host;

        var missing = await MissingOnlineCasesAsync(seeded);

        Assert.True(seeded.Warnings.Count == 0, string.Join("; ", seeded.Warnings));
        Assert.True(missing.Count == 0, "Fehlende Beispiel-Fälle: " + string.Join("; ", missing));
    }

    [Fact]
    public async Task Ohne_Testzahlung_werden_alle_Online_Faelle_ausgelassen()
    {
        // „Stripe“ ist die Einstellung des echten Betriebs: ohne Zahlungskonto gibt es keinen Anbieter, und die Testzahlung fehlt.
        var seeded = await SeedAsync(TimeProvider.System.GetUtcNow(), new DemoDataOptions { WeeksBack = 1, WeeksAhead = 1 }, "Stripe");
        await using var host = seeded.Host;
        await using var scope = Open(seeded);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var online = scope.ServiceProvider.GetRequiredService<OnlineDbContext>();

        Assert.True(seeded.Warnings.Count == 0, string.Join("; ", seeded.Warnings));
        await AssertNoOnlineCasesAsync(db, online);
    }

    private static async Task AssertNoOnlineCasesAsync(AispaDbContext db, OnlineDbContext online)
    {
        Assert.Empty(await online.Deposits.AsNoTracking().ToListAsync(Ct));
        Assert.Empty(await online.CardGuarantees.AsNoTracking().ToListAsync(Ct));
        Assert.Empty(await online.Refunds.AsNoTracking().ToListAsync(Ct));
        Assert.False(await db.Customers.AnyAsync(c => c.LastName.StartsWith("Onlinegutschein-") || c.LastName.StartsWith("Treatwell-"), Ct));
    }

    [Fact]
    public async Task Mit_aktivem_echtem_Zahlungsanbieter_werden_alle_Online_Faelle_ausgelassen_und_nichts_an_ihn_gesendet()
    {
        // Die Testzahlung ist angeboten, mit einem Schlüssel des Servers gilt aber Stripe. Der Ersatz zählt nur, nichts geht ins Netz.
        var stripe = new CountingStripe();
        var seeded = await SeedAsync(TimeProvider.System.GetUtcNow(), new DemoDataOptions { WeeksBack = 1, WeeksAhead = 1 },
            configure: b => b.UseSetting("OnlineVouchers:Stripe:SecretKey", "sk_test_dummy")
                .ConfigureTestServices(s => s.AddHttpClient(StripePaymentProvider.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => stripe)));
        await using var host = seeded.Host;
        await using var scope = Open(seeded);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var online = scope.ServiceProvider.GetRequiredService<OnlineDbContext>();
        var active = await scope.ServiceProvider.GetRequiredService<PaymentAccounts>().ActiveProviderAsync(Ct);

        Assert.Equal(StripePaymentProvider.ProviderName, active?.Name);
        Assert.True(seeded.Warnings.Count == 0, string.Join("; ", seeded.Warnings));
        await AssertNoOnlineCasesAsync(db, online);
        Assert.Equal(0, stripe.Calls);
    }

    [Theory]
    [InlineData("Sonntag", "2026-10-18T10:00:00Z", 2)]
    [InlineData("Mittwoch", "2026-10-21T10:00:00Z", 2)]
    [InlineData("spät abends", "2026-10-22T21:30:00Z", 2)]
    [InlineData("Monatserster", "2026-12-01T06:00:00Z", 2)]
    [InlineData("eine Woche Verlauf", "2026-10-22T10:00:00Z", 1)]
    [InlineData("eine Woche, Sonntag", "2026-10-18T10:00:00Z", 1)]
    [InlineData("eine Woche, Montag früh", "2026-10-19T05:00:00Z", 1)]
    [InlineData("eine Woche, Freitag vor der Öffnung", "2026-12-11T02:00:00Z", 1)]
    public async Task Kein_Beispiel_Fall_wird_uebersprungen(string situation, string at, int weeksBack)
    {
        var now = DateTimeOffset.Parse(at, CultureInfo.InvariantCulture);
        var seeded = await SeedAsync(now, new DemoDataOptions { WeeksBack = weeksBack, WeeksAhead = 1 });
        await using var host = seeded.Host;

        Assert.True(seeded.Warnings.Count == 0, $"{situation}: {string.Join("; ", seeded.Warnings)}");
        List<string> missing =
        [
            .. await MissingCasesAsync(seeded), .. await MissingCustomerCasesAsync(seeded), .. await MissingCalendarCasesAsync(seeded),
            .. await MissingStaffCasesAsync(seeded), .. await MissingCashDeskCasesAsync(seeded), .. await MissingStockCasesAsync(seeded),
            .. await MissingOnlineCasesAsync(seeded),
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

    private async Task<Seeded> SeedAsync(DateTimeOffset now, DemoDataOptions options, string paymentProvider = "Test",
        Action<IWebHostBuilder>? configure = null)
    {
        var connection = await fixture.CreateDatabaseAsync(Ct);
        var host = fixture.Factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:aispadb", connection).UseSetting("OnlineVouchers:PaymentProvider", paymentProvider);
            configure?.Invoke(b);
        });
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

    private static async Task<List<string>> MissingCashDeskCasesAsync(Seeded seeded)
    {
        await using var scope = Open(seeded);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var customers = await db.Customers.AsNoTracking().Where(c => c.Note!.StartsWith("Beispiel-Fall:")).ToListAsync(Ct);
        var appointments = await db.Appointments.AsNoTracking().ToListAsync(Ct);
        // Je eine Abfrage: die Queue kassiert nach dem Einspielen schon Online-Gutscheine, geteilte Abfragen passten dann nicht zusammen.
        var bills = await db.Bills.AsNoTracking().Include(b => b.Lines).AsSingleQuery().ToListAsync(Ct);
        var receipts = await db.Receipts.AsNoTracking().Include(r => r.Lines).Include(r => r.Payments).AsSingleQuery().ToListAsync(Ct);
        var vouchers = await db.Vouchers.AsNoTracking().ToListAsync(Ct);
        var deposits = await db.AppointmentDeposits.AsNoTracking().ToListAsync(Ct);
        var recipients = await db.ReceiptRecipients.AsNoTracking().ToListAsync(Ct);
        var cashPercent = await db.Tenants.AsNoTracking().Where(t => t.Id == seeded.TenantId).Select(t => t.CashDiscountPercent).SingleAsync(Ct);
        var zone = LocalTime.Zone("Europe/Vienna");
        var today = LocalTime.LocalDate(seeded.Now, zone);
        var voided = receipts.Where(r => r.VoidsReceiptId != null).ToDictionary(r => r.VoidsReceiptId!.Value);

        var missing = new List<string>();
        void Expect(string name, bool present)
        {
            if (!present)
            {
                missing.Add(name);
            }
        }

        Customer? Guest(string lastName) => customers.SingleOrDefault(c => c.LastName == lastName);
        List<Receipt> Of(string lastName) =>
            Guest(lastName) is { } guest ? [.. receipts.Where(r => r.CustomerId == guest.Id).OrderBy(r => r.Number)] : [];
        List<Receipt> Sales(string lastName) => [.. Of(lastName).Where(r => r.Kind == ReceiptKind.Sale)];
        List<Bill> BillsOf(string lastName) => Guest(lastName) is { } guest ? [.. bills.Where(b => b.CustomerId == guest.Id)] : [];
        List<Voucher> VouchersOf(string lastName)
        {
            var sold = Of(lastName).Select(r => r.Id).ToHashSet();
            return [.. vouchers.Where(v => sold.Contains(v.SoldOnReceiptId))];
        }

        List<AppointmentDeposit> DepositsOf(string lastName)
        {
            var paid = Of(lastName).Select(r => r.Id).ToHashSet();
            return [.. deposits.Where(d => paid.Contains(d.ReceiptId))];
        }

        bool Line(Receipt receipt, string text) => receipt.Lines.Any(l => l.Description.Contains(text, StringComparison.Ordinal));
        bool Note(Receipt receipt, string text) => receipt.Lines.Any(l => l.DiscountNote?.Contains(text, StringComparison.Ordinal) == true);
        bool PaidByVoucher(Receipt receipt) => receipt.Payments.Any(p => p.Method == PaymentMethod.Voucher);
        Appointment? AppointmentOf(AppointmentDeposit deposit) => appointments.SingleOrDefault(a => a.Id == deposit.AppointmentId);

        Expect("Trinkgeld", Sales("Trinkgeld") is [{ Tip: > 0 }]);
        Expect("Teilzahlung", BillsOf("Teilzahlung") is [{ Status: BillStatus.Open } part] && part.Lines.Count == 2
            && part.Lines.Count(l => l.PaidAmount == l.Amount) == 1 && part.Lines.Count(l => l.PaidAmount == 0) == 1);
        Expect("offene Rechnung", BillsOf("Offenerechnung") is [{ Status: BillStatus.Open, Lines.Count: > 0 } unpaid]
            && unpaid.Lines.All(l => l.PaidAmount == 0) && Of("Offenerechnung").Count == 0);
        Expect("mehrere Termine auf einer Rechnung", Sales("Sammelrechnung") is [var both]
            && both.Lines.Count(l => l.AppointmentId != null) == 2);
        Expect("freie Zeile", Sales("Freiezeile") is [var free] && Line(free, "Leihbademantel"));
        Expect("Steuersatz 10 %", Sales("Zehnprozent") is [var reduced] && reduced.Lines.Any(l => l.TaxPercent == 10m));
        Expect("Paket teilweise verbraucht", VouchersOf("Paket-Angebrochen") is [{ Units: 5, UnitsLeft: 4, Status: VoucherStatus.Active }]);
        Expect("Paket ganz verbraucht", VouchersOf("Paket-Aufgebraucht") is [{ Units: 2, UnitsLeft: 0, Status: VoucherStatus.Redeemed }]);
        Expect("Gutschein mit Restwert", VouchersOf("Gutschein-Restwert") is [{ Status: VoucherStatus.Active } rest]
            && rest.Balance > 0 && rest.Balance < rest.InitialValue
            && Sales("Gutschein-Restwert").Any(r => PaidByVoucher(r) && r.Payments.Any(p => p.Method == PaymentMethod.Card)));
        Expect("Gutschein höher als Rechnung", VouchersOf("Gutschein-Höher") is [{ Status: VoucherStatus.Active, Balance: > 0 }]
            && Sales("Gutschein-Höher").Any(r => r.Payments is [{ Method: PaymentMethod.Voucher }]));
        Expect("Storno Gutscheinverkauf", VouchersOf("Storno-Gutscheinverkauf") is [{ Status: VoucherStatus.Voided }]
            && Sales("Storno-Gutscheinverkauf") is [var soldVoucher] && voided.ContainsKey(soldVoucher.Id));
        Expect("Storno Einlösung", VouchersOf("Storno-Einlösung") is [{ Status: VoucherStatus.Active } back]
            && back.Balance == back.InitialValue && Sales("Storno-Einlösung").Any(r => PaidByVoucher(r) && voided.ContainsKey(r.Id)));
        Expect("Storno Produktverkauf", Sales("Storno-Produkt") is [var product] && voided.ContainsKey(product.Id));
        Expect("Storno durch die Rezeption", Sales("Storno-Rezeption") is [var wrong, var corrected]
            && voided.TryGetValue(wrong.Id, out var own) && own.CreatedByUserId == wrong.CreatedByUserId && !voided.ContainsKey(corrected.Id));
        Expect("Rabatt mit PIN", BillsOf("Pinrabatt") is [{ Status: BillStatus.Settled } approved]
            && approved.Lines.Any(l => l.DiscountApprovedByUserId != null && l.Discount * 100 > 20 * l.UnitPrice * l.Quantity));
        Expect("Barzahlungsrabatt, danach wieder aus", Sales("Barzahlerin") is [var cash] && Line(cash, "Barzahlungsrabatt") && cashPercent == 0);
        Expect("Kurzfrist-Aktion", Sales("Kurzentschlossen") is [var spontaneous] && Note(spontaneous, DemoPromotions.LastMinuteName));
        Expect("Rechnung an eine Firma", Sales("Firmenbeleg") is [var company] && recipients.Any(r => r.ReceiptId == company.Id));
        Expect("Anzahlung abgezogen", DepositsOf("Anzahlung-Verrechnet") is [{ SettledOnReceiptId: not null, VoidedAt: null }]);
        Expect("Anzahlung zurückgegeben", DepositsOf("Anzahlung-Retour") is [{ VoidedAt: not null } returned] && voided.ContainsKey(returned.ReceiptId)
            && BillsOf("Anzahlung-Retour") is [{ Status: BillStatus.Settled }]);
        Expect("Nullbeleg", receipts.Any(r => r.Kind == ReceiptKind.Null && r.IssuedAt > seeded.Now.AddSeconds(-1)));
        Expect("Ersatzbeleg", Sales("Ersatzbeleg") is [{ SubstituteNumber: not null } substitute] && substitute.SubstituteIssuedAt < substitute.IssuedAt);

        Expect("Gast ohne Namen, Anzahlung, Gast sagt ab", DepositsOf("Anzahlung-Gastabsage") is [{ VoidedAt: null, SettledOnReceiptId: null } kept]
            && AppointmentOf(kept) is { PlaceholderGuest: not null, Status: AppointmentStatus.Cancelled, CancelledByBusiness: false });
        Expect("Gast ohne Namen, Anzahlung, Spa sagt ab", DepositsOf("Anzahlung-Spaabsage") is [{ VoidedAt: not null } refunded]
            && AppointmentOf(refunded) is { PlaceholderGuest: not null, Status: AppointmentStatus.Cancelled, CancelledByBusiness: true });
        Expect("nachgetragener Gast, Gutschein, Storno",
            Sales("Nachgetragen-Storno") is [var redeemed] && PaidByVoucher(redeemed) && voided.ContainsKey(redeemed.Id));
        Expect("Kundenrabatt, Aktion und Gutschein", Sales("Dreifachrabatt")
            .Any(r => Note(r, "Kundenrabatt") && Note(r, DemoPromotions.RunningName) && PaidByVoucher(r)));
        Expect("Anzahlung und Behandlungsgutschein über den vollen Preis", DepositsOf("Anzahlung-Gutschein") is [{ VoidedAt: not null }]
            && VouchersOf("Anzahlung-Gutschein") is [{ Status: VoucherStatus.Redeemed, Kind: VoucherKind.SinglePurpose }]);
        var midnight = LocalTime.ToUtc(today, TimeOnly.MinValue, zone);
        Expect("Storno eines Belegs von gestern", receipts.Any(r => r.Kind == ReceiptKind.Void && r.IssuedAt >= midnight
            && r.VoidReason!.StartsWith("Beispiel-Fall:", StringComparison.Ordinal)
            && receipts.Single(o => o.Id == r.VoidsReceiptId).IssuedAt < midnight));

        Expect("abgelaufener Gutschein", VouchersOf("Gutschein-Abgelaufen") is [{ Status: VoucherStatus.Active } old] && old.ValidUntil < today);
        Expect("bald ablaufender Gutschein", VouchersOf("Gutschein-Baldablauf") is [{ Status: VoucherStatus.Active } soon]
            && soon.ValidUntil >= today && soon.ValidUntil <= today.AddDays(30));

        return missing;
    }

    private static async Task<List<string>> MissingStockCasesAsync(Seeded seeded)
    {
        await using var scope = Open(seeded);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var items = await db.StockItems.AsNoTracking().Where(i => i.Name.StartsWith("Beispiel: ")).ToListAsync(Ct);
        var movements = await db.StockMovements.AsNoTracking().ToListAsync(Ct);
        var places = await db.StoragePlaces.AsNoTracking().ToDictionaryAsync(p => p.Id, Ct);
        var sessions = await db.StockCountSessions.AsNoTracking().Include(s => s.Lines).ToListAsync(Ct);
        var orders = await db.PurchaseOrders.AsNoTracking().Include(o => o.Lines).Where(o => o.Note!.StartsWith("Beispiel-Fall:")).ToListAsync(Ct);
        var vienna = await db.Locations.AsNoTracking().SingleAsync(l => l.Name.StartsWith("Wien"), Ct);
        var today = LocalTime.LocalDate(seeded.Now, LocalTime.Zone(vienna.TimeZone));

        var missing = new List<string>();
        void Expect(string name, bool present)
        {
            if (!present)
            {
                missing.Add(name);
            }
        }

        StockItem? Item(string name) => items.SingleOrDefault(i => i.Name == $"Beispiel: {name}");
        List<StockMovement> Of(string name) => Item(name) is { } item ? [.. movements.Where(m => m.ItemId == item.Id)] : [];
        bool Counted(string name, StockCountSessionStatus status) => Item(name) is { } item
            && sessions.Any(s => s.Status == status && s.LocationId == vienna.Id && places[s.StoragePlaceId].Kind != StoragePlaceKind.Main
                && s.Lines.Any(l => l.ItemId == item.Id));
        bool Ordered(string name, PurchaseOrderStatus status, Func<PurchaseOrderLine, bool> matches) => Item(name) is { } item
            && orders.SingleOrDefault(o => o.Lines.Any(l => l.ItemId == item.Id)) is { } order && order.Status == status
            && matches(order.Lines.Single(l => l.ItemId == item.Id));

        Expect("Inventur mit Differenz", Of("Massagekerze").Any(m => m.Kind == StockMovementKind.Count && m.Quantity == -3));
        Expect("Zählung offen", Counted("Teelicht", StockCountSessionStatus.Open));
        Expect("Zählung eingereicht", Counted("Duftsäckchen", StockCountSessionStatus.Submitted));
        Expect("Zählung verworfen", Counted("Badekugel", StockCountSessionStatus.Discarded));
        Expect("Abschreibung wegen Bruch", Of("Ölflakon")
            .Any(m => m.Kind == StockMovementKind.Correction && m.Quantity < 0 && m.Reason!.Contains("Bruch", StringComparison.Ordinal)));
        var moved = Of("Kräuterstempel").Where(m => m.Kind == StockMovementKind.Transfer).ToList();
        Expect("Umlagerung zwischen Lagerorten", moved.Any(m => m.TargetStoragePlaceId != null && m.LocationId == vienna.Id));
        Expect("Umlagerung zwischen Standorten", moved.Any(m => m.LocationId != vienna.Id && m.Quantity > 0));
        Expect("abgelaufene Charge", Of("Gesichtsmaske") is { Count: > 0 } masks && masks.All(m => m.ExpiresOn < today) && masks.Sum(m => m.Quantity) > 0);
        var salt = Of("Peelingsalz");
        Expect("Fehlbestand", salt.Sum(m => m.Quantity) < 0 && salt.Any(m => m.Reason == StockService.ShortfallReason));
        Expect("Wareneingang mit anderem Einkaufspreis",
            Of("Badezusatz").Where(m => m.Kind == StockMovementKind.GoodsReceipt).Select(m => m.UnitCost).Distinct().Count() == 2
            && Item("Badezusatz")!.UnitCost is > 4m and < 5.2m);
        Expect("Bestellung als Entwurf", Ordered("Einwegslipper", PurchaseOrderStatus.Draft, l => l.Received == 0));
        Expect("Bestellung teilweise geliefert", Ordered("Waschhandschuh", PurchaseOrderStatus.PartiallyReceived, l => l.Received > 0 && l.Received < l.Quantity));
        Expect("Bestellung überliefert", Ordered("Haarband", PurchaseOrderStatus.Received, l => l.Received > l.Quantity));
        Expect("Bestellung storniert", Ordered("Zierkiesel", PurchaseOrderStatus.Cancelled, l => l.Received == 0));

        return missing;
    }

    private static async Task<List<string>> MissingOnlineCasesAsync(Seeded seeded)
    {
        await using var scope = Open(seeded);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var online = scope.ServiceProvider.GetRequiredService<OnlineDbContext>();
        var customers = await db.Customers.AsNoTracking().ToListAsync(Ct);
        var appointments = await db.Appointments.AsNoTracking().ToListAsync(Ct);
        var deposits = await online.Deposits.AsNoTracking().ToListAsync(Ct);
        var cards = await online.CardGuarantees.AsNoTracking().ToListAsync(Ct);
        var orders = await online.VoucherOrders.AsNoTracking().ToListAsync(Ct);
        var refunds = await online.Refunds.AsNoTracking().ToListAsync(Ct);
        var mails = await db.InboundMails.AsNoTracking().ToListAsync(Ct);

        var missing = new List<string>();
        void Expect(string name, bool present)
        {
            if (!present)
            {
                missing.Add(name);
            }
        }

        Customer? Guest(string lastName) =>
            customers.SingleOrDefault(c => c.LastName == lastName && c.Note?.StartsWith("Beispiel-Fall:", StringComparison.Ordinal) == true);
        DepositOrder? Deposit(string lastName) => Guest(lastName) is { } guest ? deposits.SingleOrDefault(d => d.CustomerId == guest.Id) : null;
        CardGuarantee? Card(string lastName) => Guest(lastName) is { } guest ? cards.SingleOrDefault(g => g.CustomerId == guest.Id) : null;
        VoucherOrder? Order(string lastName) => Guest(lastName) is { } guest ? orders.SingleOrDefault(o => o.CustomerId == guest.Id) : null;
        Appointment Of(Guid id) => appointments.Single(a => a.Id == id);
        bool Refunded(Guid sourceId) => refunds.Any(r => r.SourceId == sourceId && r.Status == OnlineRefundStatus.Refunded);

        // Offene und hängende Zustände dürfen die Hintergrundläufe nie auflösen: keine Freigabefrist, bezahlt vor mehr als zwei Tagen.
        Expect("Anzahlung angefragt", Deposit("Anzahlung-Offen") is { Status: OnlineDepositStatus.Pending, ReleaseAt: null } open
            && Of(open.AppointmentId).Status == AppointmentStatus.Booked);
        Expect("Anzahlung bezahlt", Deposit("Anzahlung-Bezahlt") is { Status: OnlineDepositStatus.Receipted, ReceiptId: not null } paid
            && Of(paid.AppointmentId).Status == AppointmentStatus.Booked);
        Expect("Anzahlung verfallen", Deposit("Anzahlung-Verfallen") is { Status: OnlineDepositStatus.Released } expired
            && Of(expired.AppointmentId) is { Status: AppointmentStatus.Cancelled, CancelReason: SystemCancelReasons.DepositUnpaid });
        Expect("Anzahlung erstattet", Deposit("Anzahlung-Erstattet") is { Status: OnlineDepositStatus.Refunded } returned && Refunded(returned.Id));
        Expect("Karte hinterlegt", Card("Karte-Hinterlegt") is { Status: CardGuaranteeStatus.Saved, ReleaseAt: null } saved
            && Of(saved.AppointmentId).Status == AppointmentStatus.Booked);
        Expect("Ausfallgebühr eingezogen", Card("Ausfallgebühr") is { Status: CardGuaranteeStatus.Charged, ReceiptId: not null } charged
            && Of(charged.AppointmentId).Status == AppointmentStatus.NoShow);

        Expect("Gutscheinbestellung offen", Order("Onlinegutschein-Offen") is { Status: VoucherOrderStatus.Pending });
        Expect("Gutscheinbestellung abgebrochen", Order("Onlinegutschein-Abgebrochen") is { Status: VoucherOrderStatus.Cancelled });
        Expect("Gutscheinbestellung bezahlt, nicht ausgestellt", Order("Onlinegutschein-Hängt") is { Status: VoucherOrderStatus.Paid, VoucherId: null } stuck
            && stuck.PaidAt < seeded.Now.AddDays(-2));
        Expect("Gutscheinbestellung erstattet", Order("Onlinegutschein-Erstattet") is { Status: VoucherOrderStatus.Refunded } back && Refunded(back.Id));

        Expect("Treatwell vorausbezahlt", Guest("Treatwell-Bezahlt") is { } prepaid && appointments.Any(a => a.CustomerId == prepaid.Id
            && a.Source == AppointmentSource.Treatwell && a.PlatformPayment == PlatformPayment.Prepaid && a.PrepaidAmount > 0));
        Expect("Treatwell mit offener Zuordnung", customers.SingleOrDefault(c => c.LastName == "Treatwell-Zuordnung" && c.AssignmentOpen) is { } provisional
            && appointments.Any(a => a.CustomerId == provisional.Id && a.Source == AppointmentSource.Treatwell));
        Expect("Treatwell mit Zeitkollision", Guest("Kollision-Belegt") is { } occupant && appointments.Any(a => a.CustomerId == occupant.Id)
            && mails.Any(m => m.MessageId == "<beispiel-fall-TW-BEISPIEL-3@treatwell.at>" && m.Status == InboundMailStatus.NeedsReview
                && m.AppointmentId == null
                && m.Note?.Contains("kollidiert mit", StringComparison.Ordinal) == true));

        return missing;
    }

    /// <summary>Steht statt Stripe: zählt jeden Aufruf und lehnt ihn ab.</summary>
    private sealed class CountingStripe : HttpMessageHandler
    {
        private int _calls;

        public int Calls => Volatile.Read(ref _calls);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _calls);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }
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
