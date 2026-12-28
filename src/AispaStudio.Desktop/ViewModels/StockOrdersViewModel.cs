using System.Collections.ObjectModel;
using System.Text;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Eine Zeile des Bestellvorschlags mit dem Rechenweg der API.</summary>
public sealed record ReorderRow(string Material, string SupplierText, string OnHandText, string UseText, string TargetText, string SuggestedText, string CostText)
{
    public string Summary => StockFormat.WithCode(Code, (Translator ?? Translations.German).Translate(TextKeys.Keys.Stock.OrderRow.Summary,
        new { material = Material, supplier = SupplierText, onHand = OnHandText, use = UseText, target = TargetText, suggested = SuggestedText, cost = CostText }), Translator ?? Translations.German);

    /// <summary>Der Code (Barcode) des Materials, steht klein unter der Bezeichnung; leer ohne Code.</summary>
    public string Code { get; init; } = "";

    public bool HasCode => Code.Length > 0;

    /// <summary>Übersetzer der Liste; ohne Angabe Deutsch.</summary>
    public ITranslator? Translator { private get; init; }

    public override string ToString() => Summary;
}

/// <summary>Angefangene Eingaben zu einer Lieferung; sie überstehen das Neuladen des Lagers.</summary>
internal sealed record KeptDelivery(string? Quantity, string Outstanding, string Batch, DateOnly? ExpiresOn);

/// <summary>Eine Position einer Bestellung; im Entwurf lässt sich die Menge ändern, 0 nimmt sie heraus. Nach dem Bestellen nimmt sie die Lieferung auf, vorbelegt mit dem, was noch aussteht.</summary>
public sealed partial class PurchaseOrderLineRow : ObservableObject
{
    private readonly Action? _changed;
    private readonly string _outstanding;
    private string _saved;
    private readonly ITranslator _translator;

    internal PurchaseOrderLineRow(PurchaseOrderLineDto line, string quantity, Action changed, bool isReceiving, KeptDelivery? kept, ITranslator translator)
    {
        _translator = translator;
        Line = line;
        IsReceiving = isReceiving;
        _saved = StockFormat.Plain(line.Quantity);
        _outstanding = StockFormat.Plain(Math.Max(0, line.Quantity - line.Received));
        Quantity = quantity;
        // Hat inzwischen jemand anderes gebucht, gilt der neue Rest; eine alte Menge könnte sonst doppelt gebucht werden.
        DeliveryQuantity = kept is { Quantity: { } quantityKept } && kept.Outstanding == _outstanding ? quantityKept : _outstanding;
        Batch = kept?.Batch ?? "";
        ExpiresOn = kept?.ExpiresOn;
        _changed = changed;
    }

    public bool IsReceiving { get; }

    public string ReceivedText => _translator.Translate(TextKeys.Keys.Stock.OrderLine.Received, new { quantity = StockFormat.Quantity(Line.Received), unit = Line.Unit });

    public string DeliveryQuantityName => _translator.Translate(TextKeys.Keys.Stock.OrderLine.DeliveryQuantityName, new { item = Line.ItemName, unit = Line.Unit });

    public string BatchName => _translator.Translate(TextKeys.Keys.Stock.OrderLine.BatchName, new { item = Line.ItemName });

    public string ExpiresName => _translator.Translate(TextKeys.Keys.Stock.OrderLine.ExpiresName, new { item = Line.ItemName });

    [ObservableProperty]
    public partial string DeliveryQuantity { get; set; }

    [ObservableProperty]
    public partial string? DeliveryError { get; set; }

    [ObservableProperty]
    public partial string Batch { get; set; }

    [ObservableProperty]
    public partial DateOnly? ExpiresOn { get; set; }

    internal bool HasDeliveryInput => DeliveryQuantity != _outstanding || Batch.Length > 0 || ExpiresOn is not null;

    /// <summary>Auch ein unlesbares Datum ist eine Eingabe.</summary>
    internal bool HasInput => HasDeliveryInput || !IsExpiresValid;

    internal KeptDelivery KeptInput => new(DeliveryQuantity != _outstanding ? DeliveryQuantity : null, _outstanding, Batch, ExpiresOn);

    /// <summary>Das Datumsfeld zeigt keinen Fehler; ein unlesbares Datum käme sonst als „kein Datum“ an. Setzt die Ansicht.</summary>
    public bool IsExpiresValid
    {
        get;
        set => SetProperty(ref field, value);
    } = true;

    internal PurchaseOrderLineDto Line { get; }

    public string Material => Line.SupplierArticleNumber is { } number ? $"{Line.ItemName} ({number})" : Line.ItemName;

