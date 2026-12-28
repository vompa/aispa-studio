using System.Collections.ObjectModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Eine Zeile im Protokoll der Absagen einer Schließzeit (<c>ClosurePage.tsx</c>): Gast, Termin oder Wunsch, Kanal mit Sprache, retournierte Anzahlung, Zustand und wer wann abgesagt hat.
/// Eine Nachricht, die noch auf ihre Wartezeit wartet (Ä95), zeigt „Nachricht an den Gast geht um 14:32 raus.“ mit „Sofort senden“ und „Nicht senden“, wenn man buchen darf.
/// </summary>
public sealed partial class ClosureNoticeRow : ObservableObject
{
    private readonly bool _canAct;
    private readonly ITranslator _translator;

    public ClosureNoticeRow(ClosureNoticeDto notice, TimeZoneInfo zone, string currency, DateTimeOffset now, bool canBook, Func<ClosureNoticeRow, string, Task> change,
        ITranslator? translator = null)
    {
        _translator = translator ?? Translations.German;
        Notice = notice;
        _canAct = canBook;
        State = notice.State;
        Guest = notice.CustomerName;
        WhenText = When(notice, zone, _translator);
        var channel = $"{ClosureAppointmentRow.ChannelName(notice.Channel, _translator)} · {ClosureLanguage.Code(notice.Language)}";
        ChannelText = notice.AiWritten ? _translator.Translate(TextKeys.Keys.Closures.Notice.ChannelAi, new { channel }) : channel;
        LanguageTip = ClosureLanguage.Name(notice.Language, _translator);
        RefundText = notice.RefundAmount is { } amount
            ? _translator.Translate(notice.RefundWay is { Length: > 0 } ? TextKeys.Keys.Closures.Notice.RefundedVia : TextKeys.Keys.Closures.Notice.Refunded,
                new { amount = Money.Format(amount, currency), way = notice.RefundWay ?? "" })
            : notice.RefundError is not null ? _translator.Translate(TextKeys.Keys.Closures.Notice.NotRefunded) : "";
        RefundTip = notice.RefundError;
        ErrorTip = notice.Error;
        var created = TimeZoneInfo.ConvertTime(notice.CreatedAt, zone).DateTime;
        var createdAt = $"{DisplayFormats.Current.Date(created)} {DisplayFormats.Time(created)}";
        ByText = $"{notice.SentBy}, {createdAt}";
        IsWaiting = notice.State == ClosureNoticeState.Queued && notice.ScheduledFor is { } due && due > now;
        WaitingText = IsWaiting
            ? _translator.Translate(TextKeys.Keys.Closures.Notice.SendingAt, new { time = TimeZoneInfo.ConvertTime(notice.ScheduledFor!.Value, zone).ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture) })
            : "";
        StateText = IsWaiting ? WaitingText : StateName(notice.State, _translator);
        SendNowCommand = new AsyncRelayCommand(() => change(this, "send-now"));
        CancelCommand = new AsyncRelayCommand(() => change(this, "cancel"));
    }

    public ClosureNoticeDto Notice { get; }

    public ClosureNoticeState State { get; }

    public string Guest { get; }

    /// <summary>„Mo. 1.3. 10:00, Massage“ oder „Warteliste, Wunsch Mo. 1.3. bis Do. 4.3., Massage“.</summary>
    public string WhenText { get; }

    /// <summary>„Mail · DE“, bei einer KI-Fassung mit „ · KI“.</summary>
    public string ChannelText { get; }

    public string LanguageTip { get; }

    public string RefundText { get; }

    public bool HasRefund => RefundText.Length > 0;

    public string? RefundTip { get; }

    public string? ErrorTip { get; }

    public string StateText { get; }

    public string ByText { get; }

    public bool IsWaiting { get; }

    public string WaitingText { get; }

    /// <summary>Die Knöpfe „Sofort senden“ und „Nicht senden“ gibt es nur für wartende Nachrichten und nur, wer buchen darf.</summary>
    public bool CanAct => IsWaiting && _canAct;

    public string SendNowName => _translator.Translate(TextKeys.Keys.Closures.Notice.SendNowName, new { guest = Guest });

    public string CancelName => _translator.Translate(TextKeys.Keys.Closures.Notice.CancelName, new { guest = Guest });

    public string Name => $"{Guest}, {WhenText}, {ChannelText}, {StateText}";

    public IAsyncRelayCommand SendNowCommand { get; }

    public IAsyncRelayCommand CancelCommand { get; }

    private static string When(ClosureNoticeDto notice, TimeZoneInfo zone, ITranslator translator)
    {
        if (notice.AppointmentStart is { } start)
        {
            return $"{DayLayout.ShortDayTime(start, zone)}, {notice.TreatmentName}";
        }

        if (notice.WishFrom is { } from && notice.WishUntil is { } until)
        {
            return translator.Translate(from == until ? TextKeys.Keys.Closures.Notice.WishDay : TextKeys.Keys.Closures.Notice.WishRange,
                new { from = DayLayout.ShortDay(from), until = DayLayout.ShortDay(until), treatment = notice.TreatmentName });
        }

        return translator.Translate(TextKeys.Keys.Closures.Notice.Waitlist, new { treatment = notice.TreatmentName });
    }

    private static string StateName(ClosureNoticeState state, ITranslator translator) => translator.Translate(state switch
    {
        ClosureNoticeState.Queued => TextKeys.Keys.Closures.Notice.State.Queued,
        ClosureNoticeState.Sent => TextKeys.Keys.Closures.Notice.State.Sent,
        ClosureNoticeState.Skipped => TextKeys.Keys.Closures.Notice.State.Skipped,
        ClosureNoticeState.Failed => TextKeys.Keys.Closures.Notice.State.Failed,
        _ => TextKeys.Keys.Closures.Notice.State.Withdrawn,
    });
}

