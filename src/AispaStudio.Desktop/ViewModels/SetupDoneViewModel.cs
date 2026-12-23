using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Abschluss von „Spa einrichten“ im Einzelplatz (ADR 0104, Nachtrag T-430): bestätigt das angelegte Spa und bietet an, den Wiederherstellungsschlüssel gleich zu
/// notieren. Erzeugen und Bestätigen des Schlüssels macht die <see cref="BackupViewModel"/>; danach oder mit „Später“ öffnet sich „Betrieb einrichten“.
/// </summary>
/// <param name="finished">Schließt die Maske und öffnet den Assistenten.</param>
public sealed partial class SetupDoneViewModel(BackupViewModel backup, string spaName, Action finished, ITranslator? translator = null)
    : LocalizedViewModel(translator, nameof(Title), nameof(Steps))
{
    public BackupViewModel Backup => backup;

    public string Title => T(TextKeys.Keys.Login.SetupDone.Title, new { spa = spaName });

    public IReadOnlyList<string> Steps => LoginViewModel.SetupSteps(Translator);

    [RelayCommand]
    private Task NoteKeyAsync() => backup.NewRecoveryKeyCommand.ExecuteAsync(null);

    /// <summary>Häkchen „Ich habe den Schlüssel notiert“; erst damit geht es weiter.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ContinueCommand))]
    public partial bool IsKeyNoted { get; set; }

    [RelayCommand(CanExecute = nameof(IsKeyNoted))]
    private void Continue()
    {
        backup.CodeNotedCommand.Execute(null);
        finished();
    }

    /// <summary>„Später“ und Esc; ein schon gezeigter Schlüssel muss erst bestätigt werden, er ist danach nicht mehr zu sehen.</summary>
    [RelayCommand]
    private void Later()
    {
        if (!backup.HasNewCode)
        {
            finished();
        }
    }
}
