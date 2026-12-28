using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using static AispaStudio.Desktop.Tests.StockSample;

namespace AispaStudio.Desktop.Tests;

/// <summary>T-212: Die Einzelheiten eines Materials stehen als Seitenleiste neben der Liste und bleiben beim Rollen stehen (design.md 5.12).</summary>
public sealed partial class ViewTests
{
    private static StubApi LongStockApi()
    {
        var overview = StockSample.Overview(12.5m);
        return StockApi().On($"GET {StockSample.Route()}", overview with
        {
            Items = [.. overview.Items, .. Enumerable.Range(1, 40).Select(i => overview.Items[1] with { ItemId = Guid.NewGuid(), Name = $"Tuch {i:00}" })],
        });
    }

    /// <summary>Niedrig, damit die Seite rollt, aber so breit, dass die Leiste daneben steht.</summary>
    private static async Task SetLowWideWindow(Window window)
    {
        window.MinHeight = 0;
        window.Height = 680;
        await Pump(Settling);
        await Pump(Settling);
        Assert.Equal(680, window.Bounds.Height, 0.5);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Given_der_Fokus_im_Bestand_When_ein_anderes_Geraet_das_Material_bucht_Then_bleibt_er_dort(bool inDetail)
    {
        var api = LongStockApi();
        await Render("hell", $"verwaltung-lager-fokus-{(inDetail ? "detail" : "liste")}", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);
            stock.Overview.Select(OilId, openDetail: inDetail);
            await Pump(Settling);
            var list = Named<ListBox>(window, "StockList");
            Control target = inDetail ? Named<Button>(window, "DetailBookButton") : list.ContainerFromItem(stock.Overview.SelectedRow!)!;
            target.Focus(NavigationMethod.Tab);
            await Pump(Settling);

            var overview = StockSample.Overview(99m);
            api.On($"GET {StockSample.Route()}", overview with { Items = [overview.Items[1], overview.Items[0]] });
            await stock.EnsureLoadedAsync();
            await Pump(Settling);
            await Pump(Settling);

            Assert.Equal(99m, stock.Overview.SelectedRow?.Quantity);
            Assert.Same(stock.Overview.SelectedRow, list.SelectedItem);
            var focused = TopLevel.GetTopLevel(window)!.FocusManager!.GetFocusedElement();
            Assert.Same(inDetail ? target : list.ContainerFromItem(stock.Overview.SelectedRow!), focused);
            return shell.AdminPage;
        }, api);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Given_weitergerollt_When_ein_anderes_Geraet_das_gewaehlte_Material_bucht_Then_bleibt_die_Seite_stehen(bool withFocus)
    {
        var api = LongStockApi();
        await Render("hell", $"verwaltung-lager-rollen-{withFocus}", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);
            await SetLowWideWindow(window);
            var scroll = Named<ScrollViewer>(window, "StockScroll");
            var list = Named<ListBox>(window, "StockList");

            // Ein Sprung rollt die Zeile ins Bild
            var last = stock.OverviewData!.Items[^1].ItemId;
            stock.Overview.Select(last, openDetail: false);
            await Pump(Settling);
            Assert.True(scroll.Offset.Y > 200, $"gerollt nur {scroll.Offset.Y}");

            // Given oben gewählt und nach unten gerollt
            stock.Overview.Select(OilId, openDetail: false);
            await Pump(Settling);
            if (withFocus)
            {
                list.ContainerFromItem(stock.Overview.SelectedRow!)!.Focus(NavigationMethod.Tab);
            }

            scroll.Offset = new Vector(0, scroll.Extent.Height);
            await Pump(Settling);
            var before = scroll.Offset.Y;
            Assert.True(before > 200, $"gerollt nur {before}");

            // When das gewählte Material woanders gebucht wird
            api.On($"GET {StockSample.Route()}", StockSample.Overview(99m) with { Items = [StockSample.Overview(99m).Items[0], .. stock.OverviewData.Items.Skip(1)] });
            await stock.EnsureLoadedAsync();
            await Pump(Settling);
            await Pump(Settling);

            Assert.Equal(99m, stock.Overview.SelectedRow?.Quantity);
            Assert.Equal(before, scroll.Offset.Y, 0.5);
            Assert.Equal(withFocus, list.IsKeyboardFocusWithin);
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public async Task Given_eine_Zaehlung_mit_Eingaben_When_die_Leitung_selbst_einen_Eingang_bucht_Then_stehen_Zaehlung_und_Hinweis_da()
    {
        var api = StockApi();
        await Render("hell", "verwaltung-lager-inventur-eingerechnet", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);
            stock.SetTab(StockTab.Count);
            await stock.Count.StartCommand.ExecuteAsync(null);
            stock.Count.Rows.Single(r => r.Item.Id == OilId).Entered = "8";
            await Pump(Settling);

            stock.OpenBooking(new MovementPreset(ItemId: OilId, PlaceId: MainId));
            stock.Booking.Amount = "1";
            Assert.True(await stock.Booking.BookMovementAsync());
            stock.SetRightPanel(StockSidePanel.Booking, false);
            await Pump(Settling);
            await Pump(Settling);

            Assert.True(stock.Count.IsCounting);
            Assert.Equal("9", stock.Count.Rows.Single(r => r.Item.Id == OilId).Entered);
            Assert.True(Named<Control>(window, "BookedMeanwhileBar").IsEffectivelyVisible);
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public async Task Given_ein_Fehler_an_der_Zaehlliste_When_das_Lager_nachlaedt_Then_bleibt_er_stehen()
    {
        await Render("hell", "verwaltung-lager-zaehlliste-fehler", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);
            stock.SetTab(StockTab.Count);
            await Pump(Settling);
            stock.Count.ToggleDocumentCommand.Execute(null);
            await Pump(Settling);
            await stock.Count.Document!.SaveCommand.ExecuteAsync(null);
            Assert.True(stock.Count.Document.HasError);

            await stock.EnsureLoadedAsync();
            await Pump(Settling);

            Assert.True(stock.Count.Document!.HasError);
            return shell.AdminPage;
        }, StockApi());
    }

