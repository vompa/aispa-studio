using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AispaStudio.Api.Data;
using AispaStudio.Api.Online;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Wolverine;

namespace AispaStudio.Api.MailIntake.Channels;

/// <summary>
/// Webhooks der Anbieter für SMS, WhatsApp und Anrufe. Ohne Anmeldung, aber jeder Aufruf muss die Signatur bzw. den
/// Schlüssel des Anbieters tragen; ohne Konfiguration antworten sie mit 404. Eingehende Nachrichten gehen wie Mails über
/// <see cref="MailIngestion"/> in die Queue, der Webhook antwortet sofort.
/// </summary>
internal static class ChannelHookEndpoints
{
    /// <summary>Größter Body der Webhooks von Twilio und Meta (Meta schickt nach eigener Angabe bis 3 MB); Aufnahmen haben ihre eigene Grenze (<see cref="VoiceOptions.MaxRecordingBytes"/>).</summary>
    private const long MaxBodyBytes = 3 * 1024 * 1024;

    public static IEndpointRouteBuilder MapChannelHookEndpoints(this IEndpointRouteBuilder routes)
    {
        var all = routes.MapGroup("/api/hooks").AllowAnonymous().ExcludeFromDescription().RequireRateLimiting(OnlineSetup.PublicRateLimit);
        var hooks = all.MapGroup("").AddEndpointFilter(LimitBodyAsync);

        hooks.MapPost("/twilio/messages", async (HttpRequest request, IOptions<TwilioOptions> options, MailIngestion ingestion,
            TimeProvider time, CancellationToken ct) =>
        {
            var o = options.Value;
            if (!o.IsConfigured)
            {
                return Results.NotFound();
            }

            var url = o.WebhookUrl ?? $"{request.Scheme}://{request.Host}{request.Path}{request.QueryString}";
            if (await ReadTwilioAsync(request, o.AuthToken!, url, ct) is not { } form)
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            if (TwilioWebhook.ToIncoming(form, time.GetUtcNow()) is { } message)
            {
                await ingestion.IngestAsync(message, ct);
            }

            return EmptyTwiml();
        });

        // Eigene Twilio-Verbindung eines Spas. Für SMS ist sie nicht eingerichtet: sie werden nur abgelegt.
        hooks.MapPost("/twilio/messages/{accountId:guid}", async (Guid accountId, HttpRequest request, IWhatsAppAccountService accounts,
            IWhatsAppAccountRepository numbers, TenantContext tenants, MailIngestion ingestion, TimeProvider time, CancellationToken ct) =>
        {
            if (await accounts.FindForHookAsync(accountId, WhatsAppProvider.Twilio, ct) is not { } account)
            {
                return Results.NotFound();
            }

            var form = await ReadTwilioAsync(request, account.AccessToken, account.WebhookUrl, ct);
            tenants.Use(account.TenantId);
            await numbers.SetRejectedAsync(account.Id, form is null ? time.GetUtcNow() : null, ct);
            if (form is null)
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            if (TwilioWebhook.ToIncoming(form, time.GetUtcNow()) is { } message)
            {
                var incoming = Via(message, account.PhoneNumber, account.Id, account.Enabled);
                if (message.Channel == BookingChannel.WhatsApp)
                {
                    await ingestion.IngestAsync(incoming, ct);
                    await numbers.SetReceivedAsync(account.Id, time.GetUtcNow(), ct);
                }
                else
                {
                    await ingestion.IngestAsync(incoming with { ReviewNote = SmsNotSetUpNote }, ct);
                }
            }

            return EmptyTwiml();
        });

        // Anruf über Twilio: Ansage, dann Aufnahme. Das Spa steht in ?spa= oder gehört zur angerufenen Nummer.
        hooks.MapPost("/twilio/voice", async (HttpRequest request, IOptions<TwilioOptions> options, IOptions<VoiceOptions> voice,
            AispaDbContext db, TenantContext tenants, IOptions<MailIntakeOptions> intake, CancellationToken ct) =>
        {
            var o = options.Value;
            if (!o.IsConfigured)
            {
                return Results.NotFound();
            }

            var form = (await request.ReadFormAsync(ct)).ToDictionary(f => f.Key, f => f.Value.ToString());
            if (!TwilioWebhook.IsValid(o.AuthToken!, TwilioVoice.PublicUrl(o, request), form, request.Headers["X-Twilio-Signature"]))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            var tenantId = tenants.TenantId
                ?? (await IntakeRoutes.FindAsync(db, BookingChannel.Phone, form.GetValueOrDefault("To") ?? "", ct))?.TenantId;
            var name = tenantId is { } id
                ? await db.Tenants.IgnoreQueryFilters().Where(t => t.Id == id).Select(t => t.Name).FirstOrDefaultAsync(ct)
                : null;
            var action = $"{TwilioVoice.Base(o, request)}{TwilioVoice.RecordingPath}{request.QueryString}";
            return Results.Content(TwilioVoice.Greeting(name ?? intake.Value.SpaName, action, voice.Value.MaxRecordingSeconds), "text/xml");
        });

        // Aufnahme fertig: Twilio nennt die Adresse der Aufnahme; holen und abschreiben erledigt die Queue.
        hooks.MapPost("/twilio/voice/recording", async (HttpRequest request, IOptions<TwilioOptions> options, TenantContext tenants,
            IMessageBus bus, TimeProvider time, CancellationToken ct) =>
        {
            var o = options.Value;
            if (!o.IsConfigured)
            {
                return Results.NotFound();
            }

            var form = (await request.ReadFormAsync(ct)).ToDictionary(f => f.Key, f => f.Value.ToString());
            if (!TwilioWebhook.IsValid(o.AuthToken!, TwilioVoice.PublicUrl(o, request), form, request.Headers["X-Twilio-Signature"]))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            var caller = PhoneNumbers.Normalize(form.GetValueOrDefault("From") ?? "");
            if (form.GetValueOrDefault("RecordingUrl") is not { Length: > 0 } url || form.GetValueOrDefault("CallSid") is not { Length: > 0 } callSid
                || caller.Length <= 4)
            {
                // Aufgelegt vor dem Ton oder anonym: nichts zu verarbeiten.
                return Results.Content(TwilioVoice.HangUp(), "text/xml");
            }

            await bus.PublishAsync(new TwilioRecordingReceived(
                tenants.TenantId, callSid, caller, PhoneNumbers.Normalize(form.GetValueOrDefault("To") ?? ""), url,
                form.GetValueOrDefault("RecordingSid"), time.GetUtcNow()));
            return Results.Content(TwilioVoice.Goodbye(), "text/xml");
        });

        hooks.MapGet("/whatsapp", (HttpRequest request, IOptions<MetaWhatsAppOptions> options) =>
            options.Value is { IsConfigured: true } o ? Challenge(request, o.VerifyToken!) : Results.NotFound());

        hooks.MapPost("/whatsapp", async (HttpRequest request, IOptions<MetaWhatsAppOptions> options, MailIngestion ingestion, CancellationToken ct) =>
            options.Value is { IsConfigured: true } o
                ? await ReceiveWhatsAppAsync(request, o.AppSecret!, (_, message) => ingestion.IngestAsync(message, ct), ct)
                : Results.NotFound());

        // Eigene Meta-Verbindung eines Spas: Prüfschlüssel, App-Geheimnis und Mandant kommen aus der Verbindung.
        hooks.MapGet("/whatsapp/{accountId:guid}", async (Guid accountId, HttpRequest request, IWhatsAppAccountService accounts,
                CancellationToken ct) =>
            await accounts.FindForHookAsync(accountId, WhatsAppProvider.Meta, ct) is { VerifyToken: { } verifyToken }
                ? Challenge(request, verifyToken)
                : Results.NotFound());

        // Ohne eigene Adresse je Nummer schickt Meta alle Nummern einer App hierher (ADR 0131, Nachtrag). Geprüft wird mit dem Geheimnis dieser Verbindung.
        hooks.MapPost("/whatsapp/{accountId:guid}", async (Guid accountId, HttpRequest request, IWhatsAppAccountService accounts,
            IWhatsAppAccountRepository numbers, TenantContext tenants, MailIngestion ingestion, TimeProvider time, CancellationToken ct) =>
        {
            if (await accounts.FindForHookAsync(accountId, WhatsAppProvider.Meta, ct) is not
                { AppSecret: { } appSecret, PhoneNumberId: { } phoneNumberId } account)
            {
                return Results.NotFound();
            }

            return await ReceiveWhatsAppAsync(request, appSecret, async (addressedId, message) =>
            {
                if (addressedId == phoneNumberId)
                {
                    await ingestion.IngestAsync(Via(message, account.PhoneNumber, account.Id, account.Enabled), ct);
                    await numbers.SetReceivedAsync(account.Id, time.GetUtcNow(), ct);
                }
                else if (addressedId is not null && await numbers.FindByPhoneNumberIdAsync(addressedId, ct) is { } other)
                {
                    await ingestion.IngestAsync(Via(message, other.PhoneNumber, other.Id, other.Enabled), ct);
                    await numbers.SetReceivedAsync(other.Id, time.GetUtcNow(), ct);
                }
                else
                {
                    // „To“ bleibt die angeschriebene Nummer: So antwortet darauf keine andere.
                    await ingestion.IngestAsync(message with { WhatsAppAccountId = account.Id, ReviewNote = NotConnectedNote(message.To) }, ct);
                }
            }, ct, signatureChecked: async valid =>
            {
                // Ab hier sucht der Mandantenfilter nur unter den Verbindungen dieses Spas.
                tenants.Use(account.TenantId);
                await numbers.SetRejectedAsync(account.Id, valid ? null : time.GetUtcNow(), ct);
            });
        });

        all.MapPost("/voice/recordings", async (HttpRequest request, string? from, string? to, string? callId, string? language,
            IOptions<VoiceOptions> options, ISpeechToText speech, MailIngestion ingestion, TimeProvider time, CancellationToken ct) =>
        {
            var o = options.Value;
            if (!o.IsConfigured)
            {
                return Results.NotFound();
            }

            var key = request.Headers["X-Aispa-Voice-Key"].ToString();
            if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(o.ApiKey!)))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            if (string.IsNullOrWhiteSpace(from) || PhoneNumbers.Normalize(from) is not { Length: > 4 } caller)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["from"] = ["Nummer des Anrufers fehlt."] });
            }

            using var audio = await ReadBodyAsync(request, o.MaxRecordingBytes, ct);
            if (audio is null)
            {
                return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
            }

            var transcript = await speech.TranscribeAsync(audio, request.ContentType ?? "application/octet-stream", language, ct);
            var body = Mailboxes.MimeMail.Trim(transcript.Text);
            var id = await ingestion.IngestAsync(new IncomingMail(
                $"<call:{(string.IsNullOrWhiteSpace(callId) ? Guid.NewGuid().ToString("N") : callId.Trim())}>",
                caller,
                null,
                PhoneNumbers.Normalize(to ?? ""),
                "Anruf",
                body,
                time.GetUtcNow(),
                SenderVerified: true,
                BookingChannel.Phone,
                ReviewNote: body.Length == 0 ? IncomingMail.UnintelligibleCallNote : null), ct);
            return Results.Accepted(value: new { id });
        });

        return routes;
    }

    /// <summary>Liest den Body vor dem Endpunkt bis zur Grenze ein; darüber 413, bevor Signatur oder Formular geprüft werden.</summary>
    private static async ValueTask<object?> LimitBodyAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var request = context.HttpContext.Request;
        using var body = await ReadBodyAsync(request, MaxBodyBytes, context.HttpContext.RequestAborted);
        if (body is null)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        request.Body = body;
        return await next(context);
    }

    /// <summary>Der Body im Speicher; null, sobald er größer als <paramref name="maxBytes"/> ist, auch ohne <c>Content-Length</c>.</summary>
    private static async Task<MemoryStream?> ReadBodyAsync(HttpRequest request, long maxBytes, CancellationToken ct)
    {
        if (request.ContentLength > maxBytes)
        {
            return null;
        }

        var body = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, ct)) > 0)
        {
            if (body.Length + read > maxBytes)
            {
                return null;
            }

            body.Write(chunk, 0, read);
        }

        body.Position = 0;
        return body;
    }

    /// <summary>Nachricht an eine Verbindung des Spas; ausgeschaltet wird sie nur abgelegt.</summary>
    private static IncomingMail Via(IncomingMail message, string number, Guid accountId, bool enabled) =>
        message with { To = number, WhatsAppAccountId = accountId, ReviewNote = enabled ? null : NotAnsweringNote };

    private const string NotAnsweringNote =
        "Bei dieser WhatsApp-Verbindung ist „Beantworten“ ausgeschaltet. Die Nachricht wurde nicht gelesen, und von hier geht keine Antwort hinaus.";

    private const string SmsNotSetUpNote =
        "SMS sind an dieser WhatsApp-Verbindung nicht eingerichtet. Die Nachricht wurde nicht von der KI gelesen, und von hier geht keine Antwort hinaus.";

    private static string NotConnectedNote(string number) =>
        $"Die angeschriebene WhatsApp-Nummer {number} ist nicht verbunden. Unter „Postfach & Nummern“ die Nummer verbinden "
        + "oder ihre Phone-Number-ID prüfen.";

    // Leere TwiML-Antwort: die eigentliche Antwort kommt später über die Queue, nach Freigabe.
    private static IResult EmptyTwiml() => Results.Content("<Response/>", "text/xml");

    /// <summary>Die Formularfelder; null, wenn die Signatur nicht zu Adresse, Feldern und Token passt.</summary>
    private static async Task<Dictionary<string, string>?> ReadTwilioAsync(HttpRequest request, string authToken, string url,
        CancellationToken ct)
    {
        var form = (await request.ReadFormAsync(ct)).ToDictionary(f => f.Key, f => f.Value.ToString());
        return TwilioWebhook.IsValid(authToken, url, form, request.Headers["X-Twilio-Signature"]) ? form : null;
    }

    private static IResult Challenge(HttpRequest request, string verifyToken) =>
        request.Query["hub.mode"] == "subscribe"
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(request.Query["hub.verify_token"].ToString()),
            Encoding.UTF8.GetBytes(verifyToken))
            ? Results.Text(request.Query["hub.challenge"].ToString())
            : Results.NotFound();

    private static async Task<IResult> ReceiveWhatsAppAsync(HttpRequest request, string appSecret,
        Func<string?, IncomingMail, Task> ingest, CancellationToken ct, Func<bool, Task>? signatureChecked = null)
    {
        using var buffer = new MemoryStream();
        await request.Body.CopyToAsync(buffer, ct);
        var valid = WhatsAppCloudWebhook.IsValid(appSecret, buffer.GetBuffer().AsSpan(0, (int)buffer.Length), request.Headers["X-Hub-Signature-256"]);
        if (signatureChecked is not null)
        {
            await signatureChecked(valid);
        }

        if (!valid)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        JsonElement payload;
        try
        {
            payload = JsonSerializer.Deserialize<JsonElement>(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
        }
        catch (JsonException)
        {
            return Results.BadRequest();
        }

        foreach (var (phoneNumberId, message) in WhatsAppCloudWebhook.ToIncoming(payload))
        {
            await ingest(phoneNumberId, message);
        }

        return Results.Ok();
    }
}
