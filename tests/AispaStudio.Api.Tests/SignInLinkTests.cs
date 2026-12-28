using System.Net;
using System.Text.RegularExpressions;
using AispaStudio.Api.Data;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Neuer Anmeldelink für Mitarbeitende, die ihren Passkey verloren haben (T-476).</summary>
public sealed class SignInLinkTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Email() => $"link-{Guid.NewGuid():N}@aispa.test";

    /// <summary>Einladen und annehmen; liefert das Konto und das Cookie seiner Sitzung.</summary>
    private async Task<(CurrentUser User, string Cookie, string Email)> JoinAsync(
        TestSpa spa, StaffRole role = StaffRole.Reception, bool amountReports = false)
    {
        var email = Email();
        var created = await spa.PostAsync<InvitationCreated>("/api/staff/invitations",
            new InvitationInput(email, "Rita Rezeption", role, false, [spa.Location.Id], null, AmountReports: amountReports), Ct);
        using var browser = fixture.CreateClient();
        var accepted = await browser.PostAsync($"/api/auth/invitations/{created.Token}/accept", null, Ct);
        return (await TestSpa.ReadAsync<CurrentUser>(accepted, Ct), CookieOf(accepted), email);
    }

    private static string CookieOf(HttpResponseMessage response) =>
        string.Join("; ", response.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]));

    private static Task<InvitationCreated> IssueAsync(TestSpa spa, string userId) =>
        spa.PostAsync<InvitationCreated>($"/api/staff/{userId}/sign-in-link", new { }, Ct);

    [Fact]
    public async Task Given_Passkey_verloren_When_die_Leitung_einen_Anmeldelink_ausstellt_Then_meldet_sich_dasselbe_Konto_neu_an_und_Altes_endet()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (user, oldCookie, email) = await JoinAsync(spa);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AispaUser>>();
            await users.AddOrUpdatePasskeyAsync((await users.FindByIdAsync(user.Id))!,
                new UserPasskeyInfo(Guid.NewGuid().ToByteArray(), [1], DateTimeOffset.UtcNow, 0, null, true, false, false, [1], [1]));
        }

        // Die Sackgasse: eine zweite Einladung an dieselbe Adresse gibt es nicht.
        var secondInvitation = await spa.Client.PostAsJsonAsync("/api/staff/invitations",
            new InvitationInput(email, "Rita Rezeption", StaffRole.Reception, false, [spa.Location.Id], null), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, secondInvitation.StatusCode);

        var replaced = await IssueAsync(spa, user.Id);
        var link = await IssueAsync(spa, user.Id);
        Assert.True(link.Invitation.ExpiresAt <= DateTimeOffset.UtcNow.AddHours(25));
        using var browser = fixture.CreateClient();
        var outdated = await browser.PostAsync($"/api/auth/invitations/{replaced.Token}/accept", null, Ct);
        var accepted = await browser.PostAsync($"/api/auth/invitations/{link.Token}/accept", null, Ct);
        var again = await browser.PostAsync($"/api/auth/invitations/{link.Token}/accept", null, Ct);

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.OK, HttpStatusCode.NotFound), (outdated.StatusCode, accepted.StatusCode, again.StatusCode));
        var renewed = await TestSpa.ReadAsync<CurrentUser>(accepted, Ct);
        Assert.Equal((user.Id, StaffRole.Reception), (renewed.Id, renewed.Access!.Role));
        Assert.Equal([spa.Location.Id], renewed.Access.LocationIds);
        var member = Assert.Single(await spa.GetAsync<List<StaffMemberDto>>("/api/staff", Ct), m => m.UserId == user.Id);
        Assert.Equal(0, member.PasskeyCount);

        // Sofort, ohne auf die Prüfung der Sitzung zu warten: Das alte Gerät legt sich keinen neuen Zugang an.
        using var lost = fixture.CreateClient(oldCookie);
        using var renewedDevice = fixture.CreateClient(CookieOf(accepted));
        foreach (var path in new[] { "/api/auth/passkey/creation-options", "/api/auth/device-code" })
        {
            Assert.Equal(
                (HttpStatusCode.Unauthorized, HttpStatusCode.OK),
                ((await lost.PostAsync(path, null, Ct)).StatusCode, (await renewedDevice.PostAsync(path, null, Ct)).StatusCode));
        }

        // Alles Übrige erst, wenn die Sitzung wieder geprüft wird: sonst nach einer halben Stunde.
        await using var checking = fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero)));
        using var old = checking.CreateClient(new() { HandleCookies = false });
        old.DefaultRequestHeaders.Add("Cookie", oldCookie);
        using var fresh = checking.CreateClient(new() { HandleCookies = false });
        fresh.DefaultRequestHeaders.Add("Cookie", CookieOf(accepted));
        Assert.Equal(
            (HttpStatusCode.Unauthorized, HttpStatusCode.OK),
            ((await old.GetAsync("/api/auth/me", Ct)).StatusCode, (await fresh.GetAsync("/api/auth/me", Ct)).StatusCode));
    }

    /// <summary>Gilt auch für künftige Endpunkte: Sie stehen in dieser Liste, ohne dass jemand sie einträgt.</summary>
    [Fact]
    public async Task Given_neuer_Anmeldelink_eingeloest_When_die_alte_Sitzung_etwas_aendern_will_Then_lehnt_jeder_Endpunkt_ab()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (user, oldCookie, _) = await JoinAsync(spa, StaffRole.Manager);
        await RenewAsync(spa, user.Id);

        var changing = fixture.Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<IAuthorizeData>() is not null && e.Metadata.GetMetadata<IAllowAnonymous>() is null)
            .SelectMany(e => (e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [])
                .Where(m => m is "POST" or "PUT" or "PATCH" or "DELETE")
                .Select(m => (Method: new HttpMethod(m), Route: e.RoutePattern.RawText!)))
            .ToList();
        var accepted = new List<string>();
        foreach (var (method, route) in changing)
        {
            var path = Regex.Replace(route, @"\{[^}]+\}", p => p.Value.Contains(":int", StringComparison.Ordinal) || p.Value.Contains(":long", StringComparison.Ordinal) ? "1" : Guid.NewGuid().ToString());
            using var lost = fixture.CreateClient(oldCookie);
            using var request = new HttpRequestMessage(method, "/" + path.TrimStart('/'));
            var status = (await lost.SendAsync(request, Ct)).StatusCode;
            if (status != HttpStatusCode.Unauthorized)
            {
                accepted.Add($"{method} {route}: {(int)status}");
            }
        }

        Assert.Contains(changing, c => c.Route.Contains("channel/staff-app", StringComparison.Ordinal));
        Assert.True(accepted.Count == 0, string.Join(Environment.NewLine, accepted));
    }

    [Fact]
    public async Task Given_PIN_Sitzung_am_Empfang_When_ein_neuer_Anmeldelink_eingeloest_ist_Then_endet_sie_sofort()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (user, cookie, _) = await JoinAsync(spa);
        using var member = fixture.CreateClient(cookie);
        Assert.Equal(HttpStatusCode.NoContent, (await member.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin("2580"), TestSpa.Json, Ct)).StatusCode);
        var registered = await spa.Client.PostAsJsonAsync("/api/auth/shared-device", new SharedDeviceInput("Empfang", spa.Location.Id), TestSpa.Json, Ct);
        using var device = fixture.CreateClient(CookieOf(registered));
        var switched = await device.PostAsJsonAsync("/api/auth/quick-switch", new QuickSwitchRequest(user.Id, "2580"), TestSpa.Json, Ct);
        using var reception = fixture.CreateClient(CookieOf(switched));
        Assert.Equal(HttpStatusCode.OK, (await reception.GetAsync("/api/auth/me", Ct)).StatusCode);

        await RenewAsync(spa, user.Id);

        using var later = fixture.CreateClient(CookieOf(switched));
        Assert.Equal(HttpStatusCode.Unauthorized, (await later.GetAsync("/api/auth/me", Ct)).StatusCode);
    }

    [Fact]
    public async Task Given_mehrere_gleichzeitig_ausgestellte_Links_When_alle_eingeloest_werden_Then_gilt_nur_einer()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (user, _, _) = await JoinAsync(spa);

        var links = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => IssueAsync(spa, user.Id)));
        var answers = new List<HttpStatusCode>();
        using var browser = fixture.CreateClient();
        foreach (var link in links)
        {
            answers.Add((await browser.PostAsync($"/api/auth/invitations/{link.Token}/accept", null, Ct)).StatusCode);
        }

        Assert.Single(answers, HttpStatusCode.OK);
    }

    private async Task RenewAsync(TestSpa spa, string userId)
    {
        var link = await IssueAsync(spa, userId);
        using var browser = fixture.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await browser.PostAsync($"/api/auth/invitations/{link.Token}/accept", null, Ct)).StatusCode);
    }

    [Fact]
    public async Task Given_Konto_mit_mehr_Rechten_als_die_ausstellende_Person_vergeben_darf_When_sie_einen_Link_will_Then_abgelehnt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var owner = await spa.GetAsync<CurrentUser>("/api/auth/me", Ct);
        var salzburg = await spa.CreateLocationAsync("Salzburg", [DayOfWeek.Monday], Ct);
        var (manager, managerCookie, _) = await JoinAsync(spa, StaffRole.Manager);
        var (withAmounts, receptionCookie, _) = await JoinAsync(spa, amountReports: true);
        var (plain, _, _) = await JoinAsync(spa);
        var other = await spa.PostAsync<InvitationCreated>("/api/staff/invitations",
            new InvitationInput(Email(), "Olga Ort", StaffRole.Reception, false, [salzburg.Id], null), Ct);
        using var anonymous = fixture.CreateClient();
        var elsewhere = await TestSpa.ReadAsync<CurrentUser>(await anonymous.PostAsync($"/api/auth/invitations/{other.Token}/accept", null, Ct), Ct);
        using var asManager = fixture.CreateClient(managerCookie);
        using var asReception = fixture.CreateClient(receptionCookie);

        async Task<HttpStatusCode> Issue(HttpClient client, string userId) =>
            (await client.PostAsync($"/api/staff/{userId}/sign-in-link", null, Ct)).StatusCode;

        Assert.Equal(HttpStatusCode.NotFound, await Issue(asManager, owner.Id));
        Assert.Equal(HttpStatusCode.NotFound, await Issue(asManager, elsewhere.Id));
        // „Berichte mit Beträgen“ vergibt nur Inhaber oder Manager; über den Link käme die Standortleitung selbst daran.
        Assert.Equal(HttpStatusCode.Forbidden, await Issue(asManager, withAmounts.Id));
        Assert.Equal(HttpStatusCode.Forbidden, await Issue(asManager, manager.Id));
        Assert.Equal(HttpStatusCode.Forbidden, await Issue(asReception, plain.Id));
        Assert.Equal(HttpStatusCode.Created, await Issue(asManager, plain.Id));
    }

    [Fact]
    public async Task Given_gesperrter_Zugang_When_Link_ausgestellt_oder_eingeloest_wird_Then_abgelehnt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (user, _, _) = await JoinAsync(spa);
        var link = await IssueAsync(spa, user.Id);
        var access = new StaffAccessInput(StaffRole.Reception, false, [spa.Location.Id], null, false);
        await spa.PutAsync<StaffMemberDto>($"/api/staff/{user.Id}", access, Ct);

        var whileLocked = await spa.Client.PostAsync($"/api/staff/{user.Id}/sign-in-link", null, Ct);
        await spa.PutAsync<StaffMemberDto>($"/api/staff/{user.Id}", access with { IsActive = true }, Ct);
        using var browser = fixture.CreateClient();
        var accepted = await browser.PostAsync($"/api/auth/invitations/{link.Token}/accept", null, Ct);

        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.NotFound), (whileLocked.StatusCode, accepted.StatusCode));
    }
}
