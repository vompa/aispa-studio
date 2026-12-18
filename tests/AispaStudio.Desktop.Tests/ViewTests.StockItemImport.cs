using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Lagerartikel importieren: Eintrag in der Kopfzeile und im Menü „⋯“, der Dialog mit Fokus auf „Datei wählen“, Vorschau mit Fehlerliste als Text und gesperrtem „Importieren“.</summary>
public sealed partial class ViewTests
{
    [Fact]
    public Task Lager_importieren_Dialog_zeigt_Vorschau_mit_Fehlern_und_sperrt_Importieren() => Render("hell", "lager-importieren-seite", async (window, main) =>
    {
        var (shell, stock) = await OpenStock(window, main);
        Assert.True(Named<Button>(window, "StockImportButton").IsEffectivelyVisible || Named<Button>(window, "StockMoreButton").IsEffectivelyVisible, "Import weder als Knopf noch im Menü ⋯");
        Assert.Same(stock.OpenImportCommand, Named<Button>(window, "StockImportButton").Command);
        stock.FilePicker = new FakeFilePicker { Picked = new PickedBytes("artikel.csv", 30, "Code;Bezeichnung\nA-1;Massageöl\n"u8.ToArray()) };

        _ = stock.OpenImportCommand.ExecuteAsync(null);
        await Pump(Settling);
        var dialog = Assert.IsType<StockItemImportViewModel>(main.DialogHost.Current);
        var card = Dialog(window);
        Assert.Equal(600, card.Bounds.Width, 0.5);
        Assert.Equal("Lagerartikel importieren", card.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "DialogTitle").Text);
        Assert.Same(Named<Button>(window, "ItemImportChooseButton"), Focused(window));
        Assert.True(Named<Button>(window, "ItemImportTemplateButton").IsEffectivelyVisible);
        Assert.False(Named<ImportPreviewPanel>(window, "ItemImportPreview").IsEffectivelyVisible);
        Assert.False(DialogButton(window, "ConfirmButton").IsEffectivelyEnabled);

        await dialog.ChooseFileCommand.ExecuteAsync(null);
        await dialog.CheckCommand.ExecuteAsync(null);
        await Pump(Settling);

        var panel = Named<ImportPreviewPanel>(window, "ItemImportPreview");
        Assert.True(panel.IsEffectivelyVisible);
        var texts = panel.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text).ToList();
        Assert.Contains("Fehler in der Datei", texts);
        Assert.Contains("Zeile 4, Spalte „Mindestbestand“", texts);
        Assert.False(DialogButton(window, "ConfirmButton").IsEffectivelyEnabled);
        Assert.Equal("Importieren", DialogButton(window, "ConfirmButton").Content);
        dialog.CancelCommand.Execute(null);
        return shell.AdminPage;
    }, StockApi()
        .On("POST /api/stock/items/import/preview", StockItemImportTests.Preview(invalid: 1)));
}
