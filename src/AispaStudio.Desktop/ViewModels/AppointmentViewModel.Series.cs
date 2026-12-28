using System.Collections.ObjectModel;
using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Abstand der Wiederholung in der Auswahl.</summary>
public sealed record SeriesIntervalOption(int Weeks, string Label)
{
    public static IReadOnlyList<SeriesIntervalOption> For(ITranslator? translator = null)
    {
        var text = translator ?? Translations.German;
        return [.. Enumerable.Range(1, 8).Select(w => new SeriesIntervalOption(w, text.Translate(TextKeys.Keys.Appointment.Series.EveryWeeks, new { count = w })))];
    }

    public override string ToString() => Label;
}

/// <summary>Ein Termin der Serien-Vorschau; Konflikte sind zunächst abgewählt.</summary>
public sealed partial class SeriesRowViewModel(SeriesOccurrence occurrence, TimeZoneInfo zone, ITranslator? translator = null)
    : LocalizedViewModel(translator, nameof(StateText))
{
    public SeriesOccurrence Occurrence { get; } = occurrence;

    /// <summary>„Mo. 1.3.2027“: Wochentag und das kurze Datum der Region, Tag und Monat ohne führende Nullen wie im Kurzdatum des Kalenders.</summary>
    public string DateText => $"{DayLayout.ShortWeekday(Occurrence.Date.DayOfWeek)} {DisplayFormats.Current.UnpaddedDate(Occurrence.Date)}";

    public string TimeText => Occurrence.State == SeriesOccurrenceState.Conflict ? "–" : $"{DayLayout.Local(Occurrence.Start, zone):HH:mm}";

    public string Person => Occurrence.EmployeeName ?? "";

    public bool CanTake => Occurrence.State != SeriesOccurrenceState.Conflict;

    public bool IsProblem => Occurrence.State != SeriesOccurrenceState.Free;

    /// <summary>„Andere Zeit: Anna: belegt“.</summary>
    public string StateText => string.Join(" · ", new[]
    {
        Occurrence.State switch
        {
            SeriesOccurrenceState.Free => T(TextKeys.Keys.Appointment.Series.State.Free),
            SeriesOccurrenceState.OtherTime => T(TextKeys.Keys.Appointment.Series.State.OtherTime),
            SeriesOccurrenceState.OtherEmployee => T(TextKeys.Keys.Appointment.Series.State.OtherEmployee),
            SeriesOccurrenceState.OtherTimeAndEmployee => T(TextKeys.Keys.Appointment.Series.State.OtherTimeAndEmployee),
            _ => T(TextKeys.Keys.Appointment.Series.State.NothingFree),
        },
        Occurrence.State == SeriesOccurrenceState.Free ? null : Occurrence.Problem,
    }.Where(p => p is not null));

    [ObservableProperty]
    public partial bool Take { get; set; } = occurrence.State != SeriesOccurrenceState.Conflict;
}

// ---------- Wiederholen: Serie ab diesem Termin, Vorschau mit Konflikten, ab hier stornieren ----------
public partial class AppointmentViewModel
{
    private IReadOnlyList<SeriesIntervalOption>? _intervals;

    public IReadOnlyList<SeriesIntervalOption> Intervals => CachedChoices(ref _intervals, SeriesIntervalOption.For);

    private void RenewIntervals()
    {
        var chosen = PositionOf(_intervals, SeriesInterval, DefaultInterval);
        _intervals = null;
        OnPropertyChanged(nameof(Intervals));
        SeriesInterval = Intervals[chosen];
    }

    /// <summary>Vorgabe des Abstands: alle vier Wochen.</summary>
    private const int DefaultInterval = 3;

    public bool IsSeries => Appointment.SeriesId is not null;

    public string? SeriesText => Series is { } s ? DayLayout.SeriesText(s, Appointment.Start, Zone, Translator) : null;

