namespace AispaStudio.Contracts;

/// <summary>Art des eigenen Postfachs eines Spas.</summary>
public enum MailboxKind
{
    Imap,
    Graph,
}

/// <summary>Verschlüsselung der IMAP-Verbindung.</summary>
public enum MailboxSecurity
{
    SslOnConnect,
    StartTls,

    /// <summary>Nur für lokale Test-Postfächer.</summary>
    None,
}

/// <summary>Ob und wie die Terminannahme Mails von Buchungsportalen in einem Postfach liest.</summary>
public enum PatternRecognition
{
    /// <summary>Portal-Mails werden nicht gelesen; sie gehen an die Rezeption.</summary>
    Off,

    /// <summary>Nur der Regel-Leser; die KI sieht die Portal-Mail nicht.</summary>
    RulesOnly,

    /// <summary>KI, geprüft gegen die Regeln; ohne KI nur die Regeln.</summary>
    RulesAndAi,
}

/// <summary>Welches Modell die Portal-Mails eines Postfachs liest.</summary>
public enum PatternModel
{
    /// <summary>Das serverweit eingerichtete Modell.</summary>
    Default,

    /// <summary>Nur Claude; ohne Schlüssel lesen die Regeln.</summary>
    Claude,

    /// <summary>Nur das lokale Modell; ist keines eingerichtet, lesen die Regeln.</summary>
    Local,
}

/// <summary>Ein Postfach des Spas für die Terminannahme. Das Passwort bzw. Client-Geheimnis wird nie zurückgegeben.</summary>
/// <param name="Name">Bezeichnung des Postfachs, je Spa eindeutig.</param>
/// <param name="LocationId">Standort, den Anfragen aus diesem Postfach bekommen, wenn sie keinen nennen.</param>
/// <param name="Address">Adresse des Postfachs, bei Graph zugleich das Postfach, das gelesen wird.</param>
/// <param name="DirectoryTenantId">Nur Graph: Verzeichnis (Tenant) in Microsoft Entra.</param>
/// <param name="HasSecret">Ein Passwort bzw. Geheimnis ist gespeichert.</param>
/// <param name="LastCheckedAt">Letzter Abruf, erfolgreich oder nicht.</param>
/// <param name="LastError">Fehler beim letzten Abruf; leer, wenn er geklappt hat.</param>
/// <param name="SendReplies">Antworten und Erinnerungen gehen aus diesem Postfach (IMAP: über <paramref name="SmtpHost"/>, Graph: mit Mail.Send).</param>
/// <param name="SmtpHost">Nur IMAP: Server für den Versand, angemeldet mit demselben Benutzer und Passwort.</param>
/// <param name="LastSendError">Fehler beim letzten Versand aus dem Postfach; leer, wenn er geklappt hat.</param>
/// <param name="SaveSentCopy">Nur IMAP: gesendete Mails zusätzlich im Ordner „Gesendet“ ablegen (bei Gmail aus, Gmail tut das selbst).</param>
/// <param name="SentFolder">Ordner für die Kopie; leer heißt: den als „Gesendet“ gekennzeichneten Ordner bzw. einen üblichen Namen suchen.</param>
/// <param name="PatternRecognition">Ob und wie Mails von Buchungsportalen aus diesem Postfach gelesen werden.</param>
/// <param name="PatternModel">Welches Modell dabei liest, wenn die KI mitliest.</param>
/// <param name="State">Zustand in einem Wert: ausgeschaltet, in Ordnung, Abruf oder Versand gescheitert, auffällig still.</param>
/// <param name="LastCheck">Ergebnis des letzten „Jetzt prüfen“ je Schritt; leer, solange nicht geprüft.</param>
/// <param name="LastTestMail">Stand der letzten Testmail; leer, wenn noch keine angefordert wurde.</param>
/// <param name="LastMailAt">Eingangszeit der letzten übernommenen Mail.</param>
/// <param name="ConsecutiveFailures">Gescheiterte Abrufe hintereinander; ab zwei gibt es eine Meldung.</param>
/// <param name="SendFailures">Gescheiterte Versandversuche hintereinander; ab zwei gibt es eine Meldung.</param>
/// <param name="Today">Zahlen von heute in der Zeitzone des Standorts.</param>
/// <param name="SenderCheckReady">Absender lassen sich prüfen: eine Serverkennung ist gelernt oder der Betreiber hat eine hinterlegt.</param>
public sealed record SpaMailboxDto(
    Guid Id,
    string Name,
    MailboxKind Kind,
    string Address,
    bool Enabled,
    string? Host,
    int Port,
    MailboxSecurity Security,
    string? UserName,
    string Folder,
    string? ProcessedFolder,
    string? DirectoryTenantId,
    string? ClientId,
    bool HasSecret,
    DateTimeOffset? LastCheckedAt,
    string? LastError,
    bool SendReplies,
    string? SmtpHost,
    int SmtpPort,
    MailboxSecurity SmtpSecurity,
    string? LastSendError,
    bool SaveSentCopy,
    string? SentFolder,
    Guid? LocationId = null,
    PatternRecognition PatternRecognition = PatternRecognition.RulesAndAi,
    PatternModel PatternModel = PatternModel.Default,
    MailboxState State = MailboxState.Off,
    MailboxCheckDto? LastCheck = null,
    MailboxTestMailDto? LastTestMail = null,
    DateTimeOffset? LastMailAt = null,
    int ConsecutiveFailures = 0,
    int SendFailures = 0,
    MailboxTodayDto? Today = null,
    string? AuthServerId = null,
    string? Warning = null,
    DateTimeOffset? LastSuccessAt = null,
    bool SenderCheckReady = false);

