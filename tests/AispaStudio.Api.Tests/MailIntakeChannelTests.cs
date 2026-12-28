using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AispaStudio.Api.Data;
using AispaStudio.Api.Mail;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.MailIntake.Assistant;
using AispaStudio.Api.MailIntake.Channels;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Options;
using Wolverine.Runtime;

namespace AispaStudio.Api.Tests;

/// <summary>SMS, WhatsApp und Anrufe: über die Webhooks der Anbieter bis zur gesendeten Kurznachricht.</summary>
public sealed partial class MailIntakeTests
{
    [Fact]
    public async Task SMS_ueber_Twilio_wird_nach_Annahme_gebucht_und_kurz_per_SMS_beantwortet()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var phone = NewPhone();
        var form = new Dictionary<string, string>
        {
            ["MessageSid"] = $"SM{Guid.NewGuid():N}",
            ["From"] = phone,
            ["To"] = "+43676800100",
            ["Body"] = $"Hallo, bitte eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr in {spa.Location.Name}. Eva Sommer",
        };

        using var anonymous = fixture.CreateClient();
        using var response = await PostTwilioAsync(anonymous, form, Sign(form), spa.Spa.TenantId);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("<Response/>", await response.Content.ReadAsStringAsync(Ct));

        var received = await spa.WaitForSenderAsync(phone, Ct);
        Assert.Equal(BookingChannel.Sms, received.Channel);
        var accepted = await spa.AcceptAsync(received, TestSpa.At(10), Ct);
        var mail = await spa.WaitAsync(accepted.Id, m => m.ReplyBody!.Contains("eingetragen", StringComparison.Ordinal), Ct);
        Assert.Equal(InboundMailStatus.Booked, mail.Status);
        Assert.Equal(phone, mail.ReplyTo);
        Assert.DoesNotContain("Herzliche Grüße", mail.ReplyBody, StringComparison.Ordinal);
        Assert.Contains("eingetragen", mail.ReplyBody, StringComparison.Ordinal);
        var customer = await spa.Spa.GetAsync<CustomerDto>($"/api/customers/{mail.CustomerId}", Ct);
        Assert.Equal(phone, customer.Phone);
        Assert.Equal(AppointmentSource.Sms, (await spa.Spa.GetAsync<AppointmentDto>($"/api/appointments/{mail.AppointmentId}", Ct)).Source);
        Assert.Null(customer.Email);

