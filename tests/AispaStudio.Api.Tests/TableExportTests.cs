using System.Globalization;
using System.Text;
using AispaStudio.Api.Exports;
using AispaStudio.Contracts;
using ClosedXML.Excel;

namespace AispaStudio.Api.Tests;

/// <summary>Gemeinsamer Export-Dienst (Export/Import, Aufgabe A): eine Tabelle wird zu Excel oder CSV, beide Dateien werden zurückgelesen.</summary>
public sealed class TableExportTests
{
    private static ExportTable Sample() => new("Kunden",
    [
        new("Nachname", ColumnKind.Text),
        new("Geburtstag", ColumnKind.Date),
        new("Beginn", ColumnKind.Time),
        new("Betrag", ColumnKind.Money),
        new("Besuche", ColumnKind.Number),
        new("Werbung", ColumnKind.YesNo),
    ],
    [
        ["Müller-Öhlinger", new DateOnly(1985, 3, 14), new TimeOnly(14, 30), 1234.5m, 7, true],
        ["Huber; \"Steffi\"", null, null, 0.1m, 0, false],
    ]);

    [Fact]
    public void Excel_hat_fette_Kopfzeile_Autofilter_Typen_und_Umlaute()
    {
        var bytes = TableExport.ToExcel(Sample());
        SampleFiles.Save("Kunden_2026-11-09.xlsx", bytes);

        using var workbook = new XLWorkbook(new MemoryStream(bytes));
        var sheet = Assert.Single(workbook.Worksheets);
        Assert.Equal("Kunden", sheet.Name);
        Assert.Equal("Nachname", sheet.Cell(1, 1).GetString());
        Assert.True(sheet.Cell(1, 1).Style.Font.Bold);
        Assert.True(sheet.AutoFilter.IsEnabled);
        Assert.Equal("Müller-Öhlinger", sheet.Cell(2, 1).GetString());
        Assert.Equal(XLDataType.DateTime, sheet.Cell(2, 2).DataType);
        Assert.Equal(new DateTime(1985, 3, 14), sheet.Cell(2, 2).GetDateTime());
        Assert.Equal(XLDataType.TimeSpan, sheet.Cell(2, 3).DataType);
        Assert.Equal(new TimeSpan(14, 30, 0), sheet.Cell(2, 3).GetTimeSpan());
        Assert.Equal(XLDataType.Number, sheet.Cell(2, 4).DataType);
        Assert.Equal(1234.5, sheet.Cell(2, 4).GetDouble());
        Assert.Equal("#,##0.00", sheet.Cell(2, 4).Style.NumberFormat.Format);
        Assert.Equal(7, sheet.Cell(2, 5).GetDouble());
        Assert.Equal("Ja", sheet.Cell(2, 6).GetString());
        Assert.Equal("Nein", sheet.Cell(3, 6).GetString());
        Assert.True(sheet.Cell(3, 2).IsEmpty());
        Assert.True(sheet.Column(1).Width > sheet.Column(5).Width, "Spaltenbreite folgt dem Inhalt");
    }

