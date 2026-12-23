using System.Collections.ObjectModel;
using System.Windows.Input;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Eine Zeile der Bestandsliste, aus der Standortsumme oder aus der Liste eines Lagerorts.</summary>
public sealed record StockRow(Guid ItemId, string Name, string Unit, decimal Quantity, string QuantityText, string MinimumText, string PlannedText, string OnOrderText,
    string SuggestedText, string ExpiryText, string ValueText, bool Below, bool Expired, string PlacesText)
{
    /// <summary>Trennt in <see cref="PlacesText"/> die Lagerorte.</summary>
    internal const string PlaceSeparator = " · ";

    public bool HasPlaces => PlacesText.Length > 0;

    /// <summary>Zeigen beide Zeilen dasselbe? Listen vergleicht ein Record nur nach Referenz, und die Befehle hängen allein am Material.</summary>
    internal bool Shows(StockRow other) =>
        this with { PlaceLines = other.PlaceLines, Details = other.Details, BookCommand = other.BookCommand, RefillCommand = other.RefillCommand, ChangeCommand = other.ChangeCommand } == other
        && PlaceLines.SequenceEqual(other.PlaceLines) && Details.SequenceEqual(other.Details);

    /// <summary>Der Code (Barcode) des Materials, steht vor der Bezeichnung; leer ohne Code.</summary>
    public string Code { get; init; } = "";

    /// <summary>Die Mengen je Lagerort für die Detailleiste, ein Eintrag je Ort; leer bei nur einem Lagerort.</summary>
    public IReadOnlyList<StockPlaceLine> PlaceLines { get; init; } = [];

    public bool HasPlaceLines => PlaceLines.Count > 0;

    /// <summary>Verbrauch geplant, Bestellt und Bestellvorschlag gelten nur für den Standort, nicht für einen einzelnen Lagerort.</summary>
    public bool SiteColumns { get; init; }

    /// <summary>Der Übersetzer für die Texte, die die Zeile selbst berechnet.</summary>
    internal ITranslator Translator { get; init; } = Translations.German;

    public bool CanBook { get; init; }

    public bool CanRefill { get; init; }

    public bool CanChange { get; init; }

    /// <summary>„133 Behandlungen“: so weit reicht der Bestand laut Richtwert des Materials; leer ohne Richtwert.</summary>
    public string ReachText { get; init; } = "";

    /// <summary>Der Chip der Zeile: „abgelaufen“, „nachbestellen“ (unter Mindestbestand oder nur noch für wenige Behandlungen) oder leer.</summary>
    public string StatusText { get; init; } = "";

    public bool HasStatus => StatusText.Length > 0;

    /// <summary>„600 ml unter dem Mindestbestand“ in der Detailleiste; leer, wenn nichts fehlt.</summary>
    public string ShortfallText { get; init; } = "";

    public bool HasShortfall => ShortfallText.Length > 0;

    /// <summary>Die erste Zeile der Detailleiste: der Gesamtbestand des Standorts, bei gewähltem Lagerort dessen Bestand, mit Einheit.</summary>
    public string StockLine => Translator.Translate(SiteColumns ? TextKeys.Keys.Stock.Overview.DetailTotal : TextKeys.Keys.Stock.Overview.DetailAtPlace, new { quantity = QuantityText, unit = Unit });

    /// <summary>Die Beschriftung des Gesamtbestands in der Detailleiste: „Gesamtbestand“ für den Standort, „Bestand am Lagerort“ bei gewähltem Lagerort.</summary>
    public string StockLabel => Translator.Translate(SiteColumns ? TextKeys.Keys.Stock.Overview.DetailTotalLabel : TextKeys.Keys.Stock.Overview.DetailAtPlaceLabel);

    /// <summary>Der Bestand mit Einheit als großer Wert der Detailleiste, z. B. „2.500 ml“.</summary>
    public string StockValue => $"{QuantityText} {Unit}";

    /// <summary>Der Balken gegen den Mindestbestand: voll bei dem Doppelten des Mindestbestands; ohne Mindestbestand gibt es keinen Balken.</summary>
    public double Fill { get; init; }

    public bool HasBar { get; init; }

    /// <summary>Die übrigen Werte der Zeile für die Detailleiste; leere Werte fehlen.</summary>
    public IReadOnlyList<StockDetailLine> Details { get; init; } = [];

    public string ChangeName => Translator.Translate(TextKeys.Keys.Stock.Overview.ChangeName, new { name = Name });

    /// <summary>Lädt das Material ins Formular „Material ändern“.</summary>
    public ICommand? ChangeCommand { get; init; }

    public string BookName => Translator.Translate(TextKeys.Keys.Stock.Overview.BookName, new { name = Name });

    public string RefillName => Translator.Translate(TextKeys.Keys.Stock.Overview.RefillName, new { name = Name });

    /// <summary>Öffnet die Leiste „Bewegung buchen“ für dieses Material.</summary>
    public ICommand? BookCommand { get; init; }

    /// <summary>Öffnet die Leiste im Reiter „Nachfüllen“ (nur bei gewähltem Lagerort außer dem Hauptlager).</summary>
    public ICommand? RefillCommand { get; init; }

    /// <summary>Setzt Chip, Balken, „Reicht für“ und die Werte der Detailleiste aus Mindestbestand und Richtwert der Behandlungen.</summary>
    internal StockRow WithDisplay(decimal minimum, int? treatments, ITranslator translator)
    {
        var status = Expired ? "abgelaufen" : Below || StockOverviewViewModel.IsFew(treatments) ? "nachbestellen" : "";
        string Label(string key) => translator.Translate(key);
        var reach = StockOverviewViewModel.Reach(treatments, translator);
        StockDetailLine[] lines =
        [
            new(Label(TextKeys.Keys.Stock.Overview.DetailReach), reach),
            new(Label(TextKeys.Keys.Stock.Overview.DetailMinimum), MinimumText),
            new(Label(TextKeys.Keys.Stock.Overview.DetailPlanned), PlannedText), new(Label(TextKeys.Keys.Stock.Overview.DetailOnOrder), OnOrderText),
            new(Label(TextKeys.Keys.Stock.Overview.DetailSuggested), SuggestedText), new(Label(TextKeys.Keys.Stock.Overview.DetailExpiry), ExpiryText),
            new(Label(TextKeys.Keys.Stock.Overview.DetailValue), ValueText),
        ];
        return this with
        {
            Translator = translator,
            ReachText = reach,
            StatusText = status,
            ShortfallText = Below && minimum > Quantity
                ? translator.Translate(TextKeys.Keys.Stock.Overview.DetailShortfall, new { quantity = StockFormat.Quantity(minimum - Quantity), unit = Unit })
                : "",
            HasBar = minimum > 0,
            Fill = minimum > 0 ? Math.Min(1d, (double)(Quantity / (2 * minimum))) : 0,
            Details = [.. lines.Where(l => l.Value.Length > 0)],
        };
    }

    /// <summary>Der Name für Screenreader: Material mit Bestand und Hinweisen.</summary>
    public string Summary => string.Join(", ", new[]
    {
        StockFormat.WithCode(Code, $"{Name}, {QuantityText} {Unit}", Translator),
        ReachText.Length > 0 ? Translator.Translate(TextKeys.Keys.Stock.Overview.SummaryReach, new { reach = ReachText }) : null,
        Below ? Translator.Translate(TextKeys.Keys.Stock.Overview.SummaryBelow) : null,
        Expired ? Translator.Translate(TextKeys.Keys.Stock.Overview.SummaryExpired) : null,
        HasStatus && !Expired ? StatusText : null,
    }.OfType<string>());

    public override string ToString() => Summary;
}

