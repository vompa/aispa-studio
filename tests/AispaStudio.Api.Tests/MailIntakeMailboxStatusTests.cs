using System.Globalization;
using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Testmail, Meldungen, Zähler, Pause und Anbieter der Postfächer.</summary>
public sealed partial class MailIntakeTests
{
    [Fact]
    public async Task Die_Testmail_wird_beim_Abruf_erkannt_und_kommt_nicht_in_den_Posteingang()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var box = await CreateMailboxAsync(spa.Spa, "Termine", sendReplies: true);

        Assert.Equal(HttpStatusCode.Accepted, (await spa.Spa.Client.PostAsync($"{Mailboxes}/{box.Id}/test-mail", null, Ct)).StatusCode);
        await WaitUntilAsync(async () => (await spa.Spa.MailboxAsync(Ct)).LastTestMail?.SentAt is not null);
        var sent = Assert.Single(fixture.SpaMailboxes.Sent, s => s.Mail.To == box.Address);
        Assert.Equal("Testmail der Terminannahme", sent.Mail.Subject);
        fixture.SpaMailboxes.Inbox(box.Address).Deliver(new IncomingMail($"<{Guid.NewGuid():N}@spa.example>", box.Address, null, box.Address,
            sent.Mail.Subject, sent.Mail.Text, Received, true, TestId: sent.Mail.TestId));
        await Poller().CheckSpaMailboxAsync(spa.Spa.TenantId, Ct);

        var after = await spa.Spa.MailboxAsync(Ct);
        Assert.NotNull(after.LastTestMail!.ReceivedAt);
        Assert.Null(after.LastMailAt);
        Assert.Empty(await fixture.SpaMailboxes.Inbox(box.Address).FetchNewAsync(Ct));
        Assert.DoesNotContain(await spa.Spa.GetAsync<List<InboundMailSummary>>($"/api/inbox?mailboxId={box.Id}", Ct),
            m => m.Subject == sent.Mail.Subject);

        // Eine Mail mit dem Kopf der Testmail ist nie eine Anfrage, auch mit fremder Kennung.
        fixture.SpaMailboxes.Inbox(box.Address).Deliver(new IncomingMail($"<{Guid.NewGuid():N}@spa.example>", box.Address, null, box.Address,
            sent.Mail.Subject, sent.Mail.Text, Received, true, TestId: Guid.NewGuid()));
        await Poller().CheckSpaMailboxAsync(spa.Spa.TenantId, Ct);

