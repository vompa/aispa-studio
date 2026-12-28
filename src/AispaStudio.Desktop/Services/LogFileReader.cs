using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Serilog.Events;
using Serilog.Parsing;

namespace AispaStudio.Desktop.Services;

/// <summary>
/// Liest <c>app-*.json</c> und <c>api-*.json</c> (CompactJsonFormatter) Datei für Datei, neueste zuerst, und behält nur so viele
/// Treffer, wie verlangt sind. Ab Mindeststufe Error kommen die länger aufbewahrten <c>errors-…</c>-Dateien dazu.
/// </summary>
public sealed class LogFileReader(string directory) : ILogFileReader
{
    private static readonly string[] Sources = [AppLogFiles.AppSource, "api"];

    public Task<LogReadResult> ReadAsync(LogQuery query, CancellationToken cancellationToken = default) =>
        Task.Run(() => new Reading(directory, query, cancellationToken).Run(), cancellationToken);

    /// <summary>
    /// Nur die JSON-Dateien von App und API (samt Fehlerdateien), weil nur sie frei von Personendaten geschrieben werden; alte Fließtext-Logs
    /// und die Logs von Datenbank und Sicherung bleiben draußen.
    /// </summary>
    public Task<LogExport> ExportAsync(CancellationToken cancellationToken = default) =>
        Task.Run(() => Export(cancellationToken), cancellationToken);

