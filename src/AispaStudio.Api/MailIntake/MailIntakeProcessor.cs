using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AispaStudio.Api.Data;
using AispaStudio.Api.Mail;
using AispaStudio.Api.MailIntake.Assistant;
using AispaStudio.Api.MailIntake.Channels;
using AispaStudio.Api.Online;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.Sync;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Wolverine;

namespace AispaStudio.Api.MailIntake;

/// <summary>Einstellungen der Terminannahme (Abschnitt <c>MailIntake</c>).</summary>
public sealed class MailIntakeOptions
{
    /// <summary>Zeitgrenze für Abruf und Übernahme je Spa-Postfach.</summary>
    public TimeSpan MailboxTimeout { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>Spa (Mandant), dem das konfigurierte Postfach gehört. Leer: das einzige Spa, solange es nur eines gibt.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Ist die Wunschzeit genau angegeben und frei, wird der Termin gleich eingetragen; sonst nur vorgeschlagen.</summary>
    public bool AutoBook { get; set; }

    /// <summary>So lange darf der Abruf eines Spa-Postfachs scheitern, bevor die Maske und eine Meldung das zeigen.</summary>
    public TimeSpan MailboxFailureGrace { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>Antworten ohne Prüfung durch die Rezeption senden. Aus, bis das Team den Antworten vertraut.</summary>
    public bool AutoSend { get; set; }

    public int PollSeconds { get; set; } = 30;

    /// <summary>Abstand, in dem eine Nachricht, die auf die KI wartet, erneut versucht wird.</summary>
    public int AiRetrySeconds { get; set; } = 300;

    /// <summary>So lange ab dem ersten Fehlversuch wird auf die KI gewartet; danach prüft die Rezeption selbst.</summary>
    public int AiGiveUpHours { get; set; } = 48;

    /// <summary>Grußformel, wenn sich der Name des Spas nicht findet.</summary>
    public string SpaName { get; set; } = "Ihr Spa-Team";

    public int MaxProposals { get; set; } = 3;

    /// <summary>So viele Tage ab dem Wunschtermin wird nach Alternativen gesucht.</summary>
    public int SearchDays { get; set; } = 14;

    /// <summary>Frühester Termin, den die Terminannahme vergibt, gerechnet ab Eingang der Mail.</summary>
    public int MinLeadMinutes { get; set; } = 60;
}

/// <summary>
/// Verarbeitet eingegangene Mails: versteht sie mit der KI, sucht freie Zeiten im Kalender, trägt ein oder schlägt vor
/// und entwirft die Antwort. Welche Absender Buchungsplattformen sind, bestimmen die Absender-Regeln des Spas (ADR 0062); Treatwell-Buchungen werden
/// und anderer Portale gelesen (<see cref="IPlatformMailReader"/>) und sofort als Termin eingetragen.
/// Läuft in der Queue (<see cref="MailIntakeHandler"/>), nie im HTTP-Aufruf.
/// </summary>
internal sealed partial class MailIntakeProcessor(
    AispaDbContext db,
    BookingService booking,
    ICancellationDepositQuery deposits,
    CustomerMatcher matcher,
    SenderRuleStore senderRules,
    IPlatformMailReader reader,
    IBookingAssistant assistant,
    IQuestionAnswerer answerer,
    IMessageTranslator translator,
    IReplyReviser reviser,
    SpaFacts facts,
    SpaMailSender sender,
    ISpaMailboxRepository mailboxes,
    ITextMessageSender texts,
    IWhatsAppAccountRepository whatsAppAccounts,
    IMessageBus bus,
    TenantContext tenants,
    TemplateBookingAssistant templates,
    IOptions<MailIntakeOptions> options,
    TimeProvider time,
    IHostEnvironment env,
    ILogger<MailIntakeProcessor> log,
    IAiJson? ai = null)
{
    private const string UniqueViolation = "23505";
    private static readonly TimeSpan Step = TimeSpan.FromMinutes(15);

    private MailIntakeOptions Options => options.Value;

    /// <summary>Die Nachricht wurde als Anfrage eingestuft und darf eine Eingangsbestätigung bekommen.</summary>
    private bool _acknowledge;
    private bool _acceptedByGuest;

    /// <summary>Höchstens eine Eingangsbestätigung je Absender in diesem Zeitraum.</summary>
    private static readonly TimeSpan AcknowledgementPause = TimeSpan.FromHours(24);

    private static readonly TimeSpan ReplyWindow = TimeSpan.FromHours(24);

    public Task ProcessAsync(Guid mailId, CancellationToken ct) => ProcessAsync(mailId, waitingSince: null, ct);

    /// <param name="waitingSince">Seit wann die Nachricht auf die KI wartet; null beim ersten Versuch.</param>
    private async Task ProcessAsync(Guid mailId, DateTimeOffset? waitingSince, CancellationToken ct)
    {
        var mail = await db.InboundMails.FirstOrDefaultAsync(m => m.Id == mailId, ct);
        if (mail is null || mail.Status != InboundMailStatus.Received)
        {
            return;
        }

        // Was die Terminannahme bucht, verschiebt oder storniert, steht im Verlauf mit dem Kanal der Nachricht (ADR 0082).
        using var actor = ChangeActor.Use(ChangeChannelOf(mail.Channel));
        try
        {
            // Absender-Regeln gelten für Mails; SMS, WhatsApp und Anrufe haben keinen Absender, den eine Plattform nutzt.
            var rule = mail.Channel == BookingChannel.Email || IsPlatform(mail.Channel) ? await senderRules.FindAsync(mail.From, ct) : null;
            // Ohne Regel bleibt das Muster stehen: unter ihm ist die Buchung eines Portals gemerkt.
            mail.SenderRulePattern = rule?.Pattern ?? (mail.Channel == BookingChannel.Platform ? mail.SenderRulePattern : null);
            mail.SenderRuleId = rule?.Id ?? (mail.Channel == BookingChannel.Platform ? mail.SenderRuleId : null);
            mail.HeldAsPortal = false;
            if (rule is { Handling: SenderHandling.Ignore })
            {
                mail.Status = InboundMailStatus.Ignored;
                mail.Note = $"Absender-Regel „{rule.Pattern}“: ignorieren. Die Mail bleibt sichtbar, wird aber nicht von der KI bearbeitet; es gibt keinen Antwortentwurf.";
            }
            else if (IsPlatform(mail.Channel) || rule is not null || IsTreatwellSender(mail))
            {
                // Auch bei erneuter Verarbeitung (Wiederholen, Zuordnung des Kunden): der Kanal ist dann schon gesetzt.
                if (!IsPlatform(mail.Channel))
                {
                    mail.Channel = rule is null or { Platform: SenderPlatform.Treatwell } ? BookingChannel.Treatwell : BookingChannel.Platform;
                }

                // Der Kanal stand beim Start noch auf Mail: Termine von Portalen stehen im Verlauf als Treatwell bzw. Portal.
                using var portalActor = ChangeActor.Use(ChangeChannelOf(mail.Channel));
                await ProcessPlatformAsync(mail, rule, ct);
            }
            else if (await IsUnknownPortalAsync(mail, ct))
            {
                HoldUnknownPortal(mail);
            }
            else
            {
                await ProcessRequestAsync(mail, ct);
            }

            mail.ProcessedAt = time.GetUtcNow();
            // Stempel vor dem Speichern, Versand danach: so geht die Bestätigung auch bei erneuter Verarbeitung höchstens einmal hinaus.
            var acknowledge = await MayAcknowledgeAsync(mail, ct);
            if (acknowledge)
            {
                mail.AcknowledgedAt = time.GetUtcNow();
            }

            await SaveMailAsync(mail, ct);
            if (acknowledge)
            {
                await AcknowledgeAsync(mail, ct);
            }

            if (mail.Status == InboundMailStatus.AwaitingAi)
            {
                await bus.ScheduleAsync(new AiRetryRequested(mail.Id, waitingSince ?? time.GetUtcNow()), TimeSpan.FromSeconds(Options.AiRetrySeconds));
                return;
            }

            await QueueTranslationAsync(mail, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "Mail {MailId} konnte nicht verarbeitet werden.", mailId);
            db.ChangeTracker.Clear();
            await db.InboundMails.Where(m => m.Id == mailId).ExecuteUpdateAsync(s => s
                .SetProperty(m => m.Status, InboundMailStatus.Failed)
                .SetProperty(m => m.Note, Truncate($"Verarbeitung fehlgeschlagen: {ex.Message}", 2000))
                .SetProperty(m => m.ProcessedAt, time.GetUtcNow()), ct);
            return;
        }

        if (SendsByItself(mail))
        {
            await QueueSendAsync(mail, automatic: true, ct);
        }
    }

    /// <summary>Die Antwort geht ohne die Rezeption hinaus (<see cref="MailIntakeOptions.AutoSend"/>).</summary>
    private bool SendsByItself(InboundMail mail) =>
        Options.AutoSend && !_acceptedByGuest && mail.SenderVerified && mail.ReplyToAddress is null && !mail.Automated && mail.ReplyStatus == ReplyStatus.Draft
        && mail.Status is InboundMailStatus.Booked or InboundMailStatus.Proposed;

    /// <summary>Nicht, wenn schon gebucht ist („noch nichts gebucht“ wäre falsch), die Antwort ohnehin gleich von selbst hinausgeht,
    /// die Nachricht alt ist (erster Abruf eines Postfachs), der Versandweg fehlt oder der Absender in den letzten 24 Stunden schon eine Bestätigung bekam.</summary>
    private async Task<bool> MayAcknowledgeAsync(InboundMail mail, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        if (!_acknowledge || mail.AcknowledgedAt is not null || mail.Status == InboundMailStatus.Booked || SendsByItself(mail)
            || now - mail.ReceivedAt > TimeSpan.FromHours(Options.AiGiveUpHours))
        {
            return false;
        }

        // Wie beim Senden der Antwort: Ohne Versandweg ginge nichts hinaus, der Stempel sperrte aber 24 Stunden lang jede weitere Bestätigung.
        if (!env.IsDevelopment() && !await sender.CanDeliverAsync(ct))
        {
            return false;
        }

        var from = LikeLiteral(mail.From);
        var since = now - AcknowledgementPause;
        return !await db.InboundMails.AnyAsync(m => EF.Functions.ILike(m.From, from) && m.AcknowledgedAt >= since, ct);
    }

    private async Task<string> SpaNameAsync(CancellationToken ct) => await mailboxes.SpaNameAsync(ct) ?? Options.SpaName;

    private async Task AcknowledgeAsync(InboundMail mail, CancellationToken ct)
    {
        var language = mail.Language ?? "de";
        await bus.PublishGuestMailAsync(tenants, new OutgoingMail(
            mail.From,
            $"Re: {BareSubject(mail.Subject)}",
            $"{ReplyLanguages.Acknowledgement(language, await SpaNameAsync(ct))}\n\n-- \n{ReplyLanguages.Disclosure(language)}",
            InReplyTo: mail.MessageId,
            AutoReply: true), mail.MailboxId);
    }

    /// <summary>Nur an ein Postfach, hinter dem ein Mensch sitzt: bestätigter Absender per Mail, keine Plattform, nichts Automatisches.</summary>
    private static bool IsPersonsMail(InboundMail mail) =>
        mail is { Channel: BookingChannel.Email, SenderVerified: true, Automated: false, SenderRulePattern: null, ReplyToAddress: null }
        && mail.From.Split('@') is [{ Length: > 0 } local, { Length: > 0 }]
        && local.ToUpperInvariant() is not ("NOREPLY" or "NO-REPLY" or "DONOTREPLY" or "MAILER-DAEMON" or "POSTMASTER");

    private static string LikeLiteral(string text) => text.Trim()
        .Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("%", "\\%", StringComparison.Ordinal)
        .Replace("_", "\\_", StringComparison.Ordinal);

    /// <summary>
    /// Zweiter Weg für wartende Nachrichten (die Queue stellt nichts zurück, <see cref="MailIntakeFailurePolicy"/>): geplant erneut
    /// verarbeiten. Gibt es für das Spa keine KI mehr oder dauert der Ausfall zu lange, prüft die Rezeption.
    /// </summary>
    public async Task RetryAwaitingAiAsync(Guid mailId, DateTimeOffset? waitingSince, CancellationToken ct)
    {
        // „Eingegangen“: Der Prozess endete mitten im letzten Versuch, die Queue stellt den Auftrag noch einmal zu.
        var mail = await db.InboundMails.FirstOrDefaultAsync(m => m.Id == mailId, ct);
        if (mail is not { Status: InboundMailStatus.AwaitingAi or InboundMailStatus.Received })
        {
            return;
        }

        // Jeder erfolglose Versuch plant seinen Nachfolger. Kommt ein zweiter dazu (Nachholen, „Wiederholen“), endet hier die Kette,
        // deren Versuch zu früh kommt: so bleibt eine. „Wiederholen“ selbst geht über „Eingegangen“ und wird nie ausgelassen.
        if (mail.Status == InboundMailStatus.AwaitingAi && mail.ProcessedAt > time.GetUtcNow() - TimeSpan.FromSeconds(0.75 * Options.AiRetrySeconds))
        {
            return;
        }

        var since = waitingSince ?? mail.ReceivedAt;
        if (mail.Status == InboundMailStatus.AwaitingAi && (ai is null || time.GetUtcNow() - since > TimeSpan.FromHours(Options.AiGiveUpHours)))
        {
            mail.Status = InboundMailStatus.NeedsReview;
            mail.Note = NoAiNote;
            await SaveMailAsync(mail, ct);
            return;
        }

        // Nicht vorab speichern: Endet der Prozess, wartet die Nachricht weiter und hängt nicht in „Eingegangen“.
        mail.Status = InboundMailStatus.Received;
        mail.Note = null;
        await ProcessAsync(mailId, since, ct);
    }

    internal const string NoAiNote = "Ohne KI nicht gelesen. Bitte selbst prüfen.";
    private const string UnreadableNote = "Die KI konnte die Nachricht nicht auswerten. Bitte selbst prüfen.";
    private const string AwaitingAiNote = "Die KI ist gerade nicht erreichbar oder am Limit. Die Nachricht wird von selbst nachverarbeitet.";

    /// <summary>
    /// Die Rezeption hat den Kunden bestätigt: Hinweis zu Absage oder Verschiebung mit dem nächsten Termin des Kunden, Vorschläge
    /// freigeben (aus „Wer ist das?“ wird „Vorschlag“) und „Nicht mehr buchen“ beachten. Bis hierhin hat die Nachricht nichts aus der
    /// Kundenkarte erfahren.
    /// </summary>
    public async Task ApplyCustomerAsync(InboundMail mail, CancellationToken ct)
    {
        var customer = mail is { CustomerConfirmed: true, CustomerId: { } id }
            ? await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id && c.DeletedAt == null, ct)
            : null;
        if (customer is not null)
        {
            mail.Note = WithoutWhoIsThis(mail.Note);
            if (mail.Kind is InboundMailKind.Cancellation or InboundMailKind.Reschedule)
            {
                mail.AppointmentId = null;
                // Bei einer Absage ist der gemerkte Tag der genannte; bei einer Verschiebung kann er der Wunschtag sein.
                mail.Note = await ForwardNoteAsync(mail, customer, mail.Kind == InboundMailKind.Cancellation ? mail.RequestedOn : null, ct);
                if (mail.Kind == InboundMailKind.Reschedule)
                {
                    // Die Wunschzeiten der Nachricht sind hier nicht mehr bekannt: gesucht wird um die gewohnte Uhrzeit.
                    await ProposeMoveAsync(mail, [], time.GetUtcNow(), ct);
                }
            }
            else if (mail is { Kind: InboundMailKind.BookingRequest, AppointmentId: null })
            {
                if ((await CustomerRules.LoadAsync(db, customer.Id, ct)).DoNotBook)
                {
                    mail.Status = InboundMailStatus.NeedsReview;
                    mail.Note = DoNotBookNote;
                    mail.Proposals = [];
                    await DraftAsync(mail, ReplyCase.Forwarded, await GuestNameAsync(mail, customer, ct), null, null, null, [], [], ct);
                }
                else if (mail is { Status: InboundMailStatus.NeedsReview, Proposals.Count: > 0 })
                {
                    mail.Status = InboundMailStatus.Proposed;
                }
            }
        }

        await SaveMailAsync(mail, ct);
    }

    /// <summary>
    /// Zuordnung gelöst: der Kunde ist ausgeschlossen, die Kandidaten werden ohne ihn neu gesucht, und die Nachricht wartet wieder auf eine
    /// Entscheidung der Rezeption.
    /// </summary>
    public async Task ReleaseCustomerAsync(InboundMail mail, CancellationToken ct)
    {
        var released = mail.CustomerId;
        mail.CustomerId = null;
        mail.CustomerConfirmed = false;
        var match = await matcher.MatchAsync(MatchRequest(mail) with { ExcludeCustomerId = released }, ct);
        mail.CustomerCandidates = match.Certain is null ? [.. match.Candidates] : [.. match.Everyone];
        if (mail.Kind is InboundMailKind.Cancellation or InboundMailKind.Reschedule)
        {
            mail.AppointmentId = null;
            mail.Proposals = [];
            mail.Note = await ForwardNoteAsync(mail, null, null, ct);
        }
        else if (mail is { Kind: InboundMailKind.BookingRequest, AppointmentId: null } && mail.CustomerCandidates.Count > 0)
        {
            mail.Status = InboundMailStatus.NeedsReview;
            mail.Note = Lines([.. new[] { SeveralNote, AlreadyBookedNote }.Where(n => mail.Note?.Contains(n, StringComparison.Ordinal) == true), WhoIsThisNote]);
        }

        await SaveMailAsync(mail, ct);
    }

    /// <summary>Hinweise untereinander; „Wer ist das?“ steht zuletzt, weil die App einen damit beginnenden Hinweis neben den Kandidaten ausblendet.</summary>
    private static string? Lines(params string?[] notes) => string.Join('\n', notes.OfType<string>()) is { Length: > 0 } text ? text : null;

    private static string? WithoutWhoIsThis(string? note) =>
        note?.Replace($" {WhoIsThisNote}", "", StringComparison.Ordinal).Replace(WhoIsThisNote, "", StringComparison.Ordinal).Trim() is { Length: > 0 } rest ? rest : null;

    internal const string DoNotBookNote = "Beim Gast ist „Nicht mehr buchen“ gesetzt. Die Terminannahme bucht nicht und schlägt nichts vor; bitte selbst entscheiden.";

    internal const string SeveralNote = "Die Anfrage nennt mehrere Personen oder Behandlungen. Von selbst wird nichts gebucht, und freie Zeiten gelten nur für eine Person und eine Behandlung. Bitte die Termine selbst eintragen.";

    /// <summary>Nach dem Buchen eines Vorschlags oder dem Storno einer Absage durch die Rezeption: Antwort neu entwerfen.</summary>
    public async Task RedraftAsync(Guid mailId, CancellationToken ct)
    {
        var mail = await db.InboundMails.FirstOrDefaultAsync(m => m.Id == mailId, ct);
        if (mail?.AppointmentId is not { } appointmentId || mail.ReplyStatus is ReplyStatus.Sending or ReplyStatus.Sent)
        {
            return;
        }

        if (!mail.CustomerConfirmed)
        {
            // Ohne bestätigte Zuordnung kein Entwurf, der einen Termin aus der Kundenkarte nennt (ADR 0061).
            return;
        }

        var appointment = await db.Appointments.AsNoTracking().Include(a => a.Treatment).Include(a => a.Customer)
            .FirstAsync(a => a.Id == appointmentId, ct);
        var location = await db.Locations.AsNoTracking().FirstAsync(l => l.Id == appointment.LocationId, ct);
        var zone = LocalTime.Zone(location.TimeZone);
        var replyCase = mail.Status == InboundMailStatus.Cancelled ? ReplyCase.Cancelled
            : mail is { Kind: InboundMailKind.Reschedule, Status: InboundMailStatus.Booked } ? ReplyCase.Moved
            : appointment.HeldSince is not null ? ReplyCase.Held
            : ReplyCase.Booked;
        await DraftAsync(mail, replyCase, await GuestNameAsync(mail, appointment.Customer, ct), appointment.Treatment.Name, location.Name,
            TimeZoneInfo.ConvertTime(appointment.Start, zone).DateTime, [], [], ct);
        await SaveMailAsync(mail, ct);
        await QueueTranslationAsync(mail, ct);
    }

    /// <summary>Nachricht in einer anderen Sprache als Deutsch: Übersetzung für die Rezeption anstoßen (Nachricht und Entwurf).</summary>
    public async Task QueueTranslationAsync(InboundMail mail, CancellationToken ct)
    {
        if (!IsForeign(mail))
        {
            return;
        }

        if (!translator.Available)
        {
            mail.TranslationState = MessageTranslationState.Unavailable;
            await SaveMailAsync(mail, ct);
            return;
        }

        if (mail.TranslationState == MessageTranslationState.None)
        {
            mail.TranslationState = MessageTranslationState.Pending;
            await SaveMailAsync(mail, ct);
        }

        await bus.PublishAsync(new MailTranslationRequested(mail.Id));
    }

    public static bool IsForeign(InboundMail mail) => mail.Language is { } language && language != "de";

    /// <summary>
    /// Übersetzt die Nachricht (einmal) und den aktuellen Entwurf (nach jeder Änderung) ins Deutsche. Weichen Zahlen zwischen
    /// Original und Übersetzung ab, gilt die Übersetzung als unsicher und der Posteingang zeigt das Original.
    /// </summary>
    public async Task TranslateAsync(Guid mailId, CancellationToken ct)
    {
        var mail = await db.InboundMails.FirstOrDefaultAsync(m => m.Id == mailId, ct);
        if (mail is null || !IsForeign(mail) || !translator.Available)
        {
            return;
        }

        try
        {
            if (mail.TranslatedBody is null)
            {
                var translated = await translator.ToGermanAsync(mail.Subject, mail.Body, ct);
                mail.TranslatedSubject = Truncate(translated.Subject, 1000);
                mail.TranslatedBody = translated.Body;
                mail.TranslationState = Numbers.Same($"{mail.Subject}\n{mail.Body}", $"{translated.Subject}\n{translated.Body}")
                    ? MessageTranslationState.Done
                    : MessageTranslationState.Mismatch;
            }

            if (mail.ReplyBody is { Length: > 0 } reply && mail.ReplyTranslationOf != Fingerprint(reply))
            {
                var translated = await translator.ToGermanAsync(mail.ReplySubject ?? "", reply, ct);
                mail.ReplyTranslation = translated.Body;
                mail.ReplyTranslationOf = Fingerprint(reply);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "Mail {MailId} konnte nicht übersetzt werden.", mailId);
            if (mail.TranslatedBody is null)
            {
                mail.TranslationState = MessageTranslationState.Unavailable;
            }
        }

        await SaveMailAsync(mail, ct);
    }

    /// <summary>
    /// KI-Überarbeitung des Entwurfs. Enthält sie eine Zahl, die nicht schon im Entwurf steht, wird sie verworfen (keine erfundenen
    /// Zeiten oder Preise). Die vorige Fassung kommt in den Verlauf und lässt sich zurückholen.
    /// </summary>
    public async Task ReviseAsync(Guid mailId, ReplyRevisionKind kind, string? instruction, CancellationToken ct)
    {
        var mail = await db.InboundMails.FirstOrDefaultAsync(m => m.Id == mailId, ct);
        if (mail is null)
        {
            return;
        }

        var changed = false;
        if (mail is { ReplyStatus: ReplyStatus.Draft, ReplyBody: { Length: > 0 } draft })
        {
            string? revised = null;
            string? notice = null;
            try
            {
                revised = await reviser.ReviseAsync(draft, mail.Language ?? "de", kind, instruction, ct);
                if (revised.Length == 0 || !Numbers.OnlyFrom(draft, revised))
                {
                    revised = null;
                    notice = "Überarbeitung verworfen: Die KI hat eine Zahl (Datum, Uhrzeit, Preis) geändert oder ergänzt. Der Entwurf ist unverändert.";
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning(ex, "Entwurf zu Mail {MailId} konnte nicht überarbeitet werden.", mailId);
                notice = ex is AiLimitException ? ex.Message : "Überarbeitung fehlgeschlagen. Der Entwurf ist unverändert.";
            }

            // Die KI braucht Sekunden: Geschrieben wird nur, wenn der Entwurf noch der gelesene ist.
            db.ChangeTracker.Clear();
            mail = await db.InboundMails.FirstOrDefaultAsync(m => m.Id == mailId, ct);
            if (mail is null)
            {
                return;
            }

            if (mail.ReplyStatus != ReplyStatus.Draft || mail.ReplyBody != draft)
            {
                mail.ReplyNotice = "Überarbeitung verworfen: Der Entwurf wurde inzwischen geändert.";
            }
            else
            {
                if (revised is not null)
                {
                    mail.ReplyHistory = [.. mail.ReplyHistory.TakeLast(MaxReplyHistory - 1), draft];
                    mail.ReplyBody = revised;
                    changed = true;
                }

                mail.ReplyNotice = notice;
            }
        }

        mail.ReplyRevising = false;
        await SaveMailAsync(mail, ct);
        if (changed)
        {
            await QueueTranslationAsync(mail, ct);
        }
    }

    /// <summary>Die Überarbeitung ist endgültig gescheitert: Ohne diesen Rückweg ließe sich der Entwurf nie mehr speichern.</summary>
    public async Task AbandonRevisionAsync(Guid mailId, CancellationToken ct)
    {
        var mail = await db.InboundMails.FirstOrDefaultAsync(m => m.Id == mailId, ct);
        if (mail is not { ReplyRevising: true })
        {
            return;
        }

        mail.ReplyRevising = false;
        mail.ReplyNotice = "Überarbeitung fehlgeschlagen. Der Entwurf ist unverändert.";
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Nach „Wieder öffnen“ lässt sich wieder antworten: leerer Entwurf an den Absender bzw. die Antwortadresse, ohne KI und ohne Versand.
    /// An ein Buchungsportal geht nie etwas; eine gesendete Antwort bleibt, wie sie ist.
    /// </summary>
    internal static void StartEmptyReply(InboundMail mail)
    {
        var replyTo = mail.ReplyTo ?? ClaimedAddress(mail) ?? mail.From;
        // Auch die ohne Absender-Regel zurückgehaltene Portal-Mail bekommt keinen Entwurf.
        if (mail.ReplyStatus != ReplyStatus.None || IsPlatform(mail.Channel) || mail.HeldAsPortal || string.IsNullOrWhiteSpace(replyTo))
        {
            return;
        }

        mail.ReplyTo = replyTo;
        mail.ReplySubject = Truncate(mail.Subject.StartsWith("Re:", StringComparison.OrdinalIgnoreCase) ? mail.Subject : $"Re: {mail.Subject}", 1000);
        mail.ReplyBody = "";
        mail.ReplyStatus = ReplyStatus.Draft;
        mail.ReplyHistory = [];
        mail.ReplyNotice = null;
        mail.ReplyTranslation = null;
        mail.ReplyTranslationOf = null;
    }

    /// <summary>So viele frühere Fassungen des Entwurfs bleiben zum Zurückholen.</summary>
    public const int MaxReplyHistory = 10;

    public static string Fingerprint(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    /// <summary>Antwort senden; der KI-Hinweis wird hier angehängt und lässt sich so nicht weglassen.</summary>
    public Task SendAsync(Guid mailId, CancellationToken ct) => SendAsync(mailId, automatic: false, ct);

    /// <param name="automatic">Ohne die Rezeption gesendet: nur dann trägt die Mail „Auto-Submitted: auto-replied“.</param>
    public async Task SendAsync(Guid mailId, bool automatic, CancellationToken ct)
    {
        var mail = await db.InboundMails.FirstOrDefaultAsync(m => m.Id == mailId, ct);
        if (mail is not { ReplyStatus: ReplyStatus.Sending, ReplyTo: { } to })
        {
            return;
        }

        if (IsShortMessage(mail.Channel))
        {
            // Anrufe werden per SMS beantwortet. Gehört die angeschriebene Nummer dem Spa, kommt die Antwort von dort.
            var channel = mail.Channel == BookingChannel.WhatsApp ? BookingChannel.WhatsApp : BookingChannel.Sms;
            var own = await IntakeRoutes.FindOwnAsync(db, channel, mail.To, ct);
            // Schrieb der Gast an eine Verbindung des Spas, antwortet diese Nummer; ob sie senden darf, entscheidet der Versand.
            var account = channel == BookingChannel.WhatsApp ? await whatsAppAccounts.FindByNumberAsync(mail.To, ct) : null;
            // Fehlt oder ruht die Verbindung, über die der Gast schrieb, oder gehört die Nummer einem anderen Spa, springt
            // der Anbieter des Betreibers nicht ein.
            var lost = mail.WhatsAppAccountId is not null
                ? account is not { Enabled: true }
                : channel == BookingChannel.WhatsApp && account is null && own is null
                    && await IntakeRoutes.FindAsync(db, channel, mail.To, ct) is not null;
            if (lost)
            {
                await ReturnUnsentReplyAsync(mailId, NoRouteNotice, ct);
                return;
            }

            await texts.SendAsync(new OutgoingText(
                channel,
                to,
                $"{mail.ReplyBody}\n{ReplyLanguages.ShortDisclosure(mail.Language ?? "de")}",
                // Nie ohne Absender bei WhatsApp: sonst nähme der Versand eine andere Verbindung des Spas.
                From: account?.PhoneNumber ?? own?.Address
                    ?? (channel == BookingChannel.WhatsApp && mail.To.Length > 0 ? mail.To : null),
                SenderId: account is null && own?.Channel == channel ? own.SenderId : null), ct);
        }
        else
        {
            // Ohne SMTP-Zugang und ohne sendendes Postfach schriebe der Versand nur ins Log; in der Entwicklung ist das gewollt.
            if (!env.IsDevelopment() && !await sender.CanDeliverAsync(ct))
            {
                await ReturnUnsentReplyAsync(mailId, NoRouteNotice, ct);
                return;
            }

            await sender.SendAsync(new OutgoingMail(
                to,
                mail.ReplySubject ?? $"Re: {mail.Subject}",
                $"{mail.ReplyBody}\n\n-- \n{ReplyLanguages.Disclosure(mail.Language ?? "de")}",
                InReplyTo: mail.MessageId,
                AutoReply: automatic), mail.MailboxId, ct);
        }

        mail.ReplyStatus = ReplyStatus.Sent;
        mail.RepliedAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// WhatsApp nimmt freie Antworten nur 24 Stunden lang an, gerechnet ab der letzten Nachricht des Gasts an diese Nummer.
    /// </summary>
    public async Task<bool> IsReplyWindowClosedAsync(InboundMail mail, CancellationToken ct)
    {
        if (mail.Channel != BookingChannel.WhatsApp)
        {
            return false;
        }

        var since = time.GetUtcNow() - ReplyWindow;
        return !await db.InboundMails.AnyAsync(
            m => m.Channel == BookingChannel.WhatsApp && m.From == mail.From && m.To == mail.To && m.ReceivedAt >= since, ct);
    }

    public Task QueueSendAsync(InboundMail mail, CancellationToken ct) => QueueSendAsync(mail, automatic: false, ct);

    private async Task QueueSendAsync(InboundMail mail, bool automatic, CancellationToken ct)
    {
        mail.ReplyStatus = ReplyStatus.Sending;
        if (mail.ReplyNotice is UnsentNotice or NoRouteNotice)
        {
            mail.ReplyNotice = null;
        }

        await SaveMailAsync(mail, ct);
        await bus.PublishAsync(new ReplySendRequested(mail.Id, automatic));
    }

    /// <summary>Hinweis am Entwurf, wenn der Versand endgültig gescheitert ist.</summary>
    public const string UnsentNotice = "Nicht gesendet: Der Versand ist mehrmals gescheitert. Der Entwurf ist unverändert, Sie können ihn erneut senden.";

    /// <summary>Hinweis am Entwurf, wenn es für die Antwort keinen Versandweg gibt.</summary>
    public const string NoRouteNotice = "Nicht gesendet: Für diese Nachricht ist kein Versandweg eingerichtet. Der Entwurf ist unverändert.";

    /// <summary>
    /// Versand endgültig gescheitert (<see cref="MailIntakeFailurePolicy"/>): Die Antwort bleibt nicht bei
    /// „Wird gesendet“ hängen, sondern wird wieder Entwurf mit Hinweis, damit das Team erneut senden kann.
    /// </summary>
    public async Task ReturnUnsentReplyAsync(Guid mailId, string notice, CancellationToken ct)
    {
        var mail = await db.InboundMails.FirstOrDefaultAsync(m => m.Id == mailId, ct);
        if (mail is not { ReplyStatus: ReplyStatus.Sending })
        {
            return;
        }

        mail.ReplyStatus = ReplyStatus.Draft;
        mail.ReplyNotice = notice;
        await db.SaveChangesAsync(ct);
    }

    private async Task ProcessRequestAsync(InboundMail mail, CancellationToken ct)
    {
        mail.ReplyTo = ClaimedAddress(mail) ?? mail.From;

        // Antwort auf einen gesendeten Vorschlag („passt nicht, lieber am Abend“): mit der Anfrage verknüpfen, deren Wunsch
        // weiterführen und die schon vorgeschlagenen Zeiten auslassen.
        var previous = await FindPreviousRequestAsync(mail, ct);
        if (previous is not null)
        {
            mail.PreviousMailId = previous.Id;
            mail.RejectedStarts = [.. previous.RejectedStarts.Union(previous.Proposals.Select(p => p.Start))];
            mail.ProposalRound = previous.ProposalRound;
            await db.InboundMails.Where(m => m.Id == previous.Id && m.Status == InboundMailStatus.Proposed).ExecuteUpdateAsync(s => s
                .SetProperty(m => m.Status, InboundMailStatus.Ignored)
                .SetProperty(m => m.Note, "Der Gast hat auf den Vorschlag geantwortet; weiter in seiner neuen Nachricht."), ct);

            if (await AnswerToHoldAsync(mail, previous, ct))
            {
                return;
            }
        }

        // „Re: Massage“ wiederholt nur den alten Betreff und soll den Wunsch von vorher nicht überschreiben.
        var subject = previous is not null && BareSubject(mail.Subject).Equals(BareSubject(previous.Subject), StringComparison.OrdinalIgnoreCase)
            ? ""
            : mail.Subject;
        await ProposeAsync(mail, subject, mail.Body, isHint: false, previous, fromReception: false, mail.ReceivedAt, ct);
    }

    /// <summary>
    /// Antwort des Gastes auf eine vorgemerkte Zeit (ADR 0083): keine neuen Zeiten suchen, sondern die Nachricht mit der Vormerkung zur Entscheidung
    /// an die Rezeption geben (bestätigen oder freigeben); die Erinnerung „Gast hat sich nicht gemeldet“ entfällt.
    /// </summary>
    private async Task<bool> AnswerToHoldAsync(InboundMail mail, InboundMail previous, CancellationToken ct)
    {
        if (previous.AppointmentId is not { } heldId
            || !await db.Appointments.AsNoTracking().AnyAsync(a => a.Id == heldId && a.HeldSince != null && a.Status == AppointmentStatus.Booked, ct))
        {
            return false;
        }

        mail.AppointmentId = heldId;
        mail.HeldStart = previous.HeldStart;
        mail.CustomerId = previous.CustomerId;
        mail.CustomerConfirmed = previous.CustomerConfirmed;
        mail.LocationId = previous.LocationId;
        mail.TreatmentId = previous.TreatmentId;
        mail.Language ??= previous.Language;
        mail.Status = InboundMailStatus.NeedsReview;
        mail.Summary = "Antwort auf die vorgemerkte Zeit.";
        await booking.NoteHoldAnsweredAsync(heldId, mail.ReceivedAt, ct);
        await SaveMailAsync(mail, ct);
        await QueueTranslationAsync(mail, ct);
        return true;
    }

    /// <summary>Betreff ohne „Re:“, „AW:“, „Fwd:“ und Ähnliches.</summary>
    internal static string BareSubject(string subject) => ReplyPrefix().Replace(subject, "").Trim();

    [GeneratedRegex(@"^(\s*(re|aw|wg|fw|fwd|r|rif|tr|sv)\s*(\[\d+\])?\s*:\s*)+", RegexOptions.IgnoreCase)]
    private static partial Regex ReplyPrefix();

    /// <summary>Wie lange nach dem Senden eines Vorschlags eine Nachricht desselben Absenders als Antwort darauf gilt.</summary>
    private static readonly TimeSpan AnswerWindow = TimeSpan.FromDays(14);

    private async Task<InboundMail?> FindPreviousRequestAsync(InboundMail mail, CancellationToken ct)
    {
        if (mail.PreviousMailId is { } known)
        {
            // Erneute Verarbeitung (retry): die Verknüpfung steht schon.
            return await db.InboundMails.AsNoTracking().FirstOrDefaultAsync(m => m.Id == known, ct);
        }

        // Die Antwortadresse aus „Reply-To“ ist frei eintippbar, und „From“ ist bei Formular-Mails für alle Gäste gleich: keine Verknüpfung.
        if (ClaimedAddress(mail) is not null)
        {
            return null;
        }

        var from = LikeLiteral(mail.From);
        var since = mail.ReceivedAt - AnswerWindow;
        return await db.InboundMails.AsNoTracking()
            .Where(m => m.Id != mail.Id && EF.Functions.ILike(m.ReplyToAddress ?? m.From, from) && m.Status == InboundMailStatus.Proposed
                && m.ReplyStatus == ReplyStatus.Sent && m.RepliedAt >= since && m.RepliedAt <= mail.ReceivedAt)
            .OrderByDescending(m => m.RepliedAt)
            .FirstOrDefaultAsync(ct);
    }

    /// <summary>So lange zurück gelten Nachrichten desselben Absenders an dieselbe Nummer als ein Gespräch.</summary>
    private static readonly TimeSpan ConversationWindow = TimeSpan.FromHours(2);

    private const int MaxConversation = 5;

    /// <summary>
    /// Was der Gast vorher geschrieben hat, in zeitlicher Reihenfolge: die Anfrage zum gesendeten Vorschlag, bei SMS und WhatsApp dazu die letzten
    /// Nachrichten und Terminanfragen mit offener Rückfrage (Behandlung oder Standort fehlt), so lange wie ein Vorschlag beantwortbar ist.
    /// Aussortiertes, Geleertes und ohne KI Abgelegtes zählt nicht.
    /// </summary>
    private async Task<List<InboundMail>> ConversationAsync(InboundMail mail, InboundMail? previous, CancellationToken ct)
    {
        List<InboundMail> conversation = previous is null ? [] : [previous];
        if (!HasConversation(mail))
        {
            return conversation;
        }

        var (recent, answerable) = (mail.ReceivedAt - ConversationWindow, mail.ReceivedAt - AnswerWindow);
        var previousId = previous?.Id;
        conversation.AddRange(await OthersFromSender(mail)
            .Where(m => m.Id != previousId && m.Body != "" && m.Status != InboundMailStatus.SortedOut && m.ReceivedAt <= mail.ReceivedAt
                // Gelesenes hat immer eine Art. Ohne Art ist eine Nachricht noch in Arbeit oder ohne KI abgelegt (MailIngestion).
                && (m.Kind != InboundMailKind.Unknown || m.Status == InboundMailStatus.Received || m.Status == InboundMailStatus.AwaitingAi
                    || m.Status == InboundMailStatus.Failed)
                && (m.ReceivedAt >= recent
                    || (m.Status == InboundMailStatus.NeedsReview && m.AppointmentId == null && m.ReplyStatus == ReplyStatus.Sent
                        && m.Kind == InboundMailKind.BookingRequest && (m.TreatmentId == null || m.LocationId == null)
                        && (m.Note == null || !m.Note.Contains(SeveralNote))
                        && m.RepliedAt >= answerable && m.RepliedAt <= mail.ReceivedAt)))
            .OrderByDescending(m => m.ReceivedAt).ThenByDescending(m => m.Id)
            .Take(MaxConversation)
            .ToListAsync(ct));
        return [.. conversation.OrderBy(m => m.ReceivedAt).ThenBy(m => m.Id)];
    }

    /// <summary>
    /// Ob zu einer anderen Kurznachricht des Gesprächs schon ein Termin besteht, auch zu einer späteren oder einer, die nicht mehr im Zusammenhang steht:
    /// der Wunsch kann der gebuchte sein.
    /// </summary>
    private async Task<bool> HasBookedAsync(InboundMail mail, List<InboundMail> conversation, CancellationToken ct)
    {
        if (!HasConversation(mail))
        {
            return false;
        }

        var since = conversation.Select(m => m.ReceivedAt).Append(mail.ReceivedAt - ConversationWindow).Min();
        return await OthersFromSender(mail).AnyAsync(m => m.ReceivedAt >= since
            && db.Appointments.Any(a => a.Id == m.AppointmentId && a.Status != AppointmentStatus.Cancelled), ct);
    }

    /// <summary>Andere Kurznachrichten und Anrufe desselben Absenders an dieselbe Nummer; Anrufe werden per SMS beantwortet.</summary>
    private IQueryable<InboundMail> OthersFromSender(InboundMail mail) => db.InboundMails.AsNoTracking()
        .Where(m => m.Id != mail.Id && m.From == mail.From && m.To == mail.To
            && (m.Channel == BookingChannel.Sms || m.Channel == BookingChannel.WhatsApp || m.Channel == BookingChannel.Phone));

    /// <summary>Kurze Absender sind keine Rufnummer eines Gasts: Namen wie „INFO24“ behalten nur ihre Ziffern und fielen sonst zusammen.</summary>
    private static bool HasConversation(InboundMail mail) =>
        mail.Channel is BookingChannel.Sms or BookingChannel.WhatsApp && mail.From.Length > 4;

    /// <summary>Unsere Antwort, wenn sie schon gesendet war, als der Gast wieder schrieb.</summary>
    private static string SentReply(InboundMail earlier, InboundMail mail) =>
        earlier is { ReplyStatus: ReplyStatus.Sent, ReplyBody: { Length: > 0 } reply } && earlier.RepliedAt <= mail.ReceivedAt
            ? $"\nUnsere Antwort: {reply}"
            : "";

    /// <summary>Der bisherige Wunsch als Zusammenhang für die KI: frühere Nachricht und Hinweise der Rezeption.</summary>
    private static string Earlier(InboundMail mail, string timeZone) => Original(mail, timeZone) + (mail.WishNote is null ? "" : $"\nHinweis der Rezeption: {mail.WishNote}");

    /// <summary>Die Nachricht mit ihrem Eingang: „morgen“ zählt ab dort.</summary>
    private static string Original(InboundMail mail, string timeZone) =>
        $"{PromptMarkers.Arrival(mail.ReceivedAt, timeZone)}\nBetreff: {mail.Subject}\n{mail.Body}";

    /// <summary>
    /// „Neu vorschlagen“ der Rezeption: die gezeigten Zeiten gelten als abgelehnt, ein Hinweis ergänzt den Wunsch. Gebucht wird
    /// nie automatisch, die Rezeption entscheidet.
    /// </summary>
    public async Task ReproposeAsync(Guid mailId, string? hint, CancellationToken ct)
    {
        var mail = await db.InboundMails.FirstOrDefaultAsync(m => m.Id == mailId, ct);
        if (mail is null || !mail.Reproposing)
        {
            return;
        }

        using var actor = ChangeActor.Use(ChangeChannelOf(mail.Channel));
        try
        {
            mail.RejectedStarts = [.. mail.RejectedStarts.Union(mail.Proposals.Select(p => p.Start))];
            mail.Proposals = [];
            if (!string.IsNullOrWhiteSpace(hint))
            {
                mail.WishNote = Truncate(mail.WishNote is null ? hint.Trim() : $"{mail.WishNote}; {hint.Trim()}", 1000);
            }

            var previous = mail.PreviousMailId is { } id ? await db.InboundMails.AsNoTracking().FirstOrDefaultAsync(m => m.Id == id, ct) : null;
            if (mail.WishNote is { } note)
            {
                await ProposeAsync(mail, "Hinweis der Rezeption", note, isHint: true, previous, fromReception: true, time.GetUtcNow(), ct);
            }
            else
            {
                await ProposeAsync(mail, mail.Subject, mail.Body, isHint: false, previous, fromReception: true, time.GetUtcNow(), ct);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "Neu vorschlagen für Mail {MailId} fehlgeschlagen.", mailId);
            db.ChangeTracker.Clear();
            mail = await db.InboundMails.FirstAsync(m => m.Id == mailId, ct);
            mail.Note = Truncate($"Neu vorschlagen fehlgeschlagen: {ex.Message}", 2000);
        }

        mail.Reproposing = false;
        await SaveMailAsync(mail, ct);
        await QueueTranslationAsync(mail, ct);
    }

    /// <summary>
    /// Wunsch verstehen und Zeiten vorschlagen (oder buchen). Mit <paramref name="isHint"/> ist der Text ein Hinweis
    /// der Rezeption und die Nachricht selbst gehört zum Zusammenhang; <paramref name="previous"/> die Anfrage, deren Behandlung, Standort und Gast gelten, wenn der Text sie nicht nennt.
    /// </summary>
    private async Task ProposeAsync(InboundMail mail, string subject, string body, bool isHint, InboundMail? previous,
        bool fromReception, DateTimeOffset now, CancellationToken ct)
    {
        // Die zuletzt gesendeten Zeiten, auf die diese Nachricht antwortet.
        List<AvailableSlot> sent = !fromReception && previous is not null ? previous.Proposals : [];
        if (ai is null)
        {
            mail.Status = InboundMailStatus.NeedsReview;
            mail.Note = NoAiNote;
            if (previous is not null && sent.Count > 0)
            {
                await TakeAcceptedWithoutAiAsync(mail, previous, sent, ct);
            }

            return;
        }

        var locations = await db.Locations.AsNoTracking().OrderBy(l => l.Name).ToListAsync(ct);
        var treatments = await db.Treatments.AsNoTracking().Where(t => t.IsActive).OrderBy(t => t.Name).ToListAsync(ct);
        var employees = await db.Employees.AsNoTracking().Where(e => e.IsActive).OrderBy(e => e.PreferredName ?? e.DisplayName).ToListAsync(ct);

        var timeZone = locations.FirstOrDefault()?.TimeZone ?? "Europe/Vienna";

        // Zu einem gesendeten Vorschlag stehen die Zeiten schon in der Liste; bei den übrigen Nachrichten zählt unsere Antwort mit.
        var conversation = await ConversationAsync(mail, previous, ct);
        List<string> before = [.. conversation.Select(m => Earlier(m, timeZone) + (m.Id == previous?.Id ? "" : SentReply(m, mail)))];
        if (isHint)
        {
            before.Add(Original(mail, timeZone));
        }

        var sentZone = LocalTime.Zone(locations.FirstOrDefault(l => l.Id == previous?.LocationId)?.TimeZone ?? timeZone);
        MailAnalysis analysis;
        try
        {
            analysis = await assistant.AnalyzeAsync(new MailAnalysisRequest(
                mail.From, mail.FromName, subject, body, now,
                timeZone,
                [.. treatments.Select(t => new NamedOption(t.Id, t.Name))],
                [.. locations.Select(l => new NamedOption(l.Id, l.Name))],
                [.. employees.Select(e => new NamedOption(e.Id, EmployeeNames.Recognizable(e.DisplayName, e.PreferredName)))],
                before.Count == 0 ? null : string.Join('\n', before),
                [.. sent.Select(p => TimeZoneInfo.ConvertTime(p.Start, sentZone).DateTime)]), ct);
        }
        catch (Exception ex) when (!fromReception && !ct.IsCancellationRequested)
        {
            // Nur das Lesen fängt ab: Danach kann schon gebucht sein, eine Wiederholung würde doppelt buchen. Die Verknüpfung zur
            // vorigen Anfrage bleibt an der Nachricht.
            log.LogWarning(ex, "Mail {MailId} konnte nicht gelesen werden.", mail.Id);
            var temporary = AiOutage.IsTemporary(ex);
            mail.Status = temporary ? InboundMailStatus.AwaitingAi : InboundMailStatus.NeedsReview;
            mail.Note = temporary ? AwaitingAiNote : ex is AiUnreadableException or JsonException ? UnreadableNote : NoAiNote;
            return;
        }

        // Aussortiert wird nur, was niemand erwartet: nicht, was an frühere Nachrichten anschließt, nicht die Mail einer eingerichteten
        // Plattform und nicht, was die Rezeption zurückgeholt hat (dann steht die Einstufung noch in Kind).
        if (!fromReception && conversation.Count == 0 && mail.SenderRulePattern is null && !IsSortedOut(mail.Kind)
            && analysis.Screening != MailScreening.Request)
        {
            SortOut(mail, analysis);
            return;
        }

        // Nur Ids übernehmen, die es gibt: die KI darf nichts erfinden.
        var context = fromReception ? mail : previous;
        var treatment = treatments.FirstOrDefault(t => t.Id == analysis.TreatmentId) ?? treatments.FirstOrDefault(t => t.Id == context?.TreatmentId);
        var mailboxLocationId = mail.MailboxId is { } mailboxId ? await mailboxes.LocationOfAsync(mailboxId, ct)
            : mail.Channel == BookingChannel.WhatsApp ? (await whatsAppAccounts.FindByNumberAsync(mail.To, ct))?.LocationId
            : null;
        var location = locations.FirstOrDefault(l => l.Id == analysis.LocationId) ?? locations.FirstOrDefault(l => l.Id == context?.LocationId)
            ?? locations.FirstOrDefault(l => l.Id == mailboxLocationId) ?? (locations.Count == 1 ? locations[0] : null);
        var employeeId = employees.Any(e => e.Id == analysis.EmployeeId) ? analysis.EmployeeId : null;
        var accepted = analysis.AcceptedProposal >= 1 && analysis.AcceptedProposal <= sent.Count ? sent[analysis.AcceptedProposal - 1] : null;
        var intent = context is not null && analysis.Intent is MailIntent.Other ? MailIntent.BookingRequest
            : accepted is not null && analysis.Intent is MailIntent.Question ? MailIntent.BookingRequest
            : fromReception ? MailIntent.BookingRequest
            : analysis.Intent;

        mail.Summary = Truncate(analysis.Summary, 2000);
        if (!fromReception || mail.Language is null)
        {
            // Ein Hinweis der Rezeption ist deutsch und ohne Signatur: Sprache und Name des Gasts bleiben, wie erkannt.
            mail.Language = GuestLanguage.Normalize(analysis.Language);
            mail.Kind = intent switch
            {
                MailIntent.BookingRequest => InboundMailKind.BookingRequest,
                MailIntent.Cancellation => InboundMailKind.Cancellation,
                MailIntent.Reschedule => InboundMailKind.Reschedule,
                MailIntent.Question => InboundMailKind.Question,
                _ => InboundMailKind.Other,
            };
            mail.GuestFirstName = Truncate(WithoutTitles(analysis.FirstName), 100) ?? conversation.Select(m => m.GuestFirstName).LastOrDefault(v => v is not null);
            mail.GuestLastName = Truncate(WithoutTitles(analysis.LastName), 100) ?? conversation.Select(m => m.GuestLastName).LastOrDefault(v => v is not null);
            mail.GuestPhone = Truncate(analysis.Phone, 50) ?? conversation.Select(m => m.GuestPhone).LastOrDefault(v => v is not null);
            mail.SuggestedSalutation = analysis.Salutation ?? conversation.Select(m => m.SuggestedSalutation).LastOrDefault(v => v is not null);
            mail.SuggestedTitlesBefore = Truncate(analysis.TitlesBefore ?? PersonNames.LeadingTitles(mail.FromName), 100) ?? conversation.Select(m => m.SuggestedTitlesBefore).LastOrDefault(v => v is not null);
        }

        _acknowledge = !fromReception && mail.Kind == InboundMailKind.BookingRequest && IsPersonsMail(mail);
        mail.TreatmentId = treatment?.Id;
        mail.LocationId = location?.Id;
        // Bei Absage und Verschiebung zählt auch der Tag des betroffenen Termins: er macht die Nachricht dringend.
        var affected = intent is MailIntent.Cancellation or MailIntent.Reschedule ? analysis.AppointmentDate : null;
        mail.RequestedOn = analysis.Wishes.Select(w => (DateOnly?)w.Date).Append(affected).Min();

        var customer = await ResolveCustomerAsync(mail, conversation, fromReception, ct);
        var guest = await GuestNameAsync(mail, customer, ct);
        var undecided = customer is null && mail.CustomerCandidates.Count > 0;

        // Nennt der Gast niemanden, gilt seine bevorzugte Person; ist sie nicht frei, sucht die Terminannahme bei allen.
        if (employeeId is null && customer?.PreferredEmployeeId is { } preferred && employees.Any(e => e.Id == preferred))
        {
            employeeId = preferred;
        }

        if (intent != MailIntent.BookingRequest)
        {
            mail.Status = InboundMailStatus.NeedsReview;
            mail.Note = await ForwardNoteAsync(mail, customer, analysis.AppointmentDate, ct);
            if (mail.Kind == InboundMailKind.Reschedule)
            {
                await ProposeMoveAsync(mail, analysis.Wishes, now, ct);
            }

            await DraftAsync(mail, ReplyCase.Forwarded, guest, null, null, null, [], [], ct);
            if (mail.Kind == InboundMailKind.Question)
            {
                await SuggestAnswerAsync(mail, guest, ct);
            }

            return;
        }

        // Kennzeichen: bei „Nicht mehr buchen“ entscheidet die Rezeption; ausgeschlossene Personen schlägt die Terminannahme nicht vor.
        var rules = await CustomerRules.LoadAsync(db, customer?.Id, ct);
        if (rules.DoNotBook)
        {
            mail.Status = InboundMailStatus.NeedsReview;
            mail.Note = DoNotBookNote;
            await DraftAsync(mail, ReplyCase.Forwarded, guest, null, null, null, [], [], ct);
            return;
        }

        // Gesucht und gebucht wird immer für eine Person und eine Behandlung; Zeiten dafür gibt es nur, wenn die Rezeption sie verlangt.
        var several = analysis.Persons > 1 || analysis.SeveralTreatments;
        var alreadyBooked = await HasBookedAsync(mail, conversation, ct);
        var hints = Lines(several ? SeveralNote : null, alreadyBooked ? AlreadyBookedNote : null);
        if (several && !fromReception)
        {
            mail.Status = InboundMailStatus.NeedsReview;
            mail.Note = Lines(hints, undecided ? WhoIsThisNote : null);
            mail.Proposals = [];
            await DraftAsync(mail, ReplyCase.Forwarded, guest, null, null, null, [], [], ct);
            return;
        }

        if (employeeId is { } excluded && rules.ExcludedEmployees.Contains(excluded))
        {
            employeeId = null;
        }

        var missing = new List<string>();
        if (treatment is null)
        {
            missing.Add(MissingText(mail.Language ?? "de", "treatment", treatments.Select(t => t.Name)));
        }

        if (location is null)
        {
            missing.Add(MissingText(mail.Language ?? "de", "location", locations.Select(l => l.Name)));
        }

        if (treatment is null || location is null)
        {
            mail.Status = InboundMailStatus.NeedsReview;
            mail.Note = Lines(hints, (treatment is null ? "Behandlung nicht erkannt; Rückfrage an den Gast ist entworfen." : "Standort nicht erkannt; Rückfrage an den Gast ist entworfen.")
                + (undecided ? $" {WhoIsThisNote}" : ""));
            await DraftAsync(mail, ReplyCase.NeedsDetails, guest, treatment?.Name, location?.Name, null, [], missing, ct);
            return;
        }

        var zone = LocalTime.Zone(location.TimeZone);
        var earliest = NotInThePast(now).AddMinutes(Options.MinLeadMinutes);
        SlotSearch? taken = null;
        if (accepted is not null)
        {
            // Die angenommene Zeit ist nicht abgelehnt: genau sie suchen, bei derselben Person, sonst bei einer anderen.
            mail.RejectedStarts = [.. mail.RejectedStarts.Where(r => r != accepted.Start)];
            var local = TimeZoneInfo.ConvertTime(accepted.Start, zone).DateTime;
            RequestedTime[] wish = [new(DateOnly.FromDateTime(local), TimeOnly.FromDateTime(local), null)];
            var named = employees.Any(e => e.Id == analysis.EmployeeId) ? employeeId : accepted.EmployeeId;
            taken = await FindSlotsAsync(location.Id, treatment.Id, named, wish, earliest, zone, mail.RejectedStarts, rules, ct);
            if (taken.Exact is null)
            {
                taken = await FindSlotsAsync(location.Id, treatment.Id, null, wish, earliest, zone, mail.RejectedStarts, rules, ct);
            }

            accepted = taken.Exact;
        }

        // Ist die angenommene Zeit inzwischen vergeben, gilt der Wunsch wie bisher.
        var search = accepted is not null
            ? taken!
            : await FindSlotsAsync(location.Id, treatment.Id, employeeId, analysis.Wishes, earliest, zone, mail.RejectedStarts, rules, ct);

        // Von selbst bucht eine Mail nur mit bestätigtem Absender; SMS, WhatsApp und Anruf kennen keine solche Prüfung.
        // Eine Zusage allein bucht nicht: von selbst nur, wenn die Nachricht die Uhrzeit wie bisher selbst nennt.
        var autoBook = Options.AutoBook && !fromReception && !undecided && !alreadyBooked && (accepted is null || analysis.Wishes.Any(w =>
            w is { From: { } from, Until: null } && LocalTime.ToUtc(w.Date, from, zone) == accepted.Start));
        var claimed = ClaimedAddress(mail) is not null;
        var unconfirmed = autoBook && mail.Channel == BookingChannel.Email && (claimed || !mail.SenderVerified) && search.Exact is not null;
        if (search.Exact is { } exact && autoBook && !unconfirmed)
        {
            // Ohne Kandidaten und ohne sicheren Treffer ist der Gast neu: anlegen wie bisher (ADR 0061).
            customer ??= await CreateCustomerAsync(mail, ct);
            mail.CustomerId = customer.Id;
            var outcome = await booking.BookAsync(new AppointmentRequest(
                location.Id, treatment.Id, customer.Id, exact.Start, exact.EmployeeId, exact.RoomId, exact.EquipmentId,
                $"Per {ChannelName(mail.Channel)} angefragt (KI-Terminannahme)"), ct, source: Source(mail.Channel));
            if (outcome is BookingOutcome.Success success)
            {
                mail.Status = InboundMailStatus.Booked;
                mail.AppointmentId = success.Appointment.Id;
                mail.Proposals = [];
                await DraftAsync(mail, ReplyCase.Booked, guest, treatment.Name, location.Name,
                    TimeZoneInfo.ConvertTime(exact.Start, zone).DateTime, [], [], ct);
                return;
            }

            // Inzwischen vergeben: wie ein belegter Wunsch behandeln und Alternativen anbieten.
            accepted = null;
            search = search with { Proposals = [.. search.Proposals.Where(p => p.Start != exact.Start)] };
        }
        else if (search.Exact is { } wanted)
        {
            // Nach einer Zusage steht nur die angenommene Zeit da, keine neue Liste.
            search = search with { Proposals = accepted is not null ? [wanted] : [wanted, .. search.Proposals.Where(p => p.Start != wanted.Start)] };
        }

        var proposals = search.Proposals.Take(Options.MaxProposals).OrderBy(p => p.Start).ToList();
        mail.Proposals = proposals;
        if (proposals.Count == 0)
        {
            mail.Status = InboundMailStatus.NeedsReview;
            mail.Note = Lines(hints, $"In den nächsten {Options.SearchDays} Tagen ist für {treatment.Name} nichts frei." + (undecided ? $" {WhoIsThisNote}" : ""));
            await DraftAsync(mail, ReplyCase.NoAvailability, guest, treatment.Name, location.Name, null, [], [], ct);
            return;
        }

        mail.Status = undecided ? InboundMailStatus.NeedsReview : InboundMailStatus.Proposed;
        mail.ProposalRound++;
        mail.Note = Lines(hints, undecided ? WhoIsThisNote : !unconfirmed ? accepted is null ? null : AcceptedNote
            : claimed ? "Antwortadresse weicht vom Absender ab: nicht automatisch gebucht."
            : "Absender nicht bestätigt: nicht automatisch gebucht.");
        // Nach einer Zusage nicht noch einmal nach der Zeit fragen; die Bestätigung entsteht beim Eintragen.
        _acceptedByGuest = accepted is not null;
        await DraftAsync(mail, _acceptedByGuest ? ReplyCase.Forwarded : ReplyCase.Proposed, guest, treatment.Name, location.Name, null,
            _acceptedByGuest ? [] : [.. proposals.Select(p => TimeZoneInfo.ConvertTime(p.Start, zone).DateTime)], [], ct);
    }

    internal const string AlreadyBookedNote = "Zu einer anderen Nachricht dieses Gasts gibt es schon einen Termin. Bitte prüfen, ob er einen weiteren möchte.";
    private const string AcceptedNote = "Der Gast nimmt die vorgeschlagene Zeit an.";

    /// <summary>
    /// Ohne KI: nennt die Antwort genau eine der gesendeten Zeiten, steht sie mit Gast, Behandlung und Standort von vorher zum Eintragen da.
    /// Die Nachricht bleibt „Prüfen“, weil sie niemand gelesen hat.
    /// </summary>
    private async Task TakeAcceptedWithoutAiAsync(InboundMail mail, InboundMail previous, List<AvailableSlot> sent, CancellationToken ct)
    {
        var timeZone = await db.Locations.AsNoTracking().Where(l => l.Id == previous.LocationId).Select(l => l.TimeZone).FirstOrDefaultAsync(ct);
        var zone = LocalTime.Zone(timeZone ?? "Europe/Vienna");
        if (ProposalAnswer.Match(mail.Body, [.. sent.Select(p => TimeZoneInfo.ConvertTime(p.Start, zone).DateTime)]) is not { } index)
        {
            return;
        }

        var accepted = sent[index];
        mail.Kind = InboundMailKind.BookingRequest;
        mail.Language ??= previous.Language;
        mail.CustomerId = previous.CustomerId;
        mail.CustomerConfirmed = previous.CustomerConfirmed;
        mail.LocationId = previous.LocationId;
        mail.TreatmentId = previous.TreatmentId;
        mail.RejectedStarts = [.. mail.RejectedStarts.Where(r => r != accepted.Start)];
        mail.Proposals = [accepted];
        mail.Note = $"{NoAiNote} {AcceptedNote}";
    }

    /// <summary>Der Eingang gilt als „jetzt“, außer die Nachricht wird erst später verarbeitet: vergangene Zeiten gibt es nicht.</summary>
    private DateTimeOffset NotInThePast(DateTimeOffset at) => at > time.GetUtcNow() ? at : time.GetUtcNow();

    private static bool IsSortedOut(InboundMailKind kind) =>
        kind is InboundMailKind.Spam or InboundMailKind.Advertising or InboundMailKind.Suspicious;

    /// <summary>Kein Entwurf, keine Übersetzung, keine Suche: die Nachricht bleibt nur lesbar und zurückholbar.</summary>
    private static void SortOut(InboundMail mail, MailAnalysis analysis)
    {
        mail.Status = InboundMailStatus.SortedOut;
        mail.Kind = analysis.Screening switch
        {
            MailScreening.Spam => InboundMailKind.Spam,
            MailScreening.Advertising => InboundMailKind.Advertising,
            _ => InboundMailKind.Suspicious,
        };
        mail.Summary = Truncate(analysis.Summary, 2000);
        mail.ReplyTo = null;
        mail.Note = "Von der KI aussortiert. Nichts wurde gelöscht oder beantwortet.";
    }

    private sealed record SlotSearch(AvailableSlot? Exact, IReadOnlyList<AvailableSlot> Proposals);

    /// <summary>
    /// Sucht zuerst genau die Wunschzeit, dann freie Zeiten im Wunschzeitraum (nächste zur Wunschzeit zuerst),
    /// dann an den folgenden Tagen. Gibt es mit der gewünschten Person nichts, auch mit anderen.
    /// </summary>
    private async Task<SlotSearch> FindSlotsAsync(Guid locationId, Guid treatmentId, Guid? employeeId,
        IReadOnlyList<RequestedTime> wishes, DateTimeOffset earliest, TimeZoneInfo zone, IReadOnlyCollection<DateTimeOffset> rejected,
        CustomerRules rules, CancellationToken ct, Guid? moving = null)
    {
        // Schon vorgeschlagene Zeiten kommen als Alternative nicht wieder, für keine Person (15 Minuten um den Beginn).
        bool Open(AvailableSlot slot) => !rejected.Any(r => Math.Abs((slot.Start - r).TotalMinutes) < 15);

        var result = await SearchAsync(employeeId);
        return result.Exact is null && result.Proposals.Count == 0 && employeeId is not null ? await SearchAsync(null) : result;

        async Task<SlotSearch> SearchAsync(Guid? employee)
        {
            AvailableSlot? exact = null;
            var proposals = new List<AvailableSlot>();
            foreach (var wish in wishes.OrderBy(w => w.Date))
            {
                var context = await booking.LoadContextAsync(locationId, treatmentId, wish.Date, moving, ct);
                if (context is null)
                {
                    break;
                }

                var planner = new ResourcePlanner(rules.Apply(context));
                if (exact is null && wish is { From: { } at, Until: null })
                {
                    var start = LocalTime.ToUtc(wish.Date, at, zone);
                    if (start >= earliest && planner.Plan(start, employee).Plan is { } plan)
                    {
                        exact = new AvailableSlot(plan.Times.Start, plan.Times.End, plan.Employee.Id, plan.Room.Id, plan.Equipment?.Id);
                    }
                }

                var day = planner.FreeSlots(wish.Date, Step, employee).Where(s => s.Start >= earliest && Open(s)).DistinctBy(s => s.Start).ToList();
                var (from, until) = (wish.From ?? new TimeOnly(0, 0), wish.Until ?? wish.From?.AddHours(3) ?? new TimeOnly(23, 59));
                var target = LocalTime.ToUtc(wish.Date, wish.From ?? new TimeOnly(0, 0), zone);
                var inWindow = wish.From is null && wish.Until is null
                    ? day
                    : day.Where(s =>
                        {
                            var local = TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(s.Start, zone).DateTime);
                            return local >= from.AddHours(wish.Until is null ? -3 : 0) && local <= until;
                        }).ToList();
                proposals.AddRange(Spread(inWindow, target));
            }

            if (proposals.Count == 0)
            {
                // Nichts im Wunschzeitraum: ab dem ersten Wunschtag je Tag die erste freie Zeit.
                var firstDay = wishes.Count > 0 ? wishes.Min(w => w.Date) : LocalTime.LocalDate(earliest, zone);
                var window = wishes.FirstOrDefault(w => w.From is not null);
                for (var date = firstDay.AddDays(wishes.Count > 0 ? 1 : 0);
                     date <= firstDay.AddDays(Options.SearchDays) && proposals.Count < Options.MaxProposals;
                     date = date.AddDays(1))
                {
                    var context = await booking.LoadContextAsync(locationId, treatmentId, date, moving, ct);
                    if (context is null)
                    {
                        break;
                    }

                    var day = new ResourcePlanner(rules.Apply(context)).FreeSlots(date, Step, employee).Where(s => s.Start >= earliest && Open(s)).ToList();
                    var preferred = window?.From is { } wanted
                        ? day.MinBy(s => Math.Abs((TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(s.Start, zone).DateTime) - wanted).TotalMinutes))
                        : day.FirstOrDefault();
                    if (preferred is not null)
                    {
                        proposals.Add(preferred);
                    }
                }
            }

            return new SlotSearch(exact, [.. proposals.DistinctBy(p => p.Start)]);
        }
    }

    /// <summary>Freie Zeiten nahe an der Wunschzeit, mindestens eine halbe Stunde auseinander, damit die Auswahl etwas bringt.</summary>
    private List<AvailableSlot> Spread(IEnumerable<AvailableSlot> slots, DateTimeOffset target)
    {
        var picked = new List<AvailableSlot>();
        foreach (var slot in slots.OrderBy(s => Math.Abs((s.Start - target).TotalMinutes)))
        {
            if (picked.Count >= Options.MaxProposals)
            {
                break;
            }

            if (picked.All(p => Math.Abs((p.Start - slot.Start).TotalMinutes) >= 30))
            {
                picked.Add(slot);
            }
        }

        return picked;
    }

    /// <summary>Kanäle, deren Nachrichten eine Buchungsplattform schickt: der Gast ist nicht der Absender.</summary>
    internal static bool IsPlatform(BookingChannel channel) => channel is BookingChannel.Treatwell or BookingChannel.Platform;

    /// <summary>
    /// Nummer, unter der die Buchung einer Plattform gemerkt ist. Bei anderen Portalen mit der Absender-Regel, damit zwei Portale
    /// mit gleicher Nummer sich nicht treffen.
    /// </summary>
    internal static string ExternalIdOf(InboundMail mail, string reference) =>
        mail.Channel == BookingChannel.Platform
            ? $"{mail.SenderRuleId}:{TreatwellMail.Normalized(reference)}"
            : TreatwellMail.Normalized(reference);

    /// <summary>
    /// Ohne Absender-Regel: eine Mail, die nach der Buchung eines Portals aussieht. Antworten auf eigene Vorschläge, von der Rezeption zur
    /// Anfrage erklärte Mails und Postfächer ohne Mustererkennung zählen nicht.
    /// </summary>
    private async Task<bool> IsUnknownPortalAsync(InboundMail mail, CancellationToken ct) =>
        mail is { Channel: BookingChannel.Email, HandledAsRequest: false }
        && PlatformMail.LooksLikeBooking(mail.From, mail.Body)
        && await FindPreviousRequestAsync(mail, ct) is null
        && (await ReadingOfAsync(mail, ct)).Recognition != PatternRecognition.Off;

    /// <summary>Auch ohne Regel ist eine Mail von Treatwell keine Gastanfrage: sie geht zum Prüfen an die Rezeption.</summary>
    private static bool IsTreatwellSender(InboundMail mail) =>
        mail.Channel == BookingChannel.Email && SenderRules.DefaultTreatwellDomains.Any(domain => SenderRules.Specificity(domain, mail.From) > 0);

    /// <summary>Sieht ohne Absender-Regel nach einer Portal-Buchung aus: nie buchen und nie antworten.</summary>
    private static void HoldUnknownPortal(InboundMail mail)
    {
        mail.HeldAsPortal = true;
        mail.Status = InboundMailStatus.NeedsReview;
        mail.Note = Truncate("Sieht nach einer Buchung über ein Portal aus. Legen Sie unter Verwaltung › Kontakt › Postfach & Nummern eine "
            + $"Absender-Regel für {SenderRules.AddressOf(mail.From)} an, dann liest die Terminannahme solche Mails selbst.", 2000);
    }

    /// <summary>Einstellung des Postfachs, in dem die Mail ankam; sonst lesen Regeln und das serverweite Modell.</summary>
    private async Task<(PatternRecognition Recognition, PatternModel Model)> ReadingOfAsync(InboundMail mail, CancellationToken ct) =>
        mail.MailboxId is { } id && await mailboxes.FindAsync(id, ct) is { } box
            ? (box.PatternRecognition, box.PatternModel)
            : (PatternRecognition.RulesAndAi, PatternModel.Default);

    /// <summary>
    /// Notiz am Termin einer Plattform-Buchung. Bei anderen Portalen steht die Vorauszahlung nur hier: Kassa und Buchhaltung kennen sie nicht.
    /// </summary>
    internal static string AppointmentNote(InboundMail mail) =>
        $"{ChannelName(mail.Channel)}-Buchung {mail.PlatformReference}"
        + (mail is { Channel: BookingChannel.Platform, PlatformPayment: PlatformPayment.Prepaid }
            ? $" · {PaymentText(mail.PlatformPayment, mail.PrepaidAmount, "das Portal")}"
            : "");

    /// <summary>
    /// Mail eines Buchungsportals: lesen (KI, sonst Regeln), dann eine gültige Neubuchung sofort in den Kalender eintragen, auch wenn der Gast noch
    /// keinem Kunden sicher zugeordnet ist (ADR 0062). Kollidiert die Zeit, wird nichts eingetragen und die Rezeption entscheidet.
    /// </summary>
    private async Task ProcessPlatformAsync(InboundMail mail, SenderRule? rule, CancellationToken ct)
    {
        var treatwell = mail.Channel == BookingChannel.Treatwell;
        var portal = ChannelName(mail.Channel);
        mail.Language = "de";
        // An eine Plattform geht nie etwas, auch kein Entwurf aus einer früheren Verarbeitung als Gastanfrage.
        mail.ReplyStatus = ReplyStatus.None;
        mail.ReplyTo = null;
        mail.ReplySubject = null;
        mail.ReplyBody = null;
        // Ohne Regel wird bei keiner Plattform etwas gebucht, verschoben oder storniert.
        if (rule is null)
        {
            mail.Status = InboundMailStatus.NeedsReview;
            mail.Note = treatwell
                ? "Für Treatwell gibt es keine Absender-Regel. Die Buchung wurde nicht automatisch eingetragen; legen Sie unter "
                    + "Verwaltung › Kontakt › Postfach & Nummern eine Regel an."
                : "Die Absender-Regel für dieses Portal gibt es nicht mehr. Bitte die Buchung selbst übernehmen.";
            return;
        }

        var box = await ReadingOfAsync(mail, ct);
        if (box.Recognition == PatternRecognition.Off)
        {
            mail.Status = InboundMailStatus.NeedsReview;
            mail.Note = "An diesem Postfach ist das Lesen von Portal-Mails ausgeschaltet. Bitte die Buchung selbst übernehmen.";
            return;
        }

        var homeZone = LocalTime.Zone(await db.Locations.AsNoTracking().OrderBy(l => l.Name).Select(l => l.TimeZone).FirstOrDefaultAsync(ct) ?? "Europe/Vienna");
        var reading = await reader.ReadAsync(
            new PlatformMailRequest(mail.Subject, mail.Body, mail.ReceivedAt, homeZone, treatwell, box.Recognition == PatternRecognition.RulesAndAi, box.Model), ct);
        if (reading.Booking is not { } parsed)
        {
            mail.Status = InboundMailStatus.NeedsReview;
            mail.Note = Truncate($"{(treatwell ? "Treatwell" : "Portal")}-Mail nicht eindeutig gelesen. {reading.Problem} Bitte die Buchung selbst übernehmen.", 2000);
            return;
        }

        var prepaid = parsed.Payment == PlatformPayment.Prepaid ? parsed.Total : null;
        mail.Kind = parsed.Kind;
        mail.PlatformReference = Truncate(parsed.Reference, 200);
        mail.PlatformPayment = parsed.Payment;
        mail.PrepaidAmount = prepaid;
        mail.Summary = Truncate($"{portal} {parsed.Reference}: {parsed.Service ?? "?"} am {parsed.Date:dd.MM.yyyy} {parsed.Time:HH\\:mm}, "
            + $"{parsed.Customer ?? "Gast"} · {PaymentText(parsed.Payment, prepaid, portal)} · gelesen mit {reading.Method}", 2000);

        // Ohne bestätigten Absender könnte jeder Termine anlegen oder stornieren, indem er sich als Plattform ausgibt.
        var holds = rule.Handling == SenderHandling.Hold;
        var holdBack = rule.Handling == SenderHandling.Suggest
            ? $"Absender-Regel „{rule.Pattern}“: nur als Vorschlag. Die Buchung wurde nicht automatisch eingetragen."
            : !mail.SenderVerified
                ? $"Absender nicht bestätigt (SPF/DKIM). Die Mail wurde nicht automatisch übernommen; bitte im {portal}-Konto prüfen."
                : null;

        var externalId = ExternalIdOf(mail, mail.PlatformReference!);
        var existing = await db.ChannelBookings.FirstOrDefaultAsync(b => b.Channel == mail.Channel && b.ExternalId == externalId, ct);

        if (!parsed.KindConfirmed)
        {
            holdBack ??= "Die Absage oder Änderung steht nur im Betreff.";
        }

        var change = parsed.Kind is InboundMailKind.TreatwellCancellation or InboundMailKind.TreatwellChange;
        // Eine Vormerkung entscheidet die Rezeption: Absage und Änderung wirken nicht von selbst, gleich was die Regel inzwischen sagt.
        if (change && existing?.AppointmentId is { } heldId
            && await db.Appointments.AsNoTracking()
                .Where(a => a.Id == heldId && a.HeldSince != null && a.Status != AppointmentStatus.Cancelled)
                .Select(a => (DateTimeOffset?)a.Start).FirstOrDefaultAsync(ct) is { } heldStart)
        {
            var what = parsed.Kind == InboundMailKind.TreatwellCancellation ? "abgesagt" : "geändert";
            mail.AppointmentId = heldId;
            mail.HeldStart = heldStart;
            mail.Proposals = [];
            mail.Status = InboundMailStatus.NeedsReview;
            mail.Note = Truncate($"{portal} hat die vorgemerkte Buchung {parsed.Reference} {what}. Bitte im Kalender freigeben bzw. verschieben. {holdBack}".Trim(), 2000);
            return;
        }

        if (change && holds)
        {
            holdBack ??= $"Absender-Regel „{rule.Pattern}“: nur vormerken. Änderungen und Absagen wirken nicht von selbst.";
        }

        // Ohne bekannten Termin würde eine Änderung einen zweiten anlegen (Buchung von früher, Muster der Regel geändert).
        if (parsed.Kind == InboundMailKind.TreatwellChange && existing?.AppointmentId is null)
        {
            holdBack ??= "Der bisherige Termin zu dieser Änderung ist nicht bekannt. Bitte im Kalender prüfen.";
        }

        if (parsed.Kind == InboundMailKind.TreatwellCancellation)
        {
            if (existing?.AppointmentId is not { } toCancel)
            {
                mail.Status = InboundMailStatus.NeedsReview;
                mail.Note = $"Stornierung für {portal}-Buchung {parsed.Reference}, die Buchung ist aber nicht im Kalender.";
                return;
            }

            mail.AppointmentId = toCancel;
            if (await db.Appointments.AnyAsync(a => a.Id == toCancel && a.Status == AppointmentStatus.Cancelled, ct))
            {
                mail.Status = InboundMailStatus.Ignored;
                mail.Note = "Der Termin war schon freigegeben.";
                return;
            }

            if (holdBack is not null)
            {
                mail.Status = InboundMailStatus.NeedsReview;
                mail.Note = $"{portal} hat die Buchung {parsed.Reference} abgesagt. {holdBack} Bitte den Termin im Kalender prüfen und selbst stornieren.";
                return;
            }

            // Vor dem Storno gelesen: Schlüge das Lesen danach fehl, fände der nächste Versuch den Termin schon storniert, und der Vermerk ginge verloren.
            var paid = (await deposits.ForAppointmentsAsync([toCancel], ct)).GetValueOrDefault(toCancel);
            var cancelled = await booking.CancelAsync(toCancel, $"Storniert über {portal} ({parsed.Reference})", ct);
            (mail.Status, mail.Note) = cancelled is BookingOutcome.Success
                ? (InboundMailStatus.Cancelled, paid is null ? null : DepositKeptNote(paid))
                : (InboundMailStatus.NeedsReview, "Stornierung konnte nicht eingetragen werden.");
            return;
        }

        if (parsed.Reminder && existing is null)
        {
            mail.Status = InboundMailStatus.NeedsReview;
            mail.Note = $"Erinnerung an die {portal}-Buchung {parsed.Reference}, die Buchung ist aber nicht im Kalender. Bitte prüfen.";
            return;
        }

        if (parsed.Kind == InboundMailKind.TreatwellBooking && existing is not null)
        {
            mail.AppointmentId = existing.AppointmentId;
            // Absage und Änderung zählen nur eindeutig: ist sonst davon die Rede, entscheidet die Rezeption.
            (mail.Status, mail.Note) = !parsed.Reminder && TreatwellMail.MentionsChange(mail.Subject, mail.Body)
                ? (InboundMailStatus.NeedsReview, $"{portal}-Buchung {parsed.Reference} ist schon übernommen, die Mail nennt aber eine Änderung oder Absage. Bitte prüfen.")
                : (InboundMailStatus.Ignored, $"{portal}-Buchung {parsed.Reference} ist schon übernommen.");
            return;
        }

        if (parsed.ServiceCount > 1)
        {
            mail.Status = InboundMailStatus.NeedsReview;
            mail.Note = $"{portal}-Buchung {parsed.Reference} enthält {parsed.ServiceCount} Behandlungen. Mehrere Behandlungen in einer Buchung trägt die Terminannahme nicht selbst ein; "
                + "bitte die Termine selbst eintragen.";
            return;
        }

        var resolved = await ResolveTreatwellAsync(parsed, mail.Channel, mail.MailboxId, ct);
        if (resolved.Problem is { } problem)
        {
            mail.Status = InboundMailStatus.NeedsReview;
            mail.Note = problem;
            mail.LocationId = resolved.Location?.Id;
            mail.TreatmentId = resolved.Treatment?.Id;
            return;
        }

        var (location, treatment, employeeId) = (resolved.Location!, resolved.Treatment!, resolved.EmployeeId);
        mail.LocationId = location.Id;
        mail.TreatmentId = treatment.Id;
        mail.GuestEmail = Truncate(parsed.Email?.Trim().ToLowerInvariant(), 320);
        mail.GuestPhone = Truncate(parsed.Phone?.Trim(), 50);
        (mail.GuestFirstName, mail.GuestLastName) = SplitName(parsed.Customer);
        var zone = LocalTime.Zone(location.TimeZone);
        var start = LocalTime.ToUtc(parsed.Date!.Value, parsed.Time!.Value, zone);

        if (holdBack is not null)
        {
            // Nur als Vorschlag: die gewünschte Zeit steht (wenn frei) ganz vorn, die Rezeption trägt sie mit einem Klick ein.
            var offer = await FindSlotsAsync(location.Id, treatment.Id, employeeId, [new RequestedTime(parsed.Date.Value, parsed.Time, null)],
                mail.ReceivedAt, zone, [], CustomerRules.None, ct);
            IEnumerable<AvailableSlot> slots = offer.Exact is { } exact ? [exact, .. offer.Proposals.Where(p => p.Start != exact.Start)] : offer.Proposals;
            mail.Proposals = [.. slots.Take(Options.MaxProposals).OrderBy(p => p.Start)];
            mail.Status = InboundMailStatus.NeedsReview;
            mail.Note = Truncate($"{portal}-Buchung {parsed.Reference}: {holdBack}", 2000);
            return;
        }

        BookingOutcome outcome;
        TreatwellGuest? guest = null;
        if (existing?.AppointmentId is { } toMove)
        {
            // Treatwell hat den Termin verschoben: dieselbe Buchung bewegen statt neu anlegen.
            outcome = await booking.MoveAsync(toMove, new MoveAppointmentRequest(start, employeeId, null, null), ct);
            if (outcome is BookingOutcome.Rejected && employeeId is not null)
            {
                outcome = await booking.MoveAsync(toMove, new MoveAppointmentRequest(start, null, null, null), ct);
            }
        }
        else
        {
            guest = await ResolveTreatwellGuestAsync(mail, ct);
            if (await SeemsBookedAsync(mail, guest.Customer.Id, externalId, start, ct))
            {
                await DropNewGuestAsync(mail, guest, ct);
                mail.Status = InboundMailStatus.NeedsReview;
                mail.Note = $"{portal}-Buchung {parsed.Reference}: Dieser Termin scheint schon eingetragen zu sein. Bitte im Kalender prüfen.";
                return;
            }

            mail.CustomerId = guest.Customer.Id;
            var request = new AppointmentRequest(location.Id, treatment.Id, guest.Customer.Id, start, employeeId, null, null,
                AppointmentNote(mail));
            // Kassa und Buchhaltung kennen nur „Über Treatwell bezahlt“: andere Portale bekommen keine Zahlungsart.
            var platform = treatwell ? new PlatformBooking(parsed.Payment, prepaid, AcceptPending: true) : null;
            var source = Source(mail.Channel);
            outcome = await booking.BookAsync(request, ct, source: source, platform: platform);
            // Die Person auf Treatwell ist belegt: andere Person mit gleicher Qualifikation, anderer Raum.
            if (outcome is BookingOutcome.Rejected && employeeId is not null)
            {
                outcome = await booking.BookAsync(request with { EmployeeId = null }, ct, source: source, platform: platform);
            }
        }

        switch (outcome)
        {
            case BookingOutcome.Success success:
                // Beim Vormerken bleibt die Nachricht „Eingegangen“, bis der Termin vorgemerkt ist: das Merken der Nummer speichert schon,
                // und der Posteingang zeigte sie dazwischen als eingetragen, den Termin ohne Vormerkung.
                if (!holds)
                {
                    mail.Status = InboundMailStatus.Booked;
                }

                mail.AppointmentId = success.Appointment.Id;
                mail.CustomerId = success.Appointment.CustomerId;
                mail.AcceptInPlatformPending = treatwell && existing is null;
                mail.Note = guest is { Provisional: true } ? ProvisionalNote : null;
                if (!treatwell && parsed.Payment == PlatformPayment.Prepaid)
                {
                    mail.Note = Truncate($"{PaymentText(parsed.Payment, prepaid, portal)}. An der Kassa ist das nicht vermerkt: bitte nicht erneut kassieren. {mail.Note}".Trim(), 2000);
                }

                if (existing is null)
                {
                    await ClaimAsync(mail, parsed.Reference, externalId, success.Appointment.Id, ct);
                }

                // Nach einem doppelten Schlüssel ist der Termin schon wieder storniert.
                if (holds && mail.Status == InboundMailStatus.Received)
                {
                    await HoldPlatformBookingAsync(mail, success.Appointment, portal, ct);
                }

                break;

            case BookingOutcome.Rejected rejected:
                // Doppelbelegung: nichts eintragen. Die Buchung steht bei Treatwell schon fest, die Rezeption muss dort umbuchen oder absagen.
                await DropNewGuestAsync(mail, guest, ct);
                var offer = await FindSlotsAsync(location.Id, treatment.Id, null,
                    [new RequestedTime(parsed.Date.Value, parsed.Time, null)], mail.ReceivedAt, zone, [], CustomerRules.None, ct);
                mail.Proposals = [.. offer.Proposals.Take(Options.MaxProposals).OrderBy(p => p.Start)];
                mail.Status = InboundMailStatus.NeedsReview;
                mail.Note = Truncate(await CollisionNoteAsync(parsed, portal, location.Id, treatment, start, rejected.Reason, zone, moved: existing is not null, ct), 2000);
                break;

            default:
                await DropNewGuestAsync(mail, guest, ct);
                mail.Status = InboundMailStatus.NeedsReview;
                var reason = outcome is BookingOutcome.Invalid invalid ? $" {invalid.Message}" : "";
                mail.Note = Truncate($"{portal}-Buchung {parsed.Reference} konnte nicht eingetragen werden.{reason} Bitte im Kalender prüfen.", 2000);
                break;
        }
    }

    /// <summary>„Im Kalender vormerken“: der eben gebuchte Termin wartet als Vormerkung (ADR 0083) auf die Rezeption, die sofort erinnert wird.</summary>
    private async Task HoldPlatformBookingAsync(InboundMail mail, AppointmentDto appointment, string portal, CancellationToken ct)
    {
        if (await booking.MarkHeldAsync(appointment.Id, mail.Id, ct, remindNow: true) is not BookingOutcome.Success)
        {
            mail.Status = InboundMailStatus.NeedsReview;
            mail.Note = $"{portal}-Buchung {mail.PlatformReference} steht im Kalender, ließ sich aber nicht vormerken. Bitte den Termin prüfen.";
            return;
        }

        mail.Status = InboundMailStatus.Proposed;
        mail.HeldStart = appointment.Start;
        mail.Note = Truncate($"{HeldNote(portal)} {mail.Note}".Trim(), 2000);
    }

    private static string HeldNote(string portal) => $"Über {portal} gebucht, im Kalender vorgemerkt. Bitte bestätigen oder freigeben.";

    /// <summary>Nach dem Bestätigen: der Vormerk-Satz fällt weg, Hinweise zur Zahlung und zum Gast bleiben.</summary>
    internal static string? NoteAfterHold(InboundMail mail) =>
        IsPlatform(mail.Channel) && mail.Note?.Replace(HeldNote(ChannelName(mail.Channel)), "", StringComparison.Ordinal).Trim() is { Length: > 0 } rest
            ? rest
            : null;

    /// <summary>Derselbe Gast hat zu dieser Zeit schon einen Termin, oder dieselbe Nummer ist unter einem anderen Schlüssel gemerkt.</summary>
    private async Task<bool> SeemsBookedAsync(InboundMail mail, Guid guestId, string externalId, DateTimeOffset start, CancellationToken ct)
    {
        var number = TreatwellMail.Normalized(mail.PlatformReference!);
        var suffix = "%:" + LikeLiteral(number);
        var (first, last) = (LikeLiteral(mail.GuestFirstName ?? ""), LikeLiteral(mail.GuestLastName ?? ""));
        return await db.ChannelBookings.AnyAsync(b => b.ExternalId != externalId && (b.ExternalId == number || EF.Functions.ILike(b.ExternalId, suffix)), ct)
            || await db.Appointments.AnyAsync(a => a.Start == start && a.Status != AppointmentStatus.Cancelled
                && (a.CustomerId == guestId || (last != "" && db.Customers.Any(c =>
                    c.Id == a.CustomerId && EF.Functions.ILike(c.FirstName, first) && EF.Functions.ILike(c.LastName, last)))), ct);
    }

    internal const string ProvisionalNote = "Wer ist das? Der Gast ist vorläufig angelegt, der Termin steht schon im Kalender. Bitte einen Vorschlag zuordnen oder den Gast bewusst als neu bestätigen.";

    /// <summary>Wie der Gast bezahlt, für Zusammenfassung und Anzeige: „Vorab über Treatwell bezahlt: 35,00 €“ oder „Zahlt vor Ort“.</summary>
    internal static string PaymentText(PlatformPayment payment, decimal? prepaid, string portal = "Treatwell") => payment switch
    {
        PlatformPayment.Prepaid => prepaid is { } amount ? $"Vorab über {portal} bezahlt: {EuroText(amount)}" : $"Vorab über {portal} bezahlt",
        PlatformPayment.OnSite => "Zahlt vor Ort",
        _ => "Zahlung unbekannt",
    };

    /// <summary>Das Storno über ein Buchungsportal läuft ohne Rückfrage; der Vermerk sagt dem Team, dass die Anzahlung noch beim Spa liegt (T-274).</summary>
    private static string DepositKeptNote(PaidDepositSummary paid)
    {
        var amount = paid.Currency == "EUR" ? EuroText(paid.Amount) : $"{paid.Amount.ToString("N2", CultureInfo.GetCultureInfo("de-CH"))} {paid.Currency}";
        return $"Die bezahlte Anzahlung von {amount} ist nicht erstattet. Zum Erstatten am stornierten Termin „Anzahlung retournieren“ wählen (Inhaber und Manager).";
    }

    internal static string EuroText(decimal amount) => $"{amount.ToString("N2", CultureInfo.GetCultureInfo("de-AT"))} €";

    /// <summary>„kollidiert mit …“: wer die Zeit belegt, damit die Rezeption in Treatwell umbuchen oder absagen kann.</summary>
    private async Task<string> CollisionNoteAsync(PlatformMailBooking parsed, string portal, Guid locationId, Treatment treatment, DateTimeOffset start,
        BookingRejected rejected, TimeZoneInfo zone, bool moved, CancellationToken ct)
    {
        var end = start.AddMinutes(treatment.DurationMinutes);
        // Nennt der Planer bestimmte Personen, Räume oder Geräte, zählen deren Termine; sonst ist das ganze Team oder jeder Raum belegt.
        var resources = rejected.Conflicts.Select(c => c.ResourceId).ToList();
        var anyResource = resources.Count == 0 || resources.Contains(Guid.Empty);
        var blocking = await db.Appointments.AsNoTracking().Include(a => a.Customer).Include(a => a.Treatment)
            .Where(a => a.LocationId == locationId && a.Status != AppointmentStatus.Cancelled && a.BlockedFrom < end && start < a.BlockedUntil
                && (anyResource || resources.Contains(a.EmployeeId) || resources.Contains(a.RoomId) || (a.EquipmentId != null && resources.Contains(a.EquipmentId.Value))))
            .OrderBy(a => a.Start).ThenBy(a => a.Customer.LastName).ThenBy(a => a.Customer.FirstName).ThenBy(a => a.Treatment.Name).ThenBy(a => a.Id)
            .Take(2).ToListAsync(ct);
        string Local(DateTimeOffset at, string format) => TimeZoneInfo.ConvertTime(at, zone).ToString(format, CultureInfo.InvariantCulture);
        var with = blocking.Count > 0
            ? string.Join(" und ", blocking.Select(a => $"dem Termin von {$"{a.Customer.FirstName} {a.Customer.LastName}".Trim()} ({a.Treatment.Name}, {Local(a.Start, "HH:mm")}–{Local(a.End, "HH:mm")})"))
            : rejected.Message;
        var what = moved
            ? $"{portal} hat die Buchung {parsed.Reference} auf {Local(start, "dd.MM.yyyy HH:mm")} verschoben"
            : $"{portal}-Buchung {parsed.Reference} ({Local(start, "dd.MM.yyyy HH:mm")})";
        return $"{what} kollidiert mit {with}. {(portal == "Treatwell" ? "In Treatwell" : "Im Portal")} umbuchen oder absagen.";
    }

    private sealed record TreatwellGuest(Customer Customer, bool Created, bool Provisional);

    /// <summary>
    /// Kunde der Treatwell-Buchung: sicher erkannt, von der Rezeption bestätigt, neu angelegt (kein Kandidat) oder, solange Kandidaten offen sind,
    /// vorläufig angelegt mit „Zuordnung offen“ (der Termin blockt die Zeit trotzdem).
    /// </summary>
    private async Task<TreatwellGuest> ResolveTreatwellGuestAsync(InboundMail mail, CancellationToken ct)
    {
        if (mail is { CustomerConfirmed: true, CustomerId: { } confirmed }
            && await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == confirmed && c.DeletedAt == null, ct) is { } chosen)
        {
            return new TreatwellGuest(chosen, false, false);
        }

        var match = await matcher.MatchAsync(MatchRequest(mail), ct);
        if (match.Certain is { } certain)
        {
            mail.CustomerId = certain.Id;
            mail.CustomerConfirmed = true;
            mail.CustomerCandidates = [];
            return new TreatwellGuest(certain, false, false);
        }

        if (match.Candidates.Count > 0)
        {
            var provisional = NewCustomer(mail, time.GetUtcNow());
            provisional.AssignmentOpen = true;
            provisional.Note = $"Aus {ChannelName(mail.Channel)} angelegt, Zuordnung offen";
            db.Customers.Add(provisional);
            await db.SaveChangesAsync(ct);
            mail.CustomerId = provisional.Id;
            mail.CustomerConfirmed = false;
            mail.CustomerCandidates = [.. match.Candidates];
            return new TreatwellGuest(provisional, true, true);
        }

        return new TreatwellGuest(await CreateCustomerAsync(mail, ct), true, false);
    }

    /// <summary>Die Buchung ist gescheitert: den eben dafür angelegten Gast wieder entfernen (er hat nichts anderes).</summary>
    private async Task DropNewGuestAsync(InboundMail mail, TreatwellGuest? guest, CancellationToken ct)
    {
        if (guest is not { Created: true })
        {
            return;
        }

        if (db.Entry(guest.Customer).State != EntityState.Detached)
        {
            db.Entry(guest.Customer).State = EntityState.Detached;
        }

        await db.Customers.Where(c => c.Id == guest.Customer.Id).ExecuteDeleteAsync(ct);
        mail.CustomerId = null;
        mail.CustomerConfirmed = false;
        mail.CustomerCandidates = [];
    }

    /// <summary>
    /// Die Rezeption hat den vorläufig angelegten Treatwell-Gast einem Kunden zugeordnet: die Termine dieser Buchung wandern auf ihn, der
    /// vorläufige Gast wird entfernt, sofern er sonst nichts hat (Termine, Rechnungen, Belege); sonst bleibt er stehen und die Nachricht sagt es.
    /// Ist <paramref name="chosenId"/> der vorläufige Gast selbst, gilt er danach als bewusst neu angelegt. Liefert einen Fehlertext oder <c>null</c>.
    /// </summary>
    public async Task<string?> RelinkTreatwellGuestAsync(InboundMail mail, Guid provisionalId, Guid chosenId, CancellationToken ct)
    {
        string? note = null;
        if (provisionalId != chosenId)
        {
            var appointmentIds = new List<Guid>();
            if (mail.AppointmentId is { } own)
            {
                appointmentIds.Add(own);
            }

            if (mail.PlatformReference is { } reference)
            {
                var externalId = ExternalIdOf(mail, reference);
                appointmentIds.AddRange((await db.ChannelBookings.AsNoTracking()
                    .Where(b => b.Channel == mail.Channel && b.ExternalId == externalId && b.AppointmentId != null)
                    .Select(b => b.AppointmentId!.Value).ToListAsync(ct)).Except(appointmentIds));
            }

            foreach (var id in appointmentIds)
            {
                switch (await booking.ReassignCustomerAsync(id, chosenId, ct))
                {
                    case BookingOutcome.Rejected rejected:
                        return rejected.Reason.Message;
                    case BookingOutcome.NotFound notFound:
                        return $"{notFound.What} nicht gefunden.";
                }
            }

            var inUse = await db.Appointments.AnyAsync(a => a.CustomerId == provisionalId, ct)
                || await db.Bills.AnyAsync(b => b.CustomerId == provisionalId, ct)
                || await db.Receipts.AnyAsync(r => r.CustomerId == provisionalId, ct);
            if (!inUse)
            {
                try
                {
                    await db.Customers.Where(c => c.Id == provisionalId).ExecuteDeleteAsync(ct);
                }
                catch (Exception ex) when (ex is DbUpdateException or PostgresException)
                {
                    inUse = true;
                }
            }

            if (inUse)
            {
                await db.Customers.Where(c => c.Id == provisionalId).ExecuteUpdateAsync(s => s
                    .SetProperty(c => c.AssignmentOpen, false)
                    .SetProperty(c => c.Note, $"Aus {ChannelName(mail.Channel)} angelegt; die Buchung gehört zu einem anderen Kunden"), ct);
                note = $"Der vorläufig angelegte {ChannelName(mail.Channel)}-Gast bleibt bestehen, weil er noch Termine oder Belege hat. Bitte in der Kundenliste prüfen.";
            }
        }
        else
        {
            await db.Customers.Where(c => c.Id == chosenId).ExecuteUpdateAsync(s => s
                .SetProperty(c => c.AssignmentOpen, false)
                .SetProperty(c => c.Note, $"Aus {ChannelName(mail.Channel)} angelegt"), ct);
        }

        mail.CustomerId = chosenId;
        mail.CustomerConfirmed = true;
        mail.CustomerCandidates = [];
        mail.Note = note;
        await SaveMailAsync(mail, ct);
        return null;
    }

    private sealed record TreatwellTarget(Location? Location, Treatment? Treatment, Guid? EmployeeId, string? Problem);

    private async Task<TreatwellTarget> ResolveTreatwellAsync(PlatformMailBooking parsed, BookingChannel channel, Guid? mailboxId, CancellationToken ct)
    {
        var mappings = await db.ChannelMappings.AsNoTracking().Where(m => m.Channel == channel).ToListAsync(ct);
        Guid? Mapped(ChannelMappingKind kind, string? name) =>
            name is null ? null : mappings.FirstOrDefault(m => m.Kind == kind && m.NormalizedName == Normalize(name))?.TargetId;

        var locations = await db.Locations.AsNoTracking().ToListAsync(ct);
        var location = Mapped(ChannelMappingKind.Location, parsed.Venue) is { } locationId
            ? locations.FirstOrDefault(l => l.Id == locationId)
            : parsed.Venue is { } venue
                ? locations.Where(l => venue.Contains(l.Name, StringComparison.OrdinalIgnoreCase) || l.Name.Contains(venue, StringComparison.OrdinalIgnoreCase)).MaxBy(l => l.Name.Length)
                : null;
        // Nennt das Portal keinen bekannten Standort, gilt wie bei Gastanfragen der des Postfachs.
        var mailboxLocationId = location is null && mailboxId is { } id ? await mailboxes.LocationOfAsync(id, ct) : null;
        location ??= locations.FirstOrDefault(l => l.Id == mailboxLocationId) ?? (locations.Count == 1 ? locations[0] : null);

        var treatments = await db.Treatments.AsNoTracking().Where(t => t.IsActive).ToListAsync(ct);
        var treatment = Mapped(ChannelMappingKind.Treatment, parsed.Service) is { } treatmentId
            ? treatments.FirstOrDefault(t => t.Id == treatmentId)
            : parsed.Service is { } service
                ? treatments.FirstOrDefault(t => Normalize(t.Name) == Normalize(service))
                  ?? treatments.Where(t => service.Contains(t.Name, StringComparison.OrdinalIgnoreCase)).MaxBy(t => t.Name.Length)
                : null;

        var employees = await db.Employees.AsNoTracking().Where(e => e.IsActive).ToListAsync(ct);
        var employeeId = Mapped(ChannelMappingKind.Employee, parsed.Staff)
            ?? (parsed.Staff is { } staff
                ? employees.FirstOrDefault(e => Normalize(e.DisplayName) == Normalize(staff)
                    || e.DisplayName.StartsWith($"{staff.Trim()} ", StringComparison.OrdinalIgnoreCase)
                    || (e.PreferredName is { } preferred && Normalize(preferred) == Normalize(staff)))?.Id
                : null);

        var problem =
            location is null ? $"Standort „{parsed.Venue}“ unbekannt. {(channel == BookingChannel.Treatwell ? "Unter Treatwell-Zuordnungen eintragen." : "Bitte den Termin selbst eintragen.")}"
            : treatment is null ? $"Leistung „{parsed.Service}“ unbekannt. {(channel == BookingChannel.Treatwell ? "Unter Treatwell-Zuordnungen der passenden Behandlung zuordnen." : "Bitte den Termin selbst eintragen.")}"
            : parsed.Date is null || parsed.Time is null ? $"Datum oder Uhrzeit der {ChannelName(channel)}-Buchung nicht lesbar."
            : null;
        return new TreatwellTarget(location, treatment, employeeId, problem);
    }

    /// <summary>Merkt sich die Treatwell-Nummer; kommt dieselbe Buchung parallel zweimal, wird die zweite wieder storniert.</summary>
    private async Task ClaimAsync(InboundMail mail, string reference, string externalId, Guid appointmentId, CancellationToken ct)
    {
        db.ChannelBookings.Add(new ChannelBooking
        {
            Channel = mail.Channel,
            ExternalId = externalId,
            AppointmentId = appointmentId,
            InboundMailId = mail.Id,
            CreatedAt = time.GetUtcNow(),
        });
        try
        {
            await SaveMailAsync(mail, ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: UniqueViolation })
        {
            db.ChangeTracker.Clear();
            var reason = mail.Channel == BookingChannel.Treatwell ? SystemCancelReasons.TreatwellDuplicate : SystemCancelReasons.PortalDuplicate;
            await booking.CancelAsync(appointmentId, $"{reason} {reference}", ct);
            mail.Status = InboundMailStatus.Ignored;
            mail.Note = $"{ChannelName(mail.Channel)}-Buchung {reference} ist schon übernommen.";
        }
    }

    /// <summary>Kunde der Nachricht (nur sicher oder bestätigt) bestimmen und Kandidaten für die Rezeption an der Mail merken.</summary>
    private async Task<Customer?> ResolveCustomerAsync(InboundMail mail, List<InboundMail> conversation, bool fromReception, CancellationToken ct)
    {
        // Die jüngste frühere Nachricht, bei der ein Gast bestätigt ist oder „Wer ist das?“ offen ist.
        var earlier = conversation.LastOrDefault(m => m.CustomerConfirmed || (m.CustomerId is null && m.CustomerCandidates.Count > 0));

        // Schon bestätigt (Rezeption, Wiederholung nach einem Fehler) oder im Anschluss an eine bestätigte Nachricht desselben Absenders.
        var known = mail is { CustomerConfirmed: true, CustomerId: { } own } ? own
            : !fromReception && earlier is { CustomerConfirmed: true, CustomerId: { } inherited } ? inherited
            : (Guid?)null;
        if (known is { } id && await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id && c.DeletedAt == null, ct) is { } existing)
        {
            mail.CustomerId = existing.Id;
            mail.CustomerConfirmed = true;
            mail.CustomerCandidates = [];
            return existing;
        }

        if (fromReception)
        {
            // „Neu vorschlagen“ ordnet nichts neu zu: die Vorschläge und eine gelöste Zuordnung bleiben, wie die Rezeption sie hinterlassen hat.
            mail.CustomerId = null;
            mail.CustomerConfirmed = false;
            return null;
        }

        var match = await matcher.MatchAsync(MatchRequest(mail), ct);
        mail.CustomerId = match.Certain?.Id;
        mail.CustomerConfirmed = match.Certain is not null;
        // Findet diese Nachricht niemanden, bleibt die offene Frage der früheren stehen (ADR 0061).
        mail.CustomerCandidates = match.Certain is not null ? []
            : match.Candidates.Count > 0 ? [.. match.Candidates]
            : [.. earlier?.CustomerCandidates ?? []];
        return match.Certain;
    }

    /// <summary>Was über den Absender bekannt ist: Adresse bzw. Nummer des Absenders, von der KI gelesene Nummer und Name.</summary>
    internal static CustomerMatchRequest MatchRequest(InboundMail mail)
    {
        var (first, last) = SplitName(SenderName(mail));
        var shortMessage = IsShortMessage(mail.Channel);
        var claimed = ClaimedAddress(mail);
        return new CustomerMatchRequest(
            shortMessage ? null : IsPlatform(mail.Channel) ? mail.GuestEmail : claimed ?? mail.From,
            shortMessage ? mail.From : null,
            mail.GuestPhone,
            mail.GuestFirstName ?? first,
            mail.GuestLastName ?? last,
            EmailUnconfirmed: claimed is not null);
    }

    /// <summary>
    /// Abweichende Antwortadresse einer Gastnachricht (Kontaktformular). Portale zählen nicht: bei ihnen entscheiden Absender-Regel und
    /// Angaben der Buchung.
    /// </summary>
    internal static string? ClaimedAddress(InboundMail mail) => IsPlatform(mail.Channel) ? null : mail.ReplyToAddress;

    /// <summary>Name aus „From“; bei abweichender Antwortadresse ist das der Name des Formulars und nicht der des Gasts.</summary>
    private static string? SenderName(InboundMail mail) => ClaimedAddress(mail) is null ? mail.FromName : null;

    internal const string WhoIsThisNote = "Wer ist das? Der Absender ist keinem Kunden sicher zuzuordnen. Bitte einen Vorschlag zuordnen oder bewusst neu anlegen; gebucht wird erst danach.";

    private async Task<Customer> CreateCustomerAsync(InboundMail mail, CancellationToken ct)
    {
        var customer = NewCustomer(mail, time.GetUtcNow());
        db.Customers.Add(customer);
        await db.SaveChangesAsync(ct);
        mail.CustomerId = customer.Id;
        mail.CustomerConfirmed = true;
        mail.CustomerCandidates = [];
        return customer;
    }

    /// <summary>Neuer Kunde aus der Anfrage: bei Mails mit Adresse, bei SMS, WhatsApp und Anruf mit Telefonnummer.</summary>
    internal static Customer NewCustomer(InboundMail mail, DateTimeOffset now)
    {
        var shortMessage = IsShortMessage(mail.Channel);
        var (first, last) = SplitName(SenderName(mail));
        var platform = IsPlatform(mail.Channel);
        var address = ClaimedAddress(mail) ?? mail.ReplyTo ?? mail.From;
        return new Customer
        {
            FirstName = mail.GuestFirstName ?? first ?? (platform ? $"{ChannelName(mail.Channel)}-Gast" : shortMessage ? "Gast" : address.Split('@')[0]),
            LastName = mail.GuestLastName ?? last ?? "",
            Email = shortMessage ? null : Truncate(platform ? mail.GuestEmail : address, 256),
            Phone = shortMessage ? Truncate(mail.From, 50) : mail.GuestPhone,
            Note = $"Aus {ChannelName(mail.Channel)} angelegt",
            CreatedFromChannel = mail.Channel,
            CreatedAt = now,
        };
    }

    internal static bool IsShortMessage(BookingChannel channel) => channel is BookingChannel.Sms or BookingChannel.WhatsApp or BookingChannel.Phone;

    /// <summary>Quelle des Termins im Kalender: der Kanal, über den die Anfrage kam.</summary>
    internal static AppointmentSource Source(BookingChannel channel) => channel switch
    {
        BookingChannel.Sms => AppointmentSource.Sms,
        BookingChannel.WhatsApp => AppointmentSource.WhatsApp,
        BookingChannel.Phone => AppointmentSource.Phone,
        BookingChannel.Treatwell => AppointmentSource.Treatwell,
        BookingChannel.Platform => AppointmentSource.Platform,
        _ => AppointmentSource.Email,
    };

    /// <summary>Kanal im Änderungsverlauf: der Kanal, über den die Anfrage kam.</summary>
    internal static ChangeChannel ChangeChannelOf(BookingChannel channel) => channel switch
    {
        BookingChannel.Sms => ChangeChannel.Sms,
        BookingChannel.WhatsApp => ChangeChannel.WhatsApp,
        BookingChannel.Phone => ChangeChannel.Phone,
        BookingChannel.Treatwell => ChangeChannel.Treatwell,
        BookingChannel.Platform => ChangeChannel.Platform,
        _ => ChangeChannel.Mail,
    };

    internal static string ChannelName(BookingChannel channel) => channel switch
    {
        BookingChannel.Sms => "SMS",
        BookingChannel.WhatsApp => "WhatsApp",
        BookingChannel.Phone => "Anruf",
        BookingChannel.Treatwell => "Treatwell",
        BookingChannel.Platform => "Buchungsportal",
        _ => "Mail",
    };

    /// <summary>
    /// Verschiebungswunsch mit gefundenem Termin: freie Zeiten für dieselbe Behandlung am selben Standort, nach den Wunschzeiten aus der
    /// Nachricht, sonst ab morgen um die gewohnte Uhrzeit; zuerst bei derselben Person. Verschoben wird erst, wenn die Rezeption eine Zeit wählt.
    /// </summary>
    private async Task ProposeMoveAsync(InboundMail mail, IReadOnlyList<RequestedTime> wishes, DateTimeOffset now, CancellationToken ct)
    {
        now = NotInThePast(now);
        mail.Proposals = [];
        var appointment = mail.AppointmentId is { } id
            ? await db.Appointments.AsNoTracking().Include(a => a.Treatment).FirstOrDefaultAsync(a => a.Id == id, ct)
            : null;
        if (appointment is null)
        {
            return;
        }

        var location = await db.Locations.AsNoTracking().FirstAsync(l => l.Id == appointment.LocationId, ct);
        var zone = LocalTime.Zone(location.TimeZone);
        var usual = TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(appointment.Start, zone).DateTime);
        var search = wishes.Count > 0 ? wishes : [new RequestedTime(LocalTime.LocalDate(now, zone).AddDays(1), usual, null)];
        var rules = await CustomerRules.LoadAsync(db, appointment.CustomerId, ct);
        var found = await FindSlotsAsync(location.Id, appointment.TreatmentId, appointment.EmployeeId, search, now.AddMinutes(Options.MinLeadMinutes), zone,
            [.. mail.RejectedStarts, appointment.Start], rules, ct, appointment.Id);
        var proposals = (found.Exact is { } exact ? [exact, .. found.Proposals.Where(p => p.Start != exact.Start)] : found.Proposals)
            .Take(Options.MaxProposals).OrderBy(p => p.Start).ToList();
        mail.Proposals = proposals;
        mail.Note = proposals.Count > 0
            ? $"{mail.Note} Freie Zeiten zum Verschieben stehen unten; verschoben wird erst mit dem Klick."
            : $"{mail.Note} In den nächsten {Options.SearchDays} Tagen ist für {appointment.Treatment.Name} nichts frei.";
    }

