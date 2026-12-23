using AispaStudio.Api.Data;
using AispaStudio.Api.Pos;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Scheduling;

/// <summary>Welche Gutscheine und Pakete zu einem Gast gehören; Kundenkarte und Datenschutz-Auskunft zählen damit dieselben (T-411).</summary>
internal static class CustomerVouchers
{
    /// <summary>Auf den Gast ausgestellt, auf einem seiner Belege gekauft, damit bezahlt oder darauf gutgeschrieben, in jedem Zustand.</summary>
    public static IQueryable<Voucher> Of(AispaDbContext db, Guid customerId)
    {
        var receipts = db.Receipts.AsNoTracking().Where(r => r.CustomerId == customerId);
        var receiptIds = receipts.Select(r => r.Id);
        var paid = receipts.SelectMany(r => r.Payments).Where(p => p.VoucherId != null).Select(p => p.VoucherId);
        var credited = receipts.SelectMany(r => r.Lines).Where(l => l.VoucherId != null).Select(l => l.VoucherId);
        return db.Vouchers.AsNoTracking()
            .Where(v => v.CustomerId == customerId || receiptIds.Contains(v.SoldOnReceiptId) || paid.Contains(v.Id) || credited.Contains(v.Id));
    }
}
