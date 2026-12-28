using System.Globalization;
using System.Security.Claims;
using AispaStudio.Api.Access;
using AispaStudio.Api.Exports;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace AispaStudio.Api.Importing;

/// <summary>
/// Import der Lagerartikel (Export/Import, Aufgabe E): Vorschau, Import oder Probelauf und Ergebnisdatei, nur für Inhaberin und Geschäftsführung. Die Köpfe der Datei heißen wie im Export
/// „Lagerartikel“, eine Zuordnung gibt es nicht. Die Datei kommt bei jedem Schritt neu mit (<c>multipart/form-data</c>), die API hält nichts zwischen den Schritten fest.
/// </summary>
internal static class StockItemImportEndpoints
{
    private const string LeadershipOnly = "Lagerartikel importiert nur die Leitung.";

    public static IEndpointRouteBuilder MapStockItemImportEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/stock/items/import").WithTags("Lager").RequirePermission(AccessRight.ManageCatalog).DisableAntiforgery();

        group.MapPost("/preview", async Task<Results<Ok<StockImportPreview>, ValidationProblem, ProblemHttpResult>> (
                IFormFile file, [FromForm] bool? allowDuplicateNames, [FromForm] Guid? locationId, AccessService access, StockItemImport import, CancellationToken ct) =>
            {
                if (await access.CurrentAsync(ct) is not { IsOwnerLevel: true } current || (locationId is { } location && !current.CanSee(location)))
                {
                    return (ProblemHttpResult)PermissionExtensions.Forbidden(LeadershipOnly);
                }

                var (sheet, hash, problem) = await ReadAsync(file, ct);
                if (sheet is null)
                {
                    return problem!;
                }

                var analysis = await import.AnalyzeAsync(sheet, allowDuplicateNames ?? false, locationId, ct);
                return analysis.FileError is { } error
                    ? ExportRequests.Problem("file", error)
                    : TypedResults.Ok(StockItemImport.Preview(Path.GetFileName(file.FileName), await import.WithRepeatWarningAsync(analysis, hash!, ct)));
            })
            .WithName("PreviewStockItemImport")
            .WithSummary("Liest eine Excel- oder CSV-Datei der Lagerartikel (bis 10 MB, 5 000 Zeilen, erste Zeile Spaltenköpfe wie im Export „Lagerartikel“) und zeigt Zähler "
                + "neu, ändern, unverändert und fehlerhaft, Hinweise (auch, wenn dieselbe Datei schon importiert wurde), die ersten 20 Zeilen und alle Fehler mit Zeile, Spalte, Wert und Grund. "
                + "Optionale Spalten Anfangsbestand, Lagerort, Charge und Ablaufdatum: locationId (Standort) ist Pflicht, sobald eine neue Zeile einen Anfangsbestand hat. Ändert nichts.");

        group.MapPost("/", async Task<Results<Ok<StockImportResult>, ValidationProblem, ProblemHttpResult>> (
                IFormFile file, [FromForm] bool? dryRun, [FromForm] bool? allowDuplicateNames, [FromForm] Guid? locationId, ClaimsPrincipal user, AccessService access,
                StockItemImport import, CancellationToken ct) =>
            {
                if (await access.CurrentAsync(ct) is not { IsOwnerLevel: true } current || (locationId is { } location && !current.CanSee(location)))
                {
                    return (ProblemHttpResult)PermissionExtensions.Forbidden(LeadershipOnly);
                }

                var (sheet, hash, problem) = await ReadAsync(file, ct);
                if (sheet is null)
                {
                    return problem!;
                }

                var probe = dryRun ?? false;
                if (!probe && await import.AlreadyImportedAsync(hash!, ct))
                {
                    return ExportRequests.Problem("file", StockItemImport.AlreadyImported);
                }

                var analysis = await import.AnalyzeAsync(sheet, allowDuplicateNames ?? false, locationId, ct);
                if (analysis.FileError is { } error)
                {
                    return ExportRequests.Problem("file", error);
                }

                analysis = probe ? await import.WithRepeatWarningAsync(analysis, hash!, ct) : analysis;
                return TypedResults.Ok(await import.RunAsync(analysis, probe, locationId, Path.GetFileName(file.FileName), hash!, user.FindFirstValue(ClaimTypes.NameIdentifier), ct));
            })
            .WithName("ImportStockItems")
            .WithSummary("Importiert die Lagerartikel der Datei. Schlüssel ist der Code: ein bekannter Code ändert (nur nicht-leere Zellen überschreiben), ein unbekannter legt neu an, "
                + "ohne Code wird neu angelegt und ein Code vergeben (außer es gibt schon ein Material mit gleicher Bezeichnung und Einheit, dann Fehler, wenn allowDuplicateNames nicht gesetzt ist). "
                + "Der Import legt nur Material an, nie Kassa-Artikel, und deaktiviert nichts. Mit Fehlern in der Datei wird nichts geschrieben (alles oder nichts). Mit dryRun=true nur zählen. "
                + "Ein Anfangsbestand (Spalten Anfangsbestand, Lagerort, Charge, Ablaufdatum; locationId ist dann Pflicht) wird nur für neu angelegte Zeilen als Wareneingang mit dem Grund „Erstbefüllung per Import“ "
                + "gebucht. Jeder echte Lauf steht im Import-Protokoll; dieselbe Datei (SHA-256) wird kein zweites Mal importiert. Nach einem echten Lauf enthält resultFile die Ergebnisdatei "
                + "(Excel) mit dem ausgeführten Status und dem vergebenen Code je Zeile.");

