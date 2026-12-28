using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Eine Zeile der Werte-Tabelle im Seitenpanel: Feld, vorher, nachher; leer steht als „–“.</summary>
public sealed record ActivityValueRow(string Label, string Old, string New)
{
    public static ActivityValueRow From(ActivityValue value) => new(value.Label, Shown(value.Old), Shown(value.New));

    private static string Shown(string? text) => string.IsNullOrWhiteSpace(text) ? "–" : text;
}

/// <summary>
/// Seitenpanel der Seite „Verlauf“ (Design-Brief 5.12, Vorbild Warteliste): der gewählte Eintrag mit Satz, Gast, Person, Kanal, Werten und den Sprüngen zu Termin, Kundenkarte und Beleg.
/// Was gilt, steht im Eintrag vom Server; das Panel lädt nur die Telefonnummer des Gastes und bei einer kurzfristigen Absage die Stornofrist nach.
/// </summary>
public sealed partial class ActivityViewModel
{
    private const string ReasonLabel = "Grund";

    private static readonly string[] PanelProperties =
    [
        nameof(HasPanel), nameof(PanelTitle), nameof(PanelSubtitle), nameof(PanelText), nameof(PanelGuest), nameof(HasPanelGuest), nameof(PanelActor), nameof(HasPanelActor),
        nameof(PanelChannel), nameof(PanelReason), nameof(HasPanelReason), nameof(PanelValues), nameof(HasPanelValues), nameof(ShowRestore), nameof(ShowReceipt), nameof(ShowAppointment),
        nameof(ShowCustomer), nameof(IsRestorePrimary), nameof(IsReceiptPrimary), nameof(IsAppointmentPrimary), nameof(IsCustomerPrimary), nameof(AppointmentTip),
        nameof(HasPanelPhone), nameof(HasLateNotice), nameof(ShowTreatment), nameof(ShowRoster), nameof(ShowAccess), nameof(IsTreatmentPrimary), nameof(IsRosterPrimary),
        nameof(IsAccessPrimary), nameof(ShowRequest), nameof(IsRequestPrimary), nameof(ReceiptButtonText), nameof(ShowOriginalReceipt), nameof(ShowAppointmentEntries),
        nameof(PanelAppointment), nameof(HasPanelAppointment),
    ];

    private int _panelVersion;

    /// <summary>„Kundenkarte öffnen“: die Shell wechselt zur Seite Kunden und wählt den Gast.</summary>
    public Func<Guid, Task>? CustomerRequested { get; set; }

    /// <summary>„Termin öffnen“: die Shell wechselt in den Kalender auf den Tag (Beginn des Termins) und wählt den Termin.</summary>
    public Action<Guid, DateTimeOffset?>? AppointmentRequested { get; set; }

    /// <summary>„Termin öffnen“ bei einem Storno: die Shell wechselt in den Kalender auf den Tag und öffnet das Panel des stornierten Termins (der Kalender zeigt ihn nicht als Karte).</summary>
    public Action<Guid, DateTimeOffset>? CancelledAppointmentRequested { get; set; }

    /// <summary>„Behandlung öffnen“: die Verwaltung zeigt die Behandlung in den Stammdaten.</summary>
    public Action<Guid>? TreatmentRequested { get; set; }

    /// <summary>„Dienstplan öffnen“: die Verwaltung zeigt den Wochenplan der Woche des Tages, mit der Person.</summary>
    public Action<DateOnly, Guid?>? RosterRequested { get; set; }

    /// <summary>„Zugang öffnen“: die Verwaltung zeigt den Zugang der Person.</summary>
    public Action<Guid?>? AccessRequested { get; set; }

    /// <summary>„Beleg anzeigen“: die Shell öffnet die Kassa auf dem Reiter Belege, am Tag des Belegs (Ausstellung), mit dem Beleg gewählt.</summary>
    public Func<Guid, DateTimeOffset, Task>? ReceiptRequested { get; set; }

    /// <summary>„Anfrage öffnen“: die Shell wechselt zu den Anfragen und wählt die Anfrage.</summary>
    public Func<Guid, Task>? RequestRequested { get; set; }

    /// <summary>Wird ausgelöst, wenn die Person das Panel schließt (Esc, Schließen-Knopf); die Ansicht gibt den Fokus an die Liste zurück.</summary>
    public event Action? PanelClosed;

    /// <summary>Der Eintrag im Panel; <c>null</c> heißt: das Panel ist zu.</summary>
    [ObservableProperty]
    public partial ActivityEntry? PanelEntry { get; private set; }

