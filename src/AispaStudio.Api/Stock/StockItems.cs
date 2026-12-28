using AispaStudio.Api.Data;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AispaStudio.Api.Stock;

/// <summary>Datenzugriff für das Anlegen und Ändern von Material; die Prüfungen und Zuweisungen liegen in <see cref="StockItems"/>.</summary>
internal interface IStockItemRepository
{
    /// <summary>Das Material zum Ändern (verfolgt), oder <c>null</c>.</summary>
    Task<StockItem?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>Der Name des Materials, das diesen Code trägt, außer <paramref name="exceptId"/>; sonst <c>null</c>.</summary>
    Task<string?> BarcodeOwnerAsync(string barcode, Guid? exceptId, CancellationToken ct);

    /// <summary>Ein aktiver Lieferant, oder einer, den das Material <paramref name="itemId"/> schon hat.</summary>
    Task<bool> SupplierAssignableAsync(Guid supplierId, Guid? itemId, CancellationToken ct);

    Task<StockSupplier> GetSupplierAsync(Guid supplierId, CancellationToken ct);

    Task<bool> ArticleExistsAsync(Guid articleId, CancellationToken ct);

    /// <summary>Ob der Kassa-Artikel an einem anderen Material als <paramref name="exceptId"/> hängt.</summary>
    Task<bool> ArticleLinkedAsync(Guid articleId, Guid? exceptId, CancellationToken ct);

    void Add(StockItem item);

    /// <summary>Alle Materialien mit ihrem Lieferanten, ohne Verfolgung (für den Import).</summary>
    Task<List<StockItem>> ListAllAsync(CancellationToken ct);

    /// <summary>Die aktiven Materialien ohne Code (verfolgt), nach Name sortiert.</summary>
    Task<List<StockItem>> ActiveWithoutCodeAsync(CancellationToken ct);

    /// <summary>Führt die Arbeit in einer Transaktion aus, in einer schon offenen ohne eigene; ein Fehler macht alles rückgängig.</summary>
    Task InTransactionAsync(Func<Task> work, CancellationToken ct);

    /// <summary>Speichert; <c>false</c>, wenn eine gleichzeitige Speicherung denselben Code schon vergeben hat (der Index sichert die Vorprüfung ab).</summary>
    Task<bool> SaveAsync(CancellationToken ct);
}

internal sealed class StockItemRepository(AispaDbContext db) : IStockItemRepository
{
    private const string BarcodeIndexName = "IX_StockItems_TenantId_Barcode";

    public Task<StockItem?> FindAsync(Guid id, CancellationToken ct) => db.StockItems.FirstOrDefaultAsync(i => i.Id == id, ct);

    public Task<string?> BarcodeOwnerAsync(string barcode, Guid? exceptId, CancellationToken ct) =>
        db.StockItems.AsNoTracking().Where(i => i.Barcode == barcode && i.Id != exceptId).Select(i => i.Name).FirstOrDefaultAsync(ct);

    public Task<bool> SupplierAssignableAsync(Guid supplierId, Guid? itemId, CancellationToken ct) =>
        db.StockSuppliers.AnyAsync(s => s.Id == supplierId && (s.IsActive || db.StockItems.Any(i => i.Id == itemId && i.SupplierId == supplierId)), ct);

    public Task<StockSupplier> GetSupplierAsync(Guid supplierId, CancellationToken ct) => db.StockSuppliers.FirstAsync(s => s.Id == supplierId, ct);

    public Task<bool> ArticleExistsAsync(Guid articleId, CancellationToken ct) => db.Articles.AnyAsync(a => a.Id == articleId, ct);

    public Task<bool> ArticleLinkedAsync(Guid articleId, Guid? exceptId, CancellationToken ct) =>
        db.StockItems.AnyAsync(i => i.ArticleId == articleId && i.Id != exceptId, ct);

    public void Add(StockItem item) => db.StockItems.Add(item);

    public Task<List<StockItem>> ListAllAsync(CancellationToken ct) => db.StockItems.AsNoTracking().Include(i => i.Supplier).ToListAsync(ct);

    public Task<List<StockItem>> ActiveWithoutCodeAsync(CancellationToken ct) =>
        db.StockItems.Where(i => i.IsActive && i.Barcode == null).OrderBy(i => i.Name).ToListAsync(ct);

