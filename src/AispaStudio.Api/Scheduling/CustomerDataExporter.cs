using AispaStudio.Contracts;

namespace AispaStudio.Api.Scheduling;

/// <summary>
/// Macht aus den geladenen Daten der Auskunft den Export nach Art. 20 DSGVO: nur, was der Gast selbst bereitgestellt hat, an allen Standorten. Die Anamnese steht nur drin, wenn
/// <see cref="CustomerDisclosure.Health.Record"/> gefüllt ist (Recht „Anamnese lesen“); sonst nennt <see cref="CustomerDataExport.HealthWithheld"/>, dass sie vorhanden ist.
/// </summary>
internal static class CustomerDataExporter
{
    public static CustomerDataExport Build(CustomerDisclosure.Data data, DateTimeOffset createdAt)
    {
        var customer = data.Customer;
        return new CustomerDataExport(
            createdAt,
            new CustomerDataExportProfile(
                customer.LegalName, customer.PreferredName, customer.Salutation, customer.Pronouns, customer.BirthDate,
                new CustomerAddress(customer.Street, customer.PostalCode, customer.City, customer.Country), customer.Language),
            new CustomerDataExportContact(customer.Email, data.OtherEmails, customer.Phone),
            data.Preferences is { } p ? new CustomerDataExportPreferences(p.Pressure, p.Scent, p.RoomTemperature, p.Music, p.PrefersQuiet, p.FocusAreas, p.AvoidAreas, p.Other) : null,
            [.. data.Visits.OrderBy(v => v.Start).Select(v => new CustomerDataExportAppointment(v.Start, v.Treatment, v.Location, v.Status, v.PlaceholderGuest))],
            [.. (data.AreaEntries ?? []).OrderBy(e => e.From).Select(e => new CustomerDataExportAreaEntry(e.From, e.Until, e.Area, e.Location, e.Persons, e.Cancelled, e.PlaceholderGuest))],
            [.. (data.WaitWishes ?? []).OrderBy(w => w.CreatedAt).Select(w => new CustomerDataExportWaitlistEntry(w.CreatedAt, w.From, w.Until, w.Treatment, w.Location, w.Status))],
            data.Marketing is { } c ? new CustomerDataExportConsent(c.Email, c.State, c.RequestedAt, c.ConfirmedAt, c.WithdrawnAt) : null,
            data.Health.Present && data.Health.Record is null,
            data.Health.Record);
    }
}