    public string Unit => Line.Unit;

    public string PackageText => Line.PackageText ?? "";

    public string OrderedText => $"{StockFormat.Quantity(Line.Quantity)} {Line.Unit}";

    public string QuantityName => _translator.Translate(TextKeys.Keys.Stock.OrderLine.QuantityName, new { item = Line.ItemName, unit = Line.Unit });

    internal bool IsDirty => Quantity != _saved;

    [ObservableProperty]
    public partial string? QuantityError { get; set; }

    internal void Reset()
    {
        Quantity = _saved;
        QuantityError = null;
    }

    internal void MarkSaved() => _saved = Quantity;

    [ObservableProperty]
    public partial string Quantity { get; set; }

    // Im Konstruktor steht _changed noch nicht: die erste Zuweisung ist keine Änderung.
    partial void OnQuantityChanged(string value) => _changed?.Invoke();
}

/// <summary>Eine Bestellung in der Liste; was der Mindestbestellwert verlangt, rechnet die API.</summary>
public sealed partial class PurchaseOrderCard : ObservableObject
{
    private readonly StockOrdersViewModel _owner;

    internal PurchaseOrderCard(PurchaseOrderDto order, IReadOnlyDictionary<Guid, string> keptQuantities, IReadOnlyDictionary<Guid, KeptDelivery> keptDeliveries, string keptNote, StockOrdersViewModel owner)
    {
        Order = order;
        _owner = owner;
        IsReceiving = order.Status is PurchaseOrderStatus.Ordered or PurchaseOrderStatus.PartiallyReceived;
        DeliveryNote = keptNote;
        Lines = [.. order.Lines.Select(l => new PurchaseOrderLineRow(l, keptQuantities.GetValueOrDefault(l.Id) ?? StockFormat.Plain(l.Quantity), Touch, IsReceiving, keptDeliveries.GetValueOrDefault(l.Id), owner.CardTranslator))];
        SendCommand = new AsyncRelayCommand(() => _owner.SendAsync(this), () => CanSend);
        SaveCommand = new AsyncRelayCommand(() => _owner.SaveAsync(this), () => IsDirty);
        DiscardCommand = new AsyncRelayCommand(() => _owner.DiscardDraftAsync(this));
        MarkOrderedCommand = new AsyncRelayCommand(() => _owner.MarkOrderedAsync(this));
        ShowTextCommand = new AsyncRelayCommand(() => _owner.ShowTextAsync(this));
        DeliverCommand = new AsyncRelayCommand(() => _owner.DeliverAsync(this));
        CloseCommand = new AsyncRelayCommand(() => _owner.CloseAsync(this));
        Document = new DocumentActionsViewModel(OrderSource(order, owner.CardTranslator), owner.Api, owner.DocumentDialogs, translator: owner.CardTranslator) { ShowToast = owner.ShowMessage, Sent = owner.ReloadStock };
        owner.CatchUpAfter(Document);
        foreach (var command in Commands)
        {
            command.PropertyChanged += (_, _) => owner.CatchUp();
        }

        foreach (var line in Lines)
        {
            line.PropertyChanged += (_, _) => owner.CatchUp();
        }
    }

    private AsyncRelayCommand[] Commands => [SendCommand, SaveCommand, DiscardCommand, MarkOrderedCommand, ShowTextCommand, DeliverCommand, CloseCommand];

    internal PurchaseOrderDto Order { get; }

    public IReadOnlyList<PurchaseOrderLineRow> Lines { get; }

    /// <summary>Knopfblock „Drucken · PDF speichern · Per Mail senden“ für die Bestellung als PDF (PDF-Ausgaben F, ADR 0092); die Adresse des Lieferanten ist vorbelegt.</summary>
    public DocumentActionsViewModel Document { get; }

    /// <summary>Vermerke „Gesendet am … an …“, damit Doppelsendungen auffallen.</summary>
    public IReadOnlyList<string> SentMailLines => Order.SentMails is { } sent
        ? [.. sent.Select(m => _owner.CardTranslator.Translate(m.SentBy is null ? TextKeys.Keys.Stock.OrderRow.SentMail : TextKeys.Keys.Stock.OrderRow.SentMailBy,
            new { date = $"{DisplayFormats.Current.Date(DayLayout.Local(m.SentAt, _owner.Zone))} {DisplayFormats.Time(DayLayout.Local(m.SentAt, _owner.Zone))}", to = m.To, by = m.SentBy }))]
        : [];

    public bool HasSentMails => SentMailLines.Count > 0;

