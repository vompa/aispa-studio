using System.Text;
using AispaStudio.Desktop.Services;

namespace AispaStudio.Desktop.Tests;

/// <summary>Einzelplatz-Betrieb (ADR 0041): Die App legt Datenbank und API auf diesem PC an und startet sie.</summary>
public sealed class LocalServerTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("aispa-local-");

    private readonly List<LocalServer> _servers = [];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private LocalServerPaths Paths => new(Path.Combine(_root.FullName, "app"), Path.Combine(_root.FullName, "daten"));

    public void Dispose()
    {
        // Ein offener Server hält seine Anmeldung als Datei; Windows löscht den Ordner sonst nicht.
        _servers.ForEach(server => server.Dispose());
        _root.Delete(recursive: true);
    }

    private LocalServer Server(LocalServerPaths paths, IProcessRunner runner, ISecretProtector protector,
        Func<Uri, CancellationToken, Task<bool>>? isApiReady = null, TimeSpan? apiTimeout = null, TimeProvider? time = null,
        TimeSpan? stopTimeout = null, bool demo = false, string? appVersion = null)
    {
        var server = new LocalServer(paths, runner, protector, isApiReady, apiTimeout, time, stopTimeout, demo, appVersion: appVersion);
        _servers.Add(server);
        return server;
    }

    private void InstallPackage()
    {
        foreach (var file in new[] { Paths.Tool("pg_ctl"), Paths.Tool("initdb"), Paths.Tool("psql"), Paths.Tool("createdb"), Paths.Api })
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, "");
        }
    }

    [Fact]
    public async Task Erster_Start_legt_Datenbank_an_startet_sie_und_dann_die_API()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths);
        var ready = 0;
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted && ++ready > 1));
        var steps = new List<string>();

        await server.StartAsync(new SyncProgress(steps), Ct);

        Assert.Equal(["initdb", "pg_ctl status", "pg_ctl start", "psql", "createdb", "api"], runner.Calls);
        Assert.Equal(["Lege die lokale Datenbank an …", "Starte die lokale Datenbank …", "Starte AISPA Studio auf diesem PC …"], steps);
        Assert.Equal(new Uri($"http://127.0.0.1:{server.Config.ApiPort}/"), server.ApiAddress);
        Assert.False(File.Exists(Path.Combine(Paths.DataDirectory, "initdb.tmp")));

        var env = runner.ApiEnvironment!;
        Assert.Equal("true", env["Hosting__Standalone"]);
        Assert.Equal(Paths.WebRoot, env["Hosting__WebRoot"]);
        Assert.Equal(Paths.Logs, env["Logs__Directory"]);
        Assert.Equal("Warning", env["Logging__Console__LogLevel__Default"]);
        Assert.Equal($"http://127.0.0.1:{server.Config.ApiPort}", env["ASPNETCORE_URLS"]);
        Assert.Contains($"Port={server.Config.DatabasePort};Database=aispadb;Username=aispa_app;Password=", env["ConnectionStrings__aispadb"], StringComparison.Ordinal);
        var keyId = env["HealthData__CurrentKeyId"];
        Assert.Matches("^lokal-[0-9a-f]{12}$", keyId);
        Assert.Equal(32, Convert.FromBase64String(env[$"HealthData__Keys__{keyId}"]).Length);
        Assert.Contains($"-p {server.Config.DatabasePort} -c listen_addresses=127.0.0.1", runner.StartArgs, StringComparison.Ordinal);
        Assert.Equal(runner.InitPassword, runner.PsqlPassword);
    }

    [Fact]
    public async Task Links_der_API_zeigen_im_Einzelplatz_auf_die_eigene_Web_Oberflaeche()
    {
        // L18: Ohne eigene Adresse baut die API den Anamnese-Link mit ihrer Vorgabe localhost:5173, dort läuft im Einzelplatz nichts.
        InstallPackage();
        var runner = new FakeRunner(Paths);
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));

        await server.StartAsync(ct: Ct);

        Assert.Equal($"http://127.0.0.1:{server.Config.ApiPort}", runner.ApiEnvironment!["OnlineBooking__PublicUrl"]);
    }

    [Fact]
    public async Task Datenbankprotokoll_wechselt_nur_vor_dem_Start_der_gestoppten_Datenbank()
    {
        // Eine laufende PostgreSQL hält datenbank.log offen; der Wechsel gehört deshalb nur vor „pg_ctl start“.
        InstallPackage();
        Directory.CreateDirectory(Paths.Logs);
        var log = Path.Combine(Paths.Logs, "datenbank.log");
        using (var big = File.Create(log))
        {
            big.SetLength(new LogLimits().MaxSupportLogBytes);
        }

        var running = new FakeRunner(Paths) { DatabaseRunning = true };
        await Server(Paths, running, new PlainProtector(), (_, _) => Task.FromResult(running.ApiStarted)).StartAsync(ct: Ct);

        Assert.True(File.Exists(log));
        Assert.False(File.Exists(Path.Combine(Paths.Logs, "datenbank.1.log")));

        var stopped = new FakeRunner(Paths) { DatabaseExists = true };
        await Server(Paths, stopped, new PlainProtector(), (_, _) => Task.FromResult(stopped.ApiStarted)).StartAsync(ct: Ct);

        Assert.Contains("pg_ctl start", stopped.Calls);
        Assert.True(File.Exists(Path.Combine(Paths.Logs, "datenbank.1.log")));
    }

    [Fact]
    public async Task Zweiter_Start_behaelt_Ports_Passwort_und_Schluessel_und_legt_nichts_neu_an()
    {
        InstallPackage();
        var first = new FakeRunner(Paths);
        var server = Server(Paths, first, new PlainProtector(), (_, _) => Task.FromResult(first.ApiStarted));
        await server.StartAsync(ct: Ct);

        var again = new FakeRunner(Paths) { DatabaseRunning = true, DatabaseExists = true };
        var restarted = Server(Paths, again, new PlainProtector(), (_, _) => Task.FromResult(again.ApiStarted));
        await restarted.StartAsync(ct: Ct);

        Assert.Equal(server.Config, restarted.Config);
        Assert.Equal(["pg_ctl status", "psql", "api"], again.Calls);
        Assert.Equal(first.ApiEnvironment!["ConnectionStrings__aispadb"], again.ApiEnvironment!["ConnectionStrings__aispadb"]);
        Assert.Equal(first.ApiEnvironment["HealthData__CurrentKeyId"], again.ApiEnvironment["HealthData__CurrentKeyId"]);
        var keyId = first.ApiEnvironment["HealthData__CurrentKeyId"];
        Assert.Equal(first.ApiEnvironment[$"HealthData__Keys__{keyId}"], again.ApiEnvironment[$"HealthData__Keys__{keyId}"]);
    }

    private async Task<FakeRunner> StartWithVersionAsync(string version, bool dumpFails = false)
    {
        InstallPackage();
        var runner = new FakeRunner(Paths) { DatabaseRunning = true, DatabaseExists = true, DumpFails = dumpFails };
        Directory.CreateDirectory(Paths.Cluster);
        File.WriteAllText(Path.Combine(Paths.Cluster, "PG_VERSION"), "17");
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted), appVersion: version);
        await server.StartAsync(ct: Ct);
        return runner;
    }

    private string Marker => Path.Combine(Paths.DataDirectory, "app-version.txt");

    [Fact]
    public async Task Neue_Fassung_legt_vor_der_API_einen_Stand_ab_gleiche_Fassung_nicht()
    {
        // Ohne Marke und ohne Spa: nichts zu sichern, nur die Marke.
        var first = await StartWithVersionAsync("1.0.1");
        Assert.Equal(["pg_ctl status", "psql", "psql", "api"], first.Calls);
        Assert.Equal("1.0.1", File.ReadAllText(Marker));

        var update = await StartWithVersionAsync("1.0.2");
        Assert.Equal(["pg_ctl status", "psql", "pg_dump", "api"], update.Calls);
        Assert.Equal("PGDMP", File.ReadAllText(Path.Combine(Paths.DataDirectory, "vor-update-1.0.1.dump")));
        Assert.Equal("1.0.2", File.ReadAllText(Marker));

        var same = await StartWithVersionAsync("1.0.2");
        Assert.DoesNotContain("pg_dump", same.Calls);
    }

    [Fact]
    public async Task Scheitert_der_Stand_vor_dem_Update_laeuft_der_Start_trotzdem_weiter()
    {
        Directory.CreateDirectory(Paths.DataDirectory);
        File.WriteAllText(Marker, "1.0.1");

        var runner = await StartWithVersionAsync("1.0.2", dumpFails: true);

        Assert.Contains("api", runner.Calls);
        Assert.Empty(Directory.GetFiles(Paths.DataDirectory, "vor-update-*"));
        Assert.Contains("Platte voll", File.ReadAllText(Path.Combine(Paths.Logs, "vor-update.log")), StringComparison.Ordinal);
        Assert.Equal("1.0.2", File.ReadAllText(Marker));
    }

    [Fact]
    public async Task Vom_Stand_vor_dem_Update_bleiben_die_letzten_zwei_fremde_Dateien_bleiben_unberuehrt()
    {
        Directory.CreateDirectory(Paths.DataDirectory);
        File.WriteAllText(Marker, "1.0.3");
        var oldest = Path.Combine(Paths.DataDirectory, "vor-update-1.0.1.dump");
        var middle = Path.Combine(Paths.DataDirectory, "vor-update-1.0.2.dump");
        var other = Path.Combine(Paths.DataDirectory, "aispa-20261201-080000.dump");
        File.WriteAllText(oldest, "a");
        File.WriteAllText(middle, "b");
        File.WriteAllText(other, "c");
        File.SetLastWriteTimeUtc(oldest, DateTime.UtcNow.AddDays(-20));
        File.SetLastWriteTimeUtc(middle, DateTime.UtcNow.AddDays(-10));

        await StartWithVersionAsync("1.0.4");

        Assert.False(File.Exists(oldest));
        Assert.True(File.Exists(middle));
        Assert.True(File.Exists(Path.Combine(Paths.DataDirectory, "vor-update-1.0.3.dump")));
        Assert.True(File.Exists(other));
    }

    [Fact]
    public async Task Laeuft_die_API_schon_wird_sie_nicht_doppelt_gestartet()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths) { DatabaseRunning = true, DatabaseExists = true };
        Directory.CreateDirectory(Paths.Cluster);
        File.WriteAllText(Path.Combine(Paths.Cluster, "PG_VERSION"), "17");
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(true));

        await server.StartAsync(ct: Ct);

        Assert.Equal(["pg_ctl status", "psql"], runner.Calls);
    }

    [Fact]
    public async Task Abweichende_PostgreSQL_Hauptversion_startet_die_Datenbank_nicht_und_erklaert_warum()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths) { BundledVersion = "18.1" };
        Directory.CreateDirectory(Paths.Cluster);
        File.WriteAllText(Path.Combine(Paths.Cluster, "PG_VERSION"), "17\n");
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(true));

        var error = await Assert.ThrowsAsync<LocalServerException>(() => server.StartAsync(ct: Ct));

        Assert.Contains("PostgreSQL 17", error.Message, StringComparison.Ordinal);
        Assert.Contains("PostgreSQL 18", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("pg_ctl start", runner.Calls);
    }

    [Fact]
    public async Task Laesst_sich_die_Version_des_Servers_nicht_lesen_startet_die_Datenbank_wie_bisher()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths) { BundledVersion = "" };
        Directory.CreateDirectory(Paths.Cluster);
        File.WriteAllText(Path.Combine(Paths.Cluster, "PG_VERSION"), "17");
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(true));

        await server.StartAsync(ct: Ct);

        Assert.Contains("pg_ctl start", runner.Calls);
    }

    [Fact]
    public async Task Fehlt_das_Paket_erklaert_die_App_was_fehlt()
    {
        var server = Server(Paths, new FakeRunner(Paths), new PlainProtector(), (_, _) => Task.FromResult(false));

        var error = await Assert.ThrowsAsync<LocalServerException>(() => server.StartAsync(ct: Ct));

        Assert.Contains("vollständige Windows-Paket", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Startet_die_API_nicht_zeigt_die_App_das_Protokoll()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths) { ApiExitsImmediately = true };
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(false), TimeSpan.FromSeconds(5));

        var error = await Assert.ThrowsAsync<LocalServerException>(() => server.StartAsync(ct: Ct));

        Assert.Contains("api.log", error.Message, StringComparison.Ordinal);

        // Ein belegter Port steht englisch im Protokoll; die Meldung nennt ihn deutsch.
        var log = Path.Combine(Paths.Logs, "api.log");
        Directory.CreateDirectory(Paths.Logs);
        await File.WriteAllTextAsync(log, "Unhandled exception. System.IO.IOException: Failed to bind to address http://127.0.0.1:55086: address already in use.\n", Ct);
        var taken = await Assert.ThrowsAsync<LocalServerException>(() => server.StartAsync(ct: Ct));
        Assert.StartsWith("Ein anderes Programm belegt den Anschluss 55086,", taken.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("bind", taken.Message, StringComparison.Ordinal);

        // Mit Netzfreigabe kann der andere Port belegt sein; genannt wird der aus dem Protokoll.
        await File.WriteAllTextAsync(log, "Unhandled exception. System.IO.IOException: Failed to bind to address https://[::]:55443: address already in use.\n", Ct);
        var network = await Assert.ThrowsAsync<LocalServerException>(() => server.StartAsync(ct: Ct));
        Assert.StartsWith("Ein anderes Programm belegt den Anschluss 55443,", network.Message, StringComparison.Ordinal);
    }

    /// <summary>Die Hilfe zum Einzelplatz nennt beide Sätze; ein Neustart des PCs hilft in diesen Fällen nicht.</summary>
    [Theory]
    [InlineData("DatabaseBeforeBaselineException", "älteren Vorabversion")]
    [InlineData("DatabaseNewerThanAppException", "neueren Stand")]
    public async Task Lehnt_die_API_die_Datenbank_ab_nennt_die_App_den_Grund(string exception, string reason)
    {
        InstallPackage();
        var server = Server(Paths, new FakeRunner(Paths) { ApiExitsImmediately = true }, new PlainProtector(), (_, _) => Task.FromResult(false), TimeSpan.FromSeconds(5));
        Directory.CreateDirectory(Paths.Logs);
        await File.WriteAllTextAsync(Path.Combine(Paths.Logs, "api.log"), $"Unhandled exception. AispaStudio.Api.Data.{exception}: Diese Datenbank\n", Ct);

        var error = await Assert.ThrowsAsync<LocalServerException>(() => server.StartAsync(ct: Ct));

        Assert.Contains(reason, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("PC neu starten", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ein_nicht_erreichbarer_Ordner_der_Sicherung_ergibt_einen_deutschen_Satz()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths);
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        await server.StartAsync(ct: Ct);
        server.CreateRecoveryKey();

        // Eine Datei an der Stelle des Ordners: Windows meldet das mit einem Systemtext, je nach Sprache englisch.
        var folder = Path.Combine(_root.FullName, "belegt");
        await File.WriteAllTextAsync(folder, "", Ct);
        var error = await Assert.ThrowsAsync<LocalServerException>(() => server.BackupAsync(folder, Ct));

        Assert.Equal($"Der Ordner für die Sicherung ist nicht erreichbar: {folder}. Ist der Datenträger angeschlossen?", error.Message);
        // Der Systemtext steht nur noch im Protokoll.
        Assert.Contains("belegt", await File.ReadAllTextAsync(Path.Combine(Paths.Logs, "sicherung.log"), Ct), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(unchecked((int)0x80070070), "backup:localServer.folderWriteFailed")]
    [InlineData(unchecked((int)0x80070027), "backup:localServer.folderWriteFailed")]
    [InlineData(unchecked((int)0x80070043), "backup:localServer.folderUnreachable")]
    public void Nach_freiem_Platz_fragt_die_Sicherung_nur_wenn_er_fehlt(int code, string key)
    {
        Assert.Equal(key, LocalServer.FolderProblem(new IOException("Systemtext", code)));
    }

    [Fact]
    public async Task Unlesbare_Zugangsdaten_werden_nie_still_ersetzt()
    {
        InstallPackage();
        Directory.CreateDirectory(Paths.DataDirectory);
        File.WriteAllBytes(Paths.Secrets, Encoding.UTF8.GetBytes("kaputt"));
        var server = Server(Paths, new FakeRunner(Paths), new PlainProtector(), (_, _) => Task.FromResult(false));

        var error = await Assert.ThrowsAsync<LocalServerException>(() => server.StartAsync(ct: Ct));

        Assert.Contains("Sicherung", error.Message, StringComparison.Ordinal);
        Assert.Equal("kaputt", File.ReadAllText(Paths.Secrets));
    }

    [Fact]
    public async Task Beenden_stoppt_API_und_Datenbank()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths);
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        await server.StartAsync(ct: Ct);
        File.WriteAllText(Path.Combine(Paths.Cluster, "postmaster.pid"), "1");

        await server.StopAsync();

        // Geordnet über die Stopp-Datei, nicht hart; danach ist die Datei wieder weg.
        Assert.True(runner.ApiStoppedGracefully);
        Assert.False(runner.ApiKilled);
        Assert.False(File.Exists(Paths.StopFile));
        Assert.Equal(Paths.StopFile, runner.ApiEnvironment!["Hosting__StopFile"]);
        Assert.Equal("pg_ctl stop", runner.Calls[^1]);
    }

    [Fact]
    public async Task API_die_nicht_auf_die_Stopp_Datei_reagiert_wird_nach_der_Frist_hart_beendet()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths) { ApiIgnoresStop = true };
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted),
            stopTimeout: TimeSpan.FromMilliseconds(300));
        await server.StartAsync(ct: Ct);

        await server.StopAsync();

        Assert.True(runner.ApiKilled);
        Assert.False(File.Exists(Paths.StopFile));
    }

    [Fact]
    public async Task Nach_dem_Zeitlimit_wartet_Erneut_versuchen_auf_dieselbe_API()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths);
        var answers = false;
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(answers), TimeSpan.FromMilliseconds(50));
        await Assert.ThrowsAsync<LocalServerException>(() => server.StartAsync(ct: Ct));

        var retry = server.StartAsync(ct: Ct);
        await Assert.ThrowsAsync<LocalServerException>(() => retry);

        Assert.Equal(1, runner.Calls.Count(c => c == "api"));
    }

    [Fact]
    public async Task Beendet_sich_die_API_von_selbst_startet_sie_wieder_nach_dem_Beenden_nicht()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths);
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        await server.StartAsync(ct: Ct);

        await server.EnsureApiRunningAsync(Ct);
        Assert.Equal(1, runner.Calls.Count(c => c == "api"));

        runner.Crash();
        await server.EnsureApiRunningAsync(Ct);
        Assert.Equal(2, runner.Calls.Count(c => c == "api"));

        await server.StopAsync();
        await server.EnsureApiRunningAsync(Ct);
        Assert.Equal(2, runner.Calls.Count(c => c == "api"));
    }

    [Fact]
    public async Task Nur_das_letzte_Fenster_beendet_API_und_Datenbank()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths);
        Func<Uri, CancellationToken, Task<bool>> ready = (_, _) =>
        {
            runner.StopFileSeen |= File.Exists(Paths.StopFile);
            return Task.FromResult(runner.ApiStarted && !File.Exists(Paths.StopFile));
        };
        var first = Server(Paths, runner, new PlainProtector(), ready);
        await first.StartAsync(ct: Ct);
        var second = Server(Paths, runner, new PlainProtector(), ready);
        await second.StartAsync(ct: Ct);

        await first.CloseAsync();
        Assert.DoesNotContain("pg_ctl stop", runner.Calls);
        Assert.True(runner.ApiStarted);

        // Die API stammt vom ersten Fenster; das letzte beendet sie über die Stopp-Datei.
        runner.StopFileSeen = false;
        await second.CloseAsync();
        Assert.True(runner.StopFileSeen);
        Assert.Equal("pg_ctl stop", runner.Calls[^1]);
        Assert.False(File.Exists(Paths.StopFile));
    }

    [Fact]
    public async Task Start_waehrend_die_App_noch_beendet_wartet_und_startet_danach_neu()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths) { ApiIgnoresStop = true };
        var closing = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted),
            stopTimeout: TimeSpan.FromMilliseconds(500));
        await closing.StartAsync(ct: Ct);
        var opened = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));

        var close = closing.CloseAsync();
        var steps = new Steps();
        await opened.StartAsync(steps, Ct);
        await close;

        Assert.True(runner.DatabaseRunning);
        Assert.True(runner.ApiStarted);
        Assert.Equal(2, runner.Calls.Count(c => c == "api"));
        Assert.Contains("noch beschäftigt", steps.All[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Schliessen_waehrend_eine_andere_App_startet_laesst_Datenbank_und_API_an()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths);
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        await server.StartAsync(ct: Ct);

        using (HoldLock())
        {
            await server.CloseAsync();
        }

        Assert.DoesNotContain("pg_ctl stop", runner.Calls);
        Assert.True(runner.ApiStarted);
    }

    [Fact]
    public async Task Schliessen_waehrend_des_eigenen_Starts_bricht_das_Warten_ab_und_beendet_die_Datenbank()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths);
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(false));
        var start = server.StartAsync(ct: Ct);
        Assert.False(start.IsCompleted);

        await server.CloseAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => start);
        Assert.Equal("pg_ctl stop", runner.Calls[^1]);
        Assert.False(runner.ApiStarted);
    }

    [Fact]
    public async Task Schliessen_wartet_auf_jeden_eigenen_Start_nicht_nur_auf_den_letzten()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths) { HoldDatabaseStart = new() };
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        var first = server.StartAsync(ct: Ct);
        var second = server.StartAsync(ct: Ct);

        var close = server.CloseAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => second);
        runner.HoldDatabaseStart.SetResult();
        await close;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        Assert.False(runner.DatabaseRunning);
        Assert.False(runner.ApiStarted);
    }

    /// <summary>Wie eine andere App, die gerade startet oder beendet.</summary>
    private FileStream HoldLock() =>
        new(Path.Combine(Paths.DataDirectory, "server.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

    private sealed class Steps : IProgress<string>
    {
        public List<string> All { get; } = [];

        public void Report(string value) => All.Add(value);
    }

    [Fact]
    public async Task Zentrale_Datenbank_wird_geschuetzt_gemerkt_und_die_API_neu_gestartet()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths);
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        await server.StartAsync(ct: Ct);
        var password = runner.ApiEnvironment!["ConnectionStrings__aispadb"];
        Assert.False(runner.ApiEnvironment.ContainsKey("Sync__CentralConnectionString"));
        Assert.Null(server.CentralDescription);

        const string Central = "Host=db.spa-am-see.at;Database=aispadb;Username=gmunden;Password=geheim;SSL Mode=Require";
        Assert.Throws<LocalServerException>(() => server.SetShareCode("K7QM-2XRT"));
        Assert.Null(server.ShareCode);
        Assert.Equal("K7QM-2XRT-H9PW-4CNE-YB3D-ZF6A", server.SetShareCode("k7qm 2xrt h9pw 4cne yb3d zf6a"));
        Assert.True(await server.SetCentralAsync($"  {Central} ", Ct));

        Assert.Equal(["api", "api"], runner.Calls.Where(c => c == "api"));
        Assert.Equal(Central, runner.ApiEnvironment!["Sync__CentralConnectionString"]);
        Assert.Equal(password, runner.ApiEnvironment["ConnectionStrings__aispadb"]);
        Assert.Equal("K7QM-2XRT-H9PW-4CNE-YB3D-ZF6A", runner.ApiEnvironment["HealthData__ShareCode"]);
        Assert.Equal("db.spa-am-see.at · aispadb", server.CentralDescription);
        Assert.Contains("geheim", File.ReadAllText(Paths.Secrets), StringComparison.Ordinal);
        Assert.False(File.Exists(Paths.Secrets + ".neu"));

        // Nächster Start der App: die Angabe ist noch da.
        var again = new FakeRunner(Paths) { DatabaseRunning = true, DatabaseExists = true };
        var restarted = Server(Paths, again, new PlainProtector(), (_, _) => Task.FromResult(again.ApiStarted));
        await restarted.StartAsync(ct: Ct);
        Assert.Equal(Central, again.ApiEnvironment!["Sync__CentralConnectionString"]);
        Assert.Equal("K7QM-2XRT-H9PW-4CNE-YB3D-ZF6A", again.ApiEnvironment["HealthData__ShareCode"]);
        Assert.Equal(29, restarted.SetShareCode(null).Length);

        Assert.True(await restarted.SetCentralAsync(null, Ct));
        Assert.False(again.ApiEnvironment!.ContainsKey("Sync__CentralConnectionString"));
        Assert.Null(restarted.CentralDescription);
    }

    [Fact]
    public async Task Freigabe_im_Netz_startet_die_API_mit_HTTPS_und_behaelt_Zertifikat_und_Port()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths);
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        await server.StartAsync(ct: Ct);
        Assert.Null(server.Network);
        Assert.False(runner.ApiEnvironment!.ContainsKey("Kestrel__Endpoints__Netz__Url"));

        Assert.True(await server.SetSharedAsync(true, Ct));

        Assert.Equal(["api", "api"], runner.Calls.Where(c => c == "api"));
        var env = runner.ApiEnvironment!;
        var port = server.Config.NetworkPort;
        Assert.True(port > 0);
        Assert.False(env.ContainsKey("ASPNETCORE_URLS"));
        Assert.Equal($"http://127.0.0.1:{server.Config.ApiPort}", env["Kestrel__Endpoints__Lokal__Url"]);
        Assert.Equal($"https://*:{port}", env["Kestrel__Endpoints__Netz__Url"]);
        Assert.Equal(Paths.NetworkCertificate, env["Kestrel__Endpoints__Netz__Certificate__Path"]);
        using (var certificate = System.Security.Cryptography.X509Certificates.X509CertificateLoader.LoadPkcs12FromFile(
            Paths.NetworkCertificate, env["Kestrel__Endpoints__Netz__Certificate__Password"]))
        {
            Assert.True(certificate.HasPrivateKey);
            Assert.Equal(NetworkShare.Code(certificate), server.Network!.Code);
        }

        var code = server.Network.Code;
        Assert.Matches("^[0-9A-F]{4}(-[0-9A-F]{4}){4}$", code);
        Assert.Contains(new Uri($"https://{Environment.MachineName}:{port}/"), server.Network.Addresses);
        Assert.Contains(env["Kestrel__Endpoints__Netz__Certificate__Password"], File.ReadAllText(Paths.Secrets), StringComparison.Ordinal);

        // Zurücknehmen: wieder nur lokal. Erneut freigeben behält Zertifikat und Port, damit die anderen PCs nichts neu eintragen.
        Assert.True(await server.SetSharedAsync(false, Ct));
        Assert.Null(server.Network);
        Assert.Equal($"http://127.0.0.1:{server.Config.ApiPort}", runner.ApiEnvironment!["ASPNETCORE_URLS"]);
        Assert.False(runner.ApiEnvironment.ContainsKey("Kestrel__Endpoints__Netz__Url"));

        var again = new FakeRunner(Paths) { DatabaseRunning = true, DatabaseExists = true };
        var restarted = Server(Paths, again, new PlainProtector(), (_, _) => Task.FromResult(again.ApiStarted));
        Assert.False(await restarted.SetSharedAsync(true, Ct));
        await restarted.StartAsync(ct: Ct);
        Assert.Equal((port, code), (restarted.Config.NetworkPort, restarted.Network!.Code));
        Assert.Equal($"https://*:{port}", again.ApiEnvironment!["Kestrel__Endpoints__Netz__Url"]);
    }

    [Fact]
    public async Task Freigabe_im_Netz_waehlt_einen_anderen_Port_wenn_der_Standardport_belegt_ist()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths);
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        await server.StartAsync(ct: Ct);

        // Nur auf Loopback belegen: ein Listener auf allen Netzwerkkarten löst die Firewall-Abfrage von Windows aus (T-178).
        var blocker = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, NetworkShare.DefaultPort);
        try
        {
            blocker.Start();
        }
        catch (System.Net.Sockets.SocketException)
        {
            // Schon von einem anderen Programm belegt: Die Erwartung gilt genauso.
        }

        try
        {
            Assert.True(await server.SetSharedAsync(true, Ct));
        }
        finally
        {
            blocker.Stop();
        }

        Assert.True(server.Config.NetworkPort > 0);
        Assert.NotEqual(NetworkShare.DefaultPort, server.Config.NetworkPort);
    }

    [Theory]
    [InlineData("Host=db.spa.at;Username=gmunden", "Server (Host), Datenbank")]
    [InlineData("Host=127.0.0.1;Port={0};Database=aispadb;Username=aispa_app", "Datenbank dieses PCs")]
    [InlineData("Host=db.spa.at;Database", "nicht lesbar")]
    public async Task Falsche_Angabe_fuer_die_Zentrale_wird_erklaert_und_nicht_gespeichert(string connection, string message)
    {
        InstallPackage();
        var runner = new FakeRunner(Paths);
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        await server.StartAsync(ct: Ct);
        var before = File.ReadAllText(Paths.Secrets);

        var error = await Assert.ThrowsAsync<LocalServerException>(() =>
            server.SetCentralAsync(string.Format(System.Globalization.CultureInfo.InvariantCulture, connection, server.Config.DatabasePort), Ct));

        Assert.Contains(message, error.Message, StringComparison.Ordinal);
        Assert.Equal(before, File.ReadAllText(Paths.Secrets));
        Assert.Single(runner.Calls, c => c == "api");
    }

    private static readonly DateOnly BackupToday = new(2026, 12, 27);

    private static string[] BackupNames(params string[] days) => [.. days.Select(day => $"aispa-{day}-080000.dump")];

    [Fact]
    public void Sicherungen_zwei_am_selben_Tag_zaehlen_als_ein_Tagesstand()
    {
        // 14 Tage 23.10. bis 05.11. (der 05.11. doppelt), dazu der 22.10. und die erste Sicherung des Oktobers (01.10.).
        var days = Enumerable.Range(23, 9).Select(d => $"202610{d}").Concat(Enumerable.Range(1, 5).Select(d => $"2026110{d}"));
        var names = BackupNames(["20261001", "20261022", .. days]).Append("aispa-20261105-230000.dump");

        var delete = LocalServer.SelectBackupsToDelete(names, BackupToday);

        Assert.Equal(["aispa-20261022-080000.dump", "aispa-20261105-080000.dump"], delete.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Sicherungen_behalten_14_Tage_und_den_ersten_jedes_Monats()
    {
        var november = Enumerable.Range(1, 20).Select(d => $"202611{d:00}");
        var names = BackupNames(["20260901", "20260915", "20261003", "20261020", .. november]);

        var delete = LocalServer.SelectBackupsToDelete(names, BackupToday);

        Assert.Equal(
            ["aispa-20260915-080000.dump", "aispa-20261020-080000.dump", .. Enumerable.Range(2, 5).Select(d => $"aispa-202611{d:00}-080000.dump")],
            delete.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Sicherungen_Monatserste_aelter_als_12_Monate_fallen_weg_und_fremde_Dateien_bleiben()
    {
        var names = BackupNames(["20251201", "20260101", "20260115", .. Enumerable.Range(23, 8).Select(d => $"202611{d}"), .. Enumerable.Range(1, 6).Select(d => $"2026120{d}")])
            .Concat(["notiz.txt", "aispa-20200101-000000.dump.teil", "aispa-abc.dump", "aispa-20200101.dump"]);

        var delete = LocalServer.SelectBackupsToDelete(names, BackupToday);

        Assert.Equal(["aispa-20251201-080000.dump", "aispa-20260115-080000.dump"], delete.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Sicherungen_mit_Namen_im_thailaendischen_Kalender_verdraengen_die_neue_Sicherung_nicht()
    {
        // Die Aufgabe von Windows schrieb unter th-TH das Jahr 2569 in den Namen; 14 solche Tage liegen im Ordner, dazu die neue Sicherung von heute.
        var names = BackupNames([.. Enumerable.Range(1, 14).Select(d => $"256912{d:00}"), "20261227"]);

        var delete = LocalServer.SelectBackupsToDelete(names, BackupToday);

        Assert.Empty(delete);
    }

    [Fact]
    public void Sicherungen_mit_unplausiblem_Datum_bleiben_liegen_und_zaehlen_nicht_mit()
    {
        // Persischer Kalender (Jahr 1405), ein Tag nach morgen und ein Datum, das es nicht gibt: weder gelöscht noch als Tagesstand gezählt.
        string[] implausible = ["14050115", "14050215", "14050315", "20261229", "20261340"];
        var names = BackupNames([.. implausible, .. Enumerable.Range(1, 16).Select(d => $"202612{d:00}"), "20261228"]);

        var delete = LocalServer.SelectBackupsToDelete(names, BackupToday);

        // Von den Tagen 01.12. bis 16.12. und morgen (28.12.) bleiben die 14 jüngsten und der Monatserste: nur der 02.12. und der 03.12. fallen weg.
        Assert.Equal(["aispa-20261202-080000.dump", "aispa-20261203-080000.dump"], delete.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Sicherung_mit_Schluessel_daneben_und_nur_die_letzten_14()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths);
        var time = new ManualTime(new DateTimeOffset(2026, 10, 19, 6, 0, 0, TimeSpan.Zero));
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted), time: time);
        await server.StartAsync(ct: Ct);
        var folder = Path.Combine(_root.FullName, "sicherung");

        var missing = await Assert.ThrowsAsync<LocalServerException>(() => server.BackupAsync(folder, Ct));
        Assert.Contains("Wiederherstellungsschlüssel", missing.Message, StringComparison.Ordinal);
        Assert.False(server.HasRecoveryKey);
        Assert.False(File.Exists(Paths.RecoveryFile));

        var code = server.CreateRecoveryKey();
        Assert.Matches("^([A-HJKMNP-Z2-9]{4}-){5}[A-HJKMNP-Z2-9]{4}$", code);
        Assert.True(server.HasRecoveryKey);

        // Für „Passwort vergessen“ liest die laufende API dieselbe Datei; ein neuer Schlüssel gilt ohne Neustart.
        Assert.Equal(Paths.RecoveryFile, runner.ApiEnvironment!["Hosting__RecoveryFile"]);
        Assert.Equal(runner.ApiEnvironment[$"HealthData__Keys__{runner.ApiEnvironment["HealthData__CurrentKeyId"]}"],
            RecoveryKey.Open(File.ReadAllText(Paths.RecoveryFile), code).Key);
        for (var day = 0; day < 16; day++)
        {
            await server.BackupAsync(folder, Ct);
            time.Advance(TimeSpan.FromDays(1));
        }

        var dumps = Directory.GetFiles(folder, "*.dump").Select(Path.GetFileName).Order(StringComparer.Ordinal).ToList();
        // 14 Tage (21.10. bis 03.11.) plus die erste Sicherung des Oktobers (19.10.).
        Assert.Equal(LocalServer.BackupsKept + 1, dumps.Count);
        Assert.Equal("aispa-20261019-080000.dump", dumps[0]);
        Assert.Equal("aispa-20261021-080000.dump", dumps[1]);
        Assert.Equal(LocalServer.BackupsKept + 1, Directory.GetFiles(folder, "*.schluessel.json").Length);
        Assert.Contains("-Fc", runner.DumpArgs, StringComparison.Ordinal);
        Assert.Equal(runner.InitPassword, runner.DumpPassword);

        // Auf einem anderen PC: mit dem Code kommt der Schlüssel für Gesundheitsdaten zurück, mit einem falschen nicht.
        var env = runner.ApiEnvironment!;
        var key = RecoveryKey.Open(File.ReadAllText(Path.Combine(folder, "aispa-20261021-080000.schluessel.json")), code.ToLowerInvariant().Replace("-", " ", StringComparison.Ordinal));
        Assert.Equal(env["HealthData__CurrentKeyId"], key.KeyId);
        Assert.Equal(env[$"HealthData__Keys__{key.KeyId}"], key.Key);
        Assert.Throws<LocalServerException>(() => RecoveryKey.Open(File.ReadAllText(Path.Combine(folder, "aispa-20261021-080000.schluessel.json")),
            RecoveryKey.NewCode()));
    }

    [Fact]
    public async Task Fehlgeschlagene_Sicherung_hinterlaesst_keine_halbe_Datei()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths) { DumpFails = true };
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        await server.StartAsync(ct: Ct);
        server.CreateRecoveryKey();
        var folder = Path.Combine(_root.FullName, "sicherung");

        var error = await Assert.ThrowsAsync<LocalServerException>(() => server.BackupAsync(folder, Ct));

        Assert.Contains("Platte voll", error.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(folder));
    }

    /// <summary>Einzelplatz „Gmunden“ mit einer Sicherung; gibt Code, Pfad der Sicherung und die Umgebung der API zurück.</summary>
    private async Task<(string Code, string Dump, IReadOnlyDictionary<string, string> Env)> BackedUpAsync()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths);
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        await server.StartAsync(ct: Ct);
        var code = server.CreateRecoveryKey();
        var dump = await server.BackupAsync(Path.Combine(_root.FullName, "sicherung"), Ct);
        await server.StopAsync();
        return (code, dump, runner.ApiEnvironment!);
    }

    [Fact]
    public async Task Sicherung_ohne_laufende_App_startet_die_Datenbank_nur_dafuer()
    {
        var (_, _, _) = await BackedUpAsync();
        var folder = Path.Combine(_root.FullName, "abends");

        // Datenbank aus, App zu: starten, sichern, wieder beenden; die API startet nicht.
        var runner = new FakeRunner(Paths) { DatabaseExists = true };
        var task = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(false));
        var dump = await task.BackupUnattendedAsync(folder, Ct);
        Assert.True(File.Exists(dump));
        Assert.Equal(["pg_ctl status", "pg_ctl status", "pg_ctl start", "psql", "pg_dump", "pg_ctl stop"], runner.Calls);

        // Ist die App inzwischen gestartet, bleibt die Datenbank an.
        runner.Calls.Clear();
        var app = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        await app.StartAsync(ct: Ct);

        // Lief die Datenbank schon (App offen), wird sie weder gestartet noch beendet.
        runner.Calls.Clear();
        await task.BackupUnattendedAsync(folder, Ct);
        Assert.Equal(["pg_ctl status", "pg_dump"], runner.Calls);
    }

    /// <summary>Wie die echte API: antwortet, bis sie die Stopp-Datei sieht.</summary>
    private static Func<Uri, CancellationToken, Task<bool>> Ready(FakeRunner runner) => (_, _) =>
    {
        runner.ApiStarted &= !File.Exists(runner.StopFile);
        return Task.FromResult(runner.ApiStarted);
    };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task App_schliesst_waehrend_der_Sicherung_danach_sind_Server_und_Datenbank_aus(bool appOpensFirst)
    {
        await BackedUpAsync();
        var runner = new FakeRunner(Paths) { DatabaseExists = true, HoldDump = new() };
        var app = Server(Paths, runner, new PlainProtector(), Ready(runner));
        var task = Server(Paths, runner, new PlainProtector(), Ready(runner));
        if (appOpensFirst)
        {
            await app.StartAsync(ct: Ct);
        }

        var backup = task.BackupUnattendedAsync(Path.Combine(_root.FullName, "abends"), Ct);
        await app.StartAsync(ct: Ct);
        await app.CloseAsync();
        Assert.True(runner.DatabaseRunning);
        runner.HoldDump.SetResult();

        Assert.True(File.Exists(await backup));
        Assert.False(runner.ApiStarted);
        Assert.False(runner.DatabaseRunning);
    }

    [Fact]
    public async Task Sicherung_laesst_der_offenen_App_Server_und_Datenbank_bis_sie_schliesst()
    {
        await BackedUpAsync();
        var runner = new FakeRunner(Paths) { DatabaseExists = true };
        var app = Server(Paths, runner, new PlainProtector(), Ready(runner));
        // Zweimal gestartet, z. B. nach „Erneut versuchen“: zählt als ein Fenster.
        await app.StartAsync(ct: Ct);
        await app.StartAsync(ct: Ct);

        await Server(Paths, runner, new PlainProtector(), Ready(runner)).BackupUnattendedAsync(Path.Combine(_root.FullName, "abends"), Ct);
        Assert.True(runner.ApiStarted);
        Assert.True(runner.DatabaseRunning);

        await app.CloseAsync();
        Assert.False(runner.ApiStarted);
        Assert.False(runner.DatabaseRunning);
    }

    [Fact]
    public async Task App_schliesst_im_eigenen_Start_waehrend_der_Sicherung_und_laesst_keinen_Server_zurueck()
    {
        await BackedUpAsync();
        var runner = new FakeRunner(Paths) { DatabaseExists = true, HoldDump = new() };
        var backup = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(false))
            .BackupUnattendedAsync(Path.Combine(_root.FullName, "abends"), Ct);
        var app = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(false));
        var start = app.StartAsync(ct: Ct);
        while (!runner.ApiStarted)
        {
            await Task.Delay(20, Ct);
        }

        await app.CloseAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => start);
        Assert.False(runner.ApiStarted);
        Assert.True(runner.DatabaseRunning);

        runner.HoldDump.SetResult();
        await backup;
        Assert.False(runner.DatabaseRunning);
    }

    [Fact]
    public async Task Fenster_das_die_Sperre_beim_Schliessen_nicht_bekommt_zaehlt_fuer_das_naechste_nicht_mehr()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths);
        var first = Server(Paths, runner, new PlainProtector(), Ready(runner));
        var second = Server(Paths, runner, new PlainProtector(), Ready(runner));
        await first.StartAsync(ct: Ct);
        await second.StartAsync(ct: Ct);

        using (HoldLock())
        {
            await first.CloseAsync();
        }

        Assert.True(runner.DatabaseRunning);
        await second.CloseAsync();
        Assert.False(runner.ApiStarted);
        Assert.False(runner.DatabaseRunning);
    }

    [Fact]
    public async Task Schliessen_bricht_den_Neustart_der_API_ab_und_ein_neues_Fenster_wartet_so_lange()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths);
        var answers = true;
        Func<Uri, CancellationToken, Task<bool>> ready = (_, _) => Task.FromResult(answers && runner.ApiStarted);
        var closing = Server(Paths, runner, new PlainProtector(), ready);
        await closing.StartAsync(ct: Ct);
        answers = false;
        var restart = closing.SetCentralAsync(null, Ct);
        var start = Server(Paths, runner, new PlainProtector(), ready).StartAsync(ct: Ct);
        await Task.WhenAny(start, Task.Delay(300, Ct));
        Assert.Equal(2, runner.Calls.Count(c => c == "api"));

        // Gespeichert ist die Einstellung schon; sie gilt ab dem nächsten Start.
        await closing.CloseAsync();
        Assert.False(await restart);

        answers = true;
        await start;
        Assert.Equal(3, runner.Calls.Count(c => c == "api"));
        Assert.True(runner.ApiStarted);
        Assert.True(runner.DatabaseRunning);
    }

    [Fact]
    public async Task Server_der_nie_geantwortet_hat_bleibt_beim_Schliessen_nicht_zurueck()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths);
        Func<Uri, CancellationToken, Task<bool>> ready = (_, _) => Task.FromResult(false);
        var other = Server(Paths, runner, new PlainProtector(), ready, apiTimeout: TimeSpan.Zero);
        await Assert.ThrowsAsync<LocalServerException>(() => other.StartAsync(ct: Ct));
        runner.Crash();
        var app = Server(Paths, runner, new PlainProtector(), ready, apiTimeout: TimeSpan.Zero);
        await Assert.ThrowsAsync<LocalServerException>(() => app.StartAsync(ct: Ct));
        Assert.True(runner.ApiStarted);

        await app.CloseAsync();

        Assert.False(runner.ApiStarted);
        Assert.True(runner.DatabaseRunning);
    }

    [Fact]
    public async Task Rest_eines_Absturzes_zaehlt_nicht_als_Fenster()
    {
        InstallPackage();
        Directory.CreateDirectory(Paths.Instances);
        var left = Path.Combine(Paths.Instances, "absturz.lock");
        await File.WriteAllTextAsync(left, "", Ct);
        var runner = new FakeRunner(Paths);
        var server = Server(Paths, runner, new PlainProtector(), Ready(runner));

        await server.StartAsync(ct: Ct);
        Assert.False(File.Exists(left));

        await server.CloseAsync();
        Assert.False(runner.DatabaseRunning);
    }

    [Fact]
    public async Task Sicherung_wartet_solange_eine_App_noch_beendet()
    {
        await BackedUpAsync();
        var runner = new FakeRunner(Paths) { DatabaseExists = true };
        var task = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(false));

        Task<string> backup;
        using (HoldLock())
        {
            backup = task.BackupUnattendedAsync(Path.Combine(_root.FullName, "abends"), Ct);
            Assert.Empty(runner.Calls);
        }

        Assert.True(File.Exists(await backup));
        Assert.Equal("pg_ctl stop", runner.Calls[^1]);
    }

    [Fact]
    public async Task Sicherung_ohne_lokale_Datenbank_meldet_den_Grund()
    {
        InstallPackage();
        var server = Server(Paths, new FakeRunner(Paths), new PlainProtector(), (_, _) => Task.FromResult(false));
        var error = await Assert.ThrowsAsync<LocalServerException>(() => server.BackupUnattendedAsync(_root.FullName, Ct));
        Assert.Contains("keine lokale Datenbank", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Windows_Aufgabe_sichert_nur_wenn_eingerichtet_und_faellig()
    {
        var (_, _, _) = await BackedUpAsync();
        var runner = new FakeRunner(Paths) { DatabaseExists = true };
        var time = new ManualTime(new DateTimeOffset(2026, 10, 19, 21, 0, 0, TimeSpan.Zero));
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(false), time: time);
        var settings = new MemorySettingsStore();
        var log = new StringWriter();

        // Kein Einzelplatz oder kein Ordner: nichts zu tun.
        Assert.Equal(0, await ScheduledBackup.RunAsync(server, settings, time, log, Ct));
        Assert.DoesNotContain("pg_dump", runner.Calls);

        var folder = Path.Combine(_root.FullName, "abends");
        settings.Save(new DesktopSettings(Standalone: true, BackupFolder: folder, LastBackupAt: time.GetUtcNow().AddHours(-3)));
        Assert.Equal(0, await ScheduledBackup.RunAsync(server, settings, time, log, Ct));
        Assert.DoesNotContain("pg_dump", runner.Calls);
        Assert.Contains("Nicht fällig", log.ToString(), StringComparison.Ordinal);

        time.Advance(TimeSpan.FromHours(10));
        Assert.Equal(0, await ScheduledBackup.RunAsync(server, settings, time, log, Ct));
        Assert.Contains("pg_dump", runner.Calls);
        Assert.Equal(time.GetUtcNow(), settings.Load().LastBackupAt);
        Assert.Single(Directory.GetFiles(folder, "*.dump"));

        // Fehler: Exit-Code 1, Grund im Protokoll, Zeitpunkt der letzten Sicherung bleibt.
        runner.DumpFails = true;
        var last = settings.Load().LastBackupAt;
        time.Advance(TimeSpan.FromDays(1));
        Assert.Equal(1, await ScheduledBackup.RunAsync(server, settings, time, log, Ct));
        Assert.Contains("Fehlgeschlagen: Die Sicherung ist fehlgeschlagen", log.ToString(), StringComparison.Ordinal);
        Assert.Equal(last, settings.Load().LastBackupAt);
    }

    [Fact]
    public async Task Windows_Aufgabe_wird_mit_schtasks_angelegt()
    {
        var runner = new FakeRunner(Paths);
        var app = @"C:\Programme\AISPA & Co\AispaStudio.Desktop.exe";
        var scheduler = new WindowsBackupScheduler(runner, app, _root.FullName);

        Assert.Null(await scheduler.RegisterAsync(Ct));
        Assert.Equal(["schtasks"], runner.Calls);
        Assert.Equal(["/Create", "/TN", WindowsBackupScheduler.TaskName, "/XML"], runner.LastArgs.Take(4));
        Assert.Equal("/F", runner.LastArgs[^1]);
        Assert.Contains(@"<Command>C:\Programme\AISPA &amp; Co\AispaStudio.Desktop.exe</Command>", runner.LastXml, StringComparison.Ordinal);
        Assert.Contains("<Arguments>--sichern</Arguments>", runner.LastXml, StringComparison.Ordinal);
        Assert.Contains("<StartWhenAvailable>true</StartWhenAvailable>", runner.LastXml, StringComparison.Ordinal);
        Assert.Contains("<LogonType>InteractiveToken</LogonType>", runner.LastXml, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(_root.FullName, "aispa-sicherung-*.xml"));
        System.Xml.Linq.XDocument.Parse(runner.LastXml);

        runner.SchtasksFails = true;
        Assert.Equal("FEHLER: Zugriff verweigert", await scheduler.RegisterAsync(Ct));
    }

    [Fact]
    public async Task Windows_Aufgabe_wird_bei_der_Deinstallation_geloescht()
    {
        var runner = new FakeRunner(Paths);
        var scheduler = new WindowsBackupScheduler(runner, @"C:\Programme\AISPA\AispaStudio.Desktop.exe", _root.FullName);

        Assert.Null(await scheduler.UnregisterAsync(Ct));
        Assert.Equal(["schtasks"], runner.Calls);
        // Ohne /F fragt schtasks nach und die Deinstallation wartet auf eine Antwort, die niemand geben kann.
        Assert.Equal(["/Delete", "/TN", WindowsBackupScheduler.TaskName, "/F"], runner.LastArgs);

        runner.SchtasksFails = true;
        Assert.Equal("FEHLER: Zugriff verweigert", await scheduler.UnregisterAsync(Ct));
    }

    private LocalServerPaths NewPc => new(Path.Combine(_root.FullName, "app"), Path.Combine(_root.FullName, "neuer-pc"));

    [Fact]
    public async Task Neuer_PC_stellt_die_Sicherung_mit_Schluessel_wieder_her()
    {
        var (code, dump, before) = await BackedUpAsync();
        var runner = new FakeRunner(NewPc) { TenantCount = 0 };
        var server = Server(NewPc, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        await server.StartAsync(ct: Ct);
        var steps = new List<string>();

        await server.RestoreAsync(dump, code.ToLowerInvariant(), new SyncProgress(steps), Ct);

        Assert.EndsWith($"-d aispadb --no-owner --no-privileges --exit-on-error --single-transaction {dump}", runner.RestoreArgs, StringComparison.Ordinal);
        Assert.Equal(["Lege die bisherigen Daten beiseite …", "Lege die lokale Datenbank neu an …", "Spiele die Sicherung ein …",
            "Starte AISPA Studio auf diesem PC …"], steps);
        var keyId = before["HealthData__CurrentKeyId"];
        Assert.Equal(keyId, runner.ApiEnvironment!["HealthData__CurrentKeyId"]);
        Assert.Equal(before[$"HealthData__Keys__{keyId}"], runner.ApiEnvironment[$"HealthData__Keys__{keyId}"]);
        Assert.NotEqual(before["ConnectionStrings__aispadb"], runner.ApiEnvironment["ConnectionStrings__aispadb"]);
        Assert.Equal(runner.InitPassword, runner.RestorePassword);
        Assert.True(server.HasRecoveryKey);
        Assert.Single(Directory.GetDirectories(NewPc.DataDirectory, "pg-vor-wiederherstellung-*"));
        Assert.Single(Directory.GetFiles(NewPc.DataDirectory, "zugang-vor-wiederherstellung-*.bin"));
    }

    [Fact]
    public async Task Wiederherstellen_ueberschreibt_nie_ein_eingerichtetes_Spa()
    {
        var (code, dump, _) = await BackedUpAsync();
        var runner = new FakeRunner(NewPc) { TenantCount = 1 };
        var server = Server(NewPc, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        await server.StartAsync(ct: Ct);

        var error = await Assert.ThrowsAsync<LocalServerException>(() => server.RestoreAsync(dump, code, ct: Ct));

        Assert.Contains("schon ein Spa eingerichtet", error.Message, StringComparison.Ordinal);
        Assert.Equal("", runner.RestoreArgs);
        Assert.Empty(Directory.GetDirectories(NewPc.DataDirectory, "pg-*"));
    }

    [Fact]
    public async Task Unlesbare_Zugangsdaten_werden_beiseitegelegt_und_die_Sicherung_eingespielt()
    {
        var (code, dump, _) = await BackedUpAsync();
        Directory.CreateDirectory(Path.Combine(NewPc.Cluster));
        File.WriteAllText(Path.Combine(NewPc.Cluster, "PG_VERSION"), "17");
        File.WriteAllText(NewPc.Secrets, "kaputt");
        var runner = new FakeRunner(NewPc);
        var server = Server(NewPc, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        await Assert.ThrowsAsync<LocalServerException>(() => server.StartAsync(ct: Ct));

        await server.RestoreAsync(dump, code, ct: Ct);

        Assert.NotEqual("", runner.RestoreArgs);
        Assert.Equal("kaputt", File.ReadAllText(Assert.Single(Directory.GetFiles(NewPc.DataDirectory, "zugang-vor-wiederherstellung-*.bin"))));
        Assert.True(runner.ApiStarted);
    }

    [Fact]
    public async Task Startet_die_vorhandene_Datenbank_nicht_wird_beiseitegelegt_und_die_Sicherung_eingespielt()
    {
        var (code, dump, _) = await BackedUpAsync();
        var runner = new FakeRunner(NewPc) { TenantCount = 1 };
        var server = Server(NewPc, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        await server.StartAsync(ct: Ct);
        File.WriteAllText(Path.Combine(NewPc.Cluster, "PG_VERSION"), "16");
        runner.TenantCount = 0;

        await server.RestoreAsync(dump, code, ct: Ct);

        Assert.NotEqual("", runner.RestoreArgs);
        Assert.Single(Directory.GetDirectories(NewPc.DataDirectory, "pg-vor-wiederherstellung-*"));
        Assert.Equal("17", File.ReadAllText(Path.Combine(NewPc.Cluster, "PG_VERSION")));
        Assert.True(runner.ApiStarted);
    }

    [Fact]
    public async Task Falscher_Code_oder_kaputte_Sicherung_aendern_nichts_Bleibendes()
    {
        var (_, dump, _) = await BackedUpAsync();
        var runner = new FakeRunner(NewPc) { TenantCount = 0 };
        var server = Server(NewPc, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        await server.StartAsync(ct: Ct);

        var wrong = await Assert.ThrowsAsync<LocalServerException>(() => server.RestoreAsync(dump, RecoveryKey.NewCode(), ct: Ct));
        Assert.Contains("passt nicht", wrong.Message, StringComparison.Ordinal);
        var missing = await Assert.ThrowsAsync<LocalServerException>(() => server.RestoreAsync(dump + ".fehlt", "x", ct: Ct));
        Assert.Contains("nicht gefunden", missing.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetDirectories(NewPc.DataDirectory, "pg-*"));
    }

    [Fact]
    public async Task Abgebrochenes_Einspielen_wird_beiseitegelegt()
    {
        var (code, dump, _) = await BackedUpAsync();
        var runner = new FakeRunner(NewPc) { TenantCount = 0, RestoreFails = true };
        var server = Server(NewPc, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        await server.StartAsync(ct: Ct);

        var error = await Assert.ThrowsAsync<LocalServerException>(() => server.RestoreAsync(dump, code, ct: Ct));

        Assert.Contains("kaputte Sicherung", error.Message, StringComparison.Ordinal);
        Assert.Single(Directory.GetDirectories(NewPc.DataDirectory, "pg-abgebrochen-*"));
        Assert.False(Directory.Exists(NewPc.Cluster));
    }

    [Fact]
    public async Task Given_Sicherung_mit_der_die_App_nicht_startet_When_wiederhergestellt_Then_beiseitegelegt_und_naechster_Start_gelingt()
    {
        var (code, dump, _) = await BackedUpAsync();
        var runner = new FakeRunner(NewPc) { TenantCount = 0 };
        var server = Server(NewPc, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        await server.StartAsync(ct: Ct);
        (runner.ApiExitsImmediately, runner.ApiStarted) = (true, false);

        await Assert.ThrowsAsync<LocalServerException>(() => server.RestoreAsync(dump, code, ct: Ct));

        Assert.Single(Directory.GetDirectories(NewPc.DataDirectory, "pg-abgebrochen-*"));
        Assert.False(Directory.Exists(NewPc.Cluster));
        Assert.True(File.Exists(dump));
        runner.ApiExitsImmediately = false;
        await server.StartAsync(ct: Ct);
        Assert.True(runner.ApiStarted);
    }

    [Fact]
    public async Task Wiederherstellen_wartet_solange_eine_andere_App_startet_oder_beendet()
    {
        var (code, dump, _) = await BackedUpAsync();
        var runner = new FakeRunner(NewPc) { TenantCount = 0 };
        var server = Server(NewPc, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        var steps = new List<string>();
        Task restore;
        using (new FileStream(NewPc.ServerLock, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            restore = server.RestoreAsync(dump, code, new SyncProgress(steps), Ct);
            await Task.WhenAny(restore, Task.Delay(500, Ct));
            Assert.Empty(runner.Calls);
            Assert.Contains("noch beschäftigt", Assert.Single(steps), StringComparison.Ordinal);
        }

        await restore;
        Assert.True(runner.ApiStarted);
    }

    [Fact]
    public async Task Zweites_Fenster_startet_den_Server_erst_nach_dem_Einspielen()
    {
        var (code, dump, _) = await BackedUpAsync();
        var runner = new FakeRunner(NewPc) { TenantCount = 0, HoldRestore = new() };
        var server = Server(NewPc, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        var restore = server.RestoreAsync(dump, code, ct: Ct);
        await runner.RestoreReached.Task;
        var other = Server(NewPc, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));

        var start = other.StartAsync(ct: Ct);
        await Task.WhenAny(start, Task.Delay(500, Ct));

        Assert.False(runner.ApiStarted);
        runner.HoldRestore.SetResult();
        await restore;
        await start;
        Assert.Single(runner.Calls, "api");
    }

    [Fact]
    public async Task Schliessen_beim_Einspielen_beendet_die_Datenbank_erst_danach()
    {
        var (code, dump, _) = await BackedUpAsync();
        var runner = new FakeRunner(NewPc) { TenantCount = 0, HoldRestore = new() };
        var server = Server(NewPc, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        var restore = server.RestoreAsync(dump, code, ct: Ct);
        await runner.RestoreReached.Task;

        var close = server.CloseAsync();
        await Task.WhenAny(close, Task.Delay(500, Ct));

        Assert.True(runner.DatabaseRunning);
        runner.HoldRestore.SetResult();
        await restore;
        await close;
        Assert.False(runner.DatabaseRunning);
        Assert.False(runner.ApiStarted);
        Assert.True(File.Exists(Path.Combine(NewPc.Cluster, "PG_VERSION")));
    }

    [Fact]
    public async Task Schliessen_beim_Einspielen_einer_unpassenden_Sicherung_legt_sie_beiseite()
    {
        var (code, dump, _) = await BackedUpAsync();
        var runner = new FakeRunner(NewPc) { TenantCount = 0, HoldRestore = new(), ApiExitsImmediately = true };
        var server = Server(NewPc, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        var restore = server.RestoreAsync(dump, code, ct: Ct);
        await runner.RestoreReached.Task;

        var close = server.CloseAsync();
        await Task.WhenAny(close, Task.Delay(200, Ct));
        runner.HoldRestore.SetResult();

        await Assert.ThrowsAsync<LocalServerException>(() => restore);
        await close;
        Assert.Single(Directory.GetDirectories(NewPc.DataDirectory, "pg-abgebrochen-*"));
        runner.ApiExitsImmediately = false;
        await Server(NewPc, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted)).StartAsync(ct: Ct);
        Assert.True(runner.ApiStarted);
    }

    [Fact]
    public async Task Wiederherstellen_beendet_zuerst_den_Server_eines_anderen_Fensters()
    {
        var (code, dump, _) = await BackedUpAsync();
        var runner = new FakeRunner(NewPc) { TenantCount = 0 };
        await Server(NewPc, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted)).StartAsync(ct: Ct);

        // Der andere Server reagiert nicht: nichts anfassen.
        var stuck = Server(NewPc, runner, new PlainProtector(), (_, _) => Task.FromResult(true), stopTimeout: TimeSpan.FromMilliseconds(50));
        var error = await Assert.ThrowsAsync<LocalServerException>(() => stuck.RestoreAsync(dump, code, ct: Ct));
        Assert.Contains("anderen Fenster", error.Message, StringComparison.Ordinal);
        Assert.Equal("", runner.RestoreArgs);
        Assert.Empty(Directory.GetDirectories(NewPc.DataDirectory, "pg-*"));

        var server = Server(NewPc, runner, new PlainProtector(), (_, _) =>
        {
            runner.ApiStarted &= !File.Exists(runner.StopFile);
            return Task.FromResult(runner.ApiStarted);
        }, stopTimeout: TimeSpan.FromMilliseconds(50));
        // Der Prozess antwortet nicht mehr, hält sein Protokoll aber noch offen: Der neue Server könnte nicht starten.
        using (new FileStream(Path.Combine(NewPc.Logs, "api.log"), FileMode.Create, FileAccess.Write, FileShare.Read))
        {
            await Assert.ThrowsAsync<LocalServerException>(() => server.RestoreAsync(dump, code, ct: Ct));
            Assert.Equal("", runner.RestoreArgs);
        }

        Assert.Contains("anderen Fenster", await File.ReadAllTextAsync(Path.Combine(NewPc.Logs, "wiederherstellung.log"), Ct), StringComparison.Ordinal);
        runner.ApiStarted = true;
        await server.RestoreAsync(dump, code, ct: Ct);

        Assert.Equal(2, runner.Calls.Count(call => call == "api"));
        Assert.Contains(runner.RestorePassword!, runner.ApiEnvironment!["ConnectionStrings__aispadb"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Wiederherstellen_beendet_den_fremden_Server_auch_wenn_der_eigene_abgestuerzt_ist()
    {
        var (code, dump, _) = await BackedUpAsync();
        var runner = new FakeRunner(NewPc) { TenantCount = 0 };
        var foreignRunning = false;
        var server = Server(NewPc, runner, new PlainProtector(), (_, _) =>
        {
            foreignRunning &= !File.Exists(runner.StopFile);
            return Task.FromResult(foreignRunning || runner.ApiStarted);
        });
        await server.StartAsync(ct: Ct);
        runner.Crash();
        foreignRunning = true;

        await server.RestoreAsync(dump, code, ct: Ct);

        Assert.False(foreignRunning);
        Assert.Contains(runner.RestorePassword!, runner.ApiEnvironment!["ConnectionStrings__aispadb"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Zugangsdaten_aendern_sich_nicht_waehrend_eine_andere_App_die_Sperre_haelt()
    {
        await BackedUpAsync();
        var server = Server(Paths, new FakeRunner(Paths), new PlainProtector(), (_, _) => Task.FromResult(false));
        var before = await File.ReadAllBytesAsync(Paths.Secrets, Ct);

        using (new FileStream(Paths.ServerLock, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Throws<LocalServerException>(() => server.SetShareCode(null));
            Assert.Throws<LocalServerException>(() => server.CreateRecoveryKey());
            await Assert.ThrowsAsync<LocalServerException>(() => server.SetCentralAsync(null, Ct));
            await Assert.ThrowsAsync<LocalServerException>(() => server.SetSharedAsync(true, Ct));
        }

        Assert.Equal(before, await File.ReadAllBytesAsync(Paths.Secrets, Ct));
    }

    [Fact]
    public async Task Fehlen_die_Zugangsdaten_im_Betrieb_legt_das_Lesen_keine_neuen_an()
    {
        InstallPackage();
        var runner = new FakeRunner(Paths);
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        await server.StartAsync(ct: Ct);
        server.CreateRecoveryKey();
        File.Delete(Paths.Secrets);

        Assert.True(server.HasRecoveryKey);
        Assert.False(File.Exists(Paths.Secrets));
    }

    [Fact]
    public async Task Anderes_Fenster_ueberschreibt_die_wiederhergestellten_Zugangsdaten_nicht()
    {
        var (code, dump, _) = await BackedUpAsync();
        var runner = new FakeRunner(NewPc) { TenantCount = 0 };
        var other = Server(NewPc, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        await other.StartAsync(ct: Ct);
        await other.StopAsync();
        runner.ApiStarted = false;
        var server = Server(NewPc, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        await server.RestoreAsync(dump, code, ct: Ct);
        await server.StopAsync();
        runner.ApiStarted = false;

        other.SetShareCode(null);

        await Server(NewPc, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted)).StartAsync(ct: Ct);
        Assert.Contains(runner.RestorePassword!, runner.ApiEnvironment!["ConnectionStrings__aispadb"], StringComparison.Ordinal);
    }

    [Fact]
    public void Schalter_standalone_wird_gemerkt_und_server_schaltet_zurueck()
    {
        var settings = new MemorySettingsStore();

        Assert.False(StandaloneMode.Resolve([], settings));
        Assert.True(StandaloneMode.Resolve(["--standalone"], settings));
        Assert.True(StandaloneMode.Resolve([], settings));
        Assert.False(StandaloneMode.Resolve(["--server"], settings));
        Assert.False(settings.Load().Standalone);
    }

    [Fact]
    public async Task Beispiel_Spa_setzt_Demo_Enabled_nur_mit_dem_Schalter_und_gleicht_nie_ab()
    {
        InstallPackage();
        var plain = new FakeRunner(Paths);
        var normal = Server(Paths, plain, new PlainProtector(), (_, _) => Task.FromResult(plain.ApiStarted));
        await normal.StartAsync(ct: Ct);
        // Die Testzahlung gibt es nur im Beispiel-Spa. Der echte Betrieb setzt beide Werte ausdrücklich, damit nichts aus der
        // Umgebung des PCs durchschlägt.
        Assert.Equal("false", plain.ApiEnvironment!["Demo__Enabled"]);
        Assert.Equal("Stripe", plain.ApiEnvironment!["OnlineVouchers__PaymentProvider"]);
        Assert.False(plain.ApiEnvironment!.ContainsKey("Modules__OnlineBooking"));

        const string Central = "Host=db.spa-am-see.at;Database=aispadb;Username=gmunden;Password=geheim;SSL Mode=Require";
        var runner = new FakeRunner(Paths) { DatabaseRunning = true, DatabaseExists = true };
        var demo = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted), demo: true);
        await demo.StartAsync(ct: Ct);
        Assert.True(await demo.SetCentralAsync(Central, Ct));

        var env = runner.ApiEnvironment!;
        Assert.Equal("true", env["Demo__Enabled"]);
        Assert.Equal("Test", env["OnlineVouchers__PaymentProvider"]);
        // Die API schreibt die Verbindung selbst auf aispademo um; die App gibt weiter aispadb mit, damit Sicherung und Wiederherstellung dort bleiben.
        Assert.Contains("Database=aispadb;", env["ConnectionStrings__aispadb"], StringComparison.Ordinal);
        Assert.Equal("true", env["Hosting__Standalone"]);
        Assert.False(env.ContainsKey("Sync__CentralConnectionString"));
        Assert.Equal("true", env["Modules__OnlineBooking"]);

        // Im Netz freigegeben bleibt das Online-Modul aus: sonst könnten andere Geräte ohne Anmeldung buchen.
        Assert.True(await demo.SetSharedAsync(true, Ct));
        Assert.True(runner.ApiEnvironment!.ContainsKey("Kestrel__Endpoints__Netz__Url"));
        Assert.False(runner.ApiEnvironment!.ContainsKey("Modules__OnlineBooking"));
    }

    [Fact]
    public async Task Terminannahme_ist_im_Einzelplatz_an_und_mit_zentraler_Datenbank_und_im_Beispiel_Spa_aus()
    {
        // T-449: Mit Abgleich läge das Postfach auf jedem PC, und jeder riefe es ab.
        InstallPackage();
        var runner = new FakeRunner(Paths);
        var server = Server(Paths, runner, new PlainProtector(), (_, _) => Task.FromResult(runner.ApiStarted));
        await server.StartAsync(ct: Ct);
        Assert.Equal("true", runner.ApiEnvironment!["Modules__BookingIntake"]);

        Assert.True(await server.SetCentralAsync("Host=db.spa-am-see.at;Database=aispadb;Username=gmunden;Password=geheim;SSL Mode=Require", Ct));
        Assert.Equal("false", runner.ApiEnvironment!["Modules__BookingIntake"]);
        Assert.True(await server.SetCentralAsync(null, Ct));
        Assert.Equal("true", runner.ApiEnvironment!["Modules__BookingIntake"]);

        var demoRunner = new FakeRunner(Paths) { DatabaseRunning = true, DatabaseExists = true };
        await Server(Paths, demoRunner, new PlainProtector(), (_, _) => Task.FromResult(demoRunner.ApiStarted), demo: true).StartAsync(ct: Ct);
        Assert.Equal("false", demoRunner.ApiEnvironment!["Modules__BookingIntake"]);
    }

    private sealed class SyncProgress(List<string> steps) : IProgress<string>
    {
        public void Report(string value) => steps.Add(value);
    }

    /// <summary>Spielt PostgreSQL und API nach: initdb legt PG_VERSION an, psql meldet, ob die Datenbank schon da ist.</summary>
    private sealed class FakeRunner(LocalServerPaths paths) : IProcessRunner
    {
        public List<string> Calls { get; } = [];

        public bool DatabaseRunning { get; set; }

        /// <summary><c>pg_ctl start</c> endet erst, wenn das hier fertig ist.</summary>
        public TaskCompletionSource? HoldDatabaseStart { get; init; }

        public string StopFile => paths.StopFile;

        public bool DatabaseExists { get; set; }

        /// <summary>Ausgabe von <c>postgres --version</c> hinter „(PostgreSQL) “; leer, wenn sich die Version nicht lesen lässt.</summary>
        public string BundledVersion { get; set; } = "17.2";

        public bool ApiExitsImmediately { get; set; }

        public bool ApiStarted { get; set; }

        public bool ApiKilled { get; private set; }

        public bool ApiCrashed { get; private set; }

        /// <summary>Beim Aufruf von <c>pg_ctl stop</c> war die Stopp-Datei der API schon einmal geschrieben.</summary>
        public bool StopFileSeen { get; set; }

        public void Crash()
        {
            ApiCrashed = true;
            ApiStarted = false;
        }

        /// <summary>Die API hat die Stopp-Datei gesehen und sich selbst beendet.</summary>
        public bool ApiStoppedGracefully { get; private set; }

        /// <summary>Wie eine ältere API ohne Stopp-Datei.</summary>
        public bool ApiIgnoresStop { get; set; }

        public IReadOnlyDictionary<string, string>? ApiEnvironment { get; private set; }

        public string StartArgs { get; private set; } = "";

        public string? InitPassword { get; private set; }

        public string? PsqlPassword { get; private set; }

        public bool DumpFails { get; set; }

        /// <summary>Spas in der lokalen Datenbank; <c>null</c>, wenn es die Tabelle noch nicht gibt.</summary>
        public int? TenantCount { get; set; }

        public bool RestoreFails { get; set; }

        /// <summary><c>pg_dump</c> endet erst, wenn das hier fertig ist.</summary>
        public TaskCompletionSource? HoldDump { get; set; }

        /// <summary><c>pg_restore</c> endet erst, wenn das hier fertig ist.</summary>
        public TaskCompletionSource? HoldRestore { get; init; }

        public TaskCompletionSource RestoreReached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public string RestoreArgs { get; private set; } = "";

        public string? RestorePassword { get; private set; }

        public string DumpArgs { get; private set; } = "";

        public string? DumpPassword { get; private set; }

        public bool SchtasksFails { get; set; }

        public IReadOnlyList<string> LastArgs { get; private set; } = [];

        public string LastXml { get; private set; } = "";

        public Task<ProcessResult> RunAsync(string file, IReadOnlyList<string> args, IReadOnlyDictionary<string, string>? env = null,
            CancellationToken ct = default)
        {
            var tool = Path.GetFileNameWithoutExtension(file);
            if (tool == "postgres")
            {
                return Done(BundledVersion.Length == 0 ? 1 : 0, BundledVersion.Length == 0 ? "" : $"postgres (PostgreSQL) {BundledVersion}\n");
            }

            var call = tool == "pg_ctl" ? $"pg_ctl {args[0]}" : tool;
            Calls.Add(call);
            LastArgs = args;
            switch (call)
            {
                case "initdb":
                    InitPassword = File.ReadAllText(args[args.ToList().IndexOf("--pwfile") + 1]);
                    Directory.CreateDirectory(paths.Cluster);
                    File.WriteAllText(Path.Combine(paths.Cluster, "PG_VERSION"), "17");
                    return Done(0);
                case "pg_ctl status":
                    return Done(DatabaseRunning ? 0 : 3);
                case "pg_ctl start":
                    StartArgs = args[^1];
                    DatabaseRunning = true;
                    File.WriteAllText(Path.Combine(paths.Cluster, "postmaster.pid"), "1");
                    return HoldDatabaseStart is null ? Done(0) : HoldDatabaseStart.Task.ContinueWith(_ => new ProcessResult(0, ""), TaskScheduler.Default);
                case "psql" when args[^1].Contains("pg_tables", StringComparison.Ordinal):
                    return Done(0, TenantCount is null ? "0\n" : "1\n");
                case "psql" when args[^1].Contains("Tenants", StringComparison.Ordinal):
                    return Done(0, $"{TenantCount}\n");
                case "psql":
                    PsqlPassword = env!["PGPASSWORD"];
                    return Done(0, DatabaseExists ? "1\n" : "");
                case "pg_ctl stop":
                    DatabaseRunning = false;
                    File.Delete(Path.Combine(paths.Cluster, "postmaster.pid"));
                    return Done(0);
                case "pg_restore":
                    RestoreArgs = string.Join(' ', args);
                    RestorePassword = env!["PGPASSWORD"];
                    RestoreReached.TrySetResult();
                    return HoldRestore is null
                        ? Done(RestoreFails ? 1 : 0, RestoreFails ? "pg_restore: Fehler: kaputte Sicherung" : "")
                        : HoldRestore.Task.ContinueWith(_ => new ProcessResult(0, ""), TaskScheduler.Default);
                case "createdb":
                    DatabaseExists = true;
                    return Done(0);
                case "schtasks":
                    if (args[0] == "/Create")
                    {
                        LastXml = File.ReadAllText(args[args.ToList().IndexOf("/XML") + 1], Encoding.Unicode);
                    }

                    return Done(SchtasksFails ? 1 : 0, SchtasksFails ? "FEHLER: Zugriff verweigert\n" : "");
                case "pg_dump":
                    DumpArgs = string.Join(' ', args);
                    DumpPassword = env!["PGPASSWORD"];
                    File.WriteAllText(args[args.ToList().IndexOf("-f") + 1], "PGDMP");
                    return HoldDump is null
                        ? Done(DumpFails ? 1 : 0, DumpFails ? "pg_dump: Fehler: Platte voll" : "")
                        : HoldDump.Task.ContinueWith(_ => new ProcessResult(0, ""), TaskScheduler.Default);
                default:
                    return Done(0);
            }
        }

        public IRunningProcess Start(string file, IReadOnlyList<string> args, IReadOnlyDictionary<string, string> env, string logFile)
        {
            Calls.Add("api");
            ApiEnvironment = env;
            ApiStarted = !ApiExitsImmediately;
            ApiCrashed = false;
            ApiKilled = false;
            ApiStoppedGracefully = false;
            return new Process(this);
        }

        private static Task<ProcessResult> Done(int code, string output = "") => Task.FromResult(new ProcessResult(code, output));

        private sealed class Process(FakeRunner runner) : IRunningProcess
        {
            public bool HasExited
            {
                get
                {
                    if (!runner.ApiIgnoresStop && File.Exists(runner.StopFile))
                    {
                        runner.ApiStoppedGracefully = true;
                        runner.ApiStarted = false;
                    }

                    return runner.ApiExitsImmediately || runner.ApiCrashed || runner.ApiKilled || runner.ApiStoppedGracefully;
                }
            }

            public Task KillAsync()
            {
                runner.ApiKilled = true;
                runner.ApiStarted = false;
                return Task.CompletedTask;
            }
        }
    }
}

/// <summary>Rahmen der App im Einzelplatz: erst Datenbank und API starten, dann wie gewohnt verbinden.</summary>
public sealed class LocalStartTests
{
    private sealed class FakeLocal(Exception? failure = null) : ILocalServer
    {
        public NetworkShareInfo? Network { get; set; }

        public Task<bool> SetSharedAsync(bool share, CancellationToken ct = default) => Task.FromResult(false);

        public List<string> Steps { get; } = [];

        public Uri ApiAddress { get; } = new("http://127.0.0.1:55086/");

        public Task StartAsync(IProgress<string>? progress = null, CancellationToken ct = default)
        {
            Steps.Add("start");
            return failure is null ? Task.CompletedTask : Task.FromException(failure);
        }

        public Task StopAsync() => Task.CompletedTask;

        public Task EnsureApiRunningAsync(CancellationToken ct = default)
        {
            Steps.Add("ensure");
            return Task.CompletedTask;
        }

        public string? CentralDescription => null;

        public Task<bool> SetCentralAsync(string? connectionString, CancellationToken ct = default) => Task.FromResult(false);

        public string? ShareCode => null;

        public string SetShareCode(string? code) => code ?? "";

        public bool HasRecoveryKey => false;

        public string CreateRecoveryKey() => "";

        public Task<string> BackupAsync(string folder, CancellationToken ct = default) => Task.FromResult("");

        public Task RestoreAsync(string dumpFile, string recoveryCode, IProgress<string>? progress = null, CancellationToken ct = default) =>
            Task.CompletedTask;
    }

    [Fact]
    public async Task Startet_den_Einzelplatz_vor_der_Verbindung()
    {
        var api = new StubApi()
            .On("GET /api/system/status", new AispaStudio.Contracts.SystemStatus("1", "Production", DateTimeOffset.UtcNow))
            .On("GET /api/auth/me", null, System.Net.HttpStatusCode.Unauthorized);
        var local = new FakeLocal();
        var vm = new AispaStudio.Desktop.ViewModels.MainViewModel(api.Client(), local: local);

        await vm.StartAsync();

        Assert.Equal(["start"], local.Steps);
        Assert.True(vm.IsConnected);
        Assert.True(vm.IsLocal);
    }

    [Fact]
    public async Task Antwortet_die_API_waehrend_des_Tages_nicht_prueft_die_App_den_eigenen_Server()
    {
        var api = new StubApi();
        var client = api.Client();
        var local = new FakeLocal();
        var shell = new AispaStudio.Desktop.ViewModels.ShellViewModel(client, TestData.Owner(), null, TimeProvider.System,
            new ThemeController(new MemorySettingsStore()), "", () => Task.CompletedTask, local: local);
        api.Down = true;
        await client.GetAsync<AispaStudio.Contracts.SystemStatus>("api/system/status", TestContext.Current.CancellationToken);

        await shell.CheckInAsync(ct: TestContext.Current.CancellationToken);

        Assert.Contains("ensure", local.Steps);
    }

    [Fact]
    public async Task Faellt_die_eigene_API_aus_verspricht_das_Banner_weder_Vormerken_noch_Ersatzbelege()
    {
        // L14: Der Einzelplatz hat keinen Offline-Speicher, es wird nichts vorgemerkt und kein Ersatzbeleg ausgegeben.
        var api = new StubApi();
        var client = api.Client();
        var shell = new AispaStudio.Desktop.ViewModels.ShellViewModel(client, TestData.Owner(), null, TimeProvider.System,
            new ThemeController(new MemorySettingsStore()), "", () => Task.CompletedTask, local: new FakeLocal());
        api.Down = true;
        await client.GetAsync<AispaStudio.Contracts.SystemStatus>("api/system/status", TestContext.Current.CancellationToken);

        await shell.CheckInAsync(ct: TestContext.Current.CancellationToken);

        Assert.True(shell.IsOffline);
        Assert.Contains("15 Sekunden", shell.OfflineBanner, StringComparison.Ordinal);
        Assert.DoesNotContain("vorgemerkt", shell.OfflineBanner, StringComparison.Ordinal);
        Assert.DoesNotContain("Ersatzbeleg", shell.OfflineBanner, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Startet_der_Einzelplatz_nicht_steht_der_Grund_auf_dem_Startbildschirm()
    {
        var api = new StubApi();
        var vm = new AispaStudio.Desktop.ViewModels.MainViewModel(api.Client(),
            local: new FakeLocal(new LocalServerException("Für den Einzelplatz-Betrieb fehlt pg_ctl.")));

        await vm.StartAsync();

        Assert.False(vm.IsConnected);
        Assert.Equal("Einzelplatz startet nicht", vm.ConnectionTitle);
        Assert.Equal("Für den Einzelplatz-Betrieb fehlt pg_ctl.", vm.StatusText);
        Assert.Empty(api.Calls);
    }

    [Fact]
    public async Task Scheitert_der_Start_an_einer_Datei_steht_der_Grund_auf_dem_Startbildschirm()
    {
        Exception? logged = null;
        var vm = new AispaStudio.Desktop.ViewModels.MainViewModel(new StubApi().Client(), local: new FakeLocal(new IOException("The file is in use.")))
        {
            LogStartFailure = ex => logged = ex,
        };

        await vm.StartAsync();

        Assert.Equal("Einzelplatz startet nicht", vm.ConnectionTitle);
        Assert.StartsWith("AISPA Studio kann auf diesem PC nicht auf seine Dateien zugreifen.", vm.StatusText, StringComparison.Ordinal);
        Assert.Equal("The file is in use.", logged?.Message);
    }

    [Fact]
    public async Task Ein_Fund_der_den_Start_verhindert_startet_den_Einzelplatz_nicht()
    {
        var api = new StubApi();
        var local = new FakeLocal();
        var vm = new AispaStudio.Desktop.ViewModels.MainViewModel(api.Client(), local: local,
            facts: new StartupRequirementsTests.Facts(Disk: 1024L * 1024 * 1024 - 1));

        await vm.StartAsync();

        Assert.Empty(local.Steps);
        Assert.Empty(api.Calls);
        Assert.True(vm.IsBlocked);
        Assert.Equal("Zu wenig freier Speicherplatz", Assert.Single(vm.BlockedFindings).Title);
    }

    [Fact]
    public async Task Hinweise_halten_den_Start_des_Einzelplatzes_nicht_auf()
    {
        var api = new StubApi()
            .On("GET /api/system/status", new AispaStudio.Contracts.SystemStatus("1", "Production", DateTimeOffset.UtcNow))
            .On("GET /api/auth/me", null, System.Net.HttpStatusCode.Unauthorized);
        var local = new FakeLocal();
        var vm = new AispaStudio.Desktop.ViewModels.MainViewModel(api.Client(), local: local,
            facts: new StartupRequirementsTests.Facts(WebView2: false));

        await vm.StartAsync();

        Assert.Equal(["start"], local.Steps);
        Assert.False(vm.IsBlocked);
        Assert.Equal("Hilfe nicht verfügbar", Assert.Single(vm.Hints).Title);
    }
}
