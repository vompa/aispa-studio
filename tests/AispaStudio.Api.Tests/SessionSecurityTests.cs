using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using AispaStudio.Api.Access;
using AispaStudio.Api.Data;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace AispaStudio.Api.Tests;

/// <summary>Was aus einer Sitzung entsteht, endet mit ihr, und niemand vergibt Rechte, die er selbst nicht hat (T-476).</summary>
public sealed partial class SessionSecurityTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string CookieOf(HttpResponseMessage response) =>
        string.Join("; ", response.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]));

    private static HttpClient Client(WebApplicationFactory<Program> host, string? cookie = null)
    {
        var client = host.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        if (cookie is not null)
        {
            client.DefaultRequestHeaders.Add("Cookie", cookie);
        }

        return client;
    }

    private async Task<(string UserId, string Cookie)> JoinAsync(
        TestSpa spa, StaffRole role = StaffRole.Reception, bool allLocations = false, Guid? employee = null)
    {
        var created = await spa.PostAsync<InvitationCreated>("/api/staff/invitations",
            new InvitationInput($"s-{Guid.NewGuid():N}@aispa.test", "Sam", role, allLocations, allLocations ? [] : [spa.Location.Id], employee), Ct);
        using var browser = fixture.CreateClient();
        var accepted = await browser.PostAsync($"/api/auth/invitations/{created.Token}/accept", null, Ct);
        return ((await TestSpa.ReadAsync<CurrentUser>(accepted, Ct)).Id, CookieOf(accepted));
    }

    private static Task<InvitationCreated> IssueAsync(TestSpa spa, string userId) =>
        spa.PostAsync<InvitationCreated>($"/api/staff/{userId}/sign-in-link", new { }, Ct);

    private async Task<HttpResponseMessage> AcceptAsync(string token)
    {
        using var browser = fixture.CreateClient();
        return await browser.PostAsync($"/api/auth/invitations/{token}/accept", null, Ct);
    }

    private async Task SetRoleAsync(string userId, StaffRole role)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        await db.StaffAccess.IgnoreQueryFilters().Where(a => a.UserId == userId).ExecuteUpdateAsync(s => s.SetProperty(a => a.Role, role), Ct);
    }

    /// <summary>Die Sperre je Person in einer eigenen Verbindung: Was sie braucht, wartet bis zur Freigabe.</summary>
    private sealed class PersonHold(NpgsqlConnection connection, NpgsqlTransaction transaction) : IAsyncDisposable
    {
        public async Task WaitForWaiterAsync(Task request)
        {
            await using var waiting = new NpgsqlCommand("SELECT count(*) FROM pg_locks WHERE locktype = 'advisory' AND NOT granted", connection, transaction);
            for (var i = 0; i < 200 && !request.IsCompleted && (long)(await waiting.ExecuteScalarAsync(Ct))! == 0; i++)
            {
                await Task.Delay(50, Ct);
            }
        }

        public Task ReleaseAsync() => transaction.CommitAsync(Ct);

        public async ValueTask DisposeAsync()
        {
            await transaction.DisposeAsync();
            await connection.DisposeAsync();
        }
    }

    private async Task<PersonHold> HoldPersonAsync(string userId)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var connection = new NpgsqlConnection(scope.ServiceProvider.GetRequiredService<AispaDbContext>().Database.GetConnectionString());
        await connection.OpenAsync(Ct);
        var transaction = await connection.BeginTransactionAsync(Ct);
        await using var take = new NpgsqlCommand("SELECT pg_advisory_xact_lock(hashtextextended(@key, 0))", connection, transaction);
        take.Parameters.AddWithValue("key", "person:" + userId);
        await take.ExecuteNonQueryAsync(Ct);
        return new PersonHold(connection, transaction);
    }

    /// <summary>Hält das Speichern eines Einmal-Codes an, bis der Test es freigibt: So liegt das Einlösen sicher dazwischen.</summary>
    private sealed class HoldCodeInsert : SaveChangesInterceptor
    {
        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<DeviceSignInCode>().Any(e => e.State == EntityState.Added))
            {
                Reached.TrySetResult();
                await Release.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            }

            return result;
        }
    }

    [Fact]
    public async Task Given_Einmal_Code_entsteht_waehrend_der_Anmeldelink_eingeloest_wird_When_eingeloest_Then_401()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (userId, cookie) = await JoinAsync(spa);
        var hold = new HoldCodeInsert();
        await using var held = fixture.Factory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s => s.ConfigureDbContext<AispaDbContext>(o => o.AddInterceptors(hold))));
        using var lost = Client(held, cookie);
        var creating = lost.PostAsync("/api/auth/device-code", null, Ct);
        await hold.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);

        Assert.Equal(HttpStatusCode.OK, (await AcceptAsync((await IssueAsync(spa, userId)).Token)).StatusCode);
        hold.Release.SetResult();

        var code = await TestSpa.ReadAsync<DeviceCode>(await creating, Ct);
        using var app = fixture.CreateClient();
        var redeemed = await app.PostAsJsonAsync("/api/auth/device-code/redeem", new DeviceCodeRedeem(code.Code), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, redeemed.StatusCode);
    }

    [Fact]
    public async Task Given_Befoerderung_waehrend_des_Ausstellens_When_die_Standortleitung_einen_Link_will_Then_zaehlt_der_neue_Stand()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (_, managerCookie) = await JoinAsync(spa, StaffRole.Manager);
        var (userId, _) = await JoinAsync(spa);
        await using var held = await HoldPersonAsync(userId);

        using var manager = fixture.CreateClient(managerCookie);
        var issuing = manager.PostAsJsonAsync($"/api/staff/{userId}/sign-in-link", new { }, Ct);
        await held.WaitForWaiterAsync(issuing);

        await SetRoleAsync(userId, StaffRole.GeneralManager);
        await held.ReleaseAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await issuing).StatusCode);
    }

    [Fact]
    public async Task Given_der_Widerruf_wurde_verpasst_When_die_Rolle_nicht_mehr_stimmt_Then_gilt_der_Link_nicht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (userId, _) = await JoinAsync(spa);
        var link = await IssueAsync(spa, userId);

        await SetRoleAsync(userId, StaffRole.Manager);

        Assert.Equal(HttpStatusCode.NotFound, (await AcceptAsync(link.Token)).StatusCode);
    }

    [Fact]
    public async Task Given_Backoffice_Konto_When_die_Standortleitung_einen_Anmeldelink_will_Then_403()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (_, managerCookie) = await JoinAsync(spa, StaffRole.Manager, allLocations: true);
        var (userId, _) = await JoinAsync(spa, StaffRole.Backoffice, allLocations: true);
        using var manager = fixture.CreateClient(managerCookie);

        var issued = await manager.PostAsJsonAsync($"/api/staff/{userId}/sign-in-link", new { }, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, issued.StatusCode);
    }

    [Fact]
    public async Task Given_Standortleitung_When_sie_ein_Backoffice_einlaedt_Then_abgelehnt_mit_Begruendung()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (_, managerCookie) = await JoinAsync(spa, StaffRole.Manager, allLocations: true);
        using var manager = fixture.CreateClient(managerCookie);

        var invited = await manager.PostAsJsonAsync("/api/staff/invitations",
            new InvitationInput($"b-{Guid.NewGuid():N}@aispa.test", "Bo", StaffRole.Backoffice, true, [], null), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, invited.StatusCode);
        Assert.Contains("die du selbst hast", await invited.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Given_Backoffice_Zugang_When_die_Standortleitung_ihn_aendert_Then_sperren_ja_und_freigeben_nein()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (_, managerCookie) = await JoinAsync(spa, StaffRole.Manager, allLocations: true);
        var (userId, _) = await JoinAsync(spa, StaffRole.Backoffice, allLocations: true);
        using var manager = fixture.CreateClient(managerCookie);
        Task<HttpResponseMessage> SetActiveAsync(bool active) => manager.PutAsJsonAsync($"/api/staff/{userId}",
            new StaffAccessInput(StaffRole.Backoffice, true, [], null, active), TestSpa.Json, Ct);

        var blocked = await SetActiveAsync(false);
        var released = await SetActiveAsync(true);

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.BadRequest), (blocked.StatusCode, released.StatusCode));
    }

    [Fact]
    public async Task Given_gesperrt_und_wieder_freigegeben_When_das_alte_Cookie_kommt_Then_401_ohne_das_Cookie_zu_loeschen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (userId, cookie) = await JoinAsync(spa);
        foreach (var active in new[] { false, true })
        {
            var saved = await spa.Client.PutAsJsonAsync($"/api/staff/{userId}",
                new StaffAccessInput(StaffRole.Reception, false, [spa.Location.Id], null, active), TestSpa.Json, Ct);
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        }

        using var lost = fixture.CreateClient(cookie);
        var read = await lost.GetAsync("/api/auth/me", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, read.StatusCode);
        Assert.False(read.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task Given_offene_Live_Verbindung_When_der_Anmeldelink_eingeloest_ist_Then_wird_sie_getrennt_und_andere_bleiben()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (userId, cookie) = await JoinAsync(spa);
        var (_, otherCookie) = await JoinAsync(spa);
        await using var host = fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromSeconds(1))));
        HubConnection Live(string value) => new HubConnectionBuilder()
            .WithUrl(new Uri(host.Server.BaseAddress, LiveHubContract.Path), options =>
            {
                options.HttpMessageHandlerFactory = _ => host.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.Headers["Cookie"] = value;
            })
            .Build();
        await using var lost = Live(cookie);
        await using var other = Live(otherCookie);
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lost.Closed += _ =>
        {
            closed.TrySetResult();
            return Task.CompletedTask;
        };
        await lost.StartAsync(Ct);
        await other.StartAsync(Ct);

        Assert.Equal(HttpStatusCode.OK, (await AcceptAsync((await IssueAsync(spa, userId)).Token)).StatusCode);

        await closed.Task.WaitAsync(TimeSpan.FromSeconds(15), Ct);
        Assert.Equal(HubConnectionState.Connected, other.State);
    }

    [Fact]
    public async Task Given_Ablaufverfolgung_When_der_Link_aufgerufen_wird_Then_steht_der_Token_in_keiner_Spur()
    {
        var token = $"geheim{Guid.NewGuid():N}";
        var values = new ConcurrentQueue<string>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Microsoft.AspNetCore",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                foreach (var tag in activity.TagObjects)
                {
                    values.Enqueue($"{tag.Key}={tag.Value}");
                }
            },
        };
        ActivitySource.AddActivityListener(listener);
        using var browser = fixture.CreateClient();

        await browser.GetAsync($"/api/auth/invitations/{token}", Ct);
        for (var i = 0; i < 100 && !values.Any(v => v.StartsWith("url.path=/api/auth/invitations", StringComparison.Ordinal)); i++)
        {
            await Task.Delay(50, Ct);
        }

        Assert.Contains(values, v => v.StartsWith("url.path=/api/auth/invitations", StringComparison.Ordinal));
        Assert.DoesNotContain(values, v => v.Contains(token, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Given_fremde_Seite_When_sie_einen_Link_einloest_Then_403_und_die_eigene_darf()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (userId, _) = await JoinAsync(spa);
        var link = await IssueAsync(spa, userId);
        async Task<HttpStatusCode> FromAsync(string header, string value)
        {
            using var browser = fixture.CreateClient();
            using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/auth/invitations/{link.Token}/accept");
            request.Headers.Add(header, value);
            return (await browser.SendAsync(request, Ct)).StatusCode;
        }

        Assert.Equal(HttpStatusCode.Forbidden, await FromAsync("Origin", "https://fremd.example"));
        Assert.Equal(HttpStatusCode.Forbidden, await FromAsync("Sec-Fetch-Site", "cross-site"));
        Assert.Equal(HttpStatusCode.OK, await FromAsync("Sec-Fetch-Site", "same-origin"));
    }

    /// <summary>Einzelplatz mit eigener Datenbank, Inhaberin und einer Standortleitung mit Startpasswort.</summary>
    private async Task<(WebApplicationFactory<Program> Host, HttpClient Owner, Guid LocationId)> StandaloneAsync(string? recoveryFile = null)
    {
        var connection = await fixture.CreateDatabaseAsync(Ct);
        var host = fixture.Factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:aispadb", connection);
            b.UseSetting("Hosting:Standalone", "true");
            b.UseSetting("Hosting:RecoveryFile", recoveryFile ?? "");
            b.UseSetting("HealthData:CurrentKeyId", "lokal1");
            b.UseSetting("HealthData:Keys:lokal1", HealthKey);
        });
        using var anonymous = Client(host);
        var setup = await anonymous.PostAsJsonAsync("/api/auth/standalone/setup",
            new StandaloneSetup("Spa", "AT", "Wien", "Ida", "ida", "sommer-2026"), TestSpa.Json, Ct);
        var owner = Client(host, CookieOf(setup));
        var location = (await owner.GetFromJsonAsync<List<LocationDto>>("/api/locations", TestSpa.Json, Ct))![0];
        return (host, owner, location.Id);
    }

    private const string HealthKey = "q7Rk1yQyq2f1m3k5n7p9r1t3v5x7z9B1D3F5H7J9L1M=";

    private static async Task<string> CreateAccountAsync(
        HttpClient owner, string userName, StaffRole role, Guid location, bool allLocations = false)
    {
        var created = await owner.PostAsJsonAsync("/api/staff/accounts",
            new StaffAccountInput(userName, userName, "start-1234", role, allLocations, allLocations ? [] : [location], null), TestSpa.Json, Ct);
        return (await TestSpa.ReadAsync<StaffMemberDto>(created, Ct)).UserId;
    }

    private static async Task<string> LoginAsync(WebApplicationFactory<Program> host, string userName, string password)
    {
        using var client = Client(host);
        return CookieOf(await client.PostAsJsonAsync("/api/auth/standalone/login", new PasswordLogin(userName, password), TestSpa.Json, Ct));
    }

    [Theory]
    [InlineData("reset")]
    [InlineData("change")]
    [InlineData("recover")]
    public async Task Given_Einmal_Code_der_alten_Sitzung_When_das_Passwort_neu_ist_Then_gilt_der_Code_nicht(string way)
    {
        var file = Path.Combine(Path.GetTempPath(), $"aispa-wiederherstellung-{Guid.NewGuid():N}.json");
        var (host, owner, location) = await StandaloneAsync(file);
        await using var disposing = host;
        using var ownerClient = owner;
        var userId = await CreateAccountAsync(owner, "mara", StaffRole.Reception, location);
        var first = await LoginAsync(host, "mara", "start-1234");
        using var starting = Client(host, first);
        var changed = await starting.PostAsJsonAsync("/api/auth/standalone/password", new PasswordChange("start-1234", "eigen-1234"), TestSpa.Json, Ct);
        using var mara = Client(host, CookieOf(changed));
        var code = await TestSpa.ReadAsync<DeviceCode>(await mara.PostAsync("/api/auth/device-code", null, Ct), Ct);
        using var anonymous = Client(host);

        HttpResponseMessage renewed;
        if (way == "reset")
        {
            renewed = await owner.PostAsJsonAsync($"/api/staff/{userId}/password", new PasswordReset("reset-5678"), TestSpa.Json, Ct);
        }
        else if (way == "change")
        {
            renewed = await mara.PostAsJsonAsync("/api/auth/standalone/password", new PasswordChange("eigen-1234", "neu-56789"), TestSpa.Json, Ct);
        }
        else
        {
            var key = KeySeal.NewCode();
            await File.WriteAllTextAsync(file, KeySeal.Seal("lokal1", HealthKey, key), Ct);
            renewed = await anonymous.PostAsJsonAsync("/api/auth/standalone/recover", new PasswordRecovery("mara", key, "neu-56789"), TestSpa.Json, Ct);
            File.Delete(file);
        }

        Assert.True(renewed.IsSuccessStatusCode, $"{way}: {renewed.StatusCode}");
        var redeemed = await anonymous.PostAsJsonAsync("/api/auth/device-code/redeem", new DeviceCodeRedeem(code.Code), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, redeemed.StatusCode);
    }

    [Fact]
    public async Task Given_PIN_Sitzung_When_dort_das_Passwort_geaendert_wird_Then_bleibt_sie_eine_PIN_Sitzung()
    {
        var (host, owner, location) = await StandaloneAsync();
        await using var disposing = host;
        using var ownerClient = owner;
        var userId = await CreateAccountAsync(owner, "rita", StaffRole.Reception, location);
        using var starting = Client(host, await LoginAsync(host, "rita", "start-1234"));
        var changed = await starting.PostAsJsonAsync("/api/auth/standalone/password", new PasswordChange("start-1234", "eigen-1234"), TestSpa.Json, Ct);
        using var rita = Client(host, CookieOf(changed));
        Assert.Equal(HttpStatusCode.NoContent, (await rita.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin("2580"), TestSpa.Json, Ct)).StatusCode);
        var registered = await owner.PostAsJsonAsync("/api/auth/shared-device", new SharedDeviceInput("Empfang", location), TestSpa.Json, Ct);
        using var device = Client(host, CookieOf(registered));
        var switched = await device.PostAsJsonAsync("/api/auth/quick-switch", new QuickSwitchRequest(userId, "2580"), TestSpa.Json, Ct);
        using var reception = Client(host, CookieOf(switched));

        var again = await reception.PostAsJsonAsync("/api/auth/standalone/password", new PasswordChange("eigen-1234", "neu-56789"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        using var after = Client(host, CookieOf(again));

        Assert.Equal(HttpStatusCode.Forbidden, (await after.PostAsync("/api/auth/device-code", null, Ct)).StatusCode);
    }

    [Fact]
    public async Task Given_Einzelplatz_Standortleitung_When_sie_ein_Backoffice_Konto_anlegt_Then_abgelehnt()
    {
        var (host, owner, location) = await StandaloneAsync();
        await using var disposing = host;
        using var ownerClient = owner;
        await CreateAccountAsync(owner, "lea", StaffRole.Manager, location, allLocations: true);
        using var starting = Client(host, await LoginAsync(host, "lea", "start-1234"));
        var changed = await starting.PostAsJsonAsync("/api/auth/standalone/password", new PasswordChange("start-1234", "eigen-1234"), TestSpa.Json, Ct);
        using var manager = Client(host, CookieOf(changed));

        var created = await manager.PostAsJsonAsync("/api/staff/accounts",
            new StaffAccountInput("bo", "Bo", "start-1234", StaffRole.Backoffice, true, [], null), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, created.StatusCode);
    }

    [Fact]
    public async Task Given_Einzelplatz_Standortleitung_When_sie_das_Passwort_eines_Backoffice_zuruecksetzt_Then_403_und_keine_Anmeldung()
    {
        var (host, owner, location) = await StandaloneAsync();
        await using var disposing = host;
        using var ownerClient = owner;
        await CreateAccountAsync(owner, "nora", StaffRole.Manager, location, allLocations: true);
        var target = await CreateAccountAsync(owner, "buch", StaffRole.Backoffice, location, allLocations: true);
        using var starting = Client(host, await LoginAsync(host, "nora", "start-1234"));
        var changed = await starting.PostAsJsonAsync("/api/auth/standalone/password", new PasswordChange("start-1234", "eigen-1234"), TestSpa.Json, Ct);
        using var manager = Client(host, CookieOf(changed));

        var reset = await manager.PostAsJsonAsync($"/api/staff/{target}/password", new PasswordReset("uebernahme-1"), TestSpa.Json, Ct);
        using var anonymous = Client(host);
        var login = await anonymous.PostAsJsonAsync("/api/auth/standalone/login", new PasswordLogin("buch", "uebernahme-1"), TestSpa.Json, Ct);

        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.Unauthorized), (reset.StatusCode, login.StatusCode));
    }

    [Fact]
    public async Task Given_die_Sperre_der_Person_ist_belegt_When_sie_aus_dem_Team_genommen_wird_Then_wartet_das_darauf()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var created = await spa.PostAsync<InvitationCreated>("/api/staff/invitations",
            new InvitationInput($"t-{Guid.NewGuid():N}@aispa.test", "Ben", StaffRole.Therapist, false, [spa.Location.Id], spa.Ben.Id), Ct);
        var userId = (await TestSpa.ReadAsync<CurrentUser>(await AcceptAsync(created.Token), Ct)).Id;
        await using var held = await HoldPersonAsync(userId);

        var removing = spa.Client.DeleteAsync($"/api/employees/{spa.Ben.Id}", Ct);
        await held.WaitForWaiterAsync(removing);
        var waited = !removing.IsCompleted;
        await held.ReleaseAsync();

        Assert.Equal((true, HttpStatusCode.NoContent), (waited, (await removing).StatusCode));
    }

    [Fact]
    public async Task Given_die_Einladung_wird_angenommen_When_sie_dabei_zurueckgezogen_wird_Then_entsteht_kein_Konto()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var created = await spa.PostAsync<InvitationCreated>("/api/staff/invitations",
            new InvitationInput($"w-{Guid.NewGuid():N}@aispa.test", "Ben", StaffRole.Therapist, false, [spa.Location.Id], spa.Ben.Id), Ct);
        var spaId = await DbAsync(db => db.Employees.IgnoreQueryFilters().Where(e => e.Id == spa.Ben.Id)
            .Select(e => EF.Property<Guid>(e, "TenantId")).SingleAsync(Ct));
        await using var held = await HoldPersonAsync("spa:" + spaId);

        var accepting = AcceptAsync(created.Token);
        await held.WaitForWaiterAsync(accepting);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
            await db.Invitations.IgnoreQueryFilters().Where(i => i.Id == created.Invitation.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.RevokedAt, DateTimeOffset.UtcNow), Ct);
        }

        await held.ReleaseAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await accepting).StatusCode);
    }
}

