using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Seitenleiste „Gutschein suchen“ der Kassa (T-284): Fokus, Esc und die Wahl per Tastatur.</summary>
public sealed partial class ViewTests
{
    [Fact]
    public Task Kassa_Gutschein_suchen_setzt_den_Fokus_ins_Suchfeld_Esc_gibt_ihn_zurueck_und_Enter_uebernimmt_den_Treffer()
    {
        var hit = new VoucherSearchHit(Guid.NewGuid(), "••••9RDT", VoucherKind.MultiPurpose, 37.40m, "EUR", null, "Markus Steiner", "Anna Berger",
            new DateOnly(2027, 6, 30), false, null, true, new DateOnly(2026, 9, 12));
        var voucher = new VoucherDto(hit.Id, "K7QM-2XPA-9RDT", VoucherKind.MultiPurpose, 50m, 37.40m, null, VoucherStatus.Active, null);
        var stub = Api()
            .On($"GET /api/pos/vouchers/search?q=&customerId={SpaSample.Paying.CustomerId}", new VoucherSearchResult([hit], 1))
            .On($"POST /api/pos/vouchers/{hit.Id}/pick", voucher)
            .On($"GET /api/pos/vouchers/{voucher.Code}", voucher);
        return Render("hell", "kassa-gutschein-suche", async (window, main) =>
        {
            await SignedInCalendar(main);
            var shell = (ShellViewModel)main.Content!;
            await shell.CheckoutAsync(SpaSample.Paying);
            await Pump(Settling);
            var open = PosPage(window).GetVisualDescendants().OfType<Button>().Single(b => b.Name == "VoucherSearchButton" && b.IsEffectivelyVisible);
            var panel = Named<SidePanel>(window, "VoucherSearchPanel");
            var focus = TopLevel.GetTopLevel(window)!.FocusManager!;
            open.Focus();

            Press(window, PhysicalKey.Enter, RawInputModifiers.None);
            await Pump(Settling);
            Assert.True(panel.IsOpen && panel.IsEffectivelyVisible);
            Assert.Equal("VoucherSearchBox", (focus.GetFocusedElement() as Control)?.Name);

            Press(window, PhysicalKey.Escape, RawInputModifiers.None);
            await Pump(Settling);
            Assert.False(panel.IsOpen);
            Assert.Same(open, focus.GetFocusedElement());

            Press(window, PhysicalKey.Enter, RawInputModifiers.None);
            await Pump(Settling);
            Press(window, PhysicalKey.ArrowDown, RawInputModifiers.None);
            await Pump(Settling);
            Assert.True(panel.IsOpen, "Pfeil nach unten wählt nur");
            Press(window, PhysicalKey.Enter, RawInputModifiers.None);
            await Pump(Settling);

            Assert.False(panel.IsOpen);
            Assert.Equal(voucher.Code, shell.Pos.Payments.Single(p => p.IsVoucher).VoucherCode);
            return shell.Pos;
        }, stub);
    }

    [Fact]
    public Task Kassa_Gutschein_suchen_laesst_Bezahlen_neben_der_Leiste_sichtbar()
    {
        var hit = new VoucherSearchHit(Guid.NewGuid(), "••••9RDT", VoucherKind.MultiPurpose, 100m, "EUR", null, "Markus Steiner", "Anna Berger",
            new DateOnly(2027, 6, 30), false, null, true, new DateOnly(2026, 9, 12));
        var stub = Api().On($"GET /api/pos/vouchers/search?q=&customerId={SpaSample.Paying.CustomerId}", new VoucherSearchResult([hit], 1));
        return Render("hell", "kassa-gutschein-suche-bezahlen", async (window, main) =>
        {
            await SignedInCalendar(main);
            var shell = (ShellViewModel)main.Content!;
            await shell.CheckoutAsync(SpaSample.Paying);
            await Pump(Settling);

            shell.Pos.OpenVoucherSearchCommand.Execute(shell.Pos.Payments.Single(p => p.IsVoucher));
            await Pump(Settling);
            await Pump(Settling);

            var panel = InWindow(window, Named<SidePanel>(window, "VoucherSearchPanel"));
            var pay = InWindow(window, Named<Border>(window, "PayColumn"));
            var page = InWindow(window, Named<ScrollViewer>(window, "PageScroll"));
            var layout = $"Bezahlen {pay}, Seite {page}, Leiste {panel}";
            // Der Anfang von Bezahlen ist ohne Rollen zu sehen, die Leiste deckt nichts davon zu.
            Assert.True(Named<Border>(window, "PayColumn").IsEffectivelyVisible, layout);
            Assert.True(pay.Top >= page.Top && pay.Top <= page.Bottom - 200, layout);
            Assert.True(pay.Right <= panel.Left + 0.5, layout);

            // Im Mindestfenster greift dieselbe Regel wie bei der Rechnungsleiste: Bezahlen steht unter der linken Zone, die Artikelspalte bleibt offen; das Suchfeld bleibt stehen (T-506).
            window.Width = 1100;
            window.Height = 680;
            await Pump(Settling);
            await Pump(Settling);
            Assert.True(Named<TextBox>(window, "PosScanField").IsEffectivelyVisible);
            Assert.True(shell.Pos.IsSalesColumnOpen);
            Assert.True(Named<TextBox>(window, "SalesSearchBox").IsEffectivelyVisible);
            Assert.True(InWindow(window, Named<Border>(window, "PayColumn")).Right <= InWindow(window, Named<SidePanel>(window, "VoucherSearchPanel")).Left + 0.5);
            window.Width = 1440;
            window.Height = 900;
            await Pump(Settling);
            return shell.Pos;
        }, stub);
    }
}
