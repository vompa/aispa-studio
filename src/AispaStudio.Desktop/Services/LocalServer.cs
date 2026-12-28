using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.Services;

/// <summary>
/// Einzelplatz-Betrieb (ADR 0041): Die Windows-App startet die mitgelieferte PostgreSQL und die API selbst, beide nur an
/// 127.0.0.1. Beim ersten Start legt sie die Datenbank unter <c>%LOCALAPPDATA%\AispaStudio\daten</c> an, mit eigenem Passwort
/// und eigenem Schlüssel für Gesundheitsdaten, beide DPAPI-geschützt. Die Web-Seiten im Browser (Anmelden, Hilfe) liefert dieselbe API aus.
/// </summary>
public interface ILocalServer
{
    /// <summary>Adresse der lokalen API, schon vor dem Start bekannt.</summary>
    Uri ApiAddress { get; }

    /// <summary>Startet Datenbank und API, falls sie nicht schon laufen, und wartet, bis die API antwortet.</summary>
    Task StartAsync(IProgress<string>? progress = null, CancellationToken ct = default);

    /// <summary>Beendet API und Datenbank geordnet.</summary>
    Task StopAsync();

    /// <summary>Startet die API neu, wenn die von dieser App gestartete API von selbst geendet hat; sonst geschieht nichts.</summary>
    Task EnsureApiRunningAsync(CancellationToken ct = default) => Task.CompletedTask;

    /// <summary>Zentrale Datenbank für den Abgleich als „Server · Datenbank“, ohne Passwort; <c>null</c> ohne Abgleich.</summary>
    string? CentralDescription { get; }

    /// <summary>
    /// Trägt die zentrale Datenbank ein (<c>null</c> schaltet den Abgleich aus), speichert sie geschützt und startet die API neu,
    /// damit der Abgleich gleich läuft. <c>false</c>, wenn die API nicht von dieser App gestartet wurde und erst beim nächsten Start
    /// neu liest.
    /// </summary>
    Task<bool> SetCentralAsync(string? connectionString, CancellationToken ct = default);

    /// <summary>Schlüsselcode des Spas für die Gesundheitsdaten beim Abgleich (ADR 0048); <c>null</c>, solange keiner gewählt ist.</summary>
    string? ShareCode { get; }

    /// <summary>
    /// Merkt sich den Schlüsselcode des Spas geschützt auf diesem PC (gilt ab dem nächsten Start der API, z. B. über
    /// <see cref="SetCentralAsync"/>). Ohne Angabe entsteht ein neuer, für die erste Stelle. Gibt den gespeicherten Code zurück.
    /// </summary>
    string SetShareCode(string? code);

    /// <summary>Es gibt einen Wiederherstellungsschlüssel; ohne ihn sichert die App nicht (Schritt 5).</summary>
    bool HasRecoveryKey { get; }

    /// <summary>Erzeugt einen neuen Wiederherstellungsschlüssel, merkt sich nur den damit verschlüsselten Schlüssel und gibt den Code zurück.</summary>
    string CreateRecoveryKey();

    /// <summary>
    /// Sichert die lokale Datenbank mit <c>pg_dump</c> in <paramref name="folder"/>, legt den verschlüsselten Schlüssel daneben und
    /// dünnt die Sicherungen aus (<see cref="LocalServer.BackupsKept"/> Tage plus die erste Sicherung jedes Monats). Gibt den Pfad der Sicherung zurück.
    /// </summary>
    Task<string> BackupAsync(string folder, CancellationToken ct = default);

    /// <summary>
    /// Spielt eine Sicherung samt Schlüssel (mit dem Wiederherstellungsschlüssel) in eine neue lokale Datenbank ein und startet die API.
    /// Nur, wenn hier noch kein Spa eingerichtet ist, die Zugangsdaten unlesbar sind oder die Datenbank nicht startet; bisherige Daten werden beiseitegelegt, nie gelöscht.
    /// </summary>
    Task RestoreAsync(string dumpFile, string recoveryCode, IProgress<string>? progress = null, CancellationToken ct = default);

    /// <summary>Mehrplatz: Adressen und Verbindungscode, solange dieser PC im Netz freigegeben ist; sonst <c>null</c>.</summary>
    NetworkShareInfo? Network { get; }

    /// <summary>
    /// Gibt die API zusätzlich per HTTPS im Netz frei oder nimmt die Freigabe zurück und startet die API neu (die Datenbank bleibt
    /// nur an 127.0.0.1). Beim ersten Freigeben entsteht das Zertifikat dieses PCs. <c>false</c> wie bei <see cref="SetCentralAsync"/>.
    /// </summary>
    Task<bool> SetSharedAsync(bool share, CancellationToken ct = default);
}

/// <summary>Wo die mitgelieferten Teile liegen und wohin die Daten kommen.</summary>
/// <param name="AppDirectory">Ordner der App; darin <c>postgres\bin</c>, <c>api</c> und <c>web</c> aus dem Windows-Paket.</param>
/// <param name="DataDirectory">Datenordner im Benutzerprofil.</param>
public sealed record LocalServerPaths(string AppDirectory, string DataDirectory)
{
    public static LocalServerPaths Default { get; } = new(AppContext.BaseDirectory,
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AispaStudio", "daten"));

    private static string Exe(string name) => OperatingSystem.IsWindows() ? name + ".exe" : name;

    public string PostgresBin => Path.Combine(AppDirectory, "postgres", "bin");

    public string Tool(string name) => Path.Combine(PostgresBin, Exe(name));

    public string Api => Path.Combine(AppDirectory, "api", Exe("AispaStudio.Api"));

    public string WebRoot => Path.Combine(AppDirectory, "web");

    public string Cluster => Path.Combine(DataDirectory, "pg");

    public string Logs => Path.Combine(DataDirectory, "protokolle");

    public string Config => Path.Combine(DataDirectory, "einzelplatz.json");

    public string Secrets => Path.Combine(DataDirectory, "zugang.bin");

    /// <summary>Legt die App diese Datei an, beendet sich die API geordnet (<c>Hosting:StopFile</c>).</summary>
    public string StopFile => Path.Combine(DataDirectory, "api.stop");

    /// <summary>Exklusiv offen, solange eine App Datenbank und API startet oder beendet; endet die App, gibt das Betriebssystem sie frei.</summary>
    public string ServerLock => Path.Combine(DataDirectory, "server.lock");

    /// <summary>Je Fenster und je laufender Sicherung eine Datei (<see cref="ServerUsers"/>).</summary>
    public string Instances => Path.Combine(DataDirectory, "instances");

    /// <summary>
    /// Schlüssel für Gesundheitsdaten, mit dem Wiederherstellungsschlüssel verschlüsselt, für „Passwort vergessen“ in der API
    /// (<c>Hosting:RecoveryFile</c>). Ohne den Code nutzlos; dieselbe Datei liegt neben jeder Sicherung.
    /// </summary>
    public string RecoveryFile => Path.Combine(DataDirectory, "wiederherstellung.json");

    /// <summary>Zertifikat für die Freigabe im Netz; das Passwort liegt geschützt in <see cref="Secrets"/>.</summary>
    public string NetworkCertificate => Path.Combine(DataDirectory, "netz.pfx");
}

/// <summary>Ports dieses Einzelplatzes; einmal gewählt und gemerkt, damit die Adresse im Browser gleich bleibt.</summary>
/// <param name="NetworkPort">HTTPS-Port für die anderen PCs im Netz; beim ersten Freigeben gewählt.</param>
/// <param name="Shared">Die API ist im Netz freigegeben (Mehrplatz).</param>
public sealed record LocalServerConfig(int DatabasePort, int ApiPort, int NetworkPort = 0, bool Shared = false);

/// <summary>Datenbank-Passwort und Schlüssel für Gesundheitsdaten (Base64, 32 Byte).</summary>
/// <param name="HealthKeyId">
/// Kennung des Schlüssels, je Installation eindeutig. Beim Abgleich mit einer zentralen Datenbank (Schritt 4) kommt der Schlüssel dort
/// unter dieser Kennung dazu, damit die verschlüsselt übertragenen Gesundheitsdaten lesbar bleiben; „lokal1“ an jedem PC würde sich überschneiden.
/// </param>
/// <param name="CentralConnectionString">Zentrale PostgreSQL für den Abgleich (ADR 0041, Schritt 4); liegt wie das Passwort nur geschützt hier.</param>
/// <param name="RecoveryBlob">Schlüssel für Gesundheitsdaten, mit dem Wiederherstellungsschlüssel verschlüsselt (<see cref="RecoveryKey"/>).</param>
/// <param name="ShareCode">Schlüsselcode des Spas für den Abgleich (ADR 0048); damit lesen die Stellen die Gesundheitsdaten der anderen.</param>
/// <param name="NetworkCertificatePassword">Passwort der Datei <see cref="LocalServerPaths.NetworkCertificate"/> (Mehrplatz im Netz).</param>
public sealed record LocalSecrets(string DatabasePassword, string HealthKey, string? HealthKeyId = null, string? CentralConnectionString = null,
    string? RecoveryBlob = null, string? ShareCode = null, string? NetworkCertificatePassword = null)
{
    public string KeyId => HealthKeyId ?? "lokal1";
}

/// <summary>Schützt die Zugangsdaten auf der Platte; unter Windows mit DPAPI für das angemeldete Windows-Konto.</summary>
public interface ISecretProtector
{
    byte[] Protect(byte[] data);

