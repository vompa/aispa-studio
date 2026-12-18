using System.Globalization;
using ClosedXML.Excel;

namespace AispaStudio.Api.Importing;

/// <summary>Eine Zelle der Lager-Importdatei: der Text und ob es in Excel eine Zahlzelle war (Text und CSV sind nie Zahlzellen).</summary>
internal sealed record StockImportCell(string Text, bool IsNumber)
{
    public static readonly StockImportCell Empty = new("", false);
}

internal sealed record StockImportLine(int Number, IReadOnlyList<StockImportCell> Cells)
{
    public StockImportCell Cell(int column) => column >= 0 && column < Cells.Count ? Cells[column] : StockImportCell.Empty;
}

internal sealed record StockImportSheet(IReadOnlyList<string> Headers, IReadOnlyList<StockImportLine> Lines);

/// <summary>
/// Liest die Importdatei der Lagerartikel. CSV liest <see cref="ImportFile"/> (alles Text); Excel liest diese Klasse selbst, weil der Import Zahlzellen von Text trennen muss
/// (Zahlen aus Excel gelten, wie sie sind; Text nur mit Komma als Dezimalzeichen). <see cref="ImportFile"/> bleibt unverändert, der Kunden-Import baut darauf.
/// </summary>
internal static class StockImportFile
{
    public static StockImportSheet? Read(byte[] data, string fileName)
    {
        if (!ImportFile.IsExcel(fileName))
        {
            return ImportFile.Read(data, fileName) is { } csv
                ? new StockImportSheet(csv.Headers, [.. csv.Lines.Select(l => new StockImportLine(l.Number, [.. l.Cells.Select(c => new StockImportCell(c, false))]))])
                : null;
        }

        try
        {
            return ReadExcel(data);
        }
        catch (Exception e) when (e is InvalidDataException or FormatException or ArgumentException or InvalidOperationException
            or global::System.IO.FileFormatException or NotSupportedException)
        {
            return null;
        }
    }

    private static StockImportSheet ReadExcel(byte[] data)
    {
        using var stream = new MemoryStream(data);
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheets.First();
        if (sheet.RangeUsed() is not { } used)
        {
            return new StockImportSheet([], []);
        }

        var width = used.LastColumn().ColumnNumber();
        var headers = Enumerable.Range(1, width).Select(c => Convert(sheet.Cell(1, c)).Text.Trim()).ToList();
        var lines = new List<StockImportLine>();
        for (var row = 2; row <= used.LastRow().RowNumber(); row++)
        {
            var cells = Enumerable.Range(1, width).Select(c => Convert(sheet.Cell(row, c))).ToList();
            if (cells.Any(c => c.Text.Length > 0))
            {
                lines.Add(new StockImportLine(row, cells));
            }
        }

        return new StockImportSheet(headers, lines);
    }

    private static StockImportCell Convert(IXLCell cell) => cell.DataType switch
    {
        XLDataType.Number => new StockImportCell(cell.GetDouble().ToString("0.##########", CultureInfo.InvariantCulture), true),
        XLDataType.DateTime => new StockImportCell(cell.GetDateTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), false),
        XLDataType.Blank => StockImportCell.Empty,
        _ => new StockImportCell(cell.GetFormattedString().Trim(), false),
    };
}