    public Task InTransactionAsync(Func<Task> work, CancellationToken ct) => db.Database.CurrentTransaction is not null
        ? work()
        : db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await work();
            await transaction.CommitAsync(ct);
        });

    public async Task<bool> SaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: BarcodeIndexName })
        {
            return false;
        }
    }
}

/// <summary>Ergebnis von <see cref="StockItems"/>: das gespeicherte Material, Fehler je Feld oder „nicht gefunden“ (beides leer); <c>Warnings</c> sind Hinweise, die das Speichern nicht verhindern.</summary>
internal readonly record struct StockItemResult(StockItem? Item, Errors? Errors, IReadOnlyList<string>? Warnings = null)
{
    public bool NotFound => Item is null && Errors is null;
}

/// <summary>Material anlegen und ändern: Prüfung der Angaben, Zuweisung und Speichern; Endpunkte und Import rufen nur diesen Dienst.</summary>
internal sealed class StockItems(IStockItemRepository items, StockSuppliers suppliers, IStockCodeAllocator codes, IStockPrices prices)
{
    public async Task<StockItemResult> CreateAsync(StockItemInput input, CancellationToken ct)
    {
        if (await ValidateAsync(input, null, ct) is { } errors)
        {
            return new StockItemResult(null, errors);
        }

        var item = new StockItem { Name = input.Name.Trim(), Unit = input.Unit.Trim() };
        await ApplyAsync(item, input, ct);
        if (input.AssignCode && item.Barcode is null)
        {
            item.Barcode = await codes.NextAsync(StockCodeAssignment.KindOf(item), ct);
        }

        items.Add(item);
        return await SaveAsync(item, CheckDigitWarnings(item.Barcode), ct);
    }

    public async Task<StockItemResult> UpdateAsync(Guid id, StockItemInput input, CancellationToken ct)
    {
        if (await items.FindAsync(id, ct) is not { } item)
        {
            return default;
        }

        if (await ValidateAsync(input, id, ct) is { } errors)
        {
            return new StockItemResult(null, errors);
        }

        item.Name = input.Name.Trim();
        item.Unit = input.Unit.Trim();
        StockItemResult result = default;
        await items.InTransactionAsync(async () =>
        {
            // Dieselbe Sperre wie beim Wareneingang: Sonst legen beide zugleich den ersten Preis einer Währung an.
            await prices.LockAsync([id], ct);
            await ApplyAsync(item, input, ct);
            result = await SaveAsync(item, CheckDigitWarnings(item.Barcode), ct);
        }, ct);
        return result;
    }

    /// <summary>Prüft die Angaben wie beim Speichern, ohne zu speichern; <c>null</c>, wenn sie gültig sind.</summary>
    public Task<Errors?> CheckAsync(StockItemInput input, Guid? id, CancellationToken ct) => ValidateAsync(input, id, ct);

    /// <summary>Ein Code mit 8, 12, 13 oder 14 Ziffern und falscher Prüfziffer ist meist falsch gelesen; gespeichert wird er trotzdem.</summary>
    private static IReadOnlyList<string>? CheckDigitWarnings(string? barcode) =>
        barcode is { Length: 8 or 12 or 13 or 14 } && barcode.All(char.IsAsciiDigit) && !StockCodes.IsValidCheckDigit(barcode)
            ? ["Die Prüfziffer des Codes stimmt nicht. Bitte prüfen, ob er richtig gelesen wurde."]
            : null;

    private async Task<StockItemResult> SaveAsync(StockItem item, IReadOnlyList<string>? warnings, CancellationToken ct)
    {
        if (await items.SaveAsync(ct))
        {
            return new StockItemResult(item, null, warnings);
        }

        var errors = new Errors();
        errors.Add(nameof(StockItemInput.Barcode), "Der Code gehört schon zu einem anderen Material.");
        return new StockItemResult(null, errors);
    }

