using System.Collections.ObjectModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Beleg in der Tagesliste.</summary>
public sealed record ReceiptListItem(string Number, string Time, string Total, string Payments, bool IsVoid, bool IsVoided, ReceiptDto Receipt, string? Relation = null)
{
    public ITranslator? Texts { get; init; }

    /// <summary>Name für Screenreader wie angezeigt: Uhrzeit, Nummer, „Stornobeleg“ bzw. „storniert“, Zahlungsart, Betrag („10:15, Nr. 42, Karte, € 89,00“).</summary>
    public string AccessibleName => AccessibleNames.Join(Time, Number, IsVoid ? (Texts ?? Translations.German).Translate(TextKeys.Keys.Pos.Receipts.VoidReceipt) : null, IsVoided ? (Texts ?? Translations.German).Translate(TextKeys.Keys.Pos.Receipts.Voided) : null, Payments, Total);
}

/// <summary>Bereich der Kassa: kassieren, Belege des Tages, Kassenlade und Tagesabschluss.</summary>
public enum PosMode
{
    Checkout,
    Receipts,
    Closing,
}

/// <summary>
/// Belege, Einlage/Entnahme und Tagesabschluss. Was gilt, rechnet der Server (Bericht, Soll-Bestand, Differenz);
/// die App zeigt vor dem Abschluss nur die Differenz aus der Eingabe als Vorschau.
/// </summary>
public partial class PosViewModel
{
    public ObservableCollection<ReceiptListItem> Receipts { get; } = [];

    /// <summary>Wie viele Tage vor heute der Reiter „Belege“ zeigt (0 = heute); beim Öffnen des Reiters wieder 0.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReceiptsTitle), nameof(ReceiptsEmptyText))]
    [NotifyCanExecuteChangedFor(nameof(ShowNextReceiptDayCommand))]
    public partial int ReceiptDaysBack { get; set; }

    private DateOnly ReceiptDay => Today.AddDays(-ReceiptDaysBack);

    /// <summary>Wartezeit nach dem letzten Tastendruck, bevor die Suche in „Belege“ den Server fragt.</summary>
    public static readonly TimeSpan ReceiptSearchDelay = TimeSpan.FromMilliseconds(300);

    private int _receiptsVersion;
    private int _receiptSearchVersion;
    private bool _syncingReceiptFilter;

    /// <summary>Der Tag im Datumsfeld neben den Pfeilen; ein anderer Tag springt direkt dorthin.</summary>
    [ObservableProperty]
    public partial DateOnly? ReceiptDate { get; set; }

    /// <summary>Suchtext im Reiter „Belege“: Belegnummer oder Gast, über alle Tage der Kassa.</summary>
    [ObservableProperty]
    public partial string ReceiptSearch { get; set; } = "";

