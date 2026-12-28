using System.Collections.Concurrent;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MailKit.Security;
using Microsoft.Extensions.Options;

namespace AispaStudio.Api.MailIntake.Mailboxes;

/// <summary>
/// Postfach über IMAP (z. B. das bestehende Termine-Postfach beim Hoster). Abschnitt <c>MailIntake:Imap</c>; Benutzer und
/// Passwort kommen aus User-Secrets oder dem Geheimnisspeicher, nie aus dem Repository.
/// </summary>
public sealed class ImapOptions
{
    public string? Host { get; set; }
    public int Port { get; set; } = 993;
    public SecureSocketOptions Security { get; set; } = SecureSocketOptions.SslOnConnect;
    public string? UserName { get; set; }
    public string? Password { get; set; }
    public string Folder { get; set; } = "INBOX";

    /// <summary>Verarbeitete Mails hierher verschieben; leer: im Ordner lassen und nur markieren.</summary>
    public string? ProcessedFolder { get; set; }

    /// <summary>Nur Mails der letzten Tage abrufen, damit ein volles Postfach nicht auf einmal in die Queue kommt.</summary>
    public int LookbackDays { get; set; } = 7;

    /// <summary>Kennungen der eigenen Empfangsserver in „Authentication-Results“ (siehe <see cref="MailAuthentication"/>).</summary>
    public string[] TrustedAuthServers { get; set; } = [];
}

/// <summary>
/// Liest neue Mails per IMAP und markiert verarbeitete mit dem Schlagwort <see cref="ProcessedKeyword"/> statt als gelesen,
/// damit das Team im Mailprogramm weiter sieht, was neu ist. Kennt der Server keine eigenen Schlagwörter, wird verschoben
/// (<see cref="ImapOptions.ProcessedFolder"/>) oder als gelesen markiert.
/// </summary>
internal sealed partial class ImapMailbox(IOptions<ImapOptions> options, TimeProvider time, ILogger<ImapMailbox> log) : IMailbox, IDisposable
{
    public const string ProcessedKeyword = "$AispaVerarbeitet";

    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly ConcurrentDictionary<string, UniqueId> _pending = new();
    private ImapClient? _client;

    private string? _folderWarning;
    private string? _readWarning;

    /// <summary>Gesetzt, solange der Ordner für Verarbeitetes fehlt oder der letzte Abruf eine Mail nicht übernehmen konnte.</summary>
    public string? Warning => _folderWarning is null ? _readWarning : $"{_folderWarning} {_readWarning}".TrimEnd();