/// <summary>
/// Schließzeit (R05 Slice 95, ADR 0073): Formular nach <c>ClosuresPage.tsx</c>, seit ADR 0098 in der Seitenleiste der Seite „Schließzeiten“. In einer Schließzeit gibt es keine freien Zeiten;
/// bestehende Termine bleiben, bis jemand sie in der Rückfrage „Termine absagen?“ absagt. Gleiche Felder und Regeln wie im Web: Zeitraum (mit Teil-Tagen), Art, Grund für das Team und Text für
/// Gäste (je höchstens 200 Zeichen), dazu das Protokoll der Absagen. Verwalten darf, wer Standorte verwaltet; Absagen zusätzlich, wer buchen darf. Die Rückfrage zum Absagen ist dieselbe wie
/// im Kalender (<see cref="CancelClosureDialogViewModel"/>). Die Wartezeit vor der Nachricht an den Gast steht in der Einrichtung der Seite (<see cref="ClosureSetupViewModel"/>).
/// </summary>
public sealed partial class ClosuresViewModel : PeriodAreaViewModel
{
    public const int MaxText = 200;

    private static readonly (ClosureKind Kind, string Label, string Short)[] KindNames =
    [
        (ClosureKind.Vacation, TextKeys.Keys.Closures.Kind.Vacation, TextKeys.Keys.Closures.Kind.Vacation),
        (ClosureKind.SpecialClosure, TextKeys.Keys.Closures.Kind.SpecialClosure.Label, TextKeys.Keys.Closures.Kind.SpecialClosure.Short),
        (ClosureKind.Outage, TextKeys.Keys.Closures.Kind.Outage.Label, TextKeys.Keys.Closures.Kind.Outage.Short),
    ];

    private ClosureDto? _current;
    private bool _noticesLoaded;

    public ClosuresViewModel(IWorkstationApi api, CurrentUser user, TimeProvider time, ITranslator? translator = null)
        : base(api, user, time, (translator ?? Translations.German).Translate(TextKeys.Keys.Closures.Form.Title),
            (translator ?? Translations.German).Translate(TextKeys.Keys.Closures.Form.FirstDayMissing), (translator ?? Translations.German).Translate(TextKeys.Keys.Closures.Form.LastDayMissing),
            translator, nameof(NewText), nameof(SaveFailedText), nameof(SavedToast), nameof(DeletedToast), nameof(NoDeleteHint), nameof(CancelHint), nameof(ProtocolHeader), nameof(GuestTextHint))
    {
        CanBook = user.Rights.Contains(AccessRight.Book);
        Kinds = [.. KindNames.Select(k => new KindOption(k.Kind, T(k.Label), () => Kind, value => Kind = (ClosureKind)value))];
    }

    public override string NewText => T(TextKeys.Keys.Closures.View.NewText);

    public override string HelpTopic => "schliesszeiten";

    public override string HelpSection => "schliesszeiten";

    protected override string SaveFailedText => T(TextKeys.Keys.Closures.View.SaveFailedText);

    protected override string SavedToast => T(TextKeys.Keys.Closures.View.SavedToast);

    protected override string DeletedToast => T(TextKeys.Keys.Closures.View.DeletedToast);

    /// <summary>Absagen brauchen zusätzlich das Recht zu buchen.</summary>
    public bool CanBook { get; }

    public IReadOnlyList<KindOption> Kinds { get; }

