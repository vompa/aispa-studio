using System.Globalization;
using System.Text.RegularExpressions;
using AispaStudio.Api.Data;
using AispaStudio.Api.Online;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Pos;

/// <summary>Gutscheine mit Rest für die Suche an der Kassa. Abgelaufene gehören dazu und sind gekennzeichnet.</summary>
internal interface IVoucherSearchQuery
{
    /// <summary>
    /// Gutscheine, bei denen <paramref name="term"/> zum Code, zum Namen von Käufer oder Empfänger oder zum Restwert passt; die des Gastes <paramref name="customerId"/> zuerst,
    /// sonst der neueste Verkauf zuerst. Ist der Suchtext zu kurz (<see cref="VoucherSearchTerm.IsSearchable"/>), bleibt es bei den Gutscheinen des Gastes.
    /// Eine Zahl mit zwei Ziffern sucht nur im Restwert.
    /// </summary>
    Task<VoucherSearchResult> SearchAsync(string term, Guid? customerId, CancellationToken ct);

    /// <summary>Der Gutschein, wenn er noch einen Rest hat; sonst null.</summary>
    Task<Voucher?> FindOpenAsync(Guid voucherId, CancellationToken ct);
}

internal sealed partial class VoucherSearchQuery(AispaDbContext db, OnlineDbContext online, TimeProvider time) : IVoucherSearchQuery
{
    private const int MaximumHits = 25;

    public async Task<VoucherSearchResult> SearchAsync(string term, Guid? customerId, CancellationToken ct)
    {
        // Online-Bestellungen haben keinen Mandantenfilter: nur die an den eigenen Standorten lesen.
        var locationIds = await db.Locations.Select(l => l.Id).ToListAsync(ct);
        var orders = online.VoucherOrders.AsNoTracking().Where(o => o.VoucherId != null && locationIds.Contains(o.LocationId));
        var guest = customerId ?? Guid.Empty;

        // Der Käufer wie in der Gutscheinliste: der Gast des Gutscheins, sonst der Gast auf dem Verkaufsbeleg.
        var sold =
            from voucher in Open()
            join receipt in db.Receipts.AsNoTracking() on voucher.SoldOnReceiptId equals receipt.Id
            join register in db.CashRegisters.AsNoTracking() on receipt.RegisterId equals register.Id
            join location in db.Locations.AsNoTracking() on register.LocationId equals location.Id
            select new SoldVoucher
            {
                Voucher = voucher,
                BuyerId = voucher.CustomerId ?? receipt.CustomerId,
                SoldAt = receipt.SubstituteIssuedAt ?? receipt.IssuedAt,
                Currency = location.Currency,
                TimeZone = location.TimeZone,
            };

        if (!VoucherSearchTerm.IsSearchable(term))
        {
            sold = sold.Where(s => s.BuyerId == guest);
        }

        if (term.Length > 0)
        {
            sold = await MatchingAsync(sold, term, orders, ct);
        }

        var total = await sold.CountAsync(ct);
        var rows = await sold
            .OrderByDescending(s => s.BuyerId == guest ? 1 : 0)
            .ThenByDescending(s => s.Voucher.CreatedAt)
            .ThenBy(s => s.Voucher.Id)
            .Take(MaximumHits)
            .ToListAsync(ct);
        return new VoucherSearchResult(await ToHitsAsync(rows, guest, orders, ct), total);
    }

    public Task<Voucher?> FindOpenAsync(Guid voucherId, CancellationToken ct) => Open().FirstOrDefaultAsync(v => v.Id == voucherId, ct);

    private IQueryable<Voucher> Open() => db.Vouchers.AsNoTracking().Where(v => v.Status == VoucherStatus.Active && (v.Balance > 0 || v.UnitsLeft > 0));

