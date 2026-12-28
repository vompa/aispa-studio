using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// PDF-Ausgaben B (ADR 0092): Unter dem Beleg steht der Knopfblock „A4 drucken · PDF speichern (Bon-Format im Menü) · Per Mail senden“, nach dem Bezahlen und im Reiter „Belege“;
/// der Bondrucker-Knopf „Drucken“ bleibt der erste Knopf.
/// </summary>
public sealed partial class ViewTests
{
    private static void AssertReceiptDocumentBlock(PosView page)
    {
        var visible = page.GetVisualDescendants().OfType<Control>().Where(c => c.IsEffectivelyVisible).ToList();
        var print = Assert.Single(visible.OfType<Button>(), b => b.Name == "PrintButton");
        Assert.Contains(print.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "A4 drucken");
        Assert.Single(visible.OfType<SplitButton>(), b => b.Name == "SaveSplitButton");
        Assert.Single(visible.OfType<Button>(), b => b.Name == "SendButton");
        Assert.DoesNotContain(visible.OfType<Button>(), b => b.Name == "SaveButton");
        Assert.Single(visible.OfType<Button>(), b => b.Name != "PrintButton" && b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "Drucken"));
    }

    /// <summary>
    /// Der Knopfblock des Belegs im Reiter „Kassieren“ steht fest am Fuß der Belegkarte (T-506, K6): Die vier Knöpfe liegen ganz im Fenster und in keinem rollenden Bereich
    /// außer der Seite, und dem Beleg darüber bleiben mindestens <paramref name="minReceipt"/> px. Mit <paramref name="byScrollingPage"/> darf die Seite rollen, um einen Knopf
    /// ins Bild zu bringen (niedriges Fenster).
    /// </summary>
    private static async Task AssertReceiptButtonsInView(Window window, PosView page, string where, double minReceipt, bool byScrollingPage)
    {
        var visible = page.GetVisualDescendants().OfType<Button>().Where(c => c.IsEffectivelyVisible).ToList();
        var buttons = new List<(string Name, Control Button)>
        {
            ("Drucken", visible.First(b => b.Name != "PrintButton" && b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "Drucken"))),
            ("A4 drucken", visible.First(b => b.Name == "PrintButton")),
            ("PDF speichern", page.GetVisualDescendants().OfType<SplitButton>().First(b => b.IsEffectivelyVisible && b.Name == "SaveSplitButton")),
            ("Per Mail senden", visible.First(b => b.Name == "SendButton")),
        };
        var scroll = page.GetVisualDescendants().OfType<ScrollViewer>().First(v => v.Name == "ReceiptScroll");
        var pageScroll = page.GetVisualDescendants().OfType<ScrollViewer>().First(v => v.Name == "PageScroll");
        string Measures() => $"{where}: Fenster {window.Width:0}×{window.Height:0}, Seite rollt um {pageScroll.Offset.Y:0}, Belegbereich {TopIn(window, scroll):0} bis {TopIn(window, scroll) + scroll.Bounds.Height:0} (Inhalt {scroll.Extent.Height:0}), "
            + string.Join(", ", buttons.Select(b => $"{b.Name} {TopIn(window, b.Button):0} bis {TopIn(window, b.Button) + b.Button.Bounds.Height:0}"));
        Assert.True(scroll.Bounds.Height >= Math.Min(minReceipt, scroll.Extent.Height) - 0.5, $"Dem Beleg bleiben weniger als {minReceipt:0} px. {Measures()}");
        foreach (var (name, button) in buttons)
        {
            Assert.DoesNotContain(button.GetVisualAncestors().OfType<ScrollViewer>(), v => v.Name != "PageScroll");
            if (byScrollingPage)
            {
                button.BringIntoView();
                await Pump(Settling);
            }

            var top = TopIn(window, button);
            var bottom = top + button.Bounds.Height;
            Assert.True(top >= TopIn(window, pageScroll) - 0.5 && bottom <= Math.Min(window.Height, TopIn(window, pageScroll) + pageScroll.Bounds.Height) + 0.5, $"„{name}“ liegt nicht ganz im Bild. {Measures()}");
        }
    }

    [Fact]
    public Task Kassa_Given_bezahlt_When_Beleg_angezeigt_Then_Knopfblock_unter_dem_Beleg() =>
        Render("hell", "kassa-beleg-als-pdf", async (window, main) =>
        {
            await SignedInCalendar(main);
            var shell = (ShellViewModel)main.Content!;
            await shell.CheckoutAsync(SpaSample.Paying);
            await Pump(Settling);
            shell.Pos.Payments.First(p => p.Method == AispaStudio.Contracts.PaymentMethod.Card).Amount = "89,00";
            await shell.Pos.PayCommand.ExecuteAsync(null);
            await Pump(Settling);

            var page = window.GetVisualDescendants().OfType<PosView>().First();
            AssertReceiptDocumentBlock(page);
            // Der Knopfblock steht fest am Fuß der Belegkarte, der Beleg rollt darüber; nichts muss rollen.
            await AssertReceiptButtonsInView(window, page, "1440×900", minReceipt: 200, byScrollingPage: false);
            SaveShot(window, "kassa-beleg-knoepfe-1440", "hell");

            // Tab folgt der Lesereihenfolge: Beleg schließen, „Rechnung mit Empfänger“, dann der Knopfblock am Fuß.
            var close = page.GetVisualDescendants().OfType<ScrollViewer>().First(v => v.Name == "ReceiptScroll").GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible);
            close.Focus(NavigationMethod.Tab);
            var order = new List<string>();
            for (var step = 0; step < 8 && order.LastOrDefault() != "SendButton"; step++)
            {
                Press(window, PhysicalKey.Tab);
                await Pump(Settling);
                var stop = (Focused(window) as Visual)?.GetSelfAndVisualAncestors().OfType<Control>().FirstOrDefault(c => c.Name is "StartInvoiceButton" or "PrintButton" or "SaveSplitButton" or "SendButton")?.Name;
                if (stop is not null && order.LastOrDefault() != stop)
                {
                    order.Add(stop);
                }
            }

            Assert.Equal(["StartInvoiceButton", "PrintButton", "SaveSplitButton", "SendButton"], order);

            // Für das Handbuchbild wieder der Zustand nach dem Bezahlen: Fokus im Suchfeld, kein Tooltip, Beleg von oben.
            Named<TextBox>(page, "PosScanField").Focus();
            page.GetVisualDescendants().OfType<ScrollViewer>().First(v => v.Name == "ReceiptScroll").Offset = default;
            await Pump(Settling);
            return shell.Pos;
        }, Api());

    [Fact]
    public Task Kassa_Given_Reiter_Belege_When_Beleg_gewaehlt_Then_Knopfblock_unter_dem_Beleg() =>
        Render("hell", "kassa-belege-als-pdf", async (window, main) =>
        {
            await SignedInCalendar(main);
            var shell = (ShellViewModel)main.Content!;
            var pos = shell.Pos;
            await shell.CheckoutAsync(SpaSample.Paying);
            await Pump(Settling);
            pos.ShowReceiptsCommand.Execute(null);
            await pos.LoadReceiptsAsync();
            pos.SelectedReceiptItem = pos.Receipts.First();
            await Pump(Settling);

            AssertReceiptDocumentBlock(window.GetVisualDescendants().OfType<PosView>().First());
            return pos;
        }, Api());
}
