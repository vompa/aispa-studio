using System.Net;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>Zuletzt geöffnete Kundenkarten je Benutzer (T-288): Reihenfolge, Höchstzahl und fremde Gäste.</summary>
public sealed class CustomerRecentTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Task<HttpResponseMessage> OpenAsync(TestSpa spa, Guid customerId) =>
        spa.Client.PostAsync($"/api/customers/{customerId}/opened", null, Ct);

    [Fact]
    public async Task Die_zuletzt_geoeffnete_Karte_steht_zuerst_und_erneutes_Oeffnen_holt_sie_nach_vorn()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var other = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Zoe", "Zweite", null, null, null, null), Ct);
        await OpenAsync(spa, spa.Customer.Id);
        await OpenAsync(spa, other.Id);
        await OpenAsync(spa, spa.Customer.Id);

        var recent = await spa.GetAsync<List<CustomerDto>>("/api/customers/recent", Ct);

        Assert.Equal([spa.Customer.Id, other.Id], recent.Select(c => c.Id));
    }

    [Fact]
    public async Task Es_kommen_hoechstens_fuenf_Karten_zurueck_die_juengsten()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var opened = new List<Guid>();
        for (var i = 0; i < 7; i++)
        {
            var guest = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput($"Gast{i}", "Reihe", null, null, null, null), Ct);
            await OpenAsync(spa, guest.Id);
            opened.Add(guest.Id);
        }

        var recent = await spa.GetAsync<List<CustomerDto>>("/api/customers/recent", Ct);

        Assert.Equal(opened.AsEnumerable().Reverse().Take(5), recent.Select(c => c.Id));
    }

    [Fact]
    public async Task Ein_Gast_eines_anderen_Spas_wird_nicht_gemerkt()
    {
        var a = await TestSpa.CreateAsync(fixture, Ct);
        var b = await TestSpa.CreateAsync(fixture, Ct);

        var response = await OpenAsync(b, a.Customer.Id);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await b.GetAsync<List<CustomerDto>>("/api/customers/recent", Ct));
    }
}