        // Dieselbe Nachricht noch einmal (Twilio wiederholt bei Zeitüberschreitung): nur einmal im Posteingang.
        using var again = await PostTwilioAsync(anonymous, form, Sign(form), spa.Spa.TenantId);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);

        var send = await spa.Spa.Client.PostAsync($"/api/inbox/{mail.Id}/send", null, Ct);
        Assert.Equal(HttpStatusCode.Accepted, send.StatusCode);
        await spa.WaitAsync(mail.Id, m => m.ReplyStatus == ReplyStatus.Sent, Ct);
        var sms = Assert.Single(fixture.Texts.To(phone));
        Assert.Equal(BookingChannel.Sms, sms.Channel);
        Assert.StartsWith(mail.ReplyBody!, sms.Text, StringComparison.Ordinal);
        Assert.EndsWith(ReplyLanguages.ShortDisclosure("de"), sms.Text, StringComparison.Ordinal);
        Assert.Single(await spa.Spa.GetAsync<List<InboundMailSummary>>("/api/inbox", Ct), m => m.From == phone);
    }

    [Fact]
    public async Task Scheitert_der_Versand_endgueltig_wird_die_Antwort_wieder_Entwurf()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var mail = await spa.ReceiveAsync(spa.Guest, "Terminanfrage",
            $"Ich hätte gerne eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr in {spa.Location.Name}.", Ct);
        fixture.Mailbox.FailFor(spa.Guest);

        var send = await spa.Spa.Client.PostAsync($"/api/inbox/{mail.Id}/send", null, Ct);

        Assert.Equal(HttpStatusCode.Accepted, send.StatusCode);
        // Die Pausen der Fehlerregel dauern zusammen 21 Sekunden.
        var until = DateTime.UtcNow.AddSeconds(60);
        InboundMailDto unsent;
        while ((unsent = await spa.Spa.GetAsync<InboundMailDto>($"/api/inbox/{mail.Id}", Ct)).ReplyStatus == ReplyStatus.Sending)
        {
            Assert.True(DateTime.UtcNow < until, "Die Antwort hängt bei „Wird gesendet“.");
            await Task.Delay(200, Ct);
        }

        Assert.Equal((ReplyStatus.Draft, MailIntakeProcessor.UnsentNotice), (unsent.ReplyStatus, unsent.ReplyNotice));
    }

    [Fact]
    public async Task Ohne_Versandweg_gilt_eine_Kurznachricht_ausserhalb_der_Entwicklung_nicht_als_gesendet()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var mail = ShortReply(BookingChannel.Sms, NewPhone(), ReplyStatus.Sending, DateTimeOffset.UtcNow);
        db.InboundMails.Add(mail);
        await db.SaveChangesAsync(Ct);
        var router = ActivatorUtilities.CreateInstance<TextMessageRouter>(scope.ServiceProvider, Array.Empty<ITextChannelProvider>(),
            Options.Create(new TextChannelOptions()), new HostingEnvironment { EnvironmentName = Environments.Production });
        var processor = ActivatorUtilities.CreateInstance<MailIntakeProcessor>(scope.ServiceProvider, router);

        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => processor.SendAsync(mail.Id, Ct));

        Assert.Equal(ReplyStatus.Sending, mail.ReplyStatus);
    }

    [Fact]
    public async Task Ohne_Versandweg_wird_die_Mail_Antwort_ausserhalb_der_Entwicklung_wieder_Entwurf()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var mail = ShortReply(BookingChannel.Email, $"gast-{Guid.NewGuid():N}@example.at", ReplyStatus.Sending, DateTimeOffset.UtcNow);
        db.InboundMails.Add(mail);
        await db.SaveChangesAsync(Ct);
        var production = new HostingEnvironment { EnvironmentName = Environments.Production };
        // Ohne SMTP-Zugang und ohne sendendes Postfach schreibt der Versand nur ins Log.
        var mails = ActivatorUtilities.CreateInstance<SpaMailSender>(scope.ServiceProvider,
            ActivatorUtilities.CreateInstance<LoggingMailSender>(scope.ServiceProvider, production));
        var processor = ActivatorUtilities.CreateInstance<MailIntakeProcessor>(scope.ServiceProvider, mails, production);

        await processor.SendAsync(mail.Id, Ct);

        Assert.Equal((ReplyStatus.Draft, MailIntakeProcessor.NoRouteNotice), (mail.ReplyStatus, mail.ReplyNotice));
    }

    [Fact]
    public void In_Rolle_All_gilt_die_Fehlerregel_der_Mail_Queue_nur_fuer_die_gesendete_Antwort()
    {
        var handlers = ((WolverineRuntime)fixture.Factory.Services.GetRequiredService<IWolverineRuntime>()).Handlers;

        Assert.NotEmpty(handlers.ChainFor<ReplySendRequested>()!.Failures);
        Assert.Empty(handlers.ChainFor<InboundMailReceived>()!.Failures);
        // Der Auftrag wartet notfalls bis zum Ablauf der Übernahme und verarbeitet dann: Beides passt in sein Zeitlimit. Gesetzt wird es beim Übersetzen der Kette.
        Assert.NotNull(handlers.HandlerFor<InboundMailReceived>());
        Assert.True(handlers.ChainFor<InboundMailReceived>()!.ExecutionTimeoutInSeconds > (MailClaims.Duration + MailClaims.WorkLimit).TotalSeconds);
    }

    [Fact]
    public async Task WhatsApp_Antwort_wird_24_Stunden_nach_der_letzten_Nachricht_abgelehnt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var mail = ShortReply(BookingChannel.WhatsApp, NewPhone(), ReplyStatus.Draft, DateTimeOffset.UtcNow.AddHours(-25));
        db.InboundMails.Add(mail);
        await db.SaveChangesAsync(Ct);

        using var rejected = await spa.Client.PostAsync($"/api/inbox/{mail.Id}/send", null, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.Contains("24 Stunden", await rejected.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal(ReplyStatus.Draft, (await spa.GetAsync<InboundMailDto>($"/api/inbox/{mail.Id}", Ct)).ReplyStatus);
    }

    private static InboundMail ShortReply(BookingChannel channel, string phone, ReplyStatus status, DateTimeOffset received) => new()
    {
        MessageId = $"<{Guid.NewGuid():N}@test.aispa>",
        Channel = channel,
        From = phone,
        To = "",
        Subject = "Nachricht",
        Body = "Habt ihr Gutscheine?",
        ReceivedAt = received,
        SenderVerified = true,
        Status = InboundMailStatus.NeedsReview,
        ReplyStatus = status,
        ReplyTo = phone,
        ReplyBody = "Ja, gern.",
    };

    // Rot, wenn eine Kurznachricht wieder allein ausgewertet wird oder Fremdes, Altes oder Aussortiertes zum Zusammenhang zählt.
    [Fact]
    public async Task Kurznachricht_wird_mit_den_frueheren_Nachrichten_der_letzten_zwei_Stunden_ausgewertet()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var phone = NewPhone();

        var mail = await ProcessShortAsync(spa, new MailIntakeOptions(),
            Short(phone, "Hallo", minutes: -30),
            Short(phone, $"Hätte gern eine {spa.Treatment.Name} in {spa.Location.Name}, am 01.03.2027.", minutes: -20),
            Short(phone, "Lieber am 26.02.2027.", minutes: -10, InboundMailStatus.SortedOut),
            Short(phone, "Lieber am 26.02.2027.", minutes: -121),
            Short(phone, "Lieber am 26.02.2027.", minutes: -10, to: "+43676800999"),
            Short(NewPhone(), "Lieber am 26.02.2027.", minutes: -10),
            Short(phone, "Um 10 Uhr ginge."));

        Assert.Equal((InboundMailStatus.Proposed, spa.Treatment.Id, TestSpa.Monday), (mail.Status, mail.TreatmentId, mail.RequestedOn));
        Assert.Contains(mail.Proposals, p => p.Start == TestSpa.At(10));
    }

    // Rot, wenn die Antwort auf eine Rückfrage deren Text nicht mitbekommt oder trotz Zusammenhang aussortiert wird.
    [Fact]
    public async Task Antwort_auf_eine_gesendete_Rueckfrage_kennt_die_Rueckfrage_und_wird_nicht_aussortiert()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var phone = NewPhone();
        var question = Answered(Short(phone, "Habt ihr am 01.03.2027 etwas frei?", minutes: -300), InboundMailKind.BookingRequest,
            $"Meinen Sie die {spa.Treatment.Name}?");
        var marker = $"Marke-{Guid.NewGuid():N}";
        FakeAiJson.JsonAnswers[(marker, AiUsageTask.BookingRequest)] =
            """{"screening":"Advertising","intent":"Other","language":"de","treatment":0,"location":0,"employee":0,"wishes":[],"summary":"Werbung"}""";

        var answer = await ProcessShortAsync(spa, new MailIntakeOptions(), question, Short(phone, $"Ja, um 10 Uhr in {spa.Location.Name}."));
        var next = await ProcessShortAsync(spa, new MailIntakeOptions(), Short(phone, $"Ja genau. {marker}", minutes: 1));

        Assert.Equal((InboundMailStatus.Proposed, spa.Treatment.Id), (answer.Status, answer.TreatmentId));
        Assert.Equal(InboundMailStatus.NeedsReview, next.Status);
    }

    // Rot, wenn der Zusammenhang einen schon gebuchten Wunsch noch einmal von selbst bucht.
    [Fact]
    public async Task Nach_einer_gebuchten_Kurznachricht_bucht_die_naechste_nicht_von_selbst()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var phone = NewPhone();
        var options = new MailIntakeOptions { AutoBook = true, AutoSend = true };

        var booked = await ProcessShortAsync(spa, options,
            Short(phone, $"Bitte eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr in {spa.Location.Name}."));
        var next = await ProcessShortAsync(spa, options, Short(phone, "Um 14 Uhr ginge auch.", minutes: 1));

        Assert.Equal(InboundMailStatus.Booked, booked.Status);
        // Ein Vorschlag ist keine Buchung: Stand und Versand bleiben wie ohne den vorhandenen Termin.
        Assert.Equal((InboundMailStatus.Proposed, null, ReplyStatus.Sending), (next.Status, next.AppointmentId, next.ReplyStatus));
        Assert.Equal(MailIntakeProcessor.AlreadyBookedNote, next.Note);
    }

    // Rot, wenn der Schutz nur die Nachrichten im Zusammenhang sieht oder ein stornierter Termin noch zählt.
    [Fact]
    public async Task Gebuchte_Antwort_auf_eine_Rueckfrage_schuetzt_auch_nach_zwei_Stunden_bis_der_Termin_storniert_ist()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var phone = NewPhone();
        var options = new MailIntakeOptions { AutoBook = true };
        var question = Answered(Short(phone, $"Habt ihr eine {spa.Treatment.Name} am 01.03.2027 in {spa.Location.Name}?", minutes: -300),
            InboundMailKind.BookingRequest, "Um wie viel Uhr?");

        var answer = await ProcessShortAsync(spa, options, question, Short(phone, "Um 10 Uhr bitte.", minutes: -180));
        var third = await ProcessShortAsync(spa, options, Short(phone, "Um 14 Uhr ginge auch."));

        Assert.Equal(InboundMailStatus.Booked, answer.Status);
        Assert.Null(third.AppointmentId);

        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.Spa.TenantId);
            await scope.ServiceProvider.GetRequiredService<AispaDbContext>().Appointments.Where(a => a.Id == answer.AppointmentId)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, AppointmentStatus.Cancelled), Ct);
        }

        var fourth = await ProcessShortAsync(spa, options, Short(phone, "Dann um 16 Uhr.", minutes: 1));
        Assert.Equal(InboundMailStatus.Booked, fourth.Status);
    }

    // Rot, wenn eine nachgeholte Nachricht den Termin nicht sieht, den eine spätere schon gebucht hat.
    [Fact]
    public async Task Auf_die_KI_wartende_Kurznachricht_bucht_nicht_nach_wenn_eine_spaetere_schon_gebucht_hat()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var phone = NewPhone();
        var options = new MailIntakeOptions { AutoBook = true };
        var waiting = Short(phone, $"Bitte eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr in {spa.Location.Name}.", status: InboundMailStatus.AwaitingAi);

        var later = await ProcessShortAsync(spa, options, waiting, Short(phone, "Oder um 14 Uhr.", minutes: 5));
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.Spa.TenantId);
        await ActivatorUtilities.CreateInstance<MailIntakeProcessor>(scope.ServiceProvider, Options.Create(options))
            .RetryAwaitingAiAsync(waiting.Id, Received, Ct);
        var retried = await scope.ServiceProvider.GetRequiredService<AispaDbContext>().InboundMails.SingleAsync(m => m.Id == waiting.Id, Ct);

        Assert.Equal(InboundMailStatus.Booked, later.Status);
        Assert.Equal((InboundMailStatus.Proposed, null), (retried.Status, retried.AppointmentId));
    }

    // Rot, wenn ein Hinweis den anderen verdrängt oder „Neu vorschlagen“ der Rezeption bei mehreren Personen ohne Zeiten endet.
    [Fact]
    public async Task Bei_mehreren_Personen_bleiben_alle_Hinweise_und_die_Rezeption_bekommt_mit_Neu_vorschlagen_Zeiten()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var phone = NewPhone();
        var options = new MailIntakeOptions { AutoBook = true };
        string Wish(string start) => $"{start} {spa.Treatment.Name} am 01.03.2027 um 10 Uhr in {spa.Location.Name}.";
        await ProcessShortAsync(spa, options, Short(phone, Wish("Bitte eine")));

        var several = await ProcessShortAsync(spa, options, Short(phone, Wish("Für mich und meine Freundin je eine"), minutes: 1));

        Assert.Equal($"{MailIntakeProcessor.SeveralNote}\n{MailIntakeProcessor.AlreadyBookedNote}", several.Note);
        Assert.Empty(several.Proposals);

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.Spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        await db.InboundMails.Where(m => m.Id == several.Id).ExecuteUpdateAsync(s => s.SetProperty(m => m.Reproposing, true), Ct);
        await ActivatorUtilities.CreateInstance<MailIntakeProcessor>(scope.ServiceProvider, Options.Create(options)).ReproposeAsync(several.Id, null, Ct);
        var again = await db.InboundMails.AsNoTracking().SingleAsync(m => m.Id == several.Id, Ct);

        Assert.NotEmpty(again.Proposals);
        Assert.Null(again.AppointmentId);
        Assert.Contains(MailIntakeProcessor.SeveralNote, again.Note, StringComparison.Ordinal);
    }

    // Rot, wenn die zweite Nachricht ohne Namen die offene Frage „Wer ist das?“ der ersten umgeht (ADR 0061).
    [Fact]
    public async Task Offene_Frage_wer_der_Gast_ist_gilt_auch_fuer_die_naechste_Kurznachricht_ohne_Namen()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var phone = NewPhone();
        var options = new MailIntakeOptions { AutoBook = true };
        var known = await spa.Spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Eva", "Sommer", null, null, null, null), Ct);

        var first = await ProcessShortAsync(spa, options,
            Short(phone, $"Bitte eine {spa.Treatment.Name} in {spa.Location.Name}.\nLiebe Grüße, Eva Sommer"));
        var second = await ProcessShortAsync(spa, options, Short(phone, "Am 01.03.2027 um 10 Uhr.", minutes: 1));

        Assert.Equal(known.Id, Assert.Single(first.CustomerCandidates).CustomerId);
        Assert.Equal((InboundMailStatus.NeedsReview, null, null), (second.Status, second.AppointmentId, second.CustomerId));
        Assert.Equal(known.Id, Assert.Single(second.CustomerCandidates).CustomerId);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.Spa.TenantId);
        Assert.False(await scope.ServiceProvider.GetRequiredService<AispaDbContext>().Customers.AnyAsync(c => c.Phone == phone, Ct));
    }

    // Rot, wenn „übermorgen“ aus einer früheren Nachricht ab der neuen Nachricht oder ab „Neu vorschlagen“ gerechnet wird.
    [Fact]
    public async Task Relative_Tage_frueherer_Nachrichten_gelten_ab_deren_Eingang()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var phone = NewPhone();
        var wish = Answered(Short(phone, $"Eine {spa.Treatment.Name} übermorgen um 10 Uhr, bitte.", minutes: -1440), InboundMailKind.BookingRequest, "In welchem Haus?");
        var wished = DateOnly.FromDateTime(Received.Date).AddDays(1);

        var answer = await ProcessShortAsync(spa, new MailIntakeOptions(), wish, Short(phone, $"In {spa.Location.Name}."));

        Assert.Equal(wished, answer.RequestedOn);

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.Spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        await db.InboundMails.Where(m => m.Id == wish.Id).ExecuteUpdateAsync(s => s.SetProperty(m => m.Reproposing, true), Ct);
        await ActivatorUtilities.CreateInstance<MailIntakeProcessor>(scope.ServiceProvider, Options.Create(new MailIntakeOptions()))
            .ReproposeAsync(wish.Id, $"In {spa.Location.Name}", Ct);
        Assert.Equal(wished, (await db.InboundMails.AsNoTracking().SingleAsync(m => m.Id == wish.Id, Ct)).RequestedOn);
    }

    // Rot, wenn Beantwortetes ohne offene Rückfrage oder ohne KI Abgelegtes in einen neuen Wunsch einfließt.
    [Fact]
    public async Task Beantwortete_Fragen_und_ohne_KI_abgelegte_Nachrichten_zaehlen_nicht_zum_Zusammenhang()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var phone = NewPhone();
        InboundMail Old(InboundMailKind kind) =>
            Answered(Short(phone, $"Was ist mit der {spa.Treatment.Name}?", minutes: -300), kind, "Gern.");
        var complete = Old(InboundMailKind.BookingRequest);
        (complete.TreatmentId, complete.LocationId) = (spa.Treatment.Id, spa.Location.Id);
        var several = Old(InboundMailKind.BookingRequest);
        several.Note = MailIntakeProcessor.SeveralNote;
        // So legt die Aufnahme eine Nachricht ab, die nicht gelesen werden soll.
        var unread = Short(phone, $"Bitte eine {spa.Treatment.Name}.", minutes: -10, InboundMailStatus.NeedsReview);

        var mail = await ProcessShortAsync(spa, new MailIntakeOptions(), Old(InboundMailKind.Question), complete, several, unread,
            Short(phone, $"Termin am 01.03.2027 um 10 Uhr in {spa.Location.Name}?"));

        Assert.Equal((InboundMailStatus.NeedsReview, null, TestSpa.Monday), (mail.Status, mail.TreatmentId, mail.RequestedOn));
    }

    // Rot, wenn ein Anruf für die folgende SMS nicht zählt: weder als Wunsch noch als vorhandener Termin.
    [Fact]
    public async Task Ein_Anruf_gehoert_zum_Zusammenhang_der_folgenden_SMS()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var phone = NewPhone();
        var options = new MailIntakeOptions { AutoBook = true };
        var call = Answered(Short(phone, $"Ich hätte gern eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr.", minutes: -300, channel: BookingChannel.Phone),
            InboundMailKind.BookingRequest, "In welchem Haus?");

        var answer = await ProcessShortAsync(spa, options, call, Short(phone, $"In {spa.Location.Name}.", channel: BookingChannel.Sms));

        Assert.Equal(InboundMailStatus.Booked, answer.Status);

        var other = NewPhone();
        var booked = await ProcessShortAsync(spa, options,
            Short(other, $"Eine {spa.Treatment.Name} am 01.03.2027 um 12 Uhr in {spa.Location.Name}.", channel: BookingChannel.Phone));
        var next = await ProcessShortAsync(spa, options, Short(other, "Um 15 Uhr ginge auch.", minutes: 1, channel: BookingChannel.Sms));
        Assert.Equal(InboundMailStatus.Booked, booked.Status);
        Assert.Equal((InboundMailStatus.Proposed, null), (next.Status, next.AppointmentId));
    }

    /// <summary>Gelesen, unter „Prüfen“ und zehn Minuten nach dem Eingang beantwortet.</summary>
    private static InboundMail Answered(InboundMail mail, InboundMailKind kind, string reply)
    {
        (mail.Status, mail.Kind) = (InboundMailStatus.NeedsReview, kind);
        (mail.ReplyStatus, mail.ReplyBody, mail.RepliedAt) = (ReplyStatus.Sent, reply, mail.ReceivedAt.AddMinutes(10));
        return mail;
    }

    private static InboundMail Short(string phone, string body, int minutes = 0, InboundMailStatus status = InboundMailStatus.Received,
        string to = "+43676800100", BookingChannel channel = BookingChannel.WhatsApp) => new()
        {
            MessageId = $"<{Guid.NewGuid():N}@test.aispa>",
            Channel = channel,
            From = phone,
            To = to,
            Subject = "WhatsApp",
            Body = body,
            ReceivedAt = Received.AddMinutes(minutes),
            SenderVerified = true,
            Status = status,
        };

    /// <summary>Speichert die Nachrichten und verarbeitet nur die letzte, ohne Queue.</summary>
    private async Task<InboundMail> ProcessShortAsync(MailSpa spa, MailIntakeOptions options, params InboundMail[] mails)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.Spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        db.InboundMails.AddRange(mails);
        await db.SaveChangesAsync(Ct);
        await ActivatorUtilities.CreateInstance<MailIntakeProcessor>(scope.ServiceProvider, Options.Create(options)).ProcessAsync(mails[^1].Id, Ct);
        return mails[^1];
    }

    [Fact]
    public async Task Webhooks_ohne_gueltige_Signatur_werden_abgewiesen()
    {
        using var anonymous = fixture.CreateClient();
        var form = new Dictionary<string, string> { ["MessageSid"] = "SM1", ["From"] = NewPhone(), ["Body"] = "Termin?" };
        using var twilio = await PostTwilioAsync(anonymous, form, Convert.ToBase64String(new byte[20]));
        Assert.Equal(HttpStatusCode.Forbidden, twilio.StatusCode);

        using var whatsApp = new StringContent("{}", Encoding.UTF8, "application/json");
        whatsApp.Headers.Add("X-Hub-Signature-256", "sha256=00");
        Assert.Equal(HttpStatusCode.Forbidden, (await anonymous.PostAsync("/api/hooks/whatsapp", whatsApp, Ct)).StatusCode);

        using var voice = new StringContent("Termin bitte", Encoding.UTF8, "text/plain");
        voice.Headers.Add("X-Aispa-Voice-Key", "falsch");
        Assert.Equal(HttpStatusCode.Forbidden, (await anonymous.PostAsync($"/api/hooks/voice/recordings?from={Uri.EscapeDataString(NewPhone())}", voice, Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync("/api/hooks/whatsapp?hub.mode=subscribe&hub.verify_token=falsch&hub.challenge=1", Ct)).StatusCode);
        Assert.Equal("42", await anonymous.GetStringAsync("/api/hooks/whatsapp?hub.mode=subscribe&hub.verify_token=verify-me&hub.challenge=42", Ct));
    }

    // Rot, wenn die Grenze nur noch an Content-Length hängt oder erst nach dem Einlesen und der Signaturprüfung greift.
    [Theory]
    [InlineData("/api/hooks/whatsapp", "application/json", 3 * 1024 * 1024)]
    [InlineData("/api/hooks/twilio/voice", "application/x-www-form-urlencoded", 3 * 1024 * 1024)]
    [InlineData("/api/hooks/voice/recordings?from=%2B436601234567", "audio/wav", 20 * 1024 * 1024)]
    public async Task Zu_grosse_Webhooks_werden_auch_ohne_Laengenangabe_abgewiesen(string path, string contentType, int maxBytes)
    {
        // Der Client der Factory puffert den Body für Weiterleitungen und setzt damit doch eine Länge.
        using var anonymous = fixture.Factory.Server.CreateClient();
        using var content = new UnknownLengthContent(maxBytes + 1);
        content.Headers.ContentType = new(contentType);
        content.Headers.Add("X-Aispa-Voice-Key", ApiFixture.VoiceKey);

        using var response = await anonymous.PostAsync(path, content, Ct);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    /// <summary>Body ohne <c>Content-Length</c>, wie bei „Transfer-Encoding: chunked“.</summary>
    private sealed class UnknownLengthContent(int bytes) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            stream.WriteAsync(Encoding.ASCII.GetBytes(new string('a', bytes))).AsTask();

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    [Fact]
    public async Task WhatsApp_Nachricht_findet_den_Gast_ueber_die_Telefonnummer()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var phone = NewPhone();
        // Im Kundenstamm in anderer Schreibweise als von WhatsApp geliefert.
        var known = await spa.Spa.PostAsync<CustomerDto>("/api/customers",
            new CustomerInput("Lena", "Gruber", null, $"0{phone[3..6]} {phone[6..]}", null, null), Ct);
        var payload = JsonSerializer.Serialize(new
        {
            @object = "whatsapp_business_account",
            entry = new[]
            {
                new
                {
                    id = "1",
                    changes = new object[]
                    {
                        new
                        {
                            field = "messages",
                            value = new
                            {
                                metadata = new { display_phone_number = "43676800100" },
                                contacts = new[] { new { wa_id = phone.TrimStart('+'), profile = new { name = "Lena" } } },
                                messages = new[]
                                {
                                    new
                                    {
                                        from = phone.TrimStart('+'),
                                        id = $"wamid.{Guid.NewGuid():N}",
                                        timestamp = "1803000000",
                                        type = "text",
                                        text = new { body = $"Hi, {spa.Treatment.Name} am 01.03.2027 um 11 Uhr in {spa.Location.Name}?" },
                                    },
                                },
                            },
                        },
                        new { field = "messages", value = new { statuses = new[] { new { id = "x", status = "read" } } } },
                    },
                },
            },
        });

        using var anonymous = fixture.CreateClient();
        using var content = new StringContent(payload, Encoding.UTF8, "application/json");
        content.Headers.Add("X-Hub-Signature-256",
            "sha256=" + Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(ApiFixture.MetaSecret), Encoding.UTF8.GetBytes(payload))));
        Assert.Equal(HttpStatusCode.OK, (await anonymous.PostAsync($"/api/hooks/whatsapp?spa={spa.Spa.TenantId}", content, Ct)).StatusCode);

        var mail = await spa.WaitForSenderAsync(phone, Ct);
        Assert.Equal(BookingChannel.WhatsApp, mail.Channel);
        Assert.Equal("Lena", mail.FromName);
        Assert.Equal(known.Id, mail.CustomerId);
        Assert.Equal(InboundMailStatus.Proposed, mail.Status);
        Assert.StartsWith("Guten Tag Lena Gruber,", mail.ReplyBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Anruf_wird_als_Abschrift_angenommen_und_per_SMS_beantwortet()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var phone = NewPhone();
        using var anonymous = fixture.CreateClient();
        using var recording = new StringContent(
            $"Grüß Gott, hier Maria Huber. Ich hätte gern eine {spa.Treatment.Name} am 01.03.2027 um 15 Uhr in {spa.Location.Name}.",
            Encoding.UTF8, "text/plain");
        recording.Headers.Add("X-Aispa-Voice-Key", ApiFixture.VoiceKey);
        var response = await anonymous.PostAsync(
            $"/api/hooks/voice/recordings?from={Uri.EscapeDataString(phone)}&callId={Guid.NewGuid():N}&language=de&spa={spa.Spa.TenantId}", recording, Ct);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        var mail = await spa.WaitForSenderAsync(phone, Ct);
        Assert.Equal(BookingChannel.Phone, mail.Channel);
        Assert.Equal(InboundMailStatus.Proposed, mail.Status);

        await spa.Spa.Client.PostAsync($"/api/inbox/{mail.Id}/send", null, Ct);
        await spa.WaitAsync(mail.Id, m => m.ReplyStatus == ReplyStatus.Sent, Ct);
        Assert.Equal(BookingChannel.Sms, Assert.Single(fixture.Texts.To(phone)).Channel);
    }

    [Fact]
    public async Task Anruf_ueber_Twilio_bekommt_Ansage_wird_abgeschrieben_und_per_SMS_beantwortet()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var phone = NewPhone();
        var callSid = $"CA{Guid.NewGuid():N}";
        using var anonymous = fixture.CreateClient();

        // 1. Der Anruf kommt an: Ansage mit Spa-Name, Hinweis auf Aufnahme und KI, dann Aufnahme.
        var spaName = (await spa.Spa.GetAsync<CurrentUser>("/api/auth/me", Ct)).Access!.TenantName;
        var call = new Dictionary<string, string> { ["CallSid"] = callSid, ["From"] = phone, ["To"] = "+43676800100", ["CallStatus"] = "ringing" };
        var voiceUrl = $"/api/hooks/twilio/voice?spa={spa.Spa.TenantId}";
        using var greeting = await PostTwilioAsync(anonymous, voiceUrl, call, Sign($"https://aispa.test{voiceUrl}", call));
        Assert.Equal(HttpStatusCode.OK, greeting.StatusCode);
        var twiml = await greeting.Content.ReadAsStringAsync(Ct);
        Assert.Contains($"Grüß Gott bei {spaName}.", twiml, StringComparison.Ordinal);
        Assert.Contains("aufgenommen und von unserer KI-Terminannahme ausgewertet", twiml, StringComparison.Ordinal);
        Assert.Contains("recorded and handled by our AI booking assistant", twiml, StringComparison.Ordinal);
        Assert.Contains($"<Record action=\"https://aispa.test/api/hooks/twilio/voice/recording?spa={spa.Spa.TenantId}\"", twiml, StringComparison.Ordinal);

        // Ohne gültige Signatur keine Ansage.
        using var forged = await PostTwilioAsync(anonymous, voiceUrl, call, Sign("https://andere.test/api/hooks/twilio/voice", call));
        Assert.Equal(HttpStatusCode.Forbidden, forged.StatusCode);

        // 2. Die Aufnahme ist fertig: Twilio nennt die Adresse, die Queue holt und schreibt sie ab.
        var recordingUrl = $"https://api.twilio.com/2010-04-01/Accounts/ACtest/Recordings/RE{Guid.NewGuid():N}";
        FakeTwilioRecordings.Spoken[recordingUrl] =
            $"Grüß Gott, hier Maria Huber. Ich hätte gern eine {spa.Treatment.Name} am 01.03.2027 um 15 Uhr in {spa.Location.Name}.";
        var recorded = new Dictionary<string, string>
        {
            ["CallSid"] = callSid,
            ["From"] = phone,
            ["To"] = "+43676800100",
            ["RecordingUrl"] = recordingUrl,
            ["RecordingSid"] = recordingUrl[^34..],
            ["RecordingDuration"] = "9",
        };
        var recordingPath = $"/api/hooks/twilio/voice/recording?spa={spa.Spa.TenantId}";
        using var goodbye = await PostTwilioAsync(anonymous, recordingPath, recorded, Sign($"https://aispa.test{recordingPath}", recorded));
        Assert.Equal(HttpStatusCode.OK, goodbye.StatusCode);
        Assert.Contains("Sie bekommen in Kürze eine SMS", await goodbye.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);

        var mail = await spa.WaitForSenderAsync(phone, Ct);
        Assert.Equal(BookingChannel.Phone, mail.Channel);
        Assert.Equal(InboundMailStatus.Proposed, mail.Status);
        Assert.Contains("Maria Huber", mail.Body, StringComparison.Ordinal);
        Assert.Contains(recordingUrl, FakeTwilioRecordings.Deleted);

        // 3. Die Antwort geht nach Freigabe per SMS an den Anrufer.
        await spa.Spa.Client.PostAsync($"/api/inbox/{mail.Id}/send", null, Ct);
        await spa.WaitAsync(mail.Id, m => m.ReplyStatus == ReplyStatus.Sent, Ct);
        Assert.Equal(BookingChannel.Sms, Assert.Single(fixture.Texts.To(phone)).Channel);

        // Aufgelegt vor dem Ton: nur Hangup, nichts im Posteingang.
        var empty = new Dictionary<string, string> { ["CallSid"] = $"CA{Guid.NewGuid():N}", ["From"] = NewPhone(), ["To"] = "+43676800100" };
        using var hangup = await PostTwilioAsync(anonymous, recordingPath, empty, Sign($"https://aispa.test{recordingPath}", empty));
        Assert.Equal("<Response><Hangup /></Response>", (await hangup.Content.ReadAsStringAsync(Ct)).Split('\n')[^1]);
    }

    [Fact]
    public async Task Anruf_ohne_Abschrift_landet_mit_Aufnahme_im_Posteingang_und_bleibt_bei_Twilio()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var phone = NewPhone();
        using var anonymous = fixture.CreateClient();
        var recordingUrl = $"https://api.twilio.com/2010-04-01/Accounts/ACtest/Recordings/RE{Guid.NewGuid():N}";
        var recorded = new Dictionary<string, string> { ["CallSid"] = $"CA{Guid.NewGuid():N}", ["From"] = phone, ["To"] = "+43676800100", ["RecordingUrl"] = recordingUrl };
        var recordingPath = $"/api/hooks/twilio/voice/recording?spa={spa.Spa.TenantId}";
        using var response = await PostTwilioAsync(anonymous, recordingPath, recorded, Sign($"https://aispa.test{recordingPath}", recorded));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var mail = await spa.WaitForSenderAsync(phone, Ct);
        Assert.Equal(BookingChannel.Phone, mail.Channel);
        Assert.Equal(InboundMailStatus.NeedsReview, mail.Status);
        Assert.Contains("konnte nicht abgeschrieben werden", mail.Note, StringComparison.Ordinal);
        Assert.Contains(recordingUrl, mail.Note, StringComparison.Ordinal);
        Assert.DoesNotContain(recordingUrl, FakeTwilioRecordings.Deleted);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Ein_Anruf_ohne_verstaendlichen_Text_liegt_ohne_KI_und_mit_Hinweis_unter_Pruefen(bool viaTwilio)
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var phone = NewPhone();
        using var anonymous = fixture.CreateClient();
        if (viaTwilio)
        {
            var recordingUrl = $"https://api.twilio.com/2010-04-01/Accounts/ACtest/Recordings/RE{Guid.NewGuid():N}";
            FakeTwilioRecordings.Spoken[recordingUrl] = "";
            var recorded = new Dictionary<string, string> { ["CallSid"] = $"CA{Guid.NewGuid():N}", ["From"] = phone, ["To"] = "+43676800100", ["RecordingUrl"] = recordingUrl };
            var path = $"/api/hooks/twilio/voice/recording?spa={spa.Spa.TenantId}";
            using var response = await PostTwilioAsync(anonymous, path, recorded, Sign($"https://aispa.test{path}", recorded));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        else
        {
            using var recording = new StringContent("", Encoding.UTF8, "text/plain");
            recording.Headers.Add("X-Aispa-Voice-Key", ApiFixture.VoiceKey);
            using var response = await anonymous.PostAsync(
                $"/api/hooks/voice/recordings?from={Uri.EscapeDataString(phone)}&callId={Guid.NewGuid():N}&spa={spa.Spa.TenantId}", recording, Ct);
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        }

        var mail = await spa.WaitForSenderAsync(phone, Ct);

        Assert.Equal((BookingChannel.Phone, InboundMailStatus.NeedsReview, ""), (mail.Channel, mail.Status, mail.Body));
        Assert.NotNull(mail.Note);
        Assert.Equal((null, null), (mail.Summary, mail.ReplyBody));
    }

    [Theory]
    [InlineData("whatsapp:+43 660 1234567", "+436601234567")]
    [InlineData("436601234567", "+436601234567")]
    [InlineData("0043-660-1234567", "+436601234567")]
    [InlineData("tel:+41 79 123 45 67", "+41791234567")]
    [InlineData("anonymous", "")]
    public void Telefonnummern_werden_einheitlich(string raw, string normalized) =>
        Assert.Equal(normalized, PhoneNumbers.Normalize(raw));

    [Fact]
    public void Twilio_Signatur_haengt_an_Adresse_und_allen_Feldern()
    {
        var form = new Dictionary<string, string> { ["From"] = "+43660", ["Body"] = "Hallo", ["MessageSid"] = "SM1" };
        var signature = Sign(form);
        Assert.True(TwilioWebhook.IsValid(ApiFixture.TwilioToken, TwilioUrl, form, signature));
        Assert.False(TwilioWebhook.IsValid(ApiFixture.TwilioToken, "https://andere.test/api/hooks/twilio/messages", form, signature));
        Assert.False(TwilioWebhook.IsValid(ApiFixture.TwilioToken, TwilioUrl, new Dictionary<string, string>(form) { ["Body"] = "Storno" }, signature));
        Assert.False(TwilioWebhook.IsValid(ApiFixture.TwilioToken, TwilioUrl, form, "kein-base64"));
    }

    private const string TwilioUrl = "https://aispa.test/api/hooks/twilio/messages";

    private static string NewPhone() => $"+43660{Random.Shared.Next(1_000_000, 9_999_999)}";

    /// <summary>Wie Twilio signiert: URL und die nach Namen sortierten Felder, HMAC-SHA1 mit dem Auth-Token.</summary>
    private static string Sign(Dictionary<string, string> form) => Sign(TwilioUrl, form);

    private static string Sign(string url, Dictionary<string, string> form)
    {
        var data = url + string.Concat(form.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => f.Key + f.Value));
#pragma warning disable CA5350 // Von Twilio vorgegeben.
        return Convert.ToBase64String(HMACSHA1.HashData(Encoding.UTF8.GetBytes(ApiFixture.TwilioToken), Encoding.UTF8.GetBytes(data)));
#pragma warning restore CA5350
    }

    /// <param name="spa">Mandant aus der eingetragenen Webhook-Adresse (?spa=), wie bei einem Spa mit eigener Nummer.</param>
    private static Task<HttpResponseMessage> PostTwilioAsync(HttpClient client, Dictionary<string, string> form, string signature, Guid? spa = null) =>
        PostTwilioAsync(client, $"/api/hooks/twilio/messages{(spa is null ? "" : $"?spa={spa}")}", form, signature);

    private static async Task<HttpResponseMessage> PostTwilioAsync(HttpClient client, string path, Dictionary<string, string> form, string signature)
    {
        using var content = new FormUrlEncodedContent(form);
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = content };
        request.Headers.Add("X-Twilio-Signature", signature);
        return await client.SendAsync(request, Ct);
    }
}
