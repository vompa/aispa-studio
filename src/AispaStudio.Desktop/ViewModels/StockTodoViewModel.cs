using System.Collections.ObjectModel;
using System.Windows.Input;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Ein Punkt in „Was ist zu tun“; der Link führt in den Reiter, in dem man ihn erledigt (ohne das Recht dafür gibt es keinen Link).</summary>
public sealed record StockTodoItem(string Title, string Detail, string? LinkText, ICommand? LinkCommand, IReadOnlyList<string>? ItemLines = null)
{
    /// <summary>Eine Zeile je Eintrag unter dem Titel (zum Beispiel je ablaufende Charge); leer, wenn der Punkt nur eine Einzelheit hat.</summary>
    public IReadOnlyList<string> Lines { get; } = ItemLines ?? [];

    public bool HasLines => Lines.Count > 0;

    public bool HasLink => LinkCommand is not null;

    public bool HasDetail => Detail.Length > 0;

    /// <summary>Der Name für Screenreader: Punkt mit Einzelheiten.</summary>
    public string Summary => string.Join(": ", new[] { Title, Detail, string.Join("; ", Lines) }.Where(t => t.Length > 0));

    public override string ToString() => Summary;
}

/// <summary>Eine Kennzahl-Kachel der Übersicht (Design-Brief 5.5); mit Befehl führt sie an den Ort, an dem man die Zahl bearbeitet.</summary>
public sealed record StockStat(string Label, string Value, string? Hint, StatTileState State, ICommand? Command)
{
    public bool HasCommand => Command is not null;
}

/// <summary>
/// Kennzahlen und „Was ist zu tun“ des Lagers (R07 Slice 143, Ä351; Kacheln seit ADR 0098): die Kacheln (Lagerwert, nachbestellen, unter dem Mindestbestand, ablaufende Chargen, mit ViewFinance der
/// Mehrverbrauch) stehen seit T-109 über jedem Reiter, „Was ist zu tun“ mit den Einzelheiten im Reiter „Zu tun“, alles aus dem Stand, den die Maske ohnehin geladen hat. Nichts wird hier gerechnet, was die API nicht schon liefert.
/// Was ein Recht verlangt, erscheint ohne das Recht nicht: der Bestellvorschlag nur mit ManageLocation, der Sprung zu den Chargen ebenso.
/// </summary>
public sealed partial class StockTodoViewModel : LocalizedViewModel
{
    private const int NamesShown = 3;
    private const int BatchesShown = 5;

    private readonly StockViewModel _owner;
    private bool _expiringRequested;

    internal StockTodoViewModel(StockViewModel owner) : base(owner.PartTranslator) => _owner = owner;

    public ObservableCollection<StockTodoItem> Items { get; } = [];

    /// <summary>Die Kennzahl-Kacheln über „Was ist zu tun“; der Lagerwert gilt für den ganzen Standort, unabhängig vom Lagerort-Filter des Bestands.</summary>
    public ObservableCollection<StockStat> Stats { get; } = [];

    /// <summary>Nichts zu tun, und alles ist geladen; ohne Chargen oder Bestellvorschlag stünde „Nichts zu tun“ zu Unrecht da.</summary>
    public bool IsEmpty => Items.Count == 0 && !HasGaps;

    /// <summary>Die Chargen oder der Bestellvorschlag sind nicht geladen; die Übersicht sagt es, statt Ordnung zu melden.</summary>
    public bool HasGaps => _owner.BatchData is null || (_owner.CanManage && _owner.Orders.HasLoadError);