    /// <summary>Pfade des Bestell-PDFs und der Mail an den Lieferanten; die Rechte prüft die API (ManageLocation), die Maske gibt es nur dafür.</summary>
    internal static DocumentSource OrderSource(PurchaseOrderDto order, ITranslator? translator = null) =>
        new((translator ?? Translations.German).Translate(TextKeys.Keys.Stock.OrderRow.OrderTitle, new { number = order.Number }), $"api/purchase-orders/{order.Id}/pdf", $"api/purchase-orders/{order.Id}/send");

    public AsyncRelayCommand SendCommand { get; }

    public AsyncRelayCommand SaveCommand { get; }

    public AsyncRelayCommand DiscardCommand { get; }

    public AsyncRelayCommand MarkOrderedCommand { get; }

    public AsyncRelayCommand ShowTextCommand { get; }

    public AsyncRelayCommand DeliverCommand { get; }

    public AsyncRelayCommand CloseCommand { get; }

    /// <summary>Bestellt oder teilweise geliefert: jetzt lässt sich eine Lieferung buchen.</summary>
    public bool IsReceiving { get; }

    public bool IsPartial => Order.Status == PurchaseOrderStatus.PartiallyReceived;

    [ObservableProperty]
    public partial string DeliveryNote { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOrderText))]
    public partial string? OrderText { get; set; }

    public bool HasOrderText => OrderText is not null;

    [ObservableProperty]
    public partial string? CopyHint { get; set; }

    public void ConfirmCopied() => CopyHint = _owner.CardTranslator.Translate(TextKeys.Keys.Stock.OrderText.Copied);

    public void ReportClipboardMissing() => CopyHint = _owner.CardTranslator.Translate(TextKeys.Keys.Stock.OrderText.ClipboardMissing);

    public string CloseText => IsPartial ? _owner.Translate(TextKeys.Keys.Stock.Orders.CloseComplete) : _owner.Translate(TextKeys.Keys.Stock.Orders.CloseCancel);

    public string CloseName => IsPartial ? _owner.Translate(TextKeys.Keys.Stock.Orders.CloseCompleteName, new { number = Order.Number }) : _owner.Translate(TextKeys.Keys.Stock.Orders.CloseCancelName, new { number = Order.Number });

    public string MarkOrderedName => _owner.Translate(TextKeys.Keys.Stock.Orders.MarkOrderedName, new { number = Order.Number });

    public string ShowTextName => _owner.Translate(TextKeys.Keys.Stock.Orders.ShowTextName, new { number = Order.Number });

    public string OrderTextName => _owner.Translate(TextKeys.Keys.Stock.Orders.OrderTextName, new { number = Order.Number });

    public string CopyTextName => _owner.Translate(TextKeys.Keys.Stock.Orders.CopyTextName, new { number = Order.Number });

    public string DeliverName => _owner.Translate(TextKeys.Keys.Stock.Orders.DeliverName, new { number = Order.Number });

    public string DeliveryNoteName => _owner.Translate(TextKeys.Keys.Stock.Orders.DeliveryNoteName, new { number = Order.Number });

    public string Title => _owner.Translate(TextKeys.Keys.Stock.Orders.Title, new { number = Order.Number, supplier = Order.Supplier });

    public string StatusText => StockFormat.OrderStatus(Order.Status, _owner.CardTranslator);

    public string TotalText => Order.Total is { } total ? Money.Format(total, Order.Currency ?? _owner.Currency) : "–";

    public bool IsDraft => Order.Status == PurchaseOrderStatus.Draft;

    public bool IsNotDraft => !IsDraft;

    public bool HasMail => Order.SupplierEmail is not null;

    public bool CanSend => IsDraft && HasMail;

    public bool ShowMissingMail => IsDraft && !HasMail;

    public string MailText => _owner.Translate(TextKeys.Keys.Stock.Orders.MailText, new { supplierEmail = Order.SupplierEmail });

    /// <summary>Auch ohne bekannte Summe: Dann ist der Mindestbestellwert nicht prüfbar und der Hinweis sagt das.</summary>
    public bool IsBelowMinimum => IsDraft && Order.MissingToMinimum != 0;

    public string MinimumWarning => WarningOf(Order, _owner.Currency, _owner.CardTranslator);

    public string SendName => _owner.Translate(TextKeys.Keys.Stock.Orders.SendName, new { number = Order.Number });

    public string SaveName => _owner.Translate(TextKeys.Keys.Stock.Orders.SaveName, new { number = Order.Number });

    /// <summary>Hinweis am Knopf „Mengen speichern“; gesperrt nennt er den Grund.</summary>
    public string SaveTip => IsDirty ? _owner.Translate(TextKeys.Keys.Stock.Orders.SaveTip) : _owner.Translate(TextKeys.Keys.Stock.Orders.SaveTipDisabled);

    public string DiscardName => _owner.Translate(TextKeys.Keys.Stock.Orders.DiscardName, new { number = Order.Number });

    internal bool IsDirty => IsDraft && Lines.Any(l => l.IsDirty);

    /// <summary>An dieser Bestellung arbeitet jemand: Mengen, Lieferung, Lieferschein oder ein laufender Befehl. Was in einer inzwischen abgeschlossenen Bestellung stehen blieb, sieht niemand mehr und zählt nicht.</summary>
    internal bool HasWorkInProgress => IsDirty || (IsReceiving && (DeliveryNote.Length > 0 || Lines.Any(l => l.HasInput))) || Document.IsBusy
        || Commands.Any(c => c.IsRunning);

    partial void OnDeliveryNoteChanged(string value) => _owner.CatchUp();

    /// <summary>Zeigt die Karte schon genau diesen Stand? Listen vergleicht ein Record nur nach Referenz, deshalb Zeilen und Vermerke für sich.</summary>
    internal bool Shows(PurchaseOrderDto order) => Order with { Lines = order.Lines, SentMails = order.SentMails } == order
        && Order.Lines.SequenceEqual(order.Lines) && (Order.SentMails ?? []).SequenceEqual(order.SentMails ?? []);

    internal static string WarningOf(PurchaseOrderDto order, string? locationCurrency, ITranslator? translator = null)
    {
        var currency = order.Currency ?? locationCurrency;
        return order.MissingToMinimum is { } missing
            ? (translator ?? Translations.German).Translate(TextKeys.Keys.Stock.OrderRow.BelowMinimum,
                new { minimum = Money.Format(order.MinimumOrderValue ?? 0, currency), missing = Money.Format(missing, currency) })
            : (translator ?? Translations.German).Translate(TextKeys.Keys.Stock.OrderRow.MinimumUnknown, new { minimum = Money.Format(order.MinimumOrderValue ?? 0, currency) });
    }

    private void Touch()
    {
        OrderText = null; // Der Text nennt die alte Menge und darf so nicht in eine Mail.
        SaveCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(SaveTip));
        _owner.NotifyChanged();
    }
}

