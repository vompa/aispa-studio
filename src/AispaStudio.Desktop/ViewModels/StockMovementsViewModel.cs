using System.Collections.ObjectModel;
using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Eine Bewegung in der Liste.</summary>
public sealed record MovementRow(Guid Id, string AtText, string KindText, string Item, string Place, string QuantityText, bool IsNegative, string PriceText, string Detail)
{
    public string Summary => $"{AtText}, {KindText}, {Item}, {QuantityText}";

    public override string ToString() => Summary;
}

/// <summary>
/// Bewegungen (R05 Slice 101) nach <c>StockMovements.tsx</c>: die Bewegungen eines Standorts im gewählten Zeitraum (vorbelegt die letzten 30 Tage), auf Wunsch nur eines Lagerorts.
/// Verbrauch und Verkauf bucht das System selbst; hier stehen sie neben den Buchungen von Hand.
/// </summary>
public sealed partial class StockMovementsViewModel : LocalizedViewModel
{
    private const int ListedMaximum = 1000;

    private readonly StockViewModel _owner;
    private List<StockMovementDto>? _movements;
    private int _version;

    /// <summary>Ein sichtbares Laden steht aus. Überholt es ein leises, meldet dieses den Fehler wie das sichtbare.</summary>
    private bool _isLoud;
    private int? _total;

    internal StockMovementsViewModel(StockViewModel owner, TimeProvider time) : base(owner.PartTranslator, nameof(TruncatedHint))
    {
        _owner = owner;
        var today = DateOnly.FromDateTime(time.GetLocalNow().DateTime);
        From = today.AddDays(-30);
        Until = today;
    }

    public ObservableCollection<MovementRow> Rows { get; } = [];

    [ObservableProperty]
    public partial DateOnly? From { get; set; }

    [ObservableProperty]
    public partial DateOnly? Until { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPeriodError))]
    public partial string? PeriodError { get; private set; }

    public bool HasPeriodError => PeriodError is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoadError))]
    public partial string? LoadError { get; private set; }

    public bool HasLoadError => LoadError is not null;

    [ObservableProperty]
    public partial bool IsLoaded { get; private set; }

    public bool ShowEmpty => IsLoaded && !HasLoadError && Rows.Count == 0;

    /// <summary>Die Spalte „Preis“ hat nur eine Überschrift, wenn die API Preise nennt.</summary>
    public bool ShowPrices => Rows.Any(r => r.PriceText.Length > 0);

    /// <summary>Der Server liefert höchstens 1000 Bewegungen; fehlen welche, nennt die Liste die Gesamtzahl.</summary>
    public string? TruncatedHint => _total is { } total
        ? T(TextKeys.Keys.Stock.Movements.Truncated, new { limit = ListedMaximum.ToString("N0", DisplayFormats.Current.Numbers), total = total.ToString("N0", DisplayFormats.Current.Numbers) })
        : null;

    /// <summary>Lädt die Bewegungen des Zeitraums und des gewählten Lagerorts neu; bei Ende vor Beginn meldet das Feld den Fehler und es geht nichts an die API.</summary>
    [RelayCommand]
    public Task LoadAsync() => LoadAsync(quiet: false);

    /// <param name="quiet">Neuladen im Hintergrund: bei einem Fehler bleibt der alte Stand ohne Fehlerleiste stehen.</param>
    internal async Task LoadAsync(bool quiet)
    {
        if (_owner.Location is not { } location || From is not { } from || Until is not { } until)
        {
            return;
        }

        PeriodError = from > until ? T(TextKeys.Keys.Stock.Movements.PeriodError) : null;
        if (PeriodError is not null)
        {
            return;
        }

        _isLoud |= !quiet;
        var version = ++_version;
        var query = string.Create(CultureInfo.InvariantCulture, $"from={from:yyyy-MM-dd}&until={until:yyyy-MM-dd}");
        if (_owner.PlaceFilterId is { } placeId)
        {
            query += $"&storagePlaceId={placeId}";
        }

        var path = $"api/stock/locations/{location.Id}/movements";
        var result = await _owner.Api.GetAsync<List<StockMovementDto>>($"{path}?{query}").ConfigureAwait(true);
        if (version != _version)
        {
            return; // Zeitraum, Standort oder Lagerort wurden inzwischen gewechselt; die neuere Antwort gilt.
        }

        var isLoud = _isLoud;
        _isLoud = false;
        if (!isLoud && result.Value is null)
        {
            _owner.MarkRestDue();
            return;
        }

        LoadError = result.Value is null ? result.Error ?? T(TextKeys.Keys.Stock.Movements.LoadError) : null;
        _movements = result.Value;
        IsLoaded = true;
        ShowTotal(null);
        Refresh();
        if (result.Value is not { Count: >= ListedMaximum })
        {
            return;
        }

        var count = await _owner.Api.GetAsync<ListCountDto>($"{path}/count?{query}").ConfigureAwait(true);
        if (version == _version && count.Value is { Total: > ListedMaximum } listed)
        {
            ShowTotal(listed.Total);
        }
    }

    private void ShowTotal(int? total)
    {
        _total = total;
        OnPropertyChanged(nameof(TruncatedHint));
    }

    private void Refresh()
    {
        Rows.Clear();
        // Die Bewegung nennt keine Einheit; sie steht am Material der schon geladenen Liste.
        var units = _owner.Items.ToDictionary(i => i.Id, i => i.Unit);
        // Der Server filtert vor der Grenze; ein älterer Server kennt den Parameter nicht und liefert alle Lagerorte.
        foreach (var m in (_movements ?? []).Where(m => _owner.PlaceFilterId is not { } placeId || m.StoragePlaceId == placeId))
        {
            var detail = new[] { m.Reason, m.Batch is null ? null : T(TextKeys.Keys.Stock.Movements.Batch, new { batch = m.Batch }), m.ExpiresOn is { } expires ? T(TextKeys.Keys.Stock.Movements.Expiring, new { date = StockFormat.Date(expires) }) : null,
                m.AppointmentId is null ? null : T(TextKeys.Keys.Stock.Movements.Appointment), m.ReceiptId is null ? null : T(TextKeys.Keys.Stock.Movements.Receipt), m.PurchaseOrderId is null ? null : T(TextKeys.Keys.Stock.Movements.Order) };
            Rows.Add(new MovementRow(m.Id, $"{DisplayFormats.Current.ShortYearDate(m.At.LocalDateTime)} {DisplayFormats.Time(m.At.LocalDateTime)}", StockFormat.Kind(m.Kind, Translator), m.ItemName, m.StoragePlaceName,
                StockFormat.Quantity(m.Quantity, units.GetValueOrDefault(m.ItemId, "")), m.Quantity < 0, StockFormat.Amount(m.UnitCost, _owner.Location?.Currency), string.Join(", ", detail.Where(d => !string.IsNullOrEmpty(d)))));
        }

        OnPropertyChanged(nameof(ShowEmpty));
        OnPropertyChanged(nameof(ShowPrices));
    }

    partial void OnFromChanged(DateOnly? value) => _ = LoadAsync();

    partial void OnUntilChanged(DateOnly? value) => _ = LoadAsync();
}
