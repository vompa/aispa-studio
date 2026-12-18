using System.Collections.ObjectModel;
using System.Windows.Input;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Eine Charge in den Aufgaben des Lagers.</summary>
public sealed record StockTaskRow(string Material, string BatchText, string PlaceName, string ExpiryText, string DueText, string QuantityText, string ArticleText, ITranslator Texts)
{
    /// <summary>Der Code (Barcode) des Materials, steht vor der Bezeichnung; leer ohne Code.</summary>
    public string Code { get; init; } = "";

    public string Summary => StockFormat.WithCode(Code, BatchText.Length == 0
        ? $"{Material}, {QuantityText}, {PlaceName}, {DueText}"
        : Texts.Translate(TextKeys.Keys.Stock.TaskRow.SummaryWithBatch, new { material = Material, batch = BatchText, quantity = QuantityText, place = PlaceName, due = DueText }), Texts);

    public string WriteOffName => BatchText.Length == 0
        ? Texts.Translate(TextKeys.Keys.Stock.TaskRow.WriteOffName, new { material = Material })
        : Texts.Translate(TextKeys.Keys.Stock.TaskRow.WriteOffNameWithBatch, new { material = Material, batch = BatchText });

    public ICommand? WriteOffCommand { get; init; }

    public override string ToString() => Summary;
}

/// <summary>
/// Aufgaben des Lagers (R05 Slice 112, Ä251): „Bald ablaufend“ nach der Frist des Materials, die Abverkaufsliste daraus und „Abgelaufen“ zum Ausbuchen. Erledigt ist eine Aufgabe, wenn die Charge verbraucht oder
/// ausgebucht ist; einen Haken gibt es nicht. Nur mit ManageLocation; die Listen rechnet die API.
/// </summary>
public sealed partial class StockTasksViewModel : LocalizedViewModel
{
    private readonly StockViewModel _owner;

    internal StockTasksViewModel(StockViewModel owner) : base(owner.PartTranslator) => _owner = owner;

    public ObservableCollection<StockTaskRow> Expiring { get; } = [];

    public ObservableCollection<StockTaskRow> SellOff { get; } = [];

    public ObservableCollection<StockTaskRow> Expired { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoadError))]
    public partial string? LoadError { get; private set; }

    public bool HasLoadError => LoadError is not null;

    public bool HasExpiring => Expiring.Count > 0;

    public bool HasSellOff => SellOff.Count > 0;

    public bool HasExpired => Expired.Count > 0;

    /// <summary>Die Spalte „Code“ steht je Tabelle nur da, wenn eine ihrer Zeilen einen Code hat.</summary>
    public bool HasExpiringCodes => Expiring.Any(r => r.Code.Length > 0);

    public bool HasExpiredCodes => Expired.Any(r => r.Code.Length > 0);

    public bool ShowEmpty => !HasLoadError && !HasExpiring && !HasExpired;

    /// <summary>Wie viele Chargen zu erledigen sind; der Reiter nennt die Zahl.</summary>
    public int OpenCount => Expiring.Count + Expired.Count;

    internal void Apply(StockExpiryTasksDto? tasks)
    {
        LoadError = tasks is null ? T(TextKeys.Keys.Stock.Tasks.LoadError) : null;
        Fill(Expiring, tasks?.Expiring, false);
        Fill(SellOff, tasks?.SellOff, false);
        Fill(Expired, tasks?.Expired, true);
        foreach (var name in new[] { nameof(HasExpiring), nameof(HasSellOff), nameof(HasExpired), nameof(ShowEmpty), nameof(OpenCount), nameof(HasExpiringCodes), nameof(HasExpiredCodes) })
        {
            OnPropertyChanged(name);
        }
        UpdateDocument();
    }

    private void Fill(ObservableCollection<StockTaskRow> rows, IReadOnlyList<StockExpiryTaskDto>? tasks, bool writeOff)
    {
        rows.Clear();
        foreach (var task in tasks ?? [])
        {
            rows.Add(new StockTaskRow(task.ItemName, task.Batch ?? "", task.StoragePlaceName, StockFormat.Date(task.ExpiresOn), Due(task.DaysLeft),
                $"{StockFormat.Quantity(task.Quantity)} {task.Unit}", task.ArticleName is { } article ? $"{article}, {Money.Format(task.SalePrice ?? 0)}" : "", Translator)
            { WriteOffCommand = writeOff ? new AsyncRelayCommand(() => WriteOffAsync(task)) : null, Code = _owner.CodeOf(task.ItemId) });
        }
    }

    private string Due(int daysLeft) => daysLeft switch
    {
        0 => T(TextKeys.Keys.Stock.Tasks.DueToday),
        1 => T(TextKeys.Keys.Stock.Tasks.DueOneDay),
        > 1 => T(TextKeys.Keys.Stock.Tasks.DueDays, new { daysLeft }),
        -1 => T(TextKeys.Keys.Stock.Tasks.OverdueOneDay),
        _ => T(TextKeys.Keys.Stock.Tasks.OverdueDays, new { days = -daysLeft }),
    };

    private Task WriteOffAsync(StockExpiryTaskDto task) =>
        _owner.Overview.WriteOffAsync(new StockBatchDto(task.ItemId, task.ItemName, task.Unit, task.Batch, task.ExpiresOn, task.Quantity, default, true, true, task.StoragePlaceId, task.StoragePlaceName));
}
