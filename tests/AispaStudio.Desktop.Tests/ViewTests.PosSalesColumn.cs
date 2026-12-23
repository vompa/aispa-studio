using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.ViewModels.Pos;
using AispaStudio.Desktop.Views;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Kassa mit einklappbarem Panel „Artikel und Gutscheine“ (Slice 129, Ä310), seit Slice 137 rechts neben der Rechnung und zu Beginn zugeklappt (Ä345). Alle Fälle als Inhaberin (<c>Owner()</c> der Bildtests).</summary>
public sealed partial class ViewTests
{
    private static async Task<(PosView Page, ShellViewModel Shell)> OpenCheckoutAt1280(Window window, MainViewModel main, bool salesOpen = false, double width = 1280)
    {
        await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        shell.Pos.IsSalesColumnOpen = salesOpen;
        await shell.CheckoutAsync(SpaSample.Paying);
        window.Width = width;
        await Pump(Settling);
        return (window.GetVisualDescendants().OfType<PosView>().First(), shell);
    }

    private static double Width(Control page, string name) => Named<Control>(page, name).Bounds.Width;

    /// <summary>Die sichtbaren Reiter der Spalte stehen in einer Zeile und der Text passt in den Knopf (Innenabstand 12 links und rechts).</summary>
    private static void AssertTabsFit(Control page, string where)
    {
        foreach (var name in new[] { "ArticlesTab", "VouchersTab" })
        {
            var tab = Named<TabButton>(page, name);
            var text = tab.GetVisualDescendants().OfType<TextBlock>().Single(t => t.IsEffectivelyVisible);
            Assert.Single(text.TextLayout.TextLines);
            var room = tab.Bounds.Width - tab.Padding.Left - tab.Padding.Right;
            Assert.True(text.TextLayout.WidthIncludingTrailingWhitespace <= room + 0.5, $"{where}: „{text.Text}“ ist {text.TextLayout.WidthIncludingTrailingWhitespace:0} breit, der Reiter bietet {room:0}");
        }
    }

