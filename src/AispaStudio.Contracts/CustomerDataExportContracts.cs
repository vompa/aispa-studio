namespace AispaStudio.Contracts;

/// <summary>
/// Daten, die ein Gast selbst bereitgestellt hat, als Datei zum Mitnehmen (Art. 20 DSGVO): Stammdaten, Kontakt, Wünsche, Termine, Eintritte, Warteliste, Einwilligung in Werbung und,
/// nur mit dem Recht „Anamnese lesen“, die Gesundheitsangaben (sonst <paramref name="HealthWithheld"/>). Interne Notizen, Vermerke, Kennzeichen, Nachsorge, Zahlungen und der Verlauf stehen nur in der Auskunft.
/// </summary>
public sealed record CustomerDataExport(
    DateTimeOffset CreatedAt,
    CustomerDataExportProfile Profile,
    CustomerDataExportContact Contact,
    CustomerDataExportPreferences? Preferences,
    IReadOnlyList<CustomerDataExportAppointment> Appointments,
    IReadOnlyList<CustomerDataExportAreaEntry> AreaEntries,
    IReadOnlyList<CustomerDataExportWaitlistEntry> Waitlist,
    CustomerDataExportConsent? MarketingConsent,
    bool HealthWithheld,
    AnamnesisRecordDto? Anamnesis);

public sealed record CustomerDataExportProfile(
    string Name, string? PreferredName, CustomerSalutation Salutation, string? Pronouns, DateOnly? BirthDate, CustomerAddress? Address, string? Language);

public sealed record CustomerDataExportContact(string? Email, IReadOnlyList<string> OtherEmails, string? Phone);

public sealed record CustomerDataExportPreferences(
    string? Pressure, string? Scent, string? RoomTemperature, string? Music, bool? PrefersQuiet, string? FocusAreas, string? AvoidAreas, string? Other);

/// <summary>Termin der buchenden Person; <paramref name="PlaceholderGuest"/> nennt die Nummer, wenn er für einen Gast ohne Namen gebucht ist.</summary>
public sealed record CustomerDataExportAppointment(DateTimeOffset Start, string Treatment, string Location, AppointmentStatus Status, int? PlaceholderGuest = null);

/// <summary>Eintritt in Sauna oder Ruheraum; <paramref name="PlaceholderGuest"/> wie beim Termin.</summary>
public sealed record CustomerDataExportAreaEntry(DateTimeOffset From, DateTimeOffset Until, string Area, string Location, int Persons, bool Cancelled, int? PlaceholderGuest = null);

public sealed record CustomerDataExportWaitlistEntry(DateTimeOffset CreatedAt, DateOnly From, DateOnly Until, string Treatment, string Location, WaitlistStatus Status);

public sealed record CustomerDataExportConsent(string Email, MarketingConsentState State, DateTimeOffset RequestedAt, DateTimeOffset? ConfirmedAt, DateTimeOffset? WithdrawnAt);
