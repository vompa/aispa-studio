using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Der linke Rand einer Terminkarte trägt die Farbe der behandelnden Person, in jedem Status (Auftraggeber, 27.12.2026, T-501); den Status zeigen Fläche und Symbole.
/// Sperren behalten den grauen Strich, die Hervorhebung der Gruppe den Akzent-Ring.
/// </summary>
public sealed partial class ViewTests
{
    [Theory]
    [InlineData("hell", false)]
    [InlineData("hell", true)]
    [InlineData("dunkel", false)]
    [InlineData("dunkel", true)]
    public Task Kalender_Rand_der_Terminkarte_traegt_die_Personenfarbe_in_jedem_Status(string theme, bool byRoom) =>
        Render(theme, byRoom ? "kalender-rand-personenfarbe-raeume" : "kalender-rand-personenfarbe-team", async (window, main) =>
        {
            var calendar = await SignedInCalendar(main);
            calendar.ByRoom = byRoom;
            calendar.Mark(calendar.Columns.SelectMany(c => c.Items).First(i => i.Title == "Nina Weiss"));
            await Pump();
            AppointmentCard Card(Func<CalendarItem, bool> match) =>
                window.GetVisualDescendants().OfType<AppointmentCard>().First(c => c.IsEffectivelyVisible && c.DataContext is CalendarItem item && match(item));

            // Nicht erschienen (Elif), eingecheckt (Sophie), erledigt und gebucht (Lena): der Rand ist die Farbe der Person, die Fläche die des Status.
            // Lauras eingecheckte Behandlung ist zur Testzeit über der Zeit: Ihre Fläche ist die Warnfarbe (T-526).
            // Tobias ist schon für den Abend eingecheckt: die Fläche „eingecheckt“.
            var noShow = Card(i => i.Title == "Thomas Huber");
            Assert.Equal(Color.Parse(SpaSample.Elif.Color), ColorOf(noShow.BorderBrush));
            Assert.Equal(ColorOf(window, "CritSoftBrush"), ColorOf(noShow.Background));
            var checkedIn = Card(i => i.Title == "Laura Novak");
            Assert.Equal(Color.Parse(SpaSample.Sophie.Color), ColorOf(checkedIn.BorderBrush));
            Assert.Equal(ColorOf(window, "WarnSoftBrush"), ColorOf(checkedIn.Background));
            var early = Card(i => i.Title == "Tobias Wimmer");
            Assert.Equal(Color.Parse(SpaSample.Marco.Color), ColorOf(early.BorderBrush));
            Assert.Equal(ColorOf(window, "StCheckedInBgBrush"), ColorOf(early.Background));
            Assert.Equal(Color.Parse(SpaSample.Lena.Color), ColorOf(Card(i => i.Title == "Markus Steiner").BorderBrush));
            Assert.Equal(Color.Parse(SpaSample.Lena.Color), ColorOf(Card(i => i.Title == "Sabine Gruber").BorderBrush));

            // Die Hervorhebung der Gruppe bleibt der Akzent-Ring.
            var grouped = Card(i => i.Title == "Jakob Weiss");
            Assert.True(grouped.DataContext is CalendarItem { IsGroupHighlighted: true });
            Assert.Equal(ColorOf(window, "AccentBrush"), ColorOf(grouped.BorderBrush));

            // Die Sperre einer Person steht nur in der Teamansicht und behält den grauen Strich.
            if (!byRoom)
            {
                Assert.Equal(ColorOf(window, "LineStrongBrush"), ColorOf(Card(i => i is { IsBlock: true, IsBreak: false }).BorderBrush));
            }

            return calendar;
        }, Api().On($"GET /api/locations/{SpaSample.LocationId}/calendar?date=2026-10-19", WithEarlyGuest()));

    private static CalendarDay WithEarlyGuest()
    {
        var day = SpaSample.CalendarDay();
        return day with { Appointments = [.. day.Appointments.Select(a => a.CustomerName == "Tobias Wimmer" ? a with { Status = AppointmentStatus.CheckedIn } : a)] };
    }
}