/// <summary>
/// Bestellungen des Lagers (R05 Slice 113, Ä251; Slice 123, Ä223): oben der Bestellvorschlag mit Rechenweg, darunter die Bestellungen. Entwürfe lassen sich ändern, verwerfen und nach der Bestätigung per Mail an den Lieferanten schicken;
/// nichts geht ohne diese Bestätigung hinaus. Wer selbst bestellt, nimmt den Bestelltext und markiert die Bestellung als bestellt. Danach bucht die Maske Lieferungen, auch in Teilen. Nur mit ManageLocation; gerechnet und gesendet wird in der API.
/// </summary>
public sealed partial class StockOrdersViewModel : LocalizedViewModel, IEditableArea
{
    private readonly StockViewModel _owner;

    /// <summary>Währung des gewählten Standorts.</summary>
    internal string? Currency => _owner.Location?.Currency;

    internal StockOrdersViewModel(StockViewModel owner) : base(owner.PartTranslator, nameof(Title))
    {
        _owner = owner;
        CreateDraftsCommand.PropertyChanged += (_, _) => CatchUp();
    }

    /// <summary>Eine Eingabe oder ein Befehl kann zu Ende sein: das Lager holt nach, was seitdem fällig ist.</summary>
    internal void CatchUp() => _owner.CatchUp();

    internal void CatchUpAfter(DocumentActionsViewModel document) => _owner.CatchUpAfter(null, document);

    /// <summary>Der Übersetzer für die Bestellkarten.</summary>
    internal ITranslator CardTranslator => Translator;

    /// <summary>Text aus dem Katalog für die Karten der Bestellungen, die kein eigenes ViewModel mit Übersetzer sind.</summary>
    internal string Translate(string key, object? values = null) => T(key, values);

    public string Title => T(TextKeys.Keys.Stock.Orders.AreaTitle);

    internal IWorkstationApi Api => _owner.Api;

    internal IConfirmDialogs? DocumentDialogs => _owner.Dialogs;

    internal TimeZoneInfo Zone => _owner.Time.LocalTimeZone;

    /// <summary>Meldung der Maske nach dem Speichern, Drucken oder Senden eines Bestell-PDFs.</summary>
    internal void ShowMessage(string text) => _owner.ShowMessage(text);

