using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;
using static AispaStudio.Desktop.Tests.StockSample;

namespace AispaStudio.Desktop.Tests;

/// <summary>Das Lager folgt Buchungen von anderen Geräten, ohne einer Eingabe etwas wegzunehmen (T-419).</summary>
public sealed class StockRefreshTests
{
    private static readonly string OverviewRoute = $"GET {Route()}";

    private static readonly CurrentUser BookingOnly =
        new("u9", "rita@aispa.test", "Rita", 1, new CurrentAccess(Guid.NewGuid(), "Test-Spa", StaffRole.Reception, true, []), null, [AccessRight.Book]);

    /// <summary>Das Lager mit einer Menge, die andere Geräte ändern; die Uhr läuft nur, wenn der Test sie stellt.</summary>
    private sealed class Lager
    {
        public decimal Oil { get; set; } = 10m;

        public FakeLive Live { get; } = new();

        public ActivityTests.TimerTime Time { get; } = new(new DateTimeOffset(2027, 3, 1, 12, 0, 0, TimeSpan.Zero));

        public StubApi Api { get; private set; } = null!;

        public StockViewModel Stock { get; private set; } = null!;

        public decimal Shown => Stock.OverviewData!.Items.Single(i => i.ItemId == OilId).Quantity;

        public int Loads => Api.Calls.Count(c => c.Route == OverviewRoute);

        public static async Task<Lager> OpenAsync(CurrentUser? user = null, bool two = false, PurchaseOrderDto? order = null, bool shown = true)
        {
            var lager = new Lager();
            lager.Api = StockSample.Api(oil: () => lager.Oil, two: two, startOrder: order);
            lager.Stock = new StockViewModel(lager.Api.Client(), user ?? TestData.Owner(), lager.Time, lager.Live) { Dialogs = new FakeDialogs() };
            await lager.Live.WatchAsync(Vienna.Id);
            await lager.Stock.EnsureLoadedAsync();
            lager.Stock.IsShown = shown;
            return lager;
        }

        /// <summary>Am Handy kommt Ware herein; der Server meldet es.</summary>
        public void Deliver(decimal quantity)
        {
            Oil += quantity;
            Live.SendOperationsChanged(OperationsChangeKind.Stock);
        }

        public void Settle() => Time.Advance(StockViewModel.LivePause);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Buchungen_von_anderen_Geraeten_erscheinen_nach_einer_Sekunde_mit_einem_Laden(bool owner)
    {
        var lager = await Lager.OpenAsync(owner ? null : BookingOnly);
        var before = lager.Loads;

        lager.Deliver(2);
        lager.Deliver(2);
        lager.Deliver(1);
        Assert.Equal(10m, lager.Shown);
        lager.Settle();

        Assert.Equal(15m, lager.Shown);
        Assert.Equal(before + 1, lager.Loads);
    }

    [Theory]
    [InlineData("count")]
    [InlineData("booking")]
    [InlineData("place")]
    [InlineData("newPlace")]
    [InlineData("note")]
    [InlineData("batch")]
    public async Task Eine_Eingabe_bleibt_und_der_neue_Stand_kommt_wenn_sie_vorbei_ist(string kind)
    {
        // Given eine angefangene Eingabe
        var lager = await Lager.OpenAsync(order: DraftOrder with { Status = PurchaseOrderStatus.Ordered });
        var stock = lager.Stock;
        Func<bool> isThere;
        Action finish;
        switch (kind)
        {
            case "count":
                stock.SetTab(StockTab.Count);
                await stock.Count.StartCommand.ExecuteAsync(null);
                stock.Count.Rows.Single(r => r.Item.Id == OilId).Entered = "7,5";
                isThere = () => stock.Count.IsCounting && stock.Count.Rows.Single(r => r.Item.Id == OilId).Entered == "7,5";
                finish = () => stock.Count.Reset();
                break;
            case "booking":
                stock.OpenBooking(new MovementPreset(ItemId: OilId, PlaceId: ShopId));
                stock.Booking.Amount = "3";
                isThere = () => stock.RightPanel == StockSidePanel.Booking && stock.Booking.Amount == "3";
                finish = () => stock.Booking.Amount = "";
                break;
            case "place":
                stock.SetTab(StockTab.Places);
                stock.PlacesAdmin.PlaceName = "Kellerregal";
                isThere = () => stock.PlacesAdmin.PlaceName == "Kellerregal";
                finish = stock.Discard;
                break;
            case "newPlace":
                stock.SetTab(StockTab.Places);
                stock.PlacesAdmin.SelectedRow = stock.PlacesAdmin.Rows.Single(r => r.Id is null);
                isThere = () => stock.PlacesAdmin.IsCreating;
                finish = () => stock.SetTab(StockTab.Overview);
                break;
            case "batch":
                stock.SetTab(StockTab.Orders);
                stock.Orders.Orders.Single().Lines[0].Batch = "L7";
                isThere = () => stock.Orders.Orders.Single().Lines[0].Batch == "L7";
                finish = () => stock.Orders.Orders.Single().Lines[0].Batch = "";
                break;
            default:
                stock.SetTab(StockTab.Orders);
                stock.Orders.Orders.Single().DeliveryNote = "LS 4711";
                isThere = () => stock.Orders.Orders.Single().DeliveryNote == "LS 4711";
                finish = () => stock.Orders.Orders.Single().DeliveryNote = "";
                break;
        }

        // When am Handy gebucht wird, Then bleibt alles stehen
        lager.Deliver(5);
        lager.Settle();
        Assert.True(isThere());
        Assert.Equal(10m, lager.Shown);

        // When die Eingabe vorbei ist, Then ist der neue Stand da
        finish();
        Assert.Equal(15m, lager.Shown);
    }

