using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Zeile der Liste „Ersatzbelege“ unter „Belege“ (ADR 0096): ausgegeben, aber noch nicht nacherfasst. <c>State</c> ist „wartet auf Nacherfassung“
/// oder der Grund, aus dem die Kasse ihn nicht übernommen hat.
/// </summary>
public sealed record SubstituteItem(Guid Id, string Number, string Time, string Total, string State, bool IsRejected, ReceiptDto Receipt)
{
    /// <summary>Name für Screenreader wie angezeigt: Zeit, Nummer, Stand, Betrag.</summary>
    public string AccessibleName => AccessibleNames.Join(Time, Number, State, Total);
}

/// <summary>
/// Kassieren ohne Verbindung (ADR 0096): Die Rechnung entsteht am Gerät, der Gast bekommt einen Ersatzbeleg mit eigener Nummer, und die
/// Kasse erfasst ihn nach, sobald sie wieder erreichbar ist. Nur Termine und Artikel, bar oder mit Karte am eigenständigen Gerät.
/// </summary>
public partial class PosViewModel
{
    private string SubstitutePaymentsOnly => T(TextKeys.Keys.Pos.Offline.PaymentsOnly);

    /// <summary>Artikel der Positionen einer Rechnung ohne Verbindung: die Nacherfassung braucht Artikel und Menge, die Zeile kennt nur den Text.</summary>
    private readonly Dictionary<Guid, SubstituteArticle> _substituteArticles = [];

    /// <summary>
    /// Bezahlte Anzahlungen der Terminzeilen einer Rechnung ohne Verbindung, je Zeile: der Ersatzbeleg zieht sie als eigene Zeilen ab.
    /// <see langword="null"/> heißt unbekannt.
    /// </summary>
    private readonly Dictionary<Guid, IReadOnlyList<OpenDepositDto>?> _substituteDeposits = [];

    /// <summary>Hinweis, wenn der lokale Stand zu einem Termin der Rechnung nicht sagt, ob eine Anzahlung bezahlt ist; sonst null.</summary>
    private string? DepositUnknownNotice => Bill?.Lines.Any(l => _substituteDeposits.TryGetValue(l.Id, out var known) && known is null) == true
        ? T(TextKeys.Keys.Pos.Offline.DepositUnknown)
        : null;

    private string SubstituteWaiting => T(TextKeys.Keys.Pos.Offline.Waiting);

    /// <summary>Ersatzbelege dieses Geräts, die die Kasse noch nicht nacherfasst hat: vorgemerkte und abgelehnte, die ältesten zuerst.</summary>
    public ObservableCollection<SubstituteItem> Substitutes { get; } = [];

    public bool HasSubstitutes => Substitutes.Count > 0;

    public string SubstitutesTitle => T(TextKeys.Keys.Pos.Offline.ListTitle, new { number = Substitutes.Count });

    /// <summary>Der rechts gezeigte Ersatzbeleg: ansehen und noch einmal drucken.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedReceipt), nameof(HasShownReceipt), nameof(VoidDisabledHint), nameof(VoidBlockedByRole))]
    public partial SubstituteItem? SelectedSubstitute { get; set; }

    partial void OnSelectedSubstituteChanged(SubstituteItem? value)
    {
        ClearPrintTextUnless(value?.Receipt.Id);
        if (value is not null)
        {
            SelectedReceiptItem = null;
        }
    }

    /// <summary>Liste aus der Warteschlange des lokalen Stands neu lesen.</summary>
    private void RefreshSubstitutes()
    {
        if (_api.Offline is not { } offline)
        {
            return;
        }

        var shown = SelectedSubstitute?.Id;
        var user = offline.User?.Id;
        // Vorgemerkt von einer anderen Person: wartet auf deren Anmeldung (T-398).
        var rows = offline.Pending.Where(p => p.Substitute is not null)
            .Select(p => Row(p.Id, p.Substitute!, p.UserId is { } owner && user is not null && owner != user
                ? T(TextKeys.Keys.Pos.Offline.WaitingFor, new { name = p.UserName ?? owner }) : SubstituteWaiting, rejected: false))
            .Concat(offline.Failed.Where(f => f.Substitute is not null).Select(f => Row(f.Id, f.Substitute!, T(TextKeys.Keys.Pos.Offline.Rejected, new { reason = f.Reason }), rejected: true)))
            .OrderBy(r => r.Receipt.IssuedAt).ToList();
        Substitutes.Clear();
        foreach (var row in rows)
        {
            Substitutes.Add(row);
        }

        // Ist der gezeigte Ersatzbeleg inzwischen nacherfasst, verschwindet er; der signierte Beleg steht in der Liste darunter.
        SelectedSubstitute = shown is null ? null : Substitutes.FirstOrDefault(s => s.Id == shown);
        OnPropertyChanged(nameof(HasSubstitutes));
        OnPropertyChanged(nameof(SubstitutesTitle));

        SubstituteItem Row(Guid id, ReceiptDto receipt, string state, bool rejected) => new(id, receipt.SubstituteNumber ?? "",
            IssuedText(DayLayout.Local(receipt.IssuedAt, Zone)), Money.Format(receipt.Total, Currency), state, rejected, receipt);

        static string IssuedText(DateTime issued) => $"{DisplayFormats.Current.PaddedDayMonth(issued)} {DisplayFormats.Time(issued)}";
    }

