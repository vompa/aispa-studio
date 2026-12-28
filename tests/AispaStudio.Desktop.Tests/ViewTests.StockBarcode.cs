using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using static AispaStudio.Desktop.Tests.StockSample;

namespace AispaStudio.Desktop.Tests;

/// <summary>R05 Slice 114: Handscanner als Tastatur im Fenster. Der Scanner tippt den Code und schließt mit Enter ab; getestet wird dieser Weg, nicht der Befehl.</summary>
public sealed partial class ViewTests
{
    private const string ScannedCode = "9001234567890";

    private const string NextCode = "4001234567890";

    private static StubApi TwoCodes() => StockApi().On($"GET /api/stock/items/by-barcode?code={ScannedCode}", Oil with { Barcode = ScannedCode })
        .On($"GET /api/stock/items/by-barcode?code={NextCode}", Towel with { Barcode = NextCode });

    /// <summary>
    /// T-507: Der zweite Scan kommt, während der erste noch beim Server ist. Zuerst ist er ganz da (sein Enter zählt), danach erst halb: Dann behält das Suchfeld den Fokus,
    /// und der Rest des Codes landet nicht als Zahl im Feld der Zeile.
    /// </summary>
    private static async Task ScanWhileThePreviousIsPending(Window window, StubApi api, Func<TextBox> firstField, Func<TextBox> nextField)
    {
        var first = $"GET /api/stock/items/by-barcode?code={ScannedCode}";
        var slow = new TaskCompletionSource();
        api.Hold(first, slow.Task);
        await ScanWithEnter(window, "ScanField", ScannedCode);
        await ScanWithEnter(window, "ScanField", NextCode);
        Assert.Equal("", Named<TextBox>(window, "ScanField").Text);
        slow.SetResult();
        await Pump(Settling);
        Assert.True(nextField().IsFocused);

        slow = new TaskCompletionSource();
        api.Hold(first, slow.Task);
        await ScanWithEnter(window, "ScanField", ScannedCode);
        await TypeInto(window, "ScanField", NextCode[..6]);
        slow.SetResult();
        await Pump(Settling);
        window.KeyTextInput(NextCode[6..]);
        await Pump();
        Assert.Equal(NextCode, Named<TextBox>(window, "ScanField").Text);
        Assert.True(string.IsNullOrEmpty(firstField().Text), $"Im Feld der Zeile steht ein Teil des Codes: {firstField().Text}");
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        await Pump(Settling);
        Assert.True(nextField().IsFocused);
    }

    private static async Task ScanWithEnter(Window window, string field, string code)
    {
        await TypeInto(window, field, code);
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        await Pump(Settling);
    }

