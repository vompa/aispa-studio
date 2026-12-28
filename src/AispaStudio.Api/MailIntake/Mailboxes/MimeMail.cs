using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using MimeKit;

namespace AispaStudio.Api.MailIntake.Mailboxes;

/// <summary>
/// Wandelt Mails aus IMAP oder Graph in <see cref="IncomingMail"/>: nur Text. Anhänge bleiben im Postfach und werden nur gezählt; von
/// einer als Anhang weitergeleiteten Mail kommt der Text mit (eine Ebene tief).
/// </summary>
public static partial class MimeMail
{
    /// <summary>Längere Mails werden gekürzt; für eine Terminanfrage reicht der Anfang, und die KI liest nicht unnötig viel.</summary>
    public const int MaxBodyLength = 20_000;

    private const int MaxAttachmentNames = 5;
    private const int MaxAttachmentNameLength = 80;
    private const int SpamConfidenceLevel = 5;
    private const int MaxAddressLength = 320;

    public static IncomingMail ToIncoming(MimeMessage message, DateTimeOffset? receivedAt, IReadOnlyCollection<string> trustedServers)
    {
        var from = message.From.Mailboxes.FirstOrDefault();
        var sender = from?.Address ?? "";
        var replyTo = DifferingReplyTo(message.ReplyTo.Mailboxes.Select(m => m.Address), sender);
        var subject = WithoutNul(message.Subject ?? "");
        var body = Trim(TextOf(message));
        // Ohne Message-Id muss die Ersatz-Kennung bei jedem Abruf dieselbe sein.
        var sent = message.Date == DateTimeOffset.MinValue ? receivedAt : message.Date;
        var authentication = message.Headers.Where(h => h.Id == HeaderId.AuthenticationResults).Select(h => h.Value);

        var headers = message.Headers.Select(h => (h.Field, h.Value)).ToList();

        var mail = new IncomingMail(
            MessageId: message.MessageId is { Length: > 0 } id ? $"<{id}>" : SubstituteId(sender, sent, subject, body),
            // Absender ist bewusst „From“: nur „From“ ist durch SPF/DKIM/DMARC gedeckt (Treatwell-Erkennung). „Reply-To“ ist nur Antwortadresse.
            From: sender,
            FromName: string.IsNullOrWhiteSpace(from?.Name) ? null : from.Name,
            To: message.To.Mailboxes.FirstOrDefault()?.Address ?? "",
            Subject: subject,
            Body: body,
            // Eingangszeit des Servers, nicht das vom Absender gesetzte „Date“.
            ReceivedAt: receivedAt ?? (message.Date == DateTimeOffset.MinValue ? DateTimeOffset.UtcNow : message.Date),
            SenderVerified: MailAuthentication.IsVerified(authentication, sender, trustedServers),
            Automated: IsAutomated(headers, sender),
            TestId: TestIdOf(headers),
            AuthServerId: MailAuthentication.TopServerId(authentication),
            IsTestMail: HasTestHeader(headers),
            SpamFlagged: IsSpamFlagged(headers),
            ReplyToAddress: replyTo);
        return WithAttachments(mail, message);
    }

    /// <summary>Die erste gültige Adresse aus „Reply-To“, wenn sie von „From“ abweicht, etwa die des Gasts hinter einem Kontaktformular.</summary>
    public static string? DifferingReplyTo(IEnumerable<string?> addresses, string sender) =>
        addresses.Select(a => WithoutNul(a ?? "").Trim()).FirstOrDefault(IsAddress) is { } first
        && !first.Equals(sender.Trim(), StringComparison.OrdinalIgnoreCase)
            ? first
            : null;

    private static bool IsAddress(string text) =>
        text.Length <= MaxAddressLength && !text.Any(char.IsWhiteSpace) && text.Split('@') is [{ Length: > 0 }, { Length: > 0 }];

