using System.Collections.ObjectModel;
using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels.Pos;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Zeile der Liste „Heute abzurechnen“: Termin oder Eintritt in einen Bereich. Genau eines von <c>Appointment</c> und <c>Visit</c> ist gesetzt.
/// <c>IsDone</c> heißt „wartet auf Abrechnung“ (fertig, vom Server eingeteilt); <c>Details</c> nennt Person und Raum, <c>FinishedText</c> „fertig seit 10:55“.
/// <c>GroupTitle</c> steht über der ersten Zeile einer Gruppe.
/// </summary>
public sealed record UnbilledItem(string Time, string Customer, string Treatment, string Price, bool IsDone, AppointmentDto? Appointment = null, AreaVisitDto? Visit = null,
    string? Details = null, string? FinishedText = null, string? GroupTitle = null)
{
    public bool IsVisit => Visit is not null;

    public bool HasGroupTitle => GroupTitle is not null;

    public bool HasDetails => !string.IsNullOrEmpty(Details);

    public bool HasFinishedText => FinishedText is not null;

    /// <summary>Noch gebucht, nicht eingecheckt: Die Zeile sagt es, und ein Klick fragt „Einchecken und kassieren?“ (L1).</summary>
    public bool NeedsCheckIn => Appointment is { Status: AppointmentStatus.Booked };

    /// <summary>Übersetzer der Kassa für die berechneten Texte der Zeile; ohne ihn gilt <see cref="Translations.German"/>.</summary>
    public ITranslator? Translator { get; init; }

    private string? StatusText => NeedsCheckIn ? (Translator ?? Translations.German).Translate(TextKeys.Keys.Pos.Cash.NotCheckedIn) : null;

    /// <summary>Zweite Zeile: Behandlung, Person und Raum („Hot-Stone-Massage · Lena · Lotus“), bei gebuchten Terminen mit „noch nicht eingecheckt“.</summary>
    public string SecondLine => string.Join(" · ", new[] { Treatment, Details, StatusText }.Where(t => !string.IsNullOrEmpty(t)));

    /// <summary>Name für den Screenreader wie angezeigt: „10:30 Brigitte Müller, Hot-Stone-Massage, € 95,00, Lena · Lotus, fertig seit 10:55“.</summary>
    public string AccessibleName => AccessibleNames.Join($"{Time} {Customer}", Treatment, Price, Details, StatusText, FinishedText);

    /// <summary>Passt zur Suche: Gast, Behandlung, Person oder Raum enthalten den Text (Groß- und Kleinschreibung egal).</summary>
    public bool Matches(string search) =>
        new[] { Customer, Treatment, Details }.Any(t => t?.Contains(search, StringComparison.CurrentCultureIgnoreCase) == true);
}

/// <summary>Position der offenen Rechnung. <c>Tax</c> nennt Steuersatz und, falls gegeben, den Rabatt.</summary>
public sealed record BillLineItem(string Description, string Quantity, string Amount, string Tax, BillLineDto Line)
{
    /// <summary>Größte Menge einer Zeile, wie am Server.</summary>
    public const int MaxQuantity = 999;

    /// <summary>Die Zeile, die zuletzt hinzukam oder deren Menge sich geändert hat (genau eine); die Ansicht hebt sie hervor.</summary>
    public bool IsLastChanged { get; init; }

    /// <summary>Menge ändern geht bei Artikeln ohne Bezahlung und ohne Rabatt von Hand; sonst sagt <see cref="QuantityTip"/> warum nicht.</summary>
    public bool CanIncrease => Line is { Kind: BillLineKind.Article, QuantityLocked: false } && Line.Quantity < MaxQuantity;

    public bool CanDecrease => Line is { Kind: BillLineKind.Article, QuantityLocked: false } && Line.Quantity > 1;

    /// <summary>Warum die Menge gesperrt ist (vom Server); sonst leer.</summary>
    public string? QuantityTip => Line.QuantityLockedReason;

    /// <summary>Hinweis am gesperrten „−“ bei Menge 1: wie die Zeile stattdessen von der Rechnung kommt (vom Server gesperrt: dessen Grund).</summary>
    public string? DecreaseTip => Line.QuantityLockedReason ?? (Line is { Kind: BillLineKind.Article, Quantity: <= 1 } ? RemoveHint : null);

    /// <summary>Text für <see cref="DecreaseTip"/> bei Menge 1; die Kassa setzt ihn aus dem Katalog.</summary>
    public string? RemoveHint { get; init; }

    /// <summary>Nur Artikelzeilen haben „−“ und „+“; bei anderen Zeilenarten bleibt die Zeile wie sie war.</summary>
    public bool IsArticleLine => Line.Kind == BillLineKind.Article;

    /// <summary>Rabatt gibt es auf Termine, Artikel und freie Positionen; Gutscheine werden zum vollen Wert verkauft.</summary>
    public bool CanDiscount => Line.Kind != BillLineKind.Voucher && Line.PaidAmount == 0;
}

/// <summary>Zahlungsart mit Eingabefeld; nur die an dieser Kasse erlaubten erscheinen.</summary>
public sealed partial class PaymentEntry(PaymentMethod method, Action changed, ITranslator? translator = null) : ObservableObject
{
    private string T(string key, object? values = null) => (translator ?? Translations.German).Translate(key, values);

    public PaymentMethod Method { get; } = method;

    public string Title => Method == PaymentMethod.Cash ? T(TextKeys.Keys.Pos.Terminal.CashGiven) : Money.MethodText(Method, translator);

    public bool IsVoucher => Method == PaymentMethod.Voucher;

    /// <summary>Der Code ist Pflicht, sobald ein Betrag über 0 eingetragen ist; bei leerem Betrag oder 0,00 trägt das Feld keinen Stern.</summary>
    public bool IsVoucherCodeRequired => IsVoucher && (Money.ParseInput(Amount) ?? 0) > 0;

    /// <summary>„Über Treatwell bezahlt“ erscheint nur bei Rechnungen mit vorab bezahlten Treatwell-Terminen; alle anderen Zahlungsarten immer.</summary>
    [ObservableProperty]
    public partial bool IsOffered { get; set; } = method != PaymentMethod.Treatwell;

    [ObservableProperty]
    public partial string Amount { get; set; } = "";

    [ObservableProperty]
    public partial string VoucherCode { get; set; } = "";

    /// <summary>Restwert und Gültigkeit des abgefragten Gutscheins; ein geänderter Code räumt sie weg.</summary>
    [ObservableProperty]
    public partial string? VoucherHelp { get; set; }

    /// <summary>Zu einem Termin der Rechnung wurde beim Online-Buchen ein Gutschein angegeben, der noch einlösbar ist.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowAnnouncedVoucher))]
    public partial bool HasAnnouncedVoucher { get; set; }

    public bool ShowAnnouncedVoucher => IsVoucher && HasAnnouncedVoucher && VoucherCode.Length == 0;

    /// <summary>Käufer und Empfänger des aus der Suche übernommenen Gutscheins; gilt nur, solange derselbe Code im Feld steht.</summary>
    public (string Code, string People)? PickedPeople { get; set; }

    /// <summary>Unbekannter oder nicht mehr gültiger Gutschein, als Fehler am Feld.</summary>
    [ObservableProperty]
    public partial string? VoucherError { get; set; }

    public bool IsInstantTransfer => Method == PaymentMethod.InstantTransfer;

    /// <summary>Zahlungsdaten der Sofortüberweisung, wie der Server sie liefert (Ä290); ein neuer Beleg räumt sie weg.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTransfer), nameof(TransferLines), nameof(TransferPayload))]
    public partial InstantTransferQr? Transfer { get; set; }

    public bool HasTransfer => Transfer is not null;

    /// <summary>QR-Code mit dem Zahlungstext des Servers (Ä297); weg, sobald die Zahlungsdaten wegfallen.</summary>
    [ObservableProperty]
    public partial Avalonia.Media.Imaging.Bitmap? TransferQr { get; private set; }

    partial void OnTransferChanged(InstantTransferQr? value)
    {
        TransferQr?.Dispose();
        TransferQr = value is null ? null : QrCodeImage.Create(value.Payload);
    }

    /// <summary>Der Zahlungstext (EPC) für das Bankprogramm, zum Kopieren.</summary>
    public string TransferPayload => Transfer?.Payload ?? "";

    public IReadOnlyList<string> TransferLines => Transfer is { } transfer
        ? [T(TextKeys.Keys.Pos.Terminal.Payee, new { name = transfer.PayeeName }), $"IBAN: {transfer.Iban}", T(TextKeys.Keys.Pos.Terminal.Amount, new { amount = Money.Format(transfer.Amount, "EUR") })]
        : [];

    public bool IsCard => Method == PaymentMethod.Card;

    /// <summary>An dieser Kasse ist ein Terminal angebunden; sonst wird die Karte am eigenständigen Gerät kassiert und nur erfasst.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowTerminalButton))]
    public partial bool HasTerminal { get; set; }

    /// <summary>Laufende oder genehmigte Zahlung am angebundenen Terminal.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLocked), nameof(IsWaiting), nameof(IsApproved), nameof(TerminalText), nameof(ShowTerminalButton),
        nameof(CanCancelTerminal), nameof(CancelTerminalText), nameof(TerminalSeverity), nameof(TerminalActionText), nameof(LockedHint))]
    public partial CardPaymentDto? CardPayment { get; set; }

    /// <summary>Tooltip am gesperrten Betragsfeld: warum es sich nicht ändern lässt und was dann geht; null, solange das Feld frei ist.</summary>
    public string? LockedHint => CardPayment?.Status switch
    {
        CardPaymentStatus.Approved => T(TextKeys.Keys.Pos.Terminal.LockedApproved),
        CardPaymentStatus.Pending or CardPaymentStatus.PaymentSent or CardPaymentStatus.ReversalPending or CardPaymentStatus.ReversalSent
            => T(TextKeys.Keys.Pos.Terminal.LockedPending),
        _ => null,
    };

    public bool IsWaiting => CardPayment?.Status is CardPaymentStatus.Pending or CardPaymentStatus.PaymentSent
        or CardPaymentStatus.ReversalPending or CardPaymentStatus.ReversalSent;

    public bool IsApproved => CardPayment?.Status == CardPaymentStatus.Approved;

    /// <summary>Betrag nicht mehr änderbar, solange am Terminal etwas läuft oder genehmigt ist.</summary>
    public bool IsLocked => IsWaiting || IsApproved;

    public bool ShowTerminalButton => HasTerminal && IsCard && !IsLocked;

    public bool CanCancelTerminal => CardPayment?.Status is CardPaymentStatus.Pending or CardPaymentStatus.PaymentSent or CardPaymentStatus.Approved;

    /// <summary>Wartend: abbrechen. Genehmigt, aber noch nicht kassiert: am Terminal stornieren.</summary>
    public string CancelTerminalText => IsApproved ? T(TextKeys.Keys.Pos.Terminal.CancelPayment) : T(TextKeys.Keys.Pos.Terminal.Abort);

    /// <summary>Ergebnis am Terminal mit Symbol: genehmigt oder gutgeschrieben als Erfolg, abgelehnt oder fehlgeschlagen als Fehler, sonst neutral.</summary>
    public InfoBarSeverity TerminalSeverity => CardPayment?.Status switch
    {
        CardPaymentStatus.Approved or CardPaymentStatus.Refunded => InfoBarSeverity.Success,
        CardPaymentStatus.Declined or CardPaymentStatus.RefundFailed => InfoBarSeverity.Error,
        _ => InfoBarSeverity.Info,
    };

    /// <summary>Aktion der Meldung: „Abbrechen“ oder „Stornieren“, solange das geht.</summary>
    public string? TerminalActionText => CanCancelTerminal ? CancelTerminalText : null;

    public string TerminalText => CardPayment switch
    {
        null => "",
        { Status: CardPaymentStatus.Pending or CardPaymentStatus.PaymentSent } => T(TextKeys.Keys.Pos.Terminal.PresentCard),
        // Geschützte Leerzeichen: der Umbruch fällt nie vor den Punkt und nie in die Kartennummer.
        { Status: CardPaymentStatus.Approved } c => T(TextKeys.Keys.Pos.Terminal.Approved) + (c.CardBrand is { } brand ? $"\u00A0· {brand}" : "") + (c.MaskedPan is { } pan ? $"\u00A0{pan}" : ""),
        { Status: CardPaymentStatus.Declined } c => c.Message is { } m ? T(TextKeys.Keys.Pos.Terminal.DeclinedBecause, new { message = m }) : T(TextKeys.Keys.Pos.Terminal.Declined),
        { Status: CardPaymentStatus.Cancelled } => T(TextKeys.Keys.Pos.Terminal.Aborted),
        { Status: CardPaymentStatus.ReversalPending or CardPaymentStatus.ReversalSent } => T(TextKeys.Keys.Pos.Terminal.ReversalPending),
        { Status: CardPaymentStatus.RefundPending or CardPaymentStatus.RefundSent } => T(TextKeys.Keys.Pos.Terminal.RefundPending),
        { Status: CardPaymentStatus.Refunded } => T(TextKeys.Keys.Pos.Terminal.Refunded),
        { Status: CardPaymentStatus.RefundFailed } c => c.Message ?? T(TextKeys.Keys.Pos.Terminal.RefundFailed),
        _ => T(TextKeys.Keys.Pos.Terminal.Reversed),
    };

    partial void OnAmountChanged(string value)
    {
        // Ein geänderter Betrag passt nicht mehr zu den Zahlungsdaten des Servers; sie räumt die Zeile weg. Ein leeres Feld gilt als geändert, auch bei 0,00.
        if (Transfer is { } transfer && (string.IsNullOrWhiteSpace(value) || Money.ParseInput(value) != transfer.Amount))
        {
            Transfer = null;
        }

        OnPropertyChanged(nameof(IsVoucherCodeRequired));
        changed();
    }

    partial void OnVoucherCodeChanged(string value)
    {
        OnPropertyChanged(nameof(ShowAnnouncedVoucher));
        VoucherHelp = VoucherError = null;
        changed();
    }
}

/// <summary>
/// Kassa in der Rezeptions-App: heutige Termine und Artikel auf eine Rechnung setzen, mit einer oder mehreren Zahlungsarten bezahlen
/// (z. B. Gutschein und Rest bar) und den signierten Beleg anzeigen. Steuern, Signatur und Beleg rechnet ausschließlich der Server;
/// die App zeigt nur an, was er zurückgibt. Dazu Belege (drucken, stornieren), Einlage/Entnahme und Tagesabschluss;
/// der DEP-Export bleibt im Web.
/// </summary>
public partial class PosViewModel : LocalizedViewModel, IFocusTarget, ITakesNewLocation
{
    private readonly IWorkstationApi _api;
    private readonly TimeProvider _time;
    private readonly ISettingsStore _settings;
    private readonly Func<string, IReceiptPrinter> _printer;
    private readonly TimeSpan _cardPoll;
    private List<LocationDto> _locations = [];
    private Task? _loadingApprovers;

    /// <summary>Wartende und spätere Zeilen des Tages vor der Suche; <see cref="Unbilled"/> zeigt davon, was zur Suche passt.</summary>
    private List<UnbilledItem> _dayRows = [];

    /// <summary>Die Tagesliste dieser Kassa ist geladen; vorher und nach einem Ladefehler heißt eine leere Liste nicht „alles abgerechnet“.</summary>
    private bool _dayLoaded;

    public PosViewModel(IWorkstationApi api, TimeProvider time, ISettingsStore? settings = null, Func<string, IReceiptPrinter>? printer = null,
        TimeSpan? cardPoll = null, ToastState? toast = null, ITranslator? translator = null, OpenPayments? openPayments = null)
        : base(translator, nameof(DoneTitle), nameof(SubstituteMessage), nameof(DiscountPreview), nameof(ReportPayments), nameof(ReceiptsTitle), nameof(ReceiptsEmptyText), nameof(ReceiptsCountText), nameof(ReportTitle), nameof(MovementTitle), nameof(OnlineRefundProblem), nameof(SalesColumnTip), nameof(DayListToggleText), nameof(DayRowParked), nameof(DayRowHits), nameof(DayRowName), nameof(VatCheckText),
            nameof(RememberRecipientText), nameof(PaidChangeText),
            nameof(DiscountLimitHint), nameof(DiscountTitle), nameof(PlatformPrepaidText), nameof(CashDiscountText), nameof(ReportPeriod), nameof(ReportTaxes), nameof(ReportCash),
            nameof(OnlineRefundTitle), nameof(OnlineRefundText), nameof(SubstitutesTitle), nameof(VoidDisabledHint), nameof(ShownDifferenceText), nameof(PastClosingsHint))
    {
        _api = api;
        _time = time;
        _openPayments = openPayments ?? new();
        _openPayments.Desk = this;
        ArticlePanel = new PosArticlePanelViewModel(AddArticleByIdAsync, Format, translator, AddFromSalesSearchAsync);
        Toast = toast ?? new ToastState(time);
        _settings = settings ?? new MemorySettingsStore();
        IsSalesColumnOpen = _settings.Load().PosSalesPanelOpen;
        _printer = printer ?? (address => ReceiptPrinters.Create(address, _settings.Load().PrinterConnection, translator, _settings));
        _cardPoll = cardPoll ?? TimeSpan.FromSeconds(1.5);
        OpenBills.CollectionChanged += (_, _) => RefreshShownOpenBills();
        ShowPayments();
        var ui = SynchronizationContext.Current;
        if (api.Offline is { } offline)
        {
            // Ersatzbelege (ADR 0096): die Liste unter „Belege“ folgt der Warteschlange, auch wenn der Abgleich im Hintergrund läuft.
            offline.Changed += () =>
            {
                if (ui is null || SynchronizationContext.Current == ui)
                {
                    RefreshSubstitutes();
                }
                else
                {
                    ui.Post(_ => RefreshSubstitutes(), null);
                }
            };
            RefreshSubstitutes();
        }

        _connectivityChanged = () =>
        {
            _resumeDue |= api.IsOffline; // Gleich hier: bis die Oberfläche dran ist, kann die Verbindung schon wieder da sein.
            if (ui is null || SynchronizationContext.Current == ui)
            {
                ConnectionChanged();
            }
            else
            {
                ui.Post(_ => ConnectionChanged(), null);
            }
        };
        api.ConnectivityChanged += _connectivityChanged;

        void ConnectionChanged()
        {
            OnPropertyChanged(nameof(ShowWarning));
            OnPropertyChanged(nameof(ShowSubstituteInfo));
            if (!api.IsOffline)
            {
                SettleWhenReachable();
            }
        }
    }

    private readonly Action _connectivityChanged;

    /// <summary>Ende der Sitzung: Diese Kassa prüft und meldet nichts mehr.</summary>
    public void Detach()
    {
        _api.ConnectivityChanged -= _connectivityChanged;
        if (_openPayments.Desk == this)
        {
            _openPayments.Desk = null;
        }
    }

    /// <summary>Die Artikelspalte der Kassa: Suche, Warengruppen und Artikelliste auf dem Katalog des Standorts.</summary>
    public PosArticlePanelViewModel ArticlePanel { get; }

    /// <summary>Ansage für den Screenreader, was sich an der Rechnung geändert hat („Massageöl Lavendel 100 ml, Menge 2“); leer, wenn keine Zeile hinzukam oder sich änderte.</summary>
    [ObservableProperty]
    public partial string? LineAnnouncement { get; private set; }

    /// <summary>Angebundene Kartenterminals am Standort der Kasse.</summary>
    public ObservableCollection<PaymentTerminalDto> Terminals { get; } = [];

    /// <summary>Meldung vom Bondrucker, z. B. „Gedruckt“ oder warum nicht.</summary>
    [ObservableProperty]
    public partial string? PrintText { get; private set; }

    /// <summary>Die eine Bestätigung der App (Toast der Shell), z. B. „Gespeichert: Beleg-K1-142.pdf“.</summary>
    public ToastState Toast { get; }

    private void ShowToast(string text) => Toast.Show(text);

    /// <summary>Artikelspalte „Artikel und Gutscheine“ aufgeklappt; Standard aufgeklappt (T-506), der Zustand gilt je Arbeitsplatz und bleibt über den Neustart.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SalesColumnTip))]
    public partial bool IsSalesColumnOpen { get; set; }