    /// <summary>Das Protokoll der Absagen; leer, solange wegen der Schließzeit nichts abgesagt wurde.</summary>
    public ObservableCollection<ClosureNoticeRow> Notices { get; } = [];

    public bool HasProtocol => _current is { CancelledAppointments: > 0 };

    /// <summary>Das Protokoll der Absagen ist aufgeklappt; zu ist es bei jeder Schließzeit, die man neu öffnet.</summary>
    [ObservableProperty]
    public partial bool IsProtocolOpen { get; set; }

    public string ProtocolHeader => T(TextKeys.Keys.Closures.Form.ProtocolHeader, new { total = _current?.CancelledAppointments ?? 0 });

    public bool IsProtocolLoading => HasProtocol && !_noticesLoaded;

    /// <summary>„Wurden wegen dieser Schließzeit Termine abgesagt, …“: solange noch nichts abgesagt ist, lässt sich die Schließzeit löschen.</summary>
    public string? NoDeleteHint => _current is { CancelledAppointments: 0 }
        ? T(TextKeys.Keys.Closures.View.NoDeleteHint)
        : null;

    public bool HasNoDeleteHint => NoDeleteHint is not null;

    /// <summary>Der Knopf „Termine absagen …“ ist da, solange offene Termine oder Wartelisten-Einträge in der Schließzeit liegen und man buchen darf.</summary>
    public bool CanCancelAppointments => CanBook && _current is { } current && (current.OpenAppointments > 0 || current.OpenWaitlist > 0);

    /// <summary>Ohne das Recht zu buchen steht statt des Knopfes ein Hinweis.</summary>
    public string? CancelHint => !CanBook && HasOpenNotice ? T(TextKeys.Keys.Closures.View.CancelHint) : null;

    public bool HasCancelHint => CancelHint is not null;

    protected override bool CanDeleteItem => _current is { CancelledAppointments: 0 };

    [ObservableProperty]
    public partial ClosureKind Kind { get; set; }

    /// <summary>Grund für das Team, höchstens 200 Zeichen; sehen nur Mitarbeitende.</summary>
    [ObservableProperty]
    public partial string InternalReason { get; set; } = "";

    /// <summary>Kurzer Text für Gäste, höchstens 200 Zeichen; leer: ein Standardsatz der Art.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GuestTextHint))]
    public partial string GuestText { get; set; } = "";

    [ObservableProperty]
    public partial string? InternalReasonError { get; private set; }

    [ObservableProperty]
    public partial string? GuestTextError { get; private set; }

    /// <summary>Hinweis unter dem Text für Gäste: nennt den Standardsatz der gewählten Art.</summary>
    public string GuestTextHint => T(TextKeys.Keys.Closures.Form.GuestTextHint, new { kind = KindShort(Kind, Translator) });

    /// <summary>Die Art in einem Wort („Betriebsurlaub“, „Sonderschließung“, „Ausfall“), wie sie die Liste zeigt.</summary>
    public static string KindShort(ClosureKind kind, ITranslator? translator = null) =>
        (translator ?? Translations.German).Translate(KindNames.First(k => k.Kind == kind).Short);

    // ---------- Laden und Anzeigen ----------

    protected override async Task<string?> FetchAsync(Guid locationId, Guid id)
    {
        var closure = await Api.GetAsync<ClosureDto>($"api/locations/{locationId}/closures/{id}").ConfigureAwait(true);
        if (closure.Value is not { } loaded)
        {
            return closure.Error ?? T(TextKeys.Keys.Closures.View.Fetch);
        }

        _current = loaded;
        return null;
    }

    protected override void ApplyItem()
    {
        var current = _current!;
        Period.Set(current.FromDate, current.FromTime, current.UntilDate, current.UntilTime);
        Kind = current.Kind;
        InternalReason = current.InternalReason ?? "";
        GuestText = current.GuestText ?? "";
        ClearErrors();
        _noticesLoaded = false;
        IsProtocolOpen = false;
        Notices.Clear();
        SetInfo($"{KindShort(current.Kind, Translator)}, {PeriodLabel(current, Translator)}", PhaseName(current.Phase), OpenText(current),
            T(TextKeys.Keys.Closures.Form.CreatedBy, new { by = current.CreatedBy, at = Stamp(current.CreatedAt) }));
        RaiseItemState();
    }

    protected override void ApplyBlank(AdminTarget? target)
    {
        _current = null;
        Kind = ClosureKind.Vacation;
        InternalReason = "";
        GuestText = "";
        ClearErrors();
        _noticesLoaded = false;
        Notices.Clear();
        RaiseItemState();
    }

