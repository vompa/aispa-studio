using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Kassa nach Storno und beim Verlust der Verbindung: die Listen zeigen sofort den Stand (T-255).</summary>
public sealed class PosReconnectTests
{
    private sealed class SampleTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => SpaSample.At(11, 40);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
    }

    private static string DayListRoute => $"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19";

    private static string BillsRoute => $"GET /api/pos/registers/{SpaSample.Register.Id}/bills";

    private static StubApi Api(PosDayListDto day) => new StubApi()
        .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna })
        .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register })
        .On("GET /api/pos/articles", SpaSample.Articles)
        .On(DayListRoute, day)
        .On(BillsRoute, new List<BillDto>());

    [Fact]
    public async Task Nach_dem_Storno_steht_die_wieder_offene_Rechnung_sofort_da()
    {
        var original = SpaSample.Receipt();
        var stub = Api(SpaSample.DayList())
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/receipts?date=2026-10-19", new List<ReceiptDto> { original })
            .On($"POST /api/pos/receipts/{original.Id}/void", original with { Id = Guid.NewGuid(), Kind = ReceiptKind.Void, VoidsReceiptId = original.Id });
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.LoadReceiptsAsync();
        Assert.Empty(pos.OpenBills);

        stub.On(BillsRoute, new List<BillDto> { SpaSample.Bill() });
        pos.VoidReasonInput = "Falsche Behandlung";
        await pos.VoidReceiptCommand.ExecuteAsync(null);

        Assert.Single(pos.OpenBills);
    }

    [Fact]
    public async Task Der_Hinweis_nennt_alle_vorgemerkten_Gaeste_solange_die_Rechnung_steht()
    {
        // Given zwei gebuchte Termine und dazwischen ein schon eingecheckter; der Server ist weg
        var first = SpaSample.Paying with { Status = AppointmentStatus.Booked };
        var checkedIn = first with { Id = Guid.NewGuid(), CustomerName = "Eva Eingecheckt", Status = AppointmentStatus.CheckedIn };
        var second = first with { Id = Guid.NewGuid(), CustomerName = "Zoe Zweite" };
        var stub = Api(new PosDayListDto([], [SpaSample.DayEntry(first), SpaSample.DayEntry(checkedIn), SpaSample.DayEntry(second)], []));
        var cache = new OfflineCache(new MemoryOfflineStore(), new SampleTime()) { Tenant = TestData.Owner().Access!.TenantId };
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed).Answer(ConfirmChoice.Confirmed);
        var pos = new PosViewModel(stub.Client(cache), new SampleTime()) { Dialogs = dialogs };
        await pos.InitializeAsync(SpaSample.LocationId);
        var rows = pos.Unbilled.ToDictionary(r => r.Appointment!.Id);
        stub.Down = true;

        // When alle drei nacheinander auf dieselbe Rechnung kommen
        await pos.AddUnbilledCommand.ExecuteAsync(rows[first.Id]);
        await pos.AddUnbilledCommand.ExecuteAsync(rows[checkedIn.Id]);
        Assert.Contains(first.CustomerName, pos.CheckInNotice ?? "", StringComparison.Ordinal);
        await pos.AddUnbilledCommand.ExecuteAsync(rows[second.Id]);

        // Then nennt die Leiste beide vorgemerkten Gäste
        Assert.Equal(2, cache.Pending.Count);
        Assert.Contains(first.CustomerName, pos.CheckInNotice!, StringComparison.Ordinal);
        Assert.Contains(second.CustomerName, pos.CheckInNotice!, StringComparison.Ordinal);
        Assert.StartsWith(pos.CheckInNotice!, pos.SubstituteMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ohne_Verbindung_wird_das_Einchecken_vorgemerkt_und_der_bezahlte_Termin_steht_unter_Erledigt()
    {
        // Given ein gebuchter Termin in „Heute abzurechnen“; der Server fällt weg, bevor die App es bemerkt hat
        var booked = SpaSample.Paying with { Status = AppointmentStatus.Booked };
        var stub = Api(new PosDayListDto([], [SpaSample.DayEntry(booked)], []));
        var cache = new OfflineCache(new MemoryOfflineStore(), new SampleTime()) { Tenant = TestData.Owner().Access!.TenantId };
        var api = stub.Client(cache);
        var pos = new PosViewModel(api, new SampleTime()) { Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed) };
        await pos.InitializeAsync(SpaSample.LocationId);
        var row = Assert.Single(pos.Unbilled);
        stub.Down = true;
        Assert.False(api.IsOffline);

        // When „Einchecken und kassieren“
        await pos.AddUnbilledCommand.ExecuteAsync(row);

        // Then ist das Einchecken vorgemerkt, die Rechnung liegt da, ohne Fehlerleiste
        Assert.Equal($"api/appointments/{booked.Id}/status", Assert.Single(cache.Pending).Path);
        Assert.Null(pos.Error);
        Assert.True(pos.IsSubstitute);
        Assert.StartsWith(pos.CheckInNotice!, pos.SubstituteMessage, StringComparison.Ordinal);
        Assert.Contains(booked.CustomerName, pos.CheckInNotice, StringComparison.Ordinal);

        // When bar bezahlt wird, Then steht der Termin sofort unter „Erledigt“
        pos.FillRestCommand.Execute(pos.Payments.First(p => p.Method == PaymentMethod.Cash));
        await pos.PayCommand.ExecuteAsync(null);
        Assert.Empty(pos.Unbilled);
        Assert.Equal(booked.CustomerName, Assert.Single(pos.Done).Customer);

        // And auch das Neuladen aus dem lokalen Stand holt ihn nicht zurück
        await pos.LoadDayAsync();
        Assert.Empty(pos.Unbilled);
        Assert.Single(pos.Done);
    }

    private const string CreateBill = "POST /api/pos/bills";

    private static string CheckInRoute(AppointmentDto appointment) => $"POST /api/appointments/{appointment.Id}/status";

    /// <summary>Ein gebuchter Termin, ohne Verbindung eingecheckt, mit zwei Stück eines Artikels auf der Rechnung am Gerät; 200 bar und 5 Trinkgeld sind eingetippt.</summary>
    private static async Task<(PosViewModel Pos, StubApi Stub, ApiClient Api, OfflineCache Cache, AppointmentDto Booked, FakeDialogs Dialogs)> StartedOfflineAsync()
    {
        var booked = SpaSample.Paying with { Status = AppointmentStatus.Booked };
        var stub = Api(new PosDayListDto([], [SpaSample.DayEntry(booked)], []));
        var cache = new OfflineCache(new MemoryOfflineStore(), new SampleTime()) { Tenant = TestData.Owner().Access!.TenantId };
        var api = stub.Client(cache);
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed).Answer(ConfirmChoice.Confirmed);
        var pos = new PosViewModel(api, new SampleTime()) { Dialogs = dialogs };
        await pos.InitializeAsync(SpaSample.LocationId);
        stub.Down = true;
        await pos.AddUnbilledCommand.ExecuteAsync(Assert.Single(pos.Unbilled));
        await pos.AddArticleCommand.ExecuteAsync(SpaSample.Articles[0]);
        await pos.AddArticleCommand.ExecuteAsync(SpaSample.Articles[0]);
        pos.Payments.First(p => p.Method == PaymentMethod.Cash).Amount = "200";
        pos.TipText = "5";
        Assert.True(pos.IsSubstitute);
        return (pos, stub, api, cache, booked, dialogs);
    }

    /// <summary>Die Kassa übernimmt die gesendete Rechnung unter derselben Id, mit <paramref name="discount"/> Rabatt aus der Kundenkartei.</summary>
    private static object Accept(string? body, BillDto local, decimal discount = 0)
    {
        var input = System.Text.Json.JsonSerializer.Deserialize<BillInput>(body!, ApiClient.Json)!;
        return local with { Id = input.Id!.Value, Open = local.Open - discount, Lines = [.. local.Lines.Select(l => l with { TaxPercent = 20 })] };
    }

    [Fact]
    public async Task Wieder_verbunden_wird_aus_der_offline_begonnenen_Rechnung_eine_normale_und_die_Eingaben_bleiben()
    {
        // Given eine ohne Verbindung begonnene Rechnung; der Server ist wieder da
        var (pos, stub, api, cache, booked, _) = await StartedOfflineAsync();
        var local = pos.Bill!;
        stub.Down = false;
        stub.On(CheckInRoute(booked), booked with { Status = AppointmentStatus.CheckedIn })
            .OnJson(CreateBill, body => Accept(body, local, discount: 9m))
            .On("GET /api/system/status", new { })
            .On(DayListRoute, SpaSample.DayList());
        await api.GetAsync<object>("api/system/status", TestContext.Current.CancellationToken);

        // When das Einchecken noch nicht gesendet ist, Then bleibt die Rechnung am Gerät
        await pos.ResumeAfterOutageAsync();
        Assert.True(pos.IsSubstitute);
        Assert.DoesNotContain(stub.Calls, c => c.Route == CreateBill);

        // When der Abgleich durch ist
        await api.SyncAsync(TestContext.Current.CancellationToken);
        await pos.ResumeAfterOutageAsync();

        // Then ist es eine Rechnung der Kassa mit Termin, zwei Artikeln und Steuersatz
        Assert.False(pos.IsSubstitute);
        Assert.Null(pos.Error);
        Assert.Equal(local.Id, pos.Bill!.Id);
        Assert.All(pos.Lines, l => Assert.Contains("20", l.Tax, StringComparison.Ordinal));
        var sent = System.Text.Json.JsonSerializer.Deserialize<BillInput>(stub.Calls.Last(c => c.Route == CreateBill).Body!, ApiClient.Json)!;
        Assert.Equal((booked.Id, 2), (Assert.Single(sent.AppointmentIds), Assert.Single(sent.Articles!).Quantity));
        Assert.True(stub.Calls.FindLastIndex(c => c.Route == CheckInRoute(booked)) < stub.Calls.FindLastIndex(c => c.Route == CreateBill));

        // And Betrag und Trinkgeld stehen noch da, der Hinweis nennt den neuen offenen Betrag, die Tagesliste ist neu
        Assert.Equal(("200", "5"), (pos.Payments.First(p => p.Method == PaymentMethod.Cash).Amount, pos.TipText));
        Assert.Contains("statt", pos.TakenOverNotice!, StringComparison.Ordinal);
        Assert.DoesNotContain(pos.Unbilled, r => r.Appointment?.Id == booked.Id);
        Assert.Empty(cache.Pending);
    }

    [Fact]
    public async Task Bezahlen_mit_Verbindung_gibt_keinen_Ersatzbeleg_aus_bei_einem_Serverfehler_schon_und_Vorgemerktes_bleibt()
    {
        // Given die Verbindung steht wieder, der Server antwortet aber mit 503
        var (pos, stub, api, cache, booked, _) = await StartedOfflineAsync();
        var local = pos.Bill!;
        stub.Down = false;
        stub.On("GET /api/system/status", new { title = "Wartung" }, System.Net.HttpStatusCode.ServiceUnavailable)
            .On(CheckInRoute(booked), new { title = "Wartung" }, System.Net.HttpStatusCode.ServiceUnavailable)
            .On(CreateBill, new { title = "Wartung" }, System.Net.HttpStatusCode.ServiceUnavailable);
        await api.GetAsync<object>("api/system/status", TestContext.Current.CancellationToken);
        Assert.False(api.IsOffline);

        // When bezahlt wird, Then entsteht der Ersatzbeleg, und das Einchecken wartet weiter
        await pos.PayCommand.ExecuteAsync(null);
        Assert.True(pos.Receipt!.IsSubstitute);
        Assert.Empty(cache.Failed);
        Assert.Equal(2, cache.Pending.Count);
        Assert.Contains(local.Id.ToString(), cache.Pending[^1].Body, StringComparison.Ordinal);

        // Given dieselbe Lage, aber die Kassa arbeitet
        var (second, open, client, queue, guest, _) = await StartedOfflineAsync();
        var started = second.Bill!;
        open.Down = false;
        open.On("GET /api/system/status", new { }).On(CheckInRoute(guest), guest with { Status = AppointmentStatus.CheckedIn })
            .OnJson(CreateBill, body => Accept(body, started))
            .On($"POST /api/pos/bills/{started.Id}/checkout", SpaSample.Receipt());
        await client.GetAsync<object>("api/system/status", TestContext.Current.CancellationToken);

        // When bezahlt wird, Then übernimmt die Kassa zuerst die Rechnung; erst der nächste Klick kassiert, ohne Ersatzbeleg
        await second.PayCommand.ExecuteAsync(null);
        Assert.Null(second.Receipt);
        Assert.False(second.IsSubstitute);
        await second.PayCommand.ExecuteAsync(null);
        Assert.False(second.Receipt!.IsSubstitute);
        Assert.Empty(queue.Pending);
    }

    [Fact]
    public async Task Lehnt_die_Kassa_ab_bleibt_die_Rechnung_am_Geraet_mit_Grund_und_es_gibt_keinen_zweiten_Versuch_von_selbst()
    {
        var (pos, stub, api, cache, booked, _) = await StartedOfflineAsync();
        stub.Down = false;
        stub.On("GET /api/system/status", new { }).On(CheckInRoute(booked), booked with { Status = AppointmentStatus.CheckedIn })
            .On(CreateBill, new { title = "Dieser Termin steht schon auf einer Rechnung." }, System.Net.HttpStatusCode.Conflict);
        await api.SyncAsync(TestContext.Current.CancellationToken);
        var before = stub.Calls.Count(c => c.Route == CreateBill);

        await pos.ResumeAfterOutageAsync();
        await pos.ResumeAfterOutageAsync();

        Assert.Equal(before + 1, stub.Calls.Count(c => c.Route == CreateBill));
        Assert.True(pos.IsSubstitute);
        Assert.Equal(2, pos.Lines.Count);
        Assert.Contains("schon auf einer Rechnung", pos.Error!, StringComparison.Ordinal);

        // And auch Bezahlen gibt dann keinen Ersatzbeleg aus
        await pos.PayCommand.ExecuteAsync(null);
        Assert.Null(pos.Receipt);
        Assert.Empty(cache.Pending);
    }

    [Fact]
    public async Task Ein_zweiter_Klick_auf_denselben_Termin_merkt_das_Einchecken_nicht_noch_einmal_vor()
    {
        var (pos, _, _, cache, booked, dialogs) = await StartedOfflineAsync();

        await pos.AddUnbilledCommand.ExecuteAsync(pos.Unbilled.Single(r => r.Appointment?.Id == booked.Id));

        Assert.Single(cache.Pending);
        Assert.Single(dialogs.Asked);
        Assert.Equal("Der Termin steht schon auf der Rechnung.", pos.Error);
    }

    /// <summary>Eine geparkte Rechnung der Kassa ohne Termin, mit Artikel und Gutschein.</summary>
    private static BillDto Parked()
    {
        var bill = SpaSample.Bill(voucher: 50m);
        var lines = bill.Lines.Where(l => l.Kind != BillLineKind.Appointment).ToList();
        return bill with { CustomerId = null, CustomerName = null, Lines = lines, Total = lines.Sum(l => l.Amount), Open = lines.Sum(l => l.Amount) };
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Eine_geparkte_Rechnung_oeffnet_erst_nach_der_Uebernahme_und_wird_nie_ueberschrieben(bool accepted)
    {
        // Given eine Rechnung am Gerät, die Verbindung ist zurück, links steht eine geparkte Rechnung der Kassa
        var parked = Parked();
        var (pos, stub, api, _, booked, _) = await StartedOfflineAsync();
        var local = pos.Bill!;
        stub.Down = false;
        stub.On("GET /api/system/status", new { }).On(CheckInRoute(booked), booked with { Status = AppointmentStatus.CheckedIn })
            .On($"GET /api/pos/bills/{parked.Id}", parked).On(BillsRoute, new List<BillDto> { parked });
        _ = accepted ? stub.OnJson(CreateBill, body => Accept(body, local))
            : stub.On(CreateBill, new { title = "Dieser Termin steht schon auf einer Rechnung." }, System.Net.HttpStatusCode.Conflict);
        await api.GetAsync<object>("api/system/status", TestContext.Current.CancellationToken);
        await pos.LoadDayAsync();

        // When sie geöffnet wird und danach der Durchgang der Shell kommt
        await pos.OpenBillByIdAsync(parked.Id);
        await pos.ResumeAfterOutageAsync();

        // Then ist sie offen, oder die vom Gerät bleibt mit Grund stehen; mit ihrer Id geht nie etwas hinaus
        Assert.Equal(accepted ? parked.Id : local.Id, pos.Bill!.Id);
        Assert.Equal(!accepted, pos.IsSubstitute);
        Assert.Equal(accepted, pos.Error is null);
        Assert.DoesNotContain(stub.Calls, c => c is { Route: CreateBill, Body: { } body } && body.Contains(parked.Id.ToString(), StringComparison.Ordinal));
    }

    [Fact]
    public async Task Nach_verlorener_Antwort_bleibt_die_Uebernahme_faellig_und_Verwerfen_raeumt_auch_an_der_Kassa_auf()
    {
        var (pos, stub, api, _, booked, _) = await StartedOfflineAsync();
        var local = pos.Bill!;
        stub.Down = false;
        stub.On("GET /api/system/status", new { }).On(CheckInRoute(booked), booked with { Status = AppointmentStatus.CheckedIn })
            .On(CreateBill, new { title = "Wartung" }, System.Net.HttpStatusCode.ServiceUnavailable)
            .On($"DELETE /api/pos/bills/{local.Id}?takenOver=true", null, System.Net.HttpStatusCode.NoContent);
        await api.SyncAsync(TestContext.Current.CancellationToken);
        var before = stub.Calls.Count(c => c.Route == CreateBill);

        await pos.ResumeAfterOutageAsync();
        Assert.NotNull(pos.Error);
        await pos.ResumeAfterOutageAsync();
        Assert.Equal(before + 2, stub.Calls.Count(c => c.Route == CreateBill));

        await pos.DiscardBillCommand.ExecuteAsync(null);
        Assert.Null(pos.Bill);
        Assert.Null(pos.Error);
        Assert.Contains(stub.Calls, c => c.Route == $"DELETE /api/pos/bills/{local.Id}?takenOver=true");
    }

    [Fact]
    public async Task Klicks_waehrend_der_Uebernahme_gehen_nicht_verloren_und_ein_spaeter_Serverfehler_gibt_keinen_Ersatzbeleg_aus()
    {
        // Given „Bezahlen“ wartet auf den Server, währenddessen übernimmt der Durchgang der Shell
        var (pos, stub, api, cache, booked, _) = await StartedOfflineAsync();
        var local = pos.Bill!;
        var article = pos.Lines.Single(l => l.Line.Kind == BillLineKind.Article);
        stub.Down = false;
        var status = new TaskCompletionSource();
        var create = new TaskCompletionSource();
        var more = local.Lines.Single(l => l.Kind == BillLineKind.Article);
        stub.On("GET /api/system/status", new { title = "Wartung" }, System.Net.HttpStatusCode.ServiceUnavailable).Hold("GET /api/system/status", status.Task)
            .On(CheckInRoute(booked), booked with { Status = AppointmentStatus.CheckedIn })
            .OnJson(CreateBill, body => Accept(body, local)).Hold(CreateBill, create.Task)
            .On($"PUT /api/pos/bills/{local.Id}/lines/{more.Id}/quantity", local with { Lines = [.. local.Lines.Select(l => l.Id == more.Id ? l with { Quantity = 3 } : l)] });
        await api.SyncAsync(TestContext.Current.CancellationToken);
        var pay = pos.PayCommand.ExecuteAsync(null);
        var resume = pos.ResumeAfterOutageAsync();

        // When jemand die Menge erhöht und danach die Antwort auf „Bezahlen“ mit 503 kommt
        var click = pos.IncreaseCommand.ExecuteAsync(article);
        create.SetResult();
        await resume;
        await click;
        status.SetResult();
        await pay;

        // Then gilt die neue Menge, und es gibt keinen Ersatzbeleg für die übernommene Rechnung
        Assert.Equal(3, pos.Lines.Single(l => l.Line.Kind == BillLineKind.Article).Line.Quantity);
        Assert.Null(pos.Receipt);
        Assert.Empty(cache.Pending);
    }

    [Fact]
    public async Task Mit_Verbindung_checkt_die_Kassa_ein_auch_wenn_das_Einchecken_einer_anderen_Person_noch_wartet()
    {
        var booked = SpaSample.Paying with { Status = AppointmentStatus.Booked };
        var stub = Api(new PosDayListDto([], [SpaSample.DayEntry(booked)], []));
        var cache = new OfflineCache(new MemoryOfflineStore(), new SampleTime()) { User = new OfflineUser("anna", "Anna"), Tenant = TestData.Owner().Access!.TenantId };
        var api = stub.Client(cache);
        var pos = new PosViewModel(api, new SampleTime()) { Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed).Answer(ConfirmChoice.Confirmed).Answer(ConfirmChoice.Confirmed) };
        await pos.InitializeAsync(SpaSample.LocationId);
        var row = Assert.Single(pos.Unbilled);
        stub.Down = true;
        await pos.AddUnbilledCommand.ExecuteAsync(row);
        var started = pos.Bill!.Id;
        await pos.DiscardBillCommand.ExecuteAsync(null);
        Assert.Single(cache.Pending);

        // Ohne Verbindung merkt Ben sein eigenes Einchecken vor: Annas sendet der Abgleich nicht
        cache.User = new OfflineUser("ben", "Ben");
        await pos.AddUnbilledCommand.ExecuteAsync(row);
        Assert.Equal(["anna", "ben"], cache.Pending.Select(p => p.UserId));
        await pos.DiscardBillCommand.ExecuteAsync(null);
        cache.Complete(cache.Pending[^1].Id, null);
        stub.Down = false;
        stub.On("GET /api/system/status", new { }).On(CheckInRoute(booked), booked with { Status = AppointmentStatus.CheckedIn }).On(CreateBill, SpaSample.Bill());
        await api.GetAsync<object>("api/system/status", TestContext.Current.CancellationToken);
        var before = stub.Calls.Count(c => c.Route == CheckInRoute(booked));
        await pos.AddUnbilledCommand.ExecuteAsync(row);

        Assert.Equal(before + 1, stub.Calls.Count(c => c.Route == CheckInRoute(booked)));
        Assert.NotNull(pos.Bill);

        // And der Durchgang räumt die ohne Verbindung verworfene Rechnung auch an der Kassa auf
        await pos.ResumeAfterOutageAsync();
        Assert.Contains(stub.Calls, c => c.Route == $"DELETE /api/pos/bills/{started}?takenOver=true");
    }
}