    /// <summary>Abgelehnten Ersatzbeleg erneut zur Nacherfassung senden, z. B. nachdem der Grund an der Kassa geklärt ist.</summary>
    [RelayCommand]
    private async Task RetrySubstituteAsync(SubstituteItem item)
    {
        if (_api.Offline is not { } offline)
        {
            return;
        }

        offline.Retry(item.Id);
        await _api.SyncAsync().ConfigureAwait(true);
        await LoadReceiptsAsync().ConfigureAwait(true);
    }

    /// <summary>Die offene Rechnung gibt es nur an diesem Gerät; bezahlt wird sie mit einem Ersatzbeleg.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSubstituteInfo), nameof(ShowCheckInHint))]
    public partial bool IsSubstitute { get; private set; }

    /// <summary>Ersatzbelege gehen nur mit lokalem Stand (Server- und Mehrplatzbetrieb), nicht im Einzelplatz.</summary>
    private bool MaySubstitute => _api.Offline is not null && Register is not null;

    private bool AddSubstituteAppointment(AppointmentDto appointment)
    {
        if (appointment.Status is not (AppointmentStatus.CheckedIn or AppointmentStatus.Completed))
        {
            Error = T(TextKeys.Keys.Pos.View.Error4);
            return false;
        }

        if (Bill?.Lines.Any(l => l.AppointmentId == appointment.Id) == true)
        {
            Error = T(TextKeys.Keys.Pos.View.Error5);
            return false;
        }

        // Die Tagesliste ist ohne Verbindung der letzte Stand: ein schon kassierter Termin stünde weiter darin.
        if (_api.Offline!.Pending.Any(p => p.Substitute?.Lines.Any(l => l.AppointmentId == appointment.Id) == true))
        {
            Error = T(TextKeys.Keys.Pos.View.Error6);
            return false;
        }

        var local = DayLayout.Local(appointment.Start, Zone);
        var deposits = KnownDeposits(appointment, DateOnly.FromDateTime(local));
        var line = new BillLineDto(Guid.CreateVersion7(), BillLineKind.Appointment, $"{appointment.TreatmentName} {LocationFormats.DateTime(local)}", 1,
            appointment.Price, 0, appointment.Price, 0, TaxCategory.Normal, 0, Guid.Empty, appointment.Id, DepositCredit: deposits?.Sum(d => d.Amount) ?? 0);
        _substituteDeposits[line.Id] = deposits;
        SetSubstituteBill([.. Bill?.Lines ?? [], line], Bill?.CustomerId ?? appointment.CustomerId, Bill?.CustomerName ?? appointment.CustomerName);
        return true;
    }

    internal static string DayListPath(Guid locationId, DateOnly date) => $"api/pos/locations/{locationId}/day-list?date={WireFormat.Date(date)}";

    /// <summary>
    /// Bezahlte Anzahlungen des Termins aus der zuletzt gespeicherten Tagesliste, mit dem Text des Servers. Gelesen wird der lokale Stand, nicht die gezeigte Liste:
    /// das Vorausladen hält ihn aktuell, auch wenn die Kassa länger nicht offen war. <see langword="null"/>, wenn der Stand den Termin nicht nennt.
    /// </summary>
    private IReadOnlyList<OpenDepositDto>? KnownDeposits(AppointmentDto appointment, DateOnly date) =>
        _api.Offline?.Read<PosDayListDto>(DayListPath(appointment.LocationId, date))?.Value is { } list
            ? list.Waiting.Concat(list.Later).Concat(list.Done).FirstOrDefault(e => e.Appointment?.Id == appointment.Id)?.OpenDeposits
            : null;

    /// <summary>Eintritte der zuletzt geladenen Tagesliste mit Text und Preis: ohne Verbindung kennt das Gerät den Artikel des Bereichs nicht.</summary>
    private Dictionary<Guid, (string What, decimal Price)> _dayVisits = [];

    private bool AddSubstituteVisit(AreaVisitDto visit)
    {
        if (visit.IsCancelled)
        {
            Error = T(TextKeys.Keys.Pos.View.Error7);
            return false;
        }

        if (!_dayVisits.TryGetValue(visit.Id, out var known))
        {
            Error = T(TextKeys.Keys.Pos.View.Error8);
            return false;
        }

        if (Bill?.Lines.Any(l => l.AreaVisitId == visit.Id) == true)
        {
            Error = T(TextKeys.Keys.Pos.View.Error9);
            return false;
        }

        if (_api.Offline!.Pending.Any(p => p.Substitute is not null && p.Body.Contains(visit.Id.ToString(), StringComparison.OrdinalIgnoreCase)))
        {
            Error = T(TextKeys.Keys.Pos.View.Error10);
            return false;
        }

        var persons = Math.Max(1, visit.Persons);
        var local = DayLayout.Local(visit.From, Zone);
        var line = new BillLineDto(Guid.CreateVersion7(), BillLineKind.AreaVisit, $"{known.What} {LocationFormats.DateTime(local)}", persons,
            Math.Round(known.Price / persons, 2), 0, known.Price, 0, TaxCategory.Normal, 0, Guid.Empty, null, AreaVisitId: visit.Id);
        SetSubstituteBill([.. Bill?.Lines ?? [], line], Bill?.CustomerId ?? visit.CustomerId, Bill?.CustomerName ?? visit.CustomerName);
        return true;
    }

