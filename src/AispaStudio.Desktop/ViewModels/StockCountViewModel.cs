using System.Collections.ObjectModel;
using System.Windows.Input;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Eine Zeile der Zählliste: Soll, das gezählte Feld und daraus Differenz und Wert (live, wie im Web).</summary>
public sealed partial class CountRow : ObservableObject
{
    private readonly Action _changed;
    private readonly string? _currency;

    internal CountRow(StockItemDto item, string? currency, decimal target, bool showTarget, Action changed, bool isReadOnly = false)
    {
        _currency = currency;
        IsReadOnly = isReadOnly;
        ShowTarget = showTarget;
        Item = item;
        Target = target;
        _changed = changed;
    }

    public StockItemDto Item { get; private set; }

    public string Name => Item.Name;

    public string Unit => Item.Unit;

    /// <summary>Der Code (Barcode) des Materials, steht klein unter dem Namen; leer ohne Code.</summary>
    public string Code => Item.Barcode ?? "";

    public bool HasCode => Code.Length > 0;

    /// <summary>Im Zählfeld steht ein Code statt einer Menge.</summary>
    public bool IsScanned => StockFormat.LooksScanned(Entered);

    /// <summary>Eine übernommene Zählung vom Handy: das Gezählte steht fest, die Leitung schließt sie nur ab.</summary>
    public bool IsReadOnly { get; }

    public decimal Target { get; private set; }

    public string TargetText => StockFormat.Quantity(Target);

    /// <summary>Soll, Differenz und Wert sind zu sehen (nicht ausgeblendet).</summary>
    [ObservableProperty]
    public partial bool ShowTarget { get; set; }

    /// <summary>Der gezählte Bestand in den Zeichen der Region (<see cref="StockFormat.Parse"/>); leer heißt „nicht gezählt“.</summary>
    [ObservableProperty]
    public partial string Entered { get; set; } = "";

    public bool IsEntered => Entered.Trim().Length > 0;

    /// <summary>Gezählt und keine Zahl ab 0, oder ein Code vom Scanner.</summary>
    public bool IsInvalid => IsEntered && (Value is null or < 0 || IsScanned);

    public decimal? Value => StockFormat.Parse(Entered);

    /// <summary>Zeile einer Zählung vom Handy, deren Material seither schon neu gezählt wurde: Die neuere Inventur gilt, der Abschluss bucht hier nichts.</summary>
    public bool IsRecounted { get; init; }

    /// <summary>Gezählt minus Soll; ohne gültige Eingabe und bei einer neueren Inventur <c>null</c>.</summary>
    public decimal? Difference => IsEntered && !IsInvalid && !IsRecounted ? Value - Target : null;

    /// <summary><c>null</c>, wenn die API den Einstandspreis nicht nennt.</summary>
    public decimal? Worth => Difference is { } difference ? difference * Item.UnitCost : 0;

    public string DifferenceText => Difference is { } difference ? StockFormat.Quantity(difference) : "";

    public bool DifferenceIsNegative => Difference < 0;

    public bool WorthIsNegative => Worth < 0 && WorthText.Length > 0;

    public string WorthText => Difference is { } difference && difference != 0 ? StockFormat.Amount(Worth, _currency) : "";

    /// <summary>Gebucht wird, was gezählt wurde und vom Soll abweicht.</summary>
    public bool IsChange => Difference is { } difference && difference != 0;

    /// <summary>Was seit dem Start der Zählung an eigenen Buchungen dazukam.</summary>
    internal decimal Included { get; private set; }

    /// <summary>Eine eigene Buchung: Soll und Gezählt ändern sich gleich; ein leeres oder unlesbares Feld bleibt, wie es ist.</summary>
    internal void Include(decimal quantity)
    {
        var counted = Value;
        Included += quantity;
        Target += quantity;
        OnPropertyChanged(nameof(Target));
        OnPropertyChanged(nameof(TargetText));
        if (counted is { } value)
        {
            Entered = StockFormat.Plain(value + quantity);
        }
    }

