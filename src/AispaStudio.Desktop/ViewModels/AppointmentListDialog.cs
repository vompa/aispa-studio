using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Rückfrage „Terminliste exportieren?“ (Export/Import, Aufgabe C): Zeitraum Von/Bis, vorbelegt mit der gezeigten Woche, und das Format Excel oder CSV. „Exportieren“ prüft den
/// Zeitraum (Ende nicht vor Beginn, höchstens ein Jahr) und schließt erst dann; der Kalender holt danach die Datei.
/// </summary>
public sealed partial class AppointmentListDialogViewModel : ConfirmDialogViewModel
{
    /// <summary>Längster Zeitraum, wie ihn auch der Server annimmt.</summary>
    private const int MaxDays = 366;

    private readonly ITranslator _translator;

    public AppointmentListDialogViewModel(string locationName, DateOnly from, DateOnly until, Action<ConfirmResult> answer, ITranslator? translator = null)
        : base(Question(locationName, translator ?? Translations.German), answer)
    {
        _translator = translator ?? Translations.German;
        From = from;
        Until = until;
    }

    /// <summary>Fehler am Feld „Bis“; Ändern eines Datums nimmt ihn weg.</summary>
    [ObservableProperty]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    public partial DateOnly? From { get; set; }

    [ObservableProperty]
    public partial DateOnly? Until { get; set; }

    /// <summary>Excel (Standard) oder CSV.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCsv))]
    public partial bool IsExcel { get; set; } = true;

    public bool IsCsv
    {
        get => !IsExcel;
        set => IsExcel = !value;
    }

    public string Format => IsExcel ? "xlsx" : "csv";

    /// <summary>Hinweis zum Zeitraum oder null.</summary>
    public static string? RangeError(DateOnly? from, DateOnly? until, ITranslator? translator = null)
    {
        var key = (from, until) switch
        {
            ({ } f, { } u) when u < f => TextKeys.Keys.Calendar.AppointmentList.EndBeforeStart,
            ({ } f, { } u) when u.DayNumber - f.DayNumber >= MaxDays => TextKeys.Keys.Calendar.AppointmentList.TooLong,
            ({ }, { }) => null,
            _ => TextKeys.Keys.Calendar.AppointmentList.MissingRange,
        };
        return key is null ? null : (translator ?? Translations.German).Translate(key);
    }

    private static ConfirmRequest Question(string locationName, ITranslator translator) => new(
        translator.Translate(TextKeys.Keys.Calendar.AppointmentList.Title),
        translator.Translate(TextKeys.Keys.Calendar.AppointmentList.Message, new { location = locationName }),
        translator.Translate(TextKeys.Keys.Calendar.AppointmentList.Confirm), IsDestructive: false);

    partial void OnFromChanged(DateOnly? value) => Error = null;

    partial void OnUntilChanged(DateOnly? value) => Error = null;

    [RelayCommand]
    private void Export()
    {
        Error = RangeError(From, Until, _translator);
        if (Error is null)
        {
            Answer(new ConfirmResult(ConfirmChoice.Confirmed));
        }
    }
}
