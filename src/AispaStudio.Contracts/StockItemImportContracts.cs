namespace AispaStudio.Contracts;

/// <summary>Was der Import mit einer Zeile der Lagerartikel-Datei macht: neu anlegen, ändern, unverändert lassen oder wegen eines Fehlers nicht übernehmen.</summary>
public enum StockImportRowStatus
{
    New,
    Update,
    Unchanged,
    Invalid,
}

/// <summary>Ein Fehler in der Datei: <c>Row</c> zählt wie in Excel (Kopfzeile ist 1), <c>Column</c> ist der Spaltenkopf, <c>Value</c> der Wert der Zelle.</summary>
public sealed record StockImportProblem(int Row, string Column, string Value, string Reason);

/// <summary>Eine Zeile der Vorschau; <c>Reason</c> nennt bei „Invalid“ den ersten Fehler.</summary>
public sealed record StockImportRowPreview(int Row, StockImportRowStatus Status, string? Code, string Name, string? Reason);

/// <summary>
/// Vorschau des Imports der Lagerartikel: Zähler, Hinweise (<c>Warnings</c>), die ersten 20 Zeilen und alle Fehler. <c>OpeningStocks</c>: Zahl der neuen Zeilen mit Anfangsbestand,
/// der als Wareneingang gebucht würde. Ändert nichts.
/// </summary>
public sealed record StockImportPreview(string FileName, int Rows, int New, int Updated, int Unchanged, int Invalid, IReadOnlyList<string> Warnings,
    IReadOnlyList<StockImportRowPreview> Sample, IReadOnlyList<StockImportProblem> Errors, int OpeningStocks);

/// <summary>Ein vom Import vergebener hauseigener Code zu einer Zeile der Datei.</summary>
public sealed record StockImportAssignedCode(int Row, string Code);

/// <summary>
/// Ergebnis des Imports der Lagerartikel. <c>Applied</c>: ob geschrieben wurde (nie bei Probelauf und nie, wenn die Datei Fehler hat; dann nichts).
/// <c>AssignedCodes</c>: die vergebenen Codes (Zeile → Code), nur wenn geschrieben wurde. <c>OpeningBooked</c>: Zahl der Anfangsbestände, die als Wareneingang gebucht wurden
/// (im Probelauf: gebucht würden). <c>ResultFile</c>: die Ergebnisdatei dieses Laufs (Excel, eine Zeile je Datenzeile mit dem ausgeführten Status und dem vergebenen Code),
/// nur wenn geschrieben wurde.
/// </summary>
public sealed record StockImportResult(bool DryRun, bool Applied, int New, int Updated, int Unchanged, int Invalid, IReadOnlyList<string> Warnings,
    IReadOnlyList<StockImportProblem> Errors, IReadOnlyList<StockImportAssignedCode> AssignedCodes, int OpeningBooked, byte[]? ResultFile = null);
