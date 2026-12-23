using System.Globalization;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Serilog.Events;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Zeitraum der Protokoll-Maske, gerechnet ab jetzt bzw. ab Mitternacht in Ortszeit.</summary>
public enum LogPeriod
{
    Hour,
    Today,
    Week,
    Month,
    Custom,
}

/// <summary>Eine Wahl in einer Auswahlliste der Protokoll-Maske; die Liste zeigt die Beschriftung.</summary>
public sealed record LogChoice<T>(T Value, string Label)
{
    public override string ToString() => Label;
}

/// <summary>Ein Eintrag der Liste: Zeit in Ortszeit, Stufe als Wort (Farbe nur zusätzlich), Quelle und Meldung.</summary>
public sealed record LogRow(LogEntry Entry, string Time, string LevelText, string SourceText)
{
    public string Message => Entry.Message;

    public bool IsError => Entry.Level >= LogEventLevel.Error;

    public bool IsWarning => Entry.Level == LogEventLevel.Warning;

    public bool IsQuiet => Entry.Level < LogEventLevel.Information;

    public string AccessibleName => $"{Time}, {LevelText}, {SourceText}, {Message}";
}

/// <summary>Ein Feld im Seitenpanel mit „Nur diesen Wert“.</summary>
public sealed record LogFieldRow(string Name, string Value, IRelayCommand OnlyThisCommand);

/// <summary>
/// Maske „Protokolle“: liest die Protokolldateien dieses PCs über <see cref="ILogFileReader"/>, filtert nach Zeitraum, Mindeststufe, Quelle,
/// Suchtext und einem Feldwert und packt die Dateien als ZIP. Braucht weder Shell noch Anmeldung (Startseite bei Startfehler).
/// Liest erst mit <see cref="RefreshAsync"/>, nie im Konstruktor.
/// </summary>
public sealed partial class LogViewModel : LocalizedViewModel, ISavesFiles, IDisposable
{
    private static readonly TimeSpan TypingPause = TimeSpan.FromMilliseconds(300);

    private readonly ILogFileReader _reader;
    private readonly TimeProvider _time;
    private CancellationTokenSource? _loading;
    private CancellationTokenSource? _typing;
    private IReadOnlyList<LogChoice<LogEventLevel>>? _levels;
    private IReadOnlyList<LogChoice<string?>>? _sources;

    public LogViewModel(ILogFileReader reader, TimeProvider time, ITranslator? translator = null, IFileSaver? files = null, ToastState? toast = null)
        : base(translator, nameof(Levels), nameof(Sources), nameof(EmptyText), nameof(FieldFilterText), nameof(UnreadableText), nameof(LimitText), nameof(CountText))
    {
        _reader = reader;
        _time = time;
        Files = files;
        Toast = toast ?? new ToastState(time);
        _ownToast = toast is null;
        _level = Levels[0];
        _source = Sources[0];
    }

    public IFileSaver? Files { get; set; }

    /// <summary>Bricht ein laufendes Lesen und die Tipp-Pause ab.</summary>
    public void Dispose()
    {
        _loading?.Cancel();
        _loading?.Dispose();
        _typing?.Cancel();
        _typing?.Dispose();
    }

    /// <summary>Bestätigung nach dem Export; in der Shell der gemeinsame Toast.</summary>
    public ToastState Toast { get; }

    public IReadOnlyList<LogChoice<LogEventLevel>> Levels => CachedChoices(ref _levels, t =>
    [
        new(LogEventLevel.Verbose, t.Translate(TextKeys.Keys.Logs.Filter.AllLevels)),
        new(LogEventLevel.Information, t.Translate(TextKeys.Keys.Logs.Filter.FromInformation)),
        new(LogEventLevel.Warning, t.Translate(TextKeys.Keys.Logs.Filter.FromWarning)),
        new(LogEventLevel.Error, t.Translate(TextKeys.Keys.Logs.Filter.FromError)),
    ]);

    public IReadOnlyList<LogChoice<string?>> Sources => CachedChoices(ref _sources, t =>
    [
        new(null, t.Translate(TextKeys.Keys.Logs.Filter.AllSources)),
        new(AppLogFiles.AppSource, t.Translate(TextKeys.Keys.Logs.Source.App)),
        new("api", t.Translate(TextKeys.Keys.Logs.Source.Api)),
    ]);

