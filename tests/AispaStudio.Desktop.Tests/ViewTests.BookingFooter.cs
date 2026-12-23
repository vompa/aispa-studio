using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>A4 (B7, B13): „Neuer Termin“ hat die Meldung und „Termin buchen“ fest im Fuß der Seitenleiste (design.md 5.1) und legt den Knopf unter den Text.</summary>
public sealed partial class ViewTests
{
    [Fact]
    public Task Neuer_Termin_zeigt_nach_Zeitraum_ist_belegt_Meldung_und_Termin_buchen_ganz_im_sichtbaren_Bereich() => Render("hell", "kalender-termin-fuss", async (window, main) =>
    {
        window.Height = 700;
        var calendar = await SignedInCalendar(main);
        calendar.StartBookingAt(10, calendar.Hours.Single(h => h.Label == "12:00").Top + 1);
        calendar.Booking!.ShowNewCustomer = true;
        calendar.Booking.Error = "Zeitraum ist belegt.";
        await Pump();

        var panel = SidePanelOf(window);
        var bar = panel.GetVisualDescendants().OfType<InfoBar>().Single(b => b.IsEffectivelyVisible && b.Message == "Zeitraum ist belegt.");
        var book = panel.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && b.Content as string == "Termin buchen");
        var rail = window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PanelRail");
        var railTop = BoundsIn(rail, window).Top;

        // Beide liegen ganz im Fenster und über der Reiterleiste, ohne dass der Inhalt gescrollt wurde.
        Assert.True(BoundsIn(bar, window).Bottom <= railTop + 0.5, $"Meldung endet bei {BoundsIn(bar, window).Bottom}, Reiterleiste beginnt bei {railTop}");
        Assert.True(BoundsIn(book, window).Bottom <= railTop + 0.5, $"Knopf endet bei {BoundsIn(book, window).Bottom}, Reiterleiste beginnt bei {railTop}");
        Assert.True(BoundsIn(bar, window).Top >= 0 && BoundsIn(book, window).Top >= 0);
        Assert.True(BoundsIn(bar, window).Bottom <= BoundsIn(book, window).Top + 0.5, "Die Meldung steht über dem Knopf");
        // Fest im Fuß: nicht im scrollenden Inhalt.
        Assert.DoesNotContain(book.GetVisualAncestors(), a => a is ScrollViewer);
        Assert.DoesNotContain(bar.GetVisualAncestors(), a => a is ScrollViewer);
        return calendar;
    });

    [Fact]
    public Task Neuer_Termin_legt_Freie_Zeit_suchen_unter_den_Text_der_Spalte() => Render("hell", "kalender-termin-spalte-knopf", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        calendar.StartBookingAt(10, calendar.Hours.Single(h => h.Label == "12:00").Top + 1);
        await Pump();

        var panel = SidePanelOf(window);
        var text = panel.GetVisualDescendants().OfType<TextBlock>().Single(t => t.IsEffectivelyVisible && t.Text == calendar.Booking!.ColumnScopeText);
        var search = panel.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && Equals(b.Content, "Freie Zeit suchen"));

        Assert.True(BoundsIn(search, window).Top >= BoundsIn(text, window).Bottom - 0.5, "Der Knopf steht unter dem Text, nicht daneben");
        Assert.True(BoundsIn(text, window).Width >= BoundsIn(search, window).Width, "Der Text hat die ganze Breite");
        return calendar;
    });

    [Fact]
    public Task Neuer_Termin_legt_Trotzdem_buchen_unter_die_Warnung_zur_Oeffnungszeit() => Render("hell", "kalender-termin-geschlossen", async (window, main) =>
    {
        // Given ein neuer Termin; When der Beginn außerhalb der Öffnungszeit liegt
        var calendar = await SignedInCalendar(main);
        calendar.StartBookingAt(10, calendar.Hours.Single(h => h.Label == "12:00").Top + 1);
        calendar.Booking!.StartText = "23:00";
        await Pump();

        // Then steht der Knopf unter dem Warntext: Daneben bliebe dem Text in der schmalen Seitenleiste ein Wort je Zeile.
        Assert.NotNull(calendar.Booking.OutsideHours);
        var panel = SidePanelOf(window);
        var bar = panel.GetVisualDescendants().OfType<InfoBar>().Single(b => b.IsEffectivelyVisible && b.Message == calendar.Booking.OutsideHours);
        var text = bar.GetVisualDescendants().OfType<TextBlock>().Single(t => t.IsEffectivelyVisible && t.Text == calendar.Booking.OutsideHours);
        var anyway = bar.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && Equals(b.Content, "Trotzdem buchen"));
        Assert.True(BoundsIn(anyway, window).Top >= BoundsIn(text, window).Bottom - 0.5, "Der Knopf steht unter dem Text, nicht daneben");
        Assert.True(BoundsIn(text, window).Width >= BoundsIn(anyway, window).Width, $"Der Text ist {BoundsIn(text, window).Width:0} px breit");
        return calendar;
    });

    [Fact]
    public Task Buchen_mit_ungueltigem_Datum_zeigt_das_fokussierte_Feld_ganz_im_Rollbereich_auch_bei_niedrigem_Fenster() => Render("hell", "kalender-termin-fehlerfokus", async (window, main) =>
    {
        // T-162: Der Fehler im Fuß lässt den Rollbereich schrumpfen, während das Feld in den Blick geholt wird.
        window.Width = 1100;
        window.Height = 680;
        var calendar = await SignedInCalendar(main);
        calendar.StartBooking(calendar.Columns[1], 330 * DayLayout.PixelsPerMinute);
        calendar.Booking!.CustomerQuery = "mül";
        await Pump();
        calendar.Booking.Customer = calendar.Booking.Customers[0];
        calendar.Booking.Treatment = calendar.Booking.Treatments[0];
        calendar.Booking.DateText = "xx.yy.";
        await Pump(Settling);

        var scroll = Named<ScrollViewer>(window, "PanelScroll");
        calendar.Booking.BookCommand.Execute(null);
        await Pump(Settling);

        Assert.NotNull(calendar.Booking.Error);
        var field = Named<Control>(window, BookingViewModel.DateField);
        var view = BoundsIn(scroll, window);
        var box = BoundsIn(field, window);
        Assert.True(box.Top >= view.Top - 0.5 && box.Bottom <= view.Bottom + 0.5, $"Datumsfeld steht bei {box}, sichtbar ist {view}, Rollversatz {scroll.Offset}");
        return calendar;
    });

    [Fact]
    public Task Neuer_Termin_haelt_das_fokussierte_Notizfeld_im_Rollbereich_wenn_der_Fuss_waechst() => Render("hell", "kalender-termin-notizfokus", async (window, main) =>
    {
        window.Width = 1100;
        window.Height = 680;
        var calendar = await SignedInCalendar(main);
        calendar.StartBooking(calendar.Columns[1], 330 * DayLayout.PixelsPerMinute);
        await Pump(Settling);
        var scroll = Named<ScrollViewer>(window, "PanelScroll");
        var note = Named<TextBox>(window, "BookingNoteBox");
        note.Focus(Avalonia.Input.NavigationMethod.Tab);
        note.BringIntoView();
        await Pump(Settling);

        // Die Warnung lässt den Fuß wachsen; ohne Nachrollen läge das Feld darunter und sein Fokusrahmen über der Warnung.
        calendar.Booking!.StartText = "23:00";
        await Pump(Settling);

        Assert.NotNull(calendar.Booking.OutsideHours);
        var view = BoundsIn(scroll, window);
        var box = BoundsIn(note, window);
        Assert.True(box.Top >= view.Top - 0.5 && box.Bottom <= view.Bottom + 0.5, $"Notizfeld steht bei {box}, sichtbar ist {view}, Rollversatz {scroll.Offset}");
        return calendar;
    });

    /// <summary>E11: Die Hauptaktion der Seitenleiste steht im festen Fuß, ganz im Fenster über der Reiterleiste und nicht im rollenden Inhalt.</summary>
    private static async Task AssertMainButtonInFoot(Window window)
    {
        window.Width = 1920;
        window.Height = 1009;
        await Pump(Settling);
        var panel = SidePanelOf(window);
        var main = Assert.Single(panel.GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible && b.Classes.Contains("primary"));
        var railTop = BoundsIn(Named<Border>(window, "PanelRail"), window).Top;

        Assert.True(BoundsIn(main, window).Top >= 0 && BoundsIn(main, window).Bottom <= railTop + 0.5, $"Knopf liegt bei {BoundsIn(main, window)}, Reiterleiste beginnt bei {railTop}");
        Assert.DoesNotContain(main.GetVisualAncestors(), a => a is ScrollViewer);
    }

    [Fact]
    public Task Paar_und_Spa_Tag_hat_den_Hauptknopf_im_festen_Fuss() => Render("hell", "kalender-paar-fuss", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        calendar.OpenGroupBookingCommand.Execute(null);
        await Pump();
        await AssertMainButtonInFoot(window);
        return calendar;
    });

    [Fact]
    public Task Freie_Zeit_hat_den_Hauptknopf_im_festen_Fuss_sobald_Zeiten_da_sind() => Render("hell", "kalender-freie-zeit-fuss", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        calendar.OpenFreeTimeCommand.Execute(null);
        calendar.FreeTime!.Treatment = calendar.FreeTime.Treatments[0];
        await Pump(Settling);
        Assert.True(calendar.FreeTime.HasSlots);
        await AssertMainButtonInFoot(window);
        return calendar;
    });

    [Fact]
    public Task Sauna_hat_den_Hauptknopf_im_festen_Fuss() => Render("hell", "kalender-sauna-fuss", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        calendar.OpenAreasCommand.Execute(null);
        await Pump();
        await AssertMainButtonInFoot(window);
        return calendar;
    });

    [Fact]
    public Task Eintrag_hat_den_Hauptknopf_im_festen_Fuss() => Render("hell", "kalender-eintrag-fuss", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        calendar.StartBookingAt(10, calendar.Hours.Single(h => h.Label == "10:00").Top + 1);
        Assert.NotNull(calendar.Entry);
        await Pump();
        await AssertMainButtonInFoot(window);
        return calendar;
    });

    [Fact]
    public Task Wunsch_hat_den_Hauptknopf_im_festen_Fuss_sobald_Vorschlaege_da_sind() => Render("hell", "kalender-ki-anfrage-fuss", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        Assert.True(calendar.HandleKey(Key.K, KeyModifiers.Control));
        calendar.Request!.Text = "heute ab 17 Uhr eine kräftige Aromaöl-Massage, nicht bei Marco";
        await calendar.Request.SubmitAsync();
        await Pump(Settling);
        Assert.True(calendar.Request.HasProposals);
        await AssertMainButtonInFoot(window);
        return calendar;
    }, Api().On($"POST /api/locations/{SpaSample.LocationId}/calendar-request", SpaSample.CalendarRequest()));
}
