using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Das Lager exportieren (P7): Eintrag im Menü „⋯“ der Kopfzeile, Dialog mit fünf Inhalten, Format und Zeitraum in Hell und Dunkel, gesperrte Liste mit Grund, Toast mit „Ordner öffnen“, Handbuchbilder.</summary>
public sealed partial class ViewTests
{
    private static StubApi StockExportApi(StockExportAvailabilityDto availability) =>
        StockApi().On(StockExportDialogTests.AvailabilityRoute, availability)
            .OnFile($"GET {StockSample.Route("/export?list=levels&format=xlsx")}", [1, 2, 3], "Lagerbestand_2027-03-01.xlsx");

    private static async Task<StockExportDialogViewModel> OpenExportDialog(Window window, MainViewModel main, StockViewModel stock, string? shot = null, string theme = "hell")
    {
        stock.Files = new StockExportDialogTests.PathSaver();
        stock.FolderOpener = new StockExportDialogTests.FakeFolders();
        // Per Befehl statt per Klick: nach einem Klick bleibt der Tooltip des Knopfes im Bild.
        await AssertStockMoreOffers(window, "StockMoreExport", stock.OpenExportCommand);
        _ = stock.OpenExportCommand.ExecuteAsync(null);
        await Pump(Settling);
        await Pump(Settling);
        if (shot is not null)
        {
            SaveShot(window, shot, theme);
        }

        return Assert.IsType<StockExportDialogViewModel>(main.DialogHost.Current);
    }

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Lager_exportieren_Dialog_mit_sieben_Inhalten_und_Format(string theme) => Render(theme, "lager-exportieren-seite", async (window, main) =>
    {
        var (shell, stock) = await OpenStock(window, main);
        var dialog = await OpenExportDialog(window, main, stock, "lager-exportieren", theme);

        var card = Dialog(window);
        Assert.Equal(420, card.Bounds.Width, 0.5);
        Assert.Equal("Lager exportieren", card.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "DialogTitle").Text);
        var radios = card.GetVisualDescendants().OfType<RadioButton>().Where(r => r.IsEffectivelyVisible).ToList();
        radios = [.. radios.Where(r => r.GroupName == "ExportList")];
        Assert.Equal(7, radios.Count);
        Assert.Single(radios, r => r.IsChecked == true);
        Assert.Equal("Excel", Named<RadioButton>(window, "ExportExcel").Content);
        Assert.True(Named<RadioButton>(window, "ExportExcel").IsChecked);
        Assert.False(card.GetVisualDescendants().OfType<DateField>().Any(f => f.IsEffectivelyVisible), "Zeitraum nur bei den Lagerbewegungen");
        Assert.Equal("Exportieren", DialogButton(window, "ConfirmButton").Content);
        dialog.Choices.Single(c => c.List == StockExportDialogViewModel.Movements).IsSelected = true;
        await Pump(Settling);
        Assert.Equal(["ExportFromField", "ExportUntilField"], card.GetVisualDescendants().OfType<DateField>().Where(f => f.IsEffectivelyVisible).Select(f => f.Name));
        dialog.CancelCommand.Execute(null);
        return shell.AdminPage;
    }, StockExportApi(StockExportDialogTests.All()));

    [Fact]
    public Task Lager_exportieren_im_kleinsten_Fenster_bei_Sehr_gross_zeigt_die_Knoepfe() => WithExtraLargeText(() => Render("hell", "lager-exportieren-klein-seite", async (window, main) =>
    {
        var (shell, stock) = await OpenStock(window, main);
        ChooseTextSize(main, TextSize.ExtraLarge);
        await SetMinimumWindow(window, shell);
        var dialog = await OpenExportDialog(window, main, stock, "lager-exportieren-klein");

        // Handtest T-304: Die Knöpfe stehen fest unten, der Inhalt rollt.
        Assert.All([DialogButton(window, "ConfirmButton"), DialogButton(window, "CancelButton")], button =>
        {
            Assert.True(button.IsEffectivelyVisible);
            Assert.True(BottomOf(window, button) <= window.Bounds.Height + 0.5, $"{button.Name} endet bei {BottomOf(window, button):F0}, das Fenster ist {window.Bounds.Height:F0} hoch");
        });

        dialog.CancelCommand.Execute(null);
        return shell.AdminPage;
    }, StockExportApi(StockExportDialogTests.All())));

    [Fact]
    public Task Lager_exportieren_Gesperrtes_nennt_den_Grund() => Render("hell", "lager-exportieren-gesperrt-seite", async (window, main) =>
    {
        var (shell, stock) = await OpenStock(window, main);
        var dialog = await OpenExportDialog(window, main, stock, "lager-exportieren-gesperrt");

        var card = Dialog(window);
        var texts = card.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text).ToList();
        Assert.Contains("Noch keine Zählung an diesem Standort.", texts);
        var count = card.GetVisualDescendants().OfType<RadioButton>().Single(r => r.GroupName == "ExportList" && Avalonia.Automation.AutomationProperties.GetName(r)!.StartsWith("Inventur", StringComparison.Ordinal));
        Assert.False(count.IsEnabled);
        dialog.CancelCommand.Execute(null);
        return shell.AdminPage;
    }, StockExportApi(StockExportDialogTests.WithoutCount()));

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Lager_exportieren_meldet_Gespeichert_mit_Ordner_oeffnen(string theme) => Render(theme, "lager-exportiert-seite", async (window, main) =>
    {
        var (shell, stock) = await OpenStock(window, main);
        var dialog = await OpenExportDialog(window, main, stock);
        dialog.ExportCommand.Execute(null);
        await Pump(Settling);
        await Pump(Settling);

        // Der Toast gehört der Shell: Die Seite gibt ihn an die gemeinsame Instanz, die Shell zeigt ihn unten mit der Aktion.
        Assert.Equal("Gespeichert: Lagerbestand_2027-03-01.xlsx", stock.Toast.Text);
        Assert.Equal("Ordner öffnen", stock.Toast.ActionText);
        Assert.Same(shell.Confirmation, stock.Toast);
        var toast = Named<Border>(window, "ConfirmToast");
        Assert.True(toast.IsEffectivelyVisible);
        Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(toast));
        var text = Named<TextBlock>(window, "ConfirmToastText");
        Assert.Equal("Gespeichert: Lagerbestand_2027-03-01.xlsx", text.Text);
        Assert.Equal("Meldung", AutomationProperties.GetName(text));
        var action = Named<Button>(window, "ConfirmToastAction");
        Assert.True(action.IsEffectivelyVisible);
        Assert.Equal("Ordner öffnen", action.Content);
        SaveShot(window, "lager-exportiert", theme);
        return shell.AdminPage;
    }, StockExportApi(StockExportDialogTests.All()));
}
