namespace AispaStudio.Api.Scheduling;

/// <summary>Gemeinsame Bedingung für Besuchszahlen einer Person.</summary>
public static class AppointmentVisits
{
    /// <summary>
    /// Nur Termine der Person selbst: Ein Termin eines Gastes ohne Namen (<see cref="Appointment.PlaceholderGuest"/>) gehört der buchenden Person
    /// nicht als Besuch. Gilt für Besuchs- und Terminzahlen und den Stammgast-Erlass von Gebühr und Anzahlung,
    /// nicht für Umsatz, die Zahlung selbst und die No-Shows, die für Gebühr, Anzahlung und Online-Sperre zählen.
    /// </summary>
    public static IQueryable<Appointment> OwnVisits(this IQueryable<Appointment> appointments) => appointments.Where(a => a.PlaceholderGuest == null);
}
