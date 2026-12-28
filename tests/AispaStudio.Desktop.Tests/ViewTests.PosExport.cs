using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Das Fenster „Kassa-Listen exportieren“ (T-529) am echten Fenster: Menü „Ausgabe“, Aufbau, Scan bei offenem Fenster, Fokus und Bilder.</summary>
public sealed partial class ViewTests
{
    private static readonly CashRegisterDto ExportPracticeRegister = SpaSample.Register with { Id = Guid.NewGuid(), Code = "WIEN-2", IsPractice = true };

    private static StubApi PosExportApi() => Api()
        .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register, ExportPracticeRegister })
        .On($"GET /api/pos/articles/by-barcode?code={ScannedCode}", SpaSample.Articles[1])
        .On($"GET /api/pos/locations/{SpaSample.LocationId}/export?list=revenue-days&from=2025-01-01&until=2026-10-19&format=xlsx",
            new { errors = new Dictionary<string, string[]> { ["from"] = ["Höchstens ein Jahr auf einmal."] } }, System.Net.HttpStatusCode.BadRequest);

    private static async Task<PosExportDialogViewModel> OpenPosExport(Window window, MainViewModel main, Control page, string? menuShot = null, string theme = "hell")
    {
        var button = Named<Button>(page, "PosOutputButton");
        ClickCenter(window, button);
        await Pump(Settling);
        var item = Assert.Single(((MenuFlyout)button.Flyout!).Items.OfType<MenuItem>(), i => i.Name == "PosExportItem" && i.IsVisible);
        item.Focus();
        await Pump(Settling);
        if (menuShot is not null)
        {
            SaveShot(window, menuShot, theme);
        }

        Press(window, PhysicalKey.Enter);
        await Pump(Settling);
        await Pump(Settling);
        return Assert.IsType<PosExportDialogViewModel>(main.DialogHost.Current);
    }

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Kassa_Listen_exportieren_Scan_bucht_und_exportiert_nichts_Esc_gibt_den_Fokus_zurueck(string theme)
    {
        var stub = PosExportApi();
        return Render(theme, "kassa-listen-exportieren-seite", async (window, main) =>
        {
            var (page, shell) = await OpenPos(window, main, 1920);
            window.Height = 1080;
            await Pump(Settling);
            var dialog = await OpenPosExport(window, main, page, "kassa-listen-exportieren-menue", theme);
            var card = Dialog(window);
            Assert.Equal(600, card.Bounds.Width, 0.5);
            var height = card.Bounds.Height;
            dialog.Choices.Single(c => c.List == "vouchers").IsSelected = true;
            await Pump(Settling);
            Assert.Equal(height, card.Bounds.Height, 0.5);
            SaveShot(window, "kassa-listen-exportieren-gutschein", theme);
            dialog.Choices.Single(c => c.List == "revenue-days").IsSelected = true;
            await Pump(Settling);
            SaveShot(window, "kassa-listen-exportieren", theme);

            var today = dialog.From;
            dialog.From = new DateOnly(2025, 1, 1);
            await dialog.ExportCommand.ExecuteAsync(null);
            await Pump(Settling);
            SaveShot(window, "kassa-listen-exportieren-zeitraumfehler", theme);
            dialog.From = today;
            // Dafür gibt es keine Antwort: der Fehler steht über den Knöpfen.
            await dialog.ExportCommand.ExecuteAsync(null);
            await Pump(Settling);
            SaveShot(window, "kassa-listen-exportieren-fehler", theme);
            window.Width = 1100;
            window.Height = 680;
            await Pump(Settling);
            SaveShot(window, "kassa-listen-exportieren-1100", theme);
            var exports = stub.Calls.Count(c => c.Route.Contains("/export", StringComparison.Ordinal));

            // Scan mit dem Fokus auf „Exportieren“, auf einem Optionsfeld und im Feld „Von“: nichts wird exportiert oder gebucht, auch nicht nach dem Schließen.
            await ScanAnywhere(window);
            card.GetVisualDescendants().OfType<RadioButton>().First(r => r.IsChecked == true).Focus(NavigationMethod.Tab);
            await ScanAnywhere(window);
            var from = dialog.From;
            Named<DateField>(window, "ExportFromField").Focus(NavigationMethod.Pointer);
            await ScanAnywhere(window);
            Assert.Same(dialog, main.DialogHost.Current);
            Assert.Equal(from, dialog.From);

            Press(window, PhysicalKey.Escape);
            await Pump(Settling);
            await Pump(Settling);
            Assert.Null(main.DialogHost.Current);
            Assert.True(Named<Button>(page, "PosOutputButton").IsFocused);
            Assert.Empty(Posts(stub));
            Assert.Equal(exports, stub.Calls.Count(c => c.Route.Contains("/export", StringComparison.Ordinal)));
            Assert.DoesNotContain(stub.Calls, c => c.Route.Contains("by-barcode", StringComparison.Ordinal));
            Assert.Equal("", shell.Pos.ScanText);
            return shell.Pos;
        }, stub);
    }

    [Fact]
    public Task Kassa_Listen_exportieren_im_kleinsten_Fenster_bei_Sehr_gross_zeigt_die_Knoepfe() => WithExtraLargeText(() => Render("hell", "kassa-listen-exportieren-klein-seite", async (window, main) =>
    {
        var (page, shell) = await OpenPos(window, main, 1920);
        ChooseTextSize(main, TextSize.ExtraLarge);
        window.Width = 1100;
        window.Height = 680;
        await Pump(Settling);
        var dialog = await OpenPosExport(window, main, page);
        Assert.All([DialogButton(window, "ConfirmButton"), DialogButton(window, "CancelButton")], button =>
            Assert.True(button.IsEffectivelyVisible && BottomOf(window, button) <= window.Bounds.Height + 0.5));
        SaveShot(window, "kassa-listen-exportieren-klein", "hell");
        dialog.CancelCommand.Execute(null);
        return shell.Pos;
    }, PosExportApi()));
}