    [Fact]
    public Task Lagerdetails_bleiben_beim_Scrollen_sichtbar() => Render("hell", "verwaltung-lager-detail-mindestfenster", async (window, main) =>
    {
        var (shell, stock) = await OpenStock(window, main);
        stock.Overview.Select(OilId);
        await Pump(Settling);
        SaveShot(window, "verwaltung-lager-detail-breit", "hell");

        // Im breiten Fenster steht die Leiste neben der Liste, und dem Material bleiben mindestens 160
        var scroll = Named<ScrollViewer>(window, "StockScroll");
        var panel = Named<SidePanel>(window, "StockDetailPanel");
        Assert.True(RightOf(window, scroll) <= LeftOf(window, panel) + 0.5, "Die Leiste liegt über dem Inhalt");
        var material = Named<ListBox>(window, "StockList").GetVisualDescendants().OfType<ListBoxItem>().First()
            .GetVisualDescendants().OfType<Grid>().First(g => g.ColumnDefinitions.Count == 6).ColumnDefinitions[0].ActualWidth;
        Assert.True(material >= 160, $"Materialspalte {material}");

        await SetLowWideWindow(window);
        scroll.Offset = new Vector(0, scroll.Extent.Height);
        await Pump(Settling);

        Assert.True(scroll.Offset.Y > 200, $"gerollt nur {scroll.Offset.Y}");
        Assert.True(panel.IsEffectivelyVisible);
        Assert.DoesNotContain(scroll, panel.GetVisualAncestors());
        Assert.Equal(360, panel.Bounds.Width);
        Assert.True(TopOf(window, panel) >= 0 && BottomOf(window, panel) <= window.Bounds.Height + 0.5, $"Leiste von {TopOf(window, panel)} bis {BottomOf(window, panel)}");
        Assert.True(RightOf(window, panel) <= window.Bounds.Width + 0.5);
        return shell.AdminPage;
    }, LongStockApi());

