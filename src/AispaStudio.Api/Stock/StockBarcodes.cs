using AispaStudio.Api.Data;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Stock;

/// <summary>Barcode am Material (Slice 114): Prüfung, Schreibweise und Suche per Code für Lager und Kassa.</summary>
internal static class StockBarcodes
{
    public const int MinLength = 3;
    public const int MaxLength = 50;

    /// <summary>Getrimmt; leer heißt „kein Code“.</summary>
    public static string? Normalize(string? code) => string.IsNullOrWhiteSpace(code) ? null : code.Trim();

    /// <summary>Format und Eindeutigkeit; <paramref name="id"/> ist das Material, das gerade gespeichert wird.</summary>
    internal static async Task CheckAsync(Errors errors, string? code, Guid? id, IStockItemRepository items, CancellationToken ct)
    {
        if (Normalize(code) is not { } barcode)
        {
            return;
        }

        var valid = barcode.Length is >= MinLength and <= MaxLength && !barcode.Any(char.IsWhiteSpace);
        errors.Check(valid, nameof(StockItemInput.Barcode), $"Code mit {MinLength} bis {MaxLength} Zeichen ohne Leerzeichen.");
        if (valid && await items.BarcodeOwnerAsync(barcode, id, ct) is { } owner)
        {
            errors.Check(false, nameof(StockItemInput.Barcode), $"Der Code gehört schon zum Material „{owner}“.");
        }
    }

    /// <summary>Das aktive Material mit diesem Code, oder <c>null</c>.</summary>
    public static async Task<StockItem?> FindAsync(AispaDbContext db, string? code, CancellationToken ct) =>
        Normalize(code) is { } barcode
            ? await db.StockItems.AsNoTracking().Include(i => i.Supplier).FirstOrDefaultAsync(i => i.IsActive && i.Barcode == barcode, ct)
            : null;

    /// <summary>Der aktive Kassa-Artikel des aktiven Materials mit diesem Code, oder <c>null</c>.</summary>
    public static async Task<Article?> FindArticleAsync(AispaDbContext db, string? code, CancellationToken ct) =>
        await FindAsync(db, code, ct) is { ArticleId: { } articleId }
            ? await db.Articles.AsNoTracking().FirstOrDefaultAsync(a => a.Id == articleId && a.IsActive, ct)
            : null;
}
