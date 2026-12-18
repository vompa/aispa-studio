using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using static AispaStudio.Desktop.Tests.StockSample;

namespace AispaStudio.Desktop.Tests;

/// <summary>R05 Slice 101 (Ä191): native Maske „Lager“ im Fenster: Material anlegen, Wareneingang und Inventur per Klick und Eingabe, Bildtests, Scans.</summary>
public sealed partial class ViewTests
{
    /// <summary>Die Bildtests laufen am 19.10.2026; „die letzten 30 Tage“ der Bewegungen beginnen am 19.9.</summary>
    private static StubApi StockApi() => StockSample.Api(Api(), period: "from=2026-09-19&until=2026-10-19", locationList: false);

    /// <summary>Öffnet das Lager im Reiter „Bestand“, Ansicht „Material“ (der Start steht seit Slice 143 in der Übersicht; <see cref="OpenStockOverview"/> lässt sie stehen).</summary>
    private static async Task<(ShellViewModel Shell, StockViewModel Stock)> OpenStock(Window window, MainViewModel main)
    {
        var (shell, stock) = await OpenStockOverview(window, main);
        stock.SetTab(StockTab.Stock);
        await Pump(Settling);
        return (shell, stock);
    }

    private static async Task<(ShellViewModel Shell, StockViewModel Stock)> OpenStockOverview(Window window, MainViewModel main)
    {
        var shell = await OpenAdminPage(window, main);
        shell.AdminPage.SelectedArea = shell.AdminPage.Areas.Single(a => a.Key == "stock");
        await Pump(Settling);
        await Pump(Settling);
        Assert.Same(shell.AdminPage.Stock, shell.AdminPage.Content);
        Assert.True(shell.AdminPage.Stock!.IsLoaded);
        return (shell, shell.AdminPage.Stock);
    }

    private static TextBox CountField(Window window, string material) =>
        window.GetVisualDescendants().OfType<TextBox>().First(t => AutomationProperties.GetName(t) == $"Gezählt {material}");

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Verwaltung_Lager(string theme) => Render(theme, "verwaltung-lager", async (window, main) =>
    {
        var (shell, stock) = await OpenStock(window, main);
        Assert.True(Shows(window, "Massageöl"));
        Assert.True(Shows(window, "unter Minimum"));
        Assert.Equal("Bestand", Named<TabButton>(window, "StockTabButton").Content);
        stock.Overview.Book(OilId);
        await Pump(Settling);
        Assert.Same(stock.Booking.Items.Single(i => i.Id == OilId), Named<ComboBox>(window, "MovementItemField").SelectedItem);
        return shell.AdminPage;
    }, StockApi());

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Verwaltung_Lager_Inventur(string theme) => Render(theme, "verwaltung-lager-inventur", async (window, main) =>
    {
        var (shell, stock) = await OpenStock(window, main);
        await ClickScrolled(window, "CountTabButton");
        await ClickScrolled(window, "StartCountButton");
        CountField(window, "Massageöl").Text = "8";
        await Pump(Settling);
        Assert.True(Shows(window, "Inventur: Hauptlager"));
        Assert.Equal(1, stock.Count.ChangeCount);
        return shell.AdminPage;
    }, StockApi());

    private static readonly string[] KindTabNames = ["ReceiptTab", "RefillTab", "TransferTab", "CorrectionTab"];

    /// <summary>Die vier Arten stehen sichtbar in zwei Spalten und zwei Zeilen innerhalb der Karte, keine Beschriftung ist abgeschnitten.</summary>
    private static void AssertKindGrid(Window window)
    {
        var card = Named<Border>(window, "BookingCard");
        var corners = new List<Point>();
        foreach (var name in KindTabNames)
        {
            var option = Named<RadioButton>(window, name);
            Assert.True(option.IsEffectivelyVisible, $"{name} sichtbar");
            var corner = option.TranslatePoint(new Point(option.Bounds.Width, option.Bounds.Height), card)!.Value;
            Assert.True(corner.X <= card.Bounds.Width && corner.Y <= card.Bounds.Height, $"{name} liegt innerhalb der Karte ({corner.X:F0} von {card.Bounds.Width:F0})");
            corners.Add(option.TranslatePoint(default, card)!.Value);
            var label = option.GetVisualDescendants().OfType<TextBlock>().First();
            Assert.True(label.TextLayout.TextLines.Count == 1 && label.TextLayout.Width <= label.Bounds.Width + 1, $"{name}: {label.TextLayout.Width:F0} von {label.Bounds.Width:F0}");
            Assert.True(RightOf(window, label) <= RightOf(window, option) + 0.5, $"{name}: Text ragt aus dem Optionsfeld");
        }

        Assert.Equal((corners[0].Y, corners[2].Y, corners[0].X, corners[1].X), (corners[1].Y, corners[3].Y, corners[2].X, corners[3].X));
    }

    [Fact]
    public async Task Verwaltung_Lager_Bewegung_buchen_zeigt_bei_mehreren_Lagerorten_alle_vier_Arten_als_Optionsfelder_in_der_Leiste()
    {
        try
        {
            await Render("hell", "verwaltung-lager-reiter", async (window, main) =>
            {
                var (shell, stock) = await OpenStock(window, main);
                await SetMinimumWindow(window, shell);
                await ClickScrolled(window, "BookMovementButton");
                await Pump(Settling);
                AssertKindGrid(window);
                SaveShot(window, "verwaltung-lager-buchen-1100", "hell");
                window.Width = 1440;
                window.Height = 900;
                await Pump(Settling);
                SaveShot(window, "verwaltung-lager-buchen-1440", "hell");

                // Ein Klick wählt die Art
                ClickCenter(window, Named<RadioButton>(window, "CorrectionTab"));
                await Pump(Settling);
                Assert.True(stock.Booking.IsCorrection);
                Assert.True(Named<RadioButton>(window, "CorrectionTab").IsChecked);

                // Die Pfeiltasten der Gruppe wechseln die Art, nicht nur den Haken
                Press(window, PhysicalKey.ArrowLeft);
                await Pump(Settling);
                Assert.True(stock.Booking.IsTransfer);

                ChooseTextSize(main, TextSize.ExtraLarge);
                await SetMinimumWindow(window, shell);
                await Pump(Settling);
                AssertKindGrid(window);
                SaveShot(window, "verwaltung-lager-buchen-sehr-gross-1100", "hell");

                // Fehlen Nachfüllen und Umbuchen (nur ein Lagerort, ein Standort), rückt „Korrektur“ ohne Loch neben „Wareneingang“
                Named<RadioButton>(window, "RefillTab").IsVisible = false;
                Named<RadioButton>(window, "TransferTab").IsVisible = false;
                await Pump(Settling);
                Assert.Equal(TopOf(window, Named<RadioButton>(window, "ReceiptTab")), TopOf(window, Named<RadioButton>(window, "CorrectionTab")), 0.5);
                return shell.AdminPage;
            }, StockApi());
        }
        finally
        {
            await Session.Dispatch(() =>
            {
                ResetTextSize();
                return Task.FromResult(true);
            }, CancellationToken.None);
        }
    }

