using System.Globalization;
using System.Text;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using QRCoder;

namespace AispaStudio.Api.Documents;

/// <summary>
/// Baut ein PDF aus Bausteinen (ADR 0092): Kopf mit Spa-Name, Firmendaten und Standort auf jeder Seite, Titel, Überschriften, Absätze, Schlüssel-Wert-Listen,
/// Tabellen mit Spaltenausrichtung und wiederholter Kopfzeile nach einem Seitenumbruch, QR-Code, Unterschriftenzeilen; Fußzeile mit „Seite n von m“ und
/// „Erstellt am … von …“. Gestaltung nach docs/gestaltung/dokumente.md: nur Schwarz und Grau, Linien nur waagrecht, Beträge rechts, Summen fett.
/// Schrift ist die eingebettete Liberation Sans (<see cref="DocumentFonts"/>) in Unicode, Zahlen und Daten im Format de-AT wie <c>ReceiptPrinter</c>, Euro-Beträge mit Tausenderpunkt.
/// </summary>
internal sealed class DocumentBuilder(PaperFormat format, DocumentHeader header)
{
    private const double A4Short = 595.28;
    private const double A4Long = 841.89;
    private const double A3Long = 1190.55;
    private const double A3Short = 841.89;
    private const double ReceiptWidthMm = 80;
    private const double LineFactor = 1.3;
    private const double CellPadding = 3;
    private const double LogoWidthMm = 60;
    private const double LogoHeightMm = 25;

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-AT");
    private static readonly CultureInfo Euro = WithGroupDot(German);
    private static readonly XPdfFontOptions FontOptions = new(PdfFontEncoding.Unicode);
    private static readonly XSolidBrush Ink = new(XColors.Black);
    private static readonly XSolidBrush Grey = new(XColor.FromGrayScale(0.4));
    private static readonly XSolidBrush Shade = new(XColor.FromGrayScale(0.94));
    private static readonly XSolidBrush BarFill = new(XColor.FromGrayScale(0.8));
    private static readonly XPen BlackLine = new(XColors.Black, 0.75);
    private static readonly XPen GreyLine = new(XColor.FromGrayScale(0.7), 0.25);

    private readonly Sizes _sizes = format switch
    {
        PaperFormat.Receipt80 => Sizes.Receipt,
        PaperFormat.A3Landscape => Sizes.A3,
        _ => Sizes.A4,
    };
    private readonly List<IBlock> _blocks = [];
    private string? _title;

    private enum Style
    {
        Title,
        Heading,
        Body,
        Bold,
        Muted,
        Small,
        Display,
    }

    private interface IBlock
    {
        IEnumerable<Item> Layout(Layouter layouter);
    }

    /// <summary>Betrag mit zwei Stellen; Euro mit Tausenderpunkt (de-AT setzt sonst ein Leerzeichen), andere Währungen im Format de-AT.</summary>
    public static string Money(decimal amount, string currency = "EUR") => amount.ToString("#,##0.00", currency == "EUR" ? Euro : German);

    /// <summary>Betrag mit Zeichen für den Euro, sonst mit dem Kürzel der Währung: „25,00 €“.</summary>
    public static string Amount(decimal amount, string currency) => $"{Money(amount, currency)} {(currency == "EUR" ? "€" : currency)}";

    public static string Number(decimal value) => value.ToString("#,##0.##", German);

    public static string Date(DateOnly day) => day.ToString("dd.MM.yyyy", German);

    public static string Date(DateTimeOffset at, TimeZoneInfo zone) => TimeZoneInfo.ConvertTime(at, zone).ToString("dd.MM.yyyy", German);

    public static string DateTime(DateTimeOffset at, TimeZoneInfo zone) => TimeZoneInfo.ConvertTime(at, zone).ToString("dd.MM.yyyy HH:mm", German);

    public static string Time(DateTimeOffset at, TimeZoneInfo zone) => TimeZoneInfo.ConvertTime(at, zone).ToString("HH:mm", German);

    /// <summary>Titel des Dokuments; der erste Titel wird auch der Titel der PDF-Datei.</summary>
    public DocumentBuilder Title(string text)
    {
        _title ??= text;
        return Add(new TextBlock(text, Style.Title, DocumentAlign.Left));
    }

    /// <summary>
    /// Große Zeile in der Mitte, z. B. der Spa-Name auf dem Geschenkgutschein; <paramref name="documentTitle"/> wird, wenn noch kein Titel steht, der Titel der PDF-Datei.
    /// </summary>
    public DocumentBuilder Display(string text, string? documentTitle = null)
    {
        _title ??= documentTitle;
        return Add(new TextBlock(text, Style.Display, DocumentAlign.Center));
    }

    public DocumentBuilder Heading(string text) => Add(new TextBlock(text, Style.Heading, DocumentAlign.Left));

    public DocumentBuilder Paragraph(string text, bool bold = false, bool muted = false, DocumentAlign align = DocumentAlign.Left) =>
        Add(new TextBlock(text, bold ? Style.Bold : muted ? Style.Muted : Style.Body, align));

