using System.Text.Json.Serialization;

namespace AispaStudio.Contracts;

// ---------- Behandlungskarte und Tagesplan (Therapeuten) ----------

/// <summary>Schritt im „Behandlungsrezept“: was vor der Behandlung vorzubereiten ist; <c>MinutesBefore</c> z. B. 30 für „Steine aufheizen“.</summary>
public sealed record PreparationStepInput(string Text, int? MinutesBefore, Guid? StockItemId = null);

/// <summary>
/// Schritt der Vorbereitung. <c>StockItemId</c>: Lagerartikel, den der Schritt braucht; die Menge je Termin steht schon im Rezept der Behandlung
/// (Material bei den Kosten oder „Zum Termin bereitstellen“) und wird dort abgebucht, nicht hier – so wird nichts doppelt gebucht.
/// <c>Quantity</c> und <c>Unit</c> sind diese Menge zur Anzeige.
/// </summary>
public sealed record PreparationStepDto(
    Guid Id, string Text, int? MinutesBefore, Guid? StockItemId = null, string? StockItemName = null, decimal? Quantity = null, string? Unit = null);

/// <summary>
/// Vorlieben eines Gastes, standortübergreifend. Bewusst keine Gesundheitsdaten: Allergien und Kontraindikationen
/// stehen verschlüsselt im Gesundheitsfragebogen.
/// </summary>
public sealed record CustomerPreferences(
    string? Pressure,
    string? Scent,
    string? RoomTemperature,
    string? Music,
    bool? PrefersQuiet,
    string? FocusAreas,
    string? AvoidAreas,
    string? Other);

/// <summary>Ein Punkt der Vorbereitungs-Todo; <c>DueAt</c> = Behandlungsbeginn minus Vorlauf. <c>Source</c>: Rezept, Vorliebe, Anlass, Notiz.</summary>
public sealed record TodoItem(Guid? StepId, string Text, DateTimeOffset? DueAt, string Source, bool Done)
{
    /// <summary>Wahr beim Schritt „Gerät bereitstellen“: Der Haken läuft über <c>equipment-prepared</c> des Termins statt über einen Rezeptschritt.</summary>
    public bool? IsEquipment { get; init; }
}

public sealed record PastTreatment(DateTimeOffset Start, string TreatmentName, string EmployeeName, string? Note);

/// <summary>
/// Behandlungskarte: alles, was der Therapeut für einen Termin wissen und vorbereiten muss.
/// <c>VisitNumber</c> zählt bisherige Termine des Gastes (ohne Absagen); 1 heißt Erstbesuch.
/// <c>Anamnesis</c>: Stand des Gesundheitsfragebogens, nie dessen Inhalt (dafür der eigene, protokollierte Abruf).
/// <c>HandsOnMinutes</c> und <c>ProcessingMinutes</c>: Einwirkzeit (Schritt 13). Nach so vielen Minuten am Gast ist die Person für die Einwirkzeit frei; 0 heißt keine.
/// <c>CheckAnamnesis</c>: Die Behandlung verlangt „Anamnese prüfen“, und der letzte Bogen des Gastes enthält Angaben; nur ja oder nein.
/// <c>Restock</c>: Raumcheck nach der Behandlung (ADR 0068), nur bei abgeschlossenem Termin mit Material unter der Mindestmenge des Raumschranks.
/// <c>PlaceholderGuest</c>: Nummer eines Gastes ohne Namen; der Termin hat dann noch keine Person: <c>VisitNumber</c> ist 0, ohne Verlauf, Vorlieben, Anlass und
/// Fragebogenstand. <c>CustomerId</c> bleibt die buchende Person.
/// </summary>
public sealed record TreatmentCard(
    Guid AppointmentId,
    DateTimeOffset Start,
    DateTimeOffset End,
    AppointmentStatus Status,
    string TreatmentName,
    int DurationMinutes,
    string RoomName,
    string? EquipmentName,
    string EmployeeName,
    Guid CustomerId,
    string CustomerName,
    int VisitNumber,
    DateTimeOffset? LastVisit,
    string? Occasion,
    string? BookingNote,
    string AnamnesisStatus,
    CustomerPreferences Preferences,
    IReadOnlyList<PastTreatment> History,
    IReadOnlyList<TodoItem> Todo,
    string? FollowUpNote,
    IReadOnlyList<RestockLine>? Restock = null,
    DateTimeOffset? StartedAt = null,
    bool AllergyFlag = false,
    int HandsOnMinutes = 0,
    int ProcessingMinutes = 0,
    bool CheckAnamnesis = false,
    bool HasHealthHints = false,
    int? PlaceholderGuest = null)
{
    /// <summary>Name der Behandlung ohne die Dauer am Ende („Lava-Hot-Stone-Massage (60 Min.)“ wird „Lava-Hot-Stone-Massage“); die Dauer steht in <c>DurationMinutes</c>.</summary>
    public string? DisplayName { get; init; }
}