    [Fact]
    public Task Material_anlegen_ueber_Klick()
    {
        var api = StockApi();
        return Render("hell", "verwaltung-lager-material-angelegt", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);

            // Genau ein Primärknopf in der Ansicht, solange keine Seitenleiste offen ist: „Bewegung buchen“; „Material anlegen“ in der Liste ist sekundär (Brief 5.1).
            var primaries = window.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible && b.Classes.Contains("primary")).Select(b => b.Name);
            Assert.Equal(["BookMovementButton"], primaries);

            await ClickScrolled(window, "NewItemButton");
            await Pump(Settling);
            Assert.True(Named<Button>(window, "CreateItemButton").IsEffectivelyEnabled);

            await TypeInto(window, "ItemNameField", "Duftkerze");
            await TypeInto(window, "ItemUnitCostField", "2,5");
            Named<ComboBox>(window, "ItemSupplierField").SelectedItem = stock.ItemForm.Suppliers.Single(s => s.Name == "Lavendelhof");
            Assert.True(stock.HasUnsavedChanges);
            // Handbuchbild mit offener Seitenleiste: nach dem Anlegen ist sie zu
            await Pump(Settling);
            SaveShot(window, "verwaltung-lager-material", "hell");
            await ClickScrolled(window, "CreateItemButton");
            await Pump(Settling);

