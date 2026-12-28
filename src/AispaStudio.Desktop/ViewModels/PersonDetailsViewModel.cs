using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json;
using System.Text.RegularExpressions;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Reiter „Stammdaten“ der Personenkarte (R05 Slice 98): dieselben Felder und Texte wie <c>EmployeeForm</c> in <c>web/src/admin/TeamTab.tsx</c> ohne die
/// Qualifikationen (eigener Reiter): vollständiger Name, Name im Haus, Farbe im Kalender, „Für Gäste mit Wunsch“, Sprachen und Wochenarbeitszeiten.
/// Gespeichert wird mit der Leiste der Karte; ausgeschiedene Personen sind nur lesbar.
/// </summary>
public sealed partial class PersonDetailsViewModel : LocalizedViewModel
{
    public const string NameField = "name";

    /// <summary>Die Namen der Palettenfarben im Katalog, nach dem Schlüssel aus <see cref="PersonColors.Palette"/>.</summary>
    private static readonly Dictionary<string, string> ColorNameKeys = new()
    {
        ["fir"] = TextKeys.Keys.Person.Color.Name.Fir,
        ["moss"] = TextKeys.Keys.Person.Color.Name.Moss,
        ["reed"] = TextKeys.Keys.Person.Color.Name.Reed,
        ["caramel"] = TextKeys.Keys.Person.Color.Name.Caramel,
        ["brick"] = TextKeys.Keys.Person.Color.Name.Brick,
        ["wine"] = TextKeys.Keys.Person.Color.Name.Wine,
        ["slate"] = TextKeys.Keys.Person.Color.Name.Slate,
        ["azure"] = TextKeys.Keys.Person.Color.Name.Azure,
        ["cobalt"] = TextKeys.Keys.Person.Color.Name.Cobalt,
        ["lilac"] = TextKeys.Keys.Person.Color.Name.Lilac,
        ["plum"] = TextKeys.Keys.Person.Color.Name.Plum,
        ["orchid"] = TextKeys.Keys.Person.Color.Name.Orchid,
    };

    private static readonly string[] Inputs = [nameof(Name), nameof(PreferredName), nameof(Color), nameof(Gender)];

    private readonly IReadOnlyList<Choice> _locations;
    private readonly Action _changed;
    private readonly string _newPersonColor;
    private bool _applying;

    /// <param name="team">Die Personen im Team (ohne Ausgeschiedene): wer außer dieser Person welche Farbe hat, und welche Farbe eine neue Person bekommt.</param>
    public PersonDetailsViewModel(EmployeeDto? employee, IReadOnlyList<LocationDto> locations, Action changed, bool isReadOnly = false, ITranslator? translator = null,
        IReadOnlyList<EmployeeDto>? team = null)
        : base(translator, nameof(FreeDaysText), nameof(ColorName), nameof(ColorFieldName), nameof(ColorInfoDetail), nameof(PreviewLabel), nameof(CustomColorWarning))
    {
        _locations = [.. locations.Select(l => new Choice(l.Id, l.Name))];
        _changed = changed;
        IsReadOnly = isReadOnly;
        var others = (team ?? []).Where(e => e.Id != employee?.Id).ToList();
        _newPersonColor = PersonColors.NextFor(others.Select(e => e.Color));
        ColorOptions = [.. PersonColors.Palette.Select(c => new PersonColorOption(c.Code, T(ColorNameKeys[c.Key]),
            [.. others.Where(e => PersonColors.Same(e.Color, c.Code))], Translator))];
        Apply(employee);
    }

    public bool IsReadOnly { get; }

