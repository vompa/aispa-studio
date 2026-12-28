using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;

namespace AispaStudio.Api.Tests;

/// <summary>Korrekturen an der Terminannahme nach zwei Gutachten (T-445, Paket 5i).</summary>
public sealed partial class MailIntakeTests
{
    [Theory]
    [InlineData(true, InboundMailStatus.Booked)]
    [InlineData(false, InboundMailStatus.Proposed)]
    public async Task Von_selbst_bucht_die_Terminannahme_nur_bei_bestaetigtem_Absender(bool verified, InboundMailStatus expected)
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.Spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var mail = new InboundMail
        {
            MessageId = $"<{Guid.NewGuid():N}@auto.example>",
            From = spa.Guest,
            To = "termine@spa.example",
            Subject = "Termin",
            Body = $"Bitte eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr in {spa.Location.Name}.",
            ReceivedAt = Received,
            SenderVerified = verified,
            Channel = BookingChannel.Email,
        };
        db.InboundMails.Add(mail);
        await db.SaveChangesAsync(Ct);

        var processor = ActivatorUtilities.CreateInstance<MailIntakeProcessor>(scope.ServiceProvider,
            Options.Create(new MailIntakeOptions { AutoBook = true }));
        await processor.ProcessAsync(mail.Id, Ct);

