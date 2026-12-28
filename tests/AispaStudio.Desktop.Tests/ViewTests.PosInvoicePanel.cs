using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Rechnung mit Empfänger als Seitenleiste der Kassa (T-153): Knöpfe fest im Fuß, ein Formular für „Kassieren“ und „Belege“, Esc bricht ab.</summary>
public sealed partial class ViewTests
{
    private static readonly string[] FooterButtons = [UiText.T("pos.view.addRecipientButton.content"), "Abbrechen"];

    private static readonly (int Width, int Height)[] WindowSizes = [(1100, 680), (1440, 900)];

    private static SidePanel RecipientPanel(Window window) => Named<SidePanel>(window, "RecipientPanel");

    private static Button RecipientButton(Window window, string content) => PosPage(window).GetVisualDescendants().OfType<Button>()
        .First(b => b.Content as string == content && b.IsEffectivelyVisible && b.GetVisualAncestors().Any(a => a is SidePanel));

    private static StubApi PaidStub()
    {
        var receipt = SpaSample.LargeReceipt();
        return Api()
            .On($"POST /api/pos/bills/{SpaSample.BillId}/checkout", receipt)
            .On($"POST /api/pos/receipts/{receipt.Id}/recipient", receipt with { Recipient = SpaSample.Recipient });
    }

    private static async Task<PosViewModel> PayLargeBill(Window window, MainViewModel main)
    {
        await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        await shell.CheckoutAsync(SpaSample.Paying);
        shell.Pos.Payments.First(p => p.Method == PaymentMethod.Card).Amount = "480";
        await shell.Pos.PayCommand.ExecuteAsync(null);
        await Pump(Settling);
        return shell.Pos;
    }

