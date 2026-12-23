using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using static AispaStudio.Desktop.Tests.StockSample;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// R05 Slice 116 (Ä272, Ä271): die Inventur-Ansicht zeigt Zählungen vom Handy zum Übernehmen und Abschließen, der Reiter „Verbrauch“ den Bericht Soll-Ist. Echte Klicks im Fenster,
/// die API ist ein Stub; Oberfläche und Rechte prüft das Fenster, die Buchung selbst die API-Tests (<c>StockCountSessionTests</c>).
/// </summary>
public sealed partial class ViewTests
{
    private static readonly Guid CabinetSessionId = Guid.Parse("00000000-0000-0000-0000-0000000c1601");
    private static readonly Guid ShopSessionId = Guid.Parse("00000000-0000-0000-0000-0000000c1602");

    /// <summary>Lena hat den Schrank Zeder gezählt: zwei Öl-Flaschen weniger als im Bestand, Handtücher stimmen.</summary>
    private static readonly StockCountSessionDto CabinetSession = new(CabinetSessionId, StockSample.Vienna.Id, CabinetId, "Schrank Zeder", StockCountSessionStatus.Submitted, "Lena Huber",
        new DateTimeOffset(2026, 10, 19, 8, 30, 0, TimeSpan.Zero), new DateTimeOffset(2026, 10, 19, 8, 50, 0, TimeSpan.Zero), null,
        [new StockCountLineDto(OilId, "Massageöl", "Flasche", 8m, 10m), new StockCountLineDto(TowelId, "Handtuch", "Stück", 5m, 5m)]);

    private static readonly StockCountSessionDto ShopSession = new(ShopSessionId, StockSample.Vienna.Id, ShopId, "Verkaufsregal", StockCountSessionStatus.Submitted, "Ben Maier",
        new DateTimeOffset(2026, 10, 19, 9, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 10, 19, 9, 10, 0, TimeSpan.Zero), null,
        [new StockCountLineDto(OilId, "Massageöl", "Flasche", 1m, 1m)]);

    /// <summary>Das Lager mit zwei abgeschickten Zählungen; <c>close</c> und <c>discard</c> nehmen die Zählung aus der Liste, wie die API.</summary>
    private static StubApi HandyApi()
    {
        var waiting = new List<StockCountSessionDto> { CabinetSession, ShopSession };
        return StockApi()
            .OnJson($"GET {Route("/count-sessions?status=Submitted")}", _ => waiting.ToList())
            .On($"GET {Route($"/count-sessions/{CabinetSessionId}")}", CabinetSession)
            .On($"GET {Route($"/count-sessions/{ShopSessionId}")}", ShopSession)
            .OnJson($"POST {Route($"/count-sessions/{CabinetSessionId}/close")}", _ =>
            {
                waiting.RemoveAll(s => s.Id == CabinetSessionId);
                return CabinetSession with { Status = StockCountSessionStatus.Closed };
            })
            .OnJson($"POST {Route($"/count-sessions/{CabinetSessionId}/discard")}", _ =>
            {
                waiting.RemoveAll(s => s.Id == CabinetSessionId);
                return CabinetSession with { Status = StockCountSessionStatus.Discarded };
            });
    }

    [Fact]
    public Task Given_der_Fokus_im_Mengenfeld_einer_Lieferung_When_das_Lager_im_Hintergrund_neu_laedt_Then_bleibt_er_dort() => Render("hell", "lager-lieferung-fokus", async (window, main) =>
    {
        var (shell, stock) = await OpenStock(window, main);
        Assert.True(stock.IsShown);
        stock.SetTab(StockTab.Orders);
        await Pump(Settling);
        var name = stock.Orders.Orders.Single().Lines.Single().DeliveryQuantityName;
        var field = window.GetVisualDescendants().OfType<TextBox>().First(t => t.IsEffectivelyVisible && AutomationProperties.GetName(t) == name);
        field.Focus();
        await Pump(Settling);
        var before = stock.OverviewData;

        await stock.EnsureLoadedAsync();
        await Pump(Settling);

        Assert.NotSame(before, stock.OverviewData);
        Assert.Same(field, TopLevel.GetTopLevel(window)!.FocusManager!.GetFocusedElement());
        return shell.AdminPage;
    }, StockSample.Api(StockApi(), locationList: false, startOrder: DraftOrder with { Status = PurchaseOrderStatus.Ordered }));