    public string SalesColumnTip => IsSalesColumnOpen ? T(TextKeys.Keys.Pos.View.SalesColumnTip) : T(TextKeys.Keys.Pos.View.SalesColumnTip2);

    partial void OnIsSalesColumnOpenChanged(bool value)
    {
        if (_settings.Load().PosSalesPanelOpen != value)
        {
            _settings.Save(_settings.Load() with { PosSalesPanelOpen = value });
        }
    }

    public bool HasPrinter => !string.IsNullOrWhiteSpace(_settings.Load().PrinterAddress);

    /// <summary>Nach Änderungen unter „Geräte“: Drucker neu anzeigen.</summary>
    public void DevicesChanged() => OnPropertyChanged(nameof(HasPrinter));

    public ObservableCollection<CashRegisterDto> Registers { get; } = [];

    /// <summary>„Wartet auf Abrechnung“ und „Später heute“, gefiltert nach der Suche; die Gruppen teilt der Server ein.</summary>
    public ObservableCollection<UnbilledItem> Unbilled { get; } = [];

    /// <summary>„Erledigt“: heute schon bezahlt, nur zum Ansehen.</summary>
    public ObservableCollection<UnbilledItem> Done { get; } = [];

    public string DoneTitle => T(TextKeys.Keys.Pos.View.DoneTitle, new { number = Done.Count });

    public bool HasDone => Done.Count > 0;

    /// <summary>„Erledigt“ aufgeklappt; zu Beginn zu.</summary>
    [ObservableProperty]
    public partial bool IsDoneOpen { get; set; }

    /// <summary>Mit offener Rechnung oder Beleg steht statt der Liste „Heute abzurechnen“ eine Zeile mit Zähler; hier ist die Liste über der Rechnung aufgeklappt (T-506).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowDayList), nameof(ShowBillZone), nameof(DayListToggleText))]
    public partial bool IsDayListOpen { get; set; }

    /// <summary>Unter dem Suchfeld steht eine Rechnung oder der Beleg nach dem Bezahlen.</summary>
    public bool HasBillZone => HasBill || HasReceipt;

    /// <summary>Die Liste ist zu sehen: immer ohne Rechnung und Beleg, sonst nur aufgeklappt.</summary>
    public bool ShowDayList => !HasBillZone || IsDayListOpen;

    /// <summary>Rechnung oder Beleg sind zu sehen; die aufgeklappte Liste liegt an ihrer Stelle.</summary>
    public bool ShowBillZone => HasBillZone && !IsDayListOpen;

    public string DayListToggleText => IsDayListOpen ? T(TextKeys.Keys.Pos.View.DayListHide) : T(TextKeys.Keys.Pos.View.DayListShow);

    /// <summary>Zähler der Zeile: heute noch abzurechnen ohne „Später heute“, unabhängig von der Suche.</summary>
    public string DayRowCount => _dayRows.Count(r => r.IsDone).ToString(DisplayFormats.Current.ThreadCulture);

    /// <summary>„n geparkt“ aus allen geparkten Rechnungen; nach einem Ladefehler der Hinweis darauf statt einer Zahl, ohne geparkte Rechnung leer.</summary>
    public string DayRowParked => HasOpenBillsError
        ? T(TextKeys.Keys.Pos.View.DayRowParkedError)
        : OpenBills.Count > 0 ? T(TextKeys.Keys.Pos.View.DayRowParked, new { number = OpenBills.Count }) : "";

    /// <summary>Im Suchfeld steht Text: die Zeile zeigt die Treffer statt des Zählers.</summary>
    public bool HasDaySearch => ScanText.Trim().Length > 0;

    /// <summary>Die Zeile zeigt den Zähler: kein Text im Suchfeld und die Tagesliste ist geladen. Nach einem Ladefehler stünde sonst „0“, als wäre nichts abzurechnen.</summary>
    public bool ShowDayRowCount => _dayLoaded && !HasDaySearch;

    /// <summary>
    /// „n Treffer“: Einträge der Liste, die zur Suche passen (Zeilen, Artikel, geparkte Rechnungen); ohne Text im Suchfeld „Nicht geladen“, solange die Tagesliste fehlt, sonst leer.
    /// </summary>
    public string DayRowHits => !HasDaySearch
        ? _dayLoaded ? "" : T(TextKeys.Keys.Pos.View.DayRowNotLoaded)
        : Unbilled.Count + ArticleHits.Count + ShownOpenBills.Count is var hits and > 0
            ? T(TextKeys.Keys.Pos.View.DayRowHits, new { count = hits })
            : T(TextKeys.Keys.Pos.View.DayRowNoHits);

    /// <summary>Name der Zeile für den Screenreader: Zähler oder Treffer, dazu die geparkten Rechnungen.</summary>
    public string DayRowName => AccessibleNames.Join(T(TextKeys.Keys.Pos.View.DayRowName, new { number = ShowDayRowCount ? DayRowCount : DayRowHits }), DayRowParked);

    /// <summary>Artikel, die zur Suche passen (ab zwei Zeichen, nach Rang wie in der Artikelspalte); Klick oder Enter legt einen auf die Rechnung.</summary>
    public ObservableCollection<ArticleDto> ArticleHits { get; } = [];

    private readonly Dictionary<Guid, IReadOnlyList<TextSegment>> _articleHitSegments = [];

    /// <summary>Der Name eines Treffers in Stücken, der passende Teil halbfett; dieselbe Suche und Reihenfolge wie in der Artikelspalte.</summary>
    public IReadOnlyList<TextSegment> HitSegments(ArticleDto article) =>
        _articleHitSegments.TryGetValue(article.Id, out var segments) ? segments : [new TextSegment(article.Name, false)];

    /// <summary>Weder Zeilen noch Artikel noch geparkte Rechnungen passen zur Suche.</summary>
    public bool ShowNoHits => ScanText.Trim().Length > 0 && Unbilled.Count == 0 && ArticleHits.Count == 0 && ShownOpenBills.Count == 0;

    /// <summary>Heute ist nichts mehr abzurechnen (ohne Suche).</summary>
    public bool ShowAllBilled => _dayLoaded && ScanText.Trim().Length == 0 && Unbilled.Count == 0;

    public ObservableCollection<ArticleDto> Articles { get; } = [];

    /// <summary>Behandlungen für Einzweckgutscheine; den Preis am Standort setzt der Server.</summary>
    public ObservableCollection<TreatmentDto> Treatments { get; } = [];

