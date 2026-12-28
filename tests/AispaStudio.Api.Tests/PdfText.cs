using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Content;
using PdfSharp.Pdf.Content.Objects;
using PdfSharp.Pdf.IO;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Liest ein PDF mit PDFsharp zurück: Seitenzahl, Seitengröße und den Text aus den Textoperatoren (Tj, TJ) jeder Seite. Die Dokumente schreiben ihre Schrift
/// in Unicode (<c>DocumentBuilder</c>): die Zeichenketten sind Glyphnummern, die die <c>/ToUnicode</c>-Tabelle der Schrift in Text zurückwandelt.
/// Eine Schrift ohne diese Tabelle wird als WinAnsi gelesen.
/// </summary>
internal static partial class PdfText
{
    /// <summary>Die Codepage meldet der Leser selbst an; die Dokumente brauchen sie nicht mehr.</summary>
    private static readonly Encoding WinAnsi = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;

    public static PdfDocument Open(byte[] pdf) => PdfReader.Open(new MemoryStream(pdf), PdfDocumentOpenMode.Import);

    /// <summary>Legt das PDF für die Sichtprüfung als Bild ab, wenn <c>AISPA_PDF_SAMPLES</c> einen Ordner nennt (dokumente.md, Abschnitt 7); sonst nichts.</summary>
    public static byte[] Keep(byte[] pdf, string name)
    {
        if (Environment.GetEnvironmentVariable("AISPA_PDF_SAMPLES") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, $"{name}.pdf"), pdf);
        }

        return pdf;
    }

    /// <summary>Alle Textstücke aller Seiten, je Operator eine Zeile.</summary>
    public static string Text(byte[] pdf) => string.Join('\n', Pages(pdf));

    /// <summary>Der Text je Seite.</summary>
    public static IReadOnlyList<string> Pages(byte[] pdf)
    {
        using var document = Open(pdf);
        return [.. document.Pages.Cast<PdfPage>().Select(page => string.Join('\n', Strings(ContentReader.ReadContent(page), UnicodeMaps(page))))];
    }

    /// <summary>Wie oft ein Operator (z. B. <c>re</c> für Rechtecke des QR-Codes) auf allen Seiten vorkommt.</summary>
    public static int CountOperators(byte[] pdf, string name)
    {
        using var document = Open(pdf);
        return document.Pages.Cast<PdfPage>().Sum(page => Operators(ContentReader.ReadContent(page)).Count(op => op.OpCode.Name == name));
    }

    private static IEnumerable<string> Strings(CSequence sequence, Dictionary<string, Dictionary<int, string>> maps)
    {
        Dictionary<int, string>? map = null;
        var saved = new Stack<Dictionary<int, string>?>();
        foreach (var op in Operators(sequence))
        {
            switch (op.OpCode.Name)
            {
                case "q":
                    saved.Push(map);
                    break;
                case "Q" when saved.Count > 0:
                    map = saved.Pop();
                    break;
                case "Tf":
                    map = maps.GetValueOrDefault(((CName)op.Operands[0]).Name);
                    break;
                case "Tj" or "TJ" or "'" or "\"":
                    var text = string.Concat(Flatten(op.Operands).OfType<CString>().Select(value => Decode(value, map)));
                    if (text.Length > 0)
                    {
                        yield return text;
                    }

                    break;
            }
        }
    }

    /// <summary>Je Schriftname der Seite die Tabelle Glyphnummer → Text aus <c>/ToUnicode</c>.</summary>
    private static Dictionary<string, Dictionary<int, string>> UnicodeMaps(PdfPage page)
    {
        var maps = new Dictionary<string, Dictionary<int, string>>();
        if (page.Elements.GetDictionary("/Resources")?.Elements.GetDictionary("/Font") is not { } fonts)
        {
            return maps;
        }

        foreach (var name in fonts.Elements.Keys)
        {
            if (fonts.Elements.GetDictionary(name)?.Elements.GetDictionary("/ToUnicode") is { } toUnicode)
            {
                maps[name] = ParseCMap(Encoding.Latin1.GetString(toUnicode.Stream.UnfilteredValue));
            }
        }

        return maps;
    }

    private static Dictionary<int, string> ParseCMap(string cmap)
    {
        var map = new Dictionary<int, string>();
        foreach (Match block in CMapBlock().Matches(cmap))
        {
            var range = block.Groups["kind"].Value == "range";
            var codes = HexCode().Matches(block.Groups["body"].Value).Select(m => int.Parse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToArray();
            for (var i = 0; i < codes.Length; i += range ? 3 : 2)
            {
                var last = range ? codes[i + 1] : codes[i];
                var target = codes[range ? i + 2 : i + 1];
                for (var code = codes[i]; code <= last; code++)
                {
                    map[code] = char.ConvertFromUtf32(target + code - codes[i]);
                }
            }
        }

        return map;
    }

    [GeneratedRegex("beginbf(?<kind>char|range)(?<body>.*?)endbf", RegexOptions.Singleline)]
    private static partial Regex CMapBlock();

    [GeneratedRegex("<([0-9A-Fa-f]+)>")]
    private static partial Regex HexCode();

    private static IEnumerable<COperator> Operators(CSequence sequence)
    {
        foreach (var item in sequence)
        {
            if (item is COperator op)
            {
                yield return op;
            }
            else if (item is CSequence nested)
            {
                foreach (var inner in Operators(nested))
                {
                    yield return inner;
                }
            }
        }
    }

    private static IEnumerable<CObject> Flatten(CSequence operands)
    {
        foreach (var operand in operands)
        {
            if (operand is CArray array)
            {
                foreach (var inner in Flatten(array))
                {
                    yield return inner;
                }
            }
            else
            {
                yield return operand;
            }
        }
    }

    /// <summary>PDFsharp liefert jedes Byte der Zeichenkette als ein Zeichen: mit Tabelle je zwei Bytes eine Glyphnummer, sonst WinAnsi.</summary>
    private static string Decode(CString value, Dictionary<int, string>? map)
    {
        if (map is null)
        {
            return WinAnsi.GetString([.. value.Value.Select(c => (byte)c)]);
        }

        var text = new StringBuilder();
        for (var i = 0; i + 1 < value.Value.Length; i += 2)
        {
            text.Append(map.GetValueOrDefault((value.Value[i] << 8) | value.Value[i + 1], "\uFFFD"));
        }

        return text.ToString();
    }
}
