using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Jetzt-Linie hinter den Terminkarten und Fußknopf an der Feldkante (Masken-Befunde 23.12.2026).</summary>
public sealed partial class ViewTests
{
    [Fact]
    public Task Jetzt_Linie_liegt_unter_den_Terminkarten_und_markiert_nur_deren_linken_Rand() => Render("hell", "kalender-jetzt-linie", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        await Pump(Settling);

        var card = window.GetVisualDescendants().OfType<Desktop.Controls.AppointmentCard>()
            .First(c => c.DataContext is ViewModels.CalendarItem item && item.Top < calendar.NowTop && item.Top + item.Height > calendar.NowTop);
        var cards = card.GetVisualAncestors().OfType<ItemsControl>().First();
        var column = (Panel)cards.GetVisualParent()!;
        var line = column.Children.OfType<Canvas>().Single(c => c.Name == "ColumnNowLine");
        Assert.True(column.Children.IndexOf(line) < column.Children.IndexOf(cards), "Die Linie wird vor den Karten gezeichnet");

        var host = (Panel)card.GetVisualParent()!;
        var stub = host.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "NowStub");
        var cardBox = BoundsIn(card, window);
        var stubBox = BoundsIn(stub, window);
        Assert.Equal(6, stubBox.Width, 0.5);
        Assert.Equal(cardBox.X, stubBox.X, 1.0);
        Assert.Equal(BoundsIn((Control)line.Children[0], window).Y, stubBox.Y, 0.1);

        // Die runden Kennzeichen an den Karten sind kreisrund.
        var flags = window.GetVisualDescendants().OfType<Border>()
            .Where(b => b.IsEffectivelyVisible && b.Classes.Contains("flag") && !b.Classes.Contains("wide")).ToList();
        Assert.NotEmpty(flags);
        Assert.All(flags, flag => Assert.Equal(flag.Bounds.Width, flag.Bounds.Height, 0.5));
        return calendar;
    });

    [Fact]
    public Task Esc_in_der_Datumswahl_schliesst_die_Auswahl_und_nicht_die_Leiste_rechts() => Render("hell", "kalender-datum-esc", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        calendar.ToggleNowCommand.Execute(null);
        await Pump(Settling);
        Assert.True(calendar.HasPanel);
        var date = Named<Button>(window, "DateButton");
        date.Focus();
        Press(window, PhysicalKey.Enter);
        await Pump(Settling);
        var choice = ((Control)((Flyout)date.Flyout!).Content!).GetVisualDescendants().OfType<ComboBox>().First();
        choice.Focus(NavigationMethod.Tab);
        choice.IsDropDownOpen = true;
        await Pump(Settling);

        Press(window, PhysicalKey.Escape);
        await Pump(Settling);
        Assert.Equal((false, true, true), (choice.IsDropDownOpen, date.Flyout!.IsOpen, calendar.HasPanel));
        Press(window, PhysicalKey.Escape);
        await Pump(Settling);
        Assert.Equal((false, true), (date.Flyout!.IsOpen, calendar.HasPanel));
        Press(window, PhysicalKey.Escape);
        await Pump(Settling);
        Assert.False(calendar.HasPanel);
        return calendar;
    });

    [Fact]
    public Task Knopf_im_Fuss_der_Seitenleiste_reicht_bis_zur_Feldkante_und_liegt_frei_vom_KI_Knopf() => Render("hell", "kalender-fuss-kante", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        calendar.StartBookingAt(10, calendar.Hours.Single(h => h.Label == "12:00").Top + 1);
        await Pump(Settling);

        var panel = SidePanelOf(window);
        var book = panel.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && b.Content as string == "Termin buchen");
        var box = BoundsIn(book, window);
        Assert.Equal(BoundsIn(panel, window).Right - 16, box.Right, 1.5);
        var fab = BoundsIn(Named<Button>(window, "CompanionFab"), window);
        Assert.False(box.Intersects(fab), $"Knopf {box} unter dem KI-Knopf {fab}");
        return calendar;
    });
}