    protected override string FormSignature() => string.Join('|', Kind, InternalReason, GuestText);

    protected override string? ValidateFields()
    {
        InternalReasonError = InternalReason.Trim().Length > MaxText ? T(TextKeys.Keys.Closures.View.InternalReasonError, new { maxText = MaxText }) : null;
        GuestTextError = GuestText.Trim().Length > MaxText ? T(TextKeys.Keys.Closures.View.GuestTextError, new { maxText = MaxText }) : null;
        return InternalReasonError is not null ? "InternalReasonField" : GuestTextError is not null ? "GuestTextField" : null;
    }

    protected override async Task<(Guid? Id, string? Error)> SendAsync(Guid locationId, Guid? id, PeriodValue period)
    {
        var body = new ClosureInput(period.From, period.FromTime, period.Until, period.UntilTime, Kind, Trimmed(InternalReason), Trimmed(GuestText));
        var result = id is { } existing
            ? await Api.PutAsync<ClosureDto>($"api/locations/{locationId}/closures/{existing}", body).ConfigureAwait(true)
            : await Api.PostAsync<ClosureDto>($"api/locations/{locationId}/closures", body).ConfigureAwait(true);
        return result.Value is { } saved ? (saved.Id, null) : (null, result.Error);
    }

    protected override async Task<string?> DeleteItemAsync(Guid locationId, Guid id)
    {
        var result = await Api.DeleteAsync<object>($"api/locations/{locationId}/closures/{id}").ConfigureAwait(true);
        return result.Ok ? null : result.Error ?? T(TextKeys.Keys.Closures.View.DeleteItem);
    }

    protected override ConfirmRequest DeleteRequest(Guid id) => new(T(TextKeys.Keys.Closures.Form.DeleteTitle),
        T(TextKeys.Keys.Closures.Form.DeleteText, new { name = HeadingText }), T(TextKeys.Keys.Closures.Form.DeleteConfirm));

    protected override async Task OnItemShownAsync(Guid id)
    {
        if (_current is not { CancelledAppointments: > 0 } || CurrentLocation?.Id is not { } locationId)
        {
            return;
        }

        var notices = await Api.GetAsync<List<ClosureNoticeDto>>($"api/locations/{locationId}/closures/{id}/notices").ConfigureAwait(true);
        if (CurrentId != id)
        {
            return;
        }

        Notices.Clear();
        foreach (var notice in notices.Value ?? [])
        {
            Notices.Add(NoticeRow(notice));
        }

        _noticesLoaded = true;
        OnPropertyChanged(nameof(IsProtocolLoading));
    }

    partial void OnKindChanged(ClosureKind value)
    {
        foreach (var option in Kinds)
        {
            option.Refresh();
        }

        OnPropertyChanged(nameof(GuestTextHint));
        Touch();
    }

    partial void OnInternalReasonChanged(string value)
    {
        InternalReasonError = null;
        Touch();
    }

    partial void OnGuestTextChanged(string value)
    {
        GuestTextError = null;
        Touch();
    }

    private static string PeriodLabel(ClosureDto c, ITranslator translator) => PeriodFormViewModel.Label(c.FromDate, c.FromTime, c.UntilDate, c.UntilTime, translator);

    private void ClearErrors()
    {
        InternalReasonError = null;
        GuestTextError = null;
    }

    private void RaiseItemState()
    {
        OnPropertyChanged(nameof(HasProtocol));
        OnPropertyChanged(nameof(ProtocolHeader));
        OnPropertyChanged(nameof(IsProtocolLoading));
        OnPropertyChanged(nameof(NoDeleteHint));
        OnPropertyChanged(nameof(HasNoDeleteHint));
        OnPropertyChanged(nameof(CanCancelAppointments));
        OnPropertyChanged(nameof(CancelHint));
        OnPropertyChanged(nameof(HasCancelHint));
        CancelAppointmentsCommand.NotifyCanExecuteChanged();
    }

    /// <summary>„2 Termine liegen in der Schließzeit und bleiben gebucht, bis sie abgesagt werden. 1 Eintrag der Warteliste hat den Wunsch …“</summary>
    private string? OpenText(ClosureDto closure)
    {
        var parts = new List<string>();
        var open = closure.OpenAppointments;
        if (open > 0)
        {
            parts.Add(T(TextKeys.Keys.Closures.Form.OpenAppointments, new { count = open }));
        }

        var waiting = closure.OpenWaitlist;
        if (waiting > 0)
        {
            parts.Add(T(TextKeys.Keys.Closures.Form.OpenWaitlist, new { count = waiting }));
        }

        return parts.Count == 0 ? null : string.Join(' ', parts);
    }