    [ObservableProperty]
    public partial string? PanelPhone { get; private set; }

    [ObservableProperty]
    public partial string? LateNotice { get; private set; }

    /// <summary>Fehler im Panel (Sprung ohne Antwort, Rücknahme abgelehnt); steht als InfoBar „Fehler“ oben im Inhalt.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPanelError))]
    public partial string? PanelError { get; private set; }

    public bool HasPanelError => PanelError is not null;

    public bool HasPanel => PanelEntry is not null;

    /// <summary>Die Art als Wort wie in der Zeile; der Beleg einer Ausfallgebühr heißt „Ausfallgebühr“.</summary>
    public string PanelTitle => PanelEntry is { } entry ? ActivityRow.TitleOf(entry, Translator) : "";

    /// <summary>„Mo. 9.11., 10:30“ in der Ortszeit des Standorts.</summary>
    public string PanelSubtitle
    {
        get
        {
            if (PanelEntry is not { } entry)
            {
                return "";
            }

            var local = DayLayout.Local(entry.At, Zone());
            return $"{DayLayout.ShortDay(DateOnly.FromDateTime(local))}, {local.ToString("HH:mm", CultureInfo.InvariantCulture)}";
        }
    }

    public string PanelText => PanelEntry is { } entry ? ActivityRow.WithSubject(entry) : "";

    public string? PanelGuest => string.IsNullOrWhiteSpace(PanelEntry?.CustomerName) ? null : PanelEntry.CustomerName;

    public bool HasPanelGuest => PanelGuest is not null;

    /// <summary>Behandlung und Terminzeit, „Rückenmassage, Mo 19.10., 14:00“, wenn der Eintrag sie liefert (Termine und Zahlungen mit Termin); bei einem Storno der stornierte Termin. Ein Beleg mit mehreren Terminen nennt jeden in einer eigenen Zeile (T-410).</summary>
    public string? PanelAppointment
    {
        get
        {
            if (PanelEntry is not { } entry || entry.Kind == ActivityKind.TreatmentChanged)
            {
                return null; // Bei einer geänderten Behandlung steht ihr Name schon im Satz.
            }

            var text = entry.Treatments is { Count: > 1 } treatments
                ? string.Join('\n', treatments.Select(t => AppointmentText(t.Name, t.Start, t.EmployeeName)))
                : AppointmentText(entry.TreatmentName, entry.AppointmentStart, null);
            return text.Length > 0 ? text : null;
        }
    }

    private string AppointmentText(string? treatment, DateTimeOffset? start, string? employee) => string.Join(", ",
        new[] { treatment, start is { } begin ? ActivityRow.StartText(DayLayout.Local(begin, Zone()), Translator) : null, employee }.Where(p => !string.IsNullOrWhiteSpace(p)));

    public bool HasPanelAppointment => PanelAppointment is not null;

    public bool HasPanelPhone => !string.IsNullOrWhiteSpace(PanelPhone);

    public string? PanelActor => string.IsNullOrWhiteSpace(PanelEntry?.Actor) ? null : PanelEntry.Actor;

    /// <summary>Die Person steht nur dann in einer eigenen Zeile, wenn der Satz sie nicht schon nennt.</summary>
    public bool HasPanelActor => PanelActor is { } actor && !ActivityRow.Mentions(PanelText, PanelEntry?.ActorInText ?? actor);

    public string PanelChannel => PanelEntry?.Channel switch
    {
        ActivityChannel.Online => T(TextKeys.Keys.Activity.Channel.Online),
        ActivityChannel.Assistant => T(TextKeys.Keys.Activity.PanelChannel.Assistant),
        ActivityChannel.Background => T(TextKeys.Keys.Activity.PanelChannel.Background),
        _ => T(TextKeys.Keys.Activity.PanelChannel.Reception),
    };

    /// <summary>Der Grund einer Absage aus den Werten („Grund“); nur bei Stornos.</summary>
    public string? PanelReason => PanelEntry is { Kind: ActivityKind.Cancelled } entry && entry.Values.FirstOrDefault(v => v.Label == ReasonLabel) is { } reason
        ? reason.New ?? reason.Old
        : null;

    /// <summary>Der Grund steht nur dann in einer eigenen Zeile, wenn der Satz ihn nicht schon nennt („Storniert von Lena: Gast krank“).</summary>
    public bool HasPanelReason => !string.IsNullOrWhiteSpace(PanelReason) && !ActivityRow.Mentions(PanelText, PanelReason);

