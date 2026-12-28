using System.Buffers.Binary;
using System.IO.Compression;

namespace AispaStudio.Api.Branding;

/// <summary>Schreibt ein 1-Bit-Graustufen-PNG (Bit 1 = weiß, 0 = schwarz), das die Bildbibliothek selbst nicht erzeugt.</summary>
internal static class OneBitPng
{
    private static readonly byte[] Signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly uint[] CrcTable = BuildCrcTable();

    /// <param name="black">Zeile für Zeile, <c>true</c> = schwarzer Punkt; Länge = Breite × Höhe.</param>
    public static byte[] Write(bool[] black, int width, int height)
    {
        var stride = (width + 7) / 8;
        var raw = new byte[(stride + 1) * height];
        for (var y = 0; y < height; y++)
        {
            // Zeile beginnt mit dem Filtertyp 0 (keiner); weiße Punkte sind gesetzte Bits, der Rand der letzten Byte bleibt weiß.
            var row = y * (stride + 1);
            Array.Fill(raw, (byte)0xFF, row + 1, stride);
            for (var x = 0; x < width; x++)
            {
                if (black[y * width + x])
                {
                    raw[row + 1 + x / 8] &= (byte)~(0x80 >> (x % 8));
                }
            }
        }

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(raw);
        }

        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 1; // Bittiefe
        header[9] = 0; // Graustufen

        using var png = new MemoryStream();
        png.Write(Signature);
        WriteChunk(png, "IHDR"u8, header);
        WriteChunk(png, "IDAT"u8, compressed.ToArray());
        WriteChunk(png, "IEND"u8, []);
        return png.ToArray();
    }

    private static void WriteChunk(Stream stream, ReadOnlySpan<byte> type, byte[] data)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        stream.Write(number);
        stream.Write(type);
        stream.Write(data);
        var crc = 0xFFFFFFFFu;
        foreach (var b in type)
        {
            crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        }

        foreach (var b in data)
        {
            crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        }

        BinaryPrimitives.WriteUInt32BigEndian(number, crc ^ 0xFFFFFFFFu);
        stream.Write(number);
    }

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++)
            {
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            }

            table[n] = c;
        }

        return table;
    }
}
