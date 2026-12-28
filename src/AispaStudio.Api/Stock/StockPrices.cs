using AispaStudio.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Stock;

/// <summary>Einkaufspreis eines Materials in einer Währung. Keine Zeile heißt unbekannt, 0 heißt kostenlos. Es gibt keinen Wechselkurs.</summary>
public sealed class StockItemPrice
{
    public Guid ItemId { get; init; }
    public required string Currency { get; init; }
    public decimal UnitCost { get; set; }
}

/// <summary>Die Einkaufspreise in einer Währung; <c>null</c> heißt unbekannt.</summary>
internal sealed record StockPriceBook(string Currency, IReadOnlyDictionary<Guid, decimal> Prices)
{
    public decimal? Of(Guid itemId) => Prices.TryGetValue(itemId, out var price) ? price : null;
}

/// <summary>Die eine Stelle für Einkaufspreise je Währung.</summary>
internal interface IStockPrices
{
    /// <summary>Die Währungen der Standorte, Euro zuerst; die erste gilt für die Preisspalte von Import und Export.</summary>
    Task<IReadOnlyList<string>> CurrenciesAsync(CancellationToken ct);

    Task<StockPriceBook> ForCurrencyAsync(string currency, CancellationToken ct);

    /// <summary>Die Preise in der Währung des Standorts.</summary>
    Task<StockPriceBook> ForLocationAsync(Guid locationId, CancellationToken ct);

    /// <summary>Der Preis eines Materials mit den noch nicht gespeicherten Änderungen; <c>null</c> heißt unbekannt.</summary>
    Task<decimal?> CurrentAsync(Guid itemId, string currency, CancellationToken ct);

    /// <summary>Setzt den Preis in einer Währung (noch nicht gespeichert); <c>null</c> entfernt ihn.</summary>
    Task SetAsync(Guid itemId, string currency, decimal? unitCost, CancellationToken ct);

    /// <summary>
    /// Sperrt die Materialzeilen bis zum Ende der laufenden Transaktion, immer in derselben Reihenfolge: Zwei Zugänge desselben Materials
    /// lesen Preis und Bestand so nacheinander.
    /// </summary>
    Task LockAsync(IReadOnlyCollection<Guid> itemIds, CancellationToken ct);
}

internal sealed class StockPrices(AispaDbContext db) : IStockPrices
{
    private const string Euro = "EUR";

    public async Task<IReadOnlyList<string>> CurrenciesAsync(CancellationToken ct)
    {
        var used = await db.Locations.AsNoTracking().Select(l => l.Currency).Distinct().ToListAsync(ct);
        return used.Count == 0 ? [Euro] : [.. used.OrderBy(c => c != Euro).ThenBy(c => c, StringComparer.Ordinal)];
    }

    public async Task<StockPriceBook> ForCurrencyAsync(string currency, CancellationToken ct) =>
        new(currency, await db.StockItemPrices.AsNoTracking().Where(p => p.Currency == currency).ToDictionaryAsync(p => p.ItemId, p => p.UnitCost, ct));

    public async Task<StockPriceBook> ForLocationAsync(Guid locationId, CancellationToken ct) =>
        await ForCurrencyAsync(await db.Locations.AsNoTracking().Where(l => l.Id == locationId).Select(l => l.Currency).FirstAsync(ct), ct);

    public async Task<decimal?> CurrentAsync(Guid itemId, string currency, CancellationToken ct) => (await RowAsync(itemId, currency, ct))?.UnitCost;

    public async Task SetAsync(Guid itemId, string currency, decimal? unitCost, CancellationToken ct)
    {
        var row = await RowAsync(itemId, currency, ct);
        if (unitCost is not { } price)
        {
            if (row is not null)
            {
                db.StockItemPrices.Remove(row);
            }
        }
        else if (row is null)
        {
            db.StockItemPrices.Add(new StockItemPrice { ItemId = itemId, Currency = currency, UnitCost = price });
        }
        else
        {
            row.UnitCost = price;
        }
    }

    public async Task LockAsync(IReadOnlyCollection<Guid> itemIds, CancellationToken ct)
    {
        Guid[] ids = [.. itemIds];
        await db.Database.ExecuteSqlAsync($"""SELECT 1 FROM aispa."StockItems" WHERE "Id" = ANY({ids}) ORDER BY "Id" FOR NO KEY UPDATE""", ct);
    }

    /// <summary>Auch eine noch nicht gespeicherte Zeile, damit zwei Zugänge in einem Speichern dieselbe fortschreiben.</summary>
    private async Task<StockItemPrice?> RowAsync(Guid itemId, string currency, CancellationToken ct) =>
        db.StockItemPrices.Local.FirstOrDefault(p => p.ItemId == itemId && p.Currency == currency)
        ?? await db.StockItemPrices.FirstOrDefaultAsync(p => p.ItemId == itemId && p.Currency == currency, ct);
}
