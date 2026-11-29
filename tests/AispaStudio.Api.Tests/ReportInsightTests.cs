using AispaStudio.Api.Reporting;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.Extensions.DependencyInjection;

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
    public async Task Ohne_Betragsrecht_bleibt_kein_Fund_mit_Betrag()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.PutAsync<LocationCostSettingsDto>($"/api/costs/locations/{spa.Location.Id}/settings", new LocationCostSettingsDto(30m, 30m, 891m, 50, 75), Ct);
        await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var reports = scope.ServiceProvider.GetRequiredService<ManagementReports>();

        var withAmounts = (await reports.ManagementAsync(spa.Location.Id, TestSpa.Monday, TestSpa.Monday, true, Ct))!;
        var without = (await reports.ManagementAsync(spa.Location.Id, TestSpa.Monday, TestSpa.Monday, false, Ct))!;

        // Given ein nicht kassierter Termin mit Vollkosten, also ein Verlust je Termin; Then nennt ihn nur der Bericht mit dem Recht auf Beträge
        Assert.Contains(withAmounts.Insights!, i => i.HasAmount);
        Assert.DoesNotContain(without.Insights!, i => i.HasAmount);
    }
}