    public bool IsEditable => !IsReadOnly;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewInitials))]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial string? NameError { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewInitials))]
    public partial string PreferredName { get; set; } = "";

    /// <summary>Der gespeicherte Farbcode: eine Farbe der Palette oder eine eigene (<c>#rrggbb</c>).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCustomColor), nameof(ColorName), nameof(ColorFieldName), nameof(ColorInfoName), nameof(ColorInfoDetail), nameof(PreviewColor),
        nameof(PreviewLabel), nameof(CustomColorWarning))]
    public partial string Color { get; set; } = "";

    /// <summary>Die zwölf Farben der Palette in fester Reihenfolge (Raster 6 × 2).</summary>
    public IReadOnlyList<PersonColorOption> ColorOptions { get; }

    /// <summary>Die Farbe unter Zeiger oder Fokus in der Aufklappfläche; Hinweiszeile und Vorschau folgen ihr, gewählt ist sie damit nicht.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ColorInfoName), nameof(ColorInfoDetail), nameof(PreviewColor), nameof(PreviewLabel))]
    public partial PersonColorOption? PreviewedColor { get; set; }

    /// <summary>
    /// Der Text im Feld „Eigene Farbe“; übernommen wird er mit Enter (<see cref="ApplyCustomColorCommand"/>) oder beim Verlassen der Aufklappfläche
    /// (<see cref="CloseColorChoice"/>).
    /// </summary>
    [ObservableProperty]
    public partial string CustomColor { get; set; } = "";

    [ObservableProperty]
    public partial string? CustomColorError { get; private set; }

    private PersonColorOption? SelectedColor => ColorOptions.FirstOrDefault(o => o.IsSelected);

    /// <summary>Eine Farbe außerhalb der Palette bleibt, wie sie gespeichert ist, und steht als „Eigene Farbe“ im Feld.</summary>
    public bool IsCustomColor => SelectedColor is null;

    public string ColorName => SelectedColor?.Name ?? T(TextKeys.Keys.Person.Color.Custom);

    /// <summary>Für die Sprachausgabe: „Farbe im Kalender, Tanne“.</summary>
    public string ColorFieldName => T(TextKeys.Keys.Person.Color.FieldName, new { color = ColorName });

    /// <summary>Zeile unter dem Raster, halbfett: der Name der Farbe unter Zeiger oder Fokus, sonst der gewählten.</summary>
    public string ColorInfoName => (PreviewedColor ?? SelectedColor)?.Name ?? "";

    /// <summary>Dahinter: wer die Farbe schon hat; ohne Farbe der Palette der Satz „Keine Farbe der Palette gewählt.“.</summary>
    public string ColorInfoDetail => (PreviewedColor ?? SelectedColor) switch
    {
        null => T(TextKeys.Keys.Person.Color.NoneChosen),
        { IsTaken: true } taken => " · " + T(TextKeys.Keys.Person.Color.TakenBy, new { people = taken.PeopleText }),
        _ => "",
    };

    /// <summary>Die Farbe der Vorschau (Initialenkreis und Termin).</summary>
    public string PreviewColor => PreviewedColor?.Code ?? Color;

    public string PreviewLabel => (PreviewedColor ?? SelectedColor) is { } color
        ? T(TextKeys.Keys.Person.Color.PreviewWith, new { color = color.Name })
        : T(TextKeys.Keys.Person.Color.PreviewCustom);

    /// <summary>Die Initialen im Kreis der Vorschau, wie im Kalender aus dem Namen im Haus, sonst aus dem vollständigen Namen.</summary>
    public string PreviewInitials => DayLayout.Initials(PreferredName.Trim().Length > 0 ? PreferredName : Name);

    /// <summary>Warnung am Feld „Eigene Farbe“: weiße Initialen erreichen auf der Farbe keine 4,5 : 1. Gespeichert wird trotzdem.</summary>
    public string? CustomColorWarning => IsCustomColor && PersonColors.ContrastToWhite(Color) is { } ratio && ratio < PersonColors.MinimumContrast
        ? T(TextKeys.Keys.Person.Color.LowContrast, new { ratio = (Math.Floor(ratio * 10) / 10).ToString("0.0", DisplayFormats.Current.ThreadCulture) })
        : null;

    public IReadOnlyList<PersonGenderChoice> Genders => field ??= PersonGenderChoice.For(Translator);

    private IReadOnlyList<WorkDayChoice> WorkDays => field ??= WorkDayChoice.For(Translator);

    [ObservableProperty]
    public partial PersonGenderChoice Gender { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<LanguageOption> Languages { get; private set; } = [];

    public ObservableCollection<WorkingHoursRow> WorkingHours { get; } = [];

    public bool HasWorkingHours => WorkingHours.Count > 0;

    /// <summary>„Frei: Montag, Sonntag“ unter den Zeilen: die Wochentage ohne Arbeitszeit; leer, wenn jeder Tag eine hat.</summary>
    public string FreeDaysText
    {
        get
        {
            var worked = WorkingHours.Select(h => h.Day.Day).ToHashSet();
            var free = WorkDays.Where(d => !worked.Contains(d.Day)).Select(d => d.Label).ToList();
            return free.Count == 0 ? "" : T(TextKeys.Keys.Person.Details.FreeDays, new { days = string.Join(", ", free) });
        }
    }

    /// <summary>Ohne Standort lässt sich keine Arbeitszeit erfassen (wie im Web).</summary>
    public bool CanAddHours => IsEditable && _locations.Count > 0;

    /// <summary>Das Feld, das den Fokus bekommen soll; die Ansicht setzt ihn und leert die Angabe.</summary>
    [ObservableProperty]
    public partial string? FocusTarget { get; set; }

    /// <summary>Pflichtfeld vor dem Speichern; die übrigen Regeln prüft die API.</summary>
    public bool Check()
    {
        if (Name.Trim().Length > 0)
        {
            return true;
        }

        NameError = T(TextKeys.Keys.Person.Details.NameError);
        FocusTarget = NameField;
        return false;
    }

    /// <summary>Was zusammen mit den Qualifikationen gespeichert wird.</summary>
    public EmployeeInput ToInput(IReadOnlyList<Guid> qualificationIds) => new(
        Name.Trim(), Color.Trim(), qualificationIds, [.. WorkingHours.Select(h => h.ToDto())],
        [.. Languages.Where(l => l.IsSelected).Select(l => l.Code)], Gender.Gender, PreferredName.Trim().Length == 0 ? null : PreferredName.Trim());

    public string State() => JsonSerializer.Serialize(ToInput([]), ApiJson.Options);

    /// <summary>Setzt alle Felder auf <paramref name="employee"/> (leer: Vorgaben einer neuen Person).</summary>
    public void Apply(EmployeeDto? employee)
    {
        _applying = true;
        Name = employee?.DisplayName ?? "";
        PreferredName = employee?.PreferredName ?? "";
        Color = employee?.Color ?? _newPersonColor;
        ResetColorChoice();
        Gender = Genders.First(g => g.Gender == employee?.Gender);
        var languages = employee?.Languages ?? [];
        Languages = [.. GuestLanguages.Codes.Select(code => new LanguageOption(code, GuestLanguageNames.Name(Translator, code) ?? code, languages.Contains(code), Changed))];
        WorkingHours.Clear();
        foreach (var hours in employee?.WorkingHours ?? [])
        {
            WorkingHours.Add(new WorkingHoursRow(hours, _locations, Changed, Remove, Translator));
        }

        NameError = null;
        _applying = false;
        OnPropertyChanged(nameof(HasWorkingHours));
        OnPropertyChanged(nameof(FreeDaysText));
    }

    /// <summary>Wählt eine Farbe der Palette (Klick oder Enter im Raster); ein Text im Feld „Eigene Farbe“ gilt dann nicht mehr.</summary>
    [RelayCommand]
    private void SelectColor(PersonColorOption option)
    {
        Color = option.Code;
        ResetColorChoice();
    }

    /// <summary>Enter im Feld „Eigene Farbe“: übernimmt einen Farbcode der Form <c>#rrggbb</c>; ein Code der Palette wählt deren Farbe.</summary>
    [RelayCommand]
    private void ApplyCustomColor()
    {
        var code = CustomColor.Trim();
        if (!HexColor().IsMatch(code))
        {
            CustomColorError = T(TextKeys.Keys.Person.Color.InvalidCode);
            return;
        }

        Color = code;
        ResetColorChoice();
    }

    /// <summary>Beim Öffnen der Aufklappfläche und bei Esc: nichts ist vorgemerkt, im Feld „Eigene Farbe“ steht nur eine eigene Farbe.</summary>
    public void ResetColorChoice()
    {
        PreviewedColor = null;
        CustomColor = IsCustomColor ? Color : "";
        CustomColorError = null;
    }

    /// <summary>
    /// Beim Verlassen der Aufklappfläche (Klick daneben, Tab hinaus): ein gültiger Farbcode im Feld „Eigene Farbe“ gilt wie mit Enter,
    /// ein anderer Text wird ohne Fehlertext verworfen.
    /// </summary>
    public void CloseColorChoice()
    {
        if (HexColor().IsMatch(CustomColor.Trim()))
        {
            Color = CustomColor.Trim();
        }

        ResetColorChoice();
    }

    partial void OnColorChanged(string value)
    {
        foreach (var option in ColorOptions)
        {
            option.IsSelected = PersonColors.Same(option.Code, value);
        }
    }

    partial void OnCustomColorChanged(string value) => CustomColorError = null;

    [RelayCommand]
    private void AddHours()
    {
        var last = WorkingHours.Count > 0 ? WorkingHours[^1] : null;
        var taken = WorkingHours.Select(h => h.Day.Day).ToHashSet();
        var start = last is null ? 0 : WorkDays.ToList().FindIndex(d => d.Day == last.Day.Day) + 1;
        var day = Enumerable.Range(start, WorkDays.Count).Select(i => WorkDays[i % WorkDays.Count]).FirstOrDefault(d => !taken.Contains(d.Day))
            ?? WorkDays[0];
        var location = last?.Location?.Id ?? _locations[0].Id ?? Guid.Empty;
        WorkingHours.Add(new WorkingHoursRow(new WorkingHours(location, day.Day, last?.Start ?? new(9, 0), last?.End ?? new(17, 0)), _locations, Changed, Remove, Translator));
        Changed();
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (_applying || e.PropertyName is not { } name || !Inputs.Contains(name))
        {
            return;
        }

        if (name == nameof(Name))
        {
            NameError = null;
        }

        Changed();
    }

    private void Remove(WorkingHoursRow row)
    {
        WorkingHours.Remove(row);
        Changed();
    }

    private void Changed()
    {
        OnPropertyChanged(nameof(HasWorkingHours));
        OnPropertyChanged(nameof(FreeDaysText));
        if (!_applying)
        {
            _changed();
        }
    }

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColor();
}
