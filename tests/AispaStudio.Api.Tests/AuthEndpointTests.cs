using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

public sealed class AuthEndpointTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Me_ohne_Anmeldung_liefert_401()
    {
        using var client = fixture.CreateClient();

        var response = await client.GetAsync("/api/auth/me", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Passkey_Anmeldeoptionen_enthalten_Challenge()
    {
        using var client = fixture.CreateClient();

        var response = await client.PostAsync("/api/auth/passkey/request-options", null, Ct);

        response.EnsureSuccessStatusCode();
        using var options = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.False(string.IsNullOrEmpty(options.RootElement.GetProperty("challenge").GetString()));
    }

    [Fact]
    public async Task Angemeldete_Person_bekommt_Optionen_fuer_neuen_Passkey()
    {
        var cookie = await TestUsers.RegisterAsync(fixture, Ct);
        using var client = fixture.CreateClient(cookie);

        var me = await client.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct);
        var response = await client.PostAsync("/api/auth/passkey/creation-options", null, Ct);

        Assert.NotNull(me);
        Assert.Equal(0, me.PasskeyCount);
        response.EnsureSuccessStatusCode();
        using var options = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.Equal("Test Person", options.RootElement.GetProperty("user").GetProperty("displayName").GetString());
        Assert.False(string.IsNullOrEmpty(options.RootElement.GetProperty("challenge").GetString()));
    }

    [Fact]
    public async Task Anmeldung_ohne_vorherige_Optionen_wird_abgelehnt()
    {
        using var client = fixture.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/passkey/login", new PasskeyCredential("{}"), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Ungueltiger_Passkey_wird_bei_Anmeldung_abgelehnt()
    {
        using var optionsClient = fixture.CreateClient();
        var options = await optionsClient.PostAsync("/api/auth/passkey/request-options", null, Ct);
        var state = string.Join("; ", options.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]));
        using var client = fixture.CreateClient(state);

        var response = await client.PostAsJsonAsync("/api/auth/passkey/login", new PasskeyCredential("{}"), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Schriftgroesse_ist_je_Person_gespeichert_und_laesst_sich_zuruecksetzen()
    {
        using var client = await TestUsers.ClientAsync(fixture, Ct);
        using var other = await TestUsers.ClientAsync(fixture, Ct);

        Assert.Null((await Me(client)).TextSize);

        var set = await client.PutAsJsonAsync("/api/auth/me/text-size", new TextSizeChoice(TextSize.Large), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.NoContent, set.StatusCode);
        Assert.Equal(TextSize.Large, (await Me(client)).TextSize);
        Assert.Null((await Me(other)).TextSize);

        var reset = await client.PutAsJsonAsync("/api/auth/me/text-size", new TextSizeChoice(null), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        Assert.Null((await Me(client)).TextSize);

        using var anonymous = fixture.CreateClient();
        var denied = await anonymous.PutAsJsonAsync("/api/auth/me/text-size", new TextSizeChoice(TextSize.Large), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
    }

    [Theory]
    [InlineData("""{"textSize":"Gigantisch"}""")]
    [InlineData("""{"textSize":7}""")]
    public async Task Ungueltige_Schriftgroesse_wird_mit_400_abgelehnt(string body)
    {
        using var client = await TestUsers.ClientAsync(fixture, Ct);

        var response = await client.PutAsync("/api/auth/me/text-size", new StringContent(body, Encoding.UTF8, "application/json"), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null((await Me(client)).TextSize);
    }

    private static async Task<CurrentUser> Me(HttpClient client) =>
        (await client.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!;
}
