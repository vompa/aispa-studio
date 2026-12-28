using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

// ---------- Stand der Anzahlung (Ä285) und Anzahlung retournieren (ADR 0073, Ä47) ----------
public partial class AppointmentViewModel
{
    /// <summary>
    /// Inhaber und Manager dürfen eine Anzahlung retournieren; nur dann fragt das Panel nach ihr und zeigt den Knopf „Anzahlung retournieren …“. Der Server prüft es bei jedem Aufruf
    /// (403 für alle anderen), die Oberfläche blendet nur aus.
    /// </summary>
    public bool MayReturnDeposit { get; init; }

    /// <summary>Die offene Anzahlung des Termins (bezahlt, nicht verrechnet, Anzahlungsbeleg nicht storniert); leer, wenn es keine gibt oder sie nicht geladen ist.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasReturnableDeposit), nameof(DepositText), nameof(HasDepositCard), nameof(HasRegisterDepositPaid))]
    public partial DepositReturnInfo? ReturnableDeposit { get; private set; }

    /// <summary>Der Abschnitt „Anzahlung“ mit dem Knopf ist da: es gibt eine offene Anzahlung und die Person darf sie retournieren.</summary>
    public bool HasReturnableDeposit => MayReturnDeposit && ReturnableDeposit is { CanReturn: true };

    /// <summary>„30,00 € bezahlt (Karte), Beleg K1 Nr. 12, 08.03.2027.“ und wohin das Geld geht.</summary>
    public string DepositText => ReturnableDeposit is { } deposit
        ? T(TextKeys.Keys.Appointment.Deposit.PaidText, new { amount = Money.Format(deposit.Amount, deposit.Currency), way = deposit.Way, receiptText = deposit.ReceiptText })
        : "";