    [Fact]
    public async Task Wer_waehrend_des_Ladens_zu_zaehlen_beginnt_verliert_nichts_und_eine_Meldung_waehrend_des_Ladens_geht_nicht_verloren()
    {
        // Given ein Laden im Hintergrund, dessen letzte Antwort noch aussteht
        var lager = await Lager.OpenAsync();
        var gate = new TaskCompletionSource();
        lager.Api.Hold($"GET {Route("/reorder")}", gate.Task);
        lager.Deliver(5);
        lager.Settle();

        // When jetzt eine Zählung beginnt und das Laden fertig wird
        lager.Stock.SetTab(StockTab.Count);
        await lager.Stock.Count.StartCommand.ExecuteAsync(null);
        lager.Stock.Count.Rows.Single(r => r.Item.Id == OilId).Entered = "7,5";
        gate.SetResult();
        await Task.Delay(50, TestContext.Current.CancellationToken);

        // Then steht die Zählung, es ändert sich nichts, und der neue Stand kommt nach ihr
        Assert.Equal(10m, lager.Shown);
        Assert.Equal("7,5", lager.Stock.Count.Rows.Single(r => r.Item.Id == OilId).Entered);
        lager.Stock.Count.Reset();
        await Until(() => lager.Shown == 15m);

        // And eine Meldung mitten im Laden führt zu einem weiteren
        var second = new TaskCompletionSource();
        lager.Api.Hold($"GET {Route("/reorder")}", second.Task);
        lager.Deliver(1);
        lager.Settle();
        lager.Deliver(1);
        second.SetResult();
        lager.Settle();
        await Until(() => lager.Shown == 17m);
    }

    [Fact]
    public async Task Meldungen_in_Folge_ergeben_ein_Laden_und_reissen_sie_nicht_ab_laedt_die_Seite_nach_fuenf_Sekunden()
    {
        var lager = await Lager.OpenAsync();
        var before = lager.Loads;

        // Given jede halbe Sekunde eine Meldung
        for (var i = 0; i < 9; i++)
        {
            lager.Deliver(1);
            lager.Time.Advance(TimeSpan.FromMilliseconds(500));
        }

        // Then lädt nichts, solange sie kommen, spätestens aber nach fünf Sekunden
        Assert.Equal(before, lager.Loads);
        lager.Deliver(1);
        lager.Time.Advance(TimeSpan.FromMilliseconds(500));
        Assert.Equal((before + 1, 20m), (lager.Loads, lager.Shown));
    }

    [Fact]
    public async Task Erneutes_Oeffnen_laedt_neu_und_eine_nicht_sichtbare_Seite_laedt_nichts()
    {
        var lager = await Lager.OpenAsync(shown: false);
        var before = lager.Loads;

        lager.Deliver(5);
        lager.Settle();
        Assert.Equal(before, lager.Loads);

        await lager.Stock.EnsureLoadedAsync();
        Assert.Equal(15m, lager.Shown);

        // Auch ohne Meldung: ein anderer Standort als im Kalender bekommt keine
        lager.Oil = 20m;
        await lager.Stock.EnsureLoadedAsync();
        Assert.Equal(20m, lager.Shown);
    }