    public async Task<IncomingMail?> FindTestMailAsync(Guid testId, CancellationToken ct)
    {
        await _lock.WaitAsync(ct);
        try
        {
            var folder = await OpenAsync(ct);
            var uids = await folder.SearchAsync(SearchQuery.HeaderContains(MimeMail.TestHeader, testId.ToString()), ct);
            if (uids.Count == 0)
            {
                return null;
            }

            var summaries = await folder.FetchAsync([uids[^1]], MessageSummaryItems.InternalDate | MessageSummaryItems.UniqueId, ct);
            var message = await folder.GetMessageAsync(uids[^1], ct);
            var mail = MimeMail.ToIncoming(message, summaries[0].InternalDate, options.Value.TrustedAuthServers);
            _pending[mail.MessageId] = uids[^1];
            return mail;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await DropConnectionAsync();
            throw;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<IReadOnlyList<IncomingMail>> FetchNewAsync(CancellationToken ct)
    {
        var o = options.Value;
        await _lock.WaitAsync(ct);
        try
        {
            var folder = await OpenAsync(ct);
            var since = time.GetUtcNow().AddDays(-Math.Max(1, o.LookbackDays)).UtcDateTime;
            var query = SearchQuery.DeliveredAfter(since).And(SearchQuery.NotKeyword(ProcessedKeyword));
            if (!SupportsKeywords(folder))
            {
                query = SearchQuery.DeliveredAfter(since).And(SearchQuery.NotSeen);
            }

            var uids = await folder.SearchAsync(query, ct);
            var summaries = await folder.FetchAsync(uids.Take(50).ToList(), MessageSummaryItems.InternalDate | MessageSummaryItems.UniqueId, ct);
            var mails = new List<IncomingMail>();
            var lost = 0;
            foreach (var summary in summaries.OrderBy(s => s.InternalDate))
            {
                (folder, var mail, var unreadable) = await ReadAsync(folder, summary, ct);
                lost += unreadable ? 1 : 0;
                if (mail is not null)
                {
                    _pending[mail.MessageId] = summary.UniqueId;
                    mails.Add(mail);
                }
            }

            _readWarning = IncomingMail.UnreadableWarning(lost);
            return mails;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await DropConnectionAsync();
            throw;
        }
        finally
        {
            _lock.Release();
        }
    }

    // Ein Fehler kann an der Verbindung liegen: neu öffnen (wirft, wenn der Server weg ist) und erst beim zweiten Mal die Mail aufgeben.
    // Lost: nicht einmal als Eintrag zum Prüfen zu übernehmen.
    private async Task<(IMailFolder Folder, IncomingMail? Mail, bool Lost)> ReadAsync(IMailFolder folder, IMessageSummary summary, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var message = await folder.GetMessageAsync(summary.UniqueId, ct);
                return (folder, MimeMail.ToIncoming(message, summary.InternalDate, options.Value.TrustedAuthServers), false);
            }
            catch (MessageNotFoundException)
            {
                // Inzwischen gelöscht oder verschoben.
                return (folder, null, false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogReadFailed(log, ex, summary.UniqueId.Id);
                folder = await OpenAsync(ct);
                if (attempt == 2)
                {
                    var mail = await UnreadableAsync(folder, summary, ct);
                    return (await OpenAsync(ct), mail, mail is null);
                }
            }
        }
    }

    // Kennung und Absender aus den Kopfangaben des Servers; ohne beides gibt es keinen Eintrag.
    private async Task<IncomingMail?> UnreadableAsync(IMailFolder folder, IMessageSummary summary, CancellationToken ct)
    {
        try
        {
            var found = await folder.FetchAsync([summary.UniqueId], MessageSummaryItems.Envelope | MessageSummaryItems.UniqueId, ct);
            return found is [{ Envelope: { MessageId: { Length: > 0 } id } envelope }] && envelope.From.Mailboxes.FirstOrDefault() is { } from
                ? new IncomingMail($"<{id}>", from.Address, from.Name, envelope.To.Mailboxes.FirstOrDefault()?.Address ?? "",
                    MimeMail.WithoutNul(envelope.Subject ?? ""), "", summary.InternalDate ?? time.GetUtcNow(), SenderVerified: false,
                    ReviewNote: IncomingMail.UnreadableNote)
                : null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogReadFailed(log, ex, summary.UniqueId.Id);
            return null;
        }
    }

    public async Task MarkProcessedAsync(string messageId, CancellationToken ct)
    {
        if (!_pending.TryRemove(messageId, out var uid))
        {
            return;
        }

        await _lock.WaitAsync(ct);
        try
        {
            var folder = await OpenAsync(ct);
            if (options.Value.ProcessedFolder is { Length: > 0 } target)
            {
                try
                {
                    var destination = await _client!.GetFolderAsync(target, ct);
                    await folder.MoveToAsync(uid, destination, ct);
                    _folderWarning = null;
                    return;
                }
                catch (Exception ex) when (ex is FolderNotFoundException or ImapCommandException)
                {
                    // Ohne Markieren käme die Mail alle paar Sekunden wieder und verdrängte am Ende die neuen.
                    LogMarkFailed(log, ex, messageId);
                    _folderWarning = FolderWarning(target);
                }
            }

            await MarkAsync(folder, uid, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Nicht schlimm: Die Message-ID ist gespeichert, beim nächsten Abruf wird die Mail nur noch übersprungen.
            LogMarkFailed(log, ex, messageId);
            await DropConnectionAsync();
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task VerifyAsync(CancellationToken ct)
    {
        if (options.Value.ProcessedFolder is not { Length: > 0 } target)
        {
            return;
        }

        await _lock.WaitAsync(ct);
        try
        {
            _ = await OpenAsync(ct);
            _ = await _client!.GetFolderAsync(target, ct);
        }
        finally
        {
            _lock.Release();
        }
    }

    public void Discard()
    {
        _client?.Dispose();
        _client = null;
    }

    public void Dispose()
    {
        _client?.Dispose();
        _lock.Dispose();
    }

    private static string FolderWarning(string name) =>
        $"Der Ordner „{name}“ für verarbeitete Mails fehlt. Die Mails bleiben im Posteingang und werden nur markiert.";

    private static async Task MarkAsync(IMailFolder folder, UniqueId uid, CancellationToken ct) =>
        await folder.StoreAsync(uid, SupportsKeywords(folder)
            ? new StoreFlagsRequest(StoreAction.Add, MessageFlags.None) { Keywords = { ProcessedKeyword }, Silent = true }
            : new StoreFlagsRequest(StoreAction.Add, MessageFlags.Seen) { Silent = true }, ct);

    // Schon beim Verbinden, damit der Hinweis auch nach einem Neustart steht, bevor eine Mail kommt.
    private async Task CheckProcessedFolderAsync(CancellationToken ct)
    {
        if (options.Value.ProcessedFolder is not { Length: > 0 } target)
        {
            return;
        }

        try
        {
            _ = await _client!.GetFolderAsync(target, ct);
            _folderWarning = null;
        }
        catch (FolderNotFoundException)
        {
            _folderWarning = FolderWarning(target);
        }
    }

    private static bool SupportsKeywords(IMailFolder folder) =>
        folder.PermanentFlags.HasFlag(MessageFlags.UserDefined) || folder.PermanentKeywords.Contains(ProcessedKeyword);

    private async Task<IMailFolder> OpenAsync(CancellationToken ct)
    {
        var o = options.Value;
        if (_client is { IsConnected: true, IsAuthenticated: true })
        {
            try
            {
                // Erst NOOP zeigt dem Client neu eingetroffene Mails und eine Verbindung, die der Server inzwischen getrennt hat.
                await _client.NoOpAsync(ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogReconnect(log, ex);
                await DropConnectionAsync();
            }
        }

        if (_client is not { IsConnected: true, IsAuthenticated: true })
        {
            await DropConnectionAsync();
            _client = new ImapClient();
            await _client.ConnectAsync(o.Host ?? throw OwnSentence.Marked(new InvalidOperationException("MailIntake:Imap:Host fehlt.")), o.Port, o.Security, ct);
            await _client.AuthenticateAsync(o.UserName ?? "", o.Password ?? "", ct);
            await CheckProcessedFolderAsync(ct);
        }

        var folder = o.Folder.Equals("INBOX", StringComparison.OrdinalIgnoreCase) ? _client.Inbox : await _client.GetFolderAsync(o.Folder, ct);
        if (!folder.IsOpen || folder.Access != FolderAccess.ReadWrite)
        {
            await folder.OpenAsync(FolderAccess.ReadWrite, ct);
        }

        return folder;
    }

    private async Task DropConnectionAsync()
    {
        if (_client is null)
        {
            return;
        }

        try
        {
            if (_client.IsConnected)
            {
                await _client.DisconnectAsync(true, CancellationToken.None);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogDisconnectFailed(log, ex);
        }

        _client.Dispose();
        _client = null;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Mail {MessageId} konnte im IMAP-Postfach nicht als verarbeitet markiert werden.")]
    private static partial void LogMarkFailed(ILogger logger, Exception ex, string messageId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Mail mit der UID {Uid} konnte aus dem IMAP-Postfach nicht gelesen werden.")]
    private static partial void LogReadFailed(ILogger logger, Exception ex, uint uid);

    [LoggerMessage(Level = LogLevel.Debug, Message = "IMAP-Verbindung war getrennt und wird neu aufgebaut.")]
    private static partial void LogReconnect(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Debug, Message = "IMAP-Verbindung ließ sich nicht sauber trennen.")]
    private static partial void LogDisconnectFailed(ILogger logger, Exception ex);
}