    public bool HasLateNotice => LateNotice is not null;

    /// <summary>Die Werte alt → neu; der Grund einer Absage steht schon darüber und kommt nicht doppelt.</summary>
    public IReadOnlyList<ActivityValueRow> PanelValues => PanelEntry is { } entry
        ? [.. entry.Values.Where(v => !(entry.Kind == ActivityKind.Cancelled && v.Label == ReasonLabel) && !(string.IsNullOrWhiteSpace(v.Old) && string.IsNullOrWhiteSpace(v.New)))
            .Select(ActivityValueRow.From)]
        : [];

    public bool HasPanelValues => PanelValues.Count > 0;

    // ---------- Knöpfe ----------

    public bool ShowRestore => PanelEntry is { Kind: ActivityKind.Cancelled, AppointmentId: not null };

    /// <summary>Kassenrecht für die Sprünge zu einem Beleg: dasselbe Recht, das die Zahlungen im Verlauf freigibt (Termine buchen).</summary>
    public bool CanOpenReceipt => _user.Rights.Contains(AccessRight.Book);

    public bool ShowReceipt => CanOpenReceipt && PanelEntry is { Kind: ActivityKind.Paid or ActivityKind.Deposit or ActivityKind.ReceiptVoided, ReceiptId: not null };

    /// <summary>„Stornobeleg öffnen“ beim stornierten Beleg (der Beleg der Zeile ist der Storno-Beleg), sonst „Beleg anzeigen“.</summary>
    public string ReceiptButtonText => PanelEntry?.Kind == ActivityKind.ReceiptVoided ? T(TextKeys.Keys.Activity.View.ReceiptButtonText) : T(TextKeys.Keys.Activity.View.ReceiptButtonText2);

    public bool ShowOriginalReceipt => CanOpenReceipt && PanelEntry is { Kind: ActivityKind.ReceiptVoided, OriginalReceiptId: not null };

    /// <summary>„Alles zu diesem Termin“: nur bei Einträgen mit Termin.</summary>
    public bool ShowAppointmentEntries => PanelEntry is { AppointmentId: not null };

    public bool ShowRequest => PanelEntry is { Kind: ActivityKind.Request, RequestId: not null } && RequestRequested is not null;

    public bool ShowAppointment => PanelEntry is { AppointmentId: not null };

    public bool ShowCustomer => PanelEntry is { CustomerId: not null };

    public bool ShowTreatment => PanelEntry is { Kind: ActivityKind.TreatmentChanged, TreatmentId: not null };

    public bool ShowRoster => PanelEntry is { Kind: ActivityKind.RosterChanged };

    public bool ShowAccess => PanelEntry is { Kind: ActivityKind.AccessChanged };

    /// <summary>Genau ein Knopf ist primär (5.12 Punkt 6): Zurücknehmen, sonst Beleg, Anfrage, Termin, Kundenkarte, Behandlung, Dienstplan, Zugang.</summary>
    public bool IsRestorePrimary => ShowRestore;

    public bool IsReceiptPrimary => !ShowRestore && ShowReceipt;

    public bool IsRequestPrimary => !ShowRestore && !ShowReceipt && ShowRequest;

    public bool IsAppointmentPrimary => !ShowRestore && !ShowReceipt && !ShowRequest && ShowAppointment;

    public bool IsCustomerPrimary => !ShowRestore && !ShowReceipt && !ShowRequest && !ShowAppointment && ShowCustomer;

    public bool IsTreatmentPrimary => !ShowRestore && !ShowReceipt && !ShowAppointment && !ShowCustomer && ShowTreatment;

    public bool IsRosterPrimary => !ShowRestore && !ShowReceipt && !ShowAppointment && !ShowCustomer && ShowRoster;

    public bool IsAccessPrimary => !ShowRestore && !ShowReceipt && !ShowAppointment && !ShowCustomer && ShowAccess;

    public string AppointmentTip => PanelEntry?.Kind == ActivityKind.Cancelled
        ? T(TextKeys.Keys.Activity.View.AppointmentTip)
        : T(TextKeys.Keys.Activity.View.AppointmentTip2);

    public bool CanRestore => _user.Rights.Contains(AccessRight.Book);

    public bool CanOpenTreatment => _user.Rights.Contains(AccessRight.ManageCatalog);

    public bool CanOpenTeam => _user.Rights.Contains(AccessRight.ManageStaff);

    /// <summary>Warum „Behandlung öffnen“ gesperrt ist; leer, solange es geht.</summary>
    public string TreatmentHint => CanOpenTreatment ? "" : T(TextKeys.Keys.Activity.View.TreatmentHint);

