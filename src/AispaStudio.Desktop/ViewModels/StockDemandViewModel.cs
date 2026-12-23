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
public sealed record DemandRow(string Material, string OnHandText, string NeededText, string ShortfallText, bool IsShort, string AppointmentsText, string LeftText, string Hint = "")
{
    public bool HasHint => Hint.Length > 0;

    /// <summary>Der Code (Barcode) des Materials, steht vor der Bezeichnung; leer ohne Code.</summary>
    public string Code { get; init; } = "";

    /// <summary>Der Übersetzer für den Namen, den die Zeile selbst zusammensetzt.</summary>
    internal ITranslator Translator { get; init; } = Translations.German;

    /// <summary>Der volle Satz der API zum Hinweis; er hängt am Namen der Zeile für Screenreader.</summary>
    internal string? Message { get; init; }

    public string Summary => StockFormat.WithCode(Code, Translator.Translate(IsShort ? TextKeys.Keys.Stock.Demand.SummaryShort : TextKeys.Keys.Stock.Demand.Summary,
        new { material = Material, onHand = OnHandText, needed = NeededText, shortfall = ShortfallText, appointments = AppointmentsText, left = LeftText }), Translator)
        + (string.IsNullOrEmpty(Message) ? "" : $". {Message}");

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

    /// <summary>Ein sichtbares Laden steht aus. Überholt es ein leises, meldet dieses den Fehler wie das sichtbare.</summary>
    private bool _isLoud;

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

    /// <summary>Die eine Zeile über der Tabelle („2 Hinweise zur Bedarfsprüfung“); die Hinweise selbst stehen als Spalte „Hinweis“ in den Zeilen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasWarnings))]
    public partial string? WarningTitle { get; private set; }

    public bool HasWarnings => WarningTitle is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSummary))]
    public partial string? SummaryText { get; private set; }

    public bool HasSummary => SummaryText is not null;

    public bool HasRows => Rows.Count > 0;

    /// <summary>Die Spalte „Code“ steht nur da, wenn eine Zeile einen Code hat.</summary>
    public bool HasCodes => Rows.Any(r => r.Code.Length > 0);

    [RelayCommand]
    public Task LoadAsync() => LoadAsync(quiet: false);

    /// <param name="quiet">Neuladen im Hintergrund: bei einem Fehler bleibt der alte Stand ohne Fehlerleiste stehen.</param>
    internal async Task LoadAsync(bool quiet)
    {
        if (_owner.Location is not { } location)
        {
            return;
        }

        _isLoud |= !quiet;
        var version = ++_version;
        var today = DateOnly.FromDateTime(_time.GetLocalNow().DateTime);
        var query = string.Create(CultureInfo.InvariantCulture, $"from={today:yyyy-MM-dd}&until={today.AddDays(SelectedPeriod.Days - 1):yyyy-MM-dd}");
        var result = await _owner.Api.GetAsync<StockDemandDto>($"api/stock/locations/{location.Id}/demand?{query}").ConfigureAwait(true);
        if (version != _version)
        {
            return; // Zeitraum oder Standort wurden inzwischen gewechselt; die neuere Antwort gilt.
        }

        var isLoud = _isLoud;
        _isLoud = false;
        if (!isLoud && result.Value is null)
        {
            _owner.MarkRestDue();
            return;
        }

        LoadError = result.Value is null ? result.Error ?? T(TextKeys.Keys.Stock.Demand.LoadError) : null;
        Show(result.Value);
    }

    /// <summary>Beim Standortwechsel: die Zahlen des alten Standorts und seine noch laufende Antwort gelten nicht mehr.</summary>
    internal void Reset()
    {
        _version++;
        _isLoud = false;
        LoadError = null;
        Show(null);
    }

    private void Show(StockDemandDto? demand)
    {
        Rows.Clear();
        foreach (var line in demand?.Lines ?? [])
        {
            Rows.Add(new DemandRow(line.ItemName, Amount(line.OnHand, line), Amount(line.Needed, line), line.Shortfall > 0 ? Amount(line.Shortfall, line) : "", line.Shortfall > 0,
                T(TextKeys.Keys.Stock.Demand.Appointments, new { count = line.Appointments }), T(TextKeys.Keys.Stock.Demand.TreatmentsLeft, new { count = line.TreatmentsLeft }), Hint(line))
            { Translator = Translator, Message = line.Message, Code = _owner.CodeOf(line.ItemId) });
        }

        WarningTitle = demand is { Warnings.Count: > 0 } ? (demand.Warnings.Count == 1 ? T(TextKeys.Keys.Stock.Demand.WarningTitle) : T(TextKeys.Keys.Stock.Demand.WarningTitleMany, new { count = demand.Warnings.Count })) : null;
        SummaryText = demand is null or { Warnings.Count: > 0 } ? null : demand.Appointments switch
        {
            0 => T(TextKeys.Keys.Stock.Demand.SummaryText),
            1 => T(TextKeys.Keys.Stock.Demand.SummaryText2),
            var count => T(TextKeys.Keys.Stock.Demand.SummaryMany, new { count }),
        };
        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(HasCodes));
    }

    /// <summary>Kurzer Text für die Spalte „Hinweis“; der volle Satz der API steht als Name der Zeile.</summary>
    private string Hint(StockDemandLine line) => line.Warning switch
    {
        StockWarningKind.Insufficient => line.ShortFrom is { } from
            ? T(TextKeys.Keys.Stock.Demand.HintShortFrom, new { from = TimeZoneInfo.ConvertTime(from, _time.LocalTimeZone).ToString("dd.MM. HH:mm", CultureInfo.InvariantCulture) })
            : T(TextKeys.Keys.Stock.Demand.HintShort),
        StockWarningKind.BelowMinimum => T(TextKeys.Keys.Stock.Demand.HintBelowMinimum, new { minimum = Amount(line.MinimumQuantity, line) }),
        StockWarningKind.LowCoverage => T(TextKeys.Keys.Stock.Demand.HintLowCoverage),
        _ => "",
    };

    private static string Amount(decimal value, StockDemandLine line) => $"{StockFormat.Quantity(value)} {line.Unit}";

    partial void OnSelectedPeriodChanged(DemandPeriod value) => _ = LoadAsync();
}
