using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using PDFtoImage;
using SkiaSharp;

namespace AispaStudio.Desktop.Services;

/// <summary>Das PDF lässt sich nicht lesen oder die Seite nicht zeichnen (kaputte oder verschlüsselte Datei, Seite außerhalb des Bereichs).</summary>
public sealed class PdfRenderException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Zeigt PDF-Seiten als Bild, z. B. die Vorschau im Export-Dialog (ADR 0123).</summary>
public interface IPdfPageRenderer
{
    /// <summary>Anzahl der Seiten; wirft <see cref="PdfRenderException"/>, wenn das PDF nicht lesbar ist.</summary>
    int PageCount(byte[] pdf);

    /// <summary>
    /// Zeichnet die Seite (ab 0) auf einem Hintergrundthread in der Breite <paramref name="pixelWidth"/>, die Höhe folgt dem Seitenverhältnis.
    /// Wirft <see cref="PdfRenderException"/>, wenn das PDF oder die Seite nicht lesbar ist, und <see cref="OperationCanceledException"/> bei Abbruch.
    /// </summary>
    Task<Bitmap> RenderPageAsync(byte[] pdf, int pageIndex, int pixelWidth, CancellationToken ct);
}

/// <summary>
/// Zeichnet mit PDFium (Paket PDFtoImage 5.2, ADR 0123). Das Paket ist plattformübergreifend; es gibt keinen Windows-Aufruf im eigenen Code.
/// Eine Seite zeichnet PDFium nicht abbrechbar zu Ende: der Abbruch gilt vor dem Start und danach, das fertige Bild wird dann verworfen.
/// </summary>
public sealed class PdfiumPageRenderer : IPdfPageRenderer
{
    public int PageCount(byte[] pdf)
    {
        // PDFium gibt es für Windows, Linux und macOS; die Prüfung bindet die App nicht an Windows, der Analyzer (CA1416) verlangt sie am Aufruf.
        try
        {
            if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
            {
                return Conversion.GetPageCount(pdf);
            }

            throw new PdfRenderException("PDF-Seiten lassen sich auf diesem System nicht zeichnen.");
        }
        catch (PdfRenderException)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new PdfRenderException("Das PDF lässt sich nicht lesen.", ex);
        }
    }

    public Task<Bitmap> RenderPageAsync(byte[] pdf, int pageIndex, int pixelWidth, CancellationToken ct) =>
        Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            using var page = Render(pdf, pageIndex, pixelWidth);
            ct.ThrowIfCancellationRequested();
            return (Bitmap)ToAvaloniaBitmap(page);
        }, ct);

    private static SKBitmap Render(byte[] pdf, int pageIndex, int pixelWidth)
    {
        // PDFium gibt es für Windows, Linux und macOS; die Prüfung bindet die App nicht an Windows, der Analyzer (CA1416) verlangt sie am Aufruf.
        try
        {
            if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
            {
                return Conversion.ToImage(pdf, pageIndex, options: new RenderOptions(Width: pixelWidth, WithAspectRatio: true));
            }

            throw new PdfRenderException("PDF-Seiten lassen sich auf diesem System nicht zeichnen.");
        }
        catch (PdfRenderException)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new PdfRenderException("Die PDF-Seite lässt sich nicht zeichnen.", ex);
        }
    }

    private static WriteableBitmap ToAvaloniaBitmap(SKBitmap source)
    {
        using var converted = source.ColorType == SKColorType.Bgra8888 ? null : source.Copy(SKColorType.Bgra8888);
        var bitmap = converted ?? source;
        var target = new WriteableBitmap(new PixelSize(bitmap.Width, bitmap.Height), new Vector(96, 96), PixelFormats.Bgra8888, AlphaFormat.Premul);
        using var framebuffer = target.Lock();
        var rowBytes = bitmap.Width * 4;
        for (var y = 0; y < bitmap.Height; y++)
        {
            Marshal.Copy(bitmap.GetPixelSpan().Slice(y * bitmap.RowBytes, rowBytes).ToArray(), 0, framebuffer.Address + (y * framebuffer.RowBytes), rowBytes);
        }

        return target;
    }
}
