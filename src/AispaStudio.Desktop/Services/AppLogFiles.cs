using System.Security.Cryptography;
using AispaStudio.Contracts;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace AispaStudio.Desktop.Services;

/// <summary>Grenzen der Protokolle auf diesem PC, dieselben wie bei der API (<c>Logs</c> in <c>appsettings.json</c>).</summary>
/// <param name="MaxFileBytes">Höchstgröße je Datei mit allen Einträgen.</param>
/// <param name="MaxErrorFileBytes">Höchstgröße je Fehlerdatei.</param>
/// <param name="MaxSupportLogBytes">Ab dieser Größe wechseln <c>datenbank.log</c>, <c>sicherung.log</c> und <c>vor-update.log</c>.</param>
/// <param name="RetainedSupportLogs">Alte Stände von <c>datenbank.log</c>, <c>sicherung.log</c> und <c>vor-update.log</c>.</param>
public sealed record LogLimits(long MaxFileBytes = 5 * 1024 * 1024, int RetainedDays = 30, int RetainedFiles = 40,
    long MaxErrorFileBytes = 2 * 1024 * 1024, int RetainedErrorDays = 90, int RetainedErrorFiles = 100,
    long MaxSupportLogBytes = 10 * 1024 * 1024, int RetainedSupportLogs = 3);

/// <summary>Meldet, dass die App einen Eintrag in ihre Protokolldateien geschrieben hat (Live-Anzeige der Maske „Protokolle“).</summary>
public interface IAppLogSignal
{
    /// <summary>Nach jedem geschriebenen Eintrag, auf dem Thread, der geschrieben hat.</summary>
    event Action? Written;
}

/// <summary>
/// JSON-Protokolldateien der App: <c>app-&lt;Datum&gt;.json</c> mit allen Einträgen ab Information und <c>errors-app-&lt;Datum&gt;.json</c>
/// nur mit Fehlern, täglich neu und ab der Höchstgröße. Die Dateien sind nur während eines Eintrags offen: die App schreibt selten,
/// und so hält nichts das Beenden oder ein Update auf.
/// </summary>
public sealed class AppLogFiles(string directory, TimeProvider time, LogLimits? limits = null) : IAppLogSignal
{
    public const string AppSource = "app";

    private const string DeviceIdFile = "device-id.txt";
    private const int DeviceIdBytes = 4;

    private readonly LogLimits _limits = limits ?? new();
    private readonly Lock _writing = new();
    private string? _deviceId;

    public static AppLogFiles Default { get; } = new(LocalServerPaths.Default.Logs, TimeProvider.System);

    public event Action? Written;

    /// <summary>Wirft nie: ein Fehler beim Protokollieren darf den Vorgang, um den es geht, nicht stören.</summary>
    public void Write(LogEventLevel level, Exception? error, string messageTemplate, params object[] values)
    {
        try
        {
            var written = false;
            lock (_writing)
            {
                using var logger = new LoggerConfiguration()
                    .Enrich.WithProperty(LogFields.Source, AppSource)
                    .Enrich.WithProperty(LogFields.Version, LocalServer.CurrentAppVersion)
                    .Enrich.WithProperty(LogFields.Device, _deviceId ??= ReadOrCreateDeviceId())
                    .WriteTo.File(new CompactJsonFormatter(), Path.Combine(directory, "app-.json"),
                        fileSizeLimitBytes: _limits.MaxFileBytes, rollingInterval: RollingInterval.Day, rollOnFileSizeLimit: true,
                        retainedFileCountLimit: _limits.RetainedFiles, retainedFileTimeLimit: TimeSpan.FromDays(_limits.RetainedDays))
                    .WriteTo.File(new CompactJsonFormatter(), Path.Combine(directory, "errors-app-.json"), LogEventLevel.Error,
                        fileSizeLimitBytes: _limits.MaxErrorFileBytes, rollingInterval: RollingInterval.Day, rollOnFileSizeLimit: true,
                        retainedFileCountLimit: _limits.RetainedErrorFiles, retainedFileTimeLimit: TimeSpan.FromDays(_limits.RetainedErrorDays))
                    .CreateLogger();
                if (logger.BindMessageTemplate(messageTemplate, values, out var template, out var properties))
                {
                    logger.Write(new LogEvent(time.GetUtcNow(), level, error, template, properties));
                    written = true;
                }
            }

            // Erst hier: die Datei ist geschlossen, und wer liest, hält das nächste Schreiben nicht auf.
            if (written)
            {
                Written?.Invoke();
            }
        }
        catch (Exception)
        {
            // Bewusst alles: Serilog meldet Fehler der Senke nicht, und auch beim Aufbau zählt der eigentliche Vorgang mehr.
        }
    }

    /// <summary>
    /// Zufällige Kennung dieser Installation statt des Rechnernamens, der Personennamen enthalten kann; aus dem Namen abgeleitet
    /// wäre er durch Ausprobieren wiederzufinden. Lässt sie sich nicht speichern, gilt sie nur bis zum Beenden.
    /// </summary>
    private string ReadOrCreateDeviceId()
    {
        var file = Path.Combine(directory, DeviceIdFile);
        try
        {
            if (File.Exists(file) && File.ReadAllText(file).Trim() is { Length: 2 * DeviceIdBytes } saved && saved.All(char.IsAsciiHexDigitLower))
            {
                return saved;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Nicht lesbar: neu erzeugen.
        }

        var created = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(DeviceIdBytes));
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(file, created);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Nicht beschreibbar: der Eintrag zählt mehr als die bleibende Kennung.
        }

        return created;
    }
}
