using System.Collections.ObjectModel;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Was eine Zeile der Leiste „Jetzt“ zeigt; alles außer dem Titel kann fehlen.</summary>
public sealed record NowRowData(string Title, string Color)
{
    /// <summary>Fett rechts: „noch 25 Min.“.</summary>
    public string? Right { get; init; }

    /// <summary>Unter <see cref="Right"/>: „bis 14:30“.</summary>
    public string? Until { get; init; }

    /// <summary>Warum es drängt, in Warnfarbe.</summary>
    public string? Alert { get; init; }

    public string? Line { get; init; }

    public string? Pill { get; init; }

    public bool IsPillOk { get; init; }

    public bool IsPillWarn { get; init; }

    /// <summary>Nur umrandet: „laut Plan“.</summary>
    public bool IsPillOutline { get; init; }

    public double? Progress { get; init; }

    public string? ActionText { get; init; }

    public bool IsWarn { get; init; }

    /// <summary>Behandlung des Termins; sie steht im Hinweis und im Namen für Screenreader.</summary>
    public string? Treatment { get; init; }

    /// <summary>Voller Titel (die Karte kürzt lange Namen) und Behandlung.</summary>
    public string TitleTip => Treatment is null ? Title : $"{Title} · {Treatment}";

    /// <summary>Zweite Zeile neben der Pille: die Behandlung, die gerade läuft.</summary>
    public string? Sub { get; init; }

    /// <summary>Ohne <see cref="Sub"/> steht die Pille vor der Zeile darunter.</summary>
    public string? LinePill => Sub is null ? Pill : null;

    /// <summary>E checkt den Gast ein.</summary>
    public bool CanCheckIn { get; init; }

    public bool HasProgress => Progress is not null;

    public string AccessibleName => string.Join(", ", new[] { Title, Treatment, Pill, Alert, Line, Right, Until }.Where(s => !string.IsNullOrEmpty(s)));
}

/// <summary>
/// Eine Zeile der Leiste „Jetzt“. Sie bleibt über die Minuten dieselbe, nur ihr Inhalt wechselt; so halten Auswahl, Fokus und Rollstand.
/// </summary>
public sealed partial class NowRow(Guid id, NowRowData data, Action<Guid> open, Action<Guid> act) : ObservableObject
{
    public Guid Id { get; } = id;

    [ObservableProperty]
    public partial NowRowData Data { get; set; } = data;

    /// <summary>Der Termin der Zeile ist im Kalender markiert oder geöffnet.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Der Termin, den ein Klick öffnet; bei Räumen der nächste, sonst keiner.</summary>
    public Guid? AppointmentId { get; set; }

    [RelayCommand]
    private void Open()
    {
        if (AppointmentId is { } appointment)
        {
            open(appointment);
        }
    }

    [RelayCommand]
    private void Act()
    {
        if (AppointmentId is { } appointment)
        {
            act(appointment);
        }
    }
}

/// <summary>Eine Gruppe der Leiste mit ihren Zeilen.</summary>
public sealed partial class NowGroup(string key) : ObservableObject
{
    public string Key { get; } = key;

    public ObservableCollection<NowRow> Rows { get; } = [];

    [ObservableProperty]
    public partial int Count { get; private set; }

    public bool HasRows => Rows.Count > 0;

    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    /// <summary>
    /// Gleicht die Zeilen mit dem neuen Stand ab: Bekannte bleiben dieselben Objekte, nur Inhalt und Stelle ändern sich.
    /// </summary>
    public void Sync(IReadOnlyList<(Guid Id, Guid? Appointment, NowRowData Data)> next, Func<Guid, NowRowData, NowRow> create)
    {
        for (var i = Rows.Count - 1; i >= 0; i--)
        {
            if (next.All(n => n.Id != Rows[i].Id))
            {
                Rows.RemoveAt(i);
            }
        }

        for (var i = 0; i < next.Count; i++)
        {
            var (id, appointment, data) = next[i];
            var at = Rows.ToList().FindIndex(r => r.Id == id);
            if (at < 0)
            {
                Rows.Insert(i, create(id, data));
            }
            else if (at != i)
            {
                Rows.Move(at, i);
            }

            Rows[i].AppointmentId = appointment;
            Rows[i].Data = data;
        }

        Count = Rows.Count;
        OnPropertyChanged(nameof(HasRows));
    }
}

/// <summary>Die Seite „Jetzt“ der Seitenleiste: aktuelle Behandlungen und was drängt. Den Inhalt stellt der Kalender zusammen.</summary>
public sealed partial class NowPanelViewModel(CalendarViewModel calendar, Action close, ITranslator translator)
    : LocalizedViewModel(translator, nameof(PanelTitle), nameof(PanelTabText)), ISidePanel
{
    /// <summary>Für die Gruppe „Tag“: Zahlen, Auslastung, Umsatz und Tagesfakten, wie bisher im Tagesüberblick.</summary>
    public CalendarViewModel Calendar { get; } = calendar;

    public NowGroup Overdue { get; } = new("overdue") { IsOpen = true };

    public NowGroup InTreatment { get; } = new("running") { IsOpen = true };

    public NowGroup Waiting { get; } = new("waiting") { IsOpen = true };

    public NowGroup Coming { get; } = new("coming");

    public NowGroup Later { get; } = new("later") { IsOpen = true };

    public NowGroup Rooms { get; } = new("rooms");

    public IEnumerable<NowGroup> Groups => [Overdue, InTreatment, Waiting, Coming, Later, Rooms];

    public IEnumerable<NowRow> AllRows => Groups.SelectMany(g => g.Rows);

    /// <summary>„Wird geladen …“ oder „–“, solange der Tag nicht da ist.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDayShown))]
    public partial string? Unavailable { get; set; }

    public bool IsDayShown => Unavailable is null;

    [ObservableProperty]
    public partial bool IsQuiet { get; set; }

    [ObservableProperty]
    public partial bool HasComing { get; set; }

    [ObservableProperty]
    public partial string RoomsHint { get; set; } = "";

    /// <summary>„Tag“: zugeklappt, bis jemand sie aufklappt.</summary>
    [ObservableProperty]
    public partial bool IsDayOpen { get; set; }

    [ObservableProperty]
    public partial string? PanelSubtitle { get; set; }

    /// <summary>„Tag“, mit Filter „Angezeigte 7 Tage“: Die Zahlen darunter zählen, was der Kalender zeigt.</summary>
    [ObservableProperty]
    public partial string DayHeading { get; set; } = "";

    /// <summary>Die Zeilen wechseln gleich bzw. haben gewechselt; die Ansicht hält den Fokus darüber hinweg.</summary>
    public event Action? Updating;

    public event Action? Updated;

    public void Update(Action change)
    {
        Updating?.Invoke();
        change();
        Updated?.Invoke();
    }

    public string PanelTitle => T(TextKeys.Keys.Calendar.Now.Title);

    public PanelKind PanelKind => PanelKind.Now;

    public string PanelIcon => Icons.Clock;

    public string PanelTabText => T(TextKeys.Keys.Calendar.Now.Title);

    public IRelayCommand CloseCommand { get; } = new RelayCommand(close);
}