    [Fact]
    public async Task Ein_Fehler_im_Hintergrund_laesst_die_Seite_stehen_und_bleibt_faellig()
    {
        var lager = await Lager.OpenAsync();
        var batches = $"GET {Route("/batches")}";
        lager.Api.On(batches, new { title = "Wartung" }, HttpStatusCode.ServiceUnavailable);

        lager.Deliver(5);
        lager.Settle();

        Assert.True(lager.Stock.ShowContent);
        Assert.False(lager.Stock.HasLoadError);
        Assert.NotNull(lager.Stock.BatchData);
        Assert.Equal(10m, lager.Shown);

        lager.Api.On(batches, new StockBatchesDto(Vienna.Id, new DateOnly(2027, 3, 1), 14, []));
        lager.Stock.SetTab(StockTab.Stock);
        Assert.Equal(15m, lager.Shown);
    }

    [Fact]
    public async Task Nach_einem_gescheiterten_Standortwechsel_holt_das_Oeffnen_auch_die_Raeume_und_das_Speichern_behaelt_die_Zuordnung()
    {
        // Given ein Wechsel, bei dem nur der Bestand scheitert: die Räume des alten Standorts stehen noch da
        var lager = await Lager.OpenAsync(two: true);
        var stock = lager.Stock;
        var salzburg = $"/api/stock/locations/{Salzburg.Id}";
        var room = new RoomDto(Guid.NewGuid(), Salzburg.Id, "Raum Mirabell", 10);
        var place = Cabinet with { Id = Guid.NewGuid(), LocationId = Salzburg.Id, Name = "Schrank Mirabell", RoomId = room.Id, Minimums = [] };
        var save = $"PUT {salzburg}/storage-places/{place.Id}";
        lager.Api.On($"GET {salzburg}", new { title = "Wartung" }, HttpStatusCode.ServiceUnavailable).On($"GET {salzburg}/batches", new StockBatchesDto(Salzburg.Id, new DateOnly(2027, 3, 1), 14, []))
            .On($"GET {salzburg}/storage-places", new List<StoragePlaceDto> { Main with { Id = Guid.NewGuid(), LocationId = Salzburg.Id }, place })
            .On($"GET {salzburg}/expiry-tasks", ExpiryTasks).On($"GET {salzburg}/orders", new List<PurchaseOrderDto>()).On($"GET {salzburg}/reorder", new List<ReorderSuggestionDto>())
            .On($"GET /api/locations/{Salzburg.Id}/resources", Resources with { Rooms = [room] }).On(save, place);
        stock.SelectedLocation = stock.Locations.Single(l => l.Id == Salzburg.Id);
        Assert.True(stock.HasLoadError);

        // When die Seite wieder geöffnet und dort etwas anderes geändert wird
        lager.Api.On($"GET {salzburg}", Overview(4m) with { LocationId = Salzburg.Id });
        await stock.EnsureLoadedAsync();
        Assert.False(stock.HasLoadError);
        stock.SetTab(StockTab.Places);
        stock.PlacesAdmin.SelectedRow = stock.PlacesAdmin.Rows.Single(r => r.Id == place.Id);
        stock.PlacesAdmin.Description = "links hinten";
        await stock.PlacesAdmin.SaveCommand.ExecuteAsync(null);

        // Then bleibt der Raum des Lagerorts
        Assert.Contains(room.Id.ToString(), lager.Api.Calls.Last(c => c.Route == save).Body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("emptyCount")]
    [InlineData("copySource")]
    [InlineData("closedOrder")]
    public async Task Was_angefangen_aber_leer_verlassen_ist_haelt_das_Lager_nicht_auf_dem_alten_Stand(string kind)
    {
        var lager = await Lager.OpenAsync(order: OrderedOrder);
        var stock = lager.Stock;
        if (kind == "emptyCount")
        {
            stock.SetTab(StockTab.Count);
            await stock.Count.StartCommand.ExecuteAsync(null);
        }
        else if (kind == "closedOrder")
        {
            // Dieselbe Lieferung hat jemand am Handy gebucht; die eigene lehnt die API ab, und die Karte zeigt keine Felder mehr.
            stock.SetTab(StockTab.Orders);
            var card = stock.Orders.Orders.Single();
            card.Lines[0].Batch = "L7";
            lager.Api.On($"GET {Route("/orders")}", new List<PurchaseOrderDto> { OrderedOrder with { Status = PurchaseOrderStatus.Received } })
                .On($"POST /api/stock/orders/{OrderId}/deliveries", new { title = "schon geliefert" }, HttpStatusCode.Conflict);
            await card.DeliverCommand.ExecuteAsync(null);
        }
        else
        {
            stock.SetTab(StockTab.Places);
            stock.PlacesAdmin.CopySource = stock.PlacesAdmin.CopySources.First();
        }

        lager.Deliver(5);
        lager.Settle();
        stock.SetTab(StockTab.Overview);
        Assert.Equal(15m, lager.Shown);
        Assert.False(stock.Count.IsCounting); // Ihr Soll wäre falsch.
    }

    [Fact]
    public async Task Eine_leer_stehende_Buchungsleiste_haelt_nichts_an()
    {
        var lager = await Lager.OpenAsync();
        lager.Stock.OpenBooking(new MovementPreset(ItemId: OilId, PlaceId: ShopId));

        lager.Deliver(5);
        lager.Settle();

        Assert.Equal(15m, lager.Shown);
        Assert.Equal((StockSidePanel.Booking, OilId, ShopId, false),
            (lager.Stock.RightPanel, lager.Stock.Booking.SelectedItem!.Id, lager.Stock.Booking.SelectedPlace!.Id, lager.Stock.Booking.HasUnsavedChanges));
    }

    [Fact]
    public async Task Neues_Material_von_einem_anderen_Platz_kommt_mit_Code_und_Formular()
    {
        var lager = await Lager.OpenAsync();
        var fresh = Oil with { Id = Guid.NewGuid(), Name = "Neues Serum", Barcode = "4711" };
        var overview = Overview(10m);
        lager.Api.On("GET /api/stock/items", new List<StockItemDto> { Oil, Towel, fresh })
            .On(OverviewRoute, overview with { Items = [.. overview.Items, overview.Items[0] with { ItemId = fresh.Id, Name = fresh.Name }] });

        lager.Deliver(0);
        lager.Settle();

        var row = lager.Stock.Overview.Rows.Single(r => r.ItemId == fresh.Id);
        row.ChangeCommand!.Execute(null);
        Assert.Equal(("4711", StockSidePanel.Item), (row.Code, lager.Stock.RightPanel));
    }

    [Fact]
    public async Task Scheitern_still_nur_die_Bewegungen_holt_der_naechste_Anlass_sie_nach()
    {
        var lager = await Lager.OpenAsync();
        lager.Stock.SetTab(StockTab.Movements);
        var route = $"GET {Route("/movements?from=2027-01-30&until=2027-03-01")}";
        lager.Api.On(route, new { title = "Wartung" }, HttpStatusCode.ServiceUnavailable);
        lager.Deliver(5);
        lager.Settle();
        Assert.Equal((15m, 2, false), (lager.Shown, lager.Stock.Movements.Rows.Count, lager.Stock.Movements.HasLoadError));

        var movement = Movement(StockMovementKind.GoodsReceipt, 5);
        lager.Api.On(route, new List<StockMovementDto> { movement, movement, movement });
        lager.Stock.CatchUp();
        Assert.Equal(3, lager.Stock.Movements.Rows.Count);
    }

    [Fact]
    public async Task Nach_dem_Abbrechen_einer_Rueckfrage_kommt_der_neue_Stand()
    {
        var dialogs = new SlowDialogs();
        var lager = await Lager.OpenAsync(order: OrderedOrder);
        lager.Stock.Dialogs = dialogs;
        lager.Stock.SetTab(StockTab.Orders);
        var close = lager.Stock.Orders.Orders.Single().CloseCommand.ExecuteAsync(null);

        lager.Deliver(5);
        lager.Settle();
        Assert.Equal(10m, lager.Shown);

        dialogs.Answer.SetResult(ConfirmResult.Cancelled);
        await close;
        await Until(() => lager.Shown == 15m);
    }

    [Fact]
    public async Task Ein_leises_Laden_das_ein_sichtbares_ueberholt_meldet_dessen_Fehler()
    {
        // Given ein neuer Zeitraum, dessen Antwort noch aussteht
        var lager = await Lager.OpenAsync();
        lager.Stock.SetTab(StockTab.Movements);
        var route = $"GET {Route("/movements?from=2027-02-25&until=2027-03-01")}";
        var gate = new TaskCompletionSource();
        lager.Api.On(route, new List<StockMovementDto>()).Hold(route, gate.Task);
        lager.Stock.Movements.From = new DateOnly(2027, 2, 25);

        // When das Hintergrundladen sie überholt und scheitert
        lager.Api.On(route, new { title = "Wartung" }, HttpStatusCode.ServiceUnavailable);
        lager.Deliver(5);
        lager.Settle();
        gate.SetResult();

        // Then stehen nicht stumm die alten Zeilen unter dem neuen Zeitraum
        await Until(() => lager.Stock.Movements.HasLoadError);
    }

    [Fact]
    public async Task Ein_Fehler_beim_Material_heilt_erst_mit_dem_Material()
    {
        var lager = await Lager.OpenAsync();
        lager.Api.On("GET /api/stock/items", new { title = "Wartung" }, HttpStatusCode.ServiceUnavailable);
        await lager.Stock.ReloadAsync();
        lager.Deliver(5);
        lager.Settle();
        Assert.True(lager.Stock.HasLoadError);

        lager.Api.On("GET /api/stock/items", new List<StockItemDto> { Oil, Towel, Oil with { Id = Guid.NewGuid(), Name = "Neu", Barcode = null } });
        lager.Deliver(5);
        lager.Settle();
        Assert.False(lager.Stock.HasLoadError);
        Assert.Equal((3, 20m), (lager.Stock.Items.Count, lager.Shown));
    }

    [Fact]
    public async Task Ein_laufendes_PDF_behaelt_seinen_Knopfblock_und_das_Lager_wartet_darauf()
    {
        var lager = await Lager.OpenAsync();
        lager.Stock.SetTab(StockTab.Tasks);
        lager.Stock.Tasks.ToggleDocumentCommand.Execute(null);
        var document = lager.Stock.Tasks.Document!;
        var route = $"GET /api/locations/{Vienna.Id}/stock/expiring/pdf?days=30";
        var gate = new TaskCompletionSource();
        lager.Api.On(route, new { title = "PDF kaputt" }, HttpStatusCode.ServiceUnavailable).Hold(route, gate.Task);
        var save = document.SaveCommand.ExecuteAsync(null);

        lager.Deliver(5);
        lager.Settle();
        Assert.Equal(10m, lager.Shown);

        gate.SetResult();
        await save;
        await Until(() => lager.Shown == 15m);
        Assert.Same(document, lager.Stock.Tasks.Document);
        Assert.True(document.HasError);
    }

    [Fact]
    public async Task Nach_der_eigenen_Inventur_laedt_das_Lager_einmal_und_Meldungen_laden_die_Handyzaehlungen_gebuendelt()
    {
        var lager = await Lager.OpenAsync();
        lager.Stock.Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);
        lager.Stock.SetTab(StockTab.Count);
        await lager.Stock.Count.StartCommand.ExecuteAsync(null);
        lager.Stock.Count.Rows.Single(r => r.Item.Id == OilId).Entered = "7";
        int Handy() => lager.Api.Calls.Count(c => c.Route == $"GET {Route("/count-sessions?status=Submitted")}");
        var handy = Handy();
        lager.Deliver(1);
        lager.Deliver(1);
        lager.Settle();
        Assert.Equal(handy + 1, Handy());

        var before = lager.Loads;
        await lager.Stock.Count.BookCommand.ExecuteAsync(null);
        Assert.Equal((before + 1, 12m), (lager.Loads, lager.Shown));
    }

