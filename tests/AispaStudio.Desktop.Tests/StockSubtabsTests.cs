using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;
using static AispaStudio.Desktop.Tests.StockSample;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// R07 Slice 143 (Ä351), Aufbau seit ADR 0098: Das Lager teilt sich in Übersicht, Bestand (mit den Sichten Chargen und Bewegungen), Bestellen und Inventur. Die Übersicht sagt, was zu tun ist; der Bestand hat vier Spalten, die übrigen Werte
/// stehen im Seitenpanel der Zeile. Das ViewModel prüft Inhalt, Links, Rechte und die Suche; das Aussehen steht in <c>ViewTests.StockSubtabs</c>.
/// </summary>
public sealed class StockSubtabsTests
{
    private const string Ean = "9001234567890";

    private static readonly Guid CandleId = Guid.Parse("00000000-0000-0000-0000-0000000c1181");

    private static async Task<StockViewModel> Open(StubApi api, CurrentUser? user = null)
    {
        var stock = new StockViewModel(api.Client(), user ?? TestData.Owner(), new FixedTime());
        await stock.EnsureLoadedAsync();
        return stock;
    }

    /// <summary>Vier Positionen im Bestellvorschlag und eine Charge Massageöl, die am 10.3.2027 abläuft (die Uhr der ViewModel-Tests steht auf dem 1.3.2027).</summary>
    private static StubApi BusyApi() => Api()
        .On($"GET {Route("/reorder")}", Enumerable.Range(1, 4).Select(n => OilSuggestion with { ItemId = Guid.NewGuid(), ItemName = $"Material {n}" }).ToList())
        .On($"GET {Route("/batches")}", new StockBatchesDto(Vienna.Id, new DateOnly(2027, 3, 1), 14,
            [new StockBatchDto(OilId, "Massageöl", "Flasche", "L-9", new DateOnly(2027, 3, 10), 3m, default, false, true, MainId, "Hauptlager")]));

    /// <summary>Kosmetiktücher: 50 Stück bei 10 Mindestbestand, aber nur noch für 2 Behandlungen; Öl: 10 Flaschen bei 2 Mindestbestand.</summary>
    private static StubApi CoverageApi() => Api().On($"GET {Route()}", new StockOverviewDto(Vienna.Id, 14, 100m,
    [
        new StockLevelDto(OilId, "Massageöl", "Flasche", 10, 2, 125m, 3, 0, false, TreatmentsCovered: 80),
        new StockLevelDto(CandleId, "Einweg-Kosmetiktücher", "Stück", 50, 10, 15m, 0, 0, false, TreatmentsCovered: 2),
    ]));

    [Fact]
    public async Task Given_das_Lager_oeffnet_When_geladen_Then_ist_die_Uebersicht_der_erste_Reiter()
    {
        var stock = await Open(Api());

        Assert.Equal(StockTab.Overview, stock.Tab);
        Assert.True(stock.IsOverviewTab);
    }

    [Fact]
    public async Task Given_4_Positionen_im_Bestellvorschlag_und_eine_ablaufende_Charge_When_das_Lager_oeffnet_Then_zeigt_die_Uebersicht_beide_Punkte_mit_Link()
    {
        var stock = await Open(BusyApi());

        var reorder = Assert.Single(stock.Todo.Items, i => i.Title == "4 Positionen nachbestellen");
        Assert.Equal("Bestellen öffnen", reorder.LinkText);
        var expiring = Assert.Single(stock.Todo.Items, i => i.Title == "1 Charge läuft bald ab");
        Assert.Contains("Massageöl", expiring.Lines[0], StringComparison.Ordinal);
        Assert.Contains("10.03.2027", expiring.Lines[0], StringComparison.Ordinal);
        Assert.Equal("Chargen öffnen", expiring.LinkText);

        reorder.LinkCommand!.Execute(null);
        Assert.Equal(StockTab.Orders, stock.Tab);
        stock.SetTab(StockTab.Overview);
        expiring.LinkCommand!.Execute(null);
        Assert.Equal(StockTab.Tasks, stock.Tab);
        Assert.True(stock.IsStockTab);
        Assert.True(stock.IsBatchesView);
    }

