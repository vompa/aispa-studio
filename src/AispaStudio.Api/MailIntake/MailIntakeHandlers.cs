using System.Collections.Concurrent;
using System.Text;
using AispaStudio.Api.Data;
using AispaStudio.Api.MailIntake.Channels;
using AispaStudio.Api.MailIntake.Mailboxes;
using AispaStudio.Api.System;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Wolverine;
using Wolverine.Attributes;

namespace AispaStudio.Api.MailIntake;

/// <summary>Queue: eine Mail ist gespeichert und soll verarbeitet werden.</summary>
public sealed record InboundMailReceived(Guid MailId);

/// <summary>Queue: Antwortentwurf neu schreiben (z. B. nachdem die Rezeption einen Vorschlag gebucht hat).</summary>
public sealed record ReplyDraftRequested(Guid MailId);

/// <summary>Queue: Antwort ist freigegeben und soll gesendet werden.</summary>
public sealed record ReplySendRequested(Guid MailId, bool Automatic = false);

/// <summary>Queue: Nachricht und Antwortentwurf ins Deutsche übersetzen (für die Rezeption).</summary>
public sealed record MailTranslationRequested(Guid MailId);

/// <summary>Queue: Antwortentwurf von der KI überarbeiten lassen.</summary>
public sealed record ReplyRevisionRequested(Guid MailId, ReplyRevisionKind Kind, string? Instruction);

/// <summary>Queue: „Neu vorschlagen“ mit optionalem Hinweis der Rezeption.</summary>
public sealed record ReproposeRequested(Guid MailId, string? Hint);

/// <summary>Queue (geplant): Eine Nachricht, die seit <paramref name="WaitingSince"/> auf die KI wartet, erneut versuchen.</summary>
public sealed record AiRetryRequested(Guid MailId, DateTimeOffset? WaitingSince = null);

/// <summary>
/// Wolverine-Handler der Terminannahme. Sie laufen in der eigenen Queue „mail-intake“ nacheinander, damit zwei Mails
/// (z. B. Treatwell-Buchung und -Änderung) sich nicht überholen und die KI nicht mit Spitzen belastet wird.
/// </summary>
public static class MailIntakeHandler
{
    // Gehört die Mail noch jemandem (etwa einem beendeten Prozess), wartet der Auftrag hier, damit ihn keine spätere Mail überholt.
    // Zeitlimit: Warten bis zum Ablauf der Übernahme und danach Verarbeiten.
    [MessageTimeout(180)]
    public static Task Handle(InboundMailReceived message, IServiceScopeFactory scopes, CancellationToken ct) =>
        ClaimedAsync(scopes, message.MailId, async p =>
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(MailClaims.WorkLimit);
            await p.ProcessAsync(message.MailId, limit.Token);
        }, wait: true, busy: null, ct);

    public static Task Handle(AiRetryRequested message, IServiceScopeFactory scopes, CancellationToken ct) =>
        ClaimedAsync(scopes, message.MailId, p => p.RetryAwaitingAiAsync(message.MailId, message.WaitingSince, ct), wait: false,
            // Endete der bisherige Bearbeiter mit dem Prozess, ginge die wartende Nachricht sonst verloren.
            busy: bus => bus.ScheduleAsync(message, MailClaims.Duration), ct);

    public static Task Handle(ReplyDraftRequested message, IServiceScopeFactory scopes, CancellationToken ct) =>
        RunAsync(scopes, message.MailId, p => p.RedraftAsync(message.MailId, ct), ct);

    public static Task Handle(ReplySendRequested message, IServiceScopeFactory scopes, CancellationToken ct) =>
        RunAsync(scopes, message.MailId, p => p.SendAsync(message.MailId, message.Automatic, ct), ct);

    public static Task Handle(MailTranslationRequested message, IServiceScopeFactory scopes, CancellationToken ct) =>
        RunAsync(scopes, message.MailId, p => p.TranslateAsync(message.MailId, ct), ct);

    public static Task Handle(ReplyRevisionRequested message, IServiceScopeFactory scopes, CancellationToken ct) =>
        RunAsync(scopes, message.MailId, p => p.ReviseAsync(message.MailId, message.Kind, message.Instruction, ct), ct);

    public static Task Handle(ReproposeRequested message, IServiceScopeFactory scopes, CancellationToken ct) =>
        RunAsync(scopes, message.MailId, p => p.ReproposeAsync(message.MailId, message.Hint, ct), ct);

    /// <summary>Rückweg aus der Fehlerablage (<see cref="MailIntakeFailurePolicy"/>): Die Antwort wird wieder Entwurf mit Hinweis.</summary>
    internal static Task ReturnUnsentReplyAsync(IServiceScopeFactory scopes, Guid mailId, string notice, CancellationToken ct) =>
        RunAsync(scopes, mailId, p => p.ReturnUnsentReplyAsync(mailId, notice, ct), ct);

    internal static Task AbandonRevisionAsync(IServiceScopeFactory scopes, Guid mailId, CancellationToken ct) =>
        RunAsync(scopes, mailId, p => p.AbandonRevisionAsync(mailId, ct), ct);

    private static async Task RunAsync(IServiceScopeFactory scopes, Guid mailId, Func<MailIntakeProcessor, Task> work, CancellationToken ct)
    {
        await using var scope = await ScopeForAsync(scopes, mailId, ct);
        await work(scope.ServiceProvider.GetRequiredService<MailIntakeProcessor>());
    }

    // Die Queue läuft je Knoten nacheinander, aber nicht jeder Weg führt über sie: Verarbeitet wird nur, was sich übernehmen lässt.
    private static async Task ClaimedAsync(
        IServiceScopeFactory scopes, Guid mailId, Func<MailIntakeProcessor, Task> work, bool wait, Func<IMessageBus, ValueTask>? busy, CancellationToken ct)
    {
        await using var scope = await ScopeForAsync(scopes, mailId, ct);
        var claims = scope.ServiceProvider.GetRequiredService<IMailClaims>();
        DateTimeOffset? until;
        while ((until = await claims.TryClaimAsync(mailId, ct)) is null)
        {
            if (wait && await claims.IsWaitingAsync(mailId, ct))
            {
                await Task.Delay(TimeSpan.FromSeconds(1), ct);
                continue;
            }

            if (busy is not null && await claims.IsClaimedAsync(mailId, ct))
            {
                await busy(scope.ServiceProvider.GetRequiredService<IMessageBus>());
            }

            return;
        }

        try
        {
            await work(scope.ServiceProvider.GetRequiredService<MailIntakeProcessor>());
        }
        finally
        {
            await claims.ReleaseAsync(mailId, until.Value);
        }
    }

    // Eigener Scope: der Prozessor und der BookingService sind interne Dienste, die Wolverine nicht selbst erzeugt.
    // Ohne HTTP-Anfrage kennt der Scope keinen Mandanten; es gilt der Mandant der Mail.
    private static async Task<AsyncServiceScope> ScopeForAsync(IServiceScopeFactory scopes, Guid mailId, CancellationToken ct)
    {
        var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        if (await TenantModel.TenantOfAsync(db.InboundMails.Where(m => m.Id == mailId), ct) is { } tenantId)
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(tenantId);
        }

        return scope;
    }
}

