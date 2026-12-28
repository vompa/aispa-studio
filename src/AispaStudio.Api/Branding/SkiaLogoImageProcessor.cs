using SkiaSharp;

namespace AispaStudio.Api.Branding;

/// <summary>
/// <see cref="ILogoImageProcessor"/> mit SkiaSharp (ADR 0120). Farbe: auf höchstens 600 Punkte Breite verkleinert, nie vergrößert, Transparenz bleibt.
/// Graustufen und Raster: auf weißem Grund (Papier), Graustufen nach Rec. 601. Raster: auf die Druckerbreite und höchstens 25 mm Höhe
/// verkleinert (nie vergrößert). Dunkle Punkte werden voll schwarz, weil ein Muster darin auf dem Bon körnig aussieht; helle Markenfarben rastert Floyd-Steinberg,
/// damit sie als Muster erhalten bleiben statt zu verschwinden.
/// </summary>
internal sealed class SkiaLogoImageProcessor : ILogoImageProcessor
{
    public const int ColorMaxWidth = 600;
    public const int MaxSide = 4000;

    /// <summary>25 mm bei 203 dpi (8 Punkte je mm), der üblichen Auflösung von Bondruckern.</summary>
    private const int ReceiptMaxHeight = 200;

    /// <summary>Dunkler als die Hälfte gilt auf dem Bon als Schwarz.</summary>
    private const float BlackBelow = 128;

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF];
    private static readonly SKSamplingOptions Downscale = new(SKFilterMode.Linear, SKMipmapMode.Linear);

    public bool TryProcess(byte[] original, out LogoImageSet? set, out string? error)
    {
        set = null;
        var expected = original.AsSpan().StartsWith(PngSignature) ? SKEncodedImageFormat.Png
            : original.AsSpan().StartsWith(JpegSignature) ? SKEncodedImageFormat.Jpeg
            : (SKEncodedImageFormat?)null;
        if (expected is null)
        {
            error = "Bitte ein Logo als PNG oder JPEG hochladen.";
            return false;
        }

        try
        {
            using var codec = SKCodec.Create(new MemoryStream(original));
            if (codec is null || codec.EncodedFormat != expected)
            {
                error = "Das Bild lässt sich nicht lesen. Bitte eine unbeschädigte PNG- oder JPEG-Datei hochladen.";
                return false;
            }

            if (codec.Info.Width is < 1 or > MaxSide || codec.Info.Height is < 1 or > MaxSide)
            {
                error = $"Das Bild ist zu groß. Es darf höchstens {MaxSide} × {MaxSide} Punkte haben.";
                return false;
            }

            using var decoded = SKBitmap.Decode(codec);
            if (decoded is null || decoded.IsNull)
            {
                error = "Das Bild lässt sich nicht lesen. Bitte eine unbeschädigte PNG- oder JPEG-Datei hochladen.";
                return false;
            }

            var colorWidth = Math.Min(decoded.Width, ColorMaxWidth);
            using var color = Scale(decoded, colorWidth);
            set = new LogoImageSet(
                expected == SKEncodedImageFormat.Png ? "image/png" : "image/jpeg",
                color.Width, color.Height,
                Encode(color),
                EncodeGrayscale(color),
                Raster(decoded, 384),
                Raster(decoded, 576));
            error = null;
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException)
        {
            error = "Das Bild lässt sich nicht lesen. Bitte eine unbeschädigte PNG- oder JPEG-Datei hochladen.";
            return false;
        }
    }

    /// <summary>Verkleinert auf <paramref name="width"/> Punkte Breite mit gleichem Seitenverhältnis (mindestens 1, höchstens <paramref name="maxHeight"/> Punkte hoch).</summary>
    private static SKBitmap Scale(SKBitmap source, int width, int maxHeight = int.MaxValue)
    {
        var height = Math.Clamp((int)Math.Round(source.Height * (double)width / source.Width), 1, maxHeight);
        var target = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(target);
        canvas.Clear(SKColors.Transparent);
        using var image = SKImage.FromBitmap(source);
        canvas.DrawImage(image, new SKRect(0, 0, width, height), Downscale);
        return target;
    }

    private static byte[] Encode(SKBitmap bitmap)
    {
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static byte[] EncodeGrayscale(SKBitmap color)
    {
        var luma = Luminance(color);
        using var gray = new SKBitmap(new SKImageInfo(color.Width, color.Height, SKColorType.Rgba8888, SKAlphaType.Opaque));
        var pixels = gray.GetPixelSpan();
        for (var i = 0; i < luma.Length; i++)
        {
            pixels[i * 4] = pixels[i * 4 + 1] = pixels[i * 4 + 2] = (byte)Math.Round(luma[i]);
            pixels[i * 4 + 3] = 255;
        }

        return Encode(gray);
    }

    private static byte[] Raster(SKBitmap decoded, int printerWidth)
    {
        var widthAtMaxHeight = Math.Max(1, (int)((long)decoded.Width * ReceiptMaxHeight / decoded.Height));
        using var scaled = Scale(decoded, Math.Min(decoded.Width, Math.Min(printerWidth, widthAtMaxHeight)), ReceiptMaxHeight);
        var luma = Luminance(scaled);
        var width = scaled.Width;
        var height = scaled.Height;
        var black = Array.ConvertAll(luma, value => value < BlackBelow);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var i = y * width + x;
                if (black[i])
                {
                    continue; // von Haus aus dunkel: voll schwarz, gibt keinen Fehler weiter
                }

                var value = luma[i];
                var isBlack = value < BlackBelow;
                black[i] = isBlack;
                var residue = value - (isBlack ? 0 : 255);
                Spread(luma, width, height, x + 1, y, residue * 7 / 16);
                Spread(luma, width, height, x - 1, y + 1, residue * 3 / 16);
                Spread(luma, width, height, x, y + 1, residue * 5 / 16);
                Spread(luma, width, height, x + 1, y + 1, residue * 1 / 16);
            }
        }

        return OneBitPng.Write(black, width, height);
    }

    private static void Spread(float[] luma, int width, int height, int x, int y, float amount)
    {
        if (x >= 0 && x < width && y < height)
        {
            luma[y * width + x] += amount;
        }
    }

    /// <summary>Helligkeit 0 bis 255 je Punkt, Transparenz auf weißem Grund.</summary>
    private static float[] Luminance(SKBitmap rgba)
    {
        var pixels = rgba.GetPixelSpan();
        var luma = new float[rgba.Width * rgba.Height];
        for (var i = 0; i < luma.Length; i++)
        {
            // Rgba8888 mit vormultiplizierter Alpha: Farbe + (255 − Alpha) ergibt die Farbe auf Weiß.
            var missing = 255 - pixels[i * 4 + 3];
            var r = Math.Min(255, pixels[i * 4] + missing);
            var g = Math.Min(255, pixels[i * 4 + 1] + missing);
            var b = Math.Min(255, pixels[i * 4 + 2] + missing);
            luma[i] = 0.299f * r + 0.587f * g + 0.114f * b;
        }

        return luma;
    }
}
