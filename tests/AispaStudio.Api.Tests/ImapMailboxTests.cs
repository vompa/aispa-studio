using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using AispaStudio.Api.Data;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.MailIntake.Mailboxes;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MimeKit;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Ein Dovecot nur für <see cref="ImapMailboxTests"/> (jeder Benutzername gilt, das Passwort ist das des Testimages).
/// Ohne Docker: <c>AISPA_TEST_IMAP=host:port:user:password</c> auf einen vorhandenen Server ohne TLS setzen.
/// </summary>
public sealed class ImapServerFixture : IAsyncLifetime
{
    private static readonly string[]? External = Environment.GetEnvironmentVariable("AISPA_TEST_IMAP")?.Split(':', 4);

    private readonly IContainer? _dovecot = External is null
        ? new ContainerBuilder("dovecot/dovecot:2.3.21.1")
            .WithPortBinding(143, assignRandomHostPort: true)
            // Ohne TLS lehnt Dovecot die Anmeldung sonst ab; gilt nur in diesem Wegwerf-Container.
            .WithResourceMapping("disable_plaintext_auth = no\n"u8.ToArray(), FilePath.Of("/etc/dovecot/conf.d/test.conf"))
            .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(143))
            .Build()
        : null;

    public string Host => External?[0] ?? _dovecot!.Hostname;

    public int Port => External is null ? _dovecot!.GetMappedPublicPort(143) : int.Parse(External[1], CultureInfo.InvariantCulture);

    public string Password => _dovecot is null ? External![3] : "pass";

    /// <summary>Im Container ein frisches Postfach je Test.</summary>
    public string NewUser() => _dovecot is null ? External![2] : $"test-{Guid.NewGuid():N}";

    /// <summary>
    /// Ordner, aus dem der Test liest: im Container INBOX. Auf einem vorhandenen Server ein neuer Ordner, damit dort nichts
    /// Fremdes gelesen oder verändert wird.
    /// </summary>
    public string NewFolder() => _dovecot is not null ? "INBOX" : $"aispa-test-{Guid.NewGuid():N}";

    public async ValueTask InitializeAsync()
    {
        if (_dovecot is not null)
        {
            await _dovecot.StartAsync();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_dovecot is not null)
        {
            await _dovecot.DisposeAsync();
        }
    }
}

/// <summary><see cref="ImapMailbox"/> gegen einen echten IMAP-Server.</summary>
public sealed class ImapMailboxTests(ImapServerFixture server, ApiFixture api) : IClassFixture<ImapServerFixture>
{
    private readonly string _user = server.NewUser();
    private readonly string _folder = server.NewFolder();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Verarbeitete_Mails_kommen_nicht_noch_einmal_und_bleiben_ungelesen()
    {
        using var client = await ConnectAsync();
        var now = DateTimeOffset.UtcNow;
        await AppendAsync(client, Message("Erste"), now.AddMinutes(-2));
        await AppendAsync(client, Message("Zweite"), now.AddMinutes(-1));
        using var mailbox = Mailbox(Options());

        var mails = await mailbox.FetchNewAsync(Ct);
        Assert.Equal(["Erste", "Zweite"], mails.Select(m => m.Subject));
        foreach (var mail in mails)
        {
            await mailbox.MarkProcessedAsync(mail.MessageId, Ct);
        }

        Assert.Empty(await mailbox.FetchNewAsync(Ct));
        using var fresh = Mailbox(Options());
        Assert.Empty(await fresh.FetchNewAsync(Ct));

        var flags = await SummariesAsync(client, _folder);
        Assert.Equal(2, flags.Count);
        Assert.All(flags, s =>
        {
            Assert.False(s.Flags!.Value.HasFlag(MessageFlags.Seen));
            Assert.Contains(ImapMailbox.ProcessedKeyword, s.Keywords);
        });
    }

    [Fact]
    public async Task Neue_Mail_kommt_auf_offener_Verbindung_schon_beim_naechsten_Abruf()
    {
        using var client = await ConnectAsync();
        using var mailbox = Mailbox(Options());
        Assert.Empty(await mailbox.FetchNewAsync(Ct));
        await AppendAsync(client, Message("Neu"), DateTimeOffset.UtcNow.AddMinutes(-1));

        var mails = await mailbox.FetchNewAsync(Ct);
        if (mails.Count == 0)
        {
            var later = await mailbox.FetchNewAsync(Ct);
            Assert.Fail($"Der nächste Abruf liefert nichts, erst der übernächste liefert {later.Count} Mail(s).");
        }

        Assert.Equal("Neu", Assert.Single(mails).Subject);
    }

