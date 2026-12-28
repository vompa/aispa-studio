using AispaStudio.Api.Tenancy;
using Wolverine;

namespace AispaStudio.Api.MailIntake;

/// <summary>
/// Holt Mails nach, die gespeichert, aber nie verarbeitet wurden, z. B. weil der Server zwischen Speichern und Einreihen
/// abgebrochen hat. Ein doppelter Auftrag schadet nicht: Verarbeitet wird nur, was noch wartet.
/// Für Mails auf „Wartet auf KI“, deren geplanter Versuch verloren ging, wird dieser neu eingereiht.
/// </summary>
internal interface IStuckMailRecovery
{
    Task RunAsync(CancellationToken ct);
}

internal sealed partial class StuckMailRecovery(IServiceScopeFactory scopes, TimeProvider time, ILogger<StuckMailRecovery> log) : IStuckMailRecovery
{
    private const int MaximumPerRun = 50;

    /// <summary>So lange hat der reguläre Auftrag Zeit, bevor die Mail erneut eingereiht wird.</summary>
    private static readonly TimeSpan Grace = TimeSpan.FromMinutes(2);

    /// <summary>So lange hat ein nachgeholter Auftrag Zeit, bevor die Mail noch einmal eingereiht wird.</summary>
    private static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(10);

    // Wann welche Mail zuletzt nachgeholt wurde; das darf ein Neustart vergessen. Der Abruf ruft nacheinander auf.
    private readonly Dictionary<Guid, DateTimeOffset> _requeued = [];

    public async Task RunAsync(CancellationToken ct)
    {
        var now = time.GetUtcNow();
        foreach (var (mailId, at) in _requeued)
        {
            if (now - at >= RetryAfter)
            {
                _requeued.Remove(mailId);
            }
        }

        List<StuckMail> stuck;
        await using (var search = scopes.CreateAsyncScope())
        {
            stuck = await search.ServiceProvider.GetRequiredService<IStuckMailQuery>()
                .LeftBehindAsync(now - Grace, now, MaximumPerRun, ct);
        }

        stuck.RemoveAll(m => _requeued.ContainsKey(m.MailId));

        if (stuck.Count == 0)
        {
            return;
        }

        foreach (var spa in stuck.GroupBy(m => m.TenantId))
        {
            await using var scope = scopes.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.Key);
            var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
            foreach (var mail in spa)
            {
                if (mail.AwaitingAi)
                {
                    await bus.PublishAsync(new AiRetryRequested(mail.MailId));
                }
                else
                {
                    await bus.PublishAsync(new InboundMailReceived(mail.MailId));
                }

                _requeued[mail.MailId] = now;
            }

            await scope.ServiceProvider.GetRequiredService<IStuckMailQuery>().MarkQueuedAsync([.. spa.Select(m => m.MailId)], now, ct);
        }

        LogRequeued(log, stuck.Count);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Count} liegen gebliebene Mails erneut zur Verarbeitung eingereiht.")]
    private static partial void LogRequeued(ILogger logger, int count);
}