/// <summary>Speichert eingehende Mails genau einmal und stellt sie in die Queue. Gemeinsamer Weg für Postfach und Test-Postfach.</summary>
internal sealed class MailIngestion(
    AispaDbContext db, IMessageBus bus, TenantContext tenants, IOptions<MailIntakeOptions> options, TimeProvider time,
    IWhatsAppAccountRepository whatsAppAccounts, ISpaMailboxRepository mailboxes, CustomerMatcher matcher)
{
    private const string UniqueViolation = "23505";
    private const string SpamNote = "Vom Postfach-Anbieter als Spam markiert. Die Mail wurde nicht bearbeitet.";

    private const string FileOnlyNote = "Nur eine Datei ohne Text. Bitte beim Gast nachfragen.";

    private static readonly SubscriptionPlan[] IntakePlans = Plans.With(AppModule.BookingIntake);

    public async Task<Guid> IngestAsync(IncomingMail incoming, CancellationToken ct)
    {
        await UseTenantAsync(incoming, ct);

        // Gesucht wird in derselben Form, in der gespeichert wird.
        var messageId = Cut(incoming.MessageId, 500);
        var existing = await db.InboundMails.Where(m => m.MessageId == messageId).Select(m => new { m.Id, m.Status }).FirstOrDefaultAsync(ct);
        if (existing is not null)
        {
            // Kommt eine Mail wieder, die noch wartet, fehlt vielleicht ihr Auftrag (Abbruch zwischen Speichern und Einreihen).
            if (existing.Status == InboundMailStatus.Received)
            {
                await db.InboundMails.Where(m => m.Id == existing.Id)
                    .ExecuteUpdateAsync(u => u.SetProperty(m => m.QueuedAt, time.GetUtcNow()), ct);
                await EnqueueAsync(existing.Id, ct);
            }

            return existing.Id;
        }

        var mail = new InboundMail
        {
            MessageId = messageId,
            From = Cut(incoming.From.Trim(), 320),
            FromName = incoming.FromName is null ? null : Cut(incoming.FromName.Trim(), 200),
            To = Cut(incoming.To, 320),
            Subject = Cut(incoming.Subject, 1000),
            Body = incoming.Body,
            ReceivedAt = incoming.ReceivedAt,
            QueuedAt = time.GetUtcNow(),
            SenderVerified = incoming.SenderVerified,
            Automated = incoming.Automated,
            Channel = incoming.Channel,
            MailboxId = incoming.MailboxId,
            WhatsAppAccountId = incoming.WhatsAppAccountId,
            AttachmentCount = incoming.AttachmentCount,
            AttachmentNames = [.. incoming.AttachmentNames ?? []],
            ForwardedFrom = incoming.ForwardedFrom is null ? null : Cut(incoming.ForwardedFrom, 320),
            ReplyToAddress = incoming.ReplyToAddress is null ? null : Cut(incoming.ReplyToAddress, 320),
        };
        if (incoming.SpamFlagged)
        {
            // Ohne Auftrag an die Queue: keine KI, kein Entwurf, keine Eingangsbestätigung. „Zurückholen“ verarbeitet sie; die
            // Einstufung in Kind verhindert dabei, dass sie erneut aussortiert wird.
            (mail.Status, mail.Kind, mail.Note, mail.ProcessedAt) = (InboundMailStatus.SortedOut, InboundMailKind.Spam, SpamNote, time.GetUtcNow());
        }
        else if (incoming.FileOnly || incoming.ReviewNote is not null)
        {
            // Ohne Auftrag an die Queue: es gibt nichts zu lesen, oder es soll nicht gelesen werden. Den Standort setzt sonst die Verarbeitung.
            (mail.Status, mail.Note, mail.ProcessedAt) = (InboundMailStatus.NeedsReview, incoming.ReviewNote ?? FileOnlyNote, time.GetUtcNow());
            mail.LocationId = mail.MailboxId is { } mailboxId
                ? await mailboxes.LocationOfAsync(mailboxId, ct)
                : (await whatsAppAccounts.FindByNumberAsync(mail.To, ct))?.LocationId;
            // Die Rezeption antwortet selbst; dafür braucht sie Empfänger und Gast wie bei einer gelesenen Nachricht.
            mail.ReplyTo = MailIntakeProcessor.ClaimedAddress(mail) ?? mail.From;
            var match = await matcher.MatchAsync(MailIntakeProcessor.MatchRequest(mail), ct);
            (mail.CustomerId, mail.CustomerConfirmed) = (match.Certain?.Id, match.Certain is not null);
            mail.CustomerCandidates = match.Certain is null ? [.. match.Candidates] : [];
        }

        db.InboundMails.Add(mail);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: UniqueViolation })
        {
            // Gleichzeitig schon von einem anderen Abruf gespeichert.
            db.ChangeTracker.Clear();
            return await db.InboundMails.Where(m => m.MessageId == messageId).Select(m => m.Id).FirstAsync(ct);
        }

        if (mail.Status == InboundMailStatus.Received)
        {
            await EnqueueAsync(mail.Id, ct);
        }

        return mail.Id;
    }

    private async Task UseTenantAsync(IncomingMail incoming, CancellationToken ct)
    {
        if (tenants.TenantId is not null)
        {
            return;
        }

        // Ohne ?spa= im Webhook und ohne eigenes Postfach: das Spa, dem die angeschriebene Nummer oder Adresse gehört,
        // sonst das konfigurierte (oder das einzige).
        if (await IntakeRoutes.FindAsync(db, incoming.Channel, incoming.To, ct) is { } route)
        {
            tenants.Use(route.TenantId);
        }
        else
        {
            var single = await db.Tenants.Select(t => t.Id).Take(2).ToListAsync(ct);
            tenants.Use(options.Value.TenantId ?? (single.Count == 1 ? single[0]
                : throw new InvalidOperationException("MailIntake:TenantId fehlt: welchem Spa gehört das Postfach?")));
        }
    }

    // Ohne Terminannahme in der Abo-Stufe (ADR 0015) bleibt die Nachricht gespeichert, aber die KI bearbeitet sie nicht.
    private async Task EnqueueAsync(Guid mailId, CancellationToken ct)
    {
        if (await db.Tenants.AnyAsync(t => t.Id == tenants.TenantId && IntakePlans.Contains(t.Plan), ct))
        {
            await bus.PublishAsync(new InboundMailReceived(mailId));
        }
    }

    /// <summary>
    /// Eintrag zum Prüfen für eine Mail, die sich nicht übernehmen ließ: nur Kopfangaben, jede für sich bereinigt, ohne Verarbeitung.
    /// </summary>
    public async Task IngestSkippedAsync(IncomingMail incoming, CancellationToken ct)
    {
        await UseTenantAsync(incoming, ct);
        var messageId = Readable(incoming.MessageId, 500);
        if (await db.InboundMails.AnyAsync(m => m.MessageId == messageId, ct))
        {
            return;
        }

        var from = Readable(incoming.From, 320);
        db.InboundMails.Add(new InboundMail
        {
            MessageId = messageId,
            From = from.Length == 0 ? "unbekannt" : from,
            FromName = incoming.FromName is null ? null : Readable(incoming.FromName, 200),
            To = Readable(incoming.To, 320),
            Subject = Readable(incoming.Subject, 1000),
            Body = "",
            ReceivedAt = incoming.ReceivedAt,
            Channel = incoming.Channel,
            MailboxId = incoming.MailboxId,
            Status = InboundMailStatus.NeedsReview,
            Note = IncomingMail.UnreadableNote,
        });
        await db.SaveChangesAsync(ct);
    }

    private static string Cut(string value, int length) => value.Length <= length ? value : value[..length];

    // Ohne NUL und halbe Zeichenpaare: beides nimmt die Datenbank nicht an.
    private static string Readable(string? value, int length) =>
        string.Concat(Cut(value?.Trim() ?? "", length).EnumerateRunes().Where(r => r.Value != 0).Select(r => r.ToString()));
}

