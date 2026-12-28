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
/// Liest erst mit <see cref="RefreshAsync"/>, nie im Konstruktor; eingeschaltet („Live“) danach auch von selbst.
/// </summary>
public sealed partial class LogViewModel : LocalizedViewModel, ISavesFiles, IDisposable
{
    private static readonly TimeSpan TypingPause = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan LiveInterval = TimeSpan.FromSeconds(5);

    private readonly ILogFileReader _reader;
    private readonly TimeProvider _time;
    private readonly IAppLogSignal? _signal;
    private readonly SynchronizationContext? _ui = SynchronizationContext.Current;
    private ITimer? _liveTimer;
    private bool _reading;
    private bool _readAgain;
    private CancellationTokenSource? _loading;
    private CancellationTokenSource? _typing;
    private IReadOnlyList<LogChoice<LogEventLevel>>? _levels;
    private IReadOnlyList<LogChoice<string?>>? _sources;

    public LogViewModel(ILogFileReader reader, TimeProvider time, ITranslator? translator = null, IFileSaver? files = null, ToastState? toast = null,
        IAppLogSignal? signal = null)
        : base(translator, nameof(Levels), nameof(Sources), nameof(EmptyText), nameof(FieldFilterText), nameof(UnreadableText), nameof(LimitText), nameof(CountText), nameof(LiveTip))
    {
        _reader = reader;
        _time = time;
        _signal = signal;
        Files = files;
        Toast = toast ?? new ToastState(time);
        _ownToast = toast is null;
        _level = Levels[0];
        _source = Sources[0];
    }

    public IFileSaver? Files { get; set; }

    /// <summary>Schalter „Live“: neue Einträge erscheinen von selbst, die der App sofort, alle übrigen nach <see cref="LiveInterval"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LiveTip))]
    public partial bool IsLive { get; set; }

    public string LiveTip => T(LiveRests ? TextKeys.Keys.Logs.Live.PausedTip : TextKeys.Keys.Logs.Live.Tip);

    /// <summary>Endet der gewählte Zeitraum vor heute, kommt nichts Neues mehr dazu.</summary>
    private bool LiveRests => IsCustomPeriod && CustomUntil is { } until && until < Today;

    private DateOnly Today => DateOnly.FromDateTime(Local(_time.GetUtcNow()).DateTime);

    /// <summary>Hält die Live-Anzeige an und bricht ein laufendes Lesen und die Tipp-Pause ab.</summary>
    public void Dispose()
    {
        IsLive = false;
        _liveTimer?.Dispose();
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
    [NotifyPropertyChangedFor(nameof(IsCustomPeriod), nameof(LiveTip))]
    public partial LogPeriod Period { get; set; } = LogPeriod.Today;

    /// <summary>Erster und letzter Tag (Ortszeit) bei „Zeitraum wählen“; die Fehlerdateien reichen 90 Tage zurück.</summary>
    [ObservableProperty]
    public partial DateOnly? CustomFrom { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LiveTip))]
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

    public string PanelSubtitle => Selected is { } row ? Stamp(row.Entry.Time, DisplayFormats.Current.ShortDatePattern) : "";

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
    public Task RefreshAsync() => ReadAsync(quiet: false);

    /// <param name="quiet">Nachladen der Live-Anzeige: ohne Ladezustand.</param>
    private async Task ReadAsync(bool quiet)
    {
        _loading?.Cancel();
        var loading = _loading = new CancellationTokenSource();
        _reading = true;
        if (!quiet)
        {
            IsLoading = true;
        }

        try
        {
            var result = await _reader.ReadAsync(BuildQuery(), loading.Token).ConfigureAwait(true);
            // Ein stilles Lesen, das erst nach dem Ausschalten fertig wird, ändert nichts mehr.
            if (loading != _loading || (quiet && !IsLive))
            {
                return;
            }

            _loaded = true;
            Error = result.Entries.Count == 0 && result.Unreadable.Count > 0
                ? T(TextKeys.Keys.Logs.State.Error, new { files = string.Join(", ", result.Unreadable) })
                : null;
            if (!Unreadable.SequenceEqual(result.Unreadable))
            {
                Unreadable = result.Unreadable;
            }

            Show([.. result.Entries.Select(ToRow)]);
        }
        catch (OperationCanceledException) when (loading.IsCancellationRequested)
        {
            // Ein neueres Lesen läuft schon.
        }
        finally
        {
            if (loading == _loading)
            {
                _reading = false;
                IsLoading = false;
                OnPropertyChanged(nameof(ShowEmpty));
                if (_readAgain)
                {
                    _readAgain = false;
                    ReadLive();
                }
            }
        }
    }

    /// <summary>Ersetzt die Liste nur, wenn sich etwas geändert hat, damit sie beim Nachladen nicht flackert.</summary>
    private void Show(IReadOnlyList<LogRow> rows)
    {
        if (rows.Count == Rows.Count && rows.Zip(Rows).All(pair => Same(pair.First, pair.Second)))
        {
            return;
        }

        // Vor dem Ersetzen merken: die Liste der Maske räumt dabei ihre Auswahl.
        var selected = Selected;
        Rows = rows;
        // Das Panel bleibt beim selben Eintrag, solange er in der neuen Liste steht (z. B. nach „Nur diesen Wert“).
        if (selected is not null)
        {
            Selected = Rows.FirstOrDefault(r => r.Entry.Time == selected.Entry.Time && r.Entry.Source == selected.Entry.Source
                && r.Entry.Message == selected.Entry.Message);
        }
    }

    /// <summary>Gleich angezeigt und gleicher Inhalt; die Felder eines Eintrags vergleicht der Record selbst nur als Objekt.</summary>
    private static bool Same(LogRow a, LogRow b) =>
        a with { Entry = a.Entry with { Fields = b.Entry.Fields } } == b
        && a.Entry.Fields.Count == b.Entry.Fields.Count && !a.Entry.Fields.Except(b.Entry.Fields).Any();

    partial void OnIsLiveChanged(bool value)
    {
        _liveTimer?.Dispose();
        _liveTimer = null;
        _readAgain = false;
        if (_signal is not null)
        {
            _signal.Written -= OnAppEntry;
        }

        if (!value)
        {
            return;
        }

        _liveTimer = _time.CreateTimer(_ => OnUi(OnLiveTick), null, LiveInterval, LiveInterval);
        if (_signal is not null)
        {
            _signal.Written += OnAppEntry;
        }
    }

    private void OnAppEntry() => OnUi(() =>
    {
        // Das laufende Lesen kann den neuen Eintrag schon verpasst haben: danach genau einmal nachholen.
        if (_reading)
        {
            _readAgain = IsLive;
        }
        else
        {
            ReadLive();
        }
    });

    private void OnLiveTick()
    {
        // Um Mitternacht kann der gewählte Zeitraum enden.
        OnPropertyChanged(nameof(LiveTip));
        if (!_reading)
        {
            ReadLive();
        }
    }

    private void ReadLive()
    {
        if (IsLive && !LiveRests)
        {
            _ = ReadAsync(quiet: true);
        }
    }

    /// <summary>Zeitgeber und Ereignis kommen von anderen Threads.</summary>
    private void OnUi(Action action)
    {
        if (_ui is null || SynchronizationContext.Current == _ui)
        {
            action();
        }
        else
        {
            _ui.Post(_ => action(), null);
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

    private LogRow ToRow(LogEntry entry) => new(entry, Stamp(entry.Time, DisplayFormats.Current.PaddedDayMonthPattern), LevelText(entry.Level), SourceText(entry.Source));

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
