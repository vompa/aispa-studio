using System.Globalization;
using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;

namespace AispaStudio.Desktop.Tests;

/// <summary>Ereignisse der App und Dateiwechsel der Protokolle.</summary>
public sealed class AppLogTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("aispa-log-");

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public async Task Start_Anmeldung_und_Druckfehler_stehen_ohne_Fehlerdatei_im_Protokoll()
    {
        var log = new AppLog(new AppLogFiles(_root.FullName, TimeProvider.System));

        log.Started();
        log.UserIs("u-1");
        log.UserIs("u-1");
        log.UserIs(null);
        Assert.Null(await log.WatchPrintAsync("Bondrucker", Task.FromResult<string?>(null)));
        Assert.Equal("Drucker 192.168.0.9 aus", await log.WatchPrintAsync("Bondrucker", Task.FromResult<string?>("Drucker 192.168.0.9 aus")));

        var entries = LogEntries.Read(_root.FullName, "app-*.json");
        Assert.Equal(["App gestartet", "Anmeldung {UserId:l}", "Abmeldung {UserId:l}", "Druckfehler ({Printer:l})"], entries.Select(e => e.Text("@mt")));
        Assert.All(entries, e => Assert.Equal("app", e.Text(LogFields.Source)));
        Assert.All(entries, e => Assert.NotEmpty(e.Text(LogFields.Version)));
        // Kennung statt Rechnername: der kann Personennamen enthalten.
        Assert.All(entries, e => Assert.Matches("^[0-9a-f]{8}$", e.Text(LogFields.Device)));
        Assert.Equal("u-1", entries[1].Text(LogFields.UserId));
        Assert.DoesNotContain(entries, e => e.ToString().Contains("192.168", StringComparison.Ordinal));
        Assert.Empty(Directory.GetFiles(_root.FullName, "errors-app-*"));
    }

    [Fact]
    public void Die_Tagesgrenze_greift_vor_der_Dateizahl()
    {
        foreach (var age in Enumerable.Range(1, 95))
        {
            var day = DateTime.Today.AddDays(-age).ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            File.WriteAllText(Path.Combine(_root.FullName, $"app-{day}.json"), "");
            File.WriteAllText(Path.Combine(_root.FullName, $"errors-app-{day}.json"), "");
        }

        new CrashLog(new AppLogFiles(_root.FullName, TimeProvider.System)).Write("heute", null);

        // Heute und die Tage innerhalb der Grenze; der Tag genau auf der Grenze zählt schon als alt.
        Assert.Equal(30, Directory.GetFiles(_root.FullName, "app-*.json").Length);
        Assert.Equal(90, Directory.GetFiles(_root.FullName, "errors-app-*.json").Length);
    }

    [Fact]
    public void Jede_Installation_hat_eine_eigene_bleibende_Kennung_auch_wenn_das_Speichern_scheitert()
    {
        static string Written(string directory)
        {
            new AppLog(new AppLogFiles(directory, TimeProvider.System)).Started();
            return LogEntries.Read(directory, "app-*.json")[^1].Text(LogFields.Device);
        }

        var first = Path.Combine(_root.FullName, "eins");
        var blocked = Path.Combine(_root.FullName, "gesperrt");
        Directory.CreateDirectory(Path.Combine(blocked, "device-id.txt"));

        var id = Written(first);

        Assert.Equal(id, Written(first));
        Assert.NotEqual(id, Written(Path.Combine(_root.FullName, "zwei")));
        Assert.Matches("^[0-9a-f]{8}$", Written(blocked));
    }

    [Fact]
    public async Task Verbindungsfehler_und_Serverfehler_tragen_die_Kennung_der_Anfrage()
    {
        var log = new CrashLog(new AppLogFiles(_root.FullName, TimeProvider.System));
        var handler = new FailingHandler();
        var api = new ApiClient(new Uri("http://localhost/"), new MemorySessionStore(), handler);
        api.TransportFailed += error => log.Write("Server nicht erreichbar", error);
        api.ServerFailed += log.ServerError;

        handler.Status = HttpStatusCode.ServiceUnavailable;
        _ = await api.GetAsync<object>("api/customers?q=Muster", TestContext.Current.CancellationToken);
        handler.Status = null;
        _ = await api.GetAsync<object>("api/customers?q=Muster", TestContext.Current.CancellationToken);

        var entries = LogEntries.Read(_root.FullName, "errors-app-*.json");
        Assert.Equal(handler.Ids, entries.Select(e => e.Text(LogFields.CorrelationId)));
        Assert.DoesNotContain(entries, e => e.ToString().Contains("Muster", StringComparison.Ordinal));
    }

    private sealed class FailingHandler : HttpMessageHandler
    {
        public List<string> Ids { get; } = [];

        public HttpStatusCode? Status { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Ids.AddRange(request.Headers.GetValues(LogFields.CorrelationIdHeader));
            return Status is { } status
                ? Task.FromResult(new HttpResponseMessage(status))
                : throw new HttpRequestException("keine Verbindung");
        }
    }

    [Fact]
    public void Ein_großes_Protokoll_wechselt_und_behält_drei_alte_Stände()
    {
        var file = Path.Combine(_root.FullName, "datenbank.log");
        var limits = new LogLimits(MaxSupportLogBytes: 4);
        File.WriteAllText(file, "kl");
        LogRotation.RotateIfTooLarge(file, limits);
        Assert.Equal("kl", File.ReadAllText(file));

        foreach (var content in new[] { "eins", "zwei", "drei", "vier" })
        {
            File.WriteAllText(file, content);
            LogRotation.RotateIfTooLarge(file, limits);
        }

        Assert.False(File.Exists(file));
        Assert.Equal(["datenbank.1.log", "datenbank.2.log", "datenbank.3.log"], Directory.GetFiles(_root.FullName).Select(Path.GetFileName).Order());
        Assert.Equal("vier", File.ReadAllText(Path.Combine(_root.FullName, "datenbank.1.log")));
        Assert.Equal("zwei", File.ReadAllText(Path.Combine(_root.FullName, "datenbank.3.log")));
    }
}