    /// <summary>
    /// Für die Rezeption: Absage oder Verschiebung mit dem nächsten Termin des Gasts. Die Mail merkt sich diesen Termin, damit die
    /// Rezeption ihn mit einem Klick storniert oder auf eine vorgeschlagene Zeit verschiebt; beides geschieht nie ohne sie.
    /// </summary>
    private async Task<string> ForwardNoteAsync(InboundMail mail, Customer? customer, DateOnly? namedDay, CancellationToken ct)
    {
        List<Appointment> booked = customer is null ? [] : await db.Appointments.AsNoTracking().Include(a => a.Treatment)
            .Where(a => a.CustomerId == customer.Id && a.Status == AppointmentStatus.Booked && a.Start > time.GetUtcNow())
            .OrderBy(a => a.Start).ToListAsync(ct);
        var next = booked.FirstOrDefault();
        // Nennt die Nachricht einen Tag, an dem genau ein kommender Termin liegt, ist dieser gemeint.
        if (namedDay is { } day && mail.Kind is InboundMailKind.Cancellation or InboundMailKind.Reschedule)
        {
            var zones = await db.Locations.AsNoTracking().ToDictionaryAsync(l => l.Id, l => l.TimeZone, ct);
            if (booked.Where(a => LocalTime.LocalDate(a.Start, LocalTime.Zone(zones[a.LocationId])) == day).Take(2).ToList() is [var named])
            {
                next = named;
            }
        }

        var upcoming = customer is null && mail.CustomerCandidates.Count > 0
            ? WhoIsThisNote
            : "Kein kommender Termin gefunden.";
        if (next is not null)
        {
            var location = await db.Locations.AsNoTracking().FirstAsync(l => l.Id == next.LocationId, ct);
            var start = TimeZoneInfo.ConvertTime(next.Start, LocalTime.Zone(location.TimeZone));
            var label = next == booked[0] ? "Nächster Termin" : "Termin am genannten Tag";
            upcoming = $"{label}: {next.Treatment.Name} am {start:dd.MM.yyyy} um {start:HH:mm} Uhr, {location.Name}.";
            if (mail.Kind is InboundMailKind.Cancellation or InboundMailKind.Reschedule)
            {
                mail.AppointmentId = next.Id;
                mail.LocationId ??= next.LocationId;
            }
        }

        return mail.Kind switch
        {
            InboundMailKind.Cancellation => $"Gast möchte absagen. {upcoming}",
            InboundMailKind.Reschedule => $"Gast möchte verschieben. {upcoming}",
            InboundMailKind.Question => "Frage des Gasts, bitte beantworten.",
            _ => "Kein Terminwunsch erkannt, bitte ansehen.",
        };
    }

