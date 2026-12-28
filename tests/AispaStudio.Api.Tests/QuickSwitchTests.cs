using System.Net;
using System.Security.Claims;
using System.Text.Json;
using AispaStudio.Api.Access;
using AispaStudio.Api.Data;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Schnellwechsel am Empfangsgerät: PIN gilt nur auf einem angemeldeten Gerät, nur am dessen Standort, und sperrt nach Fehlversuchen.</summary>
public sealed class QuickSwitchTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Wechsel_per_PIN_nur_am_angemeldeten_Empfangsgeraet_und_nur_fuer_Personen_mit_PIN()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var ownerCookie = await TestUsers.RegisterAsync(fixture, Ct, StaffRole.Owner, [spa.Location.Id]);
        using var owner = fixture.CreateClient(ownerCookie);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        using var therapist = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [spa.Location.Id]);
        var me = (await reception.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!;

        // Ohne Gerät: kein Wechsel, auch nicht mit richtiger PIN.
        var tooShort = await reception.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin("12"), TestSpa.Json, Ct);
        var sameDigits = await reception.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin("1111"), TestSpa.Json, Ct);
        var set = await reception.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin("2580"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, tooShort.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, sameDigits.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, set.StatusCode);
        Assert.True((await reception.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!.HasPin);

        using var stranger = fixture.CreateClient();
        var noDevice = await stranger.GetFromJsonAsync<QuickSwitchState>("/api/auth/quick-switch", TestSpa.Json, Ct);
        var noDeviceSwitch = await stranger.PostAsJsonAsync("/api/auth/quick-switch", new QuickSwitchRequest(me.Id, "2580"), TestSpa.Json, Ct);
        Assert.Null(noDevice!.Device);
        Assert.Equal(HttpStatusCode.Unauthorized, noDeviceSwitch.StatusCode);

        // Die Leitung meldet das Gerät an; die Therapeutin darf das nicht.
        var denied = await therapist.PostAsJsonAsync("/api/auth/shared-device", new SharedDeviceInput("Empfang", spa.Location.Id), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        var tooLong = await owner.PostAsJsonAsync("/api/auth/shared-device", new SharedDeviceInput("Empfang", spa.Location.Id, 600), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        var registered = await owner.PostAsJsonAsync("/api/auth/shared-device", new SharedDeviceInput("Empfang", spa.Location.Id, 3), TestSpa.Json, Ct);
        registered.EnsureSuccessStatusCode();
        var deviceCookie = registered.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]).Single(c => c.StartsWith("aispa.device=", StringComparison.Ordinal));

        using var device = fixture.CreateClient(deviceCookie);
        var state = await device.GetFromJsonAsync<QuickSwitchState>("/api/auth/quick-switch", TestSpa.Json, Ct);
        Assert.Equal("Empfang", state!.Device!.Name);
        Assert.Equal(spa.Location.Name, state.Device.LocationName);
        Assert.Equal(3, state.Device.IdleMinutes);
        // Nur wer eine PIN hat, steht zur Auswahl.
        Assert.Equal([me.Id], state.People.Select(p => p.UserId));

        var wrong = await device.PostAsJsonAsync("/api/auth/quick-switch", new QuickSwitchRequest(me.Id, "0000"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);

        var switched = await device.PostAsJsonAsync("/api/auth/quick-switch", new QuickSwitchRequest(me.Id, "2580"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.OK, switched.StatusCode);
        var authCookie = switched.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]).Single(c => c.StartsWith("aispa.auth=", StringComparison.Ordinal));
        using var asReception = fixture.CreateClient(authCookie);
        Assert.Equal(me.Id, (await asReception.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!.Id);

        // Gerät abmelden: danach gilt die PIN dort nicht mehr.
        using var ownerOnDevice = fixture.CreateClient($"{ownerCookie}; {deviceCookie}");
        var revoked = await ownerOnDevice.DeleteAsync("/api/auth/shared-device", Ct);
        Assert.Equal(HttpStatusCode.NoContent, revoked.StatusCode);
        var afterRevoke = await device.PostAsJsonAsync("/api/auth/quick-switch", new QuickSwitchRequest(me.Id, "2580"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, afterRevoke.StatusCode);
    }

    [Fact]
    public async Task Fuenf_Fehlversuche_sperren_die_PIN_und_ein_anderer_Standort_zaehlt_nicht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var other = await spa.CreateLocationAsync("Zweigstelle", [DayOfWeek.Monday], Ct);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        using var elsewhere = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [other.Id]);
        var me = (await reception.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!;
        var away = (await elsewhere.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!;
        (await reception.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin("4711"), TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        (await elsewhere.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin("4711"), TestSpa.Json, Ct)).EnsureSuccessStatusCode();

        var registered = await spa.Client.PostAsJsonAsync("/api/auth/shared-device", new SharedDeviceInput("Tablet Empfang", spa.Location.Id), TestSpa.Json, Ct);
        registered.EnsureSuccessStatusCode();
        using var device = fixture.CreateClient(registered.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]).Single(c => c.StartsWith("aispa.device=", StringComparison.Ordinal)));

        // Die Person des anderen Standorts steht nicht zur Auswahl und kommt auch mit richtiger PIN nicht hinein.
        var state = await device.GetFromJsonAsync<QuickSwitchState>("/api/auth/quick-switch", TestSpa.Json, Ct);
        Assert.DoesNotContain(state!.People, p => p.UserId == away.Id);
        var foreign = await device.PostAsJsonAsync("/api/auth/quick-switch", new QuickSwitchRequest(away.Id, "4711"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, foreign.StatusCode);

        for (var i = 0; i < 5; i++)
        {
            var wrong = await device.PostAsJsonAsync("/api/auth/quick-switch", new QuickSwitchRequest(me.Id, "9999"), TestSpa.Json, Ct);
            Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        }

        var locked = await device.PostAsJsonAsync("/api/auth/quick-switch", new QuickSwitchRequest(me.Id, "4711"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Locked, locked.StatusCode);
        Assert.Contains("Fehlversuche", await locked.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal(15, await LockedMinutesAsync(locked));

        // Dieselbe Restzeit beim Entsperren und bei der Freigabe; Versuche während der Sperre zählen nicht und verlängern sie nicht.
        var before = await AttemptsAsync(me.Id);
        var verify = await reception.PostAsJsonAsync("/api/auth/pin/verify", new QuickSwitchPin("4711"), TestSpa.Json, Ct);
        var approval = await reception.PutAsJsonAsync($"/api/customers/{spa.Customer.Id}/discount",
            new CustomerDiscountInput(30m, CustomerDiscountScope.All, new SupervisorApproval(me.Id, "9999")), TestSpa.Json, Ct);
        Assert.Equal((HttpStatusCode.Locked, 15), (verify.StatusCode, await LockedMinutesAsync(verify)));
        Assert.Equal((HttpStatusCode.Forbidden, 15), (approval.StatusCode, await LockedMinutesAsync(approval)));
        Assert.Equal(before, await AttemptsAsync(me.Id));

        // Eine neue PIN hebt die Sperre auf.
        (await reception.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin("1357"), TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        var again = await device.PostAsJsonAsync("/api/auth/quick-switch", new QuickSwitchRequest(me.Id, "1357"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);

        // Inhaber brauchen sechs Ziffern.
        var ownerShort = await spa.Client.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin("1234"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, ownerShort.StatusCode);
    }

    /// <summary>Gerät anmelden, PIN setzen, per PIN wechseln: liefert die normale Sitzung der Person und deren PIN-Sitzung am Empfangsgerät.</summary>
    private async Task<(HttpClient Normal, HttpClient PinSession, string PinCookie)> PinSessionAsync(StaffRole role = StaffRole.Reception, string pin = "2580")
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var normal = await TestUsers.ClientAsync(fixture, Ct, role, [spa.Location.Id]);
        var me = (await normal.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!;
        (await normal.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin(pin), TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        var registered = await spa.Client.PostAsJsonAsync("/api/auth/shared-device", new SharedDeviceInput("Empfang", spa.Location.Id), TestSpa.Json, Ct);
        registered.EnsureSuccessStatusCode();
        using var device = fixture.CreateClient(registered.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]).Single(c => c.StartsWith("aispa.device=", StringComparison.Ordinal)));
        var switched = await device.PostAsJsonAsync("/api/auth/quick-switch", new QuickSwitchRequest(me.Id, pin), TestSpa.Json, Ct);
        switched.EnsureSuccessStatusCode();
        var cookie = switched.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]).Single(c => c.StartsWith("aispa.auth=", StringComparison.Ordinal));
        return (normal, fixture.CreateClient(cookie), cookie);
    }

    [Fact]
    public async Task PIN_Sitzung_erzeugt_keinen_Code_fuer_die_Windows_App_normale_Sitzung_schon()
    {
        var (normal, pinSession, _) = await PinSessionAsync();
        using var normalSession = normal;
        using var pinOnly = pinSession;

        Assert.Equal(HttpStatusCode.OK, (await normal.PostAsync("/api/auth/device-code", null, Ct)).StatusCode);
        var denied = await pinSession.PostAsync("/api/auth/device-code", null, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Contains("Am Empfangsgerät nicht möglich", await denied.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PIN_Sitzung_aendert_weder_PIN_noch_Passkey()
    {
        var (normal, pinSession, _) = await PinSessionAsync();
        using var normalSession = normal;
        using var pinOnly = pinSession;

        Assert.Equal(HttpStatusCode.Forbidden, (await pinSession.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin("1357"), TestSpa.Json, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await pinSession.DeleteAsync("/api/auth/pin", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await pinSession.PostAsync("/api/auth/passkey/creation-options", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await normal.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin("1357"), TestSpa.Json, Ct)).StatusCode);
    }

    [Fact]
    public async Task Nach_dem_Wechsel_in_die_Mitarbeiter_App_bleibt_die_Sperre()
    {
        var (normal, pinSession, _) = await PinSessionAsync();
        using var normalSession = normal;
        using var pinOnly = pinSession;

        var switched = await pinSession.PostAsync("/api/auth/channel/staff-app", null, Ct);
        Assert.Equal(HttpStatusCode.OK, switched.StatusCode);
        var cookie = switched.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]).Single(c => c.StartsWith("aispa.auth=", StringComparison.Ordinal));
        using var app = fixture.CreateClient(cookie);
        Assert.Equal(HttpStatusCode.Forbidden, (await app.PostAsync("/api/auth/passkey/creation-options", null, Ct)).StatusCode);
    }

    [Fact]
    public async Task PIN_Sitzung_legt_keine_Zugaenge_an_und_aendert_keine()
    {
        var (normal, pinSession, _) = await PinSessionAsync(StaffRole.Manager, "258036");
        using var normalSession = normal;
        using var pinOnly = pinSession;
        var me = (await normal.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!;
        var invitation = new InvitationInput($"neu-{Guid.NewGuid():N}@aispa.test", "Nora Neu", StaffRole.Reception, false, me.Access!.LocationIds, null);

        Assert.Equal(HttpStatusCode.Forbidden, (await pinSession.PostAsJsonAsync("/api/staff/invitations", invitation, TestSpa.Json, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await pinSession.PutAsJsonAsync($"/api/staff/{me.Id}", new { }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await pinSession.GetAsync("/api/staff", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await normal.PostAsJsonAsync("/api/staff/invitations", invitation, TestSpa.Json, Ct)).StatusCode);
    }

    [Fact]
    public async Task PIN_Sitzung_meldet_das_Empfangsgeraet_weder_neu_an_noch_ab()
    {
        var (normal, pinSession, _) = await PinSessionAsync(StaffRole.Manager, "258036");
        using var normalSession = normal;
        using var pinOnly = pinSession;

        var locationId = (await normal.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!.Access!.LocationIds[0];

        Assert.Equal(HttpStatusCode.Forbidden, (await pinSession.PostAsJsonAsync("/api/auth/shared-device", new SharedDeviceInput("Zweites Gerät", locationId), TestSpa.Json, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await pinSession.DeleteAsync("/api/auth/shared-device", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await normal.PostAsJsonAsync("/api/auth/shared-device", new SharedDeviceInput("Zweites Gerät", locationId), TestSpa.Json, Ct)).StatusCode);
    }

    [Fact]
    public async Task Cookie_Erneuerung_behaelt_das_Kennzeichen_der_PIN_Sitzung()
    {
        var current = new ClaimsPrincipal(new ClaimsIdentity([new Claim(QuickSwitch.SessionClaimType, QuickSwitch.SessionClaimValue)], "test"));
        var renewed = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "rita")], "test"));

        await Channels.KeepChannelOnRefresh(new SecurityStampRefreshingPrincipalContext { CurrentPrincipal = current, NewPrincipal = renewed });

        Assert.True(QuickSwitch.IsQuickSwitchSession(renewed));
    }

    [Theory]
    [InlineData(StaffRole.Reception, "258", HttpStatusCode.BadRequest)]
    [InlineData(StaffRole.Reception, "2580", HttpStatusCode.NoContent)]
    [InlineData(StaffRole.Reception, "258036", HttpStatusCode.NoContent)]
    [InlineData(StaffRole.Reception, "2580369", HttpStatusCode.BadRequest)]
    [InlineData(StaffRole.GeneralManager, "25803", HttpStatusCode.BadRequest)]
    [InlineData(StaffRole.GeneralManager, "258036", HttpStatusCode.NoContent)]
    [InlineData(StaffRole.GeneralManager, "2580369", HttpStatusCode.BadRequest)]
    public async Task PIN_festlegen_nimmt_vier_bis_sechs_Ziffern_und_von_der_Leitung_genau_sechs(StaffRole role, string pin, HttpStatusCode expected)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var person = await TestUsers.ClientAsync(fixture, Ct, role, [spa.Location.Id]);

        var set = await person.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin(pin), TestSpa.Json, Ct);

        Assert.Equal(expected, set.StatusCode);
    }

    [Fact]
    public async Task Listen_und_eigenes_Profil_nennen_die_Laenge_der_PIN()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var manager = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Manager, [spa.Location.Id]);
        var withoutPin = (await manager.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!;
        // Zweimal festlegen: Auch das Ändern schreibt die neue Länge.
        (await manager.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin("2580"), TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        (await manager.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin("25803"), TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        using var device = await DeviceAsync(spa);

        Assert.Null(withoutPin.PinLength);
        Assert.Equal((true, 5), await ProfileAsync());
        Assert.Equal([5, 5, 5], await ListedLengthsAsync());

        // PIN von früher mit acht Ziffern und ohne gespeicherte Länge: Sie gilt weiter, die Länge bleibt offen.
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var hash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<AispaUser>>().HashPassword(new AispaUser { DisplayName = "" }, "25803691");
            await scope.ServiceProvider.GetRequiredService<AispaDbContext>().Set<StaffPin>().IgnoreQueryFilters()
                .Where(p => p.UserId == withoutPin.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Length, (int?)null).SetProperty(p => p.PinHash, hash), Ct);
        }

        Assert.Equal((true, null), await ProfileAsync());
        Assert.Equal([null, null, null], await ListedLengthsAsync());
        var switched = await device.PostAsJsonAsync("/api/auth/quick-switch", new QuickSwitchRequest(withoutPin.Id, "25803691"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.OK, switched.StatusCode);

        async Task<(bool, int?)> ProfileAsync()
        {
            var me = (await manager.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!;
            return (me.HasPin, me.PinLength);
        }

        async Task<int?[]> ListedLengthsAsync()
        {
            var state = (await device.GetFromJsonAsync<QuickSwitchState>("/api/auth/quick-switch", TestSpa.Json, Ct))!;
            var discount = await spa.GetAsync<List<QuickSwitchPerson>>($"/api/pos/approvers?locationId={spa.Location.Id}", Ct);
            var rooms = await spa.GetAsync<List<QuickSwitchPerson>>($"/api/locations/{spa.Location.Id}/room-approvers", Ct);
            return [Assert.Single(state.People).PinLength, Assert.Single(discount).PinLength, Assert.Single(rooms).PinLength];
        }
    }

    [Fact]
    public async Task Nach_der_Befoerderung_zur_Leitung_gilt_eine_kurze_PIN_nicht_mehr_bis_sechs_Ziffern_festgelegt_sind()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var promoted = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        using var device = await DeviceAsync(spa);
        var me = (await promoted.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!;
        (await promoted.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin("2580"), TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        await spa.PutAsync<StaffMemberDto>($"/api/staff/{me.Id}", new StaffAccessInput(StaffRole.GeneralManager, true, [], null, true), Ct);

        // Mit der richtigen, aber zu kurzen PIN: überall dieselbe Antwort wie ohne PIN, und kein Versuch wird gezählt.
        var profile = (await promoted.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!;
        Assert.Equal((false, null), (profile.HasPin, profile.PinLength));
        Assert.Equal(HttpStatusCode.Conflict, await VerifyAsync(promoted, "2580"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await SwitchAsync("2580")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ApproveAsync("2580")).StatusCode);
        Assert.Empty(await ListedAsync());
        Assert.Equal((0, null), await AttemptsAsync(me.Id));

        // Voll angemeldet legt die Person sechs Ziffern fest; danach gilt die PIN wieder überall.
        (await promoted.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin("258036"), TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        Assert.True((await promoted.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!.HasPin);
        Assert.Equal(HttpStatusCode.NoContent, await VerifyAsync(promoted, "258036"));
        Assert.Equal(HttpStatusCode.OK, (await SwitchAsync("258036")).StatusCode);
        Assert.True((await ApproveAsync("258036")).IsSuccessStatusCode);
        Assert.Equal([me.Id, me.Id, me.Id], await ListedAsync());

        Task<HttpResponseMessage> SwitchAsync(string pin) =>
            device.PostAsJsonAsync("/api/auth/quick-switch", new QuickSwitchRequest(me.Id, pin), TestSpa.Json, Ct);

        Task<HttpResponseMessage> ApproveAsync(string pin) => reception.PutAsJsonAsync($"/api/customers/{spa.Customer.Id}/discount",
            new CustomerDiscountInput(30m, CustomerDiscountScope.All, new SupervisorApproval(me.Id, pin)), TestSpa.Json, Ct);

        async Task<string[]> ListedAsync()
        {
            var state = (await device.GetFromJsonAsync<QuickSwitchState>("/api/auth/quick-switch", TestSpa.Json, Ct))!;
            var discount = await spa.GetAsync<List<QuickSwitchPerson>>($"/api/pos/approvers?locationId={spa.Location.Id}", Ct);
            var rooms = await spa.GetAsync<List<QuickSwitchPerson>>($"/api/locations/{spa.Location.Id}/room-approvers", Ct);
            return [.. state.People.Concat(discount).Concat(rooms).Select(p => p.UserId)];
        }
    }

    [Fact]
    public async Task Nach_der_Befoerderung_zur_Standortleitung_gilt_die_kurze_PIN_weiter()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var promoted = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        using var device = await DeviceAsync(spa);
        var me = (await promoted.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!;
        (await promoted.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin("2580"), TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        await spa.PutAsync<StaffMemberDto>($"/api/staff/{me.Id}", new StaffAccessInput(StaffRole.Manager, false, [spa.Location.Id], null, true), Ct);

        var approval = await reception.PutAsJsonAsync($"/api/customers/{spa.Customer.Id}/discount",
            new CustomerDiscountInput(30m, CustomerDiscountScope.All, new SupervisorApproval(me.Id, "2580")), TestSpa.Json, Ct);
        var switched = await device.PostAsJsonAsync("/api/auth/quick-switch", new QuickSwitchRequest(me.Id, "2580"), TestSpa.Json, Ct);

        Assert.True((await promoted.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!.HasPin);
        Assert.Equal(HttpStatusCode.NoContent, await VerifyAsync(promoted, "2580"));
        Assert.True(approval.IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.OK, switched.StatusCode);
    }

    [Theory]
    [InlineData("verify", "25803691", HttpStatusCode.NoContent, HttpStatusCode.Unauthorized)]
    [InlineData("switch", "25803691", HttpStatusCode.OK, HttpStatusCode.Unauthorized)]
    [InlineData("approve", "25803691", HttpStatusCode.OK, HttpStatusCode.Forbidden)]
    [InlineData("verify", "2580", HttpStatusCode.Conflict, HttpStatusCode.Unauthorized)]
    [InlineData("switch", "2580", HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized)]
    [InlineData("approve", "2580", HttpStatusCode.Forbidden, HttpStatusCode.Forbidden)]
    public async Task PIN_der_Leitung_ohne_gespeicherte_Laenge_gilt_nur_mit_mindestens_sechs_Ziffern(string door, string pin, HttpStatusCode expected, HttpStatusCode wrong)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var manager = await TestUsers.ClientAsync(fixture, Ct, StaffRole.GeneralManager, [spa.Location.Id]);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        using var device = await DeviceAsync(spa);
        var me = (await manager.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!;
        (await manager.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin("258036"), TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var hash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<AispaUser>>().HashPassword(new AispaUser { DisplayName = "" }, pin);
            await scope.ServiceProvider.GetRequiredService<AispaDbContext>().Set<StaffPin>().IgnoreQueryFilters()
                .Where(p => p.UserId == me.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Length, (int?)null).SetProperty(p => p.PinHash, hash), Ct);
        }

        // Eine falsche Eingabe derselben Länge zählt wie immer.
        Assert.Equal(wrong, await EnterAsync(pin[..^1] + "9"));
        Assert.Equal(1, (await AttemptsAsync(me.Id)).Failed);

        Assert.Equal(expected, await EnterAsync(pin));
        Assert.Equal((0, null), await AttemptsAsync(me.Id));

        // Die richtige, aber zu kurze PIN hält ihre Länge fest: Ab dann verhält sich das Konto überall wie ohne PIN.
        var tooShort = pin.Length < 6;
        Assert.Equal(tooShort ? pin.Length : null, await StoredLengthAsync());
        Assert.Equal(!tooShort, (await manager.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!.HasPin);

        async Task<HttpStatusCode> EnterAsync(string entered) => door switch
        {
            "verify" => await VerifyAsync(manager, entered),
            "switch" => (await device.PostAsJsonAsync("/api/auth/quick-switch", new QuickSwitchRequest(me.Id, entered), TestSpa.Json, Ct)).StatusCode,
            _ => (await reception.PutAsJsonAsync($"/api/customers/{spa.Customer.Id}/discount",
                new CustomerDiscountInput(30m, CustomerDiscountScope.All, new SupervisorApproval(me.Id, entered)), TestSpa.Json, Ct)).StatusCode,
        };

        async Task<int?> StoredLengthAsync()
        {
            await using var scope = fixture.Factory.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<AispaDbContext>().Set<StaffPin>().IgnoreQueryFilters().Where(p => p.UserId == me.Id).Select(p => p.Length).SingleAsync(Ct);
        }
    }

    [Fact]
    public async Task Personenliste_des_Empfangsgeraets_nennt_die_Kalenderfarbe()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var anna = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id], spa.Anna.Id);
        using var withoutEmployee = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        var annaId = (await anna.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!.Id;
        (await anna.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin("2580"), TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        (await withoutEmployee.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin("2580"), TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        using var device = await DeviceAsync(spa);

        var state = (await device.GetFromJsonAsync<QuickSwitchState>("/api/auth/quick-switch", TestSpa.Json, Ct))!;

        Assert.Equal(2, state.People.Count);
        Assert.Equal(spa.Anna.Color, state.People.Single(p => p.UserId == annaId).Color);
        Assert.Null(state.People.Single(p => p.UserId != annaId).Color);
    }

    [Fact]
    public async Task Eigene_PIN_pruefen_geht_auch_in_der_PIN_Sitzung_und_sperrt_nach_fuenf_Fehlversuchen()
    {
        var (normal, pinSession, _) = await PinSessionAsync();
        using var normalSession = normal;
        using var pinOnly = pinSession;

        Assert.Equal(HttpStatusCode.Unauthorized, await VerifyAsync(normal, "9999"));
        // Die richtige PIN setzt die Fehlversuche zurück.
        Assert.Equal(HttpStatusCode.NoContent, await VerifyAsync(normal, "2580"));
        Assert.Equal(HttpStatusCode.NoContent, await VerifyAsync(pinSession, "2580"));

        // Beide Sitzungen zählen auf dieselbe PIN.
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await VerifyAsync(i % 2 == 0 ? normal : pinSession, "9999"));
        }

        Assert.Equal(HttpStatusCode.Locked, await VerifyAsync(normal, "2580"));
        Assert.Equal(HttpStatusCode.Locked, await VerifyAsync(pinSession, "2580"));
    }

    [Fact]
    public async Task Eigene_PIN_pruefen_braucht_eine_Anmeldung_und_eine_PIN()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        using var stranger = fixture.CreateClient();

        Assert.Equal(HttpStatusCode.Conflict, await VerifyAsync(reception, "2580"));
        Assert.Equal(HttpStatusCode.Unauthorized, await VerifyAsync(stranger, "2580"));
    }

    [Theory]
    [InlineData("/api/auth/quick-switch")]
    [InlineData("/api/auth/pin/verify")]
    public async Task Gleichzeitige_Anfragen_pruefen_hoechstens_fuenf_PINs(string route)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var person = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        var me = (await person.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!;
        (await person.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin("2580"), TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        using var device = await DeviceAsync(spa);

        var wrong = Enumerable.Range(0, 30).Select(i => SendAsync($"{9000 + i}")).ToArray();
        var rejected = 0;
        Task<HttpStatusCode>? right = null;
        await foreach (var answer in Task.WhenEach(wrong).WithCancellation(Ct))
        {
            if (await answer == HttpStatusCode.Unauthorized && ++rejected == QuickSwitch.MaxAttempts)
            {
                // Die richtige PIN mitten im Schwung, sobald fünf falsche geprüft sind.
                right = SendAsync("2580");
            }
        }

        var answers = await Task.WhenAll(wrong);

        Assert.Equal((5, 25, HttpStatusCode.Locked),
            (rejected, answers.Count(a => a == HttpStatusCode.Locked), await right!));

        async Task<HttpStatusCode> SendAsync(string pin) => route.EndsWith("verify", StringComparison.Ordinal)
            ? await VerifyAsync(person, pin)
            : (await device.PostAsJsonAsync(route, new QuickSwitchRequest(me.Id, pin), TestSpa.Json, Ct)).StatusCode;
    }

    /// <summary>Bricht die Anfrage ab, sobald die PIN als richtig geprüft ist: So endet auch ein Aufruf, den die App nach ihrem Zeitlimit aufgibt.</summary>
    private sealed class AbortAfterCheck : PasswordHasher<AispaUser>
    {
        public CancellationTokenSource Request { get; set; } = new();

        public override PasswordVerificationResult VerifyHashedPassword(AispaUser user, string hashedPassword, string providedPassword)
        {
            var result = base.VerifyHashedPassword(user, hashedPassword, providedPassword);
            Request.Cancel();
            return result;
        }
    }

    /// <summary>Der Testserver nimmt sonst an, dass die Anfrage keinen Rumpf hat.</summary>
    private sealed class WithBody : IHttpRequestBodyDetectionFeature
    {
        public bool CanHaveBody => true;
    }

    [Fact]
    public async Task Richtige_PIN_zaehlt_nicht_als_Fehlversuch_wenn_die_Anfrage_nach_der_Pruefung_abbricht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var personCookie = await TestUsers.RegisterAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        using var person = fixture.CreateClient(personCookie);
        var me = (await person.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!;
        (await person.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin("2580"), TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        using var device = await DeviceAsync(spa);
        var deviceCookie = device.DefaultRequestHeaders.GetValues("Cookie").Single();
        var hasher = new AbortAfterCheck();
        await using var host = fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IPasswordHasher<AispaUser>>(hasher)));

        var verified = await SendAndAbortAsync("/api/auth/pin/verify", new QuickSwitchPin("2580"), personCookie);
        var switched = await SendAndAbortAsync("/api/auth/quick-switch", new QuickSwitchRequest(me.Id, "2580"), deviceCookie);

        Assert.Equal((0, 0), (verified, switched));

        async Task<int> SendAndAbortAsync(string path, object body, string cookie)
        {
            using var request = hasher.Request = new CancellationTokenSource();
            var json = JsonSerializer.SerializeToUtf8Bytes(body, body.GetType(), TestSpa.Json);
            // Kehrt erst zurück, wenn der Endpunkt fertig ist, auch nach dem Abbruch.
            var answer = await host.Server.SendAsync(context =>
            {
                context.Request.Method = HttpMethods.Post;
                context.Request.Path = path;
                context.Request.Headers.Cookie = cookie;
                context.Request.ContentType = "application/json";
                context.Request.ContentLength = json.Length;
                context.Request.Body = new MemoryStream(json);
                context.Features.Set<IHttpRequestBodyDetectionFeature>(new WithBody());
                context.RequestAborted = request.Token;
            }, Ct);
            Assert.True(request.IsCancellationRequested, $"Die PIN wurde nicht geprüft (HTTP {answer.Response.StatusCode}).");
            return (await AttemptsAsync(me.Id)).Failed;
        }
    }

    private async Task<(int Failed, DateTimeOffset? LockedUntil)> AttemptsAsync(string userId)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var pin = await scope.ServiceProvider.GetRequiredService<AispaDbContext>().Set<StaffPin>().IgnoreQueryFilters().AsNoTracking().SingleAsync(p => p.UserId == userId, Ct);
        return (pin.FailedAttempts, pin.LockedUntil);
    }

    private static async Task<int?> LockedMinutesAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).TryGetProperty("lockedMinutes", out var minutes) ? minutes.GetInt32() : null;

    private static async Task<HttpStatusCode> VerifyAsync(HttpClient client, string pin) =>
        (await client.PostAsJsonAsync("/api/auth/pin/verify", new QuickSwitchPin(pin), TestSpa.Json, Ct)).StatusCode;

    /// <summary>Meldet ein Empfangsgerät am Standort des Spas an; der Client trägt nur das Geräte-Cookie.</summary>
    private async Task<HttpClient> DeviceAsync(TestSpa spa)
    {
        var registered = await spa.Client.PostAsJsonAsync("/api/auth/shared-device", new SharedDeviceInput("Empfang", spa.Location.Id), TestSpa.Json, Ct);
        registered.EnsureSuccessStatusCode();
        return fixture.CreateClient(registered.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]).Single(c => c.StartsWith("aispa.device=", StringComparison.Ordinal)));
    }
}