    byte[] Unprotect(byte[] data);
}

[SupportedOSPlatform("windows")]
public sealed class DpapiProtector : ISecretProtector
{
    public byte[] Protect(byte[] data) => ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser);

    public byte[] Unprotect(byte[] data) => ProtectedData.Unprotect(data, null, DataProtectionScope.CurrentUser);
}

/// <summary>Ohne Schutz, nur für Tests.</summary>
public sealed class PlainProtector : ISecretProtector
{
    public byte[] Protect(byte[] data) => data;

    public byte[] Unprotect(byte[] data) => data;
}

public sealed record ProcessResult(int ExitCode, string Output);

public interface IRunningProcess
{
    bool HasExited { get; }

    /// <summary>Beendet den Prozess samt Kindprozessen und wartet, bis er weg ist (der Port ist dann wieder frei).</summary>
    Task KillAsync();
}

/// <summary>Startet Programme; austauschbar, damit sich der Ablauf ohne PostgreSQL testen lässt.</summary>
public interface IProcessRunner
{
    Task<ProcessResult> RunAsync(string file, IReadOnlyList<string> args, IReadOnlyDictionary<string, string>? env = null,
        CancellationToken ct = default);

    IRunningProcess Start(string file, IReadOnlyList<string> args, IReadOnlyDictionary<string, string> env, string logFile);
}

public sealed class LocalServerException(string message) : Exception(message);

public sealed class LocalServer : ILocalServer, IDisposable
{
    public const string DatabaseName = "aispadb";
    // Nicht „aispa“: heißt das Konto wie ein Schema, steht dieses Schema über "$user" vorn im search_path, und EF sucht die
    // Migrationstabelle beim zweiten Start dort statt in public und spielt alle Migrationen noch einmal ein.
    public const string DatabaseUser = "aispa_app";

    /// <summary>
    /// So viele Tagesstände bleiben im Ordner (je Kalendertag zählt die jüngste Sicherung), dazu die erste Sicherung jedes der
    /// letzten <see cref="MonthsKept"/> Monate. Alles andere löscht die App.
    /// </summary>
    public const int BackupsKept = 14;

    /// <summary>So viele Monate (bis zum Monat der neuesten Sicherung) behalten ihre erste Sicherung.</summary>
    public const int MonthsKept = 12;

    /// <summary>So viele Stände von vor einem Update (<c>vor-update-…dump</c>) bleiben im Datenordner.</summary>
    public const int PreUpdateKept = 2;

    /// <summary>Fassung der laufenden App ohne Build-Zusatz (<c>1.0.5+abc</c> → <c>1.0.5</c>); Velopack liefert sie als Paketfassung.</summary>
    public static string CurrentAppVersion { get; } =
        typeof(LocalServer).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";

    private readonly LocalServerPaths _paths;
    private readonly ServerUsers _users;
    private readonly IProcessRunner _runner;
    private readonly ISecretProtector _protector;
    private readonly Func<Uri, CancellationToken, Task<bool>> _isApiReady;
    private readonly TimeSpan _apiTimeout;
    private readonly TimeSpan _stopTimeout;
    private LocalServerConfig _config;
    private readonly TimeProvider _time;
    private IRunningProcess? _api;
    private bool _apiAnswered;
    private LocalSecrets? _secrets;
    private int _recovering;
    private readonly CancellationTokenSource _closing = new();
    private readonly Lock _startsLock = new();
    private Task _starts = Task.CompletedTask;
    private readonly bool _demo;
    private readonly ITranslator _translator;
    private readonly string? _appVersion;

    /// <param name="appVersion">Fassung der App; weicht sie von der zuletzt gestarteten ab, legt der Start vor der API einen Stand ab (<see cref="SaveBeforeUpdateAsync"/>). <c>null</c>: kein Stand.</param>
    /// <param name="demo">Beispiel-Spa (<c>--demo</c>, ADR 0100): die API arbeitet in der Datenbank <c>aispademo</c>; Sicherung und Wiederherstellung bleiben bei <c>aispadb</c>.</param>
    public LocalServer(LocalServerPaths paths, IProcessRunner runner, ISecretProtector protector,
        Func<Uri, CancellationToken, Task<bool>>? isApiReady = null, TimeSpan? apiTimeout = null, TimeProvider? time = null,
        TimeSpan? stopTimeout = null, bool demo = false, ITranslator? translator = null, string? appVersion = null)
    {
        _appVersion = appVersion;
        _translator = translator ?? Translations.German;
        _demo = demo;
        _time = time ?? TimeProvider.System;
        _paths = paths;
        _users = new ServerUsers(paths.Instances);
        _runner = runner;
        _protector = protector;
        _isApiReady = isApiReady ?? PingAsync;
        _apiTimeout = apiTimeout ?? TimeSpan.FromMinutes(3);
        _stopTimeout = stopTimeout ?? TimeSpan.FromSeconds(20);
        _config = LoadOrCreateConfig();
    }

    public Uri ApiAddress => new($"http://127.0.0.1:{_config.ApiPort}/");

    public LocalServerConfig Config => _config;

