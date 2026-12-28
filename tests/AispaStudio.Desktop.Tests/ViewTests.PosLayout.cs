using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Fluchten der Kassa (Masken-Befunde 23.12.2026, Paket 3): Spalte „Bezahlen“, „Heute abzurechnen“ und Tagesabschluss.</summary>
public sealed partial class ViewTests
{
    [Fact]
    public async Task Kassa_Bezahlen_hat_eine_rechte_Kante_und_Rest_in_einer_Flucht_bei_sehr_grosser_Schrift()
    {
        try
        {
            await Render("hell", "kassa-bezahlen-flucht", async (window, main) =>
            {
                var pos = await OpenBill(window, main);
                ChooseTextSize(main, TextSize.ExtraLarge);
                await Pump(Settling);
                await Pump(Settling);

                var page = PosPage(window);
                var scroll = Named<ScrollViewer>(window, "PayScroll");
                var code = InWindow(window, VisibleNamed<TextBox>(window, "VoucherCodeBox"));
                var pay = InWindow(window, Named<Button>(window, "PayButton"));
                Assert.Equal(pay.Right, code.Right, 1.0);
                var rest = Named<Border>(window, "PayColumn").GetVisualDescendants().OfType<Button>()
                    .Where(b => b.IsEffectivelyVisible && Equals(b.Content, "Rest")).Select(b => InWindow(window, b).Left).ToList();
                Assert.True(rest.Count >= 3 && rest.Max() - rest.Min() < 1, $"Rest-Knöpfe links: {string.Join(", ", rest)}");

                // Am Ende des Rollbereichs steht der Hinweis unter „Trinkgeld“ ganz.
                scroll.ScrollToEnd();
                await Pump(Settling);
                var tip = InWindow(window, Named<FormField>(window, "TipField"));
                Assert.True(tip.Bottom <= InWindow(window, scroll).Bottom + 0.5, $"Trinkgeld bis {tip.Bottom}, Rollbereich bis {InWindow(window, scroll).Bottom}");
                Assert.True(page.IsEffectivelyVisible);
                return pos;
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
    public Task Kassa_Heute_abzurechnen_hat_Gruppenkoepfe_und_Betraege_in_je_einer_Flucht() => Render("hell", "kassa-heute-flucht", async (window, main) =>
    {
        var (page, shell) = await OpenPos(window, main, 1600);
        var column = Named<Border>(window, "TodayColumn");
        var texts = column.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).ToList();

        var heads = texts.Where(t => t.Classes.Contains("group")).Select(t => (t.Text, X: InWindow(window, t).Left)).ToList();
        Assert.True(heads.Count >= 4 && heads.Max(h => h.X) - heads.Min(h => h.X) < 1, $"Köpfe: {string.Join(", ", heads)}");
        var amounts = texts.Where(t => t.Text?.EndsWith('€') == true).Select(t => (t.Text, X: InWindow(window, t).Right)).ToList();
        Assert.True(amounts.Count >= 4 && amounts.Max(a => a.X) - amounts.Min(a => a.X) < 1, $"Beträge: {string.Join(", ", amounts)}");
        Assert.True(page.IsEffectivelyVisible);
        return shell.Pos;
    }, TodayApi());

    [Theory]
    [InlineData(TextSize.Normal)]
    [InlineData(TextSize.ExtraLarge)]
    public async Task Kassa_Tagesabschluss_zeigt_die_Differenz_neben_dem_Bestand_ohne_dass_der_Knopf_springt(TextSize size)
    {
        try
        {
            await Render("hell", $"kassa-abschluss-differenz-neben-{size}", async (window, main) =>
            {
                await SignedInCalendar(main);
                var shell = (ShellViewModel)main.Content!;
                var pos = shell.Pos;
                await shell.CheckoutAsync(SpaSample.Paying);
                await pos.ShowClosingCommand.ExecuteAsync(null);
                ChooseTextSize(main, size);
                await Pump(Settling);
                await Pump(Settling);
                var button = Named<Button>(window, "RunDayClosingButton");

                // Ein leer verlassenes Pflichtfeld meldet den Fehler; er bleibt in der Karte.
                var counted = Named<MoneyField>(window, "CountedCashBox");
                counted.Focus();
                Named<TextBox>(window, "MovementReasonBox").Focus();
                await Pump(Settling);
                Assert.NotNull(counted.Error);
                var card = InWindow(window, button.FindAncestorOfType<Border>()!);
                var message = counted.FindAncestorOfType<FormField>()!.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "PART_MessageText");
                Assert.True(InWindow(window, message).Right <= card.Right, $"Meldung {InWindow(window, message)}, Karte {card}");

                pos.CountedCash = "0";
                await Pump(Settling);
                pos.CountedCash = "";
                await Pump(Settling);
                var empty = InWindow(window, button);
                pos.CountedCash = "356,30";
                await Pump(Settling);

                Assert.Equal(empty.Height, InWindow(window, button).Height);
                var box = InWindow(window, counted);
                var difference = InWindow(window, Named<TextBlock>(window, "CashDifferenceText"));
                Assert.True(difference.Left >= box.Right && difference.Right <= card.Right && difference.Width > 0, $"Differenz {difference}, Feld {box}, Karte {card}");
                Assert.Equal(box.Center.Y, difference.Center.Y, 1.0);
                Assert.Equal(empty.Top - box.Top, InWindow(window, button).Top - box.Top, 0.5);
                return pos;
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
}
