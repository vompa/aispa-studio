using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using Serilog.Events;

namespace AispaStudio.Desktop.Tests;

/// <summary>Lesen der Protokolldateien für die Protokoll-Maske.</summary>
public sealed class LogFileReaderTests : IDisposable
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("aispa-logread-");

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public async Task Einträge_der_App_kommen_mit_fertiger_Meldung_und_Feldern_neueste_zuerst()
    {
        var files = new AppLogFiles(_root.FullName, TimeProvider.System);
        files.Write(LogEventLevel.Information, null, "Anmeldung {UserId:l} an {Place} ({Count})", "u-1", "Kassa {1}", 2);
        new CrashLog(files).Write("Kassa", new InvalidOperationException("Drucker weg"));

        var result = await Read(new LogQuery());

        Assert.Empty(result.Unreadable);
        Assert.Equal(["Kassa", "Anmeldung u-1 an Kassa {1} (2)"], result.Entries.Select(e => e.Message));
        var (failure, login) = (result.Entries[0], result.Entries[1]);
        Assert.Equal((LogEventLevel.Error, LogEventLevel.Information), (failure.Level, login.Level));
        Assert.Contains("Drucker weg", failure.Error);
        Assert.Null(login.Error);
        Assert.Equal("app", login.Source);
        Assert.Equal("u-1", login.Fields[LogFields.UserId]);
        Assert.Equal("2", login.Fields["Count"]);
        Assert.DoesNotContain(login.Fields.Keys, key => key.StartsWith('@'));
    }

    [Fact]
    public async Task Zeitraum_Stufe_Quelle_Suchtext_und_Feldwert_schränken_ein()
    {
        Append("app-20261214.json", Line(Noon, "Start"), Line(Noon.AddMinutes(1), "Druckfehler", "Warning", ("Printer", "Bondrucker")));
        Append("api-20261214.json", Line(Noon.AddMinutes(2), "Anfrage", null, ("UserId", "u-7")),
            Line(Noon.AddMinutes(3), "Absturz", "Error", ("UserId", "u-70")));

        async Task<IEnumerable<string>> Messages(LogQuery query) => (await Read(query)).Entries.Select(e => e.Message);

        Assert.Equal(["Anfrage", "Druckfehler"], await Messages(new(From: Noon.AddMinutes(1), To: Noon.AddMinutes(2))));
        Assert.Equal(["Absturz", "Druckfehler"], await Messages(new(MinimumLevel: LogEventLevel.Warning)));
        Assert.Equal(["Druckfehler", "Start"], await Messages(new(Source: "app")));
        Assert.Equal(["Druckfehler"], await Messages(new(Text: "BONDRUCK")));
        Assert.Equal(["Anfrage"], await Messages(new(FieldName: "UserId", FieldValue: "u-7")));
    }

    [Fact]
    public async Task Fehler_stehen_einmal_da_auch_wenn_nur_die_Fehlerdatei_sie_noch_hat()
    {
        new CrashLog(new AppLogFiles(_root.FullName, TimeProvider.System)).Write("heute", null);
        Append("errors-api-20261001.json", Line(Noon.AddMonths(-2), "alt", "Error"));

        var errors = await Read(new LogQuery(MinimumLevel: LogEventLevel.Error));
        var all = await Read(new LogQuery());

        Assert.Equal(["heute", "alt"], errors.Entries.Select(e => e.Message));
        Assert.Equal(["app", "api"], errors.Entries.Select(e => e.Source));
        Assert.Equal(["heute"], all.Entries.Select(e => e.Message));
    }

    [Fact]
    public async Task Kaputte_Zeilen_fehlender_Ordner_und_eine_offene_Datei_stören_nicht()
    {
        var missing = await new LogFileReader(Path.Combine(_root.FullName, "fehlt")).ReadAsync(new(), TestContext.Current.CancellationToken);
        Assert.Empty(missing.Entries);
        Assert.Empty(missing.Unreadable);

        var file = Path.Combine(_root.FullName, "api-20261214.json");
        using var writer = new StreamWriter(new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.Read));
        writer.Write(string.Join('\n', Line(Noon, "eins"), "kein JSON", "[1]", "{\"@t\":5}", Line(Noon.AddSeconds(1), "zwei"), "{\"@t\":\"2026-12-"));
        writer.Flush();

        var result = await Read(new LogQuery());

        Assert.Empty(result.Unreadable);
        Assert.Equal(["zwei", "eins"], result.Entries.Select(e => e.Message));
    }

    [Fact]
    public async Task Die_Grenze_gilt_über_beide_Quellen_nach_Zeit_und_ältere_Dateien_bleiben_zu()
    {
        Append("app-20261213.json", Line(Noon.AddDays(-1), "gestern"));
        Append("app-20261214.json", Line(Noon, "a1"), Line(Noon.AddHours(2), "a3"));
        Append("app-20261214_001.json", Line(Noon.AddHours(4), "a5"));
        Append("api-20261214.json", Line(Noon.AddHours(1), "b2"), Line(Noon.AddHours(3), "b4"));
        // Gesperrt: gemeldet wird die Datei nur, wenn jemand sie zu öffnen versucht.
        using var locked = new FileStream(Path.Combine(_root.FullName, "app-20261213.json"), FileMode.Open, FileAccess.Read, FileShare.None);

        var newest = await Read(new LogQuery(Limit: 3));
        var all = await Read(new LogQuery());

        Assert.Equal(["a5", "b4", "a3"], newest.Entries.Select(e => e.Message));
        Assert.Empty(newest.Unreadable);
        Assert.Equal(["a5", "b4", "a3", "b2", "a1"], all.Entries.Select(e => e.Message));
        Assert.Equal(["app-20261213.json"], all.Unreadable);
    }

    private Task<LogReadResult> Read(LogQuery query) => new LogFileReader(_root.FullName).ReadAsync(query, TestContext.Current.CancellationToken);

    private void Append(string name, params string[] lines) => File.AppendAllLines(Path.Combine(_root.FullName, name), lines);

    private static string Line(DateTimeOffset time, string message, string? level = null, params (string Name, string Value)[] fields)
    {
        var entry = new Dictionary<string, string> { ["@t"] = time.UtcDateTime.ToString("O"), ["@mt"] = message };
        if (level is not null)
        {
            entry["@l"] = level;
        }

        foreach (var (name, value) in fields)
        {
            entry[name] = value;
        }

        return JsonSerializer.Serialize(entry);
    }
}
