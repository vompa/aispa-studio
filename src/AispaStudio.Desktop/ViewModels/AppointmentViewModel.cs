using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Ausgewählter Termin: Einzelheiten, Einchecken, Erledigt, Nicht erschienen, Stornieren. Bei einer gemeinsamen Buchung (Paar, Spa-Tag)
/// stehen die anderen Termine dabei, und die ganze Buchung lässt sich stornieren oder verschieben.
/// </summary>
public partial class AppointmentViewModel(
    IWorkstationApi api,
    AppointmentDto appointment,
    string employeeName,
    string roomName,
    TimeZoneInfo zone,
    bool canChangeStatus,
    bool canCancel,
    Func<AppointmentDto, Task> changed,
    Action close,
    Func<AppointmentDto, Task>? checkout = null,
    Func<Guid, Task>? showCustomer = null,
    IReadOnlyList<AppointmentDto>? group = null,
    Func<GroupBookingResult, Task>? groupChanged = null,
    string? currency = null,
    SeriesInfo? series = null,
    Func<SeriesResult, Task>? seriesChanged = null,
    Func<DateTimeOffset, Task<string?>>? moveTo = null,
    ITranslator? translator = null) : LocalizedViewModel(translator, nameof(ShowRecordText), nameof(DepositTitle), nameof(PaymentText), nameof(SeriesText), nameof(TimeBar), nameof(PanelTitle),
        nameof(Duration), nameof(BoundText), nameof(ShowAccessesText), nameof(ShowRecordName), nameof(AnamnesisStateText), nameof(AnamnesisChipText), nameof(RequestCardText),
        nameof(ConsentText), nameof(RequestDepositText), nameof(BookedBy), nameof(CancelOneText), nameof(CompleteHint),
        nameof(NoShowHint), nameof(StatusText), nameof(GroupTitle), nameof(AnamnesisScans), nameof(TabletLinkValidity),
        nameof(DepositText), nameof(DepositStateText), nameof(DepositLines), nameof(RegisterDepositPaidText), nameof(CardStateText),
        nameof(CardLines), nameof(BoundText), nameof(SeriesRuleHint), nameof(CreateSeriesText), nameof(LateCancelNotice),
        nameof(CheckInGroupText), nameof(Title), nameof(PanelTabText), nameof(PanelCloseTip))
{
    protected override void RenewChoiceLists()
    {
        RenewConsentLanguages();
        RenewIntervals();
    }

    private IWorkstationApi Api => api;

    private Func<AppointmentDto, Task> Changed => changed;

    private TimeZoneInfo Zone => zone;

    private bool MayBook => canCancel;

    private SeriesInfo? Series => series;

    private Func<SeriesResult, Task>? SeriesChanged => seriesChanged;

    public AppointmentDto Appointment { get; } = appointment;

    public string Title => GuestName(Appointment, Translator);

    public string TimeText => DayLayout.TimeText(Appointment.Start, Appointment.End, zone);

    public string Details => $"{Appointment.TreatmentName} · {employeeName} · {roomName}";

    public string Initials => Appointment.PlaceholderGuest is { } number ? $"G{number}" : DayLayout.Initials(Appointment.CustomerName);

    public string Treatment => Appointment.TreatmentName;

    public string EmployeeName => employeeName;

    public string RoomName => roomName;

    public string DateText => DayLayout.DateText(DateOnly.FromDateTime(DayLayout.Local(Appointment.Start, zone)));

    /// <summary>Kurzes Datum für Rückfragen („Do. 12.11.“, design.md 5.27).</summary>
    private string ShortDateText => DayLayout.ShortDay(DateOnly.FromDateTime(DayLayout.Local(Appointment.Start, zone)));

    public string Duration => T(TextKeys.Keys.Appointment.Head.Duration, new { minutes = (Appointment.End - Appointment.Start).TotalMinutes.ToString("0", System.Globalization.CultureInfo.CurrentCulture) });

    /// <summary>Die Behandlung im Katalog: weichen Vor- oder Nachbereitung des Termins davon ab, steht „(geändert)“ dahinter.</summary>
    public TreatmentDto? CatalogTreatment { get; init; }

    /// <summary>Meldet einen abgelehnten Aufruf (Titel, Begründung) als Meldung oben im Kalender (InfoBar); ohne sie steht der Fehler im Panel.</summary>
    public Action<string, string?>? ReportProblem { get; init; }

    /// <summary>Das Ergebnis einer Rückgabe nach der Absage, das stehen bleibt; mit seiner Schwere.</summary>
    public Action<string, string, Controls.InfoBarSeverity>? ReportReturn { get; init; }

    /// <summary>Nach einer Absage ging vielleicht schon Geld zurück: „Rückgängig“ gibt es dafür nicht.</summary>
    public Action<Guid>? DepositReturnedOnCancel { get; init; }

    /// <summary>
    /// Ä281: Der Server hat die Änderung abgelehnt, weil der Termin inzwischen anderswo geändert wurde (aktueller Termin, Meldung). Der Kalender
    /// zeigt dann den aktuellen Stand mit der Meldung oben im Panel; gespeichert wird nichts ein zweites Mal.
    /// </summary>
    public Action<AppointmentDto, string>? Stale { get; init; }

    /// <summary>Gibt eine Ablehnung wegen eines veralteten Stands an <see cref="Stale"/> weiter; <c>true</c>, wenn sie damit erledigt ist.</summary>
    private bool ReportedStale<T>(ApiResult<T> result)
    {
        if (result.Rejection is not { Current: { } current } rejection || Stale is not { } stale)
        {
            return false;
        }

        stale(current, rejection.Message);
        return true;
    }

    /// <summary>
    /// Die Zeit, die der Termin bindet: „Gebunden 10:25–12:10 · Vorb. 5 · Nachb. 10 · Puffer 10 Min.“; Teile mit 0 Minuten fehlen.
    /// Weichen die Zeiten von der Behandlung ab, steht „(geändert)“ dahinter. Mit Einwirkzeit folgt in einer zweiten Zeile der ganze Ablauf
    /// („Vorb. 5 · Hände 20 · Einwirken 20 · Ausarbeiten 20 · Nachb. 10 Min.“).
    /// </summary>
    public string BoundText
    {
        get
        {
            var parts = DayLayout.TimeParts(Appointment, Translator).ToList();
            var flow = "";
            if (DayLayout.ProcessingOf(Appointment).Processing > 0)
            {
                var steps = string.Join(" · ", DayLayout.FlowParts(Appointment, Translator));
                flow = "\n" + T(TextKeys.Keys.Appointment.Bound.FlowMinutes, new { flow = steps });
            }

            if (parts.Count == 0)
            {
                return T(TextKeys.Keys.Appointment.View.BoundText, new { flow });
            }

            var time = DayLayout.TimeText(Appointment.BlockedFrom, Appointment.BlockedUntil, zone);
            var times = string.Join(" · ", parts);
            return DayLayout.IsTimesChanged(Appointment, CatalogTreatment)
                ? T(TextKeys.Keys.Appointment.Bound.Changed, new { time, times, flow })
                : T(TextKeys.Keys.Appointment.Bound.Unchanged, new { time, times, flow });
        }
    }

    public bool IsBooked => Appointment.Status == AppointmentStatus.Booked;

    public bool IsCheckedIn => Appointment.Status == AppointmentStatus.CheckedIn;

    public bool IsDone => Appointment.Status == AppointmentStatus.Completed;

    public bool IsProblem => Appointment.Status is AppointmentStatus.NoShow or AppointmentStatus.Cancelled;

    /// <summary>Einchecken nur vor der Behandlung und nur am Tag des Termins (L1); Erledigt und Nicht erschienen erst ab dem Tag des Termins, wie der Server es prüft.</summary>
    public bool ShowCheckIn => CanChangeStatus && IsBooked && IsOnToday;

    public bool ShowComplete => HasStatusActions && !IsOnFutureDay;

    public bool ShowNoShow => CanChangeStatus && IsBooked && !IsOnFutureDay;

    /// <summary>Grund am gesperrten Knopf hinter „Mehr“.</summary>
    public string CompleteHint => IsOnFutureDay ? FutureDayHint : T(TextKeys.Keys.Appointment.View.CompleteHint);

    public string NoShowHint => IsOnFutureDay ? FutureDayHint : T(TextKeys.Keys.Appointment.View.NoShowHint);

    private string FutureDayHint => T(TextKeys.Keys.Appointment.Status.FutureDayHint);

    private DateOnly AppointmentDay => DateOnly.FromDateTime(DayLayout.Local(Appointment.Start, zone));

    /// <summary>Der Termin liegt am heutigen Tag des Standorts.</summary>
    public bool IsOnToday => AppointmentDay == LocalToday;

    private bool IsOnFutureDay => AppointmentDay > LocalToday;

    /// <summary>Erledigt oder Nicht erschienen stehen hinter „Mehr“, an künftigen Tagen gesperrt mit Grund.</summary>
    private bool HasStatusActions => CanChangeStatus && Appointment.Status is AppointmentStatus.Booked or AppointmentStatus.CheckedIn;

    /// <summary>
    /// Hinter „Mehr“ steht etwas: Erledigt, Nicht erschienen, Wiederholen, Zeiten ändern, die Bestätigung, die Kalenderdatei oder Termin stornieren (M1, 19.11.2026).
    /// Einchecken zurücknehmen steht im Aktionsblock (Ä81).
    /// </summary>
    public bool HasMore => HasStatusActions || CanRepeat || CanChangeTimes || CanConfirm || CanSaveCalendarFile || CanCancel;

    /// <summary>„Mehr“ › „Kalenderdatei …“ (Export/Import, Aufgabe C): der Termin als iCal für den Gast, bei einer Buchung mit mehreren Teilen alle Teile; nicht bei Stornierten.</summary>
    public bool CanSaveCalendarFile => Appointment.Status != AppointmentStatus.Cancelled;

    public ExportOption CalendarFileOption => ExportOption.For(ExportFormat.Ics, () => $"api/appointments/{Appointment.Id}/ics", T(TextKeys.Keys.Appointment.Export.CalendarFile));

    /// <summary>Holt die Kalenderdatei und speichert sie über den Dialog des Fensters (<see cref="FileSaver"/>); danach „Gespeichert: …“ unten.</summary>
    public ExportViewModel CalendarFile => _calendarFile ??= new ExportViewModel(api, [CalendarFileOption], translator: Translator)
    {
        Files = FileSaver,
        Saved = text => ShowToast?.Invoke(text),
        Failed = text => ReportProblem?.Invoke(T(TextKeys.Keys.Appointment.CalendarFile.NotSaved), text),
    };

    /// <summary>Der Speicherdialog des Fensters; der Kalender reicht ihn beim Öffnen des Panels weiter.</summary>
    public IFileSaver? FileSaver { get; init; }

    private ExportViewModel? _calendarFile;

    public string Price => Money.Format(Appointment.Price, currency);

    public string? Note => Appointment.Note;

    /// <summary>Treatwell-Buchung: „Vorab über Treatwell bezahlt: 35,00 €“ oder „Zahlt vor Ort“.</summary>
    public string? PaymentText => PlatformText.Payment(Appointment.PlatformPayment, Appointment.PrepaidAmount, currency, Translator);

    public bool HasPaymentText => PaymentText is not null;

    /// <summary>Die Buchung ist in Treatwell noch anzunehmen (bis die Rezeption „In Treatwell angenommen“ sagt).</summary>
    public bool ShowAcceptPending => Appointment is { AcceptInPlatformPending: true, Status: not AppointmentStatus.Cancelled };

    public bool ShowAssignmentOpen => Appointment is { CustomerAssignmentOpen: true, Status: not AppointmentStatus.Cancelled };

    public bool CanConfirmAccepted => MayBook;

    [RelayCommand]
    private async Task PlatformAcceptedAsync()
    {
        var result = await api.PostAsync<AppointmentDto>($"api/appointments/{Appointment.Id}/platform-accepted", null).ConfigureAwait(true);
        await DoneAsync(result).ConfigureAwait(true);
    }

    public string StatusText => Appointment.Status switch
    {
        AppointmentStatus.Booked when Appointment.HeldSince is not null => CalendarItem.HeldName(Translator),
        AppointmentStatus.Booked => T(TextKeys.Keys.Appointment.Status.Booked),
        AppointmentStatus.CheckedIn when Appointment.StartedAt is not null => CalendarItem.RunningName(Translator),
        AppointmentStatus.CheckedIn => T(TextKeys.Keys.Appointment.Status.CheckedIn),
        AppointmentStatus.Completed => T(TextKeys.Keys.Appointment.Status.Completed),
        AppointmentStatus.NoShow => T(TextKeys.Keys.Appointment.View.StatusText),
        _ => T(TextKeys.Keys.Appointment.Status.Cancelled),
    };

    public bool CanChangeStatus { get; } = canChangeStatus && appointment.Status != AppointmentStatus.Cancelled;

    public bool CanCancel { get; } = canCancel && appointment.Status is AppointmentStatus.Booked or AppointmentStatus.CheckedIn;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ErrorOnTop), nameof(ErrorInMove))]
    public partial string? Error { get; set; }

    /// <summary>Die neue Zeit ist nicht frei (Zeiten ändern, Buchung verschieben): Liste der Belegungen in Ortszeit.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConflictOnTop), nameof(ConflictInMove))]
    public partial ConflictNotice? Conflict { get; private set; }

    // Ortsregel (meldungen.md, M7): die Meldung steht direkt über dem Knopf der Aktion; bei offener Verschieben-Karte also in dieser Karte, sonst oben im Panel.
    public bool ErrorOnTop => Error is not null && !IsMovingToDay;

    public bool ErrorInMove => Error is not null && IsMovingToDay;

    public bool ConflictOnTop => Conflict is not null && !IsMovingToDay;

    public bool ConflictInMove => Conflict is not null && IsMovingToDay;

    /// <summary>Was der Kalender der Konfliktmeldung mitgibt: Termin markieren, „Zum Konflikt“, Gegenstück von Person und Raum.</summary>
    public ConflictLinks? Links { get; init; }

    private ConflictNotice? ConflictOf<T>(ApiResult<T> result) => ConflictOf(result.Rejection);

    private ConflictNotice? ConflictOf(BookingRejected? rejection) =>
        ConflictNotice.From(rejection, zone, DateOnly.FromDateTime(DayLayout.Local(Appointment.Start, zone)), Links ?? new ConflictLinks(null), translator: Translator);

    [RelayCommand]
    private Task CheckInAsync() => SetStatusAsync(AppointmentStatus.CheckedIn);

    [RelayCommand]
    private Task CompleteAsync() => SetStatusAsync(AppointmentStatus.Completed);

    [RelayCommand]
    private Task NoShowAsync() => SetStatusAsync(AppointmentStatus.NoShow);

    private const string DefaultCancelReason = "An der Rezeption storniert";

    /// <summary>Vorbelegung des Grunds bei einer Absage innerhalb der Stornofrist (L3), damit der Verlauf es zeigt.</summary>
    private const string LateCancelReason = "Kurzfristig an der Rezeption storniert";

    [ObservableProperty]
    public partial string CancelReason { get; set; } = DefaultCancelReason;

    /// <summary>
    /// Hinweis in der Storno-Rückfrage (L3, meldungen.md M3): Liegt die Absage innerhalb der Stornofrist, nennt er die Frist, die Gebühr laut Regel
    /// und wer sie belasten kann; außerhalb der Frist oder ohne Regel keiner. Frist und Gebühr kommen vom Server (<see cref="CancellationDeadlineAt"/>).
    /// </summary>
    public string? LateCancelNotice
    {
        get
        {
            if (CancellationDeadlineAt is not { } deadline || Time.GetUtcNow() <= deadline)
            {
                return null;
            }

            var until = T(TextKeys.Keys.Appointment.Cancel.WithinDeadline, new { date = $"{DisplayFormats.Current.PaddedDayMonth(DayLayout.Local(deadline, zone))} {DayLayout.Local(deadline, zone):HH:mm}" });
            if (LateCancelFeePercent <= 0)
            {
                return until;
            }

            return MayChargeFee
                ? T(TextKeys.Keys.Appointment.Cancel.FeeChargeable, new { until, lateCancelFeePercent = LateCancelFeePercent })
                : T(TextKeys.Keys.Appointment.Cancel.FeeByLead, new { until, lateCancelFeePercent = LateCancelFeePercent });
        }
    }

    /// <summary>
    /// Stornieren fragt nach (Rückfragedialog, Design-Brief 5.27): die Frage als Titel, zuerst die Folge, ein Feld für den Grund und die Aktion;
    /// bei einer Serie zusätzlich „Diesen und alle folgenden“. „Abbrechen“ lässt den Termin, wie er ist.
    /// </summary>
    [RelayCommand]
    public Task AskCancelAsync() => AskCancelWithFeeAsync(null);

    /// <summary>Hinweis oben im Panel, wenn ein Auftrag aus „KI und Hilfe“ den Termin geöffnet hat (Ä319).</summary>
    [ObservableProperty]
    public partial string? AssistantNote { get; set; }

    /// <summary>Wie <see cref="AskCancelAsync()"/>; <paramref name="fee"/> ist der Satz zur Gebühr laut Stornoregel (Auftrag „sag … ab“, Ä319) und steht in der Rückfrage.</summary>
    public async Task AskCancelWithFeeAsync(string? fee)
    {
        if (!CanCancel)
        {
            return;
        }

        // Ob eine Anzahlung bezahlt ist und wie die Stornofrist lautet, steht erst nach dem ersten Laden fest; sonst ginge die Frage „Wer sagt ab?“ verloren.
        // Auf das Nachfragen nach dem Beleg (bis 60 s) wartet die Rückfrage nicht; zeigt das Panel währenddessen einen anderen Termin, entfällt sie.
        var wasShown = ShownAppointment?.Invoke() == Appointment.Id;
        // Ohne Verbindung geht nur das einzelne Storno.
        var series = CanCancelFollowing && !Api.IsOffline
            ? PaidDepositsNoticeAsync($"api/appointments/{Appointment.Id}/series/following-deposits", TextKeys.Keys.Appointment.Deposit.CancelSeries)
            : Task.FromResult<(string? Notice, PaidDepositSummary? Paid)>(default);
        await Task.WhenAll(_firstDepositLoad, _firstCardLoad, series).ConfigureAwait(true);
        if (wasShown && ShownAppointment?.Invoke() != Appointment.Id)
        {
            return;
        }

        var lateNotice = LateCancelNotice;
        var (seriesNotice, seriesPaid) = await series.ConfigureAwait(true);
        string?[] notices = [lateNotice, DepositNotice, seriesNotice];
        var notice = notices.Any(n => n is not null) ? string.Join('\n', notices.OfType<string>()) : null;
        var reason = lateNotice is not null && CancelReason == DefaultCancelReason ? LateCancelReason : CancelReason;
        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Appointment.View.Text5),
            $"{T(TextKeys.Keys.Appointment.Cancel.Message, new { title = Title, date = ShortDateText, time = TimeText })}{(fee is null ? "" : $" {fee}")}", CancelOneText,
            AlternativeText: CanCancelFollowing ? T(TextKeys.Keys.Appointment.View.Text6) : null, InputLabel: T(TextKeys.Keys.Appointment.Cancel.ReasonLabel), InputText: reason, Notice: notice)).ConfigureAwait(true);
        if (answer.Choice == ConfirmChoice.Cancelled)
        {
            return;
        }

        CancelReason = answer.Input ?? CancelReason;
        await (answer.Choice == ConfirmChoice.Confirmed ? CancelSingleAsync() : AskReturnAndCancelFollowingAsync(seriesPaid)).ConfigureAwait(true);
    }

    /// <summary>Nur diesen Termin stornieren; mit bezahlter Anzahlung fragt die App vorher, wer absagt (T-269).</summary>
    private async Task CancelSingleAsync()
    {
        if (PaidDeposit is null)
        {
            await CancelAppointmentAsync().ConfigureAwait(true);
            return;
        }

        var offer = await FreshReturnOfferAsync().ConfigureAwait(true);
        var who = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Appointment.Cancel.WhoTitle), WhoText(offer) ?? "",
            T(TextKeys.Keys.Appointment.Cancel.GuestAction), AlternativeText: T(TextKeys.Keys.Appointment.Cancel.SpaAction),
            OptionText: offer is null ? null : ReturnOptionText([offer], ReturnCurrency))).ConfigureAwait(true);
        if (who.Choice == ConfirmChoice.Cancelled)
        {
            return;
        }

        var byBusiness = who.Choice == ConfirmChoice.Alternative;
        // „Spa sagt ab“ erstattet eine online bezahlte Anzahlung selbst; eine zweite Rückgabe gäbe nur eine falsche Meldung.
        if (offer is null || !who.Option || (byBusiness && offer.Online))
        {
            await SendCancelAsync(byBusiness).ConfigureAwait(true);
            return;
        }

        var rest = PaidTotal(offer) - offer.Amount;
        var returns = Returns(ReturnCurrency);
        await SendCancelAsync(byBusiness, (cancelled, queued) => returns.RunAsync([offer], cancelled, rest, queued: queued)).ConfigureAwait(true);
    }

    /// <summary>
    /// Wie <see cref="ReturnOffer"/>, frisch vom Server: Seit dem Öffnen des Termins kann die Frist verstrichen oder die Anzahlung schon zurück sein.
    /// </summary>
    private async Task<AispaStudio.Contracts.ReturnableDeposit?> FreshReturnOfferAsync()
    {
        if (ReturnOffer is null)
        {
            return null;
        }

        ReturnableDeposit = (await Api.GetAsync<DepositReturnInfo>($"api/appointments/{Appointment.Id}/deposit-return").ConfigureAwait(true)).Value;
        return ReturnOffer;
    }

    /// <summary>Die Anzahlung dieses Termins, die die Rückfrage mit zurückgeben kann: Recht, offen, rechtzeitig und mit Verbindung; sonst <c>null</c>.</summary>
    private AispaStudio.Contracts.ReturnableDeposit? ReturnOffer =>
        MayReturnDeposit && !Api.IsOffline && ReturnableDeposit is { CanReturn: true, InTime: true, Mixed: false } info
            ? new AispaStudio.Contracts.ReturnableDeposit(Appointment.Id, Appointment.Start, info.Amount, info.ReceiptId, info.Online, info.Terminal)
            : null;

    [RelayCommand]
    private Task CancelAppointmentAsync() => SendCancelAsync(byBusiness: false);

    /// <summary>Ohne Verbindung wird die Absage samt der Wahl „Spa sagt ab“ vorgemerkt.</summary>
    private async Task SendCancelAsync(bool byBusiness, Func<IReadOnlySet<Guid>, bool, Task<DepositReturnReport>>? returnDeposit = null)
    {
        var reason = string.IsNullOrWhiteSpace(CancelReason) ? "An der Rezeption storniert" : CancelReason.Trim();
        // „Spa sagt ab“ erstattet der Server eine online bezahlte Anzahlung selbst, auch ohne Recht oder nach der Frist. Vor der Absage lesen.
        var refunded = byBusiness && ServerRefundsOnline ? OnlinePaid : null;
        var result = await api.PostOrQueueAsync($"api/appointments/{Appointment.Id}/cancel",
            new CancelAppointmentRequest(reason, Appointment.Version, byBusiness), T(TextKeys.Keys.Appointment.Cancel.HistoryLabel, new { appointment = Describe() }),
            Appointment with { Status = AppointmentStatus.Cancelled }).ConfigureAwait(true);
        // Erst absagen, dann zurückgeben; eine nur vorgemerkte Absage gibt nichts zurück.
        var report = returnDeposit is null || result.Value is null
            ? null
            : await returnDeposit(new HashSet<Guid> { Appointment.Id }, result.Queued).ConfigureAwait(true);
        // Vor dem Neuladen: sonst stünde „Rückgängig“ kurz da, obwohl das Geld schon zurück ist.
        var serverRefunds = refunded is not null && result.Value is not null && !result.Queued;
        if (serverRefunds || report is { MayHaveMovedMoney: true })
        {
            DepositReturnedOnCancel?.Invoke(Appointment.Id);
        }

        await DoneAsync(result).ConfigureAwait(true);
        ShowReturnReport(report);
        if (serverRefunds)
        {
            ShowToast?.Invoke(T(TextKeys.Keys.Appointment.DepositReturn.ToastOnline, new { amount = Money.Format(refunded!.Amount, refunded.Currency) }));
        }
    }

    // ---------- Stornierung und Einchecken zurücknehmen (Ä95, Ä97) ----------

    /// <summary>„Stornierung zurücknehmen“ im Panel eines stornierten Termins.</summary>
    public bool ShowRestore => MayBook && Appointment.Status == AppointmentStatus.Cancelled;

    /// <summary>„Einchecken zurücknehmen“ im Aktionsblock, nur solange nicht kassiert ist (ein erledigter Termin hat den Eintrag nicht; eine Rechnung der Kassa lehnt der Server ab).</summary>
    public bool ShowUndoCheckIn => CanChangeStatus && IsCheckedIn && !IsBilled;

    /// <summary>Der Termin steht auf einer Rechnung der Kassa (auch einer offenen): kassiert, das Einchecken lässt sich nicht mehr zurücknehmen.</summary>
    public bool IsBilled { get; init; }

    /// <summary>Der Termin steht auf einer bezahlten Rechnung: es gibt kein „Kassieren“ mehr (der Server lehnt es ohnehin ab).</summary>
    public bool IsSettled { get; init; }

    [RelayCommand]
    private Task UndoCheckInAsync() => SetStatusAsync(AppointmentStatus.Booked);

    private AppointmentRestorer Restorer => new(api, AskAsync, zone, result => ReportedStale(result), Translator);

    /// <summary>
    /// Fragt vor dem Zurücknehmen nach (<see cref="AppointmentRestorer"/>): wartet die Absage-Nachricht an den Gast noch, geht sie nie raus; ist sie schon raus, entscheidet das Team über eine Korrektur.
    /// Liegt der Termin in der Vergangenheit oder ist die Zeit belegt, nennt die Rückfrage den Grund und öffnet „Verschieben“.
    /// </summary>
    [RelayCommand]
    public async Task AskRestoreAsync()
    {
        if (!ShowRestore)
        {
            return;
        }

        Error = null;
        Conflict = null;
        Error = await ApplyAsync(Restorer.AskAsync(Appointment, Title, ShortDateText, TimeText)).ConfigureAwait(true);
    }

    /// <summary>Die Wahl aus der Rückfrage gilt auch, wenn das Team danach zu einer anderen Zeit zurücknimmt.</summary>
    private bool _restoreCorrection;

    /// <returns>Der Fehler, wenn es nicht ging, sonst <c>null</c>.</returns>
    private async Task<string?> ApplyAsync(Task<RestoreOutcome> restoring)
    {
        var outcome = await restoring.ConfigureAwait(true);
        _restoreCorrection = outcome.SendCorrection;
        if (outcome.Rejection is not null)
        {
            Conflict = ConflictOf(outcome.Rejection);
        }

        switch (outcome.Step)
        {
            case RestoreStep.Restored:
                IsMovingToDay = false;
                await changed(outcome.Restored!).ConfigureAwait(true);
                return null;
            case RestoreStep.NewTimeWanted:
                IsMovingToDay = true;
                return null;
            case RestoreStep.Failed:
                return outcome.Error;
            default:
                return null;
        }
    }

    // ---------- Vor- und Nachbereitung dieses Termins ändern ----------

    /// <summary>Wer buchen darf, ändert Vor- und Nachbereitung eines gebuchten oder eingecheckten Termins.</summary>
    public bool CanChangeTimes => MayBook && Appointment.Status is AppointmentStatus.Booked or AppointmentStatus.CheckedIn;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditingCard))]
    public partial bool IsEditingTimes { get; private set; }

    /// <summary>Eine Karte zum Bearbeiten ist offen (Zeiten, Notiz, Wiederholen, Verschieben): dann ist ihr Bestätigen der eine Primärknopf, nicht Einchecken oder Kassieren (W53).</summary>
    public bool IsEditingCard => IsEditingTimes || IsEditingNote || IsEditingSeries || IsMovingToDay;

    /// <summary>Vorbereitung in Minuten (0 bis 120), vorbelegt mit der des Termins.</summary>
    [ObservableProperty]
    public partial int TimesPreparation { get; set; }

    /// <summary>Nachbereitung in Minuten (0 bis 120), vorbelegt mit der des Termins.</summary>
    [ObservableProperty]
    public partial int TimesFollowUp { get; set; }

    /// <summary>Die Zeiten des Termins vor dem Ändern; was die Zahlenfelder davon abweicht, ist eine ungespeicherte Änderung.</summary>
    private int PreparationAtOpen => DayLayout.TimesOf(Appointment).Item1;

    private int FollowUpAtOpen => DayLayout.TimesOf(Appointment).Item2;

    [RelayCommand]
    public void BeginEditTimes()
    {
        if (!CanChangeTimes || IsEditingNote)
        {
            return;
        }

        var (preparation, followUp, _) = DayLayout.TimesOf(Appointment);
        TimesPreparation = preparation;
        TimesFollowUp = followUp;
        IsEditingTimes = true;
    }

    [RelayCommand]
    public void CancelEditTimes() => IsEditingTimes = false;

    [RelayCommand]
    private async Task ApplyTimesAsync()
    {
        Conflict = null;
        var result = await api.PutAsync<AppointmentDto>($"api/appointments/{Appointment.Id}/times",
            new AppointmentTimesRequest(TimesPreparation, TimesFollowUp, Appointment.Version)).ConfigureAwait(true);
        if (result.Value is null)
        {
            if (ReportedStale(result))
            {
                return;
            }

            if (ConflictOf(result) is { } conflict)
            {
                Conflict = conflict;
            }
            else if (ReportProblem is { } report)
            {
                report(T(TextKeys.Keys.Appointment.Times.NotChanged), result.Error);
            }
            else
            {
                Error = result.Error;
            }

            return;
        }

        IsEditingTimes = false;
        await changed(result.Value).ConfigureAwait(true);
    }

    /// <summary>Kassieren direkt aus dem Termin, sobald die Kundin da ist.</summary>
    public bool CanCheckout => checkout is not null && !IsSettled && Appointment.Status is AppointmentStatus.CheckedIn or AppointmentStatus.Completed;

    public bool CanShowCustomer => showCustomer is not null;

    [RelayCommand]
    private Task CheckoutAsync() => checkout?.Invoke(Appointment) ?? Task.CompletedTask;

    [RelayCommand]
    private Task ShowCustomerAsync() => showCustomer?.Invoke(Appointment.CustomerId) ?? Task.CompletedTask;

    [RelayCommand]
    private void Close() => close();

    // ---------- Auf einen anderen Tag oder eine andere Uhrzeit verschieben ----------

    /// <summary>Einzeltermin, der noch nicht begonnen hat; gemeinsame Buchungen ziehen nur als Ganzes um.</summary>
    public bool CanMoveToDay => moveTo is not null && IsBooked && !IsGroup;

    /// <summary>Die Umbuchungshilfe zu Ausfall oder Raumsperre; gesetzt nur, wenn dieser Termin davon betroffen ist.</summary>
    public Action? RebookRequested { get; init; }

    public bool CanRebook => RebookRequested is not null;

    [RelayCommand]
    private void Rebook() => RebookRequested?.Invoke();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditingCard), nameof(ErrorOnTop), nameof(ErrorInMove), nameof(ConflictOnTop), nameof(ConflictInMove), nameof(ShowRestoreSlots))]
    public partial bool IsMovingToDay { get; private set; }

    /// <summary>Neuer Tag in der Schreibweise des Datumsfelds („TT.MM.JJJJ“), vorbelegt mit dem bisherigen.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(MoveToDayCommand), nameof(MoveDaysCommand))]
    public partial string MoveDateText { get; set; } = DateInputParser.Format(DateOnly.FromDateTime(DayLayout.Local(appointment.Start, zone)));

    /// <summary>Untergrenze des Tag-Felds: Verschoben wird nur auf heute oder später (L2), wie der Server es prüft.</summary>
    public DateOnly Today => LocalToday;

    /// <summary>Der eingegebene Tag liegt nicht vor heute; ein unlesbarer Tag bleibt erlaubt, damit „Verschieben“ ihn meldet statt still zu sperren. Den Grund am gesperrten Knopf nennt die Ansicht (DisabledHint).</summary>
    public bool MoveDateIsAllowed => ParseMoveDate() is not { } date || date >= LocalToday;

    [ObservableProperty]
    public partial string MoveTimeText { get; set; } = DisplayFormats.Time(DayLayout.Local(appointment.Start, zone));

    [RelayCommand]
    private void AskMoveToDay() => IsMovingToDay = CanMoveToDay;

    /// <summary>Auftrag „verschiebe …“ (Ä319): „Verschieben“ mit dem genannten Tag und der Uhrzeit öffnen; was der Auftrag nicht nennt, bleibt leer.</summary>
    internal void ProposeMove(DateOnly? day, DateTimeOffset? start)
    {
        if (!CanMoveToDay)
        {
            return;
        }

        var local = start is { } at ? DayLayout.Local(at, zone) : (DateTime?)null;
        MoveDateText = (local is { } l ? DateOnly.FromDateTime(l) : day) is { } d ? DateInputParser.Format(d) : "";
        MoveTimeText = local is { } t ? DisplayFormats.Time(t) : "";
        IsMovingToDay = true;
    }

    [RelayCommand]
    private void CancelMoveToDay() => IsMovingToDay = false;

    [RelayCommand(CanExecute = nameof(CanMoveDays))]
    private void MoveDays(string? days)
    {
        if (int.TryParse(days, System.Globalization.CultureInfo.InvariantCulture, out var offset) && ParseMoveDate() is { } date)
        {
            MoveDateText = DateInputParser.Format(date.AddDays(offset));
        }
    }

    /// <summary>„−1 Tag“ ist gesperrt, sobald das Ziel vor heute läge.</summary>
    private bool CanMoveDays(string? days) =>
        !(int.TryParse(days, System.Globalization.CultureInfo.InvariantCulture, out var offset) && ParseMoveDate() is { } date) || date.AddDays(offset) >= LocalToday;

    /// <summary>Der heutige Tag in der Ortszeit des Standorts, für Datumsangaben ohne Jahr und zweistellige Jahre.</summary>
    private DateOnly LocalToday => DateOnly.FromDateTime(DayLayout.Local(Time.GetUtcNow(), zone));

    private DateOnly? ParseMoveDate() => DateInputParser.TryParse(MoveDateText, LocalToday);

    [RelayCommand(CanExecute = nameof(MoveDateIsAllowed))]
    private async Task MoveToDayAsync()
    {
        var (moveDate, dateError) = DateInputParser.ParseRequired(MoveDateText, LocalToday, translator: Translator);
        if (moveDate is not { } date)
        {
            Error = dateError;
            return;
        }

        var (moveTime, timeError) = TimeInputParser.ParseRequired(MoveTimeText, Translator);
        if (moveTime is not { } time)
        {
            Error = timeError;
            return;
        }

        var start = DayLayout.LocalToUtc(date, time, zone);
        Error = ShowRestore ? await ApplyAsync(Restorer.RestoreAtAsync(Appointment, start, _restoreCorrection)).ConfigureAwait(true) : await moveTo!(start).ConfigureAwait(true);
    }

    // ---------- Gemeinsame Buchung ----------

    private readonly IReadOnlyList<AppointmentDto> _group = group ?? [];

    public bool IsGroup => Appointment.GroupId is not null;

    /// <summary>Alle Teile der gemeinsamen Buchung nach Beginn, auch dieser: Zeit, Gast, Behandlung, Person, Raum und Status.</summary>
    public IReadOnlyList<GroupPartRow> GroupParts { get; init; } = [];

    public bool HasGroupParts => GroupParts.Count > 0;

    /// <summary>„Paar“, „Spa-Tag“ oder „Gruppe · 3 Gäste“ über der Liste der Teile.</summary>
    public string GroupTitle => GroupParts.Where(p => !p.IsCancelled).Select(p => (p.Appointment.CustomerId, p.Appointment.PlaceholderGuest)).Distinct().Count() switch
    {
        <= 1 => T(TextKeys.Keys.Appointment.Group.SpaDay),
        2 => T(TextKeys.Keys.Appointment.Group.Couple),
        var guests => T(TextKeys.Keys.Appointment.View.GroupTitle, new { guests }),
    };

    /// <summary>Einen anderen Teil der Buchung öffnen (Klick auf die Zeile).</summary>
    public Action<AppointmentDto>? OpenPart { get; init; }

    /// <summary>„Alle kassieren“: die Teile einer Buchung landen gemeinsam auf einer Rechnung der Kassa.</summary>
    public Func<IReadOnlyList<AppointmentDto>, Task>? CheckoutGroupRequested { get; init; }

    [RelayCommand]
    private void OpenGroupPart(GroupPartRow row)
    {
        if (!row.IsCurrent)
        {
            OpenPart?.Invoke(row.Appointment);
        }
    }

    /// <summary>Die Teile der Buchung ohne stornierte, in der Reihenfolge der Liste im Panel.</summary>
    private IEnumerable<AppointmentDto> GroupAppointments => _group.Append(Appointment).Where(a => a.Status != AppointmentStatus.Cancelled)
        .OrderBy(a => a.Start).ThenBy(a => a.CustomerName, StringComparer.Ordinal).ThenBy(a => a.Id);

    /// <summary>Gemeinsam einchecken: alle Teile, die noch gebucht sind. Nur mit Buchungsrecht, damit niemand fremde Termine einchecken kann.</summary>
    public bool CanCheckInGroup => IsGroup && MayBook && CanChangeStatus && IsOnToday && groupChanged is not null && GroupAppointments.Any(a => a.Status == AppointmentStatus.Booked);

    public string CheckInGroupText => T(TextKeys.Keys.Appointment.Group.CheckInAll, new { open = GroupAppointments.Count(a => a.Status == AppointmentStatus.Booked) });

    [RelayCommand]
    private async Task CheckInGroupAsync()
    {
        var done = new List<AppointmentDto>();
        foreach (var part in GroupAppointments.Where(a => a.Status == AppointmentStatus.Booked).ToList())
        {
            var result = await api.PostOrQueueAsync($"api/appointments/{part.Id}/status", new AppointmentStatusChange(AppointmentStatus.CheckedIn, part.Version),
                $"{GuestName(part, Translator)}, {DateText} {DayLayout.TimeText(part.Start, part.End, zone)}: {CalendarItem.StatusName(AppointmentStatus.CheckedIn, Translator)}",
                part with { Status = AppointmentStatus.CheckedIn }).ConfigureAwait(true);
            if (result.Value is null)
            {
                if (!ReportedStale(result))
                {
                    Error = result.Error;
                }

                break;
            }

            done.Add(result.Value);
        }

        if (done.Count > 0)
        {
            await groupChanged!(new GroupBookingResult(Appointment.GroupId!.Value, done)).ConfigureAwait(true);
        }
    }

    /// <summary>Gemeinsam kassieren: alle eingecheckten oder erledigten Teile auf eine Rechnung.</summary>
    public bool CanCheckoutGroup => IsGroup && CheckoutGroupRequested is not null && GroupAppointments.Count(a => a.Status is AppointmentStatus.CheckedIn or AppointmentStatus.Completed) > 1;

    [RelayCommand]
    private Task CheckoutGroupAsync() => CheckoutGroupRequested?.Invoke([.. GroupAppointments
        .Where(a => a.Status is AppointmentStatus.CheckedIn or AppointmentStatus.Completed)]) ?? Task.CompletedTask;

    public bool CanCancelGroup => IsGroup && CanCancel && groupChanged is not null;

    /// <summary>Gast ohne Namen: hier lässt sich der Name nachtragen.</summary>
    public bool CanNameGuest => IsPlaceholder && CanCancel && groupChanged is not null && Appointment.Status != AppointmentStatus.Cancelled;

    /// <summary>Verschieben geht nur, solange noch niemand eingecheckt ist; dann bleibt der ganze Ablauf erhalten.</summary>
    public bool CanMoveGroup => CanCancelGroup && _group.Count > 0
        && Appointment.Status == AppointmentStatus.Booked && _group.All(a => a.Status is AppointmentStatus.Booked or AppointmentStatus.Cancelled);

    /// <summary>Neuer Beginn der ganzen Buchung, vorbelegt mit dem bisherigen ersten Termin.</summary>
    [ObservableProperty]
    public partial string GroupStartText { get; set; } =
        DisplayFormats.Time(DayLayout.Local(group?.Where(a => a.Status != AppointmentStatus.Cancelled).Append(appointment).Min(a => a.Start) ?? appointment.Start, zone));

    /// <summary>„Ganze Buchung stornieren“ fragt nach (Rückfragedialog, Design-Brief 5.27).</summary>
    [RelayCommand]
    private async Task AskCancelGroupAsync()
    {
        var wasShown = ShownAppointment?.Invoke() == Appointment.Id;
        var (notice, paid) = Api.IsOffline ? default : await PaidDepositsNoticeAsync(
            $"api/locations/{Appointment.LocationId}/appointment-groups/{Appointment.GroupId}/deposits", TextKeys.Keys.Appointment.Deposit.CancelGroup).ConfigureAwait(true);
        var offer = MayReturnDeposit ? paid?.Returnable ?? [] : [];
        if (wasShown && ShownAppointment?.Invoke() != Appointment.Id)
        {
            return;
        }

        var count = GroupAppointments.Count();
        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Appointment.View.Text7),
            T(TextKeys.Keys.Appointment.Group.CancelMessage, new { total = count }), T(TextKeys.Keys.Common.Action.CancelBooking),
            Notice: offer.Count == 0 ? notice : ReturnNotice(paid!), OptionText: offer.Count == 0 ? null : ReturnOptionText(offer, paid!.Currency))).ConfigureAwait(true);
        if (answer.IsConfirmed)
        {
            await CancelGroupAsync(answer.Option ? paid : null).ConfigureAwait(true);
        }
    }

    /// <param name="returnFrom">Gewählt „Anzahlung zurückgeben“: was davon zurückgeht.</param>
    private async Task CancelGroupAsync(PaidDepositSummary? returnFrom)
    {
        var result = await api.PostAsync<GroupBookingResult>($"api/locations/{Appointment.LocationId}/appointment-groups/{Appointment.GroupId}/cancel",
            new CancelAppointmentRequest("An der Rezeption storniert (ganze Buchung)")).ConfigureAwait(true);
        var report = returnFrom is null
            ? null
            : await ReturnManyAsync(returnFrom, result.Value?.Appointments.Where(a => a.Status == AppointmentStatus.Cancelled), result.Status).ConfigureAwait(true);
        await GroupDoneAsync(result).ConfigureAwait(true);
        ShowReturnReport(report);
    }

    [RelayCommand]
    private async Task MoveGroupAsync()
    {
        var (groupStart, startError) = TimeInputParser.ParseRequired(GroupStartText, Translator);
        if (groupStart is not { } time)
        {
            Error = startError;
            return;
        }

        var date = DateOnly.FromDateTime(DayLayout.Local(Appointment.Start, zone));
        var result = await api.PostAsync<GroupBookingResult>($"api/locations/{Appointment.LocationId}/appointment-groups/{Appointment.GroupId}/move",
            new MoveGroupRequest(DayLayout.LocalToUtc(date, time, zone))).ConfigureAwait(true);
        await GroupDoneAsync(result).ConfigureAwait(true);
    }

    private async Task GroupDoneAsync(ApiResult<GroupBookingResult> result)
    {
        if (result.Value is null)
        {
            Conflict = ConflictOf(result);
            Error = Conflict is null ? result.Error : null;
            return;
        }

        await groupChanged!(result.Value).ConfigureAwait(true);
    }

    private async Task SetStatusAsync(AppointmentStatus status)
    {
        var result = await api.PostOrQueueAsync($"api/appointments/{Appointment.Id}/status", new AppointmentStatusChange(status, Appointment.Version),
            $"{Describe()}: {CalendarItem.StatusName(status, Translator)}", Appointment with { Status = status }).ConfigureAwait(true);
        await DoneAsync(result).ConfigureAwait(true);
    }

    private string Describe() => $"{Title}, {DateText} {TimeText}";

    private async Task DoneAsync(ApiResult<AppointmentDto> result)
    {
        if (result.Value is null)
        {
            if (!ReportedStale(result))
            {
                Error = result.Error;
            }

            return;
        }

        await changed(result.Value).ConfigureAwait(true);
    }
}