public sealed record PreparationCheck(bool Done);

/// <summary>Nachbereitung: Notiz für die nächste Behandlung, erscheint auf der Karte der Kollegen.</summary>
public sealed record FollowUpNote(string Note);

public sealed record ShiftDto(DateTimeOffset Start, DateTimeOffset End);

/// <summary>Tagesplan einer Person: Dienste und Behandlungskarten in zeitlicher Reihenfolge; <c>Gaps</c> markiert Raumwechsel.</summary>
public sealed record DayPlanDto(
    Guid EmployeeId,
    string EmployeeName,
    DateOnly Date,
    IReadOnlyList<ShiftDto> Shifts,
    IReadOnlyList<TreatmentCard> Cards,
    IReadOnlyList<string> Hints);

// ---------- Tagesstart (Rezeption) ----------

public sealed record BriefingStaff(Guid EmployeeId, string Name, string State, string? Times);

public sealed record BriefingItem(Guid? AppointmentId, DateTimeOffset? At, string Text)
{
    /// <summary>Derselbe Satz ohne den Namen des Gastes und ohne frei eingegebenen Sperrgrund, für die KI-Zusammenfassung; leer, wenn <see cref="Text"/> keinen nennt. Bleibt im Server.</summary>
    [JsonIgnore]
    public string? TextWithoutGuest { get; init; }
}

/// <summary>
/// Eine aktive Kassa des Standorts im Tagesstart. <c>OpeningCash</c> ist der gezählte Betrag des letzten Tagesabschlusses, leer ohne Abschluss. <c>Currency</c> folgt dem Land der Kasse
/// (CHF in der Schweiz, sonst EUR). <c>Warnings</c> sind die Hinweise der Kasse (z. B. Signatureinheit nicht erreichbar), ohne den Kassennamen davor.
/// </summary>
public sealed record BriefingRegister(Guid RegisterId, string Code, string Currency, decimal? OpeningCash, IReadOnlyList<string> Warnings);
/// <summary>
/// Tagesbriefing eines Standorts. <c>Summary</c> fasst in zwei, drei Sätzen zusammen, worauf heute zu achten ist.
/// <c>Utilization</c> = gebuchte Behandlungsminuten ÷ Dienstminuten in Prozent.
/// <c>AiSummary</c>: Zusammenfassung der KI aus genau diesen Angaben (nur mit KI); solange sie geschrieben wird, ist <c>AiSummaryPending</c> gesetzt.
/// Die Zahlen kommen nie von der KI. <c>AiNotice</c> ist der Hinweis, der neben dem KI-Text stehen muss.
/// <c>Registers</c>: die Kassen mit Anfangsbestand und Hinweisen als Felder; <c>Register</c> bleibt als Text für die KI und ältere Clients.
/// <c>Servings</c>: Summen des Tages zum Bereitstellen („6 Früchteteller: 11:20, 12:40 …“). <c>Reminders</c>: Einträge des Rezeptionshandbuchs, die an diesem Tag
/// als „wichtig – am Tagesstart erinnern“ gelten.
/// </summary>
public sealed record BriefingDto(
    Guid LocationId,
    DateOnly Date,
    string Summary,
    int Appointments,
    int Utilization,
    IReadOnlyList<BriefingStaff> Staff,
    IReadOnlyList<BriefingItem> ActionNeeded,
    IReadOnlyList<BriefingItem> Guests,
    IReadOnlyList<BriefingItem> Rooms,
    IReadOnlyList<BriefingItem> Register,
    string? AiSummary = null,
    bool AiSummaryPending = false,
    string? AiNotice = null,
    IReadOnlyList<ServingTotalDto>? Servings = null,
    IReadOnlyList<HandbookEntryDto>? Reminders = null,
    IReadOnlyList<BriefingRegister>? Registers = null);

// ---------- Management ----------

/// <param name="Previous">Wert im Vergleichszeitraum (<c>CompareFrom</c> bis <c>CompareUntil</c> des Berichts); leer bei Werten ohne Vergleich.</param>
/// <param name="HigherIsBetter">Ob ein höherer Wert gut ist (Umsatz) oder schlecht (No-Show-Quote); leer bei neutralen Werten wie „Offene Gutscheine“.</param>
/// <param name="Group">Überschrift der Gruppe, unter der die Kennzahl steht („Umsatz und Ertrag“, „Auslastung“, „Gäste“, „Ausfälle“); leer bei älteren Aufrufen.</param>
/// <param name="Note">Zusatz zur Kachel; „ganzer Betrieb“ bei „Offene Gutscheine“, wenn der Betrieb mehr als einen Standort hat (Gutscheine gelten betriebsweit); sonst leer.</param>
public sealed record Kpi(string Key, string Label, decimal? Value, decimal? Previous, string Unit, bool? HigherIsBetter = null, string? Group = null, string? Note = null);

