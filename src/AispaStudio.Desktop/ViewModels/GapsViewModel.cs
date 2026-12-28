using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Ein Vorschlag des Servers: der Termin rückt um wenige Minuten, damit bei der Person keine unbrauchbare Lücke bleibt. Zeiten, Person und Grund
/// stammen vom Server; verschoben wird erst mit dem Knopf, nachdem die Rezeption mit dem Gast gesprochen hat.
/// </summary>
public sealed partial class GapRow(GapSuggestion suggestion, TimeZoneInfo zone, Func<GapRow, Task> move, bool showDay = false, Action<GapRow>? select = null, ITranslator? translator = null) : ViewModelBase
{
    /// <summary>Der Vorschlag ist gewählt: der Kalender hebt den Termin hervor und zeigt das Ziel als Vorschau (Durchsicht, Befund 20).</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    [RelayCommand]
    private void Select() => select?.Invoke(this);

    /// <summary>„Im Kalender“: wählt nur. Bei einer Kette gibt es den Knopf je Termin, der zweite darf die Wahl nicht aufheben.</summary>
    [RelayCommand]
    private void Show()
    {
        if (!IsSelected)
        {
            select?.Invoke(this);
        }
    }

    public GapSuggestion Suggestion { get; } = suggestion;

    /// <summary>Zwischentitel im Panel: die Person, in der 7-Tage-Ansicht mit dem Tag davor.</summary>
    public string GroupTitle => showDay
        ? $"{DayLayout.ShortDay(DateOnly.FromDateTime(DayLayout.Local(Suggestion.CurrentStart, zone)))} · {Suggestion.EmployeeName}"
        : Suggestion.EmployeeName;

    private ITranslator Texts => translator ?? Translations.German;

    /// <summary>Ein Satz je Karte; die ganze Begründung des Servers (<see cref="Reason"/>) steht als Hinweis am Knopf.</summary>
    public string Summary => Texts.Translate(TextKeys.Keys.Gaps.Row.Summary, new { minutes = Suggestion.GapMinutes });

    public string Reason => Suggestion.Reason;

    /// <summary>Je Termin ein Block: der vorgeschlagene und in einer Kette die mitrückenden.</summary>
    public IReadOnlyList<GapStop> Stops =>
    [
        StopOf(Suggestion.CustomerName, Suggestion.TreatmentName, Suggestion.CurrentStart, Suggestion.SuggestedStart,
            Suggestion.CustomerPhone, Suggestion.CustomerEmail, Suggestion.Source),
        .. (Suggestion.Chain ?? []).Select(c => StopOf(c.CustomerName, c.TreatmentName, c.CurrentStart, c.SuggestedStart, c.CustomerPhone, c.CustomerEmail, c.Source)),
    ];

    public bool IsChain => Suggestion.Chain is { Count: > 0 };

    private GapStop StopOf(string customer, string treatment, DateTimeOffset current, DateTimeOffset suggested, string? phone, string? email, AppointmentSource source)
    {
        var times = new { from = Time(current), to = Time(suggested) };
        var guest = $"{customer}, {treatment}";
        var spoken = Texts.Translate(TextKeys.Keys.Gaps.Row.TimesSpoken, times);
        var contact = string.Join(" · ", new[] { phone, email }.Where(v => !string.IsNullOrWhiteSpace(v)));
        return new GapStop(
            Texts.Translate(TextKeys.Keys.Gaps.Row.Times, times),
            guest,
            contact.Length > 0 ? contact : Texts.Translate(TextKeys.Keys.Gaps.Row.NoContact),
            // Der Termin kommt von einem Portal: Die App bucht dort nicht um (ADR 0062).
            source switch
            {
                AppointmentSource.Treatwell => PlatformText.MoveInPlatform(translator),
                AppointmentSource.Platform => PlatformText.MoveInPortal(translator),
                _ => null,
            },
            $"{guest}. {spoken}. {contact}",
            Texts.Translate(TextKeys.Keys.Gaps.Row.ShowName, new { guest = customer }),
            SelectCommand,
            ShowCommand);
    }