    [Fact]
    public async Task Mit_Ordner_fuer_Verarbeitetes_wandert_die_Mail_dorthin()
    {
        using var client = await ConnectAsync();
        var target = $"erledigt-{Guid.NewGuid():N}";
        await CreateFolderAsync(client, target);
        await AppendAsync(client, Message("Verschieben"), DateTimeOffset.UtcNow.AddMinutes(-1));
        var options = Options();
        options.ProcessedFolder = target;
        using var mailbox = Mailbox(options);

        var mail = Assert.Single(await mailbox.FetchNewAsync(Ct));
        await mailbox.MarkProcessedAsync(mail.MessageId, Ct);

        Assert.Empty(await SummariesAsync(client, _folder));
        Assert.Single(await SummariesAsync(client, target));
        Assert.Empty(await mailbox.FetchNewAsync(Ct));
    }

    [Fact]
    public async Task Fehlt_der_Ordner_fuer_Verarbeitetes_wird_die_Mail_markiert_und_das_Postfach_weist_darauf_hin()
    {
        using var client = await ConnectAsync();
        await AppendAsync(client, Message("Bleibt"), DateTimeOffset.UtcNow.AddMinutes(-1));
        var options = Options();
        options.ProcessedFolder = "Erledigt-fehlt";
        using var mailbox = Mailbox(options);

        var mail = Assert.Single(await mailbox.FetchNewAsync(Ct));
        await mailbox.MarkProcessedAsync(mail.MessageId, Ct);

        Assert.Empty(await mailbox.FetchNewAsync(Ct));
        Assert.Contains(ImapMailbox.ProcessedKeyword, Assert.Single(await SummariesAsync(client, _folder)).Keywords);
        Assert.Equal("Der Ordner „Erledigt-fehlt“ für verarbeitete Mails fehlt. Die Mails bleiben im Posteingang und werden nur markiert.",
            ((IMailbox)mailbox).Warning);
    }

    [Fact]
    public async Task Ein_ausgeschaltetes_Postfach_erkennt_die_Testmail_und_laesst_alles_andere_liegen()
    {
        using var client = await ConnectAsync();
        var spa = await TestSpa.CreateAsync(api, Ct);
        var address = $"termine-{Guid.NewGuid():N}@spa.example";
        var box = await spa.SaveMailboxAsync(new SpaMailboxInput(MailboxKind.Imap, address, false,
            server.Host, server.Port, MailboxSecurity.None, _user, _folder, null, null, null, server.Password), Ct);
        var testId = Guid.NewGuid();
        await using (var scope = api.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            await scope.ServiceProvider.GetRequiredService<AispaDbContext>().SpaMailboxes.Where(b => b.Id == box.Id)
                .ExecuteUpdateAsync(u => u.SetProperty(b => b.TestMailId, testId), Ct);
        }

        await AppendAsync(client, Message("Gast"), DateTimeOffset.UtcNow.AddMinutes(-2));
        var test = Message("Testmail der Terminannahme");
        test.Headers.Add(MimeMail.TestHeader, testId.ToString());
        test.Headers.Add(HeaderId.AuthenticationResults, "mx.anbieter.example; dkim=pass header.d=spa.example");
        await AppendAsync(client, test, DateTimeOffset.UtcNow.AddMinutes(-1));
        var services = api.Factory.Services;
        ISpaMailboxFactory factory = ActivatorUtilities.CreateInstance<SpaMailboxFactory>(services);
        using var registry = new SpaMailboxRegistry(factory);
        using var poller = ActivatorUtilities.CreateInstance<MailboxPoller>(services, factory, registry);

        await poller.CheckSpaMailboxAsync(spa.TenantId, box.Id, Ct);

        var after = await spa.MailboxAsync(Ct);
        Assert.NotNull(after.LastTestMail!.ReceivedAt);
        Assert.Equal("mx.anbieter.example", after.AuthServerId);
        Assert.Empty(await StoredMessageIdsAsync(spa));
        var summaries = await SummariesAsync(client, _folder);
        Assert.DoesNotContain(ImapMailbox.ProcessedKeyword, summaries[0].Keywords);
    }

