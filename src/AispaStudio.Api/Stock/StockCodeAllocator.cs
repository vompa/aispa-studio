using AispaStudio.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Stock;

/// <summary>Laufnummer je Mandant und Klasse für hauseigene Lagercodes; <see cref="Next"/> ist die Nummer der nächsten Vergabe.</summary>
public sealed class StockCodeCounter
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public StockCodeKind Kind { get; init; }

    public long Next { get; set; }
}

internal static class StockCodeCounterModel
{
    public const int KindLength = 20;

    public static void Configure(ModelBuilder builder) =>
        builder.Entity<StockCodeCounter>(e =>
        {
            e.Property(c => c.Id).ValueGeneratedNever();
            e.Property(c => c.Kind).HasConversion<string>().HasMaxLength(KindLength);
        });
}

/// <summary>Vergibt hauseigene Lagercodes (<see cref="StockCodes"/>); kapselt den Zähler in der Datenbank.</summary>
internal interface IStockCodeAllocator
{
    /// <summary>Der nächste freie Code der Klasse für das Spa des Aufrufs. Lücken sind möglich, doppelte Codes nicht.</summary>
    Task<string> NextAsync(StockCodeKind kind, CancellationToken ct);
}

internal sealed class StockCodeAllocator(AispaDbContext db, IStockItemRepository items) : IStockCodeAllocator
{
    /// <summary>Höchstzahl übersprungener Codes, die schon an importierte Fremdcodes vergeben sind.</summary>
    internal const int MaxAttempts = 1000;

    public async Task<string> NextAsync(StockCodeKind kind, CancellationToken ct)
    {
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var code = StockCodes.Format(kind, await TakeSequenceAsync(kind, ct));
            if (await items.BarcodeOwnerAsync(code, null, ct) is null)
            {
                return code;
            }
        }

        throw new InvalidOperationException($"Kein freier Lagercode gefunden: {MaxAttempts} Codes in Folge sind schon vergeben.");
    }

    /// <summary>Zählt atomar hoch und liefert die Nummer vor dem Hochzählen; die erste Vergabe legt die Zeile an. Roh-SQL umgeht den Abfragefilter, der Mandant steht daher ausdrücklich darin.</summary>
    private async Task<long> TakeSequenceAsync(StockCodeKind kind, CancellationToken ct)
    {
        var tenantId = db.CurrentTenantId;
        if (tenantId == Guid.Empty)
        {
            throw new InvalidOperationException("Ohne Spa lässt sich kein Lagercode vergeben.");
        }

        var taken = await db.Database.SqlQuery<long>($"""
            INSERT INTO aispa."StockCodeCounter" ("Id", "TenantId", "Kind", "Next")
            VALUES ({Guid.CreateVersion7()}, {tenantId}, {kind.ToString()}, 2)
            ON CONFLICT ("TenantId", "Kind") DO UPDATE SET "Next" = "StockCodeCounter"."Next" + 1
            RETURNING "Next" - 1 AS "Value"
            """).ToListAsync(ct);
        return taken.Single();
    }
}
