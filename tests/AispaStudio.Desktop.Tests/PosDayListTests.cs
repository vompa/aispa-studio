using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Suchfeld „Gast, Code oder Artikel“ über der Liste „Heute abzurechnen“ (Slice 137, Ä344).</summary>
public sealed class PosDayListTests
{
    private sealed class SampleTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => SpaSample.At(11, 40);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
    }

    private static async Task<PosViewModel> LoadedPos() => (await LoadedPosWithApi()).Pos;

    /// <summary>Gebuchter, noch nicht eingecheckter Termin von heute, wie ihn der Server unter „Später heute“ liefert.</summary>
    private static readonly AppointmentDto BookedToday = SpaSample.Paying with { Id = Guid.NewGuid(), Start = SpaSample.At(16), End = SpaSample.At(16, 45), Status = AppointmentStatus.Booked };

    [Theory]
    [InlineData(AppointmentStatus.Booked)]
    [InlineData(AppointmentStatus.NoShow)]
    public async Task Nicht_eingecheckter_Termin_in_der_Warteliste_zeigt_kein_fertig_seit(AppointmentStatus status)
    {
        var list = SpaSample.DayList();
        var booked = SpaSample.DayEntry(BookedToday with { Status = status }) with { FinishedAt = BookedToday.End };
        var stub = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna })
            .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register })
            .On("GET /api/pos/articles", SpaSample.Articles)
            .On($"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19", list with { Waiting = [.. list.Waiting, booked] })
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/bills", new List<BillDto>());
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.LoadDayAsync();

        if (status == AppointmentStatus.NoShow)
        {
            Assert.DoesNotContain(pos.Unbilled, r => r.Appointment?.Id == BookedToday.Id);
            return;
        }

        var row = Assert.Single(pos.Unbilled, r => r.Appointment?.Id == BookedToday.Id);

        Assert.False(row.HasFinishedText);
    }

    private static readonly string DayRoute = $"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19";

    private static readonly string CatalogRoute = $"GET /api/pos/locations/{SpaSample.LocationId}/catalog";

    private static PosCatalogDto CatalogWithStock(int stock) =>
        new([new(Guid.Parse("00000000-0000-0000-0000-000000000366"), "Serum", 49m, TaxCategory.Normal, null, null, stock, 8)], []);

    private static StubApi DayApi(PosDayListDto list) => new StubApi()
        .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna })
        .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register })
        .On("GET /api/pos/articles", SpaSample.Articles)
        .On(CatalogRoute, CatalogWithStock(6))
        .On(DayRoute, list)
        .On($"GET /api/pos/registers/{SpaSample.Register.Id}/bills", new List<BillDto>());

    private static string? TileStock(PosViewModel pos) => Assert.Single(pos.ArticlePanel.ArticleRows).StockText;

    [Fact]
    public async Task Given_No_Show_von_heute_When_Kassa_laedt_Then_steht_er_weder_unter_Wartet_noch_unter_Spaeter()
    {
        var list = SpaSample.DayList();
        var noShow = SpaSample.DayEntry(BookedToday with { Status = AppointmentStatus.NoShow });
        var later = SpaSample.DayEntry(BookedToday with { Id = Guid.NewGuid(), Status = AppointmentStatus.NoShow });
        var pos = new PosViewModel(DayApi(list with { Waiting = [.. list.Waiting, noShow], Later = [.. list.Later, later] }).Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.LoadDayAsync();

        Assert.NotEmpty(pos.Unbilled);
        Assert.DoesNotContain(pos.Unbilled, r => r.Appointment?.Status == AppointmentStatus.NoShow);
    }

    [Fact]
    public async Task Given_Artikel_verkauft_When_kassiert_Then_zeigt_die_Kachel_den_neuen_Bestand()
    {
        var stub = DayApi(SpaSample.DayList())
            .On("POST /api/pos/bills", SpaSample.Bill())
            .On($"POST /api/pos/bills/{SpaSample.BillId}/checkout", SpaSample.LargeReceipt());
        var pos = new PosViewModel(stub.Client(), new SampleTime(), new MemorySettingsStore());
        await pos.InitializeAsync(SpaSample.LocationId);
        Assert.Equal("noch 6", TileStock(pos));
        await pos.AddUnbilledCommand.ExecuteAsync(pos.Unbilled.First(r => r.Appointment is not null && !r.NeedsCheckIn));
        Assert.NotNull(pos.Bill);
        pos.Payments.First(p => p.Method == PaymentMethod.Card).Amount = "480";

        stub.On(CatalogRoute, CatalogWithStock(5));
        await pos.PayCommand.ExecuteAsync(null);

        Assert.Null(pos.Bill);
        Assert.Equal("noch 5", TileStock(pos));
    }

    [Fact]
    public async Task Given_Fehlerbalken_und_neuer_Bestand_When_Aktualisieren_Then_ist_der_Balken_weg_und_die_Kachel_stimmt()
    {
        var stub = DayApi(SpaSample.DayList());
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        pos.Error = "Der Gast ist noch nicht eingecheckt.";

        stub.On(CatalogRoute, CatalogWithStock(5));
        await pos.RefreshCommand.ExecuteAsync(null);

        Assert.Null(pos.Error);
        Assert.Equal("noch 5", TileStock(pos));
    }

    /// <summary>„Alle … sind abgerechnet“ ist eine Aussage über den Tag; vor dem Laden und nach einem Ladefehler kennt die Kassa ihn nicht.</summary>
    [Fact]
    public async Task Given_Tagesliste_nicht_geladen_When_Liste_leer_Then_steht_nicht_alles_ist_abgerechnet()
    {
        var stub = DayApi(new PosDayListDto([], [], [])).On(DayRoute, null, HttpStatusCode.InternalServerError);
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        Assert.False(pos.ShowAllBilled);

        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.LoadDayAsync();
        Assert.Empty(pos.Unbilled);
        Assert.False(pos.ShowAllBilled);

        stub.On(DayRoute, new PosDayListDto([], [], []));
        await pos.LoadDayAsync();
        Assert.True(pos.ShowAllBilled);
    }

    [Fact]
    public async Task Given_Kassa_war_offen_When_Rueckkehr_aus_dem_Kalender_Then_steht_der_neue_Termin_da_und_kein_alter_Fehler()
    {
        var list = SpaSample.DayList();
        var stub = DayApi(list);
        var shell = new ShellViewModel(stub.Client(), TestData.Owner(), null, new SampleTime(), new ThemeController(new MemorySettingsStore()), "Test", () => Task.CompletedTask);
        var pos = shell.Pos;
        shell.SelectedPage = shell.Pages.First(p => p.Page == pos);
        await pos.InitializeAsync(SpaSample.LocationId);
        await WaitUntilAsync(() => pos.Unbilled.Count > 0);
        Assert.DoesNotContain(pos.Unbilled, r => r.Appointment?.Id == BookedToday.Id);
        pos.Error = "Der Gast ist noch nicht eingecheckt.";

        shell.SelectedPage = shell.Pages.First(p => p.Page == shell.Calendar);
        stub.On(DayRoute, list with { Later = [.. list.Later, SpaSample.DayEntry(BookedToday)] });
        shell.SelectedPage = shell.Pages.First(p => p.Page == pos);
        await WaitUntilAsync(() => pos.Unbilled.Any(r => r.Appointment?.Id == BookedToday.Id));

        Assert.Contains(pos.Unbilled, r => r.Appointment?.Id == BookedToday.Id);
        Assert.Null(pos.Error);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 100 && !condition(); i++)
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task Nicht_eingecheckter_Termin_traegt_den_Zusatz_und_wird_erst_nach_Rueckfrage_eingecheckt_und_kassiert()
    {
        var list = SpaSample.DayList();
        var stub = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna })
            .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register })
            .On("GET /api/pos/articles", SpaSample.Articles)
            .On($"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19", list with { Later = [.. list.Later, SpaSample.DayEntry(BookedToday)] })
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/bills", new List<BillDto>())
            .On($"POST /api/appointments/{BookedToday.Id}/status", BookedToday with { Status = AppointmentStatus.CheckedIn })
            .On("POST /api/pos/bills", SpaSample.Bill());
        var dialogs = new FakeDialogs();
        var pos = new PosViewModel(stub.Client(), new SampleTime()) { Dialogs = dialogs };
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.LoadDayAsync();

        var row = Assert.Single(pos.Unbilled, r => r.Appointment?.Id == BookedToday.Id);
        Assert.True(row.NeedsCheckIn);
        Assert.EndsWith("noch nicht eingecheckt", row.SecondLine, StringComparison.Ordinal);
        Assert.Contains("noch nicht eingecheckt", row.AccessibleName, StringComparison.Ordinal);
        Assert.All(pos.Unbilled.Where(r => r != row), r => Assert.DoesNotContain("eingecheckt", r.SecondLine, StringComparison.Ordinal));

        // Ohne Antwort gilt „Abbrechen“: nichts wird gesendet.
        await pos.AddUnbilledCommand.ExecuteAsync(row);
        Assert.Equal("Einchecken und kassieren?", Assert.Single(dialogs.Asked).Title);
        Assert.Equal("Der Termin wird eingecheckt und auf die Rechnung gelegt.", dialogs.Asked[0].Message);
        Assert.Equal("Einchecken und kassieren", dialogs.Asked[0].ConfirmText);
        Assert.DoesNotContain(stub.Calls, c => c.Route.StartsWith("POST ", StringComparison.Ordinal));

        dialogs.Answer(ConfirmChoice.Confirmed);
        await pos.AddUnbilledCommand.ExecuteAsync(row);

        dialogs.AssertRules();
        Assert.Equal([$"POST /api/appointments/{BookedToday.Id}/status", "POST /api/pos/bills"],
            stub.Calls.Where(c => c.Route.StartsWith("POST ", StringComparison.Ordinal)).Select(c => c.Route));
        Assert.NotNull(pos.Bill);
    }

    private static async Task<(PosViewModel Pos, StubApi Stub, Services.ApiClient Api, UnbilledItem Row)> PosWithBookedTodayAsync(CashRegisterDto? register = null)
    {
        var list = SpaSample.DayList();
        var stub = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna })
            .On("GET /api/pos/registers", new List<CashRegisterDto> { register ?? SpaSample.Register })
            .On("GET /api/pos/articles", SpaSample.Articles)
            .On($"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19", list with { Later = [.. list.Later, SpaSample.DayEntry(BookedToday)] })
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/bills", new List<BillDto>())
            .On($"POST /api/appointments/{BookedToday.Id}/status", BookedToday with { Status = AppointmentStatus.CheckedIn })
            .On("POST /api/pos/bills", SpaSample.Bill());
        var api = stub.Client();
        var pos = new PosViewModel(api, new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.LoadDayAsync();
        return (pos, stub, api, Assert.Single(pos.Unbilled, r => r.Appointment?.Id == BookedToday.Id));
    }

    [Fact]
    public async Task Given_Verbindung_schon_weg_When_Termin_auf_die_Rechnung_Then_keine_Rueckfrage_und_Hinweis_mit_Weg()
    {
        var (pos, stub, api, row) = await PosWithBookedTodayAsync();
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);
        pos.Dialogs = dialogs;
        stub.Down = true;
        await api.GetAsync<List<LocationDto>>("api/locations", TestContext.Current.CancellationToken);
        Assert.True(api.IsOffline);

        await pos.AddUnbilledCommand.ExecuteAsync(row);

        Assert.Empty(dialogs.Asked);
        Assert.Equal("Kassieren braucht eine Verbindung. Verbindung prüfen und erneut versuchen.", pos.Error);
        Assert.False(pos.IsWorking);
    }

    [Fact]
    public async Task Given_langsamer_Server_When_Einchecken_und_kassieren_Then_zeigt_die_Kassa_Fortschritt_bis_zur_Antwort()
    {
        var (pos, stub, _, row) = await PosWithBookedTodayAsync();
        pos.Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);
        var gate = new TaskCompletionSource();
        stub.Hold($"POST /api/appointments/{BookedToday.Id}/status", gate.Task);

        var running = pos.AddUnbilledCommand.ExecuteAsync(row);
        for (var i = 0; i < 100 && !stub.Calls.Any(c => c.Route.EndsWith("/status", StringComparison.Ordinal)); i++)
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        Assert.True(pos.IsWorking);
        gate.SetResult();
        await running;
        Assert.False(pos.IsWorking);
        Assert.NotNull(pos.Bill);
    }

    [Fact]
    public async Task Given_Verbindung_bricht_beim_Einchecken_ab_When_Aufruf_scheitert_Then_Fehler_ohne_Systemtext_und_kein_Fortschritt_mehr()
    {
        var (pos, stub, _, row) = await PosWithBookedTodayAsync();
        pos.Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);
        stub.Down = true;

        await pos.AddUnbilledCommand.ExecuteAsync(row);

        Assert.Equal("Keine Verbindung. Verbindung prüfen und erneut versuchen.", pos.Error);
        Assert.False(pos.IsWorking);
        Assert.Null(pos.Bill);
    }

    [Fact]
    public async Task Given_Warnung_der_Kasse_When_Verbindung_weg_Then_steht_die_Warnung_hinter_dem_Offline_Banner_und_kommt_zurueck()
    {
        var (pos, stub, api, _) = await PosWithBookedTodayAsync(SpaSample.Register with { Warnings = ["Signatur nicht verfügbar."] });
        Assert.True(pos.ShowWarning);

        stub.Down = true;
        await api.GetAsync<List<LocationDto>>("api/locations", TestContext.Current.CancellationToken);
        Assert.False(pos.ShowWarning);
        Assert.Equal("Signatur nicht verfügbar.", pos.Warning);

        stub.Down = false;
        await api.GetAsync<List<LocationDto>>("api/locations", TestContext.Current.CancellationToken);
        Assert.True(pos.ShowWarning);
    }

    private static async Task<(PosViewModel Pos, StubApi Api)> LoadedPosWithApi()
    {
        var stub = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna })
            .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register })
            .On("GET /api/pos/articles", SpaSample.Articles)
            .On($"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19", SpaSample.DayList(SpaSample.UnbilledVisits()))
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/bills", new List<BillDto>());
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.LoadDayAsync();
        return (pos, stub);
    }

    private static readonly string DayListRoute = $"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19";

    private static StubApi WithArticleRoutes(StubApi api) => api
        .On("GET /api/pos/articles/by-barcode?code=111", SpaSample.Articles[0])
        .On("POST /api/pos/bills", SpaSample.Bill(withArticle: false))
        .On($"POST /api/pos/bills/{SpaSample.BillId}/lines", SpaSample.Bill());

    /// <summary>Wartet, bis die Anfrage <paramref name="count"/>-mal beim Server angekommen ist (die Antwort hält der Test zurück).</summary>
    private static async Task Arrived(StubApi api, string route, int count)
    {
        var limit = DateTime.UtcNow.AddSeconds(10);
        while (api.Calls.ToList().Count(c => c.Route == route) < count)
        {
            Assert.True(DateTime.UtcNow < limit, $"Die Anfrage {route} kam nicht an.");
            await Task.Yield();
        }
    }

    [Fact]
    public async Task Ein_Code_der_waehrend_des_Hinzufuegens_eines_gescannten_Artikels_ins_Suchfeld_kommt_bleibt_stehen()
    {
        var (pos, api) = await LoadedPosWithApi();
        var slowLine = new TaskCompletionSource();
        var lines = $"POST /api/pos/bills/{SpaSample.BillId}/lines";
        WithArticleRoutes(api).Hold(lines, slowLine.Task);
        pos.ScanText = "111";

        var scan = pos.ScanCommand.ExecuteAsync(null);
        await Arrived(api, lines, 1);
        // Der Scanner tippt schon den nächsten Code, der Server hat den ersten Artikel noch nicht bestätigt.
        pos.ScanText = "222";
        slowLine.SetResult();
        await scan;

        Assert.NotNull(pos.Bill);
        Assert.Equal("222", pos.ScanText);
    }

    /// <summary>Ein Scan, wie ihn das Suchfeld auslöst: Text tippen, dann Enter; das Enter wirkt nur, wenn der Befehl es annimmt.</summary>
    private static Task Scan(PosViewModel pos, string code)
    {
        pos.ScanText += code;
        return pos.ScanCommand.CanExecute(null) ? pos.ScanCommand.ExecuteAsync(null) : Task.CompletedTask;
    }

    [Fact]
    public async Task Drei_schnelle_Scans_kommen_in_ihrer_Reihenfolge_auf_die_Rechnung_und_solange_laesst_sich_nicht_bezahlen()
    {
        var (pos, api) = await LoadedPosWithApi();
        var slow = new TaskCompletionSource();
        const string First = "GET /api/pos/articles/by-barcode?code=111";
        WithArticleRoutes(api)
            .On("GET /api/pos/articles/by-barcode?code=222", SpaSample.Articles[1])
            .On("GET /api/pos/articles/by-barcode?code=333", SpaSample.Articles[2])
            .Hold(First, slow.Task);
        await pos.AddArticleCommand.ExecuteAsync(SpaSample.Articles[0]);
        pos.Payments.First(p => p.Method == PaymentMethod.Card).Amount = "138,80";
        Assert.True(pos.PayCommand.CanExecute(null));
        api.Calls.Clear();

        var first = Scan(pos, "111");
        await Arrived(api, First, 1);
        var second = Scan(pos, "222");
        var third = Scan(pos, "333");
        Assert.Equal("", pos.ScanText);
        // Bezahlt wird erst die vollständige Rechnung: Ein wartender Artikel käme sonst auf die nächste.
        Assert.False(pos.PayCommand.CanExecute(null));
        slow.SetResult();
        await Task.WhenAll(first, second, third);

        var added = api.Calls.Where(c => c.Route.EndsWith("/lines", StringComparison.Ordinal))
            .Select(c => System.Text.Json.JsonSerializer.Deserialize<BillLineInput>(c.Body!, ApiClient.Json)!.ArticleId);
        Assert.Equal(SpaSample.Articles.Take(3).Select(a => (Guid?)a.Id), added);
        // Jede neue Position leert die Beträge; mit dem neuen Betrag geht „Bezahlen“ wieder.
        pos.Payments.First(p => p.Method == PaymentMethod.Card).Amount = "138,80";
        Assert.True(pos.PayCommand.CanExecute(null));
    }

    [Fact]
    public async Task Ein_unbekannter_Code_bleibt_gemeldet_auch_wenn_der_naechste_Scan_schon_wartet_und_gelingt()
    {
        var (pos, api) = await LoadedPosWithApi();
        var slow = new TaskCompletionSource();
        const string Unknown = "GET /api/pos/articles/by-barcode?code=999";
        WithArticleRoutes(api).On(Unknown, null, System.Net.HttpStatusCode.NotFound).Hold(Unknown, slow.Task);

        var first = Scan(pos, "999");
        await Arrived(api, Unknown, 1);
        var second = Scan(pos, "111");
        slow.SetResult();
        await Task.WhenAll(first, second);

        Assert.NotNull(pos.Bill);
        Assert.Contains("999", pos.Error, StringComparison.Ordinal);
        // Der nächste einzelne Scan beginnt ohne die alte Meldung.
        await Scan(pos, "111");
        Assert.Null(pos.Error);
    }

    [Fact]
    public async Task Nach_einer_Wahl_aus_der_Liste_verschwindet_nur_der_Suchtext_der_Wahl_spaeter_Getipptes_bleibt()
    {
        var (pos, api) = await LoadedPosWithApi();
        WithArticleRoutes(api);
        var loads = api.Calls.Count(c => c.Route == DayListRoute);
        var slowDay = new TaskCompletionSource();
        api.Hold(DayListRoute, slowDay.Task);
        pos.ScanText = "massage";

        var choice = pos.AddArticleCommand.ExecuteAsync(SpaSample.Articles[0]);
        await Arrived(api, DayListRoute, loads + 1);
        // Die Rechnung steht schon, nur die Tagesliste lädt noch: der nächste Code wird gescannt.
        pos.ScanText = "222";
        slowDay.SetResult();
        await choice;

        Assert.NotNull(pos.Bill);
        Assert.Equal("222", pos.ScanText);

        // Ohne Eingabe dazwischen leert die Wahl das Suchfeld wie bisher.
        pos.ScanText = "massage";
        await pos.AddArticleCommand.ExecuteAsync(SpaSample.Articles[0]);
        Assert.Equal("", pos.ScanText);
    }

    [Fact]
    public async Task Enter_im_Suchfeld_ohne_gewaehlte_Zeile_sucht_den_Text_als_Code_und_setzt_keinen_Gast_auf_die_Rechnung()
    {
        var (pos, api) = await LoadedPosWithApi();
        pos.ScanText = "gerhard";
        Assert.Single(pos.Unbilled);

        await pos.ScanCommand.ExecuteAsync(null);

        Assert.Contains(api.Calls, c => c.Route == "GET /api/pos/articles/by-barcode?code=gerhard");
        Assert.DoesNotContain(api.Calls, c => c.Route.StartsWith("POST ", StringComparison.Ordinal));
        Assert.Contains("gehört zu keinem Artikel", pos.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Suche_nach_Gast_zeigt_nur_passende_Zeilen_und_Artikel_nach_Name()
    {
        var pos = await LoadedPos();
        var all = pos.Unbilled.Count;
        Assert.True(all > 1);

        pos.ScanText = "gerhard";
        Assert.Equal(["Gerhard Lang"], pos.Unbilled.Select(u => u.Customer));
        Assert.Empty(pos.ArticleHits);
        Assert.Equal("Später heute", pos.Unbilled[0].GroupTitle);

        pos.ScanText = "Verleih";
        Assert.Empty(pos.Unbilled);
        Assert.Equal(["Bademantel-Verleih", "Saunatuch-Verleih"], pos.ArticleHits.Select(a => a.Name));
        Assert.False(pos.ShowNoHits);

        pos.ScanText = "xyz";
        Assert.Empty(pos.Unbilled);
        Assert.Empty(pos.ArticleHits);
        Assert.True(pos.ShowNoHits);

        pos.ScanText = "";
        Assert.Equal(all, pos.Unbilled.Count);
        Assert.Empty(pos.ArticleHits);
    }
}
