using AispaStudio.Api.Scheduling;

namespace AispaStudio.Api.Stock;

/// <summary>Vergibt hauseigene Codes an bestehendes Material: einzeln und für den Altbestand.</summary>
internal sealed class StockCodeAssignment(IStockItemRepository items, IStockCodeAllocator codes)
{
    private const int MaxExamples = 20;

    /// <summary>Ware zum Verkauf, wenn das Material an einem Kassa-Artikel hängt, sonst Material für den Verbrauch.</summary>
    public static StockCodeKind KindOf(StockItem item) => item.ArticleId is null ? StockCodeKind.Material : StockCodeKind.Sale;

    /// <summary>Gibt dem Material einen Code; Fehler, wenn es schon einen hat, „nicht gefunden“ (beides leer) bei unbekannter Id.</summary>
    public async Task<StockItemResult> AssignAsync(Guid id, CancellationToken ct)
    {
        if (await items.FindAsync(id, ct) is not { } item)
        {
            return default;
        }

        if (item.Barcode is not null)
        {
            var errors = new Errors();
            errors.Add(nameof(StockItem.Barcode), "Das Material hat schon einen Code.");
            return new StockItemResult(null, errors);
        }

        item.Barcode = await codes.NextAsync(KindOf(item), ct);
        return await items.SaveAsync(ct)
            ? new StockItemResult(item, null)
            : throw new InvalidOperationException("Der vergebene Code gehört schon zu einem anderen Material.");
    }

    /// <summary>Zählt die aktiven Materialien ohne Code (mit höchstens 20 Namen als Beispiel) und vergibt ihnen bei <paramref name="apply"/> in einer Transaktion Codes, nach Name sortiert.</summary>
    public async Task<(int Count, IReadOnlyList<string> Examples)> AssignMissingAsync(bool apply, CancellationToken ct)
    {
        var missing = await items.ActiveWithoutCodeAsync(ct);
        if (apply && missing.Count > 0)
        {
            await items.InTransactionAsync(async () =>
            {
                foreach (var item in missing)
                {
                    item.Barcode = await codes.NextAsync(KindOf(item), ct);
                }

                if (!await items.SaveAsync(ct))
                {
                    throw new InvalidOperationException("Ein vergebener Code gehört schon zu einem anderen Material.");
                }
            }, ct);
        }

        return (missing.Count, missing.Take(MaxExamples).Select(i => i.Name).ToList());
    }
}
