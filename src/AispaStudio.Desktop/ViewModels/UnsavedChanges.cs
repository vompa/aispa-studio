using AispaStudio.Desktop.Localization;
namespace AispaStudio.Desktop.ViewModels;

/// <summary>Eine Maske der Verwaltung mit Speichern und Verwerfen (R05 Slice 93): was die Rückfrage beim Verlassen braucht.</summary>
public interface IEditableArea
{
    /// <summary>Name der Maske in der Rückfrage, z. B. „Firmendaten“.</summary>
    string Title { get; }

    bool HasUnsavedChanges { get; }

    /// <summary>Speichert; false, wenn es nicht ging (Fehler am Feld oder von der API), dann bleibt die Maske offen.</summary>
    Task<bool> SaveChangesAsync();

    /// <summary>Setzt alle Felder auf den gespeicherten Stand.</summary>
    void Discard();

    /// <summary>Das gerade laufende Speichern; sonst null. Wer die Maske verlässt, wartet es ab, statt nach dem Speichern zu fragen (T-502).</summary>
    Task<bool>? RunningSave => null;
}

/// <summary>
/// Rückfrage beim Verlassen einer Maske mit ungespeicherten Änderungen (Design-Brief 5.27, docs/gestaltung/meldungen.md): „Änderungen speichern?“ mit
/// Speichern (primär, Anfangsfokus), Verwerfen und Abbrechen. Gilt für jeden Weg aus der Maske: Navigation, Sprünge aus Kalender und Assistent, Bereichswechsel.
/// </summary>
public static class UnsavedChanges
{
    /// <summary>
    /// true, wenn die Maske verlassen werden darf: nichts geändert, gespeichert oder verworfen; false bei „Abbrechen“ oder wenn Speichern scheitert. Wo nicht gespeichert, sondern z. B.
    /// gebucht wird, ersetzen <paramref name="title"/> und <paramref name="message"/> Frage und Folge. Läuft schon ein Speichern (<see cref="IEditableArea.RunningSave"/>), wird nicht
    /// gefragt, sondern sein Ergebnis abgewartet.
    /// </summary>
    public static async Task<bool> ConfirmLeaveAsync(IConfirmDialogs? dialogs, IEditableArea area, ITranslator? translator = null, string? saveText = null, bool focusCancel = false,
        string? title = null, string? message = null)
    {
        if (area.RunningSave is { } saving && !await saving.ConfigureAwait(true))
        {
            return false;
        }

        if (!area.HasUnsavedChanges || dialogs is null)
        {
            return true;
        }

        var text = translator ?? Translations.German;
        var answer = await dialogs.AskAsync(new ConfirmRequest(
            title ?? text.Translate(TextKeys.Keys.Confirm.Unsaved.Title), message ?? text.Translate(TextKeys.Keys.Confirm.Unsaved.Message, new { area = area.Title }),
            saveText ?? text.Translate(TextKeys.Keys.Common.Action.Save), IsDestructive: false, AlternativeText: text.Translate(TextKeys.Keys.Common.Action.Discard), FocusCancel: focusCancel)).ConfigureAwait(true);
        switch (answer.Choice)
        {
            case ConfirmChoice.Confirmed:
                return await area.SaveChangesAsync().ConfigureAwait(true);
            case ConfirmChoice.Alternative:
                area.Discard();
                return true;
            default:
                return false;
        }
    }
}