    [Fact]
    public async Task Given_nichts_zu_tun_When_das_Lager_oeffnet_Then_sagt_die_Uebersicht_es_und_der_Lagerwert_steht_als_Kachel_darueber()
    {
        var api = Api()
            .On($"GET {Route("/reorder")}", new List<ReorderSuggestionDto>())
            .On($"GET {Route()}", new StockOverviewDto(Vienna.Id, 14, 987.5m, [new StockLevelDto(OilId, "Massageöl", "Flasche", 10, 2, 125m, 3, 0, false, TreatmentsCovered: 80)]));

        var stock = await Open(api);

        Assert.Empty(stock.Todo.Items);
        Assert.True(stock.Todo.IsEmpty);
        Assert.Contains("987,50", stock.Todo.Stats.Single(s => s.Label == "Lagerwert").Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Given_Einweg_Kosmetiktuecher_reichen_fuer_2_Behandlungen_When_Bestand_oeffnet_Then_steht_Reicht_fuer_2_Behandlungen_und_der_Chip_nachbestellen()
    {
        var stock = await Open(CoverageApi());
        stock.SetTab(StockTab.Stock);

        var candles = stock.Overview.Rows.Single(r => r.ItemId == CandleId);
        Assert.Equal("2 Behandlungen", candles.ReachText);
        Assert.Equal("nachbestellen", candles.StatusText);
        Assert.Contains("reicht für 2 Behandlungen", candles.Summary, StringComparison.Ordinal);
        var oil = stock.Overview.Rows.Single(r => r.ItemId == OilId);
        Assert.Equal("80 Behandlungen", oil.ReachText);
        Assert.Equal("", oil.StatusText);
        var todo = Assert.Single(stock.Todo.Items, i => i.Title.StartsWith("1 Material reicht", StringComparison.Ordinal));
        Assert.Contains("Einweg-Kosmetiktücher (2)", todo.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Given_ein_Lagerort_ist_gewaehlt_When_Kosmetiktuecher_dort_fuer_2_Behandlungen_reichen_Then_steht_Reicht_fuer_und_der_Chip_nachbestellen()
    {
        var api = Api().On($"GET {Route($"/storage-places/{ShopId}/levels")}", new StoragePlaceLevelsDto(ShopId, 20m,
        [
            new StoragePlaceLevelDto(CandleId, "Einweg-Kosmetiktücher", "Stück", 50, null, false, 15m, null, [], TreatmentsCovered: 2),
            new StoragePlaceLevelDto(OilId, "Massageöl", "Flasche", 1, null, false, 5m, null, []),
        ]));
        var stock = await Open(api);
        stock.SetTab(StockTab.Stock);

        stock.SelectedPlace = stock.PlaceFilter.Single(p => p.Id == ShopId);
        await Task.Delay(50, TestContext.Current.CancellationToken);

        var candles = stock.Overview.Rows.Single(r => r.ItemId == CandleId);
        Assert.Equal("2 Behandlungen", candles.ReachText);
        Assert.Equal("nachbestellen", candles.StatusText);
        Assert.Equal("", stock.Overview.Rows.Single(r => r.ItemId == OilId).StatusText);
    }

    [Fact]
    public async Task Given_ein_Material_unter_dem_Mindestbestand_When_Bestand_oeffnet_Then_zeigt_der_Balken_den_Anteil_am_doppelten_Mindestbestand_und_der_Chip_nachbestellen_steht()
    {
        var stock = await Open(Api());

        var towel = stock.Overview.Rows.Single(r => r.ItemId == TowelId);
        Assert.True(towel.HasBar);
        Assert.Equal(0.25, towel.Fill, 3);
        Assert.Equal("nachbestellen", towel.StatusText);
        var oil = stock.Overview.Rows.Single(r => r.ItemId == OilId);
        Assert.Equal(1.0, oil.Fill, 3);
    }

    [Fact]
    public async Task Given_eine_Zeile_gewaehlt_When_das_Seitenpanel_zeigt_Then_stehen_die_uebrigen_Werte_dort()
    {
        var stock = await Open(Api());

        stock.Overview.Select(OilId);

        var details = stock.Overview.SelectedRow!.Details.ToDictionary(d => d.Label, d => d.Value);
        Assert.False(details.ContainsKey("Einheit"));
        Assert.False(stock.Overview.SelectedRow!.HasShortfall);
        Assert.Equal("5 Stück unter dem Mindestbestand", stock.Overview.Rows.Single(r => r.ItemId == TowelId).ShortfallText);
        Assert.Equal("2 Flasche", details["Mindestbestand"]);
        Assert.Equal("3 Flasche", details["Verbrauch geplant"]);
        Assert.True(details.ContainsKey("Wert"));
        Assert.False(details.ContainsKey("Bestellt"));
        Assert.True(stock.Overview.HasSelection);
    }

    [Fact]
    public async Task Given_ein_Material_mit_Bestand_an_zwei_Lagerorten_When_das_Seitenpanel_zeigt_Then_stehen_die_Lagerorte_als_Zeilen_mit_Name_und_Menge_bereit()
    {
        var stock = await Open(Api());

        stock.Overview.Select(OilId);

        var row = stock.Overview.SelectedRow!;
        Assert.Equal([("Hauptlager", "9 Flasche"), ("Verkaufsregal", "1 Flasche")], row.PlaceLines.Select(l => (l.Name, l.Quantity)));
        Assert.True(row.HasPlaceLines);
        Assert.DoesNotContain(row.Details, d => d.Label == "Lagerorte");
        Assert.Equal("Gesamtbestand", row.StockLabel);
        Assert.Equal("10 Flasche", row.StockValue);
    }

    [Fact]
    public async Task Given_ein_Lagerort_ist_gewaehlt_When_das_Seitenpanel_zeigt_Then_gibt_es_keine_Lagerortzeilen_und_die_Beschriftung_nennt_den_Lagerort()
    {
        var stock = await Open(Api());
        stock.SetTab(StockTab.Stock);
        stock.SelectedPlace = stock.PlaceFilter.Single(p => p.Id == ShopId);
        await Task.Delay(50, TestContext.Current.CancellationToken);

        stock.Overview.Select(OilId);

        var row = stock.Overview.SelectedRow!;
        Assert.False(row.HasPlaceLines);
        Assert.Equal("Bestand am Lagerort", row.StockLabel);
    }

    [Fact]
    public async Task Given_die_Detailleiste_ist_offen_When_Buchung_Ansicht_oder_Standort_wechseln_Then_schliesst_sie_und_rechts_steht_hoechstens_eine_Leiste()
    {
        var stock = await Open(Api(two: true));
        stock.SetTab(StockTab.Stock);

        stock.Overview.Select(OilId);
        Assert.True(stock.IsDetailOpen);
        stock.Overview.Book(OilId);
        Assert.Equal(StockSidePanel.Booking, stock.RightPanel);
        stock.Overview.Select(TowelId);
        Assert.True(stock.IsDetailOpen);
        Assert.False(stock.Booking.IsOpen);
        stock.SetTab(StockTab.Movements);
        Assert.Equal(StockSidePanel.None, stock.RightPanel);
        stock.SetTab(StockTab.Stock);
        stock.Overview.Select(TowelId);
        stock.SelectedLocation = stock.Locations[1];
        Assert.False(stock.IsDetailOpen);
    }

    [Fact]
    public async Task Given_ein_Material_mit_Eingaben_When_etwas_die_Leiste_ersetzen_wuerde_Then_fragt_das_Lager_und_Reiter_und_Standort_lassen_es_offen()
    {
        var stock = await Open(Api(two: true));
        var dialogs = new FakeDialogs();
        stock.Dialogs = dialogs;
        stock.SetTab(StockTab.Stock);
        await stock.Overview.NewItemCommand.ExecuteAsync(null);
        stock.ItemForm.ItemName = "Kerze";

        // Reiter, Ansicht und Standort fragen nicht und lassen Leiste und Eingaben stehen
        stock.SetTab(StockTab.Count);
        stock.SetTab(StockTab.Stock);
        stock.SelectedLocation = stock.Locations[1];
        Assert.Empty(dialogs.Asked);
        Assert.Equal((StockSidePanel.Item, true, "Kerze"), (stock.RightPanel, stock.ItemForm.IsOpen, stock.ItemForm.ItemName));

        // Abbrechen: Details, „Bewegung buchen“, „Material anlegen“ und „Ändern“ lassen das Formular unverändert, nie stehen zwei Leisten offen
        stock.Overview.Select(TowelId);
        stock.OpenBookingPanelCommand.Execute(null);
        await stock.Overview.NewItemCommand.ExecuteAsync(null);
        await stock.Overview.ChangeAsync(TowelId);
        Assert.Equal(4, dialogs.AssertRules().Asked.Count);
        Assert.Equal((StockSidePanel.Item, false, "Kerze"), (stock.RightPanel, stock.Booking.IsOpen, stock.ItemForm.ItemName));

        // Verwerfen: die Buchung ersetzt das Formular
        dialogs.Answer(ConfirmChoice.Alternative);
        stock.OpenBookingPanelCommand.Execute(null);
        Assert.Equal((StockSidePanel.Booking, false, ""), (stock.RightPanel, stock.ItemForm.IsOpen, stock.ItemForm.ItemName));

        // Eine unveränderte Leiste „Material ändern“ weicht ohne Rückfrage
        await stock.Overview.ChangeAsync(TowelId);
        Assert.Equal((StockSidePanel.Item, false), (stock.RightPanel, stock.Booking.IsOpen));
        stock.Overview.Select(OilId);
        Assert.Equal((5, StockSidePanel.Detail, false), (dialogs.Asked.Count, stock.RightPanel, stock.ItemForm.IsEditing));
    }

    [Fact]
    public async Task Given_eine_Buchung_mit_Eingaben_When_etwas_sie_ersetzen_wuerde_Then_fragt_das_Lager_und_nach_dem_Buchen_oder_nur_vorbelegt_nicht()
    {
        var stock = await Open(Api(two: true));
        var dialogs = new FakeDialogs();
        stock.Dialogs = dialogs;
        stock.SetTab(StockTab.Stock);

        // Nur vorbelegt (aus der Zeile) und bloß die Art gewechselt ist keine Eingabe; Reiter und Ansicht lassen die Buchung offen
        stock.Overview.Book(OilId);
        stock.Booking.IsCorrection = true;
        Assert.False(stock.Booking.HasUnsavedChanges);
        stock.SetTab(StockTab.Movements);
        Assert.Equal(StockSidePanel.Booking, stock.RightPanel);

        // Mit Eingaben ebenso; ein Artwechsel danach lässt sie ungespeichert
        stock.Booking.Amount = "2";
        stock.Booking.IsReceipt = true;
        Assert.True(stock.Booking.HasUnsavedChanges);
        stock.SetTab(StockTab.Count);
        stock.SetTab(StockTab.Stock);
        Assert.Empty(dialogs.Asked);

        // Abbrechen: Details, neue Vorbelegung und Standort lassen die Buchung unverändert
        stock.Overview.Select(TowelId);
        stock.Overview.Book(TowelId);
        stock.SelectedLocation = stock.Locations[1];
        Assert.Equal(3, dialogs.AssertRules().Asked.Count);
        Assert.Equal((StockSidePanel.Booking, StockTab.Stock, stock.Locations[0]), (stock.RightPanel, stock.Tab, stock.SelectedLocation));
        Assert.Equal((OilId, "2"), (stock.Booking.SelectedItem?.Id, stock.Booking.Amount));

        // Verwerfen: die Details ersetzen die Buchung
        dialogs.Answer(ConfirmChoice.Alternative);
        stock.Overview.Select(TowelId);
        Assert.Equal(StockSidePanel.Detail, stock.RightPanel);
        Assert.False(stock.Booking.IsOpen);

        // Ein Sprung ohne Material fragt nicht, die Buchung bleibt
        stock.OpenBookingPanelCommand.Execute(null);
        stock.Booking.Amount = "2";
        stock.Open(null, null, null);
        Assert.Equal((4, StockTab.Overview, StockSidePanel.Booking), (dialogs.Asked.Count, stock.Tab, stock.RightPanel));

        // Ein Sprung auf ein Material fragt genau einmal und öffnet dann dessen Details
        dialogs.Answer(ConfirmChoice.Alternative);
        stock.Open(OilId, null, null);
        Assert.Equal((5, StockTab.Stock, StockSidePanel.Detail), (dialogs.Asked.Count, stock.Tab, stock.RightPanel));

        // Nach dem Buchen ist nichts mehr offen, was eine Rückfrage verlangt; ein Standortwechsel schließt die Leiste
        stock.Overview.Book(OilId);
        stock.Booking.Amount = "2";
        Assert.True(await stock.Booking.BookMovementAsync());
        stock.SelectedLocation = stock.Locations[1];
        Assert.Equal(5, dialogs.Asked.Count);
        Assert.False(stock.Booking.IsOpen);
    }

    [Fact]
    public async Task Given_man_tippt_in_das_Feld_Material_suchen_oder_scannen_When_kein_Enter_kommt_Then_filtert_der_Bestand()
    {
        var stock = await Open(Api());

        stock.ScanText = "hand";

        Assert.Equal(TowelId, Assert.Single(stock.Overview.Rows).ItemId);
    }

    [Fact]
    public async Task Given_die_Uebersicht_ist_offen_When_man_in_das_Suchfeld_tippt_Then_wechselt_das_Lager_zum_Bestand_damit_man_den_Filter_sieht()
    {
        var stock = await Open(Api());
        Assert.True(stock.IsOverviewTab);

        stock.ScanText = "ö";

        Assert.True(stock.IsStockTab);
        Assert.Equal(OilId, Assert.Single(stock.Overview.Rows).ItemId);
    }

    [Fact]
    public async Task Given_man_scannt_einen_Materialcode_in_das_Suchfeld_When_das_Material_existiert_Then_ist_seine_Zeile_gewaehlt()
    {
        var api = Api().On($"GET /api/stock/items/by-barcode?code={Ean}", Oil with { Barcode = Ean });
        var stock = await Open(api);

        stock.ScanText = Ean;
        await stock.ScanCommand.ExecuteAsync(null);

        Assert.Equal(StockTab.Stock, stock.Tab);
        Assert.Equal(OilId, stock.Overview.SelectedRow?.ItemId);
        Assert.Equal("", stock.ScanText);
        Assert.Equal(2, stock.Overview.Rows.Count);
    }

    [Fact]
    // T-025 (Auftraggeber, 05.11.2026, Ä373): Die Rezeption öffnet „Bestellen“ für die Bedarfsprüfung; Bestellungen bleiben beim Lagerrecht.
    public async Task Given_eine_Rezeptionistin_ohne_Lagerrecht_When_sie_das_Lager_oeffnet_Then_oeffnet_sie_Bestellen_fuer_den_Bedarf_sieht_aber_Chargen_nicht_und_in_der_Uebersicht_nichts_zum_Bestellen()
    {
        var api = BusyApi();
        var stock = await Open(api, TestData.Reception());

        Assert.False(stock.CanManage);
        Assert.True(stock.CanBook);
        stock.SetTab(StockTab.Orders);
        Assert.Equal(StockTab.Orders, stock.Tab);
        stock.SetTab(StockTab.Overview);
        stock.SetTab(StockTab.Tasks);
        Assert.Equal(StockTab.Overview, stock.Tab);
        stock.SetTab(StockTab.Stock);
        Assert.Equal(StockTab.Stock, stock.Tab);
        stock.SetTab(StockTab.Movements);
        Assert.Equal(StockTab.Movements, stock.Tab);
        Assert.DoesNotContain(stock.Todo.Items, i => i.Title.Contains("nachbestellen", StringComparison.Ordinal));
        var expiring = Assert.Single(stock.Todo.Items, i => i.Title == "1 Charge läuft bald ab");
        Assert.Null(expiring.LinkCommand);
        Assert.False(expiring.HasLink);
        Assert.DoesNotContain(api.Calls, c => c.Route == $"GET {Route("/reorder")}");
    }

    [Fact]
    public async Task Given_nur_das_Recht_zu_sehen_When_ein_Code_gescannt_wird_Then_bleibt_die_Eingabe_als_Suche_stehen_und_die_API_wird_nicht_gefragt()
    {
        var api = Api();
        var stock = await Open(api, WithRights(AccessRight.ViewCalendar));

        stock.ScanText = "öl";
        await stock.ScanCommand.ExecuteAsync(null);

        Assert.Equal("öl", stock.ScanText);
        Assert.Equal(OilId, Assert.Single(stock.Overview.Rows).ItemId);
        Assert.DoesNotContain(api.Calls, c => c.Route.Contains("by-barcode", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Given_die_Bedarfspruefung_meldet_einen_Mangel_When_Bestellen_offen_ist_Then_traegt_die_Zeile_einen_kurzen_Hinweis_mit_Datum_und_den_vollen_Satz_als_Name()
    {
        var stock = await Open(Api());

        Assert.Equal("1 Hinweis zur Bedarfsprüfung", stock.Demand.WarningTitle);
        var oil = Assert.Single(stock.Demand.Rows, r => r.Material == "Massageöl");
        Assert.StartsWith("Fehlt ab 02.03.", oil.Hint, StringComparison.Ordinal);
        Assert.True(oil.HasHint);
        Assert.Contains("Massageöl: Bestand 10 Flasche reicht nicht", oil.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Given_ein_Material_faellt_unter_die_Mindestmenge_When_Bestellen_offen_ist_Then_nennt_der_Hinweis_die_Mindestmenge()
    {
        var below = new StockDemandLine(OilId, "Massageöl", "Stk", 30m, 20m, 10m, 2, 3, StockWarningKind.BelowMinimum, null, "Massageöl: nach den gebuchten Terminen bleiben 10 Stk, unter der Mindestmenge.");
        var stock = await Open(Api().On($"GET {Route("/demand?from=2027-03-01&until=2027-03-07")}", Demand with { Lines = [below], Warnings = [below] }));

        Assert.Equal("Unter Mindestmenge (10 Stk)", Assert.Single(stock.Demand.Rows).Hint);
    }

    [Fact]
    public async Task Given_ein_Material_ohne_Hinweis_When_Bestellen_offen_ist_Then_bleibt_der_Hinweis_der_Zeile_leer()
    {
        var stock = await Open(Api());

        var towel = Assert.Single(stock.Demand.Rows, r => r.Material == "Handtuch");
        Assert.Equal("", towel.Hint);
        Assert.False(towel.HasHint);
    }

    [Fact]
    public async Task Given_ein_Name_im_Suchfeld_der_eine_Zeile_trifft_When_Enter_kommt_Then_bleibt_die_Suche_stehen_und_nichts_wird_gefragt()
    {
        var api = Api().On("GET /api/stock/items/by-barcode?code=hand", null, HttpStatusCode.NotFound);
        var stock = await Open(api);

        stock.ScanText = "hand";
        await stock.ScanCommand.ExecuteAsync(null);

        Assert.Equal("hand", stock.ScanText);
        Assert.Equal(TowelId, Assert.Single(stock.Overview.Rows).ItemId);
        Assert.Null(stock.Error);
    }

    /// <summary>Massageöl hat einen Code, das Handtuch nicht (T-242).</summary>
    private static StubApi CodedApi() => Api().On("GET /api/stock/items", new List<StockItemDto> { Oil with { Barcode = Ean }, Towel });

    [Fact]
    public async Task Given_Material_mit_Handlungsbedarf_mit_und_ohne_Bestand_When_Bestand_oeffnet_Then_stehen_die_Gruppen_in_dieser_Reihenfolge_und_leere_fehlen()
    {
        var api = Api().On($"GET {Route()}", new StockOverviewDto(Vienna.Id, 14, 100m,
        [
            new StockLevelDto(Guid.NewGuid(), "Badezusatz", "Stück", 0, 0, 0m, 0, 0, false),
            new StockLevelDto(OilId, "Massageöl", "Flasche", 10, 2, 125m, 3, 0, false),
            new StockLevelDto(CandleId, "Peelingsalz", "g", 0, 500, 0m, 0, 0, true),
            new StockLevelDto(TowelId, "Algenmaske", "Stück", 4, 0, 15m, 0, 0, false),
        ]))
            // Einkaufspreise nach T-510: 0 heißt kostenlos, ein leerer Preis unbekannt
            .On("GET /api/stock/items", new List<StockItemDto>
            {
                StockSample.Oil with { UnitCost = 0m, Prices = [new StockPriceDto("EUR", 0m)] },
                StockSample.Towel with { UnitCost = null, Prices = [new StockPriceDto("EUR", null)] },
            });

        var stock = await Open(api);
        string PriceOf(Guid item) => stock.Overview.Rows.Single(r => r.ItemId == item).PriceLines[0].Value;
        Assert.Equal("0,00 €", PriceOf(OilId));
        Assert.Equal("Kein Einkaufspreis in der Währung des Standorts", PriceOf(TowelId));

        Assert.Equal(["Peelingsalz", "Algenmaske", "Massageöl", "Badezusatz"], stock.Overview.Rows.Select(r => r.Name));
        Assert.Equal(["Zu tun · 1", "Vorrätig · 2", "", "Ohne Bestand · 1"], stock.Overview.Rows.Select(r => r.GroupHeader));

        stock.Overview.Search = "a";
        Assert.DoesNotContain("Massageöl", stock.Overview.Rows.Where(r => r.HasGroupHeader).Select(r => r.Name));
        stock.Overview.Search = "maske";
        Assert.Equal("Vorrätig · 1", Assert.Single(stock.Overview.Rows).GroupHeader);
    }

    [Fact]
    public async Task Given_ein_Material_mit_Code_When_nach_einem_Teil_des_Codes_gesucht_wird_Then_findet_die_Liste_es_und_ein_unbekannter_Code_fragt_weiter()
    {
        const string Part = "90012345";
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Cancelled);
        var stock = new StockViewModel(CodedApi().On($"GET /api/stock/items/by-barcode?code={Part}", null, HttpStatusCode.NotFound).Client(), TestData.Owner(), new FixedTime()) { Dialogs = dialogs };
        await stock.EnsureLoadedAsync();
        stock.SetTab(StockTab.Stock);

        stock.ScanText = Part;
        Assert.Equal("Massageöl", Assert.Single(stock.Overview.Rows).Name);

        // Acht Ziffern sind ein gescannter Code, auch wenn sie Teil eines längeren sind: Enter fragt weiter.
        await stock.ScanCommand.ExecuteAsync(null);
        Assert.Single(dialogs.Asked);
    }

    [Fact]
    public async Task Given_Massageoel_hat_einen_Code_When_Bestand_oeffnet_Then_nennt_nur_seine_Zeile_den_Code_am_Ende_des_Namens_und_das_Handtuch_hat_keinen()
    {
        var stock = await Open(CodedApi());

        var oil = stock.Overview.Rows.Single(r => r.ItemId == OilId);
        var towel = stock.Overview.Rows.Single(r => r.ItemId == TowelId);
        Assert.Equal(Ean, oil.Code);
        Assert.StartsWith("Massageöl", oil.Summary, StringComparison.Ordinal);
        Assert.EndsWith($", Code {Ean}", oil.Summary, StringComparison.Ordinal);
        Assert.Equal("", towel.Code);
        Assert.StartsWith("Handtuch", towel.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Given_Massageoel_hat_einen_Code_When_die_Bedarfspruefung_laedt_Then_traegt_die_Zeile_den_Code_und_nennt_ihn_im_Namen()
    {
        var stock = await Open(CodedApi());

        var oil = Assert.Single(stock.Demand.Rows, r => r.Material == "Massageöl");
        Assert.Equal(Ean, oil.Code);
        Assert.StartsWith("Massageöl", oil.Summary, StringComparison.Ordinal);
        Assert.EndsWith($", Code {Ean}", oil.Summary, StringComparison.Ordinal);
        Assert.Equal("", Assert.Single(stock.Demand.Rows, r => r.Material == "Handtuch").Code);
    }

    [Fact]
    public async Task Given_Massageoel_hat_einen_Code_When_der_Bestellvorschlag_laedt_Then_traegt_die_Zeile_den_Code_und_nennt_ihn_im_Namen()
    {
        var stock = await Open(CodedApi());

        var oil = Assert.Single(stock.Orders.Suggestions);
        Assert.Equal(Ean, oil.Code);
        Assert.StartsWith("Massageöl", oil.Summary, StringComparison.Ordinal);
        Assert.EndsWith($", Code {Ean}", oil.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Given_Massageoel_hat_einen_Code_When_die_Chargen_Aufgaben_laden_Then_traegt_die_bald_ablaufende_Charge_den_Code_und_die_abgelaufene_des_Handtuchs_keinen()
    {
        var stock = await Open(CodedApi());

        var soon = Assert.Single(stock.Tasks.Expiring);
        Assert.Equal(Ean, soon.Code);
        Assert.StartsWith("Massageöl", soon.Summary, StringComparison.Ordinal);
        Assert.EndsWith($", Code {Ean}", soon.Summary, StringComparison.Ordinal);
        Assert.Equal("", Assert.Single(stock.Tasks.Expired).Code);
    }

    [Fact]
    public async Task Given_ein_Material_mit_abgelaufener_Charge_When_der_Name_der_Zeile_gebildet_wird_Then_steht_abgelaufen_nur_einmal_darin()
    {
        var api = Api().On($"GET {Route("/batches")}", new StockBatchesDto(Vienna.Id, new DateOnly(2027, 3, 1), 14,
            [new StockBatchDto(OilId, "Massageöl", "Flasche", "L-0", new DateOnly(2027, 2, 1), 3m, default, true, true, MainId, "Hauptlager")]));
        var stock = await Open(api);

        var summary = stock.Overview.Rows.Single(r => r.ItemId == OilId).Summary;

        Assert.Equal("abgelaufen", stock.Overview.Rows.Single(r => r.ItemId == OilId).StatusText);
        Assert.Equal(1, summary.Split("abgelaufen").Length - 1);
    }

    [Fact]
    public async Task Given_im_Bestand_ist_ein_Lagerort_gewaehlt_When_der_Link_der_Uebersicht_folgt_Then_zeigt_der_Bestand_den_ganzen_Standort()
    {
        var stock = await Open(Api());
        stock.SetTab(StockTab.Stock);
        stock.SelectedPlace = stock.PlaceFilter.Single(p => p.Id == ShopId);
        await Task.Delay(50, TestContext.Current.CancellationToken);
        stock.SetTab(StockTab.Overview);

        Assert.Single(stock.Todo.Items, i => i.Title.Contains("unter dem Mindestbestand", StringComparison.Ordinal)).LinkCommand!.Execute(null);
        await Task.Delay(50, TestContext.Current.CancellationToken);

        Assert.Null(stock.SelectedPlace?.Id);
        Assert.Equal(TowelId, Assert.Single(stock.Overview.Rows).ItemId);
    }

    [Fact]
    public async Task Given_die_Chargen_sind_nicht_geladen_When_nichts_anderes_zu_tun_ist_Then_meldet_die_Uebersicht_keine_Ordnung()
    {
        var api = Api()
            .On($"GET {Route("/batches")}", new { }, HttpStatusCode.InternalServerError)
            .On($"GET {Route("/reorder")}", new List<ReorderSuggestionDto>())
            .On($"GET {Route()}", new StockOverviewDto(Vienna.Id, 14, 10m, [new StockLevelDto(OilId, "Massageöl", "Flasche", 10, 2, 125m, 3, 0, false, TreatmentsCovered: 80)]));

        var stock = await Open(api);

        Assert.Empty(stock.Todo.Items);
        Assert.True(stock.Todo.HasGaps);
        Assert.False(stock.Todo.IsEmpty);
    }

    [Fact]
    public async Task Given_ein_Sprung_ohne_Material_When_Open_Then_zeigt_das_Lager_die_Uebersicht()
    {
        var stock = await Open(Api());
        stock.SetTab(StockTab.Movements);

        stock.Open(null, null, null);

        Assert.Equal(StockTab.Overview, stock.Tab);
    }

    private static CurrentUser WithRights(params AccessRight[] rights) =>
        new("u9", "recht@aispa.test", "Rolf", 1, new CurrentAccess(Guid.NewGuid(), "Test-Spa", StaffRole.Manager, true, []), null, rights);
}
