using AispaStudio.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Stock;

/// <summary>Die Codes der Lagerartikel (Feld <c>Barcode</c>) nach Id, für Listen und PDFs, deren Zeilen nur die Id des Materials tragen; Material ohne Code fehlt.</summary>
internal static class StockCodeLookup
{
    public static async Task<IReadOnlyDictionary<Guid, string>> AllAsync(AispaDbContext db, CancellationToken ct) =>
        await db.StockItems.AsNoTracking().Where(i => i.Barcode != null).ToDictionaryAsync(i => i.Id, i => i.Barcode!, ct);

}