public sealed record RevenueLine(string Label, string? CostCenter, decimal Gross, decimal Net);

/// <param name="RevenuePerHour">Netto-Umsatz je Behandlungsstunde; leer ohne das Recht „Berichte mit Beträgen“.</param>
/// <param name="Appointments">Termine der Person im Zeitraum (ohne stornierte und nicht erschienene).</param>
public sealed record EmployeeKpi(Guid EmployeeId, string Name, decimal ShiftHours, decimal TreatmentHours, int Utilization, decimal? RevenuePerHour, int Appointments = 0);

/// <summary>Auslastung eines Raums im Zeitraum: belegte Minuten (mit Vor- und Nachbereitung) ÷ Öffnungsminuten in Prozent, und seine Termine.</summary>
public sealed record RoomKpi(Guid RoomId, string Name, int Utilization, int Appointments);

/// <summary>
/// Gast in der Rangliste eines Zeitraums: abgeschlossene Besuche am Standort und, mit dem Recht „Berichte mit Beträgen“, die Summe seiner Belege dort;
/// <c>Spent</c> ist sonst leer. <c>LastVisit</c> ist der letzte dieser Besuche; leer ohne Besuch im Zeitraum.
/// </summary>
public sealed record GuestKpi(Guid CustomerId, string Name, int Visits, decimal? Spent, DateOnly? LastVisit = null);

/// <param name="NetRevenue">Netto-Umsatz der Behandlung; leer ohne das Recht „Berichte mit Beträgen“. Dann ist die Liste nach Anzahl geordnet.</param>
public sealed record TreatmentKpi(Guid TreatmentId, string Name, int Appointments, decimal? NetRevenue, decimal? MarginPerAppointment);

/// <summary>
/// Wirkung einer Aktion im Zeitraum, aus den Kassenbelegen: kassierte Positionen mit dieser Aktion (Stornos abgezogen), Gäste darauf, davon zum
/// ersten Mal im Spa, gewährter Rabatt und Umsatz brutto nach Rabatt. Rabatt und Umsatz fehlen ohne das Recht „Berichte mit Beträgen“.
/// </summary>
public sealed record PromotionKpi(Guid PromotionId, string Name, int Positions, int Guests, int NewGuests, decimal? Discount, decimal? Revenue);

/// <summary>
/// Ausfälle einer Person oder Behandlung im Zeitraum: nicht erschienene Gäste, Stornos durch den Gast und, getrennt davon, Absagen durch den Betrieb.
/// <c>LostRevenue</c> ist die Summe der Terminpreise (brutto) der No-Shows und Gast-Stornos; leer ohne das Recht „Berichte mit Beträgen“.
/// </summary>
public sealed record LossBreakdown(Guid Id, string Name, int NoShows, int Cancellations, int CancelledByBusiness, decimal? LostRevenue);

/// <summary>Abschnitte des Berichts, auf die eine <see cref="ReportInsight"/> verweist.</summary>
public static class ReportSections
{
    public const string Revenue = "revenue";
    public const string Utilization = "utilization";
    public const string Staff = "staff";
    public const string Guests = "guests";
    public const string Losses = "losses";
}

/// <summary>
/// Eine Auffälligkeit des Berichts („Das fällt auf“): ein Satz mit Wert und Grenzwert. <c>Key</c> benennt die Regel (bei Personen und Behandlungen mit Kennung dahinter),
/// <c>Section</c> den Abschnitt der Einzelheiten (<see cref="ReportSections"/>), <c>HasAmount</c> ob der Text einen Geldbetrag nennt; solche Funde fehlen ohne das Recht „Berichte mit Beträgen“.
/// </summary>
public sealed record ReportInsight(string Key, string Text, string Section, bool HasAmount);

/// <summary>
/// Grenzwerte von „Das fällt auf“ je Standort, alle als ganze Zahlen. Ohne eigene Einstellung gelten die Werte aus <see cref="Default"/>.
/// <c>NoShowRatePercent</c> und <c>CancellationRatePercent</c> (ohne Absagen durch den Betrieb): ab dieser Quote.
/// <c>StaffUtilizationFloorPercent</c> und <c>RoomUtilizationFloorPercent</c>: darunter; <c>StaffUtilizationCeilingPercent</c>: darüber.
/// <c>MarginRateFloorPercent</c>: Deckungsbeitrag darunter; <c>MarginDropPoints</c>: so viele Prozentpunkte unter dem Vergleichszeitraum.
/// <c>RevenueDropPercent</c>: Rückgang des Umsatzes ohne Gutscheinverkauf ab so vielen Prozent.
/// <c>EmployeeGapPoints</c>: Person mehr als so viele Punkte unter dem Mittel, gezählt ab <c>EmployeeMinShiftHours</c> Dienststunden.
/// Alle zehn Felder müssen im Körper stehen: Ein fehlendes würde sonst als 0 gelten und Meldungen still abschalten.
/// </summary>
public sealed record InsightThresholdsDto(
    [property: JsonRequired] int NoShowRatePercent,
    [property: JsonRequired] int CancellationRatePercent,
    [property: JsonRequired] int StaffUtilizationFloorPercent,
    [property: JsonRequired] int StaffUtilizationCeilingPercent,
    [property: JsonRequired] int RoomUtilizationFloorPercent,
    [property: JsonRequired] int MarginRateFloorPercent,
    [property: JsonRequired] int MarginDropPoints,
    [property: JsonRequired] int RevenueDropPercent,
    [property: JsonRequired] int EmployeeGapPoints,
    [property: JsonRequired] int EmployeeMinShiftHours)
{
    /// <summary>Die Werte ohne eigene Einstellung (Beschluss 0107).</summary>
    public static InsightThresholdsDto Default { get; } = new(5, 10, 55, 90, 35, 30, 3, 10, 20, 20);
}

