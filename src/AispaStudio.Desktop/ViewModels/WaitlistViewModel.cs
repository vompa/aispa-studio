using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Was die Rezeption mit einem Wunsch der Warteliste tun kann; der Kalender führt es aus.</summary>
public sealed record WaitlistActions(
    Func<WaitlistRow, Task> ShowFree,
    Func<WaitlistRow, Task> Book,
    Func<Guid, Task>? OpenCustomer,
    Func<WaitlistRow, WaitlistCloseReason, Task> Close);

/// <summary>
/// Ein Wunsch auf der Warteliste: Name (öffnet die Kundenkarte), Behandlung, Zeitraum, Stand als Pille, Telefonnummer zum Nachfragen und,
/// sobald etwas frei ist, „Frei: Do. 23.10. 17:00“. Aktionen: Freie Zeiten zeigen, Buchen, Anfrage abschließen mit Grund (gebucht, abgesagt, nicht erreichbar).
/// </summary>
public sealed partial class WaitlistRow(WaitlistStaffEntry entry, WaitlistActions actions, ITranslator? translator = null) : LocalizedViewModel(translator, nameof(State), nameof(Period), nameof(FreeText))
{
    /// <summary>Gründe zum Schließen; die Wahl bestimmt, ob der Eintrag als gebucht oder als ausgetragen gilt.</summary>
    private IReadOnlyList<WaitlistReason>? _reasons;

    public IReadOnlyList<WaitlistReason> Reasons => CachedChoices(ref _reasons, WaitlistReason.For);

    /// <summary>Zwei Gründe wirken gleich, deshalb bleibt die Wahl an ihrer Stelle, nicht an ihrem Wert.</summary>
    protected override void RenewChoiceLists()
    {
        var reason = PositionOf(_reasons, Reason);
        _reasons = null;
        OnPropertyChanged(nameof(Reasons));
        Reason = Reasons[reason];
    }

    public WaitlistStaffEntry Entry { get; } = entry;

    public string Name => Entry.CustomerName;

    public string Treatment => Entry.TreatmentName;

    /// <summary>„Mi. 21.10. bis Fr. 30.10., vormittags“.</summary>
    public string Period => Entry.Until != Entry.From
        ? T(TextKeys.Keys.Waitlist.Row.PeriodRange, new { from = Day(Entry.From), until = Day(Entry.Until), dayPart = DayPartName(Entry.DayPart, Translator) })
        : T(TextKeys.Keys.Waitlist.Row.PeriodDay, new { date = Day(Entry.From), dayPart = DayPartName(Entry.DayPart, Translator) });

    /// <summary>Stand als Pille: „Wartet“ oder „2× freien Termin gemeldet“.</summary>
    public string State => Entry.OfferCount == 0 ? T(TextKeys.Keys.Waitlist.Row.Waiting) : T(TextKeys.Keys.Waitlist.Row.State, new { offerCount = Entry.OfferCount });

    public bool IsOffered => Entry.OfferCount > 0;

    public string? Phone => string.IsNullOrWhiteSpace(Entry.Phone) ? null : Entry.Phone.Trim();

    public bool HasPhone => Phone is not null;

    /// <summary>Die erste freie Zeit im Wunschzeitraum und zur Wunschtageszeit; leer, solange sie gesucht wird oder nichts frei ist.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFree), nameof(FreeText))]
    [NotifyCanExecuteChangedFor(nameof(BookCommand))]
    public partial AvailableSlot? FreeSlot { get; set; }

    /// <summary>„Frei: Do. 23.10. 17:00 bei Lena Huber“, gesetzt vom Kalender.</summary>
    public string? FreeLabel { get; set; }

    public bool HasFree => FreeSlot is not null;

    public string? FreeText => FreeSlot is null ? null : T(TextKeys.Keys.Waitlist.Row.Free, new { label = FreeLabel });

    /// <summary>Das Schließen fragt nach dem Grund; solange es offen ist, stehen Auswahl und „Abschließen“ im Eintrag.</summary>
    [ObservableProperty]
    public partial bool IsClosing { get; private set; }

    public WaitlistReason Reason
    {
        get;
        set => SetChoice(ref field, value);
    } = WaitlistReason.For(translator)[0];

    /// <summary>Der Name öffnet die Kundenkarte.</summary>
    public bool CanOpenCustomer => actions.OpenCustomer is not null;

