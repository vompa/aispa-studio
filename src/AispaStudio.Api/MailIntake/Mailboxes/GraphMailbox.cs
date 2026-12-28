using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AispaStudio.Contracts;
using Microsoft.Extensions.Options;
using MimeKit;

namespace AispaStudio.Api.MailIntake.Mailboxes;

/// <summary>
/// Postfach in Microsoft 365 über Microsoft Graph (Abschnitt <c>MailIntake:Graph</c>). Anmeldung als App mit
/// Client-Credentials; die App braucht die Anwendungsberechtigung <c>Mail.ReadWrite</c> (und <c>Mail.Send</c>, wenn das Spa
/// über sein Postfach antwortet), am besten per Application Access Policy auf das eine Postfach beschränkt. Das Geheimnis kommt nie ins Repository.
/// </summary>
public sealed class GraphOptions
{
    public string? TenantId { get; set; }
    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }

    /// <summary>Adresse oder Id des Postfachs, z. B. termine@spa.at.</summary>
    public string? Mailbox { get; set; }

    /// <summary>Ordner: Name eines bekannten Ordners („inbox“) oder dessen Id.</summary>
    public string Folder { get; set; } = "inbox";

    /// <summary>Kategorie, mit der verarbeitete Mails markiert werden; im Outlook-Client sichtbar.</summary>
    public string ProcessedCategory { get; set; } = "AISPA verarbeitet";

    public int LookbackDays { get; set; } = 7;

    /// <summary>Kennungen der eigenen Empfangsserver (siehe <see cref="MailAuthentication"/>).</summary>
    public string[] TrustedAuthServers { get; set; } = [];

    public Uri Authority { get; set; } = new("https://login.microsoftonline.com/");
    public Uri GraphBase { get; set; } = new("https://graph.microsoft.com/v1.0/");
}

/// <summary>
/// Liest neue Mails über Graph und markiert verarbeitete mit einer Kategorie statt als gelesen. Versendet für ein Spa auch
/// Antworten aus seinem Postfach (<see cref="SendAsync(MimeMessage, CancellationToken)"/>).
/// </summary>
internal sealed class GraphMailbox(IHttpClientFactory http, IOptions<GraphOptions> options, TimeProvider time) : IMailbox, IDisposable
{
    public const string HttpClientName = "graph-mailbox";
    private const int MaxMails = 50;
    private const int MaxPages = 10;

    // Exchange stellt Mails nicht streng nach Empfangszeit zu; Doppel erkennt die Aufnahme.
    private static readonly TimeSpan Overlap = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<string, (string Id, IReadOnlyList<string> Categories)> _pending = new();
    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    private (string Value, DateTimeOffset Expires)? _token;

    /// <summary>Gesetzt, wenn der letzte Abruf nicht alles erreicht oder nicht alles gelesen hat.</summary>
    public string? Warning { get; private set; }

    /// <summary>
    /// Nur wenn der letzte Abruf abgeschnitten wurde: Empfangszeit der letzten Mail, die er angesehen hat, auch wenn sie schon verarbeitet
    /// war. Bleibt vor einer Mail stehen, die sich nicht übernehmen ließ. Merken darf ihn der Aufrufer erst, wenn die gelieferten Mails gespeichert sind.
    /// </summary>
    public DateTimeOffset? ReadThrough { get; private set; }

    public Task<IReadOnlyList<IncomingMail>> FetchNewAsync(CancellationToken ct) => FetchNewAsync(null, ct);

    public async Task<IReadOnlyList<IncomingMail>> FetchNewAsync(DateTimeOffset? readThrough, CancellationToken ct)
    {
        var o = options.Value;
        ReadThrough = readThrough;
        var earliest = time.GetUtcNow().AddDays(-Math.Max(1, o.LookbackDays));
        var start = readThrough - Overlap is { } resume && resume > earliest ? resume : earliest;
        var since = start.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
        var url = $"users/{Uri.EscapeDataString(Require(o.Mailbox, "Mailbox"))}/mailFolders/{Uri.EscapeDataString(o.Folder)}/messages"
            + $"?$filter=receivedDateTime ge {since}&$orderby=receivedDateTime&$top=50"
            + "&$select=id,internetMessageId,subject,from,replyTo,toRecipients,receivedDateTime,body,categories,internetMessageHeaders,hasAttachments";

        // Verarbeitete Mails bleiben im Ordner; deshalb weiterblättern, bis genug neue beisammen sind.
        var mails = new List<IncomingMail>();
        Uri? next = new(o.GraphBase, url);
        var unreadable = 0;
        var reached = readThrough;
        var full = false;
        for (var pages = 0; next is not null && pages < MaxPages && mails.Count < MaxMails; pages++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, next);
            request.Headers.Add("Prefer", "outlook.body-content-type=\"text\"");
            var page = await SendAsync<MessagePage>(request, ct);
            next = page.NextLink;
            foreach (var m in page.Value ?? [])
            {
                if (mails.Count >= MaxMails)
                {
                    full = true;
                    break;
                }

                var (mail, attachmentsOf, lost) = Read(m, o);
                unreadable += lost ? 1 : 0;
                if (unreadable == 0 && ReceivedAt(m) is { } at && (reached is null || at > reached))
                {
                    reached = at;
                }

                if (mail is not null)
                {
                    mails.Add(attachmentsOf is null ? mail : await WithAttachmentsAsync(mail, attachmentsOf, o, ct));
                }
            }
        }

