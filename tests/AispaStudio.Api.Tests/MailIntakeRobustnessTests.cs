using System.Text;
using AispaStudio.Api.Data;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.MailIntake.Mailboxes;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MimeKit;

namespace AispaStudio.Api.Tests;

/// <summary>Störfälle im Posteingang: Abbruch beim Speichern, Mail ohne Message-Id, eine Mail, die sich nicht speichern lässt.</summary>
public sealed class MailIntakeRobustnessTests(MailIntakeTests.OwnApi fixture) : IClassFixture<MailIntakeTests.OwnApi>
{
    private static readonly DateTimeOffset Received = TestSpa.At(8, 0, TestSpa.Monday.AddDays(-4));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Gespeicherte_aber_nicht_eingereihte_Mail_wird_beim_naechsten_Abruf_verarbeitet()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var messageId = $"<{Guid.NewGuid():N}@gast.example>";
        var stuck = new InboundMail
        {
            MessageId = messageId,
            From = "gast@example.at",
            To = "termine@aispa.test",
            Subject = "Terminanfrage",
            Body = "Hallo, ich hätte gerne einen Termin.",
            ReceivedAt = Received,
        };
        // Stand nach einem Abbruch zwischen Speichern und Einreihen: Zeile vorhanden, kein Auftrag in der Queue.
        await InDatabaseAsync(spa, async db =>
        {
            db.InboundMails.Add(stuck);
            return await db.SaveChangesAsync(Ct);
        });

        Assert.Equal(stuck.Id, await DeliverAsync(spa, messageId, stuck.Body));
        // Die Queue läuft nacheinander: Ist die Wächter-Mail verarbeitet, wäre auch ein früherer Auftrag durch.
        var guard = await DeliverAsync(spa, $"<{Guid.NewGuid():N}@gast.example>", "Hallo, noch eine Frage.");
        var until = DateTime.UtcNow.AddSeconds(30);
        while (await StatusAsync(spa, guard) == InboundMailStatus.Received)
        {
            Assert.True(DateTime.UtcNow < until, "Die Wächter-Mail wurde nicht verarbeitet.");
            await Task.Delay(100, Ct);
        }

