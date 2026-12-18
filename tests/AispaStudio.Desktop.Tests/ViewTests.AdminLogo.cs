using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using Avalonia.Controls;
using SkiaSharp;

namespace AispaStudio.Desktop.Tests;

/// <summary>T-336 L2 (ADR 0120): Feld „Logo“ mit Vorschau in den Firmendaten (Bild bei AISPA_SCREENSHOT_SIZE=1920x1009).</summary>
public sealed partial class ViewTests
{
    /// <summary>Ein Beispiellogo, 480 × 160 Punkte: Schriftzug auf transparentem Grund; Skia kodiert es wie die Variante „color“ der API.</summary>
    private static byte[] SampleLogoPng()
    {
        using var bitmap = new SKBitmap(480, 160);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        using var mark = new SKPaint { Color = new SKColor(0x0F, 0x76, 0x6E), IsAntialias = true };
        canvas.DrawCircle(80, 80, 56, mark);
        using var font = new SKFont { Size = 44 };
        using var text = new SKPaint { Color = new SKColor(0x1F, 0x2A, 0x37), IsAntialias = true };
        canvas.DrawText("Day-Spa Wien", 150, 94, font, text);
        using var image = SKImage.FromBitmap(bitmap);
        return image.Encode(SKEncodedImageFormat.Png, 100).ToArray();
    }

    [Fact]
    public Task Verwaltung_Firmendaten_Logo() => Render("hell", "verwaltung-firmendaten-logo", async (window, main) =>
    {
        var shell = await OpenAdminPage(window, main);
        var field = Named<LogoField>(window, "CompanyLogo");
        field.BringIntoView();
        await Pump(Settling);

        var preview = Named<Image>(window, "LogoPreview");
        Assert.True(preview.IsEffectivelyVisible);
        Assert.NotNull(preview.Source);
        Assert.InRange(preview.Bounds.Width, 1, 240);
        Assert.InRange(preview.Bounds.Height, 1, 120);
        Assert.Equal(480d / 160d, preview.Bounds.Width / preview.Bounds.Height, 0.05);
        Assert.True(Named<Button>(window, "LogoChooseButton").IsEffectivelyVisible);
        Assert.True(Named<Button>(window, "LogoRemoveButton").IsEffectivelyVisible);
        Assert.True(Named<Button>(window, "LogoChooseButton").Bounds.Height >= 32);
        Assert.False(Named<InfoBar>(window, "LogoError").IsEffectivelyVisible);
        Assert.False(shell.AdminPage.Company!.HasUnsavedChanges);
        return shell.AdminPage;
    }, Api()
        .On("GET /api/tenant/logo", new BusinessLogoDto(null, "image/png", 480, 160, "v1", DateTimeOffset.UtcNow, false))
        .OnBytes("GET /api/tenant/logo/color", SampleLogoPng()));
}
