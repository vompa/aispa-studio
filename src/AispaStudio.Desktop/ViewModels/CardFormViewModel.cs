using System.ComponentModel;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Grundlage der Abschnitte der Personenkarte, deren Formular als Seitenleiste steht (T-212): „Zuständigkeiten“, „Personalakte“, „Regelungen und Vollmachten“. Die Leiste
/// schließt mit Kreuz oder Esc, mit eigenen Eingaben erst nach der Rückfrage; vor dem Öffnen macht die Karte rechts Platz (<see cref="BeforeOpen"/>).
/// </summary>
public abstract class CardFormViewModel(TeamContext context, params string[] languageDependent) : LocalizedViewModel(context.Translator, languageDependent), IEditableArea
{
    private readonly SynchronizationContext? _ui = SynchronizationContext.Current;
    private bool _dismissed;

    /// <summary>Die Seitenleiste des Formulars steht offen. Das Kreuz und Esc setzen den Wert aus der Ansicht auf falsch; mit eigenen Eingaben wird dann erst gefragt.</summary>
    public bool IsFormOpen
    {
        get => HasForm && !_dismissed;
        set
        {
            if (value || !IsFormOpen)
            {
                return;
            }

            if (!HasUnsavedChanges)
            {
                Discard();
                return;
            }

            // Die Leiste ist schon zu: sie öffnet wieder, dann wird gefragt (Muster „Tag der Zeiten“).
            _dismissed = true;
            OnPropertyChanged();
            OnUi(() =>
            {
                _dismissed = false;
                OnPropertyChanged(nameof(IsFormOpen));
                _ = TryCloseAsync();
            });
        }
    }

    /// <summary>Ein Formular ist offen, auch wenn sein Bereich gerade nicht gewählt ist.</summary>
    public abstract bool HasForm { get; }

    /// <summary>Überschrift des Formulars, zugleich der Name in der Rückfrage.</summary>
    public abstract string Title { get; }

    public abstract bool HasUnsavedChanges { get; }

    /// <summary>Die Karte macht rechts Platz, bevor ein Formular öffnet; false: es bleibt zu.</summary>
    public Func<Task<bool>>? BeforeOpen { get; set; }

    /// <summary>Die Ansicht der Leiste setzt den Fokus: zu Beginn auf das erste Feld, nach einer Prüfung auf das erste ungültige.</summary>
    public event Action<string>? FocusRequested;

    public abstract Task<bool> SaveChangesAsync();

    public abstract void Discard();

    /// <summary>Schließt das Formular, mit ungespeicherten Eingaben nach der Rückfrage; false, wenn es offen bleibt.</summary>
    public async Task<bool> TryCloseAsync()
    {
        if (!await UnsavedChanges.ConfirmLeaveAsync(context.Dialogs, this).ConfigureAwait(true))
        {
            return false;
        }

        Discard();
        return true;
    }

    protected async Task OpenFormAsync(Action open)
    {
        if (BeforeOpen is { } makeRoom && !await makeRoom().ConfigureAwait(true))
        {
            return;
        }

        open();
    }

    protected void RequestFocus(string field) => FocusRequested?.Invoke(field);

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(HasForm))
        {
            OnPropertyChanged(nameof(IsFormOpen));
        }
    }

    /// <summary>Nach dem laufenden Ereignis der Ansicht; ohne Oberfläche sofort.</summary>
    private void OnUi(Action action)
    {
        if (_ui is null)
        {
            action();
        }
        else
        {
            _ui.Post(_ => action(), null);
        }
    }
}
