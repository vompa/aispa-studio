using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Bild für die Hilfe „Gast anonymisieren“: die Kundenkarte als Inhaberin mit offenem Menü „…“.</summary>
public sealed partial class ViewTests
{
    [Fact]
    public Task Kundenkarte_Gast_anonymisieren_steht_im_Menue_der_Inhaberin() => Render("hell", "kunden-anonymisieren", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        await shell.ShowCustomerAsync(SpaSample.Customers[0].Id);
        await Pump();
        Assert.True(shell.Customers.MayAnonymize);

        var more = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "MoreButton" && b.IsEffectivelyVisible);
        more.Flyout!.ShowAt(more);
        await Pump(Settling);

        var menu = (MenuFlyout)more.Flyout;
        Assert.True(menu.IsOpen);
        var item = menu.Items.OfType<MenuItem>().Single(i => i.Name == "AnonymizeItem");
        Assert.Equal("Gast anonymisieren …", item.Header);
        Assert.True(item.IsVisible);
        return calendar;
    });

    [Fact]
    public Task Kundenkarte_eines_anonymisierten_Gastes_aus_dem_Kalender_bleibt_offen_ohne_Zeile_in_der_Liste() => Render("hell", "kunden-anonymisiert-offen", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;

        await shell.ShowCustomerAsync(EmptyGuest.Id);
        await Pump(Settling);

        Assert.Equal(EmptyGuest.Id, shell.Customers.Selected?.Id);
        Assert.DoesNotContain(shell.Customers.Results, c => c.Id == EmptyGuest.Id);
        var notice = window.GetVisualDescendants().OfType<Control>().Single(c => c.Name == "AnonymizedNotice");
        Assert.True(notice.IsEffectivelyVisible);
        return calendar;
    }, EmptyGuestApi().On("GET /api/customers?search=", new List<CustomerDto> { SpaSample.Customers[0] })
        .On("GET /api/customers/hits?search=&skip=0&take=25", new CustomerSearchPage([SpaSample.Customers[0]], 1)).On($"GET /api/customers/{EmptyGuest.Id}", EmptyGuest with { DeletedAt = new DateTimeOffset(2026, 11, 5, 12, 0, 0, TimeSpan.Zero) }));
}
