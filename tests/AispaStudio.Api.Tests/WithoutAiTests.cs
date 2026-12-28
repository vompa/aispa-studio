using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.MailIntake.Assistant;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AispaStudio.Api.Tests;

/// <summary>Ohne eingerichtete KI wird kein freier Text gelesen (T-341 P6).</summary>
public sealed class WithoutAiTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private WebApplicationFactory<Program> Host() => fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
    {
        services.RemoveAll<IAiJson>();
        services.AddSingleton<IBookingAssistant, TemplateBookingAssistant>();
    }));

    [Fact]
    public async Task Eine_eingegangene_Nachricht_geht_ungelesen_zur_Pruefung_an_die_Rezeption()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await using var host = Host();
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var mail = new InboundMail
        {
            MessageId = $"m-{Guid.NewGuid():N}",
            From = "gast@example.at",
            To = "spa@example.at",
            Subject = "Termin",
            Body = "Ich hätte gerne eine Massage am 01.03.2027 um 10 Uhr.",
            ReceivedAt = DateTimeOffset.UtcNow,
        };
        db.InboundMails.Add(mail);
        await db.SaveChangesAsync(Ct);

        await scope.ServiceProvider.GetRequiredService<MailIntakeProcessor>().ProcessAsync(mail.Id, Ct);

        Assert.Equal((InboundMailStatus.NeedsReview, MailIntakeProcessor.NoAiNote), (mail.Status, mail.Note));
    }

    [Fact]
    public async Task Die_Online_Buchung_bietet_kein_Freitextfeld_und_nimmt_keinen_Wunsch_an()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await using var host = Host();
        using var anonymous = host.CreateClient();
        anonymous.DefaultRequestHeaders.Add("X-Aispa-Spa", spa.TenantId.ToString());

        var locations = await anonymous.GetFromJsonAsync<List<OnlineLocation>>("/api/online/locations", TestSpa.Json, Ct);
        var response = await anonymous.PostAsJsonAsync($"/api/online/locations/{spa.Location.Id}/assistant",
            new OnlineAssistantQuestion("Massage am 01.03.2027?"), TestSpa.Json, Ct);

        Assert.All(locations!, l => Assert.False(l.FreeTextWish));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