    private bool AddSubstituteLine(BillLineInput input)
    {
        if (input.Kind != BillLineKind.Article || Articles.FirstOrDefault(a => a.Id == input.ArticleId) is not { } article)
        {
            Error = T(TextKeys.Keys.Pos.View.Error11);
            return false;
        }

        var quantity = input.Quantity <= 0 ? 1 : input.Quantity;
        // Wie am Server: derselbe Artikel zum selben Preis ohne Rabatt von Hand kommt auf die vorhandene Zeile; ohne Verbindung gibt es keinen Rabatt, die Zeilen haben Rabatt 0.
        if (Bill?.Lines.FirstOrDefault(l => l is { Kind: BillLineKind.Article, Discount: 0, PaidAmount: 0 } && l.ArticleId == article.Id && l.UnitPrice == article.Price) is { } same
            && same.Quantity + quantity <= BillLineItem.MaxQuantity)
        {
            SetSubstituteQuantity(same, same.Quantity + quantity);
            return true;
        }

        var line = new BillLineDto(Guid.CreateVersion7(), BillLineKind.Article, article.Name, quantity, article.Price, 0, article.Price * quantity, 0,
            article.TaxCategory, 0, Guid.Empty, null, ArticleId: article.Id);
        _substituteArticles[line.Id] = new SubstituteArticle(article.Id, quantity);
        SetSubstituteBill([.. Bill?.Lines ?? [], line], Bill?.CustomerId, Bill?.CustomerName);
        return true;
    }

    /// <summary>Menge einer Artikelzeile des Ersatzbelegs ändern; die Nacherfassung bucht diese Menge.</summary>
    private void SetSubstituteQuantity(BillLineDto line, int quantity)
    {
        if (Bill is null || line.ArticleId is not { } articleId)
        {
            return;
        }

        _substituteArticles[line.Id] = new SubstituteArticle(articleId, quantity);
        var changed = line with { Quantity = quantity, Amount = line.UnitPrice * quantity };
        SetSubstituteBill([.. Bill.Lines.Select(l => l.Id == line.Id ? changed : l)], Bill.CustomerId, Bill.CustomerName);
    }

    /// <summary>Die Rechnung ohne Verbindung mit diesen Positionen zeigen; ohne Positionen ist sie weg.</summary>
    private void SetSubstituteBill(IReadOnlyList<BillLineDto> lines, Guid? customerId, string? customerName)
    {
        if (lines.Count == 0 || Register is null)
        {
            SetBill(null);
            return;
        }

        foreach (var removed in _substituteArticles.Keys.Where(id => lines.All(l => l.Id != id)).ToList())
        {
            _substituteArticles.Remove(removed);
        }

        var id = IsSubstitute && Bill is { } current ? current.Id : _newBillId ?? Guid.CreateVersion7();
        var total = lines.Sum(l => l.Amount);
        var credit = lines.Sum(l => l.DepositCredit);
        Error = null;
        IsSubstitute = true;
        // Kein Barzahlungsrabatt ohne Verbindung: die Nacherfassung bucht, was auf dem Ersatzbeleg steht.
        SetBill(new BillDto(id, Register.Id, customerId, customerName, BillStatus.Open, lines, total, 0, total - credit, [], DepositCredit: credit));
    }

    /// <summary>Ergebnis der Übernahme einer am Gerät begonnenen Rechnung: übernommen, fachlich abgelehnt (Grund in <see cref="Error"/>) oder Kassa nicht erreichbar.</summary>
    private enum TakeOver
    {
        Done,
        Refused,
        Outage,
    }

    /// <summary>Die Verbindung war weg: beim nächsten Durchgang mit Verbindung die begonnene Rechnung einmal übernehmen und die Tagesliste neu laden.</summary>
    private bool _resumeDue;

    private Task<TakeOver>? _takeOver;

    /// <summary>Sagt, dass die Kassa die ohne Verbindung begonnene Rechnung übernommen hat, mit dem neuen offenen Betrag, wenn er sich geändert hat; steht, bis die Rechnung weg ist.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTakenOverNotice))]
    public partial string? TakenOverNotice { get; private set; }

    public bool HasTakenOverNotice => TakenOverNotice is not null;

    /// <summary>Die Leiste „Ersatzbeleg“ steht nur ohne Verbindung; mit Verbindung übernimmt die Kassa die Rechnung, oder die Fehlerleiste nennt den Grund.</summary>
    public bool ShowSubstituteInfo => IsSubstitute && _api.IsOffline;

    /// <summary>Ohne Leiste „Ersatzbeleg“ steht das vorgemerkte Einchecken als eigener Hinweis da.</summary>
    public bool ShowCheckInHint => !IsSubstitute && CheckInNotice is not null;

    /// <summary>
    /// Nach einem Ausfall, wenn der Abgleich durch ist (Durchgang der Shell): die Kassa übernimmt die begonnene Rechnung, und die Tagesliste lädt neu. Nach einer Ablehnung kein
    /// zweiter Versuch von selbst, nach einem Serverfehler beim nächsten Durchgang wieder. Solange ein Einchecken wartet, bleibt es beim nächsten Durchgang fällig.
    /// </summary>
    public async Task ResumeAfterOutageAsync()
    {
        if (!_resumeDue || _api.IsOffline || (IsSubstitute && WaitingCheckIn() is not null))
        {
            return;
        }

        _resumeDue = false;
        foreach (var id in _discardedOffline.ToList())
        {
            _discardedOffline.Remove(id);
            await DeleteTakenOverAsync(id).ConfigureAwait(true);
        }

        if (!IsSubstitute)
        {
            await LoadDayAsync().ConfigureAwait(true);
        }
        else if (await TakeOverSubstituteBillAsync().ConfigureAwait(true) is var outcome and not TakeOver.Done && !_api.IsOffline)
        {
            _resumeDue = outcome == TakeOver.Outage; // Ein Serverfehler ist keine Ablehnung: der nächste Durchgang versucht es wieder.
            var reason = Error;
            await LoadDayAsync().ConfigureAwait(true);
            Error ??= reason;
        }
    }

