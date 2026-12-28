using AispaStudio.Api.Data;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.Stock;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Reporting;

/// <summary>
/// Soll-Ist-Verbrauch je Artikel (Slice 116). Soll: gebuchter Verbrauch laut Rezept und Extras (Art Verbrauch). Mehrverbrauch: was die Inventuren
/// darüber hinaus fehlen sahen (Differenzen der Art Inventur mit umgekehrtem Vorzeichen). Ist = Soll + Mehrverbrauch. Korrekturen (Bruch mit Grund)
/// und Verkäufe zählen nicht: sie sind erklärt bzw. kein Verbrauch.
/// </summary>
internal sealed class StockUsageReport(AispaDbContext db, IStockPrices prices)
{
    public const int MaxDays = 366;

    /// <summary>Eine Bewegung, wie die Rechnung sie braucht.</summary>
    internal sealed record Row(Guid ItemId, StockMovementKind Kind, decimal Quantity, Guid? AppointmentId);

    internal sealed record ItemInfo(string Name, string Unit, decimal UnitCost);

    public async Task<StockUsageReportDto?> ReportAsync(Guid locationId, DateOnly from, DateOnly until, bool amounts, CancellationToken ct)
    {
        if (await db.Locations.Where(l => l.Id == locationId).Select(l => l.TimeZone).FirstOrDefaultAsync(ct) is not { } timeZone)
        {
            return null;
        }

        var zone = LocalTime.Zone(timeZone);
        var (start, _) = LocalTime.Day(from, zone);
        var (_, end) = LocalTime.Day(until, zone);
        var rows = await db.StockMovements.AsNoTracking()
            .Where(m => m.LocationId == locationId && m.At >= start && m.At < end
                && (m.Kind == StockMovementKind.Consumption || m.Kind == StockMovementKind.Count))
            .Select(m => new Row(m.ItemId, m.Kind, m.Quantity, m.AppointmentId)).ToListAsync(ct);
        var itemIds = rows.Select(r => r.ItemId).Distinct().ToList();
        var book = await prices.ForLocationAsync(locationId, ct);
        var stockItems = await db.StockItems.AsNoTracking().Where(i => itemIds.Contains(i.Id)).ToListAsync(ct);
        var items = stockItems.ToDictionary(i => i.Id, i => new ItemInfo(i.Name, i.Unit, book.Of(i.Id) ?? 0));
        var appointmentIds = rows.Where(r => r.AppointmentId != null).Select(r => r.AppointmentId!.Value).Distinct().ToList();
        var treatmentOf = await db.Appointments.AsNoTracking().Where(a => appointmentIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => a.TreatmentId, ct);
        var treatmentIds = treatmentOf.Values.Distinct().ToList();
        var treatmentNames = await db.Treatments.AsNoTracking().Where(t => treatmentIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.Name, ct);

        var unpriced = stockItems.Where(i => book.Of(i.Id) is null).Select(i => i.Id).ToHashSet();
        List<StockUsageLineDto> lines = [.. Compute(rows, items, treatmentOf, treatmentNames)
            .Select(l => l.Excess != 0 && unpriced.Contains(l.ItemId) ? l with { ExcessValue = null } : l)];
        var mixed = amounts && lines.Any(l => l.ExcessValue is null);
        return new(locationId, from, until, amounts ? lines : WithoutAmounts(lines),
            amounts && !mixed ? decimal.Round(lines.Sum(l => l.ExcessValue ?? 0), 2) : null, !amounts)
        { MixedCurrencies = mixed };
    }

    /// <summary>Ohne das Recht für Beträge fehlt der Wert; die Reihenfolge folgt dann dem Anteil am Soll, weil Mengen verschiedener Einheiten sich nicht vergleichen lassen.</summary>
    private static List<StockUsageLineDto> WithoutAmounts(List<StockUsageLineDto> lines) =>
        [.. lines.Select(l => l with { ExcessValue = null })
            .OrderByDescending(l => l.ExcessPercent ?? decimal.MinValue).ThenBy(l => l.Name, StringComparer.Ordinal).ThenBy(l => l.ItemId)];

    /// <summary>Reine Rechnung; Artikel ohne Soll und ohne Mehrverbrauch erscheinen nicht. Sortiert nach dem Wert des Mehrverbrauchs, der größte zuerst.</summary>
    internal static List<StockUsageLineDto> Compute(IReadOnlyList<Row> rows, IReadOnlyDictionary<Guid, ItemInfo> items,
        IReadOnlyDictionary<Guid, Guid> treatmentOf, IReadOnlyDictionary<Guid, string> treatmentNames)
    {
        var lines = new List<StockUsageLineDto>();
        foreach (var group in rows.GroupBy(r => r.ItemId).Where(g => items.ContainsKey(g.Key)))
        {
            var item = items[group.Key];
            var planned = -group.Where(r => r.Kind == StockMovementKind.Consumption).Sum(r => r.Quantity);
            var excess = -group.Where(r => r.Kind == StockMovementKind.Count).Sum(r => r.Quantity);
            if (planned == 0 && excess == 0)
            {
                continue;
            }

            lines.Add(new(group.Key, item.Name, item.Unit, planned, planned + excess, excess, decimal.Round(excess * item.UnitCost, 2),
                Treatments(group, treatmentOf, treatmentNames))
            {
                ExcessPercent = planned > 0 ? decimal.Round(excess / planned * 100, 0, MidpointRounding.AwayFromZero) : null,
            });
        }

        return [.. lines.OrderByDescending(l => l.ExcessValue).ThenBy(l => l.Name, StringComparer.Ordinal).ThenBy(l => l.ItemId)];
    }

    /// <summary>Behandlungen, die den Artikel netto verbraucht haben: je Termin Soll (Stornos heben den Verbrauch auf und zählen nicht), je Behandlung Summe und Terminzahl.</summary>
    private static List<StockUsageTreatmentDto> Treatments(IEnumerable<Row> rows, IReadOnlyDictionary<Guid, Guid> treatmentOf,
        IReadOnlyDictionary<Guid, string> treatmentNames) =>
        [.. rows.Where(r => r.Kind == StockMovementKind.Consumption && r.AppointmentId is { } id && treatmentOf.ContainsKey(id))
            .GroupBy(r => r.AppointmentId!.Value)
            .Select(g => (TreatmentId: treatmentOf[g.Key], Planned: -g.Sum(r => r.Quantity)))
            .Where(a => a.Planned > 0)
            .GroupBy(a => a.TreatmentId)
            .Select(g => new StockUsageTreatmentDto(g.Key, treatmentNames.GetValueOrDefault(g.Key, ""), g.Sum(a => a.Planned), g.Count()))
            .OrderBy(t => t.Name, StringComparer.Ordinal).ThenBy(t => t.TreatmentId)];
}
