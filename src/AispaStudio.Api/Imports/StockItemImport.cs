using System.Security.Cryptography;
using AispaStudio.Api.Exports;
using AispaStudio.Api.Stock;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Importing;

/// <summary>
/// Import der Lagerartikel (Export/Import, Aufgabe E): Stammdaten und, nur für neu angelegte Zeilen, ein Anfangsbestand als Wareneingang. Die Analyse ist <see cref="StockItemImportAnalyzer"/> (rein); dieser Dienst legt
/// die Prüfungen des Formulars darüber (<see cref="StockItems.CheckAsync"/>) und schreibt über <see cref="StockItems"/>, also mit denselben Regeln wie beim Speichern im Formular.
/// Der Anfangsbestand läuft über <see cref="StockService.AddAsync"/>, also über denselben Weg wie ein Wareneingang von Hand. Bekannte Codes buchen nie, ein zweiter Lauf verdoppelt den Bestand nicht.
/// Geschrieben wird alles oder nichts in einer Transaktion (samt Zeile im Import-Protokoll): hat die Datei einen Fehler, bleibt der Bestand unverändert und alle Fehlerzeilen werden gemeldet.
/// </summary>
internal sealed class StockItemImport(IStockItemRepository items, StockItems stockItems, StockService stock, StoragePlaces storagePlaces, IImportLogRepository importLog, TimeProvider time,
    IStockPrices prices)
{
    public const string Kind = "Lager";
    public const string OpeningReason = "Erstbefüllung per Import";
    public const string AlreadyImported = "Diese Datei wurde schon importiert.";

    public const long MaxBytes = 10 * 1024 * 1024;
    public const int PreviewRows = 20;
    private const int MaxWarnings = 100;

    private sealed class RowFailedException(StockImportRow row, IReadOnlyList<StockImportProblem> problems) : Exception("Eine Zeile des Imports ist fehlgeschlagen.")
    {
        public StockImportRow Row { get; } = row;

        public IReadOnlyList<StockImportProblem> Problems { get; } = problems;
    }

    /// <summary>SHA-256 der Datei als Hex in Kleinbuchstaben (64 Zeichen).</summary>
    public static string HashOf(byte[] data) => Convert.ToHexStringLower(SHA256.HashData(data));

    /// <summary>Ob die Datei (SHA-256 als Hex) schon einmal echt importiert wurde.</summary>
    public Task<bool> AlreadyImportedAsync(string fileHash, CancellationToken ct) => importLog.HasRunAsync(Kind, fileHash, ct);

    /// <summary>Hängt den Hinweis „Diese Datei wurde schon importiert.“ an die Analyse, wenn es die Datei schon gibt (für Vorschau, Probelauf und Ergebnisdatei).</summary>
    public async Task<StockImportAnalysis> WithRepeatWarningAsync(StockImportAnalysis analysis, string fileHash, CancellationToken ct) =>
        await AlreadyImportedAsync(fileHash, ct) ? analysis with { FileWarnings = [.. analysis.FileWarnings, AlreadyImported] } : analysis;

    /// <summary>
    /// Prüft alle Zeilen gegen den Bestand und die Regeln des Formulars, ohne etwas zu ändern. Mit <paramref name="locationId"/> gelten die Lagerorte dieses Standorts
    /// für die Spalte „Lagerort“; ohne Standort ist ein Anfangsbestand ein Fehler der Zeile.
    /// </summary>
    public async Task<StockImportAnalysis> AnalyzeAsync(StockImportSheet sheet, bool allowDuplicateNames, Guid? locationId, CancellationToken ct)
    {
        List<StoragePlaceDto>? places = null;
        if (locationId is { } location)
        {
            places = await storagePlaces.ListAsync(location, ct);
            if (places.Count == 0)
            {
                return new StockImportAnalysis("Der Standort wurde nicht gefunden.", [], []);
            }
        }

        var primary = await prices.ForCurrencyAsync((await prices.CurrenciesAsync(ct))[0], ct);
        var analysis = StockItemImportAnalyzer.Analyze(sheet, await items.ListAllAsync(ct), allowDuplicateNames, places, primary);
        if (locationId is { } at && analysis.FileError is null && (await prices.ForLocationAsync(at, ct)).Currency != primary.Currency)
        {
            analysis = analysis with { FileWarnings = [.. analysis.FileWarnings, $"Die Spalte „Einkaufspreis“ gilt in {primary.Currency}."] };
        }
        if (analysis.FileError is not null)
        {
            return analysis;
        }

        var rows = new List<StockImportRow>(analysis.Rows.Count);
        foreach (var row in analysis.Rows)
        {
            if (row.Input is null || row.Status == StockImportRowStatus.Unchanged
                || await stockItems.CheckAsync(row.Input, row.ExistingId, ct) is not { } errors)
            {
                rows.Add(row);
                continue;
            }

            var problems = errors.All.Select(e =>
            {
                var column = StockImportColumns.ForField(e.Field);
                return new StockImportProblem(row.Line.Number, column, CellValue(sheet, row.Line, column), e.Message);
            }).ToList();
            rows.Add(row with { Status = StockImportRowStatus.Invalid, Input = null, ExistingId = null, Problems = problems });
        }

        return analysis with { Rows = rows };
    }

    /// <summary>
    /// Schreibt die Zeilen (nicht bei Probelauf und nicht, wenn eine Zeile fehlerhaft ist), bucht die Anfangsbestände neuer Zeilen als Wareneingang und trägt den Lauf ins
    /// Import-Protokoll ein; liefert Zähler, Fehler und die vergebenen Codes.
    /// </summary>
    public async Task<StockImportResult> RunAsync(StockImportAnalysis analysis, bool dryRun, Guid? locationId, string fileName, string fileHash, string? userId, CancellationToken ct)
    {
        var rows = analysis.Rows;
        var warnings = Warnings(analysis);
        var assigned = new List<StockImportAssignedCode>();
        var invalid = rows.Any(r => r.Status == StockImportRowStatus.Invalid);
        if (dryRun || invalid)
        {
            return Result(rows, warnings, dryRun, false, assigned);
        }

        try
        {
            await items.InTransactionAsync(async () =>
            {
                assigned.Clear();
                // Alle Materialzeilen auf einmal in der Reihenfolge der Ids sperren wie der Bestelleingang, nicht Zeile für Zeile der Datei.
                await prices.LockAsync([.. rows.Where(r => r.Status == StockImportRowStatus.Update).Select(r => r.ExistingId!.Value)], ct);
                foreach (var row in rows.Where(r => r.Status is StockImportRowStatus.New or StockImportRowStatus.Update))
                {
                    assigned.AddRange(await WriteAsync(row, locationId, userId, ct));
                }

                await importLog.AddAsync(LogEntry(rows, fileName, fileHash), ct);
            }, ct);
        }
        catch (RowFailedException failed)
        {
            var failedRows = rows.Select(r => r == failed.Row ? r with { Status = StockImportRowStatus.Invalid, Problems = failed.Problems } : r).ToList();
            return Result(failedRows, warnings, dryRun, false, []);
        }

        return Result(rows, warnings, dryRun, true, assigned);
    }

    private ImportEntry LogEntry(IReadOnlyList<StockImportRow> rows, string fileName, string fileHash) => new()
    {
        Kind = Kind,
        FileName = fileName.Length > 200 ? fileName[..200] : fileName,
        RowCount = rows.Count,
        Created = Count(rows, StockImportRowStatus.New),
        Merged = Count(rows, StockImportRowStatus.Update),
        Skipped = Count(rows, StockImportRowStatus.Unchanged),
        Failed = Count(rows, StockImportRowStatus.Invalid),
        FileHash = fileHash,
        CreatedAt = time.GetUtcNow(),
    };

    private async Task<IEnumerable<StockImportAssignedCode>> WriteAsync(StockImportRow row, Guid? locationId, string? userId, CancellationToken ct)
    {
        var input = row.Input!;
        var result = row.Status == StockImportRowStatus.New
            ? await stockItems.CreateAsync(input, ct)
            : await stockItems.UpdateAsync(row.ExistingId!.Value, input, ct);
        if (result.NotFound)
        {
            throw new RowFailedException(row, [new StockImportProblem(row.Line.Number, StockImportColumns.Code, row.Code ?? "", "Das Material gibt es nicht mehr.")]);
        }

        if (result.Errors is { } errors)
        {
            throw new RowFailedException(row, [.. errors.All.Select(e => new StockImportProblem(row.Line.Number, StockImportColumns.ForField(e.Field), "", e.Message))]);
        }

        if (row.Status == StockImportRowStatus.New && row.Opening is { } opening)
        {
            await BookOpeningAsync(row, result.Item!, opening, locationId!.Value, userId, ct);
        }

        return input.AssignCode ? [new StockImportAssignedCode(row.Line.Number, result.Item!.Barcode!)] : [];
    }

    /// <summary>Bucht den Anfangsbestand als Wareneingang in der Einheit des Materials, mit dem Einstandspreis des Materials, Charge und Ablaufdatum.</summary>
    private async Task BookOpeningAsync(StockImportRow row, StockItem item, StockImportOpening opening, Guid locationId, string? userId, CancellationToken ct)
    {
        // Die Preisspalte ist die erste Währung; ein Standort in anderer Währung bucht den Anfangsbestand mit seinem Preis oder ohne.
        var cost = (await prices.ForLocationAsync(locationId, ct)).Of(item.Id);
        var movement = new StockMovementInput(item.Id, StockMovementKind.GoodsReceipt, opening.Quantity, cost, null, OpeningReason, opening.Batch,
            opening.ExpiresOn, opening.PlaceId);
        if ((await stock.AddAsync(locationId, movement, userId, ct)).Errors is { } errors)
        {
            throw new RowFailedException(row, [.. errors.All.Select(e => new StockImportProblem(row.Line.Number, StockImportColumns.ForField(e.Field), "", e.Message))]);
        }
    }

    private static StockImportResult Result(IReadOnlyList<StockImportRow> rows, IReadOnlyList<string> warnings, bool dryRun, bool applied, IReadOnlyList<StockImportAssignedCode> assigned) =>
        new(dryRun, applied, Count(rows, StockImportRowStatus.New), Count(rows, StockImportRowStatus.Update), Count(rows, StockImportRowStatus.Unchanged),
            Count(rows, StockImportRowStatus.Invalid), warnings, [.. rows.SelectMany(r => r.Problems)], assigned, applied || dryRun ? OpeningCount(rows) : 0,
            applied ? TableExport.ToExcel(StockItemImportResultTable.Build(rows, assigned)) : null);

    private static int OpeningCount(IReadOnlyList<StockImportRow> rows) => rows.Count(r => r.Status == StockImportRowStatus.New && r.Opening is not null);

    public static StockImportPreview Preview(string fileName, StockImportAnalysis analysis) =>
        new(fileName, analysis.Rows.Count, Count(analysis.Rows, StockImportRowStatus.New), Count(analysis.Rows, StockImportRowStatus.Update),
            Count(analysis.Rows, StockImportRowStatus.Unchanged), Count(analysis.Rows, StockImportRowStatus.Invalid), Warnings(analysis),
            [.. analysis.Rows.Take(PreviewRows).Select(r => new StockImportRowPreview(r.Line.Number, r.Status, r.Code, r.Name, (r.Problems.Count > 0 ? r.Problems[0].Reason : null)))],
            [.. analysis.Rows.SelectMany(r => r.Problems)], OpeningCount(analysis.Rows));

    private static int Count(IReadOnlyList<StockImportRow> rows, StockImportRowStatus status) => rows.Count(r => r.Status == status);

    private static List<string> Warnings(StockImportAnalysis analysis) =>
        [.. analysis.FileWarnings.Concat(analysis.Rows.SelectMany(r => r.Warnings)).Take(MaxWarnings)];

    private static string CellValue(StockImportSheet sheet, StockImportLine line, string column)
    {
        var index = sheet.Headers.ToList().FindIndex(h => string.Equals(h.Trim(), column, StringComparison.OrdinalIgnoreCase));
        return index < 0 ? "" : line.Cell(index).Text;
    }
}
