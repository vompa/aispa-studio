using System.Collections.ObjectModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Filter des Versandprotokolls: alles, nur Erinnerungen, nur Wiederbuchungen oder nur, was nicht ankam.</summary>
public enum DispatchFilter
{
    All,
    Reminder,
    Rebook,
    Failed,
}

/// <summary>Ein Filter der Leiste als Auswahl-Chip.</summary>
public sealed record DispatchFilterOption(DispatchFilter Filter, string Label)
{
    public static IReadOnlyList<DispatchFilterOption> For(ITranslator? translator = null)
    {
        var text = translator ?? Translations.German;
        return
        [
            new(DispatchFilter.All, text.Translate(TextKeys.Keys.Reminders.DispatchFilter.All)),
            new(DispatchFilter.Reminder, text.Translate(TextKeys.Keys.Reminders.DispatchFilter.Reminder)),
            new(DispatchFilter.Rebook, text.Translate(TextKeys.Keys.Reminders.DispatchFilter.Rebook)),
            new(DispatchFilter.Failed, text.Translate(TextKeys.Keys.Reminders.DispatchFilter.Failed)),
        ];
    }

    public override string ToString() => Label;
}

/// <summary>Zeitraum der Liste in Tagen; die Zusammenfassung in der Maske zählt die letzten 30.</summary>
public sealed record DispatchPeriod(int Days, string Label)
{
    public static IReadOnlyList<DispatchPeriod> For(ITranslator? translator = null)
    {
        var text = translator ?? Translations.German;
        return
        [
            new(30, text.Translate(TextKeys.Keys.Reminders.DispatchPeriod.Last30Days)),
            new(90, text.Translate(TextKeys.Keys.Reminders.DispatchPeriod.Last90Days)),
            new(366, text.Translate(TextKeys.Keys.Reminders.DispatchPeriod.LastYear)),
        ];
    }

    public override string ToString() => Label;
}

/// <summary>Eine Zeile des Versandprotokolls; ein Klick klappt den Text oder den Grund auf, wenn es einen gibt.</summary>
public sealed partial class DispatchLogRow(DispatchLogEntryDto entry, string when, string detail, ITranslator? translator = null)
    : LocalizedViewModel(translator, nameof(StateText), nameof(Reason), nameof(ToggleTip), nameof(ToggleName))
{
    public string When { get; } = when;

    public string Recipient { get; } = entry.Recipient;

    /// <summary>„Wiederbuchung · Gesichtsbehandlung Klassik“ oder „Erinnerung · Massage · Termin 31.10., 09:00“.</summary>
    public string Detail { get; } = detail;

    public string StateText => StateLabel(entry.State);

    /// <summary>Stilklasse der Marke: ok, crit oder leer.</summary>
    public string StateClass { get; } = entry.State switch
    {
        "Sent" => "ok",
        "Failed" => "crit",
        _ => "",
    };

    public bool IsSent => entry.State == "Sent";

    public bool IsFailed => entry.State == "Failed";

    public string? Text { get; } = entry.Text is { Length: > 0 } text ? $"„{text}“" : null;

    public string? Reason => entry.Error is { Length: > 0 } error ? T(TextKeys.Keys.Reminders.DispatchLog.Reason, new { error }) : null;

    public bool HasDetail => Text is not null || Reason is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Chevron))]
    [NotifyPropertyChangedFor(nameof(ToggleName))]
    [NotifyPropertyChangedFor(nameof(ToggleTip))]
    public partial bool IsExpanded { get; set; }

    /// <summary>Hinweis am Pfeil: ohne Text der Nachricht und ohne Grund gibt es nichts aufzuklappen.</summary>
    public string? ToggleTip => !HasDetail ? null : IsExpanded ? T(TextKeys.Keys.Reminders.DispatchLog.HideText) : T(TextKeys.Keys.Reminders.DispatchLog.ShowText);

    /// <summary>Name der Zeile für Screenreader: wer, wann, Stand und was der Pfeil tut („▸“ allein sagt nichts).</summary>
    public string ToggleName => $"{Recipient}, {When}, {StateText}, {Detail}{(ToggleTip is { } tip ? $". {tip}" : "")}";

    /// <summary>Zeichen vor dem Namen: leer ohne Text, sonst ▸ zu und ▾ auf.</summary>
    public string Chevron => !HasDetail ? "" : IsExpanded ? "▾" : "▸";

    [RelayCommand]
    private void Toggle()
    {
        if (HasDetail)
        {
            IsExpanded = !IsExpanded;
        }
    }

    private string StateLabel(string state) => state switch
    {
        "Sent" => T(TextKeys.Keys.Reminders.DispatchLog.State.Sent),
        "Failed" => T(TextKeys.Keys.Reminders.DispatchLog.State.Failed),
        "Skipped" => T(TextKeys.Keys.Reminders.DispatchLog.State.Skipped),
        "Queued" => T(TextKeys.Keys.Reminders.DispatchLog.State.Queued),
        _ => state,
    };
}