    [Fact]
    public Task Bewegung_buchen_bleibt_beim_Scrollen_als_Seitenleiste_mit_festem_Knopf_sichtbar() => Render("hell", "verwaltung-lager-buchen-mindestfenster", async (window, main) =>
    {
        var (shell, _) = await OpenStock(window, main);
        await ClickScrolled(window, "BookMovementButton");
        SaveShot(window, "verwaltung-lager-buchen-breit", "hell");

        await SetLowWideWindow(window);
        var scroll = Named<ScrollViewer>(window, "StockScroll");
        scroll.Offset = new Vector(0, scroll.Extent.Height);
        await Pump(Settling);

        Assert.True(scroll.Offset.Y > 200, $"gerollt nur {scroll.Offset.Y}");
        var book = Named<Button>(window, "BookButton");
        Assert.True(book.IsEffectivelyVisible);
        Assert.DoesNotContain(scroll, book.GetVisualAncestors());
        // 60 unten bleiben für die runde KI-Schaltfläche frei
        Assert.True(TopOf(window, book) >= 0 && BottomOf(window, book) <= window.Bounds.Height - 60 + 0.5, $"„Buchen“ von {TopOf(window, book)} bis {BottomOf(window, book)}");
        var panel = book.GetVisualAncestors().OfType<SidePanel>().Single();
        Assert.Equal(360, panel.Bounds.Width);
        Assert.True(TopOf(window, panel) >= 0 && BottomOf(window, panel) <= window.Bounds.Height + 0.5, $"Leiste von {TopOf(window, panel)} bis {BottomOf(window, panel)}");
        Assert.True(RightOf(window, panel) <= window.Bounds.Width + 0.5);
        return shell.AdminPage;
    }, LongStockApi());

    [Fact]
    public Task Materialformular_bleibt_beim_Scrollen_als_Seitenleiste_mit_festem_Knopf_sichtbar() => Render("hell", "verwaltung-lager-material-leiste-mindestfenster", async (window, main) =>
    {
        var (shell, stock) = await OpenStock(window, main);
        stock.Overview.Select(TowelId);
        await Pump(Settling);
        ClickCenter(window, window.GetVisualDescendants().OfType<Button>().First(b => AutomationProperties.GetName(b) == "Handtuch ändern"));
        await Pump(Settling);
        SaveShot(window, "verwaltung-lager-material-leiste-breit", "hell");

        await SetLowWideWindow(window);
        var scroll = Named<ScrollViewer>(window, "StockScroll");
        scroll.Offset = new Vector(0, scroll.Extent.Height);
        await Pump(Settling);
        SaveShot(window, "verwaltung-lager-material-leiste-1100", "hell");

        Assert.True(scroll.Offset.Y > 200, $"gerollt nur {scroll.Offset.Y}");
        var save = Named<Button>(window, "CreateItemButton");
        Assert.True(save.IsEffectivelyVisible);
        Assert.DoesNotContain(scroll, save.GetVisualAncestors());
        // 60 unten bleiben für die runde KI-Schaltfläche frei
        Assert.True(TopOf(window, save) >= 0 && BottomOf(window, save) <= window.Bounds.Height - 60 + 0.5, $"„Speichern“ von {TopOf(window, save)} bis {BottomOf(window, save)}");
        var panel = save.GetVisualAncestors().OfType<SidePanel>().Single();
        Assert.Equal(360, panel.Bounds.Width);
        Assert.True(TopOf(window, panel) >= 0 && BottomOf(window, panel) <= window.Bounds.Height + 0.5, $"Leiste von {TopOf(window, panel)} bis {BottomOf(window, panel)}");
        Assert.True(RightOf(window, panel) <= window.Bounds.Width + 0.5);

        // Jedes Feld lässt sich in der Leiste ganz ins Bild rollen, ohne seitlich abgeschnitten zu sein
        foreach (var name in ItemFormFields)
        {
            var field = Named<Control>(window, name);
            field.BringIntoView();
            await Pump(Settling);
            Assert.True(LeftOf(window, field) >= LeftOf(window, panel) && RightOf(window, field) <= RightOf(window, panel), $"{name} von {LeftOf(window, field)} bis {RightOf(window, field)}");
            Assert.True(TopOf(window, field) >= TopOf(window, panel) && BottomOf(window, field) <= TopOf(window, save), $"{name} von {TopOf(window, field)} bis {BottomOf(window, field)}");
        }

        SaveShot(window, "verwaltung-lager-material-leiste-1100-unten", "hell");
        return shell.AdminPage;
    }, LongStockApi());

