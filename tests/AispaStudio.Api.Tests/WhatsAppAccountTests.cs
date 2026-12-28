using System.Globalization;
using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.MailIntake.Channels;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>WhatsApp-Verbindungen je Spa (T-448).</summary>
public sealed class WhatsAppAccountTests(ApiFixture fixture)
{
    private const string Route = "/api/intake/whatsapp-accounts";
    private const string Token = "erfundenes-zugangstoken-123";
    private const string AppSecret = "erfundenes-app-geheimnis-456";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Anlegen_gibt_die_Verbindung_ohne_Zugaenge_mit_Webhook_und_Pruefschluessel_zurueck_und_speichert_keinen_Klartext()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        var response = await spa.Client.PostAsJsonAsync(Route, Input(), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain(Token, body, StringComparison.Ordinal);
        Assert.DoesNotContain(AppSecret, body, StringComparison.Ordinal);
        var account = (await response.Content.ReadFromJsonAsync<WhatsAppAccountDto>(TestSpa.Json, Ct))!;
        Assert.Equal((true, true, true), (account.HasAccessToken, account.HasAppSecret, account.Enabled));
        // Der Testserver steht auf localhost: keine Adresse, die ein Anbieter erreicht.
        Assert.Equal((null, false), (account.WebhookUrl, account.HasPublicAddress));
        Assert.Equal(43, account.VerifyToken!.Length);

        var stored = await StoredAsync(spa, account.Id);
        Assert.DoesNotContain(Token, stored.ProtectedAccessToken!, StringComparison.Ordinal);
        Assert.DoesNotContain(AppSecret, stored.ProtectedAppSecret!, StringComparison.Ordinal);
        Assert.DoesNotContain(account.VerifyToken, stored.ProtectedVerifyToken!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Die_Nummer_eines_anderen_Spas_wird_abgelehnt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var other = await TestSpa.CreateAsync(fixture, Ct);
        var input = Input();
        _ = await spa.PostAsync<WhatsAppAccountDto>(Route, input, Ct);

        // Andere Schreibweise derselben Nummer.
        var response = await other.Client.PostAsJsonAsync(Route, input with { PhoneNumber = "00" + input.PhoneNumber![1..] }, TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ValidationProblemDetails>(Ct);
        var error = Assert.Single(problem!.Errors);
        Assert.Equal("phoneNumber", error.Key);
        Assert.Equal("Diese Nummer ist schon verbunden.", Assert.Single(error.Value));
    }

    [Fact]
    public async Task Ein_Spa_sieht_und_aendert_nur_die_eigenen_Verbindungen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var other = await TestSpa.CreateAsync(fixture, Ct);
        var own = await spa.PostAsync<WhatsAppAccountDto>(Route, Input(), Ct);
        var foreign = await other.PostAsync<WhatsAppAccountDto>(Route, Input(), Ct);

        Assert.Equal(own.Id, Assert.Single(await spa.GetAsync<List<WhatsAppAccountDto>>(Route, Ct)).Id);
        Assert.Equal(HttpStatusCode.NotFound, (await spa.Client.PutAsJsonAsync($"{Route}/{foreign.Id}", Input(), TestSpa.Json, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await spa.Client.PutAsJsonAsync($"{Route}/{foreign.Id}/enabled", new MailboxEnabledInput(false), TestSpa.Json, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await spa.Client.DeleteAsync($"{Route}/{foreign.Id}", Ct)).StatusCode);

        Assert.False((await spa.PutAsync<WhatsAppAccountDto>($"{Route}/{own.Id}/enabled", new MailboxEnabledInput(false), Ct)).Enabled);
        Assert.Equal(HttpStatusCode.NoContent, (await spa.Client.DeleteAsync($"{Route}/{own.Id}", Ct)).StatusCode);
        Assert.Empty(await spa.GetAsync<List<WhatsAppAccountDto>>(Route, Ct));
        Assert.True(Assert.Single(await other.GetAsync<List<WhatsAppAccountDto>>(Route, Ct)).Enabled);
    }

    [Fact]
    public async Task Aendern_ohne_neues_Geheimnis_behaelt_das_gespeicherte()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var input = Input();
        var created = await spa.PostAsync<WhatsAppAccountDto>(Route, input, Ct);

        var changed = await spa.PutAsync<WhatsAppAccountDto>($"{Route}/{created.Id}",
            input with { Name = "Empfang", LocationId = spa.Location.Id, AccessToken = "", AppSecret = null }, Ct);

        Assert.Equal(("Empfang", spa.Location.Id, created.VerifyToken), (changed.Name, changed.LocationId, changed.VerifyToken));
        var stored = await StoredAsync(spa, created.Id);
        var secrets = fixture.Factory.Services.GetRequiredService<WhatsAppAccountSecrets>();
        Assert.Equal(Token, secrets.Unprotect(spa.TenantId, created.Id, stored.ProtectedAccessToken!));
        Assert.Equal(AppSecret, secrets.Unprotect(spa.TenantId, created.Id, stored.ProtectedAppSecret!));

        // Ein Wechsel des Anbieters braucht dessen Zugang.
        var twilio = input with { Provider = WhatsAppProvider.Twilio, AccountSid = "AC-erfunden", AccessToken = null };
        Assert.Equal(HttpStatusCode.BadRequest,
            (await spa.Client.PutAsJsonAsync($"{Route}/{created.Id}", twilio, TestSpa.Json, Ct)).StatusCode);
    }

    [Fact]
    public async Task Ohne_das_Recht_Firmendaten_pflegen_gibt_es_403()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var therapist = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [spa.Location.Id], spa.Anna.Id);

        Assert.Equal(HttpStatusCode.Forbidden, (await therapist.GetAsync(Route, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await therapist.PostAsJsonAsync(Route, Input(), TestSpa.Json, Ct)).StatusCode);
    }

    /// <summary>Jede Nummer nur einmal: sie ist über alle Spas der Testdatenbank eindeutig.</summary>
    private static WhatsAppAccountInput Input() =>
        new("Rezeption", null, WhatsAppProvider.Meta,
            "+43660" + Random.Shared.Next(1_000_000, 9_999_999).ToString(CultureInfo.InvariantCulture),
            "100200300", null, Token, AppSecret);

    private async Task<WhatsAppAccount> StoredAsync(TestSpa spa, Guid id)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        return await scope.ServiceProvider.GetRequiredService<AispaDbContext>().WhatsAppAccounts.AsNoTracking()
            .SingleAsync(a => a.Id == id, Ct);
    }
}