        group.MapPost("/result", async Task<Results<FileContentHttpResult, ValidationProblem, ProblemHttpResult>> (
                IFormFile file, [FromForm] bool? allowDuplicateNames, [FromForm] Guid? locationId, AccessService access, StockItemImport import, CancellationToken ct) =>
            {
                if (await access.CurrentAsync(ct) is not { IsOwnerLevel: true } current || (locationId is { } location && !current.CanSee(location)))
                {
                    return (ProblemHttpResult)PermissionExtensions.Forbidden(LeadershipOnly);
                }

                var (sheet, _, problem) = await ReadAsync(file, ct);
                if (sheet is null)
                {
                    return problem!;
                }

                var analysis = await import.AnalyzeAsync(sheet, allowDuplicateNames ?? false, locationId, ct);
                return analysis.FileError is { } error
                    ? ExportRequests.Problem("file", error)
                    : TypedResults.File(TableExport.ToExcel(StockItemImportResultTable.Build(analysis)), ExportFiles.ContentType(ExportFormat.Xlsx), "lager-import-ergebnis.xlsx");
            })
            .WithName("StockItemImportResult")
            .WithSummary("Prüft die Datei wie die Vorschau und liefert eine Excel-Datei lager-import-ergebnis.xlsx mit einer Zeile je Datenzeile: Zeile (wie in Excel), Status "
                + "(neu, geändert, unverändert, Fehler), Code (ohne Code in der Datei „(wird vergeben)“), Bezeichnung und Meldung. Ändert nichts. Gilt für den Stand vor dem Import; "
                + "die Ergebnisdatei eines echten Laufs liefert der Import selbst (resultFile).");

        return routes;
    }

    private static async Task<(StockImportSheet? Sheet, string? Hash, ValidationProblem? Problem)> ReadAsync(IFormFile file, CancellationToken ct)
    {
        var name = Path.GetFileName(file.FileName ?? "");
        if (!ImportFile.IsExcel(name) && !ImportFile.IsCsv(name))
        {
            return (null, null, ExportRequests.Problem("file", "Bitte eine Excel-Datei (.xlsx) oder CSV-Datei wählen."));
        }

        if (file.Length is 0 or > StockItemImport.MaxBytes)
        {
            return (null, null, ExportRequests.Problem("file", file.Length == 0 ? "Die Datei ist leer." : "Die Datei ist größer als 10 MB. Bitte in mehrere Dateien aufteilen."));
        }

        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);
        var bytes = buffer.ToArray();
        var sheet = StockImportFile.Read(bytes, name);
        if (sheet is null || sheet.Headers.All(h => h.Length == 0))
        {
            return (null, null, ExportRequests.Problem("file", "Die Datei lässt sich nicht lesen. In der ersten Zeile müssen die Spaltenköpfe stehen."));
        }

        return sheet.Lines.Count > StockItemImportAnalyzer.MaxRows
            ? (null, null, ExportRequests.Problem("file", $"Die Datei hat {sheet.Lines.Count} Zeilen; höchstens {StockItemImportAnalyzer.MaxRows.ToString("N0", CultureInfo.GetCultureInfo("de-AT"))} je Import. Bitte in mehrere Dateien aufteilen."))
            : (sheet, StockItemImport.HashOf(bytes), null);
    }
}