        var after = await spa.Spa.GetAsync<InboundMailDto>($"/api/inbox/{mail.Id}", Ct);
        Assert.Equal((expected, verified), (after.Status, after.AppointmentId is not null));
        Assert.Equal(verified ? null : "Absender nicht bestätigt: nicht automatisch gebucht.", after.Note);
    }

    [Fact]
    public async Task Die_Testmail_lernt_den_Server_des_eigenen_Anbieters()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var box = await CreateMailboxAsync(spa.Spa, "Termine", sendReplies: true);
        async Task<SpaMailboxDto> CheckAsync()
        {
            await Poller().CheckSpaMailboxAsync(spa.Spa.TenantId, Ct);
            return await spa.Spa.MailboxAsync(Ct);
        }

        var before = (await CheckAsync()).LastCheck!.Steps.Single(s => s.Step == MailboxCheckStep.SenderCheck);
        Assert.Equal((MailboxStepResult.Open, "Wird mit der Testmail geprüft."), (before.Result, before.Message));

        async Task<SpaMailboxDto> ArriveAsync(string? server, bool byPoll = false)
        {
            Assert.Equal(HttpStatusCode.Accepted, (await spa.Spa.Client.PostAsync($"{Mailboxes}/{box.Id}/test-mail", null, Ct)).StatusCode);
            await WaitUntilAsync(async () => (await spa.Spa.MailboxAsync(Ct)).LastTestMail?.SentAt is not null);
            var sent = fixture.SpaMailboxes.Sent.Last(s => s.Mail.To == box.Address);
            fixture.SpaMailboxes.Inbox(box.Address).Deliver(new IncomingMail($"<{Guid.NewGuid():N}@spa.example>", box.Address, null, box.Address,
                sent.Mail.Subject, sent.Mail.Text, Received, false, TestId: sent.Mail.TestId, AuthServerId: server));
            if (!byPoll)
            {
                return await CheckAsync();
            }

            // Auch der Abruf im Takt schließt den offenen Schritt ab.
            await Poller().PollSpaMailboxesAsync(Ct);
            return await spa.Spa.MailboxAsync(Ct);
        }

        var without = (await ArriveAsync(null, byPoll: true)).LastCheck!.Steps.Single(s => s.Step == MailboxCheckStep.SenderCheck);
        Assert.Equal((MailboxStepResult.Failed, "Ihr Anbieter bestätigt Absender nicht."), (without.Result, without.Message));

        var after = await ArriveAsync("mx.anbieter.example");

        Assert.Equal(("mx.anbieter.example", true), (after.AuthServerId, after.SenderCheckReady));
        Assert.Equal(MailboxStepResult.Ok, after.LastCheck!.Steps.Single(s => s.Step == MailboxCheckStep.SenderCheck).Result);
        // Der nächste Abruf baut die Verbindung mit dem gelernten Server neu auf.
        _ = await CheckAsync();
        Assert.Equal("mx.anbieter.example", fixture.SpaMailboxes.SettingsOf(box.Address)!.AuthServerId);

        // Eine gelernte Kennung ersetzt keine spätere Testmail.
        Assert.Equal("mx.anbieter.example", (await ArriveAsync("mx.andere.example")).AuthServerId);

        // Anderer Server: Kennung und Stand der Testmail beginnen neu.
        var changed = await spa.Spa.PutAsync<SpaMailboxDto>($"{Mailboxes}/{box.Id}",
            MailboxInput(box.Name, box.Address) with { Host = "imap.neu.example", SendReplies = true }, Ct);
        Assert.Equal(((string?)null, (MailboxTestMailDto?)null), (changed.AuthServerId, changed.LastTestMail));
    }

    [Fact]
    public async Task Die_Testmail_eines_ausgeschalteten_Postfachs_findet_auch_der_Abruf_im_Takt()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var box = await CreateMailboxAsync(spa.Spa, "Termine", sendReplies: true);
        _ = await spa.Spa.PutAsync<SpaMailboxDto>($"{Mailboxes}/{box.Id}/enabled", new MailboxEnabledInput(false), Ct);
        Assert.Equal(HttpStatusCode.Accepted, (await spa.Spa.Client.PostAsync($"{Mailboxes}/{box.Id}/test-mail", null, Ct)).StatusCode);
        await WaitUntilAsync(async () => (await spa.Spa.MailboxAsync(Ct)).LastTestMail?.SentAt is not null);
        var sent = fixture.SpaMailboxes.Sent.Single(s => s.Mail.To == box.Address);
        Deliver(spa, box.Address, "Bitte einen Termin.");
        fixture.SpaMailboxes.Inbox(box.Address).Deliver(new IncomingMail($"<{Guid.NewGuid():N}@spa.example>", box.Address, null, box.Address,
            sent.Mail.Subject, sent.Mail.Text, Received, false, TestId: sent.Mail.TestId));

        await Poller().PollSpaMailboxesAsync(Ct);

        Assert.NotNull((await spa.Spa.MailboxAsync(Ct)).LastTestMail!.ReceivedAt);
        var waiting = Assert.Single(await fixture.SpaMailboxes.Inbox(box.Address).FetchNewAsync(Ct));
        Assert.Equal(spa.Guest, waiting.From);
    }

    [Fact]
    public async Task Eine_Treatwell_Aenderung_ohne_bekannte_Buchung_geht_zum_Pruefen()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);

        var mail = await ReceiveHtmlAsync(spa, MailFixtures.Change, NewReference(), "Buchung geändert", "15:30");

        Assert.Equal((InboundMailStatus.NeedsReview, (Guid?)null), (mail.Status, mail.AppointmentId));
        Assert.Contains("bisherige Termin", mail.Note, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Treatwell_Buchung_steht_im_Verlauf_als_ueber_Treatwell()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);

        var mail = await ReceiveHtmlAsync(spa, MailFixtures.BookingTable, NewReference());

        await using var db = new NpgsqlConnection(fixture.ConnectionString);
        await db.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(
            $$"""SELECT channel FROM sync.history WHERE table_name = 'Appointments' AND operation = 'I' AND row_key = '{"Id": "{{mail.AppointmentId}}"}'::jsonb""", db);
        Assert.Equal("Treatwell", await command.ExecuteScalarAsync(Ct));
    }

    [Fact]
    public async Task Eine_nicht_uebernehmbare_Mail_stoert_den_Empfang_nicht_und_wird_nach_fuenf_Versuchen_uebersprungen()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var box = await CreateMailboxAsync(spa.Spa, "Termine");
        // Ohne Text scheitert das Speichern jedes Mal.
        fixture.SpaMailboxes.Inbox(box.Address).Deliver(new IncomingMail($"<{Guid.NewGuid():N}@kaputt.example>", spa.Guest, null, box.Address,
            "Kaputt", null!, Received, true));
        var poller = Poller();

        await poller.CheckSpaMailboxAsync(spa.Spa.TenantId, Ct);
        var first = await spa.Spa.MailboxAsync(Ct);
        Assert.Equal(((string?)null, MailboxState.Ok, "1 Mail konnte nicht übernommen werden. Sie wird beim nächsten Abruf erneut versucht."),
            (first.LastError, first.State, first.Warning));

        for (var attempt = 2; attempt <= 5; attempt++)
        {
            await poller.CheckSpaMailboxAsync(spa.Spa.TenantId, Ct);
        }

        Assert.Empty(await fixture.SpaMailboxes.Inbox(box.Address).FetchNewAsync(Ct));
        await poller.CheckSpaMailboxAsync(spa.Spa.TenantId, Ct);
        Assert.Equal("1 Mail wurde nach fünf Versuchen übersprungen.", (await spa.Spa.MailboxAsync(Ct)).Warning);
        var entry = Assert.Single(await spa.Spa.GetAsync<List<InboundMailSummary>>($"/api/inbox?mailboxId={box.Id}", Ct));
        var mail = await spa.Spa.GetAsync<InboundMailDto>($"/api/inbox/{entry.Id}", Ct);
        Assert.Equal((InboundMailStatus.NeedsReview, "Kaputt", spa.Guest, "Diese Mail konnte nicht gelesen werden. Bitte im Postfach nachsehen.",
            ReplyStatus.None), (mail.Status, mail.Subject, mail.From, mail.Note, mail.ReplyStatus));
    }

    [Fact]
    public async Task Sagt_das_Portal_nach_dem_Freigeben_ab_ist_nichts_mehr_zu_tun()
    {
        var (spa, from) = await HoldingPortalAsync();
        var reference = NewReference();
        var held = await spa.ReceiveAsync(from, "Neue Buchung", PortalBody(spa, reference, "14:00"), Ct);
        var duplicate = await spa.ReceiveAsync(from, "Neue Buchung", PortalBody(spa, reference, "14:00"), Ct);
        Assert.Equal(InboundMailStatus.Ignored, duplicate.Status);
        _ = await spa.Spa.Client.PostAsync($"/api/appointments/{held.AppointmentId}/hold/release", null, Ct);

        var cancel = await spa.ReceiveAsync(from, "Buchung storniert", PortalBody(spa, reference, "14:00", "Status: storniert"), Ct);

        Assert.Equal((InboundMailStatus.Ignored, "Der Termin war schon freigegeben."), (cancel.Status, cancel.Note));
        Assert.Equal(InboundMailStatus.Ignored, (await spa.Spa.GetAsync<InboundMailDto>($"/api/inbox/{duplicate.Id}", Ct)).Status);
    }

    [Fact]
    public async Task Freigeben_nach_einer_Portal_Absage_erledigt_die_Absagemail_und_laesst_ihre_Notiz()
    {
        var (spa, from) = await HoldingPortalAsync();
        var reference = NewReference();
        var held = await spa.ReceiveAsync(from, "Neue Buchung", PortalBody(spa, reference, "14:00"), Ct);
        var cancel = await spa.ReceiveAsync(from, "Buchung storniert", PortalBody(spa, reference, "14:00", "Status: storniert"), Ct);
        Assert.Equal(InboundMailStatus.NeedsReview, cancel.Status);

        _ = await spa.Spa.Client.PostAsync($"/api/appointments/{held.AppointmentId}/hold/release", null, Ct);

        var done = await spa.Spa.GetAsync<InboundMailDto>($"/api/inbox/{cancel.Id}", Ct);
        Assert.Equal((InboundMailStatus.Cancelled, cancel.Note), (done.Status, done.Note));
        Assert.Equal(InboundMailStatus.NeedsReview, (await spa.Spa.GetAsync<InboundMailDto>($"/api/inbox/{held.Id}", Ct)).Status);
    }

    [Fact]
    public async Task Testmail_und_als_Anfrage_bearbeiten_brauchen_Recht_und_das_eigene_Spa()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var other = await MailSpa.CreateAsync(fixture, Ct);
        var box = await CreateMailboxAsync(spa.Spa, "Termine");
        var held = await spa.ReceiveAsync($"no-reply@{Portal()}", "Neue Buchung", PortalBody(spa, NewReference(), "14:00"), Ct);
        using var therapist = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [spa.Location.Id], spa.Employee.Id);

        foreach (var route in (string[])[$"{Mailboxes}/{box.Id}/test-mail", $"/api/inbox/{held.Id}/as-request"])
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await therapist.PostAsync(route, null, Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await other.Spa.Client.PostAsync(route, null, Ct)).StatusCode);
        }
    }
}
