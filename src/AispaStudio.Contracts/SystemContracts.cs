namespace AispaStudio.Contracts;

/// <summary>Stand des Starts: Migration der Datenbank und (in der Entwicklung) Einspielen des Beispiel-Spas.</summary>
public enum StartupPhase
{
    Migrating,
    Seeding,
    Ready,
    Failed,
}

/// <summary>Startzustand mit Text für die Anzeige, z. B. „Beispiel-Spa wird eingerichtet (seit 12 s)“ oder der Fehler.</summary>
public sealed record StartupInfo(StartupPhase Phase, string Text)
{
    /// <summary>Text bei bereitem Start ohne Hinweis; ein anderer Text bei <see cref="StartupPhase.Ready"/> ist ein Hinweis (T-091).</summary>
    public const string ReadyText = "Bereit";
}

/// <summary>Zustand des Servers, z. B. für die Statusanzeige in Web und Windows-App. Ohne <c>Startup</c> (älterer Server) gilt: bereit.</summary>
public sealed record SystemStatus(string Version, string Environment, DateTimeOffset ServerTime, StartupInfo? Startup = null);

/// <summary>
/// Wo die Web-Oberfläche liegt, wenn nicht unter der Adresse des Servers selbst: in der Entwicklung bei Vite (vom Aspire-AppHost
/// vorgegeben). Leer, wenn der Server sie selbst ausliefert oder keine kennt. Die Windows-App lädt dort die Hilfe und nennt dort die Seite „Anmelden“.
/// </summary>
public sealed record TeamWebInfo(string? Url);

/// <summary>Anfrage an den Server, eine Nachricht asynchron über die Queue zu verarbeiten.</summary>
public sealed record PingRequest(string Message);

/// <summary>Antwort auf <see cref="PingRequest"/>: die Nachricht ist angenommen, das Ergebnis kommt per SignalR.</summary>
public sealed record PingAccepted(Guid PingId);

/// <summary>Ergebnis einer asynchron verarbeiteten <see cref="PingRequest"/>, per SignalR an die Clients gesendet.</summary>
public sealed record PongEvent(Guid PingId, string Message, DateTimeOffset ProcessedAt);

/// <summary>
/// Betriebsart und eingeschaltete Webmodule der Installation (ADR 0041). Oberflächen blenden ausgeschaltete Module aus;
/// der Server antwortet dort mit 404.
/// </summary>
/// <param name="Standalone">Einzelplatz-Betrieb mit lokaler Datenbank und klassischer Benutzerverwaltung.</param>
/// <param name="OnlineBooking">Kundenbereich: Online-Buchung, Kundenkonten, Warteliste online, Gutscheinkauf, Kartenhinterlegung.</param>
/// <param name="BookingIntake">Terminannahme per Mail, SMS, WhatsApp, Anruf und Buchungsplattformen.</param>
/// <param name="Assistant">KI-Assistent.</param>
/// <param name="Reminders">Terminerinnerungen.</param>
/// <param name="Rebooking">Erinnerung an die nächste Behandlung.</param>
/// <param name="Benchmark">Vergleich mit anderen Spas.</param>
/// <param name="Dashboard">Dashboard für den Pausenraum: Anzeigen koppeln und die Tafel mit dem Tag (Slice 105).</param>
/// <param name="Plan">Abo-Stufe des angemeldeten Spas (ADR 0015); leer ohne Anmeldung. Die Module oben gelten dann schon für diese Stufe.</param>
/// <param name="Demo">Beispiel-Spa in der eigenen Datenbank <c>aispademo</c> (ADR 0100); die Oberflächen zeigen dann den Hinweis auf Beispieldaten.</param>
public sealed record SystemModules(
    bool Standalone,
    bool OnlineBooking,
    bool BookingIntake,
    bool Assistant,
    bool Reminders,
    bool Rebooking,
    bool Benchmark,
    bool Dashboard,
    SubscriptionPlan? Plan = null,
    bool Demo = false);

/// <summary>
/// Abo-Stufe eines Spas (ADR 0015): Start, Spa, Spa Plus. Sie schaltet zuschaltbare Webmodule frei; der Kern (Kalender, Kassa,
/// Stammdaten, Dienstplan, Berichte) ist in jeder Stufe da.
/// </summary>
public enum SubscriptionPlan
{
    Start,
    Spa,
    SpaPlus,
}

