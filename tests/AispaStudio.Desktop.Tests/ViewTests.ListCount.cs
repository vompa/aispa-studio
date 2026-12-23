using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>T-425: Zählzeile „x von y“ über den Listen mit Suche (design.md 5.6), je Maske ein Test mit Bildern.</summary>
public sealed partial class ViewTests
{
    [Fact]
    public async Task Behandlungen_Zaehlzeile_zeigt_x_von_y_mit_Suche_und_die_Gesamtzahl_ohne()
    {
        try
        {
            await Render("hell", "zaehlzeile-behandlungen-hilfe-gross", async (window, main) =>
            {
                var treatments = await OpenTreatments(window, main);
                var bar = Named<ListCountBar>(window, "TreatmentCountBar");
                var total = SpaSample.Treatments.Length + 1;
                Assert.Equal($"{total} Behandlungen", bar.Text);
                var top = TopOf(window, Named<ListBox>(window, "TreatmentList"));

                treatments.Search = "hot stone";
                await Pump(Settling);
                Assert.Equal($"1 von {total} Behandlungen", bar.Text);
                Assert.Equal(top, TopOf(window, Named<ListBox>(window, "TreatmentList")), 0.5);
                // Nur das Suchfeld mit eigenem Kreuz: kein „Zurücksetzen“ in der Zählzeile.
                Assert.False(ResetIn(bar).IsEffectivelyVisible);
                SaveShot(window, "zaehlzeile-behandlungen-suche", "hell");

                treatments.Search = "";
                await Pump(Settling);
                Assert.Equal($"{total} Behandlungen", bar.Text);
                SaveShot(window, "zaehlzeile-behandlungen", "hell");

                treatments.Search = "hot stone";
                await AssertCountBarFitsNarrow(window, main, bar);
                return treatments;
            }, TreatmentApi());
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
    public async Task Betriebsinfo_Zaehlzeile_zeigt_x_von_y_mit_Suche_und_Kategorie_und_Zuruecksetzen_leert_beide()
    {
        var contacts = new List<BusinessContactDto>
        {
            ReportSample.Contact(),
            ReportSample.Contact() with { Id = Guid.NewGuid(), Designation = "Feuerversicherung" },
            ReportSample.Contact() with { Id = Guid.NewGuid(), Category = BusinessContactCategory.Craftsman, Designation = "Installateur", Company = "Haustechnik Versicherung GmbH" },
            ReportSample.Contact() with { Id = Guid.NewGuid(), Category = BusinessContactCategory.Supplier, Designation = "Öle und Kräuter", Company = "Alpenkraut", Insurer = null },
        };
        try
        {
            await Render("hell", "zaehlzeile-betriebsinfo-hilfe-gross", async (window, main) =>
            {
                var (shell, reports) = await OpenReports(window, main, ReportsViewModel.BusinessInfoTab);
                var info = reports.BusinessInfo!;
                var bar = Named<ListCountBar>(window, "BusinessCountBar");
                var reset = ResetIn(bar);
                Assert.Equal("4 Einträge", bar.Text);
                Assert.False(reset.IsEffectivelyVisible);
                var top = TopOf(window, Named<ListBox>(window, "BusinessContactList"));
                SaveShot(window, "zaehlzeile-betriebsinfo", "hell");

                // „versicherung“ trifft drei Einträge, mit der Kategorie „Versicherung“ bleiben zwei.
                info.Query = "versicherung";
                await Pump(Settling);
                Assert.Equal("3 von 4 Einträgen", bar.Text);
                info.CategoryFilter = info.CategoryFilters.Single(c => c.Value == BusinessContactCategory.Insurance);
                await Pump(Settling);
                Assert.Equal("2 von 4 Einträgen", bar.Text);
                Assert.True(reset.IsEffectivelyVisible);
                Assert.Equal(top, TopOf(window, Named<ListBox>(window, "BusinessContactList")), 0.5);
                SaveShot(window, "zaehlzeile-betriebsinfo-filter", "hell");

                ClickCenter(window, reset);
                await Pump(Settling);
                Assert.Equal("4 Einträge", bar.Text);
                Assert.Equal("", info.Query);
                Assert.Null(info.CategoryFilter?.Value);
                Assert.False(reset.IsEffectivelyVisible);
                Assert.Equal("BusinessSearchField", (Focused(window) as Control)?.Name);

                info.Query = "versicherung";
                await AssertCountBarFitsNarrow(window, main, bar);
                return shell.AdminPage;
            }, ReportsApi().On("GET /api/business-contacts?includeArchived=false", contacts));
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
    public async Task Lager_Bestand_Zaehlzeile_zeigt_x_von_y_mit_Suche_und_Nur_unter_Minimum_und_der_Lagerort_ist_der_Rahmen()
    {
        try
        {
            await Render("hell", "zaehlzeile-lager-hilfe-gross", async (window, main) =>
            {
                var (shell, stock) = await OpenStock(window, main);
                var bar = Named<ListCountBar>(window, "StockCountBar");
                var reset = ResetIn(bar);
                Assert.Equal("42 Materialien", bar.Text);
                Assert.False(reset.IsEffectivelyVisible);
                var top = TopOf(window, Named<ListBox>(window, "StockList"));
                SaveShot(window, "zaehlzeile-lager", "hell");

                // Massageöl liegt über dem Minimum; „tuch 1“ trifft Tuch 10 bis 19.
                stock.Overview.OnlyBelow = true;
                await Pump(Settling);
                Assert.Equal("41 von 42 Materialien", bar.Text);
                stock.ScanText = "tuch 1";
                await Pump(Settling);
                Assert.Equal("10 von 42 Materialien", bar.Text);
                Assert.True(reset.IsEffectivelyVisible);
                Assert.Equal(top, TopOf(window, Named<ListBox>(window, "StockList")), 0.5);
                Assert.True(LeftOf(window, reset) - RightOf(window, Named<TextBlock>(window, "ListCountText")) <= 8.5, "„Zurücksetzen“ steht nicht direkt neben der Anzahl");
                SaveShot(window, "zaehlzeile-lager-filter", "hell");

                stock.ScanText = "gibtesnicht";
                await Pump(Settling);
                Assert.Equal("Kein Material passt zu Suche und Filter.", Named<TextBlock>(window, "StockEmpty").Text);
                SaveShot(window, "zaehlzeile-lager-leer", "hell");

                ClickCenter(window, reset);
                await Pump(Settling);
                Assert.Equal("42 Materialien", bar.Text);
                Assert.Equal("", stock.ScanText);
                Assert.False(stock.Overview.OnlyBelow);
                Assert.False(reset.IsEffectivelyVisible);
                Assert.Equal("ScanField", (Focused(window) as Control)?.Name);

                // Der Lagerort bestimmt die Daten: Im Verkaufsregal liegt nur das Massageöl, ohne „von“.
                stock.SelectedPlace = stock.PlaceFilter.Single(p => p.Id == StockSample.ShopId);
                await Pump(Settling);
                await Pump(Settling);
                Assert.Equal("1 Material", bar.Text);
                Assert.False(reset.IsEffectivelyVisible);
                stock.SelectedPlace = stock.PlaceFilter[0];
                await Pump(Settling);
                await Pump(Settling);

                stock.ScanText = "tuch 1";
                await AssertCountBarFitsNarrow(window, main, bar);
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

    [Fact]
    public async Task Kassa_Artikelspalte_zeigt_Treffer_von_allen_Artikeln_und_ohne_Suche_keine_Zaehlzeile()
    {
        try
        {
            await Render("hell", "zaehlzeile-kassa-hilfe-gross", async (window, main) =>
            {
                var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
                window.Height = 1080;
                var panel = shell.Pos.ArticlePanel;
                ShowShop(shell, 54);
                await Pump(Settling);
                var bar = Named<ListCountBar>(page, "SalesCountBar");
                Assert.False(bar.IsEffectivelyVisible);

                panel.SearchText = "oel";
                await Pump(Settling);
                Assert.Equal("12 von 54 Artikeln", bar.Text);
                Assert.True(bar.IsEffectivelyVisible);
                // Das Suchfeld hat sein eigenes Kreuz: kein „Zurücksetzen“ in der Zählzeile.
                Assert.False(ResetIn(bar).IsEffectivelyVisible);
                SaveShot(window, "zaehlzeile-kassa-suche", "hell");

                panel.SearchText = "";
                await Pump(Settling);
                Assert.False(bar.IsEffectivelyVisible);

                panel.SearchText = "oel";
                await AssertCountBarFitsNarrow(window, main, bar);
                return page;
            });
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

    private static Button ResetIn(ListCountBar bar) => bar.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "ListResetButton");

    /// <summary>Mindestfenster mit offener Leiste „KI und Hilfe“ und „Groß“: Die Zählzeile bleibt im Bild, die Anzahl ungekürzt, der Knopf in der Zeile. Der Aufrufer setzt die Schrift zurück.</summary>
    private static async Task AssertCountBarFitsNarrow(Window window, MainViewModel main, ListCountBar bar)
    {
        await SetWindowSize(window, 1100, 680);
        Assert.IsType<ShellViewModel>(main.Content).Companion.IsOpen = true;
        ChooseTextSize(main, TextSize.Large);
        await Pump(Settling);
        await Pump(Settling);
        var count = bar.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "ListCountText");
        Assert.True(bar.IsEffectivelyVisible && bar.Bounds.Width > 0, "Die Zählzeile fehlt");
        Assert.True(count.TextLayout.TextLines.Count == 1 && !count.TextLayout.TextLines[0].HasCollapsed, $"Die Anzahl „{bar.Text}“ ist gekürzt");
        var reset = ResetIn(bar);
        Assert.True(!reset.IsVisible || RightOf(window, reset) <= RightOf(window, bar) + 0.5, "Der Knopf ragt aus der Zählzeile");
    }
}
