using System.Text.Json;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.MailIntake.Mailboxes;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.Extensions.DependencyInjection;
using MimeKit;

namespace AispaStudio.Api.Tests;

/// <summary>Führt jede Mail der <see cref="MailCorpus"/> von der rohen Datei bis zum Eintrag im Posteingang, je Mail in einem eigenen Spa.</summary>
public sealed class MailCorpusTests(ApiFixture fixture)
{
    public static TheoryData<string> Mails => [.. MailCorpus.Load().Select(m => m.Name)];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [MemberData(nameof(Mails))]
    public async Task Rohe_Mail_landet_wie_erwartet_im_Posteingang(string name)
    {
        var (_, path, expected) = MailCorpus.Load(name);
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        if (expected.PrecededBy is { } previous)
        {
            await ReceiveAsync(spa, await ReadAsync(MailCorpus.Load(previous).Path));
        }

        var incoming = await ReadAsync(path);
        var mail = await ReceiveAsync(spa, incoming);

        var differences = new List<string>();
        void Check<T>(string field, T wanted, T actual)
        {
            if (!EqualityComparer<T>.Default.Equals(wanted, actual))
            {
                differences.Add($"{name}, {field}: erwartet „{wanted}“, war „{actual}“");
            }
        }

        void Given(string field, string? wanted, string? actual)
        {
            if (wanted is not null)
            {
                Check(field, wanted, actual);
            }
        }

        void Holds(string field, bool condition, string? actual)
        {
            if (!condition)
            {
                differences.Add($"{name}, {field}: nicht erfüllt, war „{actual}“");
            }
        }

        Check("automated", expected.Automated, incoming.Automated);
        Check("senderVerified", expected.SenderVerified, incoming.SenderVerified);
        Check("senderVerified im Vertrag", expected.SenderVerified, mail.SenderVerified);
        Check("attachmentCount", expected.AttachmentCount, mail.AttachmentCount);
        Check("attachmentNames", string.Join(", ", expected.AttachmentNames ?? []), string.Join(", ", mail.AttachmentNames ?? []));
        Check("forwardedFrom", expected.ForwardedFrom, mail.ForwardedFrom);
        Check("status", expected.Status, mail.Status);
        Check("channel", expected.Channel, mail.Channel);
        Check("kind", expected.Kind, mail.Kind);
        Given("from", expected.From, mail.From);
        Given("fromName", expected.FromName, mail.FromName);
        Given("subject", expected.Subject, mail.Subject);
        Given("language", expected.Language, mail.Language);
        Given("replyTo", expected.ReplyTo, mail.ReplyTo);

        Holds("bodyLength ≤ Höchstlänge", mail.Body.Length <= MimeMail.MaxBodyLength, $"{mail.Body.Length}");
        if (expected.BodyLength is { } length)
        {
            Check("bodyLength", length, mail.Body.Length);
        }

        Holds("bodyStartsWith", mail.Body.StartsWith(expected.BodyStartsWith ?? "", StringComparison.Ordinal), mail.Body);
        foreach (var part in expected.BodyContains ?? [])
        {
            Holds($"bodyContains „{part}“", mail.Body.Contains(part, StringComparison.Ordinal), mail.Body);
        }

        foreach (var part in expected.BodyNotContains ?? [])
        {
            Holds($"bodyNotContains „{part}“", !mail.Body.Contains(part, StringComparison.Ordinal), mail.Body);
        }

        if (expected.SubstituteId)
        {
            Holds("substituteId", incoming.MessageId.EndsWith("@ohne-id.aispa>", StringComparison.Ordinal), incoming.MessageId);
        }

        if (expected.NoteContains is { } note)
        {
            Holds($"noteContains „{note}“", mail.Note?.Contains(note, StringComparison.Ordinal) == true, mail.Note);
        }

        if (expected.NoAppointment)
        {
            Check("appointmentId", null, mail.AppointmentId);
        }

        if (expected.Treatwell is { } treatwell)
        {
            Check("treatwell.reference", treatwell.Reference, mail.PlatformReference);
            Check("treatwell.prepaidAmount", treatwell.PrepaidAmount, mail.PrepaidAmount);
            var summary = $"{treatwell.Treatment} am {treatwell.Date} {treatwell.Time}, {treatwell.Guest}";
            Holds($"treatwell „{summary}“", mail.Summary?.Contains(summary, StringComparison.Ordinal) == true, mail.Summary);
            if (mail.AppointmentId is { } id)
            {
                var appointment = await spa.GetAsync<AppointmentDto>($"/api/appointments/{id}", Ct);
                Check("treatwell.appointmentStart", treatwell.AppointmentStart, appointment.Start);
                Check("treatwell.guest", treatwell.Guest, appointment.CustomerName);
            }
            else
            {
                differences.Add($"{name}, treatwell: kein Termin");
            }
        }

        Assert.True(differences.Count == 0, string.Join(Environment.NewLine, differences));
    }