    [Fact]
    public Task Kassa_Rechnung_mit_Empfaenger_zeigt_beide_Fussknoepfe_ganz_bei_1440_mal_900_und_im_Mindestfenster() => Render("hell", "kassa-rechnung-leiste-fuss", async (window, main) =>
    {
        var pos = await PayLargeBill(window, main);
        await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);
        foreach (var (width, height) in WindowSizes)
        {
            window.Width = width;
            window.Height = height;
            await Pump(Settling);
            Assert.True(RecipientPanel(window).IsOpen && RecipientPanel(window).IsEffectivelyVisible, $"Leiste offen bei {width} x {height}");
            var client = ClientRect(window);
            foreach (var content in FooterButtons)
            {
                var rect = InWindow(window, RecipientButton(window, content));
                Assert.True(client.Contains(rect.TopLeft) && client.Contains(rect.BottomRight), $"{content} {rect}, Fenster {client}");
            }
        }

        return pos;
    }, PaidStub());

    [Fact]
    public Task Kassa_Belege_oeffnen_dieselbe_Leiste_fuer_den_Empfaenger() => Render("dunkel", "kassa-belege-rechnung-leiste", async (window, main) =>
    {
        var pos = await PayLargeBill(window, main);
        pos.CloseReceiptCommand.Execute(null);
        pos.ShowReceiptsCommand.Execute(null);
        await pos.LoadReceiptsAsync();
        pos.SelectedReceiptItem = pos.Receipts.First();
        await Pump();
        await pos.StartInvoiceCommand.ExecuteAsync(pos.SelectedReceipt!);
        await Pump(Settling);

        Assert.True(RecipientPanel(window).IsOpen && RecipientPanel(window).IsEffectivelyVisible);
        Assert.True(Named<TextBox>(window, "RecipientNameBox").IsEffectivelyVisible);
        var client = ClientRect(window);
        var rect = InWindow(window, RecipientButton(window, UiText.T("pos.view.addRecipientButton.content")));
        Assert.True(client.Contains(rect.TopLeft) && client.Contains(rect.BottomRight), $"Knopf {rect}, Fenster {client}");
        return pos;
    }, PaidStub());

    [Fact]
    public Task Kassa_Beleg_mit_UID_Nachweis_zeigt_die_Zeilen_auf_dem_Papier_und_ohne_Nachweis_den_Hinweis_darunter()
    {
        var receipt = SpaSample.LargeReceipt() with
        {
            Recipient = SpaSample.Recipient,
            RecipientVatCheck = new RecipientVatCheck(SpaSample.At(11, 41), VatIdCheckStatus.Valid, "Beispiel Consulting GmbH", "WAPIAAAAX3RKnNxd"),
        };
        var stub = Api().On($"POST /api/pos/bills/{SpaSample.BillId}/checkout", receipt);
        return Render("hell", "kassa-rechnung-uid-nachweis", async (window, main) =>
        {
            var pos = await PayLargeBill(window, main);
            var proof = VisibleTexts(Named<Control>(window, "RecipientProof"));
            var noteVisible = Named<TextBlock>(window, "VatIdUnverifiedNote").IsEffectivelyVisible;
            SaveShot(window, "kassa-rechnung-uid-nachweis", "hell");

            Assert.Equal(["UID geprüft am 19.10.2026 (VIES): gültig", "Abfragenummer: WAPIAAAAX3RKnNxd"], proof);
            Assert.False(noteVisible);
            return pos;
        }, stub);
    }

    [Fact]
    public Task Kassa_Esc_schliesst_die_Rechnungsleiste_ohne_Aufruf_und_der_Fokus_kehrt_zum_Knopf_zurueck()
    {
        var stub = PaidStub();
        return Render("hell", "kassa-rechnung-leiste-esc", async (window, main) =>
        {
            var pos = await PayLargeBill(window, main);
            var start = Named<Button>(window, "StartInvoiceButton");
            start.Focus();
            await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);
            await Pump(Settling);
            var focus = TopLevel.GetTopLevel(window)!.FocusManager!;
            Assert.True(focus.GetFocusedElement() is Control inside && inside.GetVisualAncestors().Any(a => a.Equals(RecipientPanel(window))), "Fokus in der Leiste");
            var callsBefore = stub.Calls.Count;

            Press(window, PhysicalKey.Escape, RawInputModifiers.None);
            await Pump(Settling);

            Assert.False(pos.IsInvoicing);
            Assert.False(RecipientPanel(window).IsOpen);
            Assert.Equal(callsBefore, stub.Calls.Count);
            Assert.Same(start, focus.GetFocusedElement());
            return pos;
        }, stub);
    }

    // T-408: Fällt um, wenn die Leiste während der Rückfrage verschwindet oder der Fokus nach „Weiter bearbeiten“ nicht im selben Feld steht.
    [Fact]
    public Task Kassa_Esc_mit_Eingaben_fragt_und_die_Rechnungsleiste_bleibt_dabei_stehen()
    {
        var stub = PaidStub();
        return Render("hell", "kassa-rechnung-leiste-esc-eingaben", async (window, main) =>
        {
            var pos = await PayLargeBill(window, main);
            await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);
            pos.RecipientName = "Lac SA";
            await Pump(Settling);
            var before = Focused(window);

            Press(window, PhysicalKey.Escape);
            await Pump(Settling);
            var question = Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current);
            Assert.True(RecipientPanel(window) is { IsOpen: true, IsEffectivelyVisible: true }, "Die Leiste bleibt hinter der Rückfrage stehen");

            question.CancelCommand.Execute(null);
            await Pump(Settling);
            Assert.True(pos.IsInvoicing);
            Assert.Same(before, Focused(window));
            return pos;
        }, stub);
    }

    [Fact]
    public Task Kassa_Rechnung_Belegliste_zeigt_nach_Weiter_bearbeiten_wieder_den_Beleg_der_Erfassung()
    {
        var first = SpaSample.LargeReceipt();
        var second = first with { Id = Guid.NewGuid(), Number = 1843 };
        var stub = PaidStub().On($"GET /api/pos/registers/{SpaSample.Register.Id}/receipts?date=2026-10-19", new List<ReceiptDto> { first, second });
        return Render("hell", "kassa-rechnung-belegliste", async (window, main) =>
        {
            var pos = await PayLargeBill(window, main);
            pos.ShowReceiptsCommand.Execute(null);
            await pos.LoadReceiptsAsync();
            pos.SelectedReceiptItem = pos.Receipts.First(i => i.Receipt.Id == first.Id);
            await pos.StartInvoiceCommand.ExecuteAsync(pos.SelectedReceipt);
            pos.RecipientName = "Lac SA";
            await Pump(Settling);
            var list = PosPage(window).GetVisualDescendants().OfType<ListBox>().First(l => l.ItemsSource == pos.Receipts);

            for (var attempt = 0; attempt < 2; attempt++)
            {
                var row = list.GetVisualDescendants().OfType<ListBoxItem>().First(i => i.DataContext is ReceiptListItem item && item.Receipt.Id == second.Id);
                ClickCenter(window, row);
                await Pump(Settling);
                Assert.Equal(first.Id, ((ReceiptListItem)list.SelectedItem!).Receipt.Id);
                Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current).CancelCommand.Execute(null);
                await Pump(Settling);
                Assert.Same(pos.SelectedReceiptItem, list.SelectedItem);
                Assert.Equal(first.Id, ((ReceiptListItem)list.SelectedItem!).Receipt.Id);
                Assert.True(pos.IsInvoicing);
            }

            return pos;
        }, stub);
    }

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Kassa_Rechnung_fragt_vor_dem_Uebernehmen_nach_und_zeigt_danach_Rechnung_drucken_mit_dem_Fokus(string theme)
    {
        var stub = PaidStub();
        return Render(theme, "kassa-rechnung-ausgestellt", async (window, main) =>
        {
            var pos = await PayLargeBill(window, main);
            Named<Button>(window, "StartInvoiceButton").Focus();
            await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);
            pos.RecipientName = SpaSample.Recipient.Name;
            pos.SetRecipientAddress(SpaSample.Recipient.Address);
            pos.RecipientVatId = SpaSample.Recipient.VatId!;
            await Pump(Settling);
            Assert.Equal("Beleg Nr. 1842", RecipientPanel(window).Subtitle);
            if (theme == "hell")
            {
                SaveShot(window, "kassa-rechnung-leiste-belegnummer", theme);
            }

            var asking = pos.AddRecipientCommand.ExecuteAsync(null);
            await Pump(Settling);
            var dialog = Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current);
            Assert.Equal(("Empfänger übernehmen?", "Trotzdem übernehmen", "Zurück und prüfen"), (dialog.Title, dialog.ConfirmText, dialog.CancelText));
            Assert.Contains(VisibleTexts(Dialog(window)), t => t.Contains(SpaSample.Recipient.Name, StringComparison.Ordinal));
            if (theme == "hell")
            {
                SaveShot(window, "kassa-rechnung-rueckfrage", theme);
            }

            dialog.CancelCommand.Execute(null);
            await asking;
            await Pump(Settling);
            Assert.True(pos.IsInvoicing && RecipientPanel(window).IsOpen);
            Assert.DoesNotContain(stub.Calls, c => c.Route.EndsWith("/recipient", StringComparison.Ordinal));

            asking = pos.AddRecipientCommand.ExecuteAsync(null);
            await Pump(Settling);
            Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current).ConfirmCommand.Execute(null);
            await asking;
            await Pump(Settling);

            var print = Named<Button>(window, "PrintInvoiceButton");
            Assert.True(print.IsEffectivelyVisible);
            Assert.False(RecipientPanel(window).IsOpen);
            Assert.Equal(1, stub.Calls.Count(c => c.Route.EndsWith("/recipient", StringComparison.Ordinal)));
            var focused = TopLevel.GetTopLevel(window)!.FocusManager!.GetFocusedElement();
            Assert.True(ReferenceEquals(print, focused), $"Fokus: {(focused as Control)?.Name} {focused?.GetType().Name}");
            return pos;
        }, stub);
    }

    [Fact]
    public Task Kassa_Rechnung_bei_1100_mal_680_haelt_das_Papier_breit_und_das_Datum_im_Kopf_ganz() => Render("dunkel", "kassa-rechnung-leiste-schmal", async (window, main) =>
    {
        var pos = await PayLargeBill(window, main);
        await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);
        foreach (var (width, height) in WindowSizes)
        {
            window.Width = width;
            window.Height = height;
            await Pump(Settling);
            var client = ClientRect(window);
            var paper = Named<Border>(PosPage(window).GetVisualDescendants().OfType<ReceiptPaper>().First(), "PaperCard");
            // Im Mindestfenster steht der Beleg unter Suchfeld und Zeile (T-506) und die Seite rollt: das Papier ist ganz breit und seine letzte Zeile erreichbar.
            paper.BringIntoView();
            await Pump(Settling);
            var paperRect = InWindow(window, paper);
            SaveShot(window, $"kassa-rechnung-leiste-{width}", "dunkel");
            Assert.True(paperRect.Width >= 310 && client.Contains(paperRect.TopLeft) && paperRect.Right <= client.Right, $"Papier {paperRect} bei {width} x {height}, Fenster {client}");
            var lastLine = paper.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "FiscalIdText");
            lastLine.BringIntoView();
            await Pump(Settling);
            var (line, view) = (InWindow(window, lastLine), InWindow(window, lastLine.FindAncestorOfType<ScrollViewer>()!));
            Assert.True(line.Top >= view.Top - 0.5 && line.Bottom <= view.Bottom + 0.5 && view.Bottom <= client.Bottom, $"Kassen-ID {line} bei {width} x {height}, Rollbereich {view}");

            var date = PosPage(window).GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == pos.DateText);
            var full = new TextBlock { Text = date.Text, FontSize = date.FontSize, FontFamily = date.FontFamily, FontWeight = date.FontWeight };
            full.Measure(Size.Infinity);
            Assert.True(date.Bounds.Width >= full.DesiredSize.Width - 0.5, $"Datum {date.Bounds.Width} von {full.DesiredSize.Width} bei {width} x {height}");
            var tools = InWindow(window, Named<WrapPanel>(PosPage(window), "PosHeaderTools"));
            Assert.True(tools.Right <= InWindow(window, RecipientPanel(window)).Left + 0.5, $"Werkzeuge {tools} ragen unter die Leiste, bei {width} x {height}");
            var tabs = InWindow(window, Named<Border>(PosPage(window), "PosTabs"));
            Assert.False(InWindow(window, date).Intersects(tabs), $"Datum {InWindow(window, date)} liegt unter den Reitern {tabs}");
        }

        return pos;
    }, PaidStub());
}
