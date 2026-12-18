using AispaStudio.Api.Data;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.MailIntake.Assistant;

/// <summary>Kostenlimit eines Spas je Tag (UTC). Ohne Eintrag gelten die Vorgaben.</summary>
public sealed class AiLimitSetting
{
    public const long DefaultDailyTokens = 2_000_000;
    public const int DefaultOnlineDailyQuestions = 100;

    public Guid Id { get; init; } = Guid.CreateVersion7();

    public long DailyTokenLimit { get; set; }

    public int OnlineDailyQuestions { get; set; }
}

internal static class AiLimitModel
{
    public static void Configure(ModelBuilder builder) =>
        builder.Entity<AiLimitSetting>(e => e.Property(l => l.Id).ValueGeneratedNever());
}

/// <summary>
/// Das Tageslimit ist erreicht. Bewusst keine <see cref="AiUnreadableException"/>: Eingehende Nachrichten warten dann wie bei einem
/// Ausfall und werden später nachverarbeitet.
/// </summary>
internal sealed class AiLimitException()
    : InvalidOperationException("Das Tageslimit für die KI ist erreicht. Morgen geht es weiter, oder die Leitung erhöht das Limit unter „KI“.");

internal interface IAiLimits
{
    /// <summary>Vor jedem Aufruf von Claude: wirft <see cref="AiLimitException"/>, wenn die Tokens von heute das Limit erreicht haben.</summary>
    Task EnsureWithinAsync(CancellationToken ct);

    /// <summary>Zählt eine Frage aus der Online-Buchung; falsch, wenn für heute keine mehr frei ist.</summary>
    Task<bool> TryCountOnlineQuestionAsync(CancellationToken ct);

    Task<AiLimitStatus> StatusAsync(CancellationToken ct);

    Task SaveAsync(long dailyTokenLimit, int onlineDailyQuestions, CancellationToken ct);
}

/// <summary>
/// Liest und schreibt über einen eigenen Scope (wie <see cref="AiUsageRecorder"/>), damit eine offene Transaktion oder ein laufender
/// Zugriff des Aufrufers nicht berührt wird. Ohne Mandant gibt es nichts zu begrenzen.
/// </summary>
internal sealed class AiLimits(TenantContext tenant, IServiceScopeFactory scopes, TimeProvider time) : IAiLimits
{
    private DateOnly Today => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

    public async Task EnsureWithinAsync(CancellationToken ct)
    {
        if (tenant.TenantId is null)
        {
            return;
        }

        var status = await StatusAsync(ct);
        if (status.TokensToday >= status.DailyTokenLimit)
        {
            throw new AiLimitException();
        }
    }

    public async Task<bool> TryCountOnlineQuestionAsync(CancellationToken ct)
    {
        if (tenant.TenantId is not { } id)
        {
            return true;
        }

        await using var scope = Scope(id, out var db);
        var limit = (await SettingAsync(db, ct))?.OnlineDailyQuestions ?? AiLimitSetting.DefaultOnlineDailyQuestions;
        if (limit <= 0)
        {
            return false;
        }

        // In einem Schritt zählen und prüfen, damit gleichzeitige Fragen das Limit nicht überlaufen.
        var rows = await db.Database.ExecuteSqlAsync($"""
            INSERT INTO aispa."AiUsageDay" ("Id", "TenantId", "Day", "Task", "Model", "Calls", "InputTokens", "OutputTokens", "CacheReadTokens", "CacheWriteTokens")
            VALUES ({Guid.CreateVersion7()}, {id}, {Today}, {nameof(AiUsageTask.OnlineQuestion)}, '', 1, 0, 0, 0, 0)
            ON CONFLICT ("TenantId", "Day", "Task", "Model") DO UPDATE SET "Calls" = "AiUsageDay"."Calls" + 1
            WHERE "AiUsageDay"."Calls" < {limit}
            """, ct);
        return rows > 0;
    }

    public async Task<AiLimitStatus> StatusAsync(CancellationToken ct)
    {
        await using var scope = Scope(tenant.TenantId!.Value, out var db);
        var setting = await SettingAsync(db, ct);
        var today = Today;
        var rows = db.Set<AiUsageDay>().AsNoTracking().Where(u => u.Day == today);
        var tokens = await rows.SumAsync(u => u.InputTokens + u.OutputTokens + u.CacheReadTokens + u.CacheWriteTokens, ct);
        var questions = await rows.Where(u => u.Task == AiUsageTask.OnlineQuestion).SumAsync(u => u.Calls, ct);
        return new AiLimitStatus(setting?.DailyTokenLimit ?? AiLimitSetting.DefaultDailyTokens,
            setting?.OnlineDailyQuestions ?? AiLimitSetting.DefaultOnlineDailyQuestions, tokens, questions);
    }

    public async Task SaveAsync(long dailyTokenLimit, int onlineDailyQuestions, CancellationToken ct)
    {
        await using var scope = Scope(tenant.TenantId!.Value, out var db);
        var setting = await db.Set<AiLimitSetting>().FirstOrDefaultAsync(ct);
        if (setting is null)
        {
            db.Add(setting = new AiLimitSetting());
        }

        setting.DailyTokenLimit = dailyTokenLimit;
        setting.OnlineDailyQuestions = onlineDailyQuestions;
        await db.SaveChangesAsync(ct);
    }

    private static Task<AiLimitSetting?> SettingAsync(AispaDbContext db, CancellationToken ct) =>
        db.Set<AiLimitSetting>().AsNoTracking().FirstOrDefaultAsync(ct);

    private AsyncServiceScope Scope(Guid tenantId, out AispaDbContext db)
    {
        var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(tenantId);
        db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        return scope;
    }
}

/// <summary>Meldet ein erreichtes Limit aus einer HTTP-Anfrage als 429 mit verständlichem Satz statt als Serverfehler.</summary>
internal sealed class AiLimitExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not AiLimitException)
        {
            return false;
        }

        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = { Status = StatusCodes.Status429TooManyRequests, Detail = exception.Message },
        });
    }
}
