using AispaStudio.Api.Exports;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Importing;

/// <summary>
/// Die Ergebnisdatei des Lager-Imports: eine Zeile je Datenzeile der hochgeladenen Datei mit Zeile (wie in Excel), Status, Code, Bezeichnung und Meldung.
/// Vor dem Lauf aus der Analyse (Code „(wird vergeben)“), nach dem Lauf aus den ausgeführten Zeilen mit den vergebenen Codes.
/// </summary>
internal static class StockItemImportResultTable
{
    public const string CodeToAssign = "(wird vergeben)";

    public static ExportTable Build(StockImportAnalysis analysis) => Build(analysis.Rows, []);

    public static ExportTable Build(IReadOnlyList<StockImportRow> rows, IReadOnlyList<StockImportAssignedCode> assigned)
    {
        var codes = assigned.ToDictionary(a => a.Row, a => a.Code);
        ExportColumn[] columns =
        [
            new("Zeile", ColumnKind.Number), new("Status", ColumnKind.Text), new("Code", ColumnKind.Text), new("Bezeichnung", ColumnKind.Text), new("Meldung", ColumnKind.Text),
        ];
        var lines = rows.Select(r => new object?[]
        {
            r.Line.Number, StatusText(r.Status), codes.GetValueOrDefault(r.Line.Number) ?? r.Code ?? (r.Status == StockImportRowStatus.Invalid ? "" : CodeToAssign), r.Name, MessageOf(r),
        }).ToList();
        return new ExportTable("Ergebnis", columns, lines);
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
