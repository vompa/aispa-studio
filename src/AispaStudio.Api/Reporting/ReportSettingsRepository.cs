using AispaStudio.Api.Data;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AispaStudio.Api.Reporting;

/// <summary>Einstellungen der Berichte je Standort. Ohne gespeicherte Zeile gelten die Vorgaben.</summary>
internal interface IReportSettingsRepository
{
    Task<bool> LocationExistsAsync(Guid locationId, CancellationToken ct);

    Task<InsightThresholdsDto> InsightThresholdsForAsync(Guid locationId, CancellationToken ct);

    Task SaveInsightThresholdsAsync(Guid locationId, InsightThresholdsDto thresholds, CancellationToken ct);
}

internal sealed class ReportSettingsRepository(AispaDbContext db) : IReportSettingsRepository
{
    public Task<bool> LocationExistsAsync(Guid locationId, CancellationToken ct) => db.Locations.AnyAsync(l => l.Id == locationId, ct);

    public async Task<InsightThresholdsDto> InsightThresholdsForAsync(Guid locationId, CancellationToken ct) =>
        await db.LocationReportSettings.AsNoTracking().FirstOrDefaultAsync(s => s.LocationId == locationId, ct) is { } stored
            ? stored.ToThresholds()
            : InsightThresholdsDto.Default;

    public async Task SaveInsightThresholdsAsync(Guid locationId, InsightThresholdsDto thresholds, CancellationToken ct)
    {
        try
        {
            await InsertOrUpdateAsync(locationId, thresholds, ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Jemand anderes hat die erste Zeile des Standorts gerade angelegt: neu laden und die eigenen Werte darüber speichern.
            db.ChangeTracker.Clear();
            await InsertOrUpdateAsync(locationId, thresholds, ct);
        }
    }

    private async Task InsertOrUpdateAsync(Guid locationId, InsightThresholdsDto thresholds, CancellationToken ct)
    {
        var stored = await db.LocationReportSettings.FirstOrDefaultAsync(s => s.LocationId == locationId, ct);
        if (stored is null)
        {
            db.LocationReportSettings.Add(stored = new LocationReportSettings { LocationId = locationId });
        }

        stored.Apply(thresholds);
        await db.SaveChangesAsync(ct);
    }
}