    // ---------- Eigene Buchungen während der Zählung (T-420) ----------

    /// <summary>Eine Zählung am Hauptlager: 8 Flaschen gezählt, das Soll sind 10; das Handtuch ist noch nicht gezählt.</summary>
    private static async Task<(Lager Lager, CountRow Oil, CountRow Towel)> CountingAsync(PurchaseOrderDto? order = null)
    {
        var lager = await Lager.OpenAsync(order: order);
        lager.Stock.Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);
        lager.Stock.SetTab(StockTab.Count);
        await lager.Stock.Count.StartCommand.ExecuteAsync(null);
        var oil = lager.Stock.Count.Rows.Single(r => r.Item.Id == OilId);
        oil.Entered = "8";
        return (lager, oil, lager.Stock.Count.Rows.Single(r => r.Item.Id == TowelId));
    }

    private static Task<bool> BookAsync(Lager lager, params StockMovementDto[] answer)
    {
        lager.Api.On($"POST {Route("/movements")}", answer.ToList());
        lager.Stock.OpenBooking(new MovementPreset(ItemId: OilId, PlaceId: MainId));
        lager.Stock.Booking.Amount = "5";
        return lager.Stock.Booking.BookMovementAsync();
    }

    [Fact]
    public async Task Ein_eigener_Eingang_zaehlt_bei_Soll_und_Gezaehlt_mit_und_die_Inventur_hebt_ihn_nicht_auf()
    {
        // Given der Eingang macht das Öl teurer
        var (lager, oil, towel) = await CountingAsync();
        lager.Api.On("GET /api/stock/items", new List<StockItemDto> { Oil with { UnitCost = 20m }, Towel });

        Assert.True(await BookAsync(lager, Movement(StockMovementKind.GoodsReceipt, 5)));

        var count = lager.Stock.Count;
        Assert.True(count.IsCounting);
        Assert.Equal((15m, "13", -2m, -40m), (oil.Target, oil.Entered, oil.Difference, oil.Worth));
        Assert.Equal((5m, ""), (towel.Target, towel.Entered));
        Assert.StartsWith("Während der Zählung gebucht und eingerechnet: Massageöl +5 Flasche.", count.BookedText, StringComparison.Ordinal);

        await count.BookCommand.ExecuteAsync(null);
        Assert.Equal((StockMovementKind.Count, 13m), (SentMovements(lager.Api).Last().Kind, SentMovements(lager.Api).Last().Quantity));
        Assert.False(count.HasBooked);
    }