    /// <summary>
    /// „Bezahlen“ an einer Rechnung vom Gerät: mit Verbindung übernimmt sie zuerst die Kassa, und bezahlt wird mit dem nächsten Klick, wenn der Betrag der Kassa dasteht.
    /// Falsch, wenn die Kassa nicht erreichbar ist oder mit einem Serverfehler antwortet: dann gibt es den Ersatzbeleg.
    /// </summary>
    private async Task<bool> TakeOverBeforePayAsync()
    {
        Busy = true;
        try
        {
            var status = await SyncWhenReachableAsync().ConfigureAwait(true);
            if (!status.Ok)
            {
                Error = status.Error;
                return !IsOutage(status.Status);
            }

            return await TakeOverSubstituteBillAsync().ConfigureAwait(true) != TakeOver.Outage;
        }
        finally
        {
            Busy = false;
        }
    }

    /// <summary>Erst fragen, dann abgleichen: bei einem Serverfehler gälte sonst alles Vorgemerkte als abgelehnt.</summary>
    private async Task<ApiResult<SystemStatus>> SyncWhenReachableAsync()
    {
        var status = await _api.GetAsync<SystemStatus>("api/system/status").ConfigureAwait(true);
        if (status.Ok)
        {
            await _api.SyncAsync().ConfigureAwait(true);
        }

        return status;
    }

    /// <summary>
    /// Die Id einer neuen Rechnung vergibt die App: Kommt der Aufruf an und geht nur die Antwort verloren, trägt die Rechnung am Gerät dieselbe Id,
    /// und Übernahme oder Nacherfassung ersetzen die schon angelegte.
    /// </summary>
    private Guid NewBillId()
    {
        var id = Guid.CreateVersion7();
        _newBillId = id;
        return id;
    }

    private Guid? _newBillId;

    /// <summary>
    /// Rechnung am Gerät verwerfen. Hat die Kassa sie schon angelegt (die Antwort ging verloren), geht sie auch dort weg; sonst bliebe der Termin auf einer
    /// Rechnung, die hier niemand sieht.
    /// </summary>
    private async Task DiscardSubstituteBillAsync(Guid id)
    {
        Error = null; // Eine Ablehnung gehört zur Rechnung und geht mit ihr.
        SetBill(null);
        if (_api.IsOffline)
        {
            _discardedOffline.Add(id);
            return;
        }

        await DeleteTakenOverAsync(id).ConfigureAwait(true);
        await LoadDayAsync().ConfigureAwait(true);
    }

    /// <summary>Ohne Verbindung verworfene Rechnungen: nach der Wiederverbindung gehen sie auch an der Kassa weg, falls sie dort schon angekommen waren.</summary>
    private readonly List<Guid> _discardedOffline = [];

    /// <summary>Meist kennt die Kassa die Rechnung nicht (404). Hat dort jemand sie weiterbearbeitet, bleibt sie und steht unter „Offene Rechnungen“.</summary>
    private Task<ApiResult<object>> DeleteTakenOverAsync(Guid id) => _api.DeleteAsync<object>($"api/pos/bills/{id}?takenOver=true");

    /// <summary>
    /// Vor dem Öffnen einer Rechnung der Kassa: Die begonnene vom Gerät übernimmt zuerst die Kassa und steht dann unter „Offene Rechnungen“. Geht das nicht, bleibt sie
    /// stehen, und die andere öffnet nicht; sonst gälte die fremde Rechnung als die vom Gerät.
    /// </summary>
    private async Task<bool> ReleaseSubstituteBillAsync()
    {
        if (!IsSubstitute)
        {
            return true;
        }

        if (!_api.IsOffline && !(await SyncWhenReachableAsync().ConfigureAwait(true)).Ok)
        {
            Error = T(TextKeys.Keys.Pos.Offline.FinishFirst);
            return false;
        }

        if (!IsSubstitute)
        {
            return true; // Inzwischen hat der Durchgang der Shell sie übernommen.
        }

        if (!_api.IsOffline && await TakeOverSubstituteBillAsync().ConfigureAwait(true) == TakeOver.Done)
        {
            return true;
        }

        Error = string.Join(" ", new[] { _api.IsOffline ? null : Error, T(TextKeys.Keys.Pos.Offline.FinishFirst) }.Where(t => t is not null));
        return false;
    }

    /// <summary>Die Zeile nach einer laufenden Übernahme: die Kassa hat eigene Zeilen angelegt, gesucht wird dieselbe Position.</summary>
    private async Task<BillLineDto?> CurrentLineAsync(BillLineDto line)
    {
        await TakeOverFinishedAsync().ConfigureAwait(true);
        return Bill?.Lines.FirstOrDefault(l => l.Id == line.Id)
            ?? Bill?.Lines.FirstOrDefault(l => l.Kind == line.Kind && l.ArticleId == line.ArticleId && l.AppointmentId == line.AppointmentId && l.AreaVisitId == line.AreaVisitId);
    }

    private static bool IsOutage(System.Net.HttpStatusCode status) => status == 0 || status >= System.Net.HttpStatusCode.InternalServerError;