    [Fact]
    public Task Lager_Code_scannen_oeffnet_den_Wareneingang_mit_dem_Material_und_die_Menge_hat_den_Fokus()
    {
        var api = TwoCodes();
        return Render("hell", "verwaltung-lager-scan", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);

            await ScanWithEnter(window, "ScanField", ScannedCode);

            Assert.True(stock.Booking.IsOpen);
            Assert.Equal(OilId, stock.Booking.SelectedItem?.Id);
            Assert.Equal("", Named<TextBox>(window, "ScanField").Text);
            Assert.True(Named<TextBox>(window, "MovementAmountField").IsFocused);

            await ScanWhileThePreviousIsPending(window, api, () => Named<TextBox>(window, "MovementAmountField"), () => Named<TextBox>(window, "MovementAmountField"));
            Assert.Equal(TowelId, stock.Booking.SelectedItem?.Id);
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Inventur_Code_scannen_springt_in_das_Feld_Gezaehlt_der_Zeile()
    {
        var api = TwoCodes();
        return Render("hell", "verwaltung-lager-inventur-scan", async (window, main) =>
        {
            var (shell, _) = await OpenStock(window, main);
            await ClickScrolled(window, "CountTabButton");
            await ClickScrolled(window, "StartCountButton");

            await ScanWithEnter(window, "ScanField", ScannedCode);

            Assert.True(CountField(window, "Massageöl").IsFocused);

            await ScanWhileThePreviousIsPending(window, api, () => CountField(window, "Massageöl"), () => CountField(window, "Handtuch"));
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Kassa_Code_9001234567890_scannen_legt_den_Artikel_mit_Menge_1_auf_den_Beleg()
    {
        var article = SpaSample.Articles[0];
        var stub = Api().On($"GET /api/pos/articles/by-barcode?code={ScannedCode}", article)
            .On($"POST /api/pos/bills/{SpaSample.BillId}/lines", SpaSample.Bill());
        return Render("hell", "kassa-scan", async (window, main) =>
        {
            await SignedInCalendar(main);
            var shell = (ShellViewModel)main.Content!;
            await shell.CheckoutAsync(SpaSample.Paying);
            await Pump();

            await ScanWithEnter(window, "PosScanField", ScannedCode);

            var sent = System.Text.Json.JsonSerializer.Deserialize<BillLineInput>(Assert.Single(stub.Calls, c => c.Route == $"POST /api/pos/bills/{SpaSample.BillId}/lines").Body!, ApiClient.Json)!;
            Assert.Equal((BillLineKind.Article, (Guid?)article.Id, 1), (sent.Kind, sent.ArticleId, sent.Quantity));
            Assert.Equal("", shell.Pos.ScanText);

            // T-507: Der nächste Scan kommt, während der vorige noch beim Server ist; auch sein Enter zählt.
            var slow = new TaskCompletionSource();
            stub.Hold($"GET /api/pos/articles/by-barcode?code={ScannedCode}", slow.Task);
            await ScanWithEnter(window, "PosScanField", ScannedCode);
            await ScanWithEnter(window, "PosScanField", ScannedCode);
            Assert.Equal("", shell.Pos.ScanText);
            slow.SetResult();
            await Pump(Settling);
            Assert.Equal(3, stub.Calls.Count(c => c.Route == $"POST /api/pos/bills/{SpaSample.BillId}/lines"));
            return shell.Pos;
        }, stub);
    }

    [Fact]
    public Task Kassa_unbekannter_Code_scannen_meldet_Code_unbekannt_und_der_Beleg_bleibt_unveraendert()
    {
        var stub = Api().On($"GET /api/pos/articles/by-barcode?code={ScannedCode}", null, System.Net.HttpStatusCode.NotFound);
        return Render("hell", "kassa-scan-unbekannt", async (window, main) =>
        {
            await SignedInCalendar(main);
            var shell = (ShellViewModel)main.Content!;
            await shell.CheckoutAsync(SpaSample.Paying);
            await Pump();

            await ScanWithEnter(window, "PosScanField", ScannedCode);

            Assert.Contains(ScannedCode, shell.Pos.Error, StringComparison.Ordinal);
            Assert.DoesNotContain(stub.Calls, c => c.Route.EndsWith("/lines", StringComparison.Ordinal));
            return shell.Pos;
        }, stub);
    }

    /// <summary>
    /// T-507: Nach „+“ mit der Maus war der Knopf kurz gesperrt und der Fokus weg, nach Enter auf einer Kachel steht er auf der Kachel. Der Scanner tippt dorthin, wo der Fokus steht:
    /// Der Artikel kommt trotzdem auf die Rechnung, und das Enter des Scanners löst die Kachel kein zweites Mal aus.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Kassa_Scan_kommt_auch_nach_Plus_mit_der_Maus_und_nach_Enter_auf_einer_Kachel_an(bool plus)
    {
        var bill = BillWithArticle(SpaSample.Articles[0].Id, SpaSample.Articles[0].Name, 24.90m, 2);
        var stub = Api().On($"GET /api/pos/articles/by-barcode?code={ScannedCode}", SpaSample.Articles[1])
            .On("POST /api/pos/bills", bill)
            .On($"POST /api/pos/bills/{SpaSample.BillId}/lines", bill)
            .On($"PUT /api/pos/bills/{SpaSample.BillId}/lines/{bill.Lines.Single(l => l.ArticleId is not null).Id}/quantity", bill);
        return Render("hell", $"kassa-scan-fokus-{(plus ? "plus" : "kachel")}", async (window, main) =>
        {
            var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
            window.Height = 1080;
            await Pump(Settling);
            await PumpRealTime();
            if (plus)
            {
                ClickCenter(window, page.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && b.IsEffectivelyEnabled && ReferenceEquals(b.Command, shell.Pos.IncreaseCommand)));
            }
            else
            {
                ShowShop(shell, 54);
                Named<TextBox>(page, "SalesSearchBox").Focus();
                shell.Pos.ArticlePanel.SearchText = "serum";
                await Pump(Settling);
                Press(window, PhysicalKey.ArrowDown);
                await Pump(Settling);
                Press(window, PhysicalKey.Enter);
            }

            await Pump(Settling);
            await PumpRealTime();
            var before = stub.Calls.Count(c => c.Route.EndsWith("/lines", StringComparison.Ordinal));
            Assert.Equal(plus ? 0 : 1, before);

            foreach (var character in ScannedCode)
            {
                window.KeyTextInput(character.ToString());
            }

            Press(window, PhysicalKey.Enter);
            await Pump(Settling);
            await PumpRealTime();

            var added = stub.Calls.Where(c => c.Route.EndsWith("/lines", StringComparison.Ordinal)).Skip(before)
                .Select(c => System.Text.Json.JsonSerializer.Deserialize<BillLineInput>(c.Body!, ApiClient.Json)!.ArticleId);
            Assert.Equal([SpaSample.Articles[1].Id], added);
            Assert.Equal("", shell.Pos.ScanText);
            return shell.Pos;
        }, stub);
    }
}
