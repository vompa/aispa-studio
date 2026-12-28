using AispaStudio.Api.Data;
using AispaStudio.Api.Mail;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.MailIntake.Channels;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Wolverine;

namespace AispaStudio.Api.Online;

/// <summary>
/// Nachrichten zu Karte und Anzahlung an den Gast: per Mail, ohne Mailadresse oder Mailversand per SMS an die Handynummer aus seiner Kundenkarte (Auftraggeber,
/// 18.11.2026). Eine leere Mailadresse an Hinterlegung oder Anzahlung heißt „per SMS“. Die SMS trägt den Betreff der Mail (schon in der Sprache
/// des Gastes) und, wo es einen gibt, den Link. Ein Fehler beim SMS-Versand bricht nichts ab: Belastung, Beleg und Erstattung sind dann schon
/// gebucht, das Team sieht den Stand am Termin.
/// </summary>
internal sealed partial class GuestMessages(
    AispaDbContext db,
    IMessageBus bus,
    TenantContext tenants,
    ITextMessageSender texts,
    IOptions<TextChannelOptions> channels,
    SpaMailSender mails,
    ILogger<GuestMessages> logger)
{
    /// <summary>Ist ein SMS-Anbieter eingerichtet?</summary>
    public bool CanText => !string.IsNullOrWhiteSpace(channels.Value.SmsProvider);

    /// <summary>Handynummer des Gastes im Format E.164, sonst <c>null</c>.</summary>
    public static string? Phone(Customer customer) => PhoneNumbers.Normalize(customer.Phone ?? "") is { Length: > 0 } phone ? phone : null;

    /// <summary>Mailadresse des Gastes, wenn eine Mail dorthin wirklich hinausgeht; sonst leer, dann geht die Nachricht per SMS.</summary>
    public async Task<string> MailAddressAsync(Customer customer, CancellationToken ct) =>
        !string.IsNullOrWhiteSpace(customer.Email) && await mails.CanDeliverAsync(ct) ? customer.Email : "";

    /// <summary>Welche Kontaktdaten für Mail und SMS fehlen; <c>null</c>, wenn es eine Mailadresse oder eine Handynummer samt SMS-Anbieter gibt.</summary>
    public string? MissingContact(Customer customer) =>
        !string.IsNullOrWhiteSpace(customer.Email) || (CanText && Phone(customer) is not null) ? null
        : CanText ? "Für den Gast ist weder eine E-Mail-Adresse noch eine Handynummer hinterlegt."
        : "Für den Gast ist keine E-Mail-Adresse hinterlegt, und SMS sind nicht eingerichtet.";

    /// <summary>Warum gerade nichts den Gast erreicht, mit dem Weg zur Lösung; <c>null</c>, wenn eine Mail oder SMS hinausgeht.</summary>
    public async Task<string?> UnreachableReasonAsync(Customer customer, CancellationToken ct) =>
        MissingContact(customer) is { } missing ? missing
        : (CanText && Phone(customer) is not null) || (await MailAddressAsync(customer, ct)).Length > 0 ? null
        : CanText ? "Es ist kein Mailversand eingerichtet, und für den Gast ist keine Handynummer für eine SMS hinterlegt. Handynummer eintragen."
        : "Es ist kein Mailversand eingerichtet, und SMS sind nicht eingerichtet. Die Leitung richtet einen der beiden Wege ein.";

    /// <summary>
    /// Die Mail, oder ohne Empfänger deren Betreff mit <paramref name="link"/> als SMS an <paramref name="customerId"/>. Ist der Mailversand seit der Buchung
    /// weggefallen, geht nichts hinaus und es bleibt beim Eintrag im Log.
    /// Mit <paramref name="via"/> wird die Mail Teil von dessen Transaktion (<see cref="IOrderCompletion"/>).
    /// </summary>
    public async Task SendAsync(OutgoingMail mail, Guid customerId, string? link, CancellationToken ct, IMessageBus? via = null)
    {
        if (!string.IsNullOrWhiteSpace(mail.To))
        {
            if (await mails.CanDeliverAsync(ct))
            {
                await (via ?? bus).PublishGuestMailAsync(tenants, mail);
            }
            else
            {
                NoMailRoute(logger, customerId);
            }

            return;
        }

        await TextAsync(customerId, link is null ? mail.Subject : $"{mail.Subject}: {link}", ct);
    }

    /// <summary>Eine SMS an den Gast; ohne Nummer oder Anbieter bleibt es bei einem Eintrag im Log.</summary>
    public async Task TextAsync(Guid customerId, string text, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == customerId, ct);
        if (customer is null || Phone(customer) is not { } phone || !CanText)
        {
            Unreachable(logger, customerId);
            return;
        }

        try
        {
            // Von der eigenen Nummer des Spas, damit eine Antwort des Gastes wieder beim richtigen Spa landet.
            var own = await IntakeRoutes.OwnAsync(db, BookingChannel.Sms, ct);
            await texts.SendAsync(new OutgoingText(BookingChannel.Sms, phone, text, From: own?.Address, SenderId: own?.SenderId), ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException)
        {
            TextFailed(logger, customerId, ex.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Gast {CustomerId} hat weder Mailadresse noch Handynummer für eine SMS; Nachricht nicht gesendet.")]
    private static partial void Unreachable(ILogger logger, Guid customerId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Kein Mailversand eingerichtet; Nachricht an Gast {CustomerId} nicht gesendet.")]
    private static partial void NoMailRoute(ILogger logger, Guid customerId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SMS an Gast {CustomerId} nicht gesendet: {Error}")]
    private static partial void TextFailed(ILogger logger, Guid customerId, string error);
}