    /// <summary>Zählt die Anhänge, die nicht übernommen werden, und hängt den Text einer weitergeleiteten Mail an.</summary>
    public static IncomingMail WithAttachments(IncomingMail mail, MimeMessage message)
    {
        // Eine Unzustellbarkeitsmeldung bringt die eigene Mail als Anhang zurück; die ist weder Anfrage noch Anhang des Gasts.
        if (message.Body is { } root && root.ContentType.IsMimeType("multipart", "report"))
        {
            return mail;
        }

        var attachments = new List<MimeEntity>();
        var forwarded = new List<MimeMessage>();
        foreach (var part in message.BodyParts)
        {
            if (part is MessagePart { Message: { } inner })
            {
                forwarded.Add(inner);
                attachments.AddRange(inner.BodyParts.Where(IsAttachment));
            }
            else if (IsAttachment(part))
            {
                attachments.Add(part);
            }
        }

        return mail with
        {
            Body = forwarded.Count == 0 ? mail.Body : Trim(string.Join("\n\n", forwarded.Select(Quoted).Prepend(mail.Body))),
            ForwardedFrom = forwarded.Count == 0 ? null : SenderOf(forwarded[0]),
            AttachmentCount = attachments.Count,
            AttachmentNames = [.. attachments.Select(NameOf).OfType<string>().Take(MaxAttachmentNames)],
        };
    }

