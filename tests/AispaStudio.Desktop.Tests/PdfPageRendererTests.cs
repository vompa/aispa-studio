using System.Text;
using AispaStudio.Desktop.Services;
using Avalonia.Media.Imaging;

namespace AispaStudio.Desktop.Tests;

/// <summary>ADR 0123: Die Vorschau zeigt das PDF vom Server als Bild; ein kaputtes PDF ist ein Fehler, den der Aufrufer fängt.</summary>
public sealed class PdfPageRendererTests
{
    // A4 quer (842 x 595 pt) mit einem schwarzen Balken; PDFium baut die fehlende Querverweistabelle selbst auf.
    private static readonly byte[] LandscapePdf = Encoding.ASCII.GetBytes(
        "%PDF-1.4\n"
        + "1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n"
        + "2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n"
        + "3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 842 595]/Contents 4 0 R>>endobj\n"
        + "4 0 obj<</Length 33>>stream\n0 g 100 100 400 200 re f\nendstream endobj\n"
        + "trailer<</Root 1 0 R>>\n%%EOF\n");

    [Fact]
    public async Task Eine_A4_Querseite_ergibt_ein_Bild_im_Seitenverhaeltnis_mit_Inhalt()
    {
        var renderer = new PdfiumPageRenderer();

        Assert.Equal(1, renderer.PageCount(LandscapePdf));
        // Die Bitmap von Avalonia braucht die (kopflose) Plattform, die ViewTests aufsetzt.
        var shown = await ViewTests.Session.Dispatch(async () =>
        {
            using var bitmap = await renderer.RenderPageAsync(LandscapePdf, 0, 1600, CancellationToken.None);
            return (bitmap.PixelSize, HasNonWhitePixel(bitmap));
        }, CancellationToken.None);

        Assert.Equal(1600, shown.PixelSize.Width);
        Assert.InRange(shown.PixelSize.Height, 1129, 1133); // 1600 * 595 / 842
        Assert.True(shown.Item2);
    }

    [Fact]
    public async Task Kaputte_Bytes_ergeben_den_definierten_Fehler()
    {
        var renderer = new PdfiumPageRenderer();
        var garbage = Encoding.ASCII.GetBytes("das ist kein PDF");

        Assert.Throws<PdfRenderException>(() => renderer.PageCount(garbage));
        await Assert.ThrowsAsync<PdfRenderException>(() => renderer.RenderPageAsync(garbage, 0, 800, CancellationToken.None));
    }

    private static bool HasNonWhitePixel(Bitmap bitmap)
    {
        var stride = bitmap.PixelSize.Width * 4;
        var pixels = new byte[stride * bitmap.PixelSize.Height];
        var handle = System.Runtime.InteropServices.GCHandle.Alloc(pixels, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(new Avalonia.PixelRect(bitmap.PixelSize), handle.AddrOfPinnedObject(), pixels.Length, stride);
        }
        finally
        {
            handle.Free();
        }

        // Ein Pixel, dessen Blau-, Grün- oder Rotwert nicht 255 ist.
        return pixels.Where((value, index) => index % 4 != 3 && value != 255).Any();
    }
}