        // Am Ende des Ordners wieder von vorn: Eine später hierher verschobene Mail behält ihre alte Empfangszeit und würde sonst übersehen.
        ReadThrough = next is null && !full ? null : reached;

        // Nach der letzten Seite liegen noch Mails, und der Lesestand kommt nicht voran: die neuesten erreicht der Abruf nie.
        var cutOff = next is not null && mails.Count < MaxMails && reached == readThrough
            ? "Im Ordner liegen mehr Mails, als ein Abruf durchsieht: neuere Mails kommen nicht an. Ältere Mails in einen anderen Ordner verschieben."
            : null;
        var text = string.Join(' ', new[] { cutOff, IncomingMail.UnreadableWarning(unreadable) }.OfType<string>());
        Warning = text.Length == 0 ? null : text;
        return mails;
    }

    private static DateTimeOffset? ReceivedAt(JsonElement json) =>
        json.TryGetProperty("receivedDateTime", out var value) && value.ValueKind == JsonValueKind.String && value.TryGetDateTimeOffset(out var at)
            ? at
            : null;

    /// <summary>Anhänge und weitergeleitete Mail aus der Mail als MIME lesen, mit denselben Regeln wie bei IMAP.</summary>
    private async Task<IncomingMail> WithAttachmentsAsync(IncomingMail mail, string id, GraphOptions o, CancellationToken ct)
    {
        var url = $"users/{Uri.EscapeDataString(Require(o.Mailbox, "Mailbox"))}/messages/{Uri.EscapeDataString(id)}/$value";
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(o.GraphBase, url));
            using var response = await SendRawAsync(request, ct);
            response.EnsureSuccessStatusCode();
            await using var mime = await response.Content.ReadAsStreamAsync(ct);
            using var message = await MimeMessage.LoadAsync(mime, ct);
            return MimeMail.WithAttachments(mail, message);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            // Eine Mail darf den Abruf nicht anhalten; dass es Anhänge gibt, bleibt sichtbar.
            return mail with { AttachmentCount = 1 };
        }
    }

    // Jede Mail für sich umwandeln, damit eine unlesbare die übrigen nicht aufhält. Lost: nicht einmal als Eintrag zum Prüfen zu übernehmen.
    private (IncomingMail? Mail, string? AttachmentsOf, bool Lost) Read(JsonElement json, GraphOptions o)
    {
        try
        {
            var m = json.Deserialize<GraphMessage>(JsonSerializerOptions.Web)!;
            var mail = ToIncoming(m, o);
            return (mail, mail is not null && m.HasAttachments ? m.Id : null, false);
        }
        catch (Exception)
        {
            var mail = Unreadable(json, o, out var processed);
            return (mail, null, mail is null && !processed);
        }
    }

    private IncomingMail? Unreadable(JsonElement json, GraphOptions o, out bool processed)
    {
        static string? Text(JsonElement? parent, string name) =>
            parent is { ValueKind: JsonValueKind.Object } p && p.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
        static JsonElement? Child(JsonElement? parent, string name) =>
            parent is { ValueKind: JsonValueKind.Object } p && p.TryGetProperty(name, out var value) ? value : null;

        string[] categories = Child(json, "categories") is { ValueKind: JsonValueKind.Array } list
            ? [.. list.EnumerateArray().Where(c => c.ValueKind == JsonValueKind.String).Select(c => c.GetString()!)]
            : [];
        processed = categories.Contains(o.ProcessedCategory, StringComparer.OrdinalIgnoreCase);
        var sender = Child(Child(json, "from"), "emailAddress");
        if (processed || Text(json, "id") is not { Length: > 0 } id || Text(sender, "address") is not { Length: > 0 } address)
        {
            return null;
        }

        var messageId = Text(json, "internetMessageId") is { Length: > 0 } internet ? internet : $"<{id}@graph.aispa>";
        _pending[messageId] = (id, categories);
        var received = DateTimeOffset.TryParse(Text(json, "receivedDateTime"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at)
            ? at
            : time.GetUtcNow();
        return new IncomingMail(messageId, address, Text(sender, "name"), o.Mailbox!, MimeMail.WithoutNul(Text(json, "subject") ?? ""), "",
            received, SenderVerified: false, ReviewNote: IncomingMail.UnreadableNote);
    }

    private IncomingMail? ToIncoming(GraphMessage m, GraphOptions o)
    {
        var categories = m.Categories ?? [];
        if (categories.Contains(o.ProcessedCategory, StringComparer.OrdinalIgnoreCase))
        {
            return null;
        }

        var from = m.From?.EmailAddress;
        var authentication = (m.InternetMessageHeaders ?? [])
            .Where(h => h.Name.Equals("Authentication-Results", StringComparison.OrdinalIgnoreCase))
            .Select(h => h.Value);
        var messageId = m.InternetMessageId is { Length: > 0 } id ? id : $"<{m.Id}@graph.aispa>";
        _pending[messageId] = (m.Id, categories);
        var headers = (m.InternetMessageHeaders ?? []).Select(h => (h.Name, h.Value)).ToList();
        return new IncomingMail(
            messageId,
            from?.Address ?? "",
            string.IsNullOrWhiteSpace(from?.Name) ? null : from.Name,
            (m.ToRecipients is { Count: > 0 } to ? to[0].EmailAddress?.Address : null) ?? o.Mailbox!,
            MimeMail.WithoutNul(m.Subject ?? ""),
            MimeMail.Trim(m.Body?.ContentType == "html" ? MimeMail.HtmlToText(m.Body.Content ?? "") : m.Body?.Content ?? ""),
            m.ReceivedDateTime,
            MailAuthentication.IsVerified(authentication, from?.Address ?? "", o.TrustedAuthServers),
            Automated: MimeMail.IsAutomated(headers, from?.Address ?? ""),
            TestId: MimeMail.TestIdOf(headers),
            AuthServerId: MailAuthentication.TopServerId(authentication),
            IsTestMail: MimeMail.HasTestHeader(headers),
            SpamFlagged: MimeMail.IsSpamFlagged(headers),
            ReplyToAddress: MimeMail.DifferingReplyTo((m.ReplyTo ?? []).Select(r => r.EmailAddress?.Address), from?.Address ?? ""));
    }

    // Graph filtert nicht nach Kopfzeilen: nach Betreff suchen und die Kennung hier vergleichen.
    public async Task<IncomingMail?> FindTestMailAsync(Guid testId, CancellationToken ct)
    {
        var o = options.Value;
        var since = time.GetUtcNow().AddDays(-Math.Max(1, o.LookbackDays)).UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
        var url = $"users/{Uri.EscapeDataString(Require(o.Mailbox, "Mailbox"))}/mailFolders/{Uri.EscapeDataString(o.Folder)}/messages"
            + $"?$filter=receivedDateTime ge {since} and subject eq '{MailboxTestMail.Subject}'&$orderby=receivedDateTime desc&$top=10"
            + "&$select=id,internetMessageId,subject,from,replyTo,toRecipients,receivedDateTime,body,categories,internetMessageHeaders";
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(o.GraphBase, url));
        var page = await SendAsync<MessagePage>(request, ct);
        return (page.Value ?? []).Select(m => Read(m, o).Mail).FirstOrDefault(m => m?.TestId == testId);
    }

    public void Dispose() => _tokenLock.Dispose();

    public async Task MarkProcessedAsync(string messageId, CancellationToken ct)
    {
        if (!_pending.TryRemove(messageId, out var entry))
        {
            return;
        }

        var o = options.Value;
        var url = $"users/{Uri.EscapeDataString(Require(o.Mailbox, "Mailbox"))}/messages/{Uri.EscapeDataString(entry.Id)}";
        using var request = new HttpRequestMessage(HttpMethod.Patch, new Uri(o.GraphBase, url))
        {
            Content = JsonContent.Create(new { categories = entry.Categories.Append(o.ProcessedCategory).Distinct().ToArray() }),
        };
        using var response = await SendRawAsync(request, ct);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>
    /// Mail aus diesem Postfach senden. Als MIME, damit In-Reply-To und References erhalten bleiben und die Antwort beim Gast
    /// im selben Verlauf landet; Exchange legt sie unter „Gesendete Elemente“ ab.
    /// </summary>
    public async Task SendAsync(MimeMessage message, CancellationToken ct)
    {
        var o = options.Value;
        using var mime = new MemoryStream();
        await message.WriteToAsync(mime, ct);
        var url = $"users/{Uri.EscapeDataString(Require(o.Mailbox, "Mailbox"))}/sendMail";
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(o.GraphBase, url))
        {
            Content = new StringContent(Convert.ToBase64String(mime.GetBuffer(), 0, (int)mime.Length), Encoding.ASCII, "text/plain"),
        };
        using var response = await SendRawAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            throw OwnSentence.Marked(new HttpRequestException(response.StatusCode == HttpStatusCode.Forbidden
                ? "Microsoft 365 lehnt den Versand ab: Der App fehlt die Berechtigung Mail.Send für dieses Postfach."
                : $"Microsoft 365 hat die Mail nicht angenommen ({(int)response.StatusCode}).", null, response.StatusCode));
        }
    }

    private async Task<T> SendAsync<T>(HttpRequestMessage request, CancellationToken ct)
    {
        using var response = await SendRawAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.Forbidden)
        {
            throw new MailboxStepException(MailboxCheckStep.SignIn,
                "Microsoft 365 verweigert den Zugriff. Geben Sie der App die Berechtigung Mail.ReadWrite für dieses Postfach.");
        }

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new MailboxStepException(MailboxCheckStep.Folder, "Das Postfach oder den Ordner gibt es nicht. Prüfen Sie Adresse und Ordner.");
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(ct) ?? throw OwnSentence.Marked(new InvalidOperationException("Leere Antwort von Graph."));
    }

    private async Task<HttpResponseMessage> SendRawAsync(HttpRequestMessage request, CancellationToken ct)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await TokenAsync(ct));
        return await http.CreateClient(HttpClientName).SendAsync(request, ct);
    }

    private async Task<string> TokenAsync(CancellationToken ct)
    {
        await _tokenLock.WaitAsync(ct);
        try
        {
            if (_token is { } cached && cached.Expires > time.GetUtcNow())
            {
                return cached.Value;
            }

            var o = options.Value;
            var url = new Uri(o.Authority, $"{Uri.EscapeDataString(Require(o.TenantId, "TenantId"))}/oauth2/v2.0/token");
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = Require(o.ClientId, "ClientId"),
                ["client_secret"] = Require(o.ClientSecret, "ClientSecret"),
                ["scope"] = "https://graph.microsoft.com/.default",
                ["grant_type"] = "client_credentials",
            });
            using var response = await http.CreateClient(HttpClientName).PostAsync(url, form, ct);
            if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized)
            {
                throw new MailboxStepException(MailboxCheckStep.SignIn,
                    "Die Anmeldung wurde abgelehnt. Prüfen Sie Verzeichnis-ID, Anwendungs-ID und Client-Geheimnis.");
            }

            response.EnsureSuccessStatusCode();
            var token = await response.Content.ReadFromJsonAsync<TokenResponse>(ct) ?? throw OwnSentence.Marked(new InvalidOperationException("Kein Token von Microsoft Entra."));
            _token = (token.AccessToken, time.GetUtcNow().AddSeconds(Math.Max(60, token.ExpiresIn) - 60));
            return token.AccessToken;
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    private static string Require(string? value, string name) =>
        string.IsNullOrWhiteSpace(value)
            ? throw OwnSentence.Marked(new InvalidOperationException($"MailIntake:Graph:{name} fehlt."))
            : value;

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);

    private sealed record MessagePage(
        IReadOnlyList<JsonElement>? Value,
        [property: JsonPropertyName("@odata.nextLink")] Uri? NextLink);

    private sealed record GraphMessage(
        string Id,
        string? InternetMessageId,
        string? Subject,
        Recipient? From,
        IReadOnlyList<Recipient>? ToRecipients,
        IReadOnlyList<Recipient>? ReplyTo,
        DateTimeOffset ReceivedDateTime,
        ItemBody? Body,
        IReadOnlyList<string>? Categories,
        IReadOnlyList<MessageHeader>? InternetMessageHeaders,
        bool HasAttachments = false);

    private sealed record Recipient(EmailAddress? EmailAddress);

    private sealed record EmailAddress(string? Name, string? Address);

    private sealed record ItemBody(string? ContentType, string? Content);

    private sealed record MessageHeader(string Name, string Value);
}