/// <summary>Stand des Abgleichs eines Einzelplatzes mit der zentralen Datenbank (ADR 0041, Schritt 4).</summary>
/// <param name="Enabled">Ob eine zentrale Datenbank dazugeschaltet ist (<c>Sync:CentralConnectionString</c>).</param>
/// <param name="LastRun">Letzter Lauf, erfolgreich oder nicht.</param>
/// <param name="LastError">Fehler des letzten Laufs; leer, wenn er gelang.</param>
/// <param name="PendingChanges">Lokale Änderungen, die noch nicht gesendet sind.</param>
/// <param name="Conflicts">Zeilen, die eine Seite abgelehnt hat und die noch niemand erledigt hat.</param>
public sealed record SyncStatus(bool Enabled, DateTimeOffset? LastRun, string? LastError, long PendingChanges,
    IReadOnlyList<SyncConflict> Conflicts);

/// <summary>Eine beim Abgleich abgelehnte Zeile; sie bleibt lokal erhalten.</summary>
/// <param name="Area">Fachlicher Bereich, z. B. „Termine“ oder „Kunden“.</param>
public sealed record SyncConflict(long Id, string Area, string Table, string RowKey, string Reason, DateTimeOffset DetectedAt);

/// <summary>Zustand des lokalen KI-Modells (ADR 0057).</summary>
public enum LocalAiState
{
    /// <summary>Nicht eingerichtet: <c>Ai:Local:Url</c> ist leer.</summary>
    Off,

    /// <summary>Eingerichtet, der Dienst (z. B. der Ollama-Container) antwortet nicht.</summary>
    Unreachable,

    /// <summary>Dienst läuft, das Modell ist noch nicht geladen.</summary>
    Missing,

    /// <summary>Das Modell wird gerade heruntergeladen.</summary>
    Downloading,

    /// <summary>Bereit.</summary>
    Ready,
}

/// <summary>KI des Servers: Claude über das Internet und das optionale lokale Modell (ADR 0057).</summary>
/// <param name="Claude">Ob Claude eingeschaltet ist (API-Schlüssel gesetzt).</param>
/// <param name="Local">Zustand des lokalen Modells.</param>
/// <param name="LocalModel">Name des lokalen Modells, z. B. <c>gemma3:4b</c>; leer, wenn nicht eingerichtet.</param>
/// <param name="DownloadPercent">Fortschritt beim Herunterladen in Prozent.</param>
/// <param name="LocalError">Letzter Fehler des lokalen Modells, verständlich für die Leitung.</param>
/// <param name="CheckedAt">Wann der Server das lokale Modell zuletzt geprüft hat.</param>
/// <param name="ClaudeModel">Claude-Modell für Texte (<c>Ai:Claude:Model</c>), nur zur Ansicht.</param>
/// <param name="ClaudeModelExtract">Claude-Modell für das Auslesen von Mails, Lieferscheinen und Bögen (<c>Ai:Claude:ModelExtract</c>), nur zur Ansicht.</param>
public sealed record AiStatus(
    bool Claude,
    LocalAiState Local,
    string? LocalModel,
    int? DownloadPercent,
    string? LocalError,
    DateTimeOffset? CheckedAt,
    string? ClaudeModel = null,
    string? ClaudeModelExtract = null);

/// <summary>Woher der Claude-Schlüssel kommt (ADR 0103).</summary>
public enum ClaudeKeySource
{
    /// <summary>Kein Schlüssel.</summary>
    None,

    /// <summary>Einstellung des Servers (<c>Ai:Claude:ApiKey</c>); hat Vorrang, die App kann ihn nicht ändern.</summary>
    Config,

    /// <summary>In der App eingetragen, verschlüsselt beim Spa gespeichert.</summary>
    App,
}

/// <summary>Anbieter der KI zu einem Schlüssel (ADR 0103); wählbar ist nur, was gebaut ist.</summary>
public enum AiProvider
{
    /// <summary>Anthropic (Claude).</summary>
    Anthropic,
}

/// <summary>Stand des Claude-Schlüssels; der Schlüssel selbst kommt nie zurück.</summary>
/// <param name="IsSet">Ob ein Schlüssel gesetzt ist.</param>
/// <param name="Source">Woher er kommt.</param>
/// <param name="Mask">Anfang und letzte vier Zeichen, z. B. <c>sk-ant-…a1b2</c>.</param>
/// <param name="Available">Ob Claude damit eingeschaltet ist; falsch, wenn der Server die KI abschaltet (<c>Ai:Provider=RuleBased</c>).</param>
/// <param name="Provider">Anbieter des Schlüssels.</param>
public sealed record ClaudeKeyStatus(bool IsSet, ClaudeKeySource Source, string? Mask, bool Available, AiProvider Provider = AiProvider.Anthropic);

/// <summary>Neuer Schlüssel eines Anbieters; bei Anthropic beginnt er mit <c>sk-ant-</c>.</summary>
public sealed record ClaudeKeyInput(string ApiKey, AiProvider Provider = AiProvider.Anthropic);