    [RelayCommand]
    private Task OpenCustomerAsync() => actions.OpenCustomer?.Invoke(Entry.CustomerId) ?? Task.CompletedTask;

    /// <summary>Öffnet „Freie Zeit suchen“ mit Behandlung, Gast, Zeitraum und Tageszeit des Wunsches.</summary>
    [RelayCommand]
    private Task ShowFreeAsync() => actions.ShowFree(this);

    /// <summary>Bucht die freie Zeit gleich für diesen Gast (der Klick ist die Bestätigung); der Eintrag verlässt dann die Liste.</summary>
    [RelayCommand(CanExecute = nameof(HasFree))]
    private Task BookAsync() => actions.Book(this);

    [RelayCommand]
    private void AskClose() => IsClosing = true;

    [RelayCommand]
    private void CancelClose() => IsClosing = false;

    /// <summary>„Abschließen“ mit dem gewählten Grund.</summary>
    [RelayCommand]
    private async Task CloseAsync()
    {
        await actions.Close(this, Reason.Value).ConfigureAwait(true);
        IsClosing = false;
    }

    private static string Day(DateOnly date) => DayLayout.ShortDay(date);

    public static string DayPartName(DayPart part, ITranslator? translator = null) => (translator ?? Translations.German).Translate(part switch
    {
        DayPart.Morning => TextKeys.Keys.Waitlist.DayPart.Morning,
        DayPart.Afternoon => TextKeys.Keys.Waitlist.DayPart.Afternoon,
        DayPart.Evening => TextKeys.Keys.Waitlist.DayPart.Evening,
        _ => TextKeys.Keys.Waitlist.DayPart.AllDay,
    });
}

/// <summary>Ein Grund zum Schließen eines Wunsches, mit der Wirkung auf den Eintrag.</summary>
public sealed record WaitlistReason(WaitlistCloseReason Value, string Label, string Hint)
{
    public static IReadOnlyList<WaitlistReason> For(ITranslator? translator = null)
    {
        var text = translator ?? Translations.German;
        return
        [
            new(WaitlistCloseReason.Arranged, text.Translate(TextKeys.Keys.Waitlist.Reason.Arranged.Label), text.Translate(TextKeys.Keys.Waitlist.Reason.Arranged.Hint)),
            new(WaitlistCloseReason.NoLongerWanted, text.Translate(TextKeys.Keys.Waitlist.Reason.Declined.Label), text.Translate(TextKeys.Keys.Waitlist.Reason.Declined.Hint)),
            new(WaitlistCloseReason.NoLongerWanted, text.Translate(TextKeys.Keys.Waitlist.Reason.Unreachable.Label), text.Translate(TextKeys.Keys.Waitlist.Reason.Unreachable.Hint)),
        ];
    }

    public override string ToString() => Label;
}

/// <summary>
/// Offene Wünsche der Warteliste am Standort. Freie Termine meldet der Server selbst per Mail, sobald etwas storniert wird;
/// die Liste hilft der Rezeption, gezielt nachzufragen, Zeiten zu suchen und für den Gast gleich zu buchen.
/// </summary>
public sealed partial class WaitlistViewModel(string locationName, IReadOnlyList<WaitlistRow> rows, Action close, DocumentActionsViewModel? document = null, string? printDate = null, ITranslator? translator = null)
    : LocalizedViewModel(translator, nameof(PrintHint), nameof(PanelTitle), nameof(PanelTabText), nameof(PanelCloseTip))
{
    public string LocationName { get; } = locationName;

    /// <summary>Knopfblock „Drucken · PDF speichern“ für die Wartenden des gezeigten Tages (PDF-Ausgaben E, ADR 0092); null ohne Standort.</summary>
    public DocumentActionsViewModel? Document { get; } = document;

    /// <summary>Sagt, was gedruckt wird: „Druckt die offenen Wünsche, die am 01.03.2027 gelten.“</summary>
    public string? PrintHint => printDate is null ? null : T(TextKeys.Keys.Waitlist.Panel.PrintHint, new { date = printDate });

    public IReadOnlyList<WaitlistRow> Rows { get; } = rows;

    public bool IsEmpty => Rows.Count == 0;

    [RelayCommand]
    private void Close() => close();
}