    public string MoveText => IsChain
        ? Texts.Translate(TextKeys.Keys.Gaps.Row.MoveAll, new { count = Suggestion.Chain!.Count + 1 })
        : Texts.Translate(TextKeys.Keys.Gaps.Row.MoveTo, new { time = Time(Suggestion.SuggestedStart) });

    public string NewTime => Time(Suggestion.SuggestedStart);

    private string Time(DateTimeOffset moment) => $"{DayLayout.Local(moment, zone):HH:mm}";

    [RelayCommand]
    private Task MoveAsync() => move(this);
}

/// <summary>Ein Termin eines Vorschlags: alte und neue Zeit, Gast, Kontakt und „Im Kalender“.</summary>
public sealed record GapStop(string Times, string Guest, string Contact, string? PlatformHint, string AccessibleName, string ShowName, IRelayCommand Toggle, IRelayCommand Show);

/// <summary>Vorschläge einer Person (in der 7-Tage-Ansicht: an einem Tag), wie die Gruppen der Meldungen.</summary>
public sealed record GapGroup(string Title, IReadOnlyList<GapRow> Items)
{
    public int Count => Items.Count;
}

/// <summary>
/// „Lücken schließen“ in der Seitenleiste des Kalenders: die Vorschläge des Servers für den angezeigten Tag und den Standort, je mit Knopf zum Verschieben.
/// </summary>
public sealed partial class GapsViewModel(string locationName, Action close, ITranslator? translator = null) : LocalizedViewModel(translator, nameof(PanelTitle), nameof(PanelTabText), nameof(PanelCloseTip), nameof(Hint)), ISidePanel
{
    public string PanelTitle => T(TextKeys.Keys.Gaps.View.PanelTitle);

    public string? PanelSubtitle => locationName;

    public PanelKind PanelKind => PanelKind.Gaps;

    public string PanelIcon => Icons.Move;

    public string PanelTabText => T(TextKeys.Keys.Gaps.View.PanelTabText);

    public string PanelCloseTip => T(TextKeys.Keys.Shell.Panel.CloseTip);

    public IRelayCommand CloseCommand => CloseGapsCommand;

    [RelayCommand]
    private void CloseGaps() => close();

    public string Hint => T(TextKeys.Keys.Gaps.View.Hint);

    /// <summary>Der gewählte Vorschlag; der Kalender hebt seinen Termin hervor und zeigt das Ziel.</summary>
    public GapRow? SelectedRow
    {
        get => field;
        private set
        {
            if (ReferenceEquals(field, value))
            {
                return;
            }

            field?.IsSelected = false;
            field = value;
            field?.IsSelected = true;
            OnPropertyChanged();
        }
    }

    /// <summary>Wählt den Vorschlag; ein zweiter Klick auf denselben hebt die Wahl auf.</summary>
    public void Select(GapRow row) => SelectedRow = ReferenceEquals(SelectedRow, row) ? null : row;

    /// <summary>In der 7-Tage-Ansicht: für welche Tage und welche Person die Vorschläge gelten; sonst leer (der angezeigte Tag).</summary>
    [ObservableProperty]
    public partial string? Scope { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty), nameof(ShowRows))]
    public partial bool IsLoaded { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty), nameof(ShowRows))]
    public partial bool LoadFailed { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty), nameof(Groups))]
    public partial IReadOnlyList<GapRow> Rows { get; private set; } = [];

    public IReadOnlyList<GapGroup> Groups => [.. Rows.GroupBy(r => r.GroupTitle).Select(g => new GapGroup(g.Key, [.. g]))];

    /// <summary>Ergebnis des letzten Verschiebens oder die Ablehnung des Servers.</summary>
    [ObservableProperty]
    public partial string? Message { get; set; }

    public bool IsEmpty => IsLoaded && !LoadFailed && Rows.Count == 0;

    public bool ShowRows => IsLoaded && !LoadFailed;

    /// <summary>Der Tag wechselt: die alten Vorschläge verschwinden, bis die neuen da sind.</summary>
    public void Reset()
    {
        IsLoaded = false;
        SelectedRow = null;
        Rows = [];
        Message = null;
    }

    public void Show(IReadOnlyList<GapRow>? rows)
    {
        SelectedRow = null;
        LoadFailed = rows is null;
        Rows = rows ?? [];
        IsLoaded = true;
    }
}
