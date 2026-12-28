using System.Collections.ObjectModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Material in der Auswahl der Rückverfolgung.</summary>
public sealed record TraceItemChoice(Guid Id, string Name)
{
    public override string ToString() => Name;
}

/// <summary>Eine Buchung zur Charge.</summary>
public sealed record BatchUsageRow(string AtText, string Location, string KindText, string QuantityText, string Customer, string Detail)
{
    public string Summary => string.Join(", ", new[] { AtText, Location, KindText, QuantityText, Customer, Detail }.Where(p => p.Length > 0));

    public override string ToString() => Summary;
}

/// <summary>
/// Chargen-Rückverfolgung (R05 Slice 123, Ä223) nach <c>BatchTrace.tsx</c>: bei einem Rückruf zeigt sie über alle Standorte, wer Material dieser Charge in einer Behandlung oder beim Kauf bekommen hat.
/// Nur mit ManageLocation, wie im Web; zusammengestellt wird in der API.
/// </summary>
public sealed partial class StockBatchTraceViewModel : LocalizedViewModel, IFocusTarget
{
    private readonly StockViewModel _owner;

    internal StockBatchTraceViewModel(StockViewModel owner) : base(owner.PartTranslator) => _owner = owner;

    public ObservableCollection<TraceItemChoice> Items { get; } = [];

    public ObservableCollection<BatchUsageRow> Rows { get; } = [];

    [ObservableProperty]
    public partial TraceItemChoice? SelectedItem { get; set; }

    [ObservableProperty]
    public partial string Batch { get; set; } = "";

    /// <summary>Namen der Felder (<c>x:Name</c>) für <see cref="FocusTarget"/>: das erste ungültige Feld bekommt nach „Zurückverfolgen“ den Fokus.</summary>
    public const string ItemField = "TraceItemField";

    public const string BatchField = "TraceBatchField";

    [ObservableProperty]
    public partial string? FocusTarget { get; set; }

    /// <summary>Fehler an den Feldern (masken.md, R8); jeder verschwindet mit der nächsten Eingabe im Feld.</summary>
    [ObservableProperty]
    public partial string? ItemError { get; private set; }

    [ObservableProperty]
    public partial string? BatchError { get; private set; }

    partial void OnSelectedItemChanged(TraceItemChoice? value) => ItemError = null;

    partial void OnBatchChanged(string value) => BatchError = null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult))]
    public partial string? ResultText { get; private set; }

    public bool HasResult => ResultText is not null;

    public bool HasRows => Rows.Count > 0;

    public bool ShowNothingBooked => HasResult && !HasRows;

    /// <summary>Übernimmt das Material des Lagers; die gewählte Zeile bleibt, solange es sie noch gibt.</summary>
    internal void RebuildItems(IReadOnlyList<StockItemDto> items)
    {
        var keep = SelectedItem?.Id;
        Items.Clear();
        foreach (var item in items)
        {
            Items.Add(new TraceItemChoice(item.Id, item.Name));
        }

        SelectedItem = Items.FirstOrDefault(i => i.Id == keep);
    }

    [RelayCommand]
    private async Task TraceAsync()
    {
        ItemError = SelectedItem is null ? T(TextKeys.Keys.Stock.BatchTrace.ItemError) : null;
        BatchError = Batch.Trim().Length == 0 ? T(TextKeys.Keys.Stock.BatchTrace.BatchError) : null;
        if (ItemError is not null || BatchError is not null)
        {
            FocusTarget = ItemError is not null ? ItemField : BatchField;
            return;
        }

        var result = await _owner.Api.GetAsync<StockBatchUsageDto>($"api/stock/batch-usage?itemId={SelectedItem!.Id}&batch={Uri.EscapeDataString(Batch.Trim())}").ConfigureAwait(true);
        Error = result.Value is null ? result.Error ?? T(TextKeys.Keys.Stock.BatchTrace.Error) : null;
        Show(result.Value);
    }

    private void Show(StockBatchUsageDto? usage)
    {
        Rows.Clear();
        foreach (var entry in usage?.Entries ?? [])
        {
            Rows.Add(new BatchUsageRow($"{DisplayFormats.Current.ShortYearDate(entry.At.LocalDateTime)} {DisplayFormats.Time(entry.At.LocalDateTime)}", entry.LocationName,
                entry.Kind == StockMovementKind.Consumption ? T(TextKeys.Keys.Stock.Batch.Treatment) : StockFormat.Kind(entry.Kind, Translator), StockFormat.Quantity(entry.Quantity), entry.CustomerName ?? "", entry.Detail ?? ""));
        }

        ResultText = usage is null ? null : Result(usage);
        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(ShowNothingBooked));
    }

    private string Result(StockBatchUsageDto usage)
    {
        var who = usage.Customers == 1 ? T(TextKeys.Keys.Stock.BatchTrace.OneCustomer) : T(TextKeys.Keys.Stock.BatchTrace.Customers, new { customers = usage.Customers });
        return T(TextKeys.Keys.Stock.BatchTrace.Summary, new
        {
            itemName = usage.ItemName,
            batch = usage.Batch,
            received = StockFormat.Quantity(usage.Received),
            unit = usage.Unit,
            used = StockFormat.Quantity(usage.Used),
            who,
        });
    }
}