    [Fact]
    public Task Materialformular_fragt_bei_eigenen_Eingaben_vor_Abbrechen_bleibt_beim_Ansichtswechsel_und_Strg_S_speichert_in_der_Leiste()
    {
        var api = StockApi();
        return Render("hell", "verwaltung-lager-material-leiste-rueckfrage", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);
            var panel = Named<SidePanel>(window, "StockItemPanel");
            await ClickScrolled(window, "NewItemButton");
            await Pump(Settling);
            Assert.Same(Named<TextBox>(window, "ItemNameField"), Focused(window));
            await TypeInto(window, "ItemNameField", "Duftkerze");

            // Nach Esc und „Abbrechen“ (auch im Fuß) steht der Fokus wieder an derselben Stelle
            var results = new List<(bool Kept, string Text)> { await FocusAfterEscAndCancel(window, main, panel) };
            var cancel = Named<Button>(window, "CancelItemEditButton");
            cancel.Focus(NavigationMethod.Tab);
            Press(window, PhysicalKey.Enter);
            await Pump(Settling);
            Assert.True(main.DialogHost.HasDialog);
            results.Add(await FocusAfterCancel(window, main, panel, cancel, "StockItemPanel, „Abbrechen“ im Fuß"));
            Assert.True(results.All(r => r.Kept), string.Join(Environment.NewLine, results.Select(r => r.Text)));

            // „Abbrechen“ fragt; „Abbrechen“ im Dialog (Esc) lässt die Leiste mit der Eingabe stehen
            ClickCenter(window, Named<Button>(window, "CancelItemEditButton"));
            await Pump(Settling);
            Assert.Equal("Änderungen speichern?", Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current).Title);
            Press(window, PhysicalKey.Escape);
            await Pump(Settling);
            Assert.False(main.DialogHost.HasDialog);
            Assert.True(panel.IsEffectivelyVisible);

            // Eine andere Ansicht fragt nicht und lässt das Formular mit der Eingabe offen
            await ClickScrolled(window, "MovementsViewButton");
            Assert.False(main.DialogHost.HasDialog);
            Assert.True(panel.IsEffectivelyVisible);
            Assert.Equal("Duftkerze", Named<TextBox>(window, "ItemNameField").Text);

            // Strg+S in der Leiste legt an und schließt sie
            Named<TextBox>(window, "ItemNameField").Focus();
            Press(window, PhysicalKey.S, RawInputModifiers.Control);
            await Pump(Settling);
            Assert.Single(api.Calls, c => c.Route == "POST /api/stock/items");
            Assert.False(panel.IsEffectivelyVisible);

            // Esc ohne Eingabe schließt ohne Rückfrage; „Verwerfen“ nach dem Kreuz schließt mit Eingabe
            await ClickScrolled(window, "ItemsViewButton");
            await ClickScrolled(window, "NewItemButton");
            await Pump(Settling);
            Named<Button>(window, "CreateItemButton").Focus();
            Press(window, PhysicalKey.Escape);
            await Pump(Settling);
            Assert.False(main.DialogHost.HasDialog);
            Assert.False(panel.IsEffectivelyVisible);

            await ClickScrolled(window, "NewItemButton");
            await Pump(Settling);
            await TypeInto(window, "ItemNameField", "Kerze");
            ClickCenter(window, panel.GetVisualDescendants().OfType<SidePanelHeader>().Single().GetVisualDescendants().OfType<Button>().Last(b => b.IsEffectivelyVisible));
            await Pump(Settling);
            ClickCenter(window, DialogButton(window, "AlternativeButton"));
            await Pump(Settling);
            Assert.False(panel.IsEffectivelyVisible);
            Assert.False(stock.HasUnsavedChanges);
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Bewegung_buchen_fragt_bei_eigenen_Eingaben_vor_Esc_bleibt_beim_Ansichtswechsel_und_Strg_S_bucht_in_der_Leiste()
    {
        var api = StockApi();
        return Render("hell", "verwaltung-lager-buchen-rueckfrage", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);
            var panel = Named<SidePanel>(window, "StockBookingPanel");
            await ClickScrolled(window, "BookMovementButton");
            Named<ComboBox>(window, "MovementItemField").SelectedItem = stock.Booking.Items.Single(i => i.Id == OilId);
            await TypeInto(window, "MovementAmountField", "4");

            // Esc (im Feld stellt das erste Esc nur den Text zurück, deshalb vom Knopf aus) und danach „Abbrechen“ (Esc im Dialog): die Leiste steht unverändert da
            Named<Button>(window, "BookButton").Focus();
            Press(window, PhysicalKey.Escape);
            await Pump(Settling);
            Assert.Equal("Bewegung noch buchen?", Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current).Title);
            Press(window, PhysicalKey.Escape);
            await Pump(Settling);
            Assert.False(main.DialogHost.HasDialog);
            Assert.True(panel.IsEffectivelyVisible);
            Assert.Equal("4", Named<TextBox>(window, "MovementAmountField").Text);

