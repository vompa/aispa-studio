using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Darstellung in der Verwaltung und in „Geräte“ (T-442, Paket 5): eine Rollleiste im Absage-Dialog, lesbare Raumnamen, keine leere Zeile im Kartenterminal.</summary>
public sealed partial class ViewTests
{
    [Fact]
    public Task Absage_Dialog_rollt_nur_an_einer_Stelle() => Render("hell", "schliesszeit-absage-eine-leiste", async (window, main) =>
    {
        // Given die Absage mit vielen Terminen und einem langen Text
        var calendar = await SignedInCalendar(main);
        await Pump();
        var asking = main.DialogHost.ShowAsync(done => new CancelClosureDialogViewModel(SamplePreview(6), Vienna, done, Revised));
        await Pump(Settling);
        await Pump(Settling);

        // Then rollt nur der Dialog als Ganzes, weder die Liste noch das Textfeld für sich
        var scrolling = Dialog(window).GetVisualDescendants().OfType<ScrollViewer>()
            .Where(s => s.IsEffectivelyVisible && s.Extent.Height > s.Viewport.Height + 0.5).ToList();
        Assert.Single(scrolling);

        Press(window, Avalonia.Input.PhysicalKey.Escape);
        await Pump();
        Assert.False((await asking).IsConfirmed);
        return calendar;
    });

    [Fact]
    public Task Raumzeile_zeigt_den_Namen_ganz_und_haelt_das_Menue_an_seiner_Stelle() => Render("hell", "standorte-raumzeilen", async (window, main) =>
    {
        // Given die Räume eines Standorts
        var shell = await OpenLocations(window, main);
        var name = window.GetVisualDescendants().OfType<TextBox>().First(t => t.Name == "RoomNameField" && t.Text == "Raum Lavendel");
        name.BringIntoView();
        await Pump(Settling);

        // Then ist das Namensfeld breit genug für den Namen
        Assert.True(name.Bounds.Width >= 150, $"Namensfeld {name.Bounds.Width:F0} breit");

        // When ein Raum geändert wird und dadurch „Speichern“ erscheint, Then bleibt jedes „⋯“ an derselben Stelle
        List<double> MenuPlaces() =>
            [.. window.GetVisualDescendants().OfType<Controls.MoreMenuButton>().Where(m => m.Name == "RoomMoreMenu" && m.IsEffectivelyVisible).Select(m => LeftOf(window, m))];

        var before = MenuPlaces();
        Assert.True(before.Count >= 2);
        name.Text = "Raum Lavendel Süd";
        await Pump(Settling);
        Assert.All(MenuPlaces(), x => Assert.Equal(before[0], x, 0.5));
        return shell.AdminPage;
    }, LocationsApi());

    [Fact]
    public Task Kartenterminal_ohne_Status_laesst_keine_leere_Zeile() => Render("hell", "geraete-terminal-ohne-luecke", async (window, main) =>
    {
        await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        shell.SelectedPage = shell.Pages.First(p => p.Page == shell.Devices);
        await shell.Devices.InitializeAsync();
        await Pump(Settling);

        // Then folgt „Speichern“ im Kartenabstand auf das Auswahlfeld
        var save = Named<Button>(window, "SaveTerminal");
        var card = save.GetVisualAncestors().OfType<Border>().First(b => b.Classes.Contains("card"));
        var choice = card.GetVisualDescendants().OfType<ComboBox>().First(c => c.IsEffectivelyVisible);
        var gap = TopOf(window, save) - TopOf(window, choice) - choice.Bounds.Height;
        Assert.True(gap <= 12, $"Lücke {gap:F0}");
        return shell.Devices;
    });
}
