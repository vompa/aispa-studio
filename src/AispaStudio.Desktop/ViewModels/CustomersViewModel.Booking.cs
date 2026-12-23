using System.Collections.ObjectModel;
using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Wochentag zum An- und Abwählen in den Buchungsvorlieben.</summary>
public sealed partial class WeekdayChoice(DayOfWeek day, string label) : ObservableObject
{
    public DayOfWeek Day { get; } = day;

    public string Label { get; } = label;

    [ObservableProperty]
    public partial bool IsChecked { get; set; }
}

/// <summary>Auswahl der Therapeut:in; <c>Id</c> null heißt „keine Vorliebe“.</summary>
public sealed record EmployeeChoice(Guid? Id, string Label)
{
    public override string ToString() => Label;
}

// ---------- Buchungsvorlieben: feste oder bevorzugte Therapeut:in, Wunschtage und -zeiten ----------
public partial class CustomersViewModel
{
    private Dictionary<Guid, string>? _employeeNames;

    public ObservableCollection<EmployeeChoice> EmployeeChoices { get; } = [];

    public ObservableCollection<WeekdayChoice> Weekdays => field ??= CreateWeekdays();

    /// <summary>Die Wochentage Montag bis Sonntag; jedes An- und Abwählen prüft „Speichern“ neu.</summary>
    private ObservableCollection<WeekdayChoice> CreateWeekdays()
    {
        var days = new ObservableCollection<WeekdayChoice>(
            new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday }
                .Select(d => new WeekdayChoice(d, CultureInfo.GetCultureInfo("de-AT").DateTimeFormat.GetAbbreviatedDayName(d).TrimEnd('.'))));
        foreach (var day in days)
        {
            day.PropertyChanged += (_, _) => SaveBookingCommand.NotifyCanExecuteChanged();
        }

