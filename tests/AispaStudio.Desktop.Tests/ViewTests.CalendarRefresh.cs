using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Kalender nach geänderten Stammdaten (T-436) und Oberfläche ohne das Modul Online-Buchung (T-435).</summary>
public sealed partial class ViewTests
{
    [Fact]
    public Task Ohne_Online_Buchung_fehlen_Warteliste_und_Online_Zahlungen_und_die_Standortwahl_uebersteht_das_Aktualisieren()
    {
        var api = Api().On("GET /api/system/modules", StandaloneModules)
            .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna, SpaSample.Vienna with { Id = Guid.NewGuid(), Name = "Graz" } });
        return Render("hell", "kalender-ohne-online-buchung", async (window, main) =>
        {
            await SignedInCalendar(main);
            var shell = (ShellViewModel)main.Content!;
            await Pump(Settling);
            var date = Named<Button>(window, "DateButton");
            date.Flyout!.ShowAt(date);
            await Pump(Settling);
            var choice = ((StackPanel)((Flyout)date.Flyout).Content!).GetVisualDescendants().OfType<ComboBox>().First();
            Assert.Same(shell.Calendar.Location, choice.SelectedItem);
            // Der gewählte Standort heißt jetzt anders und ein dritter ist dazugekommen.
            var renamed = SpaSample.Vienna with { Name = "Wien Mitte" };
            api.On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna with { Id = Guid.NewGuid(), Name = "Baden" }, renamed });
            await shell.Calendar.RefreshAsync();
            await Pump(Settling);
            Assert.Equal("Wien Mitte", shell.Calendar.Location?.Name);
            Assert.Same(shell.Calendar.Location, choice.SelectedItem);
            date.Flyout.Hide();

            var menu = (MenuFlyout)Named<SplitButton>(window, "AppointmentSplit").Flyout!;
            menu.ShowAt(Named<SplitButton>(window, "AppointmentSplit"));
            await Pump(Settling);
            Assert.False(Assert.Single(menu.Items.OfType<MenuItem>(), i => Equals(i.Header, "Warteliste ansehen")).IsVisible);
            menu.Hide();

            shell.SelectedPage = shell.Pages.First(p => p.Page == shell.Pos);
            await Pump(Settling);
            var pos = window.GetVisualDescendants().OfType<PosView>().First();
            Assert.False(Named<Button>(pos, "OnlinePaymentsButton").IsVisible);
            shell.SelectedPage = shell.Pages.First(p => p.Page == shell.Calendar);
            await Pump(Settling);
            return shell.Calendar;
        }, api);
    }
}