            // Eine andere Ansicht fragt nicht und lässt die Buchung mit den Eingaben offen
            await ClickScrolled(window, "MovementsViewButton");
            Assert.False(main.DialogHost.HasDialog);
            Assert.Equal(StockTab.Movements, stock.Tab);
            Assert.True(panel.IsEffectivelyVisible);
            Assert.Equal("4", Named<TextBox>(window, "MovementAmountField").Text);

            // Strg+S in der Leiste bucht; danach schließt Esc ohne Rückfrage
            Named<TextBox>(window, "MovementAmountField").Focus();
            Press(window, PhysicalKey.S, RawInputModifiers.Control);
            await Pump(Settling);
            Assert.Equal((OilId, 4m), (SentMovement(api).ItemId, SentMovement(api).Quantity));
            Named<Button>(window, "BookButton").Focus();
            Press(window, PhysicalKey.Escape);
            await Pump(Settling);
            Assert.False(main.DialogHost.HasDialog);
            Assert.False(panel.IsEffectivelyVisible);

            // Verwerfen schließt die Leiste
            await ClickScrolled(window, "ItemsViewButton");
            await ClickScrolled(window, "BookMovementButton");
            await TypeInto(window, "MovementAmountField", "7");
            ClickCenter(window, panel.GetVisualDescendants().OfType<SidePanelHeader>().Single().GetVisualDescendants().OfType<Button>().Last(b => b.IsEffectivelyVisible));
            await Pump(Settling);
            ClickCenter(window, DialogButton(window, "AlternativeButton"));
            await Pump(Settling);
            Assert.False(panel.IsEffectivelyVisible);
            Assert.False(stock.Booking.IsOpen);
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Lagerdetails_oeffnen_mit_Doppelklick_oder_Enter_geben_den_Fokus_der_Zeile_zurueck_und_bleiben_beim_Suchen_offen() => Render("hell", "verwaltung-lager-detail-bedienung", async (window, main) =>
    {
        var (shell, stock) = await OpenStock(window, main);
        var panel = Named<SidePanel>(window, "StockDetailPanel");
        ListBoxItem Row(int index) => (ListBoxItem)Named<ListBox>(window, "StockList").ContainerFromIndex(index)!;
        async Task Click(int index)
        {
            ClickCenter(window, Row(index));
            await Pump(Settling);
        }

        // Ein Klick wählt nur (andere Zeile: unter 500 ms zählte Avalonia ihn sonst zum folgenden Doppelklick)
        await Click(0);
        Assert.Equal(TowelId, stock.Overview.SelectedRow?.ItemId);
        Assert.False(panel.IsEffectivelyVisible);

        // Doppelklick öffnet, der Fokus steht auf „Buchen“
        ClickCenter(window, Row(1));
        await Click(1);
        Assert.True(panel.IsEffectivelyVisible);
        Assert.Equal("Massageöl", panel.Title);
        Assert.Equal("Massageöl buchen", AutomationProperties.GetName((Control)Focused(window)!));

        // offen folgt die Leiste der Auswahl; Esc aus der Liste schließt, der Fokus bleibt auf der Zeile
        await Click(0);
        Assert.Equal("Handtuch", panel.Title);
        Press(window, PhysicalKey.Escape);
        await Pump(Settling);
        Assert.False(panel.IsEffectivelyVisible);
        Assert.Same(Row(0), Focused(window));

        // Enter öffnet; Esc in der Leiste gibt den Fokus der Zeile zurück
        Press(window, PhysicalKey.Enter);
        await Pump(Settling);
        Assert.True(panel.IsEffectivelyVisible);
        Assert.Equal("Handtuch buchen", AutomationProperties.GetName((Control)Focused(window)!));
        Press(window, PhysicalKey.Escape);
        await Pump(Settling);
        Assert.False(panel.IsEffectivelyVisible);
        Assert.Same(Row(0), Focused(window));

        // „Buchen“ ersetzt die Detailleiste; das Material ist vorbelegt, der Fokus steht auf „Menge“
        Press(window, PhysicalKey.Enter);
        await Pump(Settling);
        Press(window, PhysicalKey.Enter);
        await Pump(Settling);
        Assert.False(panel.IsEffectivelyVisible);
        Assert.True(stock.Booking.IsOpen);
        Assert.Same(Named<TextBox>(window, "MovementAmountField"), Focused(window));

        // Die Detailleiste bleibt beim Suchen offen und schließt, wenn das Material wegfällt, ohne den Fokus zu ziehen
        Named<Button>(window, "BookButton").Focus();
        Press(window, PhysicalKey.Escape);
        await Pump(Settling);
        Assert.False(stock.Booking.IsOpen);
        await Click(0);
        Press(window, PhysicalKey.Enter);
        await Pump(Settling);
        Assert.Equal("Handtuch", panel.Title);

        await TypeInto(window, "ScanField", "hand");
        await Pump(Settling);
        Assert.True(panel.IsEffectivelyVisible);
        Assert.Equal("Handtuch", panel.Title);
        Assert.Same(Named<TextBox>(window, "ScanField"), Focused(window));

        await TypeInto(window, "ScanField", "massage");
        await Pump(Settling);
        Assert.False(panel.IsEffectivelyVisible);
        Assert.Same(Named<TextBox>(window, "ScanField"), Focused(window));
        return shell.AdminPage;
    }, StockApi().On("GET /api/stock/items", new List<StockItemDto> { StockSample.Oil with { Barcode = "9001234567890" }, StockSample.Towel with { Barcode = "4001234567890" } }));

