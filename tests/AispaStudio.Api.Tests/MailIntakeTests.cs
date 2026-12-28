using System.Globalization;
using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.Mail;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.MailIntake.Assistant;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Options;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Terminannahme per Mail mit der regelbasierten KI (ohne API-Schlüssel) und dem Test-Postfach.
/// Jeder Test hat einen eigenen Standort, eine eigene Behandlung und einen eigenen Gast mit eindeutigen Namen,
/// damit die Erkennung nicht auf Daten anderer Tests in derselben Datenbank trifft.
/// </summary>
public sealed partial class MailIntakeTests(MailIntakeTests.OwnApi fixture) : IClassFixture<MailIntakeTests.OwnApi>
{
    /// <summary>
    /// Eigene API mit eigener Datenbank und damit eigenem Wolverine-Speicher. Geplante Aufträge wie <see cref="AiRetryRequested"/> liegen
    /// sonst in der gemeinsamen Datenbank, und ein paralleler Test-Host mit fester Uhr im März 2027 führte sie aus: Er fand die Wartezeit
    /// über <see cref="MailIntakeOptions.AiGiveUpHours"/> und gab die Nachricht an die Rezeption (CI-Gruppe 1, 18.12.2026).
    /// </summary>
    public sealed class OwnApi : ApiFixture;