/// <summary>
/// Management-Cockpit für einen Zeitraum (Ortszeit, beide Tage eingeschlossen) mit Vergleich zum gleich langen Zeitraum davor (Standard), zum selben Abschnitt
/// des Vormonats oder zum selben Zeitraum des Vorjahres (<c>compare</c>); <c>CompareFrom</c> und <c>CompareUntil</c> nennen den Vergleichszeitraum.
/// Umsätze aus den signierten Belegen der Kassen des Standorts, Termine und Auslastung aus dem Kalender.
/// <c>AmountsHidden</c>: ohne das Recht „Berichte mit Beträgen“ fehlen alle Geldbeträge (Umsatz-Kennzahlen, Umsatz nach Konto und Zahlart,
/// Umsatz je Behandlung und Person, Margen); Auslastung, Anzahlen und Quoten bleiben.
/// <c>AiSummary</c>: Kommentar der KI aus genau diesen Angaben (nur mit KI und ab sieben Tagen); solange er geschrieben wird, ist <c>AiSummaryPending</c>
/// gesetzt. Die Zahlen kommen nie von der KI. <c>AiNotice</c> ist der Hinweis, der neben dem KI-Text stehen muss.
/// </summary>
public sealed record ManagementReportDto(
    Guid LocationId,
    DateOnly From,
    DateOnly Until,
    IReadOnlyList<Kpi> Kpis,
    IReadOnlyList<RevenueLine> RevenueByAccount,
    IReadOnlyList<RevenueLine> RevenueByPayment,
    IReadOnlyList<EmployeeKpi> Employees,
    IReadOnlyList<TreatmentKpi> Treatments,
    IReadOnlyList<string> Alerts,
    bool AmountsHidden = false,
    int NoShows = 0,
    int Cancellations = 0,
    string? AiSummary = null,
    bool AiSummaryPending = false,
    string? AiNotice = null,
    IReadOnlyList<PromotionKpi>? Promotions = null,
    DateOnly? CompareFrom = null,
    DateOnly? CompareUntil = null,
    IReadOnlyList<TrendPoint>? Trend = null)
{
    /// <summary>Währung des Standorts (ISO-Kürzel); Kennzahlen mit der Einheit „€“ sind Beträge in dieser Währung.</summary>
    public string Currency { get; init; } = "EUR";

    /// <summary>Kassendifferenzen je Tag aus den Tagesabschlüssen im Zeitraum (Übungskassen eingeschlossen); fehlt ohne das Recht „Berichte mit Beträgen“.</summary>
    public IReadOnlyList<CashDifferenceDay>? CashDifferences { get; init; }

    /// <summary>
    /// Umsatzsteuer je Satz aus den Belegen (Verkauf und Storno) des Zeitraums: je Beleg gerechnet wie auf dem Beleg, dann je Satz summiert.
    /// Nicht steuerbare Zeilen stehen nicht hier, sondern in <see cref="NotTaxable"/>. Fehlt ohne das Recht „Berichte mit Beträgen“.
    /// </summary>
    public IReadOnlyList<TaxLineDto>? TaxByRate { get; init; }

    /// <summary>
    /// Nicht steuerbare Beträge derselben Belege, getrennt nach Art: Verkauf von Wertgutscheinen (versteuert wird die Einlösung) und die Rundungsdifferenz
    /// der Schweizer Barzahlung. Arten mit Summe 0 fehlen; fehlt ohne das Recht „Berichte mit Beträgen“.
    /// </summary>
    public IReadOnlyList<NonTaxableAmount>? NotTaxable { get; init; }

    /// <summary>
    /// Lohnkosten je Person mit eingetragenen Zeiten am Standort im Zeitraum: Stunden mal Arbeitgeberkosten je Stunde (heutiger Satz aus „Kosten“, ohne eigenen
    /// Satz der Standardsatz des Standorts). Nur mit „Berichte mit Beträgen“ und zusätzlich dem Recht, den Standort zu verwalten oder Personalunterlagen zu lesen.
    /// </summary>
    public IReadOnlyList<LaborCostRow>? LaborCosts { get; init; }

    /// <summary>
    /// Offene Gutscheine und Pakete des ganzen Betriebs, Stand heute, die mit dem frühesten Ablaufdatum zuerst. Codes nur maskiert, ohne Gästedaten.
    /// Fehlt ohne das Recht „Berichte mit Beträgen“.
    /// </summary>
    public OpenVoucherList? OpenVouchers { get; init; }

    /// <summary>Stornos durch Gäste für Termine im Zeitraum, geteilt nach dem Zeitpunkt der Absage; Absagen durch den Betrieb zählen nicht.</summary>
    public LateCancellationSummary? LateCancellations { get; init; }

    /// <summary>
    /// Krankenstandstage aller Personen am Standort zusammen, im Zeitraum und im Vergleichszeitraum; ohne Namen. Nur mit dem Recht, den Standort zu verwalten
    /// oder Personalunterlagen zu lesen.
    /// </summary>
    public SickLeaveSummary? SickLeave { get; init; }

    /// <summary>Auslastung Personal je Wochentag und Tageszeit im Zeitraum; nur Wochentage mit Diensten.</summary>
    public IReadOnlyList<WeekdayLoad>? LoadByWeekday { get; init; }

    /// <summary>Felder in <see cref="LoadByWeekday"/> unter diesem Wert (Prozent) sind schwach: Lücken für Aktionen.</summary>
    public decimal? WeakLoadBelow { get; init; }

    /// <summary>
    /// No-Shows und Stornos des Zeitraums je Person, nur Personen mit mindestens einem Ausfall; nach Menge absteigend, dann nach Name.
    /// <see cref="LossBreakdown.Cancellations"/> zählt nur Stornos durch den Gast; Absagen durch den Betrieb stehen in <see cref="LossBreakdown.CancelledByBusiness"/>.
    /// </summary>
    public IReadOnlyList<LossBreakdown>? LossesByEmployee { get; init; }

    /// <summary>Wie <see cref="LossesByEmployee"/>, je Behandlung.</summary>
    public IReadOnlyList<LossBreakdown>? LossesByTreatment { get; init; }

    /// <summary>Absagen durch den Betrieb (zum Beispiel wegen einer Schließzeit) im Zeitraum; sie zählen auch in <see cref="Cancellations"/>, aber nicht als entgangener Umsatz.</summary>
    public int CancelledByBusiness { get; init; }

    /// <summary>Auslastung je Raum im Zeitraum (ohne Bereiche wie Sauna).</summary>
    public IReadOnlyList<RoomKpi>? Rooms { get; init; }

    /// <summary>Stattfindende Termine des Zeitraums nach der Herkunft, die der Termin speichert (Rezeption, online, Mail …).</summary>
    public IReadOnlyList<ChannelKpi>? Channels { get; init; }

    /// <summary>Ohne das Recht, Kunden zu sehen: alle Gästelisten fehlen; das heißt nicht, dass es keine Gäste gibt.</summary>
    public bool GuestNamesHidden { get; init; }

    /// <summary>Beste Gäste des Zeitraums (höchstens zehn); nur mit dem Recht, Kunden zu sehen, sonst leer. <c>Spent</c> nur mit „Berichte mit Beträgen“.</summary>
    public IReadOnlyList<GuestKpi>? TopGuests { get; init; }

    /// <summary>Abwandernde Stammgäste, Stand heute (Anzahl als Kennzahl <c>lapsingRegulars</c>); nur mit dem Recht, Kunden zu sehen, sonst leer.</summary>
    public IReadOnlyList<LapsingGuest>? LapsingGuests { get; init; }

    /// <summary>
    /// Gäste mit No-Show oder Storno des Gastes im Zeitraum (ein Eintrag je Termin, neueste zuerst, höchstens 50); Absagen durch den Betrieb fehlen.
    /// Nur mit dem Recht, Kunden zu sehen, sonst leer.
    /// </summary>
    public IReadOnlyList<LostGuest>? LostGuests { get; init; }

    /// <summary>
    /// Gäste, die im Zeitraum da waren und keinen künftigen Termin haben (zuletzt Besuchte zuerst, höchstens 50; die Anzahl steht in <see cref="GuestsWithoutFollowUpCount"/>).
    /// Nur mit dem Recht, Kunden zu sehen, sonst leer.
    /// </summary>
    public IReadOnlyList<GuestWithoutFollowUp>? GuestsWithoutFollowUp { get; init; }

    /// <summary>Anzahl aller Gäste ohne Folgetermin (auch über die Liste hinaus); eine reine Zahl, auch ohne das Recht auf Gästenamen.</summary>
    public int GuestsWithoutFollowUpCount { get; init; }

    /// <summary>Alter der ältesten heute offenen Anfrage (Terminannahme) in ganzen Tagen; leer, wenn keine offen ist. Dieselbe Menge wie die Kennzahl <c>openRequests</c>.</summary>
    public int? OldestOpenRequestDays { get; init; }

    /// <summary>Auslastung aller Räume je Tag für heute und die folgenden 13 Tage (ohne Bereiche); geschlossene Tage haben 0.</summary>
    public IReadOnlyList<RoomDayLoad>? RoomLoadAhead { get; init; }

    /// <summary>Gebuchter Stand der nächsten vier Wochen ab <see cref="ForecastAsOf"/>, je sieben Tage; rein gerechnet, unabhängig vom Zeitraum.</summary>
    public IReadOnlyList<ForecastWeek>? Forecast { get; init; }

    /// <summary>Tag, an dem die Vorschau gerechnet wurde („Stand heute“).</summary>
    public DateOnly? ForecastAsOf { get; init; }

    /// <summary>
    /// Ob „Mit KI auswerten“ (<c>POST …/management/analysis</c>) möglich ist; ohne Claude-Schlüssel <c>false</c>, dann ist der Knopf gesperrt
    /// (<see cref="ManagementAnalysisDto.UnavailableHint"/>).
    /// </summary>
    public bool AiAnalysisAvailable { get; init; }

    /// <summary>
    /// „Das fällt auf“: höchstens fünf Auffälligkeiten, die schwerste zuerst, jede mit Wert, Grenzwert und Abschnitt. Die Grenzwerte gelten je Standort (<see cref="InsightThresholdsDto"/>); Vergleichswerte anderer Spas fließen nicht ein.
    /// Ergänzt <see cref="Alerts"/>, das unverändert bleibt.
    /// </summary>
    public IReadOnlyList<ReportInsight>? Insights { get; init; }

    /// <summary>Der Vergleichszeitraum reicht vor den ersten Termin des Standorts; seine Werte sind dann unvollständig.</summary>
    public bool ComparisonIncomplete { get; init; }
}