/// <summary>
/// Fragt regelmäßig das konfigurierte Postfach und die eigenen Postfächer der Spas ab (<c>MailIntake:PollSeconds</c>). Fehler
/// werden protokolliert bzw. beim Spa-Postfach vermerkt, der nächste Abruf versucht es wieder.
/// </summary>
internal sealed partial class MailboxPoller(
    IServiceScopeFactory scopes,
    IMailbox mailbox,
    SpaMailboxRegistry spaMailboxes,
    ISpaMailboxFactory factory,
    SpaMailboxSecrets secrets,
    TimeProvider time,
    IOptions<MailIntakeOptions> options,
    StartupState startup,
    ModuleSwitches modules,
    IStuckMailRecovery recovery,
    IOptions<ImapOptions> imap,
    IOptions<GraphOptions> graph,
    ILogger<MailboxPoller> log) : BackgroundService
{
    private const string TimeoutError = "Zeitüberschreitung beim Abruf. Server und Port prüfen.";
    private const string SendCheckTimeoutError = "Zeitüberschreitung bei der Prüfung des Versands. Server und Port prüfen.";
    private const string NoSenderCheckYet = "Wird mit der Testmail geprüft.";
    private const string NoSenderCheck = "Ihr Anbieter bestätigt Absender nicht.";
    private const string BeforeMailboxNote =
        "Die Mail kam vor dem Anlegen des Postfachs an. Sie wurde nicht bearbeitet und nicht bestätigt.";
    // Die Uhr des Mailservers darf etwas nachgehen.
    private static readonly TimeSpan ClockTolerance = TimeSpan.FromMinutes(1);
    private const int MaxAttempts = 5;
    private static readonly TimeSpan TestMailWait = TimeSpan.FromHours(1);

    // Fehlversuche je Mail und der Hinweis auf übersprungene Mails; beides darf ein Neustart vergessen.
    private readonly ConcurrentDictionary<(Guid?, string), int> _attempts = new();
    private readonly ConcurrentDictionary<Guid, string> _skipped = new();

    // Lesestand des Postfachs aus der Konfiguration; nach einem Neustart beginnt es wieder am Anfang der Rückschau.
    private DateTimeOffset? _readThrough;

    // Je Postfach: Abruf im Takt und „Jetzt prüfen“ nicht gleichzeitig, eine offene IMAP-Verbindung verträgt nur einen Aufrufer.
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _boxLocks = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(5, options.Value.PollSeconds)));
        while (await timer.WaitForNextTickAsync(stoppingToken) && await startup.WaitUntilReadyAsync(stoppingToken))
        {
            try
            {
                await PollOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                LogPollFailed(log, ex);
            }

            try
            {
                await PollSpaMailboxesAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                LogPollFailed(log, ex);
            }

            try
            {
                await recovery.RunAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                LogRecoveryFailed(log, ex);
            }
        }
    }

    public async Task PollOnceAsync(CancellationToken ct)
    {
        // Dieselbe Zeitgrenze wie je Spa-Postfach: ein Hänger hält deren Abruf sonst auf.
        using var timeout = new CancellationTokenSource(options.Value.MailboxTimeout, time);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
        try
        {
            var mails = await mailbox.FetchNewAsync(_readThrough, limit.Token);
            if (await ImportAsync(mails, mailbox, tenantId: null, limit.Token) is { Retried: 0 })
            {
                _readThrough = mailbox.ReadThrough;
            }
        }
        catch (Exception) when (timeout.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            // Mitten im Befehl abgebrochen: die Verbindung ist nicht mehr brauchbar.
            mailbox.Discard();
            throw;
        }
    }

    /// <summary>Ein Durchlauf über die eingeschalteten Postfächer aller Spas; jedes nacheinander, ein Fehler hält die anderen nicht auf.</summary>
    public async Task PollSpaMailboxesAsync(CancellationToken ct)
    {
        var boxes = await LoadSpaMailboxesAsync(null, null, ct);
        // Verbindungen, die gerade benutzt werden, bleiben offen.
        spaMailboxes.Retain([.. boxes.Select(b => b.Box.Id), .. _boxLocks.Where(l => l.Value.CurrentCount == 0).Select(l => l.Key)]);
        foreach (var (box, _) in boxes)
        {
            await PollLockedAsync(box.Id, verifySender: false, ct);
        }
    }

    /// <summary>„Jetzt prüfen“ für alle Postfächer eines Spas.</summary>
    public Task CheckSpaMailboxAsync(Guid tenantId, CancellationToken ct) => CheckSpaMailboxAsync(tenantId, null, ct);

    /// <summary>
    /// „Jetzt prüfen“: Postfach sofort abrufen und, wenn es selbst versendet, die Anmeldung zum Versand prüfen. Ein einzeln geprüftes
    /// ausgeschaltetes Postfach wird nicht abgerufen; gesucht wird nur seine Testmail.
    /// </summary>
    public async Task CheckSpaMailboxAsync(Guid tenantId, Guid? mailboxId, CancellationToken ct)
    {
        foreach (var (box, _) in await LoadSpaMailboxesAsync(tenantId, mailboxId, ct, includeDisabled: mailboxId is not null))
        {
            await PollLockedAsync(box.Id, verifySender: true, ct);
        }
    }

    private async Task PollLockedAsync(Guid mailboxId, bool verifySender, CancellationToken ct)
    {
        var gate = _boxLocks.GetOrAdd(mailboxId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        var disabled = false;
        try
        {
            // Erst unter der Sperre laden: beim Warten kann sich das Postfach geändert haben.
            foreach (var (box, tenantId) in await LoadSpaMailboxesAsync(null, mailboxId, ct, includeDisabled: verifySender))
            {
                disabled = !box.Enabled;
                await PollSpaMailboxAsync(box, tenantId, verifySender, ct);
            }
        }
        finally
        {
            // Ohne Takt (Hosting:Role=Api) räumt Retain nie auf; die Verbindung hielte die Zugangsdaten sonst bis zum Neustart.
            // Seit T-048 läuft „Jetzt prüfen“ dort nur noch für eine Nachricht, die beim Wechsel von All auf Api in der lokalen Queue lag.
            if (!modules.RunsBackgroundServices || disabled)
            {
                spaMailboxes.Close(mailboxId);
            }

            gate.Release();
        }
    }

    /// <summary>Eingeschaltete (auf Wunsch alle) Postfächer der Spas, deren Abo-Stufe die Terminannahme enthält (ADR 0015).</summary>
    private async Task<List<(SpaMailbox Box, Guid TenantId)>> LoadSpaMailboxesAsync(Guid? tenantId, Guid? mailboxId, CancellationToken ct,
        bool includeDisabled = false)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var plans = Plans.With(AppModule.BookingIntake);
        // Ausgeschaltete mit offener Testmail sucht auch der Takt ab, sonst bliebe sie unbemerkt.
        var testSince = time.GetUtcNow() - TestMailWait;
        var found = await db.SpaMailboxes.IgnoreQueryFilters().AsNoTracking()
            .Where(b => (includeDisabled || b.Enabled || (b.TestMailSentAt > testSince && b.TestMailReceivedAt == null))
                && (tenantId == null || EF.Property<Guid>(b, TenantModel.Property) == tenantId))
            .Where(b => mailboxId == null || b.Id == mailboxId)
            // Die Postfächer eines gesperrten Spas ruhen (ADR 0039); die Mails bleiben bis zum Entsperren ungelesen liegen.
            .Where(b => db.Tenants.Any(t => t.Id == EF.Property<Guid>(b, TenantModel.Property) && t.LockedAt == null && plans.Contains(t.Plan)))
            .OrderBy(b => EF.Property<Guid>(b, TenantModel.Property)).ThenBy(b => b.Name)
            .Select(b => new { Box = b, TenantId = EF.Property<Guid>(b, TenantModel.Property) })
            .ToListAsync(ct);
        return [.. found.Select(b => (b.Box, b.TenantId))];
    }

    /// <param name="check">„Jetzt prüfen“: zusätzlich Ordner und Versand prüfen und das Ergebnis je Schritt vermerken.</param>
    private async Task PollSpaMailboxAsync(SpaMailbox box, Guid tenantId, bool check, CancellationToken ct)
    {
        string? error = null;
        string? sendError = null;
        var sendChecked = false;
        var receiveFailed = false;
        var warning = box.Warning;
        var readThrough = box.ReadThrough;
        var authServerId = box.AuthServerId;
        var testReceived = box.TestMailReceivedAt is not null;
        MailboxCheckStep? failed = null;
        // Nur für das Prüfergebnis: Der Abruf im Takt sieht diesen Fehler nicht und nähme ihn gleich wieder zurück.
        string? checkError = null;
        DateTimeOffset? newest = null;
        using var timeout = new CancellationTokenSource(options.Value.MailboxTimeout, time);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
        try
        {
            var secret = box.ProtectedSecret is null ? null : secrets.Unprotect(tenantId, box.Id, box.ProtectedSecret);
            var settings = SpaMailboxSettings.Of(box, secret);
            var source = spaMailboxes.Get(settings, box.UpdatedAt);
            var found = box.Enabled
                ? await source.FetchNewAsync(box.ReadThrough, limit.Token)
                : await source.FindTestMailAsync(box.TestMailId ?? Guid.Empty, limit.Token) is { TestId: { } id } test && id == box.TestMailId
                    ? [test]
                    : [];
            var from = box.CreatedAt() - ClockTolerance;
            var imported = await ImportAsync([.. found.Select(m => m with
            {
                MailboxId = box.Id,
                ReviewNote = m.ReviewNote ?? (m.ReceivedAt < from ? BeforeMailboxNote : null),
            })], source, tenantId, limit.Token);
            (newest, testReceived) = (imported.Newest, testReceived || imported.TestConfirmed);
            authServerId = imported.AuthServerId ?? authServerId;
            warning = WarningFor(box.Id, imported, source.Warning);
            // Eine Mail, die der nächste Abruf erneut versucht, muss er auch wieder lesen.
            if (box.Enabled && imported.Retried == 0)
            {
                readThrough = source.ReadThrough;
            }

            if (check)
            {
                try
                {
                    await source.VerifyAsync(limit.Token);
                }
                catch (Exception ex) when (!ct.IsCancellationRequested && !timeout.IsCancellationRequested)
                {
                    var (step, message) = MailboxErrors.Describe(ex);
                    (failed, checkError) = (step, Short(message));
                    LogSpaMailboxFailed(log, ex, box.Id);
                }
            }

            if (check && failed is null && SpaMailSender.SendsItself(box))
            {
                sendChecked = true;
                try
                {
                    await factory.VerifySenderAsync(settings, limit.Token);
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    sendError = timeout.IsCancellationRequested ? SendCheckTimeoutError : Short(MailboxErrors.DescribeSend(ex));
                    LogSpaMailboxFailed(log, ex, box.Id);
                }
            }
        }
        catch (Exception ex) when (timeout.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            // Mitten im Befehl abgebrochen: die Verbindung ist nicht mehr brauchbar.
            spaMailboxes.Close(box.Id);
            (failed, error, receiveFailed) = (MailboxCheckStep.Server, TimeoutError, true);
            LogSpaMailboxFailed(log, ex, box.Id);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // Falsches Passwort, Server weg, Schlüssel verloren: beim Spa sichtbar machen statt nur im Log.
            var (step, message) = MailboxErrors.Describe(ex);
            (failed, error, receiveFailed) = (step, Short(message), true);
            LogSpaMailboxFailed(log, ex, box.Id);
        }

        await using var status = scopes.CreateAsyncScope();
        var now = time.GetUtcNow();
        var trusted = box.Kind == MailboxKind.Graph ? graph.Value.TrustedAuthServers : imap.Value.TrustedAuthServers;
        var senderProblem = authServerId is not null || trusted.Length > 0 ? null : testReceived ? NoSenderCheck : NoSenderCheckYet;
        var result = check ? CheckResult(now, failed, checkError ?? error, sendError, SpaMailSender.SendsItself(box), senderProblem) : null;
        var lastMail = newest > box.LastMailAt || box.LastMailAt is null ? newest : box.LastMailAt;
        await status.ServiceProvider.GetRequiredService<AispaDbContext>().SpaMailboxes.IgnoreQueryFilters()
            .Where(b => b.Id == box.Id)
            .ExecuteUpdateAsync(u =>
            {
                u.SetProperty(b => b.LastCheckedAt, now).SetProperty(b => b.LastError, error).SetProperty(b => b.LastMailAt, lastMail)
                    .SetProperty(b => b.ConsecutiveFailures, b => receiveFailed ? b.ConsecutiveFailures + 1 : 0)
                    .SetProperty(b => b.SignInRejected, receiveFailed && failed == MailboxCheckStep.SignIn)
                    .SetProperty(b => b.Warning, warning);
                if (!receiveFailed && box.Enabled)
                {
                    u.SetProperty(b => b.LastSuccessAt, now);
                }

                // Ohne Prüfung des Versands bleibt stehen, was der letzte Versand vermerkt hat.
                if (sendChecked)
                {
                    u.SetProperty(b => b.LastSendError, sendError)
                        .SetProperty(b => b.SendFailures, b => sendError == null ? 0 : b.SendFailures + 1);
                }

                if (result is not null)
                {
                    u.SetProperty(b => b.LastCheck, result);
                }
                else if (testReceived && box.LastCheck is { } last && last.Steps.Any(s => s.Result == MailboxStepResult.Open))
                {
                    // Die Testmail kam im Takt an: der offene Schritt wird abgeschlossen, ohne neu zu prüfen.
                    var closed = last with { Steps = [.. last.Steps.Select(s => s.Result == MailboxStepResult.Open ? SenderStep(senderProblem) : s)] };
                    u.SetProperty(b => b.LastCheck, closed);
                }
            }, CancellationToken.None);
        if (readThrough != box.ReadThrough)
        {
            status.ServiceProvider.GetRequiredService<TenantContext>().Use(tenantId);
            await status.ServiceProvider.GetRequiredService<ISpaMailboxRepository>()
                .SetReadThroughAsync(box.Id, box.UpdatedAt, readThrough, CancellationToken.None);
        }
    }

    // Nach dem ersten Fehlschlag wird nichts mehr geprüft.
    private static MailboxCheckDto CheckResult(DateTimeOffset at, MailboxCheckStep? failed, string? error, string? sendError, bool sends,
        string? senderProblem)
    {
        if (sendError is not null)
        {
            (failed, error) = (MailboxCheckStep.Send, sendError);
        }

        var sender = failed is not null ? new MailboxStepDto(MailboxCheckStep.SenderCheck, MailboxStepResult.Skipped) : SenderStep(senderProblem);
        return new MailboxCheckDto(at, [.. Enum.GetValues<MailboxCheckStep>().Where(step => step != MailboxCheckStep.SenderCheck).Select(step =>
            step == failed ? new MailboxStepDto(step, MailboxStepResult.Failed, error)
            : step > failed || (step == MailboxCheckStep.Send && !sends) ? new MailboxStepDto(step, MailboxStepResult.Skipped)
            : new MailboxStepDto(step, MailboxStepResult.Ok)), sender]);
    }

    // Vor der ersten Testmail ist die Absenderprüfung offen, kein Fehler.
    private static MailboxStepDto SenderStep(string? problem) => new(MailboxCheckStep.SenderCheck,
        problem switch
        {
            null => MailboxStepResult.Ok,
            NoSenderCheckYet => MailboxStepResult.Open,
            _ => MailboxStepResult.Failed,
        }, problem);

    private string? WarningFor(Guid mailboxId, Import imported, string? sourceWarning)
    {
        if (imported.Skipped > 0)
        {
            _skipped[mailboxId] = imported.Skipped == 1
                ? "1 Mail wurde nach fünf Versuchen übersprungen."
                : $"{imported.Skipped} Mails wurden nach fünf Versuchen übersprungen.";
        }
        else if (imported.Newest is not null)
        {
            _skipped.TryRemove(mailboxId, out _);
        }

        var retried = imported.Retried switch
        {
            0 => null,
            1 => "1 Mail konnte nicht übernommen werden. Sie wird beim nächsten Abruf erneut versucht.",
            var n => $"{n} Mails konnten nicht übernommen werden. Sie werden beim nächsten Abruf erneut versucht.",
        };
        var text = string.Join(' ', new[] { retried, _skipped.GetValueOrDefault(mailboxId), sourceWarning }.OfType<string>());
        return text.Length == 0 ? null : Short(text);
    }

    private sealed record Import(DateTimeOffset? Newest, int Retried, int Skipped, bool TestConfirmed, string? AuthServerId);

    /// <summary>
    /// Speichert jede Mail für sich, damit eine fehlerhafte die übrigen nicht aufhält. Lässt sich eine Mail wegen ihres Inhalts nie
    /// speichern, oder scheitert sie <see cref="MaxAttempts"/>-mal, gilt sie im Postfach als verarbeitet. Fehler der Datenbank oder
    /// des Netzes zählen nicht: dann kommt die Mail beim nächsten Abruf wieder. Die eigene Testmail wird nicht übernommen.
    /// </summary>
    private async Task<Import> ImportAsync(IReadOnlyList<IncomingMail> mails, IMailbox source, Guid? tenantId, CancellationToken ct)
    {
        DateTimeOffset? newest = null;
        var (retried, skipped, testConfirmed) = (0, 0, false);
        string? authServerId = null;
        foreach (var mail in mails)
        {
            var key = (mail.MailboxId, mail.MessageId);
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                if (tenantId is { } id)
                {
                    scope.ServiceProvider.GetRequiredService<TenantContext>().Use(id);
                }

                var test = mail is { TestId: { } testId, MailboxId: { } boxId }
                    ? await scope.ServiceProvider.GetRequiredService<ISpaMailboxRepository>()
                        .ConfirmTestMailAsync(boxId, testId, time.GetUtcNow(), mail.AuthServerId, ct)
                    : default;
                if (test.Confirmed)
                {
                    (testConfirmed, authServerId) = (true, test.Learned ?? authServerId);
                }
                // Eine fremde oder alte Testmail ist trotzdem keine Anfrage.
                else if (!mail.IsTestMail && mail.TestId is null)
                {
                    await scope.ServiceProvider.GetRequiredService<MailIngestion>().IngestAsync(mail, ct);
                    newest = newest > mail.ReceivedAt ? newest : mail.ReceivedAt;
                }

                _attempts.TryRemove(key, out _);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                LogMailFailed(log, ex, mail.MessageId);
                var giveUp = IsUnstorable(ex) || (!IsTransient(ex) && _attempts.AddOrUpdate(key, 1, (_, n) => n + 1) >= MaxAttempts);
                if (!giveUp)
                {
                    retried++;
                    continue;
                }

                // Erst mit dem Eintrag im Posteingang gilt die Mail als erledigt, sonst wäre sie unbemerkt weg.
                if (!await TryNoteSkippedAsync(mail, tenantId, ct))
                {
                    retried++;
                    continue;
                }

                _attempts.TryRemove(key, out _);
                skipped++;
                LogMailSkipped(log, ex, mail.MessageId);
            }

            try
            {
                await source.MarkProcessedAsync(mail.MessageId, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                LogMailFailed(log, ex, mail.MessageId);
            }
        }

        return new Import(newest, retried, skipped, testConfirmed, authServerId);
    }

    private async Task<bool> TryNoteSkippedAsync(IncomingMail mail, Guid? tenantId, CancellationToken ct)
    {
        try
        {
            // Eigener Scope: der gescheiterte Versuch hängt noch im Änderungsspeicher des ersten.
            await using var scope = scopes.CreateAsyncScope();
            if (tenantId is { } id)
            {
                scope.ServiceProvider.GetRequiredService<TenantContext>().Use(id);
            }

            await scope.ServiceProvider.GetRequiredService<MailIngestion>().IngestSkippedAsync(mail, ct);
            return true;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            LogMailFailed(log, ex, mail.MessageId);
            return false;
        }
    }

    // Vorübergehend sind nur Netz, Zeitüberschreitung und Datenbank; SqlState 22 (Daten) und 23 (Regeln der Tabelle) liegen an der Mail.
    internal static bool IsTransient(Exception ex)
    {
        for (var e = ex; e is not null; e = e.InnerException)
        {
            if (e is PostgresException { SqlState: ['2', '2' or '3', ..] })
            {
                return false;
            }
        }

        for (var e = ex; e is not null; e = e.InnerException)
        {
            if (e is global::System.Data.Common.DbException or TimeoutException or IOException or OperationCanceledException
                or global::System.Net.Sockets.SocketException or HttpRequestException)
            {
                return true;
            }
        }

        return false;
    }

    // SqlState-Klasse 22 (Datenfehler, z. B. ungültige Zeichen) bzw. nicht kodierbarer Text: Ein neuer Versuch ändert daran nichts.
    private static bool IsUnstorable(Exception? ex)
    {
        for (; ex is not null; ex = ex.InnerException)
        {
            if (ex is PostgresException { SqlState: ['2', '2', ..] } or EncoderFallbackException)
            {
                return true;
            }
        }

        return false;
    }

    private static string Short(string message) => message.Length > 500 ? message[..500] : message;

    public override void Dispose()
    {
        foreach (var gate in _boxLocks.Values)
        {
            gate.Dispose();
        }

        base.Dispose();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Postfach konnte nicht abgerufen werden.")]
    private static partial void LogPollFailed(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Mail {MessageId} aus dem Postfach konnte nicht übernommen werden.")]
    private static partial void LogMailFailed(ILogger logger, Exception ex, string messageId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Mail {MessageId} ließ sich nicht übernehmen und wurde übersprungen.")]
    private static partial void LogMailSkipped(ILogger logger, Exception ex, string messageId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Liegen gebliebene Mails konnten nicht nachgeholt werden.")]
    private static partial void LogRecoveryFailed(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Postfach {MailboxId} eines Spas konnte nicht abgerufen werden.")]
    private static partial void LogSpaMailboxFailed(ILogger logger, Exception ex, Guid mailboxId);
}