    public bool CanRepeat => MayBook && SeriesChanged is not null && !IsSeries && !IsGroup
        && Appointment.Status is AppointmentStatus.Booked or AppointmentStatus.CheckedIn or AppointmentStatus.Completed;

    public bool CanCancelFollowing => IsSeries && CanCancel && SeriesChanged is not null;

    public string CancelOneText => IsSeries ? T(TextKeys.Keys.Appointment.View.CancelOneText) : T(TextKeys.Keys.Common.Action.CancelBooking);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowRepeat), nameof(IsEditingCard))]
    public partial bool IsEditingSeries { get; private set; }

    public bool ShowRepeat => CanRepeat && !IsEditingSeries;

    public SeriesIntervalOption SeriesInterval
    {
        get;
        set
        {
            if (SetChoice(ref field, value))
            {
                OnPropertyChanged(nameof(SeriesRuleHint));
            }
        }
    } = SeriesIntervalOption.For(translator)[DefaultInterval];

    /// <summary>„N Wochen nach dem letzten Besuch“ statt fester Wochentag.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SeriesRuleHint))]
    public partial bool AfterLastVisit { get; set; }

    /// <summary>Ende über die Anzahl; sonst über das Datum.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EndByDate))]
    public partial bool EndByCount { get; set; } = true;

    public bool EndByDate
    {
        get => !EndByCount;
        set => EndByCount = !value;
    }

    [ObservableProperty]
    public partial string SeriesCount { get; set; } = "6";

    [ObservableProperty]
    public partial string SeriesUntil { get; set; } = "";

    public string SeriesRuleHint => AfterLastVisit
        ? T(TextKeys.Keys.Appointment.Series.NextOnly, new { count = SeriesInterval.Weeks })
        : T(TextKeys.Keys.Appointment.Series.Weekly, new { weekday = DayLayout.Local(Appointment.Start, Zone).ToString("dddd", DisplayFormats.Names), time = $"{DayLayout.Local(Appointment.Start, Zone):HH:mm}" });

    public ObservableCollection<SeriesRowViewModel> SeriesRows { get; } = [];

    public bool HasSeriesRows => SeriesRows.Count > 0;

    public string CreateSeriesText
    {
        get
        {
            var count = SeriesRows.Count(r => r.Take);
            return T(TextKeys.Keys.Appointment.Series.Create, new { count });
        }
    }

    /// <summary>Namen der Elemente für <see cref="FocusRequested"/>: ohne angekreuzten Termin bekommt der erste Haken den Fokus, ohne Vorschau „Termine prüfen“.</summary>
    public const string SeriesTakeBox = "SeriesTakeBox";

    public const string PreviewSeriesButton = "PreviewSeriesButton";

    [RelayCommand]
    private void EditSeries()
    {
        Error = null;
        SeriesRows.Clear();
        OnSeriesRowsChanged();
        SeriesUntil = DateInputParser.Format(DateOnly.FromDateTime(DayLayout.Local(Appointment.Start, Zone)).AddMonths(6));
        IsEditingSeries = true;
    }

    [RelayCommand]
    private void CancelSeries()
    {
        IsEditingSeries = false;
        SeriesRows.Clear();
        OnSeriesRowsChanged();
    }

    private SeriesInput? Rule()
    {
        int? count = null;
        DateOnly? until = null;
        if (EndByCount)
        {
            if (!int.TryParse(SeriesCount.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n is < 1 or > 52)
            {
                Error = T(TextKeys.Keys.Appointment.View.Error2);
                return null;
            }

            count = n;
        }
        else
        {
            var (endDate, dateError) = DateInputParser.ParseRequired(SeriesUntil, LocalToday, translator: Translator);
            if (endDate is not { } d)
            {
                Error = dateError;
                return null;
            }

            until = d;
        }

        return new SeriesInput(SeriesInterval.Weeks, AfterLastVisit ? SeriesMode.AfterLastVisit : SeriesMode.Weekly, count, until);
    }

    [RelayCommand]
    private async Task PreviewSeriesAsync()
    {
        Error = null;
        if (Rule() is not { } rule)
        {
            return;
        }

        var result = await Api.PostAsync<List<SeriesOccurrence>>($"api/appointments/{Appointment.Id}/series/preview", rule).ConfigureAwait(true);
        if (result.Value is null)
        {
            Error = result.Error;
            return;
        }

        foreach (var row in SeriesRows)
        {
            row.PropertyChanged -= OnRowChanged;
        }

        SeriesRows.Clear();
        foreach (var occurrence in result.Value)
        {
            var row = new SeriesRowViewModel(occurrence, Zone, Translator);
            row.PropertyChanged += OnRowChanged;
            SeriesRows.Add(row);
        }

        if (SeriesRows.Count == 0)
        {
            Error = T(TextKeys.Keys.Appointment.View.Error3);
        }

        OnSeriesRowsChanged();
    }

    private void OnRowChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => OnSeriesRowsChanged();

    private void OnSeriesRowsChanged()
    {
        OnPropertyChanged(nameof(HasSeriesRows));
        OnPropertyChanged(nameof(CreateSeriesText));
    }

    [RelayCommand]
    private async Task CreateSeriesAsync()
    {
        if (Rule() is not { } rule)
        {
            return;
        }

        if (!SeriesRows.Any(r => r.Take))
        {
            Error = T(TextKeys.Keys.Appointment.View.Error4);
            FocusRequested?.Invoke(HasSeriesRows ? SeriesTakeBox : PreviewSeriesButton);
            return;
        }

        var picks = SeriesRows.Where(r => r.Take && r.CanTake).Select(r => new SeriesPick(r.Occurrence.Start, r.Occurrence.EmployeeId)).ToList();
        var result = await Api.PostAsync<SeriesResult>($"api/appointments/{Appointment.Id}/series", new SeriesCreate(rule, picks)).ConfigureAwait(true);
        await SeriesDoneAsync(result).ConfigureAwait(true);
    }

    [RelayCommand]
    private Task CancelFollowingAsync() => CancelFollowingAsync(null);

    // „Diesen und alle folgenden“ mit zurückgebbaren Anzahlungen: eine zweite Rückfrage, weil die erste auch „nur diesen“ anbietet.
    private async Task AskReturnAndCancelFollowingAsync(PaidDepositSummary? paid)
    {
        if (!MayReturnDeposit || paid?.Returnable is not { Count: > 0 } offer)
        {
            await CancelFollowingAsync(null).ConfigureAwait(true);
            return;
        }

        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Appointment.View.Text5), T(TextKeys.Keys.Appointment.DepositReturn.SeriesMessage),
            T(TextKeys.Keys.Appointment.View.Text6), Notice: ReturnNotice(paid), OptionText: ReturnOptionText(offer, paid.Currency))).ConfigureAwait(true);
        if (answer.IsConfirmed)
        {
            await CancelFollowingAsync(answer.Option ? paid : null).ConfigureAwait(true);
        }
    }

    private async Task CancelFollowingAsync(PaidDepositSummary? returnFrom)
    {
        var reason = string.IsNullOrWhiteSpace(CancelReason) ? "An der Rezeption storniert" : CancelReason.Trim();
        var result = await Api.PostAsync<SeriesResult>($"api/appointments/{Appointment.Id}/series/cancel-following",
            new CancelAppointmentRequest(reason)).ConfigureAwait(true);
        var report = returnFrom is null ? null : await ReturnManyAsync(returnFrom, result.Value?.Changed, result.Status).ConfigureAwait(true);
        await SeriesDoneAsync(result).ConfigureAwait(true);
        ShowReturnReport(report);
    }

    private async Task SeriesDoneAsync(ApiResult<SeriesResult> result)
    {
        if (result.Value is null)
        {
            Error = result.Error;
            return;
        }

        IsEditingSeries = false;
        await SeriesChanged!(result.Value).ConfigureAwait(true);
    }
}