    /// <summary>Das neu geladene Material: Ein Wareneingang ändert den Einstandspreis und damit den Wert der Differenz.</summary>
    internal void Renew(StockItemDto item)
    {
        Item = item;
        foreach (var name in new[] { nameof(Name), nameof(Unit), nameof(Code), nameof(HasCode), nameof(Worth), nameof(WorthText), nameof(WorthIsNegative) })
        {
            OnPropertyChanged(name);
        }
    }

    /// <summary>Die Zeile ist gebucht: das Gezählte ist jetzt das Soll, das Zählfeld wieder leer.</summary>
    internal void MarkBooked(decimal counted)
    {
        Target = counted;
        Entered = "";
        OnPropertyChanged(nameof(Target));
        OnPropertyChanged(nameof(TargetText));
    }

    partial void OnEnteredChanged(string value)
    {
        foreach (var name in new[] { nameof(IsEntered), nameof(IsInvalid), nameof(IsScanned), nameof(Value), nameof(Difference), nameof(Worth), nameof(DifferenceText), nameof(DifferenceIsNegative),
            nameof(WorthText), nameof(WorthIsNegative), nameof(IsChange) })
        {
            OnPropertyChanged(name);
        }

        _changed();
    }
}

/// <summary>Eine abgeschickte Zählung vom Handy in der Liste über der Auswahl: wo, wer und wann, mit „Übernehmen“ und „Verwerfen“.</summary>
public sealed record HandySessionRow(string PlaceName, string Detail, string AdoptName, string DiscardName)
{
    public ICommand? AdoptCommand { get; init; }

    public ICommand? DiscardCommand { get; init; }

    public override string ToString() => $"{PlaceName}, {Detail}";
}

/// <summary>
/// Inventur eines Lagerorts (R05 Slice 101) nach <c>StockCount.tsx</c>: Soll (ausblendbar), Zählfeld je Zeile, Differenz und Wert live. Gebucht wird nur, was gezählt wurde und vom Soll
/// abweicht, jeweils als Bewegung der Art „Inventur“ mit der gezählten Menge am gewählten Lagerort, und nie ohne Rückfrage. Die Inventur bucht die Leitung (ManageLocation).
/// </summary>
public sealed partial class StockCountViewModel : LocalizedViewModel
{
    private readonly StockViewModel _owner;

    /// <summary>Enter in „Gezählt“ wie in <see cref="MovementBookingViewModel.TakeScan"/>.</summary>
    internal bool TakeScan(CountRow row, string before, string typed)
    {
        if (!row.IsScanned)
        {
            return false;
        }

        var (rest, code) = _owner.SplitScan(row.Entered.Trim(), typed);
        row.Entered = rest.Length > 0 ? rest : before;
        _ = _owner.ScanFromFieldAsync(code);
        return true;
    }

    private StockCountSessionDto? _adopted;
    private int _handyVersion;
    private bool _rebuilding;

    /// <summary>Steigt, wenn die Zählung endet oder verworfen wird; was noch auf eine andere Buchung wartet, bucht dann nicht mehr.</summary>
    private int _countVersion;

    internal StockCountViewModel(StockViewModel owner) : base(owner.PartTranslator, nameof(DocumentButtonText), nameof(DocumentHint), nameof(HandyHeading), nameof(SumText), nameof(Heading)) => _owner = owner;

    public ObservableCollection<StockPlaceOption> PlaceOptions { get; } = [];

    public ObservableCollection<CountRow> Rows { get; } = [];

    /// <summary>Zählungen vom Handy, die auf die Leitung warten (abgeschickt, noch nicht gebucht).</summary>
    public ObservableCollection<HandySessionRow> HandySessions { get; } = [];

    public bool HasHandySessions => HandySessions.Count > 0;

