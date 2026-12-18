using System.Text.Json;
using AispaStudio.Api.Data;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Pos;

/// <summary>Gespeicherte Tagesabschlüsse einer Kassa, seitenweise (T-351).</summary>
internal interface IDayClosingQuery
{
    /// <summary>Höchstens so viele Abschlüsse liefert eine Seite.</summary>
    const int PageSize = 60;

    /// <summary>Die neuesten Abschlüsse der Kassa oder die nächsten vor <paramref name="before"/> (Id eines Abschlusses dieser Kassa).</summary>
    Task<DayClosingPage> PageAsync(Guid registerId, Guid? before, CancellationToken ct);
}

internal sealed class DayClosingQuery(AispaDbContext db) : IDayClosingQuery
{
    public async Task<DayClosingPage> PageAsync(Guid registerId, Guid? before, CancellationToken ct)
    {
        var closings = db.DayClosings.AsNoTracking().Where(c => c.RegisterId == registerId);
        if (before is { } id)
        {
            // Der Zeitpunkt kommt aus der Datenbank: im Bericht steht er feiner, derselbe Abschluss käme sonst doppelt.
            closings = closings.Where(c => c.Until < db.DayClosings.Where(b => b.Id == id && b.RegisterId == registerId).Select(b => b.Until).First());
        }

        var found = await closings.OrderByDescending(c => c.Until).Take(IDayClosingQuery.PageSize + 1)
            .Select(c => new { c.Id, c.Report, IsPractice = db.CashRegisters.Any(r => r.Id == c.RegisterId && r.IsPractice) }).ToListAsync(ct);
        var page = found.Take(IDayClosingQuery.PageSize).ToList();
        return new(
            [.. page.Select(c => JsonSerializer.Deserialize<DayClosingDto>(c.Report, PosJson.Options)! with { IsPractice = c.IsPractice })],
            found.Count > page.Count ? page[^1].Id : null);
    }
}
