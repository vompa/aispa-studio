using System.Security.Cryptography;
using AispaStudio.Api.Data;
using AispaStudio.Api.Online;
using AispaStudio.Api.Sync;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Der Abgleich liest nur unterhalb von <c>pg_snapshot_xmin</c>, und das gilt für den ganzen PostgreSQL-Server. Laufen andere Tests
/// gleichzeitig Transaktionen in ihren Datenbanken, kommt eine Änderung erst beim nächsten Lauf; die Zählungen hier gehen davon aus,
/// dass sie im selben Lauf kommt. Deshalb laufen diese Tests für sich.
/// </summary>
[CollectionDefinition(DisableParallelization = true)]
public sealed class SyncAlone;

/// <summary>Abgleich eines Einzelplatzes mit einer zentralen PostgreSQL (ADR 0041, Schritt 4b), mit zwei echten Datenbanken.</summary>
[Collection(typeof(SyncAlone))]
public sealed partial class SyncTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Given_Zentrale_aus_einer_alten_Vorabversion_When_abgeglichen_Then_abgewiesen_und_unveraendert()
    {
        var (localDb, centralDb) = (await fixture.CreateDatabaseAsync(Ct), await fixture.CreateDatabaseAsync(Ct));
        await using var central = new NpgsqlConnection(centralDb);
        await central.OpenAsync(Ct);
        await using (var old = new NpgsqlCommand("""
            CREATE TABLE public."__EFMigrationsHistory" ("MigrationId" varchar(150) PRIMARY KEY, "ProductVersion" varchar(32) NOT NULL);
            INSERT INTO public."__EFMigrationsHistory" VALUES ('20261222192346_StockCountLineCountedAt', '10.0.0');
            """, central))
        {
            await old.ExecuteNonQueryAsync(Ct);
        }

        await Assert.ThrowsAsync<DatabaseBeforeBaselineException>(() => new SyncRunner(localDb, centralDb, "old-central").RunOnceAsync(Ct));

        await using var schema = new NpgsqlCommand("SELECT to_regnamespace('sync') IS NULL", central);
        Assert.Equal(true, await schema.ExecuteScalarAsync(Ct));
    }

    [Fact]
    public async Task Fiskalanbieter_Abgleich_uebertraegt_lange_Kennungen_zwischen_aktualisierten_Stellen()
    {
        var localDb = await fixture.CreateDatabaseAsync(Ct);
        var centralDb = await fixture.CreateDatabaseAsync(Ct);
        await using var local = fixture.Factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:aispadb", localDb);
            b.UseSetting("Hosting:Standalone", "true");
        });
        await using var central = fixture.Factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:aispadb", centralDb);
            b.UseSetting("Hosting:Standalone", "true");
        });
        _ = central.Server;

        using var anonymous = local.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var setup = await anonymous.PostAsJsonAsync("/api/auth/standalone/setup",
            new StandaloneSetup("Abgleich-Spa", "DE", "Berlin", "Prüfkonto", "sync-owner", "seeblick-2026"), TestSpa.Json, Ct);
        setup.EnsureSuccessStatusCode();
        using var localTeam = local.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        localTeam.DefaultRequestHeaders.Add("Cookie", string.Join("; ", setup.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0])));
        var locations = await localTeam.GetFromJsonAsync<LocationDto[]>("/api/locations", TestSpa.Json, Ct);
        var locationId = Assert.Single(locations!).Id;
        // Erst danach kennt die zentrale Seite das Konto; die Kassen entstehen dann ohne Abgleich dazwischen und mit demselben Kurznamen.
        var runner = new SyncRunner(localDb, centralDb, "fiscal-sync-local");
        await runner.RunOnceAsync(Ct);
        var name = new string('W', 50);
        var localRegister = await localTeam.PostAsJsonAsync("/api/pos/registers",
            new CashRegisterInput(locationId, name, FiscalCountry.DE, "Abgleich-Test", null, null, null, "test", true), TestSpa.Json, Ct);
        localRegister.EnsureSuccessStatusCode();
        Assert.True((await localRegister.Content.ReadFromJsonAsync<CashRegisterDto>(TestSpa.Json, Ct))!.IsPractice);

        using var centralLogin = central.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var login = await centralLogin.PostAsJsonAsync("/api/auth/standalone/login", new PasswordLogin("sync-owner", "seeblick-2026"), TestSpa.Json, Ct);
        login.EnsureSuccessStatusCode();
        using var centralTeam = central.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        centralTeam.DefaultRequestHeaders.Add("Cookie", string.Join("; ", login.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0])));
        var centralRegister = await centralTeam.PostAsJsonAsync("/api/pos/registers",
            new CashRegisterInput(locationId, name, FiscalCountry.DE, "Abgleich-Test", null, null, null, "test", true), TestSpa.Json, Ct);
        centralRegister.EnsureSuccessStatusCode();

        // Eine noch auf 30 Zeichen begrenzte TSE-Spalte würde schon diesen regulären Übertragungsweg mit 22001 abbrechen.
        var exchanged = await runner.RunOnceAsync(Ct);
        Assert.True(exchanged is { Pushed: > 0, Pulled: > 0 });
        Assert.Equal(0, exchanged.Conflicts);
        foreach (var database in new[] { localDb, centralDb })
        {
            Assert.Equal(2L, await ScalarAsync<long>(database, $"""SELECT count(*) FROM aispa."CashRegisters" WHERE "Code" = '{name}'"""));
            Assert.Equal(2L, await ScalarAsync<long>(database, """SELECT count(DISTINCT "RegisterId") FROM aispa."Receipts" """));
            Assert.Equal(2L, await ScalarAsync<long>(database, """SELECT count(*) FROM aispa."TestTseClientState" """));
            Assert.Equal(2L, await ScalarAsync<long>(database, """SELECT count(DISTINCT "ClientId") FROM aispa."TestTseLog" """));
        }

        Assert.Equal(new SyncResult(0, 0, 0), await runner.RunOnceAsync(Ct));
        Assert.Null(await ScalarAsync<string?>(localDb, "SELECT last_error FROM sync.peers"));
    }

    [Fact]
    public async Task Einzelplatz_sendet_holt_loescht_und_schickt_nichts_zurueck()
    {
        var localDb = await fixture.CreateDatabaseAsync(Ct);
        var centralDb = await fixture.CreateDatabaseAsync(Ct);
        await using var local = fixture.Factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:aispadb", localDb);
            b.UseSetting("Hosting:Standalone", "true");
        });
        await using var central = fixture.Factory.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:aispadb", centralDb));
        _ = central.Server;

        using var anonymous = local.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var setup = await anonymous.PostAsJsonAsync("/api/auth/standalone/setup",
            new StandaloneSetup("Spa am See", "AT", "Gmunden", "Eva Huber", "eva", "seeblick-2026"), TestSpa.Json, Ct);
        setup.EnsureSuccessStatusCode();
        using var team = local.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        team.DefaultRequestHeaders.Add("Cookie", string.Join("; ", setup.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0])));
        var guest = await (await team.PostAsJsonAsync("/api/customers", new CustomerInput("Lea", "Abgleich", null, null, null, null), TestSpa.Json, Ct))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<CustomerDto>(TestSpa.Json, Ct);

        var runner = new SyncRunner(localDb, centralDb, "gmunden-empfang");

        // Erster Lauf: der ganze Einzelplatz geht an die zentrale Seite.
        var first = await runner.RunOnceAsync(Ct);
        Assert.True(first.Pushed >= 4, $"nur {first.Pushed} Zeilen gesendet");
        Assert.Equal(0, first.Conflicts);
        Assert.Equal("Abgleich", await ScalarAsync<string>(centralDb, $"""SELECT "LastName" FROM aispa."Customers" WHERE "Id" = '{guest!.Id}'"""));
        Assert.Equal("Spa am See", await ScalarAsync<string>(centralDb, """SELECT "Name" FROM aispa."Tenants" """));

        // Was zurückkommt, ist schon da: kein Echo.
        var quiet = await runner.RunOnceAsync(Ct);
        Assert.Equal(new SyncResult(0, 0, 0), quiet);

        // Änderung an der zentralen Seite kommt an, ohne wieder zurückgeschickt zu werden.
        await ExecuteAsync(centralDb, $"""UPDATE aispa."Customers" SET "LastName" = 'Zentrale' WHERE "Id" = '{guest.Id}'""");
        var pulled = await runner.RunOnceAsync(Ct);
        Assert.Equal(new SyncResult(0, 1, 0), pulled);
        Assert.Equal("Zentrale", await ScalarAsync<string>(localDb, $"""SELECT "LastName" FROM aispa."Customers" WHERE "Id" = '{guest.Id}'"""));
        Assert.Equal(new SyncResult(0, 0, 0), await runner.RunOnceAsync(Ct));

        // Lokal gelöscht: auch zentral weg.
        await ExecuteAsync(localDb, $"""DELETE FROM aispa."Customers" WHERE "Id" = '{guest.Id}'""");
        Assert.Equal(new SyncResult(1, 0, 0), await runner.RunOnceAsync(Ct));
        Assert.Equal(0L, await ScalarAsync<long>(centralDb, $"""SELECT count(*) FROM aispa."Customers" WHERE "Id" = '{guest.Id}'"""));

        // Gesendetes Protokoll wird lokal aufgeräumt.
        Assert.Equal(0L, await ScalarAsync<long>(localDb, "SELECT count(*) FROM sync.changes WHERE origin IS NULL"));
        Assert.Null(await ScalarAsync<string?>(localDb, "SELECT last_error FROM sync.peers"));
    }

    [Fact]
    public async Task Abgelehnte_Zeile_bleibt_lokal_und_die_Rezeption_sieht_und_erledigt_sie()
    {
        var localDb = await fixture.CreateDatabaseAsync(Ct);
        var centralDb = await fixture.CreateDatabaseAsync(Ct);
        await using var local = fixture.Factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:aispadb", localDb);
            b.UseSetting("Hosting:Standalone", "true");
            b.UseSetting("Sync:CentralConnectionString", centralDb);
            b.UseSetting("Sync:IntervalSeconds", "3600");
        });
        await using var central = fixture.Factory.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:aispadb", centralDb));
        _ = central.Server;

        // Eingerichtet wird, bevor die zentrale Datenbank eingetragen ist; mit ihr verbindet sich ein neuer PC statt einzurichten.
        await using (var beforeSync = fixture.Factory.WithWebHostBuilder(b =>
                     {
                         b.UseSetting("ConnectionStrings:aispadb", localDb);
                         b.UseSetting("Hosting:Standalone", "true");
                     }))
        {
            using var anonymous = beforeSync.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
            (await anonymous.PostAsJsonAsync("/api/auth/standalone/setup",
                new StandaloneSetup("Spa am See", "AT", "Gmunden", "Eva Huber", "eva", "seeblick-2026"), TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        }

        using var login = local.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var signedIn = await login.PostAsJsonAsync("/api/auth/standalone/login", new PasswordLogin("eva", "seeblick-2026"), TestSpa.Json, Ct);
        signedIn.EnsureSuccessStatusCode();
        using var team = local.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        team.DefaultRequestHeaders.Add("Cookie", string.Join("; ", signedIn.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0])));

        var runner = new SyncRunner(localDb, centralDb, "gmunden-empfang");
        await runner.RunOnceAsync(Ct);
        var tenant = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Tenants" """);

        // Zentral hat jemand dieselbe Qualifikation schon angelegt: der Name ist je Spa eindeutig.
        await ExecuteAsync(centralDb, $"""INSERT INTO aispa."Qualifications" ("Id", "Name", "TenantId") VALUES (gen_random_uuid(), 'Sauna', '{tenant}')""");
        (await team.PostAsJsonAsync("/api/qualifications", new QualificationInput("Sauna"), TestSpa.Json, Ct)).EnsureSuccessStatusCode();

        // Beide Seiten lehnen die Zeile der anderen ab; jede bleibt, wo sie ist.
        var result = await runner.RunOnceAsync(Ct);
        Assert.Equal(2, result.Conflicts);
        Assert.Equal(1L, await ScalarAsync<long>(localDb, """SELECT count(*) FROM aispa."Qualifications" WHERE "Name" = 'Sauna'"""));

        var status = await team.GetFromJsonAsync<SyncStatus>("/api/system/sync", TestSpa.Json, Ct);
        Assert.True(status!.Enabled);
        Assert.NotNull(status.LastRun);
        Assert.Null(status.LastError);
        Assert.Equal(2, status.Conflicts.Count);
        Assert.All(status.Conflicts, c => Assert.Equal("Qualifications", c.Table));
        Assert.Equal(["Hier abgelehnt", "Zentral abgelehnt"], status.Conflicts.Select(c => c.Reason.Split(':')[0]).Order());
        var conflict = status.Conflicts[0];

        Assert.Equal(global::System.Net.HttpStatusCode.NoContent,
            (await team.PostAsync($"/api/system/sync/conflicts/{conflict.Id}/resolve", null, Ct)).StatusCode);
        Assert.Single((await team.GetFromJsonAsync<SyncStatus>("/api/system/sync", TestSpa.Json, Ct))!.Conflicts);
        Assert.Equal(global::System.Net.HttpStatusCode.NotFound,
            (await team.PostAsync($"/api/system/sync/conflicts/{conflict.Id}/resolve", null, Ct)).StatusCode);
    }

    [Fact]
    public async Task Ohne_zentrale_Verbindung_bleibt_der_Fehler_vermerkt_und_nichts_geht_verloren()
    {
        var localDb = await fixture.CreateDatabaseAsync(Ct);
        await using var local = fixture.Factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:aispadb", localDb);
            b.UseSetting("Hosting:Standalone", "true");
        });
        using var anonymous = local.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        (await anonymous.PostAsJsonAsync("/api/auth/standalone/setup",
            new StandaloneSetup("Spa", "DE", "Berlin", "Ida", "ida", "sommer-2026"), TestSpa.Json, Ct)).EnsureSuccessStatusCode();

        var missing = new NpgsqlConnectionStringBuilder(localDb) { Database = "gibt_es_nicht" }.ConnectionString;
        await Assert.ThrowsAnyAsync<Exception>(() => new SyncRunner(localDb, missing, "berlin").RunOnceAsync(Ct));

        Assert.True(await ScalarAsync<long>(localDb, "SELECT count(*) FROM sync.changes") >= 3);
    }

    [Fact]
    public async Task Zeilen_ohne_eigenen_Mandanten_kommen_ueber_ihre_Verweise_beim_richtigen_Spa_an()
    {
        // Zugänge, Anamnesen und Zuordnungstabellen haben keine Spalte TenantId; der Mandant ergibt sich aus der Zeile, auf die sie verweisen.
        var localDb = await fixture.CreateDatabaseAsync(Ct);
        var centralDb = await fixture.CreateDatabaseAsync(Ct);
        await using var local = fixture.Factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:aispadb", localDb);
            b.UseSetting("Hosting:Standalone", "true");
        });
        await using var central = fixture.Factory.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:aispadb", centralDb));
        _ = central.Server;
        using var anonymous = local.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var setup = await anonymous.PostAsJsonAsync("/api/auth/standalone/setup",
            new StandaloneSetup("Spa am See", "AT", "Gmunden", "Eva Huber", "eva", "seeblick-2026"), TestSpa.Json, Ct);
        setup.EnsureSuccessStatusCode();
        using var team = local.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        team.DefaultRequestHeaders.Add("Cookie", string.Join("; ", setup.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0])));
        var guest = await (await team.PostAsJsonAsync("/api/customers", new CustomerInput("Lea", "Abgleich", null, null, null, null), TestSpa.Json, Ct))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<CustomerDto>(TestSpa.Json, Ct);
        var runner = new SyncRunner(localDb, centralDb, "gmunden");
        await runner.RunOnceAsync(Ct);
        var tenant = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Tenants" """);

        // Der Zugang entsteht vor seiner Berechtigung: beim Lesen ergibt sich der Mandant trotzdem.
        var eva = await ScalarAsync<string>(centralDb, """SELECT "Id" FROM aispa."AspNetUsers" WHERE "UserName" = 'eva'""");
        Assert.Equal(tenant, await ScalarAsync<Guid>(centralDb, $"SELECT sync.key_tenant('aispa', 'AspNetUsers', jsonb_build_object('Id', '{eva}'))"));

        // Anamnese, an einer anderen Stelle ausgefüllt: kommt an; die eines fremden Gastes nicht.
        var mine = Guid.NewGuid();
        await ExecuteAsync(centralDb, $"""
            INSERT INTO health."AnamnesisRecords" ("Id", "CustomerId", "FormVersion", "Channel", "SubmittedAt", "ConsentGivenAt", "Payload")
            VALUES ('{mine}', '{guest!.Id}', 'v1', 'Tablet', now(), now(), '\x01'),
                   (gen_random_uuid(), gen_random_uuid(), 'v1', 'Tablet', now(), now(), '\x02')
            """);
        Assert.Equal(new SyncResult(0, 1, 0), await runner.RunOnceAsync(Ct));
        Assert.Equal(1L, await ScalarAsync<long>(localDb, $"""SELECT count(*) FROM health."AnamnesisRecords" WHERE "Id" = '{mine}'"""));
        Assert.Equal(1L, await ScalarAsync<long>(localDb, """SELECT count(*) FROM health."AnamnesisRecords" """));
    }

    [Fact]
    public async Task Stellen_lesen_die_Gesundheitsdaten_der_anderen_nur_mit_dem_Schluesselcode_des_Spas()
    {
        // ADR 0048: jede Stelle verschlüsselt mit eigenem Schlüssel und legt ihn, mit dem Code verschlüsselt, zentral ab.
        var localDb = await fixture.CreateDatabaseAsync(Ct);
        var otherDb = await fixture.CreateDatabaseAsync(Ct);
        var centralDb = await fixture.CreateDatabaseAsync(Ct);
        await using var local = fixture.Factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:aispadb", localDb);
            b.UseSetting("Hosting:Standalone", "true");
        });
        await using var central = fixture.Factory.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:aispadb", centralDb));
        _ = central.Server;
        using var anonymous = local.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        (await anonymous.PostAsJsonAsync("/api/auth/standalone/setup",
            new StandaloneSetup("Spa am See", "AT", "Gmunden", "Eva Huber", "eva", "seeblick-2026"), TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        var tenant = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Tenants" """);
        await ExecuteAsync(otherDb, ChangeLog.InstallSql);

        var code = KeySeal.NewCode();
        var (gmunden, gmundenKeys) = Site("lokal-gmunden", code);
        var (ischl, ischlKeys) = Site("lokal-ischl", code.ToLowerInvariant().Replace("-", " ", StringComparison.Ordinal));
        var record = Guid.NewGuid();
        var anamnesis = gmunden.Protect("Allergie: Nüsse", record);
        Assert.ThrowsAny<Exception>(() => ischl.Unprotect(anamnesis, record));

        // Erste Stelle: ganzer Bestand und ihr Schlüssel gehen an die zentrale Seite; der Code selbst liegt nirgends in der Datenbank.
        await new SyncRunner(localDb, centralDb, "gmunden", gmundenKeys).RunOnceAsync(Ct);
        Assert.Equal(1L, await ScalarAsync<long>(centralDb, "SELECT count(*) FROM sync.health_keys"));
        Assert.DoesNotContain(code.Replace("-", "", StringComparison.Ordinal),
            await ScalarAsync<string>(centralDb, "SELECT sealed FROM sync.health_keys"), StringComparison.Ordinal);

        // Zweite Stelle mit demselben Code: liest die Anamnese der ersten, ihr Schlüssel liegt danach auch lokal und zentral.
        await using (var other = new NpgsqlConnection(otherDb))
        await using (var hub = new NpgsqlConnection(centralDb))
        {
            await other.OpenAsync(Ct);
            await hub.OpenAsync(Ct);
            await ischlKeys.ExchangeAsync(other, hub, tenant, Ct);

            Assert.Equal("Allergie: Nüsse", ischl.Unprotect(anamnesis, record));
            Assert.Equal(2L, await ScalarAsync<long>(centralDb, "SELECT count(*) FROM sync.health_keys"));
            Assert.Equal(2L, await ScalarAsync<long>(otherDb, "SELECT count(*) FROM sync.health_keys"));

            // Falscher Code: der Abgleich bricht ab, bevor etwas übertragen wird.
            var (_, wrongKeys) = Site("lokal-linz", KeySeal.NewCode());
            var wrong = await Assert.ThrowsAsync<InvalidOperationException>(() => wrongKeys.ExchangeAsync(other, hub, tenant, Ct));
            Assert.Equal(HealthKeyExchange.WrongCode, wrong.Message);
            Assert.Equal(2L, await ScalarAsync<long>(centralDb, "SELECT count(*) FROM sync.health_keys"));
        }

        // Die erste Stelle liest beim nächsten Lauf auch, was die zweite verschlüsselt hat.
        var reply = ischl.Protect("Schwanger: nein", record);
        await new SyncRunner(localDb, centralDb, "gmunden", gmundenKeys).RunOnceAsync(Ct);
        Assert.Equal("Schwanger: nein", gmunden.Unprotect(reply, record));

        var (_, wrongSite) = Site("lokal-gmunden", KeySeal.NewCode());
        await Assert.ThrowsAsync<InvalidOperationException>(() => new SyncRunner(localDb, centralDb, "gmunden", wrongSite).RunOnceAsync(Ct));
        Assert.Equal(HealthKeyExchange.WrongCode, await ScalarAsync<string>(localDb, "SELECT last_error FROM sync.peers"));
    }

    [Fact]
    public async Task Neuer_PC_verbindet_sich_mit_dem_Schluesselcode_und_das_Team_meldet_sich_wie_gewohnt_an()
    {
        var firstDb = await fixture.CreateDatabaseAsync(Ct);
        var newDb = await fixture.CreateDatabaseAsync(Ct);
        var centralDb = await fixture.CreateDatabaseAsync(Ct);
        await using var first = fixture.Factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:aispadb", firstDb);
            b.UseSetting("Hosting:Standalone", "true");
        });
        await using var central = fixture.Factory.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:aispadb", centralDb));
        _ = central.Server;
        using (var anonymous = first.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false }))
        {
            (await anonymous.PostAsJsonAsync("/api/auth/standalone/setup",
                new StandaloneSetup("Spa am See", "AT", "Gmunden", "Eva Huber", "eva", "seeblick-2026"), TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        }

        var code = KeySeal.NewCode();
        await new SyncRunner(firstDb, centralDb, "gmunden", Site("lokal-gmunden", code).Keys).RunOnceAsync(Ct);

        // Neuer PC: zentrale Datenbank eingetragen, noch kein Spa. Neu einrichten geht nicht, er wartet auf den Abgleich.
        await using var newPc = fixture.Factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:aispadb", newDb);
            b.UseSetting("Hosting:Standalone", "true");
            b.UseSetting("Sync:CentralConnectionString", centralDb);
            b.UseSetting("Sync:IntervalSeconds", "3600");
        });
        using var client = newPc.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var state = await client.GetFromJsonAsync<StandaloneSetupState>("/api/auth/standalone/setup", TestSpa.Json, Ct);
        Assert.Equal(new StandaloneSetupState(true, true, null), state! with { JoinError = null });
        var refused = await client.PostAsJsonAsync("/api/auth/standalone/setup",
            new StandaloneSetup("Zweites Spa", "AT", "Ischl", "Ida", "ida", "sommer-2026"), TestSpa.Json, Ct);
        Assert.Equal(global::System.Net.HttpStatusCode.Conflict, refused.StatusCode);

        // Falscher Code: kein Spa, der Fehler steht beim Verbinden da.
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new SyncRunner(newDb, centralDb, "ischl", Site("lokal-ischl", KeySeal.NewCode()).Keys).RunOnceAsync(Ct));
        state = await client.GetFromJsonAsync<StandaloneSetupState>("/api/auth/standalone/setup", TestSpa.Json, Ct);
        Assert.Equal(HealthKeyExchange.NoSpa, state!.JoinError);

        // Richtiger Code: der ganze Bestand kommt, Eva meldet sich mit ihrem Passwort an.
        var joined = await new SyncRunner(newDb, centralDb, "ischl", Site("lokal-ischl", code).Keys).RunOnceAsync(Ct);
        Assert.True(joined.Pulled >= 4, $"nur {joined.Pulled} Zeilen geholt");
        Assert.Equal(new StandaloneSetupState(false), await client.GetFromJsonAsync<StandaloneSetupState>("/api/auth/standalone/setup", TestSpa.Json, Ct));
        var login = await client.PostAsJsonAsync("/api/auth/standalone/login", new PasswordLogin("eva", "seeblick-2026"), TestSpa.Json, Ct);
        login.EnsureSuccessStatusCode();
        var me = await login.Content.ReadFromJsonAsync<CurrentUser>(TestSpa.Json, Ct);
        Assert.Equal("Spa am See", me!.Access!.TenantName);
    }

    [Fact]
    public async Task Nach_der_Frist_raeumt_der_Abgleich_das_zentrale_Protokoll_auf_und_ein_neuer_PC_holt_den_ganzen_Bestand()
    {
        var firstDb = await fixture.CreateDatabaseAsync(Ct);
        var newDb = await fixture.CreateDatabaseAsync(Ct);
        var centralDb = await fixture.CreateDatabaseAsync(Ct);
        await using var first = fixture.Factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:aispadb", firstDb);
            b.UseSetting("Hosting:Standalone", "true");
        });
        await using var central = fixture.Factory.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:aispadb", centralDb));
        _ = central.Server;
        using (var anonymous = first.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false }))
        {
            (await anonymous.PostAsJsonAsync("/api/auth/standalone/setup",
                new StandaloneSetup("Spa am See", "AT", "Gmunden", "Eva Huber", "eva", "seeblick-2026"), TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        }

        var code = KeySeal.NewCode();
        var gmunden = new SyncRunner(firstDb, centralDb, "gmunden", Site("lokal-gmunden", code).Keys);
        await gmunden.RunOnceAsync(Ct);
        Assert.Equal(0L, await ScalarAsync<long>(centralDb, "SELECT count(*) FROM sync.pruned"));

        // Innerhalb der Frist bleibt alles; danach räumt der nächste Lauf auf.
        await ExecuteAsync(centralDb, "UPDATE sync.changes SET changed_at = now() - interval '91 days'");
        await ExecuteAsync(firstDb, """UPDATE aispa."Tenants" SET "Name" = 'Spa am Traunsee'""");
        await gmunden.RunOnceAsync(Ct);
        Assert.Equal(1L, await ScalarAsync<long>(centralDb, "SELECT count(*) FROM sync.pruned"));
        Assert.Equal(1L, await ScalarAsync<long>(centralDb, "SELECT count(*) FROM sync.changes"));

        // Der neue PC findet Spa, Zugänge und Berechtigungen nicht mehr im Protokoll: er holt den ganzen Bestand.
        await using var newPc = fixture.Factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:aispadb", newDb);
            b.UseSetting("Hosting:Standalone", "true");
        });
        _ = newPc.Server;
        var ischl = new SyncRunner(newDb, centralDb, "ischl", Site("lokal-ischl", code).Keys);
        var joined = await ischl.RunOnceAsync(Ct);
        Assert.True(joined.Pulled >= 4, $"nur {joined.Pulled} Zeilen geholt");
        Assert.Equal("Spa am Traunsee", await ScalarAsync<string>(newDb, """SELECT "Name" FROM aispa."Tenants" """));
        Assert.Equal(1L, await ScalarAsync<long>(newDb, """SELECT count(*) FROM aispa."AspNetUsers" WHERE "UserName" = 'eva'"""));
        Assert.Equal(1L, await ScalarAsync<long>(newDb, """SELECT count(*) FROM aispa."StaffAccess" """));
        Assert.Equal(1L, await ScalarAsync<long>(newDb, """SELECT count(*) FROM aispa."Locations" """));

        // Danach wieder nur das Protokoll.
        Assert.Equal(new SyncResult(0, 0, 0), await ischl.RunOnceAsync(Ct));
    }

    [Fact]
    public async Task Getauschter_Zustand_und_Namensketten_kommen_in_einem_Lauf_auf_der_Gegenseite_an()
    {
        var (localDb, centralDb, runner) = await SyncedSpaAsync();
        var tenant = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Tenants" """);

        // Mehrere Paare und Ketten in beide Richtungen: In welcher Reihenfolge die Zeilen gelesen werden, ist nicht festgelegt.
        static string Id(int pair, int position) => $"00000000-0000-0000-000{position}-{pair:000000000000}";
        var sql = new global::System.Text.StringBuilder();
        for (var pair = 1; pair <= 4; pair++)
        {
            var (first, second) = pair % 2 == 0 ? (1, 2) : (2, 1);
            var (head, tail) = pair % 2 == 0 ? (3, 5) : (5, 3);
            sql.Append(global::System.Globalization.CultureInfo.InvariantCulture, $"""
                INSERT INTO aispa."ThirdPartyVoucherIssuers" ("Id", "Name", "NormalizedName", "NumberRequired", "BalanceStaysWithIssuer", "IsServiceVoucher", "IsActive", "IsOther", "TenantId")
                VALUES ('{Id(pair, first)}', 'Gutschein {pair}', 'gutschein {pair}', false, false, false, true, false, '{tenant}'),
                       ('{Id(pair, second)}', 'Gutschein {pair}', 'gutschein {pair}', false, false, false, false, false, '{tenant}');
                INSERT INTO aispa."Qualifications" ("Id", "Name", "TenantId")
                VALUES ('{Id(pair, head)}', 'x{pair}', '{tenant}'), ('{Id(pair, 4)}', 'y{pair}', '{tenant}'), ('{Id(pair, tail)}', 'z{pair}', '{tenant}');
                """);
        }

        await ExecuteAsync(localDb, sql.ToString());
        Assert.Equal(0, (await runner.RunOnceAsync(Ct)).Conflicts);

        sql.Clear();
        for (var pair = 1; pair <= 4; pair++)
        {
            sql.Append(global::System.Globalization.CultureInfo.InvariantCulture, $"""
                UPDATE aispa."ThirdPartyVoucherIssuers" SET "IsActive" = false WHERE "NormalizedName" = 'gutschein {pair}' AND "IsActive";
                UPDATE aispa."ThirdPartyVoucherIssuers" SET "IsActive" = true WHERE "Id" = '{Id(pair, pair % 2 == 0 ? 2 : 1)}';
                UPDATE aispa."Qualifications" SET "Name" = 'w{pair}' WHERE "Name" = 'z{pair}';
                UPDATE aispa."Qualifications" SET "Name" = 'z{pair}' WHERE "Name" = 'y{pair}';
                UPDATE aispa."Qualifications" SET "Name" = 'y{pair}' WHERE "Name" = 'x{pair}';
                """);
        }

        await ExecuteAsync(localDb, sql.ToString());
        Assert.Equal(0, (await runner.RunOnceAsync(Ct)).Conflicts);

        const string State = """
            SELECT string_agg(entry, ',' ORDER BY entry) FROM (
                SELECT "Id"::text || "IsActive"::text AS entry FROM aispa."ThirdPartyVoucherIssuers"
                UNION ALL SELECT "Id"::text || "Name" FROM aispa."Qualifications") t
            """;
        Assert.Equal(await ScalarAsync<string>(localDb, State), await ScalarAsync<string>(centralDb, State));
    }

    [Theory]
    [InlineData("""UPDATE aispa."StaffAccess" SET "IsActive" = false WHERE "UserId" = @id""")]
    [InlineData("""UPDATE aispa."StaffAccess" SET "Role" = 'Manager', "ExpiresAt" = now() + interval '30 days' WHERE "UserId" = @id""")]
    [InlineData("""DELETE FROM aispa."AspNetUsers" WHERE "Id" = @id""")]
    public async Task Nehmen_sich_zwei_Inhaberinnen_gegenseitig_den_Zugang_bleibt_auf_beiden_Seiten_die_der_Zentrale(string takeAway)
    {
        var (localDb, centralDb, runner) = await SyncedSpaAsync();
        var eva = await ScalarAsync<string>(localDb, """SELECT "Id" FROM aispa."AspNetUsers" """);
        await AddStaffAsync(localDb, "ben", "Owner");
        await runner.RunOnceAsync(Ct);

        await ExecuteAsync(localDb, takeAway.Replace("@id", "'ben'", StringComparison.Ordinal));
        await ExecuteAsync(centralDb, takeAway.Replace("@id", $"'{eva}'", StringComparison.Ordinal));
        var result = await runner.RunOnceAsync(Ct);

        Assert.True(result.Conflicts > 0);
        Assert.Equal("ben", await ScalarAsync<string>(centralDb, ActiveOwners));
        Assert.Equal("ben", await ScalarAsync<string>(localDb, ActiveOwners));
        Assert.Equal(new SyncResult(0, 0, 0), await runner.RunOnceAsync(Ct));
    }

    [Fact]
    public async Task Uebergabe_der_Inhaberrolle_wird_ohne_Konflikt_uebernommen()
    {
        var (localDb, centralDb, runner) = await SyncedSpaAsync();
        await AddStaffAsync(localDb, "ben", "Manager");
        await runner.RunOnceAsync(Ct);

        await ExecuteAsync(localDb, """UPDATE aispa."StaffAccess" SET "Role" = CASE WHEN "UserId" = 'ben' THEN 'Owner' ELSE 'Manager' END""");

        Assert.Equal(0, (await runner.RunOnceAsync(Ct)).Conflicts);
        Assert.Equal("ben", await ScalarAsync<string>(centralDb, ActiveOwners));
    }

    private const string ActiveOwners = """
        SELECT coalesce(string_agg("UserId", ','), '') FROM aispa."StaffAccess"
         WHERE "Role" = 'Owner' AND "IsActive" AND "ExpiresAt" IS NULL
        """;

    /// <summary>Ein zweiter Zugang nach dem Muster des einzigen vorhandenen.</summary>
    private static Task AddStaffAsync(string connectionString, string id, string role) => ExecuteAsync(connectionString, $$"""
        INSERT INTO aispa."AspNetUsers"
        SELECT (jsonb_populate_record(u, jsonb_build_object('Id', '{{id}}', 'UserName', '{{id}}', 'NormalizedUserName', upper('{{id}}'),
            'Email', NULL, 'NormalizedEmail', NULL))).* FROM aispa."AspNetUsers" u;
        INSERT INTO aispa."StaffAccess"
        SELECT (jsonb_populate_record(a, jsonb_build_object('UserId', '{{id}}', 'Role', '{{role}}'))).* FROM aispa."StaffAccess" a;
        """);

    [Fact]
    public async Task Doppelbuchung_wird_als_einzelner_Konflikt_vermerkt_und_ein_Raumtausch_kommt_an()
    {
        var (localDb, centralDb, runner) = await SyncedSpaAsync();
        var tenant = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Tenants" """);
        var (first, second, mine, theirs) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var (roomA, roomB, roomC) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        string Booking(Guid id, Guid room, int hour) => $"""
            INSERT INTO aispa."ResourceBookings" ("Id", "Kind", "ResourceId", "Slot", "From", "Until", "TenantId")
            VALUES ('{id}', 'Room', '{room}', 0, '2027-01-11 {hour}:00+00', '2027-01-11 {hour}:50+00', '{tenant}');
            """;
        string Qualification(string name) => $"""INSERT INTO aispa."Qualifications" ("Id", "Name", "TenantId") VALUES (gen_random_uuid(), '{name}', '{tenant}');""";
        await ExecuteAsync(localDb, Booking(first, roomA, 10) + Booking(second, roomB, 10));
        await runner.RunOnceAsync(Ct);

        // Hier tauschen zwei Termine den Raum (jede Zeile steht der anderen im Weg), und beide Seiten belegen denselben dritten Raum.
        await ExecuteAsync(localDb, $"""
            UPDATE aispa."ResourceBookings" SET "ResourceId" = CASE WHEN "Id" = '{first}' THEN '{roomB}'::uuid ELSE '{roomA}'::uuid END;
            """ + Booking(mine, roomC, 12) + Qualification("Hier"));
        await ExecuteAsync(centralDb, Booking(theirs, roomC, 12) + Qualification("Zentral"));
        var result = await runner.RunOnceAsync(Ct);

        Assert.Equal(2, result.Conflicts);
        Assert.Equal(2L, await ScalarAsync<long>(localDb,
            "SELECT count(*) FROM sync.conflicts WHERE reason LIKE '%Raum, Person oder Gerät ist zur selben Zeit schon gebucht.'"));
        var swapped = $"""SELECT "ResourceId" FROM aispa."ResourceBookings" WHERE "Id" = '{first}'""";
        Assert.Equal(roomB, await ScalarAsync<Guid>(centralDb, swapped));
        const string Names = """SELECT string_agg("Name", ',' ORDER BY "Name") FROM aispa."Qualifications" """;
        Assert.Equal("Hier,Zentral", await ScalarAsync<string>(centralDb, Names));
        Assert.Equal("Hier,Zentral", await ScalarAsync<string>(localDb, Names));
        Assert.Equal(new SyncResult(0, 0, 0), await runner.RunOnceAsync(Ct));
    }

    [Fact]
    public async Task Neuer_Raum_an_einem_gegenueber_geloeschten_Standort_haelt_den_Abgleich_nicht_auf()
    {
        var (localDb, centralDb, runner) = await SyncedSpaAsync();
        var tenant = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Tenants" """);
        var location = Guid.NewGuid();
        await ExecuteAsync(localDb, $"""
            INSERT INTO aispa."Locations" ("Id", "Name", "TimeZone", "Currency", "GuestMessageDelayMinutes", "TenantId")
            VALUES ('{location}', 'Ischl', 'Europe/Vienna', 'EUR', 0, '{tenant}')
            """);
        await runner.RunOnceAsync(Ct);

        await ExecuteAsync(centralDb, $"""DELETE FROM aispa."Locations" WHERE "Id" = '{location}'""");
        await ExecuteAsync(localDb, $"""
            INSERT INTO aispa."Rooms" ("Id", "LocationId", "Name", "CleaningMinutes", "Places", "IsArea", "IsActive", "TenantId")
            VALUES (gen_random_uuid(), '{location}', 'Sauna', 0, 1, false, true, '{tenant}');
            INSERT INTO aispa."Qualifications" ("Id", "Name", "TenantId") VALUES (gen_random_uuid(), 'Kommt an', '{tenant}');
            """);
        var result = await runner.RunOnceAsync(Ct);

        // Zentral fehlt dem Raum der Standort, hier hält der Raum den Standort fest.
        Assert.Equal(2, result.Conflicts);
        Assert.Equal(1L, await ScalarAsync<long>(centralDb, """SELECT count(*) FROM aispa."Qualifications" WHERE "Name" = 'Kommt an'"""));
        Assert.Equal(new SyncResult(0, 0, 0), await runner.RunOnceAsync(Ct));
    }

    [Theory]
    [InlineData("zentral verlegt")]
    [InlineData("hier abgesagt")]
    [InlineData("von Hand erledigt")]
    public async Task Abgelehnte_Belegung_kommt_nach_sobald_der_Platz_frei_ist(string way)
    {
        var (localDb, centralDb, runner) = await SyncedSpaAsync();
        var tenant = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Tenants" """);
        var (mine, theirs, moved, room) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        string Booking(Guid id, int hour) => $"""
            INSERT INTO aispa."ResourceBookings" ("Id", "Kind", "ResourceId", "Slot", "From", "Until", "TenantId")
            VALUES ('{id}', 'Room', '{room}', 0, '2027-01-11 {hour}:00+00', '2027-01-11 {hour}:50+00', '{tenant}');
            """;
        await ExecuteAsync(localDb, Booking(mine, 10));
        await ExecuteAsync(centralDb, Booking(theirs, 10));
        Assert.Equal(2, (await runner.RunOnceAsync(Ct)).Conflicts);

        // Solange der Platz belegt ist, bleibt es bei denselben zwei Hinweisen, und zentral kommt nichts ins Protokoll.
        var logged = await ScalarAsync<long>(centralDb, "SELECT count(*) FROM sync.changes");
        Assert.Equal(new SyncResult(0, 0, 0), await runner.RunOnceAsync(Ct));
        Assert.Equal(2L, await ScalarAsync<long>(localDb, "SELECT count(*) FROM sync.conflicts"));
        Assert.Equal(logged, await ScalarAsync<long>(centralDb, "SELECT count(*) FROM sync.changes"));

        if (way == "von Hand erledigt")
        {
            await ExecuteAsync(localDb, "UPDATE sync.conflicts SET resolved_at = now()");
        }

        // Verlegen legt wie im Betrieb die Belegung neu an.
        if (way == "hier abgesagt")
        {
            await ExecuteAsync(localDb, $"""DELETE FROM aispa."ResourceBookings" WHERE "Id" = '{mine}'""");
        }
        else
        {
            await ExecuteAsync(centralDb, $"""DELETE FROM aispa."ResourceBookings" WHERE "Id" = '{theirs}';""" + Booking(moved, 14));
        }

        await runner.RunOnceAsync(Ct);

        const string Bookings = """SELECT string_agg("Id"::text, ',' ORDER BY "Id") FROM aispa."ResourceBookings" """;
        var expected = way == "hier abgesagt" ? [theirs] : way == "von Hand erledigt" ? new[] { moved } : [mine, moved];
        Assert.Equal(string.Join(',', expected.Select(i => i.ToString()).Order(StringComparer.Ordinal)), await ScalarAsync<string>(centralDb, Bookings));
        if (way != "von Hand erledigt")
        {
            Assert.Equal(await ScalarAsync<string>(centralDb, Bookings), await ScalarAsync<string>(localDb, Bookings));
        }

        Assert.Equal(0L, await ScalarAsync<long>(localDb, OpenConflicts));
        Assert.Equal(new SyncResult(0, 0, 0), await runner.RunOnceAsync(Ct));
    }

    [Fact]
    public async Task Abgelehnte_Kassazeile_bleibt_sichtbar_und_kommt_mit_ihrem_Elterneintrag_nach()
    {
        var (localDb, centralDb, runner) = await SyncedSpaAsync();
        var tenant = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Tenants" """);
        var location = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Locations" """);
        var (mine, theirs) = (Guid.NewGuid(), Guid.NewGuid());
        string Register(Guid id) => $"""
            INSERT INTO aispa."CashRegisters" ("Id", "LocationId", "Code", "FiscalId", "Country", "IsPractice", "ReceiptHeader", "IsActive", "CreatedAt",
                "LastReceiptNumber", "TurnoverCounter", "TenantId")
            VALUES ('{id}', '{location}', 'K1', 'K1', 'AT', true, '', true, now(), 0, 0, '{tenant}');
            """;
        await ExecuteAsync(localDb, Register(mine) + $"""
            INSERT INTO aispa."CashMovements" ("Id", "RegisterId", "Kind", "Amount", "Reason", "At", "TenantId")
            VALUES (gen_random_uuid(), '{mine}', 'Deposit', 10, 'Wechselgeld', now(), '{tenant}');
            """);
        await ExecuteAsync(centralDb, Register(theirs));
        Assert.Equal(3, (await runner.RunOnceAsync(Ct)).Conflicts);

        var reason = await ScalarAsync<string>(localDb, "SELECT reason FROM sync.conflicts WHERE table_name = 'CashMovements'");
        Assert.StartsWith("Zentral abgelehnt: Noch nicht übertragen", reason, StringComparison.Ordinal);
        var movement = await ScalarAsync<long>(localDb, "SELECT id FROM sync.conflicts WHERE table_name = 'CashMovements'");
        await using (var local = fixture.Factory.WithWebHostBuilder(b =>
                     {
                         b.UseSetting("ConnectionStrings:aispadb", localDb);
                         b.UseSetting("Hosting:Standalone", "true");
                     }))
        {
            using var anonymous = local.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
            var signedIn = await anonymous.PostAsJsonAsync("/api/auth/standalone/login", new PasswordLogin("eva", "seeblick-2026"), TestSpa.Json, Ct);
            using var team = local.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
            team.DefaultRequestHeaders.Add("Cookie", string.Join("; ", signedIn.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0])));
            Assert.Equal(global::System.Net.HttpStatusCode.Conflict,
                (await team.PostAsync($"/api/system/sync/conflicts/{movement}/resolve", null, Ct)).StatusCode);
            var status = await team.GetFromJsonAsync<SyncStatus>("/api/system/sync", TestSpa.Json, Ct);
            Assert.Equal("Kassa", status!.Conflicts.Single(c => c.Id == movement).Area);

            // Auch ihre Kasse nicht: ohne sie käme die Bewegung nie an.
            var register = await ScalarAsync<long>(localDb, "SELECT id FROM sync.conflicts WHERE table_name = 'CashRegisters' AND direction = 'push'");
            Assert.Equal(global::System.Net.HttpStatusCode.Conflict,
                (await team.PostAsync($"/api/system/sync/conflicts/{register}/resolve", null, Ct)).StatusCode);
        }

        await ExecuteAsync(centralDb, $"""UPDATE aispa."CashRegisters" SET "FiscalId" = 'K2' WHERE "Id" = '{theirs}'""");
        Assert.Equal(0, (await runner.RunOnceAsync(Ct)).Conflicts);

        Assert.Equal(1L, await ScalarAsync<long>(centralDb, """SELECT count(*) FROM aispa."CashMovements" """));
        Assert.Equal(0L, await ScalarAsync<long>(localDb, OpenConflicts));
    }

    [Fact]
    public async Task Ein_alter_Konflikt_ueberschreibt_keinen_neueren_Stand_der_Gegenseite()
    {
        var (localDb, centralDb, runner) = await SyncedSpaAsync();
        var tenant = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Tenants" """);
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        string Qualification(Guid id, string name) => $"""INSERT INTO aispa."Qualifications" ("Id", "Name", "TenantId") VALUES ('{id}', '{name}', '{tenant}')""";
        string Rename(Guid id, string name) => $"""UPDATE aispa."Qualifications" SET "Name" = '{name}' WHERE "Id" = '{id}';""";
        await ExecuteAsync(localDb, Qualification(first, "alt"));
        await runner.RunOnceAsync(Ct);
        await ExecuteAsync(localDb, Rename(first, "Sauna"));
        await ExecuteAsync(centralDb, Qualification(second, "Sauna"));
        Assert.Equal(2, (await runner.RunOnceAsync(Ct)).Conflicts);

        // Zentral ist der Eintrag inzwischen neu benannt und der Name frei: Der alte Stand von hier darf nicht darüber.
        await ExecuteAsync(centralDb, Rename(first, "neu") + Rename(second, "frei"));
        await runner.RunOnceAsync(Ct);
        await runner.RunOnceAsync(Ct);

        const string Names = """SELECT string_agg("Name", ',' ORDER BY "Name") FROM aispa."Qualifications" """;
        Assert.Equal("frei,neu", await ScalarAsync<string>(centralDb, Names));
        Assert.Equal("frei,neu", await ScalarAsync<string>(localDb, Names));
        Assert.Equal(0L, await ScalarAsync<long>(localDb, OpenConflicts));

        // Dienstplan: Beide Seiten legen denselben Tag an, dann setzt die zentrale Seite ihn zurück. Der alte Tag von hier taucht dort nicht auf.
        var employee = Guid.NewGuid();
        await ExecuteAsync(localDb, $"""
            INSERT INTO aispa."Employees" ("Id", "DisplayName", "Color", "IsActive", "Languages", "TenantId")
            VALUES ('{employee}', 'Mia', '#000000', true, ARRAY[]::text[], '{tenant}')
            """);
        await runner.RunOnceAsync(Ct);
        string Day(string note) => $"""
            INSERT INTO aispa."RosterDays" ("Id", "EmployeeId", "Date", "Note", "UpdatedAt", "TenantId")
            VALUES (gen_random_uuid(), '{employee}', '2027-01-11', '{note}', now(), '{tenant}')
            """;
        await ExecuteAsync(localDb, Day("hier"));
        await ExecuteAsync(centralDb, Day("zentral"));
        await runner.RunOnceAsync(Ct);
        await ExecuteAsync(centralDb, """DELETE FROM aispa."RosterDays" """);
        await runner.RunOnceAsync(Ct);
        await runner.RunOnceAsync(Ct);
        Assert.Equal(0L, await ScalarAsync<long>(centralDb, """SELECT count(*) FROM aispa."RosterDays" """));
    }

    /// <summary>Ohne die Prüfung an der zentralen Seite entstehen zwei Konten mit derselben Nummer, und Belege mit dem zweiten kommen dort nie an (T-522).</summary>
    [Fact]
    public async Task Erloeskonto_einer_anderen_Stelle_laesst_sich_hier_nicht_noch_einmal_anlegen()
    {
        var (localDb, centralDb, _) = await SyncedSpaAsync();
        var tenant = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Tenants" """);

        // Die Verbindung steht nur in den Optionen: So läuft kein Abgleich nebenher, der die Zeile vorher holt.
        async Task<HttpResponseMessage> CreateAsync(string central, string account)
        {
            await ExecuteAsync(centralDb, $"""INSERT INTO aispa."RevenueAccounts" ("Id", "Code", "Name", "TenantId") VALUES ('{Guid.NewGuid()}', '{account}', 'Massagen', '{tenant}');""");
            await using var local = fixture.Factory.WithWebHostBuilder(b =>
            {
                b.UseSetting("ConnectionStrings:aispadb", localDb);
                b.UseSetting("Hosting:Standalone", "true");
                b.ConfigureServices(services => services.Configure<SyncOptions>(o => o.CentralConnectionString = central));
            });
            using var anonymous = local.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
            var signedIn = await anonymous.PostAsJsonAsync("/api/auth/standalone/login", new PasswordLogin("eva", "seeblick-2026"), TestSpa.Json, Ct);
            using var team = local.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
            team.DefaultRequestHeaders.Add("Cookie", string.Join("; ", signedIn.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0])));
            return await team.PostAsJsonAsync("/api/pos/revenue-accounts", new RevenueAccountInput(account, "Kosmetik", null), TestSpa.Json, Ct);
        }

        var reachable = await CreateAsync(centralDb, "4999");
        // Ohne Verbindung geht das Anlegen weiter wie bisher.
        var offline = await CreateAsync("Host=127.0.0.1;Port=1;Database=x;Username=x;Password=x", "4998");

        Assert.Equal(global::System.Net.HttpStatusCode.BadRequest, reachable.StatusCode);
        Assert.Contains("an einer anderen Stelle", await reachable.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal(global::System.Net.HttpStatusCode.Created, offline.StatusCode);
    }

    private const string OpenConflicts = "SELECT count(*) FROM sync.conflicts WHERE resolved_at IS NULL";

    /// <summary>Ein eingerichteter Einzelplatz, der schon einmal mit einer zentralen Datenbank abgeglichen hat.</summary>
    private async Task<(string Local, string Central, SyncRunner Runner)> SyncedSpaAsync()
    {
        var localDb = await fixture.CreateDatabaseAsync(Ct);
        var centralDb = await fixture.CreateDatabaseAsync(Ct);
        await using var local = fixture.Factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:aispadb", localDb);
            b.UseSetting("Hosting:Standalone", "true");
        });
        await using var central = fixture.Factory.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:aispadb", centralDb));
        _ = central.Server;
        using var anonymous = local.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        (await anonymous.PostAsJsonAsync("/api/auth/standalone/setup",
            new StandaloneSetup("Spa am See", "AT", "Gmunden", "Eva Huber", "eva", "seeblick-2026"), TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        var runner = new SyncRunner(localDb, centralDb, "gmunden");
        await runner.RunOnceAsync(Ct);
        return (localDb, centralDb, runner);
    }

    private static (HealthDataProtector Protector, HealthKeyExchange Keys) Site(string keyId, string code)
    {
        var options = new HealthDataOptions
        {
            CurrentKeyId = keyId,
            Keys = { [keyId] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)) },
            ShareCode = code,
        };
        var ring = new HealthKeyRing();
        return (new HealthDataProtector(Options.Create(options), ring), HealthKeyExchange.From(options, ring)!);
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, db);
        await command.ExecuteNonQueryAsync(Ct);
    }

    private static async Task<T> ScalarAsync<T>(string connectionString, string sql)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, db);
        var value = await command.ExecuteScalarAsync(Ct);
        return value is DBNull ? default! : (T)value!;
    }
}
