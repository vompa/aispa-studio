using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AispaStudio.Api.Data;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.MailIntake.Channels;
using AispaStudio.Api.Reminders;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AispaStudio.Api.Tests;

/// <summary>Webhooks und Versand je WhatsApp-Verbindung eines Spas (T-448).</summary>
public sealed class WhatsAppAccountHookTests(ApiFixture fixture)
{
    private const string Route = "/api/intake/whatsapp-accounts";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Eine_Nachricht_wird_nur_mit_dem_Geheimnis_der_Verbindung_angenommen_und_landet_bei_ihrem_Spa()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var other = await TestSpa.CreateAsync(fixture, Ct);
        var second = await spa.CreateLocationAsync("Graz", [DayOfWeek.Monday], Ct);
        var own = await CreateMetaAsync(spa, second.Id);
        var foreign = await CreateMetaAsync(other);
        var (phone, stray) = (NewPhone(), NewPhone());
        var payload = Payload((own.Account.PhoneNumberId!, TextMessage(phone, "Habt ihr Gutscheine?")),
            (foreign.Account.PhoneNumberId!, TextMessage(stray, "Habt ihr Gutscheine?")));

        using var accepted = await PostMetaAsync(own.Account, payload, own.AppSecret);
        using var rejected = await PostMetaAsync(foreign.Account, payload, own.AppSecret);

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.Forbidden), (accepted.StatusCode, rejected.StatusCode));
        var mail = await WaitForSenderAsync(spa, phone);
        // Die Nachricht nennt keinen Standort, also gilt der Standort der Verbindung.
        Assert.Equal((BookingChannel.WhatsApp, second.Id), (mail.Channel, mail.LocationId));
        // Die Nummer eines anderen Spas ist hier nicht verbunden: ablegen statt verwerfen, und nie dort zustellen.
        var held = await WaitForSenderAsync(spa, stray);
        AssertHeld(held, "nicht verbunden");
        Assert.Empty(await other.GetAsync<List<InboundMailSummary>>("/api/inbox", Ct));
    }

    [Fact]
    public async Task Zwei_Nummern_eines_Spas_an_einer_Adresse_landen_je_bei_ihrer_Verbindung()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (first, secret) = await CreateMetaAsync(spa);
        var (second, _) = await CreateMetaAsync(spa);
        var (toFirst, toSecond) = (NewPhone(), NewPhone());
        var payload = Payload((first.PhoneNumberId!, TextMessage(toFirst, "Habt ihr Gutscheine?")),
            (second.PhoneNumberId!, TextMessage(toSecond, "Habt ihr Gutscheine?")));

        using var accepted = await PostMetaAsync(first, payload, secret);

        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal((first.PhoneNumber, first.Id), await ConnectionOfAsync(spa, (await WaitForSenderAsync(spa, toFirst)).Id));
        Assert.Equal((second.PhoneNumber, second.Id), await ConnectionOfAsync(spa, (await WaitForSenderAsync(spa, toSecond)).Id));
    }

    [Fact]
    public async Task Der_Pruefaufruf_gilt_nur_mit_dem_Pruefschluessel_der_Verbindung_auch_ausgeschaltet()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (own, _) = await CreateMetaAsync(spa);
        var (foreign, _) = await CreateMetaAsync(await TestSpa.CreateAsync(fixture, Ct));
        using var anonymous = fixture.CreateClient();
        string Challenge(string? token) => $"{PathOf(own)}?hub.mode=subscribe&hub.verify_token={token}&hub.challenge=4711";

        Assert.Equal("4711", await anonymous.GetStringAsync(Challenge(own.VerifyToken), Ct));
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync(Challenge("falsch"), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync(Challenge(foreign.VerifyToken), Ct)).StatusCode);

        _ = await spa.PutAsync<WhatsAppAccountDto>($"{Route}/{own.Id}/enabled", new MailboxEnabledInput(false), Ct);
        Assert.Equal("4711", await anonymous.GetStringAsync(Challenge(own.VerifyToken), Ct));
        var unknown = $"/api/hooks/whatsapp/{Guid.NewGuid()}?hub.mode=subscribe&hub.verify_token={own.VerifyToken}&hub.challenge=4711";
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync(unknown, Ct)).StatusCode);
    }

    [Fact]
    public async Task Eine_ausgeschaltete_Verbindung_nimmt_an_und_legt_ohne_KI_und_ohne_Antwort_unter_Pruefen_ab()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (off, secret) = await CreateMetaAsync(spa);
        var (on, _) = await CreateMetaAsync(spa);
        _ = await spa.PutAsync<WhatsAppAccountDto>($"{Route}/{off.Id}/enabled", new MailboxEnabledInput(false), Ct);
        var (toOff, toOn) = (NewPhone(), NewPhone());
        // An der Adresse der ausgeschalteten: Es zählt die Verbindung, an deren Nummer der Gast schrieb.
        var payload = Payload((off.PhoneNumberId!, TextMessage(toOff, "Habt ihr Gutscheine?")),
            (on.PhoneNumberId!, TextMessage(toOn, "Habt ihr Gutscheine?")));

        using var rejected = await PostMetaAsync(off, payload, "falsches-geheimnis");
        using var accepted = await PostMetaAsync(off, payload, secret);

        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.OK), (rejected.StatusCode, accepted.StatusCode));
        AssertHeld(await WaitForSenderAsync(spa, toOff), "Beantworten");
        Assert.NotNull((await WaitForSenderAsync(spa, toOn)).Summary);
        Assert.Empty(fixture.Texts.To(toOff));
    }

    [Fact]
    public async Task Die_Antwort_geht_mit_Nummer_und_Token_der_angeschriebenen_Verbindung_hinaus()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        _ = await CreateMetaAsync(spa);
        var (account, secret) = await CreateMetaAsync(spa);
        var phone = NewPhone();
        using var posted = await PostMetaAsync(account, Payload((account.PhoneNumberId!, TextMessage(phone, "Habt ihr Gutscheine?"))), secret);
        var received = await WaitForSenderAsync(spa, phone);
        var http = new CapturingHttp();

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        Task QueueAsync() => db.InboundMails.Where(m => m.Id == received.Id).ExecuteUpdateAsync(
            u => u.SetProperty(m => m.ReplyStatus, ReplyStatus.Sending).SetProperty(m => m.ReplyTo, phone).SetProperty(m => m.ReplyBody, "Ja, gern."), Ct);
        await QueueAsync();
        var router = ActivatorUtilities.CreateInstance<TextMessageRouter>(scope.ServiceProvider,
            (object)new ITextChannelProvider[] { new MetaWhatsAppProvider(http, Options.Create(new MetaWhatsAppOptions())) });
        var processor = ActivatorUtilities.CreateInstance<MailIntakeProcessor>(scope.ServiceProvider, router);

        await processor.SendAsync(received.Id, Ct);

        var (url, authorization) = Assert.Single(http.Requests);
        Assert.EndsWith($"/{account.PhoneNumberId}/messages", url, StringComparison.Ordinal);
        Assert.Equal($"Bearer token-{account.PhoneNumberId}", authorization);

        // Ausgeschaltet sendet die Verbindung nicht, und keine andere Nummer springt ein.
        _ = await spa.PutAsync<WhatsAppAccountDto>($"{Route}/{account.Id}/enabled", new MailboxEnabledInput(false), Ct);
        await QueueAsync();
        db.ChangeTracker.Clear();
        await processor.SendAsync(received.Id, Ct);
        Assert.Single(http.Requests);
        var unsent = await db.InboundMails.AsNoTracking().SingleAsync(m => m.Id == received.Id, Ct);
        Assert.Equal((ReplyStatus.Draft, MailIntakeProcessor.NoRouteNotice), (unsent.ReplyStatus, unsent.ReplyNotice));
    }

    [Fact]
    public async Task Ueber_die_Nummer_eines_anderen_Spas_oder_eine_entfernte_Verbindung_geht_nichts_hinaus()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var other = await TestSpa.CreateAsync(fixture, Ct);
        var (account, secret) = await CreateMetaAsync(spa);
        var (phone, smsGuest, foreignNumber) = (NewPhone(), NewPhone(), NewPhone());
        using var posted = await PostMetaAsync(account, Payload((account.PhoneNumberId!, TextMessage(phone, "Habt ihr Gutscheine?"))), secret);
        var received = await WaitForSenderAsync(spa, phone);
        using var deleted = await spa.Client.DeleteAsync($"{Route}/{account.Id}", Ct);
        await using (var foreign = fixture.Factory.Services.CreateAsyncScope())
        {
            foreign.ServiceProvider.GetRequiredService<TenantContext>().Use(other.TenantId);
            var routes = foreign.ServiceProvider.GetRequiredService<AispaDbContext>();
            routes.IntakeRoutes.Add(new IntakeRoute
            {
                Channel = BookingChannel.Sms,
                Address = foreignNumber,
                SenderId = "fremde-kennung",
                CreatedAt = DateTimeOffset.UtcNow,
            });
            await routes.SaveChangesAsync(Ct);
        }

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var sms = new InboundMail
        {
            MessageId = $"<{Guid.NewGuid():N}@test.aispa>",
            Channel = BookingChannel.Sms,
            From = smsGuest,
            To = foreignNumber,
            Subject = "SMS",
            Body = "Habt ihr Gutscheine?",
            ReplyStatus = ReplyStatus.Sending,
            ReplyTo = smsGuest,
            ReplyBody = "Ja, gern.",
        };
        var foreignWhatsApp = new InboundMail
        {
            MessageId = $"<{Guid.NewGuid():N}@test.aispa>",
            Channel = BookingChannel.WhatsApp,
            From = smsGuest,
            To = foreignNumber,
            Subject = "WhatsApp",
            Body = "Habt ihr Gutscheine?",
            ReplyStatus = ReplyStatus.Sending,
            ReplyTo = smsGuest,
            ReplyBody = "Ja, gern.",
        };
        db.InboundMails.AddRange(sms, foreignWhatsApp);
        await db.SaveChangesAsync(Ct);
        await db.InboundMails.Where(m => m.Id == received.Id).ExecuteUpdateAsync(
            u => u.SetProperty(m => m.ReplyStatus, ReplyStatus.Sending).SetProperty(m => m.ReplyTo, phone).SetProperty(m => m.ReplyBody, "Ja, gern."), Ct);
        var processor = scope.ServiceProvider.GetRequiredService<MailIntakeProcessor>();

        await processor.SendAsync(received.Id, Ct);
        await processor.SendAsync(foreignWhatsApp.Id, Ct);
        Assert.Empty(fixture.Texts.To(smsGuest));
        await processor.SendAsync(sms.Id, Ct);
        var drafts = await db.InboundMails.AsNoTracking().Where(m => m.Id == received.Id || m.Id == foreignWhatsApp.Id)
            .Select(m => new { m.ReplyStatus, m.ReplyNotice }).ToListAsync(Ct);
        Assert.All(drafts, d => Assert.Equal((ReplyStatus.Draft, MailIntakeProcessor.NoRouteNotice), (d.ReplyStatus, d.ReplyNotice)));
        using var taken = await spa.Client.PostAsJsonAsync(Route,
            new WhatsAppAccountInput("Fremd", null, WhatsAppProvider.Meta, foreignNumber, "id-fremd", null, "token", "geheim"), TestSpa.Json, Ct);

        Assert.Empty(fixture.Texts.To(phone));
        var text = Assert.Single(fixture.Texts.To(smsGuest));
        Assert.Equal((null, null), (text.From, text.SenderId));
        Assert.Equal(HttpStatusCode.BadRequest, taken.StatusCode);
    }

    [Fact]
    public async Task Die_Nummer_einer_Verbindung_kann_der_Betreiber_keinem_anderen_Spa_zuordnen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var other = await TestSpa.CreateAsync(fixture, Ct);
        var (account, _) = await CreateMetaAsync(spa);
        using var operatorClient = fixture.CreateClient();
        operatorClient.DefaultRequestHeaders.Add("X-Aispa-Operator-Key", ApiFixture.OperatorKey);
        Task<HttpResponseMessage> RouteAsync(TestSpa to) => operatorClient.PostAsJsonAsync("/api/operator/routes",
            new IntakeRouteInput(to.TenantId, BookingChannel.Sms, account.PhoneNumber, null), TestSpa.Json, Ct);

        using var foreign = await RouteAsync(other);
        using var own = await RouteAsync(spa);

        Assert.Equal((HttpStatusCode.Conflict, HttpStatusCode.Created), (foreign.StatusCode, own.StatusCode));
    }

    [Fact]
    public async Task Twilio_wird_nur_mit_der_Signatur_ueber_die_eigene_Adresse_angenommen_auch_ausgeschaltet()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var token = $"twilio-{Guid.NewGuid():N}";
        var account = await spa.PostAsync<WhatsAppAccountDto>(Route,
            new WhatsAppAccountInput("Twilio", null, WhatsAppProvider.Twilio, NewPhone(), null, "AC-erfunden", token, null), Ct);
        var (phone, later) = (NewPhone(), NewPhone());
        Dictionary<string, string> Form(string from) => new()
        {
            ["MessageSid"] = $"SM{Guid.NewGuid():N}",
            ["From"] = $"whatsapp:{from}",
            ["To"] = $"whatsapp:{account.PhoneNumber}",
            ["Body"] = "Habt ihr Gutscheine?",
        };

        var form = Form(phone);
        using var rejected = await PostTwilioAsync(account, form, Convert.ToBase64String(new byte[20]));
        using var accepted = await PostTwilioAsync(account, form, SignTwilio(account, token, form));

        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.OK), (rejected.StatusCode, accepted.StatusCode));
        Assert.Equal(BookingChannel.WhatsApp, (await WaitForSenderAsync(spa, phone)).Channel);

        _ = await spa.PutAsync<WhatsAppAccountDto>($"{Route}/{account.Id}/enabled", new MailboxEnabledInput(false), Ct);
        var muted = Form(later);
        using var filed = await PostTwilioAsync(account, muted, SignTwilio(account, token, muted));

        Assert.Equal(HttpStatusCode.OK, filed.StatusCode);
        AssertHeld(await WaitForSenderAsync(spa, later), "Beantworten");
    }

    [Fact]
    public async Task Eine_SMS_an_die_Twilio_Verbindung_liegt_ohne_KI_und_ohne_Antwort_unter_Pruefen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var location = await spa.CreateLocationAsync("Graz", [DayOfWeek.Monday], Ct);
        var token = $"twilio-{Guid.NewGuid():N}";
        var account = await spa.PostAsync<WhatsAppAccountDto>(Route,
            new WhatsAppAccountInput("Twilio", location.Id, WhatsAppProvider.Twilio, NewPhone(), null, "AC-erfunden", token, null), Ct);
        var phone = NewPhone();
        var form = new Dictionary<string, string>
        {
            ["MessageSid"] = $"SM{Guid.NewGuid():N}",
            ["From"] = phone,
            ["To"] = account.PhoneNumber,
            ["Body"] = "Habt ihr Gutscheine?",
        };

        using var accepted = await PostTwilioAsync(account, form, SignTwilio(account, token, form));

        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        var mail = await WaitForSenderAsync(spa, phone);
        AssertHeld(mail, "SMS");
        Assert.Equal((BookingChannel.Sms, location.Id, "Habt ihr Gutscheine?"), (mail.Channel, mail.LocationId, mail.Body));
        Assert.Empty(fixture.Texts.To(phone));
        // „Zuletzt empfangen“ steht für WhatsApp; eine SMS belegt nicht, dass die Verbindung dort arbeitet.
        Assert.Null((await AccountAsync(spa, account.Id)).LastReceivedAt);
    }

    [Fact]
    public async Task Eine_Bildnachricht_erscheint_mit_Anhang_und_ohne_Text_bei_der_Rezeption()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (account, secret) = await CreateMetaAsync(spa);
        var (captioned, bare) = (NewPhone(), NewPhone());
        var known = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Ida", "Bild", null, bare, null, null), Ct);
        var payload = Payload(
            (account.PhoneNumberId!, Message(captioned, "image", new { id = "m1", caption = "Habt ihr Gutscheine?" })),
            (account.PhoneNumberId!, Message(bare, "audio", new { id = "m2" })));

        using var posted = await PostMetaAsync(account, payload, secret);

        var withText = await WaitForSenderAsync(spa, captioned);
        Assert.Equal((1, "Habt ihr Gutscheine?"), (withText.AttachmentCount, withText.Body));
        var fileOnly = await WaitForSenderAsync(spa, bare);
        Assert.Equal((1, InboundMailStatus.NeedsReview), (fileOnly.AttachmentCount, fileOnly.Status));
        Assert.Contains("nicht übernommen", fileOnly.Body, StringComparison.Ordinal);
        // Ohne Text liest die KI nichts: kein Entwurf.
        Assert.Null(fileOnly.ReplyBody);
        // Die Rezeption kennt den Gast und kann selbst antworten.
        Assert.Equal((bare, known.Id), (fileOnly.ReplyTo, fileOnly.CustomerId));
        var draft = await spa.PutAsync<InboundMailDto>($"/api/inbox/{fileOnly.Id}/reply", new ReplyDraftInput("Ihr Bild", "Danke."), Ct);
        Assert.Equal(ReplyStatus.Draft, draft.ReplyStatus);
    }

    [Fact]
    public async Task Ohne_Anbieter_des_Betreibers_geht_die_Erinnerung_ueber_die_eigene_Verbindung()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (account, _) = await CreateMetaAsync(spa);
        _ = await spa.PutAsync<ReminderSettingsDto>("/api/reminders/settings",
            new ReminderSettingsDto(true, 24, 0, ReminderChannel.WhatsApp, "termin_erinnerung", "de"), Ct);
        var customer = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Lena", "Ohne", null, NewPhone(), null, null), Ct);
        var appointment = await TestSpa.ReadAsync<AppointmentDto>(await spa.BookAsync(TestSpa.At(10), Ct, customer: customer.Id), Ct);
        var server = Options.Create(new TextChannelOptions());
        var http = new CapturingHttp();

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var planner = ActivatorUtilities.CreateInstance<ReminderPlanner>(scope.ServiceProvider, server);
        Assert.Equal(1, await planner.PlanAsync(appointment.Start.AddHours(-23), Ct));

        // Erst versendet die Queue des Testservers (Attrappe), danach dieselbe Erinnerung über den echten Versand.
        var reminders = db.AppointmentReminders.Where(r => r.AppointmentId == appointment.Id);
        var until = DateTime.UtcNow.AddSeconds(30);
        while (!await reminders.AnyAsync(r => r.State == ReminderState.Sent, Ct))
        {
            Assert.True(DateTime.UtcNow < until, "Erinnerung nicht versendet.");
            await Task.Delay(100, Ct);
        }

        await reminders.ExecuteUpdateAsync(u => u.SetProperty(r => r.State, ReminderState.Queued), Ct);
        var router = ActivatorUtilities.CreateInstance<TextMessageRouter>(scope.ServiceProvider,
            new ITextChannelProvider[] { new MetaWhatsAppProvider(http, Options.Create(new MetaWhatsAppOptions())) }, server);
        await ActivatorUtilities.CreateInstance<ReminderSender>(scope.ServiceProvider, router)
            .SendAsync((await reminders.AsNoTracking().SingleAsync(Ct)).Id, Ct);

        var (url, authorization) = Assert.Single(http.Requests);
        Assert.EndsWith($"/{account.PhoneNumberId}/messages", url, StringComparison.Ordinal);
        Assert.Equal($"Bearer token-{account.PhoneNumberId}", authorization);
    }

    [Fact]
    public async Task Ein_Sendefehler_steht_als_fester_Satz_an_der_Verbindung_und_ein_erfolgreicher_Versand_loescht_ihn()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (account, _) = await CreateMetaAsync(spa);
        var http = new CapturingHttp
        {
            Respond = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized)
            {
                Content = new StringContent("""{"error":{"code":190,"message":"Session has expired"}}""", Encoding.UTF8, "application/json"),
            },
        };
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var router = ActivatorUtilities.CreateInstance<TextMessageRouter>(scope.ServiceProvider,
            (object)new ITextChannelProvider[] { new MetaWhatsAppProvider(http, Options.Create(new MetaWhatsAppOptions())) });
        var text = new OutgoingText(BookingChannel.WhatsApp, NewPhone(), "Ja, gern.", From: account.PhoneNumber);

        await Assert.ThrowsAnyAsync<HttpRequestException>(() => router.SendAsync(text, Ct));

        var failed = await AccountAsync(spa, account.Id);
        Assert.Equal("Meta lehnt das Zugangstoken ab. Neues Token eintragen.", failed.LastSendError);
        Assert.NotNull(failed.LastSendErrorAt);

        http.Respond = _ => new HttpResponseMessage(HttpStatusCode.OK);
        await router.SendAsync(text, Ct);

        var sent = await AccountAsync(spa, account.Id);
        Assert.Equal((null, null), (sent.LastSendError, sent.LastSendErrorAt));

        // Das 24-Stunden-Fenster betrifft nur diesen Gast, die Verbindung ist nicht gestört.
        http.Respond = _ => new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent("""{"error":{"code":131047,"message":"Re-engagement message"}}""", Encoding.UTF8, "application/json"),
        };
        await Assert.ThrowsAnyAsync<HttpRequestException>(() => router.SendAsync(text, Ct));

        Assert.Null((await AccountAsync(spa, account.Id)).LastSendError);
    }

    [Fact]
    public async Task Eine_falsche_Signatur_wird_an_der_bekannten_Verbindung_vermerkt_eine_unbekannte_Kennung_speichert_nichts()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (account, _) = await CreateMetaAsync(spa);
        var (untouched, _) = await CreateMetaAsync(spa);
        var payload = Payload((account.PhoneNumberId!, TextMessage(NewPhone(), "Habt ihr Gutscheine?")));

        using var unknown = await PostMetaAsync(untouched with { Id = Guid.NewGuid() }, payload, "falsches-geheimnis");
        using var rejected = await PostMetaAsync(account, payload, "falsches-geheimnis");

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.Forbidden), (unknown.StatusCode, rejected.StatusCode));
        Assert.NotNull((await AccountAsync(spa, account.Id)).LastRejectedAt);
        Assert.Null((await AccountAsync(spa, untouched.Id)).LastRejectedAt);
    }

    [Fact]
    public async Task Eine_angenommene_Nachricht_setzt_zuletzt_empfangen_an_der_angeschriebenen_Nummer()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (url, secret) = await CreateMetaAsync(spa);
        var (addressed, _) = await CreateMetaAsync(spa);
        var payload = Payload((addressed.PhoneNumberId!, TextMessage(NewPhone(), "Habt ihr Gutscheine?")));
        using var rejected = await PostMetaAsync(url, payload, "falsches-geheimnis");

        using var accepted = await PostMetaAsync(url, payload, secret);

        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.NotNull((await AccountAsync(spa, addressed.Id)).LastReceivedAt);
        // Die Signatur der Adresse stimmt wieder: ihr Vermerk ist überholt, auch wenn die Nachricht an die andere Nummer ging.
        var shared = await AccountAsync(spa, url.Id);
        Assert.Equal((null, null), (shared.LastReceivedAt, shared.LastRejectedAt));
    }

    [Fact]
    public async Task Eine_gestoerte_Verbindung_erscheint_in_den_Meldungen_ohne_Firmendaten_Recht_ohne_Aktion()
    {
        const string Alerts = "/api/intake/mailboxes/alerts";
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (account, _) = await CreateMetaAsync(spa);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        using var rejected = await PostMetaAsync(account, Payload((account.PhoneNumberId!, TextMessage(NewPhone(), "Hallo"))), "falsch");

        var managing = Assert.Single(await spa.GetAsync<List<MailboxAlertDto>>(Alerts, Ct));
        var plain = Assert.Single((await reception.GetFromJsonAsync<List<MailboxAlertDto>>(Alerts, TestSpa.Json, Ct))!);

        Assert.Equal((account.Id, true, true, true), (managing.MailboxId, managing.IsError, managing.IsWhatsApp, managing.CanManage));
        Assert.Contains("App-Geheimnis", managing.Text, StringComparison.Ordinal);
        Assert.Equal((account.Id, false), (plain.MailboxId, plain.CanManage));
        Assert.DoesNotContain("Geheimnis", plain.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Die_Twilio_Pruefung_ist_nur_gruen_wenn_die_Nummer_als_WhatsApp_Absender_freigeschaltet_ist()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var account = await spa.PostAsync<WhatsAppAccountDto>(Route,
            new WhatsAppAccountInput("Twilio", null, WhatsAppProvider.Twilio, NewPhone(), null, "AC-erfunden", "token", null), Ct);
        var senders = """{"senders":[],"meta":{"next_page_url":null}}""";
        var http = new CapturingHttp
        {
            Respond = request => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(request.RequestUri!.AbsolutePath == "/v2/Channels/Senders" ? senders : "{}",
                    Encoding.UTF8, "application/json"),
            },
        };
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var check = ActivatorUtilities.CreateInstance<WhatsAppAccountCheck>(scope.ServiceProvider, (IHttpClientFactory)http);

        await check.RunAsync(account.Id, Ct);
        var missing = await AccountAsync(spa, account.Id);

        senders = $$$"""{"senders":[{"sender_id":"whatsapp:{{{account.PhoneNumber}}}","status":"ONLINE"}],"meta":{"next_page_url":null}}""";
        await check.RunAsync(account.Id, Ct);
        var online = await AccountAsync(spa, account.Id);

        Assert.False(missing.LastCheckOk);
        Assert.Contains("WhatsApp-Absender", missing.LastError, StringComparison.Ordinal);
        Assert.Equal((true, null), (online.LastCheckOk, online.LastError));
    }

    private static async Task<WhatsAppAccountDto> AccountAsync(TestSpa spa, Guid id) =>
        (await spa.GetAsync<List<WhatsAppAccountDto>>(Route, Ct)).Single(a => a.Id == id);

    /// <summary>Unter „Prüfen“ mit Hinweis, von keiner KI gelesen und ohne Entwurf.</summary>
    private static void AssertHeld(InboundMailDto mail, string noteContains)
    {
        Assert.Equal(InboundMailStatus.NeedsReview, mail.Status);
        Assert.Contains(noteContains, mail.Note, StringComparison.Ordinal);
        Assert.Equal((null, null), (mail.Summary, mail.ReplyBody));
    }

    private async Task<(string To, Guid? Account)> ConnectionOfAsync(TestSpa spa, Guid mailId)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var mail = await scope.ServiceProvider.GetRequiredService<AispaDbContext>().InboundMails.AsNoTracking()
            .SingleAsync(m => m.Id == mailId, Ct);
        return (mail.To, mail.WhatsAppAccountId);
    }

    private static string NewPhone() => "+43660" + Random.Shared.Next(1_000_000, 9_999_999).ToString(CultureInfo.InvariantCulture);

    /// <summary>Meta-Verbindung mit eigenem App-Geheimnis; das Token nennt die Phone-Number-ID.</summary>
    private static async Task<(WhatsAppAccountDto Account, string AppSecret)> CreateMetaAsync(TestSpa spa, Guid? location = null)
    {
        var id = Guid.NewGuid().ToString("N");
        var secret = $"geheim-{id}";
        var account = await spa.PostAsync<WhatsAppAccountDto>(Route,
            new WhatsAppAccountInput("Rezeption", location, WhatsAppProvider.Meta, NewPhone(), id, null, $"token-{id}", secret), Ct);
        return (account, secret);
    }

    private static Dictionary<string, object> Message(string from, string type, object content) => new()
    {
        ["from"] = from.TrimStart('+'),
        ["id"] = $"wamid.{Guid.NewGuid():N}",
        ["timestamp"] = "1803000000",
        ["type"] = type,
        [type] = content,
    };

    private static Dictionary<string, object> TextMessage(string from, string body) => Message(from, "text", new { body });

    private static string Payload(params (string PhoneNumberId, object Message)[] messages) => JsonSerializer.Serialize(new
    {
        entry = new[]
        {
            new
            {
                changes = messages.Select(m => new
                {
                    value = new { metadata = new { phone_number_id = m.PhoneNumberId }, messages = new[] { m.Message } },
                }),
            },
        },
    });

    private static string PathOf(WhatsAppAccountDto account) => account.Provider == WhatsAppProvider.Meta
        ? $"/api/hooks/whatsapp/{account.Id}"
        : $"/api/hooks/twilio/messages/{account.Id}";

    private async Task<HttpResponseMessage> PostMetaAsync(WhatsAppAccountDto account, string payload, string appSecret)
    {
        using var client = fixture.CreateClient();
        using var content = new StringContent(payload, Encoding.UTF8, "application/json");
        content.Headers.Add("X-Hub-Signature-256",
            "sha256=" + Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(appSecret), Encoding.UTF8.GetBytes(payload))));
        return await client.PostAsync(PathOf(account), content, Ct);
    }

    private async Task<HttpResponseMessage> PostTwilioAsync(WhatsAppAccountDto account, Dictionary<string, string> form, string signature)
    {
        using var client = fixture.CreateClient();
        using var content = new FormUrlEncodedContent(form);
        content.Headers.Add("X-Twilio-Signature", signature);
        return await client.PostAsync(PathOf(account), content, Ct);
    }

    private static string SignTwilio(WhatsAppAccountDto account, string token, Dictionary<string, string> fields)
    {
        // Der Testserver hat keine öffentliche Adresse; geprüft wird trotzdem gegen seine eingestellte.
        var data = "http://localhost:5173" + PathOf(account) + string.Concat(fields.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => f.Key + f.Value));