    public DocumentBuilder Small(string text, DocumentAlign align = DocumentAlign.Left) => Add(new TextBlock(text, Style.Small, align));

    /// <summary>Beschriftung links in Grau, Wert rechts; leere Werte stehen als „–“.</summary>
    /// <param name="keepWithNext">Hält den Block mit dem folgenden Baustein auf einer Seite, z. B. eine Summe mit ihrem Erklärsatz.</param>
    public DocumentBuilder KeyValues(IEnumerable<(string Key, string Value)> rows, bool keepWithNext = false) => Add(new KeyValueBlock([.. rows], keepWithNext));

    /// <summary>Tabelle mit Kopfzeile, die nach einem Seitenumbruch wiederholt wird; <paramref name="total"/> ist die fette Summenzeile mit Linie darüber.</summary>
    /// <param name="compact">Setzt die Zeilen in der kleinen Schrift, für Listen mit vielen Spalten (Gutscheinliste, A4 quer).</param>
    public DocumentBuilder Table(IReadOnlyList<DocumentColumn> columns, IEnumerable<DocumentRow> rows, DocumentRow? total = null, bool compact = false) =>
        Add(new TableBlock(columns, [.. rows], total, compact));

    /// <summary>
    /// Waagrechte Balken, einer je Zeile: Beschriftung links, grauer Balken im Verhältnis zum größten Wert (oder zu <paramref name="fullScale"/>, etwa 100 bei Prozent,
    /// damit 5 % nicht wie voll aussehen), der Wert als Text rechtsbündig; Kopfzeile wie eine Tabelle, auf Folgeseiten wiederholt. Werte unter null zeichnen keinen Balken.
    /// </summary>
    public DocumentBuilder Bars(string labelTitle, string valueTitle, IEnumerable<DocumentBar> bars, decimal? fullScale = null) =>
        Add(new BarBlock(labelTitle, valueTitle, [.. bars], fullScale));

    /// <summary>
    /// Zeitachse: Stundenmarken oben (von <paramref name="fromHour"/> bis <paramref name="untilHour"/>), je Zeile die Balken der Zeiträume mit ihrem Text, auf Folgeseiten
    /// mit der Achse wiederholt. Mit <paramref name="counts"/> (eine Zahl je Stunde ab <paramref name="fromHour"/>) steht darunter eine Zeile mit der Besetzung je Stunde.
    /// Anders als bei <see cref="Bars"/> trägt der Balken seine Zeit als Text; es gibt keine senkrechten Linien.
    /// </summary>
    public DocumentBuilder Timeline(int fromHour, int untilHour, IEnumerable<DocumentLane> lanes, IReadOnlyList<int>? counts = null, string countsLabel = "Besetzung") =>
        Add(new TimelineBlock(fromHour, untilHour, [.. lanes], counts, countsLabel));

    public DocumentBuilder QrCode(string text, double sizeMm = 30, DocumentAlign align = DocumentAlign.Center) => Add(new QrBlock(text, sizeMm, align));

    /// <summary>Ein PNG (z. B. das Logo), zentriert, höchstens so breit und hoch wie angegeben, im Seitenverhältnis des Bildes und nie vergrößert.</summary>
    public DocumentBuilder Image(byte[] png, double maxWidthMm, double maxHeightMm, DocumentAlign align = DocumentAlign.Center) =>
        Add(new ImageBlock(png, maxWidthMm, maxHeightMm, align));

    public DocumentBuilder Space(double points = 8) => Add(new SpaceBlock(points));

    public DocumentBuilder Rule() => Add(new RuleBlock());

    /// <summary>Unterschriftenzeilen nebeneinander, z. B. „Kassierin“ und „Leitung“.</summary>
    public DocumentBuilder SignatureLines(params string[] labels) => Add(new SignatureBlock(labels));

    public DocumentBuilder PageBreak() => Add(new PageBreakBlock());

