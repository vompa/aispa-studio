using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.Mail;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AispaStudio.Api.Tests;

/// <summary>Mehrere Postfächer je Spa.</summary>
public sealed partial class MailIntakeTests
{
    private const string Mailboxes = MailboxTestExtensions.MailboxesRoute;

    [Fact]
    public async Task Zwei_Postfaecher_werden_abgerufen_und_ein_Fehler_im_ersten_haelt_das_zweite_nicht_auf()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var broken = await CreateMailboxAsync(spa.Spa, "A Empfang");
        var working = await CreateMailboxAsync(spa.Spa, "B Termine");
        fixture.SpaMailboxes.Failing[broken.Address] = "Anmeldung abgelehnt.";
        try
        {
            Deliver(spa, working.Address, $"Bitte eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr in {spa.Location.Name}.");
            await Poller().PollSpaMailboxesAsync(Ct);

            await spa.WaitForSenderAsync(spa.Guest, Ct);
            var boxes = await spa.Spa.MailboxesAsync(Ct);
            Assert.Equal(["Anmeldung abgelehnt.", null], boxes.Select(b => b.LastError));
            Assert.NotNull(boxes[1].LastCheckedAt);
        }
        finally
        {
            fixture.SpaMailboxes.Failing.TryRemove(broken.Address, out _);
        }
    }

    [Fact]
    public async Task Postfaecher_anlegen_aendern_und_loeschen_nur_im_eigenen_Spa_mit_eindeutiger_Adresse_und_Bezeichnung()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var other = await MailSpa.CreateAsync(fixture, Ct);
        var second = await CreateMailboxAsync(spa.Spa, "Zentrale");
        var first = await CreateMailboxAsync(spa.Spa, "Empfang");
        Assert.Equal(["Empfang", "Zentrale"], (await spa.Spa.MailboxesAsync(Ct)).Select(b => b.Name));

        async Task RejectedAsync(SpaMailboxInput input, string message)
        {
            var response = await spa.Spa.Client.PostAsJsonAsync(Mailboxes, input, TestSpa.Json, Ct);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ValidationProblemDetails>(Ct);
            Assert.Equal(message, Assert.Single(Assert.Single(problem!.Errors).Value));
        }

        var free = MailboxInput("Neu", $"neu-{Guid.NewGuid():N}@spa.example");
        await RejectedAsync(free with { Address = first.Address.ToUpperInvariant() }, "Diese Adresse ist schon als Postfach eingerichtet.");
        await RejectedAsync(free with { Name = "empfang" }, "Die Bezeichnung gibt es schon.");
        await RejectedAsync(free with { LocationId = other.Location.Id }, "Den Standort gibt es nicht.");

        // Ein anderes Spa darf dieselbe Bezeichnung nehmen, sieht und ändert aber nur die eigenen.
        var foreign = await CreateMailboxAsync(other.Spa, "Empfang");
        Assert.Equal(foreign.Id, (await other.Spa.MailboxAsync(Ct)).Id);
        var input = MailboxInput("Empfang", first.Address);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Spa.Client.PutAsJsonAsync($"{Mailboxes}/{first.Id}", input, TestSpa.Json, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Spa.Client.PostAsync($"{Mailboxes}/{first.Id}/check", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Spa.Client.DeleteAsync($"{Mailboxes}/{first.Id}", Ct)).StatusCode);

        using var therapist = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [spa.Location.Id], spa.Employee.Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await therapist.GetAsync(Mailboxes, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await therapist.PostAsJsonAsync(Mailboxes, free, TestSpa.Json, Ct)).StatusCode);

        var changed = await spa.Spa.PutAsync<SpaMailboxDto>($"{Mailboxes}/{second.Id}",
            MailboxInput("Büro", second.Address) with { Secret = null, LocationId = spa.Location.Id }, Ct);
        Assert.Equal(("Büro", spa.Location.Id, true), (changed.Name, changed.LocationId, changed.HasSecret));
        Assert.Equal(HttpStatusCode.NoContent, (await spa.Spa.Client.DeleteAsync($"{Mailboxes}/{first.Id}", Ct)).StatusCode);
        Assert.Equal(second.Id, (await spa.Spa.MailboxAsync(Ct)).Id);
    }

    [Fact]
    public async Task Die_Antwort_geht_aus_dem_Postfach_in_dem_die_Anfrage_ankam_sonst_aus_dem_ersten_mit_Versand()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var first = await CreateMailboxAsync(spa.Spa, "A Empfang", sendReplies: true);
        var second = await CreateMailboxAsync(spa.Spa, "B Termine", sendReplies: true);

        async Task<string> AnsweredFromAsync()
        {
            var before = fixture.SpaMailboxes.Sent.Count(s => s.Mail.To == spa.Guest && !s.Mail.AutoReply);
            var (mail, _) = await ReceiveThroughAsync(spa, second.Address);
            Assert.Equal(HttpStatusCode.Accepted, (await spa.Spa.Client.PostAsync($"/api/inbox/{mail.Id}/send", null, Ct)).StatusCode);
            await spa.WaitAsync(mail.Id, m => m.ReplyStatus == ReplyStatus.Sent, Ct);
            return fixture.SpaMailboxes.Sent.Where(s => s.Mail.To == spa.Guest && !s.Mail.AutoReply).Skip(before).Single().Settings.Address;
        }

        Assert.Equal(second.Address, await AnsweredFromAsync());
        // Auch die Eingangsbestätigung antwortet aus dem Postfach der Anfrage.
        await WaitUntilAsync(() => Task.FromResult(fixture.SpaMailboxes.Sent.Any(s => s.Mail.To == spa.Guest && s.Mail.AutoReply)));
        Assert.Equal(second.Address, fixture.SpaMailboxes.Sent.First(s => s.Mail.To == spa.Guest && s.Mail.AutoReply).Settings.Address);

        _ = await spa.Spa.PutAsync<SpaMailboxDto>($"{Mailboxes}/{second.Id}", MailboxInput(second.Name, second.Address), Ct);
        Assert.Equal(first.Address, await AnsweredFromAsync());
    }

    [Fact]
    public async Task Der_Standort_des_Postfachs_gilt_wenn_die_Anfrage_keinen_nennt()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var box = await CreateMailboxAsync(spa.Spa, "Termine", locationId: spa.Location.Id);

        Deliver(spa, box.Address, $"Bitte eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr.");
        await Poller().PollSpaMailboxesAsync(Ct);

        var mail = await spa.WaitForSenderAsync(spa.Guest, Ct);
        Assert.Equal(spa.Location.Id, mail.LocationId);
    }

    [Fact]
    public async Task Ein_haengendes_Postfach_wird_nach_der_Zeitgrenze_abgebrochen_und_das_naechste_abgerufen()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var hanging = await CreateMailboxAsync(spa.Spa, "A hängt");
        var working = await CreateMailboxAsync(spa.Spa, "B läuft");
        Deliver(spa, working.Address, $"Bitte eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr in {spa.Location.Name}.");
        var factory = new HangingMailboxes(fixture.SpaMailboxes, hanging.Address);
        using var registry = new SpaMailboxRegistry(factory);
        using var poller = ActivatorUtilities.CreateInstance<MailboxPoller>(fixture.Factory.Services, factory, registry,
            Options.Create(new MailIntakeOptions { MailboxTimeout = TimeSpan.FromSeconds(3) }));

        await poller.CheckSpaMailboxAsync(spa.Spa.TenantId, Ct).WaitAsync(TimeSpan.FromSeconds(30), Ct);

        await spa.WaitForSenderAsync(spa.Guest, Ct);
        Assert.Equal(["Zeitüberschreitung beim Abruf. Server und Port prüfen.", null], (await spa.Spa.MailboxesAsync(Ct)).Select(b => b.LastError));
    }

    [Fact]
    public async Task Die_Postfaecher_eines_gesperrten_Spas_ruhen()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var box = await CreateMailboxAsync(spa.Spa, "Empfang");
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AispaDbContext>().Tenants.Where(t => t.Id == spa.Spa.TenantId)
                .ExecuteUpdateAsync(u => u.SetProperty(t => t.LockedAt, DateTimeOffset.UtcNow), Ct);
        }

        Deliver(spa, box.Address, "Bitte einen Termin.");
        await Poller().PollSpaMailboxesAsync(Ct);

        Assert.Single(await fixture.SpaMailboxes.Inbox(box.Address).FetchNewAsync(Ct));
    }

    [Fact]
    public async Task Ein_stehender_Abruf_wird_genau_einmal_gemeldet_nicht_bei_Pause_und_Sperre()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var box = await CreateMailboxAsync(spa.Spa, "Empfang");
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.Spa.TenantId);
        // Eine Stunde später, ohne dass seither abgerufen wurde.
        var later = ActivatorUtilities.CreateInstance<SpaMailboxService>(scope.ServiceProvider, new ShiftedTime(TimeSpan.FromHours(1)));

        var alert = Assert.Single(await later.AlertsAsync(Ct));

        Assert.Equal((box.Id, true, "Postfach „Empfang“ wird nicht abgerufen: Der Server ruft es gerade nicht ab. Bitte an den Betreiber wenden."),
            (alert.MailboxId, alert.IsError, alert.Text));
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        await db.Tenants.Where(t => t.Id == spa.Spa.TenantId).ExecuteUpdateAsync(u => u.SetProperty(t => t.LockedAt, DateTimeOffset.UtcNow), Ct);
        Assert.Empty(await later.AlertsAsync(Ct));
        await db.Tenants.Where(t => t.Id == spa.Spa.TenantId).ExecuteUpdateAsync(u => u.SetProperty(t => t.LockedAt, (DateTimeOffset?)null), Ct);
        await db.SpaMailboxes.Where(b => b.Id == box.Id).ExecuteUpdateAsync(u => u.SetProperty(b => b.Enabled, false), Ct);
        Assert.Empty(await later.AlertsAsync(Ct));

        // Nach einem Serverstart zählt die Zeit davor nicht.
        var now = DateTimeOffset.UtcNow;
        var stale = new SpaMailbox { Name = "", Address = "", Enabled = true, LastCheckedAt = now.AddDays(-1) };
        Assert.False(MailboxHealth.Stalled(stale, now, TimeSpan.FromMinutes(10), startedAt: now));
        Assert.True(MailboxHealth.Stalled(stale, now, TimeSpan.FromMinutes(10), startedAt: now.AddDays(-1)));
    }

    [Fact]
    public async Task Eine_Mail_von_vor_dem_Anlegen_des_Postfachs_liegt_ungelesen_unter_Pruefen()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var box = await CreateMailboxAsync(spa.Spa, "Empfang", sendReplies: true, locationId: spa.Location.Id);
        fixture.SpaMailboxes.Inbox(box.Address).Deliver(new IncomingMail($"<{Guid.NewGuid():N}@gast.example>", "formular@spa.example", "Formular",
            box.Address, "Termin", $"Bitte eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr.", DateTimeOffset.UtcNow.AddHours(-1), true,
            ReplyToAddress: spa.Guest));

        await Poller().PollSpaMailboxesAsync(Ct);
        var mail = await spa.WaitForSenderAsync("formular@spa.example", Ct);

        Assert.Equal((InboundMailStatus.NeedsReview, spa.Location.Id), (mail.Status, mail.LocationId));
        Assert.Contains("vor dem Anlegen", mail.Note, StringComparison.Ordinal);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.Spa.TenantId);
        var stored = await scope.ServiceProvider.GetRequiredService<AispaDbContext>().InboundMails.SingleAsync(m => m.Id == mail.Id, Ct);
        Assert.Equal((spa.Guest, false, (string?)null), (stored.ReplyTo, stored.CustomerConfirmed, stored.ReplyBody));
        Assert.DoesNotContain(fixture.SpaMailboxes.Sent, s => s.Mail.To == spa.Guest);
    }

    // Rot, wenn der Lesestand eine nicht übernommene Mail überspringt oder nach einem Wechsel des Ordners weiter gilt.
    [Fact]
    public async Task Der_Lesestand_rueckt_erst_vor_wenn_alle_gelesenen_Mails_uebernommen_sind()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var input = new SpaMailboxInput(MailboxKind.Graph, $"termine-{Guid.NewGuid():N}@spa.example", true, null, 0,
            MailboxSecurity.SslOnConnect, null, null, null, "verzeichnis", "app", "geheim-123");
        var box = await spa.Spa.SaveMailboxAsync(input, Ct);
        // Ganze Sekunden: PostgreSQL rundet auf Mikrosekunden.
        var received = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        var good = new IncomingMail($"<{Guid.NewGuid():N}@gast.example>", spa.Guest, "Eva Sommer", box.Address, "Termin", "Hallo.", received, true);
        var source = new MarkedMailbox { ReadThrough = received, Mails = [good, good with { MessageId = $"<{Guid.NewGuid():N}@gast.example>", From = null! }] };
        var factory = new SingleMailbox(source, fixture.SpaMailboxes);
        using var registry = new SpaMailboxRegistry(factory);
        using var poller = ActivatorUtilities.CreateInstance<MailboxPoller>(fixture.Factory.Services, factory, registry);

        await poller.CheckSpaMailboxAsync(spa.Spa.TenantId, box.Id, Ct);
        Assert.Contains("konnte nicht übernommen werden", (await spa.Spa.MailboxAsync(Ct)).Warning, StringComparison.Ordinal);
        Assert.Null(await ReadThroughAsync());

        source.Mails = [good];
        await poller.CheckSpaMailboxAsync(spa.Spa.TenantId, box.Id, Ct);
        Assert.Equal(received, await ReadThroughAsync());
        await poller.CheckSpaMailboxAsync(spa.Spa.TenantId, box.Id, Ct);
        Assert.Equal([null, null, received], source.Asked);

        _ = await spa.Spa.SaveMailboxAsync(input with { Folder = "Termine" }, Ct);
        Assert.Null(await ReadThroughAsync());

        async Task<DateTimeOffset?> ReadThroughAsync()
        {
            await using var scope = fixture.Factory.Services.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.Spa.TenantId);
            return await scope.ServiceProvider.GetRequiredService<AispaDbContext>().SpaMailboxes.Where(b => b.Id == box.Id)
                .Select(b => b.ReadThrough).SingleAsync(Ct);
        }
    }

    private sealed class SingleMailbox(IMailbox mailbox, ISpaMailboxFactory inner) : ISpaMailboxFactory
    {
        public IMailbox Create(SpaMailboxSettings settings) => mailbox;

        public IMailSender CreateSender(SpaMailboxSettings settings) => inner.CreateSender(settings);

        public Task VerifySenderAsync(SpaMailboxSettings settings, CancellationToken ct) => inner.VerifySenderAsync(settings, ct);
    }

    /// <summary>Postfach mit Lesestand; merkt sich, ab wo gelesen werden sollte.</summary>
    private sealed class MarkedMailbox : IMailbox
    {
        public IReadOnlyList<IncomingMail> Mails { get; set; } = [];
        public DateTimeOffset? ReadThrough { get; init; }
        public List<DateTimeOffset?> Asked { get; } = [];

        public Task<IReadOnlyList<IncomingMail>> FetchNewAsync(CancellationToken ct) => FetchNewAsync(null, ct);

        public Task<IReadOnlyList<IncomingMail>> FetchNewAsync(DateTimeOffset? readThrough, CancellationToken ct)
        {
            Asked.Add(readThrough);
            return Task.FromResult(Mails);
        }

        public Task MarkProcessedAsync(string messageId, CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class ShiftedTime(TimeSpan by) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + by;
    }

    private static SpaMailboxInput MailboxInput(string name, string address) =>
        new(MailboxKind.Imap, address, true, "imap.spa.example", 993, MailboxSecurity.SslOnConnect, address, null, null, null, null,
            "geheim-123", SmtpHost: "smtp.spa.example", Name: name);

    private static Task<SpaMailboxDto> CreateMailboxAsync(TestSpa spa, string name, bool sendReplies = false, Guid? locationId = null) =>
        spa.PostAsync<SpaMailboxDto>(Mailboxes,
            MailboxInput(name, $"termine-{Guid.NewGuid():N}@spa.example") with { SendReplies = sendReplies, LocationId = locationId }, Ct);

    private void Deliver(MailSpa spa, string address, string body) =>
        fixture.SpaMailboxes.Inbox(address).Deliver(
            new IncomingMail($"<{Guid.NewGuid():N}@gast.example>", spa.Guest, "Eva Sommer", address, "Termin", body, Received, true));

    /// <summary>Wie die Test-Postfächer, nur antwortet eines nie.</summary>
    private sealed class HangingMailboxes(ISpaMailboxFactory inner, string hanging) : ISpaMailboxFactory
    {
        public IMailbox Create(SpaMailboxSettings settings) => settings.Address == hanging ? new Silent() : inner.Create(settings);

        public IMailSender CreateSender(SpaMailboxSettings settings) => inner.CreateSender(settings);

        public Task VerifySenderAsync(SpaMailboxSettings settings, CancellationToken ct) => inner.VerifySenderAsync(settings, ct);

        private sealed class Silent : IMailbox
        {
            public async Task<IReadOnlyList<IncomingMail>> FetchNewAsync(CancellationToken ct)
            {
                await Task.Delay(Timeout.Infinite, ct);
                return [];
            }

            public Task MarkProcessedAsync(string messageId, CancellationToken ct) => Task.CompletedTask;
        }
    }
}
