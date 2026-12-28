using System.Collections.ObjectModel;
using System.ComponentModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Material in der Auswahl der Seitenleiste „Bewegung buchen“.</summary>
public sealed record StockItemChoice(Guid Id, string Name, string Unit, IReadOnlyList<StockPackageDto>? Packages = null)
{
    public override string ToString() => Name;
}

/// <summary>Eine Ebene (Einheit, Packung, Gebinde), in der ein Wareneingang erfasst wird.</summary>
public sealed record StockPackageChoice(StockPackageDto Package)
{
    public override string ToString() => Package.Label;
}

/// <summary>Lagerort in der Auswahl (nur aktive, dazu der gewählte).</summary>
public sealed record StockPlaceOption(Guid Id, string Name)
{
    public override string ToString() => Name;
}

/// <summary>Ziel einer Umbuchung oder des Nachfüllens: <c>place:&lt;Kennung&gt;</c> für einen Lagerort dieses Standorts, <c>location:&lt;Kennung&gt;</c> für ein anderes Hauptlager.</summary>
public sealed record MovementTarget(string Key, string Label)
{
    public override string ToString() => Label;
}

/// <summary>Was die Seitenleiste vorbelegt, wenn sie aus einer Zeile oder dem Knopf der Seite geöffnet wird.</summary>
public sealed record MovementPreset(StockMovementKind? Kind = null, Guid? ItemId = null, Guid? PlaceId = null, Guid? TargetPlaceId = null, bool FromScan = false);

/// <summary>
/// Seitenleiste „Bewegung buchen“ (R05 Slice 101) nach <c>MovementPanel.tsx</c> und Design-Brief 5.12: Art als Optionsfelder (Wareneingang, Nachfüllen, Umbuchen, Korrektur), Material,
/// Lagerort vorbelegt, Menge und je Art die weiteren Angaben. Die Inventur hat einen eigenen Reiter, Verbrauch und Verkauf bucht das System. Bei nur einem Lagerort entfällt die Wahl.
/// </summary>
public sealed partial class MovementBookingViewModel : LocalizedViewModel, IFocusTarget, IEditableArea
{
    public const string ItemField = "MovementItemField";

    public const string TargetField = "MovementTargetField";

    public const string AmountField = "MovementAmountField";

    public const string ReasonField = "MovementReasonField";

    private static readonly string[] Inputs =
    [
        nameof(Kind), nameof(SelectedItem), nameof(SelectedPlace), nameof(SelectedTarget), nameof(SelectedPackage), nameof(Amount), nameof(UnitCost), nameof(Batch), nameof(ExpiresOn), nameof(Reason),
    ];

    private readonly StockViewModel _owner;
    private bool _applying;
    private bool _closing;
    private bool _reopening;
    private bool _fromScan;

    /// <summary>Die Eingaben, wie sie vorbelegt (oder nach dem Buchen geleert) waren; ohne Leiste <c>null</c>.</summary>
    private Entries? _preset;

    internal MovementBookingViewModel(StockViewModel owner) : base(owner.PartTranslator, nameof(UnitCostLabel), nameof(UnitCostHelp), nameof(PlaceLabel), nameof(TargetLabel), nameof(AmountLabel), nameof(AmountHelp), nameof(ReasonLabel)) => _owner = owner;

    public ObservableCollection<StockItemChoice> Items { get; } = [];

    public ObservableCollection<StockPlaceOption> PlaceOptions { get; } = [];

    public ObservableCollection<MovementTarget> Targets { get; } = [];

    public ObservableCollection<StockPackageChoice> PackageOptions { get; } = [];