    [Fact]
    public async Task Mehr_als_50_Mails_kommen_in_zwei_Abrufen_in_Reihenfolge_des_Eingangs()
    {
        using var client = await ConnectAsync();
        var start = DateTimeOffset.UtcNow.AddHours(-2);
        var subjects = Enumerable.Range(1, 55).Select(i => $"Mail {i:00}").ToList();
        foreach (var (subject, index) in subjects.Select((s, i) => (s, i)))
        {
            await AppendAsync(client, Message(subject), start.AddMinutes(index));
        }

        using var mailbox = Mailbox(Options());
        var first = await mailbox.FetchNewAsync(Ct);
        foreach (var mail in first)
        {
            await mailbox.MarkProcessedAsync(mail.MessageId, Ct);
        }

        var second = await mailbox.FetchNewAsync(Ct);

        Assert.Equal(subjects[..50], first.Select(m => m.Subject));
        Assert.Equal(subjects[50..], second.Select(m => m.Subject));
    }

    [Fact]
    public async Task Mails_aelter_als_die_Rueckschau_bleiben_liegen()
    {
        using var client = await ConnectAsync();
        // IMAP sucht nur tagesgenau, deshalb deutlich auf beiden Seiten der 7 Tage.
        await AppendAsync(client, Message("Alt"), DateTimeOffset.UtcNow.AddDays(-10));
        await AppendAsync(client, Message("Neu"), DateTimeOffset.UtcNow.AddDays(-1));
        using var mailbox = Mailbox(Options());

        var mail = Assert.Single(await mailbox.FetchNewAsync(Ct));

        Assert.Equal("Neu", mail.Subject);
        Assert.Equal(2, (await SummariesAsync(client, _folder)).Count);
    }

    [Fact]
    public async Task Nach_einem_Verbindungsabbruch_holt_der_naechste_Abruf_wieder()
    {
        using var client = await ConnectAsync();
        await using var proxy = new CuttableProxy(server.Host, server.Port);
        var options = Options();
        (options.Host, options.Port) = ("127.0.0.1", proxy.Port);
        using var mailbox = Mailbox(options);
        Assert.Empty(await mailbox.FetchNewAsync(Ct));

        proxy.Cut();
        await AppendAsync(client, Message("Nach dem Abbruch"), DateTimeOffset.UtcNow.AddMinutes(-1));

        IReadOnlyList<IncomingMail> mails = [];
        var failure = await Record.ExceptionAsync(async () => mails = await mailbox.FetchNewAsync(Ct));
        if (failure is not null)
        {
            // Für die Meldung: erholt sich wenigstens der übernächste Abruf?
            var recovered = await mailbox.FetchNewAsync(Ct);
            Assert.Fail($"Der nächste Abruf scheitert mit {failure.GetType().Name} ({failure.Message}); der übernächste liefert {recovered.Count} Mail(s).");
        }

        Assert.Equal("Nach dem Abbruch", Assert.Single(mails).Subject);
    }

    [Fact]
    public async Task Jede_Mail_der_Sammlung_steht_genau_einmal_im_Posteingang()
    {
        var corpus = MailCorpus.Load();
        using var client = await ConnectAsync();
        foreach (var (mail, index) in corpus.Select((m, i) => (m, i)))
        {
            using var message = await MimeMessage.LoadAsync(mail.Path, Ct);
            await AppendAsync(client, message, DateTimeOffset.UtcNow.AddMinutes(index - corpus.Count));
        }

        var spa = await TestSpa.CreateAsync(api, Ct);
        _ = await spa.SaveMailboxAsync(new SpaMailboxInput(MailboxKind.Imap, $"termine-{Guid.NewGuid():N}@spa.example", true,
            server.Host, server.Port, MailboxSecurity.None, _user, _folder, null, null, null, server.Password), Ct);
        // Die ApiFixture ersetzt die Postfach-Fabrik; hier der Abruf eines Spas mit der echten, wie „Jetzt prüfen“.
        var services = api.Factory.Services;
        ISpaMailboxFactory factory = ActivatorUtilities.CreateInstance<SpaMailboxFactory>(services);
        using var registry = new SpaMailboxRegistry(factory);
        using var poller = ActivatorUtilities.CreateInstance<MailboxPoller>(services, factory, registry);

        await poller.CheckSpaMailboxAsync(spa.TenantId, Ct);
        var first = await StoredMessageIdsAsync(spa);
        var marked = await SummariesAsync(client, _folder);
        // Wie nach einem gescheiterten Markieren: alle Mails kommen noch einmal.
        await RemoveProcessedKeywordAsync(client);
        // Mit neuer Verbindung wie nach einem Neustart: Eine offene sieht die fremde Änderung erst einen Abruf später.
        using var restartedRegistry = new SpaMailboxRegistry(factory);
        using var restarted = ActivatorUtilities.CreateInstance<MailboxPoller>(services, factory, restartedRegistry);
        await restarted.CheckSpaMailboxAsync(spa.TenantId, Ct);
        var second = await StoredMessageIdsAsync(spa);

        var error = (await spa.MailboxAsync(Ct)).LastError;
        Assert.True(first.Count == corpus.Count, $"{first.Count} von {corpus.Count} im Posteingang; Fehler am Postfach: {error}");
        Assert.All(marked, s => Assert.Contains(ImapMailbox.ProcessedKeyword, s.Keywords));
        Assert.Equal(first.Count, first.Distinct().Count());
        Assert.Single(first, id => id.EndsWith("@ohne-id.aispa>", StringComparison.Ordinal));
        Assert.Equal(first, second);
        Assert.All(await SummariesAsync(client, _folder), s => Assert.Contains(ImapMailbox.ProcessedKeyword, s.Keywords));
    }