    [Theory]
    [InlineData("synthetic-portal-table.eml", "beispielportal.example.com", "BP-4711", "Paula Kern")]
    [InlineData("synthetic-portal-english.eml", "samplehub.example.net", "SH-220", "Owen Hart")]
    public async Task Portal_Mail_mit_Absender_Regel_wird_gebucht(string name, string domain, string reference, string guest)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        _ = await spa.PostAsync<SenderRuleDto>("/api/intake/sender-rules",
            new SenderRuleInput(domain, SenderPlatform.Other, SenderHandling.Automatic, true, null), Ct);
        // KI und Regeln lesen dasselbe.
        FakeAiJson.JsonAnswers[(reference, AiUsageTask.Treatwell)] = JsonSerializer.Serialize(new
        {
            kind = "new",
            bookingNumber = reference,
            guestName = guest,
            date = "2027-03-01",
            time = "11:00",
            treatments = new[] { new { name = "Massage" } },
            venue = "Wien",
        });

        var mail = await ReceiveAsync(spa, await ReadAsync(MailCorpus.Load(name).Path));

        Assert.True(mail.Status == InboundMailStatus.Booked, mail.Note);
        Assert.Equal((BookingChannel.Platform, reference), (mail.Channel, mail.PlatformReference));
        var appointment = await spa.GetAsync<AppointmentDto>($"/api/appointments/{mail.AppointmentId}", Ct);
        Assert.Equal(TestSpa.At(11), appointment.Start);
    }

    [Fact]
    public void Jede_Mail_der_Sammlung_ist_als_erfunden_benannt_und_hat_eine_Erwartung()
    {
        var files = Directory.GetFiles(MailCorpus.Folder).Select(Path.GetFileName).ToList();
        var mails = files.Where(f => f!.EndsWith(".eml", StringComparison.Ordinal)).ToList();

        Assert.NotEmpty(mails);
        Assert.All(files, f => Assert.StartsWith("synthetic-", f, StringComparison.Ordinal));
        Assert.Equal(
            mails.Select(f => Path.ChangeExtension(f, ".expected.json")).Order(StringComparer.Ordinal),
            files.Except(mails).Order(StringComparer.Ordinal));
    }

    private static async Task<IncomingMail> ReadAsync(string path)
    {
        using var message = await MimeMessage.LoadAsync(path, Ct);
        return MimeMail.ToIncoming(message, MailCorpus.ReceivedAt, ["mx.example.org"]);
    }

    /// <summary>Speichert die Mail wie der Abruf eines Postfachs und wartet, bis die Queue sie verarbeitet hat.</summary>
    private async Task<InboundMailDto> ReceiveAsync(TestSpa spa, IncomingMail incoming)
    {
        Guid id;
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            id = await scope.ServiceProvider.GetRequiredService<MailIngestion>().IngestAsync(incoming, Ct);
        }

        var until = DateTime.UtcNow.AddSeconds(30);
        while (true)
        {
            var mail = await spa.GetAsync<InboundMailDto>($"/api/inbox/{id}", Ct);
            if (mail.Status != InboundMailStatus.Received)
            {
                return mail;
            }

            if (DateTime.UtcNow > until)
            {
                throw new TimeoutException($"Mail {id} ist nicht fertig.");
            }

            await Task.Delay(100, Ct);
        }
    }
}
