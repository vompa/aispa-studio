using AispaStudio.Api.Data;
using AispaStudio.Api.Pos;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Reporting;

/// <summary>Steuerbare Beträge je Satz und daneben die nicht steuerbaren je Art.</summary>
internal sealed record TaxSummary(IReadOnlyList<TaxLineDto> Rates, IReadOnlyList<NonTaxableAmount> NotTaxable);

/// <summary>Umsatzsteuer je Satz aus den Belegen. Gerechnet wird mit der Steuerlogik der Kassa je Beleg; der Bericht addiert nur.</summary>
internal interface ITaxByRateQuery
{
    /// <summary>
    /// Je Steuersatz Brutto, Netto und Steuer der Verkaufs- und Stornobelege aller Kassen des Standorts in [<paramref name="start"/>, <paramref name="end"/>).
    /// Verkaufte Wertgutscheine (Konto <see cref="PosModel.MultiPurposeVouchers"/>) und die Rappenrundung sind nicht steuerbar und stehen in keinem Satz.
    /// </summary>
    Task<TaxSummary> ByRateAsync(Guid locationId, DateTimeOffset start, DateTimeOffset end, CancellationToken ct);
}

internal sealed class TaxByRateQuery(AispaDbContext db) : ITaxByRateQuery
{
    private const string VoucherLabel = "Wertgutscheine (nicht steuerbar)";

    public async Task<TaxSummary> ByRateAsync(Guid locationId, DateTimeOffset start, DateTimeOffset end, CancellationToken ct)
    {
        var lines = await db.Receipts.AsNoTracking()
            .Where(r => db.CashRegisters.Any(c => c.Id == r.RegisterId && c.LocationId == locationId) && r.IssuedAt >= start && r.IssuedAt < end
                && (r.Kind == ReceiptKind.Sale || r.Kind == ReceiptKind.Void))
            .SelectMany(r => r.Lines.Select(l => new
            {
                l.ReceiptId,
                l.TaxCategory,
                l.TaxPercent,
                l.Amount,
                Voucher = l.RevenueAccountId == PosModel.MultiPurposeVouchers.Id,
                Rounding = l.BillLineId == null && l.TaxCategory == TaxCategory.Zero && l.Description == PosModel.CashRoundingDescription,
            }))
            .ToListAsync(ct);
        IReadOnlyList<TaxLineDto> rates = [.. lines
            .Where(l => !l.Voucher && !l.Rounding)
            .GroupBy(l => l.ReceiptId)
            .SelectMany(receipt => TaxRates.Summarize(receipt.Select(l => (l.TaxCategory, l.TaxPercent, l.Amount))))
            .GroupBy(t => (t.TaxCategory, t.Percent))
            .OrderBy(g => g.Key.TaxCategory).ThenBy(g => g.Key.Percent)
            .Select(g => new TaxLineDto(g.Key.TaxCategory, g.Key.Percent, g.Sum(t => t.Gross), g.Sum(t => t.Net), g.Sum(t => t.Tax)))];
        NonTaxableAmount[] notTaxable =
        [
            new(VoucherLabel, lines.Where(l => l.Voucher).Sum(l => l.Amount)),
            new(PosModel.CashRoundingDescription, lines.Where(l => l.Rounding).Sum(l => l.Amount)),
        ];
        return new TaxSummary(rates, [.. notTaxable.Where(n => n.Amount != 0)]);
    }
}