    [Fact]
    public Task Buchung_wird_in_der_Rueckfrage_nach_Esc_nie_mit_Enter_gebucht_und_die_Meldung_danach_nennt_Menge_Material_und_Lagerort()
    {
        var api = StockApi().On($"POST {StockSample.Route("/movements")}", new List<StockMovementDto> { StockSample.Movement(StockMovementKind.GoodsReceipt, 6) });
        return Render("hell", "verwaltung-lager-buchen-enter", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);
            await SetMinimumWindow(window, shell);
            stock.Overview.Book(OilId);
            await Pump(Settling);
            await TypeInto(window, "MovementAmountField", "4");

            // Das erste Esc im Textfeld stellt nur den Text zurück; gefährlich ist Esc aus dem nächsten Feld, die Eingabe steht dann noch
            Press(window, PhysicalKey.Tab);
            await Pump(Settling);
            var before = Assert.IsAssignableFrom<Control>(Focused(window));
            Press(window, PhysicalKey.Escape);
            await Pump(Settling);
            Assert.True(main.DialogHost.HasDialog);
            Assert.Equal(("4", (Guid?)OilId), (stock.Booking.Amount, stock.Booking.SelectedItem?.Id));
            SaveShot(window, "verwaltung-lager-buchen-rueckfrage-dialog-1100", "hell");
            window.Width = 1440;
            window.Height = 900;
            await Pump(Settling);
            SaveShot(window, "verwaltung-lager-buchen-rueckfrage-dialog-1440", "hell");

            // Das gewohnheitsmäßige Enter bucht nicht: der Fokus steht auf „Abbrechen“, die Aktion heißt „Buchen“
            Assert.Equal("Buchen", DialogButton(window, "ConfirmButton").Content);
            Assert.Same(DialogButton(window, "CancelButton"), Focused(window));
            Press(window, PhysicalKey.Enter);
            await Pump(Settling);
            Assert.Empty(SentMovements(api));
            Assert.False(main.DialogHost.HasDialog);
            Assert.True(Named<SidePanel>(window, "StockBookingPanel").IsEffectivelyVisible);
            Assert.Equal("4", Named<TextBox>(window, "MovementAmountField").Text);

            // „Abbrechen“ gibt den Fokus dorthin zurück, wo er vor der Rückfrage war
            var after = Focused(window) as Control;
            Assert.True(ReferenceEquals(before, after), $"Fokus vorher {before.GetType().Name} {before.Name}, danach {after?.GetType().Name} {after?.Name}");

            // Auch nach dem Kreuz im Kopf: eigener Titel und Text, „Abbrechen“ (Esc) lässt den Fokus in der Leiste
            await TypeInto(window, "MovementAmountField", "6");
            var panel = Named<SidePanel>(window, "StockBookingPanel");
            ClickCenter(window, panel.GetVisualDescendants().OfType<SidePanelHeader>().Single().GetVisualDescendants().OfType<Button>().Last(b => b.IsEffectivelyVisible));
            await Pump(Settling);
            var dialog = Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current);
            Assert.Equal(("Bewegung noch buchen?", "Ohne Buchen gehen die Eingaben in „Bewegung buchen“ verloren."), (dialog.Title, dialog.Message));
            SaveShot(window, "rueckfrage-1100x680", "hell");
            Press(window, PhysicalKey.Escape);
            await Pump(Settling);
            var focused = Assert.IsAssignableFrom<Control>(Focused(window));
            Assert.True(panel.IsVisualAncestorOf(focused), $"Fokus außerhalb der Leiste: {focused.GetType().Name} {focused.Name}");

