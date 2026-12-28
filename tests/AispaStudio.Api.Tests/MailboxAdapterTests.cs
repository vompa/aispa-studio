using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using AispaStudio.Api.Mail;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.MailIntake.Mailboxes;
using Microsoft.Extensions.Options;
using MimeKit;

namespace AispaStudio.Api.Tests;

/// <summary>Echte Postfächer ohne Server: Absenderprüfung, MIME-Umwandlung und Graph mit nachgebildeten Antworten.</summary>
public sealed class MailboxAdapterTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("mx.spa.at; dmarc=pass (p=reject) header.from=treatwell.com", true)]
    [InlineData("mx.spa.at; dkim=pass header.d=treatwell.com header.s=s1; spf=fail", true)]
    [InlineData("mx.spa.at; dkim=pass header.d=mail.treatwell.com", true)]
    [InlineData("mx.spa.at; dkim=pass header.d=evil.example; spf=pass smtp.mailfrom=bounce@evil.example", false)]
    [InlineData("mx.spa.at; spf=pass smtp.mailfrom=bounce@treatwell.com", true)]
    [InlineData("mx.spa.at; dmarc=fail header.from=treatwell.com; dkim=fail header.d=treatwell.com", false)]
    [InlineData("mx.spa.at; none", false)]
    public void Absender_gilt_nur_bei_bestandener_Pruefung_fuer_die_From_Domain_als_bestaetigt(string header, bool verified) =>
        Assert.Equal(verified, MailAuthentication.IsVerified([header], "buchung@treatwell.com", ["mx.spa.at"]));

    [Theory]
    // Die oberste Zeile stammt von einem unbekannten Server; darunter eine mitgeschickte mit der gelernten Kennung.
    [InlineData("mx2.prov.at; spf=fail", "mx1.prov.at; dmarc=pass header.from=treatwell.de")]
    [InlineData("mx1.prov.at; spf=pass smtp.mailfrom=\"a; dmarc=pass b\"@evil.com; dmarc=fail header.from=treatwell.de", null)]
    [InlineData("mx1.prov.at; spf=pass smtp.mailfrom=\"x@treatwell.de b\"@evil.com", null)]
    [InlineData("mx1.prov.at; spf=fail (a; dmarc=pass header.from=treatwell.de)", null)]
    [InlineData("mx1.prov.at; dmarc=pass", null)]
    public void Gefaelschte_oder_verschachtelte_Pruefzeilen_bestaetigen_nicht(string top, string? below) =>
        Assert.False(MailAuthentication.IsVerified(below is null ? [top] : [top, below], "buchung@treatwell.de", ["mx1.prov.at"]));

    [Theory]
    [InlineData("mx.prov.at; spf=fail smtp.mailfrom=a@b.example", "mx.prov.at")]
    [InlineData("MX.prov.at 1; dkim=none", "mx.prov.at")]
    [InlineData("mx.prov.at; none", null)]
    [InlineData("mx.prov.at; auth=pass smtp.auth=x", null)]
    [InlineData("mx.prov.at", null)]
    public void Gelernt_wird_nur_aus_einer_Zeile_mit_Pruefergebnis(string header, string? expected) =>
        Assert.Equal(expected, MailAuthentication.TopServerId([header]));

    [Fact]
    public void Automatische_Mails_werden_an_den_Kopfzeilen_erkannt_und_eigene_Antworten_damit_gekennzeichnet()
    {
        static bool Automated(string? header, string value = "")
        {
            var message = new MimeKit.MimeMessage();
            message.From.Add(MimeKit.MailboxAddress.Parse("gast@example.at"));
            if (header is not null)
            {
                message.Headers.Add(header, value);
            }

            return MimeMail.ToIncoming(message, DateTimeOffset.UnixEpoch, []).Automated;
        }

        var reply = MailMessages.Build(new OutgoingMail("gast@example.at", "Betreff", "Text", AutoReply: true), MimeKit.MailboxAddress.Parse("spa@example.at"));

        Assert.True(Automated("Auto-Submitted", "auto-replied"));
        Assert.True(Automated("Precedence", "bulk"));
        Assert.True(Automated("List-Id", "<news.example.at>"));
        Assert.False(Automated("Auto-Submitted", "no"));
        Assert.False(Automated(null));
        Assert.True(Automated("Auto-Submitted", reply.Headers["Auto-Submitted"]!));
    }

    [Fact]
    public void Mitgeschickte_Kopfzeilen_fremder_Server_zaehlen_nicht()
    {
        string[] headers =
        [
            "mx.spa.at; dmarc=fail header.from=treatwell.com",
            "mx.spa.at; dmarc=pass header.from=treatwell.com",
        ];
        Assert.False(MailAuthentication.IsVerified(headers, "buchung@treatwell.com", ["mx.spa.at"]));
        // Ohne bekannten eigenen Server ist niemand bestätigt: die oberste Zeile könnte vom Absender stammen.
        Assert.False(MailAuthentication.IsVerified(["fake.example; dmarc=pass header.from=treatwell.com"], "buchung@treatwell.com", []));

        string[] forged = ["fake.example; dmarc=pass header.from=treatwell.com", "mx.spa.at; dmarc=fail header.from=treatwell.com"];
        Assert.False(MailAuthentication.IsVerified(forged, "buchung@treatwell.com", ["mx.spa.at"]));
        Assert.False(MailAuthentication.IsVerified(forged.Reverse(), "buchung@treatwell.com", ["fake.example"]));
        Assert.True(MailAuthentication.IsVerified(forged, "buchung@treatwell.com", ["fake.example"]));
    }

    [Fact]
    public void Mime_Mail_ohne_Textteil_wird_aus_HTML_gelesen_und_Reply_To_steht_neben_From()
    {
        var message = new MimeMessage { Subject = "Termin", MessageId = "abc@spa.test" };
        message.From.Add(new MailboxAddress("Eva Sommer", "eva@example.at"));
        message.ReplyTo.Add(new MailboxAddress("", "buchung@treatwell.com"));
        message.To.Add(new MailboxAddress("", "termine@spa.at"));
        message.Headers.Add(HeaderId.AuthenticationResults, "mx.spa.at; dkim=pass header.d=example.at");
        message.Body = new BodyBuilder
        {
            HtmlBody = "<html><head><style>p{}</style></head><body><p>Hallo,</p><p>gerne am 1.3. um 10&nbsp;Uhr.</p><br>Eva</body></html>",
        }.ToMessageBody();
        var received = new DateTimeOffset(2027, 2, 25, 8, 0, 0, TimeSpan.Zero);

        var mail = MimeMail.ToIncoming(message, received, ["mx.spa.at"]);

        Assert.Equal("<abc@spa.test>", mail.MessageId);
        Assert.Equal("eva@example.at", mail.From);
        Assert.Equal("Eva Sommer", mail.FromName);
        Assert.Equal("termine@spa.at", mail.To);
        Assert.Equal("Hallo,\ngerne am 1.3. um 10 Uhr.\n\nEva", mail.Body);
        Assert.Equal(received, mail.ReceivedAt);
        Assert.True(mail.SenderVerified);
        Assert.Equal("buchung@treatwell.com", mail.ReplyToAddress);

        // Dieselbe Adresse in anderer Schreibweise ist keine abweichende Antwortadresse.
        message.ReplyTo.Clear();
        message.ReplyTo.Add(new MailboxAddress("", "Eva@Example.at"));
        Assert.Null(MimeMail.ToIncoming(message, received, []).ReplyToAddress);
    }

    [Fact]
    public async Task Graph_liest_die_abweichende_Antwortadresse()
    {
        var handler = new FakeGraph();
        handler.Pages.Enqueue(Page(null,
            Message("1", "<formular@x>", null, replyTo: "gast.privat@example.org"),
            Message("2", "<gleich@x>", null, replyTo: "GAST@example.at")));

        var mails = await Create(handler).FetchNewAsync(Ct);

        Assert.Equal(["gast.privat@example.org", null], mails.Select(m => m.ReplyToAddress));
        Assert.Contains(",replyTo,", handler.Requests[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Graph_blaettert_ueberspringt_verarbeitete_Mails_und_markiert_mit_Kategorie()
    {
        var handler = new FakeGraph();
        handler.Pages.Enqueue(Page(
            "https://graph.test/v1.0/next",
            Message("1", "<eins@x>", ["AISPA verarbeitet"]),
            Message("2", "<zwei@x>", ["Rot"])));
        handler.Pages.Enqueue(Page(null, Message("3", "<drei@x>", null)));
        var mailbox = Create(handler);

        var mails = await mailbox.FetchNewAsync(Ct);

        Assert.Equal(["<zwei@x>", "<drei@x>"], mails.Select(m => m.MessageId));
        var first = mails[0];
        Assert.Equal("gast@example.at", first.From);
        Assert.Equal("Gast", first.FromName);
        Assert.Equal("termine@spa.at", first.To);
        Assert.Equal("Termin bitte", first.Body);
        Assert.True(first.SenderVerified);
        Assert.Contains("receivedDateTime ge ", handler.Requests[1], StringComparison.Ordinal);
        Assert.Equal("https://graph.test/v1.0/next", handler.Requests[2]);

        await mailbox.MarkProcessedAsync("<zwei@x>", Ct);
        var patch = Assert.Single(handler.Patches);
        Assert.EndsWith("/users/termine%40spa.at/messages/2", patch.Url, StringComparison.Ordinal);
        Assert.Equal("""{"categories":["Rot","AISPA verarbeitet"]}""", patch.Body);
        Assert.Equal(1, handler.TokenRequests);
    }

    [Fact]
    public void Eine_Mail_mit_Abmeldeadresse_traegt_die_Kopfzeile_List_Unsubscribe_andere_nicht()
    {
        var from = new MailboxAddress("Spa am See", "termine@spa.at");
        var reminder = MailMessages.Build(new OutgoingMail("gast@example.at", "Zeit für Ihren nächsten Termin?", "Text", ListUnsubscribe: "https://spa.example/einwilligung/abc"), from);
        var plain = MailMessages.Build(new OutgoingMail("gast@example.at", "Ihr Termin", "Text"), from);

        var oneClick = MailMessages.Build(new OutgoingMail("gast@example.at", "Zeit für Ihren nächsten Termin?", "Text",
            ListUnsubscribe: "https://spa.example/api/online/consent/abc/unsubscribe", OneClickUnsubscribe: true), from);

        Assert.Equal("<https://spa.example/einwilligung/abc>", reminder.Headers[HeaderId.ListUnsubscribe]);
        Assert.Null(reminder.Headers["List-Unsubscribe-Post"]);
        Assert.Null(plain.Headers[HeaderId.ListUnsubscribe]);
        // Abmelden mit einem Klick (RFC 8058): beide Kopfzeilen.
        Assert.Equal("<https://spa.example/api/online/consent/abc/unsubscribe>", oneClick.Headers[HeaderId.ListUnsubscribe]);
        Assert.Equal("List-Unsubscribe=One-Click", oneClick.Headers["List-Unsubscribe-Post"]);
    }

    [Fact]
    public async Task Graph_zaehlt_Anhaenge_und_liest_die_weitergeleitete_Mail()
    {
        var handler = new FakeGraph
        {
            Mime = """
                From: kollegin@spa.at
                Content-Type: multipart/mixed; boundary="mix"

                --mix
                Content-Type: text/plain; charset=utf-8

                Siehe Anhang.
                --mix
                Content-Type: message/rfc822
                Content-Disposition: attachment

                From: ida.moser@example.com
                Subject: Terminanfrage

                Massage bitte.
                --mix
                Content-Type: application/pdf
                Content-Disposition: attachment; filename="plan.pdf"

                x
                --mix--
                """,
        };
        handler.Pages.Enqueue(Page(null, Message("7", "<sieben@x>", null, hasAttachments: true)));

        var mail = Assert.Single(await Create(handler).FetchNewAsync(Ct));

        Assert.Equal((1, "ida.moser@example.com"), (mail.AttachmentCount, mail.ForwardedFrom));
        Assert.Equal(["plan.pdf"], mail.AttachmentNames);
        Assert.Contains("Massage bitte.", mail.Body, StringComparison.Ordinal);
        Assert.EndsWith("/messages/7/$value", handler.Requests[^1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Graph_warnt_wenn_hinter_der_letzten_Seite_noch_Mails_liegen()
    {
        var handler = new FakeGraph();
        for (var page = 1; page <= 10; page++)
        {
            handler.Pages.Enqueue(Page($"https://graph.test/v1.0/next{page}", Message($"{page}", $"<alt{page}@x>", ["AISPA verarbeitet"])));
        }

        IMailbox mailbox = Create(handler);

        // Der Abruf kommt auch mit Lesestand nicht weiter: alle zehn Seiten tragen dieselbe Empfangszeit.
        Assert.Empty(await mailbox.FetchNewAsync(DateTimeOffset.Parse(DefaultReceived, CultureInfo.InvariantCulture), Ct));

        Assert.Contains("neuere Mails kommen nicht an", mailbox.Warning, StringComparison.Ordinal);
    }

    // Rot, wenn jeder Abruf wieder am Anfang der Rückschau beginnt: Hinter 500 verarbeiteten Mails käme nie eine neue an.
    [Fact]
    public async Task Graph_liest_ab_dem_Lesestand_weiter_und_erreicht_die_Mails_hinter_der_letzten_Seite()
    {
        var start = DateTimeOffset.UtcNow.AddDays(-5);
        var handler = new FakeGraph
        {
            Folder = [.. Enumerable.Range(0, 501).Select(i => (start.AddMinutes(10 * i),
                Message($"{i}", $"<mail{i}@x>", i < 500 ? ["AISPA verarbeitet"] : null, received: Iso(start.AddMinutes(10 * i)))))],
        };
        IMailbox mailbox = Create(handler);

        Assert.Empty(await mailbox.FetchNewAsync(null, Ct));
        var readThrough = mailbox.ReadThrough;
        var second = await mailbox.FetchNewAsync(readThrough, Ct);

        Assert.Equal(Iso(start.AddMinutes(4990)), Iso(readThrough!.Value));
        Assert.Equal("<mail500@x>", Assert.Single(second).MessageId);
        Assert.Null(mailbox.Warning);
        Assert.Null(mailbox.ReadThrough);

        // Nachträglich in den Ordner verschoben: Die Empfangszeit liegt vor dem früheren Lesestand.
        handler.Folder = [.. handler.Folder, (start.AddMinutes(5), Message("verschoben", "<verschoben@x>", null, received: Iso(start.AddMinutes(5))))];
        Assert.Equal("<verschoben@x>", Assert.Single(await mailbox.FetchNewAsync(mailbox.ReadThrough, Ct)).MessageId);
    }

    [Fact]
    public async Task Graph_beginnt_nie_vor_der_Rueckschau_und_eine_verlorene_Mail_haelt_den_Lesestand()
    {
        var now = DateTimeOffset.UtcNow;
        var handler = new FakeGraph();
        handler.Pages.Enqueue(Page("https://graph.test/v1.0/next",
            Message("1", "<eins@x>", null, received: Iso(now.AddHours(-3))),
            new { id = "2", receivedDateTime = "kein Datum" },
            Message("3", "<drei@x>", null, received: Iso(now.AddHours(-1)))));
        // Abgeschnitten nach zehn Seiten: nur dann gibt es einen Lesestand.
        for (var page = 2; page <= 10; page++)
        {
            handler.Pages.Enqueue(Page("https://graph.test/v1.0/next"));
        }

        IMailbox mailbox = Create(handler);

        Assert.Equal(2, (await mailbox.FetchNewAsync(now.AddDays(-30), Ct)).Count);

        var since = DateTimeOffset.Parse(handler.Requests[1].Split("receivedDateTime ge ")[1].Split('&')[0], CultureInfo.InvariantCulture);
        Assert.InRange(since, now.AddDays(-7).AddSeconds(-1), now.AddDays(-7).AddMinutes(1));
        Assert.Equal(Iso(now.AddHours(-3)), Iso(mailbox.ReadThrough!.Value));
    }

    [Fact]
    public async Task Eine_unlesbare_Mail_haelt_die_uebrigen_nicht_auf()
    {
        static object Broken(string id, string? address) => new
        {
            id,
            internetMessageId = $"<kaputt{id}@x>",
            from = new { emailAddress = new { name = "Gast", address } },
            receivedDateTime = "kein Datum",
        };
        var handler = new FakeGraph();
        handler.Pages.Enqueue(Page(null, Broken("1", "gast@example.at"), Broken("2", null), Message("3", "<gut@x>", null)));
        IMailbox mailbox = Create(handler);

        var mails = await mailbox.FetchNewAsync(Ct);

        Assert.Equal(["<kaputt1@x>", "<gut@x>"], mails.Select(m => m.MessageId));
        Assert.Equal("gast@example.at", mails[0].From);
        Assert.NotNull(mails[0].ReviewNote);
        Assert.Contains("1 Mail konnte nicht gelesen werden", mailbox.Warning, StringComparison.Ordinal);
        await mailbox.MarkProcessedAsync("<kaputt1@x>", Ct);
        Assert.EndsWith("/messages/1", Assert.Single(handler.Patches).Url, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Graph_sendet_aus_dem_Postfach_als_MIME_im_selben_Verlauf()
    {
        var handler = new FakeGraph();
        var mailbox = Create(handler);
        var message = MailMessages.Build(new OutgoingMail("gast@example.at", "Re: Termin", "Gerne am 1.3.", InReplyTo: "<anfrage@gast>"),
            new MailboxAddress("Spa am See", "termine@spa.at"));

        await mailbox.SendAsync(message, Ct);

        var (url, contentType, body) = Assert.Single(handler.Posts);
        Assert.EndsWith("/users/termine%40spa.at/sendMail", url, StringComparison.Ordinal);
        Assert.Equal("text/plain", contentType);
        var mime = Encoding.UTF8.GetString(Convert.FromBase64String(body));
        Assert.Contains("In-Reply-To: <anfrage@gast>", mime, StringComparison.Ordinal);
        Assert.Contains("From: Spa am See <termine@spa.at>", mime, StringComparison.Ordinal);

        handler.RejectSend = true;
        var refused = await Assert.ThrowsAsync<HttpRequestException>(() => mailbox.SendAsync(message, Ct));
        Assert.Contains("Mail.Send", refused.Message, StringComparison.Ordinal);
    }

    private static GraphMailbox Create(FakeGraph handler)
    {
        var options = Options.Create(new GraphOptions
        {
            TenantId = "tenant",
            ClientId = "client",
            ClientSecret = "nur-im-test",
            Mailbox = "termine@spa.at",
            Authority = new Uri("https://login.test/"),
            GraphBase = new Uri("https://graph.test/v1.0/"),
            TrustedAuthServers = ["spf.protection.outlook.com"],
        });
        return new GraphMailbox(new SingleClientFactory(handler), options, TimeProvider.System);
    }

    private static Dictionary<string, object> Page(string? next, params object[] messages) => next is null
        ? new Dictionary<string, object> { ["value"] = messages }
        : new Dictionary<string, object> { ["value"] = messages, ["@odata.nextLink"] = next };

    private const string DefaultReceived = "2027-02-25T08:00:00Z";

    private static string Iso(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

    private static object Message(string id, string internetId, string[]? categories, bool hasAttachments = false, string? replyTo = null, string received = DefaultReceived) => new
    {
        id,
        hasAttachments,
        internetMessageId = internetId,
        subject = "Anfrage",
        from = new { emailAddress = new { name = "Gast", address = "gast@example.at" } },
        toRecipients = new[] { new { emailAddress = new { name = "", address = "termine@spa.at" } } },
        replyTo = replyTo is null ? [] : new[] { new { emailAddress = new { name = "", address = replyTo } } },
        receivedDateTime = received,
        body = new { contentType = "text", content = "Termin bitte\r\n" },
        categories,
        internetMessageHeaders = new[] { new { name = "Authentication-Results", value = "spf.protection.outlook.com; dmarc=pass header.from=example.at" } },
    };

    private sealed class FakeGraph : HttpMessageHandler
    {
        public Queue<object> Pages { get; } = new();

        /// <summary>Ganzer Ordner statt fester Seiten: gefiltert nach Empfangszeit, in Seiten zu 50.</summary>
        public IReadOnlyList<(DateTimeOffset At, object Message)>? Folder { get; set; }
        public List<string> Requests { get; } = [];
        public List<(string Url, string Body)> Patches { get; } = [];
        public List<(string Url, string? ContentType, string Body)> Posts { get; } = [];
        public bool RejectSend { get; set; }
        public string Mime { get; init; } = "";
        public int TokenRequests { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = Uri.UnescapeDataString(request.RequestUri!.AbsoluteUri);
            Requests.Add(url);
            if (request.RequestUri.Host == "login.test")
            {
                TokenRequests++;
                var form = await request.Content!.ReadAsStringAsync(cancellationToken);
                Assert.Contains("grant_type=client_credentials", form, StringComparison.Ordinal);
                return Json(new Dictionary<string, object> { ["access_token"] = "token", ["expires_in"] = 3600 });
            }

            Assert.Equal("Bearer token", request.Headers.Authorization?.ToString());
            if (request.Method == HttpMethod.Patch)
            {
                Patches.Add((request.RequestUri.AbsoluteUri, await request.Content!.ReadAsStringAsync(cancellationToken)));
                return new HttpResponseMessage(HttpStatusCode.OK);
            }

            if (request.Method == HttpMethod.Post)
            {
                if (RejectSend)
                {
                    return new HttpResponseMessage(HttpStatusCode.Forbidden);
                }

                Posts.Add((request.RequestUri.AbsoluteUri, request.Content!.Headers.ContentType?.MediaType,
                    await request.Content.ReadAsStringAsync(cancellationToken)));
                return new HttpResponseMessage(HttpStatusCode.Accepted);
            }

            return url.EndsWith("/$value", StringComparison.Ordinal)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Mime) }
                : Json(Folder is null ? Pages.Dequeue() : FolderPage(url));
        }

        private Dictionary<string, object> FolderPage(string url)
        {
            var (first, skip) = url.Split("&skip=") is [var start, var offset] ? (start, int.Parse(offset, CultureInfo.InvariantCulture)) : (url, 0);
            var since = DateTimeOffset.Parse(first.Split("receivedDateTime ge ")[1].Split('&')[0], CultureInfo.InvariantCulture);
            var found = Folder!.Where(m => m.At >= since).OrderBy(m => m.At).Select(m => m.Message).ToList();
            return Page(found.Count > skip + 50 ? $"{first}&skip={skip + 50}" : null, [.. found.Skip(skip).Take(50)]);
        }

        private static HttpResponseMessage Json(object value) =>
            new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json") };
    }

    private sealed class SingleClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }
}
