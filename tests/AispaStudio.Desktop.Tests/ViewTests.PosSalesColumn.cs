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
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Kassa mit einklappbarer Artikelspalte „Artikel und Gutscheine“ (Slice 129, Ä310), seit T-506 in der Mitte zwischen linker Zone und „Bezahlen“ und zu Beginn aufgeklappt. Alle Fälle als Inhaberin (<c>Owner()</c> der Bildtests).</summary>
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
    public Task Kassieren_zeigt_links_Suchfeld_Zeile_und_Rechnung_daneben_Artikel_und_Gutscheine_und_Bezahlen() => Render("hell", "kassa-spalten", async (window, main) =>
    {
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
        shell.Pos.OpenBills.Add(SpaSample.Bill());
        await Pump(Settling);

        var today = Named<Control>(page, "TodayColumn");
        var bill = Named<Control>(page, "BillColumn");
        var sales = Named<Control>(page, "SalesColumn");
        var pay = Named<Control>(page, "PayColumn");
        // Drei Zonen (T-506): links Suchfeld und Zeile, darunter die Rechnung; daneben die Artikel, rechts Bezahlen.
        Assert.Equal(Left(window, today), Left(window, bill), 1);
        Assert.True(TopIn(window, today) + today.Bounds.Height <= TopIn(window, bill));
        Assert.True(Left(window, bill) + bill.Bounds.Width <= Left(window, sales));
        Assert.True(Left(window, sales) + sales.Bounds.Width <= Left(window, pay));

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
        // Die geparkten Rechnungen stehen in der Liste; mit offener Rechnung zeigt die Zeile nur ihre Zahl, bis die Liste aufgeklappt ist.
        Assert.False(Text(today, UiText.T("pos.view.textBlock16.text")));
        shell.Pos.IsDayListOpen = true;
        await Pump(Settling);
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
        Assert.True(Width(page, "TodayColumn") >= 364, $"Linke Zone {Width(page, "TodayColumn")}");
        Assert.True(Left(window, Named<Control>(page, "PayColumn")) > Left(window, Named<Control>(page, "SalesColumn")), "Bezahlen steht daneben.");
        var salesScroll = Named<ScrollViewer>(page, "SalesScroll");
        var todayScroll = Named<ScrollViewer>(page, "TodayScroll");
        Assert.False(salesScroll.IsVisualAncestorOf(todayScroll) || todayScroll.IsVisualAncestorOf(salesScroll));
        Assert.Equal(ScrollBarVisibility.Disabled, salesScroll.HorizontalScrollBarVisibility);
        Assert.Equal(ScrollBarVisibility.Disabled, todayScroll.HorizontalScrollBarVisibility);
        Assert.True(Left(window, Named<Control>(page, "PayColumn")) + Width(page, "PayColumn") <= window.Width);
        // Rechnung und Artikelspalte haben neben Bezahlen ihre Höhe.
        Assert.True(Named<Control>(page, "BillColumn").Bounds.Height >= 200, $"Rechnung {Named<Control>(page, "BillColumn").Bounds.Height} px hoch");
        Assert.True(Named<Control>(page, "SalesColumn").Bounds.Height >= 200, $"Panel {Named<Control>(page, "SalesColumn").Bounds.Height} px hoch");
        return shell.Pos;
    });

    [Fact]
    public Task Rechnungskopf_zeigt_den_Gast_ganz_und_unter_1000_px_Seitenbreite_rueckt_Bezahlen_unter_die_linke_Zone_die_Artikelspalte_bleibt_offen() => Render("hell", "kassa-rechnung-1350", async (window, main) =>
    {
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
        window.Height = 1080;
        var pay = Named<Control>(page, "PayColumn");
        var sales = Named<Control>(page, "SalesColumn");
        var frame = window.Bounds.Width - Width(page, "PageHost");

        // Breite der Seite, der Artikelspalte und ob Bezahlen neben ihr steht; die Grenze mit dem Pixel darunter. Bis 1000 px steht alles nebeneinander (im Mindestfenster
        // ist die Artikelspalte 232 px breit), darunter rückt Bezahlen unter die linke Zone und die Artikelspalte bekommt dessen Platz; sie bleibt offen, wie gespeichert (K1).
        // Schmaler als 1000 px ist die Seite neben einer offenen Seitenleiste oder mit größerer Schrift; hier bekommt sie ihre Breite direkt. 640 px: Mindestfenster mit „KI und Hilfe“.
        foreach (var (width, column, beside) in new[] { (1800, 836, true), (1000, 232, true), (999, 548, false), (640, 212, false) })
        {
            page.Width = width;
            await Pump(Settling);
            Assert.Equal(column, sales.Bounds.Width, 1);
            Assert.Equal(beside, Left(window, pay) > Left(window, sales));
            Assert.True(shell.Pos.IsSalesColumnOpen);
            Assert.True(Width(page, "BillColumn") >= 363, $"{width}: linke Zone {Width(page, "BillColumn")}");
            AssertBillHeaderWhole(page, $"{width}");
            if (column > 44)
            {
                AssertTabsFit(page, $"{width}");
            }

            AssertArticleLineReadable(page, shell.Pos.Lines[1], $"{width}");
        }

        page.Width = double.NaN;
        window.Width = 1000 + frame;
        await Pump(Settling);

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
    public Task Klick_auf_den_Kopf_klappt_die_Artikelspalte_ein_und_die_linke_Zone_bekommt_den_Platz() => Render("hell", "kassa-spalte-zu", async (window, main) =>
    {
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
        var header = Named<AccordionHeader>(page, "SalesColumnHeader");
        var billBefore = Width(page, "BillColumn");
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
        // Den frei gewordenen Platz bekommt die linke Zone ganz, ohne Obergrenze (T-506).
        Assert.Equal(billBefore + salesBefore - Width(page, "SalesColumn"), Width(page, "BillColumn"), 1);
        Assert.Equal(Width(page, "BillColumn"), Width(page, "TodayColumn"), 1);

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
        // Gespeichert ist „zugeklappt“ (weicht von der Vorgabe ab); Aufklappen muss gespeichert und nach dem Neustart gelesen werden.
        var store = new MemorySettingsStore();
        store.Save(new DesktopSettings() with { PosSalesPanelOpen = false });
        var first = new PosViewModel(new StubApi().Client(), new SampleTime(), store);
        Assert.False(first.IsSalesColumnOpen);
        first.IsSalesColumnOpen = true;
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
    public Task Artikel_und_Gutscheine_ist_beim_ersten_Start_aufgeklappt() => Render("hell", "kassa-spalte-start", async (window, main) =>
    {
        await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        await shell.CheckoutAsync(SpaSample.Paying);
        window.Width = 1280;
        await Pump(Settling);
        var page = window.GetVisualDescendants().OfType<PosView>().First();

        Assert.True(shell.Pos.IsSalesColumnOpen);
        Assert.True(Named<AccordionHeader>(page, "SalesColumnHeader").IsChecked);
        Assert.True(Width(page, "SalesColumn") > 200);
        Assert.Contains(page.GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible && b.DataContext is PosArticleRow);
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
    public Task Spalte_bekommt_den_Rest_der_Breite_ist_im_Mindestfenster_232_und_eingeklappt_44_breit_und_die_Seite_rollt_nicht_waagrecht() => Render("hell", "kassa-artikel-schmal", async (window, main) =>
    {
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
        window.Height = 1080;
        ShowShop(shell, 54);
        await Pump(Settling);
        // Rest neben der linken Zone (höchstens 560) und Bezahlen (340), Abstände 16.
        var rest = Width(page, "PageHost") - 32 - 560 - 340 - 32;
        Assert.Equal(rest, Width(page, "SalesColumn"), 1);
        AssertTabsFit(page, "1920");

        // 1280 px: die linke Zone hat ihre Mindestbreite 364, die Spalte den Rest.
        window.Width = 1280;
        await Pump(Settling);
        Assert.Equal(364, Width(page, "BillColumn"), 1);
        Assert.Equal(Width(page, "PageHost") - 32 - 364 - 340 - 32, Width(page, "SalesColumn"), 1);
        AssertTabsFit(page, "1280");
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

        // In der 232 px schmalen Spalte (Seite 1000 px) steht der Name der Gruppe unter „Warengruppen“ in einer Zeile (neben dem Knopf brach er Buchstabe für Buchstabe um).
        window.Width = 1000 + window.Bounds.Width - Width(page, "PageHost");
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
        lines[1] = lines[1] with { Amount = Money.Format(24.90m, null), Line = lines[1].Line with { QuantityLocked = false, QuantityLockedReason = null, Quantity = 1, Amount = 24.90m } };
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
        // Auch die Tagesliste lädt danach nicht sofort: Die Rechnung steht schon, das Hinzufügen läuft noch (T-506, K5).
        var slowDay = new TaskCompletionSource();
        var api = Api().On("POST /api/pos/bills", SpaSample.Bill(withArticle: false))
            .On($"POST /api/pos/bills/{SpaSample.BillId}/lines", BillWithArticle(ShopArticleId("Serum Hyaluron 30 ml"), "Serum Hyaluron 30 ml", 49m, 2))
            .Hold($"POST /api/pos/bills/{SpaSample.BillId}/lines", slowLine.Task);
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
        api.Hold(DayListRoute, slowDay.Task);
        Press(window, PhysicalKey.Enter, RawInputModifiers.None);
        await Pump(Settling);
        slowLine.SetResult();
        await Pump(Settling);
        slowDay.SetResult();
        await Pump(Settling);
        Assert.True(ReferenceEquals(first, Focused(window)), $"Fokus nach Enter: {Focused(window)?.GetType().Name} {(Focused(window) as Control)?.Name}");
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
    }, api);
    }

    private static readonly string DayListRoute = $"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19";

    [Fact]
    public Task Enter_auf_einem_Artikel_laesst_die_Auswahl_auch_stehen_wenn_damit_die_erste_Rechnung_entsteht_und_die_Liste_verschwindet()
    {
        var slowLine = new TaskCompletionSource();
        var slowDay = new TaskCompletionSource();
        var lines = $"POST /api/pos/bills/{SpaSample.BillId}/lines";
        var api = TodayApi().On("POST /api/pos/bills", SpaSample.Bill(withArticle: false))
            .On(lines, BillWithArticle(ShopArticleId("Serum Hyaluron 30 ml"), "Serum Hyaluron 30 ml", 49m, 2))
            .Hold(lines, slowLine.Task);
        return Render("hell", "kassa-artikel-erste-rechnung", async (window, main) =>
        {
            var (page, shell) = await OpenPos(window, main, 1920);
            window.Height = 1080;
            var pos = shell.Pos;
            pos.IsSalesColumnOpen = true;
            ShowShop(shell, 54);
            var panel = pos.ArticlePanel;
            Named<TextBox>(page, "SalesSearchBox").Focus();
            panel.SearchText = "serum";
            await Pump(Settling);
            Press(window, PhysicalKey.ArrowDown, RawInputModifiers.None);
            await Pump(Settling);
            var first = Assert.IsType<Button>(Focused(window));
            Assert.Null(pos.Bill);
            Assert.True(pos.ShowDayList);

            api.Hold(DayListRoute, slowDay.Task);
            Press(window, PhysicalKey.Enter, RawInputModifiers.None);
            await Pump(Settling);
            slowLine.SetResult();
            await Pump(Settling);
            slowDay.SetResult();
            await Pump(Settling);

            Assert.False(pos.ShowDayList);
            Assert.Contains(pos.Lines, l => l.Line.Kind == BillLineKind.Article);
            Assert.True(ReferenceEquals(first, Focused(window)), $"Fokus nach Enter: {Focused(window)?.GetType().Name} {(Focused(window) as Control)?.Name}");
            return pos;
        }, api);
    }

    /// <summary>
    /// Kassieren mit 54 Artikeln und einer Artikelspalte der Breite <paramref name="salesWidth"/> (T-506, Paket 1): die Maske gibt der Spalte diese Breite erst mit der neuen
    /// Aufteilung, deshalb stellt der Test sie am breiten Fenster selbst ein.
    /// </summary>
    private static async Task<(PosView Page, ShellViewModel Shell, Border Sales)> OpenCheckoutWithSalesWidth(Window window, MainViewModel main, double salesWidth)
    {
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 2400);
        window.Height = 1080;
        ShowShop(shell, 54);
        var sales = Named<Border>(page, "SalesColumn");
        sales.Width = salesWidth;
        await Pump(Settling);
        return (page, shell, sales);
    }

    private static List<Button> FrequentTiles(Control page) =>
        [.. Named<ItemsControl>(page, "FrequentList").GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible && b.DataContext is PosArticleRow)];

    private static int TileColumns(Window window, Control page) => FrequentTiles(page).Select(t => Math.Round(Left(window, t))).Distinct().Count();

    [Fact]
    public Task Haeufig_verkauft_zeigt_hoechstens_drei_Kacheln_je_Zeile_und_keine_Kachel_ist_schmaler_als_die_Mindestbreite_der_Schriftstufe() => Render("hell", "kassa-artikel-raster", async (window, main) =>
    {
        // 860 px: bei 171 px Mindestbreite hätten vier Kacheln Platz, es bleiben drei.
        var (page, shell, sales) = await OpenCheckoutWithSalesWidth(window, main, 860);
        Assert.True(FrequentTiles(page).Count > 3);
        Assert.Equal(3, TileColumns(window, page));

        // 500 px: drei Kacheln wären schmaler als die Mindestbreite, also zwei.
        sales.Width = 500;
        await Pump(Settling);
        Assert.Equal(2, TileColumns(window, page));
        var minWidth = TypeScale.For(TextSize.Normal)["TileMinWidth"];
        Assert.All(FrequentTiles(page), t => Assert.True(t.Bounds.Width >= minWidth, $"Kachel {t.Bounds.Width:0} px, Mindestbreite {minWidth:0}"));
        return shell.Pos;
    });

    [Fact]
    public Task Artikelname_der_Kachel_steht_in_einer_Zeile_und_ein_gekuerzter_Name_steht_ganz_im_Tooltip_und_im_Namen_fuer_den_Screenreader() => Render("hell", "kassa-artikel-kachelname", async (window, main) =>
    {
        const string LongName = "Gesichtscreme Hydro Intensiv Nachtpflege mit Hyaluron 50 ml";
        var (page, shell, sales) = await OpenCheckoutWithSalesWidth(window, main, 500);
        var (articles, frequent) = ShopCatalog(54);
        shell.Pos.ArticlePanel.Load([.. articles.Select(a => a.Id == frequent[0] ? a with { Name = LongName } : a)], frequent);
        await Pump(Settling);

        var tiles = FrequentTiles(page);
        Assert.All(tiles, t => Assert.Single(t.GetVisualDescendants().OfType<HighlightedText>().Single().TextLayout.TextLines));
        var cut = tiles.Single(t => ((PosArticleRow)t.DataContext!).Name == LongName);
        Assert.Contains(cut.GetVisualDescendants().OfType<HighlightedText>().Single().TextLayout.TextLines, line => line.HasCollapsed);
        Assert.Equal(LongName, ToolTip.GetTip(cut));
        Assert.Contains(LongName, ControlAutomationPeer.CreatePeerForElement(cut).GetName(), StringComparison.Ordinal);
        // Ein Name, der ganz dasteht, braucht keinen Tooltip.
        var whole = tiles.Single(t => ((PosArticleRow)t.DataContext!).Name == "Mineralwasser 0,5 l");
        Assert.Null(ToolTip.GetTip(whole));

        // Wird die Spalte breit genug, steht der Name ganz da und der Tooltip entfällt.
        sales.Width = 1500;
        await Pump(Settling);
        Assert.DoesNotContain(cut.GetVisualDescendants().OfType<HighlightedText>().Single().TextLayout.TextLines, line => line.HasCollapsed);
        Assert.Null(ToolTip.GetTip(cut));
        return shell.Pos;
    });

    [Fact]
    public Task Reiter_und_Suche_stehen_in_breiter_Spalte_in_einer_Zeile_und_bei_Platzmangel_untereinander() => Render("hell", "kassa-artikel-kopfzeile", async (window, main) =>
    {
        var (page, shell, sales) = await OpenCheckoutWithSalesWidth(window, main, 860);
        var tabs = Named<Border>(page, "SalesTabs");
        var search = Named<TextBox>(page, "SalesSearchBox");
        double Top(Control control) => control.TranslatePoint(new Point(0, 0), window)!.Value.Y;

        Assert.True(Top(search) < Top(tabs) + tabs.Bounds.Height, $"Suche bei {Top(search):0}, Reiter enden bei {Top(tabs) + tabs.Bounds.Height:0}");
        Assert.True(Left(window, search) >= Left(window, tabs) + tabs.Bounds.Width, "Die Suche steht rechts der Reiter.");
        Assert.True(Left(window, search) + search.Bounds.Width <= Left(window, sales) + sales.Bounds.Width, "Die Suche bleibt in der Spalte.");
        AssertTabsFit(page, "860");

        sales.Width = 400;
        await Pump(Settling);
        Assert.True(Top(search) >= Top(tabs) + tabs.Bounds.Height, "In der schmalen Spalte steht die Suche unter den Reitern.");
        Assert.True(search.Bounds.Width >= 300, $"Suche {search.Bounds.Width:0} px breit");
        AssertTabsFit(page, "400");
        return shell.Pos;
    });

    [Fact]
    public Task Pfeil_rechts_und_links_fuehren_durch_die_Kacheln_und_am_Rand_bleibt_der_Fokus_stehen() => Render("hell", "kassa-artikel-pfeile-quer", async (window, main) =>
    {
        var (page, shell, _) = await OpenCheckoutWithSalesWidth(window, main, 860);
        var tiles = FrequentTiles(page);
        Named<TextBox>(page, "SalesSearchBox").Focus();
        Press(window, PhysicalKey.ArrowDown, RawInputModifiers.None);
        await Pump(Settling);
        Assert.Same(tiles[0], Focused(window));

        Press(window, PhysicalKey.ArrowLeft, RawInputModifiers.None);
        await Pump(Settling);
        Assert.Same(tiles[0], Focused(window));

        Press(window, PhysicalKey.ArrowRight, RawInputModifiers.None);
        await Pump(Settling);
        Assert.Same(tiles[1], Focused(window));

        // Über das Zeilenende geht es in die nächste Zeile, Pfeil nach oben führt von dort in die Kachel darüber.
        Press(window, PhysicalKey.ArrowRight, RawInputModifiers.None);
        Press(window, PhysicalKey.ArrowRight, RawInputModifiers.None);
        await Pump(Settling);
        Assert.Same(tiles[3], Focused(window));
        Press(window, PhysicalKey.ArrowUp, RawInputModifiers.None);
        await Pump(Settling);
        Assert.Same(tiles[0], Focused(window));

        tiles[^1].Focus(NavigationMethod.Directional);
        Press(window, PhysicalKey.ArrowRight, RawInputModifiers.None);
        await Pump(Settling);
        Assert.Same(tiles[^1], Focused(window));
        return shell.Pos;
    });

    // Drei Zonen (T-506, Paket 2): links Suchfeld, Liste oder Zeile mit Rechnung, in der Mitte „Artikel und Gutscheine“, rechts „Bezahlen“.

    private static double TopIn(Window window, Control control) => control.TranslatePoint(new Point(0, 0), window)!.Value.Y;

    private static void AssertNoSidewaysScroll(Control page, string where)
    {
        var scroll = Named<ScrollViewer>(page, "PageScroll");
        Assert.True(scroll.Extent.Width <= scroll.Viewport.Width + 0.5, $"{where}: Seite {scroll.Extent.Width} breit, sichtbar {scroll.Viewport.Width}");
    }

    [Fact]
    public Task Bei_1920_x_1080_ist_die_linke_Zone_hoechstens_560_breit_die_Artikel_bekommen_den_Rest_mit_drei_Kacheln_und_Bezahlen_steht_daneben() => Render("hell", "kassa-zonen-1920", async (window, main) =>
    {
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
        window.Height = 1080;
        ShowShop(shell, 54);
        await Pump(Settling);
        var left = Named<Control>(page, "TodayColumn");
        var bill = Named<Control>(page, "BillColumn");
        var sales = Named<Control>(page, "SalesColumn");
        var pay = Named<Control>(page, "PayColumn");
        var inner = Left(window, pay) + pay.Bounds.Width - Left(window, left);

        Assert.Equal(560, left.Bounds.Width, 1);
        Assert.Equal(left.Bounds.Width, bill.Bounds.Width, 1);
        Assert.Equal(Left(window, left), Left(window, bill), 1);
        Assert.InRange(pay.Bounds.Width, 339, 341);
        // Artikel bekommen den Rest: Abstand 16 zu beiden Nachbarn.
        Assert.Equal(inner - 560 - 340 - 32, sales.Bounds.Width, 1);
        Assert.Equal(Left(window, left) + 560 + 16, Left(window, sales), 1);
        Assert.Equal(Left(window, sales) + sales.Bounds.Width + 16, Left(window, pay), 1);
        Assert.Equal(TopIn(window, sales), TopIn(window, pay), 1);
        Assert.Equal(3, TileColumns(window, page));
        AssertNoSidewaysScroll(page, "1920");

        // Eingeklappt bekommt die linke Zone den ganzen Rest, ohne Obergrenze.
        shell.Pos.IsSalesColumnOpen = false;
        await Pump(Settling);
        Assert.Equal(44, sales.Bounds.Width, 1);
        Assert.Equal(inner - 44 - 340 - 32, left.Bounds.Width, 1);
        Assert.Equal(TopIn(window, sales), TopIn(window, pay), 1);
        shell.Pos.IsSalesColumnOpen = true;
        await Pump(Settling);
        return shell.Pos;
    });

    [Fact]
    public Task Im_Mindestfenster_1100_x_680_stehen_linke_Zone_Artikel_und_Bezahlen_nebeneinander_und_die_linke_Zone_behaelt_364() => Render("hell", "kassa-zonen-1100", async (window, main) =>
    {
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1100);
        window.Height = 680;
        ShowShop(shell, 54);
        await Pump(Settling);
        var left = Named<Control>(page, "TodayColumn");
        var sales = Named<Control>(page, "SalesColumn");
        var pay = Named<Control>(page, "PayColumn");

        Assert.Equal(364, left.Bounds.Width, 1);
        Assert.True(sales.Bounds.Width >= 200, $"Artikel {sales.Bounds.Width:0}");
        Assert.True(shell.Pos.IsSalesColumnOpen);
        Assert.InRange(pay.Bounds.Width, 339, 341);
        Assert.True(Left(window, left) < Left(window, sales) && Left(window, sales) < Left(window, pay));
        Assert.Equal(TopIn(window, sales), TopIn(window, pay), 1);
        Assert.True(Left(window, pay) + pay.Bounds.Width <= window.Width + 0.5);
        Assert.True(TileColumns(window, page) is 1 or 2);
        AssertNoSidewaysScroll(page, "1100");
        return shell.Pos;
    });

    [Fact]
    public Task Linke_Zone_zeigt_ohne_Rechnung_die_Liste_ganz_mit_Rechnung_und_mit_Beleg_die_Zeile_und_das_Suchfeld_bleibt_an_seiner_Stelle() => Render("hell", "kassa-zonen-zustaende", async (window, main) =>
    {
        var (page, shell) = await OpenPos(window, main, 1920);
        window.Height = 1080;
        await Pump(Settling);
        var search = Named<TextBox>(page, "PosScanField");
        var list = Named<ListBox>(page, "TodayList");
        var toggle = Named<AccordionHeader>(page, "DayListToggle");
        var bill = Named<Control>(page, "BillColumn");
        var zone = Named<Control>(page, "TodayColumn");
        var pay = Named<Control>(page, "PayColumn");

        // Ohne Rechnung und ohne Beleg: die Liste in voller Höhe der Zone, keine Zeile, der Hinweis steht in der Zone.
        Assert.False(shell.Pos.HasBill || shell.Pos.HasReceipt);
        SaveShot(window, "kassa-zonen-leer", "hell");
        Assert.True(list.IsEffectivelyVisible);
        Assert.False(toggle.IsEffectivelyVisible);
        Assert.False(bill.IsEffectivelyVisible);
        Assert.True(Named<TextBlock>(page, "NoBillHint").IsEffectivelyVisible);
        Assert.True(zone.Bounds.Height >= pay.Bounds.Height - 1, $"Zone {zone.Bounds.Height:0}, Bezahlen {pay.Bounds.Height:0}");
        var searchAt = (Left(window, search), TopIn(window, search), search.Bounds.Width);

        // Mit offener Rechnung: Zeile statt Liste, darunter die Rechnung; das Suchfeld steht, wo es stand.
        await shell.CheckoutAsync(SpaSample.Paying);
        await Pump(Settling);
        Assert.True(shell.Pos.HasBill);
        Assert.True(toggle.IsEffectivelyVisible);
        Assert.False(Named<ScrollViewer>(page, "TodayScroll").IsEffectivelyVisible);
        Assert.True(bill.IsEffectivelyVisible);
        Assert.False(Named<TextBlock>(page, "NoBillHint").IsEffectivelyVisible);
        Assert.True(TopIn(window, bill) >= TopIn(window, toggle) + toggle.Bounds.Height, "Die Rechnung steht unter der Zeile.");
        Assert.Equal(searchAt, (Left(window, search), TopIn(window, search), search.Bounds.Width));
        SaveShot(window, "kassa-zonen-rechnung", "hell");

        // Beleg nach dem Bezahlen: wie mit Rechnung, der Beleg bleibt sichtbar, bis er geschlossen wird.
        shell.Pos.Payments.First(p => p.Method == PaymentMethod.Card).Amount = "89";
        await shell.Pos.PayCommand.ExecuteAsync(null);
        await Pump(Settling);
        Assert.True(shell.Pos.HasReceipt && !shell.Pos.HasBill);
        Assert.True(toggle.IsEffectivelyVisible);
        Assert.False(Named<ScrollViewer>(page, "TodayScroll").IsEffectivelyVisible);
        Assert.True(page.GetVisualDescendants().OfType<ReceiptPaper>().First().IsEffectivelyVisible);
        Assert.True(Named<Border>(page.GetVisualDescendants().OfType<ReceiptPaper>().First(), "PaperCard").Bounds.Width >= 310);
        Assert.Equal(searchAt, (Left(window, search), TopIn(window, search), search.Bounds.Width));
        SaveShot(window, "kassa-zonen-beleg", "hell");
        return shell.Pos;
    }, Api().On($"POST /api/pos/bills/{SpaSample.BillId}/checkout", SpaSample.Receipt()));

    [Fact]
    public Task Liste_zeigen_klappt_die_Liste_ueber_der_Rechnung_auf_und_Esc_oder_der_Umschalter_schliesst_sie_wieder() => Render("hell", "kassa-zonen-liste-auf", async (window, main) =>
    {
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
        window.Height = 1080;
        await Pump(Settling);
        var toggle = Named<AccordionHeader>(page, "DayListToggle");
        var listHost = Named<ScrollViewer>(page, "TodayScroll");
        var bill = Named<Control>(page, "BillColumn");
        var zone = Named<Control>(page, "TodayColumn");
        var billTop = TopIn(window, bill);
        var billBottom = billTop + bill.Bounds.Height;
        Assert.Equal(ExpandCollapseState.Collapsed, StateOf(toggle));
        Assert.Contains(UiText.T("pos.view.dayListShow"), VisibleTexts(toggle));

        ClickCenter(window, toggle);
        await Pump(Settling);

        // Dieselbe Liste liegt jetzt über der Stelle der Rechnung; die Rechnung selbst ist nicht mehr erreichbar.
        Assert.Equal(ExpandCollapseState.Expanded, StateOf(toggle));
        Assert.Contains(UiText.T("pos.view.dayListHide"), VisibleTexts(toggle));
        var list = Named<ListBox>(page, "TodayList");
        Assert.True(list.IsEffectivelyVisible);
        Assert.False(bill.IsEffectivelyVisible);
        Assert.Equal(billBottom, TopIn(window, zone) + zone.Bounds.Height, 1);
        Assert.True(shell.Pos.HasBill);
        Assert.Single(page.GetVisualDescendants().OfType<ListBox>(), l => l.Name == "TodayList");

        // Esc aus der Liste schließt und gibt den Fokus ins Suchfeld zurück.
        list.SelectedIndex = 0;
        list.ContainerFromIndex(0)!.Focus(NavigationMethod.Directional);
        Press(window, PhysicalKey.Escape, RawInputModifiers.None);
        await Pump(Settling);
        Assert.Equal(ExpandCollapseState.Collapsed, StateOf(toggle));
        Assert.False(listHost.IsEffectivelyVisible);
        Assert.True(bill.IsEffectivelyVisible);
        Assert.Same(Named<TextBox>(page, "PosScanField"), Focused(window));

        // Leertaste auf dem Umschalter öffnet, noch einmal schließt.
        toggle.Focus(NavigationMethod.Tab);
        Press(window, PhysicalKey.Space);
        await Pump(Settling);
        Assert.True(listHost.IsEffectivelyVisible);
        SaveShot(window, "kassa-zonen-liste", "hell");
        Press(window, PhysicalKey.Space);
        await Pump(Settling);
        Assert.False(listHost.IsEffectivelyVisible);
        Assert.True(bill.IsEffectivelyVisible);
        return shell.Pos;
    });

    [Fact]
    public Task Zaehler_der_Zeile_zaehlt_ohne_Spaeter_heute_springt_beim_Tippen_nicht_und_nennt_einen_Ladefehler_statt_0_geparkt()
    {
        // Tagesliste mit zwei Wartenden und einem späteren Termin.
        var api = TodayApi();
        return Render("hell", "kassa-zonen-zaehler", async (window, main) =>
    {
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
        await shell.Pos.LoadDayAsync();
        shell.Pos.OpenBills.Add(SpaSample.Bill() with { Id = Guid.NewGuid() });
        await Pump(Settling);
        var toggle = Named<AccordionHeader>(page, "DayListToggle");
        var count = Named<TextBlock>(page, "DayRowCount");
        var parked = Named<TextBlock>(page, "DayRowParked");
        var waiting = TodayList().Waiting.Count;
        Assert.NotEmpty(TodayList().Later);

        Assert.Equal(waiting.ToString(System.Globalization.CultureInfo.InvariantCulture), count.Text);
        Assert.Equal(UiText.T("pos.view.dayRowParked", new { number = shell.Pos.OpenBills.Count }), parked.Text);
        var name = ControlAutomationPeer.CreatePeerForElement(toggle).GetName();
        Assert.Contains(count.Text!, name, StringComparison.Ordinal);
        Assert.Contains(parked.Text!, name, StringComparison.Ordinal);

        // Tippen filtert die Liste, der Zähler bleibt.
        shell.Pos.ScanText = "zzz";
        await Pump(Settling);
        Assert.Empty(shell.Pos.Unbilled);
        Assert.Equal(waiting.ToString(System.Globalization.CultureInfo.InvariantCulture), count.Text);
        Assert.Equal(UiText.T("pos.view.dayRowParked", new { number = shell.Pos.OpenBills.Count }), parked.Text);
        Assert.False(Named<ScrollViewer>(page, "TodayScroll").IsEffectivelyVisible);
        shell.Pos.ScanText = "";

        // Geparkte Rechnungen nicht geladen: die Zeile sagt es, statt „0 geparkt“.
        api.On($"GET /api/pos/registers/{SpaSample.Register.Id}/bills", null, System.Net.HttpStatusCode.InternalServerError);
        await shell.Pos.LoadDayAsync();
        await Pump(Settling);
        Assert.True(shell.Pos.HasOpenBillsError);
        Assert.Equal(UiText.T("pos.view.dayRowParkedError"), parked.Text);
        Assert.Contains(UiText.T("pos.view.dayRowParkedError"), ControlAutomationPeer.CreatePeerForElement(toggle).GetName(), StringComparison.Ordinal);
        return shell.Pos;
    }, api);
    }

    // Auswahl per Tastatur (T-506, Paket 3)

    /// <summary>Kassa mit offener Rechnung, geladener Tagesliste und einer geparkten Rechnung von „Zora Parkgast“, die zu keiner Zeile und keinem Artikel passt.</summary>
    private static async Task<(PosView Page, ShellViewModel Shell, BillDto Parked)> OpenCheckoutWithDayList(Window window, MainViewModel main)
    {
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
        window.Height = 1080;
        await shell.Pos.LoadDayAsync();
        var parked = SpaSample.Bill() with { Id = Guid.NewGuid(), CustomerName = "Zora Parkgast" };
        shell.Pos.OpenBills.Add(parked);
        await Pump(Settling);
        return (page, shell, parked);
    }

    [Fact]
    public async Task Mit_Text_im_Suchfeld_zeigt_die_Zeile_die_Treffer_statt_des_Zaehlers_ohne_Treffer_Kein_Treffer_und_ohne_Text_wieder_den_Zaehler()
    {
        try
        {
            await Render("hell", "kassa-zeile-treffer", HitsInDayRow, TodayApi());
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

    private static async Task<object> HitsInDayRow(Window window, MainViewModel main)
    {
        var (page, shell, _) = await OpenCheckoutWithDayList(window, main);
        var toggle = Named<AccordionHeader>(page, "DayListToggle");
        var count = Named<TextBlock>(page, "DayRowCount");
        var hits = Named<TextBlock>(page, "DayRowHits");
        Assert.True(count.IsEffectivelyVisible);
        Assert.False(hits.IsEffectivelyVisible);

        // Nur die geparkte Rechnung passt: ein Treffer, in der Einzahl.
        shell.Pos.ScanText = "Zora";
        await Pump(Settling);
        Assert.Empty(shell.Pos.Unbilled);
        Assert.Empty(shell.Pos.ArticleHits);
        Assert.False(count.IsEffectivelyVisible);
        Assert.True(hits.IsEffectivelyVisible);
        Assert.Equal(UiText.T("pos.view.dayRowHits", new { count = 1 }), hits.Text);
        Assert.Contains(hits.Text!, ControlAutomationPeer.CreatePeerForElement(toggle).GetName(), StringComparison.Ordinal);

        // Gast aus der Liste: so viele Treffer, wie die Liste Einträge zeigt.
        shell.Pos.ScanText = AromaDone.CustomerName![..4];
        await Pump(Settling);
        Assert.Equal(UiText.T("pos.view.dayRowHits", new { count = 1 }), hits.Text);

        // „Massage“ passt auf zwei Zeilen der Liste und auf einen Artikel der Beispieldaten.
        shell.Pos.ScanText = "Massage";
        await Pump(Settling);
        Assert.Equal(UiText.T("pos.view.dayRowHits", new { count = 3 }), hits.Text);

        shell.Pos.ScanText = "zzz";
        await Pump(Settling);
        Assert.Equal(UiText.T("pos.view.dayRowNoHits"), hits.Text);
        Assert.Contains(UiText.T("pos.view.dayRowNoHits"), ControlAutomationPeer.CreatePeerForElement(toggle).GetName(), StringComparison.Ordinal);

        shell.Pos.ScanText = "";
        await Pump(Settling);
        Assert.True(count.IsEffectivelyVisible);
        Assert.False(hits.IsEffectivelyVisible);

        // Schrift „Sehr groß“: kein Text der Zeile ist gekürzt, die Zeile bleibt in der Zone.
        ChooseTextSize(main, TextSize.ExtraLarge);
        await Pump(Settling);
        await Pump(Settling);
        SaveShot(window, "kassa-zeile-sehr-gross", "hell");
        Assert.All(toggle.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible), t => Assert.DoesNotContain(t.TextLayout.TextLines, l => l.HasCollapsed));
        Assert.True(toggle.Bounds.Width <= Named<Control>(page, "TodayColumn").Bounds.Width);
        return shell.Pos;
    }

    [Fact]
    public Task Pfeil_nach_unten_im_Suchfeld_klappt_bei_offener_Rechnung_auf_und_fuehrt_zur_ersten_Zeile_zum_Artikeltreffer_oder_zur_geparkten_Rechnung_und_ohne_Treffer_nirgendhin() => Render("hell", "kassa-zeile-pfeil", async (window, main) =>
    {
        var (page, shell, parked) = await OpenCheckoutWithDayList(window, main);
        var search = Named<TextBox>(page, "PosScanField");

        async Task<Control?> DownFromSearch(string text)
        {
            shell.Pos.IsDayListOpen = false;
            shell.Pos.ScanText = text;
            search.Focus();
            await Pump(Settling);
            Press(window, PhysicalKey.ArrowDown);
            await Pump(Settling);
            await Pump(Settling);
            return Focused(window) as Control;
        }

        // Ohne Text: die erste Zeile der Liste.
        var row = await DownFromSearch("");
        Assert.True(shell.Pos.IsDayListOpen);
        Assert.Same(shell.Pos.Unbilled[0], Assert.IsType<ListBoxItem>(row).DataContext);

        // Keine Zeile passt, aber ein Artikel: der erste Artikeltreffer.
        var article = await DownFromSearch("Ingwer");
        Assert.Empty(shell.Pos.Unbilled);
        Assert.NotEmpty(shell.Pos.ArticleHits);
        Assert.True(shell.Pos.IsDayListOpen);
        Assert.Same(shell.Pos.ArticleHits[0], article?.DataContext);

        // Nur eine geparkte Rechnung passt: sie bekommt den Fokus.
        var bill = await DownFromSearch("Zora");
        Assert.True(shell.Pos.IsDayListOpen);
        Assert.Equal(parked.Id, (bill?.DataContext as BillDto)?.Id);

        // Nichts passt: die Liste bleibt zu, der Fokus im Suchfeld.
        var none = await DownFromSearch("zzz");
        Assert.False(shell.Pos.IsDayListOpen);
        Assert.Same(search, none);
        return shell.Pos;
    }, TodayApi());

    [Fact]
    public Task Wahl_einer_geparkten_Rechnung_in_der_aufgeklappten_Liste_oeffnet_sie_schliesst_die_Liste_und_der_Fokus_steht_im_Suchfeld()
    {
        var other = Guid.NewGuid();
        var api = TodayApi().On($"GET /api/pos/bills/{other}", SpaSample.Bill() with { Id = other, CustomerName = "Zora Parkgast" });
        return Render("hell", "kassa-zeile-wahl", async (window, main) =>
        {
            var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
            await shell.Pos.LoadDayAsync();
            shell.Pos.OpenBills.Add(SpaSample.Bill() with { Id = other, CustomerName = "Zora Parkgast" });
            var search = Named<TextBox>(page, "PosScanField");
            shell.Pos.ScanText = "Zora";
            search.Focus();
            await Pump(Settling);
            Press(window, PhysicalKey.ArrowDown);
            await Pump(Settling);
            await Pump(Settling);
            Assert.True(shell.Pos.IsDayListOpen);

            Press(window, PhysicalKey.Enter);
            await Pump(Settling);
            await Pump(Settling);

            Assert.Equal(other, shell.Pos.Bill?.Id);
            // Der Suchtext ist geleert: der nächste Scan hängt sich nicht an „Zora“ an.
            Assert.Equal("", shell.Pos.ScanText);
            Assert.False(shell.Pos.IsDayListOpen);
            Assert.True(Named<Control>(page, "BillColumn").IsEffectivelyVisible);
            Assert.Same(search, Focused(window));
            return shell.Pos;
        }, api);
    }

    private static readonly string[] CheckoutZones = ["BillColumn", "SalesColumn", "PayColumn"];

    [Fact]
    public Task Tab_fuehrt_vom_Suchfeld_zum_Umschalter_dann_zur_Rechnung_den_Artikeln_und_Bezahlen_und_Enter_klappt_die_Liste_auf_und_zu() => Render("dunkel", "kassa-zeile-tab", async (window, main) =>
    {
        var (page, shell, _) = await OpenCheckoutWithDayList(window, main);
        SaveShot(window, "kassa-zeile-dunkel", "dunkel");
        var search = Named<TextBox>(page, "PosScanField");
        var toggle = Named<AccordionHeader>(page, "DayListToggle");
        search.Focus(NavigationMethod.Tab);
        await Pump();

        // Zugeklappt: Suchfeld, Umschalter, Rechnung, Artikelspalte, Bezahlen.
        var zones = new List<string>();
        for (var step = 0; step < 60 && zones.LastOrDefault() != "PayColumn"; step++)
        {
            var focused = (Visual)Focused(window)!;
            var zone = ReferenceEquals(focused, search) ? "PosScanField"
                : ReferenceEquals(focused, toggle) ? "DayListToggle"
                : CheckoutZones.FirstOrDefault(n => Named<Control>(page, n).IsVisualAncestorOf(focused)) ?? "?";
            if (zones.LastOrDefault() != zone)
            {
                zones.Add(zone);
            }

            Press(window, PhysicalKey.Tab);
            await Pump(2);
        }

        Assert.Equal(["PosScanField", "DayListToggle", "BillColumn", "SalesColumn", "PayColumn"], zones);

        // Enter am Umschalter klappt auf; der nächste Tab-Stopp liegt in der Liste. Enter klappt wieder zu.
        toggle.Focus(NavigationMethod.Tab);
        await Pump();
        Press(window, PhysicalKey.Enter);
        await Pump(Settling);
        Assert.True(shell.Pos.IsDayListOpen);
        Press(window, PhysicalKey.Tab);
        await Pump(Settling);
        Assert.True(Named<ScrollViewer>(page, "TodayScroll").IsVisualAncestorOf((Visual)Focused(window)!));
        toggle.Focus(NavigationMethod.Tab);
        await Pump();
        Press(window, PhysicalKey.Enter);
        await Pump(Settling);
        Assert.False(shell.Pos.IsDayListOpen);
        return shell.Pos;
    }, TodayApi());

    // Korrektur K1 nach der Gegenlesung (T-506)

    [Fact]
    public Task Rechnung_mit_Aktionsvorschlag_Passt_dazu_und_Rabattfreigabe_zeigt_im_Mindestfenster_die_Summe_ganz_und_die_Hinweise_rollen_mit_den_Zeilen()
    {
        var manager = new QuickSwitchPerson("u-leitung", "Maria Leitner", StaffRole.Manager);
        var stub = Api()
            .On("GET /api/pos/settings", new PosSettingsDto(20m, false))
            .On($"GET /api/pos/approvers?locationId={SpaSample.LocationId}", new List<QuickSwitchPerson> { manager })
            .On($"GET /api/pos/bills/{SpaSample.BillId}/promotions", new List<PromotionOfferDto> { PosPromotionTests.Offer() })
            .On($"GET /api/pos/bills/{SpaSample.BillId}/recommendations", new List<RecommendedArticleDto> { new(Guid.NewGuid(), "Massageöl Lavendel 100 ml", 24.90m, 3, "Stück") });
        return Render("hell", "kassa-fuss-hinweise", async (window, main) =>
        {
            var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1100);
            var pos = shell.Pos;
            window.Height = 680;
            await Pump(Settling);
            Assert.True(pos.HasPromotionHints && pos.HasRecommendationHints);
            pos.EditDiscountCommand.Execute(pos.Lines[0]);
            pos.DiscountInput = "25";
            await Pump(Settling);
            await Pump(Settling);
            Assert.True(pos.NeedsApproval);
            SaveShot(window, "kassa-fuss-hinweise-1100", "hell");

            var footer = Named<Border>(page, "BillFooter");
            var lines = page.GetVisualDescendants().OfType<ItemsControl>().First(i => ReferenceEquals(i.ItemsSource, pos.Lines)).FindAncestorOfType<ScrollViewer>()!;
            var total = page.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == pos.TotalText && footer.IsVisualAncestorOf(t));
            var totalBottom = TopIn(window, total) + total.Bounds.Height;
            Assert.True(totalBottom <= window.Height, $"Summe endet bei {totalBottom:0} von {window.Height:0}");
            // Hinweise und Rabattkarte stehen im rollenden Bereich unter den Zeilen; der Fuß trägt nur die Summe.
            Assert.True(lines.Bounds.Height >= 100, $"Rollbereich {lines.Bounds.Height:0} px");
            Assert.True(lines.Extent.Height > lines.Viewport.Height, "Der Bereich rollt.");
            var discount = Named<Control>(page, "DiscountPercentBox");
            Assert.True(lines.IsVisualAncestorOf(discount));
            // Die geöffnete Rabattkarte rollt ins Bild.
            Assert.InRange(TopIn(window, discount) + discount.Bounds.Height, TopIn(window, lines), TopIn(window, lines) + lines.Bounds.Height);
            Assert.True(footer.Bounds.Height <= 80, $"Fuß {footer.Bounds.Height:0} px");
            return pos;
        }, stub);
    }

    [Fact]
    public async Task Im_Mindestfenster_mit_Schrift_Gross_bleibt_die_Artikelspalte_offen_wie_gespeichert_und_Bezahlen_rueckt_unter_die_linke_Zone()
    {
        try
        {
            await Render("hell", "kassa-gross-1100", async (window, main) =>
            {
                var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1100);
                window.Height = 680;
                ChooseTextSize(main, TextSize.Large);
                await Pump(Settling);
                await Pump(Settling);
                SaveShot(window, "kassa-gross-1100x680", "hell");
                Assert.True(Width(page, "PageHost") < 1000);

                var header = Named<AccordionHeader>(page, "SalesColumnHeader");
                var left = Named<Control>(page, "CheckoutLeft");
                var pay = Named<Control>(page, "PayColumn");
                // Anzeige und gespeicherte Wahl stimmen überein: offen heißt offen, mit Suchfeld und Reitern.
                Assert.True(shell.Pos.IsSalesColumnOpen);
                Assert.Equal(ExpandCollapseState.Expanded, StateOf(header));
                Assert.True(Width(page, "SalesColumn") >= 232, $"Artikelspalte {Width(page, "SalesColumn")}");
                Assert.True(Named<TextBox>(page, "SalesSearchBox").IsEffectivelyVisible);
                Assert.True(Width(page, "BillColumn") >= 363);
                // Bezahlen steht unter der linken Zone, die Seite rollt.
                Assert.Equal(Left(window, left), Left(window, pay), 1);
                Assert.True(TopIn(window, pay) >= TopIn(window, left) + left.Bounds.Height);
                var scroll = Named<ScrollViewer>(page, "PageScroll");
                Assert.True(scroll.Extent.Height > scroll.Viewport.Height);
                AssertNoSidewaysScroll(page, "1100 Groß");

                // Der Kopf tut, was er zeigt: ein Klick klappt die Spalte zur Leiste zu.
                ClickCenter(window, header);
                await Pump(Settling);
                Assert.False(shell.Pos.IsSalesColumnOpen);
                Assert.Equal(44, Width(page, "SalesColumn"), 1);
                Assert.Equal(ExpandCollapseState.Collapsed, StateOf(header));
                return shell.Pos;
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

    [Fact]
    public Task Scheitert_das_Laden_der_Tagesliste_nennt_die_Zeile_nicht_geladen_statt_0()
    {
        var api = TodayApi();
        return Render("hell", "kassa-zeile-ladefehler", async (window, main) =>
        {
            var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
            await shell.Pos.LoadDayAsync();
            await Pump(Settling);
            var count = Named<TextBlock>(page, "DayRowCount");
            Assert.True(count.IsEffectivelyVisible);

            api.On($"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19", null, System.Net.HttpStatusCode.InternalServerError);
            await shell.Pos.LoadDayAsync();
            await Pump(Settling);

            Assert.False(count.IsEffectivelyVisible);
            var note = Named<TextBlock>(page, "DayRowHits");
            Assert.True(note.IsEffectivelyVisible);
            Assert.Equal(UiText.T("pos.view.dayRowNotLoaded"), note.Text);
            Assert.Contains(UiText.T("pos.view.dayRowNotLoaded"), ControlAutomationPeer.CreatePeerForElement(Named<AccordionHeader>(page, "DayListToggle")).GetName(), StringComparison.Ordinal);
            return shell.Pos;
        }, api);
    }

    [Fact]
    public Task Mausklick_auf_Liste_zeigen_klappt_auf_und_laesst_den_Fokus_im_Suchfeld_ein_Scan_kommt_dort_an() => Render("hell", "kassa-zeile-mausklick", async (window, main) =>
    {
        var (page, shell, _) = await OpenCheckoutWithDayList(window, main);
        var search = Named<TextBox>(page, "PosScanField");

        ClickCenter(window, Named<AccordionHeader>(page, "DayListToggle"));
        await Pump(Settling);
        await Pump(Settling);

        Assert.True(shell.Pos.IsDayListOpen);
        Assert.Same(search, Focused(window));
        window.KeyTextInput("9001234567890");
        await Pump(Settling);
        Assert.Equal("9001234567890", shell.Pos.ScanText);
        Assert.True(shell.Pos.IsDayListOpen);
        return shell.Pos;
    }, TodayApi());

    [Fact]
    public Task Wechsel_auf_Belege_und_zurueck_schliesst_die_aufgeklappte_Liste_die_Rechnung_steht_wieder_da() => Render("hell", "kassa-zeile-reiterwechsel", async (window, main) =>
    {
        var (page, shell, _) = await OpenCheckoutWithDayList(window, main);
        shell.Pos.IsDayListOpen = true;
        await Pump(Settling);
        Assert.False(Named<Control>(page, "BillColumn").IsEffectivelyVisible);

        shell.Pos.ShowReceiptsCommand.Execute(null);
        await Pump(Settling);
        shell.Pos.ShowCheckoutCommand.Execute(null);
        await Pump(Settling);

        Assert.False(shell.Pos.IsDayListOpen);
        Assert.True(Named<Control>(page, "BillColumn").IsEffectivelyVisible);
        return shell.Pos;
    }, TodayApi());

    // Korrektur K2 (T-506): Rabattkarte in der schmalen Rechnung

    [Fact]
    public Task Rabattkarte_in_der_364_px_breiten_Zone_behaelt_ein_bedienbares_Feld_Vorschau_und_Knoepfe_brechen_um_und_der_Titel_ist_nicht_abgeschnitten() =>
        Render("hell", "kassa-rabatt-schmal", async (window, main) =>
        {
            var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1100);
            var pos = shell.Pos;
            window.Height = 680;
            await Pump(Settling);
            pos.EditDiscountCommand.Execute(pos.Lines[0]);
            foreach (var (amount, box, shot) in new[] { (false, "DiscountPercentBox", "kassa-rabatt-schmal-prozent"), (true, "DiscountAmountBox", "kassa-rabatt-schmal-betrag") })
            {
                pos.DiscountInAmount = amount;
                pos.DiscountInput = "25";
                await Pump(Settling);
                await Pump(Settling);
                SaveShot(window, shot, "hell");

                var card = Named<Border>(page, "DiscountCard");
                var field = Named<Control>(page, box);
                var lines = card.FindAncestorOfType<ScrollViewer>()!;
                Assert.True(field.Bounds.Width >= 96, $"{box}: Feld {field.Bounds.Width:0} px breit");
                Assert.InRange(TopIn(window, field), TopIn(window, lines), TopIn(window, lines) + lines.Bounds.Height - field.Bounds.Height);
                var preview = card.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == pos.DiscountPreview);
                Assert.False(string.IsNullOrEmpty(pos.DiscountPreview));
                var buttons = card.GetVisualDescendants().OfType<Button>().Where(b => b.Command == pos.ApplyDiscountCommand || b.Command == pos.CancelDiscountCommand).ToList();
                Assert.Equal(2, buttons.Count);
                foreach (var part in buttons.Cast<Control>().Append(preview))
                {
                    Assert.True(Left(window, part) >= Left(window, card) + 12 - 1, $"{box}: {part} beginnt vor der Karte");
                    Assert.True(Left(window, part) + part.Bounds.Width <= Left(window, card) + card.Bounds.Width - 12 + 1, $"{box}: {part} ragt aus der Karte");
                }

                // Die Vorschau bleibt neben dem Feld, die Knöpfe stehen in der Zeile darunter.
                Assert.True(Left(window, preview) >= Left(window, field) + field.Bounds.Width, $"{box}: Vorschau liegt über dem Feld");
                Assert.True(TopIn(window, preview) < TopIn(window, field) + field.Bounds.Height, $"{box}: Vorschau steht nicht neben dem Feld");
                Assert.All(buttons, b => Assert.True(TopIn(window, b) >= TopIn(window, field) + field.Bounds.Height, $"{box}: {b.Content} steht nicht unter dem Feld"));

                // Die Knöpfe stehen rechtsbündig in der Reihenfolge „Übernehmen“, „Abbrechen“.
                Assert.True(Left(window, buttons[0]) < Left(window, buttons[1]));
                Assert.Equal(Left(window, card) + card.Bounds.Width - 12 - 1, Left(window, buttons[1]) + buttons[1].Bounds.Width, 1.5);
                var title = card.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == pos.DiscountTitle);
                Assert.True(title.TextLayout.WidthIncludingTrailingWhitespace <= title.Bounds.Width + 1, $"{box}: Titel {title.TextLayout.WidthIncludingTrailingWhitespace:0} in {title.Bounds.Width:0} px");
            }

            return pos;
        }, Api().On("GET /api/pos/settings", new PosSettingsDto(20m, false)));

    [Fact]
    public Task Rabattkarte_in_der_560_px_breiten_Zone_bleibt_einzeilig_Feld_Vorschau_und_Knoepfe_stehen_nebeneinander() => Render("hell", "kassa-rabatt-breit", async (window, main) =>
    {
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
        var pos = shell.Pos;
        pos.EditDiscountCommand.Execute(pos.Lines[0]);
        pos.DiscountInput = "25";
        await Pump(Settling);
        await Pump(Settling);

        var card = Named<Border>(page, "DiscountCard");
        var field = Named<Control>(page, "DiscountPercentBox");
        Assert.Equal(560, Width(page, "CheckoutLeft"), 4);
        Assert.True(field.Bounds.Width >= 96, $"Feld {field.Bounds.Width:0} px breit");
        foreach (var button in card.GetVisualDescendants().OfType<Button>().Where(b => b.Command == pos.ApplyDiscountCommand || b.Command == pos.CancelDiscountCommand))
        {
            Assert.True(TopIn(window, button) < TopIn(window, field) + field.Bounds.Height, "Knopf steht in der Zeile des Feldes");
            Assert.True(Left(window, button) >= Left(window, field) + field.Bounds.Width, "Knopf steht rechts vom Feld");
        }

        return pos;
    }, Api().On("GET /api/pos/settings", new PosSettingsDto(20m, false)));

    // Korrektur K3 (T-506): niedrige Fenster mit Hinweisbändern

    /// <summary>
    /// Kassa wie im Handtest: Übungskassa und die Warnung der Test-Signatureinrichtung stehen als Bänder über den Zonen. Das Band „Sie sehen Beispieldaten“ der Shell zeigt der
    /// Test nicht, und das Fenster lässt sich nicht niedriger als 680 px stellen; an seiner Stelle macht eine zweite Warnung der Kasse das Warnband um zwei Zeilen höher.
    /// </summary>
    private static StubApi BandsApi(BillDto parked) => TodayApi()
        .On("GET /api/pos/registers", new List<CashRegisterDto>
        {
            SpaSample.Register with
            {
                IsPractice = true,
                PaymentMethods = [.. Enum.GetValues<PaymentMethod>()],
                Warnings =
                [
                    "Test-Signatureinrichtung: nicht für den Echtbetrieb. Vor dem Start eine zertifizierte Signatureinrichtung anbinden, "
                    + "Kassa und Signatureinrichtung in FinanzOnline registrieren und den Startbeleg mit der BMF-Belegcheck-App prüfen.",
                    "Zweite Warnung an der Stelle des Bandes „Sie sehen Beispieldaten“: Sie nimmt den Zonen der Kassa dieselbe Höhe wie das Band der Shell, "
                    + "das dieser Test nicht zeigen kann, und füllt dafür zwei weitere Zeilen im Warnband über den drei Zonen.",
                ],
            },
        })
        .On($"GET /api/pos/registers/{SpaSample.Register.Id}/bills", new List<BillDto> { parked })
        .On($"GET /api/pos/bills/{parked.Id}", parked)
        .On($"POST /api/pos/bills/{SpaSample.BillId}/checkout", SpaSample.Receipt());

    private static BillDto ParkedGuest() => SpaSample.Bill() with { Id = Guid.NewGuid(), CustomerName = "Zora Parkgast" };

    /// <summary>Rechnung der Laufkundschaft mit einem Artikel, wie im Handtest: kein Gast, also kein Pakethinweis über den Zahlungsfeldern.</summary>
    private static BillDto WalkInBill()
    {
        var article = SpaSample.Bill().Lines[1];
        return SpaSample.Bill() with { Id = Guid.NewGuid(), CustomerId = null, CustomerName = null, Lines = [article], Total = 49.80m, Open = 49.80m };
    }

    private static async Task<(PosView Page, ShellViewModel Shell)> OpenCheckoutWithBands(Window window, MainViewModel main, double width, double height)
    {
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: width);
        window.Height = height;
        await shell.Pos.LoadDayAsync();
        await Pump(Settling);
        await Pump(Settling);
        Assert.Single(shell.Pos.OpenBills);
        Assert.True(Named<Control>(page, "PracticeRegisterBand").IsEffectivelyVisible);
        Assert.True(shell.Pos.ShowWarning);
        return (page, shell);
    }

    [Fact]
    public Task Im_niedrigen_Fenster_mit_Baendern_zeigt_Bezahlen_nach_Beleg_und_Wahl_einer_geparkten_Rechnung_Ueberschrift_und_Zahlungsfelder()
    {
        // Wie im Handtest: zwei Rechnungen der Laufkundschaft mit demselben Artikel, eine geparkt, die andere wird bar bezahlt; die Kasse bietet alle Zahlarten.
        var current = WalkInBill();
        var parked = WalkInBill();
        var api = BandsApi(parked)
            .On($"GET /api/pos/bills/{current.Id}", current)
            .On($"POST /api/pos/bills/{current.Id}/checkout", SpaSample.Receipt());
        return Render("hell", "kassa-niedrig-beleg-neu", async (window, main) =>
        {
            var (page, shell) = await OpenPos(window, main, 1100);
            window.Height = 680;
            var pos = shell.Pos;
            await pos.OpenBillCommand.ExecuteAsync(current);
            await Pump(Settling);
            await Pump(Settling);
            Assert.Equal(current.Id, pos.Bill?.Id);
            Assert.True(Named<Control>(page, "PracticeRegisterBand").IsEffectivelyVisible);
            Assert.True(pos.ShowWarning);
            SaveShot(window, "kassa-niedrig-ablauf-1-rechnung", "hell");

            pos.Payments.First(p => p.Method == PaymentMethod.Cash).Amount = "49,80";
            await pos.PayCommand.ExecuteAsync(null);
            await Pump(Settling);
            await Pump(Settling);
            Assert.NotNull(pos.Receipt);
            SaveShot(window, "kassa-niedrig-ablauf-2-beleg", "hell");
            // Mit dem Beleg ist die Zone höher als 420 px: Der Knopfblock steht fest am Fuß der Belegkarte, dem Beleg bleiben 200 px, die Seite rollt die Knöpfe ins Bild (T-506, K6).
            var zone = Named<Control>(page, "CheckoutLeft");
            Assert.True(zone.Bounds.Height > 421, $"Zone mit Beleg {zone.Bounds.Height:0}");
            await AssertReceiptButtonsInView(window, page, "1100×680 mit Bändern", minReceipt: 200, byScrollingPage: true);
            SaveShot(window, "kassa-niedrig-ablauf-2-beleg-gerollt", "hell");

            // Name der geparkten Rechnung tippen, Pfeil nach unten, Enter. Keine Größenänderung dazwischen.
            var search = Named<TextBox>(page, "PosScanField");
            pos.ScanText = "Lauf";
            search.Focus();
            await Pump(Settling);
            Press(window, PhysicalKey.ArrowDown);
            await Pump(Settling);
            Press(window, PhysicalKey.Enter);
            await Pump(Settling);
            await Pump(Settling);
            Assert.Equal(parked.Id, pos.Bill?.Id);
            SaveShot(window, "kassa-niedrig-ablauf-3-geparkte-rechnung", "hell");
            // Ohne Beleg gilt wieder die Mindesthöhe der Zonen.
            Assert.Equal(420, zone.Bounds.Height, 1.0);

            var pay = Named<Border>(page, "PayColumn");
            var fields = Named<ScrollViewer>(page, "PayScroll");
            var note = Named<TextBlock>(page, "PayFooterNote");
            var measures = $"Karte {pay.Bounds.Height:0} (gewünscht {pay.DesiredSize.Height:0}), Felder {fields.Bounds.Height:0}, Hinweis endet {TopIn(window, note) + note.Bounds.Height:0}, Karte endet {TopIn(window, pay) + pay.Bounds.Height:0}";
            // Die Anordnung folgt der Messung: Die Karte ist so hoch, wie sie es zuletzt gewünscht hat.
            Assert.True(Math.Abs(pay.Bounds.Height - pay.DesiredSize.Height) <= 1, measures);
            Assert.True(fields.IsEffectivelyVisible && fields.Bounds.Height >= 120, measures);
            Assert.True(TopIn(window, note) + note.Bounds.Height <= TopIn(window, pay) + pay.Bounds.Height, measures);
            var heading = pay.GetVisualDescendants().OfType<TextBlock>().First(t => t.Classes.Contains("h2") && t.IsEffectivelyVisible);
            Assert.True(TopIn(window, heading) >= TopIn(window, pay), measures);
            return pos;
        }, api);
    }

    [Fact]
    public Task Im_niedrigen_Fenster_mit_Baendern_behalten_die_Zonen_420_px_Hoehe_und_die_Seite_rollt_bei_genug_Hoehe_rollt_sie_nicht()
    {
        return Render("hell", "kassa-niedrig-rechnung", async (window, main) =>
        {
            var (page, shell) = await OpenCheckoutWithBands(window, main, 1100, 680);
            SaveShot(window, "kassa-niedrig-rechnung-1100", "hell");
            var scroll = Named<ScrollViewer>(page, "PageScroll");
            var left = Named<Control>(page, "CheckoutLeft");
            var sales = Named<Control>(page, "SalesColumn");
            var lines = page.GetVisualDescendants().OfType<ItemsControl>().First(i => ReferenceEquals(i.ItemsSource, shell.Pos.Lines)).FindAncestorOfType<ScrollViewer>()!;
            var low = $"Seite {scroll.Viewport.Height:0}, Inhalt {scroll.Extent.Height:0}, links {left.Bounds.Height:0}, Artikel {sales.Bounds.Height:0}, Zeilen {lines.Bounds.Height:0}";
            Assert.True(left.Bounds.Height >= 420 && sales.Bounds.Height >= 420, low);
            Assert.True(lines.Bounds.Height >= 60, low);
            Assert.True(scroll.Extent.Height > scroll.Viewport.Height + 1, low);

            // Rabatt über der Grenze: Freigeber und PIN stehen mit der Rabattkarte im rollenden Bereich; mit dem Fokus (Tab aus dem Rabattfeld) rollen sie ins Bild (T-506, K5).
            var pos = shell.Pos;
            pos.EditDiscountCommand.Execute(pos.Lines[0]);
            pos.DiscountInput = "25";
            await Pump(Settling);
            await Pump(Settling);
            Assert.True(pos.NeedsApproval);
            SaveShot(window, "kassa-niedrig-rabattfreigabe-1100", "hell");
            var approver = Named<Control>(page, "DiscountApproverBox");
            var pin = Named<Control>(page, "DiscountApprovalPinBox");
            var opened = $"nach dem Öffnen: Rollbereich {TopIn(window, lines):0} bis {TopIn(window, lines) + lines.Bounds.Height:0}, Freigeber {TopIn(window, approver):0} bis {TopIn(window, approver) + approver.Bounds.Height:0}";
            Assert.True(lines.IsVisualAncestorOf(approver) && lines.IsVisualAncestorOf(pin), opened);
            foreach (var field in new[] { approver, pin })
            {
                field.Focus(NavigationMethod.Tab);
                await Pump(Settling);
                var approval = $"{opened}; mit Fokus: Rollbereich {TopIn(window, lines):0} bis {TopIn(window, lines) + lines.Bounds.Height:0} (Inhalt {lines.Extent.Height:0}), Feld {TopIn(window, field):0} bis {TopIn(window, field) + field.Bounds.Height:0}, Fenster {window.Height:0}, Seite rollt um {scroll.Offset.Y:0}";
                Assert.True(TopIn(window, field) >= TopIn(window, lines) - 1 && TopIn(window, field) + field.Bounds.Height <= TopIn(window, lines) + lines.Bounds.Height + 1, approval);
                Assert.True(TopIn(window, field) + field.Bounds.Height <= window.Height, approval);
            }

            SaveShot(window, "kassa-niedrig-rabattfreigabe-fokus-1100", "hell");

            pos.CancelDiscountCommand.Execute(null);
            await Pump(Settling);

            window.Width = 1366;
            window.Height = 728;
            await Pump(Settling);
            await Pump(Settling);
            SaveShot(window, "kassa-niedrig-rechnung-1366", "hell");

            // Genug Höhe: die Zonen füllen die Seite, nichts rollt, die Summe steht unten.
            window.Height = 900;
            await Pump(Settling);
            await Pump(Settling);
            Assert.True(scroll.Extent.Height <= scroll.Viewport.Height + 1, $"Seite {scroll.Viewport.Height:0}, Inhalt {scroll.Extent.Height:0}");
            Assert.True(left.Bounds.Height > 420);
            Assert.Equal(TopIn(window, scroll) + scroll.Bounds.Height - 16, TopIn(window, left) + left.Bounds.Height, 1.5);
            return shell.Pos;
        }, BandsApi(ParkedGuest())
            .On("GET /api/pos/settings", new PosSettingsDto(20m, false))
            .On($"GET /api/pos/approvers?locationId={SpaSample.LocationId}", new List<QuickSwitchPerson> { new("u-leitung", "Maria Leitner", StaffRole.Manager) }));
    }

    [Fact]
    public Task In_der_364_px_breiten_Zone_ueberlappt_der_Treffertext_der_aufgeklappten_Liste_den_Umschalter_nicht()
    {
        return Render("hell", "kassa-niedrig-treffer", async (window, main) =>
        {
            var (page, shell) = await OpenCheckoutWithBands(window, main, 1100, 680);
            shell.Pos.ScanText = "Zora";
            shell.Pos.IsDayListOpen = true;
            await Pump(Settling);
            await Pump(Settling);
            SaveShot(window, "kassa-niedrig-treffer-1100", "hell");

            var toggle = Named<AccordionHeader>(page, "DayListToggle");
            var hits = Named<TextBlock>(page, "DayRowHits");
            var hide = toggle.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == shell.Pos.DayListToggleText);
            Assert.Equal(UiText.T("pos.view.dayRowHits", new { count = 1 }), hits.Text);
            Assert.True(hits.IsEffectivelyVisible && hide.IsEffectivelyVisible);
            var overlapsAcross = Left(window, hits) + hits.Bounds.Width > Left(window, hide) && Left(window, hits) < Left(window, hide) + hide.Bounds.Width;
            var overlapsDown = TopIn(window, hits) + hits.Bounds.Height > TopIn(window, hide) && TopIn(window, hits) < TopIn(window, hide) + hide.Bounds.Height;
            Assert.False(overlapsAcross && overlapsDown, $"„{hits.Text}“ endet bei {Left(window, hits) + hits.Bounds.Width:0}, „{hide.Text}“ beginnt bei {Left(window, hide):0}");
            Assert.Single(hide.TextLayout.TextLines);

            window.Width = 1366;
            window.Height = 728;
            await Pump(Settling);
            await Pump(Settling);
            SaveShot(window, "kassa-niedrig-treffer-1366", "hell");
            return shell.Pos;
        }, BandsApi(ParkedGuest()));
    }
}
