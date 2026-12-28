using AispaStudio.Contracts;
using Avalonia.Controls;

namespace AispaStudio.Desktop.Tests;

/// <summary>T-519: Die Meldungen zum Ausgang einer Zahlung an der Kassa, hell und dunkel.</summary>
public sealed partial class ViewTests
{
    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Kassa_zeigt_offene_Zahlungen_als_Warnung_und_gebuchte_als_Erfolg(string theme)
    {
        var first = SpaSample.Bill();
        var second = first with { Id = Guid.NewGuid(), CustomerName = "Jana Svoboda" };
        var receipt = SpaSample.Receipt();
        var stub = Api().On($"POST /api/pos/bills/{first.Id}/checkout", null, System.Net.HttpStatusCode.ServiceUnavailable)
            .On($"POST /api/pos/bills/{second.Id}/checkout", null, System.Net.HttpStatusCode.ServiceUnavailable)
            .On($"GET /api/pos/bills/{first.Id}", first)
            .On($"GET /api/pos/bills/{second.Id}", second)
            .On($"GET /api/pos/receipts/{receipt.Id}", receipt);
        return Render(theme, "kassa-zahlung-gebucht", async (window, main) =>
        {
            var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
            window.Height = 1080;
            await Pump(Settling);

            async Task Shot(string name)
            {
                await Pump(Settling);
                Assert.True(Named<Control>(page, "UnclearPaymentBar").IsEffectivelyVisible);
                if (Environment.GetEnvironmentVariable("AISPA_SCREENSHOTS") is { Length: > 0 } folder)
                {
                    Directory.CreateDirectory(folder);
                    SaveWindowImage(window, Path.Combine(folder, $"kassa-zahlung-{name}-{theme}.png"));
                }
            }

            async Task Pay()
            {
                shell.Pos.FillRestCommand.Execute(shell.Pos.Payments.First(p => p.Method == PaymentMethod.Cash));
                await shell.Pos.PayCommand.ExecuteAsync(null);
            }

            await Pay();
            Assert.Null(shell.Pos.UnclearAction);
            await Shot("unklar");
            await shell.Pos.LoadDayAsync();
            await Shot("nicht-gebucht");

            stub.On($"GET /api/pos/bills/{second.Id}", second);
            await shell.Pos.ParkBillCommand.ExecuteAsync(null);
            await shell.Pos.OpenBillByIdAsync(second.Id);
            await Pay();
            await shell.Pos.LoadDayAsync();
            Assert.Equal("Rechnung von Markus Steiner öffnen", shell.Pos.UnclearAction);
            await Shot("zwei");

            stub.On($"GET /api/pos/bills/{first.Id}", first with { Status = BillStatus.Settled, ReceiptIds = [receipt.Id] });
            await shell.Pos.LoadDayAsync();
            await Pump(Settling);
            Assert.True(Named<Control>(page, "PaidNoticeBar").IsEffectivelyVisible);
            return shell.Pos;
        }, stub);
    }
}