/// <summary>Zustand eines Postfachs für die Maske.</summary>
public enum MailboxState
{
    Off,
    Ok,
    ReceiveFailed,
    SendFailed,
    Quiet,
}

/// <summary>Schritt der Prüfung eines Postfachs, in dieser Reihenfolge.</summary>
public enum MailboxCheckStep
{
    Server,
    SignIn,
    Folder,
    Send,

    /// <summary>Ob sich Absender von Mails in diesem Postfach bestätigen lassen.</summary>
    SenderCheck,
}

public enum MailboxStepResult
{
    Ok,
    Failed,
    Skipped,

    /// <summary>Noch nicht prüfbar, kein Fehler: die Absenderprüfung vor der ersten Testmail.</summary>
    Open,
}

/// <param name="Message">Bei <c>Failed</c> was nicht geht und wie man es behebt, bei <c>Open</c> wann geprüft wird.</param>
public sealed record MailboxStepDto(MailboxCheckStep Step, MailboxStepResult Result, string? Message = null);

public sealed record MailboxCheckDto(DateTimeOffset CheckedAt, IReadOnlyList<MailboxStepDto> Steps);

/// <summary>Testmail des Postfachs an sich selbst.</summary>
/// <param name="SentAt">Leer, solange die Mail noch nicht gesendet ist oder der Versand gescheitert ist.</param>
/// <param name="ReceivedAt">Vom Abruf erkannt; leer, solange sie nicht angekommen ist.</param>
/// <param name="Error">Warum der Versand gescheitert ist.</param>
public sealed record MailboxTestMailDto(DateTimeOffset? SentAt, DateTimeOffset? ReceivedAt, string? Error);

/// <summary>Nachrichten eines Postfachs von heute.</summary>
public sealed record MailboxTodayDto(int Received, int Booked, int ToReview);

/// <summary>Nur den Abruf eines Postfachs ein- oder ausschalten.</summary>
public sealed record MailboxEnabledInput(bool Enabled);

/// <summary>Meldung zu einem Postfach oder einer WhatsApp-Verbindung für die Seitenleiste „Meldungen“.</summary>
/// <param name="IsError">Abruf oder Versand scheitert; sonst ein Hinweis (lange keine Mail).</param>
/// <param name="MailboxId">Kennung des Postfachs bzw. der WhatsApp-Verbindung.</param>
/// <param name="IsWhatsApp">Die Meldung gehört zu einer WhatsApp-Verbindung.</param>
/// <param name="CanManage">false: ohne Recht „Firmendaten pflegen“, ein Satz ohne Aktion.</param>
public sealed record MailboxAlertDto(Guid MailboxId, bool IsError, string Text, bool IsWhatsApp = false, bool CanManage = true);

