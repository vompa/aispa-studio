using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Ein fehlender Einkaufspreis (T-510) ist kein fehlendes Recht und keine Summe über zwei Währungen.</summary>
public sealed class StockPriceHintTests
{
    private sealed class Today(DateOnly day) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(day.Year, day.Month, day.Day, 10, 0, 0, TimeSpan.Zero);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    [Fact]
    public void Materialzeile_ohne_Preis_nennt_die_Währung_und_lässt_sich_auf_freies_Material_umstellen()
    {
        var salt = new StockItemDto(Guid.NewGuid(), "Badesalz", "g", null, 0m, null, true, Prices: [new("EUR", null), new("CHF", 3m)]);
        var oil = new StockItemDto(Guid.NewGuid(), "Massageöl", "ml", null, 0m, null, true, Prices: [new("EUR", 0.04m), new("CHF", null)]);
        List<Choice> choices = [new(null, "frei erfasst"), new(salt.Id, salt.Name), new(oil.Id, oil.Name)];
        // So antwortet die API einer Inhaberin: Badesalz hat keinen Europreis
        var row = new MaterialRow(new MaterialLine("Badesalz", 5m, "g", null, salt.Id), choices, [salt, oil], null, () => { }, _ => { }, showsCosts: true);

        row.StockItem = choices[2];
        var known = row.UnitCostText;
        row.StockItem = choices[0];
        row.Name = "Handtuchwäsche";
        row.UnitCost = 1.5m;

        Assert.Equal("0,04 €", known);
        Assert.True(row.EditsUnitCost);
        Assert.Equal("1.5", row.ToLine().UnitCost?.ToString(CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task Am_Franken_Standort_nennen_Hilfetext_und_Preis_je_Einheit_dieselbe_Waehrung()
    {
        var api = StockSample.Api().On("GET /api/locations", new List<LocationDto> { StockSample.Vienna with { Currency = "CHF" } })
            .On($"GET {StockSample.Route()}", StockSample.Overview(0) with { Currencies = ["CHF"] });
        var stock = new StockViewModel(api.Client(), TestData.Owner(), new StockSample.FixedTime());
        await stock.EnsureLoadedAsync();
        stock.Booking.Open();

        Assert.StartsWith("In CHF, ohne Umsatzsteuer.", stock.Booking.UnitCostHelp, StringComparison.Ordinal);
        stock.ItemForm.Clear();
        Assert.StartsWith("In CHF je Einheit.", stock.ItemForm.UnitCostHelp, StringComparison.Ordinal);
        Assert.Equal(("CHF 7.50", "CHF 0.0039", "7,10 €"), (Money.UnitPrice(7.5m, "CHF"), Money.UnitPrice(0.0039m, "CHF"), Money.UnitPrice(7.1m, "EUR")));
        Assert.Equal(("7,50", "0,0039"), (StockFormat.Cost(7.5m), StockFormat.Cost(0.0039m)));
    }

    [Fact]
    public async Task Deckungsbeitrag_ohne_Einkaufspreis_nennt_den_fehlenden_Preis_als_Grund()
    {
        const string Reason = "Kein Einkaufspreis in der Währung des Standorts";
        var location = StockSample.Salzburg;
        var dto = new ManagementReportDto(location.Id, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 26),
            [new Kpi("contributionMargin", "Deckungsbeitrag", null, 50m, "€", true, Note: Reason)], [], [], [], [], [], false,
            CompareFrom: new DateOnly(2025, 11, 1), CompareUntil: new DateOnly(2025, 11, 26));
        var api = new StubApi().On($"GET /api/reports/locations/{location.Id}/management?from=2026-11-01&until=2026-11-26&compare=year", dto);
        var report = new ManagementReportViewModel(api.Client(), new Today(new DateOnly(2026, 11, 26)))
        {
            SelectedComparison = CompareChoice.For().Single(c => c.Key == "year"),
        };
        report.SetRange(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 26));
        await report.ShowAsync(location, new DateOnly(2026, 11, 26));

        Assert.Equal(Reason, report.Kpis.Single(k => k.Label == "Deckungsbeitrag").TileHint);
    }
}