/// <summary>Die Menge eines Materials an einem Lagerort, eine Zeile der Liste „Lagerorte“ in der Detailleiste.</summary>
public sealed record StockPlaceLine(string Name, string Quantity)
{
    /// <summary>Der Name für Screenreader: „Hauptlager 2.437 ml“.</summary>
    public string Summary => $"{Name} {Quantity}";

    public override string ToString() => Summary;
}

/// <summary>Ein Wert in der Detailleiste einer Bestandszeile: Beschriftung links, Wert rechts.</summary>
public sealed record StockDetailLine(string Label, string Value)
{
    /// <summary>Der Name für Screenreader: „Mindestbestand 2“.</summary>
    public string Summary => $"{Label} {Value}";

    public override string ToString() => Summary;
}

/// <summary>
/// Reiter „Bestand“ (R05 Slice 101, R07 Slice 143) nach <c>StockOverview.tsx</c>: Liste mit vier Spalten (Material, Bestand mit Balken, „Reicht für“, Status-Chip), Suche und „Nur unter Minimum“;
/// die übrigen Werte einer Zeile stehen in der Detailleiste. Bei „Alle Lagerorte“ ist der Bestand die Summe des Standorts (mit Verbrauch geplant, Bestellt und Bestellvorschlag); bei einem Lagerort nur
/// dessen Bestand, Mindestmenge und Wert. Die Maske zeigt nur an; gerechnet wird in der API. Die Übersicht („Was ist zu tun“) steht in <see cref="StockTodoViewModel"/>.
/// </summary>
public sealed partial class StockOverviewViewModel : LocalizedViewModel
{
    /// <summary>Bis zu dieser Zahl an Behandlungen gilt ein Material als „nur noch für wenige Behandlungen“.</summary>
    internal const int FewTreatments = 5;