    public string HandyHeading => HandySessions.Count == 1 ? T(TextKeys.Keys.Stock.Count.HandyHeading) : T(TextKeys.Keys.Stock.Count.HandyHeadingMany, new { count = HandySessions.Count });

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHandyError))]
    public partial string? HandyError { get; private set; }

    public bool HasHandyError => HandyError is not null;

    /// <summary>Die Zählliste stammt aus einer Zählung vom Handy; „Inventur buchen“ schließt sie über die API.</summary>
    public bool IsAdopted => _adopted is not null;

    /// <summary>Der Lagerort der Zählung; vorbelegt ist das Hauptlager.</summary>
    [ObservableProperty]
    public partial StockPlaceOption? SelectedPlace { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsCounting { get; private set; }

    public bool IsIdle => !IsCounting;

    /// <summary>Die Ansicht setzt den Fokus in das Zählfeld dieser Zeile (Handscanner, Slice 114).</summary>
    public event Action<CountRow>? RowFocusRequested;

    /// <summary>Springt in der laufenden Inventur auf die Zeile des Materials; false, wenn keine läuft oder die Zeile fehlt.</summary>
    internal bool FocusRow(Guid itemId)
    {
        if (!IsCounting || Rows.FirstOrDefault(r => r.Item.Id == itemId) is not { } row)
        {
            return false;
        }

        RowFocusRequested?.Invoke(row);
        return true;
    }

    /// <summary>Die Zählfelder sind bedienbar; während der Buchung nicht, damit der Stand vom Klick gebucht wird.</summary>
    public bool CanEditRows => !IsBooking;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowTarget))]
    public partial bool HideTarget { get; set; }

    public bool ShowTarget => !HideTarget;

    partial void OnHideTargetChanged(bool value)
    {
        foreach (var row in Rows)
        {
            row.ShowTarget = !value;
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BookCommand))]
    [NotifyPropertyChangedFor(nameof(CanEditRows))]
    public partial bool IsBooking { get; private set; }

    public int ChangeCount => Rows.Count(r => r.IsChange);

    public bool HasInvalid => Rows.Any(r => r.IsInvalid);

    public decimal WorthSum => Rows.Where(r => r.IsChange).Sum(r => r.Worth ?? 0);

    public string SumText => T(TextKeys.Keys.Stock.Count.Sum, new { count = ChangeCount });

    public string WorthSumText => Rows.Count > 0 && _unpriced.Count == 0 && Rows.All(r => r.Item is { UnitCost: null, Prices: null }) ? ""
        // Wie im Inventurbeleg: Nur ein Material mit Differenz ohne Preis macht die Summe unbekannt.
        : Rows.Any(r => r.IsChange && r.Worth is null) ? T(TextKeys.Keys.Stock.NoPrice)
        : Money.Format(WorthSum, _owner.Location?.Currency);

    /// <summary>Material ohne Einkaufspreis in der Währung des Standorts: Es hat hier keinen Wert, die Zählung keine Summe.</summary>
    private HashSet<Guid> _unpriced = [];

    private StockItemDto Priced(StockItemDto item) => item with { UnitCost = _unpriced.Contains(item.Id) ? null : item.PriceIn(_owner.Location?.Currency) };

    public bool WorthSumIsNegative => WorthSum < 0;

    public string Heading => _adopted?.StartedBy is { } by
        ? T(TextKeys.Keys.Stock.Count.HeadingCountedBy, new { place = SelectedPlace?.Name, by })
        : T(TextKeys.Keys.Stock.Count.Heading, new { place = SelectedPlace?.Name });

    public bool CanBook => !IsBooking && IsCounting && (ChangeCount > 0 || IsAdopted);

    public bool CanStart => SelectedPlace is not null;

    /// <summary>Nur buchbare Abweichungen zählen; Gezähltes ohne Abweichung oder mit ungültigem Wert hält niemanden in der Maske fest.</summary>
    public bool HasUnsavedChanges => !IsAdopted && Rows.Any(r => r.IsChange);

    public bool ShowEmpty => IsCounting && Rows.Count == 0;

    /// <summary>Hier zählt jemand. Eine begonnene, noch leere Zählung zählt nur, solange ihr Reiter offen ist.</summary>
    internal bool HasWorkInProgress(bool isOpen) => Document?.IsBusy == true || (IsCounting && (isOpen || IsAdopted || Rows.Any(r => r.IsEntered)));

    /// <summary>Neues Material, ein anderer Standort oder neu geladener Bestand: Die Lagerorte folgen dem Stand. Eine eigene Zählung läuft weiter, solange es ihren Lagerort gibt.</summary>
    internal void Rebuild()
    {
        var keep = SelectedPlace?.Id;
        // Das Leeren meldet kurz „kein Lagerort“; die Zählung, der Knopfblock und seine Meldung hängen daran nicht.
        _rebuilding = !IsAdopted;
        PlaceOptions.Clear();
        foreach (var place in _owner.Places)
        {
            PlaceOptions.Add(new StockPlaceOption(place.Id, place.IsActive ? place.Name : $"{place.Name} (deaktiviert)"));
        }

        SelectedPlace = PlaceOptions.FirstOrDefault(p => p.Id == keep) ?? PlaceOptions.FirstOrDefault(p => p.Id == _owner.MainPlace?.Id) ?? PlaceOptions.FirstOrDefault();
        if (_rebuilding)
        {
            _rebuilding = false;
            if (IsCounting && SelectedPlace?.Id == keep)
            {
                RenewRows();
            }
            else
            {
                OnSelectedPlaceChanged(SelectedPlace);
            }
        }

        OnPropertyChanged(nameof(CanStart));
    }

    private void RenewRows()
    {
        var items = _owner.Items.ToDictionary(i => i.Id);
        foreach (var row in Rows)
        {
            if (items.TryGetValue(row.Item.Id, out var item))
            {
                row.Renew(item);
            }
        }

        RefreshDocument();
        Changed();
    }

    /// <summary>Bricht die laufende Zählung ab (anderer Standort, anderer Lagerort, gebucht).</summary>
    internal void Reset()
    {
        IsCounting = false;
        _adopted = null;
        _countVersion++;
        _booked.Clear();
        IsBookingUnclear = false;
        Rows.Clear();
        HandySessions.Clear();
        _handyVersion++;
        HandyError = null;
        Error = null;
        OnPropertyChanged(nameof(IsAdopted));
        NotifyHandyChanged();
        NotifyBookedChanged();
        Changed();
        RefreshDocument();
    }

    /// <summary>Lädt die abgeschickten Zählungen vom Handy des Standorts; bei einem Fehler bleibt die alte Liste stehen und die Maske nennt ihn.</summary>
    internal async Task LoadHandySessionsAsync()
    {
        if (!_owner.CanManage || _owner.Location is not { } location)
        {
            return;
        }

        var version = ++_handyVersion;
        var result = await _owner.Api.GetAsync<List<StockCountSessionDto>>($"api/stock/locations/{location.Id}/count-sessions?status=Submitted").ConfigureAwait(true);
        if (version != _handyVersion)
        {
            return; // Standort gewechselt oder neu geladen: die neuere Antwort gilt.
        }

        if (result.Value is not { } sessions)
        {
            HandyError = result.Error ?? T(TextKeys.Keys.Stock.Count.HandyError);
            return;
        }

        HandyError = null;
        HandySessions.Clear();
        foreach (var session in sessions)
        {
            HandySessions.Add(Row(session));
        }

        NotifyHandyChanged();
    }

    private HandySessionRow Row(StockCountSessionDto session)
    {
        var by = session.StartedBy ?? T(TextKeys.Keys.Stock.Count.UnknownPerson);
        var at = TimeZoneInfo.ConvertTime(session.SubmittedAt ?? session.StartedAt, _owner.Time.LocalTimeZone);
        return new HandySessionRow(session.StoragePlaceName,
            T(TextKeys.Keys.Stock.Count.Submitted, new { by, date = StockFormat.Date(DateOnly.FromDateTime(at.DateTime)), time = $"{at:HH:mm}" }),
            T(TextKeys.Keys.Stock.Count.AdoptName, new { place = session.StoragePlaceName, by }),
            T(TextKeys.Keys.Stock.Count.DiscardName, new { place = session.StoragePlaceName, by }))
        {
            AdoptCommand = new AsyncRelayCommand(() => AdoptAsync(session)),
            DiscardCommand = new AsyncRelayCommand(() => DiscardSessionAsync(session)),
        };
    }

    private void NotifyHandyChanged()
    {
        OnPropertyChanged(nameof(HasHandySessions));
        OnPropertyChanged(nameof(HandyHeading));
    }

    /// <summary>„Übernehmen“: lädt die Zählung mit dem Soll und zeigt sie als Zählliste (gezählt vorbelegt, nicht änderbar).</summary>
    private async Task AdoptAsync(StockCountSessionDto summary)
    {
        if (_owner.Location is not { } location)
        {
            return;
        }

        var result = await _owner.Api.GetAsync<StockCountSessionDto>($"api/stock/locations/{location.Id}/count-sessions/{summary.Id}").ConfigureAwait(true);
        if (result.Value is not { Status: StockCountSessionStatus.Submitted } session)
        {
            Error = result.Error ?? T(TextKeys.Keys.Stock.Count.Error);
            await LoadHandySessionsAsync().ConfigureAwait(true);
            return;
        }

        if (PlaceOptions.FirstOrDefault(p => p.Id == session.StoragePlaceId) is not { } place)
        {
            Error = T(TextKeys.Keys.Stock.Count.Error2, new { storagePlaceName = session.StoragePlaceName });
            return;
        }

        Error = null;
        SelectedPlace = place;
        ShowAdopted(session);
        IsCounting = true;
        OnPropertyChanged(nameof(IsAdopted));
        Changed();
        RefreshDocument();
    }

    /// <summary>Holt die übernommene Zählung vor der Rückfrage neu; false, wenn sie nicht mehr auf den Abschluss wartet oder keine Antwort kommt.</summary>
    private async Task<bool> RefreshAdoptedAsync(LocationDto location, StockCountSessionDto waiting)
    {
        IsBooking = true;
        var result = await _owner.Api.GetAsync<StockCountSessionDto>($"api/stock/locations/{location.Id}/count-sessions/{waiting.Id}").ConfigureAwait(true);
        IsBooking = false;
        if (!ReferenceEquals(_adopted, waiting))
        {
            return false;
        }

        if (result.Value is not { Status: StockCountSessionStatus.Submitted } session)
        {
            Error = result.Error ?? T(TextKeys.Keys.Stock.Count.Error);
            return false;
        }

        ShowAdopted(session);
        Changed();
        return true;
    }

    private void ShowAdopted(StockCountSessionDto session)
    {
        Rows.Clear();
        _unpriced = [.. _owner.OverviewData?.ForeignItems ?? []];
        foreach (var line in session.Lines)
        {
            var item = _owner.Items.FirstOrDefault(i => i.Id == line.ItemId) ?? new StockItemDto(line.ItemId, line.Name, line.Unit, 0m, 0m, null, true);
            Rows.Add(new CountRow(Priced(item), _owner.Location?.Currency, line.Expected ?? 0m, !HideTarget, Changed, isReadOnly: true) { IsRecounted = line.RecountedSince, Entered = StockFormat.Plain(line.Counted) });
        }

        _adopted = session;
        NotifyBookedChanged();
    }

    private async Task DiscardSessionAsync(StockCountSessionDto session)
    {
        if (_owner.Location is not { } location)
        {
            return;
        }

        var answer = await AskAsyncFor(new ConfirmRequest(T(TextKeys.Keys.Stock.Count.Text),
            T(TextKeys.Keys.Stock.Count.DiscardMessage, new { place = session.StoragePlaceName, by = session.StartedBy ?? T(TextKeys.Keys.Stock.Count.UnknownPerson) }), T(TextKeys.Keys.Stock.Count.Text2))).ConfigureAwait(true);
        if (!answer.IsConfirmed)
        {
            return;
        }

        var result = await _owner.Api.PostAsync<StockCountSessionDto>($"api/stock/locations/{location.Id}/count-sessions/{session.Id}/discard", null).ConfigureAwait(true);
        if (result.Value is null)
        {
            _owner.ShowError(T(TextKeys.Keys.Stock.Count.NotDiscarded, new { reason = result.Error ?? T(TextKeys.Keys.Stock.Count.UnknownError) }));
            return;
        }

        await _owner.ReloadAsync(T(TextKeys.Keys.Stock.Count.Reload)).ConfigureAwait(true);
    }

    /// <summary>„Zurück“ aus einer übernommenen Zählung: die Zählung wartet weiter auf die Leitung.</summary>
    [RelayCommand]
    private async Task LeaveAdoptedAsync()
    {
        Reset();
        await LoadHandySessionsAsync().ConfigureAwait(true);
    }

    /// <summary>Schließt die übernommene Zählung: die API bucht jede Abweichung als Inventur, wie die Windows-Inventur selbst.</summary>
    private async Task<bool> CloseSessionAsync(LocationDto location, StockCountSessionDto session)
    {
        var result = await _owner.Api.PostAsync<StockCountSessionDto>($"api/stock/locations/{location.Id}/count-sessions/{session.Id}/close", null).ConfigureAwait(true);
        IsBooking = false;
        if (result.Value is null)
        {
            Error = result.Error ?? T(TextKeys.Keys.Stock.Count.Error3);
            return false;
        }

        // Die Antwort nennt, was wirklich gebucht ist, auch wenn im letzten Moment jemand neu gezählt hat.
        await ResetAndReloadAsync(result.Value.Lines.Count(l => !l.RecountedSince && l.Counted != l.Expected)).ConfigureAwait(true);
        return true;
    }

    /// <summary>In einem Schritt: Das Ende der Zählung holte sonst den Stand nach, den das Neuladen gleich noch einmal holt.</summary>
    private Task ResetAndReloadAsync(int booked) => _owner.WhileBusyAsync(() =>
    {
        Reset();
        return ReloadAfterBookingAsync(booked);
    });

    private Task ReloadAfterBookingAsync(int booked) => _owner.ReloadAsync(T(TextKeys.Keys.Stock.Count.Booked, new { count = booked }));

    /// <summary>„Zählung starten“: lädt den Soll-Bestand des Lagerorts und zeigt die Zählliste mit allen aktiven Materialien.</summary>
    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartAsync() => await _owner.InOrderAsync(LoadTargetsAsync).ConfigureAwait(true);

    /// <summary>Nach einer eigenen Buchung, die noch unterwegs ist: Ihr Soll enthielte die Menge vielleicht schon, und sie zählte doppelt.</summary>
    private async Task<bool> LoadTargetsAsync()
    {
        if (_owner.Location is not { } location || SelectedPlace is not { } place)
        {
            return false;
        }

        var result = await _owner.Api.GetAsync<StoragePlaceLevelsDto>($"api/stock/locations/{location.Id}/storage-places/{place.Id}/levels").ConfigureAwait(true);
        if (result.Value is not { } levels)
        {
            Error = result.Error ?? T(TextKeys.Keys.Stock.Count.Error4);
            return false;
        }

        Error = null;
        var target = levels.Items.ToDictionary(l => l.ItemId, l => l.Quantity);
        _unpriced = [.. levels.ForeignItems ?? []];
        Rows.Clear();
        foreach (var item in _owner.Items.Where(i => i.IsActive))
        {
            Rows.Add(new CountRow(Priced(item), _owner.Location?.Currency, target.GetValueOrDefault(item.Id), !HideTarget, Changed));
        }

        IsCounting = true;
        Changed();
        return true;
    }

    [RelayCommand(CanExecute = nameof(CanBook))]
    private async Task BookAsync() => await BookCountAsync().ConfigureAwait(true);

    /// <summary>Fragt nach und bucht die abweichenden Zeilen; false bei „Abbrechen“, bei einer ungültigen Eingabe (nichts geht an die API) oder bei einem Fehler.</summary>
    public async Task<bool> BookCountAsync()
    {
        if (!CanBook || _owner.Location is not { } location || SelectedPlace is not { } place)
        {
            return false;
        }

        if (Rows.FirstOrDefault(r => r.IsInvalid) is { } invalid)
        {
            Error = T(TextKeys.Keys.Stock.Count.Error5, new { name = invalid.Name, example = StockFormat.Plain(2.5m) });
            RowFocusRequested?.Invoke(invalid);
            return false;
        }

        // Seit dem Übernehmen kann jemand gebucht oder neu gezählt haben: Die Rückfrage soll nennen, was der Abschluss bucht.
        if (_adopted is { } waiting && !await RefreshAdoptedAsync(location, waiting).ConfigureAwait(true))
        {
            return false;
        }

        // Der Stand vom Klick: die Zeilen und ihre Werte werden vor der Rückfrage festgehalten.
        var changes = Rows.Where(r => r.IsChange).Select(r => (Row: r, Quantity: r.Value!.Value, r.Included)).ToList();
        var worth = changes.Sum(c => c.Row.Worth ?? 0);
        var answer = await AskAsyncFor(new ConfirmRequest(T(TextKeys.Keys.Stock.Count.Text3),
            changes.Count == 0 && Rows.Any(r => r.IsRecounted)
                ? T(TextKeys.Keys.Stock.Count.NothingLeft, new { name = place.Name })
                : changes.Count == 0
                ? T(TextKeys.Keys.Stock.Count.Text4, new { name = place.Name })
                : worth != 0 && _unpriced.Count == 0
                    ? T(TextKeys.Keys.Stock.Count.BookMessageWorth, new { count = changes.Count, place = place.Name, worth = Money.Format(worth, _owner.Location?.Currency) })
                    : T(TextKeys.Keys.Stock.Count.BookMessage, new { count = changes.Count, place = place.Name }), T(TextKeys.Keys.Stock.Count.Text5), IsDestructive: false)).ConfigureAwait(true);
        if (!answer.IsConfirmed)
        {
            return false;
        }

        IsBooking = true;
        if (_adopted is { } session)
        {
            return await CloseSessionAsync(location, session).ConfigureAwait(true);
        }

        // Nach einer eigenen Buchung, die noch unterwegs ist: Ihre Menge kommt zum Stand vom Klick dazu.
        // Das Neuladen gehört nicht mehr dazu, sonst wartete die nächste Buchung auch darauf.
        var version = _countVersion;
        var booked = false;
        await _owner.WhileBusyAsync(async () =>
        {
            (booked, var done) = await _owner.InOrderAsync(() => BookRowsAsync(location, place, changes, version)).ConfigureAwait(true);
            if (booked)
            {
                await ReloadAfterBookingAsync(done).ConfigureAwait(true);
            }
            else if (done > 0)
            {
                await _owner.ReloadAsync().ConfigureAwait(true);
            }
        }).ConfigureAwait(true);
        return booked;
    }

    private async Task<(bool Booked, int Done)> BookRowsAsync(LocationDto location, StockPlaceOption place, List<(CountRow Row, decimal Quantity, decimal Included)> changes, int version)
    {
        if (version != _countVersion)
        {
            IsBooking = false; // Beim Warten verworfen, etwa durch einen Standortwechsel.
            return (false, 0);
        }

        var done = 0;
        foreach (var (row, atClick, included) in changes)
        {
            var quantity = atClick + row.Included - included;
            var body = new StockMovementInput(row.Item.Id, StockMovementKind.Count, quantity, StoragePlaceId: place.Id);
            var result = await _owner.Api.PostAsync<List<StockMovementDto>>($"api/stock/locations/{location.Id}/movements", body).ConfigureAwait(true);
            if (result.Value is null)
            {
                IsBooking = false;
                Error = $"{row.Name}: {result.Error ?? T(TextKeys.Keys.Stock.Count.NotBooked)}";
                return (false, done);
            }

            row.MarkBooked(quantity);
            done++;
        }

        IsBooking = false;
        Reset();
        return (true, done);
    }

    /// <summary>Alle Eingaben verwerfen (die Zählliste bleibt, mit leeren Feldern).</summary>
    public void Discard()
    {
        if (IsAdopted)
        {
            Reset();
            return;
        }

        _countVersion++;
        foreach (var row in Rows)
        {
            row.Entered = "";
        }

        Error = null;
    }

    private Task<ConfirmResult> AskAsyncFor(ConfirmRequest request) => _owner.Ask(request);

    private void Changed()
    {
        foreach (var name in new[] { nameof(ChangeCount), nameof(HasInvalid), nameof(WorthSum), nameof(SumText), nameof(WorthSumText), nameof(WorthSumIsNegative), nameof(CanBook), nameof(HasUnsavedChanges),
            nameof(ShowEmpty), nameof(Heading) })
        {
            OnPropertyChanged(name);
        }

        BookCommand.NotifyCanExecuteChanged();
        _owner.NotifyChanged();
    }

    partial void OnSelectedPlaceChanged(StockPlaceOption? value)
    {
        if (_rebuilding)
        {
            return;
        }

        RefreshDocument();
        StartCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(Heading));
        if (IsCounting)
        {
            Reset();
        }
    }
}