/// <summary>Schwerpunkt der KI-Auswertung des Management-Berichts.</summary>
public enum ManagementAnalysisFocus
{
    /// <summary>Gesamt.</summary>
    Overall,

    /// <summary>Umsatz und Ertrag.</summary>
    RevenueAndProfit,

    /// <summary>Auslastung und Dienstplan.</summary>
    UtilizationAndRoster,

    /// <summary>Gäste und Bindung.</summary>
    GuestsAndLoyalty,

    /// <summary>Angebot und Preise.</summary>
    OfferAndPrices,
}

public enum ManagementAnalysisStatus
{
    /// <summary>Wird geschrieben; die App fragt nach.</summary>
    Pending,

    /// <summary>Fertig, <c>Result</c> ist gesetzt.</summary>
    Done,

    /// <summary>Gescheitert (KI nicht erreichbar oder Antwort mit Zahlen, die nicht im Bericht stehen); nichts anzeigen, „Erneut versuchen“ legt eine neue an.</summary>
    Failed,
}

/// <summary>
/// „Mit KI auswerten“: Zeitraum und Vergleich wie beim Bericht (<c>Compare</c>: previous, month, year), Schwerpunkt und optional eine eigene Frage
/// (höchstens 300 Zeichen; sie ist Text für die KI, keine Anweisung).
/// </summary>
public sealed record ManagementAnalysisRequest(
    DateOnly From,
    DateOnly Until,
    ManagementAnalysisFocus Focus = ManagementAnalysisFocus.Overall,
    string? Question = null,
    string Compare = "previous");

