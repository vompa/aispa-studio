using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using Avalonia;
using Avalonia.Controls;

namespace AispaStudio.Desktop.Tests;

public sealed partial class ViewTests
{
    [Fact]
    public Task Artikel_anlegen_fehlt_ohne_Recht_und_oeffnet_sonst_die_Maske_mit_sichtbarem_Speichern() => Render("hell", "kassa-artikel-anlegen", async (window, main) =>
    {
        var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
        window.Height = 1009;
        var open = Named<Button>(page, "NewArticleButton");
        shell.Pos.MayManageCatalog = false;
        await Pump(Settling);
        Assert.False(open.IsEffectivelyVisible);

        shell.Pos.MayManageCatalog = true;
        await Pump(Settling);
        Assert.True(open.IsEffectivelyVisible);

        await shell.Pos.OpenArticleFormCommand.ExecuteAsync(null);
        await Pump(Settling);
        var panel = Named<SidePanel>(page, "ArticleFormPanel");
        var save = Named<Button>(panel, "SaveButton");
        var corner = save.TranslatePoint(new Point(save.Bounds.Width, save.Bounds.Height), window);
        Assert.True(save.IsEffectivelyVisible && save.IsEffectivelyEnabled);
        Assert.True(corner is { } point && point.X <= window.Width && point.Y <= window.Height, $"„Speichern“ endet bei {corner}");
        return shell.Pos;
    }, Api().On("GET /api/pos/revenue-accounts", new List<RevenueAccountDto> { new(Guid.NewGuid(), "4100", "Erlöse Produkte", null) }));
}
