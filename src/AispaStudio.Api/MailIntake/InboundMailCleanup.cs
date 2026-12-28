using AispaStudio.Api.Data;
using AispaStudio.Api.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.MailIntake;

/// <summary>
/// Leert einmal am Tag den Inhalt abgeschlossener Nachrichten ohne Gast, die älter als <see cref="RetentionMonths"/> Monate sind (ADR 0132), für alle Mandanten.
/// Der erste Lauf kommt, sobald Migration und Beispieldaten fertig sind.
/// </summary>
internal sealed partial class InboundMailCleanup(IServiceScopeFactory scopes, TimeProvider time, StartupState startup, ILogger<InboundMailCleanup> log) : BackgroundService
{
    public const int RetentionMonths = 12;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!await startup.WaitUntilReadyAsync(stoppingToken))
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromDays(1));
        do
        {
            try
            {
                await RunOnceAsync(time.GetUtcNow(), stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Failed(log, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>Gibt die Zahl der geleerten Nachrichten zurück.</summary>
    public async Task<int> RunOnceAsync(DateTimeOffset now, CancellationToken ct)
    {
        List<Guid> tenantIds;
        await using (var scope = scopes.CreateAsyncScope())
        {
            tenantIds = await scope.ServiceProvider.GetRequiredService<AispaDbContext>().Tenants.IgnoreQueryFilters().Select(t => t.Id).ToListAsync(ct);
        }

        var cleared = 0;
        foreach (var tenantId in tenantIds)
        {
            try
            {
                cleared += await ClearExpiredAsync(tenantId, now.AddMonths(-RetentionMonths), ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                FailedForTenant(log, tenantId, ex);
            }
        }

        return cleared;
    }

    private async Task<int> ClearExpiredAsync(Guid tenantId, DateTimeOffset cutoff, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(tenantId);
        var expired = await scope.ServiceProvider.GetRequiredService<IExpiredMailQuery>().ClosedWithoutCustomerBeforeAsync(cutoff, ct);
        await scope.ServiceProvider.GetRequiredService<IMailContentEraser>().EraseAsync(expired, ct);
        return expired.Count;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Der Inhalt alter Nachrichten konnte nicht geleert werden.")]
    private static partial void Failed(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Der Inhalt alter Nachrichten des Mandanten {TenantId} konnte nicht geleert werden.")]
    private static partial void FailedForTenant(ILogger logger, Guid tenantId, Exception ex);
}
