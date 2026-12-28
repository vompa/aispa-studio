using AispaStudio.Contracts;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Extensions.Logging;
using Serilog.Formatting.Compact;

namespace AispaStudio.Api.System;

/// <summary>Values of the section <c>Logs</c>. Without <see cref="Directory"/> the API writes no files.</summary>
internal sealed class FileLogOptions
{
    public const string Section = "Logs";

    public string? Directory { get; set; }

    public long MaxFileBytes { get; set; } = 5 * 1024 * 1024;

    public long MaxErrorFileBytes { get; set; } = 2 * 1024 * 1024;

    public int RetainedDays { get; set; } = 30;

    public int RetainedFiles { get; set; } = 40;

    public int RetainedErrorDays { get; set; } = 90;

    public int RetainedErrorFiles { get; set; } = 100;
}

/// <summary>
/// JSON-Protokolldateien zusätzlich zur Microsoft-Protokollierung: <c>api-&lt;Datum&gt;.json</c> und eine eigene Datei nur für Fehler
/// (<c>errors-api-&lt;Datum&gt;.json</c>, damit das Muster <c>api-*.json</c> sie nicht mitliest), täglich neu und ab der Höchstgröße.
/// </summary>
internal static class FileLogging
{
    private const string ApiSource = "api";

    public static ILoggingBuilder AddFileLogging(this ILoggingBuilder logging, IConfiguration configuration)
    {
        var options = configuration.GetSection(FileLogOptions.Section).Get<FileLogOptions>() ?? new FileLogOptions();
        if (string.IsNullOrWhiteSpace(options.Directory))
        {
            return logging;
        }

        // Verbose: welche Einträge ankommen, entscheidet allein Logging:LogLevel.
        var logger = new LoggerConfiguration()
            .MinimumLevel.Verbose()
            .Enrich.WithProperty(LogFields.Source, ApiSource)
            .Enrich.WithProperty(LogFields.Version, SystemEndpoints.AppVersion)
            .Enrich.With<WithoutRequestPath>()
            .WriteToDailyFile(options, "api-.json", options.MaxFileBytes, options.RetainedDays, options.RetainedFiles)
            .WriteToDailyFile(options, "errors-api-.json", options.MaxErrorFileBytes, options.RetainedErrorDays, options.RetainedErrorFiles,
                LogEventLevel.Error)
            .CreateLogger();

        // Nicht AddSerilog: das setzt für seinen Provider einen Filter auf Trace, der Logging:LogLevel für die Datei aushebelt.
        logging.Services.AddSingleton<ILoggerProvider>(_ => new SerilogLoggerProvider(logger, dispose: true));
        return logging;
    }

    /// <summary>ASP.NET Core hängt an jeden Eintrag einer Anfrage den rohen Pfad; öffentliche Links tragen dort ihr Token.</summary>
    private sealed class WithoutRequestPath : ILogEventEnricher
    {
        public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory) => logEvent.RemovePropertyIfPresent("RequestPath");
    }

    private static LoggerConfiguration WriteToDailyFile(this LoggerConfiguration logger, FileLogOptions options, string name,
        long maxFileBytes, int retainedDays, int retainedFiles, LogEventLevel minimumLevel = LevelAlias.Minimum) =>
        logger.WriteTo.File(new CompactJsonFormatter(), Path.Combine(options.Directory!, name), minimumLevel,
            fileSizeLimitBytes: maxFileBytes, rollingInterval: RollingInterval.Day, rollOnFileSizeLimit: true,
            retainedFileCountLimit: retainedFiles, retainedFileTimeLimit: TimeSpan.FromDays(retainedDays));
}
