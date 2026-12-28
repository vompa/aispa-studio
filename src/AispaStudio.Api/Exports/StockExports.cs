using AispaStudio.Api.Access;
using AispaStudio.Api.Data;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.Stock;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using static AispaStudio.Api.Exports.ExportRequests;

namespace AispaStudio.Api.Exports;

/// <summary>
/// Listen des Lagers als Excel oder CSV (Export/Import, Aufgabe D), nur für die Leitung: Bestand je Lagerort, Inventur mit Differenzen (eingereichte Zählung),
/// Bewegungen eines Zeitraums, Bestellungen wie auf der Seite und die Ablaufliste der Chargen. Die Zahlen kommen aus denselben Diensten wie die Seite „Lager“.
/// </summary>
internal static class StockExports
{
    private const string Levels = "levels";
    private const string Count = "count";
    private const string Movements = "movements";
    private const string Orders = "orders";
    private const string Expiry = "expiry";
    private const string CountSheet = "countsheet";

    public const string NoCount = "Keine eingereichte oder abgeschlossene Zählung an diesem Standort.";

    private static readonly string[] Lists = [Levels, Count, Movements, Orders, Expiry, CountSheet];

    public static IEndpointRouteBuilder MapStockExportEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/stock/locations/{locationId:guid}/export", async Task<Results<FileContentHttpResult, ValidationProblem, NotFound, ProblemHttpResult>> (
                Guid locationId, string? list, DateOnly? from, DateOnly? until, Guid? sessionId, Guid? placeId, bool? includeStock, string? format, AispaDbContext db, AccessService accessService,
                StockService stock, StockCountSessions counts, PurchaseOrders orders, ExportLog log, TimeProvider time, CancellationToken ct) =>
            {
                var (request, failure) = await LeadershipListAsync(locationId, list, Lists, format, db, accessService, ct);
                if (request is null)
                {
                    return failure!;
                }

                var zone = ZoneOf(request.Location);
                var today = LocalTime.LocalDate(time.GetUtcNow(), zone);
                switch (request.List)
                {
                    case Levels:
                        return await FileAsync(await LevelTableAsync(db, stock, locationId, ct), request.Format, "Bestand je Lagerort", null, "Lagerbestand", today, log, ct);
                    case Count:
                        var sessions = await counts.ListAsync(locationId, null, ct);
                        var session = sessionId is { } id
                            ? sessions.FirstOrDefault(s => s.Id == id)
                            : sessions.FirstOrDefault(s => s.Status == StockCountSessionStatus.Submitted) ?? sessions.FirstOrDefault(s => s.Status == StockCountSessionStatus.Closed);
                        if (session is null)
                        {
                            return sessionId is null ? Problem("list", NoCount) : TypedResults.NotFound();
                        }

                        var counted = LocalTime.LocalDate(session.StartedAt, zone);
                        return await FileAsync(CountTable(session, await StockCodeLookup.AllAsync(db, ct)), request.Format, "Inventur", $"{session.StoragePlaceName}, {Day(counted)}", "Inventur", counted, log, ct);
                    case Orders:
                        return await FileAsync(OrderTable(await orders.ListAsync(locationId, ct), zone), request.Format, "Bestellungen", null, "Bestellungen", today, log, ct);
                    case Expiry:
                        return await FileAsync(ExpiryTable(await stock.BatchesAsync(locationId, ct), await StockCodeLookup.AllAsync(db, ct)), request.Format, "Ablaufliste", null, "Ablaufliste", today, log, ct);
                    case CountSheet:
                        return await CountSheetAsync(request, placeId, includeStock ?? true, today, db, stock, log, ct);
                }

                if (RangeError(from, until) is { } rangeError)
                {
                    return Problem("from", rangeError);
                }

                var table = await MovementTableAsync(db, locationId, LocalTime.Day(from!.Value, zone).From, LocalTime.Day(until!.Value, zone).Until, zone, ct);
                return await FileAsync(table, request.Format, "Lagerbewegungen", $"{Day(from.Value)} bis {Day(until.Value)}", "Lagerbewegungen", from, log, ct);
            })
            .WithTags("Lager")
            .RequirePermission(AccessRight.ManageLocation)
            .WithName("ExportStockList")
            .WithSummary("Listen des Lagers als Excel oder CSV, nur für die Leitung: list=levels (Bestand je Lagerort), count (Inventur mit Differenzen: sessionId oder die "
                + "zuletzt eingereichte Zählung), movements (Bewegungen von from bis until), orders (Bestellungen), expiry (Ablaufliste der Chargen), "
                + "countsheet (leere Zählliste je Lagerort, placeId oder das Hauptlager; includeStock=false lässt das Soll weg).");

        routes.MapGet("/api/stock/items/export", async Task<Results<FileContentHttpResult, ValidationProblem, NotFound, ProblemHttpResult>> (
                string? format, bool? template, AispaDbContext db, AccessService accessService, ExportLog log, TimeProvider time, IStockPrices prices, CancellationToken ct) =>
            {
                if (!(await accessService.CurrentAsync(ct))!.IsOwnerLevel)
                {
                    return (ProblemHttpResult)PermissionExtensions.Forbidden(LeadershipOnly);
                }

                if ((format is null ? ExportFormat.Xlsx : TableFormat(format)) is not { } kind)
                {
                    return Problem("format", TableFormatsOnly);
                }

                var asTemplate = template ?? false;
                // Die Preisspalte ist die erste Währung des Betriebs, wie beim Import.
                var table = asTemplate ? ItemTemplate() : await ItemTableAsync(db, await prices.ForCurrencyAsync((await prices.CurrenciesAsync(ct))[0], ct), ct);
                var date = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
                return await FileAsync(table, kind, asTemplate ? "Lagerartikel (Vorlage)" : "Lagerartikel", null, asTemplate ? "Lagerartikel-vorlage" : "Lagerartikel", date, log, ct);
            })
            .WithTags("Lager")
            .RequirePermission(AccessRight.ManageLocation)
            .WithName("ExportStockItems")
            .WithSummary("Artikelstamm des Lagers als Excel (Standard) oder CSV, nur für die Leitung: Code, Bezeichnung, Einheit, Preis, Mindestbestand, Lieferant, Packung, Gebinde und mehr; "
                + "template=true liefert nur die Kopfzeile mit einer Beispielzeile.");

        routes.MapGet("/api/stock/locations/{locationId:guid}/export/availability", async Task<Results<Ok<StockExportAvailabilityDto>, ProblemHttpResult, NotFound>> (
                Guid locationId, AispaDbContext db, AccessService accessService, StockService stock, StockCountSessions counts, PurchaseOrders orders, CancellationToken ct) =>
            {
                if (!(await accessService.CurrentAsync(ct))!.IsOwnerLevel)
                {
                    return (ProblemHttpResult)PermissionExtensions.Forbidden(LeadershipOnly);
                }

                if (!await db.Locations.AsNoTracking().AnyAsync(l => l.Id == locationId, ct))
                {
                    return TypedResults.NotFound();
                }

                var overview = await stock.OverviewAsync(locationId, ct);
                var hasLevels = overview.Items.Any(i => i.Places is { Count: > 0 });
                var hasCount = (await counts.ListAsync(locationId, null, ct)).Any(IsExportable);
                var hasMovements = await db.StockMovements.AsNoTracking().AnyAsync(m => m.LocationId == locationId, ct);
                var hasOrders = (await orders.ListAsync(locationId, ct)).Count > 0;
                var hasExpiry = (await stock.BatchesAsync(locationId, ct)).Batches.Count > 0;
                return TypedResults.Ok(new StockExportAvailabilityDto(
                [
                    Entry(Levels, hasLevels, "Noch kein Material im Lager."),
                    Entry(Count, hasCount, "Noch keine Zählung an diesem Standort."),
                    Entry(Movements, hasMovements, "Noch keine Bewegung an diesem Standort."),
                    Entry(Orders, hasOrders, "Noch keine Bestellung."),
                    Entry(Expiry, hasExpiry, "Keine Charge mit Ablaufdatum."),
                ]));
            })
            .WithTags("Lager")
            .RequirePermission(AccessRight.ManageLocation)
            .WithName("StockExportAvailability")
            .WithSummary("Welche Listen des Lager-Exports etwas enthalten, nur für die Leitung: je Liste available und bei false der Grund (z. B. noch keine eingereichte Zählung).");

        return routes;
    }

    private static StockExportListAvailabilityDto Entry(string list, bool available, string reason) => new(list, available, available ? null : reason);

    /// <summary>Nur eingereichte und abgeschlossene Zählungen lassen sich exportieren; offene zählen nicht.</summary>
    private static bool IsExportable(StockCountSessionDto session) => session.Status is StockCountSessionStatus.Submitted or StockCountSessionStatus.Closed;

    private static async Task<ExportTable> LevelTableAsync(AispaDbContext db, StockService stock, Guid locationId, CancellationToken ct)
    {
        var overview = await stock.OverviewAsync(locationId, ct);
        var places = await db.StoragePlaces.AsNoTracking().Where(p => p.LocationId == locationId).ToDictionaryAsync(p => p.Id, p => p.Name, ct);
        var codes = await StockCodeLookup.AllAsync(db, ct);
        var columns = new ExportColumn[]
        {
            new("Code", ColumnKind.Text), new("Material", ColumnKind.Text), new("Lagerort", ColumnKind.Text), new("Menge", ColumnKind.Number), new("Einheit", ColumnKind.Text),
            new("Mindestbestand", ColumnKind.Number), new("Unter Mindestbestand", ColumnKind.YesNo),
        };
        var rows = overview.Items
            .SelectMany(item => (item.Places ?? []).Select(place => new object?[]
            {
                codes.GetValueOrDefault(item.ItemId), item.Name, places.GetValueOrDefault(place.StoragePlaceId), place.Quantity, item.Unit, item.MinimumQuantity, item.BelowMinimum,
            }))
            .ToList();
        return new ExportTable("Bestand je Lagerort", columns, rows);
    }

    private static ExportTable CountTable(StockCountSessionDto session, IReadOnlyDictionary<Guid, string> codes)
    {
        var columns = new ExportColumn[]
        {
            new("Code", ColumnKind.Text), new("Material", ColumnKind.Text), new("Lagerort", ColumnKind.Text), new("Einheit", ColumnKind.Text), new("Bestand", ColumnKind.Number),
            new("Gezählt", ColumnKind.Number), new("Differenz", ColumnKind.Number),
        };
        var rows = session.Lines.OrderBy(l => l.Name, StringComparer.CurrentCulture)
            .Select(l => new object?[] { codes.GetValueOrDefault(l.ItemId), l.Name, session.StoragePlaceName, l.Unit, l.Expected, l.Counted, l.Expected is { } expected && !l.RecountedSince ? l.Counted - expected : null })
            .ToList();
        return new ExportTable("Inventur", columns, rows);
    }

    private static async Task<ExportTable> MovementTableAsync(AispaDbContext db, Guid locationId, DateTimeOffset begin, DateTimeOffset end, TimeZoneInfo zone,
        CancellationToken ct)
    {
        // Wie die Bewegungsliste des Lagers, aber ohne deren Obergrenze von 1000 Zeilen: die Datei hat die Grenze aller Exporte.
        var movements = await db.StockMovements.AsNoTracking()
            .Where(m => m.LocationId == locationId && m.At >= begin && m.At < end)
            .Join(db.StockItems, m => m.ItemId, i => i.Id, (m, i) => new { Movement = m, Item = i.Name, i.Unit, i.Barcode })
            .Join(db.StoragePlaces, x => x.Movement.StoragePlaceId, p => p.Id, (x, p) => new { x.Movement, x.Item, x.Unit, x.Barcode, Place = p.Name })
            .OrderBy(x => x.Movement.At).ThenBy(x => x.Movement.Id)
            .Take(TableExport.MaxRows + 1)
            .ToListAsync(ct);
        var columns = new ExportColumn[]
        {
            new("Tag", ColumnKind.Date), new("Zeit", ColumnKind.Time), new("Code", ColumnKind.Text), new("Material", ColumnKind.Text), new("Lagerort", ColumnKind.Text), new("Art", ColumnKind.Text),
            new("Menge", ColumnKind.Number), new("Einheit", ColumnKind.Text), new("Charge", ColumnKind.Text), new("Grund", ColumnKind.Text),
        };
        var rows = movements.Select(x =>
            {
                var local = TimeZoneInfo.ConvertTime(x.Movement.At, zone).DateTime;
                return new object?[]
                {
                    DateOnly.FromDateTime(local), TimeOnly.FromDateTime(local), x.Barcode, x.Item, x.Place, KindText(x.Movement.Kind), x.Movement.Quantity, x.Unit, x.Movement.Batch,
                    x.Movement.Reason,
                };
            })
            .ToList();
        return new ExportTable("Lagerbewegungen", columns, rows);
    }

    private static ExportTable OrderTable(List<PurchaseOrderDto> orders, TimeZoneInfo zone)
    {
        var columns = new ExportColumn[]
        {
            new("Nummer", ColumnKind.Number), new("Lieferant", ColumnKind.Text), new("Status", ColumnKind.Text), new("Angelegt", ColumnKind.Date),
            new("Bestellt", ColumnKind.Date), new("Positionen", ColumnKind.Number), new("Summe netto", ColumnKind.Money),
        };
        var rows = orders
            .Select(o => new object?[]
            {
                o.Number, o.Supplier, OrderStatusText(o.Status), LocalTime.LocalDate(o.CreatedAt, zone),
                o.OrderedAt is { } ordered ? LocalTime.LocalDate(ordered, zone) : null, o.Lines.Count, o.Total,
            })
            .ToList();
        return new ExportTable("Bestellungen", columns, rows);
    }

    private static ExportTable ExpiryTable(StockBatchesDto batches, IReadOnlyDictionary<Guid, string> codes)
    {
        var columns = new ExportColumn[]
        {
            new("Code", ColumnKind.Text), new("Material", ColumnKind.Text), new("Charge", ColumnKind.Text), new("Ablaufdatum", ColumnKind.Date), new("Menge", ColumnKind.Number),
            new("Einheit", ColumnKind.Text), new("Lagerort", ColumnKind.Text), new("Abgelaufen", ColumnKind.YesNo),
        };
        var rows = batches.Batches.OrderBy(b => b.ExpiresOn).ThenBy(b => b.ItemName, StringComparer.CurrentCulture)
            .Select(b => new object?[] { codes.GetValueOrDefault(b.ItemId), b.ItemName, b.Batch, b.ExpiresOn, b.Quantity, b.Unit, b.StoragePlaceName, b.Expired })
            .ToList();
        return new ExportTable("Ablaufliste", columns, rows);
    }

    private static ExportColumn[] ItemColumns() =>
    [
        new("Code", ColumnKind.Text), new("Bezeichnung", ColumnKind.Text), new("Einheit", ColumnKind.Text), new("Einkaufspreis", ColumnKind.Money),
        new("Mindestbestand", ColumnKind.Number), new("Lieferant", ColumnKind.Text), new("Lieferanten-Artikelnummer", ColumnKind.Text), new("Packung", ColumnKind.Text),
        new("Menge je Packung", ColumnKind.Number), new("Gebinde", ColumnKind.Text), new("Packungen je Gebinde", ColumnKind.Number), new("Menge je Behandlung", ColumnKind.Number),
        new("Ablaufwarnung (Tage)", ColumnKind.Number), new("Aktiv", ColumnKind.YesNo), new("Kassa-Artikel", ColumnKind.Text),
    ];

    /// <summary>Nur die Kopfzeile und eine als „Beispiel“ erkennbare Zeile ohne Code.</summary>
    private static ExportTable ItemTemplate() =>
        new("Lagerartikel", ItemColumns(),
        [
            new object?[] { null, "Beispiel: Massageöl", "ml", 0.04m, 500m, "Beispiel-Lieferant", "A-100", "Flasche", 500m, "Karton", 4, 10m, 30, true, null },
        ]);

    private static async Task<ExportTable> ItemTableAsync(AispaDbContext db, StockPriceBook book, CancellationToken ct)
    {
        var items = await db.StockItems.AsNoTracking()
            .Select(i => new
            {
                Item = i,
                Supplier = i.Supplier != null ? i.Supplier.Name : null,
                Article = db.Articles.Where(a => a.Id == i.ArticleId).Select(a => a.Name).FirstOrDefault(),
            })
            .ToListAsync(ct);
        var rows = items.OrderBy(x => x.Item.Name, StringComparer.CurrentCulture)
            .Select(x => new object?[]
            {
                x.Item.Barcode, x.Item.Name, x.Item.Unit, book.Of(x.Item.Id), x.Item.MinimumQuantity, x.Supplier, x.Item.SupplierArticleNumber, x.Item.PackUnit, x.Item.PackSize,
                x.Item.CaseUnit, x.Item.PacksPerCase, x.Item.TreatmentDose, x.Item.ExpiryWarningDays, x.Item.IsActive, x.Article,
            })
            .ToList();
        return new ExportTable("Lagerartikel", ItemColumns(), rows);
    }

    /// <summary>Zählliste als Datei: alle aktiven Materialien eines Lagerorts (Standard: Hauptlager) mit Code, auf Wunsch mit dem Soll, und leerer Spalte „Gezählt“.</summary>
    private static async Task<Results<FileContentHttpResult, ValidationProblem, NotFound, ProblemHttpResult>> CountSheetAsync(ListExportRequest request, Guid? placeId,
        bool includeStock, DateOnly today, AispaDbContext db, StockService stock, ExportLog log, CancellationToken ct)
    {
        var locationId = request.Location.Id;
        var place = await db.StoragePlaces.AsNoTracking()
            .Where(p => p.LocationId == locationId && (placeId == null ? p.Kind == StoragePlaceKind.Main : p.Id == placeId))
            .FirstOrDefaultAsync(ct);
        if (place is null)
        {
            return TypedResults.NotFound();
        }

        var levels = includeStock ? (await stock.LevelsAsync(locationId, place.Id, ct)).Items.ToDictionary(l => l.ItemId, l => l.Quantity) : [];
        var columns = new List<ExportColumn>
        {
            new("Code", ColumnKind.Text), new("Material", ColumnKind.Text), new("Einheit", ColumnKind.Text), new("Lagerort", ColumnKind.Text),
        };
        if (includeStock)
        {
            columns.Add(new("Soll", ColumnKind.Number));
        }

        columns.Add(new("Gezählt", ColumnKind.Number));
        var items = (await db.StockItems.AsNoTracking().Where(i => i.IsActive).ToListAsync(ct)).OrderBy(i => i.Name, StringComparer.CurrentCulture);
        var rows = items
            .Select(i => includeStock
                ? new object?[] { i.Barcode, i.Name, i.Unit, place.Name, levels.GetValueOrDefault(i.Id), null }
                : [i.Barcode, i.Name, i.Unit, place.Name, null])
            .ToList();
        return await FileAsync(new ExportTable("Zählliste", columns, rows), request.Format, "Zählliste", place.Name, "Zaehlliste", today, log, ct);
    }

    private static string KindText(StockMovementKind kind) => kind switch
    {
        StockMovementKind.GoodsReceipt => "Wareneingang",
        StockMovementKind.Consumption => "Verbrauch",
        StockMovementKind.Sale => "Verkauf",
        StockMovementKind.Count => "Inventur",
        StockMovementKind.Correction => "Korrektur",
        StockMovementKind.Transfer => "Umbuchung",
        StockMovementKind.Refill => "Nachfüllen",
        _ => kind.ToString(),
    };

    private static string OrderStatusText(PurchaseOrderStatus status) => status switch
    {
        PurchaseOrderStatus.Draft => "Entwurf",
        PurchaseOrderStatus.Ordered => "bestellt",
        PurchaseOrderStatus.PartiallyReceived => "teilweise geliefert",
        PurchaseOrderStatus.Received => "geliefert",
        _ => "storniert",
    };
}