    /// <summary>Wartet, bis eine laufende Übernahme fertig ist: was die Rezeption währenddessen wählt, kommt auf die Rechnung der Kassa.</summary>
    private Task TakeOverFinishedAsync() => _takeOver ?? Task.CompletedTask;

    private async Task<TakeOver> TakeOverSubstituteBillAsync()
    {
        if (_takeOver is { } running)
        {
            return await running.ConfigureAwait(true);
        }

        var run = SendSubstituteBillAsync();
        _takeOver = run;
        try
        {
            return await run.ConfigureAwait(true);
        }
        finally
        {
            _takeOver = null;
        }
    }

    private async Task<TakeOver> SendSubstituteBillAsync()
    {
        if (!IsSubstitute || Bill is not { } bill || Register is not { } register)
        {
            return TakeOver.Refused;
        }

        if (WaitingCheckIn() is { } name)
        {
            Error = T(TextKeys.Keys.Pos.Offline.CheckInWaits, new { name });
            return TakeOver.Refused;
        }

        IsWorking = true;
        ApiResult<BillDto> result;
        try
        {
            // Dieselbe Id: ging nur die Antwort verloren, ersetzt die Kassa die Rechnung, statt eine zweite anzulegen.
            result = await _api.PostAsync<BillDto>("api/pos/bills", new BillInput(register.Id, bill.CustomerId,
                [.. bill.Lines.Where(l => l.AppointmentId is not null).Select(l => l.AppointmentId!.Value)],
                [.. bill.Lines.Where(l => l.AreaVisitId is not null).Select(l => l.AreaVisitId!.Value)],
                [.. bill.Lines.Where(l => _substituteArticles.ContainsKey(l.Id)).Select(l => _substituteArticles[l.Id])], bill.Id)).ConfigureAwait(true);
        }
        finally
        {
            IsWorking = false;
        }

        if (result.Value is not { } taken)
        {
            Error = result.Error;
            return IsOutage(result.Status) ? TakeOver.Outage : TakeOver.Refused;
        }

        if (Bill?.Id != bill.Id || Register?.Id != register.Id)
        {
            return TakeOver.Refused; // Inzwischen andere Kassa: die Rechnung steht dort unter „Offene Rechnungen“.
        }

        var entered = Payments.Where(p => p.Method is PaymentMethod.Cash or PaymentMethod.Card).Select(p => (Entry: p, p.Amount)).ToList();
        _substituteArticles.Clear();
        _substituteDeposits.Clear();
        QueuedCheckIns = [];
        IsSubstitute = false;
        Error = null;
        SetBill(taken);
        foreach (var (entry, amount) in entered)
        {
            entry.Amount = amount;
        }

        TakenOverNotice = taken.Open == bill.Open
            ? T(TextKeys.Keys.Pos.Offline.TakenOver)
            : T(TextKeys.Keys.Pos.Offline.TakenOverChanged, new { before = Format(bill.Open), after = Format(taken.Open) });
        await LoadDayAsync().ConfigureAwait(true);
        return TakeOver.Done;
    }

    /// <summary>Der Gast eines Termins auf der Rechnung, dessen Einchecken noch nicht beim Server ist; ohne es lehnte die Kassa ab.</summary>
    private string? WaitingCheckIn() =>
        Bill?.Lines.Where(l => l.AppointmentId is not null).Select(l => QueuedStatus(l.AppointmentId!.Value)).FirstOrDefault(a => a is not null)?.CustomerName;

    /// <summary>Der Termin mit dem zuletzt vorgemerkten Stand; null, wenn nichts Eigenes zu ihm wartet. Fremdes sendet der Abgleich nicht (T-398).</summary>
    private AppointmentDto? QueuedStatus(Guid appointmentId) => _api.Offline?.Sendable.LastOrDefault(p => p.Preview?.Id == appointmentId)?.Preview;

