using System.Net;
using System.Text.Json;
using AispaStudio.Api.System;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Configuration;

namespace AispaStudio.Api.Tests;

/// <summary>JSON-Protokolldateien der API (<see cref="FileLogging"/>): nur mit <c>Logs:Directory</c>, begrenzt und mit den Filtern aus <c>Logging:LogLevel</c>.</summary>
public sealed class FileLoggingTests(ApiFixture fixture) : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"aispa-logs-{Guid.NewGuid():N}");

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, recursive: true);
            }
        }
        catch (IOException)
        {
            // Der Host aus der WebApplicationFactory schließt seine Datei erst nach Program; der Ordner liegt im Temp-Verzeichnis.
        }
    }

    [Fact]
    public async Task Die_API_schreibt_Dateien_nur_mit_Ordner_und_Fehler_zusaetzlich_in_eine_eigene()
    {
        using (var without = Services([], logging => { }))
        {
            Assert.Empty(without.GetServices<ILoggerProvider>());
        }

        await using (var factory = fixture.Factory.WithWebHostBuilder(b => b.UseSetting("Logs:Directory", _directory)))
        {
            var log = factory.Services.GetRequiredService<ILogger<FileLoggingTests>>();
            log.LogWarning("nur im Protokoll");
            log.LogError("auch in der Fehlerdatei");
        }

        var all = Lines("api-*.json");
        var errors = Lines("errors-api-*.json");
        var warning = Assert.Single(all, l => l.GetProperty("@mt").GetString() == "nur im Protokoll");
        Assert.Equal("api", warning.GetProperty(LogFields.Source).GetString());
        Assert.False(string.IsNullOrEmpty(warning.GetProperty(LogFields.Version).GetString()));
        Assert.Contains(errors, l => l.GetProperty("@mt").GetString() == "auch in der Fehlerdatei");
        Assert.DoesNotContain(errors, l => l.GetProperty("@mt").GetString() == "nur im Protokoll");
    }

    [Fact]
    public void Dateien_wechseln_ab_der_Groesse_und_bleiben_in_der_Anzahl_begrenzt()
    {
        var settings = new Dictionary<string, string?>
        {
            ["Logs:Directory"] = _directory,
            ["Logs:MaxFileBytes"] = "500",
            ["Logs:MaxErrorFileBytes"] = "500",
            ["Logs:RetainedFiles"] = "3",
            ["Logs:RetainedErrorFiles"] = "2",
        };
        using (var services = Services(settings, logging => { }))
        {
            var log = services.GetRequiredService<ILogger<FileLoggingTests>>();
            for (var i = 0; i < 40; i++)
            {
                log.LogError("Eintrag {Number} mit etwas Text, damit die Datei schnell voll ist", i);
            }
        }

        Assert.Equal(3, Directory.GetFiles(_directory, "api-*.json").Length);
        Assert.Equal(2, Directory.GetFiles(_directory, "errors-api-*.json").Length);
    }

    [Fact]
    public void Die_Filter_aus_Logging_LogLevel_gelten_auch_fuer_die_Datei()
    {
        var settings = new Dictionary<string, string?>
        {
            ["Logs:Directory"] = _directory,
            ["Logging:LogLevel:Default"] = "Information",
            ["Logging:LogLevel:Leise"] = "Warning",
            ["Logging:LogLevel:Laut"] = "Debug",
        };
        using (var services = Services(settings, logging => { }))
        {
            var factory = services.GetRequiredService<ILoggerFactory>();
            factory.CreateLogger("Leise").LogInformation("unterdrueckt");
            factory.CreateLogger("Laut").LogDebug("ausfuehrlich");
        }

        Assert.Equal(["ausfuehrlich"], Lines("api-*.json").Select(l => l.GetProperty("@mt").GetString()));
    }

    [Fact]
    public void Andere_Logger_bekommen_weiter_Eintraege()
    {
        var other = new RecordingProvider();
        using (var services = Services(new Dictionary<string, string?> { ["Logs:Directory"] = _directory }, logging => logging.AddProvider(other)))
        {
            services.GetRequiredService<ILogger<FileLoggingTests>>().LogWarning("an alle");
        }

        Assert.Equal(["an alle"], other.Messages);
        Assert.Single(Lines("api-*.json"));
    }

    [Fact]
    public async Task Jede_Anfrage_steht_mit_Kennung_Spa_und_Person_in_der_Datei()
    {
        var ct = TestContext.Current.CancellationToken;
        var cookie = await TestUsers.RegisterAsync(fixture, ct);
        Guid tenant;

        await using (var factory = RequestLoggingFactory())
        {
            using var team = Client(factory, "app-1", cookie);
            tenant = (await team.GetFromJsonAsync<CurrentUser>("/api/v1/auth/me", TestSpa.Json, ct))!.Access!.TenantId;
            using var anonymous = Client(factory, "app-2");
            await anonymous.GetAsync("/api/v1/auth/me", ct);
        }

        var entry = RequestEntry("app-1");
        Assert.Equal("Debug", entry.GetProperty("@l").GetString());
        Assert.Equal("GET", entry.GetProperty("Method").GetString());
        Assert.Equal("/api/auth/me", entry.GetProperty("Route").GetString());
        Assert.Equal(200, entry.GetProperty("Status").GetInt32());
        Assert.True(entry.GetProperty("DurationMs").GetDouble() >= 0);
        Assert.Equal(tenant, entry.GetProperty(LogFields.TenantId).GetGuid());
        Assert.False(string.IsNullOrEmpty(entry.GetProperty(LogFields.UserId).GetString()));

        var unknown = RequestEntry("app-2");
        Assert.False(unknown.TryGetProperty(LogFields.TenantId, out _));
        Assert.False(unknown.TryGetProperty(LogFields.UserId, out _));
    }

    [Fact]
    public async Task Suchbegriff_im_Query_und_Token_im_Pfad_stehen_in_keiner_Datei()
    {
        var ct = TestContext.Current.CancellationToken;
        var cookie = await TestUsers.RegisterAsync(fixture, ct);
        const string Name = "Geheimnamehuber";
        const string Token = "GeheimesTokenImPfad";

        await using (var factory = RequestLoggingFactory())
        {
            using var search = Client(factory, "suche", cookie);
            Assert.Equal(HttpStatusCode.OK, (await search.GetAsync($"/api/v1/customers?search={Name}", ct)).StatusCode);
            using var link = Client(factory, "link");
            Assert.Equal(HttpStatusCode.NotFound, (await link.GetAsync($"/api/online/anamnesis/{Token}", ct)).StatusCode);
        }

        Assert.Equal("/api/customers/", RequestEntry("suche").GetProperty("Route").GetString());
        Assert.Equal("/api/online/anamnesis/{token}", RequestEntry("link").GetProperty("Route").GetString());
        var everything = string.Join('\n', Directory.GetFiles(_directory, "*.json").SelectMany(ReadWhileOpen));
        Assert.DoesNotContain(Name, everything);
        Assert.DoesNotContain(Token, everything);
    }

    [Theory]
    [InlineData("0f8c-Ab:1_2.3", "0f8c-Ab:1_2.3")]
    [InlineData("a b\r\n{c}=ü/d?e", "abcde")]
    [InlineData("0123456789012345678901234567890123456789012345678901234567890123456789", "0123456789012345678901234567890123456789012345678901234567890123")]
    [InlineData("?!", "ersatz")]
    [InlineData(null, "ersatz")]
    public void Eine_fremde_oder_ueberlange_Kennung_wird_bereinigt(string? header, string expected) =>
        Assert.Equal(expected, RequestLog.CorrelationIdFrom(header, "ersatz"));

    private WebApplicationFactory<Program> RequestLoggingFactory() => fixture.Factory.WithWebHostBuilder(b =>
    {
        b.UseSetting("Logs:Directory", _directory);
        // Wie im Betrieb; die Fixture stellt auf Warning, dann käme kein Anfrage-Eintrag an.
        b.UseSetting("Logging:LogLevel:Default", "Information");
        b.UseSetting($"Logging:LogLevel:{typeof(RequestLog).FullName}", "Debug");
    });

    private static HttpClient Client(WebApplicationFactory<Program> factory, string correlationId, string? cookie = null)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add(LogFields.CorrelationIdHeader, correlationId);
        if (cookie is not null)
        {
            client.DefaultRequestHeaders.Add("Cookie", cookie);
        }

        return client;
    }

    private JsonElement RequestEntry(string correlationId) =>
        Assert.Single(Lines("api-*.json"), l => l.TryGetProperty("Route", out _) && l.GetProperty(LogFields.CorrelationId).GetString() == correlationId);

    private static ServiceProvider Services(Dictionary<string, string?> settings, Action<ILoggingBuilder> more)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        return new ServiceCollection().AddLogging(logging =>
        {
            logging.AddConfiguration(configuration.GetSection("Logging"));
            more(logging);
            logging.AddFileLogging(configuration);
        }).BuildServiceProvider();
    }

    private List<JsonElement> Lines(string pattern) =>
        [.. Directory.GetFiles(_directory, pattern).Order(StringComparer.Ordinal).SelectMany(ReadWhileOpen)
            .Select(l => JsonSerializer.Deserialize<JsonElement>(l))];

    private static IEnumerable<string> ReadWhileOpen(string file)
    {
        using var reader = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
        while (reader.ReadLine() is { } line)
        {
            yield return line;
        }
    }

    private sealed class RecordingProvider : ILoggerProvider, ILogger
    {
        public List<string> Messages { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception));

        public void Dispose()
        {
        }
    }
}