    public byte[] Build()
    {
        DocumentFonts.Ensure();
        var isReceipt = format == PaperFormat.Receipt80;
        var pageWidth = format switch
        {
            PaperFormat.A4Portrait => A4Short,
            PaperFormat.A4Landscape => A4Long,
            PaperFormat.A3Landscape => A3Long,
            PaperFormat.Receipt80 => XUnit.FromMillimeter(ReceiptWidthMm).Point,
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unbekanntes Seitenformat."),
        };
        // Beim Bon ist die Höhe nur ein Anfangswert; sie wächst unten mit dem Inhalt.
        var pageHeight = format switch
        {
            PaperFormat.A4Portrait => A4Long,
            PaperFormat.A4Landscape => A4Short,
            PaperFormat.A3Landscape => A3Short,
            _ => A4Long,
        };
        var margin = _sizes.Margin;
        var width = pageWidth - (2 * margin);
        using var measure = XGraphics.CreateMeasureContext(new XSize(pageWidth, A4Long), XGraphicsUnit.Point, XPageDirection.Downwards);
        var layouter = new Layouter(measure, width, _sizes);
        var pageHeader = isReceipt ? ReceiptHeader(layouter) : PageHeader(layouter);
        var footerHeight = LineHeight(_sizes.Small) + (isReceipt ? 4 : 8);
        var blocks = LogoBlock(isReceipt) is { } logo ? [logo, .. _blocks] : _blocks;
        var items = blocks.SelectMany(b => b.Layout(layouter)).ToList();
        List<List<Item>> pages;
        if (isReceipt)
        {
            pages = [items];
            pageHeight = margin + pageHeader.Height + items.Sum(i => i.Height) + footerHeight + margin;
        }
        else
        {
            pages = Paginate(items, pageHeight - (2 * margin) - pageHeader.Height - footerHeight);
        }

        using var document = new PdfDocument();
        document.Info.Title = _title ?? "Dokument";
        document.Info.Author = header.SpaName;
        document.Info.Creator = "AISPA Studio";
        for (var index = 0; index < pages.Count; index++)
        {
            var page = document.AddPage();
            page.Width = XUnit.FromPoint(pageWidth);
            page.Height = XUnit.FromPoint(pageHeight);
            using var gfx = XGraphics.FromPdfPage(page);
            var y = margin;
            pageHeader.Draw(gfx, margin, y);
            y += pageHeader.Height;
            foreach (var item in pages[index])
            {
                item.Draw(gfx, margin, y);
                y += item.Height;
            }

            DrawFooter(gfx, layouter, margin, pageHeight - margin - footerHeight, index + 1, pages.Count, isReceipt);
        }

        using var stream = new MemoryStream();
        document.Save(stream, false);
        foreach (var block in blocks.OfType<IDisposable>())
        {
            block.Dispose();
        }

        return stream.ToArray();
    }

    /// <summary>Das wirksame Logo (ADR 0120) oben auf Seite 1 jedes A4-Dokuments, höchstens 60 x 25 mm; der Bon zeichnet keins. Ohne <c>LogoPng</c> im Kopf nichts.</summary>
    private ImageBlock? LogoBlock(bool isReceipt) => !isReceipt && header.LogoPng is { } png ? new ImageBlock(png, LogoWidthMm, LogoHeightMm, DocumentAlign.Center) : null;

    private static CultureInfo WithGroupDot(CultureInfo culture)
    {
        var copy = (CultureInfo)culture.Clone();
        copy.NumberFormat.NumberGroupSeparator = ".";
        return CultureInfo.ReadOnly(copy);
    }

    /// <summary>Zeichen, die die eingebettete Schrift nicht hat (z. B. Häkchen oder Emoji), werden zu „?“ statt zu leeren Kästchen.</summary>
    private static string Printable(string text)
    {
        var printable = new StringBuilder(text.Length);
        foreach (var rune in text.EnumerateRunes())
        {
            var keep = rune.IsBmp && (Rune.IsControl(rune) || DocumentFonts.HasGlyph((char)rune.Value));
            printable.Append(keep ? rune.ToString() : "?");
        }

        return printable.ToString();
    }

    private static double LineHeight(double size) => size * LineFactor;

    private static XStringAlignment Alignment(DocumentAlign align) => align switch
    {
        DocumentAlign.Right => XStringAlignment.Far,
        DocumentAlign.Center => XStringAlignment.Center,
        _ => XStringAlignment.Near,
    };

    private static void Write(XGraphics gfx, string text, XFont font, XBrush brush, double x, double y, double width, DocumentAlign align)
    {
        if (text.Length == 0)
        {
            return;
        }

        var style = new XStringFormat { Alignment = Alignment(align), LineAlignment = XLineAlignment.Near };
        gfx.DrawString(text, font, brush, new XRect(x, y, width, LineHeight(font.Size)), style);
    }

    /// <summary>
    /// Verteilt die Bausteine auf Seiten: ein Baustein, der nicht mehr passt, beginnt die nächste Seite; Überschriften bleiben bei ihrem Inhalt, Tabellenzeilen
    /// bekommen auf der neuen Seite die Kopfzeile wieder.
    /// </summary>
    private static List<List<Item>> Paginate(List<Item> items, double available)
    {
        var pages = new List<List<Item>> { new() };
        var y = 0.0;
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (item.PageBreak)
            {
                if (pages[^1].Count > 0)
                {
                    pages.Add([]);
                    y = 0;
                }

                continue;
            }

            var needed = item.Height;
            for (var next = i; next < items.Count - 1 && items[next].KeepWithNext && next - i < 3; next++)
            {
                needed += items[next + 1].Height;
            }

            if (y + needed > available && pages[^1].Count > 0)
            {
                pages.Add([]);
                y = 0;
                if (item.TableHeader is { } tableHeader)
                {
                    pages[^1].Add(tableHeader);
                    y += tableHeader.Height;
                }
            }

            pages[^1].Add(item);
            y += item.Height;
        }

