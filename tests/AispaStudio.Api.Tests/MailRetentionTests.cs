using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Aufbewahrung und Auskunft für Nachrichten (ADR 0132): Abgeschlossene Nachrichten ohne Gast verlieren nach zwölf Monaten ihren Inhalt;
/// Anonymisieren und Auskunft erfassen auch die Nachrichten ohne Gast, deren Absender nur diesem Gast gehört.
/// </summary>
public sealed class MailRetentionTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DateTimeOffset LongAgo => DateTimeOffset.UtcNow.AddMonths(-13);

    [Fact]
    public async Task Nach_zwoelf_Monaten_verliert_eine_abgeschlossene_Nachricht_ohne_Gast_ihren_Inhalt_Stand_und_Zeit_bleiben()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var old = Mail("fremd@example.at", LongAgo, InboundMailStatus.Ignored);
        await AddAsync(spa, old);

        await CleanupAsync();

        var stored = await LoadAsync(spa, old.Id);
        Assert.Equal(("", null, "", "", null, null), (stored.From, stored.FromName, stored.Subject, stored.Body, stored.Summary, stored.GuestLastName));
        Assert.Equal((InboundMailStatus.Ignored, BookingChannel.Email), (stored.Status, stored.Channel));
        Assert.Equal(old.ReceivedAt.ToUnixTimeSeconds(), stored.ReceivedAt.ToUnixTimeSeconds());
    }

    [Fact]
    public async Task Offene_junge_und_einem_Gast_zugeordnete_Nachrichten_bleiben_stehen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var open = Mail("offen@example.at", LongAgo, InboundMailStatus.NeedsReview);
        var young = Mail("jung@example.at", DateTimeOffset.UtcNow.AddMonths(-11), InboundMailStatus.Ignored);
        var assigned = Mail("gast@example.at", LongAgo, InboundMailStatus.Booked, spa.Customer.Id);
        var control = Mail("kontrolle@example.at", LongAgo, InboundMailStatus.SortedOut);
        await AddAsync(spa, open, young, assigned, control);

        await CleanupAsync();

        Assert.Equal("", (await LoadAsync(spa, control.Id)).Body);
        foreach (var kept in new[] { open, young, assigned })
        {
            var stored = await LoadAsync(spa, kept.Id);
            Assert.Equal((kept.From, kept.Body), (stored.From, stored.Body));
        }
    }

    [Fact]
    public async Task Anonymisieren_leert_auch_die_Nachrichten_ohne_Gast_mit_seiner_Adresse_oder_Nummer()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await ContactAsync(spa, spa.Customer.Id, "Eva.Frueher@example.at", "0660 765 43 21");
        var byMail = Mail("eva.frueher@EXAMPLE.at", DateTimeOffset.UtcNow, InboundMailStatus.NeedsReview);
        var byPhone = Mail("+436607654321", DateTimeOffset.UtcNow, InboundMailStatus.Ignored, channel: BookingChannel.WhatsApp);
        await AddAsync(spa, byMail, byPhone);

        await AnonymizeAsync(spa);

        foreach (var id in new[] { byMail.Id, byPhone.Id })
        {
            var stored = await LoadAsync(spa, id);
            Assert.Equal(("", "", null), (stored.From, stored.Body, stored.GuestLastName));
        }
    }

    [Fact]
    public async Task Anonymisieren_laesst_die_Nachricht_stehen_wenn_ein_zweiter_Gast_dieselbe_Adresse_traegt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await ContactAsync(spa, spa.Customer.Id, "familie@example.at", "+43 660 1111111");
        await InTenantAsync(spa, async db =>
        {
            db.Customers.Add(new Customer { FirstName = "Rita", LastName = "Beispiel", Email = "Familie@example.at" });
            db.CustomerEmails.Add(new CustomerEmail { CustomerId = spa.Customer.Id, Address = "nur-eva@example.at", NormalizedAddress = "nur-eva@example.at" });
            await db.SaveChangesAsync(Ct);
        });
        var shared = Mail("familie@example.at", DateTimeOffset.UtcNow, InboundMailStatus.NeedsReview);
        var own = Mail("nur-eva@example.at", DateTimeOffset.UtcNow, InboundMailStatus.NeedsReview);
        await AddAsync(spa, shared, own);

        await AnonymizeAsync(spa);

        Assert.Equal("", (await LoadAsync(spa, own.Id)).Body);
        Assert.Equal((shared.From, shared.Body), ((await LoadAsync(spa, shared.Id)).From, (await LoadAsync(spa, shared.Id)).Body));
    }

    [Fact]
    public async Task Die_Auskunft_nennt_auch_die_Nachricht_ohne_Gast_von_seiner_Nummer()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await ContactAsync(spa, spa.Customer.Id, null, "0660 222 33 44");
        var mail = Mail("+436602223344", DateTimeOffset.UtcNow, InboundMailStatus.NeedsReview, channel: BookingChannel.Sms);
        await AddAsync(spa, mail);

        var response = await spa.Client.GetAsync($"/api/customers/{spa.Customer.Id}/history/pdf", Ct);
        response.EnsureSuccessStatusCode();

        Assert.Contains(mail.Subject, PdfText.Text(await response.Content.ReadAsByteArrayAsync(Ct)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Eine_geleerte_Nachricht_laesst_sich_nicht_zurueckholen_oeffnen_oder_erneut_verarbeiten()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        (InboundMail Mail, string Action)[] cases =
        [
            (Erased(InboundMailStatus.Ignored), "reopen"),
            (Erased(InboundMailStatus.SortedOut), "restore"),
            (Erased(InboundMailStatus.Failed), "retry"),
            (Erased(InboundMailStatus.NeedsReview, heldAsPortal: true), "as-request"),
        ];
        await AddAsync(spa, [.. cases.Select(c => c.Mail)]);

        foreach (var (mail, action) in cases)
        {
            var response = await spa.Client.PostAsync($"/api/inbox/{mail.Id}/{action}", null, Ct);

            Assert.Equal((action, HttpStatusCode.BadRequest), (action, response.StatusCode));
            var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Ct);
            Assert.Equal(["Der Inhalt dieser Nachricht ist gelöscht. Sie lässt sich nicht mehr bearbeiten."], problem!.Errors["status"]);
            Assert.Equal(mail.Status, (await LoadAsync(spa, mail.Id)).Status);
        }
    }

    private static InboundMail Erased(InboundMailStatus status, bool heldAsPortal = false) => new()
    {
        MessageId = $"m-{Guid.NewGuid():N}",
        From = "",
        To = "spa@example.at",
        Subject = "",
        Body = "",
        ReceivedAt = LongAgo,
        Status = status,
        HeldAsPortal = heldAsPortal,
    };

    private static InboundMail Mail(string from, DateTimeOffset receivedAt, InboundMailStatus status, Guid? customerId = null, BookingChannel channel = BookingChannel.Email) => new()
    {
        MessageId = $"m-{Guid.NewGuid():N}",
        Channel = channel,
        From = from,
        FromName = "Absender",
        To = "spa@example.at",
        Subject = "Betreff 4711",
        Body = "Text der Nachricht",
        Summary = "Kurzfassung",
        GuestLastName = "Nachname",
        ReceivedAt = receivedAt,
        ProcessedAt = receivedAt,
        Status = status,
        CustomerId = customerId,
    };

    private async Task InTenantAsync(TestSpa spa, Func<AispaDbContext, Task> action)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        await action(scope.ServiceProvider.GetRequiredService<AispaDbContext>());
    }

    private Task AddAsync(TestSpa spa, params InboundMail[] mails) => InTenantAsync(spa, async db =>
    {
        db.InboundMails.AddRange(mails);
        await db.SaveChangesAsync(Ct);
    });

    private Task ContactAsync(TestSpa spa, Guid customerId, string? email, string phone) => InTenantAsync(spa, async db =>
    {
        var customer = await db.Customers.FirstAsync(c => c.Id == customerId, Ct);
        (customer.Email, customer.Phone) = (email, phone);
        await db.SaveChangesAsync(Ct);
    });

    private async Task<InboundMail> LoadAsync(TestSpa spa, Guid mailId)
    {
        InboundMail? mail = null;
        await InTenantAsync(spa, async db => mail = await db.InboundMails.AsNoTracking().FirstAsync(m => m.Id == mailId, Ct));
        return mail!;
    }

    private Task<int> CleanupAsync() => fixture.Factory.Services.GetRequiredService<InboundMailCleanup>().RunOnceAsync(DateTimeOffset.UtcNow, Ct);

    private static async Task AnonymizeAsync(TestSpa spa) =>
        Assert.Equal(HttpStatusCode.NoContent, (await spa.Client.PostAsync($"/api/customers/{spa.Customer.Id}/anonymize", null, Ct)).StatusCode);
}
