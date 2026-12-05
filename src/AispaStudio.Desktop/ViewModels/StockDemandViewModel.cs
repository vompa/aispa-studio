using System.Collections.ObjectModel;
using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Zeitraum der Bedarfsprüfung.</summary>
public sealed record DemandPeriod(int Days, string Label)
{
    public override string ToString() => Label;
}

/// <summary>Bedarf eines Materials im Zeitraum; alle Zahlen stammen aus der API.</summary>
public sealed record DemandRow(string Material, string OnHandText, string NeededText, string ShortfallText, bool IsShort, string AppointmentsText, string LeftText)
{
    /// <summary>Der Übersetzer für den Namen, den die Zeile selbst zusammensetzt.</summary>
    internal ITranslator Translator { get; init; } = Translations.German;

    public string Summary => Translator.Translate(IsShort ? TextKeys.Keys.Stock.Demand.SummaryShort : TextKeys.Keys.Stock.Demand.Summary,
        new { material = Material, onHand = OnHandText, needed = NeededText, shortfall = ShortfallText, appointments = AppointmentsText, left = LeftText });

    public override string ToString() => Summary;
}

/// <summary>
/// Bedarfsprüfung (R05 Slice 123, Ä223) nach <c>StockDemand.tsx</c>: reicht der Bestand für die gebuchten, offenen Termine des Zeitraums? Rechnet in der API und bucht nichts.
/// </summary>
public sealed partial class StockDemandViewModel : LocalizedViewModel
{
    private readonly StockViewModel _owner;
    private readonly TimeProvider _time;
    private int _version;

    internal StockDemandViewModel(StockViewModel owner, TimeProvider time) : base(owner.PartTranslator)
    {
        _owner = owner;
        _time = time;
        Periods = [new(1, T(TextKeys.Keys.Stock.Demand.Today)), NextDays(7), NextDays(14)];
        SelectedPeriod = Periods[1];
    }

    public IReadOnlyList<DemandPeriod> Periods { get; }

    private DemandPeriod NextDays(int days) => new(days, T(TextKeys.Keys.Stock.Demand.NextDays, new { count = days }));

    public ObservableCollection<DemandRow> Rows { get; } = [];

    [ObservableProperty]
    public partial DemandPeriod SelectedPeriod { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoadError))]
    public partial string? LoadError { get; private set; }

    public bool HasLoadError => LoadError is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasWarnings))]
    public partial string? WarningText { get; private set; }

    public bool HasWarnings => WarningText is not null;

    /// <summary>Die eine Zeile über den Hinweisen („2 Hinweise zur Bedarfsprüfung“); die Hinweise selbst stehen aufgeklappt darunter, nicht als Textwand.</summary>
    [ObservableProperty]
    public partial string? WarningTitle { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSummary))]
    public partial string? SummaryText { get; private set; }

    public bool HasSummary => SummaryText is not null;

    public bool HasRows => Rows.Count > 0;

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (_owner.Location is not { } location)
        {
            return;
        }

        var version = ++_version;
        var today = DateOnly.FromDateTime(_time.GetLocalNow().DateTime);
        var query = string.Create(CultureInfo.InvariantCulture, $"from={today:yyyy-MM-dd}&until={today.AddDays(SelectedPeriod.Days - 1):yyyy-MM-dd}");
        var result = await _owner.Api.GetAsync<StockDemandDto>($"api/stock/locations/{location.Id}/demand?{query}").ConfigureAwait(true);
        if (version != _version)
        {
            return; // Zeitraum oder Standort wurden inzwischen gewechselt; die neuere Antwort gilt.
        }

        LoadError = result.Value is null ? result.Error ?? T(TextKeys.Keys.Stock.Demand.LoadError) : null;
        Show(result.Value);
    }

    /// <summary>Beim Standortwechsel: die Zahlen des alten Standorts und seine noch laufende Antwort gelten nicht mehr.</summary>
    internal void Reset()
    {
        _version++;
        LoadError = null;
        Show(null);
    }

    private void Show(StockDemandDto? demand)
    {
        Rows.Clear();
        foreach (var line in demand?.Lines ?? [])
        {
            Rows.Add(new DemandRow(line.ItemName, Amount(line.OnHand, line), Amount(line.Needed, line), line.Shortfall > 0 ? Amount(line.Shortfall, line) : "", line.Shortfall > 0,
                T(TextKeys.Keys.Stock.Demand.Appointments, new { count = line.Appointments }), T(TextKeys.Keys.Stock.Demand.TreatmentsLeft, new { count = line.TreatmentsLeft }))
            { Translator = Translator });
        }

        WarningText = demand is { Warnings.Count: > 0 } ? string.Join(Environment.NewLine, demand.Warnings.Select(w => w.Message)) : null;
        WarningTitle = demand is { Warnings.Count: > 0 } ? (demand.Warnings.Count == 1 ? T(TextKeys.Keys.Stock.Demand.WarningTitle) : T(TextKeys.Keys.Stock.Demand.WarningTitleMany, new { count = demand.Warnings.Count })) : null;
        SummaryText = demand is null or { Warnings.Count: > 0 } ? null : demand.Appointments switch
        {
            0 => T(TextKeys.Keys.Stock.Demand.SummaryText),
            1 => T(TextKeys.Keys.Stock.Demand.SummaryText2),
            var count => T(TextKeys.Keys.Stock.Demand.SummaryMany, new { count }),
        };
        OnPropertyChanged(nameof(HasRows));
    }

    private static string Amount(decimal value, StockDemandLine line) => $"{StockFormat.Quantity(value)} {line.Unit}";

    partial void OnSelectedPeriodChanged(DemandPeriod value) => _ = LoadAsync();
}