/// <summary>
/// Versandprotokoll der Erinnerungen (P8, Auftraggeber, 17.11.2026): Terminerinnerungen und Wiederbuchungs-Hinweise in einer Liste als Seitenleiste neben der Maske
/// „Erinnerungen“, mit Filter nach Art und Ergebnis, einem Zeitraum und Export. Die Liste kommt aus einem Aufruf der API (<c>api/dispatch-log</c>), die Filter rechnet der Server;
/// der Text eines Hinweises klappt je Zeile auf.
/// </summary>
public sealed partial class DispatchLogViewModel : LocalizedViewModel
{
    private const int ListedMaximum = 500;

    /// <summary>Mehr Zeilen lehnt der Export der API ab.</summary>
    private const int ExportMaximum = 50_000;

    private readonly IWorkstationApi _api;
    private readonly TimeZoneInfo _zone;
    private readonly TimeProvider _time;
    private int _loadId;
    private bool _opening;
    private int? _total;

    public DispatchLogViewModel(IWorkstationApi api, TimeZoneInfo zone, TimeProvider? time = null, ITranslator? translator = null)
        : base(translator, nameof(EmptyText), nameof(TruncatedHint))
    {
        _api = api;
        _zone = zone;
        _time = time ?? TimeProvider.System;
        Periods = DispatchPeriod.For(Translator);
        Filters = DispatchFilterOption.For(Translator);
        SelectedFilter = Filters[0];
        Period = Periods[0];
        Export = new ExportViewModel(api, ListExportOptions.Pair((translator ?? Translations.German).Translate(TextKeys.Keys.Reminders.Export.DispatchLog), ExportPath, translator).ToList(), translator: Translator)
        {
            Saved = text => ExportStatus = text,
            Failed = text =>
            {
                ExportStatus = null;
                Error = text;
            },
        };
    }

    public IReadOnlyList<DispatchPeriod> Periods { get; }

    public IReadOnlyList<DispatchFilterOption> Filters { get; }

    /// <summary>Der Knopf „Exportieren“ der Leiste: dieselben Filter und derselbe Zeitraum wie die Liste.</summary>
    public ExportViewModel Export { get; }

    public ObservableCollection<DispatchLogRow> Rows { get; } = [];

    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    /// <summary>Die gewählte Art; ein Wechsel lädt die Liste neu.</summary>
    [ObservableProperty]
    public partial DispatchFilterOption SelectedFilter { get; set; }

    public DispatchFilter Current => SelectedFilter.Filter;

