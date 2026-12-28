using System.Collections.ObjectModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Ein Raum in der Auswahl der Raumsperre.</summary>
public sealed record RoomOption(Guid Id, string Name)
{
    public override string ToString() => Name;
}

/// <summary>
/// Raumsperre (R05 Slice 95, ADR 0076): Formular nach <c>RoomClosuresPage.tsx</c>, seit ADR 0098 in der Seitenleiste der Seite „Schließzeiten“. Ein Raum ist für Tage oder einen Zeitraum gesperrt
/// (Wartung, Schaden, Umbau): in der Zeit bucht der Planer ihn nicht; bestehende Termine im Raum bleiben, der Kalender meldet sie und die Umbuchungshilfe schlägt einen anderen Raum vor.
/// Formular: Raum (nur beim Anlegen wählbar), Zeitraum (mit Teil-Tagen), Art und Grund für das Team (höchstens 200 Zeichen). Verwalten darf, wer Standorte verwaltet. „Raum sperren …“ im
/// Kalender öffnet ein neues Formular mit dem Raum (<see cref="AdminTarget.Id"/>). Die Räume des Standorts gibt die Seite vor (<see cref="SetRooms"/>).
/// </summary>
public sealed partial class RoomClosuresViewModel : PeriodAreaViewModel
{
    public const int MaxReason = 200;

    public const string RoomField = "RoomField";

    public const string ReasonField = "ReasonField";

    private static readonly (RoomClosureKind Kind, string Label, string Short)[] KindNames =
    [
        (RoomClosureKind.Maintenance, TextKeys.Keys.Room.Closures.Kind.Maintenance.Label, TextKeys.Keys.Room.Closures.Kind.Maintenance.Short),
        (RoomClosureKind.Damage, TextKeys.Keys.Room.Closures.Kind.Damage.Label, TextKeys.Keys.Room.Closures.Kind.Damage.Short),
        (RoomClosureKind.Renovation, TextKeys.Keys.Room.Closures.Kind.Renovation.Label, TextKeys.Keys.Room.Closures.Kind.Renovation.Short),
        (RoomClosureKind.Other, TextKeys.Keys.Room.Closures.Kind.Other.Label, TextKeys.Keys.Room.Closures.Kind.Other.Short),
    ];

    private RoomClosureDto? _current;

    public RoomClosuresViewModel(IWorkstationApi api, CurrentUser user, TimeProvider time, ITranslator? translator = null)
        : base(api, user, time, (translator ?? Translations.German).Translate(TextKeys.Keys.Room.Closures.FormTitle),
            (translator ?? Translations.German).Translate(TextKeys.Keys.Room.Closures.FirstDayMissing), (translator ?? Translations.German).Translate(TextKeys.Keys.Room.Closures.LastDayMissing),
            translator, nameof(NewText), nameof(SaveFailedText), nameof(SavedToast), nameof(DeletedToast)) =>
        Kinds = [.. KindNames.Select(k => new KindOption(k.Kind, T(k.Label), () => Kind, value => Kind = (RoomClosureKind)value))];

    public override string NewText => T(TextKeys.Keys.Room.Closures.NewText);

    public override string HelpTopic => "raumsperren";

    public override string HelpSection => "raumsperren";

    protected override string SaveFailedText => T(TextKeys.Keys.Room.Closures.SaveFailedText);

    protected override string SavedToast => T(TextKeys.Keys.Room.Closures.SavedToast);

    protected override string DeletedToast => T(TextKeys.Keys.Room.Closures.DeletedToast);

    protected override string FirstField => RoomField;

    public IReadOnlyList<KindOption> Kinds { get; }

    /// <summary>Die Räume des gewählten Standorts.</summary>
    public ObservableCollection<RoomOption> Rooms { get; } = [];

