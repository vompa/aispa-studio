using System.Globalization;
using System.Net;
using AispaStudio.Api.Reporting;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace AispaStudio.Api.Tests;

/// <summary>„Das fällt auf“ im Management-Bericht: feste Grenzwerte, Rangfolge und Deckel (Rechnung ohne Datenbank), Beträge nur mit dem Recht darauf.</summary>
public sealed class ReportInsightTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly ManagementReports.InsightFacts Calm = new();

    private static EmployeeKpi Person(string name, decimal shiftHours, decimal treatmentHours) =>
        new(Guid.NewGuid(), name, shiftHours, treatmentHours, (int)Math.Round(treatmentHours / shiftHours * 100), null);

    private static List<string> KeysOf(ManagementReports.InsightFacts facts) => [.. ManagementReports.Insights(facts).Select(i => i.Key)];

    [Theory]
    [InlineData("noShowRate", 49, 50)]
    [InlineData("cancellationRate", 99, 100)]
    [InlineData("staffUtilizationLow", 55, 54)]
    [InlineData("staffUtilizationHigh", 90, 91)]
    [InlineData("roomUtilization", 35, 34)]
    public void Grenzwerte_lösen_erst_am_Wert_aus(string key, int quiet, int loud)
    {
        // Given 1000 Termine; beim Storno zählen 100 Absagen durch den Betrieb nicht mit (Quote 9,9 % und 10,0 %)
        ManagementReports.InsightFacts Facts(int value) => key switch
        {
            "noShowRate" => Calm with { AllAppointments = 1000, NoShows = value },
            "cancellationRate" => Calm with { AllAppointments = 1000, Cancellations = value + 100, CancelledByBusiness = 100 },
            "roomUtilization" => Calm with { RoomUtilization = value },
            _ => Calm with { StaffUtilization = value },
        };

        // Then löst die Kennzahl knapp vor dem Grenzwert nichts aus und am Grenzwert genau diesen Fund
        Assert.DoesNotContain(key, KeysOf(Facts(quiet)));
        Assert.Contains(key, KeysOf(Facts(loud)));

        // And der Satz nennt die Richtung der Grenze wie der Vergleich im Code: „ab“ (>=), „unter“ (<) und „über“ (>), nie „über“ für einen Wert genau auf der Grenze
        var text = ManagementReports.Insights(Facts(loud)).Single(i => i.Key == key).Text;
        var direction = key is "staffUtilizationLow" or "roomUtilization" ? "unter" : key == "staffUtilizationHigh" ? "über" : "ab";
        Assert.Contains($"(Grenzwert: {direction} ", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Am_Standort_mit_Franken_stehen_Betraege_in_Saetzen_in_Franken_und_fallen_ohne_Recht_weg()
    {
        var text = ManagementReports.Insights(Calm with { CashDifference = 1234.5m, Currency = "CHF" }).Single(i => i.Key == "cashDifference").Text;
        var report = new ManagementReportDto(Guid.NewGuid(), new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 7), [], [], [], [], [], [text]) { Currency = "CHF" };

        Assert.DoesNotContain("€", text, StringComparison.Ordinal);
        Assert.Contains("234,50 CHF", text, StringComparison.Ordinal);
        Assert.Empty(ManagementReports.WithoutAmounts(report).Alerts);
    }

    [Fact]
    public void Rangfolge_ist_die_Schwere_und_höchstens_fünf_Funde_bleiben()
    {
        var facts = Calm with
        {
            AllAppointments = 100,
            NoShows = 8,
            Cancellations = 12,
            StaffUtilization = 40,
            RoomUtilization = 20,
            ServiceNet = 800,
            ServiceNetPrevious = 1000,
            MarginRate = 20,
            UncashedAppointments = 3,
            CashDifference = 9m,
            PracticeRegister = true,
        };

        var keys = KeysOf(facts);

        // Given zehn Auffälligkeiten zugleich; Then bleiben die fünf schwersten, der Umsatz zuerst
        Assert.Equal(["serviceRevenueDrop", "noShowRate", "cancellationRate", "margin", "staffUtilizationLow"], keys);
    }

    [Theory]
    [InlineData(true, 1000)]
    [InlineData(false, 0)]
    public void Umsatz_ohne_gültigen_Vergleich_ist_kein_Fund(bool incomplete, double previous)
    {
        var facts = Calm with { ServiceNet = 100, ServiceNetPrevious = (decimal)previous, ComparisonIncomplete = incomplete };

        // Given ein Umsatz weit unter dem Vergleich, der aber unvollständig ist, oder ein Vergleichswert 0; Then entsteht kein Fund zum Umsatz
        Assert.Empty(ManagementReports.Insights(facts));
    }

    [Fact]
    public void Person_erst_ab_20_Dienststunden_und_mehr_als_20_Punkte_unter_dem_Mittel()
    {
        var facts = Calm with
        {
            Employees =
            [
                Person("Anna", 100, 70), Person("Ben", 100, 70), Person("Lena Huber", 100, 30), Person("Kurz", 19, 1), Person("Knapp", 100, 49),
            ],
        };

        var insights = ManagementReports.Insights(facts);

        // Given das gewichtete Mittel 52,5 % (220 von 419 Dienststunden): nur „Lena Huber“ liegt mehr als 20 Punkte darunter,
        // „Kurz“ hat zu wenige Dienststunden und „Knapp“ liegt nicht weit genug darunter
        var found = Assert.Single(insights);
        Assert.Contains("Lena Huber", found.Text, StringComparison.Ordinal);
        Assert.Equal(ReportSections.Staff, found.Section);
    }

    [Fact]
    public void Eingestellte_Grenzwerte_ersetzen_die_Vorgaben_in_jeder_Regel()
    {
        // Given Zahlen, die mit den Vorgaben jede einstellbare Regel auslösen könnten
        var facts = Calm with
        {
            AllAppointments = 100,
            NoShows = 8,
            Cancellations = 12,
            StaffUtilization = 40,
            RoomUtilization = 20,
            ServiceNet = 800,
            ServiceNetPrevious = 1000,
            MarginRate = 20,
            MarginRatePrevious = 25,
            Employees = [Person("Anna", 100, 70), Person("Lena", 100, 20)],
        };
        var relaxed = new InsightThresholdsDto(9, 13, 40, 100, 20, 20, 6, 21, 26, 20);

        // Then löst mit weiter gestellten Grenzwerten keine davon mehr aus
        Assert.Empty(ManagementReports.Insights(facts with { Thresholds = relaxed }));

        // And der Satz nennt den eingestellten Wert; die Obergrenze und die Mindeststunden wirken ebenso
        var strict = InsightThresholdsDto.Default with { NoShowRatePercent = 8, StaffUtilizationFloorPercent = 20, StaffUtilizationCeilingPercent = 30 };
        var found = ManagementReports.Insights(facts with { Thresholds = strict });
        Assert.Contains("(Grenzwert: ab 8 %)", found.Single(i => i.Key == "noShowRate").Text, StringComparison.Ordinal);
        Assert.Contains("(Grenzwert: über 30 %)", found.Single(i => i.Key == "staffUtilizationHigh").Text, StringComparison.Ordinal);
        Assert.Empty(ManagementReports.Insights(Calm with { Employees = facts.Employees, Thresholds = InsightThresholdsDto.Default with { EmployeeMinShiftHours = 101 } }));
    }

    [Fact]
    public async Task Grenzwerte_stellt_die_Leitung_je_Standort_ein_und_der_Bericht_folgt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        var route = $"/api/reports/locations/{spa.Location.Id}/insight-thresholds";
        var day = DateOnly.FromDateTime(TestSpa.At(10).DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        async Task<List<string>> KeysAsync() =>
            [.. (await spa.Client.GetFromJsonAsync<ManagementReportDto>($"/api/reports/locations/{spa.Location.Id}/management?from={day}&until={day}", TestSpa.Json, Ct))!
                .Insights!.Select(i => i.Key)];

        // Given ein Standort ohne eigene Einstellung; Then gelten die Vorgaben, und die schwache Auslastung steht im Bericht
        Assert.Equal(InsightThresholdsDto.Default, await spa.Client.GetFromJsonAsync<InsightThresholdsDto>(route, TestSpa.Json, Ct));
        Assert.Contains("staffUtilizationLow", await KeysAsync());

        // When die Standortleitung die Untergrenzen auf 0 stellt; Then gilt das für diesen Standort, und der Fund fehlt
        using var manager = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Manager, [spa.Location.Id]);
        var changed = InsightThresholdsDto.Default with { StaffUtilizationFloorPercent = 0, RoomUtilizationFloorPercent = 0 };
        (await manager.PutAsJsonAsync(route, changed, TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        Assert.Equal(changed, await manager.GetFromJsonAsync<InsightThresholdsDto>(route, TestSpa.Json, Ct));
        Assert.DoesNotContain("staffUtilizationLow", await KeysAsync());

        // And Rezeption (auch mit „Berichte mit Beträgen“) und Backoffice kommen nicht heran; Unsinn und unbekannte Standorte werden abgelehnt
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        var receptionId = (await reception.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!.Id;
        (await spa.Client.PutAsJsonAsync($"/api/staff/{receptionId}",
            new StaffAccessInput(StaffRole.Reception, false, [spa.Location.Id], null, true, AmountReports: true), TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        using var backoffice = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Backoffice, [spa.Location.Id]);
        Assert.Equal(HttpStatusCode.Forbidden, (await reception.GetAsync(route, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reception.PutAsJsonAsync(route, changed, TestSpa.Json, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await backoffice.PutAsJsonAsync(route, changed, TestSpa.Json, Ct)).StatusCode);
        var crossed = changed with { StaffUtilizationFloorPercent = 90, StaffUtilizationCeilingPercent = 80 };
        Assert.Equal(HttpStatusCode.BadRequest, (await spa.Client.PutAsJsonAsync(route, crossed, TestSpa.Json, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await spa.Client.PutAsJsonAsync(route, changed with { MarginDropPoints = 0 }, TestSpa.Json, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await spa.Client.PutAsJsonAsync($"/api/reports/locations/{Guid.NewGuid()}/insight-thresholds", changed, TestSpa.Json, Ct)).StatusCode);
    }

    [Fact]
    public async Task Grenzwerte_ohne_alle_Felder_werden_abgelehnt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var route = $"/api/reports/locations/{spa.Location.Id}/insight-thresholds";
        // Given ein Körper ohne die vier Felder, bei denen 0 im erlaubten Bereich liegt
        var partial = new { noShowRatePercent = 5, cancellationRatePercent = 10, staffUtilizationCeilingPercent = 90, marginDropPoints = 3, revenueDropPercent = 10, employeeGapPoints = 20 };

        var response = await spa.Client.PutAsJsonAsync(route, partial, TestSpa.Json, Ct);

        // Then lehnt der Server ihn ab, statt die fehlenden Werte still als 0 zu speichern
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(InsightThresholdsDto.Default, await spa.Client.GetFromJsonAsync<InsightThresholdsDto>(route, TestSpa.Json, Ct));
    }

    [Fact]
    public async Task Gleichzeitiges_erstes_Speichern_der_Grenzwerte_gelingt_auch_dem_Zweiten()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var route = $"/api/reports/locations/{spa.Location.Id}/insight-thresholds";
        var changed = InsightThresholdsDto.Default with { NoShowRatePercent = 7 };

        // Given jemand anderes legt die erste Zeile des Standorts gerade an und hat noch nicht abgeschlossen
        await using var other = new NpgsqlConnection(fixture.ConnectionString);
        await other.OpenAsync(Ct);
        await using var open = await other.BeginTransactionAsync(Ct);
        await using (var insert = new NpgsqlCommand("""
            INSERT INTO aispa."LocationReportSettings" ("LocationId", "TenantId", "NoShowRatePercent", "CancellationRatePercent", "StaffUtilizationFloorPercent",
                "StaffUtilizationCeilingPercent", "RoomUtilizationFloorPercent", "MarginRateFloorPercent", "MarginDropPoints", "RevenueDropPercent", "EmployeeGapPoints",
                "EmployeeMinShiftHours")
            VALUES ($1, $2, 5, 10, 55, 90, 35, 30, 3, 10, 20, 20)
            """, other, open))
        {
            insert.Parameters.Add(new() { Value = spa.Location.Id });
            insert.Parameters.Add(new() { Value = spa.TenantId });
            await insert.ExecuteNonQueryAsync(Ct);
        }

        // When ein zweiter speichert, noch keine Zeile sieht und beim Einfügen auf den ersten wartet
        var saving = spa.Client.PutAsJsonAsync(route, changed, TestSpa.Json, Ct);
        await using var watcher = new NpgsqlConnection(fixture.ConnectionString);
        await watcher.OpenAsync(Ct);
        await using var waiting = new NpgsqlCommand(
            """SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock' AND query LIKE '%INSERT INTO aispa."LocationReportSettings"%'""", watcher);
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while ((long)(await waiting.ExecuteScalarAsync(Ct))! == 0)
        {
            Assert.True(DateTime.UtcNow < deadline, "Das Speichern wartete nie auf die offene Zeile.");
            await Task.Delay(50, Ct);
        }

        await open.CommitAsync(Ct);
        var response = await saving;

        // Then gelingt auch das zweite Speichern, und seine Werte stehen da
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(changed, await spa.Client.GetFromJsonAsync<InsightThresholdsDto>(route, TestSpa.Json, Ct));
    }

    [Fact]
    public async Task Ohne_Betragsrecht_bleibt_kein_Fund_mit_Betrag()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.PutAsync<LocationCostSettingsDto>($"/api/costs/locations/{spa.Location.Id}/settings", new LocationCostSettingsDto(30m, 30m, 891m, 50, 75), Ct);
        await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var reports = scope.ServiceProvider.GetRequiredService<ManagementReports>();

        var withAmounts = (await reports.ManagementAsync(spa.Location.Id, TestSpa.Monday, TestSpa.Monday, true, Ct, fullCosts: true))!;
        var without = (await reports.ManagementAsync(spa.Location.Id, TestSpa.Monday, TestSpa.Monday, false, Ct, fullCosts: true))!;

        // Given ein nicht kassierter Termin mit Vollkosten, also ein Verlust je Termin; Then nennt ihn nur der Bericht mit dem Recht auf Beträge
        Assert.Contains(withAmounts.Insights!, i => i.HasAmount);
        Assert.DoesNotContain(without.Insights!, i => i.HasAmount);
    }
}
