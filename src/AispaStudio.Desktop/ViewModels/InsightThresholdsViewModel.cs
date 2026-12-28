using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Ein Grenzwert in der Seitenleiste: Beschriftung, erlaubter Bereich und wie er aus den Werten gelesen und in sie geschrieben wird.</summary>
public sealed partial class ThresholdRow(
    string label, decimal minimum, decimal maximum, Func<InsightThresholdsDto, int> read, Func<InsightThresholdsDto, int, InsightThresholdsDto> write, ITranslator? translator = null) : ObservableObject
{
    public string Label { get; } = label;

    public decimal Minimum { get; } = minimum;

    public decimal Maximum { get; } = maximum;

    [ObservableProperty]
    public partial decimal? Value { get; set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    partial void OnValueChanged(decimal? value) => Error = null;

    public void Load(InsightThresholdsDto thresholds) => (Value, Error) = (read(thresholds), null);

    /// <summary>Leert das Feld, auch einen stehen gebliebenen unlesbaren Text: Zu ihm gibt es keinen Wert, erst ein Wechsel des Werts schreibt das Feld neu.</summary>
    public void Clear()
    {
        Value ??= Minimum;
        (Value, Error) = (null, null);
    }

    /// <summary>Prüft den Wert am Feld; false mit Fehlertext, wenn er fehlt oder außerhalb des Bereichs liegt.</summary>
    public bool Validate()
    {
        Error = Value is { } value && value == decimal.Truncate(value) && value >= Minimum && value <= Maximum
            ? null
            : (translator ?? Translations.German).Translate(TextKeys.Keys.Insight.Limit.Range, new { minimum = Minimum, maximum = Maximum });
        return Error is null;
    }

    public InsightThresholdsDto WriteTo(InsightThresholdsDto thresholds) => write(thresholds, (int)Value!.Value);
}

/// <summary>
/// Seitenleiste „Grenzwerte“ im Management-Bericht (ADR 0107, T-147): ab welchen Werten „Das fällt auf“ eines Standorts etwas meldet. Die Maske lädt und speichert nur;
/// gerechnet wird in der API. „Abbrechen“ verwirft, nach dem Speichern holt der Bericht seine Zahlen neu.
/// </summary>
public sealed partial class InsightThresholdsViewModel : LocalizedViewModel
{
    private static readonly InsightThresholdsDto Defaults = InsightThresholdsDto.Default;

    private readonly IWorkstationApi _api;
    private LocationDto? _location;
    private bool _loaded;

    /// <summary>Die Werte beim Laden; „Speichern“ gibt es erst, wenn ein Feld davon abweicht.</summary>
    private decimal?[] _saved = [];

    public InsightThresholdsViewModel(IWorkstationApi api, ITranslator? translator = null)
        : base(translator, nameof(SaveDisabledHint))
    {
        _api = api;
        Rows = BuildRows(translator ?? Translations.German);
        foreach (var row in Rows)
        {
            row.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(ThresholdRow.Value))
                {
                    SaveCommand.NotifyCanExecuteChanged();
                }
            };
        }
    }

    /// <summary>Läuft nach dem Speichern: der Bericht lädt neu.</summary>
    public Func<Task>? Saved { get; init; }

    public Action<string>? ShowToast { get; init; }

    /// <summary>Die Ansicht setzt den Fokus in das erste fehlerhafte Feld (masken.md, R8).</summary>
    public event Action<ThresholdRow>? InvalidRowFound;

    public IReadOnlyList<ThresholdRow> Rows { get; }

    private static ThresholdRow[] BuildRows(ITranslator texts) =>
    [
        new(texts.Translate(TextKeys.Keys.Insight.RowLabel.NoShow), 1, 100, t => t.NoShowRatePercent, (t, v) => t with { NoShowRatePercent = v }, texts),
        new(texts.Translate(TextKeys.Keys.Insight.RowLabel.Cancellation), 1, 100, t => t.CancellationRatePercent, (t, v) => t with { CancellationRatePercent = v }, texts),
        new(texts.Translate(TextKeys.Keys.Insight.RowLabel.StaffFloor), 0, 100, t => t.StaffUtilizationFloorPercent, (t, v) => t with { StaffUtilizationFloorPercent = v }, texts),
        new(texts.Translate(TextKeys.Keys.Insight.RowLabel.StaffCeiling), 1, 100, t => t.StaffUtilizationCeilingPercent, (t, v) => t with { StaffUtilizationCeilingPercent = v }, texts),
        new(texts.Translate(TextKeys.Keys.Insight.RowLabel.RoomFloor), 0, 100, t => t.RoomUtilizationFloorPercent, (t, v) => t with { RoomUtilizationFloorPercent = v }, texts),
        new(texts.Translate(TextKeys.Keys.Insight.RowLabel.MarginFloor), 0, 100, t => t.MarginRateFloorPercent, (t, v) => t with { MarginRateFloorPercent = v }, texts),
        new(texts.Translate(TextKeys.Keys.Insight.RowLabel.MarginDrop), 1, 100, t => t.MarginDropPoints, (t, v) => t with { MarginDropPoints = v }, texts),
        new(texts.Translate(TextKeys.Keys.Insight.RowLabel.RevenueDrop), 1, 100, t => t.RevenueDropPercent, (t, v) => t with { RevenueDropPercent = v }, texts),
        new(texts.Translate(TextKeys.Keys.Insight.RowLabel.EmployeeGap), 1, 100, t => t.EmployeeGapPoints, (t, v) => t with { EmployeeGapPoints = v }, texts),
        new(texts.Translate(TextKeys.Keys.Insight.RowLabel.MinShiftHours), 0, 1000, t => t.EmployeeMinShiftHours, (t, v) => t with { EmployeeMinShiftHours = v }, texts),
    ];

    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    /// <summary>Name des Standorts im Kopf der Leiste.</summary>
    [ObservableProperty]
    public partial string? Subtitle { get; private set; }

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool IsBusy { get; private set; }

    private string Route => $"api/reports/locations/{_location!.Id}/insight-thresholds";

    /// <summary>Der Standort des Berichts; wechselt er, schließt die Leiste, damit nie die Werte eines anderen Standorts gespeichert werden.</summary>
    public void SetLocation(LocationDto location)
    {
        if (_location?.Id != location.Id)
        {
            (IsOpen, _loaded) = (false, false);
            ClearRows();
            SaveCommand.NotifyCanExecuteChanged();
            OnPropertyChanged(nameof(SaveDisabledHint));
        }

        _location = location;
        Subtitle = location.Name;
    }

    [RelayCommand]
    private async Task OpenAsync()
    {
        if (_location is not { } location)
        {
            return;
        }

        // Bis die Antwort da ist, und wenn sie ausbleibt, stehen weder verworfene Eingaben noch Werte eines anderen Standorts da.
        ClearRows();
        (IsOpen, Error, _loaded, IsBusy) = (true, null, false, true);
        var result = await _api.GetAsync<InsightThresholdsDto>(Route).ConfigureAwait(true);
        IsBusy = false;
        if (_location.Id != location.Id)
        {
            return;
        }

        if (result.Value is { } thresholds)
        {
            Load(thresholds);
            (_saved, _loaded) = ([.. Rows.Select(row => row.Value)], true);
        }
        else
        {
            Error = result.Error ?? T(TextKeys.Keys.Insight.Thresholds.Error);
        }

        SaveCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(SaveDisabledHint));
    }

    private bool CanSave => _loaded && !IsBusy && !Rows.Select(row => row.Value).SequenceEqual(_saved);

    /// <summary>Warum „Speichern“ gesperrt ist: vor dem Laden fehlen die Werte, danach fehlt eine Änderung.</summary>
    public string SaveDisabledHint => _loaded
        ? T(TextKeys.Keys.Controls.SaveBar.SaveDisabled)
        : T(TextKeys.Keys.Insight.ThresholdsPanel.ThresholdsSave.UiDisabledHintText);

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        Error = null;
        if (Validate() is { } invalid)
        {
            InvalidRowFound?.Invoke(invalid);
            return;
        }

        var input = Rows.Aggregate(Defaults, (thresholds, row) => row.WriteTo(thresholds));
        IsBusy = true;
        var result = await _api.PutAsync<InsightThresholdsDto>(Route, input).ConfigureAwait(true);
        IsBusy = false;
        if (result.Value is null)
        {
            Error = result.Error ?? T(TextKeys.Keys.Insight.Thresholds.Error2);
            return;
        }

        IsOpen = false;
        ShowToast?.Invoke(T(TextKeys.Keys.Insight.Limit.Saved));
        if (Saved is { } saved)
        {
            await saved().ConfigureAwait(true);
        }
    }

    /// <summary>Setzt die Vorgaben in die Felder; gespeichert wird erst mit „Speichern“.</summary>
    [RelayCommand]
    private void UseDefaults() => Load(Defaults);

    [RelayCommand]
    private void Cancel() => IsOpen = false;

    private void Load(InsightThresholdsDto thresholds)
    {
        foreach (var row in Rows)
        {
            row.Load(thresholds);
        }
    }

    private void ClearRows()
    {
        foreach (var row in Rows)
        {
            row.Clear();
        }
    }

    /// <summary>Prüft alle Felder; das erste fehlerhafte oder null.</summary>
    private ThresholdRow? Validate()
    {
        var invalid = Rows.Where(row => !row.Validate()).ToList();
        if (invalid.Count > 0)
        {
            return invalid[0];
        }

        var (floor, ceiling) = (Rows[2], Rows[3]);
        if (floor.Value < ceiling.Value)
        {
            return null;
        }

        floor.Error = T(TextKeys.Keys.Insight.Limit.Crossed);
        return floor;
    }
}