    /// <summary>Ein Donnerstag vor dem Testmontag; Mails kommen „heute“ an.</summary>
    private static readonly DateTimeOffset Received = TestSpa.At(8, 0, TestSpa.Monday.AddDays(-4));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Freier_Wunschtermin_wird_vorgeschlagen_und_erst_von_der_Rezeption_eingetragen()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);

        var received = await spa.ReceiveAsync(spa.Guest, "Terminanfrage",
            $"Hallo,\nich hätte gerne eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr in {spa.Location.Name}.\n\nLiebe Grüße\nEva Sommer", Ct);

        Assert.Equal(InboundMailStatus.Proposed, received.Status);
        Assert.Null(received.AppointmentId);
        Assert.Equal(InboundMailKind.BookingRequest, received.Kind);
        Assert.Equal("de", received.Language);

        var accepted = await spa.AcceptAsync(received, TestSpa.At(10), Ct);
        var mail = await spa.WaitAsync(accepted.Id, m => m.ReplyBody!.Contains("eingetragen", StringComparison.Ordinal), Ct);

        Assert.Equal(InboundMailStatus.Booked, mail.Status);
        var appointment = await spa.Spa.GetAsync<AppointmentDto>($"/api/appointments/{mail.AppointmentId}", Ct);
        Assert.Equal(TestSpa.At(10), appointment.Start);
        Assert.Equal(spa.Treatment.Id, appointment.TreatmentId);
        Assert.Equal("Eva Sommer", appointment.CustomerName);
        var customer = await spa.Spa.GetAsync<CustomerDto>($"/api/customers/{appointment.CustomerId}", Ct);
        Assert.Equal(spa.Guest, customer.Email);

        Assert.Equal(ReplyStatus.Draft, mail.ReplyStatus);
        Assert.Equal(spa.Guest, mail.ReplyTo);
        Assert.Equal("Re: Terminanfrage", mail.ReplySubject);
        Assert.Contains("eingetragen", mail.ReplyBody, StringComparison.Ordinal);
        Assert.Contains("10:00", mail.ReplyBody, StringComparison.Ordinal);
        Assert.Contains("KI-Assistent", mail.AiDisclosure, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Die_KI_liest_die_Nachricht_und_bestimmt_Art_und_Sprache()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var marker = $"Marke-{Guid.NewGuid():N}";
        // Nach den festen Regeln wäre das ein deutscher Terminwunsch.
        FakeAiJson.JsonAnswers[(marker, AiUsageTask.BookingRequest)] =
            """{"intent":"Question","language":"it","firstName":"","lastName":"","salutation":"None","titlesBefore":"","phone":"","treatment":0,"location":0,"employee":0,"wishes":[],"summary":"Frage"}""";

        var mail = await spa.ReceiveAsync(spa.Guest, "Terminanfrage", $"Hallo, ich hätte gerne einen Termin. {marker}", Ct);

        Assert.Equal(InboundMailKind.Question, mail.Kind);
        Assert.Equal("it", mail.Language);
    }

    [Fact]
    public async Task Spam_wird_ohne_Antwort_aussortiert_und_laesst_sich_zurueckholen()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var marker = $"Marke-{Guid.NewGuid():N}";
        FakeAiJson.JsonAnswers[(marker, AiUsageTask.BookingRequest)] =
            """{"screening":"Advertising","intent":"BookingRequest","language":"de","treatment":0,"location":0,"employee":0,"wishes":[],"summary":"Werbung"}""";

        var sorted = await spa.ReceiveAsync(spa.Guest, "Terminanfrage",
            $"Ich hätte gerne eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr in {spa.Location.Name}. {marker}", Ct);

        Assert.Equal(InboundMailStatus.SortedOut, sorted.Status);
        Assert.Equal(InboundMailKind.Advertising, sorted.Kind);
        Assert.Equal(ReplyStatus.None, sorted.ReplyStatus);

        // Zurückgeholt wird die Nachricht verarbeitet, auch wenn die KI sie noch immer für Werbung hält.
        using var restore = await spa.Spa.Client.PostAsync($"/api/inbox/{sorted.Id}/restore", null, Ct);
        Assert.Equal(HttpStatusCode.Accepted, restore.StatusCode);
        var restored = await spa.WaitAsync(sorted.Id, m => m.Status is not (InboundMailStatus.Received or InboundMailStatus.SortedOut), Ct);

        Assert.Equal(InboundMailKind.BookingRequest, restored.Kind);
    }

    [Fact]
    public async Task Vom_Anbieter_als_Spam_markiert_wird_ohne_KI_aussortiert_und_beim_Zurueckholen_verarbeitet()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        Guid id;
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.Spa.TenantId);
            id = await scope.ServiceProvider.GetRequiredService<MailIngestion>().IngestAsync(new IncomingMail(
                $"<{Guid.NewGuid():N}@test.aispa>", spa.Guest, null, "termine@aispa.test", "Terminanfrage",
                $"Ich hätte gerne eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr in {spa.Location.Name}.",
                Received, SenderVerified: true, SpamFlagged: true), Ct);
        }

        var sorted = await spa.WaitAsync(id, m => m.Status != InboundMailStatus.Received, Ct);

        Assert.Equal((InboundMailStatus.SortedOut, InboundMailKind.Spam, ReplyStatus.None), (sorted.Status, sorted.Kind, sorted.ReplyStatus));
        Assert.Equal("Vom Postfach-Anbieter als Spam markiert. Die Mail wurde nicht bearbeitet.", sorted.Note);
        Assert.Null(sorted.Summary);
        using var restore = await spa.Spa.Client.PostAsync($"/api/inbox/{id}/restore", null, Ct);
        Assert.Equal(HttpStatusCode.Accepted, restore.StatusCode);
        var restored = await spa.WaitAsync(id, m => m.Status is not (InboundMailStatus.Received or InboundMailStatus.SortedOut), Ct);
        Assert.Equal(InboundMailKind.BookingRequest, restored.Kind);
    }

    [Fact]
    public async Task Ist_die_KI_nicht_erreichbar_wartet_die_Nachricht_und_Unlesbares_geht_an_die_Rezeption()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var down = $"Marke-{Guid.NewGuid():N}";
        var garbled = $"Marke-{Guid.NewGuid():N}";
        FakeAiJson.Outages[down] = 3;
        FakeAiJson.JsonAnswers[(garbled, AiUsageTask.BookingRequest)] = "kein JSON";
        string Wish(string marker) => $"Ich hätte gerne eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr in {spa.Location.Name}. {marker}";

        var unreadable = await spa.ReceiveAsync(spa.Guest, "Anfrage", Wish(garbled), Ct);
        var waiting = await spa.ReceiveAsync(spa.Guest, "Terminanfrage", Wish(down), Ct);

        Assert.Equal(InboundMailStatus.NeedsReview, unreadable.Status);
        Assert.Equal(InboundMailStatus.AwaitingAi, waiting.Status);
        var later = await spa.WaitAsync(waiting.Id, m => m.Status == InboundMailStatus.Proposed, Ct);
        Assert.Null(later.Note);
    }

    [Fact]
    public async Task Die_Eingangsbestaetigung_geht_auch_nach_einem_Ausfall_nur_einmal_und_nie_an_automatische_Mails()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var down = $"Marke-{Guid.NewGuid():N}";
        FakeAiJson.Outages[down] = 2;
        var machine = $"liste-{Guid.NewGuid():N}@example.at";
        var sentinel = $"gast-{Guid.NewGuid():N}@example.at";
        string Wish(string marker = "") => $"Ich hätte gerne eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr in {spa.Location.Name}. {marker}";

        var first = await spa.ReceiveAsync(spa.Guest, "Anfrage", Wish(down), Ct);
        await spa.WaitAsync(first.Id, m => m.Status == InboundMailStatus.Proposed, Ct);
        await spa.ReceiveAsync(spa.Guest, "Noch eine Anfrage", Wish(), Ct);
        await spa.ReceiveAsync(machine, "Anfrage", Wish(), Ct, automated: true);
        // Nach dem Wächter sind auch die früheren Versandaufträge durch.
        await spa.ReceiveAsync(sentinel, "Anfrage", Wish(), Ct);
        await fixture.Mailbox.WaitForAsync(sentinel, _ => fixture.Mailbox.To(sentinel).Count == 1, Ct);

        var acknowledgement = Assert.Single(fixture.Mailbox.To(spa.Guest));
        Assert.True(acknowledgement.AutoReply);
        Assert.Empty(fixture.Mailbox.To(machine));
    }

    // Rot, wenn eine Bestätigung ohne Versandweg als gesendet gilt und 24 Stunden lang jede weitere sperrt.
    [Fact]
    public async Task Ohne_Versandweg_wird_ausserhalb_der_Entwicklung_keine_Eingangsbestaetigung_gemerkt()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.Spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var mail = new InboundMail
        {
            MessageId = $"m-{Guid.NewGuid():N}",
            From = spa.Guest,
            To = "spa@example.at",
            Subject = "Terminanfrage",
            Body = $"Ich hätte gerne eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr in {spa.Location.Name}.",
            ReceivedAt = DateTimeOffset.UtcNow,
            SenderVerified = true,
        };
        db.InboundMails.Add(mail);
        await db.SaveChangesAsync(Ct);
        var production = new HostingEnvironment { EnvironmentName = Environments.Production };
        var mails = ActivatorUtilities.CreateInstance<SpaMailSender>(scope.ServiceProvider,
            ActivatorUtilities.CreateInstance<LoggingMailSender>(scope.ServiceProvider, production));

        await ActivatorUtilities.CreateInstance<MailIntakeProcessor>(scope.ServiceProvider, mails, production).ProcessAsync(mail.Id, Ct);

        Assert.Equal((InboundMailStatus.Proposed, null), (mail.Status, mail.AcknowledgedAt));
    }

    [Fact]
    public async Task Eingangsbestaetigung_und_Antwortentwurf_nennen_den_Namen_des_Spas()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var spaName = (await spa.Spa.GetAsync<CurrentUser>("/api/auth/me", Ct)).Access!.TenantName;

        var mail = await spa.ReceiveAsync(spa.Guest, "Anfrage", $"Ich hätte gerne eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr in {spa.Location.Name}.", Ct);
        await fixture.Mailbox.WaitForAsync(spa.Guest, _ => fixture.Mailbox.To(spa.Guest).Count == 1, Ct);

        Assert.Contains(spaName, Assert.Single(fixture.Mailbox.To(spa.Guest)).Text, StringComparison.Ordinal);
        Assert.Contains(spaName, mail.ReplyBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ein_Wunsch_fuer_morgen_steht_bei_den_dringenden_Hinweisen()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var marker = $"Marke-{Guid.NewGuid():N}";
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
        var tomorrow = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime).AddDays(1);
        FakeAiJson.JsonAnswers[(marker, AiUsageTask.BookingRequest)] =
            $$"""{"intent":"BookingRequest","language":"de","treatment":0,"location":0,"employee":0,"wishes":[{"date":"{{tomorrow:yyyy-MM-dd}}","from":"","until":""}],"summary":"Morgen"}""";

        var mail = await spa.ReceiveAsync(spa.Guest, "Termin", $"Morgen? {marker}", Ct);
        var alerts = await spa.Spa.GetAsync<InboxAlerts>("/api/inbox/alerts", Ct);

        var urgent = Assert.Single(alerts.Urgent, u => u.MailId == mail.Id);
        Assert.Equal(tomorrow, urgent.Date);
    }

    [Fact]
    public async Task Die_Wartezeit_auf_die_KI_zaehlt_ab_dem_ersten_Fehlversuch_und_nicht_ab_dem_Eingang()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var marker = $"Marke-{Guid.NewGuid():N}";
        FakeAiJson.Outages[marker] = 1;

        var waiting = await spa.ReceiveAsync(spa.Guest, "Terminanfrage",
            $"Ich hätte gerne eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr in {spa.Location.Name}. {marker}", Ct,
            received: DateTimeOffset.UtcNow.AddHours(-72));

        var later = await spa.WaitAsync(waiting.Id, m => m.Status is InboundMailStatus.Proposed or InboundMailStatus.NeedsReview, Ct);
        Assert.Equal(InboundMailStatus.Proposed, later.Status);
    }

    [Fact]
    public async Task Ein_Fehler_beim_Entwurf_ergibt_den_festen_Text_und_beim_Lesen_ohne_Ausfall_prueft_die_Rezeption()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var marker = $"Marke-{Guid.NewGuid():N}";
        FakeAiJson.JsonAnswers[(marker, AiUsageTask.ReplyDraft)] = "kein JSON";

        var mail = await spa.ReceiveAsync(spa.Guest, "Terminanfrage",
            $"Ich hätte gerne eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr in {spa.Location.Name}. {marker}", Ct);

        Assert.Equal(InboundMailStatus.Proposed, mail.Status);
        Assert.Contains("10:00", mail.ReplyBody, StringComparison.Ordinal);

        var rejected = $"Marke-{Guid.NewGuid():N}";
        FakeAiJson.Failures[rejected] = new HttpRequestException("Schlüssel ungültig.", null, HttpStatusCode.Unauthorized);
        var unread = await spa.ReceiveAsync(spa.Guest, "Anfrage", $"Termin? {rejected}", Ct);
        Assert.Equal(InboundMailStatus.NeedsReview, unread.Status);
    }

    [Fact]
    public async Task Von_selbst_gesendet_wird_ohne_Bestaetigung_und_nur_das_als_automatische_Antwort_gekennzeichnet()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.Spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var mail = new InboundMail
        {
            MessageId = $"m-{Guid.NewGuid():N}",
            From = spa.Guest,
            To = "spa@example.at",
            Subject = "Terminanfrage",
            Body = $"Ich hätte gerne eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr in {spa.Location.Name}.",
            ReceivedAt = DateTimeOffset.UtcNow,
            SenderVerified = true,
        };
        db.InboundMails.Add(mail);
        await db.SaveChangesAsync(Ct);
        // Eigener Prozessor mit eingeschaltetem AutoSend, ohne die Einstellung der anderen Tests zu ändern.
        var processor = ActivatorUtilities.CreateInstance<MailIntakeProcessor>(scope.ServiceProvider,
            Options.Create(new MailIntakeOptions { AutoSend = true }));

        await processor.ProcessAsync(mail.Id, Ct);
        await fixture.Mailbox.WaitForAsync(spa.Guest, _ => fixture.Mailbox.To(spa.Guest).Count > 0, Ct);
        Assert.True(Assert.Single(fixture.Mailbox.To(spa.Guest)).AutoReply);
        await spa.WaitAsync(mail.Id, m => m.ReplyStatus == ReplyStatus.Sent, Ct);

        // Dieselbe Antwort, diesmal von der Rezeption gesendet.
        await db.InboundMails.Where(m => m.Id == mail.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.ReplyStatus, ReplyStatus.Sending), Ct);
        db.ChangeTracker.Clear();
        await processor.SendAsync(mail.Id, Ct);

        Assert.Single(fixture.Mailbox.To(spa.Guest), m => !m.AutoReply);
    }

    [Fact]
    public async Task An_einen_unbestaetigten_Absender_geht_nichts_von_selbst_hinaus()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.Spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var mail = new InboundMail
        {
            MessageId = $"m-{Guid.NewGuid():N}",
            From = spa.Guest,
            To = "spa@example.at",
            Subject = "Terminanfrage",
            Body = $"Ich hätte gerne eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr in {spa.Location.Name}.",
            ReceivedAt = DateTimeOffset.UtcNow,
            SenderVerified = false,
        };
        db.InboundMails.Add(mail);
        await db.SaveChangesAsync(Ct);
        var processor = ActivatorUtilities.CreateInstance<MailIntakeProcessor>(scope.ServiceProvider,
            Options.Create(new MailIntakeOptions { AutoSend = true }));

        await processor.ProcessAsync(mail.Id, Ct);

        Assert.Equal((InboundMailStatus.Proposed, ReplyStatus.Draft), (mail.Status, mail.ReplyStatus));
    }

    // Rot, wenn eine Anfrage für mehrere wie eine Einzelanfrage gebucht oder vorgeschlagen wird.
    [Theory]
    [InlineData(true, "Für mich und meine Freundin je eine")]
    [InlineData(false, "Für mich und meine Freundin je eine")]
    [InlineData(true, "Bitte eine Maniküre und eine")]
    public async Task Anfrage_fuer_mehrere_Personen_oder_Behandlungen_geht_an_die_Rezeption(bool autoBook, string wish)
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.Spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var mail = new InboundMail
        {
            MessageId = $"m-{Guid.NewGuid():N}",
            From = spa.Guest,
            To = "spa@example.at",
            Subject = "Terminanfrage",
            Body = $"{wish} {spa.Treatment.Name} am 01.03.2027 um 10 Uhr in {spa.Location.Name}.",
            ReceivedAt = DateTimeOffset.UtcNow,
            SenderVerified = true,
        };
        db.InboundMails.Add(mail);
        await db.SaveChangesAsync(Ct);
        var processor = ActivatorUtilities.CreateInstance<MailIntakeProcessor>(scope.ServiceProvider,
            Options.Create(new MailIntakeOptions { AutoBook = autoBook, AutoSend = true }));

        await processor.ProcessAsync(mail.Id, Ct);

        Assert.Equal((InboundMailStatus.NeedsReview, null, ReplyStatus.Draft), (mail.Status, mail.AppointmentId, mail.ReplyStatus));
        Assert.Equal(MailIntakeProcessor.SeveralNote, mail.Note);
        Assert.DoesNotContain("eingetragen", mail.ReplyBody, StringComparison.Ordinal);
        Assert.False(await db.Appointments.AnyAsync(Ct));
    }

    [Fact]
    public async Task Zwei_Gaeste_ueber_dasselbe_Formular_bekommen_getrennte_Antworten_und_nichts_geschieht_von_selbst()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var (form, anna, bert) = ($"formular-{spa.Code}@example.at", $"anna-{spa.Code}@example.org", $"bert-{spa.Code}@example.org");
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.Spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var processor = ActivatorUtilities.CreateInstance<MailIntakeProcessor>(scope.ServiceProvider,
            Options.Create(new MailIntakeOptions { AutoBook = true, AutoSend = true }));
        async Task<InboundMail> ProcessAsync(string? replyTo, int hour, string? from = null)
        {
            var mail = new InboundMail
            {
                MessageId = $"m-{Guid.NewGuid():N}",
                From = from ?? form,
                ReplyToAddress = replyTo,
                To = "spa@example.at",
                Subject = "Terminanfrage",
                Body = $"Ich hätte gerne eine {spa.Treatment.Name} am 01.03.2027 um {hour} Uhr in {spa.Location.Name}.",
                ReceivedAt = DateTimeOffset.UtcNow,
                SenderVerified = true,
            };
            db.InboundMails.Add(mail);
            await db.SaveChangesAsync(Ct);
            await processor.ProcessAsync(mail.Id, Ct);
            return mail;
        }

        var first = await ProcessAsync(anna, 10);
        Assert.Equal((InboundMailStatus.Proposed, ReplyStatus.Draft, anna), (first.Status, first.ReplyStatus, first.ReplyTo));
        Assert.Equal((null, null, null), (first.AppointmentId, first.AcknowledgedAt, first.CustomerId));
        await db.InboundMails.Where(m => m.Id == first.Id).ExecuteUpdateAsync(s => s
            .SetProperty(m => m.ReplyStatus, ReplyStatus.Sent).SetProperty(m => m.RepliedAt, DateTimeOffset.UtcNow), Ct);

        var second = await ProcessAsync(bert, 11);

        Assert.Equal((bert, null, null), (second.ReplyTo, second.PreviousMailId, second.CustomerId));
        Assert.Equal(InboundMailStatus.Proposed, (await db.InboundMails.AsNoTracking().SingleAsync(m => m.Id == first.Id, Ct)).Status);
        Assert.Empty(fixture.Mailbox.To(form));

        // Antwortet Anna aus ihrem eigenen Postfach auf den Vorschlag, gehört das zu ihrer Formular-Anfrage.
        var reply = await ProcessAsync(null, 12, from: anna);
        Assert.Equal(first.Id, reply.PreviousMailId);
    }

    [Fact]
    public async Task Eine_fremde_Adresse_im_Formular_ist_nur_ein_Vorschlag_und_die_Formularadresse_zaehlt_nicht()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var (form, foreign) = ($"formular-{spa.Code}@example.at", $"fremd-{spa.Code}@example.org");
        Task<CustomerDto> CustomerAsync(string last, string? email) =>
            spa.Spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Eva", last, email, null, null, null), Ct);
        var owner = await CustomerAsync($"Fremd{spa.Code}", foreign);
        await CustomerAsync($"Formular{spa.Code}", form);
        var other = await CustomerAsync($"Ohne{spa.Code}", null);

        Guid id;
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.Spa.TenantId);
            id = await scope.ServiceProvider.GetRequiredService<MailIngestion>().IngestAsync(new IncomingMail(
                $"m-{Guid.NewGuid():N}", form, "Kontaktformular", "spa@example.at", "Terminanfrage",
                $"Ich hätte gerne eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr in {spa.Location.Name}.",
                DateTimeOffset.UtcNow, SenderVerified: true, ReplyToAddress: foreign), Ct);
        }

        var mail = await spa.WaitAsync(id, m => m.Status != InboundMailStatus.Received, Ct);

        Assert.Equal((InboundMailStatus.NeedsReview, false, null, null), (mail.Status, mail.CustomerConfirmed, mail.CustomerId, mail.AppointmentId));
        Assert.Equal(owner.Id, Assert.Single(mail.CustomerCandidates!).CustomerId);
        Assert.Equal(foreign, mail.ReplyTo);
        Assert.Empty(fixture.Mailbox.To(form));
        Assert.Empty(fixture.Mailbox.To(foreign));

        // Merkt die Rezeption die Adresse, dann die des Gasts und nicht die des Formulars.
        await spa.Spa.PostAsync<InboundMailDto>($"/api/inbox/{mail.Id}/customer/assign", new AssignCustomerInput(other.Id, RememberContact: true), Ct);
        Assert.Equal(foreign, (await spa.Spa.GetAsync<CustomerDto>($"/api/customers/{other.Id}", Ct)).Email);
    }

    [Fact]
    public async Task Fuer_eine_alte_Nachricht_werden_keine_vergangenen_Zeiten_vorgeschlagen()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var wish = DateTime.UtcNow.AddDays(-7);
        wish = wish.DayOfWeek == DayOfWeek.Sunday ? wish.AddDays(-1) : wish;

        var mail = await spa.ReceiveAsync(spa.Guest, "Terminanfrage",
            string.Create(CultureInfo.InvariantCulture, $"Ich hätte gerne eine {spa.Treatment.Name} am {wish:dd.MM.yyyy} um 10 Uhr in {spa.Location.Name}."), Ct,
            received: DateTimeOffset.UtcNow.AddDays(-10));

        Assert.NotEmpty(mail.Proposals);
        Assert.All(mail.Proposals, p => Assert.True(p.Start > DateTimeOffset.UtcNow, $"Vergangene Zeit vorgeschlagen: {p.Start:O}"));
    }

    [Fact]
    public async Task Eine_Absage_fuer_morgen_ist_auch_ohne_zugeordneten_Termin_dringend()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var marker = $"Marke-{Guid.NewGuid():N}";
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
        var tomorrow = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime).AddDays(1);
        FakeAiJson.JsonAnswers[(marker, AiUsageTask.BookingRequest)] =
            $$"""{"intent":"Cancellation","language":"de","treatment":0,"location":0,"employee":0,"wishes":[],"appointmentDate":"{{tomorrow:yyyy-MM-dd}}","summary":"Absage"}""";

        var mail = await spa.ReceiveAsync(spa.Guest, "Absage", $"Ich kann morgen nicht. {marker}", Ct);
        var alerts = await spa.Spa.GetAsync<InboxAlerts>("/api/inbox/alerts", Ct);

        var urgent = Assert.Single(alerts.Urgent, u => u.MailId == mail.Id);
        Assert.Equal(tomorrow, urgent.Date);
    }

    [Fact]
    public async Task Offene_Nachricht_bleibt_im_Posteingang_auch_hinter_ueber_100_erledigten()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var start = DateTimeOffset.UtcNow.AddDays(-30);
        InboundMail Stored(InboundMailStatus status, DateTimeOffset receivedAt) => new()
        {
            MessageId = $"m-{Guid.NewGuid():N}",
            From = "gast@example.at",
            To = "spa@example.at",
            Subject = "Termin",
            Body = "Bitte melden",
            ReceivedAt = receivedAt,
            Status = status,
        };
        var open = new[] { InboundMailStatus.Failed, InboundMailStatus.Proposed, InboundMailStatus.NeedsReview }
            .Select((status, i) => Stored(status, start.AddMinutes(i))).ToList();
        // Älter als die erledigten, aber nicht in deren Deckel: sonst ließe sie sich nicht zurückholen.
        var sortedOut = Stored(InboundMailStatus.SortedOut, start.AddMinutes(10));
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
            db.InboundMails.AddRange(open);
            db.InboundMails.AddRange(Enumerable.Range(0, 101).Select(i => Stored(InboundMailStatus.Booked, start.AddDays(1).AddMinutes(i))));
            db.InboundMails.Add(sortedOut);
            await db.SaveChangesAsync(Ct);
        }

        var all = await spa.GetAsync<List<InboundMailSummary>>("/api/inbox", Ct);
        var review = await spa.GetAsync<List<InboundMailSummary>>("/api/inbox?status=NeedsReview", Ct);
        var booked = await spa.GetAsync<List<InboundMailSummary>>("/api/inbox?status=Booked", Ct);

        Assert.Equal(104, all.Count);
        Assert.Contains(all, m => m.Id == sortedOut.Id);
        Assert.Equal(open.Select(m => m.Id).Reverse(), all.TakeLast(3).Select(m => m.Id));
        Assert.Equal(all.OrderByDescending(m => m.ReceivedAt).Select(m => m.Id), all.Select(m => m.Id));
        Assert.Equal(open[2].Id, Assert.Single(review).Id);
        Assert.Equal(100, booked.Count);
    }

    [Fact]
    public async Task Posteingang_braucht_Buchungsrecht_und_Zugang_zum_Standort_der_Mail()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var mail = await spa.ReceiveAsync(spa.Guest, "Terminanfrage",
            $"Hallo, bitte eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr in {spa.Location.Name}.\nEva Sommer", Ct);
        Assert.Equal(spa.Location.Id, mail.LocationId);

        using var therapist = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [spa.Location.Id], spa.Employee.Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await therapist.GetAsync("/api/inbox", Ct)).StatusCode);

        var other = await spa.Spa.CreateLocationAsync($"Anderswo {spa.Code}", [DayOfWeek.Monday], Ct);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [other.Id]);
        Assert.Equal(HttpStatusCode.Forbidden, (await reception.GetAsync($"/api/inbox/{mail.Id}", Ct)).StatusCode);
        var list = await reception.GetFromJsonAsync<List<InboundMailSummary>>("/api/inbox", TestSpa.Json, Ct);
        Assert.DoesNotContain(list!, m => m.Id == mail.Id);

        using var own = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        Assert.Equal(HttpStatusCode.OK, (await own.GetAsync($"/api/inbox/{mail.Id}", Ct)).StatusCode);
    }

    [Fact]
    public async Task Belegter_Wunschtermin_ergibt_Vorschlaege_die_die_Rezeption_buchen_und_senden_kann()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        await spa.BookAsync(TestSpa.At(10), Ct);

        var mail = await spa.ReceiveAsync(spa.Guest, "Massage",
            $"Guten Tag, gibt es am 1.3.2027 um 10:00 einen Termin für {spa.Treatment.Name} im {spa.Location.Name}? Danke\nLukas Berg", Ct);

        Assert.Equal(InboundMailStatus.Proposed, mail.Status);
        Assert.Null(mail.AppointmentId);
        Assert.InRange(mail.Proposals.Count, 1, 3);
        Assert.All(mail.Proposals, p => Assert.NotEqual(TestSpa.At(10), p.Start));
        Assert.Contains(mail.Proposals, p => p.Start >= TestSpa.At(7) && p.Start <= TestSpa.At(13));
        Assert.Contains("freie Zeiten", mail.ReplyBody, StringComparison.Ordinal);

        var accepted = await spa.Spa.PostAsync<InboundMailDto>($"/api/inbox/{mail.Id}/accept",
            new AcceptProposalRequest(mail.Proposals[0].Start, null, null, null), Ct);
        Assert.Equal(InboundMailStatus.Booked, accepted.Status);
        Assert.NotNull(accepted.AppointmentId);

        // Die Bestätigung wird in der Queue neu entworfen.
        var confirmed = await spa.WaitAsync(mail.Id, m => m.ReplyBody!.Contains("eingetragen", StringComparison.Ordinal), Ct);
        var send = await spa.Spa.Client.PostAsync($"/api/inbox/{mail.Id}/send", null, Ct);
        Assert.Equal(HttpStatusCode.Accepted, send.StatusCode);
        var sent = await spa.WaitAsync(mail.Id, m => m.ReplyStatus == ReplyStatus.Sent, Ct);
        Assert.NotNull(sent.RepliedAt);

        var reply = Assert.Single(fixture.Mailbox.To(spa.Guest), m => !m.AutoReply);
        Assert.StartsWith(confirmed.ReplyBody!, reply.Text, StringComparison.Ordinal);
        Assert.EndsWith(confirmed.AiDisclosure!, reply.Text, StringComparison.Ordinal);
        Assert.NotNull(reply.InReplyTo);
    }

    [Fact]
    public async Task Englische_Mail_mit_Zeitraum_bekommt_englische_Vorschlaege_im_Zeitraum()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);

        var mail = await spa.ReceiveAsync(spa.Guest, "Booking",
            $"Hello, I would like to book a {spa.Treatment.Name} at {spa.Location.Name} on Monday between 13 and 16 h.\n\nBest regards\nJane Doe", Ct);

        Assert.Equal(InboundMailStatus.Proposed, mail.Status);
        Assert.Equal("en", mail.Language);
        Assert.All(mail.Proposals, p => Assert.InRange(p.Start, TestSpa.At(13), TestSpa.At(16)));
        Assert.StartsWith("Hello Jane Doe,", mail.ReplyBody, StringComparison.Ordinal);
        Assert.Contains("This message was written by an AI assistant", mail.AiDisclosure, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ohne_erkennbare_Behandlung_fragt_die_Antwort_nach()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);

        var mail = await spa.ReceiveAsync(spa.Guest, "Termin",
            $"Bonjour, je voudrais un rendez-vous à {spa.Location.Name} le 01.03.2027 à 14h. Merci", Ct);

        Assert.Equal(InboundMailStatus.NeedsReview, mail.Status);
        Assert.Equal("fr", mail.Language);
        Assert.Contains("le soin souhaité", mail.ReplyBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Absage_geht_an_die_Rezeption_und_der_Gast_bekommt_eine_Eingangsbestaetigung()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);

        var mail = await spa.ReceiveAsync(spa.Guest, "Absage", "Hallo, ich muss meinen Termin leider absagen. LG", Ct);

        Assert.Equal(InboundMailStatus.NeedsReview, mail.Status);
        Assert.Equal(InboundMailKind.Cancellation, mail.Kind);
        Assert.Contains("absagen", mail.Note, StringComparison.Ordinal);
        Assert.Contains("unser Team meldet sich", mail.ReplyBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sagt_der_Gast_einen_spaeteren_Termin_ab_waehlt_die_Rezeption_ihn_und_der_naechste_bleibt()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var customer = await spa.Spa.PostAsync<CustomerDto>("/api/customers",
            new CustomerInput("Lena", $"Gruber{Guid.NewGuid():N}", spa.Guest, null, null, null), Ct);
        var next = await TestSpa.ReadAsync<AppointmentDto>(
            await spa.Spa.BookAsync(TestSpa.At(10), Ct, treatment: spa.Treatment, location: spa.Location.Id, customer: customer.Id), Ct);
        var later = await TestSpa.ReadAsync<AppointmentDto>(
            await spa.Spa.BookAsync(TestSpa.At(10, 0, TestSpa.Monday.AddDays(7)), Ct, treatment: spa.Treatment, location: spa.Location.Id, customer: customer.Id), Ct);
        var stranger = await spa.Spa.BookOkAsync(TestSpa.At(14), Ct);
        await PayDepositAsync(spa, later);
        var mail = await spa.ReceiveAsync(spa.Guest, "Termin am 8. März", "Hallo, den Termin am 8. März muss ich leider absagen. Danke, Lena", Ct);

        var options = await spa.Spa.GetAsync<List<InboxAppointmentOption>>($"/api/inbox/{mail.Id}/cancellable-appointments", Ct);
        var foreign = await spa.Spa.Client.PostAsync($"/api/inbox/{mail.Id}/cancel-appointment?appointmentId={stranger.Id}", null, Ct);
        var cancelled = await spa.Spa.PostAsync<InboundMailDto>($"/api/inbox/{mail.Id}/cancel-appointment?appointmentId={later.Id}", new { }, Ct);

        // Zur Wahl stehen nur die bevorstehenden Termine dieses Gastes, der gefundene (nächste) zuerst.
        Assert.Equal([(next.Id, true), (later.Id, false)], options.Select(o => (o.Id, o.Found)));
        Assert.Equal([null, new PaidDepositSummary(1, 20m, "EUR")], options.Select(o => o.PaidDeposit is { } paid ? paid with { Returnable = null } : null));
        Assert.Equal(HttpStatusCode.BadRequest, foreign.StatusCode);
        Assert.Equal((InboundMailStatus.Cancelled, later.Id), (cancelled.Status, cancelled.AppointmentId!.Value));
        Assert.Equal(AppointmentStatus.Booked, (await spa.Spa.GetAsync<AppointmentDto>($"/api/appointments/{next.Id}", Ct)).Status);
        Assert.Equal(AppointmentStatus.Cancelled, (await spa.Spa.GetAsync<AppointmentDto>($"/api/appointments/{later.Id}", Ct)).Status);
        Assert.Equal(AppointmentStatus.Booked, (await spa.Spa.GetAsync<AppointmentDto>($"/api/appointments/{stranger.Id}", Ct)).Status);
        // Die Antwort an den Gast nennt den gewählten Termin.
        var redrafted = await spa.WaitAsync(mail.Id, m => m.ReplyBody!.Contains("storniert", StringComparison.Ordinal), Ct);
        Assert.Contains("8. März 2027, 10:00 Uhr storniert", redrafted.ReplyBody, StringComparison.Ordinal);
        Assert.Empty(await spa.Spa.GetAsync<List<InboxAppointmentOption>>($"/api/inbox/{mail.Id}/cancellable-appointments", Ct));
    }

    [Fact]
    public async Task Nennt_die_Absage_den_Tag_eines_spaeteren_Termins_ist_dieser_vorbelegt()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var (_, later) = await BookTwoAsync(spa);

        var mail = await spa.ReceiveAsync(spa.Guest, "Absage", "Hallo, den Termin am 08.03.2027 muss ich leider absagen. Danke, Lena", Ct);

        Assert.Equal(later.Id, mail.AppointmentId);
        Assert.Contains("am 08.03.2027 um 10:00 Uhr", mail.Note, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Beim_Verschieben_waehlt_die_Rezeption_einen_anderen_Termin_des_Gasts_aber_keinen_fremden()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var (next, later) = await BookTwoAsync(spa);
        var stranger = await spa.Spa.BookOkAsync(TestSpa.At(14), Ct);
        // Wunsch an einem anderen Tag: Die Zeiten dort sind für jeden der beiden Termine frei.
        var mail = await spa.ReceiveAsync(spa.Guest, "Montag", "Hallo, ich muss meinen Termin leider auf den 03.03.2027 um 10 Uhr verschieben. Lena", Ct);
        var slot = new AcceptProposalRequest(mail.Proposals[0].Start, null, null, null);

        var options = await spa.Spa.GetAsync<List<InboxAppointmentOption>>($"/api/inbox/{mail.Id}/cancellable-appointments", Ct);
        var foreign = await spa.Spa.Client.PostAsJsonAsync($"/api/inbox/{mail.Id}/move-appointment?appointmentId={stranger.Id}", slot, TestSpa.Json, Ct);
        var moved = await spa.Spa.PostAsync<InboundMailDto>($"/api/inbox/{mail.Id}/move-appointment?appointmentId={later.Id}", slot, Ct);

        Assert.Equal([next.Id, later.Id], options.Select(o => o.Id));
        Assert.Equal(HttpStatusCode.BadRequest, foreign.StatusCode);
        Assert.Equal((InboundMailStatus.Booked, later.Id), (moved.Status, moved.AppointmentId!.Value));
        Assert.Equal(slot.Start, (await spa.Spa.GetAsync<AppointmentDto>($"/api/appointments/{later.Id}", Ct)).Start);
        Assert.Equal(next.Start, (await spa.Spa.GetAsync<AppointmentDto>($"/api/appointments/{next.Id}", Ct)).Start);
    }

    /// <summary>Der Gast der Testmails mit zwei kommenden Terminen: am Testmontag und eine Woche später, je um 10 Uhr.</summary>
    private static async Task<(AppointmentDto Next, AppointmentDto Later)> BookTwoAsync(MailSpa spa)
    {
        var customer = await spa.Spa.PostAsync<CustomerDto>("/api/customers",
            new CustomerInput("Lena", $"Gruber{Guid.NewGuid():N}", spa.Guest, null, null, null), Ct);
        async Task<AppointmentDto> BookAsync(DateOnly date) => await TestSpa.ReadAsync<AppointmentDto>(
            await spa.Spa.BookAsync(TestSpa.At(10, 0, date), Ct, treatment: spa.Treatment, location: spa.Location.Id, customer: customer.Id), Ct);
        return (await BookAsync(TestSpa.Monday), await BookAsync(TestSpa.Monday.AddDays(7)));
    }

    [Fact]
    public async Task Absage_findet_den_naechsten_Termin_und_die_Rezeption_storniert_ihn_mit_einem_Klick()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var customer = await spa.Spa.PostAsync<CustomerDto>("/api/customers",
            new CustomerInput("Lena", $"Gruber{Guid.NewGuid():N}", spa.Guest, null, null, null), Ct);
        var appointment = await TestSpa.ReadAsync<AppointmentDto>(
            await spa.Spa.BookAsync(TestSpa.At(10), Ct, treatment: spa.Treatment, location: spa.Location.Id, customer: customer.Id), Ct);

        var mail = await spa.ReceiveAsync(spa.Guest, "Montag", "Hallo, ich komme nicht, bitte Storno. Danke, Lena", Ct);

        Assert.Equal(InboundMailKind.Cancellation, mail.Kind);
        Assert.Equal(InboundMailStatus.NeedsReview, mail.Status);
        Assert.Equal(appointment.Id, mail.AppointmentId);
        Assert.True(mail.CanCancelAppointment);
        Assert.Contains("am 01.03.2027 um 10:00 Uhr", mail.Note, StringComparison.Ordinal);
        Assert.Equal(AppointmentStatus.Booked, (await spa.Spa.GetAsync<AppointmentDto>($"/api/appointments/{appointment.Id}", Ct)).Status);

        var other = await spa.Spa.CreateLocationAsync($"Anderswo {spa.Code}", [DayOfWeek.Monday], Ct);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [other.Id]);
        Assert.Equal(HttpStatusCode.Forbidden, (await reception.PostAsync($"/api/inbox/{mail.Id}/cancel-appointment", null, Ct)).StatusCode);

        var cancelled = await spa.Spa.PostAsync<InboundMailDto>($"/api/inbox/{mail.Id}/cancel-appointment", new { }, Ct);
        var again = await spa.Spa.Client.PostAsync($"/api/inbox/{mail.Id}/cancel-appointment", null, Ct);

        Assert.Equal(InboundMailStatus.Cancelled, cancelled.Status);
        Assert.False(cancelled.CanCancelAppointment);
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        var stored = await spa.Spa.GetAsync<AppointmentDto>($"/api/appointments/{appointment.Id}", Ct);
        Assert.Equal(AppointmentStatus.Cancelled, stored.Status);
        var redrafted = await spa.WaitAsync(mail.Id, m => m.ReplyBody!.Contains("storniert", StringComparison.Ordinal), Ct);
        Assert.Contains("Montag, 1. März 2027, 10:00 Uhr storniert", redrafted.ReplyBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Verschiebungswunsch_findet_den_Termin_schlaegt_Zeiten_vor_und_die_Rezeption_verschiebt_mit_einem_Klick()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var customer = await spa.Spa.PostAsync<CustomerDto>("/api/customers",
            new CustomerInput("Lena", $"Gruber{Guid.NewGuid():N}", spa.Guest, null, null, null), Ct);
        var appointment = await TestSpa.ReadAsync<AppointmentDto>(
            await spa.Spa.BookAsync(TestSpa.At(10), Ct, treatment: spa.Treatment, location: spa.Location.Id, customer: customer.Id), Ct);

        var mail = await spa.ReceiveAsync(spa.Guest, "Montag", "Hallo, ich muss meinen Termin leider verschieben. Danke, Lena", Ct);

        Assert.Equal(InboundMailKind.Reschedule, mail.Kind);
        Assert.Equal(InboundMailStatus.NeedsReview, mail.Status);
        Assert.Equal(appointment.Id, mail.AppointmentId);
        Assert.True(mail.CanMoveAppointment);
        Assert.False(mail.CanCancelAppointment);
        Assert.NotEmpty(mail.Proposals);
        Assert.All(mail.Proposals, p => Assert.NotEqual(appointment.Start, p.Start));
        Assert.Contains("Gast möchte verschieben. Nächster Termin:", mail.Note, StringComparison.Ordinal);
        Assert.Contains("verschoben wird erst mit dem Klick", mail.Note, StringComparison.Ordinal);
        // Vorschlagen ändert nichts am Termin.
        Assert.Equal(appointment.Start, (await spa.Spa.GetAsync<AppointmentDto>($"/api/appointments/{appointment.Id}", Ct)).Start);

        var chosen = mail.Proposals[0];
        var other = await spa.Spa.Client.PostAsJsonAsync($"/api/inbox/{mail.Id}/move-appointment",
            new AcceptProposalRequest(chosen.Start.AddMinutes(7), null, null, null), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, other.StatusCode);

        var moved = await spa.Spa.PostAsync<InboundMailDto>($"/api/inbox/{mail.Id}/move-appointment", new AcceptProposalRequest(chosen.Start, null, null, null), Ct);
        var again = await spa.Spa.Client.PostAsJsonAsync($"/api/inbox/{mail.Id}/move-appointment", new AcceptProposalRequest(chosen.Start, null, null, null), TestSpa.Json, Ct);

        Assert.Equal(InboundMailStatus.Booked, moved.Status);
        Assert.False(moved.CanMoveAppointment);
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        var stored = await spa.Spa.GetAsync<AppointmentDto>($"/api/appointments/{appointment.Id}", Ct);
        Assert.Equal((chosen.Start, AppointmentStatus.Booked), (stored.Start, stored.Status));
        var redrafted = await spa.WaitAsync(mail.Id, m => m.ReplyBody!.Contains("verschoben", StringComparison.Ordinal), Ct);
        Assert.Contains("wie gewünscht verschoben: neu am", redrafted.ReplyBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Frage_bekommt_einen_Antwortvorschlag_der_KI_aus_den_Angaben_des_Spas_zur_Pruefung()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var subject = $"Öffnung {Guid.NewGuid():N}";

        var mail = await spa.ReceiveAsync(spa.Guest, subject, "Guten Tag, wie lange haben Sie abends geöffnet?", Ct);

        Assert.Equal(InboundMailKind.Question, mail.Kind);
        Assert.Equal(InboundMailStatus.NeedsReview, mail.Status);
        Assert.Equal(ReplyStatus.Draft, mail.ReplyStatus);
        Assert.Equal(MailIntakeProcessor.SuggestedNote, mail.Note);
        Assert.Contains("Öffnungszeiten: Montag 09:00–20:00", mail.ReplyBody, StringComparison.Ordinal);
        Assert.NotNull(mail.AiDisclosure);

        var facts = FakeQuestionAnswerer.Requests[subject].Facts;
        Assert.Contains($"Standort {spa.Location.Name}", facts, StringComparison.Ordinal);
        Assert.Contains($"{spa.Treatment.Name}, 50 Minuten, 89,00 EUR", facts, StringComparison.Ordinal);
        Assert.Contains("Kostenlos stornieren bis", facts, StringComparison.Ordinal);
        Assert.Contains("/buchen/?spa=", facts, StringComparison.Ordinal);
        Assert.Contains("Sonntag geschlossen", facts, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Antwortvorschlag_kennt_Anreise_Schliesstage_und_Hinweise_aber_keine_internen_Gruende()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var l = spa.Location;
        await spa.Spa.PutAsync<LocationDto>($"/api/locations/{l.Id}", new LocationInput(l.Name, l.TimeZone, l.Currency, l.OpeningHours, l.Region,
            new LocationContact("Graben 1", "1010", "Wien", null, null, "U1 bis Stephansplatz, Garage Am Graben.")), Ct);
        var t = spa.Treatment;
        await spa.Spa.PutAsync<TreatmentDto>($"/api/treatments/{t.Id}", new TreatmentInput(t.Name, t.DurationMinutes, t.PreparationMinutes,
            t.FollowUpMinutes, t.Price, t.RequiredQualificationIds, t.RoomIds, t.EquipmentIds, GuestHint: "Bitte Badekleidung mitbringen."), Ct);
        var tomorrow = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(l.TimeZone)).DateTime).AddDays(1);
        await spa.Spa.PostAsync<ClosureDto>($"/api/locations/{l.Id}/closures",
            new ClosureInput(tomorrow, null, tomorrow, null, ClosureKind.SpecialClosure, "Wasserschaden im Keller", "Betriebsausflug"), Ct);
        var subject = $"Anreise {Guid.NewGuid():N}";

        await spa.ReceiveAsync(spa.Guest, subject, "Guten Tag, wie komme ich am besten zu Ihnen?", Ct);

        var facts = FakeQuestionAnswerer.Requests[subject].Facts;
        Assert.Contains("Anreise und Parken: U1 bis Stephansplatz, Garage Am Graben.", facts, StringComparison.Ordinal);
        Assert.Contains($"Geschlossen: {tomorrow:dd.MM.yyyy} (Betriebsausflug)", facts, StringComparison.Ordinal);
        Assert.Contains("(Hinweis für Gäste: Bitte Badekleidung mitbringen.)", facts, StringComparison.Ordinal);
        // Der Grund für das Team geht nie an die KI.
        Assert.DoesNotContain("Wasserschaden", facts, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ohne_Antwort_in_den_Angaben_oder_mit_erfundener_Zahl_bleibt_es_beim_Weiterleiten()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);

        foreach (var body in new[] { "Gibt es bei Ihnen einen Parkplatz?", "Können Sie mir einen Preis erfinden?" })
        {
            var mail = await spa.ReceiveAsync(spa.Guest, $"Frage {Guid.NewGuid():N}", body, Ct);
            Assert.Equal(InboundMailKind.Question, mail.Kind);
            Assert.Equal("Frage des Gasts, bitte beantworten.", mail.Note);
            Assert.DoesNotContain("12345", mail.ReplyBody, StringComparison.Ordinal);
            Assert.Equal(ReplyStatus.Draft, mail.ReplyStatus);
        }

        Assert.True(SpaFacts.OnlyKnownNumbers("Montag 09:00 bis 18:00, 89,00 EUR", "Montag 09:00–18:00; Aroma, 50 Minuten, 89,00 EUR"));
        Assert.False(SpaFacts.OnlyKnownNumbers("Heute 20 % günstiger", "Montag 09:00–18:00"));
    }

    [Fact]
    public async Task Dieselbe_Mail_wird_nur_einmal_verarbeitet()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var messageId = $"<{Guid.NewGuid():N}@example.at>";

        var first = await spa.DeliverAsync(spa.Guest, "Frage", "Haben Sie am Sonntag offen?", Ct, messageId: messageId);
        var second = await spa.DeliverAsync(spa.Guest, "Frage", "Haben Sie am Sonntag offen?", Ct, messageId: messageId);

        Assert.Equal(first, second);
    }

    [Fact]
    public async Task Treatwell_Buchung_wird_als_Termin_uebernommen_einmalig_und_storniert()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var reference = $"TW-{Guid.NewGuid():N}"[..14];

        var booked = await spa.ReceiveAsync("buchungen@treatwell.at", "Neue Buchung über Treatwell", spa.TreatwellMail(reference, "14:00"), Ct);

        Assert.Equal(InboundMailStatus.Booked, booked.Status);
        Assert.Equal(BookingChannel.Treatwell, booked.Channel);
        Assert.Equal(InboundMailKind.TreatwellBooking, booked.Kind);
        Assert.Equal(ReplyStatus.None, booked.ReplyStatus);
        var appointment = await spa.Spa.GetAsync<AppointmentDto>($"/api/appointments/{booked.AppointmentId}", Ct);
        Assert.Equal(TestSpa.At(14), appointment.Start);
        Assert.Equal(spa.Employee.Id, appointment.EmployeeId);
        Assert.Equal($"Treatwell-Buchung {reference}", appointment.Note);
        Assert.Equal("Max Mustermann", appointment.CustomerName);
        Assert.True(appointment.AcceptInPlatformPending);
        Assert.Equal(PlatformPayment.None, appointment.PlatformPayment);

        var again = await spa.ReceiveAsync("buchungen@treatwell.at", "Neue Buchung über Treatwell", spa.TreatwellMail(reference, "14:00"), Ct);
        Assert.Equal(InboundMailStatus.Ignored, again.Status);
        Assert.Equal(booked.AppointmentId, again.AppointmentId);

        var moved = await spa.ReceiveAsync("buchungen@treatwell.at", "Buchung geändert", spa.TreatwellMail(reference, "15:30"), Ct);
        Assert.Equal(InboundMailStatus.Booked, moved.Status);
        Assert.Equal(booked.AppointmentId, moved.AppointmentId);
        Assert.Equal(TestSpa.At(15, 30), (await spa.Spa.GetAsync<AppointmentDto>($"/api/appointments/{booked.AppointmentId}", Ct)).Start);

        var cancelled = await spa.ReceiveAsync("buchungen@treatwell.at", "Buchung storniert", spa.TreatwellMail(reference, "15:30"), Ct);
        Assert.Equal(InboundMailStatus.Cancelled, cancelled.Status);
        var after = await spa.Spa.GetAsync<AppointmentDto>($"/api/appointments/{booked.AppointmentId}", Ct);
        Assert.Equal(AppointmentStatus.Cancelled, after.Status);
    }

    /// <summary>Anzahlung an der Kassa des Standorts: 20 Euro bar auf einen Termin.</summary>
    private static async Task PayDepositAsync(MailSpa spa, AppointmentDto appointment)
    {
        var register = await spa.Spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(
            spa.Location.Id, $"M-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien\nATU12345678",
            "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);
        var bill = await spa.Spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, appointment.CustomerId, []), Ct);
        await spa.Spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Deposit, appointment.Id, null, 1, 20m, 0, null, null, null, null, null), Ct);
        await spa.Spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout", new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, 20m, null, null)]), Ct);
    }

    [Fact]
    public async Task Storno_ueber_Treatwell_vermerkt_an_der_Nachricht_die_nicht_erstattete_Anzahlung()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var reference = $"TW-{Guid.NewGuid():N}"[..12].ToUpperInvariant();
        var booked = await spa.ReceiveAsync("buchungen@treatwell.at", "Neue Buchung über Treatwell", spa.TreatwellMail(reference, "14:00"), Ct);
        await PayDepositAsync(spa, await spa.Spa.GetAsync<AppointmentDto>($"/api/appointments/{booked.AppointmentId}", Ct));

        var cancelled = await spa.ReceiveAsync("buchungen@treatwell.at", "Buchung storniert", spa.TreatwellMail(reference, "14:00"), Ct);

        Assert.Equal(InboundMailStatus.Cancelled, cancelled.Status);
        Assert.Equal("Die bezahlte Anzahlung von 20,00 € ist nicht erstattet. Zum Erstatten am stornierten Termin „Anzahlung retournieren“ wählen (Inhaber und Manager).",
            cancelled.Note);
        // Nur ein Vermerk: Die Anzahlung bleibt offen.
        Assert.Equal(20m, (await spa.Spa.GetAsync<DepositReturnInfo>($"/api/appointments/{booked.AppointmentId}/deposit-return", Ct)).Amount);
    }

    [Fact]
    public async Task Treatwell_Mail_ohne_bestaetigten_Absender_wird_nicht_uebernommen()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);

        var mail = await spa.ReceiveAsync("buchungen@treatwell.at", "Neue Buchung", spa.TreatwellMail("TW-FAKE", "14:00"), Ct, verified: false);

        Assert.Equal(InboundMailStatus.NeedsReview, mail.Status);
        Assert.Null(mail.AppointmentId);
        Assert.Contains("Absender nicht bestätigt", mail.Note, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Treatwell_Buchung_auf_belegte_Zeit_geht_mit_Alternativen_an_die_Rezeption()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        await spa.BookAsync(TestSpa.At(14), Ct);

        var mail = await spa.ReceiveAsync("buchungen@treatwell.at", "Neue Buchung", spa.TreatwellMail($"TW-{Guid.NewGuid():N}"[..14], "14:00", "max@example.at"), Ct);

        Assert.Equal(InboundMailStatus.NeedsReview, mail.Status);
        Assert.Contains("kollidiert mit", mail.Note, StringComparison.Ordinal);
        Assert.Contains("In Treatwell umbuchen oder absagen", mail.Note, StringComparison.Ordinal);
        Assert.Null(mail.AppointmentId);
        Assert.NotEmpty(mail.Proposals);
        // An Treatwell-Gäste geht nichts hinaus: die Buchung steht bei Treatwell, dort wird umgebucht.
        Assert.Null(mail.ReplyTo);
        Assert.Equal(ReplyStatus.None, mail.ReplyStatus);
    }

    [Fact]
    public async Task Leistungsname_von_Treatwell_wird_ueber_die_Zuordnung_erkannt()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        await spa.Spa.PostAsync<ChannelMappingDto>("/api/channels/Treatwell/mappings",
            new ChannelMappingInput(ChannelMappingKind.Treatment, $"Wohlfühlmassage {spa.Code} (50 Min.)", spa.Treatment.Id), Ct);
        var body = spa.TreatwellMail($"TW-{Guid.NewGuid():N}"[..14], "11:00").Replace($"Leistung: {spa.Treatment.Name}", $"Leistung: Wohlfühlmassage {spa.Code} (50 Min.)", StringComparison.Ordinal);

        var mail = await spa.ReceiveAsync("no-reply@treatwell.de", "Neue Buchung", body, Ct);

        Assert.Equal(InboundMailStatus.Booked, mail.Status);
        Assert.Equal(spa.Treatment.Id, mail.TreatmentId);
    }

    [Fact]
    public async Task Ics_Feed_zeigt_die_Belegung_ohne_Gastnamen_und_ohne_Treatwells_eigene_Termine()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var feed = await spa.Spa.PostAsync<CalendarFeedDto>($"/api/locations/{spa.Location.Id}/calendar-feeds",
            new CalendarFeedInput("Treatwell Anna", spa.Employee.Id, BookingChannel.Treatwell), Ct);
        // Die Termine liegen in der Zukunft relativ zum Testlauf, damit sie im Feed-Zeitraum sind.
        var monday = NextMonday();
        await spa.BookAsync(TestSpa.At(10, 0, monday), Ct);
        await spa.ReceiveAsync("buchungen@treatwell.at", "Neue Buchung",
            spa.TreatwellMail($"TW-{Guid.NewGuid():N}"[..14], "14:00", date: monday), Ct, received: DateTimeOffset.UtcNow);

        using var anonymous = fixture.CreateClient();
        var response = await anonymous.GetAsync(feed.Path, Ct);
        var ics = await response.Content.ReadAsStringAsync(Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/calendar", response.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("BEGIN:VCALENDAR\r\n", ics, StringComparison.Ordinal);
        var start = TestSpa.At(9, 55, monday).UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        Assert.Contains($"DTSTART:{start}", ics, StringComparison.Ordinal);
        Assert.Equal(1, ics.Split("BEGIN:VEVENT").Length - 1);
        Assert.DoesNotContain("Sommer", ics, StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync("/ics/unbekannt.ics", Ct)).StatusCode);
        await spa.Spa.Client.DeleteAsync($"/api/calendar-feeds/{feed.Id}", Ct);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync(feed.Path, Ct)).StatusCode);
    }

    [Fact]
    public async Task Nur_offene_zeigt_und_zaehlt_die_offenen_Staende_und_abgeschlossene_mit_ungesendetem_Entwurf()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var cases = new (InboundMailStatus Status, ReplyStatus Reply, bool Open)[]
        {
            (InboundMailStatus.NeedsReview, ReplyStatus.None, true),
            (InboundMailStatus.Proposed, ReplyStatus.Sent, true),
            (InboundMailStatus.Failed, ReplyStatus.None, true),
            (InboundMailStatus.AwaitingAi, ReplyStatus.None, true),
            (InboundMailStatus.Booked, ReplyStatus.Draft, true),
            (InboundMailStatus.Cancelled, ReplyStatus.Draft, true),
            (InboundMailStatus.Booked, ReplyStatus.Sent, false),
            (InboundMailStatus.Ignored, ReplyStatus.Draft, false),
            (InboundMailStatus.SortedOut, ReplyStatus.Draft, false),
        };
        var mails = cases.Select((c, i) => Stored(c.Status, Received.AddMinutes(i), c.Reply)).ToList();
        await StoreAsync(spa.TenantId, mails);

        var open = await spa.GetAsync<List<InboundMailSummary>>("/api/inbox?open=true", Ct);
        var all = await spa.GetAsync<List<InboundMailSummary>>("/api/inbox", Ct);
        var alerts = await spa.GetAsync<InboxAlerts>("/api/inbox/alerts", Ct);

        var expected = mails.Where((_, i) => cases[i].Open).Select(m => m.Id).Reverse().ToList();
        Assert.Equal(expected, open.Select(m => m.Id));
        Assert.Equal(expected.Count, alerts.Open);
        Assert.Equal(mails.Select(m => m.Id).Reverse(), all.Select(m => m.Id));
        Assert.Equal([mails[5].Id, mails[4].Id], all.Where(m => m.ReplyOpen).Select(m => m.Id));
    }

    [Fact]
    public async Task Wieder_oeffnen_setzt_nur_Erledigtes_auf_Pruefen_und_braucht_das_Buchungsrecht()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var done = Stored(InboundMailStatus.Ignored, Received);
        var booked = Stored(InboundMailStatus.Booked, Received);
        // Beim Erledigen war eine Zeit vorgemerkt; die Vormerkung ist inzwischen im Kalender freigegeben.
        done.AppointmentId = Guid.NewGuid();
        done.HeldStart = Received.AddDays(4);
        done.ReplyBody = "Beim Erledigen verworfen";
        await StoreAsync(spa.Spa.TenantId, [done, booked]);
        using var therapist = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [spa.Location.Id], spa.Employee.Id);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);

        var denied = await therapist.PostAsync($"/api/inbox/{done.Id}/reopen", null, Ct);
        var wrong = await reception.PostAsync($"/api/inbox/{booked.Id}/reopen", null, Ct);
        var reopened = await reception.PostAsync($"/api/inbox/{done.Id}/reopen", null, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.OK, reopened.StatusCode);
        var mail = await spa.Spa.GetAsync<InboundMailDto>($"/api/inbox/{done.Id}", Ct);
        Assert.Equal((InboundMailStatus.NeedsReview, null), (mail.Status, mail.Note));
        Assert.Equal((null, null), (mail.AppointmentId, mail.HeldStart));
        // Antworten geht wieder: ein leerer Entwurf an den Absender.
        Assert.Equal((ReplyStatus.Draft, "gast@example.at", "Re: Termin", ""), (mail.ReplyStatus, mail.ReplyTo, mail.ReplySubject, mail.ReplyBody));
    }

    [Fact]
    public async Task Keine_Antwort_noetig_verwirft_den_Entwurf_nur_bei_Abgeschlossenem()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var booked = Stored(InboundMailStatus.Booked, Received, ReplyStatus.Draft);
        var open = Stored(InboundMailStatus.NeedsReview, Received, ReplyStatus.Draft);
        await StoreAsync(spa.TenantId, [booked, open]);

        var discarded = await spa.Client.PostAsync($"/api/inbox/{booked.Id}/reply/discard", null, Ct);
        var refused = await spa.Client.PostAsync($"/api/inbox/{open.Id}/reply/discard", null, Ct);

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.BadRequest), (discarded.StatusCode, refused.StatusCode));
        var row = (await spa.GetAsync<List<InboundMailSummary>>("/api/inbox", Ct)).Single(m => m.Id == booked.Id);
        Assert.Equal((InboundMailStatus.Booked, ReplyStatus.None, false), (row.Status, row.ReplyStatus, row.ReplyOpen));
    }

    private static InboundMail Stored(InboundMailStatus status, DateTimeOffset receivedAt, ReplyStatus reply = ReplyStatus.None) => new()
    {
        MessageId = $"m-{Guid.NewGuid():N}",
        From = "gast@example.at",
        To = "spa@example.at",
        Subject = "Termin",
        Body = "Bitte melden",
        ReceivedAt = receivedAt,
        Status = status,
        ReplyStatus = reply,
    };

    private async Task StoreAsync(Guid tenantId, IEnumerable<InboundMail> mails)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(tenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        db.InboundMails.AddRange(mails);
        await db.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task Posteingang_braucht_eine_Anmeldung()
    {
        using var anonymous = fixture.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/inbox", Ct)).StatusCode);
    }

    private static DateOnly NextMonday()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return today.AddDays(((int)DayOfWeek.Monday - (int)today.DayOfWeek + 7) % 7 + 7);
    }


    /// <summary>Eigener Standort mit Raum, einer Person (Mo 9–17 Uhr) und einer Behandlung mit eindeutigem Namen.</summary>
    private sealed class MailSpa
    {
        public required TestSpa Spa { get; init; }
        public required string Code { get; init; }
        public required LocationDto Location { get; init; }
        public required EmployeeDto Employee { get; init; }
        public required TreatmentDto Treatment { get; init; }
        public required string Guest { get; init; }

        public static async Task<MailSpa> CreateAsync(ApiFixture fixture, CancellationToken ct)
        {
            var spa = await TestSpa.CreateAsync(fixture, ct);
            // Nur Buchstaben, damit die Erkennung den Namen als Wort sieht.
            static string NewCode() => string.Concat(Guid.NewGuid().ToString("N").Where(char.IsLetter).Take(6)).ToUpperInvariant().PadRight(6, 'X');
            var code = NewCode();
            var location = await spa.CreateLocationAsync($"Spa {code}",
                [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday], ct);
            var room = await spa.PostAsync<RoomDto>($"/api/locations/{location.Id}/rooms", new RoomInput("Raum", 0), ct);
            var employee = await spa.CreateEmployeeAsync($"Anna {code}", [spa.Massage.Id], location.Id, ct);
            var treatment = await spa.PostAsync<TreatmentDto>("/api/treatments",
                new TreatmentInput($"Aroma {NewCode()}", 50, 5, 10, 89m, [spa.Massage.Id], [room.Id], []), ct);
            return new MailSpa
            {
                Spa = spa,
                Code = code,
                Location = location,
                Employee = employee,
                Treatment = treatment,
                Guest = $"gast-{Guid.NewGuid():N}@example.at",
            };
        }

        public async Task BookAsync(DateTimeOffset start, CancellationToken ct)
        {
            var response = await Spa.BookAsync(start, ct, treatment: Treatment, location: Location.Id);
            await TestSpa.ReadAsync<AppointmentDto>(response, ct);
        }

        /// <summary>Die Rezeption nimmt den Vorschlag zu dieser Zeit an; ab Werk trägt erst das den Termin ein.</summary>
        public Task<InboundMailDto> AcceptAsync(InboundMailDto mail, DateTimeOffset start, CancellationToken ct)
        {
            var slot = mail.Proposals.First(p => p.Start == start);
            return Spa.PostAsync<InboundMailDto>($"/api/inbox/{mail.Id}/accept",
                new AcceptProposalRequest(slot.Start, slot.EmployeeId, slot.RoomId, slot.EquipmentId), ct);
        }

        public string TreatwellMail(string reference, string time, string? email = null, DateOnly? date = null) =>
            $"""
             Hallo,

             Sie haben eine neue Buchung über Treatwell erhalten.

             Buchungsnummer: {reference}
             Salon: {Location.Name}
             Leistung: {Treatment.Name}
             Datum: {(date ?? TestSpa.Monday).ToString("dddd, d. MMMM yyyy", CultureInfo.GetCultureInfo("de-AT"))}
             Uhrzeit: {time} Uhr
             Mitarbeiter: Anna {Code}
             Kunde: Max Mustermann
             Telefon: +43 660 {Guid.NewGuid().GetHashCode() & 0xFFFFFF}
             {(email is null ? "" : $"E-Mail: {email}")}

             Ihr Treatwell-Team
             """;

        public async Task<Guid> DeliverAsync(string from, string subject, string body, CancellationToken ct,
            bool verified = true, string? messageId = null, DateTimeOffset? received = null, bool automated = false)
        {
            var response = await Spa.Client.PostAsJsonAsync("/api/inbox/dev/mails", new
            {
                from,
                fromName = (string?)null,
                subject,
                body,
                messageId,
                receivedAt = received ?? Received,
                senderVerified = verified,
                automated,
            }, TestSpa.Json, ct);
            return (await TestSpa.ReadAsync<Delivered>(response, ct)).Id;
        }

        /// <summary>Mail einwerfen und warten, bis die Queue sie verarbeitet hat.</summary>
        public async Task<InboundMailDto> ReceiveAsync(string from, string subject, string body, CancellationToken ct,
            bool verified = true, DateTimeOffset? received = null, bool automated = false)
        {
            var id = await DeliverAsync(from, subject, body, ct, verified, received: received, automated: automated);
            return await WaitAsync(id, m => m.Status != InboundMailStatus.Received, ct);
        }

        /// <summary>Wartet auf die verarbeitete Nachricht eines Absenders, die über einen Webhook kam (ohne bekannte Id).</summary>
        public async Task<InboundMailDto> WaitForSenderAsync(string from, CancellationToken ct)
        {
            var until = DateTime.UtcNow.AddSeconds(30);
            while (true)
            {
                var list = await Spa.GetAsync<List<InboundMailSummary>>("/api/inbox", ct);
                if (list.FirstOrDefault(m => m.From == from) is { } found)
                {
                    return await WaitAsync(found.Id, m => m.Status != InboundMailStatus.Received, ct);
                }

                if (DateTime.UtcNow > until)
                {
                    throw new TimeoutException($"Keine Nachricht von {from} im Posteingang.");
                }

                await Task.Delay(100, ct);
            }
        }

        public async Task<InboundMailDto> WaitAsync(Guid id, Func<InboundMailDto, bool> done, CancellationToken ct)
        {
            var until = DateTime.UtcNow.AddSeconds(30);
            while (true)
            {
                var mail = await Spa.GetAsync<InboundMailDto>($"/api/inbox/{id}", ct);
                if (done(mail))
                {
                    return mail;
                }

                if (DateTime.UtcNow > until)
                {
                    throw new TimeoutException($"Mail {id} ist nicht fertig: {mail.Status} {mail.Note}");
                }

                await Task.Delay(100, ct);
            }
        }

        private sealed record Delivered(Guid Id);
    }
}
