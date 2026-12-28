using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Seitenleiste „Grenzwerte“ im Management-Bericht (T-147): laden, prüfen, speichern. Was ein Grenzwert bewirkt, prüfen die API-Tests (<c>ReportInsightTests</c>).</summary>
public sealed class InsightThresholdsTests
{
    private static readonly LocationDto Location = StockSample.Salzburg;
    private static readonly DateOnly From = new(2026, 11, 1);
    private static readonly DateOnly Until = new(2026, 11, 26);

    [Fact]
    public async Task Grenzwerte_werden_geladen_geprueft_gespeichert_und_der_Bericht_neu_geholt()
    {
        var report = $"GET /api/reports/locations/{Location.Id}/management?from=2026-11-01&until=2026-11-26";
        var route = $"api/reports/locations/{Location.Id}/insight-thresholds";
        var stored = InsightThresholdsDto.Default with { NoShowRatePercent = 7 };
        var api = new StubApi()
            .On(report, new ManagementReportDto(Location.Id, From, Until, [], [], [], [], [], [], false))
            .On($"GET /{route}", stored)
            .On($"PUT /{route}", stored);
        var management = new ManagementReportViewModel(api.Client(), TimeProvider.System) { CanEditThresholds = true };
        management.SetRange(From, Until);
        await management.ShowAsync(Location, Until);
        var thresholds = management.Thresholds;
        int Sent(string call) => api.Calls.Count(c => c.Route.StartsWith(call, StringComparison.Ordinal));

        // When sie „Grenzwerte“ öffnet; Then stehen die gespeicherten Werte in den Feldern
        await thresholds.OpenCommand.ExecuteAsync(null);
        Assert.True(thresholds.IsOpen);
        Assert.Equal([7m, 10m, 55m, 90m, 35m, 30m, 3m, 10m, 20m, 20m], thresholds.Rows.Select(r => r.Value!.Value));

        // When ein Feld leer ist oder die Untergrenze die Obergrenze erreicht; Then bleibt die Leiste offen, das Feld nennt den Fehler, nichts wird gesendet
        thresholds.Rows[0].Value = null;
        await thresholds.SaveCommand.ExecuteAsync(null);
        Assert.NotNull(thresholds.Rows[0].Error);
        thresholds.Rows[0].Value = 8;
        thresholds.Rows[2].Value = 90;
        await thresholds.SaveCommand.ExecuteAsync(null);
        Assert.NotNull(thresholds.Rows[2].Error);
        Assert.True(thresholds.IsOpen);
        Assert.Equal(0, Sent($"PUT /{route}"));

        // When sie die Standardwerte einsetzt, einen ändert und speichert; Then gehen genau diese Werte an den Server, die Leiste schließt und der Bericht kommt neu
        thresholds.UseDefaultsCommand.Execute(null);
        thresholds.Rows[0].Value = 12;
        await thresholds.SaveCommand.ExecuteAsync(null);
        var body = api.Calls.Single(c => c.Route == $"PUT /{route}").Body!;
        Assert.Equal(InsightThresholdsDto.Default with { NoShowRatePercent = 12 }, JsonSerializer.Deserialize<InsightThresholdsDto>(body, JsonSerializerOptions.Web));
        Assert.False(thresholds.IsOpen);
        Assert.Equal(2, Sent(report));
    }

    [Fact]
    public async Task Speichern_ist_erst_bedienbar_wenn_ein_Wert_vom_gespeicherten_abweicht_auch_nach_Standardwerte_einsetzen()
    {
        var api = new StubApi().On($"GET /api/reports/locations/{Location.Id}/insight-thresholds", InsightThresholdsDto.Default with { NoShowRatePercent = 7 });
        var thresholds = new InsightThresholdsViewModel(api.Client());
        thresholds.SetLocation(Location);
        await thresholds.OpenCommand.ExecuteAsync(null);
        Assert.False(thresholds.SaveCommand.CanExecute(null));

        thresholds.Rows[1].Value = 11;
        Assert.True(thresholds.SaveCommand.CanExecute(null));
        thresholds.Rows[1].Value = 10;
        Assert.False(thresholds.SaveCommand.CanExecute(null));

        // „Standardwerte einsetzen“ ist eine Änderung, weil der gespeicherte Wert für nicht erschienene Gäste abweicht.
        thresholds.UseDefaultsCommand.Execute(null);
        Assert.True(thresholds.SaveCommand.CanExecute(null));
    }

    [Fact]
    public async Task Nach_Abbrechen_und_Standortwechsel_stehen_bei_gescheitertem_Laden_keine_Werte_in_der_Leiste()
    {
        // Given beim ersten Standort geladen, ein Feld geändert und abgebrochen; für den zweiten Standort scheitert das Laden
        var api = new StubApi().On($"GET /api/reports/locations/{Location.Id}/insight-thresholds", InsightThresholdsDto.Default);
        var thresholds = new InsightThresholdsViewModel(api.Client());
        thresholds.SetLocation(Location);
        await thresholds.OpenCommand.ExecuteAsync(null);
        thresholds.Rows[0].Value = 42;
        thresholds.CancelCommand.Execute(null);
        thresholds.SetLocation(StockSample.Vienna);

        // When sie dort „Grenzwerte“ öffnet
        await thresholds.OpenCommand.ExecuteAsync(null);

        // Then nennt die Leiste den Fehler, alle Felder sind leer, und „Speichern“ ist gesperrt
        Assert.NotNull(thresholds.Error);
        Assert.All(thresholds.Rows, row => Assert.Null(row.Value));
        Assert.False(thresholds.SaveCommand.CanExecute(null));
    }
}
