using System.Collections.Concurrent;
using AispaStudio.Contracts;

namespace AispaStudio.Api.MailIntake;

/// <summary>Eine Mail oder Kurznachricht, wie sie ankommt (Text, ohne Anhänge).</summary>
/// <param name="From">Mailadresse, bei SMS, WhatsApp und Anruf die Telefonnummer (E.164, z. B. +436601234567).</param>
/// <param name="Automated">Automatisch erzeugt (Abwesenheit, Verteiler, Massenmail): keine Eingangsbestätigung, keine Antwort von selbst.</param>
/// <param name="MailboxId">Spa-Postfach, in dem die Mail ankam; setzt der Abruf.</param>
/// <param name="IsTestMail">Trägt den Kopf einer Testmail und ist damit nie eine Anfrage.</param>
/// <param name="SenderVerified">Das Postfach hat den Absender bestätigt (SPF/DKIM/DMARC bestanden); bei signierten Webhooks immer.</param>
/// <param name="SpamFlagged">Der Postfach-Anbieter hat die Mail als Spam markiert: sie wird aussortiert statt verarbeitet.</param>
/// <param name="AttachmentCount">Anhänge, die nicht übernommen werden; eingebettete Bilder zählen nicht.</param>
/// <param name="AttachmentNames">Höchstens fünf Dateinamen dazu.</param>
/// <param name="ForwardedFrom">Absender der als Anhang weitergeleiteten Mail, deren Text an <paramref name="Body"/> hängt.</param>
/// <param name="ReplyToAddress">Adresse aus „Reply-To“, nur wenn sie von <paramref name="From"/> abweicht; dorthin geht die Antwort.</param>
/// <param name="ReviewNote">Grund, die Nachricht ungelesen unter „Prüfen“ abzulegen: keine KI, keine Antwort von selbst.</param>
/// <param name="FileOnly">Kurznachricht mit Datei und ohne eigenen Text: Die Rezeption sieht nach, die KI liest nichts.</param>
/// <param name="WhatsAppAccountId">Eigene WhatsApp-Verbindung des Spas, über die die Nachricht kam; setzt deren Webhook.</param>
public sealed record IncomingMail(
    string MessageId,
    string From,
    string? FromName,
    string To,
    string Subject,
    string Body,
    DateTimeOffset ReceivedAt,
    bool SenderVerified,
    BookingChannel Channel = BookingChannel.Email,
    bool Automated = false,
    Guid? MailboxId = null,
    Guid? TestId = null,
    string? AuthServerId = null,
    bool IsTestMail = false,
    bool SpamFlagged = false,
    int AttachmentCount = 0,
    IReadOnlyList<string>? AttachmentNames = null,
    string? ForwardedFrom = null,
    Guid? WhatsAppAccountId = null,
    bool FileOnly = false,
    string? ReplyToAddress = null,
    string? ReviewNote = null)
{
    public const string FileOnlyText =
        "Der Gast hat eine Datei geschickt (Bild, Sprachnachricht oder Dokument). Sie wurde nicht übernommen.";

    public const string UnreadableNote = "Diese Mail konnte nicht gelesen werden. Bitte im Postfach nachsehen.";

    public const string UnintelligibleCallNote = "Anruf ohne verständliche Aufnahme. Bitte den Gast zurückrufen.";

    /// <summary>Hinweis am Postfach zu Mails, die sich nicht einmal als Eintrag übernehmen ließen; null ohne solche.</summary>
    public static string? UnreadableWarning(int count) => count switch
    {
        0 => null,
        1 => "1 Mail konnte nicht gelesen werden. Bitte im Postfach nachsehen.",
        _ => $"{count} Mails konnten nicht gelesen werden. Bitte im Postfach nachsehen.",
    };
}

/// <summary>
/// Postfach, aus dem die Terminannahme liest. Austauschbar: IMAP, Microsoft Graph, Gmail-API oder ein Webhook
/// des Mail-Anbieters. Im Prototyp das <see cref="TestInbox"/>.
/// Gesendet wird über <see cref="AispaStudio.Api.Mail.IMailSender"/> (SMTP), denselben Weg wie die Online-Buchung.
/// </summary>
public interface IMailbox
{
    /// <summary>Offene Verbindung wegwerfen, z. B. nachdem ein Befehl mitten im Lauf abgebrochen wurde.</summary>
    void Discard()
    {
    }

    /// <summary>Neue, noch nicht als verarbeitet markierte Mails.</summary>
    Task<IReadOnlyList<IncomingMail>> FetchNewAsync(CancellationToken ct);

    /// <summary>Wie <see cref="FetchNewAsync(CancellationToken)"/>, aber ab dem gemerkten Lesestand; ohne eigenen Lesestand gilt er nicht.</summary>
    Task<IReadOnlyList<IncomingMail>> FetchNewAsync(DateTimeOffset? readThrough, CancellationToken ct) => FetchNewAsync(ct);

    /// <summary>Empfangszeit, bis zu der ein abgeschnittener Abruf gelesen hat; null, wenn der nächste von vorn beginnt.</summary>
    DateTimeOffset? ReadThrough => null;

    /// <summary>Die Mail ist gespeichert und in der Queue; sie soll beim nächsten Abruf nicht mehr kommen.</summary>
    Task MarkProcessedAsync(string messageId, CancellationToken ct);

    /// <summary>Für „Jetzt prüfen“: was ein Abruf nicht zeigt, z. B. den Ordner für Verarbeitetes.</summary>
    Task VerifyAsync(CancellationToken ct) => Task.CompletedTask;

    /// <summary>Hinweis, der den Abruf nicht stört; null, wenn es keinen gibt.</summary>
    string? Warning => null;

    /// <summary>Nur die Testmail mit dieser Kennung suchen (ausgeschaltetes Postfach); andere Mails bleiben unangetastet.</summary>
    async Task<IncomingMail?> FindTestMailAsync(Guid testId, CancellationToken ct) =>
        (await FetchNewAsync(ct)).FirstOrDefault(m => m.TestId == testId);
}

/// <summary>
/// Test-Postfach im Speicher: nimmt Mails über <see cref="Deliver"/> an. Für Prototyp, Entwicklung und Tests;
/// ein echtes Postfach ersetzt es per Konfiguration.
/// </summary>
public sealed class TestInbox : IMailbox
{
    private readonly ConcurrentDictionary<string, IncomingMail> _inbox = new();

    public void Deliver(IncomingMail mail) => _inbox[mail.MessageId] = mail;

    public Task<IReadOnlyList<IncomingMail>> FetchNewAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<IncomingMail>>([.. _inbox.Values.OrderBy(m => m.ReceivedAt)]);

    public Task MarkProcessedAsync(string messageId, CancellationToken ct)
    {
        _inbox.TryRemove(messageId, out _);
        return Task.CompletedTask;
    }
}