    public Task StartAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        return Track(StartLockedAsync(progress, ct));
    }

    /// <summary>Damit <see cref="CloseAsync"/> auf jeden eigenen Start, Neustart der API und jede Wiederherstellung wartet.</summary>
    private T Track<T>(T work)
        where T : Task
    {
        lock (_startsLock)
        {
            _starts = BothEndedAsync(_starts, work);
        }

        return work;
    }

    /// <summary>Wartet nur auf das Ende; Fehler sieht, wer die Arbeit aufgerufen hat.</summary>
    private static async Task BothEndedAsync(Task earlier, Task work)
    {
        await earlier.ConfigureAwait(false);
        await work.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    private async Task StartLockedAsync(IProgress<string>? progress, CancellationToken ct)
    {
        EnsurePackageComplete();
        Directory.CreateDirectory(_paths.Logs);
        // Schließen bricht nur das Warten ab, nie einen laufenden Schritt der Datenbank: initdb ließe sonst einen halben Ordner zurück.
        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(ct, _closing.Token);
        using var gate = await WaitForServerLockAsync(progress, TextKeys.Keys.Startup.LocalServer.Busy, waiting.Token).ConfigureAwait(false);
        await StartServicesAsync(progress, ct, waiting.Token).ConfigureAwait(false);
    }

    private void EnsurePackageComplete()
    {
        foreach (var required in new[] { _paths.Tool("pg_ctl"), _paths.Api })
        {
            if (!File.Exists(required))
            {
                throw new LocalServerException(
                    _translator.Translate(TextKeys.Keys.Startup.LocalServer.PackageIncomplete, new { file = required }));
            }
        }
    }

    /// <summary>Datenbank und API starten; der Aufrufer hält die Sperre.</summary>
    /// <param name="waiting">Bricht nur das Warten auf die API ab.</param>
    private async Task StartServicesAsync(IProgress<string>? progress, CancellationToken ct, CancellationToken waiting)
    {
        _users.SignOn();
        var secrets = _secrets = LoadOrCreateSecrets();
        await StartDatabaseAsync(secrets, progress, ct).ConfigureAwait(false);

        if (await _isApiReady(ApiAddress, waiting).ConfigureAwait(false))
        {
            return;
        }

        waiting.ThrowIfCancellationRequested();
        await SaveBeforeUpdateAsync(secrets, ct).ConfigureAwait(false);
        waiting.ThrowIfCancellationRequested();
        progress?.Report(_translator.Translate(TextKeys.Keys.Startup.LocalServer.StartingApp));
        await StartApiAsync(secrets, waiting).ConfigureAwait(false);
    }

    /// <summary>
    /// Nach dem Schließen beendet die App API und Datenbank noch im Hintergrund. Wer sie gleich wieder öffnet, wartet hier, statt sich
    /// mit einem Server zu verbinden, der gerade endet.
    /// </summary>
    private async Task<FileStream> WaitForServerLockAsync(IProgress<string>? progress, string busyText, CancellationToken ct)
    {
        var reported = false;
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            if (TryTakeServerLock() is { } gate)
            {
                return gate;
            }

            if (!reported)
            {
                progress?.Report(_translator.Translate(busyText));
                reported = true;
            }

            await Task.Delay(200, ct).ConfigureAwait(false);
        }
    }

    /// <summary><c>null</c>, wenn eine andere App die Sperre hält; andere Fehler (kein Zugriff, Platte voll) gehen an den Aufrufer.</summary>
    private FileStream? TryTakeServerLock() => TryOpenExclusively(_paths.ServerLock);

    private static FileStream? TryOpenExclusively(string file)
    {
        try
        {
            return new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException ex) when (IsInUse(ex))
        {
            return null;
        }
    }

    internal static bool IsInUse(IOException error) => (error.HResult & 0xFFFF) == FileInUse;

    /// <summary>ERROR_SHARING_VIOLATION unter Windows, sonst EWOULDBLOCK.</summary>
    private static int FileInUse => OperatingSystem.IsWindows() ? 32 : OperatingSystem.IsMacOS() ? 35 : 11;

    /// <summary>
    /// Nach einem Update migriert die API die Datenbank sofort. Weicht die App-Fassung von der Marke im Datenordner ab, legt der Start
    /// deshalb vorher (Datenbank läuft, API noch nicht) einen Stand als <c>vor-update-&lt;alte Fassung&gt;.dump</c> ab; die letzten
    /// <see cref="PreUpdateKept"/> bleiben. Ohne Marke (erster Start mit dieser Funktion) nur, wenn schon ein Spa existiert. Ein Fehler
    /// bricht den Start nicht ab (er steht in <c>vor-update.log</c>); der Stand ersetzt nicht die Sicherung im Sicherungsordner.
    /// </summary>
    private async Task SaveBeforeUpdateAsync(LocalSecrets secrets, CancellationToken ct)
    {
        if (_appVersion is null || _demo)
        {
            return;
        }

        var marker = Path.Combine(_paths.DataDirectory, "app-version.txt");
        var old = File.Exists(marker) ? (await File.ReadAllTextAsync(marker, ct).ConfigureAwait(false)).Trim() : "";
        if (old == _appVersion)
        {
            return;
        }

        var dump = Path.Combine(_paths.DataDirectory, $"vor-update-{(old.Length == 0 ? "unbekannt" : SafeFileName(old))}.dump");
        var partial = dump + ".teil";
        try
        {
            if (old.Length > 0 || await HasSpaAsync(secrets, ct).ConfigureAwait(false))
            {
                var result = await DumpAsync(secrets, partial, ct).ConfigureAwait(false);
                if (result.ExitCode != 0)
                {
                    throw new LocalServerException(result.Output.Trim());
                }

                File.Move(partial, dump, overwrite: true);
                PruneBeforeUpdate();
            }

            await File.WriteAllTextAsync(marker, _appVersion, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is LocalServerException or IOException or UnauthorizedAccessException)
        {
            // Der Start läuft weiter: ein Sicherungsfehler sperrt sonst den Betrieb. Die Marke wird trotzdem gesetzt, weil die API gleich migriert.
            TryDelete(partial);
            var log = Path.Combine(_paths.Logs, "vor-update.log");
            LogRotation.RotateIfTooLarge(log);
            File.AppendAllText(log,
                string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{_time.GetUtcNow():u} Stand vor dem Update nicht abgelegt: {ex.Message}{Environment.NewLine}"));
            TryWriteMarker(marker);
        }
    }

    private void TryWriteMarker(string marker)
    {
        try
        {
            File.WriteAllText(marker, _appVersion);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Ohne Marke versucht der nächste Start es noch einmal.
        }
    }

    private static void TryDelete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Eine liegen gebliebene .teil-Datei stört nicht.
        }
    }

    private static string SafeFileName(string version) => System.Text.RegularExpressions.Regex.Replace(version, @"[^0-9A-Za-z._-]", "_");

    /// <summary>Nur eigene Dateien (vor-update-….dump), die zuletzt geschriebenen bleiben.</summary>
    private void PruneBeforeUpdate()
    {
        var old = Directory.GetFiles(_paths.DataDirectory, "vor-update-*.dump").OrderByDescending(File.GetLastWriteTimeUtc).Skip(PreUpdateKept);
        foreach (var file in old)
        {
            File.Delete(file);
        }
    }

    /// <summary>Cluster anlegen, falls es ihn nicht gibt, PostgreSQL starten und die Datenbank anlegen.</summary>
    private async Task StartDatabaseAsync(LocalSecrets secrets, IProgress<string>? progress, CancellationToken ct)
    {
        if (!File.Exists(Path.Combine(_paths.Cluster, "PG_VERSION")))
        {
            progress?.Report(_translator.Translate(TextKeys.Keys.Startup.LocalServer.CreatingDatabase));
            await InitClusterAsync(secrets, ct).ConfigureAwait(false);
        }

        await EnsureClusterMatchesServerAsync(ct).ConfigureAwait(false);

        var status = await _runner.RunAsync(_paths.Tool("pg_ctl"), ["status", "-D", _paths.Cluster], ct: ct).ConfigureAwait(false);
        if (status.ExitCode != 0)
        {
            progress?.Report(_translator.Translate(TextKeys.Keys.Startup.LocalServer.StartingDatabase));
            // Nur hier: eine laufende PostgreSQL hält die Datei offen.
            LogRotation.RotateIfTooLarge(Path.Combine(_paths.Logs, "datenbank.log"));
            var started = await _runner.RunAsync(_paths.Tool("pg_ctl"),
            [
                "start", "-D", _paths.Cluster, "-w", "-t", "60", "-l", Path.Combine(_paths.Logs, "datenbank.log"),
                "-o", ServerOptions(_config.DatabasePort),
            ], ct: ct).ConfigureAwait(false);
            if (started.ExitCode != 0)
            {
                var log = Path.Combine(_paths.Logs, "datenbank.log");
                NoteInLog(log, started.Output.Trim());
                throw new LocalServerException(
                    _translator.Translate(TextKeys.Keys.Startup.LocalServer.DatabaseNotStarting, new { log }));
            }
        }

        await EnsureDatabaseAsync(secrets, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Ein Cluster startet nur mit der PostgreSQL-Hauptversion, die ihn angelegt hat. Weicht die mitgelieferte Version ab
    /// (z. B. nach einem Wechsel im Paketbau), bricht der Start mit einer Erklärung ab, statt pg_ctl scheitern zu lassen.
    /// Ist eine der beiden Versionen nicht lesbar, startet die Datenbank wie bisher.
    /// </summary>
    private async Task EnsureClusterMatchesServerAsync(CancellationToken ct)
    {
        var versionFile = Path.Combine(_paths.Cluster, "PG_VERSION");
        var found = File.Exists(versionFile) ? MajorVersion(await File.ReadAllTextAsync(versionFile, ct).ConfigureAwait(false)) : null;
        var version = await _runner.RunAsync(_paths.Tool("postgres"), ["--version"], ct: ct).ConfigureAwait(false);
        var bundled = version.ExitCode == 0 ? MajorVersion(version.Output.Split("(PostgreSQL)").Last()) : null;
        if (found is not null && bundled is not null && found != bundled)
        {
            throw new LocalServerException(
                _translator.Translate(TextKeys.Keys.Startup.LocalServer.DatabaseVersionMismatch, new { found, bundled }));
        }
    }

    private static string? MajorVersion(string text)
    {
        var match = System.Text.RegularExpressions.Regex.Match(text, @"^\s*(\d+)");
        return match.Success ? match.Groups[1].Value : null;
    }

    public string? CentralDescription => _secrets?.CentralConnectionString is { } central ? CentralConnection.Describe(central, _translator) : null;

    public Task<bool> SetCentralAsync(string? connectionString, CancellationToken ct = default) => Track(ApplyCentralAsync(connectionString, ct));

    private async Task<bool> ApplyCentralAsync(string? connectionString, CancellationToken ct)
    {
        var central = string.IsNullOrWhiteSpace(connectionString) ? null : connectionString.Trim();
        if (central is not null)
        {
            CentralConnection.Validate(central, _config.DatabasePort, _translator);
        }

        var secrets = UpdateSecrets(saved => saved with { CentralConnectionString = central });
        // Die API liest den Abschnitt Sync nur beim Start; die Datenbank läuft weiter.
        return await RestartApiAsync(secrets, ct).ConfigureAwait(false);
    }

    public NetworkShareInfo? Network => _config.Shared && NetworkCode(_secrets ?? TryLoadSecrets()) is { } code
        ? new NetworkShareInfo(NetworkShare.Addresses(_config.NetworkPort), code)
        : null;

    public Task<bool> SetSharedAsync(bool share, CancellationToken ct = default) => Track(ApplySharedAsync(share, ct));

    private async Task<bool> ApplySharedAsync(bool share, CancellationToken ct)
    {
        var secrets = ReadSecrets();
        if (share && NetworkCode(secrets) is null)
        {
            var password = NewDatabasePassword();
            using var certificate = NetworkShare.CreateCertificate(Environment.MachineName, _time.GetUtcNow());
            Directory.CreateDirectory(_paths.DataDirectory);
            await File.WriteAllBytesAsync(_paths.NetworkCertificate, certificate.Export(X509ContentType.Pfx, password), ct).ConfigureAwait(false);
            secrets = UpdateSecrets(saved => saved with { NetworkCertificatePassword = password });
        }

        _config = _config with
        {
            Shared = share,
            NetworkPort = _config.NetworkPort > 0 ? _config.NetworkPort : FreeNetworkPort(NetworkShare.DefaultPort, _translator),
        };
        SaveConfig(_config);
        // Kestrel liest die Endpunkte nur beim Start; die Datenbank läuft weiter.
        return await RestartApiAsync(secrets, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Unter der Sperre, damit ein neues Fenster nicht daneben eine zweite API startet. <c>false</c>, wenn die neue Einstellung erst ab dem
    /// nächsten Start gilt: Die API lief nicht, oder die App schließt gerade.
    /// </summary>
    private async Task<bool> RestartApiAsync(LocalSecrets secrets, CancellationToken ct)
    {
        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(ct, _closing.Token);
        try
        {
            using var gate = await WaitForServerLockAsync(null, TextKeys.Keys.Startup.LocalServer.Busy, waiting.Token).ConfigureAwait(false);
            if (_api is not { HasExited: false } running)
            {
                return false;
            }

            await StopApiAsync(running).ConfigureAwait(false);
            await StartApiAsync(secrets, waiting.Token).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException) when (_closing.IsCancellationRequested)
        {
            return false;
        }
    }

    /// <summary>Verbindungscode des gespeicherten Zertifikats; <c>null</c>, wenn es fehlt oder nicht lesbar ist (z. B. nach dem Wiederherstellen).</summary>
    private string? NetworkCode(LocalSecrets? secrets)
    {
        if (secrets?.NetworkCertificatePassword is not { } password || !File.Exists(_paths.NetworkCertificate))
        {
            return null;
        }

        try
        {
            using var certificate = X509CertificateLoader.LoadPkcs12FromFile(_paths.NetworkCertificate, password);
            return NetworkShare.Code(certificate);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    public string? ShareCode => (_secrets ?? TryLoadSecrets())?.ShareCode;

    public string SetShareCode(string? code)
    {
        if (code is not null && !KeySeal.IsComplete(code))
        {
            throw new LocalServerException(_translator.Translate(TextKeys.Keys.Sync.ShareCode.Incomplete));
        }

        var normalized = code is null
            ? KeySeal.NewCode()
            : string.Join('-', code.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).Chunk(4).Select(c => new string(c)));
        UpdateSecrets(saved => saved with { ShareCode = normalized });
        return normalized;
    }

    public bool HasRecoveryKey => ReadSecrets().RecoveryBlob is not null;

    public string CreateRecoveryKey()
    {
        var code = RecoveryKey.NewCode();
        UpdateSecrets(saved => saved with { RecoveryBlob = RecoveryKey.Seal(saved.KeyId, saved.HealthKey, code) });
        return code;
    }

    /// <summary>Der Grund als deutscher Satz; der Systemtext dazu ist je nach Windows englisch.</summary>
    internal static string FolderProblem(Exception ex) => ex switch
    {
        UnauthorizedAccessException => TextKeys.Keys.Backup.LocalServer.FolderDenied,
        // ERROR_DISK_FULL und ERROR_HANDLE_DISK_FULL
        { HResult: unchecked((int)0x80070070) or unchecked((int)0x80070027) } => TextKeys.Keys.Backup.LocalServer.FolderWriteFailed,
        _ => TextKeys.Keys.Backup.LocalServer.FolderUnreachable,
    };

    public async Task<string> BackupAsync(string folder, CancellationToken ct = default)
    {
        var secrets = ReadSecrets();
        if (secrets.RecoveryBlob is null)
        {
            throw new LocalServerException(_translator.Translate(TextKeys.Keys.Backup.LocalServer.RecoveryKeyFirst));
        }

        var name = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"aispa-{TimeZoneInfo.ConvertTime(_time.GetUtcNow(), _time.LocalTimeZone):yyyyMMdd-HHmmss}");
        var dump = Path.Combine(folder, name + ".dump");
        var partial = dump + ".teil";
        try
        {
            Directory.CreateDirectory(folder);
            var result = await DumpAsync(secrets, partial, ct).ConfigureAwait(false);
            if (result.ExitCode != 0)
            {
                File.Delete(partial);
                throw new LocalServerException(_translator.Translate(TextKeys.Keys.Backup.LocalServer.Failed, new { output = result.Output.Trim() }));
            }

            // Erst der Schlüssel, dann die Sicherung unter ihrem Namen: eine Sicherung ohne Schlüssel daneben gibt es nie.
            await File.WriteAllTextAsync(Path.Combine(folder, name + ".schluessel.json"), secrets.RecoveryBlob, ct).ConfigureAwait(false);
            File.Move(partial, dump, overwrite: true);
            PruneBackups(folder, DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_time.GetUtcNow(), _time.LocalTimeZone).DateTime));
            return dump;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            NoteInLog(Path.Combine(_paths.Logs, "sicherung.log"), ex.Message);
            throw new LocalServerException(_translator.Translate(FolderProblem(ex), new { folder }));
        }
    }

    private Task<ProcessResult> DumpAsync(LocalSecrets secrets, string file, CancellationToken ct) =>
        _runner.RunAsync(_paths.Tool("pg_dump"),
        [
            "-h", "127.0.0.1", "-p", _config.DatabasePort.ToString(System.Globalization.CultureInfo.InvariantCulture), "-U", DatabaseUser,
            "-d", DatabaseName, "-Fc", "-f", file,
        ], new Dictionary<string, string> { ["PGPASSWORD"] = secrets.DatabasePassword }, ct);

    /// <summary>
    /// Sicherung ohne laufende App (Windows-Aufgabe, <see cref="ScheduledBackup"/>): startet die Datenbank nur, wenn sie nicht läuft,
    /// und beendet am Ende Datenbank und API, außer ein Fenster ist offen und braucht sie.
    /// </summary>
    public async Task<string> BackupUnattendedAsync(string folder, CancellationToken ct = default)
    {
        if (!File.Exists(Path.Combine(_paths.Cluster, "PG_VERSION")))
        {
            throw new LocalServerException(_translator.Translate(TextKeys.Keys.Backup.LocalServer.NoDatabase));
        }

        try
        {
            using (await WaitForServerLockAsync(null, TextKeys.Keys.Startup.LocalServer.Busy, ct).ConfigureAwait(false))
            {
                _users.SignOn();
                var secrets = _secrets = LoadOrCreateSecrets();
                var status = await _runner.RunAsync(_paths.Tool("pg_ctl"), ["status", "-D", _paths.Cluster], ct: ct).ConfigureAwait(false);
                if (status.ExitCode != 0)
                {
                    Directory.CreateDirectory(_paths.Logs);
                    await StartDatabaseAsync(secrets, null, ct).ConfigureAwait(false);
                }
            }

            return await BackupAsync(folder, ct).ConfigureAwait(false);
        }
        finally
        {
            await LeaveAsync().ConfigureAwait(false);
        }
    }

    public Task RestoreAsync(string dumpFile, string recoveryCode, IProgress<string>? progress = null, CancellationToken ct = default) =>
        Track(RestoreLoggedAsync(dumpFile, recoveryCode, progress, ct));

    /// <summary>Ist das Fenster schon zu, sieht niemand die Meldung; der Grund steht deshalb auch in <c>wiederherstellung.log</c>.</summary>
    private async Task RestoreLoggedAsync(string dumpFile, string recoveryCode, IProgress<string>? progress, CancellationToken ct)
    {
        try
        {
            await RestoreLockedAsync(dumpFile, recoveryCode, progress, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is LocalServerException or IOException or UnauthorizedAccessException)
        {
            TryLogRestoreFailure(ex);
            throw;
        }
    }

    private void TryLogRestoreFailure(Exception error)
    {
        try
        {
            Directory.CreateDirectory(_paths.Logs);
            var log = Path.Combine(_paths.Logs, "wiederherstellung.log");
            LogRotation.RotateIfTooLarge(log);
            File.AppendAllText(log, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{_time.GetUtcNow():u} Nicht wiederhergestellt: {error.Message}{Environment.NewLine}"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Ohne Protokoll zählt die eigentliche Meldung.
        }
    }

    /// <summary>
    /// Hält die Sperre bis zum Ende: Kein anderer Start migriert in die halb eingespielte Datenbank, und Schließen wartet. Schließen bricht
    /// auch den ersten Start der API nicht ab, denn erst er zeigt, ob die Sicherung zur App passt.
    /// </summary>
    private async Task RestoreLockedAsync(string dumpFile, string recoveryCode, IProgress<string>? progress, CancellationToken ct)
    {
        var keyFile = Path.ChangeExtension(dumpFile, ".schluessel.json");
        if (!File.Exists(dumpFile) || !File.Exists(keyFile))
        {
            throw new LocalServerException(
                _translator.Translate(TextKeys.Keys.Backup.Restore.FilesMissing));
        }

        var sealedKey = await File.ReadAllTextAsync(keyFile, ct).ConfigureAwait(false);
        var (keyId, healthKey) = RecoveryKey.Open(sealedKey, recoveryCode, _translator);
        EnsurePackageComplete();
        Directory.CreateDirectory(_paths.Logs);
        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(ct, _closing.Token);
        using var gate = await WaitForServerLockAsync(progress, TextKeys.Keys.Backup.Restore.Busy, waiting.Token).ConfigureAwait(false);
        if (File.Exists(Path.Combine(_paths.Cluster, "PG_VERSION")) && TryLoadSecrets() is { } current)
        {
            if (await HasReadableSpaAsync(current, ct).ConfigureAwait(false))
            {
                throw new LocalServerException(
                    _translator.Translate(TextKeys.Keys.Backup.Restore.SpaExists));
            }
        }

        // Der Server eines anderen Fensters liefe sonst mit dem alten Passwort und Schlüssel weiter.
        if (_api is not { HasExited: false } && await _isApiReady(ApiAddress, ct).ConfigureAwait(false))
        {
            await StopForeignApiAsync().ConfigureAwait(false);
            if (await _isApiReady(ApiAddress, ct).ConfigureAwait(false) || !await ApiLogIsFreeAsync(ct).ConfigureAwait(false))
            {
                throw new LocalServerException(_translator.Translate(TextKeys.Keys.Backup.Restore.OtherWindow));
            }
        }

        progress?.Report(_translator.Translate(TextKeys.Keys.Backup.Restore.SettingAside));
        await StopAsync().ConfigureAwait(false);
        var stamp = TimeZoneInfo.ConvertTime(_time.GetUtcNow(), _time.LocalTimeZone).ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        if (Directory.Exists(_paths.Cluster))
        {
            Directory.Move(_paths.Cluster, $"{_paths.Cluster}-vor-wiederherstellung-{stamp}");
        }

        if (File.Exists(_paths.Secrets))
        {
            // Kopie statt Verschieben: Fehlte die Datei, legte ein anderes Fenster neue Zugangsdaten an.
            File.Copy(_paths.Secrets, Path.Combine(_paths.DataDirectory, $"zugang-vor-wiederherstellung-{stamp}.bin"));
        }

        // Neue Datenbank mit neuem Passwort, aber dem Schlüssel aus der Sicherung; der Wiederherstellungsschlüssel gilt weiter.
        var secrets = new LocalSecrets(NewDatabasePassword(), healthKey, keyId, RecoveryBlob: sealedKey);
        SaveSecrets(secrets);
        _secrets = secrets;
        progress?.Report(_translator.Translate(TextKeys.Keys.Backup.Restore.Recreating));
        await StartDatabaseAsync(secrets, null, ct).ConfigureAwait(false);

        progress?.Report(_translator.Translate(TextKeys.Keys.Backup.Restore.Importing));
        var restored = await _runner.RunAsync(_paths.Tool("pg_restore"),
        [
            .. Connection(), "-d", DatabaseName, "--no-owner", "--no-privileges", "--exit-on-error", "--single-transaction", dumpFile,
        ], new Dictionary<string, string> { ["PGPASSWORD"] = secrets.DatabasePassword }, ct).ConfigureAwait(false);
        if (restored.ExitCode != 0)
        {
            // Halb eingespielt hilft niemandem: beiseitelegen, beim nächsten Start entsteht eine leere Datenbank.
            await StopAsync().ConfigureAwait(false);
            Directory.Move(_paths.Cluster, $"{_paths.Cluster}-abgebrochen-{stamp}");
            throw new LocalServerException(_translator.Translate(TextKeys.Keys.Backup.Restore.Failed, new { output = restored.Output.Trim() }));
        }

        try
        {
            await StartServicesAsync(progress, ct, waiting: ct).ConfigureAwait(false);
        }
        catch (LocalServerException)
        {
            // Z. B. eine Sicherung aus einer alten Vorabversion (ADR 0127): Bliebe sie liegen, startete die App nie mehr. Die Sicherungsdatei bleibt.
            await StopAsync().ConfigureAwait(false);
            Directory.Move(_paths.Cluster, $"{_paths.Cluster}-abgebrochen-{stamp}");
            throw;
        }
    }

    /// <summary>Erst mit dem Ende des Prozesses gibt das andere Fenster <c>api.log</c> frei; vorher könnte die neue API nicht starten.</summary>
    private async Task<bool> ApiLogIsFreeAsync(CancellationToken ct)
    {
        var waited = Stopwatch.StartNew();
        while (true)
        {
            using (var log = TryOpenExclusively(Path.Combine(_paths.Logs, "api.log")))
            {
                if (log is not null)
                {
                    return true;
                }
            }

            if (waited.Elapsed >= _stopTimeout)
            {
                return false;
            }

            await Task.Delay(100, ct).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Läuft die vorhandene Datenbank lesbar und hat ein Spa? Startet sie nicht (beschädigt oder andere PostgreSQL-Hauptversion),
    /// gilt kein Spa als prüfbar: Das Wiederherstellen legt die Daten dann beiseite, statt an dem Startfehler zu scheitern.
    /// </summary>
    private async Task<bool> HasReadableSpaAsync(LocalSecrets secrets, CancellationToken ct)
    {
        try
        {
            await StartDatabaseAsync(secrets, null, ct).ConfigureAwait(false);
            return await HasSpaAsync(secrets, ct).ConfigureAwait(false);
        }
        catch (LocalServerException)
        {
            return false;
        }
    }

    /// <summary>Gibt es in der lokalen Datenbank schon ein Spa (Zeile in <c>Tenants</c>)?</summary>
    private async Task<bool> HasSpaAsync(LocalSecrets secrets, CancellationToken ct)
    {
        var env = new Dictionary<string, string> { ["PGPASSWORD"] = secrets.DatabasePassword };
        var table = await _runner.RunAsync(_paths.Tool("psql"),
            [.. Connection(), "-d", DatabaseName, "-tAc", "SELECT count(*) FROM pg_tables WHERE schemaname = 'aispa' AND tablename = 'Tenants'"], env, ct)
            .ConfigureAwait(false);
        if (table.ExitCode != 0)
        {
            throw new LocalServerException(_translator.Translate(TextKeys.Keys.Startup.LocalServer.NoConnection, new { output = table.Output.Trim() }));
        }

        if (table.Output.Trim() == "0")
        {
            return false;
        }

        var spas = await _runner.RunAsync(_paths.Tool("psql"),
            [.. Connection(), "-d", DatabaseName, "-tAc", "SELECT count(*) FROM aispa.\"Tenants\""], env, ct).ConfigureAwait(false);
        return spas.ExitCode != 0 || spas.Output.Trim() != "0";
    }

    private string[] Connection() =>
        ["-h", "127.0.0.1", "-p", _config.DatabasePort.ToString(System.Globalization.CultureInfo.InvariantCulture), "-U", DatabaseUser];

    private static readonly System.Text.RegularExpressions.Regex BackupNamePattern =
        new(@"^aispa-(?<day>\d{8})-\d{6}\.dump$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>Nur eigene Dateien (aispa-JJJJMMTT-…), die <see cref="SelectBackupsToDelete"/> auswählt.</summary>
    private static void PruneBackups(string folder, DateOnly today)
    {
        var names = Directory.GetFiles(folder, "aispa-*.dump").Select(Path.GetFileName).OfType<string>();
        foreach (var file in SelectBackupsToDelete(names, today))
        {
            File.Delete(Path.Combine(folder, file));
            File.Delete(Path.Combine(folder, Path.ChangeExtension(file, ".schluessel.json")));
        }
    }

    /// <summary>
    /// Wählt aus den Dateinamen (<c>aispa-JJJJMMTT-HHMMSS.dump</c>) die zu löschenden aus. Es bleiben die jüngste Sicherung der letzten
    /// <see cref="BackupsKept"/> Tage mit Sicherung und die erste Sicherung jedes der letzten <see cref="MonthsKept"/> Monate bis zum
    /// Monat der neuesten. Namen außerhalb des Musters bleiben unberührt (kommen nicht in die Rückgabe). Dasselbe gilt für Namen mit
    /// unplausiblem Datum (kein Kalendertag, Jahr vor <see cref="EarliestBackupYear"/> oder Tag nach morgen): Die Aufgabe von Windows schrieb
    /// den Namen früher im Kalender der Region, etwa mit dem Jahr 2569 oder 1405, und solche Namen dürfen neue Sicherungen nicht verdrängen.
    /// </summary>
    public static IReadOnlyList<string> SelectBackupsToDelete(IEnumerable<string> names, DateOnly today)
    {
        var backups = names
            .Select(name => (Name: name, Match: BackupNamePattern.Match(name)))
            .Where(item => item.Match.Success)
            .Select(item => (item.Name, Day: item.Match.Groups["day"].Value))
            .Where(item => IsPlausibleBackupDay(item.Day, today))
            .OrderBy(item => item.Name, StringComparer.Ordinal)
            .ToList();
        if (backups.Count == 0)
        {
            return [];
        }

        var keep = backups.GroupBy(item => item.Day).OrderByDescending(group => group.Key, StringComparer.Ordinal)
            .Take(BackupsKept).Select(group => group.Last().Name).ToHashSet(StringComparer.Ordinal);
        var newestMonth = backups[^1].Day[..6];
        var oldestMonthKept = AddMonths(newestMonth, 1 - MonthsKept);
        foreach (var month in backups.GroupBy(item => item.Day[..6]).Where(group => string.CompareOrdinal(group.Key, oldestMonthKept) >= 0))
        {
            keep.Add(month.First().Name);
        }

        return backups.Select(item => item.Name).Where(name => !keep.Contains(name)).ToList();
    }

    private const int EarliestBackupYear = 2020;

    private static bool IsPlausibleBackupDay(string day, DateOnly today) =>
        DateOnly.TryParseExact(day, "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var date)
        && date.Year >= EarliestBackupYear && date <= today.AddDays(1);

    private static string AddMonths(string yearMonth, int months)
    {
        var index = (int.Parse(yearMonth[..4], System.Globalization.CultureInfo.InvariantCulture) * 12) +
            int.Parse(yearMonth[4..], System.Globalization.CultureInfo.InvariantCulture) - 1 + months;
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{index / 12:0000}{(index % 12) + 1:00}");
    }

    private async Task StartApiAsync(LocalSecrets secrets, CancellationToken ct)
    {
        WriteRecoveryFile(secrets);
        if (_api is not { HasExited: false })
        {
            _apiAnswered = false;
            _api = _runner.Start(_paths.Api, [], ApiEnvironment(secrets), Path.Combine(_paths.Logs, "api.log"));
        }

        var api = _api;
        var deadline = DateTime.UtcNow + _apiTimeout;
        try
        {
            while (!await _isApiReady(ApiAddress, ct).ConfigureAwait(false))
            {
                if (api.HasExited || DateTime.UtcNow > deadline)
                {
                    var log = Path.Combine(_paths.Logs, "api.log");
                    var error = LastError(log);
                    throw new LocalServerException(_translator.Translate(StartProblem(error), new { port = PortIn(error), log }));
                }

                await Task.Delay(500, ct).ConfigureAwait(false);
            }

            _apiAnswered = true;
        }
        catch (OperationCanceledException)
        {
            // Die App schließt: Wer danach als Letzter geht, fände eine API nicht, die noch nicht antwortet.
            await StopApiAsync(api).ConfigureAwait(false);
            throw;
        }
    }

    public async Task EnsureApiRunningAsync(CancellationToken ct = default)
    {
        // Nur die eigene, nicht absichtlich beendete API: StopApiAsync und StopAsync setzen _api auf null.
        if (_api is not { HasExited: true } || Interlocked.Exchange(ref _recovering, 1) == 1)
        {
            return;
        }

        try
        {
            await StartAsync(null, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is LocalServerException or IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            // Die App steht weiter auf „Keine Verbindung“; die nächste Prüfung versucht es wieder.
        }
        catch (OperationCanceledException) when (_closing.IsCancellationRequested)
        {
            // Die App schließt gerade.
        }
        finally
        {
            Volatile.Write(ref _recovering, 0);
        }
    }

    /// <summary>
    /// Beim Schließen eines Fensters: Ein noch laufender eigener Start hört auf zu warten, eine Wiederherstellung läuft zu Ende. Danach
    /// wie <see cref="LeaveAsync"/>.
    /// </summary>
    public async Task CloseAsync()
    {
        await _closing.CancelAsync().ConfigureAwait(false);
        Task starts;
        lock (_startsLock)
        {
            starts = _starts;
        }

        await starts.ConfigureAwait(false);
        await LeaveAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Der Letzte beendet API und Datenbank, auch eine API, die ein früheres Fenster gestartet hat; braucht sie noch ein Fenster oder die
    /// abendliche Sicherung, bleiben beide an. Abgemeldet wird vor dem Warten auf die Sperre: Wer sie gerade hält, sieht dann schon, dass
    /// er der Letzte ist.
    /// </summary>
    private async Task LeaveAsync()
    {
        _users.SignOff();
        using var gate = await TakeServerLockForClosingAsync().ConfigureAwait(false);
        if (_api is { HasExited: false } unanswered && !_apiAnswered && !await _isApiReady(ApiAddress, CancellationToken.None).ConfigureAwait(false))
        {
            // Ihr Start lief ins Zeitlimit: Wer als Letzter geht, fände sie nicht.
            await StopApiAsync(unanswered).ConfigureAwait(false);
        }

        if (gate is null || _users.AnyOther())
        {
            _api = null;
            return;
        }

        if (_api is not { HasExited: false } && await _isApiReady(ApiAddress, CancellationToken.None).ConfigureAwait(false))
        {
            await StopForeignApiAsync().ConfigureAwait(false);
        }

        await StopAsync().ConfigureAwait(false);
    }

    /// <summary>Wer die Sperre länger als eine Sekunde hält, startet, beendet oder stellt wieder her und räumt danach selbst auf.</summary>
    private async Task<FileStream?> TakeServerLockForClosingAsync()
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            if (TryTakeServerLock() is { } gate)
            {
                return gate;
            }

            await Task.Delay(200).ConfigureAwait(false);
        }

        return null;
    }

    private async Task StopForeignApiAsync()
    {
        try
        {
            await File.WriteAllTextAsync(_paths.StopFile, "").ConfigureAwait(false);
            var waited = Stopwatch.StartNew();
            while (await _isApiReady(ApiAddress, CancellationToken.None).ConfigureAwait(false) && waited.Elapsed < _stopTimeout)
            {
                await Task.Delay(100).ConfigureAwait(false);
            }

            File.Delete(_paths.StopFile);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Datei nicht anlegbar: die Datenbank wird trotzdem beendet.
        }
    }

    /// <summary>Meldet nur ab und beendet nichts; in der App geht <see cref="CloseAsync"/> voraus.</summary>
    public void Dispose()
    {
        _users.Dispose();
        _closing.Dispose();
    }

    public async Task StopAsync()
    {
        _users.SignOff();
        if (_api is { HasExited: false } running)
        {
            await StopApiAsync(running).ConfigureAwait(false);
        }

        _api = null;

        if (File.Exists(Path.Combine(_paths.Cluster, "postmaster.pid")))
        {
            await _runner.RunAsync(_paths.Tool("pg_ctl"), ["stop", "-D", _paths.Cluster, "-m", "fast", "-w"]).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Bittet die API über die Stopp-Datei, sich zu beenden: laufende Anfragen, Buchungen und der Abgleich werden fertig. Erst wenn sie
    /// nach <c>stopTimeout</c> noch läuft (z. B. eine ältere API ohne Stopp-Datei), wird sie hart beendet.
    /// </summary>
    private async Task StopApiAsync(IRunningProcess api)
    {
        _api = null;
        try
        {
            await File.WriteAllTextAsync(_paths.StopFile, "").ConfigureAwait(false);
            var waited = Stopwatch.StartNew();
            while (!api.HasExited && waited.Elapsed < _stopTimeout)
            {
                await Task.Delay(100).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Datei nicht anlegbar: dann eben hart.
        }

        if (!api.HasExited)
        {
            await api.KillAsync().ConfigureAwait(false);
        }

        File.Delete(_paths.StopFile);
    }

    /// <summary>
    /// Umgebung der API: Einzelplatz, eigene Datenbank, Web-Oberfläche, Migration beim Start, Schlüssel für Gesundheitsdaten und, wenn
    /// eingetragen, die zentrale Datenbank für den Abgleich.
    /// </summary>
    public IReadOnlyDictionary<string, string> ApiEnvironment(LocalSecrets secrets)
    {
        var env = BaseEnvironment(secrets);
        // Im Beispiel-Spa nie abgleichen: die Beispieldaten gehören nicht in die zentrale Datenbank (ADR 0100).
        if (!_demo && secrets.CentralConnectionString is { } central)
        {
            env["Sync__CentralConnectionString"] = central;
        }

        // Terminannahme für den Mail-Abruf (T-449). Mit zentraler Datenbank bleibt sie aus: Der Abgleich verteilt die Postfächer auf alle
        // Stellen, jede riefe sie ab und antwortete dem Gast. Im Beispiel-Spa gingen Antworten zu erfundenen Terminen an echte Gäste.
        env["Modules__BookingIntake"] = !_demo && secrets.CentralConnectionString is null ? "true" : "false";

        if (secrets.ShareCode is { } shareCode)
        {
            env["HealthData__ShareCode"] = shareCode;
        }

        return env;
    }

    private Dictionary<string, string> BaseEnvironment(LocalSecrets secrets)
    {
        var env = new Dictionary<string, string>
        {
            ["ASPNETCORE_ENVIRONMENT"] = "Production",
            ["ConnectionStrings__aispadb"] =
                $"Host=127.0.0.1;Port={_config.DatabasePort};Database={DatabaseName};Username={DatabaseUser};Password={secrets.DatabasePassword}",
            ["Hosting__Standalone"] = "true",
            ["Hosting__WebRoot"] = _paths.WebRoot,
            ["Hosting__StopFile"] = _paths.StopFile,
            ["Hosting__RecoveryFile"] = _paths.RecoveryFile,
            ["Database__MigrateOnStartup"] = "true",
            // JSON-Protokolle neben api.log; die Konsole (api.log) nur ab Warnung, sonst stünde alles doppelt auf der Platte.
            ["Logs__Directory"] = _paths.Logs,
            ["Logging__Console__LogLevel__Default"] = "Warning",
            ["HealthData__CurrentKeyId"] = secrets.KeyId,
            [$"HealthData__Keys__{secrets.KeyId}"] = secrets.HealthKey,
        };
        // Beide Werte immer setzen: die API erbt die Umgebung des PCs, und der echte Betrieb darf weder zum Beispiel-Spa werden
        // noch die Testzahlung bekommen. „Stripe“ ist das Verhalten ohne Einstellung.
        env["Demo__Enabled"] = _demo ? "true" : "false";
        // Online-Zahlungen im Beispiel-Spa nur zum Ausprobieren: die Testzahlung nimmt nie Geld an.
        env["OnlineVouchers__PaymentProvider"] = _demo ? "Test" : "Stripe";

        var local = $"http://127.0.0.1:{_config.ApiPort}";
        // Links der API (Anamnese am Tablet) führen auf die Web-Oberfläche, die sie hier selbst ausliefert; ihre Vorgabe ist der Entwicklungsserver.
        env["OnlineBooking__PublicUrl"] = local;
        if (_config.Shared && NetworkCode(secrets) is not null)
        {
            // Mehrplatz: lokal wie bisher, dazu HTTPS an allen Netzwerkkarten. Mit eigenen Endpunkten gilt ASPNETCORE_URLS nicht mehr.
            env["Kestrel__Endpoints__Lokal__Url"] = local;
            env["Kestrel__Endpoints__Netz__Url"] = $"https://*:{_config.NetworkPort}";
            env["Kestrel__Endpoints__Netz__Certificate__Path"] = _paths.NetworkCertificate;
            env["Kestrel__Endpoints__Netz__Certificate__Password"] = secrets.NetworkCertificatePassword!;
        }
        else
        {
            env["ASPNETCORE_URLS"] = local;
            if (_demo)
            {
                // Online-Buchung und Online-Zahlungen zum Ausprobieren, aber nur solange niemand im Netz sie ohne Anmeldung erreicht.
                env["Modules__OnlineBooking"] = "true";
            }
        }

        return env;
    }

    private async Task InitClusterAsync(LocalSecrets secrets, CancellationToken ct)
    {
        Directory.CreateDirectory(_paths.DataDirectory);
        if (Directory.Exists(_paths.Cluster))
        {
            // Rest eines abgebrochenen ersten Starts (ohne PG_VERSION); initdb verlangt einen leeren Ordner.
            Directory.Delete(_paths.Cluster, recursive: true);
        }

        var passwordFile = Path.Combine(_paths.DataDirectory, "initdb.tmp");
        await File.WriteAllTextAsync(passwordFile, secrets.DatabasePassword, ct).ConfigureAwait(false);
        try
        {
            var result = await _runner.RunAsync(_paths.Tool("initdb"),
            [
                "-D", _paths.Cluster, "-U", DatabaseUser, "--pwfile", passwordFile, "-A", "scram-sha-256", "-E", "UTF8",
                "--locale=C", "--locale-provider=icu", "--icu-locale=de-AT",
            ], ct: ct).ConfigureAwait(false);
            if (result.ExitCode != 0)
            {
                throw new LocalServerException(_translator.Translate(TextKeys.Keys.Startup.LocalServer.ClusterFailed, new { output = result.Output.Trim() }));
            }
        }
        finally
        {
            File.Delete(passwordFile);
        }
    }

    private async Task EnsureDatabaseAsync(LocalSecrets secrets, CancellationToken ct)
    {
        var env = new Dictionary<string, string> { ["PGPASSWORD"] = secrets.DatabasePassword };
        string[] connection = ["-h", "127.0.0.1", "-p", _config.DatabasePort.ToString(System.Globalization.CultureInfo.InvariantCulture), "-U", DatabaseUser];
        var exists = await _runner.RunAsync(_paths.Tool("psql"),
            [.. connection, "-d", "postgres", "-tAc", $"SELECT 1 FROM pg_database WHERE datname = '{DatabaseName}'"], env, ct).ConfigureAwait(false);
        if (exists.ExitCode != 0)
        {
            throw new LocalServerException(_translator.Translate(TextKeys.Keys.Startup.LocalServer.NoConnection, new { output = exists.Output.Trim() }));
        }

        // Die Datenbank muss vor der API da sein, weil Wolverine vor der Migration verbindet.
        if (exists.Output.Trim() != "1")
        {
            var created = await _runner.RunAsync(_paths.Tool("createdb"), [.. connection, DatabaseName], env, ct).ConfigureAwait(false);
            if (created.ExitCode != 0)
            {
                throw new LocalServerException(_translator.Translate(TextKeys.Keys.Startup.LocalServer.DatabaseNotCreated, new { name = DatabaseName, output = created.Output.Trim() }));
            }
        }
    }

    private LocalServerConfig LoadOrCreateConfig()
    {
        try
        {
            if (File.Exists(_paths.Config) && JsonSerializer.Deserialize<LocalServerConfig>(File.ReadAllText(_paths.Config), ApiClient.Json) is
                { DatabasePort: > 0, ApiPort: > 0 } saved)
            {
                return saved;
            }
        }
        catch (JsonException)
        {
            // Kaputte Datei: neu wählen.
        }

        var config = new LocalServerConfig(FreePort(55432, _translator), FreePort(55086, _translator));
        SaveConfig(config);
        return config;
    }

    private void SaveConfig(LocalServerConfig config)
    {
        Directory.CreateDirectory(_paths.DataDirectory);
        File.WriteAllText(_paths.Config, JsonSerializer.Serialize(config, ApiClient.Json));
    }

    /// <summary>
    /// Aus der Datei statt aus <c>_secrets</c>: Ein anderes Fenster kann inzwischen eine Sicherung wiederhergestellt haben. Fehlt die Datei im
    /// Betrieb, gelten die geladenen Daten weiter; neue passten nicht zur vorhandenen Datenbank.
    /// </summary>
    private LocalSecrets ReadSecrets() => TryLoadSecrets() ?? _secrets ?? LoadOrCreateSecrets();

    /// <summary>Lesen, Ändern und Speichern unter der Sperre, damit eine Wiederherstellung in einem anderen Fenster nicht dazwischenkommt.</summary>
    private LocalSecrets UpdateSecrets(Func<LocalSecrets, LocalSecrets> change)
    {
        Directory.CreateDirectory(_paths.DataDirectory);
        using var gate = TryTakeServerLock()
            ?? throw new LocalServerException(_translator.Translate(TextKeys.Keys.Startup.LocalServer.TryAgain));
        // Ist die Datei da, aber nicht lesbar, wird nichts mit älteren Daten überschrieben.
        var secrets = change(File.Exists(_paths.Secrets) ? LoadOrCreateSecrets() : ReadSecrets());
        SaveSecrets(secrets);
        return _secrets = secrets;
    }

    private LocalSecrets LoadOrCreateSecrets()
    {
        if (File.Exists(_paths.Secrets))
        {
            try
            {
                var json = Encoding.UTF8.GetString(_protector.Unprotect(File.ReadAllBytes(_paths.Secrets)));
                if (JsonSerializer.Deserialize<LocalSecrets>(json, ApiClient.Json) is { } saved)
                {
                    return saved;
                }
            }
            catch (Exception ex) when (ex is CryptographicException or JsonException)
            {
                // Ohne diese Daten ist die Datenbank nicht mehr lesbar; nie still neu anlegen.
            }

            throw new LocalServerException(
                _translator.Translate(TextKeys.Keys.Startup.LocalServer.SecretsUnreadable));
        }

        var secrets = new LocalSecrets(NewDatabasePassword(), Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            $"lokal-{Convert.ToHexString(RandomNumberGenerator.GetBytes(6)).ToLowerInvariant()}");
        SaveSecrets(secrets);
        return secrets;
    }

    private static string NewDatabasePassword() => Convert.ToHexString(RandomNumberGenerator.GetBytes(24));

    /// <summary>Die gespeicherten Zugangsdaten oder <c>null</c>, wenn sie fehlen oder nicht lesbar sind.</summary>
    private LocalSecrets? TryLoadSecrets()
    {
        try
        {
            return File.Exists(_paths.Secrets) ? LoadOrCreateSecrets() : null;
        }
        catch (Exception ex) when (ex is LocalServerException or IOException)
        {
            return null;
        }
    }

    /// <summary>Erst in eine Nebendatei, dann umbenennen: ein Absturz beim Schreiben darf die Zugangsdaten nie zerstören.</summary>
    private void SaveSecrets(LocalSecrets secrets)
    {
        Directory.CreateDirectory(_paths.DataDirectory);
        var temp = _paths.Secrets + ".neu";
        File.WriteAllBytes(temp, _protector.Protect(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(secrets, ApiClient.Json))));
        File.Move(temp, _paths.Secrets, overwrite: true);
        WriteRecoveryFile(secrets);
    }

    /// <summary>Für „Passwort vergessen“: die API liest die Datei bei jeder Anfrage, ein neuer Schlüssel gilt also sofort.</summary>
    private void WriteRecoveryFile(LocalSecrets secrets)
    {
        if (secrets.RecoveryBlob is null)
        {
            File.Delete(_paths.RecoveryFile);
        }
        else if (!File.Exists(_paths.RecoveryFile) || File.ReadAllText(_paths.RecoveryFile) != secrets.RecoveryBlob)
        {
            File.WriteAllText(_paths.RecoveryFile, secrets.RecoveryBlob);
        }
    }

    /// <summary>Die letzte Fehlerzeile aus dem Protokoll der API, damit die Meldung in der App etwas sagt.</summary>
    /// <summary>
    /// Nur TCP an 127.0.0.1. Unter Linux und macOS zusätzlich kein Unix-Socket, weil dessen Standardordner nicht beschreibbar ist.
    /// Unter Windows ist er ohnehin aus, und pg_ctl reicht die Optionen dort über cmd.exe weiter, das <c>''</c> nicht als leeren
    /// Wert versteht.
    /// </summary>
    internal static string ServerOptions(int port) =>
        $"-p {port} -c listen_addresses=127.0.0.1" + (OperatingSystem.IsWindows() ? "" : " -c unix_socket_directories=''");

    /// <summary>Die Meldung nennt nur das Protokoll; dort muss deshalb stehen, was das Programm selbst ausgegeben hat.</summary>
    private void NoteInLog(string log, string output)
    {
        try
        {
            File.AppendAllText(log, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{_time.GetUtcNow():u} {output}{Environment.NewLine}"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Der Start ist schon gescheitert; ohne Protokoll bleibt die Meldung auf dem Startbildschirm.
        }
    }

    /// <summary>
    /// Der bekannte Grund als eigener Satz, sonst der Verweis auf das Protokoll. Kestrel meldet einen belegten Port immer englisch; lehnt die API
    /// die Datenbank ab, zählt der Name der Ausnahme, weil die Umlaute ihres Texts je nach Codepage verstümmelt im Protokoll stehen.
    /// </summary>
    private static string StartProblem(string error) => error switch
    {
        _ when error.Contains("DatabaseBeforeBaselineException", StringComparison.Ordinal) => TextKeys.Keys.Startup.LocalServer.DatabaseTooOld,
        _ when error.Contains("DatabaseNewerThanAppException", StringComparison.Ordinal) => TextKeys.Keys.Startup.LocalServer.DatabaseTooNew,
        _ when error.Contains("Failed to bind to address", StringComparison.OrdinalIgnoreCase)
            || error.Contains("address already in use", StringComparison.OrdinalIgnoreCase) => TextKeys.Keys.Startup.LocalServer.PortTaken,
        _ => TextKeys.Keys.Startup.LocalServer.ApiNotStarting,
    };

    /// <summary>Der Port aus der Meldung von Kestrel: Mit Netzfreigabe lauscht die API auf zwei Ports, belegt ist der genannte.</summary>
    private string PortIn(string error) =>
        System.Text.RegularExpressions.Regex.Match(error, @"://\S*:(\d+)") is { Success: true } match ? match.Groups[1].Value : $"{ApiAddress.Port}";

    private static string LastError(string log)
    {
        try
        {
            using var stream = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            // Ein Absturz beim Start steht als „crit:“ oder „Unhandled exception.“ im Protokoll, die Meldung in der Zeile danach.
            var lines = reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var index = Array.FindLastIndex(lines, l => l.StartsWith("crit:", StringComparison.Ordinal)
                || l.StartsWith("Unhandled exception.", StringComparison.Ordinal));
            var message = index < 0 ? null
                : lines[index].StartsWith("Unhandled exception.", StringComparison.Ordinal) ? lines[index]["Unhandled exception.".Length..].Trim()
                : index + 1 < lines.Length ? lines[index + 1] : null;
            return string.IsNullOrWhiteSpace(message) ? "" : $"{message} ";
        }
        catch (IOException)
        {
            return "";
        }
    }

    /// <summary>
    /// Port für die Freigabe im Netz: der Wunsch-Port, wenn ihn kein Programm auf irgendeiner Adresse belegt; sonst einer,
    /// den das System vergibt. Geprüft wird über die Liste der lauschenden Endpunkte und Loopback, nie auf allen
    /// Netzwerkkarten: das löste je Programmpfad die Firewall-Abfrage von Windows aus (T-178).
    /// </summary>
    private static int FreeNetworkPort(int preferred, ITranslator translator)
    {
        var taken = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(endpoint => endpoint.Port == preferred);
        return FreePort(taken ? 0 : preferred, translator);
    }

    /// <summary>Der Wunsch-Port, wenn auf Loopback frei; sonst einer, den das System vergibt.</summary>
    private static int FreePort(int preferred, ITranslator translator)
    {
        foreach (var port in new[] { preferred, 0 })
        {
            try
            {
                var listener = new TcpListener(IPAddress.Loopback, port);
                listener.Start();
                var chosen = ((IPEndPoint)listener.LocalEndpoint).Port;
                listener.Stop();
                return chosen;
            }
            catch (SocketException)
            {
                // Belegt: nächster Versuch.
            }
        }

        throw new LocalServerException(translator.Translate(TextKeys.Keys.Startup.LocalServer.NoFreePort));
    }

    private static async Task<bool> PingAsync(Uri address, CancellationToken ct)
    {
        using var http = new HttpClient { BaseAddress = address, Timeout = TimeSpan.FromSeconds(2) };
        try
        {
            using var response = await http.GetAsync("api/system/status", ct).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return false;
        }
    }
}

/// <summary>Echte Prozesse ohne Fenster; Ausgabe der API in eine Protokolldatei.</summary>
public sealed class SystemProcessRunner : IProcessRunner
{
    public async Task<ProcessResult> RunAsync(string file, IReadOnlyList<string> args, IReadOnlyDictionary<string, string>? env = null,
        CancellationToken ct = default)
    {
        using var process = new Process { StartInfo = Info(file, args, env), EnableRaisingEvents = true };
        process.StartInfo.RedirectStandardOutput = true;
        process.StartInfo.RedirectStandardError = true;
        var output = new StringBuilder();
        var exited = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var closed = new CountdownEvent(2);
        process.OutputDataReceived += (_, e) => Collect(output, e.Data, closed);
        process.ErrorDataReceived += (_, e) => Collect(output, e.Data, closed);
        process.Exited += (_, _) => exited.TrySetResult();
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        // Nicht auf das Ende der Ausgabe warten: Unter Windows erbt der von „pg_ctl start“ gestartete Server die Pipes und hält sie
        // offen, solange er läuft. WaitForExitAsync und ReadToEnd würden dann nie zurückkehren.
        await exited.Task.WaitAsync(ct).ConfigureAwait(false);
        await Task.Run(() => closed.Wait(TimeSpan.FromSeconds(2)), ct).ConfigureAwait(false);
        lock (output)
        {
            return new ProcessResult(process.ExitCode, output.ToString());
        }
    }

    private static void Collect(StringBuilder output, string? line, CountdownEvent closed)
    {
        if (line is null)
        {
            closed.Signal();
            return;
        }

        lock (output)
        {
            output.AppendLine(line);
        }
    }

    public IRunningProcess Start(string file, IReadOnlyList<string> args, IReadOnlyDictionary<string, string> env, string logFile)
    {
        var process = new Process { StartInfo = Info(file, args, env), EnableRaisingEvents = true };
        process.StartInfo.RedirectStandardOutput = true;
        process.StartInfo.RedirectStandardError = true;
        var log = new StreamWriter(logFile, append: false) { AutoFlush = true };
        process.OutputDataReceived += (_, e) => Write(log, e.Data);
        process.ErrorDataReceived += (_, e) => Write(log, e.Data);
        process.Exited += (_, _) => log.Dispose();
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return new Running(process);
    }

    private static void Write(StreamWriter log, string? line)
    {
        if (line is null)
        {
            return;
        }

        lock (log)
        {
            try
            {
                log.WriteLine(line);
            }
            catch (ObjectDisposedException)
            {
                // Prozess schon beendet.
            }
        }
    }

    private static ProcessStartInfo Info(string file, IReadOnlyList<string> args, IReadOnlyDictionary<string, string>? env)
    {
        var info = new ProcessStartInfo(file) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(file)! };
        foreach (var arg in args)
        {
            info.ArgumentList.Add(arg);
        }

        foreach (var (key, value) in env ?? new Dictionary<string, string>())
        {
            info.Environment[key] = value;
        }

        return info;
    }

    private sealed class Running(Process process) : IRunningProcess
    {
        public bool HasExited => process.HasExited;

        public async Task KillAsync()
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync().ConfigureAwait(false);
        }
    }
}