    private ClosureNoticeRow NoticeRow(ClosureNoticeDto notice) =>
        new(notice, Zone, CurrentLocation?.Currency ?? "EUR", UtcNow, CanBook, ChangeNoticeAsync, Translator);

    // ---------- Aktionen ----------

    /// <summary>
    /// „Termine absagen …“: holt die offenen Termine und den Textvorschlag, fragt in derselben Rückfrage wie der Kalender nach (Auswahl, Text, Zahl der Nachrichten) und sagt erst nach dem
    /// Klick auf den roten Knopf ab. Danach lädt die Seite neu, damit Zahlen, Protokoll und Hinweis stimmen.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanCancelAppointments))]
    private async Task CancelAppointmentsAsync()
    {
        if (_current is not { } closure || CurrentLocation?.Id is not { } locationId || Dialogs is not { } dialogs)
        {
            return;
        }

        var path = $"api/locations/{locationId}/closures/{closure.Id}";
        var zone = Zone;
        var currency = CurrentLocation?.Currency;
        var preview = await Api.GetAsync<ClosureCancellationPreview>($"{path}/cancellation").ConfigureAwait(true);
        if (preview.Value is null)
        {
            Notify(T(TextKeys.Keys.Closures.Form.NotLoaded, new { error = preview.Error ?? "" }).TrimEnd(), InfoBarSeverity.Error);
            return;
        }

        CancelClosureDialogViewModel? dialog = null;
        var answer = await dialogs.ShowAsync(done => dialog = new CancelClosureDialogViewModel(preview.Value, zone, done, async (kind, text) =>
        {
            // Der bearbeitbare Text ist die deutsche Vorlage: die KI behält Deutsch (Ä46).
            var revised = await Api.PostAsync<ReviseClosureTextResult>($"{path}/cancellation/revise", new ReviseClosureTextRequest(text, kind, "de")).ConfigureAwait(true);
            return (revised.Value?.Text, revised.Value is null ? revised.Error : null);
        }, currency, Translator)).ConfigureAwait(true);
        if (!answer.IsConfirmed || dialog is null)
        {
            return;
        }

        var request = new CancelClosureAppointmentsRequest([.. dialog.Selected.Select(r => r.Appointment.AppointmentId)], dialog.Subject.Trim(), dialog.Text.Trim(),
            dialog.OfferRebooking, dialog.AiWritten, [.. dialog.SelectedWaitlist.Select(r => r.Entry.EntryId)]);
        var result = await Api.PostAsync<CancelClosureAppointmentsResult>($"{path}/cancellation", request).ConfigureAwait(true);
        if (result.Value is not { } done)
        {
            Notify(T(TextKeys.Keys.Closures.Form.NotCancelled, new { error = result.Error ?? "" }).TrimEnd(), InfoBarSeverity.Error);
            return;
        }

        await OpenAsync(closure.Id).ConfigureAwait(true);
        var problems = new List<string>();
        if (done.Failed > 0)
        {
            problems.Add(T(TextKeys.Keys.Closures.Form.Failed, new { failed = done.Failed }));
        }

        if (done.RefundsFailed > 0)
        {
            problems.Add(T(TextKeys.Keys.Closures.Form.RefundsFailed, new { count = done.RefundsFailed }));
        }

        Notify(string.Join(", ", new[] { CalendarViewModel.CancelledText(done, Translator) }.Concat(problems).Where(p => p.Length > 0)), problems.Count > 0 ? InfoBarSeverity.Warning : InfoBarSeverity.Success);
        await AnnounceChangedAsync().ConfigureAwait(true);
    }

    /// <summary>„Sofort senden“ oder „Nicht senden“ bei einer Nachricht, die noch auf ihre Wartezeit wartet; die Antwort ersetzt die Zeile.</summary>
    private async Task ChangeNoticeAsync(ClosureNoticeRow row, string change)
    {
        if (_current is not { } closure || CurrentLocation?.Id is not { } locationId)
        {
            return;
        }

        var result = await Api.PostAsync<ClosureNoticeDto>($"api/locations/{locationId}/closures/{closure.Id}/notices/{row.Notice.Id}/{change}", null).ConfigureAwait(true);
        if (result.Value is not { } updated)
        {
            Notify(result.Status == System.Net.HttpStatusCode.Conflict ? T(TextKeys.Keys.Closures.View.NotifyText) : result.Error ?? T(TextKeys.Keys.Closures.View.NotifyText2), InfoBarSeverity.Error);
            return;
        }

        var index = Notices.IndexOf(row);
        if (index >= 0)
        {
            Notices[index] = NoticeRow(updated);
        }
    }
}
