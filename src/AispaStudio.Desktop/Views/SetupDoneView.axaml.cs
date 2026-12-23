using System.ComponentModel;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace AispaStudio.Desktop.Views;

/// <summary>Abschluss von „Spa einrichten“; der Fokus startet auf dem Hauptknopf und geht auf den Schlüssel, sobald er da steht; Esc wirkt wie „Später“.</summary>
public partial class SetupDoneView : UserControl
{
    private BackupViewModel? _backup;

    public SetupDoneView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Watch((DataContext as SetupDoneViewModel)?.Backup);
        Loaded += (_, _) => FocusStart();
        Unloaded += (_, _) => Watch(null);
        KeyDown += OnKeyDown;
        KeyNotedCheck.AddHandler(PointerPressedEvent, IgnoreSecondClick, RoutingStrategies.Tunnel);
    }

    private void Watch(BackupViewModel? backup)
    {
        if (_backup is not null)
        {
            _backup.PropertyChanged -= OnBackupChanged;
        }

        _backup = backup;
        if (_backup is not null)
        {
            _backup.PropertyChanged += OnBackupChanged;
        }
    }

    private void OnBackupChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BackupViewModel.HasNewCode))
        {
            FocusStart();
        }
    }

    /// <summary>Beim Schlüssel nie ein Bedienelement: eine gehaltene oder zweimal gedrückte Eingabetaste darf dort nichts auslösen.</summary>
    private void FocusStart() =>
        Dispatcher.UIThread.Post(() => (_backup?.HasNewCode == true ? (Control)RecoveryKeyText : NoteKeyButton).Focus(), DispatcherPriority.Background);

    /// <summary>Das Häkchen erscheint an der Stelle von „Schlüssel notieren“; der zweite Klick eines Doppelklicks darf es nicht setzen.</summary>
    private static void IgnoreSecondClick(object? sender, PointerPressedEventArgs e) => e.Handled |= e.ClickCount > 1;

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !e.Handled && DataContext is SetupDoneViewModel done)
        {
            done.LaterCommand.Execute(null);
            e.Handled = true;
        }
    }
}
