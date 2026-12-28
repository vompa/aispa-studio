using AispaStudio.Api.Data;
using AispaStudio.Api.Stock;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Pos;

/// <summary>Artikelspalte der Kassa: aktive Artikel mit Warengruppe, Barcode und Bestand sowie die „Häufig verkauft“-Auswahl, in einem Abruf.</summary>
internal interface IPosCatalogQuery
{
    /// <summary>
    /// Aktive Artikel nach Name; Barcode, Bestand am Verkaufsort (<see cref="StockService.SalesPlace"/>) und Mindestbestand vom aktiven Material des Artikels,
    /// ohne Material leer. <c>Frequent</c> sind die Ids der höchstens <see cref="FrequentCount"/> Artikel mit der größten Verkaufsmenge der letzten
    /// <see cref="FrequentDays"/> Tage an den Kassen des Standorts (Stornos abgezogen), Menge absteigend, bei Gleichstand nach Name.
    /// </summary>
    Task<PosCatalogDto> LoadAsync(Guid locationId, CancellationToken ct);

    const int FrequentCount = 8;

    const int FrequentDays = 90;
}

internal sealed class PosCatalogQuery(AispaDbContext db, TimeProvider time) : IPosCatalogQuery
{
    public async Task<PosCatalogDto> LoadAsync(Guid locationId, CancellationToken ct)
    {
        var articles = await db.Articles.AsNoTracking().Where(a => a.IsActive).OrderBy(a => a.Name).ToListAsync(ct);
        var articleIds = articles.Select(a => a.Id).ToList();
        var items = (await db.StockItems.AsNoTracking().Where(i => i.IsActive && i.ArticleId != null && articleIds.Contains(i.ArticleId.Value)).ToListAsync(ct))
            .GroupBy(i => i.ArticleId!.Value).ToDictionary(g => g.Key, g => g.OrderBy(i => i.Name, StringComparer.Ordinal).ThenBy(i => i.Id).First());
        var onShelf = await ShelfQuantitiesAsync(locationId, [.. items.Values.Select(i => i.Id)], ct);

        var entries = articles.Select(a => items.TryGetValue(a.Id, out var item)
            ? new PosCatalogArticleDto(a.Id, a.Name, a.Price, a.TaxCategory, a.Category, item.Barcode, onShelf.GetValueOrDefault(item.Id), item.MinimumQuantity)
            : new PosCatalogArticleDto(a.Id, a.Name, a.Price, a.TaxCategory, a.Category, null, null, null)).ToList();
        return new PosCatalogDto(entries, await FrequentAsync(locationId, articles, ct));
    }

    private async Task<Dictionary<Guid, decimal>> ShelfQuantitiesAsync(Guid locationId, List<Guid> itemIds, CancellationToken ct)
    {
        var places = await db.StoragePlaces.AsNoTracking().Where(p => p.LocationId == locationId).ToListAsync(ct);
        if (places.Count == 0 || itemIds.Count == 0)
        {
            return [];
        }

        var salesPlaceId = StockService.SalesPlace(places).Id;
        return await db.StockMovements.AsNoTracking().Where(m => m.StoragePlaceId == salesPlaceId && itemIds.Contains(m.ItemId))
            .GroupBy(m => m.ItemId).Select(g => new { ItemId = g.Key, Quantity = g.Sum(m => m.Quantity) })
            .ToDictionaryAsync(x => x.ItemId, x => x.Quantity, ct);
    }

    /// <summary>
    /// Verkaufsmenge je Artikel-Id über Rechnungszeile und Belegzeile: ein Verkaufsbeleg zählt <c>Menge × Betrag / Rechnungsbetrag</c> (ein Teilbetrag zählt anteilig),
    /// ein Stornobeleg trägt den Betrag negativ und zieht deshalb ab.
    /// </summary>
    private async Task<List<Guid>> FrequentAsync(Guid locationId, List<Article> articles, CancellationToken ct)
    {
        var since = time.GetUtcNow().AddDays(-IPosCatalogQuery.FrequentDays);
        var rows = await (from r in db.Receipts.AsNoTracking()
                          where (r.Kind == ReceiptKind.Sale || r.Kind == ReceiptKind.Void) && r.IssuedAt >= since
                              && db.CashRegisters.Any(c => c.Id == r.RegisterId && c.LocationId == locationId)
                          from l in r.Lines
                          join b in db.BillLines on l.BillLineId equals b.Id
                          where b.ArticleId != null
                          select new { r.Kind, ArticleId = b.ArticleId!.Value, l.Quantity, l.Amount, BillAmount = b.Amount }).ToListAsync(ct);
        var sold = rows.GroupBy(x => x.ArticleId).ToDictionary(g => g.Key, g => g.Sum(x => x.BillAmount == 0
            ? (x.Kind == ReceiptKind.Void ? -x.Quantity : x.Quantity)
            : x.Quantity * x.Amount / x.BillAmount));

        return [.. articles.Where(a => sold.GetValueOrDefault(a.Id) > 0)
            .OrderByDescending(a => sold[a.Id]).ThenBy(a => a.Name, StringComparer.Ordinal)
            .Take(IPosCatalogQuery.FrequentCount).Select(a => a.Id)];
    }
}