    // Eingebettete Bilder einer Signatur tragen eine Content-ID und sind nicht als Anhang gekennzeichnet.
    private static bool IsAttachment(MimeEntity part)
    {
        if (part.ContentType.MimeType.EndsWith("-signature", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (part.ContentDisposition?.Disposition.Equals(ContentDisposition.Attachment, StringComparison.OrdinalIgnoreCase) == true)
        {
            return true;
        }

        // Ohne Dateinamen ist ein Textteil der Mailtext oder dessen Alternative (z. B. die Kalendereinladung).
        return part.ContentId is null && (part is not TextPart || NameOf(part) is not null);
    }

    private static string? NameOf(MimeEntity part)
    {
        var name = WithoutNul(part.ContentDisposition?.FileName ?? part.ContentType.Name ?? "").Trim();
        return name.Length == 0 ? null : name.Length <= MaxAttachmentNameLength ? name : name[..MaxAttachmentNameLength];
    }

    private static string? SenderOf(MimeMessage message) => message.From.Mailboxes.FirstOrDefault() is not { } from ? null
        : WithoutNul(string.IsNullOrWhiteSpace(from.Name) ? from.Address : $"{from.Name} <{from.Address}>");

    private static string Quoted(MimeMessage inner)
    {
        var sender = SenderOf(inner) is { } from ? $" von {from}" : "";
        var date = inner.Date == DateTimeOffset.MinValue ? "" : $", {inner.Date.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture)}";
        return $"Weitergeleitete Nachricht{sender}{date}: {inner.Subject}\n\n{TextOf(inner).Trim()}";
    }

    private static string TextOf(MimeMessage message) =>
        message.TextBody is { Length: > 0 } text ? text : HtmlToText(message.HtmlBody ?? "");

    /// <summary>Urteil des Postfach-Anbieters (SpamAssassin u. Ä., bei Microsoft die Spam-Stufe SCL); eine eigene Erkennung gibt es nicht.</summary>
    public static bool IsSpamFlagged(IEnumerable<(string Name, string Value)> headers) => headers.Any(h => h.Name.ToUpperInvariant() switch
    {
        "X-SPAM-FLAG" or "X-SPAM-STATUS" => h.Value.Trim().StartsWith("yes", StringComparison.OrdinalIgnoreCase),
        "X-MS-EXCHANGE-ORGANIZATION-SCL" => IsSpamLevel(h.Value),
        "X-FOREFRONT-ANTISPAM-REPORT" => IsSpamLevel(ForefrontLevel().Match(h.Value).Groups[1].Value),
        _ => false,
    });

    private static bool IsSpamLevel(string value) =>
        int.TryParse(value.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var level) && level >= SpamConfidenceLevel;

    /// <summary>Kennung einer Testmail der Terminannahme.</summary>
    public const string TestHeader = "X-Aispa-Test";

    public static bool HasTestHeader(IEnumerable<(string Name, string Value)> headers) =>
        headers.Any(h => h.Name.Equals(TestHeader, StringComparison.OrdinalIgnoreCase));

    public static Guid? TestIdOf(IEnumerable<(string Name, string Value)> headers) =>
        headers.Where(h => h.Name.Equals(TestHeader, StringComparison.OrdinalIgnoreCase))
            .Select(h => Guid.TryParse(h.Value.Trim(), out var id) ? id : (Guid?)null)
            .FirstOrDefault();

    /// <summary>
    /// Automatische Mails: Zustelldienst als Absender oder Kopfzeilen nach RFC 3834, Verteiler, Massenversand, Unzustellbarkeit;
    /// damit keine Antwortschleife entsteht.
    /// </summary>
    public static bool IsAutomated(IEnumerable<(string Name, string Value)> headers, string sender) =>
        sender.Split('@')[0].ToUpperInvariant() is "MAILER-DAEMON" or "POSTMASTER" || headers.Any(h => h.Name.ToUpperInvariant() switch
    {
        "AUTO-SUBMITTED" => !h.Value.Trim().StartsWith("no", StringComparison.OrdinalIgnoreCase),
        "PRECEDENCE" => h.Value.Trim().ToUpperInvariant() is "BULK" or "LIST" or "JUNK" or "AUTO_REPLY",
        "LIST-ID" or "LIST-UNSUBSCRIBE" => true,
        // Unzustellbarkeitsmeldung (RFC 3464): leerer Absender im Umschlag bzw. Zustellbericht.
        "RETURN-PATH" => h.Value.Trim() is "<>",
        "CONTENT-TYPE" => h.Value.Contains("multipart/report", StringComparison.OrdinalIgnoreCase),
        _ => false,
    });

    /// <summary>Einfacher HTML-zu-Text-Wandler: Zeilenumbrüche für Absätze, Tags weg, Entitäten aufgelöst.</summary>
    public static string HtmlToText(string html)
    {
        var text = Hidden().Replace(html, "");
        text = LineBreak().Replace(text, "\n");
        text = CellEnd().Replace(text, " ");
        text = Tag().Replace(text, "");
        text = WebUtility.HtmlDecode(text);
        text = Spaces().Replace(text, " ");
        return BlankLines().Replace(text, "\n\n").Trim();
    }

    /// <summary>NUL-Zeichen entfernen: PostgreSQL nimmt sie in Textspalten nicht an.</summary>
    public static string WithoutNul(string text) => text.Replace("\0", "", StringComparison.Ordinal);

    public static string Trim(string body)
    {
        var normalized = WithoutNul(body).Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
        return normalized.Length <= MaxBodyLength ? normalized : normalized[..MaxBodyLength];
    }

    private static string SubstituteId(string sender, DateTimeOffset? sent, string subject, string body)
    {
        var content = string.Join('\n', sender, sent?.ToString("O", CultureInfo.InvariantCulture), subject, body);
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
        return $"<{hash[..32]}@ohne-id.aispa>";
    }

    [GeneratedRegex(@"(?:^|;)\s*SCL:\s*(-?\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex ForefrontLevel();

    [GeneratedRegex(@"<!--.*?-->|<(script|style|head)\b.*?</\1\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Hidden();

    [GeneratedRegex(@"<\s*(br|/p|/div|/tr|/li|/ul|/ol|/table|/h[1-6])\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex LineBreak();

    /// <summary>Ende einer Tabellenzelle: Bezeichnung und Wert in zwei Zellen („Kunde:“, „Max Mustermann“) bleiben getrennte Wörter.</summary>
    [GeneratedRegex(@"<\s*/(td|th)\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex CellEnd();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"[ \t ]+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"\n\s*\n+")]
    private static partial Regex BlankLines();
}