#pragma warning disable CA5350 // Von Twilio vorgegeben.
        return Convert.ToBase64String(HMACSHA1.HashData(Encoding.UTF8.GetBytes(token), Encoding.UTF8.GetBytes(data)));
#pragma warning restore CA5350
    }

    private static async Task<InboundMailDto> WaitForSenderAsync(TestSpa spa, string from)
    {
        var until = DateTime.UtcNow.AddSeconds(30);
        while (true)
        {
            var found = (await spa.GetAsync<List<InboundMailSummary>>("/api/inbox", Ct)).FirstOrDefault(m => m.From == from);
            if (found is not null)
            {
                var mail = await spa.GetAsync<InboundMailDto>($"/api/inbox/{found.Id}", Ct);
                if (mail.Status != InboundMailStatus.Received)
                {
                    return mail;
                }
            }

            if (DateTime.UtcNow > until)
            {
                throw new TimeoutException($"Keine verarbeitete Nachricht von {from} im Posteingang.");
            }

            await Task.Delay(100, Ct);
        }
    }

    private sealed class CapturingHttp : HttpMessageHandler, IHttpClientFactory
    {
        public ConcurrentQueue<(string Url, string Authorization)> Requests { get; } = new();

        public Func<HttpRequestMessage, HttpResponseMessage> Respond { get; set; } = _ => new HttpResponseMessage(HttpStatusCode.OK);

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Enqueue((request.RequestUri!.ToString(), request.Headers.Authorization?.ToString() ?? ""));
            return Task.FromResult(Respond(request));
        }
    }
}
