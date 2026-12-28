using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Services;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>T-508: der Hinweis „Nicht auf der Rechnung“ an der Kassa mit offener Rechnung.</summary>
public sealed partial class ViewTests
{
    [Theory]
    [MemberData(nameof(ImageThemes))]
    public async Task Kassa_Hinweis_Nicht_auf_der_Rechnung_steht_lesbar_ueber_der_Rechnung_und_laesst_sich_schliessen(string theme)
    {
        var api = TodayApi();
        try
        {
            await Render(theme, "kassa-hinweis-geschlossen", async (window, main) =>
            {
                var (page, shell, _) = await OpenCheckoutWithDayList(window, main);
                api.Down = true;
                shell.Pos.ScanText = "4012345000001";
                await shell.Pos.ScanCommand.ExecuteAsync(null);
                api.Down = false;
                await Pump(Settling);

                await Pump(Settling);
                var bar = Named<InfoBar>(page, "MissedBar");
                Assert.True(bar.IsEffectivelyVisible);
                Assert.Null(shell.Pos.Error);
                SaveShot(window, "kassa-nicht-auf-der-rechnung", theme);

                var title = bar.GetVisualDescendants().OfType<TextBlock>().First(t => t.IsEffectivelyVisible);
                var normal = title.FontSize;
                new TypeScaleController(new FixedTextSize()).Choose(TextSize.ExtraLarge);
                await Pump(Settling);
                await Pump(Settling);
                SaveShot(window, "kassa-nicht-auf-der-rechnung-sehr-gross", theme);
                Assert.True(title.FontSize > normal, $"{title.FontSize} statt größer als {normal}");
                Assert.All(bar.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible), t => Assert.DoesNotContain(t.TextLayout.TextLines, l => l.HasCollapsed));
                Assert.Empty(CutTexts(window));

                var close = bar.GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("infobar-close"));
                close.Command!.Execute(close.CommandParameter);
                await Pump(Settling);
                Assert.False(bar.IsEffectivelyVisible);
                return shell.Pos;
            }, api);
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
    public Task Kassa_Hinweis_nach_der_Barzahlung_laesst_Beleg_und_Rueckgeld_stehen()
    {
        var api = TodayApi().On($"POST /api/pos/bills/{SpaSample.BillId}/checkout", SpaSample.Receipt());
        return Render("hell", "kassa-beleg-mit-hinweis", async (window, main) =>
        {
            var (page, shell, _) = await OpenCheckoutWithDayList(window, main);
            var gate = new TaskCompletionSource();
            api.Hold($"POST /api/pos/bills/{SpaSample.BillId}/checkout", gate.Task);
            shell.Pos.FillRestCommand.Execute(shell.Pos.Payments.First(p => p.Method == PaymentMethod.Cash));
            var pay = shell.Pos.PayCommand.ExecuteAsync(null);
            var click = shell.Pos.AddArticleByIdAsync(SpaSample.Articles[1].Id);
            gate.SetResult();
            await Task.WhenAll(pay, click);
            await Pump(Settling);

            Assert.NotNull(shell.Pos.Receipt);
            Assert.True(Named<InfoBar>(page, "MissedBar").IsEffectivelyVisible);
            Assert.Null(shell.Pos.Error);
            return shell.Pos;
        }, api);
    }
}
