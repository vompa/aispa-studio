using System.Globalization;
using AispaStudio.Api.Data;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Pos;

/// <summary>Belege einer Kassa für den Reiter „Belege“: an einem Tag oder per Suche über alle Tage.</summary>
internal interface IReceiptSearchQuery
{
    /// <summary>Ids der Belege, die zwischen <paramref name="from"/> (einschließlich) und <paramref name="until"/> (ausschließlich) ausgestellt wurden, neueste zuerst.</summary>
    Task<List<Guid>> OnDayAsync(Guid registerId, DateTimeOffset from, DateTimeOffset until, CancellationToken ct);

    /// <summary>
    /// Ids der Belege, deren Nummer (auch als „Nr. 12“, „#12“ oder ganze Rechnungsnummer, auch die des Ersatzbelegs), deren Gast oder deren Rechnungsempfänger zu <paramref name="term"/> passt,
    /// neueste zuerst, höchstens <see cref="MaximumHits"/>. Namen ab <see cref="MinimumNameLength"/> Zeichen, in beiden Reihenfolgen von Vor- und Nachname.
    /// </summary>
    Task<List<Guid>> MatchingAsync(Guid registerId, string term, CancellationToken ct);

    /// <summary>Zahl der Treffer zu <paramref name="term"/> ohne die Obergrenze und Zahl aller Belege der Kassa; <c>null</c>, wenn es die Kassa nicht gibt.</summary>
    Task<ReceiptCountDto?> CountAsync(Guid registerId, string term, CancellationToken ct);

    /// <summary>Obergrenze der Treffer einer Suche.</summary>
    const int MaximumHits = 50;

    /// <summary>Kürzester Suchtext für einen Namen; kürzere Eingaben suchen nur die Nummer.</summary>
    const int MinimumNameLength = 2;
}

internal sealed class ReceiptSearchQuery(AispaDbContext db) : IReceiptSearchQuery
{
    public Task<List<Guid>> OnDayAsync(Guid registerId, DateTimeOffset from, DateTimeOffset until, CancellationToken ct) =>
        db.Receipts.AsNoTracking()
            .Where(r => r.RegisterId == registerId && r.IssuedAt >= from && r.IssuedAt < until)
            .OrderByDescending(r => r.Number).Select(r => r.Id).ToListAsync(ct);

    public async Task<List<Guid>> MatchingAsync(Guid registerId, string term, CancellationToken ct) =>
        await RegisterAsync(registerId, ct) is { } register
            ? await Matching(register, term).OrderByDescending(r => r.IssuedAt).ThenByDescending(r => r.Number)
                .Select(r => r.Id).Take(IReceiptSearchQuery.MaximumHits).ToListAsync(ct)
            : [];

    public async Task<ReceiptCountDto?> CountAsync(Guid registerId, string term, CancellationToken ct) =>
        await RegisterAsync(registerId, ct) is { } register
            ? new(await Matching(register, term).CountAsync(ct), await db.Receipts.AsNoTracking().CountAsync(r => r.RegisterId == registerId, ct))
            : null;

    private Task<CashRegister?> RegisterAsync(Guid registerId, CancellationToken ct) =>
        db.CashRegisters.AsNoTracking().FirstOrDefaultAsync(r => r.Id == registerId, ct);

    private IQueryable<Receipt> Matching(CashRegister register, string term)
    {
        term = term.Trim();
        var digits = term.TrimStart('#').Replace("Nr.", "", StringComparison.OrdinalIgnoreCase).Trim();
        long? number = long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : RegisterCodes.ReceiptNumber(term, register.Code, register.FiscalId);
        var byName = term.Length >= IReceiptSearchQuery.MinimumNameLength;
        var pattern = $"%{term.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal)}%";

        return db.Receipts.AsNoTracking()
            .Where(r => r.RegisterId == register.Id)
            .Where(r => (number != null && r.Number == number)
                || (r.SubstituteNumber != null && EF.Functions.ILike(r.SubstituteNumber, pattern))
                || (byName && r.CustomerId != null && db.Customers.Any(c => c.Id == r.CustomerId
                    && (EF.Functions.ILike(c.FirstName + " " + c.LastName, pattern) || EF.Functions.ILike(c.LastName + " " + c.FirstName, pattern))))
                || (byName && db.ReceiptRecipients.Any(p => p.ReceiptId == r.Id && EF.Functions.ILike(p.Name, pattern))));
    }
}