/// <summary>
/// Eine KI-Auswertung des Management-Berichts. Gilt für genau die Zahlen, aus denen sie geschrieben wurde; wer dieselben Zahlen mit demselben Schwerpunkt
/// und derselben Frage auswerten lässt, bekommt diese zurück. <c>AmountsHidden</c>: ohne das Recht „Berichte mit Beträgen“ geschrieben, ohne Beträge.
/// <c>Notice</c> ist der Hinweis, der neben jeder Auswertung stehen muss.
/// </summary>
public sealed record ManagementAnalysisDto(
    Guid Id,
    Guid LocationId,
    DateOnly From,
    DateOnly Until,
    string Compare,
    ManagementAnalysisFocus Focus,
    string? Question,
    bool AmountsHidden,
    ManagementAnalysisStatus Status,
    ManagementAnalysisResult? Result,
    string Notice,
    DateTimeOffset RequestedAt)
{
    /// <summary>Text für den gesperrten Knopf und die Antwort, wenn keine KI eingerichtet ist.</summary>
    public const string UnavailableHint = "Die KI-Auswertung ist nicht verfügbar: Es ist kein Claude-Schlüssel eingetragen.";
}

/// <summary>
/// Ergebnis der KI-Auswertung: drei bis fünf Kernaussagen, Auffälligkeiten (Beobachtung, mögliche Ursache als Vermutung, betroffene Kennzahl),
/// höchstens fünf Maßnahmen nach Wirkung gereiht, je mit „Woran Sie den Erfolg sehen“, und was die Zahlen nicht zeigen.
/// </summary>
public sealed record ManagementAnalysisResult(
    IReadOnlyList<string> KeyFindings,
    IReadOnlyList<AnalysisFinding> Findings,
    IReadOnlyList<AnalysisMeasure> Measures,
    IReadOnlyList<string> NotShown);

