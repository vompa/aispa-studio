using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.Documents;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Reporting;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Datenschutz-Auskunft nach Art. 15 DSGVO als PDF (PDF-Ausgaben C, ADR 0092): Stammdaten, Termine mit Status, Zahlungen, Gutscheine, Online-Konto und Verlauf der Änderungen;
/// die Anamnese nur mit dem Recht, sie zu lesen, sonst ein fester Satz; Recht wie die Kundenkarte, fremder Mandant 404.
/// </summary>
public sealed class CustomerDisclosureTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<byte[]> DisclosureAsync(HttpClient client, Guid customerId)
    {
        var response = await client.GetAsync($"/api/customers/{customerId}/history/pdf", Ct);
        response.EnsureSuccessStatusCode();
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        return await response.Content.ReadAsByteArrayAsync(Ct);
    }

    private static async Task SubmitAnamnesisAsync(TestSpa spa, Guid customerId)
    {
        var link = await spa.PostAsync<AnamnesisTabletLink>($"/api/customers/{customerId}/anamnesis/tablet", new AnamnesisLinkRequest(null, "de"), Ct);
        using var tablet = spa.Fixture.CreateClient();
        var token = link.Url.Split("#/anamnese/")[1].Split('?')[0];
        List<AnamnesisAnswer> answers =
        [
            new("allergies", true, "Nüsse"), new("skin", false, null), new("circulation", false, null),
            new("pregnancy", false, null), new("medication", false, null), new("surgery", false, null), new("other", null, null),
        ];
        var submitted = await tablet.PostAsJsonAsync($"/api/online/anamnesis/{token}", new AnamnesisSubmission(answers, true, "Eva Muster", "de"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.NoContent, submitted.StatusCode);
    }

    private static async Task AddVoucherAsync(TestSpa spa, Guid? customerId, Guid receiptId)
    {
        await using var scope = spa.Fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        db.Vouchers.Add(new Voucher
        {
            Code = "AUSKUNFT-0001",
            Kind = VoucherKind.MultiPurpose,
            InitialValue = 50m,
            Balance = 35m,
            CustomerId = customerId,
            SoldOnReceiptId = receiptId,
            CreatedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync(Ct);
    }

    private static async Task WithDbAsync(TestSpa spa, Func<AispaDbContext, Task> action)
    {
        await using var scope = spa.Fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        await action(db);
        await db.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task Die_Auskunft_nennt_auch_Termine_an_einem_Standort_den_die_Person_nicht_sieht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var second = await AnswerKit.LocationAsync(spa, "Zweitstandort Auskunft", null);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        await WithDbAsync(spa, async db => (await db.Appointments.FirstAsync(a => a.Id == appointment.Id, Ct)).LocationId = second.Id);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id], spa.Anna.Id);

        var text = PdfText.Text(await DisclosureAsync(reception, spa.Customer.Id));

        Assert.Contains("Zweitstandort", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Die_Auskunft_nennt_Terminnotiz_Stornogrund_Nachsorge_und_Terminserien()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        await WithDbAsync(spa, async db =>
        {
            var entity = await db.Appointments.FirstAsync(a => a.Id == appointment.Id, Ct);
            entity.Note = "Bitte Tür offen lassen";
            entity.CancelReason = "Krank gemeldet";
            db.AppointmentFollowUps.Add(new AppointmentFollowUp { AppointmentId = appointment.Id, Note = "Rückruf wegen Rücken vereinbart", UpdatedAt = DateTimeOffset.UtcNow });
            db.AppointmentSeries.Add(new AppointmentSeries
            {
                LocationId = spa.Location.Id,
                CustomerId = spa.Customer.Id,
                TreatmentId = spa.MassageTreatment.Id,
                EmployeeId = spa.Anna.Id,
                IntervalWeeks = 4,
                StartTime = new TimeOnly(10, 0),
                Problem = "Kein freier Termin im Rhythmus",
                CreatedAt = DateTimeOffset.UtcNow,
            });
        });

        var pdf = await DisclosureAsync(spa.Client, spa.Customer.Id);

        PdfText.Keep(pdf, "auskunft-nachsorge-serien");
        var text = PdfText.Text(pdf);
        Assert.Contains("Bitte Tür offen lassen", text, StringComparison.Ordinal);
        Assert.Contains("Krank gemeldet", text, StringComparison.Ordinal);
        Assert.Contains("Rückruf wegen Rücken vereinbart", text, StringComparison.Ordinal);
        Assert.Contains("Terminserien", text, StringComparison.Ordinal);
        Assert.Contains("Kein freier Termin im Rhythmus", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Keine Nachsorge vermerkt.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Keine Terminserien.", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Gesendete_Bestaetigung_und_Beleg_stehen_unter_Nachrichten_an_Sie()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        var receipt = await ReceiptPdfTests.SellTeaAsync(spa);
        await WithDbAsync(spa, db =>
        {
            db.SentDocuments.AddRange(
                new SentDocument { Kind = SentDocument.AppointmentConfirmationKind, TargetId = appointment.Id, To = "eva@example.at", Subject = "Ihre Terminbestätigung Auskunft", SentAt = DateTimeOffset.UtcNow },
                new SentDocument { Kind = SentDocument.ReceiptKind, TargetId = receipt.Id, To = "eva@example.at", Subject = "Ihr Beleg Auskunft", SentAt = DateTimeOffset.UtcNow });
            var closure = new AispaStudio.Api.Closures.Closure { LocationId = spa.Location.Id, FromDate = new DateOnly(2027, 3, 1), UntilDate = new DateOnly(2027, 3, 1), CreatedAt = DateTimeOffset.UtcNow };
            db.Closures.Add(closure);
            db.ClosureNotices.Add(new AispaStudio.Api.Closures.ClosureNotice
            {
                ClosureId = closure.Id,
                AppointmentId = appointment.Id,
                Channel = ClosureChannel.Email,
                State = ClosureNoticeState.Sent,
                Subject = "Absage Auskunft",
                Text = "Absage wegen Schließung.",
                CreatedAt = DateTimeOffset.UtcNow,
                SentAt = DateTimeOffset.UtcNow,
            });
            return Task.CompletedTask;
        });

        var text = PdfText.Text(await DisclosureAsync(spa.Client, spa.Customer.Id));

        Assert.Contains("Nachrichten an Sie", text, StringComparison.Ordinal);
        Assert.Contains("Absage Auskunft", text, StringComparison.Ordinal);
        Assert.Contains("Absage wegen Schließung.", text, StringComparison.Ordinal);
        Assert.Contains("Ihre Terminbestätigung Auskunft", text, StringComparison.Ordinal);
        Assert.Contains("Ihr Beleg Auskunft", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Keine Nachrichten an Sie gespeichert.", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Eine_Absage_an_einen_Eintrag_der_Warteliste_steht_unter_Nachrichten_an_Sie()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await using (var scope = spa.Fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            var online = scope.ServiceProvider.GetRequiredService<AispaStudio.Api.Online.OnlineDbContext>();
            var entry = new AispaStudio.Api.Online.WaitlistEntry
            {
                CustomerId = spa.Customer.Id,
                LocationId = spa.Location.Id,
                TreatmentId = spa.MassageTreatment.Id,
                From = new DateOnly(2027, 3, 1),
                Until = new DateOnly(2027, 3, 5),
                Language = "de",
                CreatedAt = DateTimeOffset.UtcNow,
                PrivacyAcceptedAt = DateTimeOffset.UtcNow,
                PrivacyNoticeVersion = "2026-10",
                Status = WaitlistStatus.Waiting,
            };
            online.WaitlistEntries.Add(entry);
            await online.SaveChangesAsync(Ct);
            var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
            var closure = new AispaStudio.Api.Closures.Closure { LocationId = spa.Location.Id, FromDate = new DateOnly(2027, 3, 1), UntilDate = new DateOnly(2027, 3, 1), CreatedAt = DateTimeOffset.UtcNow };
            db.Closures.Add(closure);
            db.ClosureNotices.Add(new AispaStudio.Api.Closures.ClosureNotice
            {
                ClosureId = closure.Id,
                WaitlistEntryId = entry.Id,
                Channel = ClosureChannel.Email,
                State = ClosureNoticeState.Sent,
                Subject = "Warteliste Schliesstag",
                Text = "An diesem Tag ist geschlossen.",
                CreatedAt = DateTimeOffset.UtcNow,
                SentAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync(Ct);
        }

        var text = PdfText.Text(await DisclosureAsync(spa.Client, spa.Customer.Id));

        Assert.Contains("Warteliste Schliesstag", text, StringComparison.Ordinal);
        Assert.Contains("An diesem Tag ist geschlossen.", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ein_fremder_Gutschein_mit_dem_der_Gast_bezahlt_hat_steht_ohne_Code_und_Rest_in_der_Auskunft()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (_, voucher) = await VoucherPdfTests.SellVoucherAsync(spa, withBuyer: false);
        _ = await ReceiptPdfTests.SellTeaAsync(spa, payment: new PaymentInput(PaymentMethod.Voucher, 25m, voucher.Code, null));

        var text = PdfText.Text(await DisclosureAsync(spa.Client, spa.Customer.Id));

        Assert.Contains($"… {voucher.Code[^4..]}", text, StringComparison.Ordinal);
        Assert.Contains("Verwendet", text, StringComparison.Ordinal);
        Assert.DoesNotContain(voucher.Code, text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Die_Auskunft_enthaelt_Stammdaten_Termine_mit_Status_Zahlungen_Gutscheine_und_Verlauf()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.PutAsync<CustomerDto>($"/api/customers/{spa.Customer.Id}", new CustomerInput("Eva", spa.Customer.LastName, "eva@example.at", "+43 664 111", new DateOnly(1985, 4, 12),
            "Mag Lavendel", Address: new CustomerAddress("Graben 1", "1010", "Wien", "AT")), Ct);
        var booked = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        var done = await spa.BookOkAsync(TestSpa.At(12), Ct, spa.Anna.Id);
        await spa.SetStatusAsync(done.Id, AppointmentStatus.Completed, Ct);
        var receipt = await ReceiptPdfTests.SellTeaAsync(spa);
        // An der Kassa gekauft: Der Gutschein kennt nur den Beleg des Gasts, nicht den Gast selbst (T-411).
        await AddVoucherAsync(spa, customerId: null, receipt.Id);

        var pdf = await DisclosureAsync(spa.Client, spa.Customer.Id);

        PdfText.Keep(pdf, "auskunft");
        var text = PdfText.Text(pdf);
        Assert.Contains("Auskunft über gespeicherte Daten", text, StringComparison.Ordinal);
        Assert.Contains("Art. 15 DSGVO", text, StringComparison.Ordinal);
        Assert.Contains(spa.Customer.LastName, text, StringComparison.Ordinal);
        Assert.Contains("12.04.1985", text, StringComparison.Ordinal);
        Assert.Contains("Graben 1", text, StringComparison.Ordinal);
        Assert.Contains("eva@example.at", text, StringComparison.Ordinal);
        Assert.Contains("+43 664 111", text, StringComparison.Ordinal);
        Assert.Contains("Mag Lavendel", text, StringComparison.Ordinal);
        Assert.Contains("01.03.2027 10:00", text, StringComparison.Ordinal);
        Assert.Contains("Gebucht", text, StringComparison.Ordinal);
        Assert.Contains("Erledigt", text, StringComparison.Ordinal);
        // Die Nummer darf in der Spalte umbrechen, aber nichts verlieren.
        Assert.Contains($"BelegNr.{RegisterCodes.InvoiceNumber(receipt)}", string.Concat(text.Where(c => !char.IsWhiteSpace(c))), StringComparison.Ordinal);
        Assert.Contains("25,00 EUR", text, StringComparison.Ordinal);
        Assert.Contains("AUSKUNFT-0001", text, StringComparison.Ordinal);
        Assert.Contains("35,00 EUR", text, StringComparison.Ordinal);
        Assert.Contains("Nein, es gibt kein Online-Konto", text, StringComparison.Ordinal);
        Assert.Contains("Verlauf der Änderungen", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Keine Änderungen vermerkt", text, StringComparison.Ordinal);
        Assert.DoesNotContain(booked.Id.ToString(), text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Die_Auskunft_nennt_auch_Eintritte_Warteliste_Werbe_Einwilligung_und_zugeordnete_Nachrichten()
    {
        // Given ein Gast mit Eintritt in die Sauna, Wunsch auf der Warteliste, widerrufener Werbe-Einwilligung und einer zugeordneten Mail
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var sauna = await spa.PostAsync<RoomDto>($"/api/locations/{spa.Location.Id}/rooms", new RoomInput("Finnische Sauna", 0, 10, IsArea: true), Ct);
        await spa.PostAsync<AreaVisitDto>("/api/area-visits",
            new AreaVisitRequest(spa.Location.Id, sauna.Id, spa.Customer.Id, TestSpa.At(10), TestSpa.At(13), 2), Ct);
        await using (var scope = spa.Fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
            db.MarketingConsents.Add(new AispaStudio.Api.Retention.MarketingConsent
            {
                CustomerId = spa.Customer.Id,
                Email = "eva@example.at",
                State = MarketingConsentState.Withdrawn,
                Source = "Empfang",
                RequestedAt = new DateTimeOffset(2026, 3, 1, 9, 0, 0, TimeSpan.Zero),
                ConfirmedAt = new DateTimeOffset(2026, 3, 1, 9, 5, 0, TimeSpan.Zero),
                WithdrawnAt = new DateTimeOffset(2026, 9, 14, 8, 0, 0, TimeSpan.Zero),
            });
            db.InboundMails.Add(new AispaStudio.Api.MailIntake.InboundMail
            {
                MessageId = $"<{Guid.NewGuid():N}@example.at>",
                From = "eva@example.at",
                To = "spa@example.at",
                Subject = "Termin nächste Woche?",
                Body = "Haben Sie am Dienstag etwas frei?",
                ReceivedAt = new DateTimeOffset(2026, 10, 2, 7, 30, 0, TimeSpan.Zero),
                CustomerId = spa.Customer.Id,
            });
            await db.SaveChangesAsync(Ct);
            var online = scope.ServiceProvider.GetRequiredService<AispaStudio.Api.Online.OnlineDbContext>();
            online.WaitlistEntries.Add(new AispaStudio.Api.Online.WaitlistEntry
            {
                CustomerId = spa.Customer.Id,
                LocationId = spa.Location.Id,
                TreatmentId = spa.MassageTreatment.Id,
                From = new DateOnly(2026, 11, 2),
                Until = new DateOnly(2026, 11, 6),
                Language = "de",
                CreatedAt = new DateTimeOffset(2026, 10, 20, 10, 0, 0, TimeSpan.Zero),
                PrivacyAcceptedAt = new DateTimeOffset(2026, 10, 20, 10, 0, 0, TimeSpan.Zero),
                PrivacyNoticeVersion = "2026-10",
                Status = WaitlistStatus.Waiting,
            });
            await online.SaveChangesAsync(Ct);
        }

        // When die Auskunft erzeugt wird
        var pdf = await DisclosureAsync(spa.Client, spa.Customer.Id);

        // Then stehen die vier Bereiche mit ihren Angaben im Dokument
        PdfText.Keep(pdf, "auskunft-vollstaendig");
        var text = PdfText.Text(pdf);
        Assert.Contains("Eintritte", text, StringComparison.Ordinal);
        Assert.Contains("Finnische Sauna", text, StringComparison.Ordinal);
        Assert.Contains("Warteliste", text, StringComparison.Ordinal);
        Assert.Contains("02.11.2026 bis 06.11.2026", text, StringComparison.Ordinal);
        Assert.Contains("Wartet", text, StringComparison.Ordinal);
        Assert.Contains("Einwilligung in Werbung", text, StringComparison.Ordinal);
        Assert.Contains("Widerrufen", text, StringComparison.Ordinal);
        Assert.Contains("14.09.2026", text, StringComparison.Ordinal);
        Assert.Contains("Nachrichten", text, StringComparison.Ordinal);
        Assert.Contains("Termin nächste Woche?", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Haben Sie am Dienstag etwas frei?", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ohne_Eintritte_Warteliste_Einwilligung_und_Nachrichten_nennt_die_Auskunft_das_ausdruecklich()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        var text = PdfText.Text(await DisclosureAsync(spa.Client, spa.Customer.Id));

        Assert.Contains("Keine Eintritte.", text, StringComparison.Ordinal);
        Assert.Contains("Keine Einträge auf der Warteliste.", text, StringComparison.Ordinal);
        Assert.Contains("Keine Einwilligung gespeichert.", text, StringComparison.Ordinal);
        Assert.Contains("Keine Nachrichten zugeordnet.", text, StringComparison.Ordinal);
        Assert.Contains("Keine Nachsorge vermerkt.", text, StringComparison.Ordinal);
        Assert.Contains("Keine Terminserien.", text, StringComparison.Ordinal);
        Assert.Contains("Keine Nachrichten an Sie gespeichert.", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Mit_dem_Recht_Anamnese_zu_lesen_stehen_die_Antworten_im_Dokument()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await SubmitAnamnesisAsync(spa, spa.Customer.Id);

        var pdf = await DisclosureAsync(spa.Client, spa.Customer.Id);

        PdfText.Keep(pdf, "auskunft-anamnese");
        var text = PdfText.Text(pdf);
        Assert.Contains("Anamnesebogen vom", text, StringComparison.Ordinal);
        Assert.Contains("Nüsse", text, StringComparison.Ordinal);
        Assert.DoesNotContain(CustomerDisclosure.HealthWithheld, text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Die_Rezeption_darf_die_Anamnese_lesen_und_bekommt_sie_im_Dokument()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await SubmitAnamnesisAsync(spa, spa.Customer.Id);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id], spa.Anna.Id);

        var text = PdfText.Text(await DisclosureAsync(reception, spa.Customer.Id));

        Assert.Contains("Nüsse", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Ohne_das_Recht_steht_nur_der_feste_Satz_und_keine_Antwort_im_Dokument()
    {
        var customer = new Customer { FirstName = "Eva", LastName = "Muster" };
        var header = new DocumentHeader("Test-Spa", [], [], DateTimeOffset.UtcNow, TimeZoneInfo.Utc, "Lena");
        var answers = new AnamnesisRecordDto(Guid.NewGuid(), customer.Id, null, "1", "Tablet", DateTimeOffset.UtcNow, "Eva Muster", [new AnamnesisAnswer("allergies", true, "Nüsse")]);
        CustomerDisclosure.Data Data(CustomerDisclosure.Health health) =>
            new(customer, [], null, [], [], [], [], false, health, []);

        var without = PdfText.Text(CustomerDisclosure.Build(Data(new CustomerDisclosure.Health(true, null)), header));
        var with = PdfText.Text(CustomerDisclosure.Build(Data(new CustomerDisclosure.Health(true, answers)), header));
        var none = PdfText.Text(CustomerDisclosure.Build(Data(new CustomerDisclosure.Health(false, null)), header));

        Assert.Contains("Gesundheitsangaben: vorhanden, Auskunft durch die Leitung", without, StringComparison.Ordinal);
        Assert.DoesNotContain("Nüsse", without, StringComparison.Ordinal);
        Assert.DoesNotContain("Allergien", without, StringComparison.Ordinal);
        Assert.Contains("Nüsse", with, StringComparison.Ordinal);
        Assert.Contains("Keine Gesundheitsangaben gespeichert.", none, StringComparison.Ordinal);
        PdfText.Keep(CustomerDisclosure.Build(Data(new CustomerDisclosure.Health(true, null)), header), "auskunft-ohne-anamnese-recht");
    }

    [Fact]
    public void Die_Angaben_zur_Verarbeitung_folgen_dem_Land_des_Unternehmens()
    {
        var customer = new Customer { FirstName = "Eva", LastName = "Muster" };
        var header = new DocumentHeader("Test-Spa", [], [], DateTimeOffset.UtcNow, TimeZoneInfo.Utc, "Lena");
        string Text(string? country)
        {
            var pdf = CustomerDisclosure.Build(new(customer, [], null, [], [], [], [], false, new CustomerDisclosure.Health(false, null), [], Country: country), header);
            PdfText.Keep(pdf, $"auskunft-angaben-{country ?? "ohne"}");
            return PdfText.Text(pdf);
        }

        var austria = Text("AT");
        var germany = Text("DE");
        var switzerland = Text("CH");

        Assert.Contains("Angaben zur Verarbeitung", austria, StringComparison.Ordinal);
        Assert.Contains("Art. 15 DSGVO", austria, StringComparison.Ordinal);
        Assert.Contains("BAO", austria, StringComparison.Ordinal);
        Assert.Contains("Datenschutzbehörde", austria, StringComparison.Ordinal);
        Assert.Contains("Buchungsbelege bewahren wir acht", germany, StringComparison.Ordinal);
        Assert.DoesNotContain("BAO", germany, StringComparison.Ordinal);
        Assert.Contains("DSG", switzerland, StringComparison.Ordinal);
        Assert.Contains("958f", switzerland, StringComparison.Ordinal);
        Assert.Contains("EDÖB", switzerland, StringComparison.Ordinal);
        Assert.DoesNotContain("DSGVO", switzerland, StringComparison.Ordinal);
        Assert.Contains("BAO", Text(null), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ein_Gast_ohne_Daten_bekommt_eine_Auskunft_mit_leeren_Abschnitten()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var guest = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Paul", $"Neu{Guid.NewGuid():N}", null, null, null, null), Ct);

        var text = PdfText.Text(await DisclosureAsync(spa.Client, guest.Id));

        Assert.Contains("Keine Termine.", text, StringComparison.Ordinal);
        Assert.Contains("Keine Zahlungen.", text, StringComparison.Ordinal);
        Assert.Contains("Keine Gutscheine.", text, StringComparison.Ordinal);
        Assert.Contains("Keine Gesundheitsangaben gespeichert.", text, StringComparison.Ordinal);
        Assert.Contains("Angaben zur Verarbeitung", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Die_zweite_Auskunft_nennt_die_erste_unter_Fruehere_Auskuenfte_die_erste_nennt_keine()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        var first = PdfText.Text(await DisclosureAsync(spa.Client, spa.Customer.Id));
        var second = PdfText.Text(await DisclosureAsync(spa.Client, spa.Customer.Id));

        Assert.Contains("Frühere Auskünfte", first, StringComparison.Ordinal);
        Assert.Contains("Keine früheren Auskünfte vermerkt.", first, StringComparison.Ordinal);
        Assert.Contains("Frühere Auskünfte", second, StringComparison.Ordinal);
        Assert.DoesNotContain("Keine früheren Auskünfte vermerkt.", second, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Der_Verlauf_des_Gastes_nennt_die_erstellte_Auskunft_mit_Zeit_und_Person()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await DisclosureAsync(spa.Client, spa.Customer.Id);

        var history = await spa.GetAsync<List<HistoryEntry>>($"/api/customers/{spa.Customer.Id}/history", Ct);

        var entry = Assert.Single(history, h => h.Text.Contains("Datenschutz-Auskunft erstellt", StringComparison.Ordinal));
        Assert.Equal("Datenschutz-Auskunft erstellt von Test Person", entry.Text);
        Assert.True(entry.At > DateTimeOffset.UtcNow.AddMinutes(-5));
    }

    [Fact]
    public async Task Das_Recht_ist_das_der_Kundenkarte_und_ein_fremdes_Spa_bekommt_404()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var other = await TestSpa.CreateAsync(fixture, Ct);
        using var backoffice = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Backoffice, [spa.Location.Id]);

        var forbidden = await backoffice.GetAsync($"/api/customers/{spa.Customer.Id}/history/pdf", Ct);
        var foreign = await other.Client.GetAsync($"/api/customers/{spa.Customer.Id}/history/pdf", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
    }

    [Fact]
    public async Task Ein_anonymisierter_Gast_bekommt_keine_Auskunft_mehr_und_keinen_neuen_Vermerk()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var guest = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Paul", $"Neu{Guid.NewGuid():N}", null, null, null, null), Ct);
        Assert.Equal(HttpStatusCode.NoContent, (await spa.Client.PostAsync($"/api/customers/{guest.Id}/anonymize", null, Ct)).StatusCode);

        var response = await spa.Client.GetAsync($"/api/customers/{guest.Id}/history/pdf", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var history = await spa.GetAsync<List<HistoryEntry>>($"/api/customers/{guest.Id}/history", Ct);
        Assert.DoesNotContain(history, e => e.Text.Contains("Auskunft", StringComparison.Ordinal));
    }
}
