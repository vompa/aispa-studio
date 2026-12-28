using AispaStudio.Api.Costs;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.Stock;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Demo.Cases;

/// <summary>
/// Sonderfälle in Lager und Einkauf am Standort Wien: Inventur, Zählungen vom Handy, Abschreibung, Umlagerungen, abgelaufene Charge,
/// Fehlbestand und Bestellungen in ihren Zuständen. Jeder Fall hat ein eigenes neues Material „Beispiel: …“ ohne Lieferant, damit Bestände,
/// Ablauflisten und Bestellvorschläge der übrigen Materialien unverändert bleiben.
/// </summary>
internal static class StockCases
{
    private const string ItemPrefix = "Beispiel: ";
    private const string Piece = "Stk";

    // Wareneingang vor den übrigen Schritten, aber innerhalb der kürzesten Zeit des Verlaufs (eine Woche).
    private const int ReceivedDaysAgo = 6;
    private const int OrderedDaysAgo = 5;
    private const int DeliveredDaysAgo = 2;

    private const decimal SaltOnStock = 20;
    private const decimal SaltPerTreatment = 50;
    private const int EarlierDays = 14;

    // Zuerst nur die gängigen Behandlungen über alle Tage, wie bei den Kassafällen.
    private const int CommonTreatments = 3;

    public static IReadOnlyList<DemoCase> All { get; } =
    [
        new("Inventur mit Differenz", CountDifferenceAsync),
        new("Zählung vom Handy, offen", (c, ct) => CountSessionAsync(c, "Teelicht", StoragePlaceKind.Sales, 0, StockCountSessionStatus.Open, ct)),
        new("Zählung vom Handy, eingereicht", (c, ct) => CountSessionAsync(c, "Duftsäckchen", StoragePlaceKind.Room, 0, StockCountSessionStatus.Submitted, ct)),
        new("Zählung vom Handy, verworfen", (c, ct) => CountSessionAsync(c, "Badekugel", StoragePlaceKind.Room, 1, StockCountSessionStatus.Discarded, ct)),
        new("Abschreibung wegen Bruch", BreakageAsync),
        new("Umlagerung zwischen Lagerorten und Standorten", TransfersAsync),
        new("Abgelaufene Charge", ExpiredBatchAsync),
        new("Wareneingang mit anderem Einkaufspreis", NewPriceAsync),
        new("Bestellung als Entwurf", (c, ct) => OrderAsync(c, "Einwegslipper", "noch nicht abgeschickt", 100, ct)),
        new("Bestellung teilweise geliefert", PartlyDeliveredAsync),
        new("Bestellung überliefert", OverDeliveredAsync),
        new("Bestellung storniert", CancelledOrderAsync),
        // Zuletzt: das Peelingsalz bleibt im Rezept der Behandlung, kein späterer Fall soll es mitverbrauchen.
        new("Fehlbestand", ShortfallAsync),
    ];

    private static async Task CountDifferenceAsync(DemoCaseContext context, CancellationToken ct)
    {
        var item = await NewItemAsync(context, "Massagekerze", Piece, 6.5m, ct);
        await ReceiveAsync(context, item, 20, ct);
        var main = await context.Stock.MainPlaceIdAsync(context.Location.Id, ct);
        await MoveAsync(context, context.Now,
            new StockMovementInput(item.Id, StockMovementKind.Count, 17, StoragePlaceId: main, Reason: "Beispiel-Fall: Inventur, drei Stück fehlen"), ct);
    }

    /// <summary>Zählung eines Lagerorts abseits des Hauptlagers: zehn liegen laut Lager dort, gezählt sind acht.</summary>
    private static async Task CountSessionAsync(DemoCaseContext context, string name, StoragePlaceKind kind, int index, StockCountSessionStatus status,
        CancellationToken ct)
    {
        var item = await NewItemAsync(context, name, Piece, 1.2m, ct);
        await ReceiveAsync(context, item, 30, ct);
        var main = await context.Stock.MainPlaceIdAsync(context.Location.Id, ct);
        var place = await PlaceAsync(context, kind, index, ct);
        await MoveAsync(context, context.Now.AddDays(-DeliveredDaysAgo),
            new StockMovementInput(item.Id, StockMovementKind.Refill, 10, StoragePlaceId: main, TargetStoragePlaceId: place), ct);

        context.Clock.Now = context.Now.AddHours(-1);
        var sessions = new StockCountSessions(context.Db, context.Stock, context.Clock);
        var (started, errors) = await sessions.StartAsync(context.Location.Id, place, context.ReceptionUserId, ct);
        var session = started ?? throw new InvalidOperationException(errors?.First);
        Require(await sessions.SetLineAsync(session, item.Id, new StockCountLineInput(8), ct));
        if (status == StockCountSessionStatus.Submitted)
        {
            Require(await sessions.SubmitAsync(session, ct));
        }
        else if (status == StockCountSessionStatus.Discarded)
        {
            Require(await sessions.DiscardAsync(session, ct));
        }
    }

