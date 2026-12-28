using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Auslöser der Sperre in der Leiste und im Konto-Menü; gesperrt wird das ganze Fenster (<see cref="MainViewModel.Lock"/>).</summary>
public partial class ShellViewModel
{
    private string? _lockWarning;

    /// <summary>Sperrt das Fenster; gesetzt vom <see cref="MainViewModel"/>.</summary>
    internal Action? LockRequested { private get; init; }

    /// <summary>Neue Wartezeit der automatischen Sperre aus „Geräte“; gesetzt vom <see cref="MainViewModel"/>.</summary>
    internal Action<int>? AutoLockChanged { private get; init; }

    /// <summary>Eingabe in der eingebetteten Hilfe, die das Fenster nicht sieht; gesetzt vom <see cref="MainViewModel"/>.</summary>
    internal Action? ActivityNoted { private get; init; }

    [RelayCommand]
    private void Lock() => LockRequested?.Invoke();

    /// <summary>Warnung unten (meldungen.md M1), warum die App nicht gesperrt hat; <c>null</c> nimmt sie weg, sobald das Sperren gelingt.</summary>
    internal void ShowLockWarning(string? text)
    {
        if (text is not null || Toast == _lockWarning)
        {
            Toast = _lockWarning = text;
        }
    }
}