    /// <summary>Der Suchtext, zu dem die Liste gehört (leer: Liste des Tages).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReceiptsTitle), nameof(ReceiptsEmptyText), nameof(ReceiptsLimitHint))]
    public partial string AppliedReceiptSearch { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasReceiptsError))]
    public partial string? ReceiptsError { get; set; }

    [ObservableProperty]
    public partial bool IsLoadingReceipts { get; set; }

    public bool HasReceiptsError => ReceiptsError is not null;

    /// <summary>Der letzte Tag, den das Datumsfeld wählen lässt: heute.</summary>
    public DateOnly ReceiptDayLimit => Today;

    /// <summary>Hinweis unter der Liste, wenn die Suche an die Obergrenze des Servers stößt.</summary>
    public string? ReceiptsLimitHint => AppliedReceiptSearch.Length > 0 && Receipts.Count >= ReceiptSearchLimit
        ? T(TextKeys.Keys.Pos.Receipts.SearchLimit, new { count = ReceiptSearchLimit })
        : null;

    private const int ReceiptSearchLimit = 50;

    private (int Matching, int? All)? _receiptCount;

    /// <summary>
    /// Zählzeile über den Belegen (Design-Brief 5.6): „18 Belege“ am Tag, mit Suche „7 von 2.914 Belegen“ dieser Kassa. Nennt der Server die Zahl nicht, steht nur die der
    /// gezeigten Belege da; <c>null</c>, solange nichts geladen ist oder die Zahl zur Suche noch kommt.
    /// </summary>
    public string? ReceiptsCountText => _receiptCount is { } count
        ? ListCountText(TextKeys.Keys.Pos.Receipts.Count, TextKeys.Keys.Pos.Receipts.CountFiltered, count.Matching, count.All ?? count.Matching, count.All is not null)
        : null;

    private void ShowReceiptCount((int Matching, int? All)? count)
    {
        _receiptCount = count;
        OnPropertyChanged(nameof(ReceiptsCountText));
    }

    public string ReceiptsTitle => AppliedReceiptSearch.Length > 0 ? T(TextKeys.Keys.Pos.Receipts.TitleSearch) : ReceiptDaysBack switch
    {
        0 => T(TextKeys.Keys.Pos.View.ReceiptsTitle),
        1 => T(TextKeys.Keys.Pos.View.ReceiptsTitle2),
        _ => T(TextKeys.Keys.Pos.Receipts.TitleDay, new { date = DayLayout.DateText(ReceiptDay) }),
    };

    public string ReceiptsEmptyText => AppliedReceiptSearch.Length > 0 ? T(TextKeys.Keys.Pos.Receipts.SearchEmpty) : ReceiptDaysBack == 0
        ? T(TextKeys.Keys.Pos.View.ReceiptsEmptyText)
        : T(TextKeys.Keys.Pos.View.ReceiptsEmptyText2);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCheckout), nameof(IsReceipts), nameof(IsClosing))]
    public partial PosMode Mode { get; set; }

    // Die Erfassung des Rechnungsempfängers gehört zum Beleg im Reiter, in dem sie begann; die Gutscheinsuche zur Zahlung unter „Kassieren“.
    partial void OnModeChanged(PosMode value)
    {
        ShowPayments();
        CancelInvoice();
        VoucherSearch = null;
        PastClosings = null;
        ArticleForm = null;
        // Zurück auf „Kassieren“ steht wieder die Rechnung oder der Beleg da, nicht die aufgeklappte Liste (T-506).
        IsDayListOpen = false;
        if ((value == PosMode.Checkout ? Receipt : SelectedReceipt)?.Receipt.Id != _printTextReceiptId)
        {
            ShowPrintText(null, null);
        }
    }

    public bool IsCheckout => Mode == PosMode.Checkout;

    public bool IsReceipts => Mode == PosMode.Receipts;

    public bool IsClosing => Mode == PosMode.Closing;

    /// <summary>Inhaber und Manager: nur sie stornieren einen Anzahlungsbeleg (ADR 0073, Ä51). Die Shell setzt es aus der Rolle; der Server prüft es ebenso.</summary>
    public bool OwnerLevel
    {
        get => _ownerLevel;
        set
        {
            if (SetProperty(ref _ownerLevel, value))
            {
                NotifyOutputChanged();
            }
        }
    }

    private bool _ownerLevel;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedReceipt), nameof(VoidDisabledHint), nameof(VoidBlockedByRole), nameof(HasShownReceipt))]
    public partial ReceiptListItem? SelectedReceiptItem { get; set; }

    /// <summary>Der gewählte Beleg der Liste; sein PDF ist ein Nachdruck und trägt „Kopie“. Ein gewählter Ersatzbeleg (ADR 0096) steht an seiner Stelle.</summary>
    public ReceiptViewModel? SelectedReceipt => SelectedReceiptItem is { } item ? ReceiptFor(item.Receipt, copy: true)
        : SelectedSubstitute is { } substitute ? new ReceiptViewModel(substitute.Receipt, Zone, Register?.Country ?? FiscalCountry.AT, OwnerLevel, Translator)
        : null;

    /// <summary>Rechts steht ein Beleg der Liste oder ein Ersatzbeleg.</summary>
    public bool HasShownReceipt => SelectedReceiptItem is not null || SelectedSubstitute is not null;

    /// <summary>Der gewählte Beleg ist ein Anzahlungsbeleg und der Nutzer nicht Inhaber oder Manager: „Stornieren“ bleibt gesperrt, auch mit Grund.</summary>
    public bool VoidBlockedByRole => SelectedReceipt?.VoidBlockedByRole == true;

    /// <summary>Warum „Stornieren“ gesperrt ist: wegen der Rolle bei einem Anzahlungsbeleg; sonst ist der Knopf aktiv und prüft den Grund beim Klick.</summary>
    public string? VoidDisabledHint => VoidBlockedByRole ? T(TextKeys.Keys.Pos.Receipt.DepositVoidBlocked) : null;

    [ObservableProperty]
    public partial string VoidReasonInput { get; set; } = "";

    // ---------- Tagesabschluss ----------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasReport), nameof(IsPracticeReport), nameof(ReportRevenue), nameof(ReportPayments), nameof(ReportTaxes), nameof(ReportAccounts),
        nameof(ReportCash), nameof(ReportTitle), nameof(ReportPeriod), nameof(ExpectedCashText), nameof(DifferenceText), nameof(ShownDifferenceText), nameof(IsClosed))]
    [NotifyCanExecuteChangedFor(nameof(CloseDayCommand))]
    public partial DayClosingDto? Report { get; private set; }

    /// <summary>Der angezeigte Bericht ist ein gespeicherter Tagesabschluss (Z-Bericht), kein Zwischenstand.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReportTitle), nameof(DifferenceText), nameof(IsShownReportClosed), nameof(ShownDifferenceText))]
    [NotifyCanExecuteChangedFor(nameof(CloseDayCommand))]
    public partial bool IsClosed { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DifferenceText))]
    public partial string CountedCash { get; set; } = "";

    [ObservableProperty]
    public partial string ClosingNote { get; set; } = "";

    [ObservableProperty]
    public partial string MovementAmount { get; set; } = "";

    [ObservableProperty]
    public partial string MovementReason { get; set; } = "";

    [ObservableProperty]
    public partial bool MovementIsWithdrawal { get; set; }

    /// <summary>Knopfblock „Drucken · PDF speichern“ (ADR 0092) für den eben gespeicherten Tagesabschluss; null beim Zwischenbericht. Ohne Senden: der Abschluss wird abgeheftet.</summary>
    [ObservableProperty]
    public partial DocumentActionsViewModel? ClosingDocument { get; private set; }

    /// <summary>Das Recht „Berichte mit Beträgen“: ohne es liest der Server den Abschluss nicht, die Knöpfe sind gesperrt. Die Shell setzt es aus den Rechten.</summary>
    public bool MaySeeAmountReports
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                NotifyOutputChanged();
                OnPropertyChanged(nameof(MayPrintVoucherList));
                OnPropertyChanged(nameof(PastClosingsHint));
                OpenPastClosingsCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public bool HasReport => ShownReport is not null;

    public bool IsPracticeReport => ShownReport?.IsPractice == true;

    public string ReportTitle => PastClosings?.Selected is { } past ? T(TextKeys.Keys.Pos.PastClosings.ReportTitle, new { date = LocationFormats.Date(DayLayout.Local(past.Closing.Until, Zone)) })
        : IsClosed ? T(TextKeys.Keys.Pos.View.ReportTitle) : T(TextKeys.Keys.Pos.View.ReportTitle2);

    public string ReportPeriod => ShownReport is { } r
        ? T(TextKeys.Keys.Pos.Daily.Period, new
        {
            from = LocationFormats.DateTime(DayLayout.Local(r.From, Zone)),
            until = LocationFormats.DateTime(DayLayout.Local(r.Until, Zone)),
            receipts = T(TextKeys.Keys.Pos.Daily.Receipts, new { count = r.ReceiptCount }),
            voids = T(TextKeys.Keys.Pos.Daily.Voids, new { count = r.VoidCount }),
        })
        : "";

    public string ReportRevenue => ClosingAmount(ShownReport?.Revenue ?? 0);

    /// <summary>Zahlarten des Berichts; enthaltenes Trinkgeld steht als letzte Zeile, weil es kein Umsatz ist (ADR 0095).</summary>
    public IReadOnlyList<ReceiptRow> ReportPayments => ShownReport is { } r
        ? [.. r.Payments.Select(p => new ReceiptRow(Money.MethodText(p.Method), ClosingAmount(p.Amount))),
            .. r.Tips != 0 ? new[] { new ReceiptRow(T(TextKeys.Keys.Pos.View.ReceiptRowLabel), ClosingAmount(r.Tips)) } : [],
            .. (r.TipsByEmployee ?? []).Select(t => new ReceiptRow($"   {T(TextKeys.Keys.Pos.Daily.TipOf, new { name = t.Name })}", ClosingAmount(t.Amount)))]
        : [];

    public IReadOnlyList<ReceiptRow> ReportTaxes => ShownReport?.Taxes
        .Select(t => new ReceiptRow(T(TextKeys.Keys.Pos.Daily.TaxOfNet, new { percent = LocationFormats.Number(t.Percent, "0.#"), net = ClosingAmount(t.Net) }), ClosingAmount(t.Tax))).ToList() ?? [];

    public IReadOnlyList<ReceiptRow> ReportAccounts => ShownReport?.Accounts
        .Select(a => new ReceiptRow($"{a.Code} {a.Name}{(a.CostCenter is { } cc ? $" · {cc}" : "")}", ClosingAmount(a.Gross))).ToList() ?? [];

    public IReadOnlyList<ReceiptRow> ReportCash => ShownReport is { } r
        ?
        [
            new(T(TextKeys.Keys.Pos.Daily.OpeningCash), ClosingAmount(r.OpeningCash)),
            new(T(TextKeys.Keys.Pos.Daily.CashTaken), ClosingAmount(r.Payments.Where(p => p.Method == PaymentMethod.Cash).Sum(p => p.Amount))),
            new(T(TextKeys.Keys.Pos.Daily.Deposits), ClosingAmount(r.CashDeposits)),
            new(T(TextKeys.Keys.Pos.Daily.Withdrawals), ClosingAmount(-r.CashWithdrawals)),
        ]
        : [];

    public string ExpectedCashText => ClosingAmount(ShownReport?.ExpectedCash ?? 0);

    /// <summary>Vor dem Abschluss: Vorschau aus der Eingabe. Danach die gespeicherte Differenz des Servers.</summary>
    public string DifferenceText
    {
        get
        {
            if (Report is not { } r)
            {
                return "";
            }

            if (IsClosed)
            {
                return StoredDifferenceText(r);
            }

            return Money.ParseInput(CountedCash) is { } counted && CountedCash.Trim().Length > 0
                ? counted == r.ExpectedCash ? T(TextKeys.Keys.Pos.View.DifferenceText2) : T(TextKeys.Keys.Pos.Day.Difference, new { amount = Signed(counted - r.ExpectedCash) })
                : "";
        }
    }

    private string Signed(decimal amount) => amount > 0 ? $"+{ClosingAmount(amount)}" : $"−{ClosingAmount(-amount)}";

    /// <summary>Wechsel auf einen anderen Beleg der Liste bei offener Leiste mit Eingaben: der bisherige bleibt gewählt, bis „Verwerfen“ beantwortet ist.</summary>
    private async Task SwitchReceiptAsync(ReceiptListItem current, ReceiptListItem wanted)
    {
        SelectedReceiptItem = current;
        // Die Liste schreibt ihre Auswahl erst nach diesem Setter zurück und zeigt sonst weiter den angeklickten Beleg; ein Zwischenschritt „keiner“ zwingt sie, den bisherigen wieder zu zeigen.
        Dispatcher.UIThread.Post(() =>
        {
            // Ist die Rückfrage schon beantwortet und der andere Beleg gewählt, gibt es nichts mehr wiederherzustellen.
            if (SelectedReceiptItem != current)
            {
                return;
            }

            _restoringSelection = true;
            SelectedReceiptItem = null;
            SelectedReceiptItem = current;
            _restoringSelection = false;
        });
        if (await ConfirmDiscardInvoiceInputAsync().ConfigureAwait(true))
        {
            CancelInvoice();
            SelectedReceiptItem = wanted;
        }
    }

    [RelayCommand]
    private async Task ShowCheckoutAsync()
    {
        if (await ConfirmDiscardInvoiceInputAsync().ConfigureAwait(true) && await ConfirmDiscardArticleInputAsync().ConfigureAwait(true))
        {
            Mode = PosMode.Checkout;
        }
    }

    [RelayCommand]
    private async Task ShowReceiptsAsync()
    {
        if (!await ConfirmDiscardInvoiceInputAsync().ConfigureAwait(true) || !await ConfirmDiscardArticleInputAsync().ConfigureAwait(true))
        {
            return;
        }

        Mode = PosMode.Receipts;
        ReceiptDaysBack = 0;
        SetReceiptFilter(search: "");
        await LoadReceiptsAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task ShowPreviousReceiptDayAsync()
    {
        if (!await ConfirmLeaveInvoiceAsync().ConfigureAwait(true))
        {
            return;
        }

        ReceiptDaysBack++;
        SetReceiptFilter(search: "");
        await LoadReceiptsAsync().ConfigureAwait(true);
    }

    [RelayCommand(CanExecute = nameof(CanShowNextReceiptDay))]
    private async Task ShowNextReceiptDayAsync()
    {
        if (!await ConfirmLeaveInvoiceAsync().ConfigureAwait(true))
        {
            return;
        }

        ReceiptDaysBack--;
        SetReceiptFilter(search: "");
        await LoadReceiptsAsync().ConfigureAwait(true);
    }

    private bool CanShowNextReceiptDay() => ReceiptDaysBack > 0;

    partial void OnReceiptDaysBackChanged(int value) => SetReceiptFilter(day: ReceiptDay);

    /// <summary>Setzt Datumsfeld und Suchtext, ohne dass deren Änderung eine Anfrage auslöst.</summary>
    private void SetReceiptFilter(DateOnly? day = null, string? search = null)
    {
        _syncingReceiptFilter = true;
        ReceiptDate = day ?? ReceiptDay;
        if (search is not null)
        {
            ReceiptSearch = search;
        }

        _syncingReceiptFilter = false;
    }

    partial void OnReceiptDateChanged(DateOnly? value)
    {
        if (!_syncingReceiptFilter && Mode == PosMode.Receipts && value is { } day)
        {
            _ = JumpToReceiptDayAsync(day);
        }
    }

    private async Task JumpToReceiptDayAsync(DateOnly day)
    {
        var back = Math.Max(0, Today.DayNumber - day.DayNumber);
        if (back == ReceiptDaysBack && AppliedReceiptSearch.Length == 0)
        {
            SetReceiptFilter(day: ReceiptDay);
            return;
        }

        if (!await ConfirmLeaveInvoiceAsync().ConfigureAwait(true))
        {
            SetReceiptFilter(day: ReceiptDay);
            return;
        }

        SetReceiptFilter(search: "");
        ReceiptDaysBack = back;
        await LoadReceiptsAsync().ConfigureAwait(true);
    }

    partial void OnReceiptSearchChanged(string value)
    {
        if (!_syncingReceiptFilter && Mode == PosMode.Receipts)
        {
            _ = SearchReceiptsLaterAsync();
        }
    }

    /// <summary>Wartet nach dem letzten Tastendruck <see cref="ReceiptSearchDelay"/>, dann folgt genau eine Anfrage.</summary>
    private async Task SearchReceiptsLaterAsync()
    {
        var version = ++_receiptSearchVersion;
        await Task.Delay(ReceiptSearchDelay, _time).ConfigureAwait(true);
        // Läuft noch eine Suche, gilt der angewendete Text gleich nicht mehr: dann neu laden, auch wenn er gerade passt.
        if (version != _receiptSearchVersion || (!IsLoadingReceipts && ReceiptSearch.Trim() == AppliedReceiptSearch))
        {
            return;
        }

        if (!await ConfirmLeaveInvoiceAsync().ConfigureAwait(true))
        {
            SetReceiptFilter(search: AppliedReceiptSearch);
            return;
        }

        await LoadReceiptsAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private Task RetryReceiptsAsync() => LoadReceiptsAsync();

    [RelayCommand]
    private async Task ShowClosingAsync()
    {
        if (!await ConfirmDiscardInvoiceInputAsync().ConfigureAwait(true) || !await ConfirmDiscardArticleInputAsync().ConfigureAwait(true))
        {
            return;
        }

        Mode = PosMode.Closing;
        PastClosings = null;
        IsClosed = false;
        ClosingDocument = null;
        Error = null;
        await LoadReportAsync().ConfigureAwait(true);
    }

    /// <summary>Zählt die Wechsel der Kassa; ein Vergleich der Id übersähe einen Wechsel hin und zurück.</summary>
    private int _registerVersion;

    /// <summary>Die Kassa hat gewechselt und die Eingaben zur Lade sind geleert; die Ansicht leert damit auch Fehler, die nur ihre Felder kennen.</summary>
    public event EventHandler? DrawerInputsCleared;

    private void OnRegisterChangedForModes()
    {
        _registerVersion++;
        if (Register is { } shown)
        {
            ArticleForm?.UseCountry(shown.Country);
        }

        SelectedReceiptItem = null;
        SelectedSubstitute = null;
        Receipts.Clear();
        ShowReceiptCount(null);
        Report = null;
        IsClosed = false;
        ClosingDocument = null;
        // Gezählt, eingelegt und entnommen wird in der Lade der vorigen Kassa; die Notiz begründet deren Differenz.
        CountedCash = ClosingNote = MovementAmount = MovementReason = "";
        CountedCashError = MovementAmountError = MovementReasonError = null;
        ShowOpenCards([]);
        DrawerInputsCleared?.Invoke(this, EventArgs.Empty);
        PastClosings = null;
        if (Mode == PosMode.Receipts)
        {
            _ = LoadReceiptsAsync();
        }
        else if (Mode == PosMode.Closing)
        {
            Error = null;
            _ = LoadReportAsync();
        }
    }

    /// <summary>Belege des gewählten Tages (Vorgabe heute) dieser Kasse, neueste zuerst.</summary>
    public async Task LoadReceiptsAsync(Guid? select = null)
    {
        if (Register is not { } register)
        {
            return;
        }

        var version = ++_receiptsVersion;
        var term = ReceiptSearch.Trim();
        var query = term.Length > 0 ? $"q={Uri.EscapeDataString(term)}" : $"date={WireFormat.Date(ReceiptDay)}";
        IsLoadingReceipts = true;
        ReceiptsError = null;
        var counting = term.Length > 0 ? _api.GetAsync<ReceiptCountDto>($"api/pos/registers/{register.Id}/receipts/count?{query}") : null;
        var result = await _api.GetAsync<List<ReceiptDto>>($"api/pos/registers/{register.Id}/receipts?{query}").ConfigureAwait(true);
        if (version != _receiptsVersion)
        {
            return;
        }

        IsLoadingReceipts = false;
        if (register.Id != Register?.Id)
        {
            return;
        }

        if (result.Value is null)
        {
            ReceiptsError = result.Error ?? T(TextKeys.Keys.Pos.Receipts.LoadFailed);
            SelectedReceiptItem = null;
            Receipts.Clear();
            ShowReceiptCount(null);
            return;
        }

        AppliedReceiptSearch = term;
        Receipts.Clear();
        var numbers = result.Value.ToDictionary(r => r.Id, r => r.Number);
        foreach (var r in result.Value)
        {
            // Welcher Beleg dazugehört, steht nur im Tooltip und nur, wenn der andere Beleg am selben Tag liegt.
            var relation = r.Kind == ReceiptKind.Void && r.VoidsReceiptId is { } voided && numbers.TryGetValue(voided, out var voidedNumber) ? T(TextKeys.Keys.Pos.Daily.VoidsReceipt, new { number = voidedNumber })
                : r.VoidedByReceiptId is { } voiding && numbers.TryGetValue(voiding, out var voidingNumber) ? T(TextKeys.Keys.Pos.Daily.VoidedBy, new { number = voidingNumber })
                : null;
            var issued = DayLayout.Local(r.IssuedAt, Zone);
            var payments = r.Kind is ReceiptKind.Sale or ReceiptKind.Void ? string.Join(", ", r.Payments.Select(p => Money.MethodText(p.Method, Translator)).Distinct()) : ReceiptViewModel.KindText(r.Kind, Translator);
            // Die Suche geht über alle Tage: Dort nennt die zweite Zeile den Tag, in der Liste eines Tages steht er schon im Titel.
            Receipts.Add(new ReceiptListItem(T(TextKeys.Keys.Pos.Receipts.Number, new { number = r.Number }), $"{issued:HH:mm}", Format(r.Total),
                term.Length == 0 ? payments : payments.Length == 0 ? DisplayFormats.Current.Date(issued) : $"{DisplayFormats.Current.Date(issued)} · {payments}", r.Kind == ReceiptKind.Void, r.VoidedByReceiptId is not null, r, relation)
            { Texts = Translator });
        }

        OnPropertyChanged(nameof(ReceiptsLimitHint));
        SelectedReceiptItem = Receipts.FirstOrDefault(i => i.Receipt.Id == select) ?? Receipts.FirstOrDefault();
        if (counting is null)
        {
            ShowReceiptCount((Receipts.Count, null));
            return;
        }

        _ = ShowSearchCountAsync(counting, version, register.Id);
    }

    /// <summary>Zahl zur Suche. Niemand wartet darauf, auch nicht der Druck nach einem Storno; bis sie da ist, bleibt die Zeile leer und gleich hoch.</summary>
    private async Task ShowSearchCountAsync(Task<ApiResult<ReceiptCountDto>> counting, int version, Guid registerId)
    {
        if (!counting.IsCompleted)
        {
            ShowReceiptCount(null);
        }

        var count = (await counting.ConfigureAwait(true)).Value;
        if (version == _receiptsVersion && registerId == Register?.Id)
        {
            ShowReceiptCount(count is null ? (Receipts.Count, null) : (count.Matching, count.All));
        }
    }

    private bool CanVoid() => SelectedReceipt is { CanVoid: true, VoidBlockedByRole: false };

    /// <summary>Der Grund braucht mindestens 3 Zeichen; sonst steht der Fehler am Feld und es bekommt den Fokus.</summary>
    private bool ValidateVoidReason()
    {
        VoidReasonError = VoidReasonInput.Trim().Length >= 3 ? null : T(TextKeys.Keys.Pos.View.VoidReasonError);
        if (VoidReasonError is not null)
        {
            FocusTarget = VoidReasonField;
        }

        return VoidReasonError is null;
    }

    /// <summary>„Stornieren“ fragt nach (Rückfragedialog, Design-Brief 5.27); die Begründung steht schon im Feld darüber.</summary>
    [RelayCommand(CanExecute = nameof(CanVoid))]
    private async Task AskVoidReceiptAsync()
    {
        if (SelectedReceiptItem is not { } item || !ValidateVoidReason())
        {
            return;
        }

        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Pos.View.Text),
            T(TextKeys.Keys.Pos.View.Text2, new { number = item.Receipt.Number }), T(TextKeys.Keys.Common.Action.CancelBooking))).ConfigureAwait(true);
        if (answer.IsConfirmed)
        {
            await VoidReceiptAsync().ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Storno mit Begründung: es entsteht ein Stornobeleg. Ohne Kassenaufsicht nur eigene Belege der letzten 15 Minuten;
    /// das prüft der Server und nennt den Grund.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanVoid))]
    private async Task VoidReceiptAsync()
    {
        if (SelectedReceiptItem is not { } item || !ValidateVoidReason())
        {
            return;
        }

        Error = null;
        var result = await _api.PostAsync<ReceiptDto>($"api/pos/receipts/{item.Receipt.Id}/void", new VoidRequest(VoidReasonInput.Trim())).ConfigureAwait(true);
        if (result.Value is null)
        {
            Error = result.Error;
            return;
        }

        VoidReasonInput = "";
        // „Kassieren“ zeigt den eben bezahlten Beleg noch als „Bezahlt“; nach dessen Storno stimmt das nicht mehr.
        if (Receipt?.Receipt.Id == item.Receipt.Id)
        {
            HideVoidedReceipt();
        }

        await LoadReceiptsAsync(result.Value.Id).ConfigureAwait(true);
        // Das Storno öffnet die Rechnung wieder (P4): „Heute abzurechnen“ und die geparkten Rechnungen gleich mitladen.
        await LoadDayAsync().ConfigureAwait(true);
        if (_settings.Load().PrintAutomatically)
        {
            await PrintAsync(result.Value.Id).ConfigureAwait(true);
        }
    }

    public async Task LoadReportAsync()
    {
        if (Register is not { } register)
        {
            return;
        }

        var result = await _api.GetAsync<DayClosingDto>($"api/pos/registers/{register.Id}/day-report").ConfigureAwait(true);
        // Der gespeicherte Abschluss bleibt stehen, auch wenn danach gebucht wird; der Reiter lädt den neuen Zwischenbericht.
        if (register.Id != Register?.Id || IsClosed)
        {
            return;
        }

        // Nur den eigenen Fehler melden: Wer lädt, leert vorher. Sonst verschwände die Meldung einer Buchung, die inzwischen gescheitert ist.
        if (result.Value is null)
        {
            Error = result.Error;
        }

        Report = result.Value;
        await LoadOpenCardsAsync().ConfigureAwait(true);
    }

    /// <summary>Wechselgeld einlegen oder Bargeld entnehmen (kein Umsatz). Entnehmen nur mit Kassenaufsicht.</summary>
    [RelayCommand]
    private async Task AddMovementAsync()
    {
        if (Register is not { } register)
        {
            return;
        }

        MovementAmountError = (Money.ParseInput(MovementAmount) ?? 0) > 0 ? null : T(TextKeys.Keys.Pos.View.MovementAmountError);
        MovementReasonError = MovementReason.Trim().Length > 0 ? null : T(TextKeys.Keys.Pos.View.MovementReasonError);
        if (MovementAmountError is not null || MovementReasonError is not null)
        {
            FocusTarget = MovementAmountError is not null ? MovementAmountField : MovementReasonField;
            return;
        }

        Error = null;
        var version = _registerVersion;
        var kind = MovementIsWithdrawal ? CashMovementKind.Withdrawal : CashMovementKind.Deposit;
        var result = await _api.PostAsync<CashMovementDto>($"api/pos/registers/{register.Id}/cash-movements",
            new CashMovementInput(kind, Money.ParseInput(MovementAmount)!.Value, MovementReason.Trim())).ConfigureAwait(true);
        var switched = version != _registerVersion;
        if (result.Value is null)
        {
            Error = switched ? T(TextKeys.Keys.Pos.View.MovementErrorElsewhere, new { code = register.Code, error = result.Error }) : result.Error;
            return;
        }

        if (!switched)
        {
            MovementAmount = MovementReason = "";
        }

        await LoadReportAsync().ConfigureAwait(true);
    }

    private bool CanCloseDay() => !IsClosed && Report is not null;

    /// <summary>
    /// Z-Bericht mit gezähltem Bestand; der Server speichert ihn unveränderlich. Vorher lädt die App den Bericht neu (der Server rechnet beim Abschluss neu,
    /// ein Beleg seit dem Öffnen des Reiters ändert die Differenz) und fragt mit der frischen Differenz nach (Design-Brief 5.27).
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanCloseDay))]
    private async Task CloseDayAsync()
    {
        if (Register is not { } register)
        {
            return;
        }

        CountedCashError = CountedCash.Trim().Length > 0 && Money.ParseInput(CountedCash) is not null ? null : T(TextKeys.Keys.Pos.View.CountedCashError, new { example = Money.Input(120.5m) });
        if (CountedCashError is not null)
        {
            FocusTarget = CountedCashField;
            return;
        }

        // Ab hier gilt, was eingetragen war: ein Wechsel der Kassa leert die Felder, und ein leeres Feld hieße 0 €.
        var counted = Money.ParseInput(CountedCash)!.Value;
        var note = ClosingNote.Trim();
        var version = _registerVersion;
        Error = null;
        await LoadReportAsync().ConfigureAwait(true);
        if (Error is not null || Report is not { } fresh || version != _registerVersion)
        {
            return;
        }

        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Pos.View.Text3), ClosingConsequence(fresh, counted), T(TextKeys.Keys.Pos.View.Text4))).ConfigureAwait(true);
        if (!answer.IsConfirmed)
        {
            return;
        }

        var result = await _api.PostAsync<DayClosingDto>($"api/pos/registers/{register.Id}/day-closings",
            new DayClosingInput(counted, note.Length == 0 ? null : note)).ConfigureAwait(true);
        if (result.Value is null)
        {
            Error = result.Error;
            return;
        }

        if (Register?.Id != register.Id)
        {
            return;
        }

        Report = result.Value;
        IsClosed = true;
        ClosingDocument = ClosingDocumentFor(result.Value);
        CountedCash = ClosingNote = "";
        CloseDayCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Pfad des PDFs des gespeicherten Abschlusses; Speichern und Drucken, kein Versand.</summary>
    internal static DocumentSource ClosingDocumentSource(DayClosingDto closing, bool mayReadAmounts, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        return new(texts.Translate(closing.IsPractice ? TextKeys.Keys.Pos.Daily.ClosingTitlePractice : TextKeys.Keys.Pos.Daily.ClosingTitle), $"api/pos/registers/{closing.RegisterId}/day-closings/{closing.Id}/pdf",
            IsAllowed: mayReadAmounts, DisabledHint: texts.Translate(TextKeys.Keys.Pos.Daily.NeedsAmountRight));
    }

    private string ClosingConsequence(DayClosingDto fresh, decimal counted)
    {
        var difference = counted - fresh.ExpectedCash;
        var state = difference == 0 ? T(TextKeys.Keys.Pos.Daily.CashMatches) : T(TextKeys.Keys.Pos.Daily.CashDiffers, new { difference = Signed(difference) });
        return T(TextKeys.Keys.Pos.View.ClosingConsequence, new { state });
    }

    private bool _restoringSelection;

    partial void OnSelectedReceiptItemChanged(ReceiptListItem? value)
    {
        if (_restoringSelection)
        {
            return;
        }

        if (value is not null && HasUnsavedInvoiceInput && InvoiceTarget is { } target && target.Receipt.Id != value.Receipt.Id
            && Receipts.FirstOrDefault(i => i.Receipt.Id == target.Receipt.Id) is { } current)
        {
            // Getippte Eingaben: den bisherigen Beleg wieder wählen und erst nach „Verwerfen“ wechseln.
            _ = SwitchReceiptAsync(current, value);
            return;
        }

        ClearPrintTextUnless(value?.Receipt.Id);
        CancelInvoiceUnless(value?.Receipt.Id);
        VoidReasonInput = "";
        VoidReasonError = null;
        VoidReceiptCommand.NotifyCanExecuteChanged();
        AskVoidReceiptCommand.NotifyCanExecuteChanged();
        OnlineRefund = null;
        IsPollingOnlineRefund = false;
        if (value is not null)
        {
            SelectedSubstitute = null;
            _ = LoadOnlineRefundAsync(value.Receipt);
        }
    }

    partial void OnReportChanged(DayClosingDto? value) => CloseDayCommand.NotifyCanExecuteChanged();
}
