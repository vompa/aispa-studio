using AispaStudio.Api.Data;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Online;

/// <summary>Bezahlte Online-Gutscheine für die Liste „Online-Zahlungen“.</summary>
internal interface IVoucherOrderListQuery
{
    /// <summary>
    /// Alle offenen Bestellungen des Standorts (bezahlt, nicht ausgestellt), darunter die neuesten 100 übrigen; je Gruppe neueste zuerst.
    /// Online-Bestellungen haben keinen Mandantenfilter: Der Aufrufer prüft vorher, dass der Standort zum eigenen Spa gehört.
    /// </summary>
    Task<List<VoucherOrderStaffEntry>> ForLocationAsync(Guid locationId, CancellationToken ct);
}

internal sealed class VoucherOrderListQuery(AispaDbContext db, OnlineDbContext online) : IVoucherOrderListQuery
{
    private const int MaximumClosed = 100;

    public async Task<List<VoucherOrderStaffEntry>> ForLocationAsync(Guid locationId, CancellationToken ct)
    {
        var open = await Entries(online.VoucherOrders.Where(o => o.LocationId == locationId
                && (o.Status == VoucherOrderStatus.Paid || o.Status == VoucherOrderStatus.Failed)))
            .ToListAsync(ct);
        var closed = await Entries(online.VoucherOrders.Where(o => o.LocationId == locationId
                && o.Status != VoucherOrderStatus.Paid && o.Status != VoucherOrderStatus.Failed
                && o.Status != VoucherOrderStatus.Pending && o.Status != VoucherOrderStatus.Cancelled))
            .Take(MaximumClosed)
            .ToListAsync(ct);

        List<VoucherOrderStaffEntry> orders = [.. open, .. closed];
        var receipts = await ReceiptTexts.LoadAsync(db, orders.Select(o => o.ReceiptId), ct);
        return orders.ConvertAll(o => o with { Receipt = o.ReceiptId is { } id ? receipts.GetValueOrDefault(id) : null });
    }

    private static IQueryable<VoucherOrderStaffEntry> Entries(IQueryable<VoucherOrder> orders) => orders.AsNoTracking()
        .OrderByDescending(o => o.CreatedAt)
        .Select(o => new VoucherOrderStaffEntry(o.Id, o.CreatedAt, o.Status, o.Kind, o.Amount, o.Currency, o.BuyerEmail,
            o.RecipientName, o.ReceiptId, o.Error, null));
}
