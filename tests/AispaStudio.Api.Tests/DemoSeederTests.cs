using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.Demo;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.MailIntake.Assistant;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Roster;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.Stock;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;

namespace AispaStudio.Api.Tests;

public sealed class DemoSeederTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Testdatensatz_fuellt_Kalender_Kassa_und_Berichte_und_die_Testkonten_melden_sich_an()
    {
        // Mit der echten Uhr wie beim Start der API: Online-Gutscheine stellt die Queue danach zur echten Zeit aus.
        // Kürzer als in der Entwicklung, damit der Test schnell bleibt.
        var now = TimeProvider.System.GetUtcNow();
        var tenantId = await DemoSeeder.SeedAsync(fixture.Factory.Services, now, new DemoDataOptions { WeeksBack = 2, WeeksAhead = 1 },
            NullLogger.Instance, Ct);

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(tenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();

        // Vergangenheit erledigt oder abgesagt, Zukunft gebucht, an allen drei Standorten.
        var appointments = await db.Appointments.AsNoTracking().ToListAsync(Ct);
        Assert.Equal(3, appointments.Select(a => a.LocationId).Distinct().Count());
        Assert.Contains(appointments, a => a.Status == AppointmentStatus.Completed);
        Assert.Contains(appointments, a => a.Status == AppointmentStatus.Cancelled);
        Assert.All(appointments.Where(a => a.Status == AppointmentStatus.Booked), a => Assert.True(a.End > now));
        Assert.Contains(appointments, a => a.Status == AppointmentStatus.Booked && a.Start > now.AddDays(5));

        // Belegkette je Kasse lückenlos ab dem Startbeleg, Tagesabschlüsse vorhanden, Gutscheine verkauft.
        var receipts = await db.Receipts.AsNoTracking().ToListAsync(Ct);
        foreach (var register in receipts.GroupBy(r => r.RegisterId))
        {
            var numbers = register.OrderBy(r => r.Number).ToList();
            Assert.Equal(ReceiptKind.Start, numbers[0].Kind);
            Assert.Equal(Enumerable.Range(1, numbers.Count).Select(n => (long)n), numbers.Select(r => r.Number));
            var outOfOrder = numbers.Zip(numbers.Skip(1)).Where(p => p.First.IssuedAt > p.Second.IssuedAt)
                .Select(p => $"Nr. {p.First.Number} {p.First.Kind} {p.First.IssuedAt:O} vor Nr. {p.Second.Number} {p.Second.Kind} {p.Second.IssuedAt:O}").ToList();
            Assert.True(outOfOrder.Count == 0, "Belege nicht in zeitlicher Reihenfolge: " + string.Join("; ", outOfOrder));
        }

        Assert.True(receipts.Count(r => r.Kind == ReceiptKind.Sale) > 100);
        Assert.True(await db.DayClosings.CountAsync(Ct) >= 20);
        Assert.True(await db.Vouchers.AnyAsync(Ct));
        Assert.True(await db.AppointmentDeposits.AnyAsync(Ct), "Anzahlung in Graz fehlt");
        // Sieben bis acht aus dem Posteingang, dazu je drei Anfragen der Beispiel-Fälle „Reservierung“ und „Treatwell“.
        var fromCases = await db.InboundMails.AsNoTracking()
            .Select(m => m.MessageId != null && m.MessageId.StartsWith("<beispiel-fall-")).ToListAsync(Ct);
        Assert.Equal(6, fromCases.Count(c => c));
        Assert.InRange(fromCases.Count(c => !c), 7, 8);

        // Jede Rolle meldet sich ohne Passkey an; fremde Adressen nicht.
        using var anonymous = fixture.CreateClient();
        var accounts = await anonymous.GetFromJsonAsync<List<DevAccount>>("/api/auth/dev/accounts", TestSpa.Json, Ct);
        // 20 Konten des Teams und das abgelaufene aus den Beispiel-Fällen.
        Assert.Equal(21, accounts!.Count);
        Assert.Equal(Enum.GetValues<StaffRole>().Order(), accounts.Select(a => a.Role).Distinct().Order());
        var rejected = await anonymous.PostAsJsonAsync("/api/auth/dev/login", new DevLogin("jemand@example.at"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);

        using var owner = await SignInAsync(DemoAccounts.Email("inhaberin"));
        var me = await owner.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct);
        Assert.Equal(StaffRole.Owner, me!.Access!.Role);
        Assert.Equal(tenantId, me.Access.TenantId);

        var vienna = await db.Locations.AsNoTracking().FirstAsync(l => l.Name == "Wien Innere Stadt", Ct);
        var today = LocalTime.LocalDate(now, LocalTime.Zone(vienna.TimeZone));
        var report = await owner.GetFromJsonAsync<ManagementReportDto>(
            $"/api/reports/locations/{vienna.Id}/management?from={today.AddDays(-10):yyyy-MM-dd}&until={today.AddDays(-1):yyyy-MM-dd}", TestSpa.Json, Ct);
        Assert.True(report!.Kpis.Single(k => k.Key == "revenue").Value > 1000);
        Assert.True(report.Kpis.Single(k => k.Key == "appointments").Value > 30);

        // Lager: Verbrauch der Behandlungen und Verkäufe gebucht, nirgends negativ, in Graz ein Bestellvorschlag. Einzige Ausnahme ist das
        // Material des Beispiel-Falls „Fehlbestand“, das genau dafür im Minus steht.
        // Jeder Lagerartikel trägt einen gültigen, eindeutigen Code; die nächste Vergabe liefert keinen vorhandenen Code.
        var barcodes = await db.StockItems.AsNoTracking().Select(i => i.Barcode).ToListAsync(Ct);
        Assert.All(barcodes, code => Assert.True(StockCodes.IsValidCheckDigit(code), $"Ungültiger Lagercode: {code}"));
        Assert.Equal(barcodes.Count, barcodes.Distinct().Count());
        var allocator = scope.ServiceProvider.GetRequiredService<IStockCodeAllocator>();
        Assert.DoesNotContain(await allocator.NextAsync(StockCodeKind.Material, Ct), barcodes);
        Assert.DoesNotContain(await allocator.NextAsync(StockCodeKind.Sale, Ct), barcodes);

        // Kassa mit vielen Artikeln (T-347): 54 Waren in acht Warengruppen; Material und Verkäufe hängen nur an den Artikeln des Verlaufs, damit sich die Zahlen der übrigen Masken nicht verschieben.
        var articles = await db.Articles.AsNoTracking().ToListAsync(Ct);
        Assert.Equal(54, articles.Count(a => a.Category != null));
        Assert.Equal(8, articles.Select(a => a.Category).OfType<string>().Distinct().Count());
        var historyArticles = articles.Where(a => PosDemoData.HistoryArticles.Contains(a.Name)).Select(a => a.Id).ToList();
        Assert.Equal(PosDemoData.HistoryArticles.Length, historyArticles.Count);
        Assert.All(await db.StockItems.AsNoTracking().Where(i => i.ArticleId != null).Select(i => i.ArticleId!.Value).ToListAsync(Ct), id => Assert.Contains(id, historyArticles));
        Assert.All(await db.BillLines.AsNoTracking().Where(l => l.ArticleId != null).Select(l => l.ArticleId!.Value).Distinct().ToListAsync(Ct), id => Assert.Contains(id, historyArticles));

        var shortfall = await db.StockItems.AsNoTracking().Where(i => i.Name == "Beispiel: Peelingsalz").Select(i => i.Id).SingleAsync(Ct);
        var levels = await db.StockMovements.AsNoTracking().GroupBy(m => new { m.LocationId, m.ItemId })
            .Select(g => new { g.Key.ItemId, Quantity = g.Sum(m => m.Quantity) }).ToListAsync(Ct);
        Assert.All(levels.Where(l => l.ItemId != shortfall), l => Assert.True(l.Quantity >= 0));
        Assert.Contains(levels, l => l.ItemId == shortfall && l.Quantity < 0);

        // Lagerorte: je Standort Hauptlager und Verkaufsregal, je Behandlungsraum ein Schrank; auch am einzelnen Ort nirgends negativ,
        // der Verbrauch kommt zum Teil aus den Schränken.
        var placeLevels = await db.StockMovements.AsNoTracking().GroupBy(m => new { m.StoragePlaceId, m.ItemId })
            .Select(g => new { g.Key.StoragePlaceId, g.Key.ItemId, Quantity = g.Sum(m => m.Quantity) }).ToListAsync(Ct);
        foreach (var level in placeLevels.Where(l => l.ItemId != shortfall && l.Quantity < 0))
        {
            // Mit Namen, damit ein roter Lauf Artikel und Lagerort nennt: der Verbrauch hängt vom Startzeitpunkt ab (T-434).
            var item = await db.StockItems.AsNoTracking().Where(i => i.Id == level.ItemId).Select(i => i.Name).SingleAsync(Ct);
            var place = await db.StoragePlaces.AsNoTracking().Where(p => p.Id == level.StoragePlaceId).Select(p => p.Name).SingleAsync(Ct);
            Assert.Fail($"{item} im Lagerort {place}: {level.Quantity}");
        }

        foreach (var location in await db.Locations.AsNoTracking().ToListAsync(Ct))
        {
            var kinds = await db.StoragePlaces.AsNoTracking().Where(p => p.LocationId == location.Id).Select(p => p.Kind).ToListAsync(Ct);
            Assert.Equal(1, kinds.Count(k => k == StoragePlaceKind.Main));
            Assert.Equal(1, kinds.Count(k => k == StoragePlaceKind.Sales));
            Assert.Contains(StoragePlaceKind.Room, kinds);
            Assert.True(kinds.Count <= 10);
        }

        var cabinets = await db.StoragePlaces.AsNoTracking().Where(p => p.Kind == StoragePlaceKind.Room).Select(p => p.Id).ToListAsync(Ct);
        Assert.True(await db.StockMovements.AnyAsync(m => m.Kind == StockMovementKind.Consumption && cabinets.Contains(m.StoragePlaceId), Ct));
        Assert.True(await db.StockMovements.AnyAsync(m => m.Kind == StockMovementKind.Refill && cabinets.Contains(m.StoragePlaceId), Ct));
        Assert.True(await db.StoragePlaceMinimums.AnyAsync(Ct));
        Assert.True(await db.StockMovements.AnyAsync(m => m.Kind == StockMovementKind.Consumption && m.At < now.AddDays(-1), Ct));
        Assert.True(await db.StockMovements.AnyAsync(m => m.Kind == StockMovementKind.Sale, Ct));
        var graz = await db.Locations.AsNoTracking().FirstAsync(l => l.Name == "Graz Zentrum", Ct);
        var stock = await owner.GetFromJsonAsync<StockOverviewDto>($"/api/stock/locations/{graz.Id}", TestSpa.Json, Ct);
        Assert.Contains(stock!.Items, i => i.BelowMinimum && i.Suggested > 0);
        // Die Bestellungen des Verlaufs; die der Beispiel-Fälle tragen ihre Anmerkung und prüft DemoCasesTests.
        Assert.Equal([PurchaseOrderStatus.Ordered, PurchaseOrderStatus.Received],
            await db.PurchaseOrders.AsNoTracking().Where(o => o.Note == null || !o.Note.StartsWith("Beispiel-Fall:"))
                .OrderBy(o => o.Status).Select(o => o.Status).ToListAsync(Ct));
        Assert.True(await db.StockMovements.AnyAsync(m => m.PurchaseOrderId != null && m.At < now.AddDays(-6), Ct));
        var batches = await owner.GetFromJsonAsync<StockBatchesDto>($"/api/stock/locations/{vienna.Id}/batches", TestSpa.Json, Ct);
        Assert.Contains(batches!.Batches, b => b.ExpiresSoon && !b.Expired && b.Batch is not null);

        using var therapist = await SignInAsync(DemoAccounts.EmployeeEmail("Lena Huber"));
        var lena = await therapist.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct);
        Assert.Equal(StaffRole.Therapist, lena!.Access!.Role);
        Assert.NotNull(lena.EmployeeId);
    }

    [Fact]
    public async Task Beispielnachrichten_stehen_auch_ohne_KI_gelesen_im_Posteingang()
    {
        var connection = await fixture.CreateDatabaseAsync(Ct);
        using var host = fixture.Factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:aispadb", connection);
            b.ConfigureTestServices(services =>
            {
                services.RemoveAll<IAiJson>();
                services.RemoveAll<IBookingAssistant>();
                services.AddScoped<IBookingAssistant>(sp => sp.GetRequiredService<TemplateBookingAssistant>());
            });
        });
        var tenantId = await DemoSeeder.SeedAsync(host.Services, TimeProvider.System.GetUtcNow(), new DemoDataOptions { WeeksBack = 1, WeeksAhead = 1 },
            NullLogger.Instance, Ct);

        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(tenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var deadline = DateTimeOffset.UtcNow.AddMinutes(1);
        while (await db.InboundMails.AnyAsync(m => m.Status == InboundMailStatus.Received || m.Status == InboundMailStatus.AwaitingAi, Ct))
        {
            Assert.True(DateTimeOffset.UtcNow < deadline, "Beispielnachrichten sind nach 1 min noch nicht gelesen.");
            await Task.Delay(200, Ct);
        }

        Assert.DoesNotContain(await db.InboundMails.AsNoTracking().ToListAsync(Ct), m => m.Note == MailIntakeProcessor.NoAiNote);
    }

    private async Task<HttpClient> SignInAsync(string email)
    {
        using var client = fixture.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/dev/login", new DevLogin(email), TestSpa.Json, Ct);
        response.EnsureSuccessStatusCode();
        return fixture.CreateClient(string.Join("; ", response.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0])));
    }

    [Fact]
    public async Task Termine_verteilen_sich_wie_im_echten_Spa_auf_viele_Gaeste()
    {
        // Der volle Zeitraum der Entwicklung: 8 Wochen zurück, 4 voraus.
        // Eigene Datenbank, damit sich das Einspielen nicht mit dem Testdatensatz der anderen Tests der Klasse (gleiche Konten) überschneidet.
        var connection = await fixture.CreateDatabaseAsync(Ct);
        using var host = fixture.Factory.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:aispadb", connection));
        var tenantId = await DemoSeeder.SeedAsync(host.Services, TimeProvider.System.GetUtcNow(), new DemoDataOptions(), NullLogger.Instance, Ct);
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(tenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();

        var perCustomer = (await db.Appointments.AsNoTracking().GroupBy(a => a.CustomerId).Select(g => g.Count()).ToListAsync(Ct)).Order().ToList();
        var median = perCustomer[perCustomer.Count / 2];

        // Höchstens ein Besuch je Woche: 12 Wochen überdecken bis zu 13 Kalenderwochen, daher höchstens 13 Besuche. Ein Spa-Tag oder ein Paar
        // besteht aus mehreren Terminen mit gleicher GroupId und zählt als ein Besuch (ein Gast mit zwei Spa-Tagen hat leicht 15 Termine).
        var visitsPerCustomer = (await db.Appointments.AsNoTracking().Select(a => new { a.CustomerId, Visit = a.GroupId ?? a.Id }).Distinct()
            .GroupBy(a => a.CustomerId).Select(g => g.Count()).ToListAsync(Ct)).Max();
        Assert.True(visitsPerCustomer <= 13, $"Meistbesuchter Gast hat {visitsPerCustomer} Besuche");
        Assert.True(perCustomer.Count >= 300, $"Nur {perCustomer.Count} Gäste mit Terminen");
        Assert.True(median is > 1 and <= 6, $"Median {median}");
        Assert.True(perCustomer.Count(n => n == 1) >= 20, "Zu wenige Gäste mit nur einem Termin");
        Assert.True(perCustomer.Count(n => n >= 8) >= 10, "Zu wenige Stammgäste");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(75)]
    [InlineData(-200)]
    public async Task Kein_Gast_hat_mehr_als_einen_Termin_je_Kalenderwoche_ausser_innerhalb_einer_Gruppe(int hoursFromNow)
    {
        var connection = await fixture.CreateDatabaseAsync(Ct);
        using var host = fixture.Factory.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:aispadb", connection));
        // Der Verlauf hängt von der Uhrzeit des Einspielens ab; mehrere Zeitpunkte decken andere Wochengrenzen und Tagesstände ab.
        var now = TimeProvider.System.GetUtcNow().AddHours(hoursFromNow);
        var tenantId = await DemoSeeder.SeedAsync(host.Services, now, new DemoDataOptions(), NullLogger.Instance, Ct);
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(tenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();

        // Ein Spa-Tag (mehrere Schritte eines Gastes mit gleicher GroupId) zählt als ein Termin; Paare haben zwei verschiedene Gäste.
        // Weitere Ausnahmen gibt es bewusst nicht.
        var appointments = await db.Appointments.AsNoTracking().Include(a => a.Customer).ToListAsync(Ct);
        var zones = (await db.Locations.AsNoTracking().ToListAsync(Ct)).ToDictionary(l => l.Id, l => LocalTime.Zone(l.TimeZone));
        var problems = appointments
            .GroupBy(a => (a.CustomerId, Week: LocalTime.LocalDate(a.Start, zones[a.LocationId]).DayNumber / 7))
            .Select(g => (g.Key, Units: g.Select(a => a.GroupId ?? a.Id).Distinct().ToList(), Items: g.ToList()))
            .Where(g => g.Units.Count > 1)
            .Select(g => $"{g.Items[0].Customer.FirstName} {g.Items[0].Customer.LastName}: "
                + string.Join(", ", g.Items.OrderBy(a => a.Start).Select(a => $"{a.Start:dd.MM. HH:mm}{(a.GroupId is null ? "" : " (Gruppe)")}")))
            .ToList();

        Assert.True(problems.Count == 0, $"{problems.Count} Gäste mit mehreren Terminen in einer Woche: {string.Join("; ", problems.Take(10))}");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(6)]
    [InlineData(9)]
    [InlineData(12)]
    [InlineData(15)]
    [InlineData(18)]
    [InlineData(21)]
    public async Task Jeder_Oeffnungstag_hat_mehrere_Paarbuchungen_und_mit_Paarraum_stehen_sie_dort(int utcHour)
    {
        var connection = await fixture.CreateDatabaseAsync(Ct);
        using var host = fixture.Factory.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:aispadb", connection));
        // Feste Tage und Uhrzeiten statt der echten Uhr: Der Verlauf hängt von der Uhrzeit des Einspielens ab (Termine, die schon vorbei sind,
        // verbrauchen andere Zufallszüge), und der Test soll an jedem Tag und zu jeder Uhrzeit gleich ausfallen.
        var now = new DateTimeOffset(2026, 10, 22, utcHour, 0, 0, TimeSpan.Zero);
        var options = new DemoDataOptions { WeeksBack = 2, WeeksAhead = 2 };
        var tenantId = await DemoSeeder.SeedAsync(host.Services, now, options, NullLogger.Instance, Ct);
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(tenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();

        var locations = await db.Locations.AsNoTracking().Include(l => l.OpeningHours).ToListAsync(Ct);
        var rooms = await db.Rooms.AsNoTracking().ToDictionaryAsync(r => r.Id, Ct);
        var employees = await db.Employees.AsNoTracking().Include(e => e.Qualifications).ToListAsync(Ct);
        var roster = scope.ServiceProvider.GetRequiredService<RosterService>();
        const string BodyQualification = "Körperbehandlung und Hamam";
        var groups = (await db.Appointments.AsNoTracking().Where(a => a.GroupId != null).ToListAsync(Ct))
            .GroupBy(a => a.GroupId!.Value).Select(g => g.ToList()).ToList();
        var pairs = groups.Where(g => g.Count == 2 && g.Select(a => a.CustomerId).Distinct().Count() == 2
            && g[0].Start == g[1].Start && g.All(a => a.Status != AppointmentStatus.Cancelled)).ToList();
        var spaDays = groups.Where(g => g.Count >= 2 && g.Select(a => a.CustomerId).Distinct().Count() == 1).ToList();

        var problems = new List<string>();
        foreach (var location in locations)
        {
            var zone = LocalTime.Zone(location.TimeZone);
            var today = LocalTime.LocalDate(now, zone);
            var hasPairRoom = rooms.Values.Any(r => r.LocationId == location.Id && !r.IsArea && r.Places >= 2);
            for (var date = today.AddDays(-7 * options.WeeksBack); date <= today.AddDays(7 * options.WeeksAhead); date = date.AddDays(1))
            {
                if (location.OpeningHours.All(h => h.Day != date.DayOfWeek))
                {
                    continue;
                }

                // Mit einer Person im Dienst ist kein Paar möglich, für den Paarraum brauchen beide die Qualifikation für Körperbehandlungen.
                var onDuty = (await roster.ShiftsAsync(location.Id, date, zone, Ct)).Select(s => s.EmployeeId).Distinct().ToList();
                if (onDuty.Count < 2)
                {
                    continue;
                }

                var bodyTherapists = employees.Count(e => onDuty.Contains(e.Id) && e.Qualifications.Any(q => q.Name == BodyQualification));
                var ofDay = pairs.Where(g => g[0].LocationId == location.Id && LocalTime.LocalDate(g[0].Start, zone) == date).ToList();
                var inPairRoom = ofDay.Count(g => g.All(a => rooms[a.RoomId].Places >= 2));
                if (ofDay.Count < 2 || (hasPairRoom && bodyTherapists >= 2 && inPairRoom < 1))
                {
                    problems.Add($"{location.Name} {date:dd.MM.}: {ofDay.Count} Paare, {inPairRoom} im Paarraum");
                }
            }
        }

        // Die zwei Räume mit zwei Liegen nehmen die Paare mit gleicher Massage auf, sonst auch einzelne Gäste.
        var duoRooms = rooms.Values.Where(r => r.Name.EndsWith("(2 Liegen)", StringComparison.Ordinal)).ToList();
        var suitable = (await db.Treatments.AsNoTracking().Include(t => t.Rooms).ToListAsync(Ct)).Where(t => t.Rooms.Any(r => duoRooms.Any(d => d.Id == r.Id))).Select(t => t.Id).ToHashSet();
        var massagePairs = pairs.Where(g => g[0].LocationId == duoRooms[0].LocationId && g[0].TreatmentId == g[1].TreatmentId && suitable.Contains(g[0].TreatmentId)).ToList();
        var together = massagePairs.Count(g => g[0].RoomId == g[1].RoomId);
        Assert.Equal(2, duoRooms.Count);
        Assert.True(massagePairs.Count >= 15 && together >= massagePairs.Count * 0.9, $"{together} von {massagePairs.Count} Massage-Paaren in einem Raum");
        var singles = await db.Appointments.AsNoTracking().Where(a => a.GroupId == null).Select(a => a.RoomId).ToListAsync(Ct);
        Assert.All(duoRooms, r => Assert.Contains(pairs, g => g.All(a => a.RoomId == r.Id)));
        Assert.Contains(singles, id => duoRooms.Any(r => r.Id == id));

        Assert.True(problems.Count == 0, string.Join("; ", problems));
        Assert.True(spaDays.Count >= 5, $"Nur {spaDays.Count} Spa-Tage");
    }
}
