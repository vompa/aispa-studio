using System.Collections.Concurrent;
using System.Data.Common;
using System.Diagnostics;
using System.Net;
using System.Text;
using AispaStudio.Api.Access;
using AispaStudio.Api.Data;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using OpenTelemetry;
using OpenTelemetry.Logs;

namespace AispaStudio.Api.Tests;

/// <summary>Gleichzeitiges, Wiederholungen und Protokolle (dritte Gegenlesung zu T-476).</summary>
public sealed partial class SessionSecurityTests
{
    /// <summary>Hält das Speichern an, bis der Test es freigibt.</summary>
    private sealed class HoldSave(Func<DbContext, bool> when) : SaveChangesInterceptor
    {
        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (when(eventData.Context!))
            {
                Reached.TrySetResult();
                await Release.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            }

            return result;
        }
    }

    /// <summary>Lässt den ersten Befehl mit diesem Text scheitern; vorübergehend heißt: die Wiederholungsstrategie versucht es noch einmal.</summary>
    private sealed class FailCommand(string fragment, bool transient = true) : DbCommandInterceptor
    {
        private int _count;

        /// <summary>Ob der Befehl einmal gescheitert ist; die Wiederholung führt ihn erneut aus.</summary>
        public bool Failed => _count > 0;

        private void Check(DbCommand command)
        {
            if (command.CommandText.Contains(fragment, StringComparison.Ordinal) && Interlocked.Increment(ref _count) == 1)
            {
                throw transient
                    ? new NpgsqlException("Verbindung kurz weg (Test)", new TimeoutException())
                    : new InvalidOperationException("Kaputt (Test)");
            }
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Check(command);
            return ValueTask.FromResult(result);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Check(command);
            return ValueTask.FromResult(result);
        }
    }

    private WebApplicationFactory<Program> With(IInterceptor interceptor) =>
        fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.ConfigureDbContext<AispaDbContext>(o => o.AddInterceptors(interceptor))));

    private async Task<T> DbAsync<T>(Func<AispaDbContext, Task<T>> read)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<AispaDbContext>());
    }

    private Task<bool> ActiveAsync(string userId) =>
        DbAsync(db => db.StaffAccess.IgnoreQueryFilters().Where(a => a.UserId == userId).Select(a => a.IsActive).SingleAsync(Ct));

    private static StaffAccessInput Input(TestSpa spa, StaffRole role = StaffRole.Reception, bool active = true, Guid? employee = null, DateTimeOffset? until = null) =>
        new(role, false, [spa.Location.Id], employee, active, until);

    private async Task<HttpStatusCode> MeAsync(string cookie)
    {
        using var client = fixture.CreateClient(cookie);
        return (await client.GetAsync("/api/auth/me", Ct)).StatusCode;
    }

    [Fact]
    public async Task Given_ein_Speichern_der_Person_ueberlappt_das_Sperren_When_freigegeben_Then_bleibt_das_alte_Cookie_ungueltig()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (userId, cookie) = await JoinAsync(spa);
        var hold = new HoldSave(c => c.ChangeTracker.Entries<AispaUser>().Any(e => e.State == EntityState.Modified));
        await using var host = With(hold);
        using var lost = Client(host, cookie);
        var saving = lost.PutAsJsonAsync("/api/auth/me/text-size", new TextSizeChoice(TextSize.Large), TestSpa.Json, Ct);
        await hold.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);

        await spa.Client.PutAsJsonAsync($"/api/staff/{userId}", Input(spa, active: false), TestSpa.Json, Ct);
        hold.Release.SetResult();
        await saving;
        await spa.Client.PutAsJsonAsync($"/api/staff/{userId}", Input(spa), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, await MeAsync(cookie));
    }

    [Theory]
    [InlineData(false, "DELETE FROM aispa.\"DeviceSignInCodes\"")]
    [InlineData(true, "UPDATE aispa.\"Invitations\"")]
    public async Task Given_die_Datenbank_faellt_nach_dem_Speichern_kurz_aus_When_wiederholt_wird_Then_steht_die_Aenderung(bool demote, string fragment)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (userId, _) = await JoinAsync(spa, StaffRole.Manager);
        var fail = new FailCommand(fragment);
        await using var host = With(fail);
        using var owner = Client(host, spa.Cookie);
        var input = demote ? Input(spa) : Input(spa, StaffRole.Manager, active: false);

        var saved = await owner.PutAsJsonAsync($"/api/staff/{userId}", input, TestSpa.Json, Ct);

        var row = await DbAsync(db => db.StaffAccess.IgnoreQueryFilters().Where(a => a.UserId == userId).Select(a => new { a.Role, a.IsActive }).SingleAsync(Ct));
        Assert.Equal((true, HttpStatusCode.OK, input.Role, input.IsActive), (fail.Failed, saved.StatusCode, row.Role, row.IsActive));
    }

    [Fact]
    public async Task Given_die_Datenbank_faellt_beim_Austritt_kurz_aus_When_wiederholt_wird_Then_ist_der_Zugang_gesperrt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (userId, cookie) = await JoinAsync(spa, StaffRole.Therapist, employee: spa.Ben.Id);
        var fail = new FailCommand("DELETE FROM aispa.\"DeviceSignInCodes\"");
        await using var host = With(fail);
        using var owner = Client(host, spa.Cookie);

        var removed = await owner.DeleteAsync($"/api/employees/{spa.Ben.Id}", Ct);

        Assert.True(removed.IsSuccessStatusCode, removed.StatusCode.ToString());
        Assert.Equal((true, false, HttpStatusCode.Unauthorized), (fail.Failed, await ActiveAsync(userId), await MeAsync(cookie)));
    }

    [Fact]
    public async Task Given_Kartei_ohne_Konto_When_der_Code_in_aehnlicher_Schreibweise_verlangt_wird_Then_zeigt_die_Anmeldung_die_Kartei_nicht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var suffix = $"-{Guid.NewGuid():N}@example.at";
        var stored = "rosa" + suffix;
        var typed = "ro\u017Fa" + suffix;
        await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Rosa", "Geheim", stored, "+43 664 123", null, null), Ct);
        using var attacker = spa.OnlineClient();
        await attacker.PostAsJsonAsync("/api/online/auth/code", new SignInCodeRequest(typed, "en"), TestSpa.Json, Ct);
        for (var i = 0; i < 200 && fixture.Mailbox.To(typed).Count + fixture.Mailbox.To(stored).Count == 0; i++)
        {
            await Task.Delay(50, Ct);
        }

        var code = new string([.. fixture.Mailbox.To(typed).Concat(fixture.Mailbox.To(stored)).First().Subject.Where(char.IsAsciiDigit)])[..6];
        var verified = await attacker.PostAsJsonAsync("/api/online/auth/code/verify", new SignInCodeVerification(stored, code), TestSpa.Json, Ct);

        Assert.DoesNotContain("Geheim", await verified.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Given_die_handelnde_Person_wird_beim_Warten_gesperrt_When_sie_aendert_Then_403()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (managerId, managerCookie) = await JoinAsync(spa, StaffRole.Manager);
        var (userId, _) = await JoinAsync(spa);
        await using var held = await HoldPersonAsync(userId);
        using var manager = fixture.CreateClient(managerCookie);

        var changing = manager.PutAsJsonAsync($"/api/staff/{userId}", Input(spa), TestSpa.Json, Ct);
        await held.WaitForWaiterAsync(changing);
        await DbAsync(db => db.StaffAccess.IgnoreQueryFilters().Where(a => a.UserId == managerId)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.IsActive, false), Ct));
        await held.ReleaseAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await changing).StatusCode);
    }

    [Fact]
    public async Task Given_zwei_Inhaberinnen_sperren_einander_gleichzeitig_When_beide_speichern_Then_bleibt_eine_aktiv()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var me = await spa.GetAsync<CurrentUser>("/api/auth/me", Ct);
        var (otherId, otherCookie) = await JoinAsync(spa, StaffRole.Owner, allLocations: true);
        var hold = new HoldSave(c => c.ChangeTracker.Entries<StaffAccess>().Any(e => e.State == EntityState.Modified));
        await using var host = With(hold);
        using var a = Client(host, spa.Cookie);
        using var b = Client(host, otherCookie);
        var input = new StaffAccessInput(StaffRole.Owner, true, [], null, false);

        var first = a.PutAsJsonAsync($"/api/staff/{otherId}", input, TestSpa.Json, Ct);
        var second = b.PutAsJsonAsync($"/api/staff/{me.Id}", input, TestSpa.Json, Ct);
        await hold.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        await Task.Delay(1500, Ct);
        hold.Release.SetResult();
        await Task.WhenAll(first, second);

        Assert.Equal(1, await DbAsync(db => db.StaffAccess.IgnoreQueryFilters().CountAsync(x => (x.UserId == me.Id || x.UserId == otherId) && x.IsActive, Ct)));
    }

    [Fact]
    public async Task Given_Verknuepfen_waehrend_des_Austritts_When_beides_laeuft_Then_bleibt_kein_aktiver_Zugang_am_Ausgetretenen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (userId, _) = await JoinAsync(spa);
        var hold = new HoldSave(c => c.ChangeTracker.Entries<StaffAccess>().Any(e => e.State == EntityState.Modified));
        await using var host = With(hold);
        using var owner = Client(host, spa.Cookie);
        var linking = owner.PutAsJsonAsync($"/api/staff/{userId}", Input(spa, employee: spa.Ben.Id), TestSpa.Json, Ct);
        await hold.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);

        var removing = spa.Client.DeleteAsync($"/api/employees/{spa.Ben.Id}", Ct);
        await Task.WhenAny(removing, Task.Delay(1500, Ct));
        hold.Release.SetResult();
        await linking;
        await removing;

        Assert.False(await ActiveAsync(userId));
    }

    [Fact]
    public async Task Given_Einladung_und_Link_der_Standortleitung_When_sie_gesperrt_wird_Then_gelten_beide_nicht_mehr_und_die_Zahl_steht_in_der_Antwort()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (managerId, managerCookie) = await JoinAsync(spa, StaffRole.Manager);
        var (receptionId, _) = await JoinAsync(spa);
        using var manager = fixture.CreateClient(managerCookie);
        var invitation = await TestSpa.ReadAsync<InvitationCreated>(await manager.PostAsJsonAsync("/api/staff/invitations",
            new InvitationInput($"p-{Guid.NewGuid():N}@aispa.test", "Zweitkonto", StaffRole.Manager, false, [spa.Location.Id], null), TestSpa.Json, Ct), Ct);
        var link = await TestSpa.ReadAsync<InvitationCreated>(await manager.PostAsJsonAsync($"/api/staff/{receptionId}/sign-in-link", new { }, Ct), Ct);

        var blocked = await spa.Client.PutAsJsonAsync($"/api/staff/{managerId}", Input(spa, StaffRole.Manager, active: false), TestSpa.Json, Ct);

        Assert.Contains("\"revokedInvitations\":2", await blocked.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound),
            ((await AcceptAsync(invitation.Token)).StatusCode, (await AcceptAsync(link.Token)).StatusCode));
    }

    [Fact]
    public async Task Given_befristete_Standortleitung_When_sie_laenger_einlaedt_Then_400_und_nach_Herabstufen_gilt_ihre_Einladung_nicht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (managerId, managerCookie) = await JoinAsync(spa, StaffRole.Manager);
        var until = DateTimeOffset.UtcNow.AddDays(30);
        await spa.Client.PutAsJsonAsync($"/api/staff/{managerId}", Input(spa, StaffRole.Manager, until: until), TestSpa.Json, Ct);
        using var manager = fixture.CreateClient(managerCookie);
        Task<HttpResponseMessage> InviteAsync(DateTimeOffset? end) => manager.PostAsJsonAsync("/api/staff/invitations",
            new InvitationInput($"l-{Guid.NewGuid():N}@aispa.test", "Lang", StaffRole.Manager, false, [spa.Location.Id], null, end), TestSpa.Json, Ct);

        var unlimited = await InviteAsync(null);
        var within = await TestSpa.ReadAsync<InvitationCreated>(await InviteAsync(until.AddDays(-1)), Ct);
        await spa.Client.PutAsJsonAsync($"/api/staff/{managerId}", Input(spa, until: until), TestSpa.Json, Ct);

        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.NotFound), (unlimited.StatusCode, (await AcceptAsync(within.Token)).StatusCode));
    }

    [Fact]
    public async Task Given_befristete_Standortleitung_When_sie_eine_Unbefristete_freigibt_Then_geht_das_ohne_neue_Frist()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (managerId, managerCookie) = await JoinAsync(spa, StaffRole.Manager);
        var (userId, _) = await JoinAsync(spa);
        var until = DateTimeOffset.UtcNow.AddDays(30);
        await spa.Client.PutAsJsonAsync($"/api/staff/{managerId}", Input(spa, StaffRole.Manager, until: until), TestSpa.Json, Ct);
        await spa.Client.PutAsJsonAsync($"/api/staff/{userId}", Input(spa, active: false), TestSpa.Json, Ct);
        using var manager = fixture.CreateClient(managerCookie);

        var freed = await manager.PutAsJsonAsync($"/api/staff/{userId}", Input(spa), TestSpa.Json, Ct);
        await spa.Client.PutAsJsonAsync($"/api/staff/{userId}", Input(spa, until: until.AddDays(-2)), TestSpa.Json, Ct);
        var extended = await manager.PutAsJsonAsync($"/api/staff/{userId}", Input(spa, until: until.AddDays(1)), TestSpa.Json, Ct);

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.BadRequest), (freed.StatusCode, extended.StatusCode));
    }

    [Fact]
    public async Task Given_eine_Einladung_wird_angenommen_When_sie_dabei_zurueckgezogen_wird_Then_nur_eines_von_beiden_gelingt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var created = await spa.PostAsync<InvitationCreated>("/api/staff/invitations",
            new InvitationInput($"z-{Guid.NewGuid():N}@aispa.test", "Zoe", StaffRole.Reception, false, [spa.Location.Id], null), Ct);
        var hold = new HoldSave(c => c.ChangeTracker.Entries<StaffAccess>().Any(e => e.State == EntityState.Added));
        await using var host = With(hold);
        using var browser = Client(host);
        var accepting = browser.PostAsync($"/api/auth/invitations/{created.Token}/accept", null, Ct);
        await hold.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);

        var revoking = spa.Client.DeleteAsync($"/api/staff/invitations/{created.Invitation.Id}", Ct);
        await Task.WhenAny(revoking, Task.Delay(1500, Ct));
        hold.Release.SetResult();

        var accepted = (await accepting).IsSuccessStatusCode;
        Assert.NotEqual(accepted, (await revoking).IsSuccessStatusCode);
    }

    [Fact]
    public async Task Given_fehlende_Standorte_und_gesperrter_Zugang_When_die_Standortleitung_aendert_Then_400_statt_Fehler_oder_hoeherer_Rolle()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (userId, _) = await JoinAsync(spa);
        var (_, managerCookie) = await JoinAsync(spa, StaffRole.Manager, allLocations: true);
        using var manager = fixture.CreateClient(managerCookie);

        var missing = await spa.Client.PutAsync($"/api/staff/{userId}",
            new StringContent("""{"role":"Reception","allLocations":false,"isActive":true}""", Encoding.UTF8, "application/json"), Ct);
        var raised = await manager.PutAsJsonAsync($"/api/staff/{userId}",
            new StaffAccessInput(StaffRole.Backoffice, true, [], null, false), TestSpa.Json, Ct);

        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest), (missing.StatusCode, raised.StatusCode));
    }

    [Fact]
    public async Task Given_ein_Fehler_oder_falsche_Methode_When_der_Link_aufgerufen_wird_Then_steht_der_Token_in_keiner_Spur()
    {
        var failing = $"geheim{Guid.NewGuid():N}";
        var wrongMethod = $"geheim{Guid.NewGuid():N}";
        var values = new ConcurrentQueue<string>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Microsoft.AspNetCore",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity => values.Enqueue(string.Join(';', activity.TagObjects.Select(t => $"{t.Key}={t.Value}"))),
        };
        ActivitySource.AddActivityListener(listener);
        await using var host = With(new FailCommand("aispa.\"Invitations\"", transient: false));
        using var client = Client(host);

        var failed = await client.GetAsync($"/api/auth/invitations/{failing}", Ct);
        var refused = await client.GetAsync($"/api/auth/invitations/{wrongMethod}/accept", Ct);
        await Task.Delay(1000, Ct);

        Assert.Equal((HttpStatusCode.InternalServerError, HttpStatusCode.MethodNotAllowed), (failed.StatusCode, refused.StatusCode));
        Assert.DoesNotContain(values, v => v.Contains(failing, StringComparison.Ordinal) || v.Contains(wrongMethod, StringComparison.Ordinal));
    }

    private sealed class LogCapture : BaseProcessor<LogRecord>
    {
        public ConcurrentQueue<string> Entries { get; } = new();

        public override void OnEnd(LogRecord data) =>
            Entries.Enqueue($"{data.CategoryName}|{string.Join(';', (data.Attributes ?? []).Select(a => $"{a.Key}={a.Value}"))}");
    }

    [Fact]
    public async Task Given_eine_angemeldete_Anfrage_When_protokolliert_wird_Then_traegt_der_Eintrag_die_Kennungen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var me = await spa.GetAsync<CurrentUser>("/api/auth/me", Ct);
        var capture = new LogCapture();
        // Die Zeile je Anfrage hat die Stufe Information; die Tests protokollieren sonst erst ab Warnung.
        await using var host = fixture.Factory.WithWebHostBuilder(b => b.UseSetting("Logging:LogLevel:AispaStudio", "Information").ConfigureTestServices(s =>
            // Wie der Exporter hinter den Prozessoren der Anwendung angehängt.
            s.ConfigureOpenTelemetryLoggerProvider((_, logging) => logging.AddProcessor(capture))));
        using var client = Client(host, spa.Cookie);

        await client.PostAsync("/api/auth/invitations/falsch/accept", null, Ct);

        Assert.Contains(capture.Entries, e => e.Contains($"UserId={me.Id}", StringComparison.Ordinal)
            && e.Contains("TenantId=", StringComparison.Ordinal) && e.Contains("CorrelationId=", StringComparison.Ordinal));
    }
}