    private readonly StockViewModel _owner;
    private List<StockRow> _all = [];
    private bool _filtering;

    internal StockOverviewViewModel(StockViewModel owner) : base(owner.PartTranslator, nameof(CountText), nameof(EmptyText))
    {
        _owner = owner;
        ValueNote = T(TextKeys.Keys.Stock.Overview.ValueNoteSite);
    }

    public ObservableCollection<StockRow> Rows { get; } = [];

    /// <summary>Die gewählte Zeile; ein Sprung aus Kalender oder Assistent wählt hier das Material.</summary>
    public StockRow? SelectedRow
    {
        get;
        set
        {
            // Beim Abgleichen meldet die Liste kurz „nichts gewählt“; die Detailleiste behält so ihren Inhalt und den Fokus.
            if ((_filtering && value is null) || !SetProperty(ref field, value))
            {
                return;
            }

            OnPropertyChanged(nameof(HasSelection));
            OnPropertyChanged(nameof(DetailTitle));
            CloseDetailWithoutSelection();
        }
    }

    public bool HasSelection => SelectedRow is not null;

    /// <summary>Titel der Detailleiste: das gewählte Material.</summary>
    public string DetailTitle => SelectedRow?.Name ?? "";

    /// <summary>Doppelklick oder Enter hat die Detailleiste verlangt: der Fokus gehört in sie, auch wenn sie schon offen ist.</summary>
    public event Action? DetailRequested;

    /// <summary>Kreuz oder Esc hat die Detailleiste geschlossen: der Fokus gehört zurück auf die Zeile.</summary>
    public event Action? DetailClosed;

    /// <summary>Eine Leiste, die aus der Detailleiste geöffnet war, ist zu: der Fokus gehört auf die Zeile, wenn er nicht schon woanders steht.</summary>
    public event Action? RowReturnRequested;

    /// <summary>Ein Sprung aus Kalender, Assistent oder Scanner hat eine Zeile gewählt: sie gehört ins Bild.</summary>
    public event Action? RowSelected;

    /// <summary>Um das Abgleichen der Zeilen: Die Ansicht merkt sich, ob der Fokus in der Liste steht, und setzt ihn danach wieder.</summary>
    public event Action? RowsChanging;

    public event Action? RowsChanged;

    internal void RequestRowReturn() => RowReturnRequested?.Invoke();

    [ObservableProperty]
    public partial string Search { get; set; } = "";