    [Theory]
    // Ergebnisse je Schritt: Server, Anmeldung, Ordner, Versand (ausgeschaltet), Absenderprüfung (noch keine Testmail).
    [InlineData(false, null, null,
        new[] { MailboxStepResult.Ok, MailboxStepResult.Ok, MailboxStepResult.Ok, MailboxStepResult.Skipped, MailboxStepResult.Open })]
    [InlineData(true, null, MailboxCheckStep.SignIn,
        new[] { MailboxStepResult.Ok, MailboxStepResult.Failed, MailboxStepResult.Skipped, MailboxStepResult.Skipped, MailboxStepResult.Skipped })]
    [InlineData(false, "Erledigt-fehlt", MailboxCheckStep.Folder,
        new[] { MailboxStepResult.Ok, MailboxStepResult.Ok, MailboxStepResult.Failed, MailboxStepResult.Skipped, MailboxStepResult.Skipped })]
    public async Task Jetzt_pruefen_nennt_das_Ergebnis_je_Schritt(bool wrongPassword, string? processedFolder, MailboxCheckStep? failed,
        MailboxStepResult[] expected)
    {
        using var client = await ConnectAsync();
        var spa = await TestSpa.CreateAsync(api, Ct);
        _ = await spa.SaveMailboxAsync(new SpaMailboxInput(MailboxKind.Imap, $"termine-{Guid.NewGuid():N}@spa.example", true,
            server.Host, server.Port, MailboxSecurity.None, _user, _folder, processedFolder, null, null,
            wrongPassword ? "falsch" : server.Password), Ct);
        var services = api.Factory.Services;
        ISpaMailboxFactory factory = ActivatorUtilities.CreateInstance<SpaMailboxFactory>(services);
        using var registry = new SpaMailboxRegistry(factory);
        using var poller = ActivatorUtilities.CreateInstance<MailboxPoller>(services, factory, registry);

        await poller.CheckSpaMailboxAsync(spa.TenantId, Ct);

        var box = await spa.MailboxAsync(Ct);
        // Eine abgelehnte Anmeldung zählt sofort, ohne Wartezeit.
        Assert.Equal(failed == MailboxCheckStep.SignIn ? MailboxState.ReceiveFailed : MailboxState.Ok, box.State);
        // Ein fehlender Ordner für Verarbeitetes hält den Abruf nicht auf.
        Assert.Equal(failed == MailboxCheckStep.SignIn, box.LastError is not null);
        var steps = box.LastCheck!.Steps;
        Assert.Equal([MailboxCheckStep.Server, MailboxCheckStep.SignIn, MailboxCheckStep.Folder, MailboxCheckStep.Send, MailboxCheckStep.SenderCheck],
            steps.Select(s => s.Step));
        Assert.Equal(expected, steps.Select(s => s.Result));
        if (failed == MailboxCheckStep.SignIn)
        {
            Assert.StartsWith("Die Anmeldung wurde abgelehnt.", steps.First(s => s.Result == MailboxStepResult.Failed).Message, StringComparison.Ordinal);
        }
    }

