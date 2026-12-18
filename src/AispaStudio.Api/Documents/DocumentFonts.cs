using System.Buffers.Binary;
using System.Collections;
using PdfSharp.Fonts;

namespace AispaStudio.Api.Documents;

/// <summary>
/// Die eingebettete Schrift der Dokumente: Liberation Sans 2.1.5 (SIL Open Font License 1.1, <c>Fonts/LICENSE-LiberationSans.txt</c>), Regular und Bold,
/// mit Umlauten, Euro und Gedankenstrich. Keine Systemschrift: die API läuft in Linux-Containern ohne Schriften (ADR 0092).
/// </summary>
internal sealed class DocumentFonts : IFontResolver
{
    public const string FamilyName = "AispaDocument";

    private const string RegularFace = "LiberationSans-Regular";
    private const string BoldFace = "LiberationSans-Bold";

    private static readonly Lock Gate = new();
    private static readonly Lazy<byte[]> Regular = new(() => Load("LiberationSans-Regular.ttf"));
    private static readonly Lazy<byte[]> Bold = new(() => Load("LiberationSans-Bold.ttf"));
    private static readonly Lazy<BitArray> Glyphs = new(() => ReadCoverage(Regular.Value));

    /// <summary>Meldet die Schrift einmal je Prozess bei PDFsharp an; PDFsharp erlaubt nur einen Auflöser.</summary>
    public static void Ensure()
    {
        lock (Gate)
        {
            if (GlobalFontSettings.FontResolver is not DocumentFonts)
            {
                GlobalFontSettings.FontResolver = new DocumentFonts();
            }
        }
    }

    /// <summary>Hat die Schrift ein Zeichen für <paramref name="character"/>? Regular und Bold decken dieselben Zeichen ab.</summary>
    public static bool HasGlyph(char character) => Glyphs.Value[character];

    public FontResolverInfo? ResolveTypeface(string familyName, bool bold, bool italic) =>
        string.Equals(familyName, FamilyName, StringComparison.OrdinalIgnoreCase) ? new FontResolverInfo(bold ? BoldFace : RegularFace) : null;

    public byte[]? GetFont(string faceName) => faceName switch
    {
        RegularFace => Regular.Value,
        BoldFace => Bold.Value,
        _ => null,
    };

    /// <summary>Liest die Zeichentabelle der TrueType-Datei (<c>cmap</c>, Windows Unicode, Format 4); PDFsharp bietet dafür keine öffentliche Abfrage.</summary>
    private static BitArray ReadCoverage(byte[] font)
    {
        int Word(int at) => BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(at));
        int Long(int at) => (int)BinaryPrimitives.ReadUInt32BigEndian(font.AsSpan(at));

        var cmap = Long(Enumerable.Range(0, Word(4)).Select(i => 12 + (16 * i)).First(at => font.AsSpan(at, 4).SequenceEqual("cmap"u8)) + 8);
        var record = Enumerable.Range(0, Word(cmap + 2)).Select(i => cmap + 4 + (8 * i)).First(at => Word(at) == 3 && Word(at + 2) == 1);
        var table = cmap + Long(record + 4);
        if (Word(table) != 4)
        {
            throw new InvalidOperationException("Die Zeichentabelle der Schrift hat nicht das erwartete Format 4.");
        }

        var segmentBytes = Word(table + 6);
        var ends = table + 14;
        var starts = ends + segmentBytes + 2;
        var deltas = starts + segmentBytes;
        var offsets = deltas + segmentBytes;
        var coverage = new BitArray(char.MaxValue + 1);
        for (var segment = 0; segment < segmentBytes; segment += 2)
        {
            var start = Word(starts + segment);
            var offset = Word(offsets + segment);
            for (var code = start; code <= Word(ends + segment) && code < char.MaxValue; code++)
            {
                var glyph = offset == 0 ? code : Word(offsets + segment + offset + (2 * (code - start)));
                coverage[code] = glyph != 0 && ((glyph + Word(deltas + segment)) & 0xFFFF) != 0;
            }
        }

        return coverage;
    }

    private static byte[] Load(string fileName)
    {
        using var stream = typeof(DocumentFonts).Assembly.GetManifestResourceStream($"Fonts/{fileName}")
            ?? throw new InvalidOperationException($"Die Schrift {fileName} fehlt in der Assembly.");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }
}