        Assert.Empty(await fixture.SpaMailboxes.Inbox(box.Address).FetchNewAsync(Ct));
        Assert.Empty(await spa.Spa.GetAsync<List<InboundMailSummary>>($"/api/inbox?mailboxId={box.Id}", Ct));
    }

    [Fact]
    public async Task Nach_zehn_Minuten_ohne_Abruf_gibt_es_eine_Meldung_die_bei_Erfolg_und_Pause_verschwindet()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var box = await CreateMailboxAsync(spa.Spa, "Empfang");
        Task<List<MailboxAlertDto>> AlertsAsync() => spa.Spa.GetAsync<List<MailboxAlertDto>>($"{Mailboxes}/alerts", Ct);
        Task PauseAsync(bool enabled) => spa.Spa.PutAsync<SpaMailboxDto>($"{Mailboxes}/{box.Id}/enabled", new MailboxEnabledInput(enabled), Ct);
        fixture.SpaMailboxes.Failing[box.Address] = "Anmeldung abgelehnt.";
        try
        {
            await Poller().CheckSpaMailboxAsync(spa.Spa.TenantId, Ct);
            Assert.Equal(MailboxState.Ok, (await spa.Spa.MailboxAsync(Ct)).State);
            Assert.Empty(await AlertsAsync());

            // Elf Minuten ohne erfolgreichen Abruf.
            await using (var scope = fixture.Factory.Services.CreateAsyncScope())
            {
                scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.Spa.TenantId);
                var past = DateTimeOffset.UtcNow.AddMinutes(-11);
                await scope.ServiceProvider.GetRequiredService<AispaDbContext>().SpaMailboxes.Where(b => b.Id == box.Id)
                    .ExecuteUpdateAsync(u => u.SetProperty(b => b.EnabledAt, past).SetProperty(b => b.LastSuccessAt, past)
                        .SetProperty(b => b.UpdatedAt, past), Ct);
            }

            // Ein einzelner Fehlschlag zählt auch nach der Wartezeit nicht.
            Assert.Equal(MailboxState.Ok, (await spa.Spa.MailboxAsync(Ct)).State);
            await Poller().CheckSpaMailboxAsync(spa.Spa.TenantId, Ct);
            Assert.Equal(MailboxState.ReceiveFailed, (await spa.Spa.MailboxAsync(Ct)).State);
            var alert = Assert.Single(await AlertsAsync());
            Assert.Equal((box.Id, true, "Postfach „Empfang“ wird nicht abgerufen: Anmeldung abgelehnt."), (alert.MailboxId, alert.IsError, alert.Text));

            await PauseAsync(false);
            Assert.Empty(await AlertsAsync());
            var paused = await spa.Spa.MailboxAsync(Ct);
            Assert.Equal((MailboxState.Off, "Anmeldung abgelehnt."), (paused.State, paused.LastError));
            await PauseAsync(true);
            // Nach dem Einschalten läuft die Wartezeit neu.
            Assert.Empty(await AlertsAsync());
        }
        finally
        {
            fixture.SpaMailboxes.Failing.TryRemove(box.Address, out _);
        }

        await Poller().CheckSpaMailboxAsync(spa.Spa.TenantId, Ct);
        Assert.Empty(await AlertsAsync());
        Assert.Equal(MailboxState.Ok, (await spa.Spa.MailboxAsync(Ct)).State);
    }

    [Fact]
    public async Task Ein_stilles_Postfach_wird_gemeldet_ein_ausgeschaltetes_nicht()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var box = await CreateMailboxAsync(spa.Spa, "Empfang");
        var last = DateTimeOffset.UtcNow.AddDays(-10);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.Spa.TenantId);
            var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
            db.InboundMails.AddRange(Enumerable.Range(0, 5).Select(day => new InboundMail
            {
                MessageId = $"<{Guid.NewGuid():N}@still.example>",
                MailboxId = box.Id,
                From = spa.Guest,
                To = box.Address,
                Subject = "Termin",
                Body = "",
                ReceivedAt = last.AddDays(-day),
                Status = InboundMailStatus.Ignored,
            }));
            await db.SaveChangesAsync(Ct);
        }

        Assert.Equal(MailboxState.Quiet, (await spa.Spa.MailboxAsync(Ct)).State);
        var alert = Assert.Single(await spa.Spa.GetAsync<List<MailboxAlertDto>>($"{Mailboxes}/alerts", Ct));
        var day = TimeZoneInfo.ConvertTime(last, TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna"));
        Assert.Equal((false, $"Postfach „Empfang“: seit {day.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)} keine Mail mehr."),
            (alert.IsError, alert.Text));

        var off = await spa.Spa.PutAsync<SpaMailboxDto>($"{Mailboxes}/{box.Id}/enabled", new MailboxEnabledInput(false), Ct);
        Assert.Equal(MailboxState.Off, off.State);
        Assert.Empty(await spa.Spa.GetAsync<List<MailboxAlertDto>>($"{Mailboxes}/alerts", Ct));
    }

    [Fact]
    public async Task Die_Zahlen_von_heute_gelten_je_Postfach_ab_Mitternacht_und_der_Posteingang_filtert_danach()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var first = await CreateMailboxAsync(spa.Spa, "A");
        var second = await CreateMailboxAsync(spa.Spa, "B");
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
        var day = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).Date;
        var midnight = new DateTimeOffset(day, zone.GetUtcOffset(day)).ToUniversalTime();
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.Spa.TenantId);
            var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
            void Add(Guid box, DateTimeOffset at, InboundMailStatus status, ReplyStatus reply = ReplyStatus.None) => db.InboundMails.Add(new InboundMail
            {
                MessageId = $"<{Guid.NewGuid():N}@zaehler.example>",
                MailboxId = box,
                From = spa.Guest,
                To = "a@spa.example",
                Subject = "Termin",
                Body = "",
                ReceivedAt = at,
                Status = status,
                ReplyStatus = reply,
            });
            Add(first.Id, midnight, InboundMailStatus.Booked);
            Add(first.Id, midnight.AddSeconds(1), InboundMailStatus.NeedsReview);
            Add(first.Id, midnight.AddSeconds(2), InboundMailStatus.Booked, ReplyStatus.Draft);
            Add(first.Id, midnight.AddSeconds(3), InboundMailStatus.AwaitingAi);
            Add(first.Id, midnight.AddSeconds(-1), InboundMailStatus.NeedsReview);
            Add(second.Id, midnight.AddSeconds(2), InboundMailStatus.Ignored, ReplyStatus.Draft);
            await db.SaveChangesAsync(Ct);
        }

        var boxes = await spa.Spa.MailboxesAsync(Ct);
        Assert.Equal([new MailboxTodayDto(4, 2, 3), new MailboxTodayDto(1, 0, 0)], boxes.Select(b => b.Today));
        Assert.Single(await spa.Spa.GetAsync<List<InboundMailSummary>>($"/api/inbox?mailboxId={second.Id}", Ct));
    }

    [Fact]
    public async Task Pausieren_darf_nur_wer_das_Spa_verwaltet_und_nur_das_eigene_Postfach()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var other = await MailSpa.CreateAsync(fixture, Ct);
        var box = await CreateMailboxAsync(spa.Spa, "Termine");
        var route = $"{Mailboxes}/{box.Id}/enabled";
        var off = new MailboxEnabledInput(false);

        using var therapist = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [spa.Location.Id], spa.Employee.Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await therapist.PutAsJsonAsync(route, off, TestSpa.Json, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Spa.Client.PutAsJsonAsync(route, off, TestSpa.Json, Ct)).StatusCode);
        Assert.True((await spa.Spa.MailboxAsync(Ct)).Enabled);
    }

    [Fact]
    public async Task Die_Anbieterliste_beginnt_mit_dem_eigenen_Server()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);

        var providers = await spa.Spa.GetAsync<List<MailProviderDto>>("/api/intake/mail-providers", Ct);

        Assert.Equal(("Eigener Server", null), (providers[0].Name, providers[0].ImapHost));
    }
}
