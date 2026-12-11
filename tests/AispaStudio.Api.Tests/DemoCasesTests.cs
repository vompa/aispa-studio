using System.Collections.Concurrent;
using System.Globalization;
using AispaStudio.Api.Data;
using AispaStudio.Api.Demo;
using AispaStudio.Api.MailIntake;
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
        List<string> missing = [.. await MissingCasesAsync(seeded), .. await MissingCustomerCasesAsync(seeded)];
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
