using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Views;
using Avalonia.Controls;
using Avalonia.VisualTree;
using static AispaStudio.Desktop.Tests.StockSample;

namespace AispaStudio.Desktop.Tests;

/// <summary>Paket 6 Teil A, Kriterium K1: Nichts wird bei schmaler Fläche abgeschnitten (masken.md R16); Teil der Ansichtstests, weil sie deren Hilfen nutzen.</summary>
public sealed partial class ViewTests
{
    private static readonly int[] ReceiptWidths = [1100, 1160, 1200, 1240, 1280, 1340, 1400, 1440];

    private static StubApi VoucherReceiptStub()
    {
        var receipt = SpaSample.Receipt();
        return Api().On($"POST /api/pos/bills/{SpaSample.BillId}/checkout", receipt);
    }

    [Fact]
    public Task Beleg_nach_dem_Bezahlen_zeigt_Betraege_und_Gutscheincode_in_jeder_Fensterbreite_ganz() => Render("hell", "kassa-beleg-schmal", async (window, main) =>
    {
        var pos = await PayLargeBill(window, main);
        var bad = new List<string>();
        foreach (var width in ReceiptWidths)
        {
            await SetWindowSize(window, width, 680);

            var paper = Named<Border>(PosPage(window).GetVisualDescendants().OfType<ReceiptPaper>().First(), "PaperCard");
            var card = InWindow(window, paper);
            var texts = paper.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && !string.IsNullOrEmpty(t.Text)).ToList();
            Assert.Contains(texts, t => t.Text!.Contains("GS-7K3M-Q9", StringComparison.Ordinal));
            var column = paper.GetVisualAncestors().OfType<ScrollViewer>().First().Viewport.Width;
            if (card.Width < Math.Min(420, column) - 1)
            {
                bad.Add($"{width}: Beleg nur {card.Width} breit, die Spalte hat {column}");
            }

            if (paper.Bounds.X != 0)
            {
                bad.Add($"{width}: Beleg steht nicht links ({paper.Bounds.X})");
            }

            foreach (var text in texts)
            {
                var rect = InWindow(window, text);
                if (rect.Right > card.Right - 16 + 0.5 || text.TextLayout.TextLines.Any(line => line.HasCollapsed))
                {
                    bad.Add($"{width}: „{text.Text}“ bis {rect.Right}, Beleg endet bei {card.Right}");
                }
            }
        }

        Assert.Empty(bad);
        return pos;
    }, VoucherReceiptStub());

    [Fact]
    public Task Lager_Bestand_laesst_der_Materialspalte_mit_Detailleiste_bei_1280_Breite_Platz() => Render("hell", "lager-detail-1280", async (window, main) =>
    {
        var (shell, stock) = await OpenStock(window, main);
        await SetHeaderWidth(window, shell, 1280, companion: false);
        stock.Overview.Select(OilId);
        await Pump(Settling);

        var material = Named<ListBox>(window, "StockList").GetVisualDescendants().OfType<ListBoxItem>().First()
            .GetVisualDescendants().OfType<Grid>().First(g => g.ColumnDefinitions.Count == 5).ColumnDefinitions[1].ActualWidth;
        Assert.True(material >= 160, $"Materialspalte {material}");
        Assert.True(Named<SidePanel>(window, "StockDetailPanel").IsEffectivelyVisible);
        return shell.AdminPage;
    }, LongStockApi());

    /// <summary>Paket 6 Teil C, H1/V6: Eine lange Feldbeschriftung bricht in der Spalte um, statt am Rand abgeschnitten zu werden.</summary>
    [Fact]
    public Task Feldbeschriftung_bricht_in_einer_schmalen_Spalte_um_statt_abgeschnitten_zu_werden() => InWindow("hell", () => new StackPanel
    {
        Width = 120,
        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
        Children = { new FormField { Label = "Betriebskosten pro Monat gesamt", IsRequired = true, Content = new TextBox() } },
    }, 400, 300, window =>
    {
        var label = window.GetVisualDescendants().OfType<TextBlock>().First(t => t.Name == "PART_Label");
        var star = window.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == "*");
        Assert.True(label.Bounds.Width <= 120 + 0.5, $"Beschriftung {label.Bounds.Width:0} breit in 120");
        Assert.True(star.Bounds.Right <= 120 + 0.5, $"Stern endet bei {star.Bounds.Right:0} in 120");
        Assert.True(label.TextLayout.TextLines.Count > 1, "Beschriftung bricht nicht um");
        return Task.CompletedTask;
    });

    /// <summary>Paket 6 Teil C, A5: Die Zeilen der Terminliste im Assistenten brechen um, statt mit Auslassungspunkten zu enden.</summary>
    [Fact]
    public Task Assistent_Terminliste_bricht_lange_Zeilen_um_statt_sie_zu_kuerzen() => Render("hell", "ki-antwort-liste-umbruch", async (window, main) =>
    {
        var (shell, panel) = await CompanionOpen(window, main);
        await AskByKeyboard(window, "Termine morgen?");

        var texts = Named<ItemsControl>(panel, "AnswerRows").GetVisualDescendants().OfType<TextBlock>()
            .Where(t => t.IsEffectivelyVisible && t.Text is { Length: > 0 } && t.Text.StartsWith(LongTreatment, StringComparison.Ordinal)).ToList();
        var detail = Assert.Single(texts);
        Assert.DoesNotContain(detail.TextLayout.TextLines, line => line.HasCollapsed);
        Assert.True(detail.TextLayout.TextLines.Count > 1, "lange Zeile bricht nicht um");
        return shell.Companion;
    }, ListApi());
}