    /// <summary>Einchecken ohne Verbindung vormerken und den Termin auf die Rechnung legen; der Abgleich sendet das Einchecken vor dem Ersatzbeleg.</summary>
    private async Task<bool> CheckInForSubstituteAsync(AppointmentDto appointment)
    {
        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Pos.View.Text5),
            T(TextKeys.Keys.Pos.View.Text6), T(TextKeys.Keys.Pos.View.Text7),
            IsDestructive: false)).ConfigureAwait(true);
        if (!answer.IsConfirmed || !await DiscardInvoiceInputAsync().ConfigureAwait(true))
        {
            return false;
        }

        return await CheckInAndAddAsync(appointment).ConfigureAwait(true);
    }

    /// <summary>
    /// Einchecken und auf die Rechnung. Das Einchecken geht beim Klick ab, auch während einer Zahlung; der Platz in der Reihe ist zugleich belegt (T-527):
    /// Ein Scan währenddessen wartet und kommt auf dieselbe Rechnung wie der Termin.
    /// Kommt der eingecheckte Termin nicht auf die Rechnung, lädt die Liste neu, ihre Zeile trüge sonst noch den alten Stand.
    /// </summary>
    private async Task<bool> CheckInAndAddAsync(AppointmentDto appointment)
    {
        var checkIn = SendCheckInAsync(appointment);
        var added = await AddToBillAsync(async () =>
        {
            var answer = await checkIn.ConfigureAwait(true);
            if (answer.Value is not { } current)
            {
                Error = answer.Error;
                return false;
            }

            return await BookAppointmentAsync(current).ConfigureAwait(true);
        }, AppointmentEntry(appointment), location: appointment.LocationId).ConfigureAwait(true);

        var checkedIn = await checkIn.ConfigureAwait(true);
        if (checkedIn.Value is not null)
        {
            ShowCheckInQueued(checkedIn);
            if (!added)
            {
                await LoadDayAsync().ConfigureAwait(true);
            }
        }

        return added;
    }

    private async Task<ApiResult<AppointmentDto>> SendCheckInAsync(AppointmentDto appointment)
    {
        IsWorking = true;
        try
        {
            return await CheckInOrQueueAsync(appointment).ConfigureAwait(true);
        }
        finally
        {
            IsWorking = false;
        }
    }

    /// <summary>Einchecken senden; antwortet der Server nicht, wird es vorgemerkt und vor dem Ersatzbeleg gesendet.</summary>
    private Task<ApiResult<AppointmentDto>> CheckInOrQueueAsync(AppointmentDto appointment) =>
        _api.PostOrQueueAsync($"api/appointments/{appointment.Id}/status",
            new AppointmentStatusChange(AppointmentStatus.CheckedIn, appointment.Version),
            T(TextKeys.Keys.Pos.Substitute.CheckedIn, new { name = appointment.CustomerName }),
            appointment with { Status = AppointmentStatus.CheckedIn });

    private void ShowCheckInQueued(ApiResult<AppointmentDto> checkedIn)
    {
        if (checkedIn is { Queued: true, Value: { } appointment })
        {
            QueuedCheckIns = [.. QueuedCheckIns.Union([appointment.CustomerName])];
        }
    }

    /// <summary>
    /// Was ein vorgemerkter Ersatzbeleg bezahlt, steht unter „Erledigt“ (P13): die Tagesliste weiß es erst nach der Nacherfassung.
    /// Abgelehnte zählen nicht, denn sie werden von Hand aus der offenen Liste nacherfasst.
    /// </summary>
    private void MoveSubstitutedToDone()
    {
        var pending = _api.Offline?.Pending.Where(p => p.Substitute is not null).ToList() ?? [];
        bool IsPaid(UnbilledItem row) => pending.Any(p => row.Appointment is { } appointment
            ? p.Substitute!.Lines.Any(l => l.AppointmentId == appointment.Id)
            : row.Visit is { } visit && p.Body.Contains(visit.Id.ToString(), StringComparison.OrdinalIgnoreCase));

        var paid = _dayRows.Where(IsPaid).ToList();
        _dayRows = [.. _dayRows.Except(paid)];
        foreach (var row in paid)
        {
            Done.Add(row with { IsDone = false, FinishedText = null, GroupTitle = null });
        }

        OnPropertyChanged(nameof(DoneTitle));
        OnPropertyChanged(nameof(HasDone));
        ApplySearch();
    }

    /// <summary>
    /// Ersatzbeleg ausgeben: Nummer vergeben, als Zweitschrift am Gerät ablegen, zur Nacherfassung vormerken, zeigen und drucken.
    /// </summary>
    private async Task IssueSubstituteAsync(BillDto bill, PaymentSignal payment)
    {
        // Bezahlen hat davor auf den Server gewartet; ein inzwischen unlesbarer Betrag wäre sonst 0 (Trinkgeld) oder fiele vom Beleg.
        if (HasUnreadableAmount())
        {
            return;
        }

        if (_api.Offline is not { } offline || Register is not { } register)
        {
            Error = NeedsConnection;
            return;
        }

        var amounts = Payments.Select(p => (Entry: p, Amount: Money.ParseInput(p.Amount) ?? 0)).Where(p => p.Amount > 0).ToList();
        if (amounts.Any(p => p.Entry.Method is not (PaymentMethod.Cash or PaymentMethod.Card) || p.Entry.CardPayment is not null))
        {
            Error = SubstitutePaymentsOnly;
            return;
        }

        var tip = Math.Max(0, Tip);
        var card = amounts.Where(p => p.Entry.Method == PaymentMethod.Card).Sum(p => p.Amount);
        var cashGiven = amounts.Where(p => p.Entry.Method == PaymentMethod.Cash).Sum(p => p.Amount);
        var total = bill.Open;
        var lines = bill.Lines.Select(l => new ReceiptLineDto(l.Description, l.Quantity, l.Amount, l.TaxCategory, 0, Guid.Empty, "", l.AppointmentId)).ToList();
        lines.AddRange(bill.Lines.SelectMany(l => _substituteDeposits.GetValueOrDefault(l.Id) ?? [],
            (l, deposit) => new ReceiptLineDto(deposit.Description, 1, -deposit.Amount, l.TaxCategory, 0, Guid.Empty, "", l.AppointmentId)));
        // Schweiz: bar wird auf 5 Rappen gerundet, wie es die Kasse bei der Nacherfassung tut.
        if (register.Country == FiscalCountry.CH && total + tip - card is > 0 and var cashPart
            && (Math.Round(cashPart * 20m, MidpointRounding.AwayFromZero) / 20m) - cashPart is var rounding and not 0)
        {
            lines.Add(new ReceiptLineDto(T(TextKeys.Keys.Pos.Offline.Rounding), 1, rounding, TaxCategory.Zero, 0, Guid.Empty, "", null));
            total += rounding;
        }

        var cashDue = total + tip - card;
        if (cashDue < 0 || cashGiven < cashDue)
        {
            Error = cashDue < 0 ? T(TextKeys.Keys.Pos.View.Error12) : T(TextKeys.Keys.Pos.Offline.Missing, new { amount = Format(cashDue - cashGiven) });
            return;
        }

        var now = _time.GetUtcNow();
        var id = Guid.CreateVersion7();
        var number = string.Create(CultureInfo.InvariantCulture, $"E-{register.Code}-{DayLayout.Local(now, Zone):yyyyMMdd-HHmmss}-{id.ToString("N")[^2..].ToUpperInvariant()}");
        var payments = new List<PaymentInput>();
        if (card > 0)
        {
            payments.Add(new PaymentInput(PaymentMethod.Card, card, null, null));
        }

        if (cashDue > 0)
        {
            payments.Add(new PaymentInput(PaymentMethod.Cash, cashDue, null, null));
        }

        var input = new SubstituteReceiptInput(id, number, now, bill.CustomerId,
            [.. bill.Lines.Where(l => l.AppointmentId is not null).Select(l => l.AppointmentId!.Value)],
            [.. bill.Lines.Where(l => _substituteArticles.ContainsKey(l.Id)).Select(l => _substituteArticles[l.Id])], payments, total, tip,
            [.. bill.Lines.Where(l => l.AreaVisitId is not null).Select(l => l.AreaVisitId!.Value)], bill.Id);
        var receipt = new ReceiptDto(id, register.Id, register.Code, 0, ReceiptKind.Sale, now, register.ReceiptHeader, null, bill.CustomerId, lines, [],
            [.. payments.Select(p => new PaymentDto(p.Method, p.Amount, null, null))], total, cashGiven - cashDue, null, null, null, null, false, [],
            Tip: tip, SubstituteNumber: number, SubstituteIssuedAt: now, IsPractice: register.IsPractice);
        var notSaved = false;
        try
        {
            offline.Enqueue(new PendingChange(id, $"api/pos/registers/{register.Id}/substitute-receipts", JsonSerializer.Serialize(input, ApiClient.Json),
                T(TextKeys.Keys.Pos.Substitute.Receipt, new { number, total = Format(total) }), now, null, Substitute: receipt));
            offline.Flush();
        }
        catch (Exception failure) when (offline.Pending.Any(p => p.Id == id))
        {
            // Der Beleg ist vorgemerkt: er gilt, sonst würde ein zweites Mal kassiert.
            AppLog.Current.BillStepFailed(failure);
            notSaved = true;
        }

        Error = notSaved ? T(TextKeys.Keys.Pos.View.SubstituteNotSaved) : null;
        if (Bill?.Id == bill.Id)
        {
            SetBill(null);
        }

        payment.Paid();
        MoveSubstitutedToDone();
        if (Bill is null && Register?.Id == bill.RegisterId)
        {
            Receipt = new ReceiptViewModel(receipt, Zone, register.Country, OwnerLevel, Translator);
        }
        var settings = _settings.Load();
        // Die Zweitschrift ist die Aufzeichnung des Betriebs (§ 17 RKSV, T-397): sie übersteht einen verlorenen lokalen Stand und druckt
        // daher immer, unabhängig von „automatisch drucken“. Ohne Bondrucker entsteht sie von Hand (Hinweis am Beleg, NoPrinterHint).
        if (string.IsNullOrWhiteSpace(settings.PrinterAddress))
        {
            ShowPrintText(null, null);
            return;
        }

        ShowPrintText(receipt.Id, T(TextKeys.Keys.Common.State.Printing));
        // Scheitert der Gastbeleg, würde ein zweiter Auftrag nur noch einmal auf denselben Drucker warten; dann gleich von Hand notieren.
        if (settings.PrintAutomatically && await SendSubstituteAsync(receipt, settings, secondCopy: false).ConfigureAwait(true) is { } guestError)
        {
            FinishPrintText(receipt.Id, T(TextKeys.Keys.Pos.Substitute.SecondCopyFailed, new { error = guestError }));
            return;
        }

        FinishPrintText(receipt.Id, await SendSubstituteAsync(receipt, settings, secondCopy: true).ConfigureAwait(true) is { } error
            ? T(TextKeys.Keys.Pos.Substitute.SecondCopyFailed, new { error })
            : settings.PrintAutomatically ? T(TextKeys.Keys.Pos.Substitute.BothPrinted) : T(TextKeys.Keys.Pos.Substitute.SecondCopyPrinted));
    }

    /// <summary>Ersatzbeleg für den Gast am Bondrucker (noch einmal) drucken; der Text entsteht am Gerät, weil der Server nicht erreichbar ist.</summary>
    public async Task PrintSubstituteAsync(ReceiptDto receipt)
    {
        var settings = _settings.Load();
        if (string.IsNullOrWhiteSpace(settings.PrinterAddress))
        {
            ShowPrintText(null, null);
            return;
        }

        ShowPrintText(receipt.Id, T(TextKeys.Keys.Common.State.Printing));
        FinishPrintText(receipt.Id, await SendSubstituteAsync(receipt, settings, secondCopy: false).ConfigureAwait(true) is { } error
            ? T(TextKeys.Keys.Pos.View.PrintText, new { error })
            : T(TextKeys.Keys.Pos.View.PrintText2));
    }

    /// <summary>Schickt Gastbeleg oder Zweitschrift an den Bondrucker; liefert den Fehler oder null.</summary>
    private async Task<string?> SendSubstituteAsync(ReceiptDto receipt, DesktopSettings settings, bool secondCopy)
    {
        var bytes = new List<byte> { 0x1B, 0x40, 0x1B, 0x74, 16 };
        // Logo nur mit Verbindung: Der Ersatzbeleg entsteht meist, weil der Server nicht erreichbar ist; dann druckt er wie bisher ohne.
        bytes.AddRange(await ReceiptLogo.FetchAsync(_api, Register?.LocationId, settings.PrinterWidth).ConfigureAwait(true));
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        bytes.AddRange(Encoding.GetEncoding(1252).GetBytes(SubstituteText(receipt, Zone, Currency, settings.PrinterWidth, Translator, secondCopy)));
        bytes.AddRange([0x1B, 0x64, 4, 0x1D, 0x56, 0x42, 0]);
        return await AppLog.Current.WatchPrintAsync("Bondrucker", _printer(settings.PrinterAddress!).PrintAsync([.. bytes], CancellationToken.None))
            .ConfigureAwait(true);
    }

    /// <summary>
    /// Text des Ersatzbelegs für den Bondrucker: Kopf, Nummer, Zeit, Positionen, Summe, Zahlung und der Hinweis auf den signierten Beleg;
    /// die Zweitschrift (<paramref name="secondCopy"/>) trägt davor die Zeile, dass sie in der Kassa bleibt.
    /// </summary>
    public static string SubstituteText(ReceiptDto receipt, TimeZoneInfo zone, string currency, int width, ITranslator? translator = null,
        bool secondCopy = false)
    {
        var texts = translator ?? Translations.German;
        width = Math.Clamp(width, 24, 64);
        var text = new StringBuilder();
        void Raw(string value) => text.Append(value).Append('\n');
        void Line(string value = "")
        {
            foreach (var piece in WrapText(value, width))
            {
                Raw(piece);
            }
        }

        void Columns(string left, string right)
        {
            // Der Betrag steht rechtsbündig in der ersten Zeile; Folgezeilen tragen nur den Rest des Textes.
            var room = Math.Max(1, width - right.Length - 1);
            var pieces = WrapText(left, room);
            Raw(pieces[0].PadRight(room) + " " + right);
            foreach (var piece in pieces.Skip(1))
            {
                Raw(piece);
            }
        }

        if (receipt.IsPractice)
        {
            if (ReceiptViewModel.PracticeLabel.Length <= width)
            {
                Line(ReceiptViewModel.PracticeLabel);
            }
            else
            {
                Line(texts.Translate(TextKeys.Keys.Pos.Offline.Slip.Practice));
                Line(texts.Translate(TextKeys.Keys.Pos.Offline.Slip.NotValid));
            }
        }

        // Übungskassa bleibt die erste Zeile, auch auf der Zweitschrift.
        if (secondCopy)
        {
            Line(texts.Translate(TextKeys.Keys.Pos.Substitute.SecondCopy));
            Line();
        }

        foreach (var part in receipt.ReceiptHeader.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            Line(part);
        }

        Line();
        Line(texts.Translate(TextKeys.Keys.Pos.Offline.Slip.Heading));
        Line(receipt.SubstituteNumber ?? "");
        Line($"{LocationFormats.Timestamp(DayLayout.Local(receipt.IssuedAt, zone))}  {texts.Translate(TextKeys.Keys.Pos.Paper.Register, new { code = receipt.RegisterCode })}");
        Line(new string('-', width));
        foreach (var l in receipt.Lines)
        {
            Columns(l.Quantity > 1 ? $"{l.Quantity} x {l.Description}" : l.Description, LocationFormats.Money(l.Amount, currency));
        }

        Line(new string('-', width));
        Columns(texts.Translate(TextKeys.Keys.Pos.Offline.Slip.Total), LocationFormats.Money(receipt.Total, currency));
        if (receipt.Tip != 0)
        {
            Columns(texts.Translate(TextKeys.Keys.Pos.Paper.Tip), LocationFormats.Money(receipt.Tip, currency));
        }

        foreach (var p in receipt.Payments)
        {
            Columns(Money.MethodText(p.Method), LocationFormats.Money(p.Amount, currency));
        }

        if (receipt.Change > 0)
        {
            Columns(texts.Translate(TextKeys.Keys.Pos.Offline.Slip.Change), LocationFormats.Money(receipt.Change, currency));
        }

        Line();
        Line(texts.Translate(TextKeys.Keys.Pos.Offline.Slip.Unreachable));
        Line(texts.Translate(TextKeys.Keys.Pos.Offline.Slip.RecordedLater));
        Line(texts.Translate(TextKeys.Keys.Pos.Offline.Slip.NamesNumber));
        return text.ToString();
    }

    /// <summary>Bricht eine Zeile an Wortgrenzen auf höchstens <paramref name="width"/> Zeichen um; ein längeres Wort wird hart geteilt, nichts geht verloren.</summary>
    private static List<string> WrapText(string value, int width)
    {
        if (value.Length <= width)
        {
            return [value];
        }

        var lines = new List<string>();
        var current = "";
        foreach (var word in value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var rest = word;
            while (rest.Length > width)
            {
                if (current.Length > 0)
                {
                    lines.Add(current);
                    current = "";
                }

                lines.Add(rest[..width]);
                rest = rest[width..];
            }

            if (current.Length > 0 && current.Length + 1 + rest.Length > width)
            {
                lines.Add(current);
                current = "";
            }

            current = current.Length == 0 ? rest : $"{current} {rest}";
        }

        if (current.Length > 0 || lines.Count == 0)
        {
            lines.Add(current);
        }

        return lines;
    }
}