    /// <summary>Der Raum ist nur beim Anlegen wählbar; eine bestehende Sperre bleibt bei ihrem Raum.</summary>
    public bool CanSelectRoom => IsCreating;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RoomName))]
    public partial RoomOption? SelectedRoom { get; set; }

    /// <summary>Der Name des gewählten Raums als Text für eine bestehende Sperre (leer, solange keiner gewählt ist).</summary>
    public string RoomName => SelectedRoom?.Name ?? "";

    [ObservableProperty]
    public partial RoomClosureKind Kind { get; set; }

    /// <summary>Grund für das Team, höchstens 200 Zeichen; steht im Kalender im Kopf des Raums.</summary>
    [ObservableProperty]
    public partial string Reason { get; set; } = "";

    [ObservableProperty]
    public partial string? RoomError { get; private set; }

    [ObservableProperty]
    public partial string? ReasonError { get; private set; }

    /// <summary>Die Art in einem Wort („Wartung“, „Schaden“, „Umbau“, „Sonstiges“), wie sie die Liste zeigt.</summary>
    public static string KindShort(RoomClosureKind kind, ITranslator? translator = null) =>
        (translator ?? Translations.German).Translate(KindNames.First(k => k.Kind == kind).Short);

    /// <summary>Die Räume des Standorts, den die Seite gewählt hat.</summary>
    public void SetRooms(IEnumerable<RoomOption> rooms)
    {
        Rooms.Clear();
        foreach (var room in rooms)
        {
            Rooms.Add(room);
        }
    }

    // ---------- Laden und Anzeigen ----------

    protected override async Task<string?> FetchAsync(Guid locationId, Guid id)
    {
        var closure = await Api.GetAsync<RoomClosureDto>($"api/locations/{locationId}/room-closures/{id}").ConfigureAwait(true);
        if (closure.Value is not { } loaded)
        {
            return closure.Error ?? T(TextKeys.Keys.Room.Closures.Fetch);
        }

        _current = loaded;
        return null;
    }

    protected override void ApplyItem()
    {
        var current = _current!;
        Period.Set(current.FromDate, current.FromTime, current.UntilDate, current.UntilTime);
        if (Rooms.All(r => r.Id != current.RoomId))
        {
            // Ein inzwischen entfernter Raum bleibt in der Anzeige stehen.
            Rooms.Add(new RoomOption(current.RoomId, current.RoomName));
        }

        SelectedRoom = Rooms.First(r => r.Id == current.RoomId);
        Kind = current.Kind;
        Reason = current.Reason ?? "";
        ClearErrors();
        SetInfo($"{current.RoomName}, {KindShort(current.Kind, Translator)}, {PeriodLabel(current, Translator)}", PhaseName(current.Phase), OpenText(current.OpenAppointments),
            T(TextKeys.Keys.Closures.Form.CreatedBy, new { by = current.CreatedBy, at = Stamp(current.CreatedAt) }));
    }

    protected override void ApplyBlank(AdminTarget? target)
    {
        _current = null;
        SelectedRoom = Rooms.FirstOrDefault(r => r.Id == target?.Id) ?? Rooms.FirstOrDefault();
        Kind = RoomClosureKind.Maintenance;
        Reason = "";
        ClearErrors();
    }

    protected override string FormSignature() => string.Join('|', SelectedRoom?.Id, Kind, Reason);

    protected override string? ValidateFields()
    {
        RoomError = SelectedRoom is null ? T(TextKeys.Keys.Room.Closures.RoomError) : null;
        ReasonError = Reason.Trim().Length > MaxReason ? T(TextKeys.Keys.Room.Closures.ReasonError, new { maxReason = MaxReason }) : null;
        return RoomError is not null ? RoomField : ReasonError is not null ? ReasonField : null;
    }

    protected override async Task<(Guid? Id, string? Error)> SendAsync(Guid locationId, Guid? id, PeriodValue period)
    {
        var body = new RoomClosureInput(SelectedRoom!.Id, period.From, period.FromTime, period.Until, period.UntilTime, Kind, Trimmed(Reason));
        var result = id is { } existing
            ? await Api.PutAsync<RoomClosureDto>($"api/locations/{locationId}/room-closures/{existing}", body).ConfigureAwait(true)
            : await Api.PostAsync<RoomClosureDto>($"api/locations/{locationId}/room-closures", body).ConfigureAwait(true);
        return result.Value is { } saved ? (saved.Id, null) : (null, result.Error);
    }

    protected override async Task<string?> DeleteItemAsync(Guid locationId, Guid id)
    {
        var result = await Api.DeleteAsync<object>($"api/locations/{locationId}/room-closures/{id}").ConfigureAwait(true);
        return result.Ok ? null : T(TextKeys.Keys.Room.Closures.DeleteItem);
    }

    protected override ConfirmRequest DeleteRequest(Guid id) => new(T(TextKeys.Keys.Room.Closures.DeleteTitle),
        T(TextKeys.Keys.Room.Closures.DeleteText, new { name = HeadingText }), T(TextKeys.Keys.Room.Closures.DeleteConfirm));

    protected override void FormStateChanged() => OnPropertyChanged(nameof(CanSelectRoom));

    partial void OnSelectedRoomChanged(RoomOption? value)
    {
        RoomError = null;
        Touch();
    }

    partial void OnKindChanged(RoomClosureKind value)
    {
        foreach (var option in Kinds)
        {
            option.Refresh();
        }

        Touch();
    }

    partial void OnReasonChanged(string value)
    {
        ReasonError = null;
        Touch();
    }

    private static string PeriodLabel(RoomClosureDto c, ITranslator translator) => PeriodFormViewModel.Label(c.FromDate, c.FromTime, c.UntilDate, c.UntilTime, translator);

    private void ClearErrors()
    {
        RoomError = null;
        ReasonError = null;
    }

    /// <summary>„1 Termin im gesperrten Raum bleibt gebucht. Umbuchen unter Meldungen.“ (höchstens zwei Zeilen in der Seitenleiste)</summary>
    private string? OpenText(int open) => open == 0 ? null : T(TextKeys.Keys.Room.Closures.Open, new { count = open });
}
