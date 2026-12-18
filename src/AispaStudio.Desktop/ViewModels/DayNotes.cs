using System.Windows.Input;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Was die Gruppe „Notizen heute“ der Seitenleiste „Meldungen“ mit den Tagesnotizen tun kann; der Kalender führt es aus. Jede Funktion
/// liefert null bei Erfolg, sonst den Fehlertext für das Feld. Ohne Buchungsrecht gibt es keine <see cref="DayNoteActions"/>.
/// </summary>
public sealed record DayNoteActions(
    Func<string, Task<string?>> Add,
    Func<CalendarNoteDto, string, Task<string?>> Change,
    Func<CalendarNoteDto, Task> Toggle,
    Func<CalendarNoteDto, Task> Delete);

/// <summary>Eine Tagesnotiz ohne Uhrzeit in der Gruppe „Notizen heute“: Haken, Text, Ändern und Löschen (mit Rückfrage).</summary>
public sealed class DayNoteRow(CalendarNoteDto note, ITranslator? translator = null)
{
    /// <summary>Wie viele Zeichen der Name der Knöpfe (für Screenreader) vom Text nennt.</summary>
    private const int NameLength = 40;

    public CalendarNoteDto Note { get; } = note;

    public string Text => Note.Text;

    public bool IsDone => Note.Done;

    public ICommand? ToggleCommand { get; init; }

    public ICommand? EditCommand { get; init; }

    public ICommand? DeleteCommand { get; init; }

    /// <summary>Ändern, Löschen und Abhaken gibt es nur mit Buchungsrecht.</summary>
    public bool CanChange => ToggleCommand is not null;

    private string Named(string key) => (translator ?? Translations.German).Translate(key, new { text = Short });

    private string Short => Text.Length <= NameLength ? Text : $"{Text[..NameLength].TrimEnd()} …";

    public string ToggleName => Named(TextKeys.Keys.Calendar.DayNote.ToggleName);

    public string EditName => Named(TextKeys.Keys.Calendar.DayNote.EditName);

    public string DeleteName => Named(TextKeys.Keys.Calendar.DayNote.DeleteName);
}