    [ObservableProperty]
    public partial bool OnlyBelow { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasValue))]
    public partial string ValueText { get; private set; } = "";

    /// <summary>Der Lagerwert steht nur da, wenn die API ihn nennt.</summary>
    public bool HasValue => ValueText.Length > 0;

    [ObservableProperty]
    public partial string ValueNote { get; private set; }

    /// <summary>Ein Lagerort ist gewählt: „Verbrauch geplant“, „Bestellt“ und „Bestellvorschlag“ gelten nur für den Standort und entfallen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSiteColumns), nameof(ShowRefill))]
    public partial bool PlaceView { get; private set; }

    public bool ShowSiteColumns => !PlaceView;

    public bool CanBook => _owner.CanBook;

    public bool CanManage => _owner.CanManage;

    public bool IsDetailOpen => _owner.IsDetailOpen;

    /// <summary>Die Liste ist zu schmal für alle Spalten in voller Breite; die Ansicht misst das.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowReach))]
    public partial bool IsNarrow { get; set; }

    /// <summary>„Reicht für“ weicht, solange das Detail offen neben einer schmalen Liste steht (T-304); der Wert steht dann im Detail.</summary>
    public bool ShowReach => !(IsNarrow && IsDetailOpen);

    internal void NotifyDetailChanged()
    {
        OnPropertyChanged(nameof(IsDetailOpen));
        OnPropertyChanged(nameof(ShowReach));
    }

    /// <summary>Nachfüllen gibt es bei gewähltem Lagerort außer dem Hauptlager.</summary>
    public bool ShowRefill => CanBook && PlaceView && _owner.PlaceFilterId != _owner.MainPlace?.Id;

    public bool ShowEmpty => Rows.Count == 0;

    /// <summary>Suche oder „Nur unter Minimum“ schränken die Liste ein. Standort und Lagerort bestimmen die Daten und sind der Rahmen, kein Filter.</summary>
    public bool HasFilter => Search.Trim().Length > 0 || OnlyBelow;

    /// <summary>Die Zählzeile steht erst da, wenn es am Standort bzw. Lagerort Material gibt.</summary>
    public bool HasItems => _all.Count > 0;

    /// <summary>Zählzeile über der Liste: ohne Suche und Filter die Zahl der Materialien am Standort bzw. Lagerort, sonst „x von y“.</summary>
    public string CountText => ListCountText(TextKeys.Keys.Stock.Overview.Count, TextKeys.Keys.Stock.Overview.CountFiltered, Rows.Count, _all.Count, HasFilter);

    /// <summary>Leerzustand: Blenden Suche oder Filter alles aus, sagt der Text das; sonst gibt es noch kein Material.</summary>
    public string EmptyText => HasFilter && HasItems ? T(TextKeys.Keys.Stock.Overview.EmptyFiltered) : T(TextKeys.Keys.Stock.Overview.TextBlock6.Text);

    /// <summary>Die Ansicht setzt nach „Zurücksetzen“ den Fokus in das Suchfeld im Kopf des Lagers.</summary>
    public event Action? FiltersReset;

    /// <summary>Leert das Suchfeld im Kopf und „Nur unter Minimum“; Lagerort, Auswahl und Detailleiste bleiben.</summary>
    [RelayCommand]
    private void ResetFilters()
    {
        _owner.ScanText = "";
        Search = "";
        OnlyBelow = false;
        FiltersReset?.Invoke();
    }

    /// <summary>Die Spalte „Code“ steht nur da, wenn ein Material der Liste einen Code hat; Suche und Filter ändern daran nichts, damit die Spalte beim Tippen nicht springt.</summary>
    public bool HasCodes => _all.Any(r => r.Code.Length > 0);

    /// <summary>„Material anlegen“ steht fest über der Liste (ADR 0099), nur mit dem Recht auf den Katalog.</summary>
    public bool CanCreate => _owner.CanCatalog;

    /// <summary>Öffnet die Leiste „Material anlegen“ mit dem Fokus auf der Bezeichnung.</summary>
    [RelayCommand]
    private Task NewItemAsync() => _owner.StartNewItemAsync();

    /// <summary>Baut die Zeilen aus dem Stand des Besitzers neu auf (nach dem Laden, nach jeder Buchung, beim Wechsel des Lagerorts).</summary>
    internal void Refresh()
    {
        var overview = _owner.OverviewData;
        var placeId = _owner.PlaceFilterId;
        PlaceView = placeId is not null;
        OnPropertyChanged(nameof(CanBook));
        OnPropertyChanged(nameof(CanManage));
        if (overview is null)
        {
            _all = [];
            ApplyFilter();
            return;
        }

        var batches = _owner.BatchData;
        bool ExpiredIn(Guid itemId) => batches?.Batches.Any(b => b.ItemId == itemId && b.Expired && (placeId is null || b.StoragePlaceId == placeId)) ?? false;
        if (placeId is not null)
        {
            var canRefill = _owner.CanBook && placeId != _owner.MainPlace?.Id;
            _all = [.. (_owner.LevelData?.Items ?? []).Select(l => new StockRow(l.ItemId, l.Name, l.Unit, l.Quantity, StockFormat.Quantity(l.Quantity),
                l.MinimumQuantity is { } minimum ? StockFormat.Quantity(minimum, l.Unit) : "", "", "", "", l.NextExpiry is { } next ? StockFormat.Date(next) : "",
                StockFormat.Amount(l.Value), l.BelowMinimum, ExpiredIn(l.ItemId), "") { BookCommand = BookCommandFor(l.ItemId), RefillCommand = RefillCommandFor(l.ItemId), CanBook = _owner.CanBook, CanRefill = canRefill, CanChange = _owner.CanCatalog, ChangeCommand = ChangeCommandFor(l.ItemId), Code = _owner.CodeOf(l.ItemId) }
                .WithDisplay(l.MinimumQuantity ?? 0, l.TreatmentsCovered, Translator))];
            ValueText = StockFormat.Amount(_owner.LevelData?.TotalValue);
            ValueNote = T(TextKeys.Keys.Stock.Overview.ValueNote);
        }
        else
        {
            var names = _owner.Places.ToDictionary(p => p.Id, p => p.Name);
            var several = _owner.Places.Count > 1;
            _all = [.. overview.Items.Select(i => new StockRow(i.ItemId, i.Name, i.Unit, i.Quantity, StockFormat.Quantity(i.Quantity), StockFormat.Quantity(i.MinimumQuantity, i.Unit),
                StockFormat.Quantity(i.PlannedUse, i.Unit), i.OnOrder != 0 ? StockFormat.Quantity(i.OnOrder, i.Unit) : "", i.Suggested > 0 ? StockFormat.Quantity(i.Suggested, i.Unit) : "",
                i.NextExpiry is { } next ? StockFormat.Date(next) : "", StockFormat.Amount(i.Value), i.BelowMinimum, ExpiredIn(i.ItemId),
                several ? string.Join(StockRow.PlaceSeparator, (i.Places ?? []).Select(p => $"{names.GetValueOrDefault(p.StoragePlaceId, "")}: {StockFormat.Quantity(p.Quantity, i.Unit)}")) : "")
                { PlaceLines = several ? [.. (i.Places ?? []).Select(p => new StockPlaceLine(names.GetValueOrDefault(p.StoragePlaceId, ""), StockFormat.Quantity(p.Quantity, i.Unit)))] : [],
                    BookCommand = BookCommandFor(i.ItemId), RefillCommand = RefillCommandFor(i.ItemId), SiteColumns = true, CanBook = _owner.CanBook, CanChange = _owner.CanCatalog,
                    ChangeCommand = ChangeCommandFor(i.ItemId), Code = _owner.CodeOf(i.ItemId) }.WithDisplay(i.MinimumQuantity, i.TreatmentsCovered, Translator))];
            ValueText = StockFormat.Amount(overview.TotalValue);
            ValueNote = T(TextKeys.Keys.Stock.Overview.ValueNote2);
        }

        OnPropertyChanged(nameof(ShowRefill));
        ApplyFilter();
    }

    /// <summary>
    /// Wählt das Material in der Liste (Sprung aus Kalender, Assistent oder Scanner) und öffnet seine Detailleiste; das Suchfeld wird dafür geleert.
    /// Ohne <paramref name="openDetail"/> wird nur gewählt.
    /// </summary>
    internal void Select(Guid itemId, bool openDetail = true)
    {
        _owner.ScanText = "";
        Search = "";
        OnlyBelow = false;
        SelectedRow = Rows.FirstOrDefault(r => r.ItemId == itemId);
        RowSelected?.Invoke();
        if (openDetail && SelectedRow is not null)
        {
            _owner.IsDetailOpen = true;
        }
    }

    /// <summary>Öffnet die Detailleiste der gewählten Zeile; falsch, wenn keine gewählt ist. Solange sie offen ist, folgt sie der Auswahl.</summary>
    public bool OpenSelected()
    {
        if (SelectedRow is null)
        {
            return false;
        }

        _owner.IsDetailOpen = true;
        if (_owner.IsDetailOpen)
        {
            RequestDetailFocus();
        }

        return true;
    }

    /// <summary>Die Ansicht soll den Fokus in die Detailleiste setzen.</summary>
    internal void RequestDetailFocus() => DetailRequested?.Invoke();

    private void ApplyFilter()
    {
        var selected = SelectedRow?.ItemId;
        var text = Search.Trim();
        RowsChanging?.Invoke();
        _filtering = true;
        Reconcile([.. _all.Where(r => r.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase) && (!OnlyBelow || r.Below))]);
        _filtering = false;
        SelectedRow = Rows.FirstOrDefault(r => r.ItemId == selected);
        OnPropertyChanged(nameof(SelectedRow)); // Auch ohne Änderung: die Liste hat ihre Auswahl beim Abgleichen vielleicht verloren.
        RowsChanged?.Invoke();
        OnPropertyChanged(nameof(ShowEmpty));
        OnPropertyChanged(nameof(HasCodes));
        OnPropertyChanged(nameof(HasFilter));
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(EmptyText));
    }

    /// <summary>Unveränderte Zeilen bleiben dieselben und behalten den Fokus.</summary>
    private void Reconcile(List<StockRow> rows)
    {
        var ids = rows.Select(r => r.ItemId).ToHashSet();
        for (var i = Rows.Count - 1; i >= 0; i--)
        {
            if (!ids.Contains(Rows[i].ItemId))
            {
                Rows.RemoveAt(i);
            }
        }

        for (var i = 0; i < rows.Count; i++)
        {
            var known = i;
            while (known < Rows.Count && Rows[known].ItemId != rows[i].ItemId)
            {
                known++;
            }

            if (known == Rows.Count)
            {
                Rows.Insert(i, rows[i]);
                continue;
            }

            if (known != i)
            {
                Rows.Move(known, i);
            }

            if (!Rows[i].Shows(rows[i]))
            {
                Rows[i] = rows[i];
            }
        }
    }

    /// <summary>Kreuz oder Esc: schließt die Detailleiste, die Zeile bleibt gewählt.</summary>
    [RelayCommand]
    private void CloseDetail()
    {
        _owner.IsDetailOpen = false;
        DetailClosed?.Invoke();
    }

    private void CloseDetailWithoutSelection()
    {
        if (SelectedRow is null)
        {
            _owner.IsDetailOpen = false;
        }
    }

    partial void OnSearchChanged(string value) => ApplyFilter();

    partial void OnOnlyBelowChanged(bool value) => ApplyFilter();

    private RelayCommand BookCommandFor(Guid itemId) => new(() => Book(itemId));

    private RelayCommand RefillCommandFor(Guid itemId) => new(() => Refill(itemId));

    private AsyncRelayCommand ChangeCommandFor(Guid itemId) => new(() => ChangeAsync(itemId));

    internal static string Reach(int? treatments, ITranslator translator) =>
        treatments is { } count ? translator.Translate(TextKeys.Keys.Stock.Overview.Reach, new { count }) : "";

    /// <summary>Das Material reicht laut Richtwert nur noch für wenige Behandlungen.</summary>
    internal static bool IsFew(int? treatments) => treatments is { } count && count <= FewTreatments;

    /// <summary>„Material ändern“: eigene Eingaben in der offenen Leiste werden vorher nachgefragt.</summary>
    public async Task ChangeAsync(Guid itemId)
    {
        if (_owner.Items.FirstOrDefault(i => i.Id == itemId) is not { } item)
        {
            return;
        }

        if (await _owner.LeaveSidePanelAsync().ConfigureAwait(true))
        {
            _owner.ItemForm.Edit(item);
            if (_owner.TakeBarcodeToAssign() is { } code)
            {
                _owner.ItemForm.Barcode = code;
            }
        }
    }

    /// <summary>Die Leiste „Bewegung buchen“ für dieses Material.</summary>
    public void Book(Guid itemId) => _owner.OpenBooking(new MovementPreset(ItemId: itemId, PlaceId: _owner.PlaceFilterId ?? _owner.MainPlace?.Id));

    /// <summary>Nachfüllen aus dem Hauptlager in den gewählten Lagerort.</summary>
    public void Refill(Guid itemId) => _owner.OpenBooking(new MovementPreset(StockMovementKind.Refill, itemId, _owner.MainPlace?.Id, _owner.PlaceFilterId));

    /// <summary>Bucht den Rest einer abgelaufenen Charge als Korrektur aus.</summary>
    public async Task WriteOffAsync(StockBatchDto batch)
    {
        if (_owner.Location is not { } location)
        {
            return;
        }

        var body = new StockMovementInput(batch.ItemId, StockMovementKind.Correction, -batch.Quantity, StoragePlaceId: batch.StoragePlaceId,
            Reason: $"Abgelaufen{(batch.Batch is null ? "" : $", Charge {batch.Batch}")} ({StockFormat.Date(batch.ExpiresOn)})");
        var result = await _owner.PostMovementsAsync(location.Id, body).ConfigureAwait(true);
        if (result.Value is null)
        {
            _owner.ShowError(result.Error ?? T(TextKeys.Keys.Stock.Overview.ShowError));
            return;
        }

        await _owner.ReloadAsync(T(TextKeys.Keys.Stock.Overview.WrittenOff, new { quantity = StockFormat.Quantity(batch.Quantity), unit = batch.Unit, item = batch.ItemName })).ConfigureAwait(true);
    }
}
