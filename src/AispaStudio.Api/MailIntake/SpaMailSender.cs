using AispaStudio.Api.Data;
using AispaStudio.Api.Mail;
using AispaStudio.Api.MailIntake.Mailboxes;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace AispaStudio.Api.MailIntake;

/// <summary>
/// Mails eines Spas an seine Gäste (Antworten der Terminannahme, Erinnerungen). Mit eigenem Postfach und eingeschaltetem
/// Versand gehen sie aus diesem Postfach; sonst über den gemeinsamen Versand, mit dem Namen des Spas als Absender und dem
/// eigenen Postfach als Antwortadresse, damit die Antwort des Gastes beim Spa landet.
/// </summary>
internal sealed class SpaMailSender(
    AispaDbContext db,
    ISpaMailboxRepository mailboxes,
    TenantContext tenants,
    ISpaMailboxFactory factory,
    SpaMailboxSecrets secrets,
    IMailSender shared,
    MailLogos logos)
{
    private const int MaxError = 500;

    /// <summary>Mail ohne Bezug zu einer eingegangenen: aus dem ersten Postfach, das selbst versendet.</summary>
    public Task SendAsync(OutgoingMail mail, CancellationToken ct) => SendAsync(mail, null, ct);

    /// <param name="mailboxId">Postfach, in dem die beantwortete Mail ankam; es antwortet, wenn es selbst versendet.</param>
    public async Task SendAsync(OutgoingMail mail, Guid? mailboxId, CancellationToken ct)
    {
        var tenantId = tenants.TenantId ?? throw new InvalidOperationException("Kein Spa gesetzt.");
        var boxes = (await mailboxes.AllByNameAsync(ct)).Where(b => b.Enabled).ToList();
        var arrivedIn = boxes.FirstOrDefault(b => b.Id == mailboxId);
        var box = arrivedIn is not null && SendsItself(arrivedIn) ? arrivedIn : boxes.FirstOrDefault(SendsItself);
        mail = mail with { FromName = mail.FromName ?? await db.Tenants.Where(t => t.Id == tenantId).Select(t => t.Name).FirstOrDefaultAsync(ct) };
        mail = await logos.ApplyAsync(mail, mail.FromName, ct);
        if (box is null)
        {
            await shared.SendAsync(mail with { ReplyTo = mail.ReplyTo ?? (arrivedIn ?? boxes.FirstOrDefault())?.Address }, ct);
            return;
        }

        string? error = null;
        try
        {
            var sender = factory.CreateSender(SpaMailboxSettings.Of(box, secrets.Unprotect(tenantId, box.Id, box.ProtectedSecret!)));
            await sender.SendAsync(mail, ct);
        }
        catch (SentCopyFailedException ex)
        {
            // Beim Gast angekommen: nicht wiederholen, nur beim Spa vermerken.
            error = ex.Message.Length > MaxError ? ex.Message[..MaxError] : ex.Message;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Beim Spa sichtbar machen; die Queue bzw. die Erinnerung wiederholt oder hält den Fehler fest.
            var message = MailboxErrors.DescribeSend(ex);
            error = message.Length > MaxError ? message[..MaxError] : message;
            throw;
        }
        finally
        {
            if (error is not null || box.LastSendError is not null)
            {
                await mailboxes.SetSendErrorAsync(box.Id, error, CancellationToken.None);
            }
        }
    }

    /// <summary>Die Prüfung vor jedem „Per Mail senden“: Hat das aktuelle Spa einen Versandweg?</summary>
    public async Task<bool> CanDeliverAsync(CancellationToken ct) => CanDeliver(shared, await db.SpaMailboxes.AsNoTracking().ToListAsync(ct));

    /// <summary>Kommt eine Mail wirklich hinaus? Der <see cref="LoggingMailSender"/> ohne SMTP-Zugang schreibt nur ins Log.</summary>
    public static bool CanDeliver(IMailSender shared, IEnumerable<SpaMailbox> boxes) =>
        shared is not LoggingMailSender || boxes.Any(b => b.Enabled && SendsItself(b));

    /// <summary>Ob das Postfach selbst versendet: Versand eingeschaltet, Geheimnis vorhanden und bei IMAP ein SMTP-Server.</summary>
    public static bool SendsItself(SpaMailbox box) =>
        box.SendReplies && box.ProtectedSecret is not null && (box.Kind == MailboxKind.Graph || !string.IsNullOrWhiteSpace(box.SmtpHost));
}

/// <summary>Nachricht in der Queue: Mail eines Spas an einen Gast, aus dem Postfach des Spas, wenn es selbst versendet.</summary>
public sealed record SendSpaMail(Guid TenantId, OutgoingMail Mail, Guid? MailboxId = null);

public static class SendSpaMailHandler
{
    // Eigener Scope mit dem Mandanten der Nachricht: ohne HTTP-Anfrage kennt der Scope sonst kein Spa.
    public static async Task Handle(SendSpaMail message, IServiceScopeFactory scopes, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(message.TenantId);
        await scope.ServiceProvider.GetRequiredService<SpaMailSender>().SendAsync(message.Mail, message.MailboxId, ct);
    }
}

internal static class GuestMails
{
    /// <summary>Mail an einen Gast in die Queue: im Namen des aktuellen Spas (eigenes Postfach oder Antwortadresse), ohne Spa gemeinsam.</summary>
    public static ValueTask PublishGuestMailAsync(this IMessageBus bus, TenantContext tenants, OutgoingMail mail, Guid? mailboxId = null) =>
        tenants.TenantId is { } tenantId ? bus.PublishAsync(new SendSpaMail(tenantId, mail, mailboxId)) : bus.PublishAsync(new SendMail(mail));
}
