using AispaStudio.Contracts;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using static AispaStudio.Desktop.Tests.StockSample;

namespace AispaStudio.Desktop.Tests;

/// <summary>T-524: Bestandsliste in Gruppen mit dem Code unter dem Namen, Scanner in den Mengenfeldern und der Weg zurück ins Suchfeld.</summary>
public sealed partial class ViewTests
{
    [Fact]
    public Task Lager_ein_Code_in_Menge_oder_Gezaehlt_gilt_als_Scan_und_wird_nie_gebucht()
    {
        // Die Liste kennt die Codes: So trennt die Zählung den Code von dem, was schon im Feld stand
        var api = TwoCodes().On("GET /api/stock/items", new List<StockItemDto> { Oil with { Barcode = ScannedCode }, Towel with { Barcode = NextCode } });
        return Render("hell", "verwaltung-lager-scan-in-menge", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);
            await ScanWithEnter(window, "ScanField", ScannedCode);
            var posts = api.Calls.Count(c => c.Route.StartsWith("POST", StringComparison.Ordinal));

            await ScanWithEnter(window, "MovementAmountField", NextCode);

            Assert.Equal(TowelId, stock.Booking.SelectedItem?.Id);
            Assert.Equal("", stock.Booking.Amount);

            stock.Booking.Amount = ScannedCode;
            await ClickScrolled(window, "BookButton");
            Assert.NotNull(stock.Booking.AmountError);
            Assert.Equal(posts, api.Calls.Count(c => c.Route.StartsWith("POST", StringComparison.Ordinal)));
            stock.Booking.Close();

            // Eine getippte Zahl ohne Markierung und dahinter ein unbekannter Code: Gefragt wird nur nach dem Code
            await ScanWithEnter(window, "ScanField", ScannedCode);
            await AssertScanBehindTypedAmount(window, api, Named<TextBox>(window, "MovementAmountField"), "2");
            Assert.Equal("2", stock.Booking.Amount);
            stock.Booking.Close();

            await ClickScrolled(window, "CountTabButton");
            await ClickScrolled(window, "StartCountButton");
            await TypeInto(window, CountField(window, "Massageöl"), "7");
            await ScanWithEnter(window, "ScanField", ScannedCode);
            // Der Scanner tippt hinter das, was schon dasteht
            var amount = CountField(window, "Massageöl");
            amount.SelectionStart = amount.SelectionEnd = amount.CaretIndex = amount.Text!.Length;
            window.KeyTextInput(NextCode);
            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            await Pump(Settling);

            Assert.True(CountField(window, "Handtuch").IsFocused);
            Assert.Equal("7", CountField(window, "Massageöl").Text);

            await AssertScanBehindTypedAmount(window, api, CountField(window, "Handtuch"), "3");
            Assert.Equal("3", CountField(window, "Handtuch").Text);
            return shell.AdminPage;
        }, api);
    }

    /// <summary>Tippt eine Zahl, wartet wie ein Mensch und lässt dann den Scanner einen unbekannten Code dahinter schreiben; die Rückfrage dazu wird abgebrochen.</summary>
    private static async Task AssertScanBehindTypedAmount(Window window, StubApi api, TextBox field, string amount)
    {
        const string Unknown = "12345678901";
        await TypeInto(window, field, amount);
        await Task.Delay(400);
        window.KeyTextInput(Unknown);
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        await Pump(Settling);
        Assert.Equal($"GET /api/stock/items/by-barcode?code={Unknown}", api.Calls.Select(c => c.Route).Last(r => r.Contains("by-barcode", StringComparison.Ordinal)));
        Press(window, PhysicalKey.Escape);
        await Pump(Settling);
    }

    [Fact]
    public Task Lager_nach_dem_Buchen_einer_gescannten_Bewegung_steht_der_Cursor_wieder_im_Suchfeld()
    {
        var api = TwoCodes();
        return Render("hell", "verwaltung-lager-scan-gebucht", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);
            await ScanWithEnter(window, "ScanField", ScannedCode);
            await TypeInto(window, "MovementAmountField", "2");

            await ClickScrolled(window, "BookButton");
            await Pump(Settling);
            await Pump(Settling);

            Assert.Null(stock.Booking.SelectedItem);
            Assert.True(Named<TextBox>(window, "ScanField").IsFocused);
            return shell.AdminPage;
        }, api);
    }

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public async Task Lager_Bestand_in_Gruppen_breit_mit_Leiste_und_im_Mindestfenster(string theme)
    {
        try
        {
            await Render(theme, "verwaltung-lager-bestand-gruppen", async (window, main) =>
            {
                var (shell, stock) = await OpenStock(window, main);
                await SetWindowSize(window, 1920, 1009);
                await Pump(Settling);
                var list = Named<ListBox>(window, "StockList");
                Assert.Equal(["Zu tun · 2", "Vorrätig · 2", "Ohne Bestand · 1"], VisibleTexts(window).Select(t => t.Text).Where(t => t?.Contains(" · ", StringComparison.Ordinal) == true && t.Length < 20));
                Assert.True(Named<TextBlock>(window, "PlaceHeader").IsEffectivelyVisible);
                Assert.True(CardOf(list).Bounds.Width > 1400, $"Liste nur {CardOf(list).Bounds.Width:F0} breit");
                SaveShot(window, "t524-bestand", theme);
                list.ContainerFromIndex(2)!.Focus(NavigationMethod.Tab);
                await Pump(Settling);
                SaveShot(window, "t524-fokus-gruppe", theme);

                stock.ScanText = "90012";
                await Pump(Settling);
                SaveShot(window, "t524-suche-code", theme);
                stock.ScanText = "";

                stock.Overview.Select(OilId);
                await Pump(Settling);
                await Pump(Settling);
                Assert.False(Named<TextBlock>(window, "PlaceHeader").IsEffectivelyVisible);
                SaveShot(window, "t524-einzelheiten", theme);
                stock.Overview.CloseDetailCommand.Execute(null);

                await SetMinimumWindow(window, shell);
                await Pump(Settling);
                SaveShot(window, "t524-bestand-1100", theme);

                await SetWindowSize(window, 1920, 1009);
                ChooseTextSize(main, TextSize.ExtraLarge);
                await Pump(Settling);
                await Pump(Settling);
                SaveShot(window, "t524-bestand-sehr-gross", theme);

                // Kopf und Kennzahlen bleiben stehen, nur der Inhalt rollt
                var body = Named<ScrollViewer>(window, "StockBody");
                await SetWindowSize(window, 1280, 1009);
                await Pump(Settling);
                Assert.True(body.Extent.Height > body.Viewport.Height, $"Inhalt {body.Extent.Height:F0} passt in {body.Viewport.Height:F0}");
                var top = TopOf(window, Named<TextBox>(window, "ScanField"));
                body.Offset = body.Offset.WithY(120);
                await Pump(Settling);
                Assert.True(body.Offset.Y > 0);
                Assert.Equal(top, TopOf(window, Named<TextBox>(window, "ScanField")), 0.5);
                await SetWindowSize(window, 1920, 1009);
                ResetTextSize();
                await Pump(Settling);

                await ClickScrolled(window, "NewItemButton");
                await ClickScrolled(window, "StockTabButton");
                stock.Overview.Select(OilId);
                await Pump(Settling);
                await stock.Overview.ChangeAsync(OilId);
                await Pump(Settling);
                await Pump(Settling);
                SaveShot(window, "t524-material-aendern", theme);
                Assert.Equal(0, Named<TextBox>(window, "ItemNameField").FindAncestorOfType<ScrollViewer>()!.Offset.Y);

                await ClickScrolled(window, "CountTabButton");
                await ClickScrolled(window, "StartCountButton");
                SaveShot(window, "t524-inventur", theme);
                return shell.AdminPage;
            }, GroupedApi());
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

    /// <summary>Fünf Materialien in allen drei Gruppen, mit Codes und zwei Lagerorten.</summary>
    private static StubApi GroupedApi()
    {
        var soap = Towel with { Id = Guid.Parse("00000000-0000-0000-0000-00000000c524"), Name = "Peelingsalz", Unit = "g", Barcode = "2050000000027" };
        var bath = soap with { Id = Guid.Parse("00000000-0000-0000-0000-00000000d524"), Name = "Badezusatz", Unit = "Stück", Barcode = "2050000000393" };
        var mask = soap with { Id = Guid.Parse("00000000-0000-0000-0000-00000000e524"), Name = "Algen-Grüntee-Maske", Unit = "Anw.", Barcode = "2050000000010" };
        return StockApi()
            .On("GET /api/stock/items", new List<StockItemDto> { Oil with { Barcode = ScannedCode }, Towel, soap, bath, mask })
            .On($"GET {StockSample.Route()}", new StockOverviewDto(StockSample.Vienna.Id, 14, 3528.14m,
            [
                new StockLevelDto(OilId, "Massageöl", "Flasche", 10, 2, 125m, 3, 0, false, Places: [new StockPlaceQuantityDto(MainId, 9), new StockPlaceQuantityDto(ShopId, 1)], TreatmentsCovered: 80),
                new StockLevelDto(TowelId, "Handtuch", "Stück", 5, 10, 15m, 0, 5, true, Places: [new StockPlaceQuantityDto(MainId, 5)]),
                new StockLevelDto(soap.Id, "Peelingsalz", "g", 0, 500, 0m, 0, 1000, true),
                new StockLevelDto(bath.Id, "Badezusatz", "Stück", 0, 0, 0m, 0, 0, false),
                new StockLevelDto(mask.Id, "Algen-Grüntee-Maske", "Anw.", 15, 5, 67.5m, 0, 0, false, Places: [new StockPlaceQuantityDto(MainId, 15)]),
            ]));
    }
}
