using AispaStudio.Desktop.Services;

namespace AispaStudio.Desktop.Tests;

/// <summary>Globale Ausnahmebehandlung (T-052): Fehler, die niemand abfängt, landen im Protokoll statt spurlos die App zu beenden.</summary>
public sealed class UnhandledExceptionLoggerTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("aispa-crash-");

    public void Dispose() => _root.Delete(recursive: true);

    private string Logs => Path.Combine(_root.FullName, "protokolle");

    private UnhandledExceptionLogger Logger() =>
        new(new CrashLog(new AppLogFiles(Logs, new FixedTime(new DateTimeOffset(2026, 11, 7, 9, 30, 0, TimeSpan.Zero)))));

    private string Errors() => string.Join('\n', LogEntries.Read(Logs, "errors-app-*.json").Select(e => $"{e.Text("@t")} {e.Text("Origin")} {e.Text("@x")}"));

    [Fact]
    public void Ein_Fehler_im_UI_Thread_wird_protokolliert_und_gilt_als_behandelt()
    {
        var handled = Logger().OnUiThread(new InvalidOperationException("Kassa kaputt", new IOException("Platte voll")));

        Assert.True(handled);
        var text = Errors();
        Assert.Contains("2026-11-07T09:30:00", text, StringComparison.Ordinal);
        Assert.Contains("UI-Thread", text, StringComparison.Ordinal);
        Assert.Contains("InvalidOperationException: Kassa kaputt", text, StringComparison.Ordinal);
        Assert.Contains("IOException: Platte voll", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Ein_nicht_abgewarteter_Task_Fehler_wird_protokolliert_und_als_beobachtet_markiert()
    {
        var args = new UnobservedTaskExceptionEventArgs(new AggregateException(new TimeoutException("zu langsam")));

        Logger().OnUnobservedTask(null, args);

        Assert.True(args.Observed);
        Assert.Contains("TimeoutException: zu langsam", Errors(), StringComparison.Ordinal);
    }

    [Fact]
    public void Ein_Fehler_in_einem_anderen_Thread_wird_protokolliert()
    {
        Logger().OnDomain(null, new UnhandledExceptionEventArgs(new ArgumentException("Hintergrund"), isTerminating: true));

        var text = Errors();
        Assert.Contains("Hintergrund-Thread", text, StringComparison.Ordinal);
        Assert.Contains("ArgumentException: Hintergrund", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Ein_Fehler_aus_der_Hauptschleife_wird_protokolliert()
    {
        Logger().OnMain(new NotSupportedException("Start gescheitert"));

        var text = Errors();
        Assert.Contains("Hauptschleife", text, StringComparison.Ordinal);
        Assert.Contains("NotSupportedException: Start gescheitert", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Mehrere_Fehler_stehen_untereinander_im_selben_Protokoll()
    {
        var logger = Logger();

        logger.OnUiThread(new InvalidOperationException("erster"));
        logger.OnUiThread(new InvalidOperationException("zweiter"));

        var text = Errors();
        Assert.Contains("erster", text, StringComparison.Ordinal);
        Assert.Contains("zweiter", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Ein_Fehler_beim_Protokollieren_verdeckt_den_urspruenglichen_nicht()
    {
        // Der Protokollordner ist eine vorhandene Datei: Schreiben scheitert.
        var file = Path.Combine(_root.FullName, "belegt");
        File.WriteAllText(file, "");
        var logger = new UnhandledExceptionLogger(new CrashLog(new AppLogFiles(file, TimeProvider.System)));

        var handled = logger.OnUiThread(new InvalidOperationException("egal"));

        Assert.True(handled);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