    private static bool HasButton(Window window, string name) =>
        window.GetVisualDescendants().OfType<Button>().Any(b => b.IsEffectivelyVisible && AutomationProperties.GetName(b) == name);

    private static async Task ClickButton(Window window, string name)
    {
        var button = window.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && AutomationProperties.GetName(b) == name);
        button.BringIntoView();
        await Pump(Settling);
        ClickCenter(window, button);
        await Pump(Settling);
        await Pump(Settling);
    }

    [Fact]
    public Task Given_zwei_Zaehlungen_vom_Handy_When_die_Inventur_offen_ist_Then_zeigt_der_Hinweis_beide_und_Uebernehmen_fuellt_die_Zaehlliste()
    {
        var api = HandyApi();
        return Render("hell", "verwaltung-lager-inventur-handy", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);
            await ClickScrolled(window, "CountTabButton");

            Assert.True(Shows(window, "2 Zählungen vom Handy warten"));
            Assert.True(Shows(window, "Lena Huber"));
            Assert.True(Shows(window, "Ben Maier"));
            Assert.True(Shows(window, "Verkaufsregal"));

            await ClickButton(window, "Zählung Schrank Zeder von Lena Huber übernehmen");

            Assert.Equal(1, CallsTo(api, $"GET {Route($"/count-sessions/{CabinetSessionId}")}"));
            Assert.True(stock.Count.IsCounting);
            var heading = window.GetVisualDescendants().OfType<TextBlock>().Single(t => t.IsEffectivelyVisible && t.Text == "Inventur: Schrank Zeder, gezählt von Lena Huber");
            Assert.True(heading.TextLayout.Width <= heading.Bounds.Width + 1, $"Überschrift abgeschnitten: {heading.TextLayout.Width} in {heading.Bounds.Width}");
            Assert.Equal("8", CountField(window, "Massageöl").Text);
            Assert.Equal("5", CountField(window, "Handtuch").Text);
            var oil = stock.Count.Rows.Single(r => r.Item.Id == OilId);
            Assert.Equal(("10", "-2"), (oil.TargetText, oil.DifferenceText));
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Given_Buchungen_und_eine_neuere_Inventur_seit_dem_Zaehlen_When_die_Leitung_uebernimmt_Then_nennt_der_Hinweis_beides()
    {
        var booked = CabinetSession with
        {
            Lines = [new StockCountLineDto(OilId, "Massageöl", "Flasche", 8m, 10m, 5m, 5m), new StockCountLineDto(TowelId, "Handtuch", "Stück", 4m, 5m, 0m, 1m, RecountedSince: true)],
        };
        var api = HandyApi().On($"GET {Route($"/count-sessions/{CabinetSessionId}")}", booked);
        return Render("hell", "verwaltung-lager-inventur-handy-seither", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);
            await ClickScrolled(window, "CountTabButton");
            Assert.False(stock.Count.HasBooked);

            await ClickButton(window, "Zählung Schrank Zeder von Lena Huber übernehmen");

            Assert.True(Named<InfoBar>(window, "BookedMeanwhileBar").IsEffectivelyVisible);
            Assert.Equal("Seit dem Zählen gebucht, bleibt erhalten: Massageöl +5 Flasche / −5 Flasche. Schon mitgezählt? Dann die Zählung verwerfen und neu zählen. "
                + "Seit dem Zählen schon neu gezählt, wird nicht gebucht: Handtuch.", stock.Count.BookedText);
            // Das Handtuch bucht der Abschluss nicht: keine Differenz, nur das Öl zählt als Position.
            Assert.Equal(("-2", ""), (stock.Count.Rows.Single(r => r.Item.Id == OilId).DifferenceText, stock.Count.Rows.Single(r => r.Item.Id == TowelId).DifferenceText));
            Assert.Equal(1, stock.Count.ChangeCount);

            await stock.Count.LeaveAdoptedCommand.ExecuteAsync(null);
            Assert.False(stock.Count.HasBooked);
            await Pump(Settling);
            await ClickButton(window, "Zählung Schrank Zeder von Lena Huber übernehmen");
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Given_alles_Abweichende_wurde_nach_dem_Uebernehmen_neu_gezaehlt_When_die_Leitung_bucht_Then_sagt_die_Rueckfrage_dass_nichts_gebucht_wird()
    {
        var session = CabinetSession;
        var api = HandyApi().OnJson($"GET {Route($"/count-sessions/{CabinetSessionId}")}", _ => session);
        return Render("hell", "verwaltung-lager-inventur-handy-neuer", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);
            await ClickScrolled(window, "CountTabButton");
            await ClickButton(window, "Zählung Schrank Zeder von Lena Huber übernehmen");
            Assert.Equal(1, stock.Count.ChangeCount);
            session = CabinetSession with { Lines = [CabinetSession.Lines[0] with { RecountedSince = true }, CabinetSession.Lines[1]] };

            await ClickScrolled(window, "BookCountButton");
            await Pump(Settling);

            Assert.Contains("wurde seither neu gezählt", Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current).Message, StringComparison.Ordinal);
            Assert.Equal("Seit dem Zählen schon neu gezählt, wird nicht gebucht: Massageöl.", stock.Count.BookedText);
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Given_die_uebernommene_Zaehlung_When_die_Leitung_Inventur_buchen_klickt_Then_geht_close_an_die_API_und_die_Zaehlung_verschwindet()
    {
        var api = HandyApi();
        return Render("hell", "verwaltung-lager-inventur-handy-gebucht", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);
            await ClickScrolled(window, "CountTabButton");
            await ClickButton(window, "Zählung Schrank Zeder von Lena Huber übernehmen");

            await ClickScrolled(window, "BookCountButton");
            Assert.Equal("Inventur buchen?", Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current).Title);
            Assert.Equal(0, CallsTo(api, $"POST {Route($"/count-sessions/{CabinetSessionId}/close")}"));
            ClickCenter(window, DialogButton(window, "ConfirmButton"));
            await Pump(Settling);
            await Pump(Settling);

            Assert.Equal(1, CallsTo(api, $"POST {Route($"/count-sessions/{CabinetSessionId}/close")}"));
            Assert.Empty(SentMovements(api));
            Assert.True(Shows(window, "Inventur gebucht: 1 Position"));
            Assert.False(stock.Count.IsCounting);
            Assert.False(HasButton(window, "Zählung Schrank Zeder von Lena Huber übernehmen"));
            Assert.True(Shows(window, "Eine Zählung vom Handy wartet"));
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Given_eine_Zaehlung_vom_Handy_When_die_Leitung_verwirft_Then_fragt_die_Maske_und_discard_geht_an_die_API()
    {
        var api = HandyApi();
        return Render("hell", "verwaltung-lager-inventur-handy-verworfen", async (window, main) =>
        {
            var (shell, _) = await OpenStock(window, main);
            await ClickScrolled(window, "CountTabButton");

            await ClickButton(window, "Zählung Schrank Zeder von Lena Huber verwerfen");
            Assert.Equal("Zählung verwerfen?", Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current).Title);
            Assert.Equal(0, CallsTo(api, $"POST {Route($"/count-sessions/{CabinetSessionId}/discard")}"));
            ClickCenter(window, DialogButton(window, "ConfirmButton"));
            await Pump(Settling);
            await Pump(Settling);

            Assert.Equal(1, CallsTo(api, $"POST {Route($"/count-sessions/{CabinetSessionId}/discard")}"));
            Assert.False(HasButton(window, "Zählung Schrank Zeder von Lena Huber verwerfen"));
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Given_ohne_das_Recht_When_die_Inventur_offen_ist_Then_fehlt_der_Block()
    {
        var withoutRight = new CurrentUser("u3", "ohne.recht@demo.aispa.test", "Rita Steiner", 1,
            new CurrentAccess(Guid.NewGuid(), "Day-Spa Wien", StaffRole.Reception, true, []), null, [.. Enum.GetValues<AccessRight>().Where(r => r != AccessRight.ManageLocation)]);
        var api = HandyApi().On("GET /api/auth/me", withoutRight);
        return Render("hell", "verwaltung-lager-inventur-handy-ohne-recht", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);

            Assert.False(Named<Control>(window, "CountTabButton").IsEffectivelyVisible);
            stock.SetTab(StockTab.Count);
            await Pump(Settling);
            Assert.False(stock.IsCountTab);
            Assert.False(Shows(window, UiText.T("stock.count.handySessionList.automationName")));
            Assert.Equal(0, CallsTo(api, $"GET {Route("/count-sessions?status=Submitted")}"));
            return shell.AdminPage;
        }, api);
    }
}
