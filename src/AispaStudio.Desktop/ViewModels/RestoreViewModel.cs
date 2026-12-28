using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Wiederherstellen aus der täglichen Sicherung (ADR 0041, Schritt 5): auf einem neuen PC vor der Einrichtung oder wenn die
/// Zugangsdaten nicht mehr lesbar sind. Braucht die Sicherung (<c>aispa-….dump</c>, die Schlüsseldatei daneben) und den
/// Wiederherstellungsschlüssel.
/// </summary>
/// <param name="restored">Danach neu verbinden; die Anmeldung gilt wie vor der Sicherung.</param>
public partial class RestoreViewModel(ILocalServer local, Func<Task> restored, ITranslator? translator = null) : LocalizedViewModel(translator)
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreCommand))]
    public partial string DumpFile { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreCommand))]
    public partial string Code { get; set; } = "";

    [ObservableProperty]
    public partial string? Message { get; private set; }

    [ObservableProperty]
    public partial string? ErrorText { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreCommand))]
    public partial bool IsBusy { get; private set; }

    /// <summary>Aufgeklappt, sobald jemand wiederherstellen will.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    [RelayCommand]
    private void Open() => IsOpen = true;

    /// <summary>Klappt wieder zu, ohne wiederherzustellen; die Eingaben gehen verloren, damit der Schlüssel nicht offen stehen bleibt.</summary>
    [RelayCommand]
    private void Close()
    {
        DumpFile = "";
        Code = "";
        Message = null;
        ErrorText = null;
        IsOpen = false;
    }

    private bool CanRestore => !IsBusy && DumpFile.Trim().Length > 0 && Code.Count(char.IsLetterOrDigit) == 24;

    [RelayCommand(CanExecute = nameof(CanRestore))]
    private async Task RestoreAsync()
    {
        IsBusy = true;
        ErrorText = null;
        try
        {
            await local.RestoreAsync(DumpFile.Trim().Trim('"'), Code, new Progress<string>(step => Message = step)).ConfigureAwait(true);
            Code = "";
            Message = T(TextKeys.Keys.Startup.Restore.Done);
            await restored().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is LocalServerException or IOException or UnauthorizedAccessException)
        {
            ErrorText = ex.Message;
            Message = null;
        }
        catch (OperationCanceledException)
        {
            // Die App schließt gerade.
        }
        finally
        {
            IsBusy = false;
        }
    }
}
