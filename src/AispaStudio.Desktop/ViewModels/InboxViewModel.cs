using System.Collections.ObjectModel;
using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Ein Termin des Gastes in der Auswahl „Termin stornieren“ des Posteingangs, mit Tag, Uhrzeit, Behandlung und Standort.</summary>
public sealed record CancelOption(InboxAppointmentOption Option, ITranslator? Translator = null, bool IsNext = false)
{
    public string Text
    {
        get
        {
            var text = $"{DayLayout.ShortDayTime(Option.Start, TimeZoneInfo.FindSystemTimeZoneById(Option.TimeZone))} · {Option.TreatmentName} · {Option.LocationName}";
            return IsNext ? (Translator ?? Translations.German).Translate(TextKeys.Keys.Inbox.CancelOption.NextAppointment, new { text }) : text;
        }
    }

    public override string ToString() => Text;
}

/// <summary>Eine Zeile im Posteingang.</summary>
public sealed record InboxRow(InboundMailSummary Mail, string TimeText, ITranslator? Translator = null)
{
    /// <summary>Geleert (ADR 0132): ohne Absender und Betreff.</summary>
    private bool IsContentErased => Mail is { From: "", FromName: null, Subject: "" };

    public string From => IsContentErased
        ? (Translator ?? Translations.German).Translate(TextKeys.Keys.Inbox.Content.Erased)
        : Mail.FromName ?? Mail.From;

    public string Subject => Mail.Subject;

    public bool HasSubject => !string.IsNullOrEmpty(Mail.Subject);

    public string? Summary => Mail.Summary;

    public bool HasSummary => !string.IsNullOrEmpty(Mail.Summary);

    public string StatusText => InboxViewModel.StatusName(Mail.Status, Translator);

    /// <summary>„Prüfen“ und „Fehler“ rot, „Vorschlag“ gelb, „Eingetragen“ grün.</summary>
    public bool IsCritical => Mail.Status is InboundMailStatus.NeedsReview or InboundMailStatus.Failed;

    public bool IsWarn => Mail.Status is InboundMailStatus.Proposed or InboundMailStatus.AwaitingAi;

    public bool IsOk => Mail.Status == InboundMailStatus.Booked;

    public string ChannelText => InboxViewModel.ChannelName(Mail.Channel, Translator);

    public bool ShowChannel => Mail.Channel != BookingChannel.Email;

    public bool IsOpen => InboxViewModel.NeedsAction(Mail.Status) || HasOpenReply;

    /// <summary>Name für Screenreader: Status, Absender, Kanal (wie die Pille nur außer Mail), Uhrzeit, Betreff; die KI-Zusammenfassung liest das Detail.</summary>
    /// <summary>Abgeschlossen, aber der Antwortentwurf ist nicht gesendet; der Server entscheidet.</summary>
    public bool HasOpenReply => Mail.ReplyOpen;

    public string ReplyOpenText => (Translator ?? Translations.German).Translate(TextKeys.Keys.Inbox.Row.ReplyOpen);

    public string AccessibleName => AccessibleNames.Join(StatusText, HasOpenReply ? ReplyOpenText : null, From, ShowChannel ? ChannelText : null, TimeText, Subject);
}

/// <summary>
/// Posteingang der KI-Terminannahme an der Rezeption: Mails, SMS, WhatsApp, Anrufe und Treatwell-Buchungen, die die Queue verarbeitet hat.
/// Neue Nachrichten kommen live; ohne Live-Verbindung fragt der Hintergrundabgleich der App regelmäßig nach.
/// </summary>
public partial class InboxViewModel : LocalizedViewModel, ITakesNewLocation
{
    private const int ListedDoneMaximum = 100;

    private readonly IWorkstationApi _api;
    private readonly ILiveUpdates? _live;
    private readonly TimeProvider _time;
    private readonly TimeSpan _poll;
    private Dictionary<Guid, TimeZoneInfo> _zones = [];
    private List<LocationDto> _locations = [];
    private bool _initialized;
    private int _version;

    public InboxViewModel(IWorkstationApi api, ILiveUpdates? live, TimeProvider time, TimeSpan? poll = null, ITranslator? translator = null, ToastState? toast = null)
        : base(translator, nameof(LiveText), nameof(LiveTip), nameof(MailboxFilterText))
    {
        _api = api;
        _live = live;
        _time = time;
        _poll = poll ?? TimeSpan.FromSeconds(1);
        Toast = toast ?? new ToastState(time);
        if (live is not null)
        {
            live.InboxChanged += id => _ = OnInboxChangedAsync(id);
        }
    }

    public ObservableCollection<InboxRow> Mails { get; } = [];

    /// <summary>Der Toast der Shell für Bestätigungen (design.md 5.10).</summary>
    public ToastState Toast { get; }