    /// <summary>Neue Beschriftungen nach dem Sprachwechsel; gewählt bleibt derselbe Wert.</summary>
    protected override void RenewChoiceLists()
    {
        var (level, source) = (PositionOf(_levels, _level), PositionOf(_sources, _source));
        _levels = null;
        _sources = null;
        _level = Levels[level];
        _source = Sources[source];
        OnPropertyChanged(nameof(Level));
        OnPropertyChanged(nameof(Source));
    }

    private LogChoice<LogEventLevel> _level;

    public LogChoice<LogEventLevel> Level
    {
        get => _level;
        set
        {
            if (SetChoice(ref _level, value))
            {
                FiltersChanged();
            }
        }
    }

    private LogChoice<string?> _source;

    public LogChoice<string?> Source
    {
        get => _source;
        set
        {
            if (SetChoice(ref _source, value))
            {
                FiltersChanged();
            }
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCustomPeriod))]
    public partial LogPeriod Period { get; set; } = LogPeriod.Today;

    /// <summary>Erster und letzter Tag (Ortszeit) bei „Zeitraum wählen“; die Fehlerdateien reichen 90 Tage zurück.</summary>
    [ObservableProperty]
    public partial DateOnly? CustomFrom { get; set; }

    [ObservableProperty]
    public partial DateOnly? CustomUntil { get; set; }

    public bool IsCustomPeriod => Period == LogPeriod.Custom;

    [ObservableProperty]
    public partial string? Query { get; set; } = "";

    /// <summary>Filter aus „Nur diesen Wert“: Feldname und genauer Wert.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFieldFilter), nameof(FieldFilterText))]
    public partial (string Name, string Value)? FieldFilter { get; set; }

    public bool HasFieldFilter => FieldFilter is not null;

    public string FieldFilterText => FieldFilter is { } filter ? T(TextKeys.Keys.Logs.Filter.Field, new { name = filter.Name, value = filter.Value }) : "";

    public bool HasFilter => Period != LogPeriod.Today || Level != Levels[0] || Source != Sources[0] || !string.IsNullOrWhiteSpace(Query) || HasFieldFilter;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmpty), nameof(ShowList), nameof(LimitText), nameof(HasLimit), nameof(CountText), nameof(EmptyText))]
    public partial IReadOnlyList<LogRow> Rows { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmpty), nameof(ShowList))]
    public partial bool IsLoading { get; private set; }

    /// <summary>Gar nichts ließ sich lesen (Ordner oder alle Dateien).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmpty), nameof(ShowList), nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    /// <summary>Einige Dateien fehlen in der Liste, weil sie sich nicht lesen ließen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UnreadableText), nameof(HasUnreadable))]
    public partial IReadOnlyList<string> Unreadable { get; private set; } = [];

    public bool HasUnreadable => Unreadable.Count > 0 && !HasError;

    public string UnreadableText => Unreadable.Count == 0 ? "" : T(TextKeys.Keys.Logs.State.Unreadable, new { files = string.Join(", ", Unreadable) });

    /// <summary>Nach dem ersten Lesen: ohne Laden und ohne Fehler, aber keine Einträge.</summary>
    public bool ShowEmpty => _loaded && !IsLoading && !HasError && Rows.Count == 0;

    public bool ShowList => Rows.Count > 0 && !HasError;

    public string EmptyText => T(HasFilter ? TextKeys.Keys.Logs.State.EmptyFiltered : TextKeys.Keys.Logs.State.Empty);

    /// <summary>Zählzeile über der Liste: die gezeigten Einträge. Kein „von y“: Dafür müsste die App alle Dateien lesen, auch die sonst übersprungenen.</summary>
    public string CountText => ListCountText(TextKeys.Keys.Logs.State.Count, TextKeys.Keys.Logs.State.Count, Rows.Count, Rows.Count, isFiltered: false);

    public bool HasLimit => Rows.Count >= LogQuery.MaxEntries;

    public string LimitText => T(TextKeys.Keys.Logs.State.Limit, new { count = LogQuery.MaxEntries });

    private bool _loaded;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPanel), nameof(PanelTitle), nameof(PanelSubtitle), nameof(PanelFields), nameof(PanelError), nameof(HasPanelError))]
    public partial LogRow? Selected { get; set; }

    public bool HasPanel => Selected is not null;

    public string PanelTitle => Selected is { } row ? $"{row.LevelText} · {row.SourceText}" : "";

    public string PanelSubtitle => Selected is { } row ? Stamp(row.Entry.Time, "dd.MM.yyyy") : "";

    public string? PanelError => Selected?.Entry.Error;

    public bool HasPanelError => PanelError is { Length: > 0 };

    public IReadOnlyList<LogFieldRow> PanelFields => Selected is { } row
        ? [.. row.Entry.Fields.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => new LogFieldRow(f.Key, f.Value, new RelayCommand(() => OnlyThis(f.Key, f.Value))))]
        : [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    public partial bool IsExporting { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasExportError))]
    public partial string? ExportError { get; private set; }

    public bool HasExportError => ExportError is not null;

    /// <summary>Bestätigung des Exports in der Maske, wenn kein Toast der Shell sie zeigt (Startseite ohne Anmeldung).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasExported))]
    public partial string? Exported { get; private set; }

    public bool HasExported => Exported is not null;

    private readonly bool _ownToast;

    /// <summary>Liest neu mit den aktuellen Filtern; ein älteres Lesen wird abgebrochen und sein Ergebnis verworfen.</summary>
    [RelayCommand]
    public async Task RefreshAsync()
    {
        _loading?.Cancel();
        var loading = _loading = new CancellationTokenSource();
        IsLoading = true;
        try
        {
            var result = await _reader.ReadAsync(BuildQuery(), loading.Token).ConfigureAwait(true);
            if (loading != _loading)
            {
                return;
            }

            _loaded = true;
            Error = result.Entries.Count == 0 && result.Unreadable.Count > 0
                ? T(TextKeys.Keys.Logs.State.Error, new { files = string.Join(", ", result.Unreadable) })
                : null;
            Unreadable = result.Unreadable;
            Rows = [.. result.Entries.Select(ToRow)];
            // Das Panel bleibt beim selben Eintrag, solange er in der neuen Liste steht (z. B. nach „Nur diesen Wert“).
            if (Selected is { } selected)
            {
                Selected = Rows.FirstOrDefault(r => r.Entry.Time == selected.Entry.Time && r.Entry.Source == selected.Entry.Source
                    && r.Entry.Message == selected.Entry.Message);
            }
        }
        catch (OperationCanceledException) when (loading.IsCancellationRequested)
        {
            // Ein neueres Lesen läuft schon.
        }
        finally
        {
            if (loading == _loading)
            {
                IsLoading = false;
                OnPropertyChanged(nameof(ShowEmpty));
            }
        }
    }

    [RelayCommand]
    private void SetPeriod(LogPeriod period)
    {
        if (period == LogPeriod.Custom && CustomFrom is null)
        {
            CustomFrom = CustomUntil = DateOnly.FromDateTime(Local(_time.GetUtcNow()).DateTime);
        }

        Period = period;
    }

    [RelayCommand]
    private void ClearFieldFilter() => FieldFilter = null;

    [RelayCommand]
    private void ClosePanel() => Selected = null;

    [RelayCommand]
    private void Reset()
    {
        _level = Levels[0];
        _source = Sources[0];
        OnPropertyChanged(nameof(Level));
        OnPropertyChanged(nameof(Source));
        Query = "";
        FieldFilter = null;
        CustomFrom = CustomUntil = null;
        Period = LogPeriod.Today;
        FiltersChanged();
    }

    private bool CanExport() => !IsExporting;

    [RelayCommand(CanExecute = nameof(CanExport))]
    private async Task ExportAsync()
    {
        if (Files is null)
        {
            return;
        }

        IsExporting = true;
        ExportError = null;
        Exported = null;
        try
        {
            var export = await _reader.ExportAsync().ConfigureAwait(true);
            var name = $"aispa-protokolle-{Local(_time.GetUtcNow()).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.zip";
            if (await Files.SaveAsync(name, "ZIP", ["*.zip"], export.Zip).ConfigureAwait(true))
            {
                var text = export.Unreadable.Count == 0
                    ? T(TextKeys.Keys.Logs.Export.Saved, new { name = Files.SavedName(name) })
                    : T(TextKeys.Keys.Logs.Export.SavedIncomplete, new { count = export.Unreadable.Count });
                Toast.Show(ToastState.Fit(text));
                Exported = _ownToast ? text : null;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ExportError = T(TextKeys.Keys.Logs.Export.Failed);
        }
        finally
        {
            IsExporting = false;
        }
    }

    partial void OnPeriodChanged(LogPeriod value) => FiltersChanged();

    partial void OnCustomFromChanged(DateOnly? value) => CustomRangeChanged();

    partial void OnCustomUntilChanged(DateOnly? value) => CustomRangeChanged();

    private void CustomRangeChanged()
    {
        if (IsCustomPeriod)
        {
            FiltersChanged();
        }
    }

    partial void OnFieldFilterChanged((string Name, string Value)? value) => FiltersChanged();

    partial void OnQueryChanged(string? value) => _ = RefreshAfterTypingAsync();

    private void OnlyThis(string name, string value) => FieldFilter = (name, value);

    private void FiltersChanged()
    {
        OnPropertyChanged(nameof(HasFilter));
        OnPropertyChanged(nameof(EmptyText));
        _ = RefreshAsync();
    }

    private async Task RefreshAfterTypingAsync()
    {
        _typing?.Cancel();
        var typing = _typing = new CancellationTokenSource();
        try
        {
            await Task.Delay(TypingPause, _time, typing.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        FiltersChanged();
    }

    private LogQuery BuildQuery()
    {
        var now = _time.GetUtcNow();
        var today = DateOnly.FromDateTime(Local(now).DateTime);
        DateTimeOffset from = Period switch
        {
            LogPeriod.Hour => now.AddHours(-1),
            LogPeriod.Week => now.AddDays(-7),
            LogPeriod.Month => now.AddDays(-30),
            LogPeriod.Custom => StartOf(CustomFrom ?? today),
            _ => StartOf(today),
        };
        DateTimeOffset? to = Period == LogPeriod.Custom ? StartOf((CustomUntil ?? today).AddDays(1)).AddTicks(-1) : null;
        return new LogQuery(From: from, To: to, MinimumLevel: Level.Value, Source: Source.Value, Text: string.IsNullOrWhiteSpace(Query) ? null : Query.Trim(),
            FieldName: FieldFilter?.Name, FieldValue: FieldFilter?.Value);
    }

    /// <summary>Mitternacht des Tages in Ortszeit.</summary>
    private DateTimeOffset StartOf(DateOnly day)
    {
        var midnight = day.ToDateTime(TimeOnly.MinValue);
        return new DateTimeOffset(midnight, _time.LocalTimeZone.GetUtcOffset(midnight));
    }

    private DateTimeOffset Local(DateTimeOffset time) => TimeZoneInfo.ConvertTime(time, _time.LocalTimeZone);

    private LogRow ToRow(LogEntry entry) => new(entry, Stamp(entry.Time, "dd.MM."), LevelText(entry.Level), SourceText(entry.Source));

    /// <summary>Datum im angegebenen Format und Uhrzeit mit Sekunden, in Ortszeit.</summary>
    private string Stamp(DateTimeOffset time, string dateFormat) =>
        string.Join(' ', Local(time).ToString(dateFormat, CultureInfo.InvariantCulture), Local(time).ToString("HH:mm:ss", CultureInfo.InvariantCulture));

    private string LevelText(LogEventLevel level) => T(level switch
    {
        LogEventLevel.Verbose => TextKeys.Keys.Logs.Level.Verbose,
        LogEventLevel.Debug => TextKeys.Keys.Logs.Level.Debug,
        LogEventLevel.Information => TextKeys.Keys.Logs.Level.Information,
        LogEventLevel.Warning => TextKeys.Keys.Logs.Level.Warning,
        LogEventLevel.Error => TextKeys.Keys.Logs.Level.Error,
        _ => TextKeys.Keys.Logs.Level.Fatal,
    });

    private string SourceText(string source) => T(source == AppLogFiles.AppSource ? TextKeys.Keys.Logs.Source.App : TextKeys.Keys.Logs.Source.Api);
}