    private async Task DraftAsync(InboundMail mail, ReplyCase replyCase, string guest, string? treatment, string? location,
        DateTime? booked, IReadOnlyList<DateTime> alternatives, IReadOnlyList<string> missing, CancellationToken ct)
    {
        if (mail.ReplyTo is null)
        {
            return;
        }

        var request = new ReplyRequest(
            mail.Language ?? "de", replyCase, guest, mail.Subject, mail.Body, await SpaNameAsync(ct),
            treatment, location, booked, alternatives, missing, IsShortMessage(mail.Channel));
        ReplyDraft draft;
        try
        {
            draft = await assistant.DraftReplyAsync(request, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // Gelesen ist die Nachricht schon, womöglich ist gebucht: statt sie zurückzulegen, gilt der feste Text.
            log.LogWarning(ex, "Kein Antwortentwurf der KI für Mail {MailId}; es gilt der feste Text.", mail.Id);
            draft = await templates.DraftReplyAsync(request, ct);
        }

        mail.ReplySubject = Truncate(draft.Subject, 1000);
        mail.ReplyBody = draft.Body;
        mail.ReplyStatus = ReplyStatus.Draft;

        // Neuer Entwurf: frühere Fassungen gehörten zu anderen Zeiten und lassen sich nicht mehr zurückholen.
        mail.ReplyHistory = [];
        mail.ReplyNotice = null;
    }

    /// <summary>
    /// Frage des Gasts: Antwortvorschlag der KI aus den Angaben des Spas statt „Das Team meldet sich“. Bleibt zur Prüfung bei der
    /// Rezeption; enthält er eine Zahl, die weder in den Angaben noch in der Nachricht steht, gilt der bisherige Entwurf.
    /// </summary>
    private async Task SuggestAnswerAsync(InboundMail mail, string guest, CancellationToken ct)
    {
        if (!answerer.Enabled || mail.ReplyTo is null)
        {
            return;
        }

        try
        {
            var (spa, known) = await facts.DescribeAsync(mail.LocationId, ct);
            var answer = await answerer.AnswerAsync(new QuestionRequest(
                mail.Language ?? "de", guest, mail.Subject, mail.Body, spa, known, IsShortMessage(mail.Channel)), ct);
            if (answer is not { Answerable: true, Body: { Length: > 0 and <= MaxSuggestion } body }
                || !SpaFacts.OnlyKnownNumbers(body, $"{known}\n{mail.Subject}\n{mail.Body}"))
            {
                return;
            }

            mail.ReplyBody = body.Trim();
            mail.Note = SuggestedNote;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "Kein Antwortvorschlag der KI für Mail {MailId}.", mail.Id);
        }
    }

