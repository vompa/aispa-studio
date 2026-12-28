using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using Avalonia.Controls;
using Avalonia.VisualTree;
using static AispaStudio.Desktop.Tests.StockSample;

namespace AispaStudio.Desktop.Tests;

/// <summary>T-510: Bei Standorten mit verschiedenen Währungen hat das Material je Währung ein Preisfeld.</summary>
public sealed partial class ViewTests
{
    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Materialformular_mit_zwei_Waehrungen_speichert_jede_in_ihrem_Feld(string theme)
    {
        var towel = Towel with { Prices = [new("EUR", Towel.UnitCost), new("CHF", null)] };
        var api = StockApi()
            .On("GET /api/stock/items", new List<StockItemDto> { Oil, towel })
            .On($"GET {Route()}", Overview(10m) with { Currencies = ["EUR", "CHF"] })
            .On($"PUT /api/stock/items/{TowelId}", towel);
        return Render(theme, "verwaltung-lager-material-waehrungen", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);
            await stock.Overview.ChangeAsync(TowelId);
            await Pump(Settling);

            var chf = Assert.Single(Named<ItemsControl>(window, "ItemOtherPrices").GetVisualDescendants().OfType<TextBox>());
            Assert.True(Shows(window, "Einkaufspreis netto (EUR)"));
            Assert.True(Shows(window, "Einkaufspreis netto (CHF)"));
            Assert.Equal("", chf.Text);
            Assert.False(stock.HasUnsavedChanges);
            // Ein ungültiger Frankenpreis: der Fokus steht in diesem Feld, nicht beim Euro
            chf.Text = "abc";
            await ClickScrolled(window, "CreateItemButton");
            await Pump(Settling);
            Assert.True(chf.IsFocused);
            chf.Text = "4,5";
            await Pump(Settling);
            Assert.True(stock.HasUnsavedChanges);
            SaveShot(window, "verwaltung-lager-material-waehrungen-formular", theme);
            await ClickScrolled(window, "CreateItemButton");
            await Pump(Settling);

            var sent = System.Text.Json.JsonSerializer.Deserialize<StockItemInput>(Assert.Single(api.Calls, c => c.Route == $"PUT /api/stock/items/{TowelId}").Body!, ApiClient.Json)!;
            // Nur das geänderte Feld geht mit; der Europreis bleibt, wie er ist
            Assert.Equal((null, new StockPriceDto("CHF", 4.5m)), (sent.UnitCost, Assert.Single(sent.Prices!)));
            return shell.AdminPage;
        }, api);
    }
}