    [Fact]
    public void Summe_steht_unter_dem_Autofilter_und_nur_Zeilen_mit_Ton_sind_gefaerbt()
    {
        var table = new ExportTable("Termine", [new("Gast", ColumnKind.Text), new("Preis", ColumnKind.Money)],
            [["Anna", 10m], ["Ben", 20m]], [RowTone.Normal, RowTone.Muted], ["Summe", 10m]);

        using var workbook = new XLWorkbook(new MemoryStream(TableExport.ToExcel(table)));
        var sheet = Assert.Single(workbook.Worksheets);

        Assert.Equal("A1:B3", sheet.AutoFilter.Range.RangeAddress.ToString());
        Assert.Equal(("Summe", 10d), (sheet.Cell(5, 1).GetString(), sheet.Cell(5, 2).GetDouble()));
        Assert.Equal(XLFillPatternValues.None, sheet.Cell(2, 2).Style.Fill.PatternType);
        Assert.Equal(XLFillPatternValues.Solid, sheet.Cell(3, 2).Style.Fill.PatternType);
        Assert.Equal(3, Encoding.UTF8.GetString(TableExport.ToCsv(table)[3..]).Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public void Csv_hat_BOM_Strichpunkt_Anfuehrungszeichen_und_Komma_im_Betrag()
    {
        var bytes = TableExport.ToCsv(Sample());
        SampleFiles.Save("Kunden_2026-11-09.csv", bytes);

        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
        var lines = Encoding.UTF8.GetString(bytes[3..]).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("Nachname;Geburtstag;Beginn;Betrag;Besuche;Werbung", lines[0]);
        Assert.Equal("Müller-Öhlinger;14.03.1985;14:30;1234,50;7;Ja", lines[1]);
        Assert.Equal("\"Huber; \"\"Steffi\"\"\";;;0,10;0;Nein", lines[2]);
        Assert.Equal(3, lines.Length);
    }

    [Fact]
    public void Csv_und_Excel_entschaerfen_Formeln_und_lassen_Zahlen_und_Telefonnummern_unveraendert()
    {
        var table = new ExportTable("Formeln", [new("Text", ColumnKind.Text), new("Betrag", ColumnKind.Money)],
        [
            ["=1+1", -5m],
            ["@SUM(A1)", null],
            ["-2+cmd|' /C calc'!A0", null],
            [new ExportCell("\tx", ColumnKind.Text), null],
            ["+43 660 123-45 67", null],
            ["+43 (0)1 234/5", "-12,50"],
        ]);

        var lines = Encoding.UTF8.GetString(TableExport.ToCsv(table)[3..]).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(["Text;Betrag", "'=1+1;-5,00", "'@SUM(A1);", "'-2+cmd|' /C calc'!A0;", "'\tx;", "+43 660 123-45 67;", "+43 (0)1 234/5;-12,50"], lines);

        // Excel: Kennzeichen der Zelle statt eines sichtbaren Apostrophs.
        using var workbook = new XLWorkbook(new MemoryStream(TableExport.ToExcel(table)));
        var sheet = workbook.Worksheet(1);
        Assert.Equal("=1+1", sheet.Cell(2, 1).GetString());
        Assert.Equal([true, true, true, true, false, false], Enumerable.Range(2, 6).Select(row => sheet.Cell(row, 1).Style.IncludeQuotePrefix));
    }

    [Fact]
    public void Dateiname_ist_sprechend_ohne_Umlaute_mit_Datum()
    {
        Assert.Equal("Kunden_2026-11-09.xlsx", ExportFiles.Name("Kunden", ExportFormat.Xlsx, new DateOnly(2026, 11, 9)));
        Assert.Equal("Belege_Maerz_2026-11-09.csv", ExportFiles.Name("Belege März", ExportFormat.Csv, new DateOnly(2026, 11, 9)));
        Assert.Equal("Termin_2026-11-12_1400.ics", ExportFiles.Name("Termin", ExportFormat.Ics, new DateOnly(2026, 11, 12), new TimeOnly(14, 0)));
        Assert.Equal("Kontakt_Oehlinger.vcf", ExportFiles.Name("Kontakt Öhlinger", ExportFormat.Vcf));
    }

    [Fact]
    public void Mehr_als_50000_Zeilen_werden_abgelehnt()
    {
        var rows = Enumerable.Range(0, TableExport.MaxRows + 1).Select(i => new object?[] { i.ToString(CultureInfo.InvariantCulture) }).ToList();
        var table = new ExportTable("Zu groß", [new("Nr", ColumnKind.Text)], rows);

        Assert.True(TableExport.TooLarge(table));
        Assert.False(TableExport.TooLarge(Sample()));
        Assert.Contains("50.000", TableExport.TooLargeMessage, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("xlsx", ExportFormat.Xlsx)]
    [InlineData("CSV", ExportFormat.Csv)]
    [InlineData(" portal ", ExportFormat.Portal)]
    [InlineData("vcf", ExportFormat.Vcf)]
    [InlineData("ics", ExportFormat.Ics)]
    [InlineData("1", null)]
    [InlineData("odt", null)]
    [InlineData(null, null)]
    public void Format_aus_der_Abfrage_klein_geschrieben_ohne_Zahlen(string? text, ExportFormat? expected) => Assert.Equal(expected, ExportFiles.Parse(text));
}
