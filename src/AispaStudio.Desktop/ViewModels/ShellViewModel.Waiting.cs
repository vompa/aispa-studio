using System.Collections.ObjectModel;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Eine Zeile im Banner „Vorgemerkt von anderen Personen“: Person, Anzahl und der Name des Knopfs für den Screenreader.</summary>
public sealed record WaitingRow(WaitingChanges Changes, string Text, string TakeOverName);

/// <summary>
/// Vorgemerktes anderer Personen (T-398): Es geht erst an den Server, wenn sich die Person wieder anmeldet. Wer angemeldet ist, kann es
/// nach einer Rückfrage unter dem eigenen Namen senden, damit kein Ersatzbeleg liegen bleibt.
/// </summary>
public partial class ShellViewModel
{
    public ObservableCollection<WaitingRow> Waiting { get; } = [];

    [ObservableProperty]
    public partial bool HasWaiting { get; private set; }

    partial void OnHasWaitingChanged(bool value) => RefreshBanners();

    private void RefreshWaiting()
    {
        Waiting.Clear();
        foreach (var changes in _api.Offline?.WaitingForOthers ?? [])
        {
            Waiting.Add(new WaitingRow(changes, T(TextKeys.Keys.Shell.Waiting.Row, new { name = changes.UserName, count = changes.Count }),
                T(TextKeys.Keys.Shell.Waiting.TakeOverName, new { name = changes.UserName })));
        }

        HasWaiting = Waiting.Count > 0;
    }

    internal ConfirmRequest TakeOverRequest(WaitingChanges changes) => new(T(TextKeys.Keys.Shell.Waiting.Confirm.Title, new { name = changes.UserName }),
        T(TextKeys.Keys.Shell.Waiting.Confirm.Message), T(TextKeys.Keys.Shell.Waiting.Confirm.Action), IsDestructive: false, FocusCancel: true);

    /// <summary>„Unter meinem Namen senden“: nach der Rückfrage gehört das Vorgemerkte dem Angemeldeten und geht beim nächsten Abgleich hinaus.</summary>
    [RelayCommand]
    private async Task TakeOverAsync(WaitingRow row)
    {
        if (_api.Offline is not { } offline || _demoDialogs is null
            || !(await _demoDialogs.AskAsync(TakeOverRequest(row.Changes)).ConfigureAwait(true)).IsConfirmed)
        {
            return;
        }

        offline.TakeOver(row.Changes.UserId);
        await CheckInAsync().ConfigureAwait(true);
    }
}
