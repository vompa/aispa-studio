using AispaStudio.Api.Data;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Reporting;

/// <summary>Offene Gutscheine und Pakete für den Bericht. Der volle Code verlässt die Abfrage nie, Gästedaten liest sie nicht.</summary>
internal interface IOpenVoucherQuery
{
    /// <summary>
    /// Alle offenen Gutscheine des Betriebs (sie gelten an jedem Standort): Anzahl und Restwert gesamt, dazu höchstens <paramref name="limit"/> Zeilen,
    /// frühestes Ablaufdatum zuerst, unbefristete zuletzt, sonst ältester Verkauf zuerst.
    /// </summary>
    Task<OpenVoucherList> OpenAsync(DateOnly today, TimeZoneInfo zone, int limit, string currency, CancellationToken ct);

    /// <summary>
    /// Restwert aller offenen Gutscheine in <paramref name="currency"/>; <c>null</c>, sobald einer mit Restwert an einem Standort mit anderer Währung verkauft wurde.
    /// </summary>
    Task<decimal?> BalanceAsync(string currency, CancellationToken ct);

    /// <summary>Je Beleg die Währung des Standorts seiner Kasse, zum Beispiel für den Verkaufsbeleg eines Gutscheins.</summary>
    Task<IReadOnlyDictionary<Guid, string>> ReceiptCurrenciesAsync(IReadOnlyCollection<Guid> receiptIds, CancellationToken ct);
}

internal sealed class OpenVoucherQuery(AispaDbContext db) : IOpenVoucherQuery
{
    public async Task<decimal?> BalanceAsync(string currency, CancellationToken ct)
    {
        var open = db.Vouchers.AsNoTracking().Where(v => v.Status == VoucherStatus.Active && v.Balance != 0);
        var foreign = await (from voucher in open
                             join sale in Sales() on voucher.SoldOnReceiptId equals sale.ReceiptId
                             where sale.Currency != currency
                             select voucher.Id).AnyAsync(ct);
        return foreign ? null : await open.SumAsync(v => v.Balance, ct);
    }

    /// <summary>Verkaufsbelege mit der Währung des Standorts ihrer Kasse.</summary>
    private IQueryable<Sale> Sales() =>
        from receipt in db.Receipts
        join register in db.CashRegisters on receipt.RegisterId equals register.Id
        join location in db.Locations on register.LocationId equals location.Id
        select new Sale { ReceiptId = receipt.Id, Currency = location.Currency };

    public async Task<IReadOnlyDictionary<Guid, string>> ReceiptCurrenciesAsync(IReadOnlyCollection<Guid> receiptIds, CancellationToken ct) =>
        await Sales().Where(s => receiptIds.Contains(s.ReceiptId)).ToDictionaryAsync(s => s.ReceiptId, s => s.Currency, ct);

    private sealed class Sale
    {
        public Guid ReceiptId { get; init; }
        public required string Currency { get; init; }
    }

    public async Task<OpenVoucherList> OpenAsync(DateOnly today, TimeZoneInfo zone, int limit, string currency, CancellationToken ct)
    {
        var open = db.Vouchers.AsNoTracking().Where(v => v.Status == VoucherStatus.Active && (v.Balance > 0 || v.UnitsLeft > 0));
        var count = await open.CountAsync(ct);
        var balance = await BalanceAsync(currency, ct);
        // Aufsteigend stellt PostgreSQL fehlende Ablaufdaten ans Ende.
        var rows = await open.OrderBy(v => v.ValidUntil).ThenBy(v => v.CreatedAt).Take(limit)
            .Select(v => new { v.Code, v.Kind, v.Units, v.UnitsLeft, v.CreatedAt, v.ValidUntil, v.Balance, v.SoldOnReceiptId })
            .ToListAsync(ct);
        var receiptIds = rows.Select(r => r.SoldOnReceiptId).ToList();
        var currencies = await ReceiptCurrenciesAsync(receiptIds, ct);
        return new OpenVoucherList(count, balance, [.. rows.Select(v => new OpenVoucherRow(
            VoucherCodeMask.Apply(v.Code),
            v.Units is not null ? "Paket" : v.Kind == VoucherKind.SinglePurpose ? "Behandlungsgutschein" : "Wertgutschein",
            LocalTime.LocalDate(v.CreatedAt, zone), v.ValidUntil, v.Balance, v.UnitsLeft, v.ValidUntil < today,
            currencies.GetValueOrDefault(v.SoldOnReceiptId, currency)))]);
    }
}