    private static async Task BreakageAsync(DemoCaseContext context, CancellationToken ct)
    {
        var item = await NewItemAsync(context, "Ölflakon", Piece, 9m, ct);
        await ReceiveAsync(context, item, 12, ct);
        var main = await context.Stock.MainPlaceIdAsync(context.Location.Id, ct);
        await MoveAsync(context, context.Now,
            new StockMovementInput(item.Id, StockMovementKind.Correction, -2, StoragePlaceId: main, Reason: "Beispiel-Fall: Bruch beim Auspacken"), ct);
    }

    private static async Task TransfersAsync(DemoCaseContext context, CancellationToken ct)
    {
        var item = await NewItemAsync(context, "Kräuterstempel", Piece, 3.8m, ct);
        await ReceiveAsync(context, item, 40, ct);
        var main = await context.Stock.MainPlaceIdAsync(context.Location.Id, ct);
        var cabinet = await PlaceAsync(context, StoragePlaceKind.Room, 0, ct);
        var graz = await context.Db.Locations.AsNoTracking().Where(l => l.Name.StartsWith("Graz")).Select(l => l.Id).FirstAsync(ct);
        await MoveAsync(context, context.Now.AddDays(-DeliveredDaysAgo), new StockMovementInput(item.Id, StockMovementKind.Transfer, 6,
            StoragePlaceId: main, TargetStoragePlaceId: cabinet, Reason: "Beispiel-Fall: in den Raumschrank umgelagert"), ct);
        await MoveAsync(context, context.Now, new StockMovementInput(item.Id, StockMovementKind.Transfer, 10,
            StoragePlaceId: main, TargetLocationId: graz, Reason: "Beispiel-Fall: Aushilfe für Graz"), ct);
    }

    private static async Task ExpiredBatchAsync(DemoCaseContext context, CancellationToken ct)
    {
        var item = await NewItemAsync(context, "Gesichtsmaske", Piece, 2.4m, ct);
        await ReceiveAsync(context, item, 15, ct, batch: "BSP-ALT", expiresOn: context.Today.AddDays(-3));
    }

    /// <summary>Der zweite Eingang ist teurer; der Einstandspreis des Materials wird zum Durchschnitt.</summary>
    private static async Task NewPriceAsync(DemoCaseContext context, CancellationToken ct)
    {
        var item = await NewItemAsync(context, "Badezusatz", Piece, 4m, ct);
        await ReceiveAsync(context, item, 10, ct, unitCost: 4m);
        var main = await context.Stock.MainPlaceIdAsync(context.Location.Id, ct);
        await MoveAsync(context, context.Now, new StockMovementInput(item.Id, StockMovementKind.GoodsReceipt, 10, 5.2m, StoragePlaceId: main,
            Reason: "Beispiel-Fall: neuer Einkaufspreis"), ct);
    }

    private static async Task PartlyDeliveredAsync(DemoCaseContext context, CancellationToken ct)
    {
        var (orders, order) = await OrderAsync(context, "Waschhandschuh", "Rest kommt nach", 50, ct);
        await DeliverAsync(context, orders, order, 30, ct);
    }

    private static async Task OverDeliveredAsync(DemoCaseContext context, CancellationToken ct)
    {
        var (orders, order) = await OrderAsync(context, "Haarband", "mehr geliefert als bestellt", 40, ct);
        await DeliverAsync(context, orders, order, 48, ct);
    }

    private static async Task CancelledOrderAsync(DemoCaseContext context, CancellationToken ct)
    {
        var (orders, order) = await OrderAsync(context, "Zierkiesel", "storniert, nicht lieferbar", 25, ct);
        await MarkOrderedAsync(context, orders, order, ct);
        context.Clock.Now = context.Now.AddDays(-DeliveredDaysAgo);
        var (closed, errors) = await orders.CloseAsync(order.Id, ct);
        _ = closed ?? throw new InvalidOperationException(errors?.First);
    }

    /// <summary>
    /// Eine vergangene Behandlung verbraucht laut Rezept mehr Peelingsalz, als da ist: das Hauptlager geht ins Minus. Das Material bleibt im
    /// Rezept, sonst nähme ein späterer Abgleich des Termins den Verbrauch zurück.
    /// </summary>
    private static async Task ShortfallAsync(DemoCaseContext context, CancellationToken ct)
    {
        var item = await NewItemAsync(context, "Peelingsalz", "g", 0.02m, ct);
        await ReceiveAsync(context, item, SaltOnStock, ct);
        var customer = await context.NewCustomerAsync("Fiona", "Fehlbestand", "Behandlung verbraucht mehr Peelingsalz, als im Lager ist", ct);
        var treatments = await PlaceholderGuestCases.TreatmentsAsync(context, ct);
        var days = context.Days([.. Enumerable.Range(1, EarlierDays).Select(i => -i), 0]);
        bool Past(AvailableSlot slot) => slot.End < context.Now;
        var visit = await context.TryBookOpenAsync(customer.Id, days, [.. treatments.Take(CommonTreatments)], Past, null, ct)
            ?? await context.BookOpenAsync(customer.Id, days, treatments, Past, null, ct);

        var treatmentId = await context.Db.Appointments.AsNoTracking().Where(a => a.Id == visit.Id).Select(a => a.TreatmentId).SingleAsync(ct);
        var position = await context.Db.TreatmentMaterials.Where(m => m.TreatmentId == treatmentId).MaxAsync(m => (int?)m.Position, ct) ?? -1;
        context.Db.TreatmentMaterials.Add(new TreatmentMaterial
        {
            TreatmentId = treatmentId,
            Position = position + 1,
            Name = item.Name,
            Quantity = SaltPerTreatment,
            Unit = item.Unit,
            UnitCost = 0,
            StockItemId = item.Id,
        });
        await context.Db.SaveChangesAsync(ct);
        await context.SettleAsync([visit], ct);
        await context.CheckoutAsync(customer.Id, [visit.Id], ct);
    }