/// <summary>Ergebnis der Prüfung eines Claude-Schlüssels.</summary>
public enum ClaudeKeyCheckOutcome
{
    /// <summary>Claude hat geantwortet.</summary>
    Valid,

    /// <summary>Der Schlüssel wird abgelehnt.</summary>
    Invalid,

    /// <summary>Kein Guthaben oder ein Limit ist erreicht.</summary>
    NoCredit,

    /// <summary>Claude ist nicht erreichbar.</summary>
    Unreachable,
}

/// <summary>Prüfung eines Claude-Schlüssels mit einem kleinen Testaufruf.</summary>
/// <param name="Outcome">Ergebnis.</param>
/// <param name="Message">Verständlicher Satz für die Leitung.</param>
public sealed record ClaudeKeyCheck(ClaudeKeyCheckOutcome Outcome, string Message);

/// <summary>Wofür Claude aufgerufen wurde; Grundlage der Verbrauchsmessung (T-112a).</summary>
public enum AiUsageTask
{
    /// <summary>Terminwunsch aus Mail, SMS oder Anruf lesen.</summary>
    BookingRequest,

    /// <summary>Antwortentwurf an einen Gast.</summary>
    ReplyDraft,

    /// <summary>Antwortentwurf nach Anweisung des Teams überarbeiten.</summary>
    ReplyRevision,

    /// <summary>Nachricht eines Gastes übersetzen.</summary>
    Translation,

    /// <summary>Frage eines Gastes beantworten.</summary>
    GuestQuestion,

    /// <summary>Buchungsmail von Treatwell lesen.</summary>
    Treatwell,

    /// <summary>Lieferschein lesen.</summary>
    DeliveryNote,

    /// <summary>Anamnesebogen auf Papier lesen.</summary>
    Anamnesis,

    /// <summary>Absicht einer Frage im Assistenten erkennen.</summary>
    AssistantIntent,

    /// <summary>Antwort des Assistenten formulieren.</summary>
    AssistantAnswer,

    /// <summary>Tagesbriefing zusammenfassen.</summary>
    BriefingSummary,

    /// <summary>Management-Bericht zusammenfassen.</summary>
    ManagementSummary,

    /// <summary>Management-Auswertung.</summary>
    ManagementAnalysis,

    /// <summary>Text der Erinnerung zum Wiederbuchen.</summary>
    RebookText,

    /// <summary>Frage aus der Online-Buchung; zählt nur für deren Tageslimit, ohne Tokens.</summary>
    OnlineQuestion,
}

/// <summary>Verbrauch von Claude je Aufgabe und Modell, aufsummiert über einen Zeitraum; Tokens, keine Geldbeträge.</summary>
/// <param name="Task">Aufgabe.</param>
/// <param name="Model">Modell, das geantwortet hat, z. B. <c>claude-sonnet-4-6</c>.</param>
/// <param name="Calls">Anzahl der Aufrufe.</param>
/// <param name="InputTokens">Tokens im Eingang, ohne Cache.</param>
/// <param name="OutputTokens">Tokens in der Antwort.</param>
/// <param name="CacheReadTokens">Tokens im Eingang, aus dem Cache gelesen.</param>
/// <param name="CacheWriteTokens">Tokens im Eingang, in den Cache geschrieben.</param>
public sealed record AiUsageRow(AiUsageTask Task, string Model, int Calls, long InputTokens, long OutputTokens, long CacheReadTokens, long CacheWriteTokens);

/// <summary>Kostenlimit je Tag (UTC) und der Stand von heute.</summary>
/// <param name="DailyTokenLimit">Tokens je Tag, Eingang, Ausgang und Cache zusammen; ab diesem Stand ruht Claude.</param>
/// <param name="OnlineDailyQuestions">Fragen je Tag an den Assistenten der Online-Buchung.</param>
/// <param name="TokensToday">Heute verbrauchte Tokens.</param>
/// <param name="OnlineQuestionsToday">Heute gestellte Fragen aus der Online-Buchung.</param>
public sealed record AiLimitStatus(long DailyTokenLimit, int OnlineDailyQuestions, long TokensToday, int OnlineQuestionsToday);

/// <summary>Neues Kostenlimit; 0 schaltet den jeweiligen Weg ab.</summary>
public sealed record AiLimitInput(long DailyTokenLimit, int OnlineDailyQuestions);

/// <summary>Verbrauch von Claude über die letzten Tage, heute eingeschlossen (Tage in UTC).</summary>
/// <param name="Days">Anzahl der Tage.</param>
/// <param name="Rows">Summen je Aufgabe und Modell; leer, wenn nichts gemessen wurde.</param>
public sealed record AiUsageReport(int Days, IReadOnlyList<AiUsageRow> Rows);
