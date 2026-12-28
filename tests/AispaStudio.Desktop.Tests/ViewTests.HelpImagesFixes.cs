using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Korrigierte Handbuchbilder: die Stelle, die das Thema beschreibt, steht im Bild; die Bilder entstehen nur mit AISPA_SCREENSHOTS.</summary>
public sealed partial class ViewTests
{
    /// <summary>Schiebt den scrollenden Inhalt so, dass <paramref name="target"/> nahe am oberen Rand des Bildes steht.</summary>
    private static async Task ScrollCardToTop(Control target, double above = 16)
    {
        var scroll = target.GetVisualAncestors().OfType<ScrollViewer>().First();
        var y = target.TranslatePoint(default, (Visual)scroll.Content!)!.Value.Y;
        scroll.Offset = new Vector(0, Math.Max(0, y - above));
        await Pump(Settling);
    }

    /// <summary>Karte (Klasse <c>card</c>, <c>panelcard</c> oder <c>hint</c>), in der die Beschriftung steht.</summary>
    private static Border CardOf(Control root, string title) =>
        TextIn(root, title).GetVisualAncestors().OfType<Border>().First(b => b.Classes.Contains("card") || b.Classes.Contains("panelcard") || b.Classes.Contains("hint"));

    /// <summary>Die Beispieltage vergeben ihre Nummern bei jedem Aufruf neu: Tag und Überblick des zahlenden Gastes müssen aus demselben Aufruf stammen.</summary>
    private static StubApi PayingSummaryApi()
    {
        var day = SpaSample.CalendarDay();
        var customerId = day.Appointments.First(a => a.CustomerName == SpaSample.Paying.CustomerName).CustomerId;
        return Api()
            .On($"GET /api/locations/{SpaSample.LocationId}/calendar?date=2026-10-19", day)
            .On($"GET /api/customers/{customerId}/summary", SpaSample.Summary(finance: true));
    }

    [Fact]
    public Task Geraete_zeigt_den_Abschnitt_Empfangsgeraet_mit_Name_Standort_und_Abmeldezeit() => Render("hell", "geraete-empfangsgeraet", async (window, main) =>
    {
        await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        shell.SelectedPage = shell.Pages.First(p => p.Page == shell.Devices);
        await shell.Devices.InitializeAsync();
        await Pump(Settling);
        Assert.Equal("Empfang", shell.Devices.DeviceName);
        Assert.NotNull(shell.Devices.DeviceLocation);
        Assert.Contains(window.GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible && b.Content as string == "Diesen PC als Empfangsgerät anmelden");
        await ScrollCardToTop(CardOf(window, "Empfangsgerät"));
        return shell.Devices;
    });

    [Fact]
    public Task Kassa_Beleg_nach_dem_Verkauf_eines_Behandlungsgutscheins_nennt_Ausgestellte_Gutscheine() => Render("hell", "kassa-beleg-gutschein", async (window, main) =>
    {
        await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        await shell.CheckoutAsync(SpaSample.Paying);
        await Pump(Settling);
        shell.Pos.Payments.First(p => p.Method == PaymentMethod.Card).Amount = "89,00";
        await shell.Pos.PayCommand.ExecuteAsync(null);
        await Pump(Settling);
        Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text == "Ausgestellte Gutscheine");

        // T-506, K6: In der schmalen Spalte steht jeder Text des Belegs ganz da (er bricht um) und hält Abstand zum Betrag, auch die Zeile mit dem Gutscheincode.
        var page = window.GetVisualDescendants().OfType<PosView>().First();
        var rows = page.GetVisualDescendants().OfType<Grid>().Where(g => g.IsEffectivelyVisible && g.DataContext is ReceiptRow && g.Children.Count == 2).ToList();
        Assert.Contains(rows, g => g.DataContext is ReceiptRow { Label: var label } && label.Contains("BK7Q-M2XA-9RDT", StringComparison.Ordinal));
        foreach (var row in rows)
        {
            var label = (TextBlock)row.Children[0];
            var value = (TextBlock)row.Children[1];
            var measures = $"„{label.Text}“: Text {label.TextLayout.WidthIncludingTrailingWhitespace:0} breit in {label.Bounds.Width:0}, endet {label.Bounds.Left + label.TextLayout.WidthIncludingTrailingWhitespace:0}, Betrag „{value.Text}“ beginnt {value.Bounds.Left:0}, Zeile {row.Bounds.Width:0}";
            Assert.True(label.TextLayout.WidthIncludingTrailingWhitespace <= label.Bounds.Width + 0.5, $"Abgeschnitten. {measures}");
            Assert.True(value.Bounds.Width == 0 || label.Bounds.Left + label.TextLayout.WidthIncludingTrailingWhitespace + 8 <= value.Bounds.Left + value.Margin.Left + 0.5, $"Kein Abstand zum Betrag. {measures}");
        }

        SaveShot(window, "kassa-beleg-gutschein-1440", "hell");
        return shell.Pos;
    }, Api().On($"POST /api/pos/bills/{SpaSample.BillId}/checkout", VoucherSaleReceipt()));

    /// <summary>Beleg eines Verkaufs wie ihn der Server liefert: der Gutschein steht als Position (Österreich: ohne Ablaufdatum) in Summe, Steuer und Zahlung.</summary>
    private static ReceiptDto VoucherSaleReceipt() => SpaSample.Receipt() with
    {
        Lines = [new($"Gutschein {SpaSample.Paying.TreatmentName}", 1, 89m, TaxCategory.Normal, 20, SpaSample.Revenue, "4000", null)],
        Taxes = [new(TaxCategory.Normal, 20, 89m, 74.17m, 14.83m)],
        Payments = [new(PaymentMethod.Card, 89m, null, null)],
        Total = 89m,
        Change = 0m,
        IssuedVouchers = [new VoucherDto(Guid.NewGuid(), "BK7Q-M2XA-9RDT", VoucherKind.SinglePurpose, 89m, 89m, SpaSample.Paying.TreatmentId, VoucherStatus.Active, null)],
    };
}
