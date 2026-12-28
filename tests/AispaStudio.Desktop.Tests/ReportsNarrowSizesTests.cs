using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Paket 6 Teil B, Kriterium K1: Berichte schneiden bei größerer Schrift und schmalem Fenster nichts ab (masken.md R16); Teil der Ansichtstests, weil sie deren Hilfen nutzen.</summary>
public sealed partial class ViewTests
{
    /// <summary>Zeilen eines Textes, die mitten im Wort enden.</summary>
    private static IEnumerable<string> WordBreaks(TextBlock text)
    {
        var lines = text.TextLayout.TextLines;
        foreach (var line in lines.Take(lines.Count - 1))
        {
            var end = line.FirstTextSourceIndex + line.Length;
            if (end <= text.Text!.Length && !char.IsWhiteSpace(text.Text[end - 1]) && !char.IsWhiteSpace(text.Text[end]) && text.Text[end - 1] != '-')
            {
                yield return text.Text[..end];
            }
        }
    }

    [Fact]
    public Task Berichte_Kacheln_brechen_bei_Gross_an_Wortgrenzen_um_und_bleiben_im_Fenster() => Render("hell", "berichte-kacheln-gross", async (window, main) =>
    {
        var (shell, _) = await OpenReports(window, main, ReportsViewModel.ManagementTab);
        ChooseTextSize(main, TextSize.Large);
        await Pump(Settling);

        await SetWindowSize(window, 1100, 680);
        var tiles = Named<ItemsControl>(window, "ManagementLeadTiles").GetVisualDescendants().OfType<StatTile>().Where(t => t.IsEffectivelyVisible).ToList();
        Assert.Equal(5, tiles.Count);
        var bad = new List<string>();
        foreach (var tile in tiles)
        {
            var rect = InWindow(window, tile);
            if (rect.Right > window.Bounds.Width + 0.5)
            {
                bad.Add($"„{tile.Label}“ endet bei {rect.Right}, Fenster bei {window.Bounds.Width}");
            }

            bad.AddRange(tile.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && !string.IsNullOrEmpty(t.Text))
                .SelectMany(WordBreaks).Select(part => $"Wortbruch in „{part}“"));
        }

        Assert.Empty(bad);
        return shell.AdminPage;
    }, DashboardApi());

    [Fact]
    public Task Berichte_Kacheln_haben_in_jeder_Schriftstufe_Platz_fuer_das_laengste_Wort_ihrer_Beschriftung() => WithExtraLargeText(() => Render("hell", "berichte-kacheln-wortbreite", async (window, main) =>
    {
        // Handtest T-184 (21.12.2026): maximiert bei „Normal“ brach „Umsatz je Behandlungsstunde“ in der 160 breiten Kachel mitten im Wort um („…stund / e“)
        var (shell, reports) = await OpenReports(window, main, ReportsViewModel.ManagementTab);
        reports.Management.SelectedSection = ReportArea.Revenue;
        var bad = new List<string>();
        foreach (var size in new[] { TextSize.Normal, TextSize.Large, TextSize.ExtraLarge })
        {
            ChooseTextSize(main, size);
            await Pump(Settling);
            var minWidth = TypeScale.For(size)["TileMinWidth"];
            var tiles = window.GetVisualDescendants().OfType<StatTile>().Where(t => t.IsEffectivelyVisible).ToList();
            Assert.Contains(tiles, t => t.Label == "Umsatz je Behandlungsstunde");
            foreach (var tile in tiles)
            {
                var label = tile.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "StatTileLabel");
                var chrome = tile.Bounds.Width - label.Bounds.Width;
                var typeface = new Avalonia.Media.Typeface(label.FontFamily, label.FontStyle, label.FontWeight);
                foreach (var word in tile.Label!.Split(' '))
                {
                    var width = new Avalonia.Media.TextFormatting.TextLayout(word, typeface, label.FontSize, null).WidthIncludingTrailingWhitespace;
                    if (width + chrome > minWidth)
                    {
                        bad.Add($"{size}: „{word}“ braucht {width + chrome:F0}, Mindestbreite {minWidth:F0}");
                    }
                }
            }
        }

        Assert.True(bad.Count == 0, string.Join("; ", bad));
        return shell.AdminPage;
    }, DashboardApi()));

    [Fact]
    public Task Berichte_Leitkennzahlen_fuellen_bei_breitem_Fenster_die_ganze_Zeile() => Render("hell", "berichte-kacheln-breit", async (window, main) =>
    {
        var (shell, _) = await OpenReports(window, main, ReportsViewModel.ManagementTab);
        await SetWindowSize(window, 1920, 900);
        await Pump(Settling);

        var grid = Named<ItemsControl>(window, "ManagementLeadTiles").GetVisualDescendants().OfType<TileGrid>().Single();
        var tiles = grid.GetVisualChildren().OfType<Control>().Where(c => c.IsVisible).ToList();
        Assert.Equal(5, tiles.Count);
        var panel = InWindow(window, grid);
        Assert.True(Math.Abs(InWindow(window, tiles[^1]).Right - panel.Right) <= 1, $"Letzte Kachel endet bei {InWindow(window, tiles[^1]).Right}, Raster bei {panel.Right}");
        return shell.AdminPage;
    }, DashboardApi());

    [Fact]
    public Task Berichte_Kopf_zeigt_Hinweise_und_alle_Reiter_bei_Sehr_gross_im_Mindestfenster_ganz() => Render("hell", "berichte-kopf-sehr-gross", async (window, main) =>
    {
        var (shell, _) = await OpenReports(window, main, ReportsViewModel.ManagementTab);
        ChooseTextSize(main, TextSize.ExtraLarge);
        await SetWindowSize(window, 1100, 680);
        await Pump(Settling);

        var scroll = InWindow(window, Named<ScrollViewer>(window, "FormScroll"));
        var bad = new List<string>();
        var sections = InWindow(window, Named<Border>(window, "ManagementSections"));
        if (sections.Right > scroll.Right + 0.5)
        {
            bad.Add($"Reiter enden bei {sections.Right}, Bereich bei {scroll.Right}");
        }

        var hints = Named<Grid>(window, "ManagementHeader").GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && t.Classes.Contains("muted")).ToList();
        Assert.NotEmpty(hints);
        bad.AddRange(hints.Where(t => InWindow(window, t).Right > scroll.Right + 0.5).Select(t => $"„{t.Text}“ endet bei {InWindow(window, t).Right}, Bereich bei {scroll.Right}"));

        Assert.Empty(bad);
        return shell.AdminPage;
    }, ReportsApi());
}