/// <summary>Vorbelegung der Serverfelder für einen Anbieter.</summary>
/// <param name="ImapHost">Leer beim eigenen Server und bei Microsoft 365.</param>
/// <param name="Note">Was vor der Anmeldung zu tun ist, z. B. ein App-Passwort.</param>
public sealed record MailProviderDto(
    string Name,
    MailboxKind Kind,
    string? ImapHost,
    int? ImapPort,
    MailboxSecurity? ImapSecurity,
    string? SmtpHost,
    int? SmtpPort,
    MailboxSecurity? SmtpSecurity,
    string? Note);

/// <param name="Secret">IMAP-Passwort oder Graph-Client-Geheimnis; leer lassen, um das gespeicherte zu behalten.</param>
/// <param name="PatternRecognition">Ob und wie Mails von Buchungsportalen gelesen werden; leer lässt den gespeicherten Wert (neu: Regeln und KI).</param>
/// <param name="PatternModel">Modell für Portal-Mails; leer lässt den gespeicherten Wert (neu: das serverweit eingerichtete).</param>
public sealed record SpaMailboxInput(
    MailboxKind Kind,
    string Address,
    bool Enabled,
    string? Host,
    int Port,
    MailboxSecurity Security,
    string? UserName,
    string? Folder,
    string? ProcessedFolder,
    string? DirectoryTenantId,
    string? ClientId,
    string? Secret,
    bool SendReplies = false,
    string? SmtpHost = null,
    int SmtpPort = 587,
    MailboxSecurity SmtpSecurity = MailboxSecurity.StartTls,
    bool SaveSentCopy = true,
    string? SentFolder = null,
    string? Name = null,
    Guid? LocationId = null,
    PatternRecognition? PatternRecognition = null,
    PatternModel? PatternModel = null);

/// <summary>Anbieter einer WhatsApp-Verbindung.</summary>
public enum WhatsAppProvider
{
    Meta,
    Twilio,
}

/// <summary>Eine WhatsApp-Verbindung des Spas. Zugangstoken, App-Geheimnis und Auth-Token werden nie zurückgegeben.</summary>
/// <param name="LocationId">Standort, den Anfragen über diese Nummer bekommen, wenn sie keinen nennen.</param>
/// <param name="PhoneNumber">Nummer im Format E.164.</param>
/// <param name="PhoneNumberId">Nur Meta: Phone-Number-ID.</param>
/// <param name="AccountSid">Nur Twilio: Account SID.</param>
/// <param name="HasAccessToken">Ein Zugangstoken (Meta) bzw. Auth-Token (Twilio) ist gespeichert.</param>
/// <param name="HasAppSecret">Nur Meta: Ein App-Geheimnis ist gespeichert.</param>
/// <param name="WebhookUrl">Adresse, die Sie beim Anbieter als Webhook eintragen; leer ohne öffentliche Adresse des Servers.</param>
/// <param name="VerifyToken">Nur Meta: Prüfschlüssel, den Sie beim Webhook eintragen.</param>
/// <param name="LastCheckedAt">Letzte Prüfung der Verbindung.</param>
/// <param name="LastCheckOk">Ergebnis der letzten Prüfung; leer, solange nicht geprüft.</param>
/// <param name="LastError">Fehler bei der letzten Prüfung; leer, wenn sie geklappt hat.</param>
/// <param name="LastReceivedAt">Letzte angenommene Nachricht eines Gasts.</param>
/// <param name="LastSendError">Fehler beim letzten Versand über diese Verbindung; leer nach einem Erfolg.</param>
/// <param name="LastSendErrorAt">Zeitpunkt dieses Fehlers.</param>
/// <param name="LastRejectedAt">Letzter Aufruf des Anbieters, den der Server wegen falscher Signatur abgewiesen hat.</param>
/// <param name="HasPublicAddress">false: Der Server hat keine öffentliche HTTPS-Adresse, es gibt keine Webhook-Adresse.</param>
public sealed record WhatsAppAccountDto(
    Guid Id,
    string Name,
    Guid? LocationId,
    WhatsAppProvider Provider,
    string PhoneNumber,
    string? PhoneNumberId,
    string? AccountSid,
    bool HasAccessToken,
    bool HasAppSecret,
    string? WebhookUrl,
    string? VerifyToken,
    bool Enabled,
    DateTimeOffset? LastCheckedAt,
    bool? LastCheckOk,
    string? LastError,
    DateTimeOffset? LastReceivedAt = null,
    string? LastSendError = null,
    DateTimeOffset? LastSendErrorAt = null,
    DateTimeOffset? LastRejectedAt = null,
    bool HasPublicAddress = true);

