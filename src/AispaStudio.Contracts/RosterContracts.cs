namespace AispaStudio.Contracts;

/// <summary>Art eines Dienstplaneintrags.</summary>
public enum RosterKind
{
    /// <summary>Dienst an einem Standort, mit Beginn und Ende.</summary>
    Work,

    /// <summary>Urlaub.</summary>
    Vacation,

    /// <summary>Krankenstand.</summary>
    Sick,

    /// <summary>Frei (z. B. Zeitausgleich, getauschter Dienst).</summary>
    DayOff,

    /// <summary>Schulung außer Haus.</summary>
    Training,
}

/// <summary>Woher die Zeiten eines Tages stammen: aus der regelmäßigen Wochenarbeitszeit oder aus dem Dienstplan für genau diesen Tag.</summary>
public enum RosterSource
{
    Pattern,
    Plan,
}

/// <summary>Ein Eintrag im Dienstplan. Bei <see cref="RosterKind.Work"/> sind Standort, Beginn und Ende Pflicht, sonst leer.</summary>
public sealed record RosterEntry(RosterKind Kind, Guid? LocationId, TimeOnly? Start, TimeOnly? End);

/// <summary>
/// Dienstplan einer Person für einen Tag. Ersetzt das Wochenmuster für diesen Tag an allen Standorten.
/// <c>Draft</c>: nur als Entwurf speichern; er gilt erst nach dem Veröffentlichen (sonst sofort, z. B. für einen Krankenstand).
/// <c>RulesConfirmed</c>: trotz einer Sonderregelung der Person speichern (R05 Slice 111, E10); ohne sie antwortet die API mit 409 und der Regelung.
/// </summary>
public sealed record RosterDayInput(IReadOnlyList<RosterEntry> Entries, string? Note, bool Draft = false, bool RulesConfirmed = false);

/// <summary><c>Draft</c>: Die Zelle zeigt einen noch nicht veröffentlichten Entwurf; Kalender und Buchung richten sich noch nach dem alten Stand.</summary>
public sealed record RosterCell(
    DateOnly Date,
    RosterSource Source,
    IReadOnlyList<RosterEntry> Entries,
    string? Note,
    IReadOnlyList<string> Warnings,
    bool Draft = false);

public sealed record RosterRow(Guid EmployeeId, string DisplayName, string Color, IReadOnlyList<RosterCell> Days, double PlannedHours, IReadOnlyList<string> Warnings);

/// <summary>
/// Dienstplan eines Standorts für mehrere Tage. Enthält auch Dienste der Personen an anderen Standorten, damit Überschneidungen und Ruhezeiten sichtbar sind.
/// <c>Drafts</c>: Entwürfe dieses Standorts im Zeitraum, die noch zu veröffentlichen sind. <c>LastPublishedAt</c>: letzte Veröffentlichung des Standorts.
/// <c>HourlyStaffing</c>: Besetzung je Tag und voller Stunde am Standort (Stand wie der Plan, mit Entwürfen); leer ohne Öffnungszeiten oder ohne Dienste.
/// <c>Openings</c>: Öffnungsfenster des Standorts je Tag (auch ohne Dienste und mit <c>employeeId</c>), Schließzeiten abgezogen; geschlossene Tage ohne Eintrag.
/// </summary>
public sealed record RosterWeek(
    Guid LocationId,
    DateOnly From,
    IReadOnlyList<DateOnly> Dates,
    IReadOnlyList<RosterRow> Employees,
    int Drafts = 0,
    DateTimeOffset? LastPublishedAt = null,
    IReadOnlyList<HourlyStaffing>? HourlyStaffing = null,
    IReadOnlyList<RosterOpening>? Openings = null);

/// <summary>
/// Besetzung eines Tages in einer vollen Ortsstunde: <c>Hour</c> ist der Stundenbeginn (0 bis 23), <c>Open</c> ob der Standort in dieser Stunde ganz oder teilweise geöffnet ist
/// (Schließzeiten und Tage ohne Öffnungszeit: <c>false</c>), <c>Count</c> die Personen mit mindestens 30 Minuten Dienst an diesem Standort in der Stunde.
/// Je Tag der Woche steht jede Stunde des Wochenbereichs genau einmal.
/// </summary>
public sealed record HourlyStaffing(DateOnly Date, int Hour, bool Open, int Count);

/// <summary>Ein Öffnungsfenster des Standorts an einem Tag in Ortszeit. Reicht es bis Mitternacht, steht als Ende 23:59.</summary>
public sealed record RosterOpening(DateOnly Date, TimeOnly Start, TimeOnly End);

