using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Art einer Zeile im Bereich „Team“.</summary>
public enum TeamEntryKind
{
    /// <summary>Person im Team, mit oder ohne Zugang bzw. offene Einladung.</summary>
    Person,

    /// <summary>Zugang ohne Person im Team (z. B. nur Rezeption).</summary>
    Account,

    /// <summary>Offene Einladung ohne Person im Team.</summary>
    Invitation,

    /// <summary>Ausgeschiedene Person (aus dem Team genommen).</summary>
    Former,

    /// <summary>„Person anlegen“.</summary>
    NewPerson,

    /// <summary>„Person einladen“, im Einzelplatz „Zugang anlegen“.</summary>
    NewAccess,
}

/// <summary>
/// Zeile der Teamliste (R05 Slice 98): Name und darunter die Rolle; ein Kennzeichen am Zeilenende steht nur bei einer Abweichung (ADR 0098, Nachtrag zu P5). Eine Person im Team ist eine Zeile, auch mit Zugang oder Einladung; Zugänge und
/// Einladungen ohne Person stehen für sich.
/// </summary>
public sealed record TeamEntry(TeamEntryKind Kind, string Title, string Role, Guid? EmployeeId = null, string? UserId = null, Guid? InvitationId = null,
    string? Email = null, string? FlagText = null, bool HasFlagWarning = false, string? Badge = null, EntryBadgeKind BadgeKind = EntryBadgeKind.Neutral, bool HasNoAccess = false)
{
    /// <summary>Die Rolle unter dem Namen in der Liste; leer bei einer Person ohne Zugang.</summary>
    public bool HasRole => Role.Length > 0;

    /// <summary>Das Kennzeichen am Zeilenende steht nur bei einer Abweichung (befristet, gesperrt, eingeladen, ohne Zugang).</summary>
    public bool HasBadge => Badge is not null;

    public bool BadgeIsCritical => HasBadge && BadgeKind == EntryBadgeKind.Critical;

    public bool BadgeIsWarning => HasBadge && BadgeKind == EntryBadgeKind.Warning;

    public bool BadgeIsNeutral => HasBadge && BadgeKind == EntryBadgeKind.Neutral;

    public bool HasFlags => FlagText is not null;

    public bool IsNew => Kind is TeamEntryKind.NewPerson or TeamEntryKind.NewAccess;

    /// <summary>Für den Screenreader beides in einem Satz.</summary>
    public string Name => string.Join(", ", new[] { Title, HasRole ? Role : null, Badge, FlagText }.Where(p => !string.IsNullOrEmpty(p)));

    /// <summary>Dieselbe Zeile nach dem Neuladen (Zugang und Einladung können dazukommen).</summary>
    public bool SameAs(TeamEntry other) => Kind == other.Kind && (Kind switch
    {
        TeamEntryKind.Person or TeamEntryKind.Former => EmployeeId == other.EmployeeId,
        TeamEntryKind.Account => UserId == other.UserId,
        TeamEntryKind.Invitation => InvitationId == other.InvitationId,
        _ => true,
    });

    public override string ToString() => Title;
}

/// <summary>Farbe des Kennzeichens in der Teamliste: gesperrt und abgelaufen kritisch, befristet gelb, sonst grau.</summary>
public enum EntryBadgeKind
{
    Neutral,
    Warning,
    Critical,
}

/// <summary>Eine Zeile der Kennzeichen oben auf der Personenkarte: Beschriftung der Art und ihre Einträge; eine Warnung steht mit Warnsymbol vorn (R05 Slice 117).</summary>
public sealed record FlagLine(string Label, string Value, bool IsWarning);

/// <summary>Eintrag einer segmentierten Schiene (Brief 5.4): Bereich der Personenkarte oder Ansicht des Teams.</summary>
public sealed partial class CardTab(string id, string label, Action<string> select) : ObservableObject
{
    public string Id => id;

    public string Label => label;

    [ObservableProperty]
    public partial bool IsOn { get; set; }

    [RelayCommand]
    private void Select() => select(id);
}

