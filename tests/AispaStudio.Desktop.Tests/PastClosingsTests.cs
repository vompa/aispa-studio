using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Frühere Tagesabschlüsse der Kassa (T-351): Die Seitenleiste zeigt den gewählten Abschluss links und sein PDF in der Leiste; geschlossen steht wieder da, was vorher da war.
/// </summary>
public sealed class PastClosingsTests
{
    private static readonly string Path = $"GET /api/pos/registers/{SpaSample.Register.Id}/day-closings";

    private static readonly DayClosingDto Draft = new(Guid.Empty, SpaSample.Register.Id, SpaSample.At(8), SpaSample.At(11, 40), 4, 0, 207.80m, [], [], [], 150m, 0, 0, 357.80m, 0, 0, null);

    private static DayClosingDto Past(int daysAgo, decimal difference = 0) => Draft with
    {
        Id = Guid.NewGuid(),
        From = SpaSample.At(19).AddDays(-daysAgo - 1),
        Until = SpaSample.At(19).AddDays(-daysAgo),
        Revenue = 1000m + daysAgo,
        CountedCash = 357.80m + difference,
        Difference = difference,
    };

    private static StubApi Api() => new StubApi()
        .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna })
        .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register, SpaSample.Register with { Id = Guid.NewGuid(), Code = "K2" } })
        .On("GET /api/pos/articles", SpaSample.Articles)
        .On($"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19", SpaSample.DayList())
        .On($"GET /api/pos/registers/{SpaSample.Register.Id}/bills", new List<BillDto>())
        .On($"GET /api/pos/registers/{SpaSample.Register.Id}/day-report", Draft);

    private static async Task<PosViewModel> ClosingTabAsync(StubApi api, bool mayReadAmounts = true)
    {
        var pos = new PosViewModel(api.Client(), new SampleTime()) { MaySeeAmountReports = mayReadAmounts, Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed) };
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.ShowClosingCommand.ExecuteAsync(null);
        return pos;
    }

    [Fact]
    public async Task Ein_frueherer_Abschluss_steht_links_mit_seinem_PDF_und_Schliessen_bringt_den_Zwischenbericht_mit_dem_getippten_Bestand_zurueck()
    {
        var past = Past(3, difference: -2m);
        var pos = await ClosingTabAsync(Api().On(Path, new DayClosingPage([Past(1), past], null)));
        pos.CountedCash = "300,00";

        await pos.OpenPastClosingsCommand.ExecuteAsync(null);
        Assert.Equal("Zwischenbericht seit dem letzten Abschluss", pos.ReportTitle);
        pos.PastClosings!.Selected = pos.PastClosings.Rows[1];

        Assert.Equal("Tagesabschluss vom 16.10.2026", pos.ReportTitle);
        Assert.Equal(Money.Format(1003m, null), pos.ReportRevenue);
        Assert.Equal("Differenz −2,00 €", pos.ShownDifferenceText);
        Assert.Equal($"api/pos/registers/{SpaSample.Register.Id}/day-closings/{past.Id}/pdf", pos.PastClosings.Document!.Source.PdfPath);
        Assert.Equal(Guid.Empty, pos.Report!.Id);

        pos.IsPastClosingsOpen = false;

        Assert.Equal("Zwischenbericht seit dem letzten Abschluss", pos.ReportTitle);
        Assert.Equal("300,00", pos.CountedCash);
        Assert.True(pos.CloseDayCommand.CanExecute(null));
    }

    [Fact]
    public async Task Schliessen_nach_dem_Abschluss_bringt_den_eben_gespeicherten_zurueck()
    {
        var closed = Past(0, difference: -1m);
        var pos = await ClosingTabAsync(Api().On($"POST /api/pos/registers/{SpaSample.Register.Id}/day-closings", closed).On(Path, new DayClosingPage([closed, Past(1)], null)));
        pos.CountedCash = "356,80";
        await pos.CloseDayCommand.ExecuteAsync(null);

        await pos.OpenPastClosingsCommand.ExecuteAsync(null);
        pos.PastClosings!.Selected = pos.PastClosings.Rows[1];
        Assert.Equal("Keine Differenz", pos.ShownDifferenceText);
        pos.IsPastClosingsOpen = false;

        Assert.Equal("Tagesabschluss gespeichert", pos.ReportTitle);
        Assert.Equal("Differenz −1,00 €", pos.ShownDifferenceText);
        Assert.Equal($"api/pos/registers/{SpaSample.Register.Id}/day-closings/{closed.Id}/pdf", pos.ClosingDocument!.Source.PdfPath);
    }

    [Fact]
    public async Task Aeltere_laden_haengt_an_behaelt_die_Auswahl_und_verschwindet_am_Ende()
    {
        var newest = Past(1);
        var pos = await ClosingTabAsync(Api().On(Path, new DayClosingPage([newest], newest.Id)).On($"{Path}?before={newest.Id}", new DayClosingPage([Past(2)], null)));
        await pos.OpenPastClosingsCommand.ExecuteAsync(null);
        var closings = pos.PastClosings!;
        closings.Selected = closings.Rows[0];
        Assert.True(closings.HasMore);

        await closings.LoadCommand.ExecuteAsync(null);

        Assert.Equal(2, closings.Rows.Count);
        Assert.Equal(newest.Id, closings.Selected?.Closing.Id);
        Assert.False(closings.HasMore);
    }

    [Fact]
    public async Task Ohne_Recht_ist_der_Knopf_gesperrt_und_Kassawechsel_oder_erneuter_Klick_auf_den_Reiter_schliessen_die_Leiste()
    {
        var locked = await ClosingTabAsync(Api(), mayReadAmounts: false);
        Assert.False(locked.OpenPastClosingsCommand.CanExecute(null));
        Assert.Contains("Berichte mit Beträgen", locked.PastClosingsHint, StringComparison.Ordinal);

        var pos = await ClosingTabAsync(Api().On(Path, new DayClosingPage([Past(1)], null)));
        await pos.OpenPastClosingsCommand.ExecuteAsync(null);
        pos.PastClosings!.Selected = pos.PastClosings.Rows[0];
        await pos.ShowClosingCommand.ExecuteAsync(null);
        Assert.False(pos.IsPastClosingsOpen);
        Assert.Equal("Zwischenbericht seit dem letzten Abschluss", pos.ReportTitle);

        await pos.OpenPastClosingsCommand.ExecuteAsync(null);
        pos.Register = pos.Registers[1];
        Assert.False(pos.IsPastClosingsOpen);
    }

    private sealed class SampleTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => SpaSample.At(11, 40);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
    }
}