    /// <summary>Warum „Dienstplan öffnen“ und „Zugang öffnen“ gesperrt sind; leer, solange es geht.</summary>
    public string TeamHint => CanOpenTeam ? "" : T(TextKeys.Keys.Activity.View.TeamHint);

    /// <summary>Warum „Stornierung zurücknehmen“ gesperrt ist; leer, solange es geht.</summary>
    public string RestoreHint => CanRestore ? "" : T(TextKeys.Keys.Activity.View.RestoreHint);

    // ---------- Öffnen und Schließen ----------

    /// <summary>Zeigt den Eintrag im Panel und lädt Telefonnummer und Stornofrist nach.</summary>
    private void ShowPanel(ActivityEntry entry)
    {
        var version = ++_panelVersion;
        PanelEntry = entry;
        PanelPhone = null;
        PanelError = null;
        LateNotice = entry.Kind == ActivityKind.Cancelled && entry.LateCancellation == true ? T(TextKeys.Keys.Activity.View.LateNotice) : null;
        NotifyPanel();
        _ = LoadPanelDetailsAsync(entry, version);
    }

    /// <summary>Schließt das Panel, ohne dass die Person es verlangt hat (neue Liste); der Fokus bleibt, wo er ist.</summary>
    private void DropPanel()
    {
        _panelVersion++;
        if (PanelEntry is not null)
        {
            PanelEntry = null;
            NotifyPanel();
        }
    }

    /// <summary>Esc oder Schließen-Kreuz: das Panel zu, der Fokus zurück auf die Liste.</summary>
    [RelayCommand]
    public void ClosePanel()
    {
        if (PanelEntry is null)
        {
            return;
        }

        DropPanel();
        PanelClosed?.Invoke();
    }

    private async Task LoadPanelDetailsAsync(ActivityEntry entry, int version)
    {
        if (entry.CustomerId is { } customerId)
        {
            var customer = await _api.GetAsync<CustomerDto>($"api/customers/{customerId}").ConfigureAwait(true);
            if (version == _panelVersion && customer.Value is { } guest)
            {
                PanelPhone = string.IsNullOrWhiteSpace(guest.Phone) ? null : guest.Phone.Trim();
            }
        }

        if (entry.Kind == ActivityKind.Cancelled && entry.LateCancellation == true && LocationSource?.Invoke() is { } location)
        {
            var rules = await _api.GetAsync<LocationOnlineRules>($"api/locations/{location.Id}/online-rules").ConfigureAwait(true);
            if (version == _panelVersion && rules.Value is { } value)
            {
                LateNotice = LateNoticeText(value, Translator);
            }
        }
    }

    /// <summary>„Kurzfristig abgesagt: innerhalb der Stornofrist von 24 Stunden. Laut Regel fallen 50 % Ausfallgebühr an.“</summary>
    internal static string LateNoticeText(LocationOnlineRules rules, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        var text = texts.Translate(TextKeys.Keys.Activity.LateNotice.Deadline, new { count = rules.CancellationDeadlineHours });
        return rules.NoShowFeePercent > 0 ? $"{text} {texts.Translate(TextKeys.Keys.Activity.LateNotice.Fee, new { percent = rules.NoShowFeePercent })}" : text;
    }

    private void NotifyPanel()
    {
        foreach (var name in PanelProperties)
        {
            OnPropertyChanged(name);
        }
    }

    partial void OnPanelPhoneChanged(string? value) => OnPropertyChanged(nameof(HasPanelPhone));

    partial void OnLateNoticeChanged(string? value) => OnPropertyChanged(nameof(HasLateNotice));

    // ---------- Sprünge ----------

    /// <summary>„Termin öffnen“: der Kalender zeigt den Tag und wählt den Termin; ein stornierter Termin öffnet mit seinem Panel (dort steht „Stornierung zurücknehmen“).</summary>
    [RelayCommand]
    private async Task OpenAppointmentAsync()
    {
        if (PanelEntry is not { AppointmentId: { } id } entry)
        {
            return;
        }

        PanelError = null;
        var appointment = await _api.GetAsync<AppointmentDto>($"api/appointments/{id}").ConfigureAwait(true);
        if (appointment.Value is not { } found)
        {
            PanelError = appointment.Error ?? T(TextKeys.Keys.Activity.View.PanelError);
            return;
        }

        if (entry.Kind == ActivityKind.Cancelled)
        {
            CancelledAppointmentRequested?.Invoke(id, found.Start);
            return;
        }

        AppointmentRequested?.Invoke(id, found.Start);
    }