/// <param name="PossibleCause">Vermutung der KI, keine Feststellung.</param>
/// <param name="Kpi">Name der betroffenen Kennzahl wie im Bericht.</param>
public sealed record AnalysisFinding(string Observation, string PossibleCause, string Kpi);

/// <param name="SuccessSign">Woran Sie den Erfolg sehen.</param>
public sealed record AnalysisMeasure(string Action, string SuccessSign);

/// <summary>
/// Auslastung Personal an einem Wochentag je Tageszeit, in Prozent: Behandlungsminuten ÷ Dienstminuten in diesem Abschnitt. Vormittag bis 11 Uhr, Mittag 11 bis 14 Uhr,
/// Nachmittag 14 bis 17 Uhr, Abend ab 17 Uhr (Ortszeit). Leer, wenn in diesem Abschnitt niemand Dienst hatte.
/// </summary>
public sealed record WeekdayLoad(DayOfWeek Day, decimal? Morning, decimal? Midday, decimal? Afternoon, decimal? Evening);

/// <summary>Stattfindende Termine (ohne stornierte und nicht erschienene) mit dieser Herkunft im Zeitraum.</summary>
public sealed record ChannelKpi(AppointmentSource Source, string Label, int Appointments);

/// <summary>
/// Abwandernder Stammgast: mindestens drei Besuche am Standort, seit über 90 Tagen keiner (an keinem Standort) und kein Termin in der Zukunft.
/// <c>LastVisit</c> ist der Tag des letzten Besuchs, <c>Visits</c> die Besuche am Standort.
/// </summary>
public sealed record LapsingGuest(Guid CustomerId, string Name, DateOnly LastVisit, int Visits);

/// <summary>Gast mit einem ausgefallenen Termin: No-Show oder Storno des Gastes, am Tag <c>Date</c> (Ortszeit des Standorts) in der Behandlung <c>Treatment</c>.</summary>
public sealed record LostGuest(Guid CustomerId, string Name, DateOnly Date, string Treatment, bool NoShow);

/// <summary>Gast ohne Folgetermin: <c>LastVisit</c> und <c>Treatment</c> gehören zum letzten stattgefundenen Termin im Zeitraum.</summary>
public sealed record GuestWithoutFollowUp(Guid CustomerId, string Name, DateOnly LastVisit, string Treatment);

/// <summary>Auslastung aller Räume an einem Tag: belegte Minuten (mit Vor- und Nachbereitung) ÷ Öffnungsminuten aller Räume in Prozent, und die Termine.</summary>
public sealed record RoomDayLoad(DateOnly Date, int Utilization, int Appointments);

/// <summary>
/// Eine Woche der Vorschau (sieben Tage ab <c>From</c>): gebuchte Termine, ihr Terminpreis brutto (<c>BookedRevenue</c>, leer ohne „Berichte mit Beträgen“) und die gebuchte
/// Auslastung Personal in Prozent (Behandlungsminuten ÷ geplante Dienstminuten).
/// </summary>
public sealed record ForecastWeek(DateOnly From, DateOnly Until, int Appointments, decimal? BookedRevenue, decimal StaffUtilization);

/// <summary>
/// Ein Punkt im Verlauf des Management-Berichts: ein Tag, bei Zeiträumen über 62 Tagen eine Woche von Montag bis Sonntag (am Rand gekürzt).
/// <c>RevenueNet</c> ist der Umsatz ohne Gutscheinverkauf netto, leer ohne das Recht „Berichte mit Beträgen“; <c>StaffUtilization</c> in Prozent.
/// </summary>
public sealed record TrendPoint(DateOnly From, DateOnly Until, decimal? RevenueNet, int Appointments, decimal StaffUtilization);

/// <summary>Wochen- und Monatsbericht per Mail für die angemeldete Person: <c>Enabled</c>, ob sie ihn bekommt; <c>Available</c>, ob ihre Rolle ihn überhaupt bekommt und, im Einzelplatz, ein Mailversand eingerichtet ist.</summary>
public sealed record ReportMailSubscription(bool Enabled, bool Available);

/// <summary>Ein- oder abbestellen.</summary>
public sealed record ReportMailSubscriptionInput(bool Enabled);