    private async Task<List<string>> StoredMessageIdsAsync(TestSpa spa)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        return await scope.ServiceProvider.GetRequiredService<AispaDbContext>().InboundMails
            .Select(m => m.MessageId).Order().ToListAsync(Ct);
    }

    private ImapOptions Options() => new()
    {
        Host = server.Host,
        Port = server.Port,
        Security = SecureSocketOptions.None,
        UserName = _user,
        Password = server.Password,
        Folder = _folder,
    };

    private static ImapMailbox Mailbox(ImapOptions options) =>
        new(Microsoft.Extensions.Options.Options.Create(options), TimeProvider.System, NullLogger<ImapMailbox>.Instance);

    /// <summary>Eigene Verbindung des Tests zum Einlegen und Nachsehen; der Ordner des Tests ist danach vorhanden.</summary>
    private async Task<ImapClient> ConnectAsync()
    {
        var client = new ImapClient();
        await client.ConnectAsync(server.Host, server.Port, SecureSocketOptions.None, Ct);
        await client.AuthenticateAsync(_user, server.Password, Ct);
        if (_folder != "INBOX")
        {
            await CreateFolderAsync(client, _folder);
        }

        return client;
    }

    private static async Task CreateFolderAsync(ImapClient client, string name) =>
        await client.GetFolder(client.PersonalNamespaces[0]).CreateAsync(name, isMessageFolder: true, Ct);

    private static async Task<IMailFolder> OpenAsync(ImapClient client, string name)
    {
        var folder = name == "INBOX" ? client.Inbox : await client.GetFolderAsync(name, Ct);
        // Neu wählen, damit Änderungen der anderen Verbindung sichtbar sind.
        if (folder.IsOpen)
        {
            await folder.CloseAsync(false, Ct);
        }

        await folder.OpenAsync(FolderAccess.ReadWrite, Ct);
        return folder;
    }

    private async Task AppendAsync(ImapClient client, MimeMessage message, DateTimeOffset internalDate)
    {
        var folder = _folder == "INBOX" ? client.Inbox : await client.GetFolderAsync(_folder, Ct);
        await folder.AppendAsync(new AppendRequest(message, MessageFlags.None, internalDate), Ct);
    }

    private static async Task<IList<IMessageSummary>> SummariesAsync(ImapClient client, string name)
    {
        var folder = await OpenAsync(client, name);
        return folder.Count == 0 ? [] : await folder.FetchAsync(0, -1, MessageSummaryItems.UniqueId | MessageSummaryItems.Flags, Ct);
    }

    private async Task RemoveProcessedKeywordAsync(ImapClient client)
    {
        var folder = await OpenAsync(client, _folder);
        var uids = await folder.SearchAsync(SearchQuery.All, Ct);
        await folder.StoreAsync(uids, new StoreFlagsRequest(StoreAction.Remove, MessageFlags.None) { Keywords = { ImapMailbox.ProcessedKeyword } }, Ct);
    }

    private static MimeMessage Message(string subject)
    {
        var message = new MimeMessage { Subject = subject, Body = new TextPart("plain") { Text = "Hallo, ich hätte gerne einen Termin." } };
        message.From.Add(new MailboxAddress("Eva", "eva@gast.example"));
        message.To.Add(new MailboxAddress("Spa am See", "termine@spa.example"));
        return message;
    }

    /// <summary>Weiterleitung zum Server, deren Verbindungen sich von außen kappen lassen; neue gehen danach wieder.</summary>
    private sealed class CuttableProxy : IAsyncDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly ConcurrentBag<TcpClient> _open = [];
        private readonly Task _loop;

        public CuttableProxy(string host, int port)
        {
            _listener.Start();
            _loop = AcceptAsync(host, port);
        }

        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

        public void Cut()
        {
            while (_open.TryTake(out var connection))
            {
                connection.Dispose();
            }
        }

        private async Task AcceptAsync(string host, int port)
        {
            while (true)
            {
                TcpClient client;
                try
                {
                    client = await _listener.AcceptTcpClientAsync();
                }
                catch (Exception ex) when (ex is SocketException or ObjectDisposedException)
                {
                    return;
                }

                var upstream = new TcpClient();
                await upstream.ConnectAsync(host, port);
                _open.Add(client);
                _open.Add(upstream);
                // Die Kopien enden mit einem Fehler, sobald gekappt wird; darauf wartet niemand.
                _ = client.GetStream().CopyToAsync(upstream.GetStream());
                _ = upstream.GetStream().CopyToAsync(client.GetStream());
            }
        }

        public async ValueTask DisposeAsync()
        {
            _listener.Stop();
            await _loop;
            Cut();
            _listener.Dispose();
        }
    }
}
