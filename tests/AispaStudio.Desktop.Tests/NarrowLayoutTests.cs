using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia.Controls;
using Avalonia.VisualTree;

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
    public async Task Lager_Detail_ersetzt_im_Mindestfenster_bei_Sehr_gross_die_Seite_und_Zurueck_fuehrt_dorthin_wo_man_war()
    {
        try
        {
            await Render("hell", "lager-detail-ersetzt", async (window, main) =>
            {
                var (shell, stock) = await OpenStock(window, main);
                await SetMinimumWindow(window, shell);
                ChooseTextSize(main, TextSize.ExtraLarge);
                await Pump(Settling);
                await Pump(Settling);
                var scroll = Named<ScrollViewer>(window, "StockScroll");
                var panel = Named<SidePanel>(window, "StockDetailPanel");
                Button Back(SidePanel of) => of.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PanelBackButton");

                // Ein Material weit unten: das Detail steht statt der ganzen Lagerseite da, der Fuß mit „Buchen | Ändern“ bleibt im Bild
                var target = stock.Overview.Rows.Last(r => r.HasShortfall);
                stock.Overview.Select(target.ItemId);
                await Pump(Settling);
                SaveShot(window, "t303-detail-ersetzt-sehr-gross-1100", "hell");
                Assert.False(scroll.IsEffectivelyVisible);
                Assert.Equal(panel.FindAncestorOfType<SidePanelHost>()!.Bounds.Width, panel.Bounds.Width, 0.5);
                var book = Named<Button>(window, "DetailBookButton");
                var change = Named<Button>(window, "DetailChangeButton");
                Assert.Equal(TopOf(window, book), TopOf(window, change), 0.5);
                Assert.True(RightOf(window, book) <= LeftOf(window, change) && BottomOf(window, book) <= window.Bounds.Height - 60 + 0.5, $"Fuß bis {BottomOf(window, book):F0}");

                // „Zurück“: die Seite ist wieder da, der Fokus steht auf der Zeile, und sie ist zu sehen
                ClickCenter(window, Back(panel));
                await Pump(Settling);
                await Pump(Settling);
                Assert.True(scroll.IsEffectivelyVisible);
                Assert.False(panel.IsEffectivelyVisible);
                var list = Named<ListBox>(window, "StockList");
                var row = (ListBoxItem)list.ContainerFromItem(list.SelectedItem!)!;
                Assert.Same(row, Focused(window));
                Assert.True(TopOf(window, row) >= TopOf(window, scroll) - 0.5 && BottomOf(window, row) <= BottomOf(window, scroll) + 0.5, $"Zeile bei {TopOf(window, row):F0}");

                // Buchen aus „Zu tun“: „Zurück“ führt wieder nach „Zu tun“, der Fokus auf den Auslöser
                stock.SetTab(StockTab.Overview);
                scroll.Offset = default;
                await Pump(Settling);
                await ClickScrolled(window, "BookMovementButton");
                var booking = Named<SidePanel>(window, "StockBookingPanel");
                SaveShot(window, "t303-buchen-ersetzt-sehr-gross-1100", "hell");
                Assert.False(scroll.IsEffectivelyVisible);
                ClickCenter(window, Back(booking));
                await Pump(Settling);
                Assert.False(booking.IsEffectivelyVisible);
                Assert.Equal(StockTab.Overview, stock.Tab);
                Assert.Same(Named<Button>(window, "BookMovementButton"), Focused(window));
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

    /// <summary>T-320 (M3): Der Stern steht hinter dem letzten Wort der letzten Zeile, auch nach einem Umbruch, nicht am rechten Rand der Spalte.</summary>
    [Fact]
    public Task Feldstern_steht_nach_dem_Umbruch_hinter_dem_letzten_Wort() => InWindow("hell", () => new StackPanel
    {
        Width = 160,
        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
        Children = { new FormField { Label = "Betriebskosten pro Monat gesamt", IsRequired = true, Content = new TextBox() } },
    }, 400, 300, window =>
    {
        var label = window.GetVisualDescendants().OfType<TextBlock>().First(t => t.Name == "PART_Label");
        var star = window.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == "*");
        var lines = label.TextLayout.TextLines;
        Assert.True(lines.Count > 1, "Beschriftung bricht nicht um");
        Assert.InRange(star.Bounds.X, lines[^1].Width + 3 - 1, lines[^1].Width + 3 + 1);
        Assert.InRange(star.Bounds.Y, (lines.Count - 1) * label.LineHeight - 1, (lines.Count - 1) * label.LineHeight + 1);
        return Task.CompletedTask;
    });

    /// <summary>T-320 (M3): Ohne <c>Size</c> bleibt das Eingabeelement, wie es ist; eine Klasse setzt die Höchstbreite nur am Eingabeelement, linksbündig.</summary>
    [Fact]
    public Task Feldklasse_wirkt_nur_mit_Size_und_nur_am_Eingabeelement() => Session.Dispatch(() =>
    {
        var plain = new TextBox();
        _ = new FormField { Label = "Name", Content = plain };
        Assert.True(double.IsPositiveInfinity(plain.MaxWidth));
        Assert.Equal(Avalonia.Layout.HorizontalAlignment.Stretch, plain.HorizontalAlignment);

        var zip = new TextBox();
        var sized = new FormField { Label = "PLZ", Size = FieldSize.Zip, Content = zip };
        Assert.Equal(96, zip.MaxWidth);
        Assert.Equal(Avalonia.Layout.HorizontalAlignment.Left, zip.HorizontalAlignment);
        Assert.True(double.IsPositiveInfinity(sized.MaxWidth));

        var fill = new TextBox();
        _ = new FormField { Size = FieldSize.Fill, Content = fill };
        Assert.True(double.IsPositiveInfinity(fill.MaxWidth));
        Assert.Equal(Avalonia.Layout.HorizontalAlignment.Stretch, fill.HorizontalAlignment);
        return Task.CompletedTask;
    }, CancellationToken.None);

    /// <summary>T-320 (M3): In einem Container mit <c>FormField.FillsWidth</c> (Seitenleiste, festes Raster) füllen Text und Auswahl, Kurzfelder behalten ihre Klasse.</summary>
    [Fact]
    public Task Feldklasse_Text_und_Auswahl_fuellen_in_der_Seitenleiste_Kurzfelder_nicht() => Session.Dispatch(() =>
    {
        var text = new TextBox();
        var select = new ComboBox();
        var number = new TextBox();
        var panel = new StackPanel
        {
            Children =
            {
                new FormField { Size = FieldSize.Text, Content = text },
                new FormField { Size = FieldSize.Select, Content = select },
                new FormField { Size = FieldSize.Number, Content = number },
            },
        };
        FormField.SetFillsWidth(panel, true);
        var window = new Window { Content = panel };
        window.Show();

        Assert.True(double.IsPositiveInfinity(text.MaxWidth));
        Assert.True(double.IsPositiveInfinity(select.MaxWidth));
        Assert.Equal(120, number.MaxWidth);

        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);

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