        return days;
    }

    public string BookingText =>
        DayLayout.BookingPreferenceText(Selected?.Booking, PreferredPersonName, Translator)
        ?? "";

    /// <summary>
    /// Name der bevorzugten Person. Steht sie nicht in der Liste der aktiven Personen, kommt der Name aus den Kennzahlen der Karte,
    /// mit dem Zusatz, dass sie nicht mehr im Team ist; ohne geladene Liste bleibt der Zusatz weg.
    /// </summary>
    private string? PreferredPersonName(Guid id) =>
        _employeeNames?.GetValueOrDefault(id) is { } active ? active
        : Insights?.PreferredEmployeeName is not { } name ? null
        : _employeeNames is null ? name
        : T(TextKeys.Keys.Customers.View.BookingPersonLeft, new { name });

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditingAny))]
    public partial bool IsEditingBooking { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSuggestion))]
    public partial CustomerPreferenceSuggestion? Suggestion { get; private set; }

    public bool HasSuggestion => Suggestion?.Text is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanBeFixed))]
    [NotifyCanExecuteChangedFor(nameof(SaveBookingCommand))]
    public partial EmployeeChoice? BookingEmployee { get; set; }

    public bool CanBeFixed => BookingEmployee?.Id is not null;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveBookingCommand))]
    public partial bool BookingFixed { get; set; }

    /// <summary>Wunsch „Therapeutin“ oder „Therapeut“.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveBookingCommand))]
    public partial GenderChoice BookingGender { get; set; } = GenderChoice.For(translator)[0];

    public IReadOnlyList<GenderChoice> BookingGenders => field ??= GenderChoice.For(Translator);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveBookingCommand))]
    public partial string BookingFrom { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveBookingCommand))]
    public partial string BookingUntil { get; set; } = "";

    /// <summary>Die Eingabe zum Vergleich mit dem gespeicherten Stand; Wochentage als Text, Zeiten gelesen („9“ wie „09:00“).</summary>
    private sealed record BookingValues(Guid? EmployeeId, bool Fixed, string Days, string From, string Until, TherapistGender? Gender);

    /// <summary>Die gespeicherten Vorlieben, so wie das Formular sie zeigt; null, solange nichts geöffnet wurde.</summary>
    private BookingValues? _savedBooking;

    private bool HasBookingChanges => _savedBooking is not null && EnteredBooking() != _savedBooking;

    private BookingValues EnteredBooking()
    {
        // Eine unlesbare Zeit zählt als Änderung, damit der Klick den Fehler am Feld meldet.
        static string Time(string text) => TryTime(text, out var value) ? value?.ToString("HH:mm", CultureInfo.InvariantCulture) ?? "" : text;
        return new(BookingEmployee?.Id, BookingFixed && BookingEmployee?.Id is not null, string.Join(',', Weekdays.Where(d => d.IsChecked).Select(d => d.Day)),
            Time(BookingFrom), Time(BookingUntil), BookingGender.Value);
    }

    /// <summary>Merkt den gerade eingefüllten gespeicherten Stand.</summary>
    private void RememberBooking()
    {
        _savedBooking = EnteredBooking();
        SaveBookingCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Namen der Zeitfelder für <see cref="FocusTarget"/>: das erste ungültige Feld bekommt nach „Speichern“ den Fokus.</summary>
    public const string BookingFromField = "BookingFromBox";

    public const string BookingUntilField = "BookingUntilBox";

    /// <summary>Fehler an den Zeitfeldern (masken.md, R8); jeder verschwindet mit der nächsten Eingabe im Feld.</summary>
    [ObservableProperty]
    public partial string? BookingFromError { get; private set; }

    [ObservableProperty]
    public partial string? BookingUntilError { get; private set; }

    partial void OnBookingFromChanged(string value) => BookingFromError = null;

    partial void OnBookingUntilChanged(string value) => BookingUntilError = null;

    partial void OnBookingEmployeeChanged(EmployeeChoice? value)
    {
        if (value?.Id is null)
        {
            BookingFixed = false;
        }
    }

    private Task<string?> _employeeLoad = Task.FromResult<string?>(null);

    /// <summary>
    /// Lädt die Therapeut:innen beim ersten Mal und mit <paramref name="refresh"/> erneut; wer währenddessen kommt, wartet auf denselben
    /// Abruf. Ein zweiter Abruf würde die Auswahl später neu aufbauen und dabei die Wahl in der offenen Karte leeren; neu geladen wird
    /// deshalb nur, bevor das Formular aufgeht. Scheitert der Abruf, bleibt die alte Liste. Liefert die Fehlermeldung eines gescheiterten Abrufs.
    /// </summary>
    private Task<string?> LoadEmployeesAsync(bool refresh = false)
    {
        if ((refresh || _employeeNames is null) && _employeeLoad.IsCompleted)
        {
            _employeeLoad = FetchEmployeesAsync();
        }

        return _employeeLoad;
    }

    private async Task<string?> FetchEmployeesAsync()
    {
        var result = await api.GetAsync<List<EmployeeDto>>("api/employees").ConfigureAwait(true);
        if (result.Value is not { } employees)
        {
            return result.Error;
        }

        EmployeeChoices.Clear();
        EmployeeChoices.Add(new EmployeeChoice(null, T(TextKeys.Keys.Customers.View.EmployeeChoiceLabel)));
        foreach (var e in employees.OrderBy(e => e.InHouseName(), StringComparer.CurrentCulture))
        {
            EmployeeChoices.Add(new EmployeeChoice(e.Id, e.InHouseName()));
        }

        // Erst jetzt gilt die Liste als geladen: Scheitert das Füllen, versucht es der nächste Aufruf erneut.
        _employeeNames = employees.ToDictionary(e => e.Id, e => e.InHouseName());
        OnPropertyChanged(nameof(BookingText));
        return null;
    }

    /// <summary>Vorschlag aus den bisherigen Besuchen, z. B. „4 von 5 Besuchen bei Lena · meist Dienstag“.</summary>
    private async Task LoadSuggestionAsync(CustomerDto customer, int version)
    {
        await LoadEmployeesAsync().ConfigureAwait(true);
        var result = await api.GetAsync<CustomerPreferenceSuggestion>($"api/customers/{customer.Id}/booking-preferences/suggestion").ConfigureAwait(true);
        if (version == _detailVersion)
        {
            Suggestion = result.Value;
        }
    }

    [RelayCommand]
    private async Task EditBookingAsync()
    {
        if (!await PrepareBookingFormAsync().ConfigureAwait(true))
        {
            return;
        }

        Fill(Selected?.Booking);
        RememberBooking();
        IsEditingBooking = true;
    }

    /// <summary>Übernimmt den Vorschlag ins Formular; gespeichert wird erst mit „Speichern“.</summary>
    [RelayCommand]
    private async Task TakeSuggestionAsync()
    {
        if (Suggestion is not { } s || !await PrepareBookingFormAsync().ConfigureAwait(true))
        {
            return;
        }

        // Zwischen Vorschlag und Übernahme kann die Person ausgeschieden sein; nur eine wählbare ersetzt die gespeicherte.
        var suggested = s.EmployeeId is { } id && _employeeNames!.ContainsKey(id) ? s.EmployeeId : null;
        Fill(Selected?.Booking);
        RememberBooking();
        Fill(new CustomerBookingPreferences(
            suggested ?? Selected?.Booking?.EmployeeId,
            Selected?.Booking?.EmployeeFixed ?? false,
            s.Weekday is { } day ? [day] : Selected?.Booking?.Weekdays,
            s.From ?? Selected?.Booking?.From,
            s.Until ?? Selected?.Booking?.Until,
            Selected?.Booking?.Gender));
        IsEditingBooking = true;
    }

    /// <summary>
    /// Schließt die anderen Karten und lädt die Auswahl; false, wenn inzwischen eine andere Karte geöffnet wurde oder die Auswahl fehlt.
    /// Ohne Auswahl stünde im Formular keine Person, und „Speichern“ würde die gespeicherte löschen.
    /// </summary>
    private async Task<bool> PrepareBookingFormAsync()
    {
        CloseEditors();
        var generation = _editorGeneration;
        var error = await LoadEmployeesAsync(refresh: true).ConfigureAwait(true);
        if (generation != _editorGeneration)
        {
            return false;
        }

        // Eine schon stehende Meldung bleibt; nur ein gescheiterter Abruf ersetzt sie. Gelingt der Abruf wieder, geht nur seine eigene Meldung weg (Handtest T-213).
        if (error is not null)
        {
            Error = _employeeLoadError = error;
        }
        else if (_employeeLoadError is not null)
        {
            Error = Error == _employeeLoadError ? null : Error;
            _employeeLoadError = null;
        }

        return _employeeNames is not null;
    }

    /// <summary>Die Meldung des zuletzt gescheiterten Abrufs der Personen, solange sie noch nicht durch einen gelungenen erledigt ist.</summary>
    private string? _employeeLoadError;

    /// <summary>Ersatzeintrag für eine gespeicherte Person, die nicht in der Auswahl steht; gilt nur für das zuletzt gefüllte Formular.</summary>
    private EmployeeChoice? _keptChoice;

    /// <summary>
    /// Der Eintrag zur gespeicherten Person. Fehlt sie in der Auswahl (z. B. nicht mehr aktiv), kommt sie als Ersatzeintrag dazu,
    /// damit „Speichern“ sie behält.
    /// </summary>
    private EmployeeChoice ChoiceFor(Guid? employeeId)
    {
        if (_keptChoice is not null)
        {
            EmployeeChoices.Remove(_keptChoice);
            _keptChoice = null;
        }

        if (EmployeeChoices.FirstOrDefault(c => c.Id == employeeId) is { } choice)
        {
            return choice;
        }

        _keptChoice = new EmployeeChoice(employeeId, Insights?.PreferredEmployeeName ?? T(TextKeys.Keys.Customers.View.EmployeeChoiceKept));
        EmployeeChoices.Add(_keptChoice);
        return _keptChoice;
    }

    private void Fill(CustomerBookingPreferences? p)
    {
        BookingEmployee = ChoiceFor(p?.EmployeeId);
        BookingFixed = p?.EmployeeFixed == true && p.EmployeeId is not null;
        BookingGender = BookingGenders.First(g => g.Value == p?.Gender);
        foreach (var day in Weekdays)
        {
            day.IsChecked = p?.Weekdays?.Contains(day.Day) == true;
        }

        BookingFrom = p?.From?.ToString("HH:mm", CultureInfo.InvariantCulture) ?? "";
        BookingUntil = p?.Until?.ToString("HH:mm", CultureInfo.InvariantCulture) ?? "";
        BookingFromError = BookingUntilError = null;
    }

    [RelayCommand]
    private void CancelBooking() => IsEditingBooking = false;

    /// <summary>Leer ist erlaubt (keine Angabe), sonst muss die Uhrzeit lesbar sein.</summary>
    private static bool TryTime(string text, out TimeOnly? value)
    {
        var result = TimeInputParser.Parse(text);
        value = result.Value;
        return result.IsValid;
    }

    [RelayCommand(CanExecute = nameof(HasBookingChanges))]
    private Task SaveBookingAsync()
    {
        var fromValid = TryTime(BookingFrom, out var from);
        var untilValid = TryTime(BookingUntil, out var until);
        BookingFromError = fromValid ? null : TimeInputParser.Parse(BookingFrom).Error;
        BookingUntilError = !untilValid ? TimeInputParser.Parse(BookingUntil).Error
            : from is { } start && until is { } end && start >= end ? TimeInputParser.EndBeforeStartError : null;
        if (BookingFromError is not null || BookingUntilError is not null)
        {
            FocusTarget = BookingFromError is not null ? BookingFromField : BookingUntilField;
            return Task.CompletedTask;
        }

        var days = Weekdays.Where(d => d.IsChecked).Select(d => d.Day).ToList();
        return StoreBookingAsync(new CustomerBookingPreferences(BookingEmployee?.Id, BookingFixed && BookingEmployee?.Id is not null,
            days.Count == 0 ? null : days, from, until, BookingGender.Value));
    }

    /// <summary>„Entfernen“ fragt nach (Rückfragedialog, Design-Brief 5.27).</summary>
    [RelayCommand]
    private async Task AskRemoveBookingAsync()
    {
        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Customers.View.Text3),
            T(TextKeys.Keys.Customers.View.Text4), "Entfernen")).ConfigureAwait(true);
        if (answer.IsConfirmed)
        {
            await RemoveBookingAsync().ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private Task RemoveBookingAsync() => StoreBookingAsync(new CustomerBookingPreferences());

    private async Task StoreBookingAsync(CustomerBookingPreferences preferences)
    {
        if (Selected is not { } customer)
        {
            return;
        }

        var result = await api.PutAsync<CustomerDto>($"api/customers/{customer.Id}/booking-preferences", preferences).ConfigureAwait(true);
        if (result.Value is not { } updated)
        {
            Error = result.Error;
            return;
        }

        Error = null;
        IsEditingBooking = false;
        // Der Name aus den Kennzahlen gehört zur bisherigen Person; nach einem Wechsel wäre er der falsche.
        if (Insights is { PreferredEmployeeName: not null } insights && updated.Booking?.EmployeeId != customer.Booking?.EmployeeId)
        {
            Insights = insights with { PreferredEmployeeName = null };
        }

        Replace(customer, updated);
    }
}