/// <summary>Rolle mit dem Namen der Oberfläche (<c>ROLE_LABEL</c> in <c>web/src/auth/access.ts</c>).</summary>
public sealed record RoleChoice(StaffRole Role, string Label)
{
    /// <summary>Alle Rollen in der Reihenfolge des Web; die Auswahl zeigt alle, was nicht vergeben werden darf, lehnt die API mit Grund ab.</summary>
    public static IReadOnlyList<RoleChoice> For(ITranslator? translator = null)
    {
        var text = translator ?? Translations.German;
        return
        [
            new(StaffRole.Owner, text.Translate(TextKeys.Keys.Team.RoleName.Owner)),
            new(StaffRole.GeneralManager, text.Translate(TextKeys.Keys.Team.RoleName.GeneralManager)),
            new(StaffRole.Manager, text.Translate(TextKeys.Keys.Team.RoleName.Manager)),
            new(StaffRole.Reception, text.Translate(TextKeys.Keys.Team.RoleName.Reception)),
            new(StaffRole.Backoffice, text.Translate(TextKeys.Keys.Team.RoleName.Backoffice)),
            new(StaffRole.Therapist, text.Translate(TextKeys.Keys.Team.RoleName.Therapist)),
        ];
    }

    public static string LabelOf(StaffRole role, ITranslator? translator = null) => For(translator).First(r => r.Role == role).Label;

    /// <summary>Hinweis unter der Rolle (<c>ROLE_HINT</c>).</summary>
    public static string HintOf(StaffRole role, ITranslator? translator = null) => (translator ?? Translations.German).Translate(role switch
    {
        StaffRole.Owner => TextKeys.Keys.Team.RoleHint.Owner,
        StaffRole.GeneralManager => TextKeys.Keys.Team.RoleHint.GeneralManager,
        StaffRole.Manager => TextKeys.Keys.Team.RoleHint.Manager,
        StaffRole.Reception => TextKeys.Keys.Team.RoleHint.Reception,
        StaffRole.Backoffice => TextKeys.Keys.Team.RoleHint.Backoffice,
        _ => TextKeys.Keys.Team.RoleHint.Therapist,
    });

    public override string ToString() => Label;
}

/// <summary>Wochentag einer Arbeitszeit (Montag zuerst, wie <c>DAYS</c> im Web).</summary>
public sealed record WorkDayChoice(DayOfWeek Day, string Label)
{
    public static IReadOnlyList<WorkDayChoice> For(ITranslator? translator = null)
    {
        var text = translator ?? Translations.German;
        return
        [
            new(DayOfWeek.Monday, text.Translate(TextKeys.Keys.Team.WorkDay.Monday)),
            new(DayOfWeek.Tuesday, text.Translate(TextKeys.Keys.Team.WorkDay.Tuesday)),
            new(DayOfWeek.Wednesday, text.Translate(TextKeys.Keys.Team.WorkDay.Wednesday)),
            new(DayOfWeek.Thursday, text.Translate(TextKeys.Keys.Team.WorkDay.Thursday)),
            new(DayOfWeek.Friday, text.Translate(TextKeys.Keys.Team.WorkDay.Friday)),
            new(DayOfWeek.Saturday, text.Translate(TextKeys.Keys.Team.WorkDay.Saturday)),
            new(DayOfWeek.Sunday, text.Translate(TextKeys.Keys.Team.WorkDay.Sunday)),
        ];
    }

    public override string ToString() => Label;
}

/// <summary>„Für Gäste mit Wunsch“: keine Angabe, Therapeutin oder Therapeut.</summary>
public sealed record PersonGenderChoice(TherapistGender? Gender, string Label)
{
    public static IReadOnlyList<PersonGenderChoice> For(ITranslator? translator = null)
    {
        var text = translator ?? Translations.German;
        return
        [
            new(null, text.Translate(TextKeys.Keys.Team.PersonGender.NotStated)),
            new(TherapistGender.Female, text.Translate(TextKeys.Keys.Team.PersonGender.Female)),
            new(TherapistGender.Male, text.Translate(TextKeys.Keys.Team.PersonGender.Male)),
        ];
    }

    public override string ToString() => Label;
}

/// <summary>Sprache außer Deutsch, in der die Person behandeln kann.</summary>
public sealed partial class LanguageOption(string code, string label, bool isSelected, Action changed) : ObservableObject, ITagOption
{
    public string Code => code;

    public string Label => label;

    [ObservableProperty]
    public partial bool IsSelected { get; set; } = isSelected;

    partial void OnIsSelectedChanged(bool value) => changed();
}

/// <summary>
/// Eine Farbe der Palette im Feld „Farbe im Kalender“ (Brief 5.38): Farbcode, Name und die anderen Personen des Teams, die sie schon haben.
/// Der Zustand steht nie nur in der Farbe: gewählt trägt einen Haken, vergeben die Initialen (bei mehreren die Anzahl), beides nennt der Name für die Sprachausgabe.
/// </summary>
public sealed partial class PersonColorOption(string code, string name, IReadOnlyList<EmployeeDto> holders, ITranslator translator) : ObservableObject
{
    public string Code => code;

    public string Name => name;

