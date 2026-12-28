using AispaStudio.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.MailIntake;

/// <summary>Leert den Inhalt von Nachrichten, beim Anonymisieren eines Gastes und nach Ablauf der Aufbewahrung.</summary>
internal interface IMailContentEraser
{
    /// <summary>
    /// Absender, Betreff, Text, Zusammenfassung, Notiz, Gastangaben, Antwort samt Übersetzung und Entwürfen werden leer; Stand, Zeiten, Kanal, Termin
    /// und Gast-Id bleiben. Läuft in der offenen Transaktion, sonst in einer eigenen.
    /// </summary>
    Task EraseAsync(IReadOnlyCollection<Guid> mailIds, CancellationToken ct);
}

internal sealed class MailContentEraser(AispaDbContext db) : IMailContentEraser
{
    public async Task EraseAsync(IReadOnlyCollection<Guid> mailIds, CancellationToken ct)
    {
        if (mailIds.Count == 0)
        {
            return;
        }

        if (db.Database.CurrentTransaction is not null)
        {
            await ClearAsync(mailIds, ct);
            return;
        }

        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await ClearAsync(mailIds, ct);
            await transaction.CommitAsync(ct);
        });
    }

    private async Task ClearAsync(IReadOnlyCollection<Guid> mailIds, CancellationToken ct)
    {
        var mails = db.InboundMails.Where(m => mailIds.Contains(m.Id));
        // Absender, Betreff und Text lassen sich nur beim Anlegen setzen (init): direkt in der Datenbank leeren.
        _ = await mails.ExecuteUpdateAsync(
            s => s.SetProperty(m => m.From, "").SetProperty(m => m.FromName, (string?)null).SetProperty(m => m.Subject, "").SetProperty(m => m.Body, ""), ct);
        foreach (var mail in await mails.ToListAsync(ct))
        {
            Clear(mail);
        }

        await db.SaveChangesAsync(ct);
    }

    private static void Clear(InboundMail mail)
    {
        mail.Summary = null;
        mail.Note = null;
        mail.GuestFirstName = null;
        mail.GuestLastName = null;
        mail.GuestPhone = null;
        mail.GuestEmail = null;
        mail.AttachmentNames = [];
        mail.ForwardedFrom = null;
        mail.ReplyToAddress = null;
        mail.SuggestedSalutation = null;
        mail.SuggestedTitlesBefore = null;
        mail.ReplyTo = null;
        mail.ReplySubject = null;
        mail.ReplyBody = null;
        mail.TranslatedSubject = null;
        mail.TranslatedBody = null;
        mail.ReplyTranslation = null;
        mail.ReplyTranslationOf = null;
        mail.ReplyHistory = [];
        mail.ReplyNotice = null;
        mail.WishNote = null;
        mail.CustomerCandidates = [];
    }
}
