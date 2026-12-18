using System.Security.Claims;
using AispaStudio.Api.Access;
using AispaStudio.Api.Documents;
using AispaStudio.Api.Exports;
using AispaStudio.Api.Mail;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Wolverine;

namespace AispaStudio.Api.Roster;

/// <summary>Persönliche Dienstpläne per Mail: Vorbereitung (wer bekäme eine Mail) und Versand.</summary>
internal interface IRosterMails
{
    /// <summary>Die Vorbereitung für den Zeitraum; null, wenn der Standort fehlt (oder zu einem anderen Unternehmen gehört) oder die gewählte Person nicht zum Standort gehört.</summary>
    Task<RosterMails.Preparation?> PrepareAsync(Guid locationId, DateOnly from, int weeks, Guid? employeeId, ClaimsPrincipal user, CancellationToken ct);

    /// <summary>Legt je Person mit Adresse eine Mail in die Queue und vermerkt sie bei der Person; Personen ohne Adresse stehen in <see cref="PersonalRosterSendResult.Skipped"/>.</summary>
    Task<PersonalRosterSendResult> SendAsync(RosterMails.Preparation prepared, ClaimsPrincipal user, CancellationToken ct);
}

/// <summary>
/// Persönliche Dienstpläne per Mail: je Person eine eigene Mail über die Queue, mit ihrem PDF und ihrer Kalenderdatei (nur Dienste, gleicher Zeitraum). Es gilt der veröffentlichte Stand.
/// Empfänger ist die Person selbst: PDF und Kalenderdatei nennen darum alle ihre Dienste, auch an Standorten, die die sendende Leitung nicht sehen darf; die Antwort an die Leitung
/// verrät davon nichts. Die Adresse kommt nur aus dem Anmeldekonto der Person (gültiger Zugang), nie aus der Anfrage.
/// </summary>
internal sealed class RosterMails(
    IPersonalRosterQuery query, AccessService accessService, DocumentHeaders headers, SentDocuments sent, TenantContext tenants, IMessageBus bus, TimeProvider time) : IRosterMails
{
    /// <summary>Alles, was Vorschau und Versand gemeinsam brauchen; die Pläne gelten für alle Personen und sind einmal geladen.</summary>
    internal sealed record Preparation(RosterRecipientSet Recipients, int Weeks, DocumentHeader Header)
    {
        public Location Location => Recipients.Location;

        public DateOnly Start => Recipients.Start;

        public IReadOnlyList<RosterCandidate> Candidates => Recipients.Candidates;
    }

    public async Task<Preparation?> PrepareAsync(Guid locationId, DateOnly from, int weeks, Guid? employeeId, ClaimsPrincipal user, CancellationToken ct) =>
        await query.RecipientsAsync(locationId, from, weeks, employeeId, (await accessService.CurrentAsync(ct))!, ct) is { } recipients
            ? new Preparation(recipients, weeks, await headers.ForAsync(locationId, user, ct))
            : null;

    public static PersonalRosterRecipients Preview(Preparation prepared) => new(
        [.. prepared.Candidates.Where(c => c.Email is not null).Select(c => new PersonalRosterRecipient(c.Employee.Id, c.Employee.InHouseName, c.Email!))],
        [.. prepared.Candidates.Where(c => c.Email is null).Select(c => new PersonalRosterMissing(c.Employee.Id, c.Employee.InHouseName))]);

    /// <remarks>
    /// Erst entstehen alle Mails, dann werden alle Vermerke in einem einzigen Speichern abgelegt, und erst danach gehen die Mails in die Queue: Scheitert das Bauen oder Speichern,
    /// ist noch nichts verschickt, und ein Wiederholen schickt keine Mail doppelt. Fällt erst das Einreihen aus, stehen Vermerke ohne Mail da, und ein Wiederholen schickt die schon
    /// eingereihten noch einmal (bewusst in Kauf genommen, ADR 0123).
    /// </remarks>
    public async Task<PersonalRosterSendResult> SendAsync(Preparation prepared, ClaimsPrincipal user, CancellationToken ct)
    {
        var tenantId = tenants.TenantId!.Value;
        var data = new PersonalRosterDocument.Data(
            "", prepared.Location.Id, prepared.Location.Name, prepared.Start, prepared.Weeks, [],
            prepared.Recipients.Locations.ToDictionary(l => l.Key, l => l.Value.Name), prepared.Recipients.PublishedAt);
        var zone = ExportRequests.ZoneOf(prepared.Location);
        var subject = Subject(prepared);
        List<(Guid EmployeeId, string To, SendSpaMail Message)> mails = [];
        foreach (var candidate in prepared.Candidates.Where(c => c.Email is not null))
        {
            var employee = candidate.Employee;
            var days = prepared.Recipients.Plans[employee.Id];
            var person = data with { FileLabel = employee.InHouseName, People = [new PersonalRosterDocument.Person(employee.InHouseName, days)] };
            var events = AppointmentExports.ShiftEvents(employee, days, prepared.Recipients.Locations);
            events.Sort((a, b) => a.Start.CompareTo(b.Start));
            MailAttachment[] attachments =
            [
                new(PersonalRosterDocument.FileName(person), DocumentFiles.PdfContentType, PersonalRosterDocument.Build(person, prepared.Header)),
                new(ExportFiles.Name($"Kalender {employee.InHouseName}", ExportFormat.Ics, prepared.Start), ExportFiles.ContentType(ExportFormat.Ics),
                    ICalWriter.Write(events, zone, time.GetUtcNow())),
            ];
            var mail = new OutgoingMail(candidate.Email!, subject, Text(prepared, employee.InHouseName), Attachments: attachments).At(prepared.Location.Id);
            mails.Add((employee.Id, candidate.Email!, new SendSpaMail(tenantId, mail)));
        }

        await sent.RecordManyAsync(SentDocument.PersonalRosterKind, [.. mails.Select(m => (m.EmployeeId, m.To))], subject, user, ct);
        foreach (var (_, _, message) in mails)
        {
            await bus.PublishAsync(message);
        }

        return new PersonalRosterSendResult(mails.Count, [.. prepared.Candidates.Where(c => c.Email is null).Select(c => c.Employee.InHouseName)]);
    }

    private static string Period(Preparation prepared) =>
        $"vom {DocumentBuilder.Date(prepared.Start)} bis {DocumentBuilder.Date(prepared.Start.AddDays((7 * prepared.Weeks) - 1))}";

    private static string Subject(Preparation prepared) => $"Ihr Dienstplan {Period(prepared)}";

    private static string Text(Preparation prepared, string name) =>
        $"Hallo {name},\n\nanbei erhalten Sie Ihren Dienstplan {Period(prepared)} als PDF und als Kalenderdatei für Ihren Kalender.{DocumentMails.Closing(prepared.Header.SpaName)}";
}