    /// <summary>Nach dem Senden: lädt das Lager neu, damit der Vermerk an der Bestellung steht.</summary>
    internal void ReloadStock() => _ = _owner.ReloadAsync();

    public ObservableCollection<ReorderRow> Suggestions { get; } = [];

    public ObservableCollection<PurchaseOrderCard> Orders { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoadError))]
    public partial string? LoadError { get; private set; }

    public bool HasLoadError => LoadError is not null;

    public bool HasSuggestions => Suggestions.Count > 0;

    public bool ShowNoSuggestions => !HasLoadError && !HasSuggestions;

    public bool HasOrders => Orders.Count > 0;

    public bool ShowNoOrders => !HasLoadError && !HasOrders;

    public bool HasUnsavedChanges => Orders.Any(o => o.IsDirty);

    internal bool HasWorkInProgress => Orders.Any(o => o.HasWorkInProgress) || CreateDraftsCommand.IsRunning;

    internal void Apply(List<PurchaseOrderDto>? orders, List<ReorderSuggestionDto>? suggestions)
    {
        LoadError = orders is null || suggestions is null ? T(TextKeys.Keys.Stock.Orders.LoadError) : null;
        Suggestions.Clear();
        foreach (var line in suggestions ?? [])
        {
            Suggestions.Add(new ReorderRow(line.ItemName, line.Supplier ?? T(TextKeys.Keys.Stock.Orders.NoSupplier), $"{StockFormat.Quantity(line.OnHand)} {line.Unit}", Use(line), $"{StockFormat.Quantity(line.Target)} {line.Unit}",
                line.PackageText ?? $"{StockFormat.Quantity(line.Suggested)} {line.Unit}", line.Cost is { } cost ? Money.Format(cost, _owner.Location?.Currency) : "–")
            { Translator = Translator, Code = _owner.CodeOf(line.ItemId) });
        }


        // Ein Ladefehler lässt den alten Stand stehen, sonst wären angefangene Eingaben ohne Rückfrage weg.
        if (orders is null)
        {
            OnPropertyChanged(nameof(HasSuggestions));
            OnPropertyChanged(nameof(ShowNoSuggestions));
            return;
        }

        // Eine angefangene Eingabe bleibt stehen, wenn das Lager neu lädt.
        var lines = Orders.SelectMany(o => o.Lines).ToList();
        var kept = lines.Where(l => l.IsDirty).ToDictionary(l => l.Line.Id, l => l.Quantity);
        var keptDeliveries = lines.Where(l => l.HasDeliveryInput).ToDictionary(l => l.Line.Id, l => l.KeptInput);
        var keptNotes = Orders.ToDictionary(o => o.Order.Id, o => o.DeliveryNote);
        var keptTexts = Orders.ToDictionary(o => o.Order.Id, o => o.OrderText);
        // Unveränderte Karten bleiben dieselben und an ihrem Platz: ein Feld darin behält den Fokus.
        for (var i = 0; i < orders.Count; i++)
        {
            var order = orders[i];
            var known = Orders.Skip(i).FirstOrDefault(o => o.Order.Id == order.Id);
            if (known?.Shows(order) == true)
            {
                if (!ReferenceEquals(Orders[i], known))
                {
                    Orders.Move(Orders.IndexOf(known), i);
                }

                continue;
            }

            if (known is not null)
            {
                Orders.Remove(known);
            }

            Orders.Insert(i, new PurchaseOrderCard(order, kept, keptDeliveries, keptNotes.GetValueOrDefault(order.Id) ?? "", this) { OrderText = keptTexts.GetValueOrDefault(order.Id) });
        }

        while (Orders.Count > orders.Count)
        {
            Orders.RemoveAt(Orders.Count - 1);
        }

        NotifyListChanged();
    }

    /// <summary>Beim Standortwechsel: Bestellungen des alten Standorts dürfen nicht buchbar stehen bleiben, auch wenn das Laden scheitert.</summary>
    internal void Reset()
    {
        Orders.Clear();
        NotifyListChanged();
    }

    private void NotifyListChanged()
    {
        foreach (var name in new[] { nameof(HasSuggestions), nameof(ShowNoSuggestions), nameof(HasOrders), nameof(ShowNoOrders), nameof(HasUnsavedChanges) })
        {
            OnPropertyChanged(name);
        }
    }

    private string Use(ReorderSuggestionDto line)
    {
        var booked = T(line.OnOrder > 0 ? TextKeys.Keys.Stock.OrderRow.BookedOrdered : TextKeys.Keys.Stock.OrderRow.Booked,
            new { quantity = StockFormat.Quantity(line.BookedUse), unit = line.Unit, ordered = StockFormat.Quantity(line.OnOrder) });
        return line.LeadTimeDays is { } days
            ? T(TextKeys.Keys.Stock.OrderRow.DailyUse, new { use = StockFormat.Quantity(line.DailyUse), unit = line.Unit, count = days, booked })
            : T(TextKeys.Keys.Stock.OrderRow.NoLeadTime, new { booked });
    }

    [RelayCommand]
    private async Task CreateDraftsAsync()
    {
        if (_owner.Location is not { } location)
        {
            return;
        }

        var result = await _owner.Api.PostAsync<List<PurchaseOrderDto>>($"api/stock/locations/{location.Id}/orders/from-suggestions", null).ConfigureAwait(true);
        if (result.Value is not { } created)
        {
            _owner.ShowError(result.Error ?? T(TextKeys.Keys.Stock.Orders.ShowError));
            return;
        }

        await _owner.ReloadAsync(created.Count switch
        {
            0 => T(TextKeys.Keys.Stock.Orders.Reload),
            1 => T(TextKeys.Keys.Stock.Orders.Reload2),
            _ => T(TextKeys.Keys.Stock.Orders.DraftsCreated, new { count = created.Count }),
        }, isNotice: created.Count == 0).ConfigureAwait(true);
    }

    internal async Task SendAsync(PurchaseOrderCard card)
    {
        // Geänderte Mengen zuerst speichern: den fehlenden Betrag zum neuen Stand rechnet die API.
        var saved = card.IsDirty;
        var order = saved ? await SaveQuantitiesAsync(card).ConfigureAwait(true) : card.Order;
        if (order is null)
        {
            return;
        }

        var warning = order.MissingToMinimum != 0 ? $"{PurchaseOrderCard.WarningOf(order, Currency, Translator)} " : "";
        var answer = await _owner.Ask(new ConfirmRequest(T(TextKeys.Keys.Stock.Orders.Text, new { number = card.Order.Number }),
            T(TextKeys.Keys.Stock.Orders.Text2, new { warning, supplierEmail = card.Order.SupplierEmail }), T(TextKeys.Keys.Stock.Orders.Text3), IsDestructive: false)).ConfigureAwait(true);
        if (!answer.IsConfirmed)
        {
            if (saved)
            {
                await _owner.ReloadAsync(T(TextKeys.Keys.Stock.Orders.Reload3, new { number = card.Order.Number })).ConfigureAwait(true);
            }

            return;
        }

        var result = await _owner.Api.PostAsync<PurchaseOrderDto>($"api/stock/orders/{card.Order.Id}/send", null).ConfigureAwait(true);
        if (result.Value is null)
        {
            // Die Mengen sind vielleicht schon gespeichert: Stand der API zeigen, dann den Fehler.
            await _owner.ReloadAsync().ConfigureAwait(true);
            _owner.ShowError(result.Error ?? T(TextKeys.Keys.Stock.Orders.ShowError2));
            return;
        }

        await _owner.ReloadAsync(T(TextKeys.Keys.Stock.Orders.Reload4, new { number = card.Order.Number })).ConfigureAwait(true);
    }

    internal async Task SaveAsync(PurchaseOrderCard card)
    {
        if (await SaveQuantitiesAsync(card).ConfigureAwait(true) is not null)
        {
            await _owner.ReloadAsync(T(TextKeys.Keys.Stock.Orders.Reload5, new { number = card.Order.Number })).ConfigureAwait(true);
        }
    }

    private async Task<PurchaseOrderDto?> SaveQuantitiesAsync(PurchaseOrderCard card)
    {
        var lines = new List<PurchaseOrderLineInput>();
        var valid = true;
        foreach (var row in card.Lines)
        {
            var parsed = StockFormat.Parse(row.Quantity);
            row.QuantityError = parsed is null or < 0 ? T(TextKeys.Keys.Stock.Orders.QuantityError) : null;
            valid &= row.QuantityError is null;
            if (parsed is { } amount && amount > 0)
            {
                lines.Add(new PurchaseOrderLineInput(row.Line.ItemId, amount, row.Line.UnitCost));
            }
        }

        if (!valid)
        {
            return null;
        }

        var result = await _owner.Api.PutAsync<PurchaseOrderDto>($"api/stock/orders/{card.Order.Id}", new PurchaseOrderInput(card.Order.Supplier, lines, card.Order.Note)).ConfigureAwait(true);
        if (result.Value is null)
        {
            _owner.ShowError(result.Error ?? T(TextKeys.Keys.Stock.Orders.ShowError3));
            return null;
        }

        foreach (var row in card.Lines)
        {
            row.MarkSaved();
        }

        NotifyChanged();
        return result.Value;
    }

    internal async Task DiscardDraftAsync(PurchaseOrderCard card)
    {
        var answer = await _owner.Ask(new ConfirmRequest(T(TextKeys.Keys.Stock.Orders.Text4, new { number = card.Order.Number }), T(TextKeys.Keys.Stock.Orders.Text5), T(TextKeys.Keys.Common.Action.Discard))).ConfigureAwait(true);
        if (!answer.IsConfirmed)
        {
            return;
        }

        var result = await _owner.Api.PostAsync<PurchaseOrderDto>($"api/stock/orders/{card.Order.Id}/close", null).ConfigureAwait(true);
        if (result.Value is null)
        {
            _owner.ShowError(result.Error ?? T(TextKeys.Keys.Stock.Orders.ShowError4));
            return;
        }

        foreach (var row in card.Lines)
        {
            row.Reset();
        }

        await _owner.ReloadAsync(T(TextKeys.Keys.Stock.Orders.Reload6, new { number = card.Order.Number })).ConfigureAwait(true);
    }

    /// <summary>Für alle, die selbst beim Lieferanten bestellen: es geht keine Mail hinaus. Geänderte Mengen zuerst speichern, sonst gälten die alten.</summary>
    internal async Task MarkOrderedAsync(PurchaseOrderCard card)
    {
        if (card.IsDirty && await SaveQuantitiesAsync(card).ConfigureAwait(true) is null)
        {
            return;
        }

        var result = await _owner.Api.PostAsync<PurchaseOrderDto>($"api/stock/orders/{card.Order.Id}/ordered", null).ConfigureAwait(true);
        if (result.Value is null)
        {
            await _owner.ReloadAsync().ConfigureAwait(true);
            _owner.ShowError(result.Error ?? T(TextKeys.Keys.Stock.Orders.ShowError5));
            return;
        }

        await _owner.ReloadAsync(T(TextKeys.Keys.Stock.Orders.Reload7, new { number = card.Order.Number })).ConfigureAwait(true);
    }

    /// <summary>Holt den Bestelltext der API zum Kopieren. Geänderte Mengen zuerst speichern; das Neuladen baut die Karte neu, der Text gehört an die neue.</summary>
    internal async Task ShowTextAsync(PurchaseOrderCard card)
    {
        var id = card.Order.Id;
        if (card.IsDirty)
        {
            if (await SaveQuantitiesAsync(card).ConfigureAwait(true) is null)
            {
                return;
            }

            await _owner.ReloadAsync(T(TextKeys.Keys.Stock.Orders.Reload8, new { number = card.Order.Number })).ConfigureAwait(true);
        }

        var result = await _owner.Api.GetBytesAsync($"api/stock/orders/{id}/text").ConfigureAwait(true);
        if (result.Value is null)
        {
            _owner.ShowError(result.Error ?? T(TextKeys.Keys.Stock.Orders.ShowError6));
            return;
        }

        if (Orders.FirstOrDefault(o => o.Order.Id == id) is { } current)
        {
            current.OrderText = Encoding.UTF8.GetString(result.Value);
        }
    }

    /// <summary>Bucht die Lieferung; Mengen und Stand prüft und rechnet die API. Eine Position mit 0 kam nicht und geht nicht mit.</summary>
    internal async Task DeliverAsync(PurchaseOrderCard card)
    {
        // Das Neuladen gehört nicht zur Reihenfolge, sonst wartete die nächste Buchung auch darauf.
        if (await _owner.InOrderAsync(() => DeliverInOrderAsync(card)).ConfigureAwait(true))
        {
            await _owner.ReloadAsync(T(TextKeys.Keys.Stock.Orders.Reload9, new { number = card.Order.Number })).ConfigureAwait(true);
        }
    }

    /// <summary>Wahr, wenn gebucht ist.</summary>
    private async Task<bool> DeliverInOrderAsync(PurchaseOrderCard card)
    {
        var lines = new List<PurchaseOrderDeliveryLineInput>();
        var valid = true;
        foreach (var row in card.Lines)
        {
            var parsed = StockFormat.Parse(row.DeliveryQuantity);
            row.DeliveryError = parsed is null or < 0 ? T(TextKeys.Keys.Stock.Orders.DeliveryError) : null;
            valid &= row.DeliveryError is null && row.IsExpiresValid;
            if (parsed is { } amount && amount > 0)
            {
                lines.Add(new PurchaseOrderDeliveryLineInput(row.Line.Id, amount, null, Blank(row.Batch), row.ExpiresOn));
            }
        }

        if (!valid)
        {
            return false;
        }

        // Eine Lieferung geht immer ins Hauptlager.
        var mainId = _owner.MainPlace?.Id ?? Guid.Empty;
        var result = await _owner.Api.PostAsync<PurchaseOrderDto>($"api/stock/orders/{card.Order.Id}/deliveries", new PurchaseOrderDeliveryInput(lines, Blank(card.DeliveryNote))).ConfigureAwait(true);
        if (result.Value is null)
        {
            // Bei einer Zeitüberschreitung kann die API gebucht haben: Stand zeigen, sonst bucht der zweite Klick doppelt.
            await _owner.ReloadAsync().ConfigureAwait(true);
            if (result.Status == 0)
            {
                // Ohne Antwort zeigt erst der neue Stand, ob gebucht ist. Bei einer Ablehnung stammt ein Zuwachs von jemand anderem.
                var arrived = (Orders.FirstOrDefault(o => o.Order.Id == card.Order.Id)?.Order.Lines ?? [])
                    .Select(l => (l.ItemId, mainId, Quantity: l.Received - (card.Order.Lines.FirstOrDefault(old => old.Id == l.Id)?.Received ?? l.Received))).Where(l => l.Quantity != 0).ToList();
                _owner.Count.Include(arrived);
                if (arrived.Count == 0)
                {
                    _owner.Count.MarkUnclear();
                }
            }

            _owner.ShowError(result.Error ?? T(TextKeys.Keys.Stock.Orders.ShowError7));
            return false;
        }

        _owner.Count.Include(lines.Select(l => (card.Lines.First(r => r.Line.Id == l.LineId).Line.ItemId, mainId, l.Quantity)));

        // Gebucht: was hier stand, darf nach dem Neuladen nicht als neue Lieferung stehen bleiben.
        Forget(card);
        return true;
    }

    /// <summary>Storniert eine bestellte Bestellung oder schließt sie nach einer Teillieferung ab; beides nur nach der Rückfrage.</summary>
    internal async Task CloseAsync(PurchaseOrderCard card)
    {
        var number = card.Order.Number;
        var answer = await _owner.Ask(card.IsPartial
            ? new ConfirmRequest(T(TextKeys.Keys.Stock.Orders.Text6, new { number }), T(TextKeys.Keys.Stock.Orders.Text7), T(TextKeys.Keys.Stock.Orders.Text8))
            : new ConfirmRequest(T(TextKeys.Keys.Stock.Orders.Text9, new { number }), T(TextKeys.Keys.Stock.Orders.Text10), T(TextKeys.Keys.Common.Action.CancelBooking))).ConfigureAwait(true);
        if (!answer.IsConfirmed)
        {
            return;
        }

        var result = await _owner.Api.PostAsync<PurchaseOrderDto>($"api/stock/orders/{card.Order.Id}/close", null).ConfigureAwait(true);
        if (result.Value is null)
        {
            _owner.ShowError(result.Error ?? T(TextKeys.Keys.Stock.Orders.ShowError8));
            return;
        }

        Forget(card);
        await _owner.ReloadAsync(card.IsPartial ? T(TextKeys.Keys.Stock.Orders.Reload10, new { number }) : T(TextKeys.Keys.Stock.Orders.Reload11, new { number })).ConfigureAwait(true);
    }

    /// <summary>Nimmt die Karte heraus, auch wenn ein Neuladen sie während des Buchens ersetzt hat.</summary>
    private void Forget(PurchaseOrderCard card)
    {
        if (Orders.FirstOrDefault(o => o.Order.Id == card.Order.Id) is { } current)
        {
            Orders.Remove(current);
        }

        NotifyListChanged();
        NotifyChanged();
    }

    private static string? Blank(string text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    public async Task<bool> SaveChangesAsync()
    {
        foreach (var card in Orders.Where(o => o.IsDirty).ToList())
        {
            if (await SaveQuantitiesAsync(card).ConfigureAwait(true) is null)
            {
                return false;
            }
        }

        await _owner.ReloadAsync(T(TextKeys.Keys.Common.State.SavedSentence)).ConfigureAwait(true);
        return true;
    }

    public void Discard()
    {
        foreach (var row in Orders.SelectMany(o => o.Lines))
        {
            row.Reset();
        }
    }

    internal void NotifyChanged()
    {
        OnPropertyChanged(nameof(HasUnsavedChanges));
        _owner.NotifyChanged();
    }
}