    private async Task<IQueryable<SoldVoucher>> MatchingAsync(IQueryable<SoldVoucher> sold, string term, IQueryable<VoucherOrder> orders, CancellationToken ct)
    {
        var pattern = $"%{term.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal)}%";
        var byName = term.Length >= VoucherSearchTerm.MinimumLength;
        List<Guid> recipientOf = byName
            ? await orders.Where(o => o.RecipientName != null && EF.Functions.ILike(o.RecipientName, pattern)).Select(o => o.VoucherId!.Value).ToListAsync(ct)
            : [];

        // Code ohne Bindestriche und Leerzeichen vergleichen; zu kurze Reste träfen fast jeden Gutschein.
        var code = PosService.NormalizeCode(term).Replace("-", "", StringComparison.Ordinal);
        var byCode = code.Length >= VoucherSearchTerm.MinimumLength;
        // Kein Restwert ist negativ: -1 trifft nichts, wenn der Suchtext keine Zahl ist.
        var amount = ParseAmount(term) ?? -1m;

        return sold.Where(s =>
            (byCode && s.Voucher.Code.Replace("-", "").Contains(code)) ||
            s.Voucher.Balance == amount ||
            recipientOf.Contains(s.Voucher.Id) ||
            (byName && db.Customers.Any(c => c.Id == s.BuyerId
                && (EF.Functions.ILike(c.FirstName + " " + c.LastName, pattern) || EF.Functions.ILike(c.LastName + " " + c.FirstName, pattern)))));
    }

    /// <summary>„37,40“, „37.40“, „1.000“ und „1.000,50“: mit Komma oder in Dreiergruppen trennt der Punkt die Tausender.</summary>
    private static decimal? ParseAmount(string term)
    {
        var number = term.Contains(',', StringComparison.Ordinal) || ThousandsGroups().IsMatch(term)
            ? term.Replace(".", "", StringComparison.Ordinal).Replace(',', '.')
            : term;
        return decimal.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) ? amount : null;
    }

    [GeneratedRegex(@"^[1-9]\d{0,2}(\.\d{3})+$")]
    private static partial Regex ThousandsGroups();

    private async Task<List<VoucherSearchHit>> ToHitsAsync(List<SoldVoucher> rows, Guid guest, IQueryable<VoucherOrder> orders, CancellationToken ct)
    {
        var voucherIds = rows.ConvertAll(r => r.Voucher.Id);
        var treatmentIds = rows.Select(r => r.Voucher.TreatmentId).OfType<Guid>().Distinct().ToList();
        var buyerIds = rows.Select(r => r.BuyerId).OfType<Guid>().Distinct().ToList();

        var treatments = await db.Treatments.AsNoTracking().Where(t => treatmentIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.Name, ct);
        var buyers = await db.Customers.AsNoTracking().Where(c => buyerIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => $"{c.FirstName} {c.LastName}".Trim(), ct);
        var recipients = (await orders.Where(o => voucherIds.Contains(o.VoucherId!.Value))
            .Select(o => new { VoucherId = o.VoucherId!.Value, o.RecipientName }).ToListAsync(ct)).ToDictionary(o => o.VoucherId, o => o.RecipientName);
        var now = time.GetUtcNow();

        return rows.ConvertAll(r => new VoucherSearchHit(
            r.Voucher.Id,
            VoucherCodeMask.Apply(r.Voucher.Code),
            r.Voucher.Kind,
            r.Voucher.Balance,
            r.Currency,
            r.Voucher.TreatmentId is { } treatmentId ? treatments.GetValueOrDefault(treatmentId) : null,
            r.BuyerId is { } buyerId ? buyers.GetValueOrDefault(buyerId) : null,
            recipients.GetValueOrDefault(r.Voucher.Id) is { Length: > 0 } recipient ? recipient : null,
            r.Voucher.ValidUntil,
            // Wie beim Einlösen zählt das Ortsdatum des Standorts.
            r.Voucher.ValidUntil < LocalTime.LocalDate(now, LocalTime.Zone(r.TimeZone)),
            r.Voucher.UnitsLeft,
            r.BuyerId == guest,
            LocalTime.LocalDate(r.SoldAt, LocalTime.Zone(r.TimeZone))));
    }

    private sealed class SoldVoucher
    {
        public required Voucher Voucher { get; init; }
        public Guid? BuyerId { get; init; }
        public DateTimeOffset SoldAt { get; init; }
        public required string Currency { get; init; }
        public required string TimeZone { get; init; }
    }
}
