using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia.Controls;
using Avalonia.VisualTree;
using static AispaStudio.Desktop.Tests.StockSample;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// T-304: Im kleinen Fenster (Ansicht unter 800 Höhe) sind die Kennzahl-Kacheln eine flache Leiste und „Exportieren“, „Importieren“ und „Einrichtung“ stehen im Menü „⋯“; die Kopfzeile des Lagers bricht um,
/// „Reicht für“ weicht neben dem Detail, und die Herleitung der Vollkosten ist eine Tabelle.
/// </summary>
public sealed partial class ViewTests
{
    private static async Task WithExtraLargeText(Func<Task> test)
    {
        try
        {
            await test();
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

    /// <summary>Öffnet „Einrichtung“ im Lager: mit dem Knopf, im kleinen Fenster (Knopf im Menü „⋯“) über denselben Befehl.</summary>
    private static async Task OpenStockSetup(Window window)
    {
        if (Named<Button>(window, "SetupButton").IsEffectivelyVisible)
        {
            await ClickScrolled(window, "SetupButton");
            return;
        }

        Assert.True(Named<Button>(window, "StockMoreButton").IsEffectivelyVisible);
        ((StockViewModel)window.GetVisualDescendants().OfType<StockView>().Single().DataContext!).OpenSetupCommand.Execute(null);
        await Pump(Settling);
    }

    private static bool StockSetupReachable(Window window) =>
        Named<Button>(window, "SetupButton").IsEffectivelyVisible || Named<Button>(window, "StockMoreButton").IsEffectivelyVisible;

    private static List<StatTile> StockTiles(Window window) =>
        [.. Named<ItemsControl>(window, "StockStats").GetVisualDescendants().OfType<StatTile>().Where(t => t.IsEffectivelyVisible)];

    [Fact]
    public Task Kleines_Fenster_zeigt_im_Lager_eine_flache_Leiste_das_Menue_und_mehrere_Zeilen() => WithExtraLargeText(() => Render("hell", "t304-lager-hoch", async (window, main) =>
    {
        var (shell, stock) = await OpenStock(window, main);
        ChooseTextSize(main, TextSize.ExtraLarge);
        await SetMinimumWindow(window, shell);
        await Pump(Settling);
        SaveShot(window, "t304-lager-sehr-gross-1100", "hell");

        // Leiste: Beschriftung und Wert in einer Zeile, lesbar; der Hinweis steht im Tooltip
        var tiles = StockTiles(window);
        Assert.NotEmpty(tiles);
        Assert.All(tiles, t =>
        {
            Assert.True(t.Bounds.Height <= 56, $"„{t.Label}“ ist {t.Bounds.Height:F0} hoch");
            var texts = t.GetVisualDescendants().OfType<TextBlock>().Where(x => x.IsEffectivelyVisible).ToList();
            Assert.Equal([t.Label, t.Value], texts.Select(x => x.Text));
            Assert.All(texts, x => Assert.True(x.FontSize >= 13));
            Assert.Equal(t.Hint is { Length: > 0 } ? t.Hint : null, ToolTip.GetTip(t));
        });
        Assert.Contains(tiles, t => t.Command is not null && t.Focusable);

        // Menü „⋯“ statt der beiden Knöpfe, mit denselben Befehlen
        Assert.False(Named<Button>(window, "SetupButton").IsEffectivelyVisible);
        Assert.False(Named<Button>(window, "StockExportButton").IsEffectivelyVisible);
        var more = Named<Button>(window, "StockMoreButton");
        Assert.True(more.IsEffectivelyVisible);
        Assert.Equal("Weitere Aktionen", Avalonia.Automation.AutomationProperties.GetName(more));
        var entries = ((MenuFlyout)more.Flyout!).Items.OfType<MenuItem>().ToList();
        ClickCenter(window, more);
        await Pump(Settling);
        Assert.Equal(["Exportieren", "Importieren", "Einrichtung"], entries.Select(e => (string)e.Header!));
        Assert.Equal([stock.OpenExportCommand, stock.OpenImportCommand, stock.OpenSetupCommand], entries.Select(e => e.Command));
        more.Flyout!.Hide();
        await Pump(Settling);

        // mehrere Zeilen der Liste sind ohne Rollen zu sehen
        var scroll = Named<ScrollViewer>(window, "StockScroll");
        var rows = Named<ListBox>(window, "StockList").GetVisualDescendants().OfType<ListBoxItem>()
            .Count(r => TopOf(window, r) >= TopOf(window, scroll) - 0.5 && BottomOf(window, r) <= BottomOf(window, scroll) + 0.5);
        Assert.True(rows >= 2, $"nur {rows} Zeilen sichtbar");

        // im hohen Fenster stehen wieder Kacheln mit Hinweis und die Knöpfe
        await SetWindowSize(window, 1600, 1100);
        Assert.False(more.IsEffectivelyVisible);
        Assert.True(Named<Button>(window, "SetupButton").IsEffectivelyVisible);
        Assert.True(Named<Button>(window, "StockExportButton").IsEffectivelyVisible);
        Assert.Contains(StockTiles(window), t => t.Bounds.Height > 56);
        return shell.AdminPage;
    }, LongStockApi()));

    [Theory]
    [InlineData(1100, 680, false)]
    [InlineData(1440, 900, true)]
    [InlineData(1450, 1040, true)]
    public Task Kopfzeile_des_Lagers_schneidet_bei_Sehr_gross_nichts_ab(int width, int height, bool detail) => WithExtraLargeText(() => Render("hell", $"t304-lager-kopf-{width}x{height}", async (window, main) =>
    {
        var (shell, stock) = await OpenStock(window, main);
        ChooseTextSize(main, TextSize.ExtraLarge);
        await SetWindowSize(window, width, height);
        if (detail)
        {
            // so breit wie nötig, damit das Detail neben der Liste steht
            var host = window.GetVisualDescendants().OfType<SidePanelHost>().First(h => h.IsEffectivelyVisible);
            await SetWindowSize(window, Math.Max(width, Math.Ceiling(window.Bounds.Width - host.Bounds.Width + host.MinContentWidth + 360)), height);
        }

        if (detail)
        {
            stock.Overview.Select(OilId);
        }

        await Pump(Settling);
        await Pump(Settling);
        SaveShot(window, $"t304-lager-kopf-{width}x{height}", "hell");

        var header = Named<ReflowRow>(window, "StockHeader");
        Assert.True(header.IsEffectivelyVisible);
        var controls = Named<WrapPanel>(window, "StockTools").Children.Where(c => c.IsEffectivelyVisible).ToList();
        Assert.Contains(controls, c => c.Name == "BookMovementButton");
        Assert.All(controls, c => Assert.True(InsideHorizontally(window, c, header),
            $"{c.Name} {LeftOf(window, c):F0} bis {RightOf(window, c):F0}, Kopf {LeftOf(window, header):F0} bis {RightOf(window, header):F0}"));
        return shell.AdminPage;
    }, StockApi()));

    [Fact]
    public Task Reicht_fuer_weicht_solange_das_Detail_neben_der_schmalen_Liste_steht() => Render("hell", "t304-reicht-fuer", async (window, main) =>
    {
        var (shell, stock) = await OpenStock(window, main);
        await SetWindowSize(window, 1440, 900);
        var header = Named<TextBlock>(window, "ReachHeader");
        List<TextBlock> Cells() => [.. Named<ListBox>(window, "StockList").GetVisualDescendants().OfType<TextBlock>().Where(t => t.Tag as string == "reach")];
        Assert.True(header.IsEffectivelyVisible);

        stock.Overview.Select(OilId);
        await Pump(Settling);
        Assert.True(Named<ListBox>(window, "StockList").IsEffectivelyVisible, "das Detail steht neben der Liste");
        Assert.False(header.IsEffectivelyVisible);
        Assert.NotEmpty(Cells());
        Assert.All(Cells(), c => Assert.False(c.IsEffectivelyVisible));
        SaveShot(window, "t304-reicht-fuer-aus", "hell");

        stock.Overview.CloseDetailCommand.Execute(null);
        await Pump(Settling);
        Assert.True(header.IsEffectivelyVisible);
        Assert.All(Cells(), c => Assert.True(c.IsEffectivelyVisible));

        // neben einer breiten Liste bleibt die Spalte
        await SetWindowSize(window, 2200, 900);
        stock.Overview.Select(OilId);
        await Pump(Settling);
        Assert.True(header.IsEffectivelyVisible);
        return shell.AdminPage;
    }, StockApi());

    [Fact]
    public Task Kosten_Herleitung_ist_eine_Tabelle_mit_Kostenart_Betrag_und_Rechenweg() => Render("hell", "t304-kosten-aufgeklappt", async (window, main) =>
    {
        var shell = await OpenArea(window, main, "Kosten");
        var row = shell.AdminPage.Costs!.Rows.First(r => r.Parts.Count > 0);
        row.IsOpen = true;
        await Pump(Settling);

        var table = window.GetVisualDescendants().OfType<StackPanel>().Single(p => p.Name == "CostParts" && p.IsEffectivelyVisible);
        var texts = table.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).ToList();
        Assert.Equal(["Kostenart", "Betrag", "Rechenweg"], texts.Take(3).Select(t => t.Text));
        Assert.Equal(row.Parts.SelectMany(p => new[] { p.Kind, p.Amount, p.Basis }), texts.Skip(3).Select(t => t.Text));
        var amounts = texts.Where(t => t.Text == "Betrag" || t.Classes.Contains("num")).ToList();
        Assert.All(amounts, a => Assert.Equal(RightOf(window, amounts[0]), RightOf(window, a), 0.5));
        table.BringIntoView();
        await Pump(Settling);
        SaveShot(window, "t304-kosten-aufgeklappt", "hell");
        return shell.AdminPage;
    }, ReportsApi());

    [Fact]
    public Task Kleines_Fenster_zeigt_die_Kacheln_der_Behandlung_als_Leiste() => Render("hell", "t304-behandlung-hoch", async (window, main) =>
    {
        var treatments = await OpenTreatments(window, main);
        await SetWindowSize(window, 1100, 680);
        var list = Named<ItemsControl>(window, "OverviewTiles");
        List<StatTile> Tiles() => [.. list.GetVisualDescendants().OfType<StatTile>().Where(t => t.IsEffectivelyVisible)];
        Assert.NotEmpty(Tiles());
        Assert.All(Tiles(), t => Assert.True(t.Bounds.Height <= 56, $"„{t.Label}“ ist {t.Bounds.Height:F0} hoch"));
        SaveShot(window, "t304-behandlung-1100", "hell");

        await SetWindowSize(window, 1600, 1100);
        Assert.Contains(Tiles(), t => t.Bounds.Height > 56);
        return treatments;
    }, TreatmentApi());
}