    /// <summary>Baut Kacheln und Punkte aus dem Stand des Besitzers neu auf (nach jedem Laden).</summary>
    internal void Refresh()
    {
        Items.Clear();
        var overview = _owner.OverviewData;
        AddReorder();
        AddBelowMinimum(overview);
        AddFewTreatments(overview);
        AddExpiring();
        RefreshStats();
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(HasGaps));
    }

    /// <summary>Baut nur die Kacheln neu auf; der Verbrauch lädt nach dem Bestand und meldet sich hier.</summary>
    internal void RefreshStats()
    {
        Stats.Clear();
        var overview = _owner.OverviewData;
        if (overview?.TotalValue is { } total)
        {
            Stats.Add(new StockStat(T(TextKeys.Keys.Stock.Todo.StatValue), Money.Format(total, _owner.Location?.Currency), T(TextKeys.Keys.Stock.Todo.StatValueHint), StatTileState.None, null));
        }
        else if (overview?.MixedCurrencies == true)
        {
            Stats.Add(new StockStat(T(TextKeys.Keys.Stock.Todo.StatValue), "–", T(TextKeys.Keys.Stock.NoPrice), StatTileState.None, null));
        }

        if (_owner.CanManage && !_owner.Orders.HasLoadError)
        {
            Stats.Add(Count(T(TextKeys.Keys.Stock.Todo.StatReorder), _owner.Orders.Suggestions.Count, T(TextKeys.Keys.Stock.Todo.StatReorderHint), new RelayCommand(() => _owner.SetTab(StockTab.Orders))));
        }

        if (overview is not null)
        {
            Stats.Add(Count(T(TextKeys.Keys.Stock.Todo.StatBelowMinimum), overview.Items.Count(i => i.BelowMinimum), null, new RelayCommand(ShowBelowMinimum)));
        }

        if (_owner.BatchData is { } batches)
        {
            Stats.Add(Count(T(TextKeys.Keys.Stock.Todo.StatExpiring), batches.Batches.Count(b => b.ExpiresSoon), null, new RelayCommand(OpenExpiring)));
        }

        if (_owner.CanViewUsage && _owner.Usage.ExcessValueText is { } excess)
        {
            Stats.Add(new StockStat(T(TextKeys.Keys.Stock.Todo.StatExcess), excess, _owner.Usage.ExcessHint ?? _owner.Usage.SelectedPeriod.Label, StatTileState.None, new RelayCommand(() => _owner.SetTab(StockTab.Usage))));
        }
    }

    /// <summary>Eine Zahl, die etwas zu tun bedeutet: ab 1 mit dem Warnzeichen, bei 0 ohne Zeichen (kein „ok“-Zeichen ohne Anlass, Design-Brief 5.8).</summary>
    private static StockStat Count(string label, int count, string? hint, ICommand? command) =>
        new(label, count.ToString(System.Globalization.CultureInfo.CurrentCulture), hint, count > 0 ? StatTileState.Warn : StatTileState.None, command);

    /// <summary>Die Punkte zählen den ganzen Standort; ein vorher gewählter Lagerort und eine Suche im Bestand würden den Link ins Leere führen.</summary>
    private void ShowWholeSite()
    {
        _owner.ScanText = "";
        _owner.SelectedPlace = _owner.PlaceFilter[0];
    }

    /// <summary>Mit dem Recht für den Standort der Reiter „Chargen“; ohne das Recht gibt es ihn nicht, dann holt die Ansicht den Punkt „Chargen laufen bald ab“ in den Blick.</summary>
    private void OpenExpiring()
    {
        if (_owner.CanManage)
        {
            _owner.SetTab(StockTab.Tasks);
            return;
        }

        _owner.SetTab(StockTab.Overview);
        _expiringRequested = true;
        ExpiringRequested?.Invoke();
    }

    /// <summary>Die Ansicht soll den Punkt mit den ablaufenden Chargen ins Bild holen.</summary>
    public event Action? ExpiringRequested;

    /// <summary>Nimmt den offenen Wunsch, die ablaufenden Chargen zu zeigen; eine Ansicht, die erst nach dem Sprung ein Layout hat, fragt hier nach.</summary>
    internal bool TakeExpiringRequest()
    {
        var requested = _expiringRequested;
        _expiringRequested = false;
        return requested;
    }

    private void ShowBelowMinimum()
    {
        ShowWholeSite();
        _owner.SetTab(StockTab.Stock);
        _owner.Overview.OnlyBelow = true;
    }

    private void AddReorder()
    {
        var suggestions = _owner.Orders.Suggestions;
        if (!_owner.CanManage || suggestions.Count == 0)
        {
            return;
        }

        var title = suggestions.Count == 1 ? T(TextKeys.Keys.Stock.Todo.ReorderTitle) : T(TextKeys.Keys.Stock.Todo.ReorderTitleMany, new { count = suggestions.Count });
        Items.Add(new StockTodoItem(title, Names(suggestions.Select(s => s.Material).ToList()), T(TextKeys.Keys.Stock.Todo.ReorderLink), new RelayCommand(() => _owner.SetTab(StockTab.Orders))));
    }

    private void AddBelowMinimum(StockOverviewDto? overview)
    {
        var below = (overview?.Items ?? []).Where(i => i.BelowMinimum).Select(i => i.Name).ToList();
        if (below.Count == 0)
        {
            return;
        }

        var title = below.Count == 1 ? T(TextKeys.Keys.Stock.Todo.BelowTitle) : T(TextKeys.Keys.Stock.Todo.BelowTitleMany, new { count = below.Count });
        Items.Add(new StockTodoItem(title, Names(below), T(TextKeys.Keys.Stock.Todo.StockLink), new RelayCommand(ShowBelowMinimum)));
    }

    private void AddFewTreatments(StockOverviewDto? overview)
    {
        var few = (overview?.Items ?? []).Where(i => StockOverviewViewModel.IsFew(i.TreatmentsCovered)).OrderBy(i => i.TreatmentsCovered).ThenBy(i => i.Name, StringComparer.CurrentCulture).ToList();
        if (few.Count == 0)
        {
            return;
        }

        var title = few.Count == 1 ? T(TextKeys.Keys.Stock.Todo.FewTitle) : T(TextKeys.Keys.Stock.Todo.FewTitleMany, new { count = few.Count });
        Items.Add(new StockTodoItem(title, Names(few.Select(i => $"{i.Name} ({i.TreatmentsCovered})").ToList()), T(TextKeys.Keys.Stock.Todo.StockLink), new RelayCommand(() =>
        {
            ShowWholeSite();
            _owner.SetTab(StockTab.Stock);
        })));
    }

    private void AddExpiring()
    {
        var batches = (_owner.BatchData?.Batches ?? []).Where(b => b.ExpiresSoon).OrderBy(b => b.ExpiresOn).ToList();
        if (batches.Count == 0)
        {
            return;
        }

        var expired = batches.Count(b => b.Expired);
        var title = expired == 0
            ? (batches.Count == 1 ? T(TextKeys.Keys.Stock.Todo.ExpiringTitle) : T(TextKeys.Keys.Stock.Todo.ExpiringTitleMany, new { count = batches.Count }))
            : (batches.Count == 1 ? T(TextKeys.Keys.Stock.Todo.ExpiredTitle) : T(TextKeys.Keys.Stock.Todo.ExpiredTitleMany, new { count = batches.Count }));
        var lines = batches.Take(BatchesShown).Select(BatchLine).ToList();
        if (batches.Count > BatchesShown)
        {
            lines.Add(T(TextKeys.Keys.Stock.Todo.MoreBatches, new { rest = batches.Count - BatchesShown }));
        }

        ICommand? link = _owner.CanManage ? new RelayCommand(() => _owner.SetTab(StockTab.Tasks)) : null;
        Items.Add(new StockTodoItem(title, "", link is null ? null : T(TextKeys.Keys.Stock.Todo.BatchesLink), link, lines));
    }

    /// <summary>Material, Charge, Ablaufdatum und, wenn vorhanden, der Lagerort.</summary>
    private string BatchLine(StockBatchDto batch)
    {
        var item = batch.Batch is null ? batch.ItemName : T(TextKeys.Keys.Stock.Todo.ItemBatch, new { item = batch.ItemName, batch = batch.Batch });
        var line = $"{item}, {StockFormat.Date(batch.ExpiresOn)}";
        return string.IsNullOrEmpty(batch.StoragePlaceName) ? line : $"{line}, {batch.StoragePlaceName}";
    }

    private string Names(List<string> names) =>
        names.Count <= NamesShown ? string.Join(", ", names) : T(TextKeys.Keys.Stock.Todo.AndMore, new { text = string.Join(", ", names.Take(NamesShown)), rest = names.Count - NamesShown });
}
