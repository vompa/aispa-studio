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

    /// <summary>Uhr mit wiederkehrenden Zeitgebern, die <see cref="Advance"/> auslöst; ein beendeter Zeitgeber feuert nicht mehr.</summary>
    private sealed class LiveClock(DateTimeOffset now) : TimeProvider
    {
        private readonly List<Timer> _timers = [];
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new Timer(this, callback, state);
            timer.Change(dueTime, period);
            _timers.Add(timer);
            return timer;
        }

        public void Advance(TimeSpan by)
        {
            var until = _now + by;
            while (_timers.Where(t => t.Due <= until).MinBy(t => t.Due) is { } next)
            {
                _now = next.Due!.Value;
                next.Fire();
            }

            _now = until;
        }

        private sealed class Timer(LiveClock clock, TimerCallback callback, object? state) : ITimer
        {
            private TimeSpan _period;

            public DateTimeOffset? Due { get; private set; }

            public void Fire()
            {
                Due = _period > TimeSpan.Zero ? Due + _period : null;
                callback(state);
            }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                Due = dueTime == Timeout.InfiniteTimeSpan ? null : clock.GetUtcNow() + dueTime;
                _period = period;
                return true;
            }

            public void Dispose() => Due = null;

            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }

    /// <summary>Liefert bei jedem Lesen neue Objekte, wie beim Lesen aus Dateien; <see cref="Hold"/> hält ein Lesen offen.</summary>
    private sealed class CountingReader : ILogFileReader
    {
        public List<string> Messages { get; } = ["Start"];

        public int Reads { get; private set; }

        public TaskCompletionSource? Hold { get; set; }

        public async Task<LogReadResult> ReadAsync(LogQuery query, CancellationToken cancellationToken = default)
        {
            Reads++;
            if (Hold is { } hold)
            {
                await hold.Task;
            }

            return new([.. Messages.Select(m => new LogEntry(Now, LogEventLevel.Information, "app", m, null, new Dictionary<string, string> { ["UserId"] = "u-3" }))], []);
        }

        public Task<LogExport> ExportAsync(CancellationToken cancellationToken = default) => Task.FromResult(new LogExport([], []));
    }

    private sealed class Signal : IAppLogSignal
    {
        public event Action? Written;

        public bool HasListener => Written is not null;

        public void Raise() => Written?.Invoke();
    }

    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task Live_liest_alle_fuenf_Sekunden_neu_und_startet_kein_zweites_Lesen_waehrend_eines_laeuft()
    {
        // Ohne Kontext läuft alles auf dem Testthread, der Zeitgeber wirkt sofort.
        SynchronizationContext.SetSynchronizationContext(null);
        var (clock, reader, signal) = (new LiveClock(Now), new CountingReader(), new Signal());
        using var logs = new LogViewModel(reader, clock, signal: signal);
        await logs.RefreshAsync();
        var loading = false;
        logs.PropertyChanged += (_, _) => loading |= logs.IsLoading;

        logs.IsLive = true;
        reader.Messages.Add("neu");
        clock.Advance(Interval);
        Assert.Equal(["Start", "neu"], logs.Rows.Select(r => r.Message));
        Assert.False(loading);

        var hold = reader.Hold = new TaskCompletionSource();
        clock.Advance(Interval);
        clock.Advance(Interval);
        signal.Raise();
        signal.Raise();
        Assert.Equal(3, reader.Reads);

        // Was während des Lesens geschrieben wurde, holt genau ein weiteres Lesen.
        reader.Hold = null;
        hold.SetResult();
        await Until(() => reader.Reads == 4);
    }

    [Fact]
    public async Task Live_zeigt_einen_Eintrag_der_App_sofort()
    {
        var clock = new LiveClock(DateTimeOffset.UtcNow);
        var files = new AppLogFiles(_root.FullName, clock);
        using var logs = new LogViewModel(new LogFileReader(_root.FullName), clock, signal: files);
        await logs.RefreshAsync();
        logs.IsLive = true;

        // Die App schreibt von beliebigen Threads; die Uhr bleibt stehen, der Zeitgeber spielt also nicht mit.
        await Task.Run(() => files.Write(LogEventLevel.Information, null, "Anmeldung"), TestContext.Current.CancellationToken);

        await Until(() => logs.Rows.Any(r => r.Message == "Anmeldung"));
    }

    [Fact]
    public void Live_liest_nicht_mehr_nach_dem_Ausschalten_dem_Verlassen_der_Maske_und_Dispose()
    {
        SynchronizationContext.SetSynchronizationContext(null);
        var (clock, reader, signal) = (new LiveClock(Now), new CountingReader(), new Signal());
        var shell = new ShellViewModel(new StubApi().Client(), TestData.Owner(), null, clock, new ThemeController(new MemorySettingsStore()), "",
            () => Task.CompletedTask, logs: reader, logSignal: signal);
        var logs = shell.Logs!;
        var other = shell.SelectedPage!;
        void ReadsNothing()
        {
            var before = reader.Reads;
            clock.Advance(Interval);
            signal.Raise();
            Assert.Equal(before, reader.Reads);
            Assert.False(signal.HasListener);
        }

        shell.SelectedPage = shell.Pages.Single(p => p.Page == logs);
        logs.IsLive = true;
        clock.Advance(Interval);
        Assert.Equal(2, reader.Reads);
        logs.IsLive = false;
        ReadsNothing();

        logs.IsLive = true;
        shell.SelectedPage = other;
        Assert.False(logs.IsLive);
        ReadsNothing();

        logs.IsLive = true;
        shell.Dispose();
        ReadsNothing();
    }

    [Fact]
    public async Task Live_laesst_die_Liste_bei_unveraenderten_Eintraegen_stehen_und_behaelt_die_Auswahl()
    {
        SynchronizationContext.SetSynchronizationContext(null);
        var (clock, reader) = (new LiveClock(Now), new CountingReader());
        using var logs = new LogViewModel(reader, clock);
        await logs.RefreshAsync();
        logs.Selected = logs.Rows[0];
        // Wie die Liste der Maske: beim Ersetzen der Einträge räumt sie die Auswahl.
        logs.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(LogViewModel.Rows))
            {
                logs.Selected = null;
            }
        };
        logs.IsLive = true;
        var shown = logs.Rows;

        clock.Advance(Interval);
        Assert.Equal(2, reader.Reads);
        Assert.Same(shown, logs.Rows);

        reader.Messages.Insert(0, "neu");
        clock.Advance(Interval);
        Assert.Equal(["neu", "Start"], logs.Rows.Select(r => r.Message));
        Assert.Equal("Start", logs.Selected?.Message);
    }

    [Fact]
    public async Task Live_ruht_bei_einem_Zeitraum_der_vor_heute_endet()
    {
        SynchronizationContext.SetSynchronizationContext(null);
        var (clock, reader, signal) = (new LiveClock(Now), new CountingReader(), new Signal());
        using var logs = new LogViewModel(reader, clock, signal: signal);
        logs.IsLive = true;
        var active = logs.LiveTip;
        logs.SetPeriodCommand.Execute(LogPeriod.Custom);
        logs.CustomFrom = logs.CustomUntil = new DateOnly(2026, 12, 13);
        await logs.RefreshAsync();
        var before = reader.Reads;

        clock.Advance(Interval);
        signal.Raise();
        Assert.Equal(before, reader.Reads);
        Assert.NotEqual(active, logs.LiveTip);

        logs.CustomUntil = new DateOnly(2026, 12, 14);
        before = reader.Reads;
        clock.Advance(Interval);
        Assert.Equal(before + 1, reader.Reads);
        Assert.Equal(active, logs.LiveTip);
    }

    private static async Task Until(Func<bool> done)
    {
        for (var round = 0; round < 500 && !done(); round++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.True(done());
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
