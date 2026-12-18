using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Raum in der Auswahl der Tagesstart-Kontrolle.</summary>
public sealed record ChecklistRoom(Guid Id, string Name)
{
    public override string ToString() => Name;
}

/// <summary>
/// Abschnitt „Tagesstart-Kontrolle“ (Standorte &amp; Räume, R05 Slice 95) wie <c>RoomChecklist.tsx</c>: die Punkte, die das Team vor dem ersten Termin im Raum abhakt, einer je Zeile.
/// Gespeichert wird für den gewählten Raum (<c>PUT api/rooms/{id}/start-checklist</c>); leere Zeilen fallen weg, ohne Punkte gibt es keine Kontrolle.
/// </summary>
public sealed partial class RoomChecklistViewModel : LocalizedViewModel
{
    private readonly IWorkstationApi _api;
    private readonly ToastState _toast;
    private int _loadId;

    public RoomChecklistViewModel(IWorkstationApi api, ToastState toast, ITranslator? translator = null)
        : base(translator)
    {
        _api = api;
        _toast = toast;
    }

    /// <summary>Die Checkliste eines Raums wurde gespeichert.</summary>
    public event Action? Saved;

    /// <summary>Alle Räume des Standorts; die Auswahl bleibt, solange der Raum noch da ist.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRooms))]
    public partial IReadOnlyList<ChecklistRoom> Rooms { get; private set; } = [];

    public bool HasRooms => Rooms.Count > 0;

    [ObservableProperty]
    public partial ChecklistRoom? SelectedRoom { get; set; }

    /// <summary>Die Punkte, einer je Zeile.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string Text { get; set; } = "";

    /// <summary>Die geladenen oder zuletzt gespeicherten Punkte des gewählten Raums; null, solange keine geladen sind.</summary>
    private IReadOnlyList<string>? _savedItems;

    private bool HasChanges => SelectedRoom is not null && _savedItems is not null && !Items().SequenceEqual(_savedItems);

    /// <summary>Was „Speichern“ schreibt: je Zeile ein Punkt, ohne Leerzeichen am Rand, ohne leere Zeilen.</summary>
    private List<string> Items() => [.. Text.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0)];

    private void Remember(IReadOnlyList<string>? items)
    {
        _savedItems = items;
        SaveCommand.NotifyCanExecuteChanged();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    /// <summary>Die Punkte des gewählten Raums ließen sich nicht laden; bis dahin gibt es kein Feld und kein Speichern.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoadError))]
    public partial string? LoadError { get; private set; }

    public bool HasLoadError => LoadError is not null;

    [RelayCommand]
    private Task ReloadAsync() => LoadAsync(SelectedRoom);

    /// <summary>Setzt die Räume des Standorts; ohne Raum fällt der Abschnitt weg.</summary>
    public void SetRooms(IEnumerable<RoomDto> rooms)
    {
        var choices = rooms.Select(r => new ChecklistRoom(r.Id, r.Name)).ToList();
        var keep = choices.FirstOrDefault(c => c.Id == SelectedRoom?.Id);
        Rooms = choices;
        SelectedRoom = keep ?? choices.FirstOrDefault();
    }

    partial void OnSelectedRoomChanged(ChecklistRoom? value) => _ = LoadAsync(value);

    /// <summary>Lädt die Punkte des gewählten Raums; eine spätere Auswahl überholt eine frühere Antwort.</summary>
    public async Task LoadAsync(ChecklistRoom? room)
    {
        var load = ++_loadId;
        Remember(null);
        Error = null;
        LoadError = null;
        if (room is null)
        {
            Text = "";
            return;
        }

        var result = await _api.GetAsync<List<RoomStartItemDto>>($"api/rooms/{room.Id}/start-checklist").ConfigureAwait(true);
        if (load != _loadId)
        {
            return;
        }

        if (result.Value is not { } loaded)
        {
            Text = "";
            LoadError = T(TextKeys.Keys.Room.Checklist.Error);
            return;
        }

        Text = string.Join('\n', loaded.Select(i => i.Text));
        Remember(Items());
    }

    [RelayCommand(CanExecute = nameof(HasChanges))]
    public async Task SaveAsync()
    {
        if (SelectedRoom is not { } room)
        {
            return;
        }

        var items = Items().Select(line => new RoomStartItemInput(line)).ToList();
        var result = await _api.PutAsync<List<RoomStartItemDto>>($"api/rooms/{room.Id}/start-checklist", items).ConfigureAwait(true);
        if (result.Value is not { } saved)
        {
            Error = result.Error ?? T(TextKeys.Keys.Room.Checklist.Error2);
            return;
        }

        Error = null;
        Text = string.Join('\n', saved.Select(i => i.Text));
        Remember(Items());
        _toast.Show(T(TextKeys.Keys.Room.Checklist.Show));
        Saved?.Invoke();
    }
}