        return pages;
    }

    private Item PageHeader(Layouter layouter)
    {
        var nameFont = layouter.Font(_sizes.SpaName, true);
        var small = layouter.Font(_sizes.Small);
        var lineHeight = LineHeight(_sizes.Small);
        var rightWidth = layouter.Width * 0.45;
        var leftWidth = layouter.Width - rightWidth - 12;
        var leftHeight = LineHeight(_sizes.SpaName) + (header.LocationLines.Count * lineHeight);
        var rightHeight = header.CompanyLines.Count * lineHeight;
        var ruleOffset = Math.Max(leftHeight, rightHeight) + _sizes.Gap;
        return new Item(ruleOffset + 1 + (2 * _sizes.Gap), (gfx, x, y) =>
        {
            Write(gfx, Printable(header.SpaName), nameFont, Ink, x, y, leftWidth, DocumentAlign.Left);
            for (var i = 0; i < header.LocationLines.Count; i++)
            {
                Write(gfx, Printable(header.LocationLines[i]), small, Grey, x, y + LineHeight(_sizes.SpaName) + (i * lineHeight), leftWidth, DocumentAlign.Left);
            }

            for (var i = 0; i < header.CompanyLines.Count; i++)
            {
                Write(gfx, Printable(header.CompanyLines[i]), small, Grey, x + layouter.Width - rightWidth, y + (i * lineHeight), rightWidth, DocumentAlign.Right);
            }

            gfx.DrawLine(BlackLine, x, y + ruleOffset, x + layouter.Width, y + ruleOffset);
        });
    }

    private Item ReceiptHeader(Layouter layouter)
    {
        var nameFont = layouter.Font(_sizes.Title, true);
        var small = layouter.Font(_sizes.Small);
        var lineHeight = LineHeight(_sizes.Small);
        var lines = header.CompanyLines.Concat(header.LocationLines).ToList();
        var ruleOffset = LineHeight(_sizes.Title) + (lines.Count * lineHeight) + _sizes.Gap;
        return new Item(ruleOffset + 1 + (2 * _sizes.Gap), (gfx, x, y) =>
        {
            Write(gfx, Printable(header.SpaName), nameFont, Ink, x, y, layouter.Width, DocumentAlign.Center);
            for (var i = 0; i < lines.Count; i++)
            {
                Write(gfx, Printable(lines[i]), small, Grey, x, y + LineHeight(_sizes.Title) + (i * lineHeight), layouter.Width, DocumentAlign.Center);
            }

            gfx.DrawLine(GreyLine, x, y + ruleOffset, x + layouter.Width, y + ruleOffset);
        });
    }

    private void DrawFooter(XGraphics gfx, Layouter layouter, double x, double y, int page, int pages, bool isReceipt)
    {
        var small = layouter.Font(_sizes.Small);
        if (isReceipt)
        {
            Write(gfx, Printable(header.CreatedText), small, Grey, x, y + 4, layouter.Width, DocumentAlign.Center);
            return;
        }

        gfx.DrawLine(GreyLine, x, y, x + layouter.Width, y);
        Write(gfx, Printable(header.CreatedText), small, Grey, x, y + 6, layouter.Width * 0.7, DocumentAlign.Left);
        Write(gfx, $"Seite {page} von {pages}", small, Grey, x + (layouter.Width * 0.7), y + 6, layouter.Width * 0.3, DocumentAlign.Right);
    }

    private DocumentBuilder Add(IBlock block)
    {
        _blocks.Add(block);
        return this;
    }

    /// <summary>Schriftgrößen und Ränder in Punkt je Format; der Bon ist schmal und dicht gesetzt.</summary>
    private sealed record Sizes(double Title, double Heading, double Body, double Small, double Margin, double Gap, double SpaName)
    {
        public static readonly Sizes A4 = new(16, 12, 10, 8, 48, 6, 14);
        /// <summary>A3 ist alles um den Faktor 1,35 größer, damit der Aushang aus der Ferne lesbar bleibt.</summary>
        public static readonly Sizes A3 = new(21.6, 16.2, 13.5, 10.8, 64.8, 8.1, 18.9);
        public static readonly Sizes Receipt = new(11, 9, 8, 7, 10, 3, 14);
    }

    /// <summary>Ein gesetztes Stück Inhalt mit fester Höhe; Zeilen, Tabellenzeilen und Abstände sind je ein Stück, damit Seiten zwischen ihnen brechen.</summary>
    private sealed class Item(double height, Action<XGraphics, double, double>? draw = null)
    {
        public double Height { get; } = height;

        /// <summary>Bleibt beim nächsten Stück (Überschrift vor ihrem Inhalt, Kopfzeile vor der ersten Tabellenzeile).</summary>
        public bool KeepWithNext { get; init; }

        public bool PageBreak { get; init; }

        /// <summary>Kopfzeile der Tabelle, die auf einer neuen Seite vor dieser Zeile wiederholt wird.</summary>
        public Item? TableHeader { get; init; }

        public void Draw(XGraphics gfx, double x, double y) => draw?.Invoke(gfx, x, y);
    }

    /// <summary>Misst Text mit den echten Metriken der eingebetteten Schrift und bricht ihn in Zeilen um.</summary>
    private sealed class Layouter(XGraphics measure, double width, Sizes sizes)
    {
        private readonly Dictionary<(double Size, bool Bold), XFont> _fonts = [];

        public double Width => width;

        public Sizes Sizes => sizes;

        public XFont Font(double size, bool bold = false)
        {
            if (!_fonts.TryGetValue((size, bold), out var font))
            {
                font = new XFont(DocumentFonts.FamilyName, size, bold ? XFontStyleEx.Bold : XFontStyleEx.Regular, FontOptions);
                _fonts[(size, bold)] = font;
            }

            return font;
        }

        public double TextWidth(string text, XFont font) => measure.MeasureString(text, font).Width;

        /// <summary>Die Zeilen, wie sie im Text stehen, nur mit Zeichen, die die Schrift hat.</summary>
        public static string[] Lines(string text) => Printable(text).ReplaceLineEndings("\n").Split('\n');

        public List<string> Wrap(string text, XFont font, double available)
        {
            var lines = new List<string>();
            foreach (var paragraph in Lines(text))
            {
                var line = "";
                foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    var candidate = line.Length == 0 ? word : $"{line} {word}";
                    if (TextWidth(candidate, font) <= available)
                    {
                        line = candidate;
                        continue;
                    }

                    if (line.Length > 0)
                    {
                        lines.Add(line);
                    }

                    line = word;
                    while (line.Length > 1 && TextWidth(line, font) > available)
                    {
                        var fit = line.Length - 1;
                        while (fit > 1 && TextWidth(line[..fit], font) > available)
                        {
                            fit--;
                        }

                        lines.Add(line[..fit]);
                        line = line[fit..];
                    }
                }

                lines.Add(line);
            }

            return lines;
        }
    }

    private sealed class TextBlock(string text, Style style, DocumentAlign align) : IBlock
    {
        public IEnumerable<Item> Layout(Layouter layouter)
        {
            var sizes = layouter.Sizes;
            var (size, bold, brush, before, after, keep) = style switch
            {
                Style.Title => (sizes.Title, true, Ink, 0d, sizes.Gap, true),
                Style.Heading => (sizes.Heading, true, Ink, sizes.Gap * 1.5, sizes.Gap / 2, true),
                Style.Display => (sizes.Title * 2, true, Ink, 0d, sizes.Gap, false),
                Style.Bold => (sizes.Body, true, Ink, 0d, sizes.Gap / 2, false),
                Style.Muted => (sizes.Body, false, (XBrush)Grey, 0d, sizes.Gap / 2, false),
                Style.Small => (sizes.Small, false, Grey, 0d, sizes.Gap / 2, false),
                _ => (sizes.Body, false, Ink, 0d, sizes.Gap / 2, false),
            };
            var font = layouter.Font(size, bold);
            var lineHeight = LineHeight(size);
            if (before > 0)
            {
                yield return new Item(before);
            }

            foreach (var line in layouter.Wrap(text, font, layouter.Width))
            {
                yield return new Item(lineHeight, (gfx, x, y) => Write(gfx, line, font, brush, x, y, layouter.Width, align)) { KeepWithNext = keep };
            }

            yield return new Item(after) { KeepWithNext = keep };
        }
    }

    private sealed class KeyValueBlock(IReadOnlyList<(string Key, string Value)> rows, bool keepWithNext) : IBlock
    {
        public IEnumerable<Item> Layout(Layouter layouter)
        {
            if (rows.Count == 0)
            {
                yield break;
            }

            var font = layouter.Font(layouter.Sizes.Body);
            var lineHeight = LineHeight(layouter.Sizes.Body);
            var keyWidth = Math.Min(rows.Max(r => layouter.TextWidth(Printable(r.Key), font)) + 12, layouter.Width * 0.45);
            var valueWidth = layouter.Width - keyWidth;
            foreach (var (key, value) in rows)
            {
                var lines = layouter.Wrap(string.IsNullOrWhiteSpace(value) ? "–" : value, font, valueWidth);
                yield return new Item((lines.Count * lineHeight) + 1, (gfx, x, y) =>
                {
                    Write(gfx, Printable(key), font, Grey, x, y, keyWidth, DocumentAlign.Left);
                    for (var i = 0; i < lines.Count; i++)
                    {
                        Write(gfx, lines[i], font, Ink, x + keyWidth, y + (i * lineHeight), valueWidth, DocumentAlign.Left);
                    }
                })
                { KeepWithNext = keepWithNext };
            }

            yield return new Item(layouter.Sizes.Gap) { KeepWithNext = keepWithNext };
        }
    }

    private sealed class TableBlock(IReadOnlyList<DocumentColumn> columns, IReadOnlyList<DocumentRow> rows, DocumentRow? total, bool compact) : IBlock
    {
        public IEnumerable<Item> Layout(Layouter layouter)
        {
            var headFont = layouter.Font(layouter.Sizes.Small, true);
            var size = compact ? layouter.Sizes.Small : layouter.Sizes.Body;
            var font = layouter.Font(size);
            var boldFont = layouter.Font(size, true);
            var widths = Widths(layouter, headFont, font, boldFont);
            var headerItem = Row(layouter, new DocumentRow([.. columns.Select(c => c.Title)]), widths, headFont, LineHeight(layouter.Sizes.Small), BlackLine, null);
            yield return headerItem;
            foreach (var row in rows)
            {
                yield return Row(layouter, row, widths, row.Bold ? boldFont : font, LineHeight(size), GreyLine, headerItem);
            }

            if (total is not null)
            {
                yield return Row(layouter, total with { Bold = true }, widths, boldFont, LineHeight(size), null, headerItem, BlackLine);
            }

            yield return new Item(layouter.Sizes.Gap);
        }

        /// <summary>
        /// Breiten nach Gewicht; eine Spalte, in die ihr längstes Wort nicht passt, wird so breit wie dieses Wort. Die anderen Spalten geben den Platz im Verhältnis
        /// zu ihrem freien Raum ab, ohne eine Zeile neu umzubrechen, die in ihre Breite passt. Verbreitert wird Spalte für Spalte, der kleinste Bedarf zuerst, solange
        /// der freie Raum reicht; die übrigen behalten ihr Gewicht, und <see cref="Layouter.Wrap"/> teilt dort das Wort.
        /// </summary>
        private double[] Widths(Layouter layouter, XFont headFont, XFont font, XFont boldFont)
        {
            var weights = columns.Sum(c => c.Weight);
            var widths = columns.Select(c => layouter.Width * c.Weight / weights).ToArray();
            var needed = new double[columns.Count];
            var kept = new double[columns.Count];
            var allRows = total is null ? rows : [.. rows, total with { Bold = true }];
            for (var i = 0; i < columns.Count; i++)
            {
                var lines = allRows.Where(r => i < r.Cells.Count)
                    .SelectMany(r => Layouter.Lines(r.Cells[i]).Select(line => (Text: line, Font: r.Bold ? boldFont : font)))
                    .Concat(Layouter.Lines(columns[i].Title).Select(line => (Text: line, Font: headFont)))
                    .ToList();
                var widestWord = lines.SelectMany(l => l.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(word => layouter.TextWidth(word, l.Font)))
                    .DefaultIfEmpty().Max();
                var widestFitting = lines.Select(l => layouter.TextWidth(l.Text, l.Font)).Where(w => w <= widths[i] - (2 * CellPadding)).DefaultIfEmpty().Max();
                needed[i] = widestWord + (2 * CellPadding) + 0.1;
                kept[i] = Math.Max(needed[i], widestFitting + (2 * CellPadding) + 0.1);
            }

            var spare = widths.Select((w, i) => Math.Max(w - kept[i], 0)).Sum();
            var widened = new HashSet<int>();
            var taken = 0.0;
            foreach (var (lack, i) in widths.Select((w, i) => (Lack: needed[i] - w, Index: i)).Where(c => c.Lack > 0).OrderBy(c => c.Lack))
            {
                if (taken + lack > spare)
                {
                    break;
                }

                taken += lack;
                widened.Add(i);
            }

            return taken == 0
                ? widths
                : [.. widths.Select((w, i) => widened.Contains(i) ? needed[i] : w - (Math.Max(w - kept[i], 0) * taken / spare))];
        }

        private Item Row(Layouter layouter, DocumentRow row, double[] widths, XFont font, double lineHeight, XPen? below, Item? tableHeader, XPen? above = null)
        {
            var cells = widths.Select((w, i) => layouter.Wrap(i < row.Cells.Count ? row.Cells[i] : "", font, Math.Max(w - (2 * CellPadding), 1))).ToArray();
            var height = (cells.Max(c => c.Count) * lineHeight) + (2 * CellPadding);
            var brush = row.Muted ? (XBrush)Grey : Ink;
            return new Item(height, (gfx, x, y) =>
            {
                if (row.Muted)
                {
                    gfx.DrawRectangle(Shade, x, y, layouter.Width, height);
                }
                else if (row.MutedCells is { Count: > 0 })
                {
                    var shadeX = x;
                    for (var i = 0; i < widths.Length; i++)
                    {
                        if (row.MutedCells.Contains(i))
                        {
                            gfx.DrawRectangle(Shade, shadeX, y, widths[i], height);
                        }

                        shadeX += widths[i];
                    }
                }

                if (above is not null)
                {
                    gfx.DrawLine(above, x, y, x + layouter.Width, y);
                }

                var cellX = x;
                for (var i = 0; i < widths.Length; i++)
                {
                    var cellBrush = row.MutedCells?.Contains(i) == true ? Grey : brush;
                    for (var line = 0; line < cells[i].Count; line++)
                    {
                        Write(gfx, cells[i][line], font, cellBrush, cellX + CellPadding, y + CellPadding + (line * lineHeight), widths[i] - (2 * CellPadding), columns[i].Align);
                    }

                    cellX += widths[i];
                }

                if (below is not null)
                {
                    gfx.DrawLine(below, x, y + height, x + layouter.Width, y + height);
                }
            })
            {
                KeepWithNext = tableHeader is null,
                TableHeader = tableHeader,
            };
        }
    }

    /// <summary>Beschriftung ein Viertel der Breite, Balken bis zu 55 %, Wert ein Fünftel; der Balken ist so hoch wie die kleine Schrift und steht mittig in der Zeile.</summary>
    private sealed class BarBlock(string labelTitle, string valueTitle, IReadOnlyList<DocumentBar> bars, decimal? fullScale) : IBlock
    {
        private const double LabelShare = 0.25;
        private const double BarShare = 0.55;

        public IEnumerable<Item> Layout(Layouter layouter)
        {
            var sizes = layouter.Sizes;
            var labelWidth = layouter.Width * LabelShare;
            var barWidth = layouter.Width * BarShare;
            var valueWidth = layouter.Width - labelWidth - barWidth;
            var headFont = layouter.Font(sizes.Small, true);
            var font = layouter.Font(sizes.Body);
            var headHeight = LineHeight(sizes.Small) + (2 * CellPadding);
            var header = new Item(headHeight, (gfx, x, y) =>
            {
                Write(gfx, Printable(labelTitle), headFont, Ink, x + CellPadding, y + CellPadding, labelWidth - (2 * CellPadding), DocumentAlign.Left);
                Write(gfx, Printable(valueTitle), headFont, Ink, x + labelWidth + barWidth, y + CellPadding, valueWidth - CellPadding, DocumentAlign.Right);
                gfx.DrawLine(BlackLine, x, y + headHeight, x + layouter.Width, y + headHeight);
            })
            { KeepWithNext = true };
            yield return header;

            var max = bars.Count == 0 ? 0 : Math.Max(fullScale ?? 0, bars.Max(b => b.Value));
            var rowHeight = LineHeight(sizes.Body) + (2 * CellPadding);
            var barHeight = LineHeight(sizes.Small);
            foreach (var bar in bars)
            {
                var length = max > 0 && bar.Value > 0 ? (double)(bar.Value / max) * (barWidth - CellPadding) : 0;
                yield return new Item(rowHeight, (gfx, x, y) =>
                {
                    Write(gfx, Printable(bar.Label), font, Ink, x + CellPadding, y + CellPadding, labelWidth - (2 * CellPadding), DocumentAlign.Left);
                    if (length > 0)
                    {
                        gfx.DrawRectangle(Grey, x + labelWidth, y + ((rowHeight - barHeight) / 2), length, barHeight);
                    }

                    Write(gfx, Printable(bar.Text), font, Ink, x + labelWidth + barWidth, y + CellPadding, valueWidth - CellPadding, DocumentAlign.Right);
                })
                { TableHeader = header };
            }

            yield return new Item(sizes.Gap);
        }
    }

    /// <summary>Beschriftung ein Fünftel der Breite, der Rest ist die Zeitachse; der Balken ist grau gefüllt und trägt seine Zeit als Text.</summary>
    private sealed class TimelineBlock(int fromHour, int untilHour, IReadOnlyList<DocumentLane> lanes, IReadOnlyList<int>? counts, string countsLabel) : IBlock
    {
        private const double LabelShare = 0.2;

        public IEnumerable<Item> Layout(Layouter layouter)
        {
            var sizes = layouter.Sizes;
            var labelWidth = layouter.Width * LabelShare;
            var hours = Math.Max(untilHour - fromHour, 1);
            var hourWidth = (layouter.Width - labelWidth) / hours;
            var headFont = layouter.Font(sizes.Small, true);
            var font = layouter.Font(sizes.Body);
            var boldFont = layouter.Font(sizes.Body, true);
            var barFont = layouter.Font(sizes.Small, true);
            var headHeight = LineHeight(sizes.Small) + (2 * CellPadding);
            var header = new Item(headHeight, (gfx, x, y) =>
            {
                for (var hour = fromHour; hour <= untilHour; hour++)
                {
                    var mark = x + labelWidth + ((hour - fromHour) * hourWidth);
                    Write(gfx, hour.ToString(German), headFont, Ink, mark - 15, y + CellPadding, 30, DocumentAlign.Center);
                }

                gfx.DrawLine(BlackLine, x, y + headHeight, x + layouter.Width, y + headHeight);
            })
            { KeepWithNext = true };
            yield return header;

            var rowHeight = LineHeight(sizes.Body) + (3 * CellPadding);
            var barHeight = rowHeight - (2 * CellPadding);
            foreach (var lane in lanes)
            {
                yield return new Item(rowHeight, (gfx, x, y) =>
                {
                    Write(gfx, Printable(lane.Label), font, Ink, x + CellPadding, y + ((rowHeight - LineHeight(sizes.Body)) / 2), labelWidth - (2 * CellPadding), DocumentAlign.Left);
                    foreach (var span in lane.Spans)
                    {
                        var left = x + labelWidth + ((span.From - fromHour) * hourWidth);
                        var width = (span.Until - span.From) * hourWidth;
                        gfx.DrawRectangle(BarFill, left, y + CellPadding, width, barHeight);
                        Write(gfx, Printable(span.Text), barFont, Ink, left, y + ((rowHeight - LineHeight(sizes.Small)) / 2), width, DocumentAlign.Center);
                    }

                    gfx.DrawLine(GreyLine, x, y + rowHeight, x + layouter.Width, y + rowHeight);
                })
                { TableHeader = header };
            }

            if (counts is { Count: > 0 })
            {
                yield return new Item(rowHeight, (gfx, x, y) =>
                {
                    Write(gfx, Printable(countsLabel), boldFont, Ink, x + CellPadding, y + ((rowHeight - LineHeight(sizes.Body)) / 2), labelWidth - (2 * CellPadding), DocumentAlign.Left);
                    for (var i = 0; i < counts.Count; i++)
                    {
                        Write(gfx, counts[i].ToString(German), boldFont, Ink, x + labelWidth + (i * hourWidth), y + ((rowHeight - LineHeight(sizes.Body)) / 2), hourWidth, DocumentAlign.Center);
                    }
                })
                { TableHeader = header };
            }

            yield return new Item(sizes.Gap);
        }
    }

    private sealed class QrBlock(string text, double sizeMm, DocumentAlign align) : IBlock
    {
        public IEnumerable<Item> Layout(Layouter layouter)
        {
            using var generator = new QRCodeGenerator();
            using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
            var modules = data.ModuleMatrix.Select(row => row.Cast<bool>().ToArray()).ToArray();
            var size = XUnit.FromMillimeter(sizeMm).Point;
            var module = size / modules.Length;
            var offset = align switch
            {
                DocumentAlign.Center => (layouter.Width - size) / 2,
                DocumentAlign.Right => layouter.Width - size,
                _ => 0,
            };
            yield return new Item(size + layouter.Sizes.Gap, (gfx, x, y) =>
            {
                for (var row = 0; row < modules.Length; row++)
                {
                    for (var column = 0; column < modules[row].Length; column++)
                    {
                        if (modules[row][column])
                        {
                            gfx.DrawRectangle(Ink, x + offset + (column * module), y + (row * module), module, module);
                        }
                    }
                }
            });
        }
    }

    private sealed class ImageBlock(byte[] png, double maxWidthMm, double maxHeightMm, DocumentAlign align) : IBlock, IDisposable
    {
        private XImage? _image;

        public IEnumerable<Item> Layout(Layouter layouter)
        {
            _image ??= XImage.FromStream(new MemoryStream(png));
            var image = _image;
            var maxWidth = Math.Min(XUnit.FromMillimeter(maxWidthMm).Point, layouter.Width);
            var maxHeight = XUnit.FromMillimeter(maxHeightMm).Point;
            var scale = Math.Min(1, Math.Min(maxWidth / image.PointWidth, maxHeight / image.PointHeight));
            var width = image.PointWidth * scale;
            var height = image.PointHeight * scale;
            var offset = align switch
            {
                DocumentAlign.Center => (layouter.Width - width) / 2,
                DocumentAlign.Right => layouter.Width - width,
                _ => 0,
            };
            yield return new Item(height + layouter.Sizes.Gap, (gfx, x, y) => gfx.DrawImage(image, x + offset, y, width, height));
        }

        public void Dispose() => _image?.Dispose();
    }

    private sealed class SignatureBlock(IReadOnlyList<string> labels) : IBlock
    {
        public IEnumerable<Item> Layout(Layouter layouter)
        {
            var small = layouter.Font(layouter.Sizes.Small);
            var gap = 24.0;
            var segment = (layouter.Width - (gap * (labels.Count - 1))) / labels.Count;
            yield return new Item(layouter.Sizes.Gap * 3);
            yield return new Item(LineHeight(layouter.Sizes.Small) + 4, (gfx, x, y) =>
            {
                for (var i = 0; i < labels.Count; i++)
                {
                    var left = x + (i * (segment + gap));
                    gfx.DrawLine(BlackLine, left, y, left + segment, y);
                    Write(gfx, Printable(labels[i]), small, Grey, left, y + 3, segment, DocumentAlign.Left);
                }
            });
        }
    }

    private sealed class SpaceBlock(double points) : IBlock
    {
        public IEnumerable<Item> Layout(Layouter layouter)
        {
            yield return new Item(points);
        }
    }

    private sealed class RuleBlock : IBlock
    {
        public IEnumerable<Item> Layout(Layouter layouter)
        {
            var gap = layouter.Sizes.Gap;
            yield return new Item(2 * gap, (gfx, x, y) => gfx.DrawLine(GreyLine, x, y + gap, x + layouter.Width, y + gap));
        }
    }

    private sealed class PageBreakBlock : IBlock
    {
        public IEnumerable<Item> Layout(Layouter layouter)
        {
            yield return new Item(0) { PageBreak = true };
        }
    }
}