    /// <summary>Kopf der Rechnung: kein Text gekürzt, alles liegt im Kopf, die Seite rollt nicht waagrecht.</summary>
    private static void AssertBillHeaderWhole(Control page, string where)
    {
        var header = Named<WrapPanel>(page, "BillHeader");
        var texts = header.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && !string.IsNullOrWhiteSpace(t.Text)).ToList();
        Assert.Contains(texts, t => t.Text == SpaSample.Paying.CustomerName);
        Assert.All(texts, t => Assert.DoesNotContain(t.TextLayout.TextLines, line => line.HasCollapsed));
        var scroll = Named<ScrollViewer>(page, "PageScroll");
        Assert.True(scroll.Extent.Width <= scroll.Viewport.Width + 0.5, $"{where}: Seite {scroll.Extent.Width} breit, sichtbar {scroll.Viewport.Width}");
    }

    private static BillDto BillWithArticle(Guid articleId, string name, decimal unitPrice, int quantity)
    {
        var bill = SpaSample.Bill();
        List<BillLineDto> lines = [bill.Lines[0], bill.Lines[1] with { ArticleId = articleId, Description = name, UnitPrice = unitPrice, Quantity = quantity, Amount = unitPrice * quantity }];
        var total = lines.Sum(l => l.Amount);
        return bill with { Lines = lines, Total = total, Open = total };
    }

    private static Guid ShopArticleId(string name) => new(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(name))[..16]);

    private static double Left(Window window, Control control) => control.TranslatePoint(new Point(0, 0), window)!.Value.X;

    [Fact]
    public Task Kassieren_zeigt_links_die_Liste_daneben_Rechnung_Artikel_und_Gutscheine_und_Bezahlen() => Render("hell", "kassa-spalten", async (window, main) =>
    {
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
        shell.Pos.OpenBills.Add(SpaSample.Bill());
        await Pump(Settling);

        var today = Named<Control>(page, "TodayColumn");
        var bill = Named<Control>(page, "BillColumn");
        var sales = Named<Control>(page, "SalesColumn");
        var pay = Named<Control>(page, "PayColumn");
        Assert.True(Left(window, today) < Left(window, bill));
        Assert.True(Left(window, bill) < Left(window, sales));
        Assert.True(Left(window, sales) < Left(window, pay));

        bool In(Control column, Func<Control, bool> match) => column.GetVisualDescendants().OfType<Control>().Any(c => c.IsEffectivelyVisible && match(c));
        bool Text(Control column, string text) => In(column, c => c is TextBlock { Text: { } t } && t == text);
        Assert.True(In(sales, c => c is Button { DataContext: PosArticleRow }));
        Assert.False(Text(sales, UiText.T("pos.view.textBlock26.text")));
        shell.Pos.ArticlePanel.SelectedTab = PosArticleTab.Vouchers;
        await Pump(Settling);
        Assert.True(Text(sales, UiText.T("pos.view.textBlock26.text")));
        Assert.True(In(sales, c => c is Button { Content: string label } && label == UiText.T("pos.view.button7.content")));
        Assert.True(In(sales, c => c is Button { Content: string label } && label == UiText.T("pos.view.button8.content")));
        Assert.False(In(sales, c => c.Name == "PosScanField"));
        Assert.True(In(today, c => c.Name == "PosScanField"));
        Assert.True(Text(today, "Heute abzurechnen"));
        Assert.True(Text(today, UiText.T("pos.view.textBlock16.text")));
        Assert.False(In(today, c => c is Button { DataContext: ArticleDto }));
        Assert.False(In(today, c => c is Button { Content: string label } && label == UiText.T("pos.view.button8.content")));
        return shell.Pos;
    });

    [Fact]
    public Task Bei_1280_px_bleiben_Rechnung_und_Bezahlen_voll_nutzbar_und_Liste_und_Panel_rollen_fuer_sich() => Render("hell", "kassa-spalten-1280", async (window, main) =>
    {
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true);

        Assert.True(Width(page, "BillColumn") >= 310, $"Rechnung {Width(page, "BillColumn")}, Seite {page.Bounds.Width}, Liste {Width(page, "TodayColumn")}, Panel {Width(page, "SalesColumn")}");
        Assert.InRange(Width(page, "PayColumn"), 339, 341);
        Assert.True(Width(page, "TodayColumn") >= 380, $"Liste {Width(page, "TodayColumn")}");
        var salesScroll = Named<ScrollViewer>(page, "SalesScroll");
        var todayScroll = Named<ScrollViewer>(page, "TodayScroll");
        Assert.False(salesScroll.IsVisualAncestorOf(todayScroll) || todayScroll.IsVisualAncestorOf(salesScroll));
        Assert.Equal(ScrollBarVisibility.Disabled, salesScroll.HorizontalScrollBarVisibility);
        Assert.Equal(ScrollBarVisibility.Disabled, todayScroll.HorizontalScrollBarVisibility);
        Assert.True(Left(window, Named<Control>(page, "PayColumn")) + Width(page, "PayColumn") <= window.Width);
        // Rechnung und Panel behalten ihre Höhe, auch wenn Bezahlen unter ihnen steht.
        Assert.True(Named<Control>(page, "BillColumn").Bounds.Height >= 200, $"Rechnung {Named<Control>(page, "BillColumn").Bounds.Height} px hoch");
        Assert.True(Named<Control>(page, "SalesColumn").Bounds.Height >= 200, $"Panel {Named<Control>(page, "SalesColumn").Bounds.Height} px hoch");
        return shell.Pos;
    });

    [Fact]
    public Task Rechnungskopf_zeigt_den_Gast_ganz_und_Bezahlen_steht_ab_1350_px_Seitenbreite_neben_der_Rechnung() => Render("hell", "kassa-rechnung-1350", async (window, main) =>
    {
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
        window.Height = 1080;
        var pay = Named<Control>(page, "PayColumn");
        var sales = Named<Control>(page, "SalesColumn");
        var frame = window.Bounds.Width - Width(page, "PageHost");

        // Breite der Seite, der Spalte und ob Bezahlen neben der Spalte steht; jede Grenze mit dem Pixel darunter.
        foreach (var (width, column, beside) in new[] { (1640, 400, true), (1639, 232, true), (1349, 380, false), (1350, 232, true) })
        {
            window.Width = width + frame;
            await Pump(Settling);
            Assert.Equal(column, sales.Bounds.Width, 1);
            Assert.Equal(beside, Left(window, pay) > Left(window, sales));
            AssertBillHeaderWhole(page, $"{width}");
            AssertTabsFit(page, $"{width}");
            AssertArticleLineReadable(page, shell.Pos.Lines[1], $"{width}");
        }

        // Schmale Spalte: Zeichen und Preis stehen unter dem Namen, der die ganze Breite hat (sonst bräche „Massageöl“ mitten im Wort).
        var names = sales.GetVisualDescendants().OfType<HighlightedText>().Where(t => t.IsEffectivelyVisible).ToList();
        Assert.NotEmpty(names);
        Assert.All(names, n => Assert.True(((Control)n.GetVisualParent()!).Bounds.Width >= 150, $"„{((PosArticleRow)n.DataContext!).Name}“ hat nur {((Control)n.GetVisualParent()!).Bounds.Width:0} px"));
        return shell.Pos;
    }, Api().On("POST /api/pos/bills", BillWithArticle(SpaSample.Articles[0].Id, SpaSample.Articles[0].Name, 24.90m, 2)));

    /// <summary>Artikelzeile der Rechnung: der Name behält mindestens 100 px (so viel wie jede andere Zeile in der schmalsten Rechnung) und die Knöpfe bleiben in der Zeile.</summary>
    private static void AssertArticleLineReadable(Control page, BillLineItem line, string where)
    {
        var row = RowOf(page, line);
        var name = row.GetVisualDescendants().OfType<TextBlock>().Single(t => t.IsEffectivelyVisible && t.Text == line.Description);
        var room = ((Control)name.GetVisualParent()!).Bounds.Width;
        var tax = row.GetVisualDescendants().OfType<TextBlock>().Single(t => t.IsEffectivelyVisible && t.Text == line.Tax);
        Assert.True(tax.TextLayout.WidthIncludingTrailingWhitespace <= room + 0.5, $"{where}: „{tax.Text}“ ist abgeschnitten");
        Assert.True(room >= 100, $"{where}: der Name hat nur {room:0} px, die Zeile {row.Bounds.Width:0}");
        Assert.All(row.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible), b =>
            Assert.True(b.TranslatePoint(new Point(b.Bounds.Width, 0), row)!.Value.X <= row.Bounds.Width + 0.5, $"{where}: {b.Name} ragt aus der Zeile"));
    }

    [Fact]
    public Task Klick_auf_den_Kopf_klappt_das_Panel_ein_und_die_Rechnung_wird_breiter() => Render("hell", "kassa-spalte-zu", async (window, main) =>
    {
        // Bei 1920 px bleibt Bezahlen in beiden Zuständen neben der Rechnung; unter 1350 px Seitenbreite rückt es mit offenem Panel unter die Rechnung (eigener Test).
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
        var header = Named<AccordionHeader>(page, "SalesColumnHeader");
        var billBefore = Width(page, "BillColumn");
        var listBefore = Width(page, "TodayColumn");
        var salesBefore = Width(page, "SalesColumn");
        Assert.True(header.IsChecked);
        // Der Titel steht ganz da, nicht mit „…“ gekürzt.
        Assert.DoesNotContain(Named<TextBlock>(page, "SalesColumnTitle").TextLayout.TextLines, line => line.HasCollapsed);
        Assert.True(Width(page, "SalesColumn") > 200);

        ClickCenter(window, header);
        await Pump(Settling);

        Assert.False(shell.Pos.IsSalesColumnOpen);
        Assert.False(header.IsChecked);
        Assert.InRange(Width(page, "SalesColumn"), 30, 60);
        Assert.DoesNotContain(page.GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible && b.DataContext is PosArticleRow);
        Assert.True(header.IsEffectivelyVisible);
        // Den frei gewordenen Platz teilen Rechnung und Liste (Anteile 3* und 2*, Slice 137); die Rechnung wird deutlich breiter.
        Assert.True(Width(page, "BillColumn") >= billBefore + 100, $"{billBefore} -> {Width(page, "BillColumn")}");
        Assert.Equal(billBefore + listBefore + salesBefore - Width(page, "SalesColumn"), Width(page, "BillColumn") + Width(page, "TodayColumn"), 1);

        ClickCenter(window, header);
        await Pump(Settling);

        Assert.True(shell.Pos.IsSalesColumnOpen);
        Assert.True(Width(page, "SalesColumn") > 200);
        Assert.Equal(billBefore, Width(page, "BillColumn"), 1);

        // Das Bild für das Handbuch zeigt die eingeklappte Leiste.
        ClickCenter(window, header);
        await Pump(Settling);
        Assert.False(shell.Pos.IsSalesColumnOpen);
        return shell.Pos;
    });

    [Fact]
    public Task Aufgeklappt_bleibt_das_Panel_nach_neuem_Start_aufgeklappt() => Render("hell", "kassa-spalte-auf-neustart", async (window, main) =>
    {
        var store = new MemorySettingsStore();
        var first = new PosViewModel(new StubApi().Client(), new SampleTime(), store) { IsSalesColumnOpen = true };
        Assert.True(store.Load().PosSalesPanelOpen);

        var restarted = new PosViewModel(new StubApi().Client(), new SampleTime(), store);
        var other = new Window { Width = 1280, Height = 800, Content = new PosView { DataContext = restarted } };
        other.Show();
        await Pump(Settling);
        var page = other.GetVisualDescendants().OfType<PosView>().First();

        Assert.True(restarted.IsSalesColumnOpen);
        Assert.True(Named<AccordionHeader>(page, "SalesColumnHeader").IsChecked);
        Assert.True(Width(page, "SalesColumn") > 200);
        other.Close();
        return first;
    });

    [Fact]
    public Task Leertaste_auf_dem_Kopf_klappt_ein_und_der_Peer_meldet_eingeklappt() => Render("hell", "kassa-spalte-taste", async (window, main) =>
    {
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true);
        var header = Named<AccordionHeader>(page, "SalesColumnHeader");
        Assert.Equal("Artikel und Gutscheine", ControlAutomationPeer.CreatePeerForElement(header).GetName());
        Assert.Equal(ExpandCollapseState.Expanded, StateOf(header));

        header.Focus(NavigationMethod.Tab);
        await Pump();
        Press(window, PhysicalKey.Space);
        await Pump(Settling);

        Assert.False(shell.Pos.IsSalesColumnOpen);
        Assert.Equal(ExpandCollapseState.Collapsed, StateOf(header));
        Assert.Equal("Artikel und Gutscheine", ControlAutomationPeer.CreatePeerForElement(header).GetName());
        Assert.Same(header, Focused(window));

        Press(window, PhysicalKey.Space);
        await Pump(Settling);

        Assert.True(shell.Pos.IsSalesColumnOpen);
        Assert.Equal(ExpandCollapseState.Expanded, StateOf(header));
        Assert.Same(header, Focused(window));
        return shell.Pos;
    });

    /// <summary>Befund B6: Artikelkacheln brachen mitten im Wort („Gesichtscr eme“), „Wertgutschein ver…“ war gekürzt.</summary>
    [Fact]
    public Task Given_Panel_offen_When_Artikel_stehen_Then_je_Name_eine_Zeile_in_einer_Spalte_und_kein_Text_gekuerzt() => Render("hell", "kassa-artikel-zeilen", async (window, main) =>
    {
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true);
        var sales = Named<Control>(page, "SalesColumn");

        var tiles = sales.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible && b.DataContext is PosArticleRow).ToList();
        Assert.Equal(SpaSample.Articles.Count, tiles.Count);
        Assert.Single(tiles.Select(t => Math.Round(Left(window, t))).Distinct());
        foreach (var tile in tiles)
        {
            var name = tile.GetVisualDescendants().OfType<HighlightedText>().Single();
            Assert.True(name.TextLayout.TextLines.Count == 1, $"„{((PosArticleRow)tile.DataContext!).Name}“ steht in {name.TextLayout.TextLines.Count} Zeilen");
        }

        // Kein sichtbarer Text der Spalte ist mit „…“ gekürzt, auch nicht der Knopf „Wertgutschein verkaufen“ im zweiten Reiter.
        shell.Pos.ArticlePanel.SelectedTab = PosArticleTab.Vouchers;
        await Pump(Settling);
        var texts = sales.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && !string.IsNullOrWhiteSpace(t.Text)).ToList();
        Assert.Contains(texts, t => t.Text == UiText.T("pos.view.textBlock26.text"));
        Assert.All(texts, t => Assert.DoesNotContain(t.TextLayout.TextLines, line => line.HasCollapsed));
        return shell.Pos;
    });

    [Fact]
    public Task Artikel_und_Gutscheine_ist_beim_ersten_Start_zugeklappt() => Render("hell", "kassa-spalte-start", async (window, main) =>
    {
        await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        await shell.CheckoutAsync(SpaSample.Paying);
        window.Width = 1280;
        await Pump(Settling);
        var page = window.GetVisualDescendants().OfType<PosView>().First();

        Assert.False(shell.Pos.IsSalesColumnOpen);
        Assert.False(Named<AccordionHeader>(page, "SalesColumnHeader").IsChecked);
        Assert.InRange(Width(page, "SalesColumn"), 30, 60);
        Assert.DoesNotContain(page.GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible && b.DataContext is PosArticleRow);
        return shell.Pos;
    });

    [Fact]
    public Task Fokusreihenfolge_Kassa_Suchfeld_zuerst_der_Kopf_des_Panels_vor_den_Kacheln_und_vor_Bezahlen() => Render("hell", "fokus-kassa-spalte", async (window, main) =>
    {
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
        Named<TextBox>(page, "PosScanField").Focus(NavigationMethod.Tab);
        await Pump();

        var order = await TabOrder(window, page);
        WriteFocusOrder("kassa-spalte", order);
        var all = string.Join(" | ", order);

        Assert.StartsWith(UiText.T("pos.view.posScanField.automationName"), order[0], StringComparison.Ordinal);
        var header = order.IndexOf("Artikel und Gutscheine (Button)");
        Assert.True(header > 0, all);
        // Nach dem Kopf kommen die Reiter, dann das Suchfeld der Spalte, dann die Artikel.
        Assert.Contains(UiText.T("pos.articlePanel.tabArticles"), order[header + 1], StringComparison.Ordinal);
        var search = order.FindIndex(o => o.StartsWith(UiText.T("pos.articlePanel.searchName"), StringComparison.Ordinal));
        Assert.True(search > header, all);
        Assert.Contains(shell.Pos.ArticlePanel.ArticleRows[0].Name, order[search + 1], StringComparison.Ordinal);
        // Die Liste ist ein einziger Tab-Stopp (Pfeiltasten wählen die Zeilen), nicht je Artikel einer.
        Assert.Single(order, o => shell.Pos.ArticlePanel.ArticleRows.Any(r => o.Contains(r.Name, StringComparison.Ordinal)));
        return page;
    });

    // Warengruppe|Name|Preis|Bestand|Rang unter den häufig verkauften (wie im Mockup T-347)
    private static readonly string[] ShopStock =
    [
        "Gesicht|Gesichtscreme Hydro 50 ml|39|12|1", "Gesicht|Gesichtscreme Hydro 15 ml|14.9|9", "Gesicht|Gesichtscreme Reichhaltig 50 ml|44|6", "Gesicht|Augencreme Straffend 15 ml|36|2",
        "Gesicht|Reinigungsmilch Mild 200 ml|22.5|11", "Gesicht|Reinigungsgel Minze 150 ml|21|7", "Gesicht|Tonic Rosenwasser 200 ml|18.9|8|7", "Gesicht|Serum Hyaluron 30 ml|49|5|5",
        "Gesicht|Serum Vitamin C 30 ml|52|0", "Gesicht|Gesichtsöl Wildrose 30 ml|34|4", "Gesicht|Maske Heilerde 75 ml|19.5|10", "Gesicht|Sonnencreme Gesicht LSF 50|27|14",
        "Körper|Körperpeeling Kokos 200 g|29.5|15|2", "Körper|Körperpeeling Meersalz 200 g|28|8", "Körper|Körperpeeling Kaffee 200 g|28|1", "Körper|Körperbutter Shea 150 ml|24.5|9",
        "Körper|Körperlotion Mandel 250 ml|23|12|8", "Körper|Körperlotion Aloe 250 ml|23|6", "Körper|Duschgel Zirbe 250 ml|14.5|18", "Körper|Duschgel Lavendel 250 ml|14.5|16",
        "Körper|Badesalz Lavendel 500 g|16.9|7", "Körper|Badesalz Alpenkräuter 500 g|16.9|9", "Körper|Sonnenmilch Körper LSF 30|25|11",
        "Massageöle|Massageöl Lavendel 100 ml|24.9|13|3", "Massageöle|Massageöl Arnika 100 ml|24.9|10|6", "Massageöle|Massageöl Mandel neutral 250 ml|29|6",
        "Massageöle|Massageöl Zirbe 100 ml|26.5|3", "Massageöle|Massageöl Orange 100 ml|24.9|8", "Massageöle|Massagekerze Vanille 120 g|32|5", "Massageöle|Muskelbalsam Latschenkiefer 75 ml|17.5|12",
        "Hände und Füße|Handcreme Kamille 75 ml|12.9|20", "Hände und Füße|Handcreme Zitrone 75 ml|12.9|17", "Hände und Füße|Nagelöl Mandel 10 ml|11.5|9", "Hände und Füße|Nagellack Klar 10 ml|13|6",
        "Hände und Füße|Fußbalsam Urea 100 ml|15.9|8", "Hände und Füße|Fußbad Rosmarin 300 g|14|4",
        "Haare|Shampoo Brennnessel 250 ml|16.5|7", "Haare|Haarkur Argan 150 ml|21|5", "Haare|Haaröl Argan 50 ml|24|2", "Haare|Holzbürste Buche|29|3",
        "Düfte und Kerzen|Raumspray Zirbe 100 ml|18.5|9", "Düfte und Kerzen|Ätherisches Öl Lavendel 10 ml|9.9|14", "Düfte und Kerzen|Ätherisches Öl Orange 10 ml|8.9|11",
        "Düfte und Kerzen|Duftkerze Sandelholz|27|6", "Düfte und Kerzen|Räuchermischung Alpen 50 g|13.5|0",
        "Tee und Getränke|Kräutertee Ruhe 100 g|9.8|16", "Tee und Getränke|Kräutertee Basen 100 g|9.8|12", "Tee und Getränke|Früchtetee Beere 100 g|9.2|10",
        "Tee und Getränke|Mineralwasser 0,5 l|3.2|48|4", "Tee und Getränke|Apfelsaft Gespritzt 0,5 l|4.2|30",
        "Textil und Zubehör|Zirbenkissen|34|6", "Textil und Zubehör|Bademantel Waffelpiqué M|69|3", "Textil und Zubehör|Badeschlappen Filz|19|8", "Textil und Zubehör|Saunatuch Leinen|42|5",
    ];

    private static readonly string[] SmallStock = ["Gesichtscreme Hydro 50 ml", "Körperpeeling Kokos 200 g", "Massageöl Lavendel 100 ml", "Serum Hyaluron 30 ml", "Mineralwasser 0,5 l", "Zirbenkissen"];

    private static readonly string[] Variants = ["Geschenkset", "Reisegröße", "Vorratspackung"];

    /// <summary>Katalog mit 6, 54 oder 216 Artikeln (Namen und Gruppen wie im Mockup); die „Häufig verkauft“ folgen dem Rang.</summary>
    private static (List<PosCatalogArticleDto> Articles, List<Guid> Frequent) ShopCatalog(int count)
    {
        var parts = ShopStock.Select(l => l.Split('|')).ToList();
        var made = parts.Select((p, i) => (Rank: p.Length > 4 ? int.Parse(p[4], System.Globalization.CultureInfo.InvariantCulture) : 0, Article: new PosCatalogArticleDto(ShopArticleId(p[1]), p[1], decimal.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture),
            TaxCategory.Normal, p[0], $"40123450{i:00000}", decimal.Parse(p[3], System.Globalization.CultureInfo.InvariantCulture), 3m))).ToList();
        if (count == 6)
        {
            made = [.. made.Where(m => SmallStock.Contains(m.Article.Name))];
        }
        else if (count > 54)
        {
            made = [.. made, .. Variants.SelectMany(v => made.Take(54).Select(m => (0, m.Article with { Id = Guid.NewGuid(), Name = $"{m.Article.Name}, {v}", Barcode = null })))];
        }

        return ([.. made.Select(m => m.Article)], [.. made.Where(m => m.Rank > 0).OrderBy(m => m.Rank).Select(m => m.Article.Id)]);
    }

    private static void ShowShop(ShellViewModel shell, int count)
    {
        var (articles, frequent) = ShopCatalog(count);
        shell.Pos.ArticlePanel.Load(articles, frequent);
    }

    [Fact]
    public Task Spalte_ist_aufgeklappt_400_schmal_380_und_eingeklappt_44_breit_und_die_Seite_rollt_bei_der_Mindestbreite_nicht_waagrecht() => Render("hell", "kassa-artikel-schmal", async (window, main) =>
    {
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
        window.Height = 1080;
        ShowShop(shell, 54);
        await Pump(Settling);
        Assert.Equal(400, Width(page, "SalesColumn"), 1);
        AssertTabsFit(page, "400");

        window.Width = 1280;
        await Pump(Settling);
        Assert.Equal(380, Width(page, "SalesColumn"), 1);
        AssertTabsFit(page, "380");
        SaveShot(window, "kassa-artikel-380", "hell");

        // Mindestbreite des Fensters: nichts ragt über den Rand, die Seite rollt nicht waagrecht.
        window.Width = window.MinWidth;
        await Pump(Settling);
        var scroll = Named<ScrollViewer>(page, "PageScroll");
        Assert.True(scroll.Extent.Width <= scroll.Viewport.Width + 0.5, $"Seite {scroll.Extent.Width} breit, sichtbar {scroll.Viewport.Width}");
        Assert.True(Left(window, Named<Control>(page, "PayColumn")) + Width(page, "PayColumn") <= window.Width + 0.5);
        Assert.True(Width(page, "BillColumn") >= 300, $"Rechnung {Width(page, "BillColumn")} px breit");
        Assert.Equal(232, Width(page, "SalesColumn"), 1);
        AssertTabsFit(page, "232");
        AssertArticleLineReadable(page, shell.Pos.Lines[1], "Mindestbreite");

        shell.Pos.IsSalesColumnOpen = false;
        await Pump(Settling);
        Assert.Equal(44, Width(page, "SalesColumn"), 1);
        shell.Pos.IsSalesColumnOpen = true;
        await Pump(Settling);
        return shell.Pos;
    }, Api().On("POST /api/pos/bills", BillWithArticle(SpaSample.Articles[0].Id, SpaSample.Articles[0].Name, 24.90m, 2)));

    [Fact]
    public Task Uebersicht_mit_54_Artikeln_steht_bei_1920_x_1080_ohne_Scrollen_und_Suche_Gruppe_und_Sortimentsgroessen_zeigen_ihre_Ansicht() => Render("hell", "kassa-artikel-54", async (window, main) =>
    {
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
        window.Height = 1080;
        var panel = shell.Pos.ArticlePanel;
        ShowShop(shell, 54);
        await Pump(Settling);

        var scroll = Named<ScrollViewer>(page, "SalesScroll");
        Assert.Equal(PosArticleMode.Overview, panel.Mode);
        Assert.True(scroll.Extent.Height <= scroll.Viewport.Height + 0.5, $"Übersicht {scroll.Extent.Height} hoch, sichtbar {scroll.Viewport.Height}");
        Assert.Equal(panel.FrequentRows.Count, page.GetVisualDescendants().OfType<Button>().Count(b => b.IsEffectivelyVisible && b.DataContext is PosArticleRow));
        Assert.Equal(panel.GroupRows.Count, page.GetVisualDescendants().OfType<Button>().Count(b => b.IsEffectivelyVisible && b.DataContext is PosArticleGroupRow));

        // Der Treffer zeigt den passenden Teil des Namens halbfett.
        panel.SearchText = "oel";
        await Pump(Settling);
        Assert.Equal(PosArticleMode.Search, panel.Mode);
        var bold = page.GetVisualDescendants().OfType<HighlightedText>().Where(t => t.IsEffectivelyVisible).SelectMany(t => t.Inlines!.OfType<Avalonia.Controls.Documents.Run>()).Where(r => r.FontWeight == Avalonia.Media.FontWeight.SemiBold);
        Assert.Contains(bold, r => r.Text is "öl" or "Öl");
        SaveShot(window, "kassa-artikel-suche", "hell");

        panel.SearchText = "";
        panel.OpenGroupCommand.Execute(panel.GroupRows[0]);
        await Pump(Settling);
        Assert.Equal(PosArticleMode.Group, panel.Mode);
        SaveShot(window, "kassa-artikel-gruppe", "hell");

        // In der 232 px schmalen Spalte steht der Name der Gruppe unter „Warengruppen“ in einer Zeile (neben dem Knopf brach er Buchstabe für Buchstabe um).
        window.Width = 1350 + window.Bounds.Width - Width(page, "PageHost");
        await Pump(Settling);
        Assert.Equal(232, Width(page, "SalesColumn"), 1);
        var title = page.GetVisualDescendants().OfType<TextBlock>().Single(t => t.IsEffectivelyVisible && t.Text == panel.ListTitle);
        Assert.Single(title.TextLayout.TextLines);
        SaveShot(window, "kassa-artikel-gruppe-schmal", "hell");
        window.Width = 1920;
        await Pump(Settling);

        ShowShop(shell, 6);
        await Pump(Settling);
        Assert.Equal(PosArticleMode.Simple, panel.Mode);
        SaveShot(window, "kassa-artikel-6", "hell");

        ShowShop(shell, 216);
        await Pump(Settling);
        Assert.Equal(PosArticleMode.Overview, panel.Mode);
        SaveShot(window, "kassa-artikel-216", "hell");
        ShowShop(shell, 54);
        await Pump(Settling);
        return shell.Pos;
    });

    [Fact]
    public Task Uebersicht_mit_54_Artikeln_im_dunklen_Thema()
    {
        // Das Thema ändert nichts am Aufbau (die Höhe prüft der helle Test); der Test erzeugt nur das dunkle Bild und läuft deshalb nur im Bildlauf.
        if (!TakesPictures)
        {
            return Task.CompletedTask;
        }

        return Render("dunkel", "kassa-artikel-54", async (window, main) =>
        {
            var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
            window.Height = 1080;
            ShowShop(shell, 54);
            await Pump(Settling);
            var scroll = Named<ScrollViewer>(page, "SalesScroll");
            Assert.True(scroll.Extent.Height <= scroll.Viewport.Height + 0.5);
            return shell.Pos;
        });
    }

    [Fact]
    public Task Mengenknoepfe_sind_bei_1_und_bei_gesperrter_Zeile_gesperrt_samt_Grund_und_die_letzte_Zeile_ist_hervorgehoben() => Render("hell", "kassa-artikel-menge", async (window, main) =>
    {
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
        window.Height = 1080;
        await Pump(Settling);
        var lines = shell.Pos.Lines;
        Assert.Equal(BillLineKind.Article, lines[1].Line.Kind);

        Button Minus(int i) => ButtonOf(page, lines[i], "QuantityMinus");
        Button Plus(int i) => ButtonOf(page, lines[i], "QuantityPlus");
        // Menge 2: beide Knöpfe frei, die Termin-Zeile hat gar keine.
        Assert.True(Minus(1).IsEffectivelyEnabled && Plus(1).IsEffectivelyEnabled);
        Assert.DoesNotContain(page.GetVisualDescendants().OfType<Button>(), b => ReferenceEquals((object?)b.DataContext, lines[0]) && b.Name == "QuantityMinus" && b.IsEffectivelyVisible);

        // Gesperrte Zeile: beide Knöpfe aus, der Grund steht im Tooltip.
        var locked = lines[1] with { Line = lines[1].Line with { QuantityLocked = true, QuantityLockedReason = "Schon teilweise bezahlt." } };
        lines[1] = locked;
        await Pump(Settling);
        Assert.False(Minus(1).IsEffectivelyEnabled || Plus(1).IsEffectivelyEnabled);
        Assert.Equal("Schon teilweise bezahlt.", DisabledHint.GetText(Plus(1)));

        // Menge 1: nur „−“ ist gesperrt.
        lines[1] = lines[1] with { Amount = Money.Format(24.90m), Line = lines[1].Line with { QuantityLocked = false, QuantityLockedReason = null, Quantity = 1, Amount = 24.90m } };
        await Pump(Settling);
        Assert.False(Minus(1).IsEffectivelyEnabled);
        Assert.Equal(UiText.T("pos.articlePanel.removeHint"), DisabledHint.GetText(Minus(1)));
        Assert.True(Plus(1).IsEffectivelyEnabled);

        // Die zuletzt geänderte Zeile trägt die Hervorhebung.
        lines[1] = lines[1] with { IsLastChanged = true };
        await Pump(Settling);
        Assert.Contains("last", RowOf(page, lines[1]).Classes);
        Assert.DoesNotContain("last", RowOf(page, lines[0]).Classes);
        return shell.Pos;
    }, Api().On("POST /api/pos/bills", BillWithArticle(SpaSample.Articles[0].Id, SpaSample.Articles[0].Name, 24.90m, 2)));

    private static Button ButtonOf(Control page, BillLineItem line, string name) =>
        page.GetVisualDescendants().OfType<Button>().First(b => b.Name == name && ReferenceEquals((object?)b.DataContext, line));

    private static Border RowOf(Control page, BillLineItem line) =>
        page.GetVisualDescendants().OfType<Border>().First(b => b.Name == "BillLineRow" && ReferenceEquals((object?)b.DataContext, line));

    [Fact]
    public Task Die_einfache_Artikelliste_ist_genau_ein_Tab_Stopp() => Render("hell", "kassa-artikel-tabstopp", async (window, main) =>
    {
        // Handtest T-347, Schritt 9: Tab vom Suchfeld führt in die Liste, der nächste Tab aus ihr hinaus. Vorher eine Suche mit Pfeil in eine Zeile und Esc:
        // die Zeilen entstehen dabei neu, und der Tab-Stopp darf nicht an der alten Zeile hängen bleiben.
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
        window.Height = 1080;
        var panel = shell.Pos.ArticlePanel;
        ShowShop(shell, 6);
        await Pump(Settling);
        var search = Named<TextBox>(page, "SalesSearchBox");
        search.Focus();
        panel.SearchText = "ss";
        await Pump(Settling);
        Press(window, PhysicalKey.ArrowDown, RawInputModifiers.None);
        await Pump(Settling);
        Press(window, PhysicalKey.Escape, RawInputModifiers.None);
        await Pump(Settling);
        Assert.Equal("", panel.SearchText);
        Assert.Same(search, Focused(window));

        Press(window, PhysicalKey.Tab, RawInputModifiers.None);
        await Pump(Settling);
        var row = Assert.IsType<Button>(Focused(window));
        Assert.Same(panel.ArticleRows[0], row.DataContext);

        Press(window, PhysicalKey.Tab, RawInputModifiers.None);
        await Pump(Settling);
        Assert.False(Focused(window) is Button { DataContext: PosArticleRow }, "Der zweite Tab verlässt die Liste.");
        return shell.Pos;
    });

    [Fact]
    public Task Strg_F_setzt_den_Fokus_ins_Suchfeld_der_Spalte_Pfeil_runter_waehlt_Enter_fuegt_hinzu_und_Esc_geht_stufenweise_zurueck()
    {
        // Der Server antwortet nicht sofort: solange das Hinzufügen läuft, ist der Knopf gesperrt (Handtest T-347, Schritt 9).
        var slowLine = new TaskCompletionSource();
        return Render("hell", "kassa-artikel-tasten", async (window, main) =>
    {
        // Spalte zu und Reiter „Gutscheine“: Strg+F klappt auf und wechselt zurück auf „Artikel“.
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: false, width: 1920);
        window.Height = 1080;
        var panel = shell.Pos.ArticlePanel;
        ShowShop(shell, 54);
        panel.SelectedTab = PosArticleTab.Vouchers;
        Named<TextBox>(page, "PosScanField").Focus();
        await Pump(Settling);

        Press(window, PhysicalKey.F, RawInputModifiers.Control);
        await Pump(Settling);
        Assert.True(shell.Pos.IsSalesColumnOpen);
        Assert.True(panel.IsArticlesTab);
        Assert.Same(Named<TextBox>(page, "SalesSearchBox"), Focused(window));

        // Suchen, mit ↓ in die erste Zeile, Enter fügt hinzu und lässt die Auswahl stehen.
        panel.SearchText = "serum";
        await Pump(Settling);
        Press(window, PhysicalKey.ArrowDown, RawInputModifiers.None);
        await Pump(Settling);
        var first = Assert.IsType<Button>(Focused(window));
        Assert.Same(panel.ArticleRows[0], first.DataContext);
        Press(window, PhysicalKey.Enter, RawInputModifiers.None);
        await Pump(Settling);
        slowLine.SetResult();
        await Pump(Settling);
        Assert.Same(first, Focused(window));
        Assert.Contains(shell.Pos.Lines, l => l.Line.Kind == BillLineKind.Article);

        // Esc: erst die Suche leeren, dann die Gruppe verlassen, zuletzt wie heute weiterreichen.
        Press(window, PhysicalKey.Escape, RawInputModifiers.None);
        await Pump(Settling);
        Assert.Equal("", panel.SearchText);
        panel.OpenGroupCommand.Execute(panel.GroupRows[0]);
        await Pump(Settling);
        Assert.Equal(PosArticleMode.Group, panel.Mode);
        Named<TextBox>(page, "SalesSearchBox").Focus();
        Press(window, PhysicalKey.Escape, RawInputModifiers.None);
        await Pump(Settling);
        Assert.Equal(PosArticleMode.Overview, panel.Mode);
        return shell.Pos;
    }, Api().On("POST /api/pos/bills", SpaSample.Bill(withArticle: false))
        .On($"POST /api/pos/bills/{SpaSample.BillId}/lines", BillWithArticle(ShopArticleId("Serum Hyaluron 30 ml"), "Serum Hyaluron 30 ml", 49m, 2))
        .Hold($"POST /api/pos/bills/{SpaSample.BillId}/lines", slowLine.Task));
    }
}