    /// <summary>Die Farbe der Schrift auf der Farbe (weiß wie die Initialen im Kalender).</summary>
    public string Ink { get; } = PersonColors.Ink;

    /// <summary>Vollständige Namen der anderen Personen mit dieser Farbe.</summary>
    public IReadOnlyList<string> People { get; } = [.. holders.Select(e => e.DisplayName)];

    public bool IsTaken => holders.Count > 0;

    public string PeopleText => string.Join(", ", People);

    /// <summary>Im Farbfeld: die Initialen der Person wie im Kalender (aus dem Namen im Haus), bei mehreren „+2“.</summary>
    public string Initials => holders.Count switch
    {
        0 => "",
        1 => DayLayout.Initials(holders[0].InHouseName()),
        _ => $"+{holders.Count}",
    };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsInitials), nameof(AccessibleName))]
    public partial bool IsSelected { get; set; }

    /// <summary>Die gewählte Farbe zeigt den Haken statt der Initialen; wer sie sonst noch hat, nennen Hinweiszeile und Name.</summary>
    public bool ShowsInitials => IsTaken && !IsSelected;

    public string AccessibleName => (IsSelected, IsTaken) switch
    {
        (true, true) => translator.Translate(TextKeys.Keys.Person.Color.SwatchSelectedTaken, new { color = name, people = PeopleText }),
        (true, false) => translator.Translate(TextKeys.Keys.Person.Color.SwatchSelected, new { color = name }),
        (false, true) => translator.Translate(TextKeys.Keys.Person.Color.SwatchTaken, new { color = name, people = PeopleText }),
        _ => name,
    };
}

/// <summary>Eine Wochenarbeitszeit: Tag, Standort, von–bis.</summary>
public sealed partial class WorkingHoursRow : ObservableObject
{
    private readonly Action _changed;

    public WorkingHoursRow(WorkingHours hours, IReadOnlyList<Choice> locations, Action changed, Action<WorkingHoursRow> remove, ITranslator? translator = null)
    {
        // Ein Standort, den die angemeldete Person nicht sieht, bleibt mit seiner Id stehen wie im Web; die API behält solche Zeiten selbst (MasterDataEndpoints).
        var known = locations.FirstOrDefault(l => l.Id == hours.LocationId);
        Locations = known is null ? [.. locations, new Choice(hours.LocationId, (translator ?? Translations.German).Translate(TextKeys.Keys.Team.WorkingHours.OtherLocation))] : locations;
        Days = WorkDayChoice.For(translator);
        Day = Days.First(d => d.Day == hours.Day);
        Location = known ?? Locations[^1];
        Start = hours.Start;
        End = hours.End;
        _changed = changed;
        RemoveCommand = new RelayCommand(() => remove(this));
    }

    public IReadOnlyList<Choice> Locations { get; }

    public IReadOnlyList<WorkDayChoice> Days { get; }

    public IRelayCommand RemoveCommand { get; }

    [ObservableProperty]
    public partial WorkDayChoice Day { get; set; }

    [ObservableProperty]
    public partial Choice? Location { get; set; }

    [ObservableProperty]
    public partial TimeOnly? Start { get; set; }

    [ObservableProperty]
    public partial TimeOnly? End { get; set; }

    partial void OnDayChanged(WorkDayChoice value) => _changed?.Invoke();

    partial void OnLocationChanged(Choice? value) => _changed?.Invoke();

    partial void OnStartChanged(TimeOnly? value) => _changed?.Invoke();

    partial void OnEndChanged(TimeOnly? value) => _changed?.Invoke();

    public WorkingHours ToDto() => new(Location?.Id ?? Guid.Empty, Day.Day, Start ?? default, End ?? default);
}

/// <summary>Eine Qualifikation in „Qualifikationen verwalten“: Umbenennen wirkt sofort (wie <c>QualificationsTab.tsx</c>).</summary>
public sealed partial class QualificationRow(QualificationDto qualification, Func<QualificationRow, Task> rename) : ObservableObject
{
    public Guid Id => qualification.Id;

    public string SavedName => qualification.Name;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRename))]
    public partial string Name { get; set; } = qualification.Name;

    /// <summary>Fehler am Namensfeld (masken.md, R8); verschwindet mit der nächsten Eingabe.</summary>
    [ObservableProperty]
    public partial string? NameError { get; set; }

    partial void OnNameChanged(string value) => NameError = null;

    /// <summary>„Umbenennen“ steht nur da, wenn der Name geändert ist; ein leerer Name wird beim Klick am Feld gemeldet.</summary>
    public bool CanRename => Name != qualification.Name;

    [RelayCommand]
    private Task RenameAsync() => rename(this);
}
