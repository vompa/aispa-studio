using AispaStudio.Api.Data;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Stock;

/// <summary>Die Lagerbewegungen eines Standorts im Zeitraum (Ortszeit, beide Tage eingeschlossen), auf Wunsch nur eines Lagerorts.</summary>
internal interface IStockMovementListQuery
{
    /// <summary>Die neuesten 1000, neueste zuerst. Der Lagerort wirkt vor dieser Grenze. Null, wenn es den Standort nicht gibt.</summary>
    Task<List<StockMovementDto>?> ListAsync(Guid locationId, DateOnly from, DateOnly until, Guid? storagePlaceId, CancellationToken ct);

    /// <summary>Wie viele Bewegungen es mit denselben Filtern ohne die Grenze sind. Null, wenn es den Standort nicht gibt.</summary>
    Task<int?> CountAsync(Guid locationId, DateOnly from, DateOnly until, Guid? storagePlaceId, CancellationToken ct);
}

internal sealed class StockMovementListQuery(AispaDbContext db) : IStockMovementListQuery
{
    private const int Maximum = 1000;

    public async Task<List<StockMovementDto>?> ListAsync(Guid locationId, DateOnly from, DateOnly until, Guid? storagePlaceId, CancellationToken ct)
    {
        if (await FilteredAsync(locationId, from, until, storagePlaceId, ct) is not { } movements)
        {
            return null;
        }

        return await Newest(movements).ToListAsync(ct);
    }

    public async Task<int?> CountAsync(Guid locationId, DateOnly from, DateOnly until, Guid? storagePlaceId, CancellationToken ct) =>
        await FilteredAsync(locationId, from, until, storagePlaceId, ct) is { } movements
            ? await movements.CountAsync(ct)
            : null;

    private IQueryable<StockMovementDto> Newest(IQueryable<StockMovement> movements) =>
        movements
            .Join(db.StockItems, m => m.ItemId, i => i.Id, (m, i) => new { m, i.Name })
            .Join(db.StoragePlaces, x => x.m.StoragePlaceId, p => p.Id, (x, p) => new { x.m, x.Name, PlaceName = p.Name })
            .OrderByDescending(x => x.m.At).ThenBy(x => x.m.Id)
            .Take(Maximum)
            .Select(x => new StockMovementDto(x.m.Id, x.m.ItemId, x.Name, x.m.LocationId, x.m.StoragePlaceId, x.PlaceName, x.m.Kind, x.m.Quantity,
                x.m.UnitCost, x.m.At, x.m.Reason, x.m.AppointmentId, x.m.ReceiptId, x.m.PurchaseOrderId, x.m.Batch, x.m.ExpiresOn));

    private async Task<IQueryable<StockMovement>?> FilteredAsync(Guid locationId, DateOnly from, DateOnly until, Guid? storagePlaceId, CancellationToken ct)
    {
        if (await db.Locations.Where(l => l.Id == locationId).Select(l => l.TimeZone).FirstOrDefaultAsync(ct) is not { } timeZone)
        {
            return null;
        }

        var zone = LocalTime.Zone(timeZone);
        var (start, _) = LocalTime.Day(from, zone);
        var (_, end) = LocalTime.Day(until, zone);
        var movements = db.StockMovements.AsNoTracking().Where(m => m.LocationId == locationId && m.At >= start && m.At < end);
        return storagePlaceId is { } place ? movements.Where(m => m.StoragePlaceId == place) : movements;
    }
}
