using AispaStudio.Api.Online;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AispaStudio.Api.Tests;

/// <summary>Einwilligung am Anamnesebogen: Nur der Papierbogen wird fotografiert und von einem KI-Dienst gelesen (ADR 0008, Nachtrag).</summary>
public sealed class AnamnesisConsentTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Der_gedruckte_Bogen_nennt_den_KI_Dienst_nur_wenn_fuer_das_Spa_Claude_eingerichtet_ist()
    {
        var without = await PrintedConsentAsync(configuredKey: "");
        var with = await PrintedConsentAsync(configuredKey: "sk-" + "ant-" + "config-test-only-00000000wxyz");

        Assert.DoesNotContain("Anthropic", without, StringComparison.Ordinal);
        Assert.Contains("(Anthropic)", with, StringComparison.Ordinal);
    }

    private async Task<string> PrintedConsentAsync(string configuredKey)
    {
        await using var host = fixture.Factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("Ai:Provider", "Claude");
            b.UseSetting("Ai:Claude:ApiKey", configuredKey);
        });
        using var owner = host.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        owner.DefaultRequestHeaders.Add("Cookie", await TestUsers.RegisterAsync(fixture, Ct));
        var created = await owner.PostAsJsonAsync("/api/customers", new CustomerInput("Eva", "Muster", null, null, null, null), TestSpa.Json, Ct);
        var customer = await TestSpa.ReadAsync<CustomerDto>(created, Ct);
        var printed = await owner.PostAsJsonAsync($"/api/customers/{customer.Id}/anamnesis/paper", new AnamnesisLinkRequest(null, "de"), TestSpa.Json, Ct);
        return (await TestSpa.ReadAsync<AnamnesisPaperSheet>(printed, Ct)).Form.ConsentText;
    }

    [Theory]
    [InlineData("de")]
    [InlineData("en")]
    [InlineData("fr")]
    [InlineData("it")]
    public void Die_Einwilligung_auf_dem_Papierbogen_nennt_den_KI_Dienst_und_die_online_nicht(string language)
    {
        Assert.Contains("(Anthropic)", AnamnesisForm.Definition(language, namesAiService: true).ConsentText, StringComparison.Ordinal);
        Assert.DoesNotContain("Anthropic", AnamnesisForm.Definition(language).ConsentText, StringComparison.Ordinal);
    }
}