    [ObservableProperty]
    public partial InboxRow? SelectedRow { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDetail))]
    public partial InboxDetailViewModel? Detail { get; private set; }

    public bool HasDetail => Detail is not null;

    /// <summary>Nur die offenen Nachrichten; was offen ist, entscheidet der Server.</summary>
    [ObservableProperty]
    public partial bool OnlyOpen { get; set; }

    /// <summary>Gesetzt, wenn „Zeigen“ eines Postfachs hierher geführt hat: nur dessen Nachrichten.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMailboxFilter), nameof(MailboxFilterText))]
    public partial string? MailboxFilterName { get; private set; }

    private Guid? _mailboxFilter;
    private bool _filtering;
    // „Zeigen“ hat „Nur offene“ eingeschaltet; mit dem Filter nach Postfach geht es wieder aus.
    private bool _openForMailbox;

    public bool HasMailboxFilter => MailboxFilterName is not null;

    public string MailboxFilterText => T(TextKeys.Keys.Inbox.Filter.Mailbox, new { name = MailboxFilterName });

    /// <summary>Zeigt nur die Nachrichten eines Postfachs; ohne Kennung alle.</summary>
    public Task FilterMailboxAsync(Guid? mailboxId, string? name, bool onlyOpen = false)
    {
        _mailboxFilter = mailboxId;
        MailboxFilterName = mailboxId is null ? null : name;
        // Der Schalter lädt sonst selbst; hier lädt der Aufruf darunter.
        _filtering = true;
        if (onlyOpen && !OnlyOpen)
        {
            OnlyOpen = true;
            _openForMailbox = true;
        }
        else if (mailboxId is null && _openForMailbox)
        {
            OnlyOpen = false;
            _openForMailbox = false;
        }

        _filtering = false;

        return RefreshAsync();
    }

    [RelayCommand]
    private Task ClearMailboxFilterAsync() => FilterMailboxAsync(null, null);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LiveText), nameof(LiveTip))]
    public partial bool IsLive { get; private set; }

    public string LiveText => IsLive ? "Live" : T(TextKeys.Keys.Inbox.View.LiveText);

    public string LiveTip => IsLive ? T(TextKeys.Keys.Inbox.View.LiveTip) : T(TextKeys.Keys.Inbox.View.LiveTip2);

    /// <summary>Zahl der offenen Nachrichten für die Navigation, vom Server: unabhängig von den Filtern der Liste.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial int OpenCount { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial bool Loaded { get; private set; }

    public bool IsEmpty => Loaded && Mails.Count == 0;

    /// <summary>Der Server liefert alle offenen Nachrichten, von den übrigen nur die neuesten 100.</summary>
    [ObservableProperty]
    public partial bool OlderDoneHidden { get; private set; }

    [ObservableProperty]
    public partial string? Error { get; private set; }

    public void AddLocation(LocationDto location)
    {
        _locations.Add(location);
        _zones[location.Id] = TimeZoneInfo.FindSystemTimeZoneById(location.TimeZone);
    }

    public async Task InitializeAsync()
    {
        if (!_initialized)
        {
            _initialized = true;
            var locations = await _api.GetAsync<List<LocationDto>>("api/locations").ConfigureAwait(true);
            _locations = locations.Value ?? [];
            _zones = _locations.ToDictionary(l => l.Id, l => TimeZoneInfo.FindSystemTimeZoneById(l.TimeZone));
            if (_live is not null)
            {
                IsLive = await _live.WatchInboxAsync().ConfigureAwait(true);
            }
        }

        await RefreshAsync().ConfigureAwait(true);
    }

    partial void OnOnlyOpenChanged(bool value)
    {
        if (!_filtering)
        {
            // Die eigene Wahl der Person bleibt.
            _openForMailbox = false;
            _ = RefreshAsync();
        }
    }

    partial void OnSelectedRowChanged(InboxRow? value) => _ = OpenAsync(value?.Mail.Id);

    /// <summary>Liste und offene Nachricht neu laden; ein gerade bearbeiteter Entwurf bleibt stehen.</summary>
    [RelayCommand]
    public async Task RefreshAsync()
    {
        await LoadListAsync().ConfigureAwait(true);
        if (Detail is { } detail)
        {
            await detail.ReloadAsync().ConfigureAwait(true);
        }
    }

    /// <summary>Nur die Liste; die Auswahl bleibt, wenn die Nachricht noch dabei ist.</summary>
    private async Task LoadListAsync()
    {
        var version = ++_version;
        var path = OnlyOpen ? "api/inbox?open=true" : "api/inbox";
        if (_mailboxFilter is { } mailbox)
        {
            path += $"{(OnlyOpen ? '&' : '?')}mailboxId={mailbox}";
        }

        var result = await _api.GetAsync<List<InboundMailSummary>>(path).ConfigureAwait(true);
        if (version != _version)
        {
            return;
        }

        if (result.Value is null)
        {
            Error = result.Error;
            Loaded = true;
            return;
        }

        Error = null;
        var selected = SelectedRow?.Mail.Id;
        var rows = result.Value.Select(m => new InboxRow(m, TimeText(m.ReceivedAt), Translator)).ToList();
        // Beim Leeren nimmt die Liste der Maske die Auswahl zurück; die offenen Einzelheiten bleiben trotzdem.
        _keepDetail = true;
        Mails.Clear();
        foreach (var row in rows)
        {
            Mails.Add(row);
        }

        // Die Auswahl neu setzen, ohne die Einzelheiten neu zu laden.
        SelectedRow = rows.FirstOrDefault(r => r.Mail.Id == selected);
        _keepDetail = false;
        OlderDoneHidden = rows.Count(r => !r.IsOpen) >= ListedDoneMaximum;
        Loaded = true;
        OnPropertyChanged(nameof(IsEmpty));

        // Scheitert nur die Zahl, bleibt die alte stehen.
        var alerts = await _api.GetAsync<InboxAlerts>("api/inbox/alerts").ConfigureAwait(true);
        if (version == _version && alerts.Value is { } counted)
        {
            OpenCount = counted.Open;
        }
    }

    private bool _keepDetail;

    private async Task OpenAsync(Guid? id)
    {
        if (_keepDetail || !await LeaveDetailAsync().ConfigureAwait(true) || SelectedRow?.Mail.Id != id)
        {
            return;
        }

        if (id is not { } mailId)
        {
            Detail = null;
            return;
        }

        var result = await _api.GetAsync<InboundMailDto>($"api/inbox/{mailId}").ConfigureAwait(true);
        if (SelectedRow?.Mail.Id != mailId)
        {
            return;
        }

        if (result.Value is not { } mail)
        {
            // Ohne Einzelheiten keine markierte Zeile, sonst öffnet ein Klick darauf nichts.
            SelectedRow = null;
            Detail = null;
            Error = result.Error;
            return;
        }

        // Während des Ladens kann in der bisherigen Nachricht weitergeschrieben worden sein.
        if (!await LeaveDetailAsync().ConfigureAwait(true) || SelectedRow?.Mail.Id != mailId)
        {
            return;
        }

        Detail = NewDetail(mail);
        Error = null;
    }

    /// <summary>
    /// Speichert den geänderten Entwurf, bevor die offene Nachricht Platz macht. Scheitert das, bleibt sie offen und ihre Zeile markiert.
    /// </summary>
    private async Task<bool> LeaveDetailAsync()
    {
        if (Detail is not { } open || await open.SaveChangedDraftAsync().ConfigureAwait(true))
        {
            return true;
        }

        // Die Liste der Maske übernimmt eine Auswahl nicht, die noch während ihres eigenen Wechsels gesetzt wird.
        await Task.Yield();
        if (Detail == open)
        {
            _keepDetail = true;
            SelectedRow = Mails.FirstOrDefault(r => r.Mail.Id == open.Id);
            _keepDetail = false;
        }

        return false;
    }

    private InboxDetailViewModel NewDetail(InboundMailDto mail) =>
        new(_api, mail, Zone(mail.LocationId), _poll, LoadListAsync, CloseDetail, _locations, _time, Translator)
        {
            Dialogs = Dialogs,
            CustomerRequested = CustomerRequested,
            CustomerEditRequested = CustomerEditRequested,
            ShowToast = text => Toast.Show(text),
        };

    /// <summary>Auch ohne markierte Zeile, wenn die offene Nachricht nicht mehr in der Liste steht.</summary>
    private void CloseDetail()
    {
        SelectedRow = null;
        Detail = null;
    }

    /// <summary>Kundenkarte öffnen (Shell); in der Kundenübersicht von Absender und Vorschlägen.</summary>
    public Func<Guid, Task>? CustomerRequested { get; set; }

    /// <summary>Kundenkarte öffnen und die Kundendaten bearbeiten (Shell).</summary>
    public Func<Guid, Task>? CustomerEditRequested { get; set; }

    /// <summary>Live-Meldung: Liste neu laden und die offene Nachricht auffrischen, ohne einen gerade bearbeiteten Entwurf zu überschreiben.</summary>
    private async Task OnInboxChangedAsync(Guid mailId)
    {
        if (!_initialized)
        {
            return;
        }

        IsLive = true;
        await LoadListAsync().ConfigureAwait(true);
        if (Detail is { } detail && (detail.Id == mailId || mailId == Guid.Empty))
        {
            await detail.ReloadAsync().ConfigureAwait(true);
        }
    }

    /// <summary>Eine bestimmte Nachricht öffnen (z. B. aus einer Meldung des Kalenders); der Filter „Nur offene“ fällt dafür weg.</summary>
    public async Task ShowMailAsync(Guid mailId)
    {
        await InitializeAsync().ConfigureAwait(true);
        if (OnlyOpen)
        {
            OnlyOpen = false;
            await RefreshAsync().ConfigureAwait(true);
        }

        SelectedRow = Mails.FirstOrDefault(r => r.Mail.Id == mailId);
    }

    /// <summary>Für den Hintergrundabgleich der App: nur ohne Live-Verbindung nachfragen.</summary>
    public Task CheckInAsync() => _initialized && !IsLive ? RefreshAsync() : Task.CompletedTask;

    /// <summary>Nach einem Verbindungsausfall neu laden, auch mit Live-Verbindung: was während der Unterbrechung kam, ist nicht live angekommen.</summary>
    public Task ReloadAfterOutageAsync() => _initialized ? RefreshAsync() : Task.CompletedTask;

    private TimeZoneInfo Zone(Guid? locationId) =>
        locationId is { } id && _zones.TryGetValue(id, out var zone) ? zone : _zones.Values.FirstOrDefault() ?? TimeZoneInfo.Local;

    private string TimeText(DateTimeOffset at)
    {
        var zone = _zones.Values.FirstOrDefault() ?? TimeZoneInfo.Local;
        var local = DayLayout.Local(at, zone);
        var today = DateOnly.FromDateTime(DayLayout.Local(_time.GetUtcNow(), zone));
        return DateOnly.FromDateTime(local) == today
            ? local.ToString("HH:mm", CultureInfo.InvariantCulture)
            : DayLayout.ShortDayTime(at, zone);
    }

    public static bool NeedsAction(InboundMailStatus status) =>
        status is InboundMailStatus.NeedsReview or InboundMailStatus.Proposed or InboundMailStatus.Failed or InboundMailStatus.AwaitingAi;

    public static string StatusName(InboundMailStatus status, ITranslator? translator = null) => (translator ?? Translations.German).Translate(status switch
    {
        InboundMailStatus.Received => TextKeys.Keys.Inbox.Status.Received,
        InboundMailStatus.Booked => TextKeys.Keys.Inbox.Status.Booked,
        InboundMailStatus.Proposed => TextKeys.Keys.Inbox.Status.Proposed,
        InboundMailStatus.Cancelled => TextKeys.Keys.Inbox.Status.Cancelled,
        InboundMailStatus.NeedsReview => TextKeys.Keys.Inbox.Status.NeedsReview,
        InboundMailStatus.Ignored => TextKeys.Keys.Inbox.Status.Ignored,
        InboundMailStatus.SortedOut => TextKeys.Keys.Inbox.Status.SortedOut,
        InboundMailStatus.AwaitingAi => TextKeys.Keys.Inbox.Status.AwaitingAi,
        _ => TextKeys.Keys.Inbox.Status.Failed,
    });

    public static string ChannelName(BookingChannel channel, ITranslator? translator = null) => channel switch
    {
        BookingChannel.Email => (translator ?? Translations.German).Translate(TextKeys.Keys.Inbox.Channel.Email),
        BookingChannel.Treatwell => "Treatwell",
        BookingChannel.Platform => (translator ?? Translations.German).Translate(TextKeys.Keys.Inbox.Channel.Platform),
        BookingChannel.Sms => "SMS",
        BookingChannel.WhatsApp => "WhatsApp",
        _ => (translator ?? Translations.German).Translate(TextKeys.Keys.Inbox.Channel.Call),
    };
}

/// <summary>
/// Vorschlag, wer der Absender ist; „Zuordnen“ übernimmt ihn (mit der Rezeption als Entscheiderin, ADR 0061). Ein Klick auf den Namen zeigt die
/// Kundenübersicht wie im Kalender, damit die Rezeption vor dem Zuordnen sieht, wer es ist.
/// </summary>
public sealed partial class CandidateOption(CustomerCandidateDto candidate, Func<CustomerCandidateDto, Task> assign, CustomerOverviewViewModel overview, ITranslator translator)
{
    public string Name => candidate.Name;