    private LogExport Export(CancellationToken cancellationToken)
    {
        List<string> unreadable = [];
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var file in ExportFiles(unreadable))
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    using var source = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    using var target = zip.CreateEntry(Path.GetFileName(file), CompressionLevel.Optimal).Open();
                    source.CopyTo(target);
                }
                catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
                {
                    // Inzwischen als zu alt gelöscht.
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    unreadable.Add(Path.GetFileName(file));
                }
            }
        }

        return new LogExport(buffer.ToArray(), unreadable);
    }

    private IEnumerable<string> ExportFiles(List<string> unreadable)
    {
        try
        {
            return Directory.Exists(directory)
                ? [.. Sources.SelectMany(s => new[] { s, $"errors-{s}" }).SelectMany(prefix => Directory.GetFiles(directory, $"{prefix}-*.json")).Order(StringComparer.Ordinal)]
                : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            unreadable.Add(Path.GetFileName(directory));
            return [];
        }
    }

    /// <summary>Dateien mit demselben Namensanfang, die neueste zuerst.</summary>
    private sealed class FileSeries(string source, Queue<string> files)
    {
        /// <summary>Der Schreiber darf gleichzeitige Einträge leicht vertauschen, auch über den Dateiwechsel hinweg.</summary>
        private static readonly TimeSpan Disorder = TimeSpan.FromMinutes(1);

        public string Source => source;

        public Queue<string> Files => files;

        /// <summary>Die noch nicht gelesenen Dateien enthalten nichts Neueres als diesen Zeitpunkt.</summary>
        public DateTimeOffset Newest { get; private set; } = DateTimeOffset.MaxValue;

        public void Seen(DateTimeOffset time)
        {
            if (Newest == DateTimeOffset.MaxValue || time + Disorder < Newest)
            {
                Newest = time + Disorder;
            }
        }
    }

    private sealed class Reading(string directory, LogQuery query, CancellationToken cancellationToken)
    {
        private readonly int _limit = Math.Clamp(query.Limit, 1, LogQuery.MaxEntries);

        /// <summary>Die bisher neuesten Treffer, der älteste vorne; bei gleicher Zeit zählt die Lage in den Dateien.</summary>
        private readonly PriorityQueue<(LogEntry Entry, string Line), (DateTimeOffset Time, int File, int Line)> _newest = new();

        /// <summary>Ein Fehler steht gleichlautend in beiden Dateien; nur dann gefüllt, wenn beide gelesen werden.</summary>
        private readonly HashSet<string> _lines = new(StringComparer.Ordinal);

        private readonly List<string> _unreadable = [];
        private int _filesRead;

        private bool WithErrorFiles => query.MinimumLevel >= LogEventLevel.Error;

        public LogReadResult Run()
        {
            var series = FindSeries();
            while (series.Where(s => s.Files.Count > 0).MaxBy(s => s.Newest) is { } next && CanStillContribute(next.Newest))
            {
                Read(next, next.Files.Dequeue());
            }

            var entries = _newest.UnorderedItems.OrderByDescending(item => item.Priority).Select(item => item.Element.Entry);
            return new LogReadResult([.. entries], _unreadable);
        }

        private bool CanStillContribute(DateTimeOffset newest) =>
            !(newest < query.From) && !(_newest.Count == _limit && _newest.TryPeek(out _, out var oldest) && oldest.Time >= newest);

        private List<FileSeries> FindSeries()
        {
            List<FileSeries> series = [];
            try
            {
                if (!Directory.Exists(directory))
                {
                    return series;
                }

                foreach (var source in Sources.Where(s => query.Source is null || query.Source == s))
                {
                    string[] prefixes = WithErrorFiles ? [source, $"errors-{source}"] : [source];
                    foreach (var prefix in prefixes)
                    {
                        // Ordinal absteigend ist neueste zuerst: <name>-<Datum>.json ist älter als <name>-<Datum>_001.json.
                        var files = Directory.GetFiles(directory, $"{prefix}-*.json").OrderDescending(StringComparer.Ordinal);
                        series.Add(new FileSeries(source, new Queue<string>(files)));
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _unreadable.Add(Path.GetFileName(directory));
            }

            return series;
        }

        private void Read(FileSeries series, string file)
        {
            var fileRank = -_filesRead++;
            try
            {
                // Der Schreiber hält seine Datei offen und löscht alte: beides muss neben dem Lesen weitergehen.
                using var reader = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete), Encoding.UTF8);
                for (var number = 0; reader.ReadLine() is { } line; number++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (Parse(line, series.Source) is not { } entry)
                    {
                        continue;
                    }

                    series.Seen(entry.Time);
                    if (Matches(entry))
                    {
                        Keep(entry, line, (entry.Time, fileRank, number));
                    }
                }
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                // Inzwischen als zu alt gelöscht.
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _unreadable.Add(Path.GetFileName(file));
            }
        }

        private void Keep(LogEntry entry, string line, (DateTimeOffset, int, int) position)
        {
            if (WithErrorFiles && !_lines.Add(line))
            {
                return;
            }

            if (_newest.Count < _limit)
            {
                _newest.Enqueue((entry, line), position);
            }
            else
            {
                _lines.Remove(_newest.EnqueueDequeue((entry, line), position).Line);
            }
        }

        private bool Matches(LogEntry entry) =>
            entry.Level >= query.MinimumLevel
            && !(entry.Time < query.From)
            && !(entry.Time > query.To)
            && (query.FieldName is null || entry.Fields.TryGetValue(query.FieldName, out var value) && value == query.FieldValue)
            && (string.IsNullOrEmpty(query.Text) || Contains(entry.Message) || Contains(entry.Error) || entry.Fields.Values.Any(Contains));

        private bool Contains(string? value) => value?.Contains(query.Text!, StringComparison.OrdinalIgnoreCase) == true;
    }

    /// <summary><c>null</c> für kaputte oder halb geschriebene Zeilen.</summary>
    private static LogEntry? Parse(string line, string source)
    {
        try
        {
            using var json = JsonDocument.Parse(line);
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("@t", out var at) || !at.TryGetDateTimeOffset(out var time))
            {
                return null;
            }

            // Ohne @l ist es Information.
            var level = root.TryGetProperty("@l", out var name) && Enum.TryParse(name.GetString(), out LogEventLevel parsed)
                ? parsed
                : LogEventLevel.Information;
            Dictionary<string, string> fields = new(StringComparer.Ordinal);
            foreach (var property in root.EnumerateObject())
            {
                // "@…" sind Angaben des Formats; ein Feld, das selbst so beginnt, steht mit "@@" in der Datei.
                if (!property.Name.StartsWith('@') || property.Name.StartsWith("@@", StringComparison.Ordinal))
                {
                    fields[property.Name.StartsWith('@') ? property.Name[1..] : property.Name] =
                        property.Value.ValueKind == JsonValueKind.Null ? "null" : property.Value.ToString();
                }
            }

            return new LogEntry(time, level, source, Render(root, fields),
                root.TryGetProperty("@x", out var error) ? error.GetString() : null, fields);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>
    /// <c>@mt</c> ist nur die Vorlage. Die Werte stehen als Felder daneben, die mit Formatangabe (z. B. <c>{UserId:l}</c>) zusätzlich
    /// fertig formatiert und der Reihe nach in <c>@r</c>.
    /// </summary>
    private static string Render(JsonElement root, Dictionary<string, string> fields)
    {
        if (!root.TryGetProperty("@mt", out var template) || template.GetString() is not { } text)
        {
            return "";
        }

        var renderings = root.TryGetProperty("@r", out var values) ? [.. values.EnumerateArray().Select(v => v.ToString())] : Array.Empty<string>();
        var formatted = 0;
        var message = new StringBuilder();
        foreach (var token in new MessageTemplateParser().Parse(text).Tokens)
        {
            message.Append(token switch
            {
                TextToken literal => literal.Text,
                PropertyToken { Format: not null } when formatted < renderings.Length => renderings[formatted++],
                PropertyToken hole when fields.TryGetValue(hole.PropertyName, out var value) => value,
                _ => token.ToString(),
            });
        }

        return message.ToString();
    }
}