    /// <summary>Wert für einen Wertgutschein (frei wählbar, nicht steuerbar beim Verkauf).</summary>
    [ObservableProperty]
    public partial string VoucherValue { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PackagePriceHint))]
    public partial TreatmentDto? VoucherTreatment { get; set; }

    /// <summary>Position, deren Rabatt gerade eingegeben wird.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDiscounting), nameof(DiscountTitle), nameof(DiscountPreview), nameof(NeedsApproval))]
    public partial BillLineItem? DiscountLine { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DiscountPreview), nameof(NeedsApproval))]
    public partial string DiscountInput { get; set; } = "";

    /// <summary>Wer über der Rabattgrenze per PIN freigeben kann (Inhaber, Standortleitung am Standort der Kasse).</summary>
    public ObservableCollection<QuickSwitchPerson> Approvers { get; } = [];

    [ObservableProperty]
    public partial QuickSwitchPerson? Approver { get; set; }

    [ObservableProperty]
    public partial string ApprovalPin { get; set; } = "";

    /// <summary>Der eingegebene Rabatt liegt über der Grenze und die angemeldete Person darf ihn nicht selbst geben.</summary>
    public bool NeedsApproval => Settings is { MayExceedLimit: false } s && DiscountRequestPercent() is { } p && p > s.DiscountLimitPercent;

    /// <summary>Rabatt in Prozent (Standard) oder als Betrag; der jeweils andere Wert wird gleich ausgerechnet.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DiscountInAmount), nameof(DiscountPreview), nameof(DiscountTitle), nameof(NeedsApproval))]
    public partial bool DiscountInPercent { get; set; } = true;

    public bool DiscountInAmount
    {
        get => !DiscountInPercent;
        set => DiscountInPercent = !value;
    }

    public bool IsDiscounting => DiscountLine is not null;

    /// <summary>Rabattgrenze des Spas (Standard 20 %); darüber gibt nur die Kassenaufsicht Rabatt.</summary>
    [ObservableProperty]
    public partial PosSettingsDto? Settings { get; private set; }

    public string DiscountLimitHint => Settings is { MayExceedLimit: false } s
        ? T(TextKeys.Keys.Pos.Cash.DiscountLimit, new { percent = s.DiscountLimitPercent.ToString("0.##", DisplayFormats.Current.ThreadCulture) })
        : "";

    partial void OnSettingsChanged(PosSettingsDto? value)
    {
        OnPropertyChanged(nameof(DiscountLimitHint));
        OnPropertyChanged(nameof(NeedsApproval));
    }

    private decimal DiscountGross => DiscountLine is { } line ? line.Line.UnitPrice * line.Line.Quantity : 0;

    /// <summary>
    /// Die Regeln des Zahlenfelds für den Rabatt in Prozent (<c>DiscountPercentBox</c>): Feld und Kassa lesen dasselbe, auch ein Prozentzeichen am Ende.
    /// Was das Feld ablehnt, wird nicht gesendet.
    /// </summary>
    internal static readonly NumberRules DiscountPercentRules = new(0, 100, 2, PercentSign: true);

    private decimal? DiscountPercentValue => DiscountInPercent && NumberInputParser.Parse(DiscountInput, DiscountPercentRules) is var read
        && (read.IsEmpty ? 0 : read.Value) is { } p && p < 100
        ? p
        : null;

    /// <summary>Der andere Wert zur Eingabe: bei Prozent der Betrag, beim Betrag der Prozentsatz.</summary>
    public string DiscountPreview
    {
        get
        {
            var gross = DiscountGross;
            if (gross <= 0)
            {
                return "";
            }

            if (DiscountInPercent)
            {
                return DiscountPercentValue is { } p and > 0
                    ? $"= −{Format(Math.Round(gross * p / 100, 2, MidpointRounding.AwayFromZero))}"
                    : "";
            }

            return Money.ParseInput(DiscountInput) is { } amount and > 0 && amount < gross
                ? $"= {Math.Round(amount * 100 / gross, 1, MidpointRounding.AwayFromZero).ToString("0.#", DisplayFormats.Current.ThreadCulture)} %"
                : "";
        }
    }

    /// <summary>Beleg, zu dem gerade ein Rechnungsempfänger erfasst wird (nach dem Bezahlen oder unter „Belege“).</summary>
    [ObservableProperty]
    // Erst die Leiste, dann der Einstiegsknopf: die Leiste merkt sich den Fokus, bevor der Knopf verschwindet.
    [NotifyPropertyChangedFor(nameof(IsRecipientPanelOpen), nameof(IsSidePanelOpen))]
    [NotifyPropertyChangedFor(nameof(IsInvoicing))]
    [NotifyPropertyChangedFor(nameof(InvoiceSubtitle))]
    public partial ReceiptViewModel? InvoiceTarget { get; private set; }

    public bool IsInvoicing => InvoiceTarget is not null;

    /// <summary>Untertitel der Leiste: für welchen Beleg der Empfänger erfasst wird („Beleg Nr. 1842“).</summary>
    public string? InvoiceSubtitle => InvoiceTarget?.Title;

    /// <summary>Fehler des Servers beim Übernehmen; steht in der Leiste über dem Fuß (Brief 5.12), nicht nur auf der Seite.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasInvoiceError))]
    public partial string? InvoiceError { get; private set; }

    public bool HasInvoiceError => InvoiceError is not null;

    private Guid? _invoiceIssuedId;

    /// <summary>Zählt die Erfassungen: ein Aufruf, der nach einem await nicht mehr seine Nummer findet, gehört zu einer beendeten Erfassung, auch wenn dieselbe Belegnummer neu erfasst wird.</summary>
    private int _invoiceSession;

    /// <summary>Stand der Eingaben nach dem Vorbelegen; weicht der aktuelle davon ab, gehen beim Schließen getippte Eingaben verloren.</summary>
    private string _invoiceBaseline = "";

    private readonly SynchronizationContext? _ui = SynchronizationContext.Current;

    private string InvoiceInputSnapshot() => string.Join('\u001f', RecipientName, RecipientAddress, RecipientVatId);

    /// <summary>Die Leiste ist offen und der Nutzer hat gegenüber der Vorbelegung etwas geändert.</summary>
    private bool HasUnsavedInvoiceInput => IsInvoicing && InvoiceInputSnapshot() != _invoiceBaseline;

    private bool IsCurrentInvoice(ReceiptViewModel target, int session) => InvoiceTarget == target && _invoiceSession == session;

    private string? _invoiceIssuedText;

    /// <summary>Seitenleiste „Rechnung mit Empfänger“: offen, solange ein Empfänger erfasst wird; Schließen (Kreuz, Esc) bricht die Erfassung ab.</summary>
    public bool IsRecipientPanelOpen
    {
        get => IsInvoicing;
        set
        {
            if (!value)
            {
                CloseSidePanel(nameof(IsRecipientPanelOpen), HasUnsavedInvoiceInput, CancelInvoiceAsync);
            }
        }
    }

    /// <summary>Kreuz und Esc haben die Leiste schon geschlossen: mit Eingaben öffnet sie wieder, dann wird gefragt (Muster „Tag der Zeiten“, T-408).</summary>
    private void CloseSidePanel(string openProperty, bool hasInput, Func<Task> close)
    {
        if (!hasInput)
        {
            _ = close();
            return;
        }

        if (_ui is null)
        {
            Reopen();
        }
        else
        {
            _ui.Post(_ => Reopen(), null);
        }

        void Reopen()
        {
            OnPropertyChanged(openProperty);
            _ = close();
        }
    }

    [ObservableProperty]
    public partial string RecipientName { get; set; } = "";

    /// <summary>Anschrift des Empfängers in Einzelfeldern; gesendet wird <see cref="RecipientAddress"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RecipientAddress))]
    public partial string RecipientAddressExtra { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RecipientAddress))]
    public partial string RecipientStreet { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RecipientAddress))]
    public partial string RecipientPostalCode { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RecipientAddress))]
    public partial string RecipientCity { get; set; } = "";

    /// <summary>Leer heißt Inland.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RecipientAddress))]
    public partial string RecipientCountry { get; set; } = "";

    /// <summary>Die Felder als Text mit Zeilen: Zusatz, Straße, „PLZ Ort“, Land.</summary>
    public string RecipientAddress => new PostalAddressParts(RecipientAddressExtra, RecipientStreet, RecipientPostalCode, RecipientCity, RecipientCountry).ToText();

    /// <summary>Anschrift aus Freitext in die Felder legen.</summary>
    public void SetRecipientAddress(string? text) => SetRecipientAddress(PostalAddressParts.Parse(text));

    private void SetRecipientAddress(PostalAddressParts parts)
    {
        RecipientAddressExtra = parts.Extra;
        RecipientStreet = parts.Street;
        RecipientPostalCode = parts.PostalCode;
        RecipientCity = parts.City;
        RecipientCountry = parts.Country;
    }

    [ObservableProperty]
    public partial string RecipientVatId { get; set; } = "";

    /// <summary>Letzte UID-Abfrage über VIES; gültig und zur eingegebenen UID passend wird sie als Nachweis an die Rechnung gehängt.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VatCheckText), nameof(VatCheckOk), nameof(VatCheckFailed))]
    public partial VatIdCheckDto? VatCheck { get; private set; }

    public bool VatCheckOk => VatCheck?.Status == VatIdCheckStatus.Valid;

    public bool VatCheckFailed => VatCheck?.Status is VatIdCheckStatus.Invalid or VatIdCheckStatus.Failed;

    public string VatCheckText => VatCheck switch
    {
        null => "",
        { Status: VatIdCheckStatus.Pending } => T(TextKeys.Keys.Pos.View.VatCheckText),
        { Status: VatIdCheckStatus.Valid } c => T(TextKeys.Keys.Pos.Cash.VatIdValid) + (c.Name is { } n ? $": {n}" : "") + (c.ConsultationNumber is { } nr ? $" · {T(TextKeys.Keys.Pos.Cash.VatIdQuery, new { number = nr })}" : ""),
        { Status: VatIdCheckStatus.Invalid } => T(TextKeys.Keys.Pos.View.VatCheckText2),
        _ => VatCheck.Message ?? T(TextKeys.Keys.Pos.View.VatCheckText3),
    };

    /// <summary>Kundin des Belegs, deren gespeicherter Rechnungsempfänger vorbelegt wurde und den die Kassa nach dem Übernehmen nachführt.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRememberRecipient), nameof(RememberRecipientText))]
    public partial CustomerDto? InvoiceCustomer { get; private set; }

    public bool CanRememberRecipient => InvoiceCustomer is not null;

    public string RememberRecipientText => InvoiceCustomer is { } c ? T(TextKeys.Keys.Pos.View.RememberRecipientText, new { inHouseName = c.InHouseName }) : "";

    [ObservableProperty]
    public partial bool RememberRecipient { get; set; }

    public string DiscountTitle => DiscountLine is { } line ? T(TextKeys.Keys.Pos.Cash.DiscountTitle, new { description = line.Description, unit = DiscountInPercent ? "%" : Currency }) : "";

    public ObservableCollection<BillDto> OpenBills { get; } = [];

    /// <summary>Die geparkten Rechnungen, die die Liste zeigt: ohne Suche alle, sonst die, deren Gast den Text enthält („Laufkundschaft“ ohne Gast).</summary>
    public IReadOnlyList<BillDto> ShownOpenBills { get; private set; } = [];

    private void RefreshShownOpenBills()
    {
        var search = ScanText.Trim();
        ShownOpenBills = search.Length == 0
            ? [.. OpenBills]
            : [.. OpenBills.Where(b => (b.CustomerName ?? T(TextKeys.Keys.Pos.View.WalkIn)).Contains(search, StringComparison.CurrentCultureIgnoreCase))];
        OnPropertyChanged(nameof(ShownOpenBills));
        OnPropertyChanged(nameof(ShowNoHits));
        OnPropertyChanged(nameof(DayRowParked));
        OnPropertyChanged(nameof(HasDaySearch));
        OnPropertyChanged(nameof(ShowDayRowCount));
        OnPropertyChanged(nameof(DayRowHits));
        OnPropertyChanged(nameof(DayRowName));
    }

    /// <summary>Die offenen Rechnungen ließen sich nicht laden; ohne diese Angabe sähe das aus wie „keine offenen Rechnungen“.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DayRowParked), nameof(DayRowName))]
    public partial bool HasOpenBillsError { get; private set; }

    public ObservableCollection<BillLineItem> Lines { get; } = [];

    public ObservableCollection<PaymentEntry> Payments { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Currency), nameof(CurrencyUnit), nameof(HasExport), nameof(HasOutput))]
    [NotifyPropertyChangedFor(nameof(IsPracticeRegister))]
    public partial CashRegisterDto? Register { get; set; }

    public bool IsPracticeRegister => Register?.IsPractice == true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBill), nameof(TotalText), nameof(OpenText), nameof(CustomerText), nameof(CashDiscountText), nameof(PlatformPrepaidText))]
    [NotifyPropertyChangedFor(nameof(ShowOpenRemainder), nameof(ShowPayForm), nameof(SubstituteMessage))]
    [NotifyPropertyChangedFor(nameof(CustomerLegalText), nameof(HasBillZone), nameof(ShowDayList), nameof(ShowBillZone))]
    public partial BillDto? Bill { get; private set; }

    /// <summary>Hinweis bei Terminen, die der Gast vorab über Treatwell bezahlt hat: der Betrag ist als Zahlungsart vorgeschlagen und wird nicht noch einmal verlangt.</summary>
    public string PlatformPrepaidText => Bill is { PlatformPrepaid: > 0 } bill
        ? bill.PlatformReference is { } reference
            ? T(TextKeys.Keys.Pos.Cash.PlatformPrepaidBooking, new { amount = Format(Math.Min(bill.PlatformPrepaid, bill.Open)), reference })
            : T(TextKeys.Keys.Pos.Cash.PlatformPrepaid, new { amount = Format(Math.Min(bill.PlatformPrepaid, bill.Open)) })
        : "";

    /// <summary>Hinweis auf den Barzahlungsrabatt des Spas: so viel günstiger, wenn der Gast alles bar bezahlt.</summary>
    public string CashDiscountText => Bill is { CashDiscount: > 0 } bill
        ? T(TextKeys.Keys.Pos.Cash.CashDiscount, new { amount = Format(bill.CashDiscount), percent = bill.CashDiscountPercent.ToString("0.##", DisplayFormats.Current.ThreadCulture) })
        : "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasReceipt), nameof(ShowPayForm), nameof(PaidText), nameof(PaidPayments), nameof(PaidChangeText))]
    [NotifyPropertyChangedFor(nameof(HasBillZone), nameof(ShowDayList), nameof(ShowBillZone))]
    public partial ReceiptViewModel? Receipt { get; private set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowWarning))]
    public partial string? Warning { get; private set; }

    /// <summary>
    /// Die Warnung der Kasse (z. B. Signatur) steht nicht, solange das Offline-Banner der Shell schon die Ursache nennt: höchstens zwei Leisten (meldungen.md M2).
    /// Sie kommt mit der Verbindung zurück.
    /// </summary>
    public bool ShowWarning => Warning is not null && !_api.IsOffline;

    /// <summary>Ein Aufruf läuft, der die Kassa warten lässt (Einchecken vor dem Kassieren): die Ansicht zeigt einen Fortschrittsbalken.</summary>
    [ObservableProperty]
    public partial bool IsWorking { get; private set; }

    private string NeedsConnection => T(TextKeys.Keys.Pos.Cash.NeedsConnection);

    /// <summary>Sagt, dass das Einchecken ohne Verbindung nur vorgemerkt ist (P12); steht, bis die Rechnung weg ist.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CheckInNotice), nameof(SubstituteMessage), nameof(ShowCheckInHint))]
    private partial IReadOnlyList<string> QueuedCheckIns { get; set; } = [];

    public string? CheckInNotice => QueuedCheckIns.Count == 0
        ? null
        : T(TextKeys.Keys.Pos.Offline.CheckInQueued, new { name = string.Join(", ", QueuedCheckIns) });

    /// <summary>
    /// Text der Leiste „Ersatzbeleg“; ein vorgemerktes Einchecken und eine unbekannte Anzahlung stehen davor, statt als weitere Leisten (meldungen.md M2).
    /// </summary>
    public string SubstituteMessage => string.Join(" ", new[] { CheckInNotice, DepositUnknownNotice, T(TextKeys.Keys.Pos.Offline.SubstituteHint) }.Where(t => t is not null));

    [ObservableProperty]
    public partial string CoverText { get; private set; } = "";

    /// <summary>Trinkgeld für das Team als Eingabe (ADR 0095): kommt zum offenen Betrag dazu und ist kein Umsatz.</summary>
    [ObservableProperty]
    public partial string TipText { get; set; } = "";

    partial void OnTipTextChanged(string value) => UpdateCover();

    /// <summary>Unbar ist mehr eingetragen als offen: der Knopf „Überschuss als Trinkgeld“ trägt die Differenz ein.</summary>
    [ObservableProperty]
    public partial bool HasNonCashSurplus { get; private set; }

    private decimal Tip => Money.ParseInput(TipText) ?? 0;

    /// <summary>„100, stimmt so“ mit Karte: was unbar über dem offenen Betrag liegt, wird Trinkgeld.</summary>
    [RelayCommand]
    private void TipFromSurplus()
    {
        if (HasUnreadableAmount())
        {
            return;
        }

        var other = Payments.Where(p => p.Method != PaymentMethod.Cash).Sum(p => Money.ParseInput(p.Amount) ?? 0);
        var surplus = other - (Bill?.Open ?? 0);
        if (surplus > 0)
        {
            TipText = Money.Input(surplus, Currency);
        }
    }

    [ObservableProperty]
    public partial string ChangeText { get; private set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PayCommand))]
    public partial bool CanPay { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PayCommand))]
    public partial bool Busy { get; private set; }

    public bool HasBill => Bill is not null;

    public bool HasReceipt => Receipt is not null;

    /// <summary>
    /// Nach dem Bezahlen gibt es keine Rechnung mehr: die Spalte „Bezahlen“ zeigt dann nur den Stand (<see cref="PaidText"/>) statt der leeren, gesperrten Maske.
    /// Mit der nächsten Rechnung kommt die Maske zurück.
    /// </summary>
    public bool ShowPayForm => !(HasReceipt && !HasBill);

    public string PaidText => Receipt is { } receipt ? T(TextKeys.Keys.Pos.View.Paid, new { title = receipt.Title }) : "";

    /// <summary>Zahlungsarten mit Beträgen im Stand „Bezahlt“: dieselben Zeilen wie auf dem Beleg links, so wie der Server sie liefert.</summary>
    public IReadOnlyList<ReceiptRow> PaidPayments => Receipt?.Payments ?? [];

    /// <summary>„Rückgeld: …“ im Stand „Bezahlt“, nur wenn der Beleg ein Rückgeld über 0 ausweist.</summary>
    public string? PaidChangeText => Receipt?.Change is { } change ? T(TextKeys.Keys.Pos.View.PaidChangeText, new { change }) : null;

    /// <summary>Währung dieser Kasse (CHF in der Schweiz, sonst Euro); alle Beträge der Kassa werden damit angezeigt.</summary>
    public string Currency => Money.CurrencyOf(Register?.Country ?? FiscalCountry.AT);

    /// <summary>Einheit in Feldbeschriftungen („Betrag (€)“, design.md 5.16): das Zeichen für Euro, sonst der Code der Währung („CHF“).</summary>
    public string CurrencyUnit => Currency == Money.Euro ? "€" : Currency;

    private string Format(decimal amount) => Money.Format(amount, Currency);

    /// <summary>Beträge im Tagesabschluss: wie auf dem Beleg nach dem Standort, nicht nach der Region der Anzeige.</summary>
    private string ClosingAmount(decimal amount) => LocationFormats.Money(amount, Currency);

    public string TotalText => Format(Bill?.Total ?? 0);

    public string OpenText => Format(Bill?.Open ?? 0);

    /// <summary>„davon offen“ unter der Summe steht nur bei einer Teilzahlung; sonst wäre es dieselbe Zahl wie die Summe (der Rest steht rechts als „Noch offen“).</summary>
    public bool ShowOpenRemainder => Bill is { } bill && bill.Open != bill.Total;

    /// <summary>Name im Haus, groß; der gültige Name (für Belege) steht klein darunter, wenn er abweicht.</summary>
    public string CustomerText => Bill?.CustomerName ?? T(TextKeys.Keys.Pos.View.WalkIn);

    public string? CustomerLegalText => Bill is { CustomerLegalName: { } legal, CustomerName: var name } && legal != name ? legal : null;

    public string DateText => DayLayout.DateText(Today);

    private DateOnly Today => DateOnly.FromDateTime(DayLayout.Local(_time.GetUtcNow(), Zone));

    private TimeZoneInfo Zone => _locations.FirstOrDefault(l => l.Id == Register?.LocationId) is { } location
        ? TimeZoneInfo.FindSystemTimeZoneById(location.TimeZone)
        : _time.LocalTimeZone;

    private Task? _initialization;

    private string NoRegisterMessage => T(TextKeys.Keys.Pos.Cash.NoRegister);

    /// <summary>Lädt Kassen und Artikel einmal; weitere Aufrufe warten auf dasselbe Laden.</summary>
    public Task InitializeAsync(Guid? locationId = null) => _initialization ??= LoadAsync(locationId);

    public void AddLocation(LocationDto location) => _locations.Add(location);

    private async Task LoadAsync(Guid? locationId)
    {
        var registers = await _api.GetAsync<List<CashRegisterDto>>("api/pos/registers").ConfigureAwait(true);
        var locations = await _api.GetAsync<List<LocationDto>>("api/locations").ConfigureAwait(true);
        var articles = await _api.GetAsync<List<ArticleDto>>("api/pos/articles").ConfigureAwait(true);
        var treatments = await _api.GetAsync<List<TreatmentDto>>("api/treatments").ConfigureAwait(true);
        Settings = (await _api.GetAsync<PosSettingsDto>("api/pos/settings").ConfigureAwait(true)).Value;
        if (registers.Value is null)
        {
            Error = registers.Error;
            _initialization = null;
            return;
        }

        _locations = locations.Value ?? [];
        foreach (var article in articles.Value ?? [])
        {
            Articles.Add(article);
        }

        foreach (var treatment in (treatments.Value ?? []).OrderBy(t => t.Name, StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("de-AT"), true)))
        {
            Treatments.Add(treatment);
        }

        // Kassen einer anderen Stelle (anderer PC oder Server, ADR 0041) kassieren hier nicht.
        foreach (var register in registers.Value.Where(r => r.IsActive && !r.OtherSite))
        {
            Registers.Add(register);
        }

        if (Registers.Count == 0 && registers.Value.Any(r => r.IsActive))
        {
            Error = T(TextKeys.Keys.Pos.View.Error13);
            return;
        }

        if (Registers.Count == 0)
        {
            Error = NoRegisterMessage;
            return;
        }

        Register = Registers.FirstOrDefault(r => r.LocationId == locationId) ?? Registers[0];
    }

    /// <summary>Übernimmt eine bestätigte Änderung aus der Verwaltung. Eine laufende Rechnung bleibt an ihrer gewählten Kassa.</summary>
    internal async Task ApplyRegisterChangeAsync(CashRegisterDto updated)
    {
        if (_initialization is not { } initialization)
        {
            return;
        }

        await initialization.ConfigureAwait(true);
        var selected = Register;
        var previous = Registers.FirstOrDefault(register => register.Id == updated.Id);
        if (updated is { IsActive: true, OtherSite: false })
        {
            if (previous is null)
            {
                Registers.Add(updated);
            }
            else if (previous != updated)
            {
                var index = Registers.IndexOf(previous);
                if (selected?.Id == updated.Id)
                {
                    // Der neue Eintrag muss auswählbar sein, bevor der alte aus der ComboBox verschwindet.
                    Registers.Insert(index + 1, updated);
                    Register = updated;
                    Registers.RemoveAt(index);
                }
                else
                {
                    Registers[index] = updated;
                }
            }

            if (selected is null)
            {
                Error = null;
                Register = updated;
            }
        }
        else if (previous is not null)
        {
            var wasSelected = selected?.Id == updated.Id;
            Registers.Remove(previous);
            if (wasSelected)
            {
                Register = Registers.FirstOrDefault(register => register.LocationId == updated.LocationId) ?? Registers.FirstOrDefault();
                Error = Register is null ? NoRegisterMessage : null;
            }
        }
    }

    partial void OnRegisterChanged(CashRegisterDto? oldValue, CashRegisterDto? newValue)
    {
        Warning = newValue?.Warnings.Count > 0 ? string.Join(" ", newValue.Warnings) : null;
        if (newValue is not null && oldValue?.Id == newValue.Id)
        {
            return;
        }

        SetBill(null);
        CloseMissed();
        Error = null;
        ArticlePanel.ClearSearchError();
        Receipt = null;
        OpenBills.Clear();
        HasOpenBillsError = false;
        _dayRows.Clear();
        _dayLoaded = false;
        _dayVisits.Clear();
        Done.Clear();
        OnPropertyChanged(nameof(DoneTitle));
        OnPropertyChanged(nameof(HasDone));
        ScanText = "";
        ApplySearch();
        ShowPrintText(null, null);
        CancelInvoice();
        OnlinePayments = null;
        Payments.Clear();
        foreach (var method in newValue?.PaymentMethods ?? [])
        {
            Payments.Add(new PaymentEntry(method, UpdateCover, Translator));
        }

        _ = LoadDayAsync();
        _ = LoadTerminalsAsync(newValue);
        _ = LoadCatalogAsync(newValue);
        _ = LoadVoucherExpiryAsync(newValue);
        OnRegisterChangedForModes();
    }

    /// <summary>
    /// Katalog der Artikelspalte für den Standort der Kasse; ohne Verbindung aus dem Vorrat. Fehlt der Katalog, genügen die Artikel
    /// (ohne Warengruppe, Barcode und Bestand).
    /// </summary>
    private async Task LoadCatalogAsync(CashRegisterDto? register)
    {
        ArticlePanel.Load([], []);
        if (register is null)
        {
            return;
        }

        var result = await _api.GetAsync<PosCatalogDto>($"api/pos/locations/{register.LocationId}/catalog").ConfigureAwait(true);
        if (register.Id != Register?.Id)
        {
            return;
        }

        if (result.Value is { } catalog)
        {
            ArticlePanel.Load(catalog.Articles, catalog.Frequent);
        }
        else
        {
            ArticlePanel.Load([.. Articles.Select(a => new PosCatalogArticleDto(a.Id, a.Name, a.Price, a.TaxCategory, a.Category, null, null, null))], []);
        }

        ArticlePanel.SetBillLines(Bill?.Lines ?? []);
    }

    private async Task LoadTerminalsAsync(CashRegisterDto? register)
    {
        Terminals.Clear();
        if (register is null)
        {
            return;
        }

        var result = await _api.GetAsync<List<PaymentTerminalDto>>($"api/pos/terminals?locationId={register.LocationId}").ConfigureAwait(true);
        if (register.Id != Register?.Id)
        {
            return;
        }

        foreach (var terminal in (result.Value ?? []).Where(t => t.IsActive))
        {
            Terminals.Add(terminal);
        }

        foreach (var entry in Payments)
        {
            entry.HasTerminal = Terminals.Count > 0;
        }
    }

    /// <summary>Betrag ans Terminal schicken (ohne Eingabe: der offene Rest) und warten, bis es genehmigt oder abgelehnt ist.</summary>
    [RelayCommand]
    private async Task StartCardPaymentAsync(PaymentEntry entry)
    {
        if (Bill is not { } bill || Terminals.FirstOrDefault() is not { } terminal)
        {
            return;
        }

        if (HasUnreadableAmount())
        {
            return;
        }

        var amount = Money.ParseInput(entry.Amount) ?? 0;
        if (amount <= 0)
        {
            amount = Math.Max(0, bill.Open - Payments.Where(p => p != entry).Sum(p => Money.ParseInput(p.Amount) ?? 0));
        }

        if (amount <= 0)
        {
            Error = T(TextKeys.Keys.Pos.View.Error14);
            return;
        }

        Error = null;
        entry.Amount = Money.Input(amount, Currency);
        var started = await _api.PostAsync<CardPaymentDto>($"api/pos/bills/{bill.Id}/card-payments", new CardPaymentRequest(terminal.Id, amount)).ConfigureAwait(true);
        // Inzwischen zeigt die Kassa etwas anderes: Die Karte kommt mit ihrer Rechnung vom Server, wenn diese wieder gezeigt wird.
        if (Bill?.Id != bill.Id)
        {
            return;
        }

        if (started.Value is null)
        {
            Error = started.Error;
            return;
        }

        entry.CardPayment = started.Value;
        UpdateCover();
        await FollowCardPaymentAsync(entry).ConfigureAwait(true);
    }

    /// <summary>Abbrechen, solange das Terminal wartet; eine genehmigte, nicht kassierte Zahlung wird am Terminal storniert.</summary>
    [RelayCommand]
    private async Task CancelCardPaymentAsync(PaymentEntry entry)
    {
        if (entry.CardPayment is not { } payment)
        {
            return;
        }

        var result = await _api.PostAsync<CardPaymentDto>($"api/pos/card-payments/{payment.Id}/cancel", null).ConfigureAwait(true);
        if (result.Value is null)
        {
            Error = result.Error;
            // Abgelehnt heißt oft: anderswo schon storniert oder vermerkt.
            await RefreshCardAsync(payment.Id).ConfigureAwait(true);
            return;
        }

        entry.CardPayment = result.Value;
        UpdateCover();
        await FollowCardPaymentAsync(entry).ConfigureAwait(true);
    }

    /// <summary>Kartenzeilen, deren Abfrage ohne Antwort endete; sie werden wieder verfolgt, sobald der Server antwortet.</summary>
    private readonly HashSet<PaymentEntry> _lostCards = [];

    private void FollowLostCards()
    {
        foreach (var entry in _lostCards.ToList())
        {
            _lostCards.Remove(entry);
            _ = FollowCardPaymentAsync(entry);
        }
    }

    /// <summary>Den Stand der Zahlung vom Server in ihre Kartenzeile übernehmen.</summary>
    private async Task RefreshCardAsync(Guid cardPaymentId)
    {
        if (Payments.FirstOrDefault(p => p.CardPayment?.Id == cardPaymentId) is not { } entry)
        {
            return;
        }

        var current = await _api.GetAsync<CardPaymentDto>($"api/pos/card-payments/{cardPaymentId}").ConfigureAwait(true);
        if (current.Value is { } card && entry.CardPayment?.Id == cardPaymentId)
        {
            entry.CardPayment = card;
            await FollowCardPaymentAsync(entry).ConfigureAwait(true);
        }
    }

    /// <summary>Fragt den Stand ab, bis das Terminal geantwortet hat. Was das Terminal meldet, zählt (ADR 0034).</summary>
    private async Task FollowCardPaymentAsync(PaymentEntry entry)
    {
        while (entry.CardPayment is { } payment && entry.IsWaiting)
        {
            await Task.Delay(_cardPoll).ConfigureAwait(true);
            var current = await _api.GetAsync<CardPaymentDto>($"api/pos/card-payments/{payment.Id}").ConfigureAwait(true);
            if (entry.CardPayment?.Id != payment.Id)
            {
                return;
            }

            if (current.Value is null)
            {
                _lostCards.Add(entry);
                return;
            }

            entry.CardPayment = current.Value;
        }

        if (entry.CardPayment?.Status is CardPaymentStatus.Cancelled or CardPaymentStatus.Reversed or CardPaymentStatus.Declined)
        {
            entry.Amount = "";
        }

        UpdateCover();
    }

    /// <summary>Liste „Heute abzurechnen“ (eingeteilt vom Server) und offene Rechnungen dieser Kasse.</summary>
    [RelayCommand]
    public async Task LoadDayAsync()
    {
        if (Register is not { } register)
        {
            return;
        }

        var day = await _api.GetAsync<PosDayListDto>(DayListPath(register.LocationId, Today)).ConfigureAwait(true);
        var bills = await _api.GetAsync<List<BillDto>>($"api/pos/registers/{register.Id}/bills").ConfigureAwait(true);
        if (register.Id != Register?.Id)
        {
            return;
        }

        if (day.Value is null && day.Error is { } error)
        {
            Error = error;
        }

        _dayLoaded = day.Value is not null;
        if (_dayLoaded)
        {
            FollowLostCards();
            // Nur angestoßen: Die Prüfung lädt selbst wieder die Tagesliste und darf kein Laden aufhalten.
            _ = CheckPaymentsAsync();
        }

        var list = day.Value ?? new PosDayListDto([], [], []);
        if (day.Value is not null)
        {
            _dayVisits = list.Waiting.Concat(list.Later).Where(e => e is { Visit: not null, Price: not null })
                .GroupBy(e => e.Visit!.Id).ToDictionary(g => g.Key, g => (g.First().What, g.First().Price!.Value));
        }
        _dayRows = [.. list.Waiting.Where(MayBeBilled).Select(e => Row(e, waiting: true)), .. list.Later.Where(MayBeBilled).Select(e => Row(e, waiting: false))];
        Done.Clear();
        foreach (var entry in list.Done)
        {
            Done.Add(Row(entry, waiting: false));
        }

        MoveSubstitutedToDone();

        // Nach einem Ladefehler bleibt die Liste, wie sie war (T-365).
        HasOpenBillsError = bills.Value is null;
        if (bills.Value is not { } open)
        {
            return;
        }

        OpenBills.Clear();
        foreach (var bill in open.Where(b => IsSubstitute || b.Id != Bill?.Id))
        {
            OpenBills.Add(bill);
        }
    }

    /// <summary>Rückkehr zur Kassa: beim ersten Mal wird geladen, danach Tagesliste und Bestand neu; ohne Verbindung bleibt der geladene Stand.</summary>
    public Task OpenAsync(Guid? locationId = null) =>
        _initialization is { IsCompletedSuccessfully: true } && !_api.IsOffline ? RefreshAsync() : InitializeAsync(locationId);

    /// <summary>„Aktualisieren“: Tagesliste und Bestand neu. Die Meldung des letzten Versuchs geht vor dem Laden weg, ein neuer Fehler steht danach wieder da.</summary>
    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (Register is null)
        {
            return;
        }

        Error = null;
        await LoadDayAsync().ConfigureAwait(true);
        await ReloadStockAsync().ConfigureAwait(true);
    }

    /// <summary>Bestand auf den Kacheln nachziehen. Anders als beim Kassenwechsel wird die Spalte nicht geleert, und nach einem Ladefehler bleibt sie, wie sie war.</summary>
    private async Task ReloadStockAsync()
    {
        if (Register is not { } register)
        {
            return;
        }

        var result = await _api.GetAsync<PosCatalogDto>($"api/pos/locations/{register.LocationId}/catalog").ConfigureAwait(true);
        if (register.Id != Register?.Id || result.Value is not { } catalog)
        {
            return;
        }

        ArticlePanel.Load(catalog.Articles, catalog.Frequent, keepView: true);
        ArticlePanel.SetBillLines(Bill?.Lines ?? []);
    }

    /// <summary>Wer nicht erschienen ist, wird nicht als abzurechnen angeboten: Der Server nimmt den Termin auf keine Rechnung.</summary>
    private static bool MayBeBilled(PosDayEntryDto entry) => entry.Appointment?.Status != AppointmentStatus.NoShow;

    /// <summary>Zeile wie geliefert: Uhrzeit, Gast, Betrag, darunter Behandlung, Person und Raum; Wartende mit „fertig seit …“.</summary>
    private UnbilledItem Row(PosDayEntryDto entry, bool waiting) => new(
        $"{DayLayout.Local(entry.Start, Zone):HH:mm}", entry.CustomerName, entry.What, entry.Price is { } price ? Format(price) : T(TextKeys.Keys.Pos.Cash.NoPrice), waiting,
        entry.Appointment, entry.Visit, string.Join(" · ", new[] { entry.EmployeeName, entry.RoomName }.Where(n => !string.IsNullOrEmpty(n))),
        waiting && entry.Appointment?.Status != AppointmentStatus.Booked ? entry.FinishedAt is { } finished ? T(TextKeys.Keys.Pos.Cash.FinishedSince, new { time = $"{DayLayout.Local(finished, Zone):HH:mm}" }) : T(TextKeys.Keys.Pos.Cash.Finished) : null)
    { Translator = Translator };

    /// <summary>Zeigt die Zeilen und Artikel, die zur Suche passen; die erste Zeile jeder Gruppe trägt ihren Titel.</summary>
    private void ApplySearch()
    {
        var search = ScanText.Trim();
        var rows = search.Length == 0 ? _dayRows : _dayRows.Where(r => r.Matches(search)).ToList();
        Unbilled.Clear();
        UnbilledItem? previous = null;
        foreach (var row in rows)
        {
            Unbilled.Add(previous?.IsDone == row.IsDone ? row : row with { GroupTitle = row.IsDone ? T(TextKeys.Keys.Pos.View.GroupTitle) : T(TextKeys.Keys.Pos.View.GroupTitle2) });
            previous = row;
        }

        ArticleHits.Clear();
        _articleHitSegments.Clear();
        if (search.Length >= 2)
        {
            var byId = Articles.ToDictionary(a => a.Id);
            var hits = ArticlePanel.HasCatalog ? ArticlePanel.Find(search) : ArticleSearch.Find(Articles.Select(a => new ArticleSearchItem(a.Id, a.Name, null, a.Category)), search);
            foreach (var hit in hits.Where(h => byId.ContainsKey(h.Id)))
            {
                _articleHitSegments[hit.Id] = hit.Segments;
                ArticleHits.Add(byId[hit.Id]);
            }
        }

        RefreshShownOpenBills();
        OnPropertyChanged(nameof(ShowAllBilled));
        OnPropertyChanged(nameof(DayRowCount));
    }

    partial void OnScanTextChanged(string value) => ApplySearch();

    /// <summary>Termin auf die Rechnung; ohne offene Rechnung wird eine für die Kundin angelegt.</summary>
    /// <summary>Gelungene Zahlungen bisher; siehe <see cref="AddAppointmentAsync"/>.</summary>
    public int PaidBills => _scans?.PaidCount ?? 0;

    /// <param name="appointment">Der Termin, der auf die Rechnung soll.</param>
    /// <param name="paidAtClick"><see cref="PaidBills"/> beim Klick, wenn davor noch gewartet wurde.</param>
    public Task<bool> AddAppointmentAsync(AppointmentDto appointment, int? paidAtClick = null) =>
        AddToBillAsync(() => BookAppointmentAsync(appointment), AppointmentEntry(appointment), paidAtClick, appointment.LocationId);

    private MissedArticle AppointmentEntry(AppointmentDto appointment) =>
        Entry(appointment.Id, T(TextKeys.Keys.Pos.View.MissedBar.Appointment, new { treatment = appointment.TreatmentName, guest = appointment.CustomerName }));

    private async Task<bool> BookAppointmentAsync(AppointmentDto appointment)
    {
        await TakeOverFinishedAsync().ConfigureAwait(true);
        if (Register is null)
        {
            return false;
        }

        if (Register.LocationId != appointment.LocationId && Registers.FirstOrDefault(r => r.LocationId == appointment.LocationId) is { } other)
        {
            Register = other;
        }

        if (!await ConfirmDiscardInvoiceInputAsync().ConfigureAwait(true))
        {
            return false;
        }

        Receipt = null;
        var register = Register;
        // Ohne Verbindung (ADR 0096): die Rechnung entsteht am Gerät und wird ein Ersatzbeleg.
        if (IsSubstitute)
        {
            return AddSubstituteAppointment(appointment);
        }

        var result = Bill is null
            ? await _api.PostAsync<BillDto>("api/pos/bills", new BillInput(Register.Id, appointment.CustomerId, [appointment.Id], Id: NewBillId())).ConfigureAwait(true)
            : await _api.PostAsync<BillDto>($"api/pos/bills/{Bill.Id}/lines",
                new BillLineInput(BillLineKind.Appointment, appointment.Id, null, 1, null, 0, null, null, null, null, null)).ConfigureAwait(true);
        if (result.Status == 0 && Bill is null && MaySubstitute && Register?.Id == register.Id)
        {
            return AddSubstituteAppointment(appointment);
        }

        await ShowBillAsync(result).ConfigureAwait(true);
        return result.Ok;
    }

    /// <summary>Eintritt in einen Bereich auf die Rechnung; die Personenzahl wird zur Menge, den Preis bestimmt der Artikel am Bereich.</summary>
    public Task<bool> AddVisitAsync(AreaVisitDto visit, int? paidAtClick = null) =>
        AddToBillAsync(() => BookVisitAsync(visit), Entry(visit.Id, T(TextKeys.Keys.Pos.View.MissedBar.Admission, new { guest = visit.CustomerName })), paidAtClick,
            visit.LocationId);

    private async Task<bool> BookVisitAsync(AreaVisitDto visit)
    {
        await TakeOverFinishedAsync().ConfigureAwait(true);
        if (Register is null)
        {
            return false;
        }

        if (Register.LocationId != visit.LocationId && Registers.FirstOrDefault(r => r.LocationId == visit.LocationId) is { } other)
        {
            Register = other;
        }

        if (!await ConfirmDiscardInvoiceInputAsync().ConfigureAwait(true))
        {
            return false;
        }

        Receipt = null;
        var register = Register;
        // Ohne Verbindung (ADR 0096): der Eintritt kommt mit dem Preis der zuletzt geladenen Tagesliste auf den Ersatzbeleg.
        if (IsSubstitute)
        {
            return AddSubstituteVisit(visit);
        }

        var result = Bill is null
            ? await _api.PostAsync<BillDto>("api/pos/bills", new BillInput(Register.Id, visit.CustomerId, [], [visit.Id], Id: NewBillId())).ConfigureAwait(true)
            : await _api.PostAsync<BillDto>($"api/pos/bills/{Bill.Id}/lines",
                new BillLineInput(BillLineKind.AreaVisit, null, null, 1, null, 0, null, null, null, null, null, visit.Id)).ConfigureAwait(true);
        if (result.Status == 0 && Bill is null && MaySubstitute && Register?.Id == register.Id)
        {
            return AddSubstituteVisit(visit);
        }

        await ShowBillAsync(result).ConfigureAwait(true);
        return result.Ok;
    }

    /// <summary>Zeile der Tagesliste auf die Rechnung; ein noch nicht eingecheckter Termin wird nach Rückfrage zuerst eingecheckt (L1), sonst lehnt der Server ab.</summary>
    [RelayCommand]
    private Task AddUnbilledAsync(UnbilledItem item) => ChooseFromListAsync(() => AddUnbilledCoreAsync(item));

    /// <summary>
    /// Eine Wahl aus der Liste (Termin, Eintritt, Artikeltreffer, geparkte Rechnung): Hat sie die Rechnung geändert, verschwindet der Suchtext der Wahl. Der Fokus steht danach
    /// im Suchfeld, der nächste Scan hinge sich sonst an den Suchtext an (T-506). Entfernt wird nur der Text vom Zeitpunkt der Wahl: Was inzwischen getippt oder gescannt
    /// wurde, während Server und Tagesliste noch antworteten, bleibt stehen.
    /// </summary>
    private async Task ChooseFromListAsync(Func<Task<bool>> choose)
    {
        var search = ScanText;
        if (await choose().ConfigureAwait(true) && ScanText.StartsWith(search, StringComparison.Ordinal))
        {
            ScanText = ScanText[search.Length..];
        }
    }

    private async Task<bool> AddUnbilledCoreAsync(UnbilledItem item)
    {
        if (item.Visit is { } visit)
        {
            return await AddVisitAsync(visit).ConfigureAwait(true);
        }

        var appointment = item.Appointment!;
        // Schon vorgemerkt: die Zeile zeigt noch den Stand vor dem Ausfall, ein zweites Einchecken lehnte der Server ab.
        if (item.NeedsCheckIn && QueuedStatus(appointment.Id) is { Status: AppointmentStatus.CheckedIn or AppointmentStatus.Completed } queued)
        {
            var paid = PaidBills;
            if (!_api.IsOffline)
            {
                await SyncWhenReachableAsync().ConfigureAwait(true);
            }

            var added = await AddAppointmentAsync(queued, paid).ConfigureAwait(true);
            if (IsSubstitute)
            {
                QueuedCheckIns = [.. QueuedCheckIns.Union([queued.CustomerName])];
            }

            return added;
        }

        if (item.NeedsCheckIn)
        {
            // Ohne Verbindung wird das Einchecken vorgemerkt und vor dem Ersatzbeleg gesendet (ADR 0096); ohne lokalen Stand geht nichts.
            if (_api.IsOffline)
            {
                if (!MaySubstitute)
                {
                    Error = NeedsConnection;
                    return false;
                }

                return await CheckInForSubstituteAsync(appointment).ConfigureAwait(true);
            }

            // Die Antwort „Einchecken und kassieren“ hat drei Wörter (Ausnahme zu 5.27): sie nennt genau, was geschieht; „Einchecken“ allein verschwiege die Rechnung.
            var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Pos.View.Text8),
                T(TextKeys.Keys.Pos.View.Text9), T(TextKeys.Keys.Pos.View.Text10), IsDestructive: false)).ConfigureAwait(true);
            if (!answer.IsConfirmed || !await DiscardInvoiceInputAsync().ConfigureAwait(true))
            {
                return false;
            }

            return await CheckInAndAddAsync(appointment).ConfigureAwait(true);
        }

        return await AddAppointmentAsync(appointment).ConfigureAwait(true);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task AddArticleAsync(ArticleDto article) => ChooseFromListAsync(() => AddOnceAsync(article.Id));

    private readonly HashSet<Guid> _choosing = [];

    /// <summary>Treffer und Vorschlag nehmen denselben Artikel während der Buchung nur einmal an (Doppelklick); bei den Kacheln zählt jeder Klick.</summary>
    private async Task<bool> AddOnceAsync(Guid articleId)
    {
        if (!_choosing.Add(articleId))
        {
            return false;
        }

        try
        {
            return await AddArticleByIdAsync(articleId).ConfigureAwait(true);
        }
        finally
        {
            _choosing.Remove(articleId);
        }
    }

    /// <summary>
    /// Das Suchfeld „Gast, Code oder Artikel“ über der Liste: Tippen filtert die Zeilen; ein Handscanner tippt den Code wie eine Tastatur und schließt mit Enter
    /// ab (Slice 114, Slice 137).
    /// </summary>
    [ObservableProperty]
    public partial string ScanText { get; set; } = "";

    /// <summary>
    /// Enter im Suchfeld: der Text wird als Code über die API gesucht, der Artikel kommt mit Menge 1 auf den Beleg. Ein unbekannter Code ändert den Beleg nicht.
    /// Eine Zeile oder ein Artikeltreffer kommt nur gewählt auf die Rechnung (Pfeil nach unten und Enter, Klick, Tab und Enter), nie, weil der Text auf sie passt.
    /// Der nächste Scan wartet nicht auf den vorigen, die Codes kommen der Reihe nach auf die Rechnung (<see cref="ScanQueue{T}"/>, T-507).
    /// </summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ScanAsync()
    {
        var text = ScanText;
        ScanText = "";
        return ScanCodeAsync(text);
    }

    /// <summary>Reiht einen Code ein, ohne den Umweg über das Suchfeld; auch für Codes, die während einer Rückfrage gescannt wurden (T-527).</summary>
    internal async Task ScanCodeAsync(string text)
    {
        var (code, typed, tail) = ScanInput.Split(text, ArticlePanel.Barcodes);
        if (code.Length == 0 || Register is not { } register)
        {
            return;
        }

        await EnqueueAsync(new(register.Id, code, null) { Tail = tail, RestoreTyped = typed is null ? null : () => RestoreScanText(typed) }).ConfigureAwait(true);
    }

    /// <summary>Getippter Text, der vorübergehend mit dem Scan aus dem Feld ging, steht wieder vor dem, was inzwischen dazukam; die Ansicht setzt die Schreibmarke ans Ende.</summary>
    private void RestoreScanText(string typed)
    {
        ScanText = typed + ScanText;
        TypedTextRestored?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? TypedTextRestored;

    /// <summary>Ein Code aus dem Suchfeld der Artikelspalte. Mit Artikel aus dem Katalog steht er fest, auch ohne Verbindung; sonst sucht ihn der Server.</summary>
    private Task AddFromSalesSearchAsync(Guid? articleId, string code, string? tail, Action? restoreTyped) =>
        Register is { } register
            ? EnqueueAsync(new(register.Id, code, articleId)
            {
                Tail = tail,
                RestoreTyped = restoreTyped is null ? null : () =>
                {
                    restoreTyped();
                    TypedTextRestored?.Invoke(this, EventArgs.Empty);
                },
            })
            : Task.CompletedTask;

    private async Task<bool> EnqueueAsync(ScanItem item)
    {
        // Die Meldung zu einem unbekannten Code übersteht die Folge, in der sie kam; die nächste Eingabe danach beendet sie.
        if (!Scans.IsRunning)
        {
            ArticlePanel.ClearKeptSearchError();
        }

        item = item with { Seen = _stamp };
        var booked = await RunOnBillAsync(new(() => BookArticleAsync(item), () => Register?.Id == item.RegisterId, () => Lose(item, Describe(item.ArticleId, item.Code)))
        {
            IsArticle = true,
        }).ConfigureAwait(true);
        if (!Scans.IsRunning)
        {
            ArticlePanel.KeepSearchErrorUntilNextInput();
        }

        return booked;
    }

    /// <summary>Termin, Eintritt, Gutschein, Paket oder Anzahlung; der Eintrag im Hinweis geht weg, sobald dasselbe gebucht ist.</summary>
    /// <param name="book">Bucht den Eintrag.</param>
    /// <param name="entry">So steht er im Hinweis.</param>
    /// <param name="paidAtClick"><see cref="PaidBills"/> beim Klick, wenn davor noch gewartet wurde.</param>
    /// <param name="location">Standort des Eintrags; dorthin darf das Buchen die Kassa selbst wechseln.</param>
    private Task<bool> AddToBillAsync(Func<Task<bool>> book, MissedArticle entry, int? paidAtClick = null, Guid? location = null)
    {
        var click = Register;
        var seen = _stamp;
        bool AtRegister() => Register is { } now && (now.Id == click?.Id || (location is { } there && click?.LocationId != there && now.LocationId == there));
        return RunOnBillAsync(new(
            async () =>
            {
                var done = await book().ConfigureAwait(true);
                if (done)
                {
                    Redeem(entry, seen);
                }

                return done;
            },
            AtRegister,
            () =>
            {
                if (AtRegister())
                {
                    Miss(entry);
                }
                else
                {
                    // Der Hinweis gehört zur Kassa; nach dem Wechsel sagt die Meldung, was fehlt, z. B. zum schon eingecheckten Gast.
                    Error = T(TextKeys.Keys.Pos.View.ScanAfterRegisterChange, new { code = entry.Name });
                }
            })
        {
            Books = true,
            Since = paidAtClick,
            Failed = () => Error = T(TextKeys.Keys.Pos.View.BookingFailed, new { name = entry.Name }),
        });
    }

    private static MissedArticle Entry(Guid id, string name) => new(id, null, name) { IsSingle = true };

    private static MissedArticle Entry(string key, string name) => new(null, key, name);

    /// <summary>Reiht den Schritt ein und wartet, bis die Reihe abgearbeitet ist; so legen nie zwei Wege gleichzeitig eine Rechnung an.</summary>
    private async Task<bool> RunOnBillAsync(BillStep step)
    {
        IsScanning = true;
        try
        {
            return await Scans.AddAsync(Register?.Id ?? Guid.Empty, Bill?.Id, step).ConfigureAwait(true);
        }
        finally
        {
            IsScanning = Scans.IsRunning;
        }
    }

    private BillScans? _scans;

    private BillScans Scans => _scans ??= new(TakeOverFinishedAsync, () => Error, problem => Error = problem, T(TextKeys.Keys.Pos.View.Error16));

    /// <summary>Die Reihe läuft noch; so lange lässt sich nicht bezahlen, ein wartender Artikel käme sonst auf die nächste Rechnung.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PayCommand))]
    private partial bool IsScanning { get; set; }

    /// <summary>Eine zweite Rückfrage wartet, bis die offene beantwortet ist; der Dialog des Fensters gälte sonst sofort als „Abbrechen“.</summary>
    private new async Task<ConfirmResult> AskAsync(ConfirmRequest request)
    {
        while (Dialogs is ConfirmDialogHost { HasDialog: true } host)
        {
            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void Watch(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => closed.TrySetResult();
            host.PropertyChanged += Watch;
            await closed.Task.ConfigureAwait(true);
            host.PropertyChanged -= Watch;
        }

        return await base.AskAsync(request).ConfigureAwait(true);
    }

    /// <summary>Je fehlendem Stück ein Eintrag mit fortlaufender Nummer.</summary>
    private readonly List<(MissedArticle Article, int Stamp)> _missed = [];

    private int _stamp;

    /// <summary>Gebucht ohne Antwort: Erst die vom Server geladene Rechnung entscheidet.</summary>
    private readonly List<Doubt> _doubts = [];

    private sealed record Doubt(MissedArticle Article, Guid BillId, Guid ArticleId, int Before, int Seen);

    /// <summary>„Nicht auf der Rechnung“: bleibt, bis der Artikel gebucht ist, jemand den Hinweis schließt oder die Kasse wechselt.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMissed))]
    public partial string? MissedText { get; private set; }

    [ObservableProperty]
    public partial string? MissedTitle { get; private set; }

    public bool HasMissed => MissedText is not null;

    private MissedArticle Describe(Guid? articleId, string? code)
    {
        // „Anna 4012…“ wird ganz genannt und ist mit dem Code allein nachgeholt.
        var key = code?.Split(' ')[^1];
        var known = ArticlePanel.CatalogArticle(articleId, key);
        var id = articleId ?? known?.Id;
        var name = key == code ? known?.Name ?? Articles.FirstOrDefault(a => a.Id == id)?.Name : null;
        return new(id, key ?? known?.Barcode, name ?? code ?? "");
    }

    /// <summary>Ein getippter Name ist kein Code.</summary>
    private static bool LooksLikeCode(string code) => code.Any(char.IsAsciiDigit) && !code.Any(char.IsWhiteSpace);

    /// <summary>Ein Eintrag ist nicht auf die Rechnung gekommen; in den Hinweis kommt nur ein Artikel der gezeigten Kasse.</summary>
    private void Lose(ScanItem item, MissedArticle article)
    {
        if (Register?.Id != item.RegisterId)
        {
            Error = T(TextKeys.Keys.Pos.View.ScanAfterRegisterChange, new { code = item.Code ?? article.Name });
        }
        else if (article.ArticleId is null && item.Tail is null && !LooksLikeCode(item.Code!))
        {
            Error = T(TextKeys.Keys.Pos.View.Error16);
        }
        else
        {
            Miss(article);
            // Ohne Verbindung steht die Ursache in der Leiste darüber; höchstens zwei Leisten.
            if (_api.IsOffline)
            {
                Error = null;
            }
        }
    }

    private void Miss(MissedArticle article)
    {
        if (!article.IsSingle || !_missed.Any(m => article.IsSame(m.Article)))
        {
            _missed.Add((article, ++_stamp));
            ShowMissed();
        }
    }

    /// <summary>Ein gebuchtes Stück holt eines nach, das beim Erfassen schon fehlte.</summary>
    private void Redeem(MissedArticle article, int seen)
    {
        if (_missed.FindIndex(m => article.IsSame(m.Article) && m.Stamp <= seen) is var index and >= 0)
        {
            _missed.RemoveAt(index);
            ShowMissed();
        }
    }

    /// <summary>Der Eintrag war nie ein Artikel.</summary>
    private void Forget(MissedArticle article)
    {
        _missed.RemoveAll(m => article.IsSame(m.Article));
        ShowMissed();
    }

    /// <summary>„Mit kassieren“, nach dem Termin: der Artikel auf dieselbe Rechnung; sonst steht er im Hinweis bzw. nach einem Wechsel der Kassa in der Meldung.</summary>
    public async Task FollowWithArticleAsync(Guid articleId, Guid? registerAtClick, bool appointmentBooked)
    {
        if (Register?.Id != registerAtClick)
        {
            var moved = T(TextKeys.Keys.Pos.View.ScanAfterRegisterChange, new { code = Describe(articleId, null).Name });
            Error = string.Join(" ", new[] { Error, moved }.Where(t => t is not null));
        }
        else if (appointmentBooked)
        {
            await AddArticleByIdAsync(articleId).ConfigureAwait(true);
        }
        else
        {
            Miss(Describe(articleId, null));
        }
    }

    [RelayCommand]
    private void CloseMissed()
    {
        _missed.Clear();
        _doubts.Clear();
        ShowMissed();
    }

    private void ShowMissed()
    {
        var missing = Names(_missed.Select(m => m.Article));
        var unsure = Names(_doubts.Select(d => d.Article));
        MissedTitle = missing is null && unsure is not null ? T(TextKeys.Keys.Pos.View.MissedBar.UnsureTitle) : T(TextKeys.Keys.Pos.View.MissedBar.Title);
        MissedText = (missing, unsure) switch
        {
            (null, null) => null,
            (null, _) => T(TextKeys.Keys.Pos.View.ScanUnsure, new { codes = unsure }),
            (_, null) => T(TextKeys.Keys.Pos.View.ScanNotBooked, new { codes = missing }),
            _ => $"{T(TextKeys.Keys.Pos.View.ScanNotBooked, new { codes = missing })} {T(TextKeys.Keys.Pos.View.ScanAlsoUnsure, new { codes = unsure })}",
        };
    }

    /// <summary>Gleiche Stücke als „2 × Name“; ohne Einträge <see langword="null"/>.</summary>
    private string? Names(IEnumerable<MissedArticle> pieces)
    {
        var groups = new List<(MissedArticle Article, int Count)>();
        foreach (var piece in pieces)
        {
            if (groups.FindIndex(g => piece.IsSame(g.Article)) is var index and >= 0)
            {
                groups[index] = (groups[index].Article, groups[index].Count + 1);
            }
            else
            {
                groups.Add((piece, 1));
            }
        }

        return groups.Count == 0 ? null
            : string.Join(", ", groups.Select(g => g.Count == 1 ? g.Article.Name : T(TextKeys.Keys.Pos.View.MissedBar.Count, new { count = g.Count, name = g.Article.Name })));
    }

    private static int Pieces(BillDto bill, Guid articleId) => bill.Lines.Where(l => l.ArticleId == articleId).Sum(l => l.Quantity);

    /// <summary>Die Rechnung kommt vom Server: Was ohne Antwort blieb, steht darauf oder fehlt.</summary>
    private void Settle(BillDto bill)
    {
        var claimed = new Dictionary<Guid, int>();
        foreach (var doubt in _doubts.Where(d => d.BillId == bill.Id).ToList())
        {
            _doubts.Remove(doubt);
            if (Pieces(bill, doubt.ArticleId) - doubt.Before > claimed.GetValueOrDefault(doubt.ArticleId))
            {
                claimed[doubt.ArticleId] = claimed.GetValueOrDefault(doubt.ArticleId) + 1;
                Redeem(doubt.Article, doubt.Seen);
            }
            else
            {
                Miss(doubt.Article);
            }

            ShowMissed();
        }
    }

    private async Task<bool> ReloadBillAsync(Guid billId)
    {
        if (Bill?.Id != billId)
        {
            return false;
        }

        var result = await _api.GetAsync<BillDto>($"api/pos/bills/{billId}").ConfigureAwait(true);
        return result.Value is not null && await ShowBillAsync(result).ConfigureAwait(true);
    }

    /// <summary>Der Server antwortet wieder: die gezeigte Rechnung nachladen, falls auf ihr etwas offen ist.</summary>
    private void SettleWhenReachable()
    {
        FollowLostCards();
        _ = CheckPaymentsAsync();
        if (Bill is { } bill && _doubts.Any(d => d.BillId == bill.Id))
        {
            _ = RunOnBillAsync(new(() => ReloadBillAsync(bill.Id), () => true, () => { }));
        }
    }

    /// <summary>Die Zeile ging ab, die Antwort fehlt; liefert, ob sie doch auf der Rechnung steht.</summary>
    private async Task<bool> CheckLaterAsync(MissedArticle article, Guid billId, Guid articleId, int before, int seen)
    {
        var doubt = new Doubt(article, billId, articleId, before, seen);
        _doubts.Add(doubt);
        ShowMissed();
        await ReloadBillAsync(billId).ConfigureAwait(true);
        if (_api.IsOffline)
        {
            Error = null;
        }

        return !_doubts.Contains(doubt) && !_missed.Any(m => article.IsSame(m.Article));
    }

    /// <summary>Einen Artikel der Reihe auf die Rechnung; nach einem Wechsel der Kasse wird er gemeldet, er gehörte zur Rechnung der vorigen.</summary>
    private async Task<bool> BookArticleAsync(ScanItem item)
    {
        var code = item.Code;
        if (Register?.Id != item.RegisterId)
        {
            Lose(item, Describe(item.ArticleId, code));
            return false;
        }

        var articleId = item.ArticleId;
        if (articleId is null)
        {
            var result = await FindByBarcodeAsync(code!).ConfigureAwait(true);
            // Getrennt wird nur, wenn der Server den ganzen Text sicher nicht kennt.
            if (result.Status == System.Net.HttpStatusCode.NotFound && item.Tail is { } tail)
            {
                item.RestoreTyped?.Invoke();
                // Der ganze Text ist sicher kein Code; ein Eintrag von früher unter ihm ist damit erledigt.
                Forget(Describe(null, code));
                code = tail;
                result = await FindByBarcodeAsync(tail).ConfigureAwait(true);
            }

            if (Register?.Id != item.RegisterId)
            {
                Lose(item, Describe(null, code));
                return false;
            }

            if (result.Status == System.Net.HttpStatusCode.NotFound)
            {
                Forget(Describe(null, code));
                Error = T(TextKeys.Keys.Pos.View.Error15, new { code });
                return false;
            }

            if (result.Value is not { } article)
            {
                Error = result.Error ?? T(TextKeys.Keys.Pos.View.Error16);
                Lose(item, Describe(null, code));
                return false;
            }

            articleId = article.Id;
        }

        var booked = Describe(articleId, code);
        _unanswered = null;
        // Nicht über die Wahl aus der Liste: Das Feld ist schon geleert, und was der Scanner inzwischen tippt, ist der nächste Code.
        if (!await AddLineAsync(new BillLineInput(BillLineKind.Article, null, articleId, 1, null, 0, null, null, null, null, null)).ConfigureAwait(true))
        {
            if (_unanswered is { } sent && Register?.Id == item.RegisterId)
            {
                return await CheckLaterAsync(booked, sent.BillId, articleId.Value, sent.Before, item.Seen).ConfigureAwait(true);
            }

            // Die Meldung der Kasse bleibt; nach einem Wechsel sagt sie, dass der Artikel fehlt.
            Lose(item, booked);
            return false;
        }

        Redeem(booked, item.Seen);
        return true;
    }

    private Task<ApiResult<ArticleDto>> FindByBarcodeAsync(string code) =>
        _api.GetAsync<ArticleDto>($"api/pos/articles/by-barcode?code={Uri.EscapeDataString(code)}");

    /// <summary>Wertgutschein verkaufen: der Server stellt ihn beim Bezahlen aus, der Code steht auf dem Beleg.</summary>
    [RelayCommand]
    private async Task SellVoucherAsync()
    {
        var value = Money.ParseInput(VoucherValue) ?? 0;
        VoucherValueError = value > 0 ? null : T(TextKeys.Keys.Pos.View.VoucherValueError);
        if (VoucherValueError is not null)
        {
            FocusTarget = VoucherValueField;
            return;
        }

        if (WithVoucherExpiry(new BillLineInput(BillLineKind.Voucher, null, null, 1, value, 0, null, null, null, VoucherKind.MultiPurpose, null)) is not { } line)
        {
            return;
        }

        var amount = Format(value);
        if (await AddToBillAsync(() => AddLineAsync(line), Entry($"voucher:{value}", T(TextKeys.Keys.Pos.View.MissedBar.Voucher, new { value = amount }))).ConfigureAwait(true))
        {
            VoucherValue = "";
        }
    }

    /// <summary>Einzweckgutschein für eine Behandlung zum Preis am Standort der Kasse (wird beim Verkauf versteuert).</summary>
    [RelayCommand]
    private async Task SellTreatmentVoucherAsync()
    {
        if (VoucherTreatment is not { } treatment)
        {
            VoucherTreatmentError = T(TextKeys.Keys.Pos.View.VoucherTreatmentError2);
            FocusTarget = VoucherTreatmentField;
            return;
        }

        if (WithVoucherExpiry(new BillLineInput(BillLineKind.Voucher, null, null, 1, null, 0, null, null, null, VoucherKind.SinglePurpose, treatment.Id)) is not { } line)
        {
            return;
        }

        var entry = Entry($"treatment-voucher:{treatment.Id}", T(TextKeys.Keys.Pos.View.MissedBar.TreatmentVoucher, new { treatment = treatment.Name }));
        if (await AddToBillAsync(() => AddLineAsync(line), entry).ConfigureAwait(true))
        {
            VoucherTreatment = null;
        }
    }

    /// <summary>Rechnung und Stückzahl davor, wenn auf die zuletzt gesendete Zeile keine Antwort kam.</summary>
    private (Guid BillId, int Before)? _unanswered;

    /// <summary>Position auf die Rechnung; ohne offene Rechnung wird eine für Laufkundschaft angelegt.</summary>
    private async Task<bool> AddLineAsync(BillLineInput line)
    {
        await TakeOverFinishedAsync().ConfigureAwait(true);
        if (Register is null)
        {
            return false;
        }

        if (!await ConfirmDiscardInvoiceInputAsync().ConfigureAwait(true))
        {
            return false;
        }

        Receipt = null;
        if (IsSubstitute)
        {
            return AddSubstituteLine(line);
        }

        var register = Register;
        var bill = Bill;
        if (bill is null)
        {
            var created = await _api.PostAsync<BillDto>("api/pos/bills", new BillInput(register.Id, null, [], Id: NewBillId())).ConfigureAwait(true);
            if (created.Status == 0 && MaySubstitute && Register?.Id == register.Id)
            {
                return AddSubstituteLine(line);
            }

            if (created.Value is null)
            {
                Error = created.Error;
                return false;
            }

            bill = created.Value;
            if (Register?.Id == register.Id)
            {
                Bill = bill;
            }
        }

        var before = line.ArticleId is { } article ? Pieces(bill, article) : 0;
        var result = await _api.PostAsync<BillDto>($"api/pos/bills/{bill.Id}/lines", line).ConfigureAwait(true);
        if (result.Status == 0)
        {
            _unanswered = (bill.Id, before);
        }
        else if (result.Ok)
        {
            // Was jetzt dazukam, erklärt kein früheres Stück ohne Antwort.
            for (var i = 0; i < _doubts.Count; i++)
            {
                if (_doubts[i].BillId == bill.Id && _doubts[i].ArticleId == line.ArticleId)
                {
                    _doubts[i] = _doubts[i] with { Before = _doubts[i].Before + 1 };
                }
            }
        }

        // Ein Gutschein oder Paket ohne Antwort: die nachgeladene Rechnung zeigt, ob die Zeile da ist; der Grund bleibt stehen.
        if (result.Status == 0 && line.ArticleId is null && Register?.Id == register.Id)
        {
            await ReloadBillAsync(bill.Id).ConfigureAwait(true);
            Error = result.Error;
            return false;
        }

        // Nach einem Wechsel der Kasse bleibt die Rechnung mit der Position an der vorigen offen, unter der neuen steht sie nicht.
        if (Register?.Id == register.Id)
        {
            await ShowBillAsync(result).ConfigureAwait(true);
        }
        else if (!result.Ok)
        {
            Error = result.Error;
        }

        return result.Ok;
    }

    /// <summary>Der Rabatt in Prozent, wie er im Feld steht.</summary>
    internal static string DiscountPercentInput(decimal percent) => percent.ToString("0.##", DisplayFormats.Current.Numbers);

    /// <summary>Rabatt-Eingabe für eine Position öffnen; vorbelegt mit dem bestehenden Rabatt.</summary>
    [RelayCommand]
    private void EditDiscount(BillLineItem line)
    {
        if (!line.CanDiscount)
        {
            return;
        }

        DiscountLine = line;
        DiscountInPercent = true;
        Approver = null;
        ApprovalPin = "";
        DiscountInputError = ApproverError = ApprovalPinError = null;
        // Ein neuer Rabatt lädt die Freigebenden erneut: Die letzte Antwort kann leer gewesen sein, und die Länge einer PIN kann sich geändert haben.
        Approvers.Clear();
        Approver = null;
        _loadingApprovers = null;
        var gross = line.Line.UnitPrice * line.Line.Quantity;
        DiscountInput = line.Line.Discount > 0 && gross > 0
            ? DiscountPercentInput(Math.Round(line.Line.Discount * 100 / gross, 2, MidpointRounding.AwayFromZero))
            : "";
        LoadApproversOnce();
    }

    [RelayCommand]
    private void CancelDiscount() => DiscountLine = null;

    /// <summary>
    /// Rechnung mit Empfänger zu einem Beleg beginnen. Hat die Kundin des Belegs einen gespeicherten Rechnungsempfänger (z. B. ihre Firma),
    /// wird er vorbelegt; ohne Verbindung oder ohne Kundin bleiben die Felder leer.
    /// </summary>
    [RelayCommand]
    private async Task StartInvoiceAsync(ReceiptViewModel receipt)
    {
        if (!receipt.CanAddRecipient || !await ConfirmDiscardArticleInputAsync().ConfigureAwait(true))
        {
            return;
        }

        var session = ++_invoiceSession;
        InvoiceTarget = receipt;
        InvoiceCustomer = null;
        RecipientName = "";
        SetRecipientAddress(PostalAddressParts.Empty);
        RecipientVatId = "";
        _invoiceBaseline = InvoiceInputSnapshot();
        VatCheck = null;
        RecipientNameError = RecipientStreetError = RecipientPostalCodeError = RecipientCityError = RecipientVatIdError = null;
        InvoiceError = null;
        Error = null;
        if (receipt.Receipt.CustomerId is not { } customerId)
        {
            return;
        }

        var customer = (await _api.GetAsync<CustomerDto>($"api/customers/{customerId}").ConfigureAwait(true)).Value;
        if (customer is null || !IsCurrentInvoice(receipt, session))
        {
            return;
        }

        InvoiceCustomer = customer;
        RememberRecipient = true;
        // Hat der Nutzer schon getippt (z. B. die UID), bleiben seine Eingabe und die Vergleichsbasis stehen.
        var untouched = InvoiceInputSnapshot() == _invoiceBaseline;
        if (untouched && customer.Billing is { } billing)
        {
            RecipientName = billing.Name;
            SetRecipientAddress(WithoutHomeCountry(PostalAddressParts.Parse(billing.Address), receipt));
            RecipientVatId = billing.VatId ?? "";
            _invoiceBaseline = InvoiceInputSnapshot();
        }
        else if (customer.Address is { } address && CustomersViewModel.PostalText(address) is not null && untouched)
        {
            // Ohne eigenen Rechnungsempfänger: gültiger Name mit Titeln und Postanschrift des Gastes, nie der Rufname.
            RecipientName = PersonNames.AddressLine(customer.Salutation, customer.TitlesBefore, customer.FirstName, customer.LastName, customer.TitlesAfter);
            SetRecipientAddress(new PostalAddressParts("", address.Street ?? "", address.PostalCode ?? "", address.City ?? "", ForeignCountryName(address.Country, receipt)));
            _invoiceBaseline = InvoiceInputSnapshot();
        }
    }

    /// <summary>Land der Kundin als Name, nur wenn es vom Land der Kasse des Belegs abweicht; im Inland bleibt das Feld leer (Auftraggeber, 29.11.2026).</summary>
    private string ForeignCountryName(string? code, ReceiptViewModel receipt) => IsHomeCountry(code, receipt) ? "" : CountryNames.NameOf(code);

    /// <summary>Eine gespeicherte Anschrift mit Länderpräfix („A-1010 Wien“) nennt das Inland nicht noch einmal im Feld „Land“.</summary>
    private PostalAddressParts WithoutHomeCountry(PostalAddressParts parts, ReceiptViewModel receipt) =>
        IsHomeCountry(parts.Country, receipt) ? parts with { Country = "" } : parts;

    /// <summary>Code („AT“) oder Name („Österreich“) des Landes der Kasse, an der der Beleg entstand.</summary>
    private bool IsHomeCountry(string? codeOrName, ReceiptViewModel receipt)
    {
        var register = Registers.FirstOrDefault(r => r.Id == receipt.Receipt.RegisterId) ?? Register;
        var home = (register?.Country ?? FiscalCountry.AT).ToString();
        var value = codeOrName?.Trim();
        return string.Equals(value, home, StringComparison.OrdinalIgnoreCase) || string.Equals(value, CountryNames.NameOf(home), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Abbrechen, Kreuz und Esc: hat der Nutzer Eingaben geändert, fragt vorher „Eingaben verwerfen?“; „Weiter bearbeiten“ lässt die Leiste offen.</summary>
    [RelayCommand]
    private async Task CancelInvoiceAsync()
    {
        if (await ConfirmDiscardInvoiceInputAsync().ConfigureAwait(true))
        {
            CancelInvoice();
        }
    }

    /// <summary>Wahr, wenn nichts zu verlieren ist oder der Nutzer „Verwerfen“ wählt.</summary>
    private async Task<bool> ConfirmDiscardInvoiceInputAsync()
    {
        if (!HasUnsavedInvoiceInput || InvoiceTarget is not { } target)
        {
            return true;
        }

        var session = _invoiceSession;
        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Pos.View.Text11), T(TextKeys.Keys.Pos.View.Text12),
            T(TextKeys.Keys.Common.Action.Discard), CancelText: T(TextKeys.Keys.Pos.View.Text13))).ConfigureAwait(true);
        return answer.IsConfirmed && IsCurrentInvoice(target, session);
    }

    /// <summary>Vor dem Einchecken fragen: „Weiter bearbeiten“ danach ließe den Gast eingecheckt ohne Rechnung.</summary>
    private async Task<bool> DiscardInvoiceInputAsync()
    {
        if (!await ConfirmDiscardInvoiceInputAsync().ConfigureAwait(true))
        {
            return false;
        }

        CancelInvoice();
        return true;
    }

    private void CancelInvoice()
    {
        _invoiceSession++;
        InvoiceTarget = null;
        InvoiceCustomer = null;
        // Eine laufende UID-Prüfung endet damit: ihre Abfrage bricht ab, sobald VatCheck nicht mehr ihre Nummer trägt.
        VatCheck = null;
        InvoiceError = null;
    }

    /// <summary>Die Erfassung gilt einem Beleg: zeigt die Ansicht einen anderen (oder keinen), endet sie.</summary>
    private void CancelInvoiceUnless(Guid? shownReceiptId)
    {
        if (InvoiceTarget is { } target && target.Receipt.Id != shownReceiptId)
        {
            CancelInvoice();
        }
    }

    /// <summary>UID über VIES prüfen (läuft am Server über die Queue) und das Ergebnis abfragen, bis es da ist.</summary>
    [RelayCommand]
    private async Task CheckVatIdAsync()
    {
        if (InvoiceTarget is not { } target)
        {
            return;
        }

        var session = _invoiceSession;
        RecipientVatIdError = RecipientVatId.Trim().Length >= 4 ? null : T(TextKeys.Keys.Pos.View.RecipientVatIdError);
        if (RecipientVatIdError is not null)
        {
            FocusTarget = RecipientVatIdField;
            return;
        }

        InvoiceError = null;
        var started = await _api.PostAsync<VatIdCheckDto>("api/pos/vat-checks", new VatIdCheckInput(RecipientVatId.Trim(), target.Receipt.RegisterId)).ConfigureAwait(true);
        if (!IsCurrentInvoice(target, session))
        {
            return;
        }

        if (started.Value is null)
        {
            // Die Prüfung gehört zum UID-Feld; „Nicht übernommen“ in der Leiste gilt nur dem Übernehmen.
            RecipientVatIdError = started.Error ?? T(TextKeys.Keys.Pos.View.RecipientVatIdError2);
            FocusTarget = RecipientVatIdField;
            return;
        }

        VatCheck = started.Value;
        for (var i = 0; i < 30 && VatCheck?.Status == VatIdCheckStatus.Pending && VatCheck.Id == started.Value.Id; i++)
        {
            await Task.Delay(_cardPoll).ConfigureAwait(true);
            var current = await _api.GetAsync<VatIdCheckDto>($"api/pos/vat-checks/{started.Value.Id}").ConfigureAwait(true);
            if (current.Value is null || VatCheck?.Id != started.Value.Id || !IsCurrentInvoice(target, session))
            {
                return;
            }

            VatCheck = current.Value;
        }

        if (IsCurrentInvoice(target, session) && VatCheck is { Status: VatIdCheckStatus.Valid } valid)
        {
            RecipientVatId = valid.VatId;
            RecipientName = RecipientName.Trim().Length > 0 ? RecipientName : valid.Name ?? "";
            if (RecipientAddress.Length == 0)
            {
                SetRecipientAddress(valid.Address);
            }
        }
    }

    private string? FirstInvalidRecipientField() =>
        RecipientNameError is not null ? RecipientNameField
        : RecipientStreetError is not null ? RecipientStreetField
        : RecipientPostalCodeError is not null ? RecipientPostalCodeField
        : RecipientCityError is not null ? RecipientCityField
        : null;

    /// <summary>Empfänger an den Beleg; der Server prüft Pflichtangaben und dass es nur einmal geschieht. Danach gilt der Beleg als Rechnung.</summary>
    [RelayCommand]
    private async Task AddRecipientAsync()
    {
        if (InvoiceTarget is not { } target)
        {
            return;
        }

        var session = _invoiceSession;
        RecipientNameError = RecipientName.Trim().Length == 0 ? T(TextKeys.Keys.Pos.View.RecipientNameError) : null;
        RecipientStreetError = RecipientStreet.Trim().Length == 0 ? T(TextKeys.Keys.Pos.View.RecipientStreetError) : null;
        RecipientPostalCodeError = RecipientPostalCode.Trim().Length == 0 ? T(TextKeys.Keys.Pos.View.RecipientPostalCodeError) : null;
        RecipientCityError = RecipientCity.Trim().Length == 0 ? T(TextKeys.Keys.Pos.View.RecipientCityError) : null;
        if (FirstInvalidRecipientField() is { } invalid)
        {
            FocusTarget = invalid;
            return;
        }

        var vatId = RecipientVatId.Trim();
        var name = RecipientName.Trim();
        var address = RecipientAddress.Trim();
        if (!await ConfirmRecipientAsync(name, address, vatId).ConfigureAwait(true) || !IsCurrentInvoice(target, session))
        {
            return;
        }

        var customer = InvoiceCustomer;
        var remember = RememberRecipient;
        var proof = ValidCheckFor(vatId)?.Id;
        var result = await _api.PostAsync<ReceiptDto>($"api/pos/receipts/{target.Receipt.Id}/recipient",
            new InvoiceRecipient(name, address, vatId.Length == 0 ? null : vatId, proof)).ConfigureAwait(true);
        if (result.Value is null)
        {
            if (IsCurrentInvoice(target, session))
            {
                InvoiceError = result.Error;
            }

            return;
        }

        Error = null;
        _invoiceIssuedId = result.Value.Id;
        _invoiceIssuedText = T(TextKeys.Keys.Pos.Paper.InvoiceIssued, new { title = ReceiptViewModel.TitleOf(result.Value, Translator), name });
        var stillHere = IsCurrentInvoice(target, session);
        if (stillHere)
        {
            InvoiceTarget = null;
            InvoiceCustomer = null;
        }
        else if (InvoiceTarget?.Receipt.Id == result.Value.Id)
        {
            // Abgebrochen und denselben Beleg neu erfasst, während das Übernehmen lief: der Beleg hat jetzt einen Empfänger, die neue Erfassung endet.
            CancelInvoice();
        }

        if (customer is not null && remember && result.Value.Recipient is { } recipient
            && customer.Billing != new CustomerBilling(recipient.Name, recipient.Address, recipient.VatId))
        {
            // Die Rechnung steht schon; scheitert nur das Merken, sagt die Kassa das, ohne den Beleg anzufassen.
            var saved = await _api.PutAsync<CustomerDto>($"api/customers/{customer.Id}/billing",
                new CustomerBilling(recipient.Name, recipient.Address, recipient.VatId)).ConfigureAwait(true);
            if (saved.Value is null)
            {
                Error = T(TextKeys.Keys.Pos.View.Error17, new { error = saved.Error });
            }
        }

        var updated = ReceiptFor(result.Value, copy: false);
        if (Receipt?.Receipt.Id == result.Value.Id)
        {
            Receipt = updated;
        }

        if (SelectedReceiptItem?.Receipt.Id == result.Value.Id)
        {
            await LoadReceiptsAsync(result.Value.Id).ConfigureAwait(true);
        }

        // Die Leiste ist zu: der Fokus geht auf „Rechnung drucken“ an der Stelle, wo vorher der Einstieg stand.
        if (stillHere)
        {
            FocusTarget = IsReceipts ? InvoicePrintJournalField : InvoicePrintField;
        }
    }

    /// <summary>Die letzte UID-Prüfung, wenn sie gültig ist und zur eingetragenen Nummer passt; nur sie gilt als Nachweis.</summary>
    private VatIdCheckDto? ValidCheckFor(string vatId) =>
        VatCheck is { Status: VatIdCheckStatus.Valid } check && string.Equals(check.VatId, vatId, StringComparison.OrdinalIgnoreCase) ? check : null;

    /// <summary>
    /// Rückfrage vor dem Übernehmen: der Empfänger steht so auf der Rechnung und lässt sich danach nicht mehr ändern. Ist eine UID eingetragen, aber nicht gültig geprüft, sagt die Rückfrage das;
    /// „Zurück und prüfen“ schließt nur den Dialog, die Eingaben bleiben, und der Fokus geht auf „UID prüfen“.
    /// </summary>
    private async Task<bool> ConfirmRecipientAsync(string name, string address, string vatId)
    {
        var notChecked = vatId.Length > 0 && ValidCheckFor(vatId) is null;
        var lines = new[] { name }.Concat(address.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            .Concat(vatId.Length == 0 ? [] : [T(TextKeys.Keys.Customers.Billing.VatId, new { vat = vatId })]);
        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Pos.View.Text14),
            T(notChecked ? TextKeys.Keys.Pos.Cash.RecipientConfirmUnchecked : TextKeys.Keys.Pos.Cash.RecipientConfirm, new { lines = string.Join('\n', lines) }),
            notChecked ? T(TextKeys.Keys.Pos.View.Text15) : T(TextKeys.Keys.Pos.View.Text16), IsDestructive: false, CancelText: notChecked ? T(TextKeys.Keys.Pos.View.Text17) : T(TextKeys.Keys.Pos.View.Text18), FocusCancel: notChecked)).ConfigureAwait(true);
        if (!answer.IsConfirmed && notChecked)
        {
            FocusTarget = CheckVatIdField;
        }

        return answer.IsConfirmed;
    }

    /// <summary>Rechnung zum Beleg drucken: am Bondrucker, wenn einer eingerichtet ist, sonst als A4 über den Druckdialog von Windows. Gedruckt wird nur auf Klick.</summary>
    [RelayCommand]
    private Task PrintInvoiceAsync(ReceiptViewModel? receipt)
    {
        if (receipt is null)
        {
            return Task.CompletedTask;
        }

        return HasPrinter || receipt.Document is null ? PrintReceiptAsync(receipt) : receipt.Document.PrintCommand.ExecuteAsync(null);
    }

    /// <summary>Rabatt in Prozent oder als Betrag an den Server; 0 oder leer nimmt ihn zurück. Steuer und Summe rechnet der Server neu.</summary>
    [RelayCommand]
    private async Task ApplyDiscountAsync()
    {
        if (Bill is null || DiscountLine is not { } line)
        {
            return;
        }

        var needsApproval = NeedsApproval;
        DiscountInputError = DiscountRequest() is null ? T(TextKeys.Keys.Pos.View.DiscountInputError, new { example = Money.Input(5.5m) }) : null;
        ApproverError = needsApproval && Approver is null ? T(TextKeys.Keys.Pos.View.ApproverError) : null;
        ApprovalPinError = needsApproval && ApprovalPin.Trim().Length < 4 ? T(TextKeys.Keys.Pos.View.ApprovalPinError) : null;
        if (DiscountInputError is not null || ApproverError is not null || ApprovalPinError is not null)
        {
            FocusTarget = DiscountInputError is not null ? (DiscountInPercent ? DiscountPercentField : DiscountAmountField)
                : ApproverError is not null ? ApproverField : ApprovalPinField;
            return;
        }

        var request = DiscountRequest()!;
        if (needsApproval)
        {
            if (Approvers.Count == 0)
            {
                await LoadApproversAsync().ConfigureAwait(true);
            }

            request = request with { Approval = new SupervisorApproval(Approver!.UserId, ApprovalPin.Trim()) };
        }

        var result = await _api.PutAsync<BillDto>($"api/pos/bills/{Bill.Id}/lines/{line.Line.Id}/discount", request).ConfigureAwait(true);
        ApprovalPin = "";
        if (result.Value is null)
        {
            if (needsApproval && result.Status == HttpStatusCode.Forbidden)
            {
                Error = null;
                ApprovalPinError = result.Error;
                FocusTarget = ApprovalPinField;
                return;
            }

            Error = result.Error;
            return;
        }

        DiscountLine = null;
        await ShowBillAsync(result).ConfigureAwait(true);
    }

    /// <summary>Freigabe-Personen am Standort der Kasse; geladen, sobald eine Freigabe nötig wird.</summary>
    private async Task LoadApproversAsync()
    {
        var result = await _api.GetAsync<List<QuickSwitchPerson>>($"api/pos/approvers?locationId={Register?.LocationId}").ConfigureAwait(true);
        Approvers.Clear();
        foreach (var person in result.Value ?? [])
        {
            Approvers.Add(person);
        }

        Approver ??= Approvers.FirstOrDefault();
    }

    /// <summary>
    /// Das Betragsfeld meldet jedes getippte Zeichen (Slice 130); die Freigebenden lädt das Tippen deshalb nur einmal, auch wenn die Antwort leer
    /// war. Ein neuer Rabatt (<see cref="EditDiscount"/>) und das Übernehmen (<see cref="ApplyDiscountAsync"/>) laden sie erneut.
    /// </summary>
    partial void OnDiscountInputChanged(string value)
    {
        DiscountInputError = null;
        LoadApproversOnce();
    }

    private void LoadApproversOnce()
    {
        if (NeedsApproval && Approvers.Count == 0 && _loadingApprovers is null)
        {
            _loadingApprovers = LoadApproversAsync();
        }
    }

    /// <summary>Rabatt der Eingabe in Prozent der Position, egal ob in Prozent oder als Betrag eingegeben.</summary>
    private decimal? DiscountRequestPercent() => DiscountInPercent
        ? DiscountPercentValue
        : DiscountGross > 0 && Money.ParseInput(DiscountInput) is { } amount ? amount * 100 / DiscountGross : null;

    private LineDiscountInput? DiscountRequest() => DiscountInPercent
        ? DiscountPercentValue is { } percent ? new LineDiscountInput(0, percent) : null
        : Money.ParseInput(DiscountInput) is { } amount ? new LineDiscountInput(amount) : null;

    [RelayCommand]
    private async Task RemoveLineAsync(BillLineItem line)
    {
        if (await CurrentLineAsync(line.Line).ConfigureAwait(true) is not { } current || Bill is null)
        {
            return;
        }

        if (IsSubstitute)
        {
            if (Bill.Lines.Count == 1)
            {
                await DiscardSubstituteBillAsync(Bill.Id).ConfigureAwait(true);
                return;
            }

            SetSubstituteBill([.. Bill.Lines.Where(l => l.Id != current.Id)], Bill.CustomerId, Bill.CustomerName);
            return;
        }

        var result = await _api.DeleteAsync<BillDto>($"api/pos/bills/{Bill.Id}/lines/{current.Id}").ConfigureAwait(true);
        await ShowBillAsync(result).ConfigureAwait(true);
    }

    [RelayCommand]
    private Task OpenBillAsync(BillDto bill) => ChooseFromListAsync(() => OpenBillByIdAsync(bill.Id));

    /// <summary>Offene Rechnung öffnen, wie ein Klick in der Liste; auch für „offene Rechnung …“ aus „KI und Hilfe“ (Ä319).</summary>
    public Task<bool> OpenBillByIdAsync(Guid billId)
    {
        var register = Register?.Id;
        void NotOpened() => Error = T(TextKeys.Keys.Pos.View.OpenAgain);
        // Als Schritt der Reihe: Was danach kommt, gehört auf die geöffnete Rechnung. Nach einem gescheiterten Scan hält der erste Klick an.
        return RunOnBillAsync(new(() => OrHaltAsync(() => ShowOpenBillAsync(billId), T(TextKeys.Keys.Pos.View.OpenAgain)), () => Register?.Id == register, NotOpened)
        {
            AnyBill = true,
            Failed = NotOpened,
        });
    }

    private async Task<bool> ShowOpenBillAsync(Guid billId)
    {
        if (Register is not { IsActive: true, OtherSite: false } selected || CardBlocks() || !await ReleaseSubstituteBillAsync().ConfigureAwait(true))
        {
            return false;
        }

        var result = await _api.GetAsync<BillDto>($"api/pos/bills/{billId}").ConfigureAwait(true);
        if (Register?.Id != selected.Id)
        {
            return false;
        }

        if (result.Value is { } bill)
        {
            var register = Registers.FirstOrDefault(item => item.Id == bill.RegisterId && item.IsActive && !item.OtherSite);
            if (register is null)
            {
                Error = T(TextKeys.Keys.Pos.View.Error18);
                return false;
            }

            Register = register;
        }

        if (!await ConfirmDiscardInvoiceInputAsync().ConfigureAwait(true))
        {
            return false;
        }

        Receipt = null;
        return await ShowBillAsync(result).ConfigureAwait(true);
    }

    /// <summary>„Verwerfen“ fragt nach (Rückfragedialog, Design-Brief 5.27).</summary>
    [RelayCommand]
    private async Task AskDiscardBillAsync()
    {
        if (Bill is null)
        {
            return;
        }

        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Pos.View.Text19),
            T(TextKeys.Keys.Pos.View.Text20), T(TextKeys.Keys.Common.Action.Discard))).ConfigureAwait(true);
        if (answer.IsConfirmed)
        {
            await DiscardBillAsync().ConfigureAwait(true);
        }
    }

    /// <summary>Rechnung verwerfen (nur ohne Zahlung); die Termine stehen danach wieder unter „Heute abzurechnen“.</summary>
    [RelayCommand]
    private async Task DiscardBillAsync()
    {
        if (Bill is not { } bill)
        {
            return;
        }

        // Sofort einreihen, den Stand erst im Schritt prüfen (T-527): Wer vorher auf die Reihe wartete, ließe einen Scan danach noch auf diese Rechnung.
        if (await RunOnBillAsync(new(() => HaltIfStillShownAsync(() => DiscardShownBillAsync(bill.Id), bill.Id), () => Register?.Id == bill.RegisterId, () => { })).ConfigureAwait(true))
        {
            await LoadDayAsync().ConfigureAwait(true);
        }
    }

    private async Task<bool> DiscardShownBillAsync(Guid billId)
    {
        if (Bill?.Id != billId || CardBlocks())
        {
            return false;
        }

        if (IsSubstitute)
        {
            await DiscardSubstituteBillAsync(billId).ConfigureAwait(true);
            return false;
        }

        return await DeleteBillAsync(billId).ConfigureAwait(true);
    }

    private async Task<bool> DeleteBillAsync(Guid billId)
    {
        var result = await _api.DeleteAsync<object>($"api/pos/bills/{billId}").ConfigureAwait(true);
        if (!result.Ok)
        {
            Error = result.Error;
            if (_openPayments.Recheck(billId, result.Error))
            {
                _ = CheckPaymentsAsync();
            }

            return false;
        }

        // Eine stehende Meldung (etwa die abgelehnte Zahlung) gehört zur Rechnung und geht mit ihr.
        Error = null;
        SetBill(null);
        return true;
    }

    /// <summary>Später weiterkassieren: die Rechnung bleibt offen in der Liste.</summary>
    [RelayCommand]
    private async Task ParkBillAsync()
    {
        var register = Register?.Id;
        // Wie beim Öffnen ein Schritt der Reihe (T-527): Was nach dem Klick gescannt wird, gehört auf die nächste Rechnung. Nach einem gescheiterten Scan hält der erste Klick an.
        if (await RunOnBillAsync(new(() => OrHaltAsync(() => Task.FromResult(ParkShownBill()), T(TextKeys.Keys.Pos.View.NotParked)), () => Register?.Id == register,
                () => { })).ConfigureAwait(true))
        {
            await LoadDayAsync().ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Ein Schritt, der die Rechnung wechselt: Nach einem gescheiterten Scan, oder wenn er selbst nicht geht, bleibt sie stehen, und die danach
    /// eingereihten Artikel kommen nicht auf sie (T-527).
    /// </summary>
    private async Task<bool> OrHaltAsync(Func<Task<bool>> change, string halted)
    {
        if (Scans.HasFailed)
        {
            Error = halted;
            Scans.Halt();
            return false;
        }

        return await HaltIfStillShownAsync(change, Bill?.Id).ConfigureAwait(true);
    }

    /// <summary>Bleibt alles, wie es war, weil der Schritt nicht ging (auch mit einer Ausnahme), kommt nichts Weiteres aus der Reihe auf sie.</summary>
    private async Task<bool> HaltIfStillShownAsync(Func<Task<bool>> change, Guid? shown)
    {
        var done = false;
        try
        {
            return done = await change().ConfigureAwait(true);
        }
        finally
        {
            if (!done && Bill?.Id == shown)
            {
                Scans.Halt();
            }
        }
    }

    private bool ParkShownBill()
    {
        if (CardBlocks())
        {
            return false;
        }

        // Eine Rechnung ohne Verbindung gibt es nur an diesem Gerät: geparkt wäre sie weg.
        if (IsSubstitute)
        {
            Error = T(TextKeys.Keys.Pos.View.Error19);
            return false;
        }

        Error = null;
        SetBill(null);
        return true;
    }

    /// <summary>Füllt den noch offenen Betrag in eine Zahlungsart (Schnellknopf „alles bar“, „alles Karte“).</summary>
    /// <summary>Genehmigtes Geld am Terminal darf nicht ohne Beleg bleiben (ADR 0010, 0034).</summary>
    private bool CardBlocks()
    {
        if (Payments.Any(p => p.IsLocked))
        {
            Error = T(TextKeys.Keys.Pos.View.Error20);
            return true;
        }

        return false;
    }

    /// <summary>Ein leeres, nicht gesperrtes Betragsfeld bekommt beim Fokus den offenen Rest; ein befülltes bleibt, bei Rest 0 bleibt es leer (Ä312); true, wenn ein Betrag eingetragen wurde.</summary>
    public bool PrefillRest(PaymentEntry entry)
    {
        if (entry.IsLocked || !string.IsNullOrWhiteSpace(entry.Amount) || !AmountsReadable)
        {
            return false;
        }

        var rest = RestFor(entry);
        if (rest <= 0)
        {
            return false;
        }

        entry.Amount = Money.Input(rest, Currency);
        return true;
    }

    [RelayCommand]
    private void FillRest(PaymentEntry entry)
    {
        if (entry.IsLocked || HasUnreadableAmount())
        {
            return;
        }

        entry.Amount = Money.Input(RestFor(entry), Currency);
    }

    /// <summary>Alle Beträge der Zahlzeilen und das Trinkgeld sind lesbar (leer zählt als lesbar).</summary>
    private bool AmountsReadable => Payments.All(p => Money.ParseInput(p.Amount) is not null) && Money.ParseInput(TipText) is not null;

    /// <summary>
    /// Ein unlesbarer Betrag ist nie 0 und damit nie „der ganze Rest“: Terminal, Sofortüberweisung, „Rest“ und das Trinkgeld aus dem Überschuss rechnen
    /// nur, wenn jede Zahlzeile und das Trinkgeld lesbar sind. Sonst steht die Meldung der Deckung („Betrag nicht lesbar“) als Fehler, nichts geht an
    /// den Server und kein Feld wird überschrieben.
    /// </summary>
    private bool HasUnreadableAmount()
    {
        if (AmountsReadable)
        {
            return false;
        }

        Error = T(TextKeys.Keys.Pos.View.CoverText);
        return true;
    }

    /// <summary>
    /// Der noch offene Betrag für diese Zeile: wie „Noch offen“, bei reiner Barzahlung abzüglich des Barzahlungsrabatts. Nur aufrufen, wenn
    /// <see cref="AmountsReadable"/> gilt.
    /// </summary>
    private decimal RestFor(PaymentEntry entry)
    {
        var others = Payments.Where(p => p != entry).Sum(p => Money.ParseInput(p.Amount) ?? 0);
        var cashOnly = entry.Method == PaymentMethod.Cash && others == 0;
        return Math.Max(0, (Bill?.Open ?? 0) + Math.Max(0, Tip) - (cashOnly ? Bill?.CashDiscount ?? 0 : 0) - others);
    }

    [RelayCommand(CanExecute = nameof(CanPayNow))]
    private async Task PayAsync()
    {
        // Die Felder bleiben bearbeitbar, während der Befehl läuft: Er prüft selbst, nicht nur seine Freigabe (CanPayNow).
        if (Bill is not { } bill || HasUnreadableAmount())
        {
            return;
        }

        // Scans während der Zahlung warten nur auf ihr Ergebnis, nicht auf Tagesliste, Bondruck und Bestand.
        using var payment = Scans.StartPayment((Register?.Id ?? Guid.Empty, bill.Id), () => Error);
        try
        {
            await PayAsync(bill, payment).ConfigureAwait(true);
        }
        catch (Exception error) when (!payment.IsEnded)
        {
            AppLog.Current.BillStepFailed(error);
            Error = T(TextKeys.Keys.Pos.View.PayFailed);
        }
    }

    private async Task PayAsync(BillDto bill, PaymentSignal payment)
    {
        if (IsSubstitute)
        {
            if (_api.IsOffline || (!await TakeOverBeforePayAsync().ConfigureAwait(true) && IsSubstitute && Bill is not null))
            {
                await IssueSubstituteAsync(Bill!, payment).ConfigureAwait(true);
            }

            return;
        }

        var payments = Payments
            .Select(p => (Entry: p, Amount: Money.ParseInput(p.Amount) ?? 0))
            .Where(p => p.Amount > 0)
            .Select(p => new PaymentInput(p.Entry.Method, p.Amount, p.Entry.IsVoucher ? p.Entry.VoucherCode.Trim() : null, null,
                p.Entry.IsApproved ? p.Entry.CardPayment!.Id : null))
            .ToList();
        Busy = true;
        Error = null;
        // Vor dem Warten festhalten: Ein Kassenwechsel währenddessen leert das Trinkgeld.
        var tip = Math.Max(0, Tip);
        var open = StartPaymentRecord(bill, payments, tip);
        var attempt = open.Attempt;
        ApiResult<ReceiptDto> result;
        try
        {
            result = await _api.PostAsync<ReceiptDto>($"api/pos/bills/{bill.Id}/checkout", new CheckoutRequest(null, payments, tip)).ConfigureAwait(true);
        }
        catch (Exception)
        {
            _openPayments.Unclear(open, attempt);
            throw;
        }
        finally
        {
            Busy = false;
        }

        // Hat inzwischen eine andere Kassa übernommen oder neu versucht, zählt nur, was der Server über die Rechnung sagt.
        var replaced = _openPayments.Desk != this || open.Attempt != attempt;
        if (result.Value is null)
        {
            // Ohne Antwort kann die Zahlung gebucht sein (T-519): kein „gescheitert“, sondern offen, bis der Stand bekannt ist.
            var outage = IsOutage(result.Status);
            if (!outage)
            {
                Error = result.Error;
            }

            if (outage)
            {
                _openPayments.Unclear(open, attempt);
            }
            else if (open.Attempt == attempt)
            {
                open.Rejection = result.Error;
                _openPayments.Rejected(open);
            }

            if (!outage || replaced)
            {
                _ = CheckAtDeskAsync();
            }

            return;
        }

        if (replaced)
        {
            payment.Paid();
            _openPayments.Unclear(open, attempt);
            _ = CheckAtDeskAsync();
            // Gedruckt wird auch dann: Der Gast wartet auf seinen Beleg.
            await PrintAutomaticallyAsync(result.Value.Id).ConfigureAwait(true);
            return;
        }

        _openPayments.Remove(open);

        // An einer anderen Kasse steht inzwischen vielleicht die nächste Rechnung; sie bleibt stehen.
        if (Bill?.Id == bill.Id)
        {
            SetBill(null);
        }

        if (Bill is null && Register?.Id == bill.RegisterId)
        {
            Receipt = ReceiptFor(result.Value, copy: false);
            BeginPaidSale(result.Value.Id);
        }
        else
        {
            var country = Registers.FirstOrDefault(r => r.Id == bill.RegisterId)?.Country ?? FiscalCountry.AT;
            _openPayments.AddPaid(T(TextKeys.Keys.Pos.View.PaidElsewhere, new
            {
                amount = Money.Format(result.Value.Total + result.Value.Tip, Money.CurrencyOf(country)),
                number = result.Value.Number,
                change = Money.Format(result.Value.Change, Money.CurrencyOf(country)),
            }));
        }

        payment.Paid();
        await LoadDayAsync().ConfigureAwait(true);
        await PrintAutomaticallyAsync(result.Value.Id).ConfigureAwait(true);
        await ReloadStockAsync().ConfigureAwait(true);
    }

    private Task PrintAutomaticallyAsync(Guid receiptId) => _settings.Load().PrintAutomatically ? PrintAsync(receiptId) : Task.CompletedTask;

    [RelayCommand]
    private Task PrintReceiptAsync(ReceiptViewModel? receipt) =>
        receipt is null ? Task.CompletedTask : receipt.IsSubstitute ? PrintSubstituteAsync(receipt.Receipt) : PrintAsync(receipt.Receipt.Id, receipt.IsCopy);

    /// <summary>Beleg als ESC/POS vom Server holen und an den Bondrucker schicken; ohne Drucker passiert nichts.</summary>
    public async Task PrintAsync(Guid receiptId, bool copy = false)
    {
        var settings = _settings.Load();
        if (string.IsNullOrWhiteSpace(settings.PrinterAddress))
        {
            ShowPrintText(null, null);
            return;
        }

        ShowPrintText(receiptId, T(TextKeys.Keys.Common.State.Printing));
        var copyQuery = copy ? "&copy=true" : "";
        var data = await _api.GetBytesAsync($"api/pos/receipts/{receiptId}/print?format=EscPos&width={settings.PrinterWidth}{copyQuery}").ConfigureAwait(true);
        if (data.Value is null)
        {
            FinishPrintText(receiptId, T(TextKeys.Keys.Pos.View.PrintText3, new { error = data.Error }));
            return;
        }

        FinishPrintText(receiptId, await AppLog.Current.WatchPrintAsync("Bondrucker", _printer(settings.PrinterAddress).PrintAsync(data.Value, CancellationToken.None))
            .ConfigureAwait(true) is { } error
            ? T(TextKeys.Keys.Pos.View.PrintText4, new { error })
            : T(TextKeys.Keys.Pos.View.PrintText5));
    }

    /// <summary>Beleg, zu dem <see cref="PrintText"/> gehört; die Meldung steht nie bei einem anderen Beleg.</summary>
    private Guid? _printTextReceiptId;

    private void ShowPrintText(Guid? receiptId, string? text)
    {
        _printTextReceiptId = receiptId;
        PrintText = text;
    }

    /// <summary>Ergebnis eines Drucks: Wird inzwischen ein anderer Beleg gezeigt, entfällt es.</summary>
    private void FinishPrintText(Guid receiptId, string text)
    {
        if (_printTextReceiptId == receiptId)
        {
            PrintText = text;
        }
    }

    private void ClearPrintTextUnless(Guid? shownReceiptId)
    {
        if (shownReceiptId is { } shown && shown != _printTextReceiptId)
        {
            ShowPrintText(null, null);
        }
    }

    /// <summary>Für Wege von außen (Shell): wahr, wenn nichts zu verlieren ist oder der Nutzer „Verwerfen“ wählt; dann ist die Erfassung beendet.</summary>
    public async Task<bool> ConfirmLeaveInvoiceAsync()
    {
        if (!await ConfirmDiscardInvoiceInputAsync().ConfigureAwait(true))
        {
            return false;
        }

        CancelInvoice();
        return true;
    }

    [RelayCommand]
    private async Task CloseReceiptAsync()
    {
        if (await ConfirmDiscardInvoiceInputAsync().ConfigureAwait(true))
        {
            Receipt = null;
        }
    }

    partial void OnReceiptChanged(ReceiptViewModel? value)
    {
        IsDayListOpen = false;
        ClearPrintTextUnless(value?.Receipt.Id);
        if (value?.Receipt.Id != _paidReceiptId)
        {
            EndPaidSale();
        }

        if (IsCheckout)
        {
            CancelInvoiceUnless(value?.Receipt.Id);
        }
    }

    /// <summary>Beleg mit Knopfblock „Drucken · PDF speichern · Per Mail senden“ (ADR 0092); der Nachdruck aus der Belegliste trägt „Kopie“.</summary>
    internal ReceiptViewModel ReceiptFor(ReceiptDto receipt, bool copy) => new(receipt, Zone, Register?.Country ?? FiscalCountry.AT, OwnerLevel, Translator)
    {
        IsCopy = copy,
        InvoiceNotice = receipt.Id == _invoiceIssuedId ? _invoiceIssuedText : null,
        Document = new DocumentActionsViewModel(ReceiptDocumentSource(receipt, copy, Translator), _api, Dialogs, translator: Translator) { ShowToast = ShowToast, Sent = () => _ = ReloadReceiptAfterSendingAsync(receipt.Id) },
        VoucherDocuments = [.. receipt.IssuedVouchers.Select(v => new VoucherDocumentItem(
            T(TextKeys.Keys.Pos.View.VoucherDocumentItemLabel, new { code = v.Code }), new DocumentActionsViewModel(VoucherDocumentSource(v, Translator), _api, Dialogs, translator: Translator) { ShowToast = ShowToast },
            handOver: item => HandOverVoucherAsync(v, item)))],
    };

    /// <summary>Nach dem Senden steht der Vermerk „Per Mail gesendet …“ gleich unter dem Beleg, in der Liste „Belege“ wie nach dem Kassieren.</summary>
    internal async Task ReloadReceiptAfterSendingAsync(Guid receiptId)
    {
        if (SelectedReceiptItem?.Receipt.Id == receiptId)
        {
            await LoadReceiptsAsync(receiptId).ConfigureAwait(true);
            return;
        }

        if (Receipt?.Receipt is not { } shown || shown.Id != receiptId || Register is not { } register)
        {
            return;
        }

        var result = await _api.GetAsync<List<ReceiptDto>>($"api/pos/registers/{register.Id}/receipts?q={shown.Number}").ConfigureAwait(true);
        if (result.Value?.FirstOrDefault(r => r.Id == receiptId) is { } fresh && Receipt?.Receipt.Id == receiptId)
        {
            Receipt = ReceiptFor(fresh, copy: false);
        }
    }

    /// <summary>
    /// Pfade des Geschenk-PDFs eines Gutscheins (PDF-Ausgaben E): Drucken, Speichern und Senden an den Käufer oder eine eingetippte Adresse. Ein geöffneter Druckdialog wird vermerkt (<c>…/printed</c>),
    /// damit die Gutscheinliste „Zum Drucken geöffnet am …“ zeigt (ADR 0101).
    /// </summary>
    internal static DocumentSource VoucherDocumentSource(VoucherDto voucher, ITranslator? translator = null) =>
        new((translator ?? Translations.German).Translate(TextKeys.Keys.Pos.Voucher.DocumentTitle, new { code = voucher.Code }), $"api/pos/vouchers/{voucher.Id}/pdf", $"api/pos/vouchers/{voucher.Id}/send", PrintedPath: $"api/pos/vouchers/{voucher.Id}/printed");

    /// <summary>„Übergeben“: vermerkt, dass der Gutschein persönlich ausgehändigt wurde (<c>…/handed-over</c>); die Gutscheinliste zeigt „Übergeben am …“.</summary>
    private async Task HandOverVoucherAsync(VoucherDto voucher, VoucherDocumentItem item)
    {
        var result = await _api.PostAsync<object>($"api/pos/vouchers/{voucher.Id}/handed-over", null).ConfigureAwait(true);
        if (result.Ok)
        {
            // Die Bestätigung steht in der Zeile des Gutscheins; ein Toast läge unten mittig über den Knöpfen der Zeile (T-297).
            item.HandedOverText = T(TextKeys.Keys.Pos.View.ShowToast, new { code = voucher.Code });
        }
        else
        {
            Error = result.Error;
        }
    }

    /// <summary>Pfade des Beleg-PDFs: A4 als Standard („A4 drucken“, weil „Drucken“ der Bondrucker ist), Bon-Format im Menü, Versand an den Gast.</summary>
    internal static DocumentSource ReceiptDocumentSource(ReceiptDto receipt, bool copy, ITranslator? translator = null)
    {
        var copyQuery = copy ? "copy=true" : null;
        return new DocumentSource(ReceiptViewModel.TitleOf(receipt, translator), WithQuery($"api/pos/receipts/{receipt.Id}/pdf", copyQuery), $"api/pos/receipts/{receipt.Id}/send",
            AlternativePdfPath: WithQuery($"api/pos/receipts/{receipt.Id}/pdf", "format=Receipt", copyQuery), PrintLabel: (translator ?? Translations.German).Translate(TextKeys.Keys.Pos.Paper.PrintA4));

        static string WithQuery(string path, params string?[] query) =>
            string.Join('&', query.Where(q => q is not null)) is { Length: > 0 } joined ? $"{path}?{joined}" : path;
    }

    private bool CanPayNow() => CanPay && !Busy && !IsScanning;

    private async Task<bool> ShowBillAsync(ApiResult<BillDto> result)
    {
        if (result.Value is null)
        {
            Error = result.Error;
            return false;
        }

        if (Register is not { IsActive: true, OtherSite: false } register || result.Value.RegisterId != register.Id)
        {
            return false;
        }

        Error = null;
        SetBill(result.Value);
        Settle(result.Value);
        try
        {
            await LoadDayAsync().ConfigureAwait(true);
        }
        catch (Exception error)
        {
            // Die Buchung steht; nur die Liste ist nicht neu.
            AppLog.Current.BillStepFailed(error);
        }

        return true;
    }

    private void SetBill(BillDto? bill)
    {
        if (bill?.Id != Bill?.Id)
        {
            TipText = "";
            TakenOverNotice = null;
            QueuedCheckIns = [];
        }

        if (bill is null)
        {
            IsSubstitute = false;
            QueuedCheckIns = [];
            _newBillId = null;
            _substituteArticles.Clear();
            _substituteDeposits.Clear();
        }

        if (Bill is not null && bill?.Id != Bill.Id)
        {
            ArticlePanel.ClearSearchError();
        }

        var changed = ChangedLine(Bill, bill);
        var sameBill = bill is not null && bill.Id == Bill?.Id;
        _announcedVoucherIndex = 0;
        Bill = bill;
        DiscountLine = null;
        Lines.Clear();
        ArticlePanel.SetBillLines(bill?.Lines ?? []);
        LineAnnouncement = changed is null ? null : T(TextKeys.Keys.Pos.ArticlePanel.LineAnnouncement, new { name = changed.Description, quantity = changed.Quantity });
        foreach (var line in bill?.Lines ?? [])
        {
            // Mit dem Leerzeichen am Ende, damit der Name ohne Menge bündig beginnt
            var quantity = line.Quantity > 1 ? $"{line.Quantity}\u00a0× " : "";
            // Ohne Verbindung kennt das Gerät den Steuersatz nicht; ihn setzt die Kasse bei der Nacherfassung.
            var rate = T(TextKeys.Keys.Pos.Bill.VatRate, new { percent = $"{line.TaxPercent:0.#}" });
            var tax = IsSubstitute ? T(TextKeys.Keys.Pos.Paper.InclusiveTax)
                : line.Discount > 0 ? T(TextKeys.Keys.Pos.Paper.TaxWithDiscount, new { percent = $"{line.TaxPercent:0.#}", discount = line.DiscountNote ?? T(TextKeys.Keys.Pos.Paper.Discount), amount = Format(line.Discount) })
                : line.Kind == BillLineKind.Article ? T(TextKeys.Keys.Pos.ArticlePanel.UnitPriceTax, new { price = Format(line.UnitPrice), tax = rate })
                : rate;
            Lines.Add(new BillLineItem(line.Description, quantity, Format(line.Amount), tax, line) { IsLastChanged = line.Id == changed?.Id, RemoveHint = T(TextKeys.Keys.Pos.ArticlePanel.RemoveHint) });
        }

        // Läuft am Terminal eine Zahlung oder ist sie genehmigt, bleibt sie bei derselben Rechnung stehen: Eine neue Position ließe sonst genehmigtes Geld ohne Beleg zurück (T-507).
        foreach (var payment in Payments.Where(p => !(sameBill && p.IsLocked)))
        {
            payment.CardPayment = null;
            payment.Transfer = null;
            payment.Amount = "";
            payment.VoucherCode = "";
            payment.HasAnnouncedVoucher = bill?.AnnouncedVoucherIds is { Count: > 0 };
            if (payment.Method == PaymentMethod.Treatwell)
            {
                // Vorgeschlagen: der vorab bezahlte Betrag; die Rezeption kann ihn ändern oder leeren.
                payment.IsOffered = bill is { PlatformPrepaid: > 0 };
                if (bill is { PlatformPrepaid: > 0 })
                {
                    payment.Amount = Money.Input(Math.Min(bill.PlatformPrepaid, bill.Open), Currency);
                }
            }
        }

        UpdateCover();
        AttachCard(bill);
    }

    /// <summary>
    /// Die Zeile, die in derselben Rechnung neu ist oder eine andere Menge hat (Hinzufügen, Zusammenführen, Mengenänderung); bei einer anderen Rechnung,
    /// beim Entfernen und bei unverändertem Stand keine.
    /// </summary>
    private static BillLineDto? ChangedLine(BillDto? before, BillDto? after)
    {
        if (before is null || after is null || before.Id != after.Id)
        {
            return null;
        }

        var quantities = before.Lines.ToDictionary(l => l.Id, l => l.Quantity);
        return after.Lines.LastOrDefault(l => !quantities.TryGetValue(l.Id, out var quantity) || quantity != l.Quantity);
    }

    /// <summary>Menge einer Artikelzeile um eins erhöhen.</summary>
    [RelayCommand]
    private Task IncreaseAsync(BillLineItem line) => line.CanIncrease ? SetQuantityAsync(line, line.Line.Quantity + 1) : Task.CompletedTask;

    /// <summary>Menge einer Artikelzeile um eins verringern (nicht unter 1; dafür gibt es das Kreuz).</summary>
    [RelayCommand]
    private Task DecreaseAsync(BillLineItem line) => line.CanDecrease ? SetQuantityAsync(line, line.Line.Quantity - 1) : Task.CompletedTask;

    private async Task SetQuantityAsync(BillLineItem line, int quantity)
    {
        if (await CurrentLineAsync(line.Line).ConfigureAwait(true) is not { } current || Bill is null)
        {
            return;
        }

        if (IsSubstitute)
        {
            SetSubstituteQuantity(current, quantity);
            return;
        }

        var result = await _api.PutAsync<BillDto>($"api/pos/bills/{Bill.Id}/lines/{current.Id}/quantity", new LineQuantityInput(quantity)).ConfigureAwait(true);
        await ShowBillAsync(result).ConfigureAwait(true);
    }

    /// <summary>Wie viel ist gedeckt, wie viel Rückgeld; bezahlt werden kann erst, wenn alles gedeckt ist; ist nichts mehr offen, ohne Zahlung.</summary>
    private void UpdateCover()
    {
        if (Bill is null)
        {
            CoverText = "";
            ChangeText = "";
            HasNonCashSurplus = false;
            CanPay = false;
            return;
        }

        var open = Bill.Open;
        var amounts = Payments.Select(p => (p.Method, Amount: Money.ParseInput(p.Amount))).ToList();
        var tip = string.IsNullOrWhiteSpace(TipText) ? 0 : Money.ParseInput(TipText);
        if (amounts.Any(a => a.Amount is null) || tip is null or < 0)
        {
            CoverText = T(TextKeys.Keys.Pos.View.CoverText);
            ChangeText = "";
            HasNonCashSurplus = false;
            CanPay = false;
            return;
        }

        // Alles ist wieder lesbar: Die Meldung von HasUnreadableAmount geht zurück, eine andere bleibt stehen.
        if (Error == T(TextKeys.Keys.Pos.View.CoverText))
        {
            Error = null;
        }

        var cardWaiting = Payments.Any(p => p.IsWaiting);
        // Anzahlungen decken den ganzen Preis: Der Beleg entsteht ohne Zahlung. Zeilen ohne Betrag nimmt der Server nicht auf einen Beleg.
        if (Bill.Open == 0 && Bill.Lines.Any(l => l.Amount > l.PaidAmount))
        {
            var entered = amounts.Sum(a => a.Amount!.Value);
            CoverText = tip > 0 ? T(TextKeys.Keys.Pos.Cash.TipNeedsOpen)
                : entered > 0 ? T(TextKeys.Keys.Pos.Cash.TooMuch, new { amount = Format(entered) })
                : T(TextKeys.Keys.Pos.Cash.NothingOpen);
            ChangeText = "";
            HasNonCashSurplus = false;
            CanPay = tip == 0 && amounts.All(a => a.Amount == 0) && !cardWaiting;
            return;
        }

        var cash = amounts.Where(a => a.Method == PaymentMethod.Cash).Sum(a => a.Amount!.Value);
        var other = amounts.Where(a => a.Method != PaymentMethod.Cash).Sum(a => a.Amount!.Value);
        // Nur bar bezahlt: der Barzahlungsrabatt des Spas geht ab (der Server rechnet ihn als eigene Belegzeile).
        if (other == 0 && cash > 0 && Bill is { CashDiscount: > 0 } bill)
        {
            open -= bill.CashDiscount;
        }

        // Trinkgeld kommt zum offenen Betrag dazu; unbar darf genau um das Trinkgeld höher sein, bar gibt es darüber Rückgeld.
        HasNonCashSurplus = open > 0 && other > open + tip.Value;
        var due = open;
        open += tip.Value;
        var rest = open - other - cash;
        var change = cash > 0 ? cash - Math.Max(0, open - other) : 0;
        CoverText = rest > 0 ? T(TextKeys.Keys.Pos.Cash.StillOpen, new { amount = Format(rest) })
            : tip.Value > 0 ? T(TextKeys.Keys.Pos.Cash.CoveredWithTip, new { amount = Format(tip.Value) })
            : HasNonCashSurplus ? T(TextKeys.Keys.Pos.Cash.TooMuch, new { amount = Format(other - open) })
            : T(TextKeys.Keys.Pos.View.CoverText2);
        ChangeText = change > 0 ? T(TextKeys.Keys.Pos.Cash.Change, new { amount = Format(change) }) : "";
        var vouchersComplete = Payments.Where(p => p.IsVoucher && (Money.ParseInput(p.Amount) ?? 0) > 0).All(p => p.VoucherCode.Trim().Length > 0);
        CanPay = due > 0 && rest <= 0 && other <= open && vouchersComplete && !cardWaiting;
    }
}

/// <summary>Zeile auf dem Beleg: Text links, Betrag rechts.</summary>
public sealed record ReceiptRow(string Label, string Value);

/// <summary>Ein Gutschein des Belegs mit seinem Knopfblock und dem Knopf „Übergeben“ (Vermerk für die Gutscheinliste); <see cref="Label"/> nennt den Code.</summary>
public sealed partial class VoucherDocumentItem : ObservableObject
{
    public VoucherDocumentItem(string label, DocumentActionsViewModel document, Func<VoucherDocumentItem, Task> handOver)
    {
        Label = label;
        Document = document;
        HandOverCommand = new AsyncRelayCommand(() => handOver(this));
    }

    public string Label { get; }

    public DocumentActionsViewModel Document { get; }

    public IAsyncRelayCommand HandOverCommand { get; }

    /// <summary>Bestätigung nach „Übergeben“, steht in der Zeile; <see langword="null"/> solange nichts vermerkt ist.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHandedOver), nameof(CanHandOver))]
    private string? _handedOverText;

    public bool IsHandedOver => HandedOverText is not null;

    public bool CanHandOver => HandedOverText is null;
}

/// <summary>
/// Signierter Beleg zum Anzeigen nach dem Bezahlen. <paramref name="ownerLevel"/>: Inhaber und Manager; nur sie stornieren einen Anzahlungsbeleg (ADR 0073, Ä51).
/// </summary>
public sealed class ReceiptViewModel(ReceiptDto receipt, TimeZoneInfo zone, FiscalCountry country, bool ownerLevel = false, ITranslator? translator = null)
{
    private string T(string key, object? values = null) => (translator ?? Translations.German).Translate(key, values);

    /// <summary>Überschrift auf Übungsbelegen; wie alles auf dem Beleg immer deutsch, nicht in der Oberflächensprache (ADR 0112, Punkt 9).</summary>
    public static string PracticeLabel => Translations.German.Translate(TextKeys.Keys.Pos.Paper.PracticeLabel);

    public ReceiptDto Receipt { get; } = receipt;

    public bool IsPractice => Receipt.IsPractice;

    /// <summary>Nachdruck aus der Belegliste: PDF und Bon tragen den Vermerk „Kopie“.</summary>
    public bool IsCopy { get; init; }

    /// <summary>Knopfblock „Drucken · PDF speichern · Per Mail senden“ (ADR 0092); null in Masken ohne Knopfblock.</summary>
    public DocumentActionsViewModel? Document { get; init; }

    /// <summary>„Rechnung Nr. … ausgestellt an …“ nach dem Übernehmen des Empfängers; steht dort, wo vorher der Einstieg stand.</summary>
    public string? InvoiceNotice { get; init; }

    public bool HasInvoiceNotice => InvoiceNotice is not null;

    /// <summary>Je mit diesem Beleg verkauftem Gutschein ein Knopfblock für das Geschenk-PDF (PDF-Ausgaben E, ADR 0092).</summary>
    public IReadOnlyList<VoucherDocumentItem> VoucherDocuments { get; init; } = [];

    /// <summary>Vermerke „Per Mail gesendet an … am … von …“, damit die Rezeption Doppelsendungen sieht.</summary>
    public IReadOnlyList<string> SentMailLines => Receipt.SentMails is { } sent
        ? [.. sent.Select(m => T(m.SentBy is null ? TextKeys.Keys.Pos.Paper.SentByMail : TextKeys.Keys.Pos.Paper.SentByMailFrom,
            new { to = m.To, at = LocationFormats.DateTime(DayLayout.Local(m.SentAt, zone)), by = m.SentBy ?? "" }))]
        : [];

    public bool HasSentMails => SentMailLines.Count > 0;

    private string Format(decimal amount) => LocationFormats.Money(amount, Money.CurrencyOf(country));

    public string Title => TitleOf(Receipt, translator);

    /// <summary>Ersatzbeleg (ADR 0096): ohne Verbindung am Gerät ausgegeben, noch ohne Nummer der Kasse und ohne Signatur.</summary>
    public bool IsSubstitute => Receipt is { Number: 0, SubstituteNumber: not null };

    /// <summary>Hinweis ohne Bondrucker; beim Ersatzbeleg entsteht die Zweitschrift dann von Hand (§ 17 RKSV, T-397).</summary>
    public string NoPrinterHint => IsSubstitute ? T(TextKeys.Keys.Pos.Substitute.NoPrinter) : T(TextKeys.Keys.Pos.View.NoPrinterHint);

    /// <summary>„Nacherfassung zu Ersatzbeleg E-… vom 16.11.2026 10:42“ auf dem nacherfassten Beleg, sonst null.</summary>
    public string? SubstituteNote => Receipt is { Number: > 0, SubstituteNumber: { } number, SubstituteIssuedAt: { } at }
        ? T(TextKeys.Keys.Pos.Paper.RecordedLater, new { number, at = LocationFormats.DateTime(DayLayout.Local(at, zone)) })
        : null;

    public static string TitleOf(ReceiptDto receipt, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        return receipt.Kind switch
        {
            ReceiptKind.Sale when receipt is { Number: 0, SubstituteNumber: { } substitute } => texts.Translate(TextKeys.Keys.Pos.Paper.Title.Substitute, new { number = substitute }),
            ReceiptKind.Void => texts.Translate(TextKeys.Keys.Pos.Paper.Title.Voided, new { number = receipt.Number }),
            ReceiptKind.Sale when receipt.Recipient is not null => texts.Translate(TextKeys.Keys.Pos.Paper.Title.Invoice, new { register = RegisterCodes.DocumentPrefix(receipt.RegisterCode, receipt.FiscalId), number = receipt.Number }),
            ReceiptKind.Sale => texts.Translate(TextKeys.Keys.Pos.Paper.Title.Sale, new { number = receipt.Number }),
            _ => texts.Translate(TextKeys.Keys.Pos.Paper.Title.Special, new { kind = KindText(receipt.Kind, texts), number = receipt.Number }),
        };
    }

    /// <summary>Bezeichnung der RKSV-Sonderbelege (Start-, Monats-, Jahres-, Null- und Schlussbeleg), wie sie auch auf Bon und PDF heißen.</summary>
    public static string KindText(ReceiptKind kind, ITranslator? translator = null) => (translator ?? Translations.German).Translate(kind switch
    {
        ReceiptKind.Start => TextKeys.Keys.Pos.Receipts.Kind.Start,
        ReceiptKind.Monthly => TextKeys.Keys.Pos.Receipts.Kind.Monthly,
        ReceiptKind.Yearly => TextKeys.Keys.Pos.Receipts.Kind.Yearly,
        ReceiptKind.Null => TextKeys.Keys.Pos.Receipts.Kind.Null,
        _ => TextKeys.Keys.Pos.Receipts.Kind.Closing,
    });

    /// <summary>Rechnungsempfänger (Firmenkunden): einmal je Beleg, danach druckt der Beleg als Rechnung.</summary>
    public bool HasRecipient => Receipt.Recipient is not null;

    public IReadOnlyList<string> RecipientLines => Receipt.Recipient is { } r ? RecipientText.AddressLines(r) : [];

    /// <summary>Nachweis der UID-Prüfung unter der UID-Zeile (wie auf dem Ausdruck), leer ohne gültigen Nachweis.</summary>
    public IReadOnlyList<string> RecipientProofLines => RecipientText.ProofLines(Receipt.RecipientVatCheck, zone);

    /// <summary>Hinweis unter dem Belegpapier, nicht auf dem Ausdruck: Der Empfänger hat eine UID, ohne gültigen Nachweis der Prüfung.</summary>
    public bool VatIdUnverified => RecipientText.VatIdUnverified(Receipt);

    /// <summary>Empfänger lässt sich nur zu einem nicht stornierten Verkaufsbeleg ergänzen, und nur einmal.</summary>
    public bool CanAddRecipient => Receipt.Kind == ReceiptKind.Sale && !IsVoided && !HasRecipient && !IsSubstitute;

    /// <summary>Über der Kleinbetragsgrenze braucht eine Rechnung an ein Unternehmen den Empfänger (AT 400 €, DE 250 €, CH 400 CHF).</summary>
    public string? InvoiceHint => CanAddRecipient && Receipt.SmallInvoiceLimit is { } limit && Receipt.Total > limit
        ? T(TextKeys.Keys.Pos.Paper.InvoiceHint, new { limit = Format(limit) })
        : null;

    /// <summary>Unternehmensangaben des Standorts, soweit sie nicht schon im Belegkopf stehen.</summary>
    public IReadOnlyList<string> CompanyLines => Receipt.Company is { } c
        ? [.. new[]
            {
                c.LegalName,
                c.VatId is { } vat ? Translations.German.Translate(TextKeys.Keys.Customers.Billing.VatId, new { vat }) : null,
                c.CompanyRegisterNumber is { } fn ? string.Join(", ", new[] { fn, c.CompanyRegisterCourt }.Where(x => !string.IsNullOrWhiteSpace(x))) : null,
            }
            .Where(l => !string.IsNullOrWhiteSpace(l) && !Receipt.ReceiptHeader.Contains(l, StringComparison.OrdinalIgnoreCase))
            .Select(l => l!)]
        : [];

    public bool IsVoid => Receipt.Kind == ReceiptKind.Void;

    /// <summary>Dieser Beleg wurde storniert (es gibt einen Stornobeleg dazu).</summary>
    public bool IsVoided => Receipt.VoidedByReceiptId is not null;

    public bool CanVoid => Receipt.Kind == ReceiptKind.Sale && !IsVoided && !IsSubstitute;

    /// <summary>Ein Anzahlungsbeleg lässt sich nur als Inhaber oder Manager stornieren; der Server lehnt es sonst mit 403 ab.</summary>
    public bool VoidBlockedByRole => Receipt.IsDepositReceipt && !ownerLevel;

    public string? VoidReason => Receipt.VoidReason is { } reason ? $"Storno: {reason}" : null;

    public string Subtitle => $"{T(TextKeys.Keys.Pos.Paper.Register, new { code = Receipt.RegisterCode })} · {LocationFormats.DateTime(DayLayout.Local(Receipt.IssuedAt, zone))}";

    public IReadOnlyList<string> Header => Receipt.ReceiptHeader.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    /// Positionen wie auf dem gedruckten Beleg: mit Rabatt (auch einer Aktion) der Preis davor und darunter die Zeile mit dem Namen des Rabatts,
    /// damit die Spalte weiter die Summe ergibt.
    /// </summary>
    public IReadOnlyList<ReceiptRow> Lines => Receipt.Lines
        .SelectMany(l =>
        {
            var row = new ReceiptRow(l.Quantity > 1 ? $"{l.Quantity} × {l.Description}" : l.Description, Format(l.Amount + l.Discount));
            return l.Discount == 0 ? [row] : new[] { row, new ReceiptRow($"   {l.DiscountNote ?? T(TextKeys.Keys.Pos.Paper.Discount)}", l.Discount > 0 ? $"−{Format(l.Discount)}" : Format(-l.Discount)) };
        })
        .ToList();

    public IReadOnlyList<ReceiptRow> Taxes => Receipt.Taxes
        .Select(t => new ReceiptRow(T(TextKeys.Keys.Pos.Paper.TaxOf, new { percent = LocationFormats.Number(t.Percent, "0.#"), net = Format(t.Net) }), Format(t.Tax)))
        .ToList();

    /// <summary>Zahlungen des Belegs; Trinkgeld steht davor als eigene Zeile, weil es in den Zahlungen enthalten, aber kein Umsatz ist (ADR 0095).</summary>
    public IReadOnlyList<ReceiptRow> Payments => (Receipt.Tip != 0 ? new[] { new ReceiptRow(T(TextKeys.Keys.Pos.Paper.Tip), Format(Receipt.Tip)) } : [])
        .Concat(Receipt.Payments.Select(p => new ReceiptRow(p.VoucherCode is { } code ? T(TextKeys.Keys.Pos.Paper.Voucher, new { code }) : Money.MethodText(p.Method), Format(p.Amount))))
        .ToList();

    /// <summary>Mit diesem Beleg ausgestellte Gutscheine: Code zum Mitgeben an den Gast, darunter das Ablaufdatum, falls gesetzt.</summary>
    public IReadOnlyList<ReceiptRow> Vouchers => Receipt.IssuedVouchers
        .SelectMany(v =>
        {
            var row = new ReceiptRow(v.Kind == VoucherKind.SinglePurpose ? T(TextKeys.Keys.Pos.Paper.VoucherTreatment, new { code = v.Code }) : T(TextKeys.Keys.Pos.Paper.Voucher, new { code = v.Code }), Format(v.InitialValue));
            return v.ValidUntil is { } until ? new[] { row, new ReceiptRow($"   {T(TextKeys.Keys.Pos.Paper.RedeemUntil, new { until = LocationFormats.Date(until) })}", "") } : [row];
        })
        .ToList();

    public bool HasVouchers => Receipt.IssuedVouchers.Count > 0;

    public string Total => Format(Receipt.Total);

    public string? Change => Receipt.Change > 0 ? Format(Receipt.Change) : null;

    public bool HasChange => Receipt.Change > 0;

    public bool HasPracticeSignature => IsPractice && !IsSubstitute && !SignatureFailed && Receipt.FiscalCode is not null;

    /// <summary>Ohne funktionierende Signatureinrichtung muss der Beleg den Hinweis tragen (RKSV, KassenSichV).</summary>
    public string SignatureText => IsSubstitute ? T(TextKeys.Keys.Pos.Paper.Signature.Substitute)
        : Receipt.SignatureDeviceFailed
        ? T(TextKeys.Keys.Pos.Paper.Signature.DeviceFailed)
        : Receipt.FiscalCode is null ? T(TextKeys.Keys.Pos.Paper.Signature.NotRequired)
        : HasPracticeSignature ? T(TextKeys.Keys.Pos.Paper.Signature.Test)
        : country == FiscalCountry.DE ? T(TextKeys.Keys.Pos.Paper.Signature.Tse) : T(TextKeys.Keys.Pos.Paper.Signature.Rksv);

    public bool SignatureFailed => Receipt.SignatureDeviceFailed;

    /// <summary>Kassen-ID am Ende des Belegs; ältere Kassen und Ersatzbelege haben nur den Kurznamen im Kopf.</summary>
    public string? FiscalIdText => Receipt.FiscalId is { } id && id != Receipt.RegisterCode ? T(TextKeys.Keys.Pos.Paper.FiscalId, new { id }) : null;
}
