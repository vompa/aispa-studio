using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using static AispaStudio.Desktop.Tests.StockSample;

namespace AispaStudio.Desktop.Tests;

/// <summary>T-212: In „Einrichtung“ rollt nicht die Seite; Liste und Formular rollen getrennt, der Fuß mit „Speichern“ steht fest.</summary>
public sealed partial class ViewTests
{
    /// <summary>Kleinste Höhe, die der Rollfläche des Formulars beim Mindestfenster bleiben muss.</summary>
    private const double MinimumFormHeight = 240;

    private static StubApi LongSetupApi() => StockApi()
        .On($"GET {Route("/storage-places")}", new List<StoragePlaceDto>
        {
            Main, Shop, Cabinet,
        }.Concat(Enumerable.Range(1, 40).Select(i => Shop with { Id = Guid.NewGuid(), Name = $"Regal {i:00}" })).ToList())
        .On("GET /api/stock/suppliers", new List<StockSupplierDto> { Lavendelhof }
            .Concat(Enumerable.Range(1, 40).Select(i => Lavendelhof with { Id = Guid.NewGuid(), Name = $"Lieferant {i:00}" })).ToList());

    [Fact]
    public Task Einrichtung_laesst_das_Formular_neben_der_langen_Liste_stehen_und_Speichern_bleibt_sichtbar() => Render("hell", "verwaltung-lager-einrichtung-stehend", async (window, main) =>
    {
        var (shell, stock) = await OpenStock(window, main);
        (StockTab Tab, string List, string Form, string Shot)[] sections =
        [
            (StockTab.Places, "PlaceList", "PlaceFormScroll", "verwaltung-lager-lagerorte"),
            (StockTab.Suppliers, "SupplierList", "SupplierFormScroll", "verwaltung-lager-lieferanten"),
        ];
        foreach (var section in sections)
        {
            stock.SetTab(section.Tab);
            await Pump(Settling);
            SaveShot(window, $"{section.Shot}-stehend-breit", "hell");
        }

        // Given der lange Bestand ganz unten im Mindestfenster
        stock.SetTab(StockTab.Stock);
        await SetMinimumWindow(window, shell);
        var page = Named<ScrollViewer>(window, "StockScroll");
        var measured = new List<string>();
        var failed = false;
        foreach (var section in sections)
        {
            stock.SetTab(StockTab.Stock);
            await Pump(Settling);
            page.Offset = new Vector(0, page.Extent.Height);
            await Pump(Settling);

            // When die Einrichtung geöffnet und die Liste ganz nach unten gerollt wird
            stock.SetTab(section.Tab);
            await Pump(Settling);
            await Pump(Settling);
            var list = Named<ListBox>(window, section.List).GetVisualDescendants().OfType<ScrollViewer>().First();
            list.Offset = new Vector(0, list.Extent.Height);
            await Pump(Settling);

            // Then rollt nur die Liste; das Formular hat Platz und „Speichern“ steht ganz im Fenster über der KI-Schaltfläche
            var form = Named<ScrollViewer>(window, section.Form);
            var bar = window.GetVisualDescendants().OfType<SaveBar>().Single(b => b.IsEffectivelyVisible);
            var save = bar.GetVisualDescendants().OfType<Button>().First();
            SaveShot(window, $"{section.Shot}-stehend-1100", "hell");
            // And rollt das Formular am rechten Kartenrand, und über dem festen Fuß steht eine Trennlinie
            var card = form.GetVisualAncestors().OfType<Border>().First(b => b.Classes.Contains("card"));
            Assert.Equal(RightOf(window, card) - 1, RightOf(window, form), 1.0);
            var footer = Named<StackPanel>(window, section.Tab == StockTab.Places ? "PlaceFooter" : "SupplierFooter");
            var line = footer.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.Classes.Contains("divider"));
            Assert.True(line is { IsEffectivelyVisible: true } && TopOf(window, line) >= BottomOf(window, form) - 0.5 && TopOf(window, save) > BottomOf(window, line), $"{section.Tab}: keine Trennlinie über dem Fuß");
            measured.Add(string.Create(CultureInfo.InvariantCulture,
                $"{section.Tab}: Seite {page.Extent.Height:F0}/{page.Viewport.Height:F0} ab {page.Offset.Y:F0}, Liste {list.Offset.Y:F0} von {list.Extent.Height:F0}/{list.Viewport.Height:F0}, Formular {form.Viewport.Height:F0} von {form.Extent.Height:F0} (oben {TopOf(window, form):F0}), „Speichern“ {TopOf(window, save):F0} bis {BottomOf(window, save):F0}, Fenster {window.Bounds.Height:F0}"));
            failed |= page.Offset.Y > 0.5 || page.Extent.Height > page.Viewport.Height + 0.5 || list.Offset.Y <= 0 || form.Viewport.Height < MinimumFormHeight || !save.IsEffectivelyVisible
                || save.GetVisualAncestors().Contains(form) || TopOf(window, save) < BottomOf(window, form) || BottomOf(window, save) > window.Bounds.Height - 60 + 0.5;
        }

        if (Environment.GetEnvironmentVariable("AISPA_SCREENSHOTS") is { Length: > 0 } folder)
        {
            File.WriteAllLines(Path.Combine(folder, "messung.txt"), measured);
        }

        Assert.False(failed, string.Join(Environment.NewLine, measured));
        return shell.AdminPage;
    }, LongSetupApi());

    [Fact]
    public Task Einrichtung_rollt_als_Seite_wenn_Hilfe_und_sehr_grosse_Schrift_kaum_Hoehe_lassen_und_Speichern_bleibt_erreichbar() => Render("hell", "verwaltung-lager-einrichtung-eng", async (window, main) =>
    {
        try
        {
            var (shell, stock) = await OpenStock(window, main);
            await SetMinimumWindow(window, shell);
            new TypeScaleController(new FixedTextSize()).Choose(TextSize.ExtraLarge);
            await SetHeaderWidth(window, shell, 1100, companion: true);
            // Die flache Kennzahl-Leiste (T-304) gibt der Seite Platz zurück: erst ein noch niedrigeres Fenster lässt sie wieder rollen
            await SetWindowSize(window, 1100, 560);
            var page = Named<ScrollViewer>(window, "StockScroll");
            foreach (var (tab, formName) in new[] { (StockTab.Places, "PlaceFormScroll"), (StockTab.Suppliers, "SupplierFormScroll") })
            {
                stock.SetTab(tab);
                await Pump(Settling);
                await Pump(Settling);
                page.Offset = new Vector(0, page.Extent.Height);
                await Pump(Settling);

                var save = window.GetVisualDescendants().OfType<SaveBar>().Single(b => b.IsEffectivelyVisible).GetVisualDescendants().OfType<Button>().First();
                var form = Named<ScrollViewer>(window, formName);
                Assert.True(page.Offset.Y > 0, $"{tab}: die Seite rollt nicht ({page.Extent.Height}/{page.Viewport.Height})");
                Assert.True(form.Viewport.Height >= 100, $"{tab}: Formular nur {form.Viewport.Height} hoch");
                Assert.True(TopOf(window, save) >= TopOf(window, page) && BottomOf(window, save) <= BottomOf(window, page), $"{tab}: „Speichern“ von {TopOf(window, save)} bis {BottomOf(window, save)}");
                SaveShot(window, $"verwaltung-lager-einrichtung-eng-{tab}", "hell");
            }

            // Zurück im Bestand wächst die Seite wieder mit ihrem Inhalt
            stock.SetTab(StockTab.Stock);
            await Pump(Settling);
            Assert.True(double.IsNaN(Named<Grid>(window, "StockPage").Height));
            return shell.AdminPage;
        }
        finally
        {
            ResetTextSize();
        }
    }, LongSetupApi());

    [Fact]
    public Task Einrichtung_haelt_bei_schmaler_Karte_alle_Felder_in_der_Karte_und_Name_und_Art_auseinander() => Render("hell", "verwaltung-lager-einrichtung-schmal", async (window, main) =>
    {
        var (shell, stock) = await OpenStock(window, main);
        var problems = new List<string>();
        foreach (var (width, companion, booking) in new[] { (1100, false, false), (1100, true, false), (1100, false, true), (1280, false, true), (1440, false, true) })
        {
            // Given das Fenster in dieser Breite, mit „KI und Hilfe“ oder mit begonnener Buchung
            stock.Booking.Close();
            stock.SetTab(StockTab.Stock);
            await SetHeaderWidth(window, shell, width, companion);
            if (booking)
            {
                stock.Booking.Open(new MovementPreset(StockMovementKind.GoodsReceipt, OilId));
                stock.Booking.Amount = "1";
            }

            foreach (var (tab, listName, formName, shot) in new[] { (StockTab.Places, "PlaceList", "PlaceFormScroll", "lagerorte"), (StockTab.Suppliers, "SupplierList", "SupplierFormScroll", "lieferanten") })
            {
                // When die Einrichtung offen ist
                stock.SetTab(tab);
                await Pump(Settling);
                await Pump(Settling);
                var state = $"{tab} {width}{(companion ? " mit Hilfe" : "")}{(booking ? " mit Buchung" : "")}";
                SaveShot(window, $"verwaltung-lager-{shot}-{width}{(companion ? "-hilfe" : "")}{(booking ? "-buchung" : "")}", "hell");

                // Passt die Buchung nicht daneben, ersetzt sie die Seite (T-303); dann ist hier nichts zu prüfen
                var shown = Named<SidePanel>(window, "StockBookingPanel");
                var host = shown.FindAncestorOfType<SidePanelHost>()!;
                if (booking && host.Bounds.Width - 360 < host.MinContentWidth)
                {
                    Assert.False(host.Children[0].IsVisible, $"{state}: die Seite steht noch da");
                    continue;
                }

                // Then endet jedes Feld des Formulars in seiner Karte, und die Karte endet vor einer daneben stehenden Leiste
                var card = Named<ScrollViewer>(window, formName).GetVisualAncestors().OfType<Border>().First(b => b.Classes.Contains("card"));
                string[] names = tab == StockTab.Places
                    ? ["PlaceNameField", "PlaceKindField", "PlaceDescriptionField"]
                    : ["SupplierNameField", "SupplierContactField", "SupplierPhoneField", "SupplierEmailField", "SupplierLeadTimeField", "SupplierMinimumOrderField", "SupplierChannelField"];
                var inputs = names.Select(n => Named<Control>(window, n)).ToList();
                problems.AddRange(inputs.Where(i => RightOf(window, i) > RightOf(window, card) - 0.5 || i.Bounds.Width < 100)
                    .Select(i => $"{state}: {i.Name} {LeftOf(window, i):F0} bis {RightOf(window, i):F0}, Karte bis {RightOf(window, card):F0}"));
                if (booking)
                {
                    // Daneben endet die Karte vor der Leiste (oben ausgeblendet: die Leiste ersetzt die Seite)
                    var panel = Named<SidePanel>(window, "StockBookingPanel");
                    if (RightOf(window, card) > LeftOf(window, panel) + 0.5)
                    {
                        problems.Add($"{state}: Karte bis {RightOf(window, card):F0}, Leiste ab {LeftOf(window, panel):F0}");
                    }
                }

                var list = Named<ListBox>(window, listName).GetVisualAncestors().OfType<Border>().First(b => b.Classes.Contains("card"));
                if (list.Bounds.Width < 260 - 0.5)
                {
                    problems.Add($"{state}: Liste nur {list.Bounds.Width:F0}");
                }

                if (tab == StockTab.Places)
                {
                    var (name, kind) = (inputs[0], inputs[1]);
                    var apart = LeftOf(window, kind) >= RightOf(window, name) - 0.5 || TopOf(window, kind) >= BottomOf(window, name) - 0.5;
                    if (!apart || name.Bounds.Width < 180)
                    {
                        problems.Add($"{state}: Name {name.Bounds.Width:F0} breit ab {LeftOf(window, name):F0}, Art ab {LeftOf(window, kind):F0}");
                    }

                    // And ist eine Mindestmenge ganz bedienbar: Material breit genug, „Entfernen“ in der Karte oder in einer seitwärts rollenden Tabelle (Handtest T-212)
                    stock.PlacesAdmin.AddMinimumCommand.Execute(null);
                    await Pump(Settling);
                    var row = Named<ItemsControl>(window, "MinimumList").GetVisualDescendants().OfType<Grid>().Last(g => g.ColumnDefinitions.Count == 4);
                    var material = row.GetVisualDescendants().OfType<ComboBox>().First();
                    var remove = row.GetVisualDescendants().OfType<Button>().Last();
                    var table = remove.FindAncestorOfType<ScrollViewer>()!;
                    var reachable = RightOf(window, remove) <= RightOf(window, card) + 0.5
                        || table.HorizontalScrollBarVisibility != Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled && table.Extent.Width >= row.Bounds.Width - 0.5;
                    if (material.Bounds.Width < 160 - 0.5 || !reachable)
                    {
                        problems.Add($"{state}: Mindestmenge mit Material {material.Bounds.Width:F0} breit, „Entfernen“ bis {RightOf(window, remove):F0}, Karte bis {RightOf(window, card):F0}");
                    }
                }
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
        return shell.AdminPage;
    }, StockApi());
}
