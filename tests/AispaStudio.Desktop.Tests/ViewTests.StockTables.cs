using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;
using static AispaStudio.Desktop.Tests.StockSample;

namespace AispaStudio.Desktop.Tests;

/// <summary>Tabellen der Verwaltungsmasken (T-302): Höchstbreite, Bestand neben dem Namen, Spalte „Code“ nur mit Codes, Rechte-Tabelle ohne abgeschnittene Texte.</summary>
public sealed partial class ViewTests
{
    private const string TableEan = "9001234567890";

    private static bool IsWhole(TextBlock text)
    {
        var width = new FormattedText(text.Text!, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(text.FontFamily, text.FontStyle, text.FontWeight), text.FontSize, null).Width;
        return width <= text.Bounds.Width + 0.5;
    }

    [Fact]
    public Task Lager_Tabellen_bleiben_schmal_und_ein_13_stelliger_Code_steht_auch_bei_Sehr_gross_ganz() => Render("hell", "verwaltung-lager-tabellen", async (window, main) =>
    {
        var (shell, stock) = await OpenStock(window, main);
        await SetWindowSize(window, 2200, 1200);
        var list = Named<ListBox>(window, "StockList");
        SaveShot(window, "t302-bestand-breit", "hell");
        Assert.True(CardOf(list).Bounds.Width <= 1201.5, $"Bestandsliste {CardOf(list).Bounds.Width:F0} breit");
        var row = list.GetVisualDescendants().OfType<ListBoxItem>().First().GetVisualDescendants().OfType<Grid>().First(g => g.ColumnDefinitions.Count == 5);
        Assert.InRange(row.ColumnDefinitions[1].ActualWidth, 258.5, 441.5);

        ChooseTextSize(main, TextSize.ExtraLarge);
        await Pump(Settling);
        await Pump(Settling);
        var code = VisibleTexts(window).Single(t => t.Text == TableEan);
        SaveShot(window, "t302-bestand-sehr-gross-breit", "hell");
        Assert.True(IsWhole(code), $"Code nur {code.Bounds.Width:F0} breit");
        var quantity = VisibleTexts(window).Single(t => t.Text == "1.250 Flasche");
        Assert.True(IsWhole(quantity), $"Bestand nur {quantity.Bounds.Width:F0} breit");

        await SetMinimumWindow(window, shell);
        SaveShot(window, "t302-bestand-sehr-gross-1100", "hell");
        Assert.True(IsWhole(VisibleTexts(window).Single(t => t.Text == TableEan)), "Code im kleinen Fenster gekürzt");

        await SetWindowSize(window, 2200, 1200);
        await ClickScrolled(window, "CountTabButton");
        await ClickScrolled(window, "StartCountButton");
        CountField(window, "Massageöl").Text = "8";
        await Pump(Settling);
        SaveShot(window, "t302-inventur-sehr-gross", "hell");
        var counting = Named<ItemsControl>(window, "CountList");
        Assert.True(CardOf(counting).Bounds.Width <= 881.5, $"Inventur {CardOf(counting).Bounds.Width:F0} breit");
        Assert.True(RightOf(window, CountField(window, "Massageöl")) <= RightOf(window, CardOf(counting)), "Zählfeld ragt aus der Karte");
        Assert.NotNull(stock);
        return shell.AdminPage;
    }, StockSample.Api(Api(), oil: () => 1250m, period: "from=2026-09-19&until=2026-10-19", locationList: false).On("GET /api/stock/items", new List<StockItemDto> { Oil with { Barcode = TableEan }, Towel }));

    [Theory]
    [InlineData(TextSize.Large)]
    [InlineData(TextSize.ExtraLarge)]
    public async Task Lager_Bestand_passt_bei_grosser_Schrift_mit_Code_neben_die_offene_Leiste(TextSize size)
    {
        try
        {
            await Render("hell", "verwaltung-lager-tabellen-neben-leiste", async (window, main) =>
            {
                var (shell, stock) = await OpenStock(window, main);
                ChooseTextSize(main, size);
                await SetWindowSize(window, 2200, 900);
                await Pump(Settling);
                var panel = Named<SidePanel>(window, "StockDetailPanel");
                var host = panel.FindAncestorOfType<SidePanelHost>()!;

                // Das schmalste Fenster, in dem die Leiste noch daneben steht
                await SetWindowSize(window, Math.Ceiling(window.Bounds.Width - host.Bounds.Width + host.MinContentWidth + 360), 900);
                stock.Overview.Select(OilId);
                await Pump(Settling);
                await Pump(Settling);
                SaveShot(window, $"t303-detail-daneben-{size}", "hell");

                Assert.True(Named<ScrollViewer>(window, "StockScroll").IsEffectivelyVisible);
                var row = Named<ListBox>(window, "StockList").GetVisualDescendants().OfType<ListBoxItem>().First()
                    .GetVisualDescendants().OfType<Grid>().First(g => g.ColumnDefinitions.Count == 5);
                var needed = row.ColumnDefinitions.Sum(c => c.ActualWidth) + (4 * row.ColumnSpacing);
                Assert.True(needed <= row.Bounds.Width + 0.5, $"Spalten brauchen {needed:F0}, die Zeile hat {row.Bounds.Width:F0}: MinContentWidth um {needed - row.Bounds.Width:F0} zu klein");
                Assert.True(RightOf(window, row) <= LeftOf(window, panel) + 0.5, $"Zeile bis {RightOf(window, row):F0}, Leiste ab {LeftOf(window, panel):F0}");
                return shell.AdminPage;
            }, StockSample.Api(Api(), oil: () => 1250m, period: "from=2026-09-19&until=2026-10-19", locationList: false).On("GET /api/stock/items", new List<StockItemDto> { Oil with { Barcode = TableEan }, Towel }));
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
    public Task Wer_darf_was_zeigt_Wirkung_und_Gruppentitel_auch_bei_Sehr_gross_ungekuerzt() => Render("hell", "verwaltung-team-wer-darf-was-sehr-gross", async (window, main) =>
    {
        var team = await OpenRights(window, main);
        await SetWindowSize(window, 2200, 1200);
        ChooseTextSize(main, TextSize.ExtraLarge);
        await Pump(Settling);
        await Pump(Settling);
        SaveShot(window, "t302-rechte-sehr-gross-breit", "hell");
        var groups = Named<ItemsControl>(window, "RightsGroups");
        Assert.True(groups.Bounds.Width <= 1201.5, $"Tabelle {groups.Bounds.Width:F0} breit");
        var texts = groups.GetVisualDescendants().OfType<TextBlock>()
            .Where(t => t.IsEffectivelyVisible && t.Text is "Warnt im Dienstplan" or "Sicherheit und Vertretung" or "Kassa und Geld").ToList();
        Assert.Equal(3, texts.Select(t => t.Text).Distinct().Count());
        Assert.All(texts, t => Assert.True(IsWhole(t), $"„{t.Text}“ ist gekürzt"));

        await SetWindowSize(window, 1100, 680);
        SaveShot(window, "t302-rechte-sehr-gross-1100", "hell");
        return team;
    }, RightsApi());
}