    /// <summary>Stand der Anzahlung für alle, die den Kalender sehen; sie entsteht bei der Online-Buchung oder wenn die Rezeption sie per Link anfordert.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDepositCard), nameof(HasDepositState), nameof(DepositTitle), nameof(DepositStateText), nameof(DepositLines), nameof(CanRequestDeposit),
        nameof(RequestDepositText))]
    public partial DepositStaffDto? DepositState { get; private set; }

    /// <summary>Die Anzahlung lässt sich für einen Termin der Rezeption per Link anfordern; ob und mit welchem Betrag, sagt der Server.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDepositCard), nameof(DepositLines), nameof(CanRequestDeposit))]
    public partial DepositRequestOffer? DepositOffer { get; private set; }

    /// <summary>„Anzahlung kassieren …“ führt in die Kassa; nur gesetzt, wenn die Person kassieren darf.</summary>
    public Func<AppointmentDto, Task>? CollectDepositRequested { get; init; }

    /// <summary>Eine Aktion mit diesem Titel hat danach geklappt: eine noch stehende Fehlermeldung dazu verschwindet.</summary>
    public Action<string>? ProblemResolved { get; init; }

    /// <summary>Anzahlung an der Kassa laut Server: ob sie sich kassieren lässt und was dort schon bezahlt ist.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDepositCard), nameof(CanCollectDeposit), nameof(HasRegisterDepositPaid), nameof(RegisterDepositPaidText), nameof(CanRequestCard))]
    public partial RegisterDepositDto? RegisterDeposit { get; private set; }

    /// <summary>Welcher Termin im Kalender gerade im Panel steht; der Kalender setzt es. Fragen, die auf Ladeaufrufe warten, prüfen danach, ob dieses Panel noch gemeint ist.</summary>
    public Func<Guid?>? ShownAppointment { get; init; }

    /// <summary>Das erste Laden der Anzahlung, ohne das Nachfragen danach: Die Storno-Rückfrage braucht den Stand, nicht das Warten auf den Beleg.</summary>
    private Task _firstDepositLoad = Task.CompletedTask;

    /// <summary>Die Verbindung hat sich geändert: „Anzahlung kassieren …“ folgt ihr; nach der Rückkehr kommt der Stand der Kassa neu.</summary>
    public void RefreshConnection()
    {
        OnPropertyChanged(nameof(CanCollectDeposit));
        OnPropertyChanged(nameof(HasDepositCard));
        if (!Api.IsOffline && !IsEditingCard)
        {
            _ = LoadDepositAsync();
        }
    }

    public bool CanCollectDeposit => CollectDepositRequested is not null && RegisterDeposit is { CanCollect: true } && IsBooked && !Api.IsOffline;

    /// <summary>Wer retourniert, liest Betrag und Beleg schon in <see cref="DepositText"/>.</summary>
    public bool HasRegisterDepositPaid => RegisterDeposit?.Paid is not null && !HasReturnableDeposit;

    public string RegisterDepositPaidText => RegisterDeposit is { Paid: { } paid, Currency: var currency }
        ? T(TextKeys.Keys.Appointment.Deposit.RegisterPaid, new { amount = Money.Format(paid.Amount, currency), date = Stamp(paid.PaidAt), receipt = paid.Receipt })
        : "";

    public bool HasDepositCard => DepositState is not null || DepositOffer is not null || HasReturnableDeposit || CanCollectDeposit || HasRegisterDepositPaid;

    [RelayCommand]
    private Task CollectDepositAsync() => CollectDepositRequested?.Invoke(Appointment) ?? Task.CompletedTask;

    /// <summary>Die bezahlte, nicht stornierte oder erstattete Anzahlung des Termins, online oder an der Kassa (T-270); <c>null</c>, wenn es keine gibt.</summary>
    private (decimal Amount, string Currency)? PaidDeposit => OnlinePaid is { } online ? (online.Amount, online.Currency) : RegisterPaid;

    private DepositStaffDto? OnlinePaid =>
        DepositState is { Voided: false, Status: OnlineDepositStatus.Paid or OnlineDepositStatus.Receipted } deposit ? deposit : null;

    private (decimal Amount, string Currency)? RegisterPaid => RegisterDeposit is { Paid: { } paid, Currency: var currency } ? (paid.Amount, currency) : null;

    private bool ServerRefundsOnline =>
        OnlinePaid is { } online && (online.Status == OnlineDepositStatus.Receipted || (online.Error is null && RegisterPaid is null));

    private DepositReturnAfterCancel Returns(string currency) => new(Api, Translator, currency);

    private string ReturnOptionText(IReadOnlyList<AispaStudio.Contracts.ReturnableDeposit> offer, string currency) =>
        T(offer.Count == 1 ? TextKeys.Keys.Appointment.DepositReturn.Option : TextKeys.Keys.Appointment.DepositReturn.OptionMany,
            new { count = offer.Count, amount = Money.Format(offer.Sum(d => d.Amount), currency) });

    private string ReturnNotice(PaidDepositSummary paid) =>
        T(TextKeys.Keys.Appointment.DepositReturn.Notice, new { amount = Money.Format(paid.Amount, paid.Currency) });

    /// <summary>
    /// Gibt für die wirklich stornierten Termine zurück und nennt, was nicht zur Wahl stand. Ging die Antwort auf die Absage verloren (<paramref name="status"/>),
    /// sagt die Meldung das; wurde die Absage abgelehnt, <c>null</c>.
    /// </summary>
    private async Task<DepositReturnReport?> ReturnManyAsync(PaidDepositSummary paid, IEnumerable<AppointmentDto>? cancelled, System.Net.HttpStatusCode status)
    {
        var offer = paid.Returnable ?? [];
        var returns = Returns(paid.Currency);
        if (cancelled is null)
        {
            return DepositReturnAfterCancel.IsUnknown(status) ? returns.CancelUnclear(offer) : null;
        }

        return await returns.RunAsync(offer, cancelled.Select(a => a.Id).ToHashSet(), paid.Amount - offer.Sum(d => d.Amount),
            start => DisplayFormats.Current.PaddedDayMonth(DayLayout.Local(start, Zone))).ConfigureAwait(true);
    }

    /// <summary>Ganz zurück und nichts zu tun: Toast. Sonst bleibt die Meldung stehen, als Erfolg oder, wenn etwas offen ist, als Warnung.</summary>
    private void ShowReturnReport(DepositReturnReport? report)
    {
        if (report is null || report.Outcomes.Count == 0)
        {
            return;
        }

        if (report.Toast is { } toast)
        {
            ShowToast?.Invoke(toast);
        }
        else
        {
            ReportReturn?.Invoke(report.Title, report.Text, report.Failed ? Controls.InfoBarSeverity.Warning : Controls.InfoBarSeverity.Success);
        }
    }

    private string ReturnCurrency => ReturnableDeposit?.Currency ?? "EUR";

    /// <summary>Online bezahlt, aber ohne Beleg: „Anzahlung retournieren“ erfasst das nicht.</summary>
    private decimal UnreceiptedOnline => OnlinePaid is { } online && !ServerRefundsOnline ? online.Amount : 0;

    /// <summary>Alles, was zu diesem Termin bezahlt ist, soweit das Panel es kennt.</summary>
    private decimal PaidTotal(AispaStudio.Contracts.ReturnableDeposit offer) => UnreceiptedOnline + (RegisterPaid?.Amount ?? offer.Amount);

    /// <summary>
    /// Was „Wer sagt ab?“ verspricht, tut der Server: Er erstattet nur eine online bezahlte Anzahlung mit Beleg oder mit noch entstehendem Beleg. Eine online bezahlte
    /// ohne Beleg (Fehler) und eine an der Kassa bezahlte bleiben, bis jemand sie von Hand zurückgibt.
    /// </summary>
    private string? WhoText(AispaStudio.Contracts.ReturnableDeposit? offer = null)
    {
        if (PaidDeposit is not { } paid)
        {
            return null;
        }

        string Format(decimal amount, string currency) => Money.Format(amount, currency);
        // Zusätzlich an der Kassa bezahlt: Der Beleg der Online-Zahlung entsteht dann nie, der Server erstattet sie nicht selbst.
        var onlineRefunds = ServerRefundsOnline;
        // Fehlt einer Online-Zahlung der Beleg, bleibt die Warnung dazu stehen, auch neben dem Kästchen.
        if (offer is not null && UnreceiptedOnline == 0)
        {
            return T(offer.Online ? TextKeys.Keys.Appointment.Cancel.WhoOnlineOffer : TextKeys.Keys.Appointment.Cancel.WhoRegisterOffer,
                new { amount = Format(offer.Amount, paid.Currency) });
        }

        return (onlineRefunds, RegisterPaid) switch
        {
            (true, _) => T(TextKeys.Keys.Appointment.Cancel.WhoOnline, new { amount = Format(paid.Amount, paid.Currency) }),
            (false, _) when OnlinePaid is not null => T(TextKeys.Keys.Appointment.Cancel.WhoManual, new { amount = Format(paid.Amount + (RegisterPaid?.Amount ?? 0), paid.Currency) }),
            _ => T(TextKeys.Keys.Appointment.Cancel.WhoRegister, new { amount = Format(paid.Amount, paid.Currency) }),
        };
    }

    /// <summary>
    /// Zweite Zeile der Storno-Rückfrage (Durchsicht 19.11.2026, Befund 23): Mit bezahlter Anzahlung kündigt sie die Frage „Wer sagt ab?“ an; bei einer Serie nennt
    /// <see cref="PaidDepositsNoticeAsync"/> dazu, was bei „Diesen und alle folgenden“ bleibt. Ohne Verbindung und ohne bekannte Anzahlung sagt sie, was dann gilt.
    /// </summary>
    private string? DepositNotice => PaidDeposit is { } paid
        ? T(CanCancelFollowing ? TextKeys.Keys.Appointment.Deposit.AskWhoSeriesNotice : TextKeys.Keys.Appointment.Deposit.AskWhoNotice,
            new { amount = Money.Format(paid.Amount, paid.Currency) })
        : Api.IsOffline ? T(TextKeys.Keys.Appointment.Deposit.OfflineCancelNotice) : null;

    /// <summary>
    /// Bezahlte Anzahlungen, die beim Stornieren einer Serie oder ganzen Buchung nicht erstattet werden (T-274); Anzahl und Summe rechnet der Server.
    /// <c>null</c> ohne Anzahlung. Lassen sie sich nicht laden, sagt der Hinweis das, das Stornieren geht trotzdem.
    /// </summary>
    private async Task<(string? Notice, PaidDepositSummary? Paid)> PaidDepositsNoticeAsync(string route, string key)
    {
        var result = await Api.GetAsync<PaidDepositSummary>(route).ConfigureAwait(true);
        return result.Value switch
        {
            null => (T(TextKeys.Keys.Appointment.Deposit.CancelUnknown), null),
            { Count: 0 } => (null, null),
            var paid => (T(key, new { count = paid.Count, amount = Money.Format(paid.Amount, paid.Currency) }), paid),
        };
    }

    /// <summary>Anfordern, solange es keine Anzahlung gibt; erneut senden, solange sie nicht bezahlt ist.</summary>
    public bool CanRequestDeposit => MayBook && IsBooked
        && (DepositState is { } deposit ? deposit.Status is OnlineDepositStatus.Pending or OnlineDepositStatus.Failed : DepositOffer is not null);

    public string RequestDepositText => DepositState is null ? T(TextKeys.Keys.Appointment.View.RequestDepositText) : T(TextKeys.Keys.Appointment.View.RequestDepositText2);

    public bool HasDepositState => DepositState is not null;

    public string DepositTitle => DepositState is { Percent: >= 100 } ? T(TextKeys.Keys.Appointment.Deposit.Prepayment) : T(TextKeys.Keys.Appointment.Deposit.DownPayment);

    /// <summary>„Bezahlt, Anzahlungsbeleg erstellt · 30,00 € (30 %) am 19.10.2026 09:00“.</summary>
    public string DepositStateText => DepositState is { } deposit ? DepositStateLine(deposit) : "";

    private string DepositStateLine(DepositStaffDto deposit)
    {
        var status = DepositStatusText(deposit);
        var amount = Money.Format(deposit.Amount, deposit.Currency);
        return deposit.PaidAt is { } paid
            ? T(TextKeys.Keys.Appointment.Deposit.StateLinePaid, new { status, amount, percent = deposit.Percent, date = Stamp(paid) })
            : T(TextKeys.Keys.Appointment.Deposit.StateLine, new { status, amount, percent = deposit.Percent });
    }

    /// <summary>Erklärung des Servers, Frist und Fehler unter dem Stand.</summary>
    public IReadOnlyList<string> DepositLines
    {
        get
        {
            if (DepositState is not { } deposit)
            {
                return DepositOffer is { } offer
                    ? [T(TextKeys.Keys.Appointment.Deposit.Offer, new { percent = offer.Percent, amount = Money.Format(offer.Amount, offer.Currency) })]
                    : [];
            }

            List<string> lines = [];
            AddIfPresent(lines, deposit.Hint);
            if (deposit is { ReleaseAt: { } release, Status: OnlineDepositStatus.Pending or OnlineDepositStatus.Failed })
            {
                lines.Add(T(TextKeys.Keys.Appointment.Deposit.ReleaseAt, new { date = Stamp(release) }));
            }

            AddIfPresent(lines, deposit.Error);
            return lines;
        }
    }

    /// <summary>Lädt Stand und offene Anzahlung; ohne Anzahlung oder bei einem Fehler zeigt das Panel nichts. Solange der Beleg entsteht, fragt es nach.</summary>
    public async Task LoadDepositAsync()
    {
        _firstDepositLoad = LoadDepositOnceAsync();
        await _firstDepositLoad.ConfigureAwait(true);
        for (var i = 0; i < StatusPolls && DepositState?.Status == OnlineDepositStatus.Paid; i++)
        {
            await Task.Delay(StatusPollInterval).ConfigureAwait(true);
            await LoadDepositOnceAsync().ConfigureAwait(true);
        }
    }

    private async Task LoadDepositOnceAsync()
    {
        await LoadDepositStateAsync().ConfigureAwait(true);
        if (MayBook && CollectDepositRequested is not null)
        {
            RegisterDeposit = (await Api.GetAsync<RegisterDepositDto>($"api/appointments/{Appointment.Id}/deposit/register").ConfigureAwait(true)).Value;
        }

        if (MayReturnDeposit)
        {
            ReturnableDeposit = (await Api.GetAsync<DepositReturnInfo>($"api/appointments/{Appointment.Id}/deposit-return").ConfigureAwait(true)).Value;
        }
    }

    private async Task LoadDepositStateAsync()
    {
        DepositState = (await Api.GetAsync<DepositStaffDto>($"api/appointments/{Appointment.Id}/deposit").ConfigureAwait(true)).Value;
        DepositOffer = DepositState is null && IsBooked && MayBook
            && (await Api.GetAsync<DepositRequestOffer>($"api/appointments/{Appointment.Id}/deposit/offer").ConfigureAwait(true)).Value is { Possible: true } offer
            ? offer
            : null;
    }

    [RelayCommand]
    private async Task RequestDepositAsync()
    {
        var result = await Api.PostAsync<DepositStaffDto>($"api/appointments/{Appointment.Id}/deposit/request", null).ConfigureAwait(true);
        if (result.Value is not { } deposit)
        {
            ShowFailure(T(TextKeys.Keys.Appointment.Link.NotSent), result.Error);
            return;
        }

        DepositState = deposit;
        DepositOffer = null;
        ShowToast?.Invoke(T(TextKeys.Keys.Appointment.Link.Sent));
    }

    private string DepositStatusText(DepositStaffDto deposit) => deposit switch
    {
        { Voided: true } => T(TextKeys.Keys.Appointment.Deposit.Status.Voided),
        { Status: OnlineDepositStatus.Pending } => T(TextKeys.Keys.Appointment.Deposit.Status.Pending),
        { Status: OnlineDepositStatus.Paid } => T(TextKeys.Keys.Appointment.Deposit.Status.Paid),
        { Status: OnlineDepositStatus.Receipted } => T(TextKeys.Keys.Appointment.Deposit.Status.Receipted),
        { Status: OnlineDepositStatus.Failed } => T(TextKeys.Keys.Appointment.Deposit.Status.Failed),
        { Status: OnlineDepositStatus.Cancelled } => T(TextKeys.Keys.Appointment.Deposit.Status.Cancelled),
        { Status: OnlineDepositStatus.Refunded } => T(TextKeys.Keys.Appointment.Deposit.Refunded),
        _ => T(TextKeys.Keys.Appointment.Deposit.Status.Released),
    };

    /// <summary>
    /// „Anzahlung retournieren …“: fragt nach (Rückfragedialog, Design-Brief 5.27) mit Pflichtgrund; erst „Retournieren“ stellt den Storno-Beleg aus. Ohne Grund fragt der Dialog noch einmal.
    /// </summary>
    [RelayCommand]
    private async Task ReturnDepositAsync()
    {
        if (ReturnableDeposit is not { CanReturn: true } deposit)
        {
            return;
        }

        var amount = Money.Format(deposit.Amount, deposit.Currency);
        var reason = "";
        var hint = "";
        while (reason.Length == 0)
        {
            var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Appointment.View.Text2),
                T(TextKeys.Keys.Appointment.View.Text3, new { hint, amount, way = deposit.Way }),
                T(TextKeys.Keys.Appointment.Deposit.ReturnAction), InputLabel: T(TextKeys.Keys.Appointment.View.Text4))).ConfigureAwait(true);
            if (!answer.IsConfirmed)
            {
                return;
            }

            reason = answer.Input?.Trim() ?? "";
            hint = T(TextKeys.Keys.Appointment.Deposit.ReasonMissing) + " ";
        }

        var failureTitle = T(TextKeys.Keys.Appointment.Deposit.NotReturned);
        var result = await Api.PostAsync<ReceiptDto>($"api/appointments/{Appointment.Id}/deposit-return", new DepositReturnRequest(reason, ReceiptId: deposit.ReceiptId)).ConfigureAwait(true);
        if (result.Value is not { } receipt)
        {
            ShowFailure(failureTitle, result.Error);
            return;
        }

        // Der Stand an der Kassa (bezahlt, retournierbar) ist nach dem Storno-Beleg ein anderer: alles neu laden, nicht nur den Online-Teil; eine frühere Fehlermeldung ist erledigt.
        await LoadDepositOnceAsync().ConfigureAwait(true);
        ProblemResolved?.Invoke(failureTitle);
        var outcome = Returns(deposit.Currency).Returned(receipt, deposit.Online, deposit.Terminal);
        if (outcome.Card != 0 && ReportReturn is not null)
        {
            ReportReturn(T(TextKeys.Keys.Appointment.DepositReturn.Title), outcome.Line, Controls.InfoBarSeverity.Success);
        }
        else
        {
            ShowToast?.Invoke(T(TextKeys.Keys.Appointment.Deposit.Returned, new { registerCode = receipt.RegisterCode, number = receipt.Number }));
        }
    }
}
