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
    Task<OpenVoucherList> OpenAsync(DateOnly today, TimeZoneInfo zone, int limit, CancellationToken ct);
}

internal sealed class OpenVoucherQuery(AispaDbContext db) : IOpenVoucherQuery
{
    public async Task<OpenVoucherList> OpenAsync(DateOnly today, TimeZoneInfo zone, int limit, CancellationToken ct)
    {
        var open = db.Vouchers.AsNoTracking().Where(v => v.Status == VoucherStatus.Active && (v.Balance > 0 || v.UnitsLeft > 0));
        var count = await open.CountAsync(ct);
        var balance = await open.SumAsync(v => v.Balance, ct);
        // Aufsteigend stellt PostgreSQL fehlende Ablaufdaten ans Ende.
        var rows = await open.OrderBy(v => v.ValidUntil).ThenBy(v => v.CreatedAt).Take(limit)
            .Select(v => new { v.Code, v.Kind, v.Units, v.UnitsLeft, v.CreatedAt, v.ValidUntil, v.Balance })
            .ToListAsync(ct);
        return new OpenVoucherList(count, balance, [.. rows.Select(v => new OpenVoucherRow(
            VoucherCodeMask.Apply(v.Code),
            v.Units is not null ? "Paket" : v.Kind == VoucherKind.SinglePurpose ? "Behandlungsgutschein" : "Wertgutschein",
            LocalTime.LocalDate(v.CreatedAt, zone), v.ValidUntil, v.Balance, v.UnitsLeft, v.ValidUntil < today))]);
    }
}
