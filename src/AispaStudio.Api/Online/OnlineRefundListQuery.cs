using AispaStudio.Api.Data;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Online;

/// <summary>Erstattungen online bezahlter Belege für die Liste „Online-Zahlungen“.</summary>
internal interface IOnlineRefundListQuery
{
    /// <summary>
    /// Alle offenen Erstattungen des Standorts (läuft oder fehlgeschlagen), darunter die neuesten 100 erstatteten; je Gruppe neueste zuerst.
    /// Erstattungen haben keinen Mandantenfilter: Der Aufrufer prüft vorher, dass der Standort zum eigenen Spa gehört.
    /// </summary>
    Task<List<OnlineRefundStaffEntry>> ForLocationAsync(Guid locationId, CancellationToken ct);
}

internal sealed class OnlineRefundListQuery(AispaDbContext db, OnlineDbContext online) : IOnlineRefundListQuery
{
    private const int MaximumClosed = 100;

    public async Task<List<OnlineRefundStaffEntry>> ForLocationAsync(Guid locationId, CancellationToken ct)
    {
        var open = await NewestFirst(online.Refunds.Where(r => r.LocationId == locationId && r.Status != OnlineRefundStatus.Refunded))
            .ToListAsync(ct);
        var closed = await NewestFirst(online.Refunds.Where(r => r.LocationId == locationId && r.Status == OnlineRefundStatus.Refunded))
            .Take(MaximumClosed)
            .ToListAsync(ct);

        List<OnlineRefund> refunds = [.. open, .. closed];
        var receipts = await ReceiptTexts.LoadAsync(db, refunds.Select(r => (Guid?)r.ReceiptId).Concat(refunds.Select(r => r.VoidReceiptId)), ct);
        return refunds.ConvertAll(r => new OnlineRefundStaffEntry(r.ReceiptId, receipts.GetValueOrDefault(r.ReceiptId),
            r.VoidReceiptId is { } voidId ? receipts.GetValueOrDefault(voidId) : null, r.Source, r.Amount, r.Currency, r.Status, r.RequestedAt,
            r.RefundedAt, r.Error));
    }

    private static IQueryable<OnlineRefund> NewestFirst(IQueryable<OnlineRefund> refunds) => refunds.AsNoTracking().OrderByDescending(r => r.RequestedAt);
}