    private static async Task<StockItem> NewItemAsync(DemoCaseContext context, string name, string unit, decimal unitCost, CancellationToken ct)
    {
        var code = await context.Services.GetRequiredService<IStockCodeAllocator>().NextAsync(StockCodeKind.Material, ct);
        var item = new StockItem { Name = ItemPrefix + name, Unit = unit, Barcode = code };
        context.Db.StockItems.Add(item);
        context.Db.StockItemPrices.Add(DemoStock.Price(item.Id, unitCost));
        await context.Db.SaveChangesAsync(ct);
        return item;
    }

    /// <summary>Wareneingang ins Hauptlager in Wien.</summary>
    private static Task ReceiveAsync(DemoCaseContext context, StockItem item, decimal quantity, CancellationToken ct, decimal? unitCost = null,
        string? batch = null, DateOnly? expiresOn = null) =>
        MoveAsync(context, context.Now.AddDays(-ReceivedDaysAgo),
            new StockMovementInput(item.Id, StockMovementKind.GoodsReceipt, quantity, unitCost, Batch: batch, ExpiresOn: expiresOn), ct);

    private static async Task MoveAsync(DemoCaseContext context, DateTimeOffset at, StockMovementInput input, CancellationToken ct)
    {
        context.Clock.Now = at;
        var (_, errors) = await context.Stock.AddAsync(context.Location.Id, input, context.ReceptionUserId, ct);
        Require(errors);
    }

    /// <summary>Der <paramref name="index"/>-te Lagerort dieser Art in Wien, in der Reihenfolge der Anzeige.</summary>
    private static async Task<Guid> PlaceAsync(DemoCaseContext context, StoragePlaceKind kind, int index, CancellationToken ct) =>
        await context.Db.StoragePlaces.AsNoTracking().Where(p => p.LocationId == context.Location.Id && p.Kind == kind && p.IsActive)
            .OrderBy(p => p.Position).ThenBy(p => p.Name).Skip(index).Select(p => p.Id).FirstAsync(ct);

    /// <summary>Entwurf einer Bestellung beim Großhandel über ein neues Material.</summary>
    private static async Task<(PurchaseOrders Orders, PurchaseOrderDto Order)> OrderAsync(DemoCaseContext context, string name, string note,
        decimal quantity, CancellationToken ct)
    {
        var item = await NewItemAsync(context, name, Piece, 0.8m, ct);
        var orders = new PurchaseOrders(context.Db, context.Stock, context.Clock, new StockPrices(context.Db));
        context.Clock.Now = context.Now.AddDays(-OrderedDaysAgo);
        var input = new PurchaseOrderInput(DemoStock.MaterialSupplier, [new PurchaseOrderLineInput(item.Id, quantity)], DemoCaseContext.NotePrefix + note);
        var (order, errors) = await orders.CreateAsync(context.Location.Id, input, context.ReceptionUserId, ct);
        return (orders, order ?? throw new InvalidOperationException(errors?.First));
    }

    private static async Task MarkOrderedAsync(DemoCaseContext context, PurchaseOrders orders, PurchaseOrderDto order, CancellationToken ct)
    {
        context.Clock.Now = context.Now.AddDays(-OrderedDaysAgo);
        var (ordered, errors) = await orders.MarkOrderedAsync(order.Id, ct);
        _ = ordered ?? throw new InvalidOperationException(errors?.First);
    }

    /// <summary>Bestellt die Bestellung und bucht eine Lieferung ihrer einzigen Position.</summary>
    private static async Task DeliverAsync(DemoCaseContext context, PurchaseOrders orders, PurchaseOrderDto order, decimal quantity, CancellationToken ct)
    {
        await MarkOrderedAsync(context, orders, order, ct);
        context.Clock.Now = context.Now.AddDays(-DeliveredDaysAgo);
        var delivery = new PurchaseOrderDeliveryInput([new PurchaseOrderDeliveryLineInput(order.Lines.Single().Id, quantity)]);
        var (delivered, errors) = await orders.DeliverAsync(order.Id, delivery, context.ReceptionUserId, ct);
        _ = delivered ?? throw new InvalidOperationException(errors?.First);
    }

    private static void Require(Errors? errors)
    {
        if (errors is not null)
        {
            throw new InvalidOperationException(errors.First);
        }
    }
}
