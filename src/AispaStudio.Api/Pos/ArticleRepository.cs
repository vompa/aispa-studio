using AispaStudio.Api.Data;
using AispaStudio.Api.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Pos;

/// <summary>Datenzugriff für Liste und Änderungen der Kassa-Artikel.</summary>
internal interface IArticleRepository
{
    /// <summary>Der Artikel zum Ändern (verfolgt), oder <c>null</c>.</summary>
    Task<Article?> FindAsync(Guid id, CancellationToken ct);

    Task SaveChangesAsync(CancellationToken ct);

    /// <summary>Die Artikel nach Name (ohne Tracking); nicht mehr verkaufte nur mit <paramref name="includeInactive"/>.</summary>
    Task<IReadOnlyList<Article>> ListByNameAsync(bool includeInactive, CancellationToken ct);
}

internal sealed class ArticleRepository(AispaDbContext db) : IArticleRepository
{
    public Task<Article?> FindAsync(Guid id, CancellationToken ct) => db.Articles.FirstOrDefaultAsync(a => a.Id == id, ct);

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public async Task<IReadOnlyList<Article>> ListByNameAsync(bool includeInactive, CancellationToken ct) =>
        await db.Articles.AsNoTracking().Where(a => includeInactive || a.IsActive).OrderBy(a => a.Name).ToListAsync(ct);
}

/// <summary>Die Regel für Name und Preis eines Artikels, an einer Stelle für Anlegen und Ändern.</summary>
internal static class ArticleRules
{
    public static void Check(Errors errors, string? name, decimal price)
    {
        errors.Require("Name", name);
        errors.Check(price > 0 && decimal.Round(price, 2) == price, "Price", "Preis größer als 0 mit höchstens zwei Nachkommastellen.");
    }
}

/// <summary>Die Regel für die Warengruppe eines Artikels, an einer Stelle für Anlegen und Ändern.</summary>
internal static class ArticleCategory
{
    public const int MaxLength = 60;

    /// <summary>Getrimmt; leer heißt „keine Warengruppe“.</summary>
    public static string? Normalize(string? category) => string.IsNullOrWhiteSpace(category) ? null : category.Trim();

    public static void Check(Errors errors, string? category) =>
        errors.Check((category?.Trim().Length ?? 0) <= MaxLength, "Category", $"Höchstens {MaxLength} Zeichen.");
}
