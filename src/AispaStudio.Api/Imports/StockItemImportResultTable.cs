using AispaStudio.Api.Exports;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Importing;

/// <summary>
/// Die Ergebnisdatei des Lager-Imports: eine Zeile je Datenzeile der hochgeladenen Datei mit Zeile (wie in Excel), Status, Code, Bezeichnung und Meldung.
/// Gebaut aus der Analyse der Vorschau; die beim Import tatsächlich vergebenen Codes liefert der Import selbst (<c>AssignedCodes</c>).
/// </summary>
internal static class StockItemImportResultTable
{
    public const string CodeToAssign = "(wird vergeben)";

    public static ExportTable Build(StockImportAnalysis analysis)
    {
        ExportColumn[] columns =
        [
            new("Zeile", ColumnKind.Number), new("Status", ColumnKind.Text), new("Code", ColumnKind.Text), new("Bezeichnung", ColumnKind.Text), new("Meldung", ColumnKind.Text),
        ];
        var rows = analysis.Rows.Select(r => new object?[]
        {
            r.Line.Number, StatusText(r.Status), r.Code ?? (r.Status == StockImportRowStatus.Invalid ? "" : CodeToAssign), r.Name, MessageOf(r),
        }).ToList();
        return new ExportTable("Ergebnis", columns, rows);
    }

    private static string StatusText(StockImportRowStatus status) => status switch
    {
        StockImportRowStatus.New => "neu",
        StockImportRowStatus.Update => "geändert",
        StockImportRowStatus.Unchanged => "unverändert",
        _ => "Fehler",
    };

    private static string MessageOf(StockImportRow row) =>
        string.Join(" ", row.Problems.Select(p => $"{p.Column}: {p.Reason}").Concat(row.Warnings));
}