    [Fact]
    public async Task Nur_Bewegungen_am_gezaehlten_Lagerort_zaehlen_mit_und_ein_leeres_Feld_bleibt_leer()
    {
        var (lager, oil, towel) = await CountingAsync();
        var toShop = Movement(StockMovementKind.Refill, 5) with { StoragePlaceId = ShopId };

        await BookAsync(lager, Movement(StockMovementKind.Refill, -5), toShop, Movement(StockMovementKind.Refill, 3) with { ItemId = TowelId },
            Movement(StockMovementKind.Refill, 3) with { ItemId = Guid.NewGuid(), ItemName = "Neu" });

        Assert.Equal((5m, "3", -2m), (oil.Target, oil.Entered, oil.Difference));
        Assert.Equal((8m, ""), (towel.Target, towel.Entered));
        Assert.Contains("Massageöl −5 Flasche", lager.Stock.Count.BookedText, StringComparison.Ordinal);
        Assert.DoesNotContain("Neu", lager.Stock.Count.BookedText, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("booked")]
    [InlineData("lostAnswer")]
    [InlineData("rejected")]
    public async Task Eine_eigene_Lieferung_zaehlt_mit_auch_ohne_Antwort_aber_nicht_die_eines_anderen(string outcome)
    {
        var (lager, oil, _) = await CountingAsync(OrderedOrder);
        var card = lager.Stock.Orders.Orders.Single();
        if (outcome != "booked")
        {
            // Der Server hat gebucht (wir, ohne es zu erfahren) oder lehnt ab, weil jemand am Handy schneller war.
            var received = OrderedOrder with { Status = PurchaseOrderStatus.Received, Lines = [OrderedOrder.Lines[0] with { Received = 5m }] };
            lager.Api.On($"GET {Route("/orders")}", new List<PurchaseOrderDto> { received });
            var route = $"POST /api/stock/orders/{OrderId}/deliveries";
            if (outcome == "lostAnswer")
            {
                lager.Api.OnJson(route, _ => throw new HttpRequestException("Verbindung weg"));
            }
            else
            {
                lager.Api.On(route, new { title = "schon geliefert" }, HttpStatusCode.Conflict);
            }
        }

        await card.DeliverCommand.ExecuteAsync(null);

        Assert.Equal(outcome == "rejected" ? (10m, "8") : (15m, "13"), (oil.Target, oil.Entered));
        Assert.True(lager.Stock.Count.IsCounting);
    }

    [Fact]
    public async Task Inventur_buchen_wartet_auf_eine_Buchung_die_noch_unterwegs_ist_und_sendet_ihre_Menge_mit()
    {
        var (lager, _, _) = await CountingAsync();
        var gate = new TaskCompletionSource();
        lager.Api.Hold($"POST {Route("/movements")}", gate.Task);
        var receipt = BookAsync(lager, Movement(StockMovementKind.GoodsReceipt, 5));

        var count = lager.Stock.Count.BookCountAsync();
        Assert.Single(SentMovements(lager.Api));
        gate.SetResult();
        Assert.True(await receipt);
        Assert.True(await count);

        Assert.Equal(13m, SentMovements(lager.Api).Single(m => m.Kind == StockMovementKind.Count).Quantity);
    }

    [Fact]
    public async Task Eine_Zaehlung_startet_erst_nach_der_Buchung_die_noch_unterwegs_ist_und_zaehlt_sie_nicht_doppelt()
    {
        var lager = await Lager.OpenAsync();
        var gate = new TaskCompletionSource();
        lager.Api.Hold($"POST {Route("/movements")}", gate.Task);
        var receipt = BookAsync(lager, Movement(StockMovementKind.GoodsReceipt, 5));
        // Der Server hat schon gebucht, nur die Antwort steht aus.
        var levels = Levels(MainId);
        lager.Api.On($"GET {Route($"/storage-places/{MainId}/levels")}", levels with { Items = [levels.Items[0] with { Quantity = 15m }, levels.Items[1]] });

        lager.Stock.SetTab(StockTab.Count);
        var start = lager.Stock.Count.StartCommand.ExecuteAsync(null);
        gate.SetResult();
        await receipt;
        await start;

        Assert.Equal(15m, lager.Stock.Count.Rows.Single(r => r.Item.Id == OilId).Target);
    }

    [Fact]
    public async Task Verworfen_waehrend_Inventur_buchen_wartet_bucht_nichts()
    {
        var (lager, _, _) = await CountingAsync();
        var gate = new TaskCompletionSource();
        lager.Api.Hold($"POST {Route("/movements")}", gate.Task);
        var receipt = BookAsync(lager, Movement(StockMovementKind.GoodsReceipt, 5));
        var count = lager.Stock.Count.BookCountAsync();

        lager.Stock.Count.Discard();
        gate.SetResult();
        await receipt;

        Assert.False(await count);
        Assert.DoesNotContain(SentMovements(lager.Api), m => m.Kind == StockMovementKind.Count);
        Assert.False(lager.Stock.Count.IsBooking);
    }

    [Fact]
    public async Task Waehrend_das_Lager_nach_einer_Lieferung_neu_laedt_geht_die_naechste_Buchung_sofort_hinaus()
    {
        var lager = await Lager.OpenAsync(order: OrderedOrder);
        var gate = new TaskCompletionSource();
        lager.Api.Hold($"GET {Route("/batches")}", gate.Task);
        var delivery = lager.Stock.Orders.Orders.Single().DeliverCommand.ExecuteAsync(null);

        var receipt = BookAsync(lager, Movement(StockMovementKind.GoodsReceipt, 5));

        Assert.Single(SentMovements(lager.Api));
        gate.SetResult();
        await delivery;
        await receipt;
    }

    [Fact]
    public async Task Ohne_Antwort_auf_eine_Buchung_warnt_die_Zaehlung_bis_zu_ihrem_Ende()
    {
        var (lager, oil, _) = await CountingAsync();
        lager.Api.OnJson($"POST {Route("/movements")}", _ => throw new HttpRequestException("Verbindung weg"));
        lager.Stock.OpenBooking(new MovementPreset(ItemId: OilId, PlaceId: MainId));
        lager.Stock.Booking.Amount = "5";

        Assert.False(await lager.Stock.Booking.BookMovementAsync());

        Assert.True(lager.Stock.Count.IsBookingUnclear);
        Assert.Equal((10m, "8"), (oil.Target, oil.Entered));
        lager.Stock.Count.Reset();
        Assert.False(lager.Stock.Count.IsBookingUnclear);
    }

    /// <summary>Die Rückfrage bleibt offen, bis der Test antwortet.</summary>
    private sealed class SlowDialogs : IConfirmDialogs
    {
        public TaskCompletionSource<ConfirmResult> Answer { get; } = new();

        public Task<ConfirmResult> AskAsync(ConfirmRequest request) => Answer.Task;

        public Task<ConfirmResult> ShowAsync(Func<Action<ConfirmResult>, ConfirmDialogViewModel> create) => Answer.Task;
    }

    private static async Task Until(Func<bool> done)
    {
        for (var i = 0; i < 200 && !done(); i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.True(done());
    }
}