    public CustomerOverviewViewModel Overview => overview;

    public string Reason => candidate.Reason;

    /// <summary>Wie sicher der Vorschlag ist, in Worten.</summary>
    public string StageText => translator.Translate(candidate.Stage switch
    {
        1 => TextKeys.Keys.Inbox.Candidate.SharedContact,
        2 => TextKeys.Keys.Inbox.Candidate.NumberMatches,
        3 => TextKeys.Keys.Inbox.Candidate.NameAndMore,
        _ => TextKeys.Keys.Inbox.Candidate.SimilarName,
    });

    [RelayCommand]
    private Task AssignAsync() => assign(candidate);
}

/// <summary>Eine freie Zeit als Knopf: zum Verschieben eines Termins oder zum Eintragen einer Portal-Buchung.</summary>
public sealed record MoveOption(AvailableSlot Slot, string Text);

/// <summary>
/// Geöffnete Nachricht, aus Sicht der Rezeption so einfach wie möglich (Auftraggeber, 29.10.2026): oben die Nachricht (fremdsprachig mit „DE“), rechts daneben
/// die freie Zeit; ein Klick merkt die Zeit für den Gast vor und schreibt den Vorschlag in den Entwurf (ADR 0083). Gesendet wird erst nach Freigabe
/// durch die Rezeption, immer mit dem Hinweis auf die KI (AI Act Art. 50), den der Server anhängt.
/// </summary>
[AiOutput(AiFunctions.InboxRead, AiFunctions.InboxDraft)]
public partial class InboxDetailViewModel : LocalizedViewModel
{
    private readonly IWorkstationApi _api;
    private readonly TimeZoneInfo _zone;
    private readonly TimeSpan _poll;
    private readonly Func<Task> _changed;
    private readonly Action _close;
    private readonly TimeProvider _time;

    public InboxDetailViewModel(IWorkstationApi api, InboundMailDto mail, TimeZoneInfo zone, TimeSpan poll, Func<Task> changed, Action close,
        IReadOnlyList<LocationDto>? locations = null, TimeProvider? time = null, ITranslator? translator = null)
        : base(translator, nameof(HoldText), nameof(Candidates), nameof(SenderTip), nameof(LanguageButton), nameof(CandidatesHint), nameof(CreateCustomerText), nameof(AcceptPendingText), nameof(AssignedText), nameof(LanguageButtonTip), nameof(TranslationNote), nameof(ReplyLabel), nameof(ReplyState), nameof(DraftHint), nameof(HoldDetail), nameof(MoveOptions), nameof(AcceptOptions), nameof(SalutationSuggestionText), nameof(StatusText), nameof(Details), nameof(PaymentText), nameof(AttachmentNote), nameof(ForwardedNote), nameof(ReplyTargetNote), nameof(HeaderName), nameof(FromText), nameof(SenderLine))
    {
        _api = api;
        _zone = zone;
        _poll = poll;
        _changed = changed;
        _close = close;
        _time = time ?? TimeProvider.System;
        FreeTimeLocations = locations ?? [];
        Mail = mail;
        ReplySubject = mail.ReplySubject ?? "";
        ReplyBody = mail.ReplyBody ?? "";
        _ = LoadAssignedNameAsync();
        _cancelOptionsLoad = LoadCancelOptionsAsync();
        SyncFreeTime();
    }

    // ---------- Wer ist das? Vorschläge für den Absender, Zuordnen, Neu anlegen, Lösen (ADR 0061) ----------

    /// <summary>Bis zu drei Vorschläge, solange der Absender keinem Kunden sicher oder bestätigt zugeordnet ist.</summary>
    public IReadOnlyList<CandidateOption> Candidates => !Mail.CustomerConfirmed && CanDecideCustomer && Mail.CustomerCandidates is { Count: > 0 } found
        ? [.. found.Select(c => new CandidateOption(c, AssignAsync, OverviewFor(c.CustomerId), Translator))]
        : [];

    /// <summary>Kundenkarte öffnen (Shell: Bereich „Kunden“), wie in der Kundenübersicht des Kalenders.</summary>
    public Func<Guid, Task>? CustomerRequested { get; init; }

    /// <summary>Kundenkarte öffnen und gleich die Kundendaten bearbeiten.</summary>
    public Func<Guid, Task>? CustomerEditRequested { get; init; }

    /// <summary>Bestätigung einer eigenen Aktion als Toast der Shell.</summary>
    public Action<string>? ShowToast { get; init; }

    private CustomerOverviewViewModel? _overview;

    /// <summary>Kundenübersicht des erkannten Absenders (Flyout an Initialen und Namen im Kopf), dieselbe wie im Terminkopf des Kalenders.</summary>
    public CustomerOverviewViewModel? Overview => Mail is { CustomerConfirmed: true, CustomerId: { } id }
        ? _overview is { CustomerId: var shown } current && shown == id ? current : _overview = OverviewFor(id)
        : null;

    /// <summary>Lädt die Kundenübersicht neu; beim Öffnen des Flyouts, damit der Stand nie veraltet ist.</summary>
    public void ReloadOverview() => _ = Overview?.LoadAsync();

    private CustomerOverviewViewModel OverviewFor(Guid customerId) => new(_api, customerId, _time,
        CustomerRequested is { } open ? () => open(customerId) : null,
        CustomerEditRequested is { } edit ? () => _ = edit(customerId) : null, Translator);

    /// <summary>Kopf der Nachricht: der Name des erkannten Kunden, sonst der Absender, wie er schreibt.</summary>
    public string HeaderName => HasAssigned && AssignedName is { } name ? name
        : IsContentErased ? T(TextKeys.Keys.Inbox.Content.Erased)
        : Mail.FromName ?? Mail.From;

    /// <summary>Zeile unter dem Namen: beim erkannten Kunden der Absender, wie er schreibt; sonst die Mailadresse bzw. Nummer hinter dem Namen.</summary>
    public string? SenderLine => HasAssigned ? FromText : Mail.FromName is not null ? Mail.From : null;

    public string AssignedInitials => DayLayout.Initials(AssignedName ?? Mail.FromName ?? "");

    /// <summary>Hinweis am Namen im Kopf; nur wenn er die Kundenübersicht zeigt.</summary>
    public string? SenderTip => HasAssigned ? T(TextKeys.Keys.Inbox.Detail.SenderTip) : null;

    public bool HasCandidates => Candidates.Count > 0;

    /// <summary>Wie auf dem Server: nur solange die Rezeption noch entscheidet.</summary>
    private bool CanDecideCustomer =>
        (Mail.Status is InboundMailStatus.NeedsReview or InboundMailStatus.Proposed
            && (Mail.AppointmentId is null || Mail.Kind == InboundMailKind.Cancellation)
            || AssignmentOpen)
        && !Mail.Reproposing && Mail.ReplyStatus != ReplyStatus.Sending;

    /// <summary>Treatwell-Buchung, die schon im Kalender steht, deren Gast aber noch vorläufig angelegt ist (ADR 0062).</summary>
    public bool AssignmentOpen => Mail.CustomerAssignmentOpen;

    /// <summary>Der Text im Kasten „Wer ist das?“; er trägt auch die Aussage des Hinweises vom Server, der darum bei den Vorschlägen entfällt (<see cref="HasNote"/>).</summary>
    public string CandidatesHint => AssignmentOpen
        ? T(TextKeys.Keys.Inbox.Detail.CandidatesHint)
        : T(TextKeys.Keys.Inbox.Detail.CandidatesHint2);

    public string CreateCustomerText => AssignmentOpen ? T(TextKeys.Keys.Inbox.Detail.CreateCustomerText) : T(TextKeys.Keys.Inbox.Detail.CreateCustomerText2);

    /// <summary>
    /// „KI-Vorschlag aus der Mail: Frau · Dr.“; nur ein Hinweis, übernommen wird nichts von selbst (ADR 0064). Die Rezeption trägt es in der
    /// Kundenkarte ein, wenn es stimmt.
    /// </summary>
    public string? SalutationSuggestionText => new[] { Mail.SuggestedSalutation is { } s ? PersonNames.Label(s) : null, Mail.SuggestedTitlesBefore }
        .Where(p => !string.IsNullOrEmpty(p)).ToList() is { Count: > 0 } parts
            ? T(TextKeys.Keys.Inbox.Sender.AiSuggestion, new { parts = string.Join(" · ", parts) })
            : null;

    /// <summary>„Vorab über Treatwell bezahlt: 35,00 €“ oder „Zahlt vor Ort“.</summary>
    public string? PaymentText => PlatformText.Payment(Mail.PlatformPayment, Mail.PrepaidAmount, translator: Translator,
        portal: Mail.Channel == BookingChannel.Platform);

    /// <summary>Steht die Zahlung schon in der Zusammenfassung der KI, zeigt die eigene Karte sie nicht noch einmal.</summary>
    public bool HasPaymentText => PaymentText is { } payment && Mail.Summary?.Contains(payment, StringComparison.Ordinal) != true;