// ---------- Pflichtberichte ----------

public sealed record RegisterCompliance(
    Guid RegisterId,
    string Code,
    FiscalCountry Country,
    bool IsActive,
    string? CertificateSerial,
    DateTimeOffset? StartedAt,
    DateTimeOffset? LastMonthlyReceipt,
    DateTimeOffset? LastYearlyReceipt,
    IReadOnlyList<string> Duties,
    string? ExportPath);

public sealed record WorkingTimeRecord(Guid EmployeeId, string Name, decimal PlannedHours, int WorkDays, int VacationDays, int SickDays, IReadOnlyList<string> Warnings);

/// <summary>
/// Pflichtberichte eines Standorts: Kassen mit ihren Pflichten je Land (RKSV, KassenSichV/§ 146a AO), Gutscheinverbindlichkeiten zum Stichtag
/// und Arbeitszeitaufzeichnungen des Monats aus dem Dienstplan. Fristen stehen in <c>Reminders</c>.
/// <c>VoucherLiabilities</c> (Summe offener Gutscheine) fehlt ohne das Recht „Berichte mit Beträgen“ (<c>AmountsHidden</c>).
/// <c>OpenPackages</c> und <c>PackageUnitsLeft</c>: noch nicht verbrauchte Pakete (z. B. 10er-Blöcke) und deren offene Behandlungen.
/// <c>SickLeaveHidden</c>: ohne das Recht, den Standort zu verwalten oder Personalunterlagen zu lesen, fehlt der Krankenstand je Person; <c>SickDays</c> steht dann auf 0.
/// </summary>
public sealed record ComplianceReportDto(
    Guid LocationId,
    DateOnly Date,
    IReadOnlyList<RegisterCompliance> Registers,
    decimal? VoucherLiabilities,
    int OpenVouchers,
    IReadOnlyList<WorkingTimeRecord> WorkingTime,
    IReadOnlyList<string> Reminders,
    int OpenPackages = 0,
    int PackageUnitsLeft = 0,
    bool AmountsHidden = false,
    bool SickLeaveHidden = false,
    bool MixedCurrencies = false);

/// <summary>
/// Tagesabschlüsse eines Tages (Ortszeit des Abschlusses): <c>Surplus</c> die Summe der Überschüsse, <c>Shortfall</c> die Summe der Fehlbeträge (negativ),
/// <c>Balance</c> beides zusammen. Die Warnung im Bericht zählt Überschüsse und Fehlbeträge als Beträge.
/// </summary>
public sealed record CashDifferenceDay(DateOnly Date, int Closings, decimal Surplus, decimal Shortfall, decimal Balance);

/// <summary><c>HourlyCost</c> und <c>Cost</c> fehlen, wenn weder die Person noch der Standort einen Stundensatz hat; <c>DefaultRate</c>: es gilt der Standardsatz des Standorts.</summary>
public sealed record LaborCostRow(Guid EmployeeId, string Name, decimal Hours, decimal? HourlyCost, bool DefaultRate, decimal? Cost);

/// <summary>Ein nicht steuerbarer Betrag in <see cref="ManagementReportDto.NotTaxable"/>.</summary>
public sealed record NonTaxableAmount(string Label, decimal Amount);

/// <summary><c>Count</c> und <c>Balance</c> zählen alle offenen Gutscheine (<c>Balance</c> fehlt bei verschiedenen Währungen); <c>Rows</c> enthält höchstens die ersten davon.</summary>
public sealed record OpenVoucherList(int Count, decimal? Balance, IReadOnlyList<OpenVoucherRow> Rows);

/// <summary><c>MaskedCode</c> zeigt nur die letzten Zeichen des Codes; <c>UnitsLeft</c> nur bei Paketen; <c>Expired</c>: das Ablaufdatum liegt vor heute.</summary>
public sealed record OpenVoucherRow(string MaskedCode, string Kind, DateOnly SoldOn, DateOnly? ValidUntil, decimal Balance, int? UnitsLeft, bool Expired, string? Currency = null);

/// <summary>
/// <c>Late</c>: weniger als 24 Stunden vor Terminbeginn storniert; <c>Earlier</c>: 24 Stunden oder länger davor; <c>AfterStart</c>: erst nach Beginn eingetragen;
/// <c>Unknown</c>: der Verlauf nennt keinen Zeitpunkt. <c>Automatic</c>: von AISPA Studio automatisch freigegeben (Anzahlung oder Karte fehlte) oder
/// eine vom Team freigegebene Vormerkung, kein Storno durch den Gast und in keiner der anderen Zahlen.
/// </summary>
public sealed record LateCancellationSummary(int Late, int Earlier, int AfterStart, int Unknown, int Automatic = 0);

/// <summary>Kalendertage mit Eintrag „Krankenstand“, über alle Personen addiert.</summary>
public sealed record SickLeaveSummary(int Days, int PreviousDays);
