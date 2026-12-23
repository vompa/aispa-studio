using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Slice 146: Der Reiter „Belege“ der Kassa zeigt auf Wunsch auch einen Vortag (Ä313).</summary>
public sealed class PosReceiptDaysTests
{
    private sealed class SampleTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => SpaSample.At(11, 40);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
    }

    private static string ReceiptsUrl(string date) => $"GET /api/pos/registers/{SpaSample.Register.Id}/receipts?date={date}";

    private static StubApi Api() => new StubApi()
        .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna })
        .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register })
        .On("GET /api/pos/articles", SpaSample.Articles)
        .On($"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19", SpaSample.DayList())
        .On($"GET /api/pos/registers/{SpaSample.Register.Id}/bills", new List<BillDto>())
        .On(ReceiptsUrl("2026-10-19"), new List<ReceiptDto> { SpaSample.Receipt() with { Number = 30 } })
        .On(ReceiptsUrl("2026-10-18"), new List<ReceiptDto> { SpaSample.Receipt() with { Number = 29 } })
        .On(ReceiptsUrl("2026-10-17"), new List<ReceiptDto>());

    private static async Task<PosViewModel> OpenReceiptsAsync()
    {
        var pos = new PosViewModel(Api().Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.ShowReceiptsCommand.ExecuteAsync(null);
        return pos;
    }

    [Fact]
    public async Task Der_Reiter_Belege_zeigt_zuerst_heute()
    {
        var pos = await OpenReceiptsAsync();

        Assert.Equal("Belege heute", pos.ReceiptsTitle);
        Assert.Equal(["Nr. 30"], pos.Receipts.Select(r => r.Number));
        Assert.False(pos.ShowNextReceiptDayCommand.CanExecute(null));
    }

    [Fact]
    public async Task Ein_Vortag_laesst_sich_waehlen_und_der_Weg_zurueck_fuehrt_zu_heute()
    {
        var pos = await OpenReceiptsAsync();

        await pos.ShowPreviousReceiptDayCommand.ExecuteAsync(null);

        Assert.Equal("Belege gestern", pos.ReceiptsTitle);
        Assert.Equal(["Nr. 29"], pos.Receipts.Select(r => r.Number));
        Assert.True(pos.ShowNextReceiptDayCommand.CanExecute(null));

        await pos.ShowNextReceiptDayCommand.ExecuteAsync(null);

        Assert.Equal("Belege heute", pos.ReceiptsTitle);
        Assert.Equal(["Nr. 30"], pos.Receipts.Select(r => r.Number));
    }

    [Fact]
    public async Task Ein_Tag_ohne_Belege_nennt_den_Tag_und_der_Reiter_beginnt_wieder_bei_heute()
    {
        var pos = await OpenReceiptsAsync();

        await pos.ShowPreviousReceiptDayCommand.ExecuteAsync(null);
        await pos.ShowPreviousReceiptDayCommand.ExecuteAsync(null);

        Assert.Equal("Belege Samstag, 17. Oktober 2026", pos.ReceiptsTitle);
        Assert.Equal("An diesem Tag gab es keine Belege an dieser Kassa.", pos.ReceiptsEmptyText);
        Assert.Empty(pos.Receipts);

        await pos.ShowClosingCommand.ExecuteAsync(null);
        await pos.ShowReceiptsCommand.ExecuteAsync(null);

        Assert.Equal("Belege heute", pos.ReceiptsTitle);
        Assert.Equal("Heute noch keine Belege an dieser Kassa.", pos.ReceiptsEmptyText);
    }

    [Fact]
    public async Task Ein_Nullbeleg_steht_in_der_Liste_und_oeffnet_sich_mit_Bezeichnung_und_Betrag()
    {
        var sale = SpaSample.Receipt() with { Number = 30 };
        var zero = SpaSample.Receipt() with { Id = Guid.NewGuid(), Number = 31, Kind = ReceiptKind.Null, Lines = [], Taxes = [], Payments = [], Total = 0m, Change = 0m, FiscalCode = "_R1-AT1_K1_31" };
        var api = Api().On(ReceiptsUrl("2026-10-19"), new List<ReceiptDto> { zero, sale });
        var pos = new PosViewModel(api.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.ShowReceiptsCommand.ExecuteAsync(null);

        Assert.Equal(["Nr. 31", "Nr. 30"], pos.Receipts.Select(r => r.Number));
        var item = pos.Receipts.First();
        Assert.Equal("Nullbeleg", item.Payments);
        Assert.Contains("Nullbeleg", item.AccessibleName);

        pos.SelectedReceiptItem = item;
        Assert.Equal("Nullbeleg Nr. 31", pos.SelectedReceipt?.Title);
        Assert.Equal("_R1-AT1_K1_31", pos.SelectedReceipt?.Receipt.FiscalCode);
        Assert.False(pos.SelectedReceipt?.CanVoid);
    }

    private static string SearchUrl(string term) => $"GET /api/pos/registers/{SpaSample.Register.Id}/receipts?q={term}";

    private static async Task UntilAsync(Func<bool> done)
    {
        var end = DateTime.UtcNow.AddSeconds(5);
        while (!done() && DateTime.UtcNow < end)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }

        Assert.True(done());
    }

    [Fact]
    public async Task Ein_Tag_im_Datumsfeld_laedt_diesen_Tag_und_das_Feld_folgt_den_Pfeilen()
    {
        var pos = await OpenReceiptsAsync();
        Assert.Equal(new DateOnly(2026, 10, 19), pos.ReceiptDate);

        pos.ReceiptDate = new DateOnly(2026, 10, 18);
        await UntilAsync(() => pos.Receipts.Select(r => r.Number).SequenceEqual(["Nr. 29"]));

        Assert.Equal("Belege gestern", pos.ReceiptsTitle);

        await pos.ShowPreviousReceiptDayCommand.ExecuteAsync(null);
        Assert.Equal(new DateOnly(2026, 10, 17), pos.ReceiptDate);
    }

    [Fact]
    public async Task Die_Suche_nach_Nummer_findet_den_Beleg_ueber_alle_Tage_und_ohne_Treffer_steht_Keine_Treffer()
    {
        var api = Api()
            .On(SearchUrl("29"), new List<ReceiptDto> { SpaSample.Receipt() with { Number = 29 } })
            .On(SearchUrl("zzz"), new List<ReceiptDto>());
        var pos = new PosViewModel(api.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.ShowReceiptsCommand.ExecuteAsync(null);

        pos.ReceiptSearch = "29";
        await UntilAsync(() => pos.AppliedReceiptSearch == "29");

        Assert.Equal(["Nr. 29"], pos.Receipts.Select(r => r.Number));
        Assert.Equal("Suchergebnis", pos.ReceiptsTitle);
        // Die Suche geht über alle Tage: Jeder Treffer nennt seinen Tag vor der Zahlungsart.
        Assert.Matches(@"^\d{2}\.\d{2}\.\d{4}( · \S.*)?$", pos.Receipts[0].Payments);

        pos.ReceiptSearch = "zzz";
        await UntilAsync(() => pos.AppliedReceiptSearch == "zzz");

        Assert.Empty(pos.Receipts);
        Assert.Equal("Keine Treffer.", pos.ReceiptsEmptyText);

        pos.ReceiptSearch = "";
        await UntilAsync(() => pos.AppliedReceiptSearch == "");
        Assert.Equal(["Nr. 30"], pos.Receipts.Select(r => r.Number));
        Assert.DoesNotMatch(@"^\d{2}\.\d{2}\.", pos.Receipts[0].Payments);
    }

    private static string CountUrl(string term) => $"GET /api/pos/registers/{SpaSample.Register.Id}/receipts/count?q={term}";

    private static async Task SearchAsync(PosViewModel pos, string term)
    {
        pos.ReceiptSearch = term;
        await UntilAsync(() => pos.AppliedReceiptSearch == term);
    }

    [Fact]
    public async Task Die_Zaehlzeile_nennt_die_Belege_des_Tages_und_mit_Suche_x_von_y_aller_Belege_der_Kassa()
    {
        var api = Api()
            .On(SearchUrl("huber"), new List<ReceiptDto> { SpaSample.Receipt() with { Number = 29 } })
            .On(CountUrl("huber"), new ReceiptCountDto(63, 2914))
            .On(SearchUrl("zzz"), new List<ReceiptDto>());
        var pos = new PosViewModel(api.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        Assert.Null(pos.ReceiptsCountText);
        await pos.ShowReceiptsCommand.ExecuteAsync(null);
        Assert.Equal("1 Beleg", pos.ReceiptsCountText);

        await SearchAsync(pos, "huber");
        await UntilAsync(() => pos.ReceiptsCountText == "63 von 2.914 Belegen");

        // Nennt der Server die Zahl nicht, steht nur die der gezeigten Belege da.
        await SearchAsync(pos, "zzz");
        await UntilAsync(() => pos.ReceiptsCountText == "0 Belege");
        await SearchAsync(pos, "");
        await UntilAsync(() => pos.ReceiptsCountText == "1 Beleg");
    }

    [Fact]
    public async Task Die_Liste_wartet_nicht_auf_die_Zahl_und_eine_ueberholte_Zahl_erscheint_nicht()
    {
        var gate = new TaskCompletionSource();
        var api = Api()
            .On(SearchUrl("huber"), new List<ReceiptDto> { SpaSample.Receipt() with { Number = 29 } })
            .On(CountUrl("huber"), new ReceiptCountDto(63, 2914))
            .Hold(CountUrl("huber"), gate.Task);
        var pos = new PosViewModel(api.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.ShowReceiptsCommand.ExecuteAsync(null);
        pos.ReceiptSearch = "huber";

        // Das Laden ist fertig, bevor die Zahl da ist: Nach einem Storno wartet der Druck darauf.
        await pos.LoadReceiptsAsync().WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(["Nr. 29"], pos.Receipts.Select(r => r.Number));
        // Die Zahl des Tages gehört nicht mehr zur Liste.
        Assert.Null(pos.ReceiptsCountText);

        pos.ReceiptSearch = "";
        await pos.LoadReceiptsAsync();
        gate.SetResult();
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.Equal("1 Beleg", pos.ReceiptsCountText);
    }

    [Fact]
    public async Task Ein_waehrend_der_Suche_geleertes_Suchfeld_zeigt_wieder_den_Tag()
    {
        var gate = new TaskCompletionSource();
        var api = Api()
            .On(SearchUrl("huber"), new List<ReceiptDto> { SpaSample.Receipt() with { Number = 29 } })
            .On(CountUrl("huber"), new ReceiptCountDto(63, 2914))
            .Hold(SearchUrl("huber"), gate.Task);
        var pos = new PosViewModel(api.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.ShowReceiptsCommand.ExecuteAsync(null);
        pos.ReceiptSearch = "huber";
        await UntilAsync(() => api.Calls.Any(c => c.Route == SearchUrl("huber")));
        var days = api.Calls.Count(c => c.Route == ReceiptsUrl("2026-10-19"));

        pos.ReceiptSearch = "";
        await UntilAsync(() => api.Calls.Count(c => c.Route == ReceiptsUrl("2026-10-19")) > days);
        gate.SetResult();
        await Task.Delay(100, TestContext.Current.CancellationToken);

        Assert.Equal(("Belege heute", "1 Beleg"), (pos.ReceiptsTitle, pos.ReceiptsCountText));
        Assert.Equal(["Nr. 30"], pos.Receipts.Select(r => r.Number));
    }
}