            var sent = System.Text.Json.JsonSerializer.Deserialize<StockItemInput>(Assert.Single(api.Calls, c => c.Route == "POST /api/stock/items").Body!, ApiClient.Json)!;
            Assert.Equal(("Duftkerze", "Stück", 2.5m, stock.ItemForm.Suppliers.Single(s => s.Name == "Lavendelhof").Id), (sent.Name, sent.Unit, sent.UnitCost, sent.SupplierId));
            Assert.True(Shows(window, "Duftkerze angelegt"));
            Assert.False(Named<SidePanel>(window, "StockItemPanel").IsEffectivelyVisible);
            Assert.Equal("", stock.ItemForm.ItemName);
            Assert.False(stock.HasUnsavedChanges);
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Wareneingang_buchen_ueber_Klick()
    {
        var api = StockApi();
        return Render("hell", "verwaltung-lager-wareneingang", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);

            await ClickScrolled(window, "BookMovementButton");
            Assert.True(stock.Booking.IsOpen);
            Assert.True(Named<Button>(window, "BookButton").IsEffectivelyEnabled);
            Named<ComboBox>(window, "MovementItemField").SelectedItem = stock.Booking.Items.Single(i => i.Id == OilId);
            await TypeInto(window, "MovementAmountField", "4");
            await TypeInto(window, "MovementBatchField", "L-9");
            Assert.True(Named<Button>(window, "BookButton").IsEffectivelyEnabled);
            await ClickScrolled(window, "BookButton");
            await Pump(Settling);

            var sent = SentMovement(api);
            Assert.Equal((OilId, StockMovementKind.GoodsReceipt, 4m, "L-9", MainId), (sent.ItemId, sent.Kind, sent.Quantity, sent.Batch, sent.StoragePlaceId));
            Assert.True(Shows(window, "Gebucht"));
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Inventur_zaehlen_und_buchen_ueber_Eingabe_und_Klick()
    {
        var api = StockApi();
        return Render("hell", "verwaltung-lager-inventur-gebucht", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);

            await ClickScrolled(window, "CountTabButton");
            await ClickScrolled(window, "StartCountButton");
            var field = CountField(window, "Massageöl");
            field.BringIntoView();
            await Pump(Settling);
            ClickCenter(window, field);
            await Pump();
            field.SelectAll();
            window.KeyTextInput("8");
            await Pump(Settling);
            Assert.True(stock.HasUnsavedChanges);
            Assert.True(Named<Button>(window, "BookCountButton").IsEffectivelyEnabled);

            await ClickScrolled(window, "BookCountButton");
            Assert.Equal("Inventur buchen?", Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current).Title);
            Assert.Empty(SentMovements(api));
            ClickCenter(window, DialogButton(window, "ConfirmButton"));
            await Pump(Settling);

            var sent = Assert.Single(SentMovements(api));
            Assert.Equal((OilId, StockMovementKind.Count, 8m, MainId), (sent.ItemId, sent.Kind, sent.Quantity, sent.StoragePlaceId));
            Assert.True(Shows(window, "Inventur gebucht: 1 Position"));
            Assert.False(stock.Count.IsCounting);
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Lagerort_loeschen_fragt_nach_und_sendet_DELETE()
    {
        var api = StockApi();
        return Render("hell", "verwaltung-lager-lagerorte", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);
            await OpenPlaces(window, stock);
            stock.PlacesAdmin.SelectedRow = stock.PlacesAdmin.Rows.Single(r => r.Id == ShopId);
            await Pump(Settling);
            Assert.Equal("Verkaufsregal", Named<TextBox>(window, "PlaceNameField").Text);

            // Löschen liegt seit ADR 0099 im Menü „⋯“ im Kopf der Karte; der Dialog fragt nach, gesendet wird erst nach der Bestätigung.
            ClickCenter(window, MoreButton(window, "PlaceMoreMenu"));
            await Pump(Settling);
            ClickCenter(window, window.GetVisualDescendants().OfType<MenuItem>().Single(i => i.IsEffectivelyVisible && (string?)i.Header == "Löschen …"));
            await Pump(Settling);
            Assert.Equal("„Verkaufsregal“ löschen?", Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current).Title);
            Assert.Equal(0, CallsTo(api, $"DELETE {Route($"/storage-places/{ShopId}")}"));
            ClickCenter(window, DialogButton(window, "ConfirmButton"));
            await Pump(Settling);

            Assert.Equal(1, CallsTo(api, $"DELETE {Route($"/storage-places/{ShopId}")}"));
            Assert.True(Shows(window, "Lagerort gelöscht"));
            return shell.AdminPage;
        }, api);
    }

    private static object Choice(ComboBox box, string text) => box.Items.Cast<object>().First(o => o.ToString() == text);

    private static Button OrderButton(Window window, string name) =>
        window.GetVisualDescendants().OfType<Button>().First(b => AutomationProperties.GetName(b) == name);

    private static TextBox OrderQuantity(Window window) =>
        window.GetVisualDescendants().OfType<TextBox>().First(t => AutomationProperties.GetName(t) == "Menge Massageöl (Flasche)");

    [Fact]
    public Task Given_Vorschlag_unter_dem_Mindestbestellwert_When_die_Leitung_die_Bestellung_oeffnet_Then_warnt_die_Maske_mit_dem_fehlenden_Betrag() =>
        Render("hell", "verwaltung-lager-bestellungen", async (window, main) =>
        {
            var (shell, _) = await OpenStock(window, main);

            await ClickScrolled(window, "OrdersTabButton");
            await Pump(Settling);

            Assert.True(Shows(window, "Unter dem Mindestbestellwert von 150,00 €: es fehlen 87,50 €."));
            Assert.True(Shows(window, "3 Flasche am Tag × 5 Tage, Termine 9 Flasche"));
            Assert.True(Shows(window, "Geht per Mail an bestellung@lavendelhof.example."));
            return shell.AdminPage;
        }, StockApi());

    [Fact]
    public Task Given_Bestellen_und_senden_When_die_Leitung_bestaetigt_Then_geht_die_Bestellung_an_die_API_und_steht_auf_bestellt()
    {
        var api = StockApi();
        return Render("hell", "verwaltung-lager-bestellt", async (window, main) =>
        {
            var (shell, _) = await OpenStock(window, main);
            await ClickScrolled(window, "OrdersTabButton");
            await Pump(Settling);

            await ClickOrder(window, "Bestellung 7 bestellen und senden");
            await Pump(Settling);
            var dialog = Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current);
            Assert.Equal("Bestellung 7 senden?", dialog.Title);
            Assert.Contains("bestellung@lavendelhof.example", dialog.Message, StringComparison.Ordinal);
            Assert.Contains("es fehlen 87,50 €", dialog.Message, StringComparison.Ordinal);
            Assert.Equal(0, CallsTo(api, $"POST /api/stock/orders/{OrderId}/send"));

            ClickCenter(window, DialogButton(window, "ConfirmButton"));
            await Pump(Settling);
            await Pump(Settling);

            Assert.Equal(1, CallsTo(api, $"POST /api/stock/orders/{OrderId}/send"));
            Assert.True(Shows(window, "bestellt"));
            Assert.True(Shows(window, "Bestellung 7 bestellt, Mail ist unterwegs"));
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Given_Bestellen_und_senden_When_die_Leitung_im_Dialog_abbricht_Then_geht_nichts_hinaus()
    {
        var api = StockApi();
        return Render("hell", "verwaltung-lager-bestellung-abbrechen", async (window, main) =>
        {
            var (shell, _) = await OpenStock(window, main);
            await ClickScrolled(window, "OrdersTabButton");
            await Pump(Settling);

            await ClickOrder(window, "Bestellung 7 bestellen und senden");
            await Pump(Settling);
            ClickCenter(window, DialogButton(window, "CancelButton"));
            await Pump(Settling);

            Assert.Equal(0, CallsTo(api, $"POST /api/stock/orders/{OrderId}/send"));
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Menge_im_Entwurf_aendern_speichert_ueber_Klick_und_rechnet_die_Warnung_neu()
    {
        var api = StockApi();
        return Render("hell", "verwaltung-lager-bestellung-menge", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);
            await ClickScrolled(window, "OrdersTabButton");
            await Pump(Settling);

            OrderQuantity(window).Text = "12";
            await Pump(Settling);
            Assert.True(stock.HasUnsavedChanges);
            await ClickOrder(window, "Mengen der Bestellung 7 speichern");
            await Pump(Settling);
            await Pump(Settling);

            var sent = System.Text.Json.JsonSerializer.Deserialize<PurchaseOrderInput>(Assert.Single(api.Calls, c => c.Route == $"PUT /api/stock/orders/{OrderId}").Body!, ApiClient.Json)!;
            Assert.Equal(12m, sent.Lines.Single().Quantity);
            Assert.False(stock.HasUnsavedChanges);
            Assert.Equal("12", OrderQuantity(window).Text);
            Assert.False(Shows(window, "Unter dem Mindestbestellwert von 150,00 €: es fehlen 87,50 €."));
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Given_geaenderte_Menge_unter_dem_Mindestwert_When_direkt_gesendet_Then_nennt_die_Rueckfrage_den_neuen_Fehlbetrag()
    {
        var api = StockApi();
        return Render("hell", "verwaltung-lager-bestellung-neuer-fehlbetrag", async (window, main) =>
        {
            var (shell, _) = await OpenStock(window, main);
            await ClickScrolled(window, "OrdersTabButton");
            await Pump(Settling);

            OrderQuantity(window).Text = "2";
            await Pump(Settling);
            await ClickOrder(window, "Bestellung 7 bestellen und senden");
            await Pump(Settling);

            Assert.Contains("es fehlen 125,00 €", Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current).Message, StringComparison.Ordinal);
            Assert.Equal(0, CallsTo(api, $"POST /api/stock/orders/{OrderId}/send"));
            ClickCenter(window, DialogButton(window, "CancelButton"));
            await Pump(Settling);
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Given_ungueltige_Menge_When_gespeichert_Then_Fehler_am_Feld_und_kein_Aufruf()
    {
        var api = StockApi();
        return Render("hell", "verwaltung-lager-bestellung-fehler", async (window, main) =>
        {
            var (shell, _) = await OpenStock(window, main);
            await ClickScrolled(window, "OrdersTabButton");
            await Pump(Settling);

            OrderQuantity(window).Text = "viel";
            await Pump(Settling);
            await ClickOrder(window, "Mengen der Bestellung 7 speichern");
            await Pump(Settling);

            Assert.True(Shows(window, "Eine Zahl ab 0 eingeben, zum Beispiel 500."));
            Assert.Equal(0, CallsTo(api, $"PUT /api/stock/orders/{OrderId}"));
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Given_kleinstes_Fenster_When_per_Tab_durch_die_Bestellkarte_Then_werden_Senden_und_Speichern_sichtbar_und_Strg_S_speichert_die_Mengen()
    {
        var api = StockApi();
        return Render("hell", "verwaltung-lager-bestellung-kleinstes-fenster", async (window, main) =>
        {
            window.Width = 1100;
            window.Height = 680;
            var (shell, stock) = await OpenStock(window, main);
            await ClickScrolled(window, "OrdersTabButton");
            await Pump(Settling);

            var scroll = Named<ScrollViewer>(window, "StockScroll");
            var quantity = OrderQuantity(window);
            quantity.Text = "12";
            await Pump(Settling);
            quantity.Focus();
            var seen = new HashSet<string>();
            for (var step = 0; step < 15 && seen.Count < 2; step++)
            {
                Press(window, PhysicalKey.Tab);
                await Pump(Settling);
                if (window.FocusManager!.GetFocusedElement() is Button { } button && AutomationProperties.GetName(button) is { } name
                    && (name == "Bestellung 7 bestellen und senden" || name == "Mengen der Bestellung 7 speichern"))
                {
                    var top = button.TranslatePoint(new Point(0, 0), scroll)!.Value.Y;
                    Assert.True(top >= 0 && top + button.Bounds.Height <= scroll.Bounds.Height, $"{name} liegt bei {top} außerhalb der sichtbaren Höhe {scroll.Bounds.Height}");
                    seen.Add(name);
                }
            }

            Assert.Equal(2, seen.Count);

            Assert.True(stock.HasUnsavedChanges);
            PressSave(window);
            await Pump(Settling);
            await Pump(Settling);

            Assert.Equal(1, CallsTo(api, $"PUT /api/stock/orders/{OrderId}"));
            Assert.False(stock.HasUnsavedChanges);
            return shell.AdminPage;
        }, api);
    }

    private static TextBox FieldNamed(Window window, string name) =>
        window.GetVisualDescendants().OfType<TextBox>().First(t => t.IsEffectivelyVisible && AutomationProperties.GetName(t) == name);

    private static async Task ClickOrder(Window window, string name)
    {
        var button = OrderButton(window, name);
        button.BringIntoView();
        await Pump(Settling);
        ClickCenter(window, button);
        await Pump(Settling);
        await Pump(Settling);
    }

    private static StubApi OrderedApi() => StockSample.Api(Api(), period: "from=2026-09-19&until=2026-10-19", locationList: false, startOrder: OrderedOrder);

    private static PurchaseOrderDeliveryInput SentDelivery(StubApi api) =>
        System.Text.Json.JsonSerializer.Deserialize<PurchaseOrderDeliveryInput>(Assert.Single(api.Calls, c => c.Route == $"POST /api/stock/orders/{OrderId}/deliveries").Body!, ApiClient.Json)!;

    [Fact]
    public Task Given_bestellte_Lieferung_When_der_Wareneingang_in_der_App_gebucht_wird_Then_steigt_der_Bestand_und_die_Bestellung_steht_auf_geliefert()
    {
        var api = OrderedApi();
        return Render("hell", "verwaltung-lager-lieferung", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);
            await ClickScrolled(window, "OrdersTabButton");
            await Pump(Settling);

            Assert.Equal("5", FieldNamed(window, "Geliefert Massageöl (Flasche)").Text);
            FieldNamed(window, "Charge Massageöl").Text = "L-9";
            FieldNamed(window, "Lieferschein der Bestellung 7").Text = "LS-3";
            await Pump(Settling);
            await ClickOrder(window, "Lieferung zu Bestellung 7 buchen");

            var sent = SentDelivery(api);
            var line = Assert.Single(sent.Lines);
            Assert.Equal((DraftOrder.Lines[0].Id, 5m, "L-9", "LS-3"), (line.LineId, line.Quantity, line.Batch, sent.DeliveryNote));
            Assert.True(Shows(window, "Lieferung zu Bestellung 7 gebucht"));
            Assert.True(Shows(window, "geliefert"));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible && AutomationProperties.GetName(b) == "Lieferung zu Bestellung 7 buchen");
            Assert.Equal("15", stock.Overview.Rows.Single(r => r.ItemId == OilId).QuantityText);
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Given_Teillieferung_When_gebucht_Then_teilweise_geliefert_und_der_Rest_ist_vorbelegt_und_Abschliessen_fragt_nach()
    {
        var api = OrderedApi();
        return Render("hell", "verwaltung-lager-teillieferung", async (window, main) =>
        {
            var (shell, _) = await OpenStock(window, main);
            await ClickScrolled(window, "OrdersTabButton");
            await Pump(Settling);

            FieldNamed(window, "Geliefert Massageöl (Flasche)").Text = "2";
            await Pump(Settling);
            await ClickOrder(window, "Lieferung zu Bestellung 7 buchen");

            Assert.True(Shows(window, "teilweise geliefert"));
            Assert.Equal("3", FieldNamed(window, "Geliefert Massageöl (Flasche)").Text);

            await ClickOrder(window, "Bestellung 7 abschließen");
            Assert.Equal("Bestellung 7 abschließen?", Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current).Title);
            Assert.Equal(0, CallsTo(api, $"POST /api/stock/orders/{OrderId}/close"));
            ClickCenter(window, DialogButton(window, "ConfirmButton"));
            await Pump(Settling);
            await Pump(Settling);
            Assert.Equal(1, CallsTo(api, $"POST /api/stock/orders/{OrderId}/close"));
            Assert.True(Shows(window, "Bestellung 7 abgeschlossen"));
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Given_falsche_Liefermenge_When_gebucht_Then_Fehler_am_Feld_und_kein_Aufruf()
    {
        var api = OrderedApi();
        return Render("hell", "verwaltung-lager-lieferung-fehler", async (window, main) =>
        {
            var (shell, _) = await OpenStock(window, main);
            await ClickScrolled(window, "OrdersTabButton");
            await Pump(Settling);

            FieldNamed(window, "Geliefert Massageöl (Flasche)").Text = "viel";
            await Pump(Settling);
            await ClickOrder(window, "Lieferung zu Bestellung 7 buchen");

            Assert.True(Shows(window, "Eine Zahl ab 0 eingeben, zum Beispiel 500."));
            Assert.Equal(0, CallsTo(api, $"POST /api/stock/orders/{OrderId}/deliveries"));
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Given_unlesbares_Ablaufdatum_When_gebucht_Then_geht_keine_Lieferung_hinaus()
    {
        var api = OrderedApi();
        return Render("hell", "verwaltung-lager-lieferung-datum", async (window, main) =>
        {
            var (shell, _) = await OpenStock(window, main);
            await ClickScrolled(window, "OrdersTabButton");
            await Pump(Settling);

            var date = window.GetVisualDescendants().OfType<DateField>().First(d => d.IsEffectivelyVisible && AutomationProperties.GetName(d) == "Ablaufdatum Massageöl");
            date.Text = "32.13.2026";
            date.Commit();
            await Pump(Settling);
            await ClickOrder(window, "Lieferung zu Bestellung 7 buchen");

            Assert.Equal(0, CallsTo(api, $"POST /api/stock/orders/{OrderId}/deliveries"));
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Given_anderer_Arbeitsplatz_bucht_When_das_Lager_neu_laedt_Then_steht_der_neue_Rest_und_die_Charge_bleibt()
    {
        var api = OrderedApi();
        return Render("hell", "verwaltung-lager-lieferung-anderswo", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);
            await ClickScrolled(window, "OrdersTabButton");
            await Pump(Settling);

            FieldNamed(window, "Charge Massageöl").Text = "L-9";
            await Pump(Settling);
            api.On($"GET {Route("/orders")}", new[] { OrderedOrder with { Status = PurchaseOrderStatus.PartiallyReceived, Lines = [OrderedOrder.Lines[0] with { Received = 3m }] } });
            await stock.ReloadAsync();
            await Pump(Settling);

            Assert.Equal("2", FieldNamed(window, "Geliefert Massageöl (Flasche)").Text);
            Assert.Equal("L-9", FieldNamed(window, "Charge Massageöl").Text);
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Given_offener_Bestelltext_When_die_Menge_geaendert_wird_Then_verschwindet_der_alte_Text()
    {
        var api = StockApi();
        return Render("hell", "verwaltung-lager-bestelltext-alt", async (window, main) =>
        {
            var (shell, _) = await OpenStock(window, main);
            await ClickScrolled(window, "OrdersTabButton");
            await Pump(Settling);

            await ClickOrder(window, "Bestelltext der Bestellung 7");
            Assert.Equal(OrderText, FieldNamed(window, "Bestelltext der Bestellung 7 zum Kopieren").Text);
            OrderQuantity(window).Text = "12";
            await Pump(Settling);

            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBox>(), t => t.IsEffectivelyVisible && AutomationProperties.GetName(t) == "Bestelltext der Bestellung 7 zum Kopieren");
            return shell.AdminPage;
        }, api);
    }

    private static readonly string[] DeliveryRefused = ["Gelieferte Menge angeben."];

    [Fact]
    public Task Given_API_lehnt_die_Lieferung_ab_When_gebucht_Then_steht_ihr_Text_da_und_die_Eingaben_bleiben()
    {
        var api = OrderedApi().On($"POST /api/stock/orders/{OrderId}/deliveries", new { errors = new { lines = DeliveryRefused } }, System.Net.HttpStatusCode.BadRequest);
        return Render("hell", "verwaltung-lager-lieferung-abgelehnt", async (window, main) =>
        {
            var (shell, _) = await OpenStock(window, main);
            await ClickScrolled(window, "OrdersTabButton");
            await Pump(Settling);

            FieldNamed(window, "Charge Massageöl").Text = "L-9";
            await Pump(Settling);
            await ClickOrder(window, "Lieferung zu Bestellung 7 buchen");

            Assert.True(Shows(window, "Gelieferte Menge angeben."));
            Assert.Equal("L-9", FieldNamed(window, "Charge Massageöl").Text);
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Given_Eingaben_zur_Lieferung_When_das_Lager_neu_laedt_Then_bleiben_sie_stehen_und_gelten_nicht_als_ungesichert()
    {
        var api = OrderedApi();
        return Render("hell", "verwaltung-lager-lieferung-neuladen", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);
            await ClickScrolled(window, "OrdersTabButton");
            await Pump(Settling);

            FieldNamed(window, "Geliefert Massageöl (Flasche)").Text = "2";
            FieldNamed(window, "Charge Massageöl").Text = "L-9";
            await Pump(Settling);
            await stock.ReloadAsync();
            await Pump(Settling);

            Assert.Equal("2", FieldNamed(window, "Geliefert Massageöl (Flasche)").Text);
            Assert.Equal("L-9", FieldNamed(window, "Charge Massageöl").Text);
            Assert.False(stock.HasUnsavedChanges);
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Given_Entwurf_mit_geaenderter_Menge_When_als_bestellt_markiert_Then_erst_speichern_dann_markieren_ohne_Mail()
    {
        var api = StockApi();
        return Render("hell", "verwaltung-lager-als-bestellt", async (window, main) =>
        {
            var (shell, _) = await OpenStock(window, main);
            await ClickScrolled(window, "OrdersTabButton");
            await Pump(Settling);

            OrderQuantity(window).Text = "12";
            await Pump(Settling);
            await ClickOrder(window, "Bestellung 7 als bestellt markieren");

            var calls = api.Calls.Select(c => c.Route).ToList();
            var put = calls.IndexOf($"PUT /api/stock/orders/{OrderId}");
            Assert.InRange(put, 0, calls.IndexOf($"POST /api/stock/orders/{OrderId}/ordered") - 1);
            Assert.Equal(0, CallsTo(api, $"POST /api/stock/orders/{OrderId}/send"));
            Assert.True(Shows(window, "Bestellung 7 als bestellt markiert"));
            Assert.Equal("12", FieldNamed(window, "Geliefert Massageöl (Flasche)").Text);
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Given_Bestellung_When_der_Bestelltext_geoeffnet_wird_Then_steht_der_Text_der_API_zum_Kopieren_da()
    {
        var api = OrderedApi();
        return Render("hell", "verwaltung-lager-bestelltext", async (window, main) =>
        {
            var (shell, _) = await OpenStock(window, main);
            await ClickScrolled(window, "OrdersTabButton");
            await Pump(Settling);

            await ClickOrder(window, "Bestelltext der Bestellung 7");

            Assert.Equal(1, CallsTo(api, $"GET /api/stock/orders/{OrderId}/text"));
            var text = FieldNamed(window, "Bestelltext der Bestellung 7 zum Kopieren");
            Assert.Equal(OrderText, text.Text);
            Assert.True(text.IsReadOnly);
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Given_bestellte_Bestellung_When_storniert_Then_fragt_die_Maske_und_nennt_die_Absage_beim_Lieferanten()
    {
        var api = OrderedApi();
        return Render("hell", "verwaltung-lager-stornieren", async (window, main) =>
        {
            var (shell, _) = await OpenStock(window, main);
            await ClickScrolled(window, "OrdersTabButton");
            await Pump(Settling);

            await ClickOrder(window, "Bestellung 7 stornieren");
            var dialog = Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current);
            Assert.Equal("Bestellung 7 stornieren?", dialog.Title);
            Assert.Contains("Lieferanten", dialog.Message, StringComparison.Ordinal);
            ClickCenter(window, DialogButton(window, "CancelButton"));
            await Pump(Settling);
            Assert.Equal(0, CallsTo(api, $"POST /api/stock/orders/{OrderId}/close"));
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Given_gebuchte_Termine_ueber_dem_Bestand_When_die_Bedarfspruefung_oeffnet_Then_zeigt_sie_den_Artikel_mit_der_Fehlmenge()
    {
        var api = StockApi();
        return Render("hell", "verwaltung-lager-bedarf", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);
            stock.SetTab(StockTab.Orders);
            await Pump(Settling);
            Named<Control>(window, "DemandList").BringIntoView();
            await Pump(Settling);

            Assert.True(Shows(window, "1 Hinweis zur Bedarfsprüfung"));
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.StartsWith("Fehlt ab ", StringComparison.Ordinal) == true);
            var row = window.GetVisualDescendants().OfType<Grid>().First(g => AutomationProperties.GetName(g)?.StartsWith("Massageöl, Bestand", StringComparison.Ordinal) == true);
            Assert.StartsWith("Massageöl, Bestand 10 Flasche, Bedarf 12 Flasche, es fehlen 2 Flasche, 4 Termine, danach noch für 0 Behandlungen", AutomationProperties.GetName(row), StringComparison.Ordinal);
            Assert.Contains(row.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "2 Flasche");
            Assert.Equal(1, CallsTo(api, $"GET {Route("/demand?from=2026-10-19&until=2026-10-25")}"));

            var period = Named<ComboBox>(window, "DemandPeriodField");
            period.SelectedItem = Choice(period, "Nächste 14 Tage");
            await Pump(Settling);
            Assert.Equal(1, CallsTo(api, $"GET {Route("/demand?from=2026-10-19&until=2026-11-01")}"));
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Given_Bewegungen_mit_verschieden_langen_Namen_Then_stehen_alle_Spalten_unter_ihren_Koepfen_und_passen_in_die_Karte() =>
        Render("hell", "verwaltung-lager-bewegungen-spalten", async (window, main) =>
        {
            var (shell, _) = await OpenStock(window, main);
            await ClickScrolled(window, "MovementsViewButton");
            await Pump(Settling);

            var list = Named<ItemsControl>(window, "MovementList");
            var table = (Control)list.Parent!;
            var rows = table.GetVisualDescendants().OfType<Grid>().Where(g => g.ColumnDefinitions.Count == 7).ToList();
            Assert.True(rows.Count > 2);
            int[] columns = [2, 3, 6];
            foreach (var column in columns)
            {
                var lefts = rows.Select(r => r.Children.Single(c => Grid.GetColumn(c) == column).TranslatePoint(default, table)!.Value.X);
                Assert.Single(lefts.Select(x => Math.Round(x)).Distinct());
            }

            // Nichts ragt rechts hinaus: „Grund und Bezug“ bricht um, statt waagrecht zu scrollen.
            var card = list.FindAncestorOfType<Views.StockMovementsSection>()!;
            Assert.All(rows, r =>
            {
                var detail = r.Children.Single(c => Grid.GetColumn(c) == 6);
                Assert.True(detail.TranslatePoint(new Point(detail.Bounds.Width, 0), card)!.Value.X <= card.Bounds.Width);
            });

            return shell.AdminPage;
        }, StockSample.Api(Api(), period: "from=2026-09-19&until=2026-10-19", locationList: false, movements:
        [
            StockSample.Movement(StockMovementKind.Consumption, -1),
            StockSample.Movement(StockMovementKind.Sale, -1) with { ItemName = "Aromaöl, Mischung nach Wahl", StoragePlaceName = "Verkaufsregal Rezeption" },
            StockSample.Movement(StockMovementKind.Consumption, -30) with { Reason = "Behandlung abgeschlossen, Charge A2610-02, ablaufend 9.9.2027, Termin am Vormittag mit zwei Personen im Spa-Bereich" },
        ]));

    [Fact]
    public Task Given_Charge_mit_Verbrauch_in_einem_Termin_When_die_Rueckverfolgung_oeffnet_Then_zeigt_sie_Bewegungen_und_Termin()
    {
        var api = StockApi();
        return Render("hell", "verwaltung-lager-rueckverfolgung", async (window, main) =>
        {
            var (shell, _) = await OpenStock(window, main);
            await ClickScrolled(window, "MovementsViewButton");
            await Pump(Settling);

            // Ohne Material und Charge ist „Zurückverfolgen“ aktiv; der Klick meldet die Fehler an den Feldern und fragt die API nicht.
            Assert.True(Named<Button>(window, "TraceBatchButton").IsEffectivelyEnabled);
            await ClickScrolled(window, "TraceBatchButton");
            await Pump(Settling);
            Assert.DoesNotContain(api.Calls, c => c.Route.StartsWith("GET /api/stock/batch-usage", StringComparison.Ordinal));
            Assert.True(Shows(window, "Bitte das Material der Charge wählen."));
            Assert.True(Shows(window, "Bitte die Chargennummer eintragen."));
            Assert.True(Named<ComboBox>(window, "TraceItemField").IsFocused);
            var item = Named<ComboBox>(window, "TraceItemField");
            item.SelectedItem = Choice(item, "Massageöl");
            await TypeInto(window, "TraceBatchField", " L-9 ");
            await ClickScrolled(window, "TraceBatchButton");
            await Pump(Settling);

            Assert.Equal(1, CallsTo(api, $"GET /api/stock/batch-usage?itemId={OilId}&batch=L-9"));
            Assert.True(Shows(window, "Massageöl, Charge L-9: 12 Flasche erhalten, 2 Flasche verwendet oder verkauft, 1 Kundin oder Kunde."));
            Assert.True(Shows(window, "Maria Gruber"));
            Assert.True(Shows(window, "Aromaöl-Massage"));
            Assert.True(Shows(window, "Behandlung"));
            Assert.True(Shows(window, "Beleg 42"));
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Given_Charge_ohne_Buchung_und_mit_Sonderzeichen_When_zurueckverfolgt_Then_sagt_die_Maske_dass_nichts_gebucht_ist()
    {
        var api = StockApi().On($"GET /api/stock/batch-usage?itemId={OilId}&batch=A%26B", BatchUsage with { Batch = "A&B", Received = 0, Used = 0, Entries = [] });
        return Render("hell", "verwaltung-lager-rueckverfolgung-leer", async (window, main) =>
        {
            var (shell, _) = await OpenStock(window, main);
            await ClickScrolled(window, "MovementsViewButton");
            await Pump(Settling);

            var item = Named<ComboBox>(window, "TraceItemField");
            item.SelectedItem = Choice(item, "Massageöl");
            await TypeInto(window, "TraceBatchField", "A&B");
            await ClickScrolled(window, "TraceBatchButton");
            await Pump(Settling);

            Assert.True(Shows(window, UiText.T("stock.batchTrace.textBlock3.text")));
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Hoechstmenge_im_Lagerort_speichert_ueber_Eingabe()
    {
        var api = StockApi();
        return Render("hell", "verwaltung-lager-hoechstmenge", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);
            await OpenStockSetup(window);
            await Pump(Settling);
            stock.PlacesAdmin.SelectedRow = stock.PlacesAdmin.Rows.Single(r => r.Name == "Verkaufsregal");
            await Pump(Settling);
            await ClickScrolled(window, "AddMinimumButton");
            await Pump(Settling);
            var row = stock.PlacesAdmin.Minimums.Single();
            row.Item = row.Choices.Single(c => c.Id == OilId);
            await Pump(Settling);
            window.GetVisualDescendants().OfType<TextBox>().First(t => AutomationProperties.GetName(t) == row.AmountName).Text = "2";
            window.GetVisualDescendants().OfType<TextBox>().First(t => AutomationProperties.GetName(t) == row.MaximumName).Text = "20";
            await Pump(Settling);
            ClickCenter(window, window.GetVisualDescendants().OfType<SaveBar>().Single(b => b.IsEffectivelyVisible).GetVisualDescendants().OfType<Button>().First(b => b.Content as string == "Speichern"));
            await Pump(Settling);

            var sent = System.Text.Json.JsonSerializer.Deserialize<StoragePlaceInput>(Assert.Single(api.Calls, c => c.Route == $"PUT {Route($"/storage-places/{ShopId}")}").Body!, ApiClient.Json)!;
            Assert.Equal((2m, 20m), (sent.Minimums!.Single().MinimumQuantity, sent.Minimums!.Single().MaximumQuantity!.Value));
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Lieferant_anlegen_ueber_Klick()
    {
        var api = StockApi();
        return Render("hell", "verwaltung-lager-lieferanten", async (window, main) =>
        {
            var (shell, _) = await OpenStock(window, main);

            await OpenStockSetup(window);
            await ClickScrolled(window, "SuppliersTabButton");
            await TypeInto(window, "SupplierNameField", "Haslauer");
            await TypeInto(window, "SupplierContactField", "Eva Muster");
            await TypeInto(window, "SupplierEmailField", "bestellung@haslauer.example");
            await TypeInto(window, "SupplierLeadTimeField", "5");
            await TypeInto(window, "SupplierMinimumOrderField", "150");
            var channel = Named<ComboBox>(window, "SupplierChannelField");
            channel.SelectedItem = Choice(channel, "Portal");
            await Pump(Settling);
            ClickCenter(window, window.GetVisualDescendants().OfType<SaveBar>().Single(b => b.IsEffectivelyVisible).GetVisualDescendants().OfType<Button>().First(b => b.Content as string == "Speichern"));
            await Pump(Settling);

            var sent = System.Text.Json.JsonSerializer.Deserialize<StockSupplierInput>(Assert.Single(api.Calls, c => c.Route == "POST /api/stock/suppliers").Body!, ApiClient.Json)!;
            Assert.Equal(("Haslauer", "Eva Muster", 5, 150m, SupplierOrderChannel.Portal), (sent.Name, sent.ContactPerson, sent.LeadTimeDays, sent.MinimumOrderValue, sent.OrderChannel));
            Assert.True(Shows(window, "Gespeichert"));
            Assert.True(Shows(window, "Haslauer"));
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Material_aendern_ordnet_den_Lieferanten_zu()
    {
        var api = StockApi();
        return Render("hell", "verwaltung-lager-material-aendern", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);

            // „Ändern“ steht seit Slice 143 im Seitenpanel der gewählten Zeile
            stock.Overview.Select(TowelId);
            await Pump(Settling);
            var change = window.GetVisualDescendants().OfType<Button>().First(b => AutomationProperties.GetName(b) == "Handtuch ändern");
            ClickCenter(window, change);
            await Pump(Settling);
            Assert.Equal("Handtuch", Named<TextBox>(window, "ItemNameField").Text);
            Assert.True(Shows(window, "Material ändern"));
            Assert.False(stock.HasUnsavedChanges);
            var supplier = Named<ComboBox>(window, "ItemSupplierField");
            supplier.SelectedItem = Choice(supplier, "Lavendelhof");
            await Pump(Settling);
            Assert.True(stock.HasUnsavedChanges);
            await ClickScrolled(window, "CreateItemButton");
            await Pump(Settling);

            var sent = System.Text.Json.JsonSerializer.Deserialize<StockItemInput>(Assert.Single(api.Calls, c => c.Route == $"PUT /api/stock/items/{TowelId}").Body!, ApiClient.Json)!;
            Assert.Equal(("Handtuch", SupplierId, "Packung", 10m, "Karton", 5), (sent.Name, sent.SupplierId, sent.PackUnit, sent.PackSize, sent.CaseUnit, sent.PacksPerCase));
            Assert.True(Shows(window, "Handtuch gespeichert"));
            Assert.False(stock.HasUnsavedChanges);
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Wareneingang_im_Karton_ueber_Klick()
    {
        var api = StockApi();
        return Render("hell", "verwaltung-lager-wareneingang-karton", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);

            await ClickScrolled(window, "BookMovementButton");
            Named<ComboBox>(window, "MovementItemField").SelectedItem = stock.Booking.Items.Single(i => i.Id == TowelId);
            await Pump(Settling);
            var package = Named<ComboBox>(window, "MovementPackageField");
            package.SelectedItem = Choice(package, "Karton (5 × 10 Stück)");
            await TypeInto(window, "MovementAmountField", "2");
            await Pump(Settling);
            Assert.True(Shows(window, "= 100 Stück"));
            Assert.True(Shows(window, "Preis netto je Karton"));
            await ClickScrolled(window, "BookButton");
            await Pump(Settling);

            var sent = SentMovement(api);
            Assert.Equal((TowelId, 2m, StockPackageLevel.Case), (sent.ItemId, sent.Quantity, sent.PackageLevel));
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Aufgaben_zeigen_Bald_ablaufend_mit_Menge_und_Lagerort() => Render("hell", "verwaltung-lager-aufgaben", async (window, main) =>
    {
        var (shell, _) = await OpenStock(window, main);

        await ClickScrolled(window, "BatchesViewButton");
        await Pump(Settling);

        Assert.True(Shows(window, "Bald ablaufend"));
        Assert.True(Shows(window, "Abverkaufsliste"));
        Assert.True(Shows(window, "Abgelaufen"));
        Assert.True(Shows(window, "3 Flasche"));
        Assert.True(Shows(window, "Hauptlager"));
        Assert.True(Shows(window, "noch 20 Tage"));
        Assert.True(Shows(window, "Massageöl 100 ml"));
        return shell.AdminPage;
    }, StockApi());

    [Fact]
    public Task Lager_melden_keine_Bindungsfehler() => Render("hell", "bindungen-lager", async (window, main) =>
    {
        await WithBindingLog(async log =>
        {
            var shell = await OpenAdminPage(window, main);
            await AssertNoBindingErrors(log, "Lager öffnen", () =>
            {
                shell.AdminPage.SelectedArea = shell.AdminPage.Areas.Single(a => a.Key == "stock");
                return Task.CompletedTask;
            });
            var stock = shell.AdminPage.Stock!;
            await AssertNoBindingErrors(log, "Bestand", () => { stock.SetTab(StockTab.Stock); return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Suche", () => { stock.ScanText = "ö"; stock.Overview.OnlyBelow = true; return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Suche leer", () => { stock.ScanText = ""; stock.Overview.OnlyBelow = false; return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Zeile gewählt", () => { stock.Overview.SelectedRow = stock.Overview.Rows[0]; return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Seitenpanel offen", () => { stock.Overview.OpenSelected(); return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Seitenpanel geschlossen", () => { stock.Overview.CloseDetailCommand.Execute(null); return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Übersicht", () => { stock.SetTab(StockTab.Overview); return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Bestand wieder", () => { stock.SetTab(StockTab.Stock); return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Lagerort gewählt", () => { stock.SelectedPlace = stock.PlaceFilter.Single(p => p.Id == ShopId); return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Alle Lagerorte", () => { stock.SelectedPlace = stock.PlaceFilter[0]; return Task.CompletedTask; });
            await AssertNoBindingErrors(log, UiText.T("stock.overview.newItemButton.content"), async () =>
            {
                await stock.Overview.NewItemCommand.ExecuteAsync(null);
                stock.ItemForm.ItemName = "x";
                stock.ItemForm.UnitCost = "abc";
            });
            await AssertNoBindingErrors(log, "Material verworfen", () => { stock.ItemForm.Clear(); return Task.CompletedTask; });
            foreach (var kind in new[] { StockMovementKind.GoodsReceipt, StockMovementKind.Refill, StockMovementKind.Transfer, StockMovementKind.Correction })
            {
                await AssertNoBindingErrors(log, $"Leiste {kind}", () =>
                {
                    stock.Booking.Open(new MovementPreset(kind, OilId));
                    stock.Booking.Amount = "1";
                    return Task.CompletedTask;
                });
            }

            await AssertNoBindingErrors(log, "Leiste geschlossen", () => { stock.Booking.Close(); return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Bewegungen", () => { stock.SetTab(StockTab.Movements); return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Inventur", async () =>
            {
                stock.SetTab(StockTab.Count);
                await stock.Count.StartCommand.ExecuteAsync(null);
                stock.Count.Rows[0].Entered = "-1";
                stock.Count.HideTarget = true;
            });
            await AssertNoBindingErrors(log, "Inventur abgebrochen", () => { stock.Count.Reset(); return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Chargen", () => { stock.SetTab(StockTab.Tasks); return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Bestellen", () => { stock.SetTab(StockTab.Orders); return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Bestellt", () => stock.Orders.Orders[0].MarkOrderedCommand.ExecuteAsync(null));
            await AssertNoBindingErrors(log, "Bestelltext", () => stock.Orders.Orders[0].ShowTextCommand.ExecuteAsync(null));
            await AssertNoBindingErrors(log, "Rückverfolgung", async () =>
            {
                stock.SetTab(StockTab.Movements);
                stock.BatchTrace.SelectedItem = stock.BatchTrace.Items.Single(i => i.Id == OilId);
                stock.BatchTrace.Batch = "L-9";
                await stock.BatchTrace.TraceCommand.ExecuteAsync(null);
            });
            await AssertNoBindingErrors(log, "Lieferanten", () => { stock.SetTab(StockTab.Suppliers); return Task.CompletedTask; });
            await AssertNoBindingErrors(log, UiText.T("stock.suppliers.newSupplierButton.content"), () => { stock.SuppliersAdmin.SelectedRow = stock.SuppliersAdmin.Rows.Last(); return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Material ändern", async () => { stock.SetTab(StockTab.Stock); await stock.Overview.ChangeAsync(TowelId); });
            await AssertNoBindingErrors(log, "Ändern abgebrochen", () => { stock.ItemForm.Clear(); return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Lagerorte", () => { stock.SetTab(StockTab.Places); return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Neuer Lagerort", () =>
            {
                stock.PlacesAdmin.SelectedRow = stock.PlacesAdmin.Rows.Last();
                stock.PlacesAdmin.AddMinimumCommand.Execute(null);
                return Task.CompletedTask;
            });
            await AssertNoBindingErrors(log, "Schrank", () => { stock.PlacesAdmin.Discard(); stock.PlacesAdmin.SelectedRow = stock.PlacesAdmin.Rows.Single(r => r.Id == CabinetId); return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Hauptlager", () => { stock.PlacesAdmin.SelectedRow = stock.PlacesAdmin.Rows[0]; return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Anderer Bereich", () =>
            {
                shell.AdminPage.SelectedArea = shell.AdminPage.Areas.Single(a => a.Key == "treatments");
                return Task.CompletedTask;
            });
            log.AssertClean();
            return shell.AdminPage;
        });
        return true;
    }, StockApi());

    [Fact]
    public Task Jede_Seite_Lager_hat_fuer_jedes_bedienbare_Element_einen_lesbaren_Namen_und_Tab_erreicht_jedes_einmal() => Render("hell", "namen-lager", async (window, main) =>
    {
        var (shell, stock) = await OpenStock(window, main);
        var problems = new SortedSet<string>(StringComparer.Ordinal);

        async Task Scan(string state)
        {
            ScanNames(window, state, problems, onlyEnabled: true);

            foreach (var problem in await TabProblems(window, $"Lager, {state}"))
            {
                problems.Add(problem);
            }
        }

        stock.SetTab(StockTab.Overview);
        await Pump(Settling);
        await Scan("Übersicht");
        stock.SetTab(StockTab.Stock);
        await Pump(Settling);
        await Scan("Bestand");
        stock.Overview.Select(OilId);
        await Pump(Settling);
        await Scan("Bestand mit Seitenpanel");
        stock.Overview.Book(OilId);
        await Pump(Settling);
        await Scan("Bestand mit Leiste");
        stock.Booking.Close();
        await stock.Overview.ChangeAsync(TowelId);
        await Pump(Settling);
        await Scan("Material ändern");
        stock.ItemForm.Clear();
        stock.SetTab(StockTab.Movements);
        await Pump(Settling);
        await Scan("Bewegungen");
        stock.SetTab(StockTab.Count);
        await Pump(Settling);
        await Scan("Inventur");
        await stock.Count.StartCommand.ExecuteAsync(null);
        await Pump(Settling);
        await Scan("Zählliste");
        stock.Count.Reset();
        stock.SetTab(StockTab.Places);
        await Pump(Settling);
        await Scan("Lagerorte");
        stock.PlacesAdmin.SelectedRow = stock.PlacesAdmin.Rows.Single(r => r.Id == CabinetId);
        await Pump(Settling);
        await Scan("Schrank mit Mindestmengen");
        stock.PlacesAdmin.Discard();
        stock.SetTab(StockTab.Tasks);
        await Pump(Settling);
        await Scan("Aufgaben");
        stock.SetTab(StockTab.Suppliers);
        await Pump(Settling);
        await Scan("Lieferanten");
        stock.SetTab(StockTab.Orders);
        await Pump(Settling);
        await Scan("Bestellungen, Entwurf");
        await stock.Orders.Orders[0].MarkOrderedCommand.ExecuteAsync(null);
        // Die Bestätigung kommt als Toast und läuft nach 5 Sekunden echter Zeit ab; geprüft wird die Seite ohne ihn, sonst hängt das Ergebnis von der Laufzeit ab.
        stock.Toast.CloseCommand.Execute(null);
        await Pump(Settling);
        await Scan("Bestellungen, bestellt");

        Assert.True(problems.Count == 0, $"{problems.Count} Abweichungen:{Environment.NewLine}{string.Join(Environment.NewLine, problems)}");
        return shell.AdminPage;
    }, StockApi());
}