    /// <summary>Die Leiste steht offen. Das Kreuz und Esc setzen den Wert aus der Ansicht auf falsch; mit eigenen Eingaben wird dann erst gefragt.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReceipt), nameof(IsRefill), nameof(IsTransfer), nameof(IsCorrection), nameof(ShowTarget), nameof(ShowReceiptFields), nameof(AmountLabel),
        nameof(AmountHelp), nameof(ReasonLabel), nameof(PlaceLabel), nameof(TargetLabel), nameof(HelpTopic), nameof(HelpSection), nameof(ShowPackages), nameof(PackagePreview))]
    public partial StockMovementKind Kind { get; set; } = StockMovementKind.GoodsReceipt;

    [ObservableProperty]
    public partial StockItemChoice? SelectedItem { get; set; }

    [ObservableProperty]
    public partial StockPlaceOption? SelectedPlace { get; set; }

    [ObservableProperty]
    public partial MovementTarget? SelectedTarget { get; set; }

    /// <summary>In welcher Ebene der Wareneingang erfasst wird; Menge und Preis gelten je Ebene, umgerechnet wird in der API.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UnitCostLabel))]
    public partial StockPackageChoice? SelectedPackage { get; set; }

    /// <summary>Die Menge in den Zeichen der Region (<see cref="StockFormat.Parse"/>); bei der Korrektur mit Vorzeichen.</summary>
    [ObservableProperty]
    public partial string Amount { get; set; } = "";

    [ObservableProperty]
    public partial string UnitCost { get; set; } = "";

    [ObservableProperty]
    public partial string Batch { get; set; } = "";

    [ObservableProperty]
    public partial DateOnly? ExpiresOn { get; set; }

    [ObservableProperty]
    public partial string Reason { get; set; } = "";

    [ObservableProperty]
    public partial string? ItemError { get; private set; }

    [ObservableProperty]
    public partial string? TargetError { get; private set; }

    [ObservableProperty]
    public partial string? AmountError { get; private set; }

    [ObservableProperty]
    public partial string? ReasonError { get; private set; }

    [ObservableProperty]
    public partial string? UnitCostError { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    [ObservableProperty]
    public partial string? FocusTarget { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BookCommand))]
    public partial bool IsBusy { get; private set; }

    /// <summary>Die vier Optionsfelder der Art. Gesetzt wird über den Haken, damit auch die Pfeiltasten der Gruppe (Brief 5.2) die Art wechseln.</summary>
    public bool IsReceipt
    {
        get => Kind == StockMovementKind.GoodsReceipt;
        set => Choose(StockMovementKind.GoodsReceipt, value);
    }

    public bool IsRefill
    {
        get => Kind == StockMovementKind.Refill;
        set => Choose(StockMovementKind.Refill, value);
    }

    public bool IsTransfer
    {
        get => Kind == StockMovementKind.Transfer;
        set => Choose(StockMovementKind.Transfer, value);
    }

    public bool IsCorrection
    {
        get => Kind == StockMovementKind.Correction;
        set => Choose(StockMovementKind.Correction, value);
    }

    /// <summary>Nachfüllen gibt es nur zwischen mehreren Lagerorten.</summary>
    public bool ShowRefillTab => ActivePlaces.Count > 1;

    /// <summary>Umbuchen geht zwischen Lagerorten oder an einen anderen Standort.</summary>
    public bool ShowTransferTab => ActivePlaces.Count > 1 || OtherLocations.Count > 0;

    public bool ShowPlace => ActivePlaces.Count > 1;

    public bool ShowTarget => Kind is StockMovementKind.Refill or StockMovementKind.Transfer;

    public bool ShowReceiptFields => IsReceipt;

    /// <summary>Die Wahl der Ebene gibt es nur beim Wareneingang und nur, wenn das Material Packungen kennt.</summary>
    public bool ShowPackages => IsReceipt && PackageOptions.Count > 1;

    public string UnitCostLabel => SelectedPackage is { Package.Level: not StockPackageLevel.Unit } choice ? T(TextKeys.Keys.Movement.Booking.UnitCostLabel, new { name = choice.Package.Name }) : T(TextKeys.Keys.Movement.Booking.UnitCostLabel2);

    /// <summary>Der Preis gilt in der Währung des Standorts, an dem gebucht wird.</summary>
    public string UnitCostHelp => T(TextKeys.Keys.Movement.Booking.UnitCostHelp, new { currency = _owner.Location?.Currency ?? Money.Euro });

    /// <summary>Was die Eingabe in der Einheit des Materials ergibt, z. B. „= 2.000 ml“.</summary>
    public string? PackagePreview => ShowPackages && SelectedPackage is { Package.Level: not StockPackageLevel.Unit } choice && SelectedItem is { } item && StockFormat.Parse(Amount) is > 0 and var amount
        ? $"= {StockFormat.Quantity(amount * choice.Package.BaseQuantity)} {item.Unit}"
        : null;

    public string LocationName => _owner.Location?.Name ?? "";

    /// <summary>Name der Leiste in der Rückfrage beim Verlassen.</summary>
    public string Title => T(TextKeys.Keys.Movement.BookingPanel.TextBlock.Text);

    /// <summary>Es steht etwas anderes im Formular als vorbelegt; eine bloße Vorbelegung aus Zeile, „Nachfüllen“ oder Scan zählt nicht.</summary>
    public bool HasUnsavedChanges => _preset is not null && _preset != CurrentEntries();

    public string PlaceLabel => Kind is StockMovementKind.GoodsReceipt or StockMovementKind.Correction ? "Lagerort" : T(TextKeys.Keys.Movement.Booking.PlaceLabel);

    public string TargetLabel => Kind == StockMovementKind.Refill ? T(TextKeys.Keys.Movement.Booking.TargetLabel) : "Ziel";

    public string AmountLabel => IsCorrection ? T(TextKeys.Keys.Movement.Booking.AmountLabel) : "Menge";

    public string? AmountHelp => IsCorrection ? T(TextKeys.Keys.Movement.Booking.AmountHelp) : null;

    public string ReasonLabel => IsCorrection ? "Grund" : T(TextKeys.Keys.Movement.Booking.ReasonLabel);

    public string HelpTopic => Kind switch
    {
        StockMovementKind.Refill => "lager-nachfuellen",
        StockMovementKind.Transfer => "lager-umbuchen",
        StockMovementKind.Correction => "lager-korrektur-buchen",
        _ => "lager-wareneingang-buchen",
    };

    public string HelpSection => IsCorrection ? "korrektur" : "schritte";

    public bool CanBook => !IsBusy;

    private IReadOnlyList<StoragePlaceDto> ActivePlaces => [.. _owner.Places.Where(p => p.IsActive)];

    private IReadOnlyList<StockLocationChoice> OtherLocations => [.. _owner.Locations.Where(l => l.Id != _owner.Location?.Id)];

    /// <summary>Öffnet die Leiste, vorbelegt aus einer Zeile des Bestands oder leer über den Knopf der Seite.</summary>
    public void Open(MovementPreset? preset = null)
    {
        preset ??= new MovementPreset();
        _fromScan = preset.FromScan;
        _applying = true;
        Items.Clear();
        foreach (var item in _owner.Items.Where(i => i.IsActive).OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            Items.Add(new StockItemChoice(item.Id, item.Name, item.Unit, item.Packages));
        }

        PlaceOptions.Clear();
        var main = _owner.MainPlace;
        foreach (var place in _owner.Places.Where(p => p.IsActive || p.Id == (preset.PlaceId ?? main?.Id)))
        {
            PlaceOptions.Add(new StockPlaceOption(place.Id, place.Name));
        }

        var kind = preset.Kind ?? StockMovementKind.GoodsReceipt;
        Kind = KindAllowed(kind) ? kind : StockMovementKind.GoodsReceipt;
        SelectedItem = Items.FirstOrDefault(i => i.Id == preset.ItemId);
        SelectedPlace = PlaceOptions.FirstOrDefault(p => p.Id == (preset.PlaceId ?? main?.Id));
        Amount = UnitCost = Batch = Reason = "";
        ExpiresOn = null;
        Error = ItemError = TargetError = AmountError = ReasonError = UnitCostError = null;
        RebuildPackages(null);
        _applying = false;
        RebuildTargets(preset.TargetPlaceId);
        _preset = CurrentEntries();
        IsOpen = true;
        OnPropertyChanged(nameof(LocationName));
        OnPropertyChanged(nameof(UnitCostHelp));
        NotifyPlaceDependentTabs();
        Refresh();
        FocusTarget = SelectedItem is null ? ItemField : AmountField;
    }

    /// <summary>Schließt die Leiste ohne Rückfrage; die Eingaben sind damit verworfen.</summary>
    public void Close()
    {
        _preset = null;
        _closing = true;
        IsOpen = false;
        _closing = false;
    }

    public Task<bool> SaveChangesAsync() => BookMovementAsync();

    public void Discard() => Close();

    partial void OnIsOpenChanged(bool value)
    {
        if (_reopening)
        {
            return;
        }

        if (!value && !_closing && HasUnsavedChanges)
        {
            // Esc und Kreuz haben die Leiste schon geschlossen: sie öffnet wieder, dann wird gefragt (Muster Schließzeiten). Der Platz rechts bleibt dabei belegt.
            _owner.Revert(() =>
            {
                _reopening = true;
                IsOpen = true;
                _reopening = false;
                _ = CloseAskAsync();
            });
            return;
        }

        _owner.SetRightPanel(StockSidePanel.Booking, value);
    }

    private async Task CloseAskAsync()
    {
        if (await _owner.LeaveBookingAsync().ConfigureAwait(true))
        {
            Close();
        }
    }

    private Entries CurrentEntries() => new(Kind, SelectedItem?.Id, SelectedPlace?.Id, SelectedTarget?.Key, SelectedPackage?.Package.Level, Amount, UnitCost, Batch, ExpiresOn, Reason);

    /// <summary>Die Optionsfelder der Leiste setzen die Art; das Abwählen durch die Gruppe ändert nichts.</summary>
    private void Choose(StockMovementKind kind, bool chosen)
    {
        if (!chosen || kind == Kind || !KindAllowed(kind))
        {
            return;
        }

        // Die Art allein ist keine Eingabe: ein unberührtes Formular gilt nach dem Wechsel als neu vorbelegt.
        var untouched = !HasUnsavedChanges;
        Error = null;
        Kind = kind;
        if (untouched && _preset is not null)
        {
            _preset = CurrentEntries();
        }
    }

    private bool KindAllowed(StockMovementKind kind) => kind switch
    {
        StockMovementKind.GoodsReceipt or StockMovementKind.Correction => true,
        StockMovementKind.Refill => ShowRefillTab,
        StockMovementKind.Transfer => ShowTransferTab,
        _ => false,
    };

    [RelayCommand(CanExecute = nameof(CanBook))]
    private async Task BookAsync()
    {
        var fromScan = _fromScan;
        if (await BookMovementAsync().ConfigureAwait(true) && fromScan && IsOpen)
        {
            _owner.RequestScanFocus();
        }
    }

    /// <summary>
    /// Enter in „Menge“: Hat der Scanner hier getippt, bekommt das Feld seinen Wert von davor zurück und der Code gilt als Scan. Falsch, wenn es eine Menge ist.
    /// </summary>
    internal bool TakeScan(string before, string typed)
    {
        if (!StockFormat.LooksScanned(Amount))
        {
            return false;
        }

        var (rest, code) = _owner.SplitScan(Amount.Trim(), typed);
        Amount = rest.Length > 0 ? rest : before;
        _ = _owner.ScanFromFieldAsync(code);
        return true;
    }

    /// <summary>Bucht die Bewegung; false bei fehlenden oder ungültigen Angaben (dann geht nichts an die API) oder bei einem Fehler der API.</summary>
    public async Task<bool> BookMovementAsync()
    {
        if (IsBusy || _owner.Location is not { } location)
        {
            return false;
        }

        if (HasMissingInput())
        {
            // Die Meldung steht nur am Feld; die Leiste unten bleibt Fehlern der API vorbehalten (T-301)
            Error = null;
            ItemError = SelectedItem is null ? T(TextKeys.Keys.Movement.Booking.ItemError) : null;
            TargetError = ShowTarget && SelectedTarget is null ? T(TextKeys.Keys.Movement.Booking.TargetError) : null;
            AmountError = AmountProblem(required: true);
            ReasonError = ReasonMissing() ? T(TextKeys.Keys.Movement.Booking.ReasonError) : null;
            FocusTarget = ItemError is not null ? ItemField : TargetError is not null ? TargetField : AmountError is not null ? AmountField : ReasonField;
            return false;
        }

        var quantity = StockFormat.Parse(Amount)!.Value;
        decimal? unitCost = null;
        if (IsReceipt && UnitCost.Trim().Length > 0)
        {
            unitCost = StockFormat.Parse(UnitCost);
            if (unitCost is null or < 0)
            {
                UnitCostError = T(TextKeys.Keys.Movement.Booking.UnitCostError, new { example = Money.Input(12.5m) });
                return false;
            }
        }

        var targetPlace = SelectedTarget is { } target && target.Key.StartsWith("place:", StringComparison.Ordinal) ? Guid.Parse(target.Key["place:".Length..]) : (Guid?)null;
        var targetLocation = SelectedTarget is { } other && other.Key.StartsWith("location:", StringComparison.Ordinal) ? Guid.Parse(other.Key["location:".Length..]) : (Guid?)null;
        var level = IsReceipt ? SelectedPackage?.Package.Level ?? StockPackageLevel.Unit : StockPackageLevel.Unit;
        var unit = SelectedItem!.Unit;
        var body = new StockMovementInput(
            SelectedItem!.Id,
            Kind,
            quantity,
            unitCost,
            Kind == StockMovementKind.Transfer ? targetLocation : null,
            Reason.Trim().Length == 0 ? null : Reason.Trim(),
            IsReceipt && Batch.Trim().Length > 0 ? Batch.Trim() : null,
            IsReceipt ? ExpiresOn : null,
            SelectedPlace?.Id,
            Kind is StockMovementKind.Refill or StockMovementKind.Transfer ? targetPlace : null,
            PackageLevel: level);
        IsBusy = true;
        var result = await _owner.PostMovementsAsync(location.Id, body).ConfigureAwait(true);
        IsBusy = false;
        if (result.Value is not { } booked)
        {
            Error = result.Error ?? T(TextKeys.Keys.Movement.Booking.Error2);
            return false;
        }

        Error = null;
        _applying = true;
        SelectedItem = null;
        Amount = UnitCost = Batch = Reason = "";
        ExpiresOn = null;
        RebuildPackages(null);
        _applying = false;
        Refresh();
        _preset = CurrentEntries();
        await _owner.ReloadAsync(BookedText(booked, unit, location.Id)).ConfigureAwait(true);
        // Nach einem Scan steht der Cursor gleich im Suchfeld (BookAsync).
        if (IsOpen && !_fromScan)
        {
            // Die Leiste bleibt offen und leer: weiter beim nächsten Material.
            FocusTarget = ItemField;
        }

        return true;
    }

    /// <summary>
    /// Die Bestätigung nach dem Buchen, nur aus den Bewegungen der Antwort. Beim Nachfüllen und Umbuchen kommt je Charge ein Paar (Abgang, Zugang): genannt wird die Summe der
    /// Zugänge. Die Korrektur ist eine Differenz; genannt wird ihre Richtung statt eines Vorzeichens.
    /// </summary>
    private string BookedText(List<StockMovementDto> booked, string unit, Guid locationId)
    {
        if (booked.Count == 0)
        {
            return T(TextKeys.Keys.Movement.Booking.BookedPlain);
        }

        var first = booked[0];
        var added = booked.Where(m => m.Quantity > 0).ToList();
        var removed = booked.FirstOrDefault(m => m.Quantity < 0);
        var quantity = StockFormat.Quantity(Math.Abs(added.Count > 0 ? added.Sum(m => m.Quantity) : booked.Sum(m => m.Quantity)));
        var item = first.ItemName;
        if (first.Kind is StockMovementKind.Refill or StockMovementKind.Transfer && removed is not null && added.Count > 0)
        {
            // An einen anderen Standort geht es immer in dessen Hauptlager: der Standort benennt das Ziel eindeutig.
            var target = added[0].LocationId != locationId && _owner.Locations.FirstOrDefault(l => l.Id == added[0].LocationId) is { } other
                ? other.Name
                : added[0].StoragePlaceName;
            return T(TextKeys.Keys.Movement.Booking.BookedMoved, new { quantity, unit, item, source = removed.StoragePlaceName, target });
        }

        var key = first.Kind != StockMovementKind.Correction ? TextKeys.Keys.Movement.Booking.Booked
            : removed is null ? TextKeys.Keys.Movement.Booking.BookedAdded
            : TextKeys.Keys.Movement.Booking.BookedRemoved;
        return T(key, new { quantity, unit, item, place = first.StoragePlaceName });
    }

    /// <summary>Der Standort wechselt oder der Bestand wird neu geladen: die Auswahl der Lagerorte und Ziele folgt.</summary>
    internal void Rebuild()
    {
        if (!IsOpen)
        {
            return;
        }

        var untouched = !HasUnsavedChanges;
        var item = SelectedItem?.Id;
        var place = SelectedPlace?.Id;
        _applying = true;
        PlaceOptions.Clear();
        foreach (var option in _owner.Places.Where(p => p.IsActive || p.Id == place))
        {
            PlaceOptions.Add(new StockPlaceOption(option.Id, option.Name));
        }

        SelectedPlace = PlaceOptions.FirstOrDefault(p => p.Id == place) ?? PlaceOptions.FirstOrDefault();
        Items.Clear();
        foreach (var choice in _owner.Items.Where(i => i.IsActive).OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            Items.Add(new StockItemChoice(choice.Id, choice.Name, choice.Unit, choice.Packages));
        }

        var level = SelectedPackage?.Package.Level;
        SelectedItem = Items.FirstOrDefault(i => i.Id == item);
        RebuildPackages(level);
        _applying = false;
        if (!KindAllowed(Kind))
        {
            Kind = StockMovementKind.GoodsReceipt;
        }

        RebuildTargets(null);
        if (untouched && _preset is not null)
        {
            // Was das neue Laden selbst umstellt (Lagerort, Ziel), ist keine Eingabe.
            _preset = CurrentEntries();
        }

        NotifyPlaceDependentTabs();
        OnPropertyChanged(nameof(LocationName));
        OnPropertyChanged(nameof(UnitCostHelp));
    }

    private void NotifyPlaceDependentTabs()
    {
        OnPropertyChanged(nameof(ShowRefillTab));
        OnPropertyChanged(nameof(ShowTransferTab));
        OnPropertyChanged(nameof(ShowPlace));
    }

    /// <summary>Die Ebenen des gewählten Materials; ohne gewünschte Ebene steht die Einheit vorn.</summary>
    private void RebuildPackages(StockPackageLevel? keep)
    {
        PackageOptions.Clear();
        foreach (var package in SelectedItem?.Packages ?? [])
        {
            PackageOptions.Add(new StockPackageChoice(package));
        }

        SelectedPackage = PackageOptions.FirstOrDefault(p => p.Package.Level == keep) ?? PackageOptions.FirstOrDefault();
        OnPropertyChanged(nameof(ShowPackages));
        OnPropertyChanged(nameof(PackagePreview));
    }

    /// <summary>Die Ziele zur Art und zum Ausgangsort; ein Ziel darf nicht gleich dem Ausgangsort sein.</summary>
    private void RebuildTargets(Guid? preferPlace)
    {
        var keep = SelectedTarget?.Key;
        var from = SelectedPlace?.Id;
        _applying = true;
        Targets.Clear();
        if (Kind is StockMovementKind.Refill or StockMovementKind.Transfer)
        {
            foreach (var place in ActivePlaces.Where(p => p.Id != from))
            {
                Targets.Add(new MovementTarget($"place:{place.Id}", place.Name));
            }

            if (Kind == StockMovementKind.Transfer)
            {
                foreach (var location in OtherLocations)
                {
                    Targets.Add(new MovementTarget($"location:{location.Id}", T(TextKeys.Keys.Movement.Booking.MovementTargetLabel, new { name = location.Name })));
                }
            }
        }

        SelectedTarget = (preferPlace is { } wanted ? Targets.FirstOrDefault(t => t.Key == $"place:{wanted}") : null)
            ?? Targets.FirstOrDefault(t => t.Key == keep) ?? Targets.FirstOrDefault();
        _applying = false;
        Refresh();
    }

    private bool ReasonMissing() => IsCorrection && Reason.Trim().Length == 0;

    /// <summary>Fehlt eine Angabe oder ist sie ungültig: Material, Menge (bei der Korrektur ohne 0), Ziel, Grund der Korrektur.</summary>
    private bool HasMissingInput() =>
        SelectedItem is null || AmountProblem(required: true) is not null || (ShowTarget && SelectedTarget is null) || ReasonMissing();

    /// <summary>Warum die Menge nicht gilt (Zahl, bei der Korrektur ungleich 0, sonst größer als 0); eine leere Menge nur, wenn sie <paramref name="required"/> ist.</summary>
    private string? AmountProblem(bool required)
    {
        if (Amount.Trim().Length == 0)
        {
            return required ? T(TextKeys.Keys.Movement.Booking.AmountProblem) : null;
        }

        if (StockFormat.LooksScanned(Amount))
        {
            return T(TextKeys.Keys.Movement.Booking.AmountScanned);
        }

        var quantity = StockFormat.Parse(Amount);
        return quantity is null ? T(TextKeys.Keys.Movement.Booking.AmountProblem2, new { example = StockFormat.Plain(2.5m) })
            : IsCorrection ? (quantity == 0 ? T(TextKeys.Keys.Movement.Booking.AmountProblem3) : null)
            : quantity <= 0 ? T(TextKeys.Keys.Movement.Booking.AmountProblem4) : null;
    }

    private void Refresh()
    {
        ItemError = TargetError = ReasonError = null;
        AmountError = SelectedItem is null ? null : AmountProblem(required: false);
        UnitCostError = null;
        OnPropertyChanged(nameof(PackagePreview));
        OnPropertyChanged(nameof(CanBook));
        BookCommand.NotifyCanExecuteChanged();
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (_applying || e.PropertyName is not { } name || !Inputs.Contains(name))
        {
            return;
        }

        if (name is nameof(SelectedPlace) or nameof(Kind))
        {
            RebuildTargets(null);
            return;
        }

        if (name == nameof(SelectedItem))
        {
            _applying = true;
            RebuildPackages(null);
            _applying = false;
        }

        Refresh();
    }

    private sealed record Entries(StockMovementKind Kind, Guid? Item, Guid? Place, string? Target, StockPackageLevel? Level, string Amount, string UnitCost, string Batch, DateOnly? ExpiresOn,
        string Reason);
}