            ClickCenter(window, Named<Button>(window, "BookButton"));
            await Pump(Settling);
            Assert.Equal("Gebucht: 6 Flasche Massageöl, Hauptlager", stock.Toast.Text);
            SaveShot(window, "meldung-wareneingang-1100x680", "hell");
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Buchung_und_Materialformular_aus_der_Detailleiste_geben_den_Fokus_der_Materialzeile_zurueck()
    {
        var api = StockApi();
        return Render("hell", "verwaltung-lager-detail-fokus", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);
            var booking = Named<SidePanel>(window, "StockBookingPanel");
            var form = Named<SidePanel>(window, "StockItemPanel");
            ListBoxItem Row(int index) => (ListBoxItem)Named<ListBox>(window, "StockList").ContainerFromIndex(index)!;
            async Task Key(PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
            {
                Press(window, key, modifiers);
                await Pump(Settling);
            }

            async Task OpenFromDetail(string action)
            {
                ClickCenter(window, Row(0));
                await Pump(Settling);
                await Key(PhysicalKey.Enter);
                ClickCenter(window, window.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && AutomationProperties.GetName(b) == action));
                await Pump(Settling);
            }

            // Buchen aus den Details: „Menge“; Esc gibt den Fokus der Zeile zurück
            await OpenFromDetail("Handtuch buchen");
            Assert.Same(Named<TextBox>(window, "MovementAmountField"), Focused(window));
            await Key(PhysicalKey.Escape);
            Assert.False(booking.IsEffectivelyVisible);
            Assert.Same(Row(0), Focused(window));

            // Nach dem Buchen bleibt die Leiste offen und leer: „Material“; das Kreuz führt zur Zeile zurück
            await OpenFromDetail("Handtuch buchen");
            await TypeInto(window, "MovementAmountField", "2");
            ClickCenter(window, Named<Button>(window, "BookButton"));
            await Pump(Settling);
            Assert.Single(SentMovements(api));
            Assert.True(booking.IsEffectivelyVisible);
            Assert.Same(Named<ComboBox>(window, "MovementItemField"), Focused(window));
            ClickCenter(window, booking.GetVisualDescendants().OfType<SidePanelHeader>().Single().GetVisualDescendants().OfType<Button>().Last(b => b.IsEffectivelyVisible));
            await Pump(Settling);
            Assert.False(booking.IsEffectivelyVisible);
            Assert.Same(Row(0), Focused(window));

            // Über „Bewegung buchen“ geöffnet, mit Eingabe: Das Kreuz fragt zuerst, nach „Verwerfen“ steht der Fokus wieder auf dem Knopf, nicht in der Navigation (Handtest T-212)
            var bookMovement = Named<Button>(window, "BookMovementButton");
            ClickCenter(window, bookMovement);
            await Pump(Settling);
            await TypeInto(window, "MovementAmountField", "3");
            ClickCenter(window, booking.GetVisualDescendants().OfType<SidePanelHeader>().Single().GetVisualDescendants().OfType<Button>().Last(b => b.IsEffectivelyVisible));
            await Pump(Settling);
            Assert.True(main.DialogHost.HasDialog);
            ClickCenter(window, DialogButton(window, "AlternativeButton"));
            await Pump(Settling);
            Assert.False(booking.IsEffectivelyVisible);
            Assert.Single(SentMovements(api));
            var focusedAfterDiscard = Focused(window) as Control;
            Assert.True(ReferenceEquals(bookMovement, focusedAfterDiscard), $"Fokus nach „Verwerfen“: {focusedAfterDiscard?.GetType().Name} {focusedAfterDiscard?.Name}");

            // „Material ändern“ aus den Details: Name im Kopf; „Abbrechen“ führt zur Zeile zurück, die Knöpfe stehen in einer Zeile
            await OpenFromDetail("Handtuch ändern");
            Assert.Equal("Handtuch", form.Subtitle);
            var save = Named<Button>(window, "CreateItemButton");
            var cancel = Named<Button>(window, "CancelItemEditButton");
            Assert.Equal(TopOf(window, save), TopOf(window, cancel), 0.5);
            Assert.True(RightOf(window, save) <= LeftOf(window, cancel));
            ClickCenter(window, cancel);
            await Pump(Settling);
            Assert.False(form.IsEffectivelyVisible);
            Assert.Same(Row(0), Focused(window));

            // Speichern schließt und lädt neu; danach steht der Fokus auf der neu aufgebauten Zeile
            await OpenFromDetail("Handtuch ändern");
            await TypeInto(window, "ItemMinimumField", "7");
            await Key(PhysicalKey.S, RawInputModifiers.Control);
            Assert.False(form.IsEffectivelyVisible);
            Assert.Same(Row(0), Focused(window));

            // „Material anlegen“ hat keinen Untertitel
            await ClickScrolled(window, "NewItemButton");
            await Pump(Settling);
            Assert.True(string.IsNullOrEmpty(form.Subtitle));
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public async Task Detailleiste_nennt_zuerst_Bestand_und_Status_und_die_gewaehlte_Zeile_bleibt_im_niedrigen_Fenster_in_Sicht()
    {
        try
        {
            await Render("hell", "verwaltung-lager-detail-kopf", async (window, main) =>
            {
                var (shell, stock) = await OpenStock(window, main);
                await SetLowWideWindow(window);
                var scroll = Named<ScrollViewer>(window, "StockScroll");
                var list = Named<ListBox>(window, "StockList");
                void AssertRowInSight(string step)
                {
                    var row = (ListBoxItem)list.ContainerFromItem(list.SelectedItem!)!;
                    Assert.True(TopOf(window, row) >= TopOf(window, scroll) - 0.5 && BottomOf(window, row) <= BottomOf(window, scroll) + 0.5,
                        $"{step}: Zeile {TopOf(window, row):F0} bis {BottomOf(window, row):F0}, Sicht {TopOf(window, scroll):F0} bis {BottomOf(window, scroll):F0}");
                }

                // Sprung auf ein Material weit unten (Kalender, Assistent) bei offener Detailleiste: die Zeile steht im Bild
                stock.Overview.Select(OilId);
                await Pump(Settling);
                stock.Overview.Select(stock.Overview.Rows[30].ItemId);
                await Pump(Settling);
                AssertRowInSight("Sprung");

                stock.Overview.Select(TowelId);
                await Pump(Settling);
                AssertRowInSight("Handtuch");
                var row = stock.Overview.SelectedRow!;
                var line = Named<Grid>(window, "DetailStockLine");
                var texts = line.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text).ToList();
                Assert.Equal(["Gesamtbestand", row.StatusText], texts);
                Assert.Equal($"{row.QuantityText} {row.Unit}", Named<TextBlock>(window, "DetailStockValue").Text);
                Assert.NotEmpty(row.StatusText);
                SaveShot(window, "verwaltung-lager-detail-kopf-1100", "hell");
                window.Width = 1440;
                window.Height = 900;
                await Pump(Settling);
                SaveShot(window, "verwaltung-lager-detail-kopf-1440", "hell");

                ClickCenter(window, window.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && AutomationProperties.GetName(b) == "Handtuch ändern"));
                await Pump(Settling);
                SaveShot(window, "verwaltung-lager-material-aendern-1440", "hell");
                await SetMinimumWindow(window, shell);
                SaveShot(window, "verwaltung-lager-material-aendern-1100", "hell");
                ChooseTextSize(main, TextSize.ExtraLarge);
                await Pump(Settling);
                await Pump(Settling);
                SaveShot(window, "verwaltung-lager-material-aendern-sehr-gross-1100", "hell");
                var panel = Named<SidePanel>(window, "StockItemPanel");
                foreach (var button in new[] { Named<Button>(window, "CreateItemButton"), Named<Button>(window, "CancelItemEditButton") })
                {
                    Assert.True(RightOf(window, button) <= RightOf(window, panel) && BottomOf(window, button) <= window.Bounds.Height - 60 + 0.5, $"{button.Name} bis {RightOf(window, button):F0}/{BottomOf(window, button):F0}");
                }

                return shell.AdminPage;
            }, LongStockApi());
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
}