    /// <summary>Die Buchung steht im Kalender, ist in Treatwell aber noch anzunehmen, bis die Rezeption „Erledigt“ sagt.</summary>
    public bool ShowAcceptPending => Mail.AcceptInPlatformPending;

    public string AcceptPendingText => T(TextKeys.Keys.Inbox.Detail.AcceptPendingText, new { platformReference = Mail.PlatformReference });

    [RelayCommand(CanExecute = nameof(CanConfirmAccepted))]
    private Task PlatformAcceptedAsync() => ActAsync(
        () => _api.PostAsync<InboundMailDto>($"api/inbox/{Id}/platform-accepted", null), T(TextKeys.Keys.Inbox.Done.PlatformAccepted));

    private bool CanConfirmAccepted => ShowAcceptPending && !Busy;

    /// <summary>Häkchen: Mailadresse bzw. Nummer des Absenders in der Kundenkarte merken (nächste Nachricht ist dann sicher zugeordnet).</summary>
    [ObservableProperty]
    public partial bool RememberContact { get; set; }

    public bool HasAssigned => Mail is { CustomerConfirmed: true, CustomerId: not null };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AssignedText), nameof(HeaderName), nameof(AssignedInitials))]
    public partial string? AssignedName { get; private set; }

    public string AssignedText => AssignedName is { } name ? T(TextKeys.Keys.Inbox.Detail.Assigned, new { name }) : T(TextKeys.Keys.Inbox.Detail.AssignedText);

    public bool CanReleaseCustomer => HasAssigned && CanDecideCustomer && !Busy;

    private Guid? _assignedLoaded;

    private async Task LoadAssignedNameAsync()
    {
        if (Mail is not { CustomerConfirmed: true, CustomerId: { } id } || _assignedLoaded == id)
        {
            return;
        }

        _assignedLoaded = id;
        var result = await _api.GetAsync<CustomerDto>($"api/customers/{id}").ConfigureAwait(true);
        if (Mail.CustomerId == id)
        {
            AssignedName = result.Value?.InHouseName;
        }
    }

    private Task AssignAsync(CustomerCandidateDto candidate) => ActAsync(
        () => _api.PostAsync<InboundMailDto>($"api/inbox/{Id}/customer/assign", new AssignCustomerInput(candidate.CustomerId, RememberContact)),
        T(TextKeys.Keys.Inbox.Detail.AssignedSentence, new { name = candidate.Name }));

    private bool CanCreateCustomer => HasCandidates && !Busy;

    /// <summary>Der Absender ist niemand von den Vorschlägen: Kunde aus Name, Telefon und Mailadresse der Nachricht anlegen.</summary>
    [RelayCommand(CanExecute = nameof(CanCreateCustomer))]
    private Task CreateCustomerAsync() => ActAsync(
        () => _api.PostAsync<InboundMailDto>($"api/inbox/{Id}/customer/new", new NewCustomerFromMailInput()),
        T(TextKeys.Keys.Inbox.Done.CustomerCreated));

    [RelayCommand(CanExecute = nameof(CanReleaseCustomer))]
    private Task ReleaseCustomerAsync() => ActAsync(
        () => _api.PostAsync<InboundMailDto>($"api/inbox/{Id}/customer/release", null), T(TextKeys.Keys.Inbox.Done.CustomerReleased));

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Subject), nameof(FromText), nameof(StatusText), nameof(IsCritical), nameof(IsWarn), nameof(IsOk),
        nameof(Details), nameof(Summary), nameof(HasSummary), nameof(Note), nameof(HasNote), nameof(Body),
        nameof(ShowReply), nameof(ReplyLabel), nameof(IsShortMessage), nameof(IsDraft), nameof(CanEditDraft), nameof(CanDiscardReply), nameof(ReplyState), nameof(DraftHint),
        nameof(CanRetry), nameof(IsHeldAsPortal), nameof(CanReread), nameof(CanRestore), nameof(CanDismiss), nameof(CanReopen), nameof(IsWorking), nameof(HasTranslation), nameof(ShowsTranslation), nameof(MessageText),
        nameof(MessageSubject), nameof(HasMessageSubject), nameof(TranslationNote), nameof(HasTranslationNote), nameof(ReplyTranslation), nameof(HasReplyTranslation),
        nameof(CanRevise), nameof(IsRevising), nameof(ReplyNotice), nameof(HasReplyNotice), nameof(LanguageButton), nameof(LanguageButtonTip),
        nameof(CanCancelAppointment), nameof(CanMoveAppointment), nameof(MoveOptions), nameof(AcceptOptions), nameof(HasAcceptOptions), nameof(Candidates), nameof(HasCandidates), nameof(HasAssigned),
        nameof(AssignedText), nameof(CanReleaseCustomer), nameof(AssignmentOpen), nameof(CandidatesHint), nameof(CreateCustomerText),
        nameof(PaymentText), nameof(HasPaymentText), nameof(ShowAcceptPending), nameof(AcceptPendingText), nameof(SalutationSuggestionText),
        nameof(ShowFreeTime), nameof(HasHold), nameof(HoldText), nameof(HoldDetail), nameof(HeaderName), nameof(Overview), nameof(AssignedInitials), nameof(SenderTip), nameof(SenderLine),
        nameof(SenderUnverified), nameof(AttachmentNote), nameof(HasAttachmentNote), nameof(ForwardedNote), nameof(HasForwardedNote),
        nameof(ReplyTargetNote), nameof(HasReplyTargetNote))]
    [NotifyCanExecuteChangedFor(nameof(SaveDraftCommand), nameof(SendCommand), nameof(ReviseCommand), nameof(ReviseCustomCommand),
        nameof(UndoRevisionCommand), nameof(ReleaseCustomerCommand), nameof(PlatformAcceptedCommand), nameof(ConfirmHoldCommand), nameof(ReleaseHoldCommand))]
    public partial InboundMailDto Mail { get; private set; }

    public Guid Id => Mail.Id;

    public string Subject => Mail.Subject;

    /// <summary>Inhalt geleert (ADR 0132): nichts zu lesen, zu beantworten oder erneut zu verarbeiten.</summary>
    private bool IsContentErased => Mail is { From: "", Subject: "", Body: "" };

    /// <summary>Die Karte mit Betreff und Text; an einer geleerten Nachricht gibt es nichts zu zeigen.</summary>
    public bool ShowMessage => !IsContentErased;

    public string FromText => IsContentErased ? T(TextKeys.Keys.Inbox.Content.Erased)
        : Mail.FromName is { } name ? $"{name} <{Mail.From}>" : Mail.From;

    public string StatusText => InboxViewModel.StatusName(Mail.Status, Translator);

    public bool IsCritical => Mail.Status is InboundMailStatus.NeedsReview or InboundMailStatus.Failed;

    public bool IsWarn => Mail.Status is InboundMailStatus.Proposed or InboundMailStatus.AwaitingAi;

    public bool IsOk => Mail.Status == InboundMailStatus.Booked;

    /// <summary>Kanal, Eingang und erkannte Sprache.</summary>
    public string Details => string.Join(" · ", new[]
    {
        InboxViewModel.ChannelName(Mail.Channel, Translator),
        DayLayout.ShortDayTime(Mail.ReceivedAt, _zone),
        Mail.Language is { } language ? T(TextKeys.Keys.Inbox.Detail.Language, new { language = ClosureLanguage.Name(language, Translator) }) : null,
    }.Where(s => s is not null));

    public string? Summary => Mail.Summary;

    public bool HasSummary => !string.IsNullOrEmpty(Mail.Summary);

    public string? Note => Mail.Note;

    /// <summary>„Wer ist das? …“ vom Server entfällt, solange der Kasten „Wer ist das?“ mit denselben Angaben darunter steht.</summary>
    public bool HasNote => !string.IsNullOrEmpty(Mail.Note) && !(HasCandidates && Mail.Note.StartsWith(WhoIsThisPrefix, StringComparison.Ordinal));

    private const string WhoIsThisPrefix = "Wer ist das?";

    public string Body => Mail.Body;

    // ---------- Hinweise zu Absender und Inhalt (T-447) ----------

    /// <summary>Nur bei Mail: die anderen Kanäle haben keine Absenderprüfung durch das Postfach.</summary>
    public bool SenderUnverified => Mail is { Channel: BookingChannel.Email, SenderVerified: false };

    /// <summary>Was wegfällt, mit Namen, soweit der Server sie nennt (höchstens fünf); der Rest steht als Zahl dahinter.</summary>
    public string? AttachmentNote
    {
        get
        {
            var total = Mail.AttachmentCount;
            if (total <= 0)
            {
                return null;
            }

            var named = Mail.AttachmentNames ?? [];
            var names = string.Join(", ", named);
            return named.Count == 0 ? T(TextKeys.Keys.Inbox.Detail.Attachments, new { count = total })
                : total > named.Count ? T(TextKeys.Keys.Inbox.Detail.AttachmentsMore, new { count = total - named.Count, total, names })
                : T(TextKeys.Keys.Inbox.Detail.AttachmentsNamed, new { count = total, names });
        }
    }

    public bool HasAttachmentNote => AttachmentNote is not null;

    public string? ForwardedNote => Mail.ForwardedFrom is not { } sender ? null
        : T(TextKeys.Keys.Inbox.Detail.ForwardedFrom, new { sender, from = FromText })
            + (Mail.ReplyTo is { } replyTo ? $" {T(TextKeys.Keys.Inbox.Detail.ForwardedReply, new { replyTo })}" : "");

    public bool HasForwardedNote => ForwardedNote is not null;

    /// <summary>Nur bei Mail mit abweichender Antwortadresse, etwa hinter einem Kontaktformular.</summary>
    public string? ReplyTargetNote => Mail.Channel == BookingChannel.Email && Mail.ReplyTo is { } replyTo
        && !string.Equals(replyTo, Mail.From, StringComparison.OrdinalIgnoreCase)
            ? T(TextKeys.Keys.Inbox.Detail.ReplyGoesTo, new { replyTo })
            : null;

    public bool HasReplyTargetNote => ReplyTargetNote is not null;

    public bool IsForeign => Mail.Language is { } language && language != "de";

    /// <summary>Es gibt eine Übersetzung ins Deutsche (bei abweichender Zahl nur auf Wunsch).</summary>
    public bool HasTranslation => Mail.Translation is MessageTranslationState.Done or MessageTranslationState.Mismatch && Mail.TranslatedBody is not null;

    /// <summary>„DE“ (Taste O): die deutsche Übersetzung statt des Originals; die Nachricht steht zuerst so da, wie der Gast sie geschrieben hat (Auftraggeber, 29.10.2026).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsTranslation), nameof(MessageText), nameof(MessageSubject), nameof(HasMessageSubject), nameof(TranslationNote),
        nameof(HasTranslationNote), nameof(LanguageButton), nameof(LanguageButtonTip))]
    public partial bool GermanChosen { get; set; }

    public bool ShowsTranslation => HasTranslation && GermanChosen;

    public string MessageText => ShowsTranslation ? Mail.TranslatedBody! : Mail.Body;

    public string MessageSubject => ShowsTranslation && Mail.TranslatedSubject is { } subject ? subject : Mail.Subject;

    /// <summary>Der Betreff steht schon im Kopf; nur ein übersetzter Betreff steht zusätzlich über der Nachricht.</summary>
    public bool HasMessageSubject => ShowsTranslation && Mail.TranslatedSubject is not null;

    /// <summary>„DE“ zeigt die Übersetzung, „Original“ wieder den Text des Gastes.</summary>
    public string LanguageButton => ShowsTranslation ? T(TextKeys.Keys.Inbox.Detail.OriginalButton) : "DE";

    public string LanguageButtonTip => ShowsTranslation ? T(TextKeys.Keys.Inbox.Detail.LanguageButtonTip) : T(TextKeys.Keys.Inbox.Detail.LanguageButtonTip2);

    /// <summary>Höchstens eine kurze Zeile: übersetzt (mit Warnung bei abweichender Zahl) oder läuft noch.</summary>
    public string? TranslationNote => Mail.Translation switch
    {
        MessageTranslationState.Pending when IsForeign => T(TextKeys.Keys.Inbox.Detail.TranslationNote),
        MessageTranslationState.Mismatch when ShowsTranslation => T(TextKeys.Keys.Inbox.Detail.TranslationNote2),
        _ => null,
    };

    public bool HasTranslationNote => TranslationNote is not null;

    [RelayCommand]
    public void ToggleOriginal()
    {
        if (HasTranslation)
        {
            GermanChosen = !GermanChosen;
        }
    }

    /// <summary>Rückübersetzung des Entwurfs, solange er nicht geändert ist.</summary>
    public string? ReplyTranslation => DraftChanged ? null : Mail.ReplyTranslation;

    public bool HasReplyTranslation => ReplyTranslation is not null && IsForeign;

    public bool CanRevise => Mail.CanRevise && IsDraft;

    public bool IsRevising => Mail.ReplyRevising;

    public string? ReplyNotice => Mail.ReplyNotice;

    public bool HasReplyNotice => ReplyNotice is not null;

    /// <summary>Eigener Hinweis zum Überarbeiten, z. B. „bitte Parkplatz erwähnen“.</summary>
    [ObservableProperty]
    public partial string ReviseInstruction { get; set; } = "";

    /// <summary>Namen der Felder (<c>x:Name</c>) für <see cref="FocusRequested"/>: das Feld mit dem Fehler bekommt den Fokus.</summary>
    public const string ReplyBodyField = "ReplyBodyBox";

    public const string ReviseInstructionField = "ReviseInstructionBox";

    /// <summary>Die Ansicht setzt den Fokus in das Feld dieses Namens.</summary>
    public event Action<string>? FocusRequested;

    /// <summary>Fehler an den Feldern (masken.md, R8); jeder verschwindet mit der nächsten Eingabe im Feld.</summary>
    [ObservableProperty]
    public partial string? ReplyBodyError { get; private set; }

    [ObservableProperty]
    public partial string? ReviseInstructionError { get; private set; }

    partial void OnReviseInstructionChanged(string value) => ReviseInstructionError = null;

    public bool IsShortMessage => Mail.Channel is BookingChannel.Sms or BookingChannel.WhatsApp or BookingChannel.Phone;

    public bool ShowReply => !IsContentErased && Mail.ReplyTo is not null && Mail.ReplyStatus != ReplyStatus.None;

    public string ReplyLabel => IsShortMessage
        ? T(TextKeys.Keys.Inbox.Reply.ShortLabel, new { channel = Mail.Channel == BookingChannel.WhatsApp ? "WhatsApp" : "SMS", replyTo = Mail.ReplyTo })
        : T(TextKeys.Keys.Inbox.Detail.ReplyLabel, new { replyTo = Mail.ReplyTo });

    public bool IsDraft => Mail.ReplyStatus == ReplyStatus.Draft;

    /// <summary>Während der KI-Überarbeitung lässt sich nichts speichern, also auch nichts tippen.</summary>
    public bool CanEditDraft => IsDraft && !IsRevising;

    /// <summary>„Keine Antwort nötig“: nur an eingetragenen oder stornierten Anfragen, die sonst offen blieben.</summary>
    public bool CanDiscardReply => CanEditDraft && Mail.Status is InboundMailStatus.Booked or InboundMailStatus.Cancelled;

    public string ReplyState => Mail.ReplyStatus switch
    {
        ReplyStatus.Sent => T(TextKeys.Keys.Inbox.Detail.ReplySent),
        ReplyStatus.Sending => T(TextKeys.Keys.Inbox.Detail.ReplyState),
        _ => "",
    };

    /// <summary>Eine Zeile unter dem Entwurf: was beim Senden angehängt wird (AI Act Art. 50, Text vom Server).</summary>
    public string DraftHint => T(TextKeys.Keys.Inbox.Detail.DraftHint, new { aiDisclosure = Mail.AiDisclosure });

    public bool CanRetry => !IsContentErased && Mail.Status == InboundMailStatus.Failed;

    /// <summary>Ohne Absender-Regel als Portal-Buchung zurückgehalten: neu lesen oder als Anfrage bearbeiten.</summary>
    public bool IsHeldAsPortal => !IsContentErased && Mail is { Status: InboundMailStatus.NeedsReview, HeldAsPortal: true };

    /// <summary>„Erneut lesen“, nachdem die Absender-Regel angelegt ist: auch für Treatwell-Mails ohne Regel.</summary>
    public bool CanReread => !IsContentErased && (IsHeldAsPortal
        || Mail is { Status: InboundMailStatus.NeedsReview, Channel: BookingChannel.Treatwell, SenderRulePattern: null, AppointmentId: null });

    public bool CanRestore => !IsContentErased && Mail.Status == InboundMailStatus.SortedOut;

    public bool CanDismiss => InboxViewModel.NeedsAction(Mail.Status);

    /// <summary>Die Queue arbeitet gerade (Verarbeitung, neuer Entwurf oder Senden).</summary>
    public bool IsWorking => Mail.Status == InboundMailStatus.Received || Mail.ReplyStatus == ReplyStatus.Sending || Mail.ReplyRevising
        || Mail.Reproposing || Mail.Translation == MessageTranslationState.Pending;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveDraftCommand), nameof(SendCommand))]
    public partial string ReplySubject { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveDraftCommand), nameof(SendCommand))]
    public partial string ReplyBody { get; set; }

    /// <summary>Entwurf weicht vom gespeicherten Stand ab.</summary>
    public bool DraftChanged => ReplySubject != (Mail.ReplySubject ?? "") || ReplyBody != (Mail.ReplyBody ?? "");

    /// <summary>Fehler einer Aktion oder ein Ergebnis mit nächstem Schritt; steht bis zur nächsten Aktion. Übrige Bestätigungen: <see cref="ShowToast"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotice))]
    public partial string? Notice { get; private set; }

    public bool HasNotice => Notice is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoticeSeverity))]
    public partial bool NoticeIsError { get; private set; }

    /// <summary>Fehler als Fehler-Meldung, ein Ergebnis mit nächstem Schritt neutral.</summary>
    public InfoBarSeverity NoticeSeverity => NoticeIsError ? InfoBarSeverity.Error : InfoBarSeverity.Info;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveDraftCommand), nameof(SendCommand), nameof(RetryCommand), nameof(AsRequestCommand), nameof(RestoreCommand), nameof(DismissCommand), nameof(ReopenCommand), nameof(DiscardReplyCommand),
        nameof(CancelAppointmentCommand), nameof(AcceptProposalCommand), nameof(CreateCustomerCommand), nameof(ReleaseCustomerCommand), nameof(ConfirmHoldCommand), nameof(ReleaseHoldCommand))]
    public partial bool Busy { get; private set; }

    partial void OnReplySubjectChanged(string value) => OnPropertyChanged(nameof(DraftChanged));

    partial void OnReplyBodyChanged(string value)
    {
        ReplyBodyError = null;
        OnPropertyChanged(nameof(DraftChanged));
        OnPropertyChanged(nameof(ReplyTranslation));
        OnPropertyChanged(nameof(HasReplyTranslation));
    }

    /// <summary>Neu laden (Live-Meldung); ein gerade bearbeiteter Entwurf bleibt stehen.</summary>
    public async Task ReloadAsync()
    {
        var result = await _api.GetAsync<InboundMailDto>($"api/inbox/{Id}").ConfigureAwait(true);
        if (result.Value is { } mail)
        {
            Show(mail, keepDraft: DraftChanged);
        }
    }

    private void Show(InboundMailDto mail, bool keepDraft = false)
    {
        Mail = mail;
        if (!keepDraft)
        {
            ReplySubject = mail.ReplySubject ?? "";
            ReplyBody = mail.ReplyBody ?? "";
        }

        OnPropertyChanged(nameof(DraftChanged));
        if (!mail.CustomerConfirmed || mail.CustomerId is null)
        {
            _assignedLoaded = null;
            AssignedName = null;
        }

        _ = LoadAssignedNameAsync();
        _cancelOptionsLoad = LoadCancelOptionsAsync();
        SyncFreeTime();
    }

    // ---------- Freie Zeit rechts neben der Nachricht und Vormerkung (ADR 0083) ----------

    /// <summary>Text des Hauptknopfs der freien Zeit im Posteingang.</summary>
    public static string HoldLabel(ITranslator? translator = null) => (translator ?? Translations.German).Translate(TextKeys.Keys.Inbox.Detail.HoldLabel);

    /// <summary>Terminanfrage ohne Termin (wie der Server sie sieht): rechts steht die freie Zeit.</summary>
    public bool ShowFreeTime => !IsContentErased && Mail.CanRepropose && Mail.Channel != BookingChannel.Treatwell;

    public IReadOnlyList<LocationDto> FreeTimeLocations { get; }

    /// <summary>Mehr als ein Standort: die Rezeption wählt ihn, vorbelegt mit dem erkannten.</summary>
    public bool HasLocationChoice => FreeTimeLocations.Count > 1;

    [ObservableProperty]
    public partial LocationDto? FreeTimeLocation { get; set; }

    [ObservableProperty]
    public partial FreeTimeViewModel? FreeTime { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFreeTimeError))]
    public partial string? FreeTimeError { get; private set; }

    public bool HasFreeTimeError => FreeTimeError is not null;

    private int _freeTimeVersion;

    partial void OnFreeTimeLocationChanged(LocationDto? value) => _ = LoadFreeTimeAsync();

    /// <summary>Die freie Zeit erscheint, sobald die Anfrage eine offene Terminanfrage ist, und verschwindet mit der Vormerkung.</summary>
    private void SyncFreeTime()
    {
        if (!ShowFreeTime)
        {
            FreeTime = null;
            return;
        }

        if (FreeTimeLocation is null)
        {
            FreeTimeLocation = FreeTimeLocations.FirstOrDefault(l => l.Id == Mail.LocationId)
                ?? (FreeTimeLocations.Count == 1 ? FreeTimeLocations[0] : null);
        }
        else if (FreeTime is null)
        {
            _ = LoadFreeTimeAsync();
        }
    }

    private async Task LoadFreeTimeAsync()
    {
        var version = ++_freeTimeVersion;
        FreeTime = null;
        FreeTimeError = null;
        if (FreeTimeLocation is not { } location || !ShowFreeTime)
        {
            return;
        }

        var resources = await _api.GetAsync<LocationResources>($"api/locations/{location.Id}/resources").ConfigureAwait(true);
        if (version != _freeTimeVersion)
        {
            return;
        }

        if (resources.Value is not { } loaded)
        {
            FreeTimeError = _api.IsOffline ? T(TextKeys.Keys.Inbox.Detail.FreeTimeError) : resources.Error ?? T(TextKeys.Keys.Inbox.Detail.FreeTimeError2);
            return;
        }

        var zone = TimeZoneInfo.FindSystemTimeZoneById(location.TimeZone);
        var now = _time.GetUtcNow();
        var today = DateOnly.FromDateTime(DayLayout.Local(now, zone));
        // Die Suche beginnt am Tag des ersten Vorschlags der KI, sonst heute; nie in der Vergangenheit.
        var day = Mail.Proposals.Count > 0 ? DateOnly.FromDateTime(DayLayout.Local(Mail.Proposals.Min(p => p.Start), zone)) : today;
        FreeTime = new FreeTimeViewModel(_api, loaded, day < today ? today : day, zone, now, HoldAsync, () => { },
            prefill: new FreeTimePrefill(Mail.TreatmentId, BookLabel: HoldLabel(Translator)), translator: Translator);
    }

    private Task HoldAsync(FreeTimeBooking booking) => FreeTimeLocation is { } location
        ? ActAsync(() => _api.PostAsync<InboundMailDto>($"api/inbox/{Id}/hold",
                new HoldTimeRequest(location.Id, booking.Treatment.Id, booking.Slot.Start, booking.Slot.EmployeeId, booking.Slot.RoomId, booking.Slot.EquipmentId)),
            T(TextKeys.Keys.Inbox.Done.HoldPlaced), hasNextStep: true)
        : Task.CompletedTask;

    /// <summary>Die Zeit ist für den Gast vorgemerkt, bis die Rezeption bestätigt oder freigibt.</summary>
    public bool HasHold => Mail is { HeldStart: not null, AppointmentId: not null };

    public string? HoldText => Mail.HeldStart is { } start ? T(TextKeys.Keys.Inbox.Detail.Held, new { time = DayLayout.ShortDayTime(start, _zone) }) : null;

    /// <summary>Was zu tun ist: auf die Antwort des Gastes warten oder, wenn sie da ist, entscheiden.</summary>
    public string HoldDetail => Mail.PreviousMailId is not null
        ? T(TextKeys.Keys.Inbox.Detail.HoldDetail)
        : T(TextKeys.Keys.Inbox.Detail.HoldDetail2);

    private bool CanDecideHold => HasHold && !Busy;

    [RelayCommand(CanExecute = nameof(CanDecideHold))]
    private Task ConfirmHoldAsync() => HoldActionAsync("confirm", T(TextKeys.Keys.Inbox.Done.HoldConfirmed), hasNextStep: true);

    [RelayCommand(CanExecute = nameof(CanDecideHold))]
    private Task ReleaseHoldAsync() => HoldActionAsync("release", T(TextKeys.Keys.Inbox.Done.HoldReleased));

    /// <summary>Bestätigen oder freigeben gilt dem Termin; danach steht die Anfrage neu geladen da.</summary>
    private Task HoldActionAsync(string action, string success, bool hasNextStep = false) => ActAsync(async () =>
    {
        var result = await _api.PostAsync<AppointmentDto>($"api/appointments/{Mail.AppointmentId}/hold/{action}", null).ConfigureAwait(true);
        return result.Value is null
            ? new ApiResult<InboundMailDto>(default, result.Error, result.Status)
            : await _api.GetAsync<InboundMailDto>($"api/inbox/{Id}").ConfigureAwait(true);
    }, success, hasNextStep: hasNextStep);

    private bool CanSave => CanEditDraft && DraftChanged && !Busy;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private Task SaveDraftAsync() =>
        HasReplyText() ? ActAsync(PutDraftAsync, T(TextKeys.Keys.Inbox.Done.DraftSaved), saveDraft: false) : Task.CompletedTask;

    /// <summary>Ein leerer Antworttext wird nicht gespeichert und nicht gesendet; der Fehler steht am Feld.</summary>
    private bool HasReplyText()
    {
        if (ReplyBody.Trim().Length > 0)
        {
            return true;
        }

        ReplyBodyError = T(TextKeys.Keys.Inbox.Detail.ReplyBodyError);
        FocusRequested?.Invoke(ReplyBodyField);
        return false;
    }

    private Task<bool>? _saving;

    /// <summary>
    /// Speichert einen geänderten Entwurf, ohne nachzufragen: vor dem Wechseln, dem Schließen und jeder Aktion. False, wenn das scheitert;
    /// dann steht die Meldung da und der Text bleibt.
    /// </summary>
    public Task<bool> SaveChangedDraftAsync() => _saving is { IsCompleted: false } running ? running : _saving = SaveWhileChangedAsync();

    private async Task<bool> SaveWhileChangedAsync()
    {
        while (IsDraft && DraftChanged)
        {
            if (!HasReplyText())
            {
                return false;
            }

            var (subject, body) = (ReplySubject, ReplyBody);
            var saved = await PutDraftAsync().ConfigureAwait(true);
            if (saved.Value is not { } mail)
            {
                ShowFailure(saved);
                return false;
            }

            // Was während des Speicherns dazukam, bleibt stehen und wird gleich nachgespeichert.
            Show(mail, keepDraft: ReplySubject != subject || ReplyBody != body);
        }

        return true;
    }

    private Task<ApiResult<InboundMailDto>> PutDraftAsync() =>
        _api.PutAsync<InboundMailDto>($"api/inbox/{Id}/reply", new ReplyDraftInput(IsShortMessage && ReplySubject.Trim().Length == 0 ? Mail.Subject : ReplySubject, ReplyBody));

    private bool CanSend => CanEditDraft && !Busy;

    [RelayCommand(CanExecute = nameof(CanSend))]
    private Task SendAsync() => HasReplyText()
        ? ActAsync(() => _api.PostAsync<InboundMailDto>($"api/inbox/{Id}/send", null), T(TextKeys.Keys.Inbox.Done.ReplySending))
        : Task.CompletedTask;

    [RelayCommand(CanExecute = nameof(CanAct))]
    private Task DiscardReplyAsync() => ActAsync(
        () => _api.PostAsync<InboundMailDto>($"api/inbox/{Id}/reply/discard", null), T(TextKeys.Keys.Inbox.Done.ReplyDiscarded), saveDraft: false);

    private bool CanReviseNow => CanRevise && !Busy && !IsRevising;

    /// <summary>Knöpfe unter dem Entwurf. <see cref="ActAsync"/> speichert vorher, damit die KI den aktuellen Text überarbeitet.</summary>
    [RelayCommand(CanExecute = nameof(CanReviseNow))]
    private Task ReviseAsync(ReplyRevisionKind kind) => RunRevisionAsync(new ReplyRevisionInput(kind));

    [RelayCommand(CanExecute = nameof(CanReviseNow))]
    private async Task ReviseCustomAsync()
    {
        if (ReviseInstruction.Trim().Length == 0)
        {
            ReviseInstructionError = T(TextKeys.Keys.Inbox.Detail.ReviseInstructionError);
            FocusRequested?.Invoke(ReviseInstructionField);
            return;
        }

        await RunRevisionAsync(new ReplyRevisionInput(ReplyRevisionKind.Custom, ReviseInstruction.Trim())).ConfigureAwait(true);
        if (!NoticeIsError && ReplyBodyError is null)
        {
            ReviseInstruction = "";
        }
    }

    private Task RunRevisionAsync(ReplyRevisionInput input) =>
        ActAsync(() => _api.PostAsync<InboundMailDto>($"api/inbox/{Id}/reply/revise", input), T(TextKeys.Keys.Inbox.Done.Revising));

    private bool CanUndoRevision => Mail.CanUndoReply && !Busy;

    /// <summary>Strg+Z außerhalb des Textfelds: Fassung vor der letzten KI-Überarbeitung.</summary>
    [RelayCommand(CanExecute = nameof(CanUndoRevision))]
    public Task UndoRevisionAsync() =>
        ActAsync(() => _api.PostAsync<InboundMailDto>($"api/inbox/{Id}/reply/undo", null), T(TextKeys.Keys.Inbox.Done.RevisionUndone), saveDraft: false);

    private bool CanAct => !Busy;

    [RelayCommand(CanExecute = nameof(CanAct))]
    private Task RestoreAsync() => ActAsync(() => _api.PostAsync<InboundMailDto>($"api/inbox/{Id}/restore", null), T(TextKeys.Keys.Inbox.Done.Retrying));

    [RelayCommand(CanExecute = nameof(CanAct))]
    private Task RetryAsync() => ActAsync(() => _api.PostAsync<InboundMailDto>($"api/inbox/{Id}/retry", null), T(TextKeys.Keys.Inbox.Done.Retrying));

    [RelayCommand(CanExecute = nameof(CanAct))]
    private Task AsRequestAsync() => ActAsync(() => _api.PostAsync<InboundMailDto>($"api/inbox/{Id}/as-request", null), T(TextKeys.Keys.Inbox.Done.Retrying));

    /// <summary>Absage mit gefundenem Termin: die Rezeption storniert ihn mit einem Klick.</summary>
    public bool CanCancelAppointment => Mail.CanCancelAppointment;

    /// <summary>
    /// Die bevorstehenden Termine des Gastes: Meint er einen anderen als den gefundenen, wählt die Rezeption ihn hier.
    /// Leer, solange nichts zu stornieren oder zu verschieben ist.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCancelChoice))]
    public partial IReadOnlyList<CancelOption> CancelOptions { get; private set; } = [];

    [ObservableProperty]
    public partial CancelOption? SelectedCancelOption { get; set; }

    /// <summary>Die Auswahl erscheint nur, wenn es mehr als den gefundenen Termin gibt.</summary>
    public bool HasCancelChoice => CancelOptions.Count > 1;

    private Guid? _cancelOptionsFor;

    /// <summary>Das laufende Laden der Termine: Die Rückfrage wartet darauf, sonst fehlte bei einem schnellen Klick der Hinweis auf die Anzahlung.</summary>
    private Task _cancelOptionsLoad = Task.CompletedTask;

    private async Task LoadCancelOptionsAsync()
    {
        if (!Mail.CanCancelAppointment && !Mail.CanMoveAppointment)
        {
            _cancelOptionsFor = null;
            CancelOptions = [];
            SelectedCancelOption = null;
            return;
        }

        if (_cancelOptionsFor == Mail.AppointmentId)
        {
            // Für diesen Termin geladen oder noch unterwegs: Wer wartet, wartet auf dieses Laden.
            await _cancelOptionsLoad.ConfigureAwait(true);
            return;
        }

        var forAppointment = Mail.AppointmentId;
        _cancelOptionsFor = forAppointment;
        var result = await _api.GetAsync<List<InboxAppointmentOption>>($"api/inbox/{Id}/cancellable-appointments").ConfigureAwait(true);
        if (_cancelOptionsFor != forAppointment)
        {
            return;
        }

        var options = (result.Value ?? []).Select((o, i) => new CancelOption(o, Translator, IsNext: i == 0)).ToList();
        CancelOptions = options;
        SelectedCancelOption = options.FirstOrDefault(o => o.Option.Found) ?? options.FirstOrDefault();
    }

    /// <summary>„Termin stornieren“ fragt nach (Rückfragedialog, Design-Brief 5.27).</summary>
    [RelayCommand(CanExecute = nameof(CanAct))]
    private async Task AskCancelAppointmentAsync()
    {
        await _cancelOptionsLoad.ConfigureAwait(true);
        var text = SelectedCancelOption is { } chosen && HasCancelChoice
            ? T(TextKeys.Keys.Inbox.Cancel.ChosenMessage, new { appointment = chosen.Text })
            : T(TextKeys.Keys.Inbox.Cancel.FoundMessage);
        var notice = SelectedCancelOption switch
        {
            null => T(TextKeys.Keys.Inbox.Cancel.DepositUnknown),
            { Option.PaidDeposit: { } paid } => T(TextKeys.Keys.Inbox.Cancel.DepositKept, new { amount = Money.Format(paid.Amount, paid.Currency) }),
            _ => null,
        };
        // Zurückgebbares liefert der Server nur an Personen, die retournieren dürfen; beim Klick neu gefragt, denn die Liste stammt vom Öffnen der Nachricht.
        var paidDeposit = SelectedCancelOption?.Option.PaidDeposit;
        var offer = paidDeposit?.Returnable is { Count: > 0 } returnable ? await StillReturnableAsync(returnable[0]).ConfigureAwait(true) : null;
        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Inbox.Detail.Text), text, T(TextKeys.Keys.Inbox.Detail.CancelConfirm),
            Notice: offer is null ? notice : T(TextKeys.Keys.Appointment.DepositReturn.Notice, new { amount = Money.Format(paidDeposit!.Amount, paidDeposit.Currency) }),
            OptionText: offer is null ? null : T(TextKeys.Keys.Appointment.DepositReturn.Option, new { amount = Money.Format(offer.Amount, paidDeposit!.Currency) })))
            .ConfigureAwait(true);
        if (!answer.IsConfirmed)
        {
            return;
        }

        if (offer is null || !answer.Option)
        {
            await CancelAppointmentAsync().ConfigureAwait(true);
            return;
        }

        // Erst absagen, dann zurückgeben; scheitert die Absage, fließt kein Geld.
        var returns = new DepositReturnAfterCancel(_api, Translator, paidDeposit!.Currency);
        DepositReturnReport? report = null;
        var status = await CancelChosenAsync(async () => report = await returns
            .RunAsync([offer], new HashSet<Guid> { offer.AppointmentId }, paidDeposit.Amount - offer.Amount).ConfigureAwait(true)).ConfigureAwait(true);
        report ??= status is { } failed && DepositReturnAfterCancel.IsUnknown(failed) ? returns.CancelUnclear([offer]) : null;
        if (report is not null)
        {
            var cancelText = Notice;
            Notice = null;
            NoticeIsError = NoticeIsError || report.Failed;
            Notice = $"{cancelText}\n{report.Text}";
        }
    }

    private async Task<ReturnableDeposit?> StillReturnableAsync(ReturnableDeposit offer) =>
        (await _api.GetAsync<DepositReturnInfo>($"api/appointments/{offer.AppointmentId}/deposit-return").ConfigureAwait(true)).Value
            is { CanReturn: true, InTime: true, Mixed: false } now && now.ReceiptId == offer.ReceiptId ? offer : null;

    [RelayCommand(CanExecute = nameof(CanAct))]
    private async Task CancelAppointmentAsync() => await CancelChosenAsync().ConfigureAwait(true);

    /// <param name="afterCancel">Läuft nur nach gelungenem Storno, solange die Maske noch beschäftigt ist.</param>
    /// <returns>Die Antwort des Servers auf das Storno; <c>null</c>, wenn es nicht gesendet wurde.</returns>
    private async Task<System.Net.HttpStatusCode?> CancelChosenAsync(Func<Task>? afterCancel = null)
    {
        System.Net.HttpStatusCode? status = null;
        await ActAsync(
            async () =>
            {
                var result = await _api.PostAsync<InboundMailDto>(ForChosenAppointment("cancel-appointment"), null).ConfigureAwait(true);
                status = result.Status;
                if (result.Value is not null && afterCancel is not null)
                {
                    await afterCancel().ConfigureAwait(true);
                }

                return result;
            },
            T(TextKeys.Keys.Inbox.Done.AppointmentCancelled), hasNextStep: true).ConfigureAwait(true);
        return status;
    }

    /// <summary>Die Route zum gefundenen Termin; hat die Rezeption einen anderen gewählt, mit seiner Id.</summary>
    private string ForChosenAppointment(string action) => SelectedCancelOption is { Option.Found: false } other
        ? $"api/inbox/{Id}/{action}?appointmentId={other.Option.Id}"
        : $"api/inbox/{Id}/{action}";

    // ---------- Verschiebungswunsch: die Rezeption wählt eine der vorgeschlagenen Zeiten ----------

    /// <summary>Verschiebungswunsch mit gefundenem Termin und freien Zeiten; verschoben wird erst mit dem Klick.</summary>
    public bool CanMoveAppointment => Mail.CanMoveAppointment;

    /// <summary>Die freien Zeiten der Terminannahme, je ein Knopf „Auf Di. 24.11. 10:00 verschieben“.</summary>
    public IReadOnlyList<MoveOption> MoveOptions => Mail.CanMoveAppointment
        ? [.. Mail.Proposals.Select(p => new MoveOption(p, T(TextKeys.Keys.Inbox.Move.Option, new { time = DayLayout.ShortDayTime(p.Start, _zone) })))]
        : [];

    /// <summary>„Auf … verschieben“ fragt nach (Rückfragedialog, Design-Brief 5.27); erst „Verschieben“ ändert den Termin.</summary>
    [RelayCommand(CanExecute = nameof(CanAct))]
    private async Task AskMoveAppointmentAsync(MoveOption? option)
    {
        if (option is null)
        {
            return;
        }

        var when = DayLayout.ShortDayTime(option.Slot.Start, _zone);
        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Inbox.Detail.Text2),
            SelectedCancelOption is { } chosen
                ? T(TextKeys.Keys.Inbox.Move.ChosenMessage, new { appointment = chosen.Text, when })
                : T(TextKeys.Keys.Inbox.Detail.Text3, new { when }),
            T(TextKeys.Keys.Inbox.Detail.Move), IsDestructive: false)).ConfigureAwait(true);
        if (answer.IsConfirmed)
        {
            await ActAsync(() => _api.PostAsync<InboundMailDto>(ForChosenAppointment("move-appointment"), new AcceptProposalRequest(option.Slot.Start, null, null, null)),
                T(TextKeys.Keys.Inbox.Detail.Moved, new { when }), hasNextStep: true).ConfigureAwait(true);
        }
    }

    // ---------- Portal-Buchung nur als Vorschlag: ein Klick auf eine freie Zeit trägt den Termin ein ----------

    public bool HasAcceptOptions => AcceptOptions.Count > 0;

    /// <summary>Höchstens drei freie Zeiten, je ein Knopf „Fr. 1.1. 12:00 eintragen“; die gewünschte Zeit steht zuerst, wenn sie frei ist.</summary>
    public IReadOnlyList<MoveOption> AcceptOptions => Mail is
    {
        Channel: BookingChannel.Treatwell or BookingChannel.Platform, Kind: InboundMailKind.TreatwellBooking,
        Status: InboundMailStatus.NeedsReview, AppointmentId: null,
    }
        ? [.. Mail.Proposals.Take(3).Select(p => new MoveOption(p, T(TextKeys.Keys.Inbox.Accept.Option, new { time = DayLayout.ShortDayTime(p.Start, _zone) })))]
        : [];

    [RelayCommand(CanExecute = nameof(CanAct))]
    private Task AcceptProposalAsync(MoveOption? option) => option is { Slot: var slot }
        ? ActAsync(() => _api.PostAsync<InboundMailDto>($"api/inbox/{Id}/accept", new AcceptProposalRequest(slot.Start, slot.EmployeeId, slot.RoomId, slot.EquipmentId)),
            T(TextKeys.Keys.Inbox.Done.Accepted, new { when = DayLayout.ShortDayTime(slot.Start, _zone) }))
        : Task.CompletedTask;

    public bool CanReopen => !IsContentErased && Mail.Status == InboundMailStatus.Ignored;

    [RelayCommand(CanExecute = nameof(CanAct))]
    private Task ReopenAsync() => ActAsync(() => _api.PostAsync<InboundMailDto>($"api/inbox/{Id}/reopen", null), T(TextKeys.Keys.Inbox.Done.Reopened));

    [RelayCommand(CanExecute = nameof(CanAct))]
    private Task DismissAsync() => ActAsync(
        () => _api.PostAsync<InboundMailDto>($"api/inbox/{Id}/dismiss", null), T(TextKeys.Keys.Inbox.Done.Dismissed), saveDraft: false);

    [RelayCommand]
    private async Task CloseAsync()
    {
        if (await SaveChangedDraftAsync().ConfigureAwait(true))
        {
            _close();
        }
    }

    /// <param name="saveDraft">Die Antwort der Aktion ersetzt den Entwurf im Feld; deshalb wird er vorher gespeichert.</param>
    /// <param name="hasNextStep">Der Text nennt, wie es mit der Antwort an den Gast weitergeht: er bleibt als Hinweis stehen, statt als Toast zu verschwinden.</param>
    private async Task ActAsync(Func<Task<ApiResult<InboundMailDto>>> action, string success, bool saveDraft = true, bool hasNextStep = false)
    {
        Busy = true;
        Notice = null;
        NoticeIsError = false;
        if (saveDraft && !await SaveChangedDraftAsync().ConfigureAwait(true))
        {
            Busy = false;
            return;
        }

        var result = await action().ConfigureAwait(true);
        Busy = false;
        if (result.Value is null)
        {
            ShowFailure(result);
            return;
        }

        Show(result.Value);
        if (hasNextStep)
        {
            Notice = success;
        }
        else
        {
            ShowToast?.Invoke(success);
        }

        await _changed().ConfigureAwait(true);
        await FollowAsync().ConfigureAwait(true);
    }

    /// <summary>Posteingang-Aktionen brauchen den Server (anders als Buchungen im Kalender wird hier nichts vorgemerkt).</summary>
    private void ShowFailure(ApiResult<InboundMailDto> result)
    {
        // Zuerst leeren und den Schweregrad setzen: auch derselbe Fehler noch einmal wird angesagt, und zwar sofort.
        Notice = null;
        NoticeIsError = true;
        Notice = result.Status == 0
            ? T(TextKeys.Keys.Inbox.Detail.Notice2)
            : result.Error ?? T(TextKeys.Keys.Inbox.Detail.Notice3);
    }

    /// <summary>Solange die Queue arbeitet, kurz nachfragen (höchstens 30-mal), falls keine Live-Meldung kommt.</summary>
    private async Task FollowAsync()
    {
        var polled = false;
        for (var i = 0; i < 30 && IsWorking; i++)
        {
            await Task.Delay(_poll).ConfigureAwait(true);
            await ReloadAsync().ConfigureAwait(true);
            polled = true;
        }

        if (polled)
        {
            await _changed().ConfigureAwait(true);
        }
    }
}
