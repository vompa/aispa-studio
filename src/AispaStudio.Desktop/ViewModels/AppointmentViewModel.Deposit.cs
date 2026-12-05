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
    [NotifyPropertyChangedFor(nameof(HasReturnableDeposit), nameof(DepositText), nameof(HasDepositCard))]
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

    public bool HasDepositCard => DepositState is not null || DepositOffer is not null || HasReturnableDeposit;

    /// <summary>
    /// Zweite Zeile der Storno-Rückfrage (Durchsicht 19.11.2026, Befund 23): Ist eine Anzahlung bezahlt und nicht storniert oder erstattet, bleibt sie beim Stornieren bestehen; die Rückgabe läuft
    /// über „Anzahlung retournieren“. Ohne bezahlte Anzahlung keine Zeile.
    /// </summary>
    public string? DepositKeptNotice => DepositState is { Voided: false, Status: OnlineDepositStatus.Paid or OnlineDepositStatus.Receipted } deposit
        ? T(TextKeys.Keys.Appointment.Deposit.KeptNotice, new { amount = Money.Format(deposit.Amount, deposit.Currency) })
        : null;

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
        await LoadDepositOnceAsync().ConfigureAwait(true);
        for (var i = 0; i < StatusPolls && DepositState?.Status == OnlineDepositStatus.Paid; i++)
        {
            await Task.Delay(StatusPollInterval).ConfigureAwait(true);
            await LoadDepositOnceAsync().ConfigureAwait(true);
        }
    }

    private async Task LoadDepositOnceAsync()
    {
        await LoadDepositStateAsync().ConfigureAwait(true);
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

        var result = await Api.PostAsync<ReceiptDto>($"api/appointments/{Appointment.Id}/deposit-return", new DepositReturnRequest(reason)).ConfigureAwait(true);
        if (result.Value is not { } receipt)
        {
            ShowFailure(T(TextKeys.Keys.Appointment.Deposit.NotReturned), result.Error);
            return;
        }

        ReturnableDeposit = null;
        await LoadDepositStateAsync().ConfigureAwait(true);
        ShowToast?.Invoke(T(TextKeys.Keys.Appointment.Deposit.Returned, new { registerCode = receipt.RegisterCode, number = receipt.Number }));
    }
}
