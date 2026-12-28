namespace AispaStudio.Contracts;

/// <summary>Über welchen Weg eine Änderung kam (Änderungsverlauf, ADR 0082). Ohne Anfrage des Teams oder des Kundenbereichs gilt <see cref="Job"/>.</summary>
public enum ChangeChannel
{
    Team,
    Online,
    Sms,
    Mail,
    WhatsApp,
    Phone,
    Treatwell,
    Ai,
    Job,
    Sync,
    StaffApp,

    /// <summary>Kunden-Import aus einer Datei (Export/Import, Aufgabe E), mit der Person, die importiert.</summary>
    Import,

    /// <summary>Ein anderes Buchungsportal als Treatwell.</summary>
    Platform,
}

/// <summary>Ein Eintrag im Verlauf eines Datensatzes: Zeitpunkt und ein Satz für Menschen („Verschoben von Lena: 14:00 → 15:30“).</summary>
public sealed record HistoryEntry(DateTimeOffset At, string Text);

/// <summary>Art eines Eintrags im Verlauf eines Standorts (Seite „Verlauf“). Zahlungen kommen aus der Kassa, alles andere aus dem Änderungsverlauf (ADR 0082).</summary>
public enum ActivityKind
{
    Booked,
    Moved,
    Cancelled,
    Restored,
    StatusChanged,
    AppointmentChanged,
    Paid,
    Deposit,
    ReceiptVoided,
    CustomerCreated,
    CustomerChanged,
    TreatmentChanged,
    RosterChanged,
    AccessChanged,
    CompanyChanged,

    /// <summary>Anfrage über Mail, SMS, WhatsApp, Anruf oder Treatwell: eingegangen, gebucht, vorgeschlagen, erledigt, storniert oder Antwort freigegeben.</summary>
    Request,

    /// <summary>Eine Liste oder ein Bericht verließ das System als Datei, nur für Inhaber und Manager.</summary>
    Exported,

    /// <summary>Kunden oder Artikel kamen aus einer Datei, nur für Inhaber und Manager.</summary>
    Imported,
}

/// <summary>Über welchen Weg ein Eintrag entstand, für den Filter der Seite: Rezeption (Team, Mitarbeiter-App), online vom Gast, Terminannahme über einen Kanal, Hintergrund (Job, Abgleich).</summary>
public enum ActivityChannel
{
    Reception,
    Online,
    Assistant,
    Background,
}

/// <summary>Ein geänderter Wert: Bezeichnung, vorher und nachher, schon für Menschen formatiert („Preis“, „79,00 €“, „89,00 €“).</summary>
public sealed record ActivityValue(string Label, string? Old, string? New);

