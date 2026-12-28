using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Das Modell der Maske „Berichte“ als Dashboard (ADR 0107): Vergleich, Reiter, Leitkennzahlen, Auffälligkeiten und Standorte. Die Ansicht prüfen andere Tests.</summary>
public sealed class ManagementDashboardModelTests
{
    private sealed class Today(DateOnly day) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(day.Year, day.Month, day.Day, 10, 0, 0, TimeSpan.Zero);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private static readonly LocationDto Location = StockSample.Salzburg;
    private static readonly DateOnly From = new(2026, 11, 1);
    private static readonly DateOnly Until = new(2026, 11, 26);

    private static readonly string[] Keys =
    [
        "revenue", "revenueNet", "averageTicket", "serviceRevenueNet", "serviceAverageTicket", "contributionMargin", "contributionMarginRate", "serviceRevenuePerShiftHour",
        "serviceRevenuePerTreatmentHour", "productShare", "productRevenuePerAppointment", "revenuePerGuest", "vouchersSold", "vouchersRedeemed", "voucherLiabilities",
        "appointments", "staffUtilization", "roomUtilization", "openRequests", "customers", "newCustomers", "returningRate", "rebookingRate", "lapsingRegulars",
        "noShowRate", "cancellationRate", "lostRevenueNoShow", "lostRevenueCancellation",
    ];

    private static string Route(Guid location, string compare = "month") =>
        $"GET /api/reports/locations/{location}/management?from={ReportSample.Iso(From)}&until={ReportSample.Iso(Until)}&compare={compare}";

    private static ManagementReportDto Report(Guid location, bool hidden = false, string[]? keys = null) =>
        new(location, From, Until, [.. (keys ?? Keys).Select(k => new Kpi(k, $"Kennzahl {k}", 10m, 8m, UnitOf(k)))],
            [], [], [], [], [], hidden, NoShows: 3, Cancellations: 4,
            CompareFrom: new DateOnly(2026, 10, 1), CompareUntil: new DateOnly(2026, 10, 26))
        {
            CancelledByBusiness = 1,
            OldestOpenRequestDays = 4,
        };

    private static string UnitOf(string key) => key switch
    {
        "revenue" or "revenueNet" => "€",
        _ when key.EndsWith("Rate", StringComparison.Ordinal) || key.EndsWith("Utilization", StringComparison.Ordinal) => "%",
        _ => "",
    };

    private static async Task<ManagementReportViewModel> OpenAsync(StubApi api, params LocationDto[] all)
    {
        var report = new ManagementReportViewModel(api.Client(), new Today(Until)) { AllLocations = all };
        report.SetRange(From, Until);
        await report.ShowAsync(Location, Until);
        return report;
    }

    [Fact]
    public async Task Beim_Oeffnen_wird_mit_dem_Vormonat_verglichen_und_compare_steht_immer_im_Pfad()
    {
        var api = new StubApi().On(Route(Location.Id), Report(Location.Id));

        var report = await OpenAsync(api);

        Assert.Equal("month", report.SelectedComparison?.Key);
        Assert.Equal("01.10. bis 26.10.2026", report.CompareRangeText);
        Assert.Contains(api.Requests, r => r.Contains("/management?", StringComparison.Ordinal) && r.EndsWith("&compare=month", StringComparison.Ordinal));
        Assert.DoesNotContain(api.Requests, r => r.Contains("/management?", StringComparison.Ordinal) && !r.Contains("&compare=", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Leitkennzahlen_mit_und_ohne_Betragsrecht_in_der_festen_Reihenfolge()
    {
        var withAmounts = await OpenAsync(new StubApi().On(Route(Location.Id), Report(Location.Id)));
        var without = await OpenAsync(new StubApi().On(Route(Location.Id), Report(Location.Id, hidden: true)));

        Assert.Equal(["Kennzahl serviceRevenueNet", "Kennzahl staffUtilization", "No-Shows und Stornos", "Kennzahl serviceRevenuePerShiftHour", "Kennzahl voucherLiabilities"],
            withAmounts.LeadTiles.Select(t => t.Label));
        Assert.Contains($"brutto gesamt 10,00 €{Environment.NewLine}netto gesamt 10,00 €", withAmounts.LeadTiles[0].Note);
        Assert.Equal(["Kennzahl staffUtilization", "Kennzahl roomUtilization", "No-Shows und Stornos", "Kennzahl openRequests", "Kennzahl lapsingRegulars"], without.LeadTiles.Select(t => t.Label));
        Assert.Equal("älteste seit 4 Tagen", without.LeadTiles[3].Note);
        Assert.Equal("10,0\u00A0%", without.LeadTiles[2].Value);
        Assert.Equal("3 von 17 Terminen · 3 Stornos · 1 Absage", without.LeadTiles[2].Note);
    }

    [Fact]
    public async Task Auffaelligkeit_und_markierte_Kennzahl_oeffnen_den_Reiter()
    {
        var report = Report(Location.Id) with { Insights = [new("noShowRate", "No-Show-Quote 8,0 %", ReportSections.Losses, false)] };
        var model = await OpenAsync(new StubApi().On(Route(Location.Id), report));

        var insight = Assert.Single(model.Insights);
        Assert.Equal("No-Shows und Stornos", insight.LinkLabel);
        Assert.True(model.IsOverview);

        model.OpenInsightCommand.Execute(insight);
        Assert.True(model.IsLossesSection);

        model.ShowSectionCommand.Execute(ReportArea.Overview);
        model.MarkKpi("Kennzahl customers");
        Assert.True(model.IsGuestsSection);
    }

    [Fact]
    public async Task Jede_Kennzahl_steht_in_genau_einem_Reiter()
    {
        var model = await OpenAsync(new StubApi().On(Route(Location.Id), Report(Location.Id)));

        var perArea = Enum.GetValues<ReportArea>().SelectMany(a => model.KpiGroupsOf(a).SelectMany(g => g.Kpis.Select(k => k.Label))).ToList();

        Assert.Equal(28, Keys.Length);
        Assert.Equal(Keys.Select(k => $"Kennzahl {k}").Order(), perArea.Order());
    }

    [Fact]
    public async Task Standortzeilen_gibt_es_nur_bei_mehreren_Standorten_und_ein_fehlgeschlagener_Abruf_lasst_nur_seine_Zeile_weg()
    {
        var other = StockSample.Vienna;
        var third = Location with { Id = Guid.NewGuid(), Name = "Linz" };
        var api = new StubApi().On(Route(Location.Id), Report(Location.Id)).On(Route(other.Id), Report(other.Id)).On(Route(third.Id), null, HttpStatusCode.InternalServerError);

        var single = await OpenAsync(new StubApi().On(Route(Location.Id), Report(Location.Id)), Location);
        var two = await OpenAsync(api, Location, other);
        var three = await OpenAsync(api, Location, other, third);
        var onlyOneAnswers = await OpenAsync(api, Location, third);

        Assert.Empty(single.LocationRows);
        Assert.Equal([Location.Name, other.Name], two.LocationRows.Select(r => r.Name));
        Assert.Equal([Location.Name, other.Name], three.LocationRows.Select(r => r.Name));
        Assert.True(two.LocationRows[0].IsCurrent);

        // Die Karte „Standorte“ steht erst ab zwei Zeilen: eine einzelne Zeile (der andere Standort antwortet nicht) zeigt sie nicht
        Assert.Equal([false, false, true, true], [single.HasLocationRows, onlyOneAnswers.HasLocationRows, two.HasLocationRows, three.HasLocationRows]);
    }
}
