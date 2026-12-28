using Serilog.Events;

namespace AispaStudio.Desktop.Services;

/// <summary>Liest die JSON-Protokolldateien von App und API auf diesem PC.</summary>
public interface ILogFileReader
{
    /// <summary>Die neuesten passenden Einträge, der jüngste zuerst. Wirft nur beim Abbruch.</summary>
    Task<LogReadResult> ReadAsync(LogQuery query, CancellationToken cancellationToken = default);

    /// <summary>Packt die JSON-Protokolldateien von App und API als ZIP, auch die, in die gerade geschrieben wird. Wirft nur beim Abbruch.</summary>
    Task<LogExport> ExportAsync(CancellationToken cancellationToken = default);
}

/// <summary>Filter, die alle zugleich gelten; nicht gesetzte schränken nicht ein.</summary>
/// <param name="Source">"app" oder "api".</param>
/// <param name="Text">Teil von Meldung, Fehler oder einem Feldwert, ohne Groß- und Kleinschreibung.</param>
/// <param name="FieldName">Zusammen mit <paramref name="FieldValue"/>: nur Einträge, deren Feld genau diesen Wert hat.</param>
public sealed record LogQuery(DateTimeOffset? From = null, DateTimeOffset? To = null, LogEventLevel MinimumLevel = LogEventLevel.Verbose,
    string? Source = null, string? Text = null, string? FieldName = null, string? FieldValue = null, int Limit = LogQuery.MaxEntries)
{
    public const int MaxEntries = 2000;
}

/// <param name="Time">Zeitpunkt in UTC, so wie er in der Datei steht.</param>
/// <param name="Message">Vorlage mit eingesetzten Werten.</param>
/// <param name="Error">Ganzer Fehlertext mit Stapel.</param>
/// <param name="Fields">Alle Felder; Objekte und Listen als JSON-Text.</param>
public sealed record LogEntry(DateTimeOffset Time, LogEventLevel Level, string Source, string Message, string? Error,
    IReadOnlyDictionary<string, string> Fields);

/// <param name="Unreadable">Namen der Dateien (oder des Ordners), die nicht gelesen werden konnten; die übrigen Einträge stehen trotzdem da.</param>
public sealed record LogReadResult(IReadOnlyList<LogEntry> Entries, IReadOnlyList<string> Unreadable);

/// <param name="Zip">Inhalt der ZIP-Datei.</param>
/// <param name="Unreadable">Namen der Dateien (oder des Ordners), die fehlen, weil sie nicht gelesen werden konnten.</param>
public sealed record LogExport(byte[] Zip, IReadOnlyList<string> Unreadable);