    [ObservableProperty]
    public partial DispatchPeriod Period { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmpty))]
    public partial bool IsLoaded { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    public partial string? ExportStatus { get; private set; }

    public bool HasError => Error is not null;

    /// <summary>Nichts im Zeitraum mit diesem Filter: die Leiste sagt das in einem Satz statt einer leeren Tabelle.</summary>
    public bool ShowEmpty => IsLoaded && Error is null && Rows.Count == 0;

    public string EmptyText => Current switch
    {
        DispatchFilter.Failed => T(TextKeys.Keys.Reminders.DispatchLog.Empty.Failed),
        DispatchFilter.Reminder => T(TextKeys.Keys.Reminders.DispatchLog.Empty.Reminder),
        DispatchFilter.Rebook => T(TextKeys.Keys.Reminders.DispatchLog.Empty.Rebook),
        _ => T(TextKeys.Keys.Reminders.DispatchLog.Empty.All),
    };

    /// <summary>Die Liste zeigt höchstens 500 Einträge; fehlen welche, nennt die Leiste die Gesamtzahl.</summary>
    public string? TruncatedHint
    {
        get
        {
            if (_total is not { } total)
            {
                return null;
            }

            var hint = T(TextKeys.Keys.Reminders.DispatchLog.Truncated, new { total = total.ToString("N0", DisplayFormats.Current.Numbers) });
            return total <= ExportMaximum ? $"{hint} {T(TextKeys.Keys.Reminders.DispatchLog.ExportHasAll)}" : hint;
        }
    }

    /// <summary>Öffnet die Leiste mit dem Filter, den der Abschnitt der Maske vorgibt, und lädt die Liste.</summary>
    public async Task OpenAsync(DispatchFilter filter)
    {
        _opening = true;
        SelectedFilter = Filters.Single(f => f.Filter == filter);
        _opening = false;
        IsOpen = true;
        await LoadAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    public void Close() => IsOpen = false;

    [RelayCommand]
    public async Task LoadAsync()
    {
        var id = ++_loadId;
        Error = null;
        ExportStatus = null;
        var result = await _api.GetAsync<List<DispatchLogEntryDto>>(ListPath()).ConfigureAwait(true);
        if (id != _loadId)
        {
            return;
        }

        Rows.Clear();
        ShowTotal(null);
        if (result.Value is not { } entries)
        {
            Error = result.Error ?? T(TextKeys.Keys.Reminders.DispatchLog.NotLoaded);
            IsLoaded = true;
            OnPropertyChanged(nameof(ShowEmpty));
            return;
        }

        var thisYear = TimeZoneInfo.ConvertTime(_time.GetUtcNow(), _zone).Year;
        foreach (var entry in entries)
        {
            Rows.Add(new DispatchLogRow(entry, When(entry.At, thisYear), Detail(entry, thisYear), Translator));
        }

        IsLoaded = true;
        OnPropertyChanged(nameof(ShowEmpty));
        if (entries.Count < ListedMaximum)
        {
            return;
        }

        var count = await _api.GetAsync<ListCountDto>($"api/dispatch-log/count?{Query()}").ConfigureAwait(true);
        if (id == _loadId && count.Value is { Total: > ListedMaximum } listed)
        {
            ShowTotal(listed.Total);
        }
    }

    private void ShowTotal(int? total)
    {
        _total = total;
        OnPropertyChanged(nameof(TruncatedHint));
    }

    partial void OnPeriodChanged(DispatchPeriod value)
    {
        if (IsOpen)
        {
            _ = LoadAsync();
        }
    }

    partial void OnSelectedFilterChanged(DispatchFilterOption value)
    {
        OnPropertyChanged(nameof(Current));
        OnPropertyChanged(nameof(EmptyText));
        if (IsOpen && !_opening)
        {
            _ = LoadAsync();
        }
    }

    /// <summary>Die Abfrage der API mit Art, Ergebnis und Zeitraum des Filters.</summary>
    private string Query() => Current switch
    {
        DispatchFilter.Reminder => $"kind=reminder&days={Period.Days}",
        DispatchFilter.Rebook => $"kind=rebook&days={Period.Days}",
        DispatchFilter.Failed => $"result=failed&days={Period.Days}",
        _ => $"days={Period.Days}",
    };

    private string ListPath() => $"api/dispatch-log?{Query()}&limit={ListedMaximum}";

    private string ExportPath(string format) => $"api/dispatch-log/export?{Query()}&format={format}";

    /// <summary>„02.11. 19:09“, im Vorjahr „02.11.25 19:09“.</summary>
    private string When(DateTimeOffset at, int thisYear)
    {
        var local = TimeZoneInfo.ConvertTime(at, _zone);
        return $"{Day(local.DateTime, thisYear)} {DisplayFormats.Time(local.DateTime)}";
    }

    /// <summary>„02.11.“, im Vorjahr „02.11.25“.</summary>
    private static string Day(DateTime local, int thisYear) =>
        local.Year == thisYear ? DisplayFormats.Current.PaddedDayMonth(local) : DisplayFormats.Current.ShortYearDate(local);

    private string Detail(DispatchLogEntryDto entry, int thisYear)
    {
        if (entry.Kind == DispatchKind.Rebook)
        {
            return T(TextKeys.Keys.Reminders.DispatchLog.DetailRebook, new { subject = entry.Subject });
        }

        var channel = entry.Channel switch
        {
            ReminderChannel.Sms => " · SMS",
            ReminderChannel.WhatsApp => " · WhatsApp",
            _ => "",
        };
        if (entry.AppointmentStart is not { } at)
        {
            return T(TextKeys.Keys.Reminders.DispatchLog.DetailReminder, new { subject = entry.Subject }) + channel;
        }

        var local = TimeZoneInfo.ConvertTime(at, _zone);
        var start = $"{Day(local.DateTime, thisYear)}, {DisplayFormats.Time(local.DateTime)}";
        return T(TextKeys.Keys.Reminders.DispatchLog.DetailReminderStart, new { subject = entry.Subject, start }) + channel;
    }
}