/// <summary>Ergebnis einer Änderung: der neue Tag und Termine, die jetzt außerhalb der Dienstzeit liegen (bitte verschieben).</summary>
public sealed record RosterDayResult(RosterCell Day, IReadOnlyList<AppointmentDto> AppointmentsOutsideShift);

/// <summary>Entwürfe eines Standorts im Zeitraum [From, Until] veröffentlichen oder verwerfen (höchstens 62 Tage).</summary>
public sealed record RosterPublishRequest(DateOnly From, DateOnly Until);

/// <summary>
/// Ergebnis der Veröffentlichung: wie viele Tage jetzt gelten, Hinweise auf kurzfristige Änderungen (Ankündigungsfrist des Landes)
/// und Termine, die jetzt außerhalb eines Dienstes liegen.
/// </summary>
public sealed record RosterPublishResult(
    int Days,
    DateTimeOffset PublishedAt,
    IReadOnlyList<string> ShortNotice,
    IReadOnlyList<AppointmentDto> AppointmentsOutsideShift);

/// <summary>
/// Ein offener Abwesenheitsantrag aus der Handy-App für Mitarbeitende (Slice 106), den die Windows-App unter „Team“ genehmigt oder ablehnt (Slice 99).
/// <c>Kind</c> ist Urlaub, Krank, Frei oder Schulung; <c>AffectedAppointments</c> zählt die Termine der Person im Zeitraum, die danach außerhalb eines Dienstes lägen.
/// </summary>
public sealed record AbsenceRequestDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    RosterKind Kind,
    DateOnly From,
    DateOnly Until,
    string? Note,
    DateTimeOffset RequestedAt,
    int AffectedAppointments);

/// <summary>
/// Urlaubskonto einer Person für ein Kalenderjahr (ADR 0097), in Arbeitstagen. <c>Entitlement</c> fehlt, solange die Leitung keinen Anspruch eingetragen hat;
/// dann fehlt auch <c>Remaining</c>. <c>Taken</c> und <c>Planned</c> zählen Urlaub aus dem veröffentlichten Dienstplan an den <c>Workdays</c> der Person
/// (<c>WorkdaysAssumed</c>: keine Arbeitszeiten hinterlegt, gezählt wird Montag bis Freitag); <c>UncountedDays</c> sind Urlaubseinträge an anderen Wochentagen.
/// </summary>
public sealed record LeaveAccountDto(
    Guid EmployeeId,
    int Year,
    decimal? Entitlement,
    decimal CarriedOver,
    decimal Taken,
    decimal Planned,
    decimal? Remaining,
    int UncountedDays,
    IReadOnlyList<DayOfWeek> Workdays,
    bool WorkdaysAssumed);

/// <summary>Anspruch und Übertrag eines Jahres in Arbeitstagen (ganze oder halbe); ohne <c>Entitlement</c> ist kein Anspruch hinterlegt.</summary>
public sealed record LeaveEntitlementInput(decimal? Entitlement, decimal CarriedOver);

/// <summary>Eine Person, die den persönlichen Dienstplan per Mail bekäme: Name im Haus und die Adresse ihres Anmeldekontos.</summary>
public sealed record PersonalRosterRecipient(Guid EmployeeId, string Name, string Email);

/// <summary>Eine Person ohne gültiges Anmeldekonto (kein Konto, gesperrt oder abgelaufen): sie bekäme keine Mail.</summary>
public sealed record PersonalRosterMissing(Guid EmployeeId, string Name);

/// <summary>Wer die persönlichen Dienstpläne per Mail bekäme und wer nicht (kein Konto, gesperrt oder abgelaufen).</summary>
public sealed record PersonalRosterRecipients(
    IReadOnlyList<PersonalRosterRecipient> Recipients,
    IReadOnlyList<PersonalRosterMissing> Missing);

/// <summary>Versand der persönlichen Dienstpläne: eine oder vier Wochen ab dem Montag der Woche von <c>From</c> (Pflicht, sonst 400); ohne <c>EmployeeId</c> an alle eingeteilten Personen des Standorts.</summary>
public sealed record SendPersonalRostersRequest(DateOnly? From, int Weeks, Guid? EmployeeId);

/// <summary>Ergebnis des Versands: Zahl der in die Queue gelegten Mails und die Namen der Personen ohne gültiges Anmeldekonto.</summary>
public sealed record PersonalRosterSendResult(int Queued, IReadOnlyList<string> Skipped);
