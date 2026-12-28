using AispaStudio.Api.Mail;
using AispaStudio.Api.MailIntake.Mailboxes;
using AispaStudio.Api.Tenancy;
using Microsoft.Extensions.Options;
using Wolverine.Attributes;

namespace AispaStudio.Api.MailIntake;

/// <summary>Nachricht in der Queue: die Testmail eines Postfachs an seine eigene Adresse senden.</summary>
public sealed record SendMailboxTestMail(Guid TenantId, Guid MailboxId);

public static class SendMailboxTestMailHandler
{
    [MessageTimeout(300)]
    public static async Task Handle(SendMailboxTestMail message, IServiceScopeFactory scopes, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(message.TenantId);
        await scope.ServiceProvider.GetRequiredService<MailboxTestMail>().SendAsync(message.MailboxId, ct);
    }
}

/// <summary>
/// Testmail vom Postfach an sich selbst; versendet es nicht selbst, über den gemeinsamen Versand (dann ist nur der Empfang geprüft).
/// Ein Fehler wird beim Postfach vermerkt und nicht wiederholt.
/// </summary>
internal sealed partial class MailboxTestMail(
    ISpaMailboxRepository mailboxes,
    TenantContext tenants,
    ISpaMailboxFactory factory,
    SpaMailboxSecrets secrets,
    IMailSender shared,
    TimeProvider time,
    IOptions<MailIntakeOptions> options,
    ILogger<MailboxTestMail> log)
{
    public const string Subject = "Testmail der Terminannahme";

    private const int MaxError = 500;

    public async Task SendAsync(Guid mailboxId, CancellationToken ct)
    {
        if (await mailboxes.FindAsync(mailboxId, ct) is not { TestMailId: { } testId } box)
        {
            return;
        }

        var sendsItself = SpaMailSender.SendsItself(box);
        if (!sendsItself && shared is LoggingMailSender)
        {
            await mailboxes.SetTestMailResultAsync(box.Id, testId, null,
                "Es ist kein gemeinsamer Mailversand eingerichtet. Schalten Sie den Versand aus dem Postfach ein.", ct);
            return;
        }

        var mail = new OutgoingMail(box.Address, Subject,
            "Diese Mail prüft, ob die Terminannahme Nachrichten in diesem Postfach empfängt. Sie können sie löschen.",
            FromName: await mailboxes.SpaNameAsync(ct), TestId: testId);
        using var timeout = new CancellationTokenSource(options.Value.MailboxTimeout, time);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
        string? error = null;
        try
        {
            var sender = sendsItself
                ? factory.CreateSender(SpaMailboxSettings.Of(box, secrets.Unprotect(tenants.TenantId!.Value, box.Id, box.ProtectedSecret!)))
                : shared;
            await sender.SendAsync(mail, limit.Token);
        }
        catch (SentCopyFailedException)
        {
            // Die Mail ist raus; nur die Kopie fehlt.
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            error = timeout.IsCancellationRequested ? "Zeitüberschreitung beim Versand. Server und Port prüfen." : MailboxErrors.DescribeSend(ex);
            LogFailed(log, ex, box.Id);
        }

        await mailboxes.SetTestMailResultAsync(box.Id, testId, error is null ? time.GetUtcNow() : null,
            error is { Length: > MaxError } ? error[..MaxError] : error, CancellationToken.None);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Testmail des Postfachs {MailboxId} ist gescheitert.")]
    private static partial void LogFailed(ILogger logger, Exception ex, Guid mailboxId);
}