    [RelayCommand]
    private async Task OpenCustomerAsync()
    {
        if (PanelEntry?.CustomerId is { } id && CustomerRequested is { } open)
        {
            await open(id).ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private void OpenTreatment()
    {
        if (PanelEntry?.TreatmentId is { } id && CanOpenTreatment)
        {
            TreatmentRequested?.Invoke(id);
        }
    }

    [RelayCommand]
    private void OpenRoster()
    {
        if (PanelEntry is { } entry && CanOpenTeam)
        {
            RosterRequested?.Invoke(DateOnly.FromDateTime(DayLayout.Local(entry.At, Zone())), entry.EmployeeId);
        }
    }

    [RelayCommand]
    private void OpenAccess()
    {
        if (PanelEntry is { } entry && CanOpenTeam)
        {
            AccessRequested?.Invoke(entry.EmployeeId);
        }
    }

    [RelayCommand]
    private async Task OpenRequestAsync()
    {
        if (PanelEntry is { RequestId: { } id } && RequestRequested is { } open)
        {
            await open(id).ConfigureAwait(true);
        }
    }

    /// <summary>„Alles zu diesem Termin“: der Verlauf filtert auf den Termin der Zeile, 30 Tage, alle anderen Filter aus.</summary>
    [RelayCommand]
    private async Task ShowAppointmentEntriesAsync()
    {
        if (PanelEntry is not { AppointmentId: { } id } entry)
        {
            return;
        }

        var start = entry.AppointmentStart is { } begin ? ActivityRow.StartText(DayLayout.Local(begin, Zone()), Translator) : null;
        var label = string.Join(" · ", new[] { start, entry.CustomerName }.Where(p => !string.IsNullOrWhiteSpace(p)));
        ClearFilters(resetPeriod: false);
        _suspended = true;
        var word = T(TextKeys.Keys.Activity.AppointmentFilter.Word);
        AppointmentFilter = new ActivityAppointmentFilter(id, label.Length > 0 ? T(TextKeys.Keys.Activity.AppointmentFilter.Label, new { label }) : word, label.Length > 0 ? label : word);
        Period = ActivityPeriod.Month;
        _suspended = false;
        RaiseFilterState();
        await ReloadAsync().ConfigureAwait(true);
    }

    /// <summary>Der Filter „Termin“ im Chip: entfernen und neu laden.</summary>
    [RelayCommand]
    private void ClearAppointmentFilter()
    {
        // Ohne Termintag steht wieder ein Zeitraum da; das Neuladen löst die letzte Änderung aus.
        if (AppointmentDay is not null && Period == ActivityPeriod.None)
        {
            _suspended = true;
            Period = ActivityPeriod.Today;
            _suspended = false;
        }

        AppointmentFilter = null;
        AppointmentDay = null;
    }

    /// <summary>„+ n weitere“ Behandlungen an einer Zahlung: der Server liefert nur die Zahl, die Zeile öffnet das Panel.</summary>
    private void ShowRowDetails(ActivityRow row)
    {
        Selected = row;
        OpenSelected();
    }

    private async Task OpenOriginalReceiptAsync(ActivityEntry entry)
    {
        if (entry is { OriginalReceiptId: { } id } && CanOpenReceipt && ReceiptRequested is { } open)
        {
            SwitchToLocationOf(entry);
            await open(id, entry.OriginalReceiptIssuedAt ?? entry.At).ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private async Task ShowOriginalReceiptAsync()
    {
        if (PanelEntry is { } entry && ShowOriginalReceipt)
        {
            await OpenOriginalReceiptAsync(entry).ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private async Task ShowReceiptAsync()
    {
        if (PanelEntry is { ReceiptId: { } id } entry && CanOpenReceipt && ReceiptRequested is { } open)
        {
            SwitchToLocationOf(entry);
            await open(id, entry.At).ConfigureAwait(true);
        }
    }

    /// <summary>Gehört der Beleg zu einem anderen Standort als dem des Kalenders (bei „Alle Standorte“ oder einem anderen gewählten), folgt der Kalender, denn die Kassa öffnet den Standort des Kalenders.</summary>
    private void SwitchToLocationOf(ActivityEntry entry)
    {
        if (LocationOf(entry) is { } target && target.Id != LocationSource?.Invoke()?.Id)
        {
            LocationSwitch?.Invoke(target.Id);
        }
    }
}