    private async Task<Errors?> ValidateAsync(StockItemInput input, Guid? id, CancellationToken ct)
    {
        var errors = new Errors();
        errors.Check(!string.IsNullOrWhiteSpace(input.Name) && input.Name.Length <= 200, nameof(input.Name), "Bezeichnung angeben.");
        errors.Check(!string.IsNullOrWhiteSpace(input.Unit) && input.Unit.Length <= 20, nameof(input.Unit), "Einheit angeben, z. B. ml oder Stück.");
        errors.Check(IsPrice(input.UnitCost), nameof(input.UnitCost), PriceRule);
        var currencies = await prices.CurrenciesAsync(ct);
        errors.Check(input.Prices is not null || input.UnitCost is null || currencies.Count == 1, nameof(input.Prices), "Den Einkaufspreis je Währung angeben.");
        if (input.Prices is { } given)
        {
            errors.Check(given.All(p => currencies.Contains(p.Currency)), nameof(input.Prices), "Diese Währung hat kein Standort.");
            errors.Check(given.Select(p => p.Currency).Distinct().Count() == given.Count, nameof(input.Prices), "Jede Währung nur einmal angeben.");
            errors.Check(given.All(p => IsPrice(p.UnitCost)), nameof(input.Prices), PriceRule);
        }

        errors.Check(input.Supplier is null || input.Supplier.Trim().Length <= 200, nameof(input.Supplier), "Lieferant mit höchstens 200 Zeichen.");
        errors.Check(input.SupplierArticleNumber is null || input.SupplierArticleNumber.Trim().Length <= 50, nameof(input.SupplierArticleNumber),
            "Artikelnummer mit höchstens 50 Zeichen.");
        errors.Check(!input.AssignCode || StockBarcodes.Normalize(input.Barcode) is null, nameof(input.AssignCode), "Code entweder eintragen oder vergeben lassen.");
        errors.Check(input.MinimumQuantity >= 0 && input.MinimumQuantity < 1_000_000, nameof(input.MinimumQuantity), "Mindestbestand nicht negativ.");
        StockPackaging.Check(errors, input);
        await StockBarcodes.CheckAsync(errors, input.Barcode, id, items, ct);
        if (input.SupplierId is { } supplierId)
        {
            // Ein deaktivierter Lieferant bleibt am Material, das ihn schon hat; neu zuordnen lässt er sich nicht.
            errors.Check(await items.SupplierAssignableAsync(supplierId, id, ct), nameof(input.SupplierId), "Lieferant nicht gefunden oder deaktiviert.");
        }

        if (input.ArticleId is { } articleId)
        {
            errors.Check(await items.ArticleExistsAsync(articleId, ct), nameof(input.ArticleId), "Artikel der Kassa nicht gefunden.");
            errors.Check(!await items.ArticleLinkedAsync(articleId, id, ct), nameof(input.ArticleId), "Der Artikel ist schon mit einem anderen Material verknüpft.");
        }

        return errors.Any ? errors : null;
    }

    private const string PriceRule = "Einkaufspreis ab 0 mit höchstens vier Nachkommastellen.";

    private static bool IsPrice(decimal? value) => value is not { } price || (price >= 0 && price < 1_000_000 && decimal.Round(price, 4) == price);

    /// <summary>
    /// Preise je Währung: Ein Eintrag ohne Preis entfernt ihn, eine nicht genannte Währung bleibt. Ohne Liste gilt <c>UnitCost</c> für die
    /// einzige Währung des Betriebs; bei mehreren bleiben die Preise.
    /// </summary>
    private async Task ApplyPricesAsync(Guid itemId, StockItemInput input, CancellationToken ct)
    {
        var given = input.Prices;
        if (given is null)
        {
            var currencies = await prices.CurrenciesAsync(ct);
            given = currencies.Count == 1 ? [new StockPriceDto(currencies[0], input.UnitCost)] : [];
        }

        foreach (var price in given)
        {
            await prices.SetAsync(itemId, price.Currency, price.UnitCost, ct);
        }
    }

    private async Task ApplyAsync(StockItem item, StockItemInput input, CancellationToken ct)
    {
        await ApplyPricesAsync(item.Id, input, ct);
        item.MinimumQuantity = input.MinimumQuantity;
        item.ArticleId = input.ArticleId;
        item.IsActive = input.IsActive;
        var supplier = input.SupplierId is { } supplierId
            ? await items.GetSupplierAsync(supplierId, ct)
            : string.IsNullOrWhiteSpace(input.Supplier) ? null : await suppliers.FindOrAddAsync(input.Supplier, ct);
        // Die Navigation ist beim Ändern nicht geladen: null darauf allein ließe den alten Fremdschlüssel stehen.
        item.Supplier = supplier;
        item.SupplierId = supplier?.Id;
        item.Barcode = StockBarcodes.Normalize(input.Barcode);
        item.SupplierArticleNumber = string.IsNullOrWhiteSpace(input.SupplierArticleNumber) ? null : input.SupplierArticleNumber.Trim();
        StockPackaging.Apply(item, input);
    }
}
