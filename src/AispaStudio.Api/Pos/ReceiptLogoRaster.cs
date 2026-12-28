using AispaStudio.Api.Branding;
using SkiaSharp;

namespace AispaStudio.Api.Pos;

/// <summary>
/// Das Logo als Raster für den Bondrucker (ADR 0120, 0114): 1 Bit je Punkt, zeilenweise, höchstes Bit zuerst, jede Zeile auf volle Bytes aufgefüllt, Schwarz = 1.
/// </summary>
internal sealed record ReceiptLogoRaster(int Width, int Height, byte[] Data)
{
    /// <summary>Punkte je Zeile bei 80-mm-Papier; ab 40 Zeichen je Zeile ist das Papier 80 mm breit, sonst 58 mm (384 Punkte).</summary>
    public const int Wide = 576;

    public const int Narrow = 384;

    /// <summary>Höchstens so viele Rasterzeilen je ESC/POS-Befehl (Pufferbegrenzung einfacher Drucker).</summary>
    private const int BandHeight = 256;

    public int RowBytes => (Width + 7) / 8;

    /// <summary>Die Druckbreite in Punkten für die Zeichen je Zeile der Kasse.</summary>
    public static int DotsFor(int columns) => columns >= 40 ? Wide : Narrow;

    /// <summary>Liest ein 1-Bit-PNG der Varianten <c>mono384</c> bzw. <c>mono576</c> (schwarz = dunkler Punkt); <c>null</c>, wenn es sich nicht lesen lässt.</summary>
    public static ReceiptLogoRaster? FromMonoPng(byte[] png)
    {
        using var bitmap = SKBitmap.Decode(png);
        if (bitmap is null || bitmap.IsNull)
        {
            return null;
        }

        var rowBytes = (bitmap.Width + 7) / 8;
        var data = new byte[rowBytes * bitmap.Height];
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).Red < 128)
                {
                    data[y * rowBytes + x / 8] |= (byte)(0x80 >> (x % 8));
                }
            }
        }

        return new ReceiptLogoRaster(bitmap.Width, bitmap.Height, data);
    }

    /// <summary>Der ESC/POS-Block von <see cref="WriteEscPos"/> als eigene Bytes, damit die Windows-App ihn unverändert vor ihre Bytes setzen kann.</summary>
    public byte[] ToEscPos()
    {
        var bytes = new List<byte>();
        WriteEscPos(bytes);
        return [.. bytes];
    }

    /// <summary>ESC/POS: zentriert, Raster (GS v 0) in Bändern zu höchstens 256 Zeilen, ein Vorschub, danach wieder linksbündig.</summary>
    public void WriteEscPos(List<byte> bytes)
    {
        bytes.AddRange([0x1B, 0x61, 1]);
        for (var top = 0; top < Height; top += BandHeight)
        {
            var rows = Math.Min(BandHeight, Height - top);
            bytes.AddRange([0x1D, 0x76, 0x30, 0, (byte)(RowBytes % 256), (byte)(RowBytes / 256), (byte)(rows % 256), (byte)(rows / 256)]);
            bytes.AddRange(Data.AsSpan(top * RowBytes, rows * RowBytes).ToArray());
        }

        bytes.AddRange([0x0A, 0x1B, 0x61, 0]);
    }
}

/// <summary>Lädt das wirksame Logo der Kasse (Standort, sonst Betrieb) als Raster in Druckerbreite; ohne Standort das Logo des Betriebs.</summary>
internal sealed class ReceiptLogos(IBusinessLogoRepository logos)
{
    public async Task<ReceiptLogoRaster?> ForAsync(Guid? locationId, int columns, CancellationToken ct)
    {
        var logo = locationId is { } id ? await logos.FindEffectiveAsync(id, ct) : await logos.FindOwnAsync(null, ct);
        return logo is null ? null : ReceiptLogoRaster.FromMonoPng(ReceiptLogoRaster.DotsFor(columns) == ReceiptLogoRaster.Wide ? logo.Mono576 : logo.Mono384);
    }
}