/// <summary>
/// Ein Eintrag im Verlauf eines Standorts. <c>Seq</c> ist der Seitenzeiger (Verlaufszeile oder negative Pseudo-Nummer eines Belegs), <c>Text</c> der Satz wie im Verlauf
/// des Datensatzes, <c>Actor</c> die Person zur Zeit des Lesens; <c>LateCancellation</c> nur bei Stornos: innerhalb der Stornofrist des Standorts abgesagt;
/// <c>ReceiptId</c> nur bei Zahlungen: der Beleg für den Sprung in die Kassa; <c>RequestId</c> nur bei Anfragen: die Anfrage für den Sprung in die Anfragen.
/// Nur bei Zahlungen: <c>Amount</c> (Beleg- bzw. Anzahlungssumme, bei Stornos negativ), <c>PaymentMethod</c> („bar“, „Karte“, „bar + Gutschein“) und <c>ReceiptNumber</c> („WIEN-1 Nr. 12“, bei einem
/// Storno die Nummer des Storno-Belegs; <c>OriginalReceiptNumber</c> nennt dann den stornierten Beleg).
/// Bei Zahlungen mit Termin außerdem <c>TreatmentName</c>, <c>EmployeeName</c> und <c>AppointmentStart</c> des frühesten Termins; <c>MoreTreatments</c> zählt die weiteren Behandlungen auf dem Beleg,
/// <c>Treatments</c> nennt bei mehreren alle, die früheste zuerst. <c>ActorInText</c> steht nur, wenn der Satz die Person anders nennt als <c>Actor</c>
/// („von einer gelöschten Person“).
/// <c>IsNoShowFee</c> kennzeichnet den Beleg einer belasteten Ausfallgebühr (Termin der Kartengarantie).
/// Bei Termin-Einträgen: <c>TreatmentName</c>, <c>EmployeeName</c> und <c>AppointmentStart</c> (Beginn zur Zeit der Änderung, bei „Verschoben“ der neue); die Felder fehlen, wenn der Termin nicht mehr auffindbar ist.
/// Bei geänderten Behandlungen nennt <c>TreatmentName</c> die Behandlung, bei Dienstplan und Zugang <c>EmployeeName</c> die Person, um die es geht.
/// Bei „Storniert“ und „Nicht erschienen“: <c>FeeAmount</c> und <c>FeeReceiptNumber</c>, wenn die Ausfallgebühr belastet wurde, und <c>UnrefundedDeposit</c>, wenn eine kassierte Anzahlung
/// weder storniert noch erstattet noch verrechnet ist (ohne Wertung, ob sie einbehalten wird).
/// Nur beim Storno-Beleg: <c>OriginalReceiptId</c> und <c>OriginalReceiptIssuedAt</c> des stornierten Belegs, für den Sprung zu ihm.
/// <c>LocationName</c>: der Standort des Eintrags (Termine, Zahlungen, Anfragen und Dienstplan mit Standort); fehlt bei mandantenweiten Einträgen wie Kunden, Behandlungen, Zugängen und Firmendaten.
/// </summary>
public sealed record ActivityEntry(
    long Seq,
    DateTimeOffset At,
    ActivityKind Kind,
    string Text,
    string? Actor,
    ActivityChannel Channel,
    Guid? CustomerId,
    string? CustomerName,
    Guid? AppointmentId,
    Guid? TreatmentId,
    Guid? EmployeeId,
    IReadOnlyList<ActivityValue> Values,
    bool? LateCancellation,
    Guid? ReceiptId = null,
    Guid? RequestId = null,
    decimal? Amount = null,
    string? PaymentMethod = null,
    string? ReceiptNumber = null,
    string? TreatmentName = null,
    string? EmployeeName = null,
    DateTimeOffset? AppointmentStart = null,
    string? LocationName = null,
    int? MoreTreatments = null,
    string? OriginalReceiptNumber = null,
    decimal? FeeAmount = null,
    string? FeeReceiptNumber = null,
    bool? IsNoShowFee = null,
    decimal? UnrefundedDeposit = null,
    Guid? OriginalReceiptId = null,
    DateTimeOffset? OriginalReceiptIssuedAt = null,
    IReadOnlyList<ActivityTreatment>? Treatments = null,
    string? ActorInText = null);

/// <summary>Eine Behandlung auf einem Beleg mit mehreren Terminen: Name, Person und Beginn; Name oder Person fehlen, wenn es sie nicht mehr gibt.</summary>
public sealed record ActivityTreatment(string? Name, string? EmployeeName, DateTimeOffset Start);

/// <summary>Eine Person, die im Zeitraum etwas getan hat (Benutzer-Id und Anzeigename zur Zeit des Lesens), für den Filter „Person“ der Seite.</summary>
public sealed record ActivityActor(string Id, string Name);

/// <summary>Die Zahlungen eines Tages (Ortszeit des Standorts): <c>Payments</c> ist die Summe der <c>Amount</c>-Werte der Einträge „Bezahlt“ und „Anzahlung“, <c>Voids</c> die der Storno-Belege (negativ); beides getrennt, nicht verrechnet. Haben die Zahlungen des Tages verschiedene Währungen, fehlen beide Summen und <c>Currency</c>.</summary>
public sealed record ActivityDaySum(DateOnly Day, decimal? Payments, decimal? Voids, string? Currency = null);

/// <summary>
/// Eine Seite des Verlaufs, neueste zuerst; <c>NextBefore</c> ist der Zeiger für die nächste Seite, <c>null</c> am Ende. <c>Actors</c> nennt die Personen, die im Zeitraum
/// und unter den übrigen Filtern vorkommen (unabhängig vom Filter „Person“), nach Namen sortiert.
/// Nur auf der ersten Seite (ohne <c>before</c>): <c>KindCounts</c> zählt je Art, die die Rolle sehen darf, die Treffer unter allen Filtern außer dem Filter „Art“ (die Zahl ist
/// die Zeilenzahl der Liste mit genau dieser Art); <c>DaySums</c> nennt je Tag mit Zahlung oder Storno die Summen unter allen Filtern, neueste zuerst, und fehlt für Rollen ohne Zahlungen;
/// <c>Matching</c> ist die Zahl aller Einträge unter allen Filtern, <c>All</c> die im selben Zeitraum (oder am selben Termintag) und Standort ohne die übrigen Filter.
/// </summary>
public sealed record ActivityPage(
    IReadOnlyList<ActivityEntry> Items,
    long? NextBefore,
    IReadOnlyList<ActivityActor>? Actors = null,
    IReadOnlyDictionary<ActivityKind, int>? KindCounts = null,
    IReadOnlyList<ActivityDaySum>? DaySums = null,
    int? Matching = null,
    int? All = null);
