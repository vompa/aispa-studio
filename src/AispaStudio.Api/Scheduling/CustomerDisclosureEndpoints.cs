using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using AispaStudio.Api.Access;
using AispaStudio.Api.Data;
using AispaStudio.Api.Documents;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.Online;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Sync;
using AispaStudio.Api.System;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Scheduling;

/// <summary>
/// Datenschutz-Auskunft zu einem Gast als PDF (PDF-Ausgaben C, ADR 0092). Recht wie die Kundenkarte; die Auskunft nennt immer alle Standorte, die Anamnese steht nur drin, wenn die Person sie in der App sehen darf.
/// Kein Versand: die Leitung übergibt die Auskunft persönlich oder schickt sie selbst. Dazu der Export der vom Gast bereitgestellten Daten als JSON (Art. 20 DSGVO).
/// Beide Wege schreiben einen Vermerk in <see cref="SentDocuments"/> (T-189 B3), den Nachweis, dass sie erstellt wurden.
/// </summary>
internal static class CustomerDisclosureEndpoints
{
    public static IEndpointRouteBuilder MapCustomerDisclosureEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/customers/{customerId:guid}").WithTags("Kunden").RequirePermission(AccessRight.ViewCalendar);
        group.MapGet("/history/pdf", async Task<Results<FileContentHttpResult, NotFound>> (
                Guid customerId, ClaimsPrincipal user, AispaDbContext db, OnlineDbContext online, AccessService access, AnamnesisStore anamnesis, EntityHistory history,
                DocumentHeaders headers, HealthAccessLog log, SentDocuments sent, IUnassignedSenderMailQuery senderMails, CancellationToken ct) =>
            {
                if (await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == customerId && c.DeletedAt == null, ct) is not { } customer)
                {
                    return TypedResults.NotFound();
                }

                var data = await LoadLoggedAsync(customer, user, db, online, access, anamnesis, history, log, senderMails, ct);
                var pdf = CustomerDisclosure.Build(data, await headers.ForAsync(null, user, ct));

                // Der Vermerk entsteht nach dem Laden: die gerade erzeugte Auskunft nennt sich nicht selbst als frühere.
                await sent.RecordAsync(SentDocument.CustomerDisclosureKind, customerId, "", "", user, ct, SentDocument.CreatedChannel);
                return DocumentFiles.Pdf(pdf, CustomerDisclosure.FileName(customer));
            })
            .WithName("CustomerDisclosurePdf")
            .WithSummary("Datenschutz-Auskunft nach Art. 15 DSGVO als PDF: Stammdaten, Kontakt, Wünsche, Termine mit Notiz und Stornogrund, Nachsorge, Terminserien, Eintritte, Warteliste, Zahlungen, Gutscheine, Einwilligung in Werbung, Nachrichten, Nachrichten an den Gast, Online-Konto, Verlauf der Änderungen, immer alle Standorte; "
                + "die Anamnese nur mit dem Recht „Anamnese lesen“, sonst ein fester Satz. Jedes Erzeugen wird vermerkt und steht in der nächsten Auskunft unter „Frühere Auskünfte“. Anonymisierte Gäste sind nicht gefunden, dann entsteht auch kein Vermerk.");

        group.MapGet("/export", async Task<Results<FileContentHttpResult, NotFound>> (
                Guid customerId, ClaimsPrincipal user, AispaDbContext db, OnlineDbContext online, AccessService access, AnamnesisStore anamnesis, EntityHistory history,
                HealthAccessLog log, SentDocuments sent, IUnassignedSenderMailQuery senderMails, TimeProvider time, CancellationToken ct) =>
            {
                if (await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == customerId && c.DeletedAt == null, ct) is not { } customer)
                {
                    return TypedResults.NotFound();
                }

                var data = await LoadLoggedAsync(customer, user, db, online, access, anamnesis, history, log, senderMails, ct);
                var json = JsonSerializer.SerializeToUtf8Bytes(CustomerDataExporter.Build(data, time.GetUtcNow()), ExportJson);
                await sent.RecordAsync(SentDocument.CustomerDataExportKind, customerId, "", "", user, ct, SentDocument.CreatedChannel);
                return TypedResults.File(json, "application/json", DocumentFiles.JsonName("Daten", customer.LegalName));
            })
            .WithName("CustomerDataExport").WithoutResponseCompression()
            .WithSummary("Export nach Art. 20 DSGVO als JSON-Datei: die Daten, die der Gast selbst bereitgestellt hat (Stammdaten, Kontakt, Wünsche, Termine, Eintritte, Warteliste, Einwilligung in Werbung), immer alle Standorte; "
                + "ohne interne Notizen, Vermerke, Kennzeichen, Stornogründe, Nachsorge, Zahlungen und Verlauf. Die Anamnese nur mit dem Recht „Anamnese lesen“, sonst „healthWithheld“. Anonymisierte Gäste sind nicht gefunden.");
        return routes;
    }

    private static readonly JsonSerializerOptions ExportJson = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Lädt die Daten des Gastes für Auskunft und Export; die Anamnese nur mit dem Recht, und dann mit Eintrag im Zugriffsprotokoll.</summary>
    private static async Task<CustomerDisclosure.Data> LoadLoggedAsync(
        Customer customer, ClaimsPrincipal user, AispaDbContext db, OnlineDbContext online, AccessService access, AnamnesisStore anamnesis, EntityHistory history, HealthAccessLog log,
        IUnassignedSenderMailQuery senderMails, CancellationToken ct)
    {
        var rights = (await access.CurrentAsync(ct))!;
        var data = await LoadAsync(customer, rights, db, online, anamnesis, history, senderMails, ct);
        if (data.Health.Record is not null)
        {
            await log.WriteAsync(user, customer.Id, null, HealthAccessPurpose.Disclosure, ct);
        }

        return data;
    }

    private static async Task<CustomerDisclosure.Data> LoadAsync(
        Customer customer, UserAccess rights, AispaDbContext db, OnlineDbContext online, AnamnesisStore anamnesis, EntityHistory history,
        IUnassignedSenderMailQuery senderMails, CancellationToken ct)
    {
        var id = customer.Id;
        var locations = await db.Locations.AsNoTracking().Select(l => new { l.Id, l.Name, l.Currency }).ToDictionaryAsync(l => l.Id, ct);
        var appointments = await db.Appointments.AsNoTracking().Include(a => a.Treatment).Where(a => a.CustomerId == id).ToListAsync(ct);
        // Der Termin eines Gastes ohne Namen bleibt stehen (die Person hat gebucht), seine Notiz, sein Stornogrund und seine Nachsorge gehören aber nicht zu ihr.
        var visits = appointments
            .Select(a => new CustomerDisclosure.Visit(
                a.Start, a.Treatment.Name, locations[a.LocationId].Name, a.Status, a.Price, locations[a.LocationId].Currency,
                a.PlaceholderGuest is null ? a.Note : null, a.PlaceholderGuest is null ? a.CancelReason : null, a.PlaceholderGuest)).ToList();
        var appointmentIds = appointments.Select(a => a.Id).ToList();

        var registers = await db.CashRegisters.AsNoTracking().Select(r => new { r.Id, r.Code, r.FiscalId, r.LocationId }).ToDictionaryAsync(r => r.Id, ct);
        var receipts = await db.Receipts.AsNoTracking().Include(r => r.Payments).Where(r => r.CustomerId == id).ToListAsync(ct);
        var payments = receipts
            .Select(r => new CustomerDisclosure.Payment(
                r.IssuedAt, $"{RegisterCodes.DocumentPrefix(registers[r.RegisterId].Code, registers[r.RegisterId].FiscalId)}-{r.Number}", ReceiptPrinter.KindLabel(r.Kind), r.Total, PaymentMethods.Way(r.Payments.Select(p => p.Method)),
                locations[registers[r.RegisterId].LocationId].Currency)).ToList();

        var currency = locations.Values.OrderBy(l => l.Name).Select(l => l.Currency).FirstOrDefault() ?? "EUR";
        var ownReceipts = receipts.Select(r => (Guid?)r.Id).ToHashSet();
        var vouchers = (await CustomerVouchers.Of(db, id).OrderBy(v => v.CreatedAt).ToListAsync(ct))
            .Select(v => new CustomerDisclosure.VoucherLine(v.Code, v.Kind.ToString(), v.InitialValue, v.Balance, v.Status, v.UnitsLeft, v.ValidUntil, currency,
                IsForeign: v.CustomerId != id && !ownReceipts.Contains(v.SoldOnReceiptId))).ToList();

        var otherEmails = await db.CustomerEmails.AsNoTracking().Where(e => e.CustomerId == id).OrderBy(e => e.Address).Select(e => e.Address).ToListAsync(ct);
        var flags = (await db.CustomerFlags.AsNoTracking().Where(f => f.CustomerId == id && f.RemovedAt == null).Select(f => f.Kind).ToListAsync(ct)).Select(CustomerDisclosure.FlagLabel).ToList();
        var preferences = await db.CustomerPreferences.AsNoTracking().FirstOrDefaultAsync(p => p.CustomerId == id, ct);
        var hasAccount = await online.Users.AsNoTracking().AnyAsync(a => a.CustomerId == id, ct);
        var present = await anamnesis.LatestSubmittedAtAsync(id, ct) is not null;
        var health = new CustomerDisclosure.Health(present, present && rights.Has(AccessRight.ViewHealthData) ? await anamnesis.LatestAsync(id, ct) : null);
        var rooms = await db.Rooms.AsNoTracking().Select(r => new { r.Id, r.Name }).ToDictionaryAsync(r => r.Id, r => r.Name, ct);
        var areaEntries = (await db.AreaVisits.AsNoTracking().Where(v => v.CustomerId == id).ToListAsync(ct))
            .Select(v => new CustomerDisclosure.AreaEntry(v.From, v.Until, rooms.GetValueOrDefault(v.RoomId) ?? "Bereich", locations[v.LocationId].Name, v.Persons, v.IsCancelled, v.PlaceholderGuest is null ? v.Note : null, v.PlaceholderGuest)).ToList();
        var consent = await db.MarketingConsents.AsNoTracking().Where(c => c.CustomerId == id)
            .Select(c => new CustomerDisclosure.Consent(c.Email, c.State, c.Source, c.RequestedAt, c.ConfirmedAt, c.WithdrawnAt)).FirstOrDefaultAsync(ct);
        var unassigned = await senderMails.IdsFromSenderAsync(customer, ct);
        var messages = (await db.InboundMails.AsNoTracking().Where(m => m.CustomerId == id || unassigned.Contains(m.Id)).OrderByDescending(m => m.ReceivedAt)
                .Select(m => new { m.ReceivedAt, m.Channel, m.From, m.Subject }).ToListAsync(ct))
            .Select(m => new CustomerDisclosure.Message(m.ReceivedAt, MailIntakeProcessor.ChannelName(m.Channel), m.From, m.Subject)).ToList();
        var treatments = await db.Treatments.AsNoTracking().Select(t => new { t.Id, t.Name }).ToDictionaryAsync(t => t.Id, t => t.Name, ct);
        var waitEntries = await online.WaitlistEntries.AsNoTracking().Where(w => w.CustomerId == id).ToListAsync(ct);
        var waitWishes = waitEntries
            .Where(w => locations.ContainsKey(w.LocationId))
            .Select(w => new CustomerDisclosure.WaitWish(w.CreatedAt, w.From, w.Until, treatments.GetValueOrDefault(w.TreatmentId) ?? "Behandlung", locations[w.LocationId].Name, w.Status))
            .ToList();
        var followUps = (await db.AppointmentFollowUps.AsNoTracking().Where(f => appointmentIds.Contains(f.AppointmentId)).ToListAsync(ct))
            .Join(appointments.Where(a => a.PlaceholderGuest is null), f => f.AppointmentId, a => a.Id, (f, a) => new CustomerDisclosure.FollowUp(f.UpdatedAt, a.Start, a.Treatment.Name, f.Note)).ToList();
        var series = (await db.AppointmentSeries.AsNoTracking().Where(s => s.CustomerId == id).OrderBy(s => s.CreatedAt).ToListAsync(ct))
            .Select(s => new CustomerDisclosure.SeriesLine(
                treatments.GetValueOrDefault(s.TreatmentId) ?? "Behandlung", locations[s.LocationId].Name, s.IntervalWeeks, s.Problem)).ToList();
        var country = await db.Tenants.AsNoTracking().Where(t => t.Id == db.CurrentTenantId).Select(t => t.Country).FirstOrDefaultAsync(ct);
        var sentMessages = await SentMessagesAsync(db, appointmentIds, receipts.Select(r => r.Id).ToList(), waitEntries.Select(w => w.Id).ToList(), ct);
        var priorDisclosures = (await SentDocuments.ListAllChannelsAsync(db, SentDocument.CustomerDisclosureKind, [id], ct)).GetValueOrDefault(id, [])
            .Select(d => new CustomerDisclosure.PriorDisclosure(d.SentAt, d.SentBy)).ToList();
        return new CustomerDisclosure.Data(customer, otherEmails, preferences, flags, visits, payments, vouchers, hasAccount, health, await history.ForCustomerAsync(id, ct),
            areaEntries, consent, messages, waitWishes, followUps, series, sentMessages, country, priorDisclosures);
    }

    /// <summary>Gesendete Bestätigungen und Belege auf allen Wegen zu seinen Terminen und Belegen sowie zugestellte Absagen (mit Text) zu seinen Terminen und Einträgen der Warteliste.</summary>
    private static async Task<List<CustomerDisclosure.SentMessage>> SentMessagesAsync(
        AispaDbContext db, IReadOnlyCollection<Guid> appointmentIds, IReadOnlyCollection<Guid> receiptIds, IReadOnlyCollection<Guid> waitlistEntryIds, CancellationToken ct)
    {
        var documents = (await SentDocuments.ListAllChannelsAsync(db, SentDocument.AppointmentConfirmationKind, appointmentIds, ct)).Values
            .Concat((await SentDocuments.ListAllChannelsAsync(db, SentDocument.ReceiptKind, receiptIds, ct)).Values)
            .SelectMany(d => d)
            .Select(d => new CustomerDisclosure.SentMessage(d.SentAt, d.Channel switch
            {
                SentDocument.PrintChannel => "Druck",
                SentDocument.HandoverChannel => "Übergabe",
                _ => "Mail",
            }, d.To, d.Subject, null));
        var notices = (await db.ClosureNotices.AsNoTracking()
                .Where(n => n.State == ClosureNoticeState.Sent
                    && ((n.AppointmentId != null && appointmentIds.Contains(n.AppointmentId.Value))
                        || (n.WaitlistEntryId != null && waitlistEntryIds.Contains(n.WaitlistEntryId.Value))))
                .ToListAsync(ct))
            .Select(n => new CustomerDisclosure.SentMessage(n.SentAt ?? n.CreatedAt, n.Channel == ClosureChannel.Sms ? "SMS" : "Mail", "", n.Subject ?? "", n.Text));
        return [.. documents, .. notices];
    }
}