        Assert.NotEqual(InboundMailStatus.Received, await StatusAsync(spa, stuck.Id));
    }

    [Fact]
    public void Mail_ohne_Message_Id_bekommt_bei_jedem_Abruf_dieselbe_Kennung()
    {
        const string Raw = "From: gast@example.at\r\nTo: termine@aispa.test\r\nSubject: Termin\r\nDate: Thu, 25 Feb 2027 08:00:00 +0100\r\n\r\nHallo.\r\n";

        var first = Parse(Raw);
        var second = Parse(Raw);

        Assert.Equal(first.MessageId, second.MessageId);
    }

    [Fact]
    public async Task Eine_nicht_speicherbare_Mail_haelt_die_folgenden_nicht_auf()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var address = $"termine-{Guid.NewGuid():N}@spa.example";
        _ = await spa.SaveMailboxAsync(new SpaMailboxInput(MailboxKind.Imap, address, true,
            "imap.spa.example", 993, MailboxSecurity.SslOnConnect, address, null, null, null, null, "geheim-123"), Ct);
        // „=00“ ergibt ein NUL-Zeichen im Text; PostgreSQL nimmt es in Textspalten nicht an.
        var parsed = Parse($"Message-Id: <{Guid.NewGuid():N}@gast.example>\r\nFrom: gast@example.at\r\nTo: {address}\r\nSubject: Defekt\r\n"
            + "Content-Type: text/plain; charset=utf-8\r\nContent-Transfer-Encoding: quoted-printable\r\n\r\nHallo=00Welt\r\n");
        Assert.DoesNotContain('\0', parsed.Body);
        // Kommt das Zeichen auf einem anderen Weg bis zum Speichern, lässt sich diese Mail nie speichern.
        var broken = parsed with { Body = "Hallo\0Welt" };
        var inbox = fixture.SpaMailboxes.Inbox(address);
        inbox.Deliver(broken);
        foreach (var (subject, minutes) in new[] { ("Zweite", 1), ("Dritte", 2) })
        {
            inbox.Deliver(new IncomingMail($"<{Guid.NewGuid():N}@gast.example>", "gast@example.at", null, address, subject, "Hallo.",
                broken.ReceivedAt.AddMinutes(minutes), true));
        }

        var poller = fixture.Factory.Services.GetRequiredService<MailboxPoller>();
        await poller.PollSpaMailboxesAsync(Ct);
        await poller.PollSpaMailboxesAsync(Ct);

        var stored = await InDatabaseAsync(spa, db => db.InboundMails.Where(m => m.To == address).OrderBy(m => m.ReceivedAt)
            .Select(m => m.Subject).ToListAsync(Ct));
        var error = (await spa.MailboxAsync(Ct)).LastError;
        Assert.True(stored.Contains("Zweite") && stored.Contains("Dritte"),
            $"Nach zwei Abrufen gespeichert: [{string.Join(", ", stored)}]; Fehler am Postfach: {error}");
        Assert.Empty(await inbox.FetchNewAsync(Ct));
    }

    [Fact]
    public async Task Liegen_gebliebene_Mail_wird_nach_zwei_Minuten_nachgeholt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var withoutIntake = await TestSpa.CreateAsync(fixture, Ct);
        await InDatabaseAsync(withoutIntake, db => db.Tenants.Where(t => t.Id == withoutIntake.TenantId)
            .ExecuteUpdateAsync(u => u.SetProperty(t => t.Plan, SubscriptionPlan.Start), Ct));
        var now = Received.AddHours(1);
        var old = await StoreAsync(spa, now.AddMinutes(-3));
        var fresh = await StoreAsync(spa, now.AddMinutes(-1));
        var excluded = await StoreAsync(withoutIntake, now.AddMinutes(-3));
        var recovery = new StuckMailRecovery(fixture.Factory.Services.GetRequiredService<IServiceScopeFactory>(), new FixedTime(now),
            NullLogger<StuckMailRecovery>.Instance);

        await recovery.RunAsync(Ct);

        await WaitUntilProcessedAsync(spa, old);
        // Die Queue läuft nacheinander: Nach der Wächter-Mail wären auch zu früh eingereihte Aufträge durch.
        await WaitUntilProcessedAsync(spa, await DeliverAsync(spa, $"<{Guid.NewGuid():N}@gast.example>", "Hallo, noch eine Frage."));
        Assert.Equal(InboundMailStatus.Received, await StatusAsync(spa, fresh));
        Assert.Equal(InboundMailStatus.Received, await StatusAsync(withoutIntake, excluded));
    }

    // Rot, wenn jeder Durchlauf dieselbe Mail wieder einreiht oder eine nachgeholte Mail nie wieder an die Reihe kommt.
    [Fact]
    public async Task Nachgeholte_Mail_wird_fruehestens_nach_zehn_Minuten_erneut_eingereiht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var now = Received.AddHours(1);
        var mail = await StoreAsync(spa, now.AddMinutes(-3));
        var time = new FixedTime(now);
        var recovery = new StuckMailRecovery(fixture.Factory.Services.GetRequiredService<IServiceScopeFactory>(), time,
            NullLogger<StuckMailRecovery>.Instance);
        await recovery.RunAsync(Ct);
        await WaitUntilProcessedAsync(spa, mail);
        await InDatabaseAsync(spa, db => db.InboundMails.Where(m => m.Id == mail)
            .ExecuteUpdateAsync(u => u.SetProperty(m => m.Status, InboundMailStatus.Received), Ct));

        time.Now = now.AddMinutes(9);
        await recovery.RunAsync(Ct);

        // Die Queue läuft nacheinander: Nach der Wächter-Mail wäre auch ein zu früh eingereihter Auftrag durch.
        await WaitUntilProcessedAsync(spa, await DeliverAsync(spa, $"<{Guid.NewGuid():N}@gast.example>", "Hallo, noch eine Frage."));
        Assert.Equal(InboundMailStatus.Received, await StatusAsync(spa, mail));

        time.Now = now.AddMinutes(10);
        await recovery.RunAsync(Ct);
        await WaitUntilProcessedAsync(spa, mail);
    }

    // Rot, wenn „liegen geblieben“ wieder am Maildatum hängt: Nach einem Ausfall wäre jede nachgeholte Mail sofort doppelt eingereiht.
    [Fact]
    public async Task Eine_alt_abgeholte_Mail_gilt_nicht_sofort_als_liegen_geblieben()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var now = DateTimeOffset.UtcNow;
        var mail = (await spa.PostAsync<Delivered>("/api/inbox/dev/mails", new
        {
            from = "gast@example.at",
            subject = "Terminanfrage",
            body = "Hallo.",
            messageId = $"<{Guid.NewGuid():N}@gast.example>",
            receivedAt = now.AddMinutes(-30),
        }, Ct)).Id;
        await WaitUntilProcessedAsync(spa, mail);
        await InDatabaseAsync(spa, db => db.InboundMails.Where(m => m.Id == mail)
            .ExecuteUpdateAsync(u => u.SetProperty(m => m.Status, InboundMailStatus.Received), Ct));
        var recovery = new StuckMailRecovery(fixture.Factory.Services.GetRequiredService<IServiceScopeFactory>(), new FixedTime(now.AddMinutes(1)),
            NullLogger<StuckMailRecovery>.Instance);

        await recovery.RunAsync(Ct);

        // Die Queue läuft nacheinander: Nach der Wächter-Mail wäre auch ein zu früh eingereihter Auftrag durch.
        await WaitUntilProcessedAsync(spa, await DeliverAsync(spa, $"<{Guid.NewGuid():N}@gast.example>", "Hallo, noch eine Frage."));
        Assert.Equal(InboundMailStatus.Received, await StatusAsync(spa, mail));
    }

    // Rot, wenn zwei Bearbeiter dieselbe Mail gleichzeitig verarbeiten: Vermerk „schon eingetragen“, zweiter Termin, zweite Eingangsbestätigung.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Dieselbe_Mail_verarbeitet_nur_einer(bool treatwell)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var from = treatwell ? "noreply@treatwell.at" : $"{Guid.NewGuid():N}@gast.example";
        var mail = new InboundMail
        {
            MessageId = $"<{Guid.NewGuid():N}@gast.example>",
            From = from,
            To = "termine@aispa.test",
            Subject = treatwell ? "Neue Buchung über Treatwell" : "Terminanfrage",
            Body = treatwell
                ? $"Sie haben eine neue Buchung über Treatwell erhalten.\n\nBuchungsnummer: TW-DOPPELT\nSalon: {spa.Location.Name}\n"
                    + $"Leistung: {spa.MassageTreatment.Name}\nDatum: Montag, 1. März 2027\nUhrzeit: 10:00 Uhr\nKunde: Paula Doppelt"
                : "Hallo, ich hätte gerne einen Termin.",
            ReceivedAt = DateTimeOffset.UtcNow,
            SenderVerified = true,
        };
        await InDatabaseAsync(spa, async db =>
        {
            db.InboundMails.Add(mail);
            return await db.SaveChangesAsync(Ct);
        });
        var scopes = fixture.Factory.Services.GetRequiredService<IServiceScopeFactory>();

        await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Task.Run(() => MailIntakeHandler.Handle(new InboundMailReceived(mail.Id), scopes, Ct), Ct)));

        var stored = await InDatabaseAsync(spa, db => db.InboundMails.AsNoTracking().SingleAsync(m => m.Id == mail.Id, Ct));
        var appointments = await InDatabaseAsync(spa, db => db.Appointments.CountAsync(Ct));
        // Die Eingangsbestätigung läuft über die Queue: auf die erste warten, dann kurz auf eine zweite.
        var until = DateTime.UtcNow.AddSeconds(treatwell ? 0 : 15);
        while (fixture.Mailbox.To(from).Count == 0 && DateTime.UtcNow < until)
        {
            await Task.Delay(100, Ct);
        }

        await Task.Delay(1000, Ct);
        var answers = fixture.Mailbox.To(from).Count;
        var seen = $"Status {stored.Status}, Termine {appointments}, Antworten an den Gast {answers}: {stored.Note}";
        if (treatwell)
        {
            Assert.True(stored.Status == InboundMailStatus.Booked && appointments == 1, seen);
        }
        else
        {
            Assert.True(answers == 1, seen);
        }
    }

    // Rot, wenn eine Übernahme nicht beachtet wird oder nie verfällt und die Mail an einem hängenden Bearbeiter kleben bleibt.
    [Fact]
    public async Task Eine_uebernommene_Mail_ist_erst_nach_Ablauf_der_Frist_wieder_frei()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var mail = await StoreAsync(spa, DateTimeOffset.UtcNow);
        var scopes = fixture.Factory.Services.GetRequiredService<IServiceScopeFactory>();
        async Task<InboundMailStatus> ProcessClaimedUntilAsync(DateTimeOffset until)
        {
            await InDatabaseAsync(spa, db => db.InboundMails.Where(m => m.Id == mail)
                .ExecuteUpdateAsync(u => u.SetProperty(m => m.ClaimedUntil, until), Ct));
            await MailIntakeHandler.Handle(new InboundMailReceived(mail), scopes, Ct);
            return await StatusAsync(spa, mail);
        }

        // Der Auftrag wartet an Ort und Stelle, bis die Übernahme abgelaufen ist, statt die Mail zu verwerfen (Reihenfolge Buchung vor Storno).
        Assert.NotEqual(InboundMailStatus.Received, await ProcessClaimedUntilAsync(DateTimeOffset.UtcNow.AddSeconds(3)));
        await InDatabaseAsync(spa, db => db.InboundMails.Where(m => m.Id == mail)
            .ExecuteUpdateAsync(u => u.SetProperty(m => m.Status, InboundMailStatus.Received), Ct));
        Assert.NotEqual(InboundMailStatus.Received, await ProcessClaimedUntilAsync(DateTimeOffset.UtcNow.AddSeconds(-1)));
    }

    // Neustart, während die Buchung verarbeitet wurde: Das Storno darf die noch übernommene Buchung nicht überholen.
    [Fact]
    public async Task Storno_ueberholt_eine_noch_uebernommene_Buchung_nicht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        InboundMail New(string subject, string lead, int minute) => new()
        {
            MessageId = $"<{Guid.NewGuid():N}@gast.example>",
            From = "noreply@treatwell.at",
            To = "termine@aispa.test",
            Subject = subject,
            Body = $"{lead}\n\nBuchungsnummer: TW-REIHE\nSalon: {spa.Location.Name}\nLeistung: {spa.MassageTreatment.Name}\nDatum: Montag, 1. März 2027\nUhrzeit: 10:00 Uhr\nKunde: Paula Reihe",
            ReceivedAt = DateTimeOffset.UtcNow.AddSeconds(minute),
            SenderVerified = true,
        };
        var booking = New("Neue Buchung über Treatwell", "Sie haben eine neue Buchung über Treatwell erhalten.", 0);
        var cancellation = New("Stornierung einer Buchung über Treatwell", "Die folgende Buchung wurde storniert.", 1);
        booking.ClaimedUntil = DateTimeOffset.UtcNow.AddSeconds(3);
        await InDatabaseAsync(spa, async db =>
        {
            db.InboundMails.AddRange(booking, cancellation);
            return await db.SaveChangesAsync(Ct);
        });
        var scopes = fixture.Factory.Services.GetRequiredService<IServiceScopeFactory>();

        await MailIntakeHandler.Handle(new InboundMailReceived(booking.Id), scopes, Ct);
        await MailIntakeHandler.Handle(new InboundMailReceived(cancellation.Id), scopes, Ct);

        var appointments = await InDatabaseAsync(spa, db => db.Appointments.AsNoTracking().Select(a => a.Status).ToListAsync(Ct));
        Assert.Equal([AppointmentStatus.Cancelled], appointments);
    }

    // Ohne geplanten Auftrag (Absturz vor dem Einplanen, Fehlerablage) bliebe die Mail für immer auf „Wartet auf KI“.
    [Fact]
    public async Task Wartet_auf_KI_ohne_geplanten_Auftrag_wird_nachgeholt_und_laesst_sich_wiederholen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var mail = await StoreAsync(spa, DateTimeOffset.UtcNow.AddHours(-3));
        await InDatabaseAsync(spa, db => db.InboundMails.Where(m => m.Id == mail)
            .ExecuteUpdateAsync(u => u.SetProperty(m => m.Status, InboundMailStatus.AwaitingAi)
                .SetProperty(m => m.ProcessedAt, DateTimeOffset.UtcNow.AddHours(-3))
                .SetProperty(m => m.QueuedAt, DateTimeOffset.UtcNow.AddHours(-3)), Ct));

        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var left = await scope.ServiceProvider.GetRequiredService<IStuckMailQuery>().LeftBehindAsync(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, 10000, Ct);
            Assert.Contains(left, m => m.MailId == mail);
        }

        using var response = await spa.Client.PostAsync(new Uri($"/api/inbox/{mail}/retry", UriKind.Relative), null, Ct);
        Assert.Equal(global::System.Net.HttpStatusCode.Accepted, response.StatusCode);
    }

    // Zwei Ketten geplanter Versuche (Nachholen oder „Wiederholen“ neben einem noch lebenden) müssen zu einer werden.
    [Fact]
    public async Task Geplanter_Versuch_kurz_nach_dem_letzten_entfaellt_Wiederholen_von_Hand_nicht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var mail = await StoreAsync(spa, DateTimeOffset.UtcNow);
        // „Eben versucht“: ein Zeitpunkt knapp in der Zukunft hält den Test unabhängig von seiner Laufzeit.
        await InDatabaseAsync(spa, db => db.InboundMails.Where(m => m.Id == mail)
            .ExecuteUpdateAsync(u => u.SetProperty(m => m.Status, InboundMailStatus.AwaitingAi)
                .SetProperty(m => m.ProcessedAt, DateTimeOffset.UtcNow.AddMinutes(1)), Ct));

        await MailIntakeHandler.Handle(new AiRetryRequested(mail), fixture.Factory.Services.GetRequiredService<IServiceScopeFactory>(), Ct);
        Assert.Equal(InboundMailStatus.AwaitingAi, await StatusAsync(spa, mail));

        using var response = await spa.Client.PostAsync(new Uri($"/api/inbox/{mail}/retry", UriKind.Relative), null, Ct);
        Assert.Equal(global::System.Net.HttpStatusCode.Accepted, response.StatusCode);
        await WaitUntilProcessedAsync(spa, mail);
    }

    [Fact]
    public async Task Mail_mit_ueberlanger_Message_Id_wird_nur_einmal_gespeichert()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var messageId = $"<{Guid.NewGuid():N}{new string('a', 600)}@gast.example>";

        var first = await DeliverAsync(spa, messageId, "Hallo.");
        var second = await DeliverAsync(spa, messageId, "Hallo.");

        Assert.Equal(first, second);
    }

    private async Task<Guid> StoreAsync(TestSpa spa, DateTimeOffset receivedAt)
    {
        var mail = new InboundMail
        {
            MessageId = $"<{Guid.NewGuid():N}@gast.example>",
            From = "gast@example.at",
            To = "termine@aispa.test",
            Subject = "Terminanfrage",
            Body = "Hallo, ich hätte gerne einen Termin.",
            ReceivedAt = receivedAt,
        };
        await InDatabaseAsync(spa, async db =>
        {
            db.InboundMails.Add(mail);
            return await db.SaveChangesAsync(Ct);
        });
        return mail.Id;
    }

    private async Task WaitUntilProcessedAsync(TestSpa spa, Guid mailId)
    {
        var until = DateTime.UtcNow.AddSeconds(30);
        while (await StatusAsync(spa, mailId) == InboundMailStatus.Received)
        {
            Assert.True(DateTime.UtcNow < until, "Die Mail wurde nicht verarbeitet.");
            await Task.Delay(100, Ct);
        }
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static IncomingMail Parse(string raw)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(raw));
        using var message = MimeMessage.Load(stream, Ct);
        return MimeMail.ToIncoming(message, Received, []);
    }

    private static async Task<Guid> DeliverAsync(TestSpa spa, string messageId, string body) =>
        (await spa.PostAsync<Delivered>("/api/inbox/dev/mails",
            new { from = "gast@example.at", subject = "Terminanfrage", body, messageId, receivedAt = Received }, Ct)).Id;

    private Task<InboundMailStatus> StatusAsync(TestSpa spa, Guid mailId) =>
        InDatabaseAsync(spa, db => db.InboundMails.Where(m => m.Id == mailId).Select(m => m.Status).SingleAsync(Ct));

    private async Task<T> InDatabaseAsync<T>(TestSpa spa, Func<AispaDbContext, Task<T>> work)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        return await work(scope.ServiceProvider.GetRequiredService<AispaDbContext>());
    }

    private sealed record Delivered(Guid Id);
}
