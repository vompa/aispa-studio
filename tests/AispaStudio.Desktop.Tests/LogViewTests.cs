using System.IO.Compression;
using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using Serilog.Events;

namespace AispaStudio.Desktop.Tests;

/// <summary>Maske „Protokolle“: Filter, Zustände, Export und der Eintrag in der Navigation.</summary>
public sealed class LogViewTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 14, 0, 0, TimeSpan.Zero);

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("aispa-logview-");

    public void Dispose() => _root.Delete(recursive: true);

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
    }

    private sealed class FixedReader(LogReadResult result) : ILogFileReader
    {
        public Task<LogReadResult> ReadAsync(LogQuery query, CancellationToken cancellationToken = default) => Task.FromResult(result);

        public Task<LogExport> ExportAsync(CancellationToken cancellationToken = default) => Task.FromResult(new LogExport([], []));
    }

    [Fact]
    public async Task Filter_schraenken_die_Liste_ein_und_der_Export_packt_auch_eine_offene_Datei()
    {
        Append("app-20261214.json", Line(Now.AddMinutes(-90), "Start"), Line(Now.AddMinutes(-30), "Druckfehler", "Warning", ("CorrelationId", "c-1")));
        Append("api-20261214.json", Line(Now.AddMinutes(-20), "Anfrage", null, ("CorrelationId", "c-1")), Line(Now.AddMinutes(-10), "Absturz", "Error"),
            Line(Now.AddDays(-2), "vorgestern"));
        var files = new FakeFileSaver();
        var logs = new LogViewModel(new LogFileReader(_root.FullName), new FixedTime(), files: files);

        await logs.RefreshAsync();
        Assert.Equal(["Absturz", "Anfrage", "Druckfehler", "Start"], logs.Rows.Select(r => r.Message));
        Assert.Equal("4 Einträge", logs.CountText);
        Assert.Equal(["14:50:00", "Fehler", "Server"], [logs.Rows[0].Time[7..], logs.Rows[0].LevelText, logs.Rows[0].SourceText]);

        logs.Level = logs.Levels.Single(l => l.Value == LogEventLevel.Warning);
        await logs.RefreshAsync();
        Assert.Equal(["Absturz", "Druckfehler"], logs.Rows.Select(r => r.Message));
        Assert.Equal("2 Einträge", logs.CountText);

        logs.Level = logs.Levels[0];
        logs.Selected = logs.Rows.Single(r => r.Message == "Druckfehler");
        logs.PanelFields.Single(f => f.Name == "CorrelationId").OnlyThisCommand.Execute(null);
        await logs.RefreshAsync();
        Assert.Equal(["Anfrage", "Druckfehler"], logs.Rows.Select(r => r.Message));
        Assert.True(logs.HasFieldFilter);
        Assert.Equal("Druckfehler", logs.Selected?.Message);

        logs.Period = LogPeriod.Week;
        logs.ClearFieldFilterCommand.Execute(null);
        logs.Source = logs.Sources.Single(s => s.Value == "api");
        await logs.RefreshAsync();
        Assert.Equal(["Absturz", "Anfrage", "vorgestern"], logs.Rows.Select(r => r.Message));

        logs.SetPeriodCommand.Execute(LogPeriod.Custom);
        logs.CustomFrom = logs.CustomUntil = new DateOnly(2026, 12, 12);
        await logs.RefreshAsync();
        Assert.Equal(["vorgestern"], logs.Rows.Select(r => r.Message));

        using (new FileStream(Path.Combine(_root.FullName, "api-20261214.json"), FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
        {
            await logs.ExportCommand.ExecuteAsync(null);
        }

        var (name, content) = Assert.Single(files.Saved);
        Assert.Equal("aispa-protokolle-2026-12-14.zip", name);
        using var zip = new ZipArchive(new MemoryStream(content));
        Assert.Equal(["api-20261214.json", "app-20261214.json"], zip.Entries.Select(e => e.Name).Order());
    }

    [Fact]
    public async Task Ohne_Eintraege_steht_der_Leerzustand_statt_der_Liste()
    {
        var logs = new LogViewModel(new LogFileReader(Path.Combine(_root.FullName, "protokolle")), new FixedTime());
        Assert.False(logs.ShowEmpty);

        await logs.RefreshAsync();

        Assert.True(logs.ShowEmpty);
        Assert.False(logs.ShowList);
        Assert.False(logs.HasError);
        Assert.Equal("Im Zeitraum gibt es keine Einträge.", logs.EmptyText);
    }

    [Fact]
    public async Task Nicht_lesbare_Dateien_stehen_als_Warnung_ueber_den_uebrigen_und_ohne_Eintraege_als_Fehler()
    {
        LogEntry entry = new(Now, LogEventLevel.Information, "app", "Start", null, new Dictionary<string, string>());
        var partly = new LogViewModel(new FixedReader(new([entry], ["app-20261213.json"])), new FixedTime());
        var nothing = new LogViewModel(new FixedReader(new([], ["protokolle"])), new FixedTime());

        await partly.RefreshAsync();
        await nothing.RefreshAsync();

        Assert.True(partly.HasUnreadable);
        Assert.Contains("app-20261213.json", partly.UnreadableText, StringComparison.Ordinal);
        Assert.True(partly.ShowList);
        Assert.False(partly.HasError);
        Assert.True(nothing.HasError);
        Assert.Contains("protokolle", nothing.Error, StringComparison.Ordinal);
        Assert.False(nothing.HasUnreadable);
        Assert.False(nothing.ShowEmpty);
        Assert.False(nothing.ShowList);
    }

    [Fact]
    public void Den_Eintrag_Protokolle_gibt_es_nur_mit_dem_Recht_den_Betrieb_zu_verwalten_auch_im_Server_Betrieb()
    {
        ShellViewModel Shell(CurrentUser user) => new(new StubApi().Client(), user, null, TimeProvider.System, new ThemeController(new MemorySettingsStore()), "",
            () => Task.CompletedTask, logs: new LogFileReader(_root.FullName));
        var owner = Shell(TestData.Owner());
        var manager = Shell(TestData.Reception() with { Rights = [.. Enum.GetValues<AccessRight>().Where(r => r != AccessRight.ManageOrganization)] });

        var page = Assert.Single(owner.Pages, p => p.Title == "Protokolle");
        Assert.Same(owner.Logs, page.Page);
        Assert.Null(manager.Logs);
        Assert.DoesNotContain(manager.Pages, p => p.Title == "Protokolle");
        owner.Dispose();
        manager.Dispose();
    }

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