    internal const string SuggestedNote = "Frage des Gasts. Die KI hat aus Öffnungszeiten, Behandlungen und Preisen eine Antwort vorgeschlagen: bitte prüfen und senden.";

    private const int MaxSuggestion = 4000;

    /// <summary>Der BookingService leert bei einer Kollision den Change-Tracker; dann die Mail wieder anhängen.</summary>
    private async Task SaveMailAsync(InboundMail mail, CancellationToken ct)
    {
        if (db.Entry(mail).State == EntityState.Detached)
        {
            db.InboundMails.Update(mail);
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Wie der Gast in der Antwort angesprochen wird. Deutsch mit Anrede und Titel nach dem Land des Standorts der Anfrage („Frau Mag. Huber“,
    /// ohne Standort Österreich); sonst und ohne Kundendatensatz der Name aus der Mail. Nie der Rufname (ADR 0064).
    /// </summary>
    private async Task<string> GuestNameAsync(InboundMail mail, Customer? customer, CancellationToken ct)
    {
        if (customer is not null && (mail.Language ?? "de") == "de")
        {
            var timeZone = await db.Locations.Where(l => l.Id == mail.LocationId).Select(l => l.TimeZone).FirstOrDefaultAsync(ct);
            return Mail.GuestName.Of(customer, timeZone).GreetingName;
        }

        return customer is not null ? $"{customer.FirstName} {customer.LastName}".Trim()
            : $"{mail.GuestFirstName} {mail.GuestLastName}".Trim() is { Length: > 0 } name ? name
            : SenderName(mail) ?? "";
    }

    private static string MissingText(string language, string what, IEnumerable<string> options)
    {
        var list = string.Join(", ", options);
        return (language, what) switch
        {
            ("de", "treatment") => $"welche Behandlung Sie möchten ({list})",
            ("de", _) => $"an welchem Standort ({list})",
            ("fr", "treatment") => $"le soin souhaité ({list})",
            ("fr", _) => $"le lieu souhaité ({list})",
            ("it", "treatment") => $"il trattamento desiderato ({list})",
            ("it", _) => $"la sede desiderata ({list})",
            (_, "treatment") => $"which treatment you would like ({list})",
            _ => $"which location you prefer ({list})",
        };
    }

    internal static string Normalize(string name) => string.Join(' ', name.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static (string? First, string? Last) SplitName(string? name)
    {
        var parts = PersonNames.WithoutTitles(name).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length switch
        {
            0 => (null, null),
            1 => (parts[0], null),
            _ => (string.Join(' ', parts[..^1]), parts[^1]),
        };
    }

    /// <summary>Name ohne Titel; leer wird null. Titel gehören nie in Vor- oder Nachnamen des Gasts (ADR 0064).</summary>
    private static string? WithoutTitles(string? name) => PersonNames.WithoutTitles(name) is { Length: > 0 } clean ? clean : null;

    private static string? Truncate(string? value, int length) => value is null || value.Length <= length ? value : value[..length];
}
