using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>E-Mail-Adressen im Kundenstamm (T-277): Halbe Adressen wie „probe@“ lehnt der Server ab, ungewöhnliche gültige nimmt er an.</summary>
public sealed class CustomerEmailRuleTests(ApiFixture fixture)
{
    private static readonly string[] Valid =
        ["eva@example.at", "eva.muster+spa@mail.example.co.at", "o'brien@example.at", "jürgen@müller.example", "eva@intern", " eva@example.at "];

    private static readonly string[] Invalid =
        ["probe@", "@example.at", "probe", "eva@@example.at", "eva@example.at, max@example.at", "Eva <eva@example.at>"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Anlegen_und_weitere_Adressen_nehmen_gueltige_Adressen_an_und_lehnen_halbe_ab()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        foreach (var (email, expected) in Valid.Select(e => (e, HttpStatusCode.OK)).Concat(Invalid.Select(e => (e, HttpStatusCode.BadRequest))))
        {
            var created = await spa.Client.PostAsJsonAsync("/api/customers", new CustomerInput("Anna", $"Gruber{Guid.NewGuid():N}", email, null, null, null), TestSpa.Json, Ct);
            Assert.True(created.IsSuccessStatusCode == (expected == HttpStatusCode.OK), $"Anlegen „{email}“: {created.StatusCode}");
        }

        foreach (var email in Invalid)
        {
            var added = await spa.Client.PostAsJsonAsync($"/api/customers/{spa.Customer.Id}/emails", new CustomerEmailInput(email), TestSpa.Json, Ct);
            Assert.True(added.StatusCode == HttpStatusCode.BadRequest, $"Weitere Adresse „{email}“: {added.StatusCode}");
        }
    }

    [Fact]
    public async Task Eine_gespeicherte_halbe_Adresse_sperrt_andere_Aenderungen_nicht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            await scope.ServiceProvider.GetRequiredService<AispaDbContext>().Customers.Where(c => c.Id == spa.Customer.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.Email, "probe@"), Ct);
        }

        Task<HttpResponseMessage> Change(string email) => spa.Client.PutAsJsonAsync($"/api/customers/{spa.Customer.Id}",
            new CustomerInput(spa.Customer.FirstName, "Neuname", email, null, null, null), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.OK, (await Change("probe@")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Change("andere@")).StatusCode);
    }
}