/// <param name="AccessToken">Zugangstoken (Meta) bzw. Auth-Token (Twilio); leer lassen, um das gespeicherte zu behalten.</param>
/// <param name="AppSecret">Nur Meta: App-Geheimnis; leer lassen, um das gespeicherte zu behalten.</param>
public sealed record WhatsAppAccountInput(
    string? Name,
    Guid? LocationId,
    WhatsAppProvider Provider,
    string? PhoneNumber,
    string? PhoneNumberId,
    string? AccountSid,
    string? AccessToken,
    string? AppSecret);

/// <summary>Eine Nummer oder Adresse, über die Gäste dieses Spa erreichen. Vergeben vom Betreiber, weil die Nummern in seinem Anbieterkonto liegen.</summary>
/// <param name="Address">Nummer im Format E.164 oder Mailadresse.</param>
/// <param name="SenderId">Kennung beim Anbieter, falls nötig (Meta: Phone-Number-ID für den Versand).</param>
public sealed record IntakeRouteDto(Guid Id, BookingChannel Channel, string Address, string? SenderId);

/// <summary>Betreiber: Nummer oder Adresse einem Spa zuordnen.</summary>
public sealed record IntakeRouteInput(Guid TenantId, BookingChannel Channel, string Address, string? SenderId);

/// <summary>Betreiber: Zuordnung mit Spa.</summary>
public sealed record OperatorIntakeRouteDto(Guid Id, Guid TenantId, BookingChannel Channel, string Address, string? SenderId);

/// <summary>Betreiber: was in der Queue hängen geblieben ist, über alle Spas.</summary>
/// <param name="DeadLetters">Nachrichten in der Fehlerablage: fehlgeschlagen, niemand führt sie mehr aus.</param>
/// <param name="UnreceiptedDeposits">Bezahlte Anzahlungen, die länger als die Wartezeit des Nachholjobs keinen Beleg haben.</param>
/// <param name="UnissuedVouchers">Bezahlte Online-Gutscheine, die länger als die Wartezeit nicht ausgestellt sind.</param>
/// <param name="PendingRefunds">Erstattungen, die länger als die Wartezeit laufen.</param>
/// <param name="StuckNoShowFees">Ausfallgebühren, die länger als die Wartezeit belastet werden oder deren Ausgang unklar ist.</param>
public sealed record OperatorQueueHealth(int DeadLetters, int UnreceiptedDeposits, int UnissuedVouchers, int PendingRefunds, int StuckNoShowFees = 0);

/// <summary>Betreiber: ein Spa mit dem Stand seines Postfachs und seinen Nummern.</summary>
/// <param name="MailboxAddress">Das erste Postfach mit Fehler, sonst das erste nach Bezeichnung; leer, wenn keines eingerichtet ist.</param>
/// <param name="MailboxError">Fehler dieses Postfachs beim letzten Abruf oder Versand.</param>
/// <param name="LockedAt">Gesperrt seit; leer, wenn das Spa arbeiten kann.</param>
/// <param name="Plan">Abo-Stufe; schaltet die Webmodule frei (ADR 0015).</param>
/// <param name="MailboxCount">Anzahl der eingerichteten Postfächer.</param>
public sealed record OperatorSpaDto(
    Guid Id,
    string Name,
    string Country,
    DateTimeOffset CreatedAt,
    int Locations,
    string? MailboxAddress,
    bool MailboxEnabled,
    DateTimeOffset? MailboxCheckedAt,
    string? MailboxError,
    IReadOnlyList<IntakeRouteDto> Routes,
    DateTimeOffset? LockedAt,
    string? LockReason,
    SubscriptionPlan Plan,
    int MailboxCount,
    int MailboxErrorCount);

/// <summary>Betreiber: Spa sperren.</summary>
/// <param name="Reason">Grund, wie ihn das Team des Spas sieht (z. B. „Vertrag beendet, bitte melden Sie sich bei uns.“).</param>
public sealed record OperatorLockInput(string? Reason);

/// <summary>Betreiber: Abo-Stufe eines Spas setzen, z. B. nach Vertragsabschluss oder -änderung.</summary>
public sealed record OperatorPlanInput(SubscriptionPlan Plan);
