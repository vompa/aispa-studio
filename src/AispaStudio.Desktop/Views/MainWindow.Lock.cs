using System.ComponentModel;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Views;

/// <summary>
/// Abschirmung der gesperrten App (Design-Brief 5.37). Das Fenster blendet die App dahinter aus (kein Fokus, kein Klick, nichts für Screenreader), hält Menüs und Karten
/// in eigenen Fenstern geschlossen, lässt nur die Tasten der Sperre durch und stellt danach Karten und Fokus wieder her.
/// </summary>
public partial class MainWindow
{
    private readonly HashSet<Popup> _openPopups = [];
    private readonly HashSet<CardPopup> _cardsBehindLock = [];
    private MainViewModel? _main;
    private IInputElement? _focusBeforeLock;
    private IInputElement? _focusBeforeLockButton;

    private void WatchLock()
    {
        // Vor allen Kürzeln der Ansichten, die ebenfalls am Fenster lauschen.
        AddHandler(KeyDownEvent, OnLockKey, RoutingStrategies.Tunnel);
        AddHandler(TextInputEvent, OnLockText, RoutingStrategies.Tunnel);
        AddHandler(GotFocusEvent, OnFocusMoved, RoutingStrategies.Bubble, handledEventsToo: true);
        var popups = Popup.IsOpenProperty.Changed.AddClassHandler<Popup>((popup, e) =>
        {
            if (!e.GetNewValue<bool>())
            {
                _openPopups.Remove(popup);
            }
            else if (IsOfOtherWindow(popup))
            {
                // Der Wächter hört jedes Popup im Prozess; die des Hilfefensters gehen die Sperre nichts an.
            }
            else if (_main is { Lock: not null } && !BelongsToLock(popup))
            {
                CloseBehindLock(popup);
            }
            else if (popup is CardPopup card && _main is { DialogHost.HasDialog: true })
            {
                HoldBehindDialog(card);
            }
            else
            {
                _openPopups.Add(popup);
            }
        });
        DataContextChanged += (_, _) => Watch(DataContext as MainViewModel);
        Closed += (_, _) =>
        {
            popups.Dispose();
            Watch(null);
        };
    }

    private void Watch(MainViewModel? main)
    {
        if (_main is { } old)
        {
            old.PropertyChanging -= OnLockChanging;
            old.PropertyChanged -= OnLockChanged;
            old.DialogHost.PropertyChanged -= OnDialogHostChanged;
        }

        _main = main;
        if (_main is { } current)
        {
            current.PropertyChanging += OnLockChanging;
            current.PropertyChanged += OnLockChanged;
            current.DialogHost.PropertyChanged += OnDialogHostChanged;
        }
    }

    /// <summary>Klickt jemand auf „Sperren“, hat der Knopf den Fokus schon an sich genommen; gemeint ist die Stelle davor.</summary>
    private void OnFocusMoved(object? sender, FocusChangedEventArgs e) =>
        _focusBeforeLockButton = e.Source is Control { Name: "LockButton" } && e.NavigationMethod == NavigationMethod.Pointer ? e.OldFocusedElement : null;

    private void OnLockChanging(object? sender, PropertyChangingEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.Lock) || _main?.Lock is not null)
        {
            return;
        }

        // Menüs und Klapplisten liegen in eigenen Fenstern über dem Sperrbild.
        foreach (var popup in _openPopups.ToList())
        {
            CloseBehindLock(popup);
        }

        _focusBeforeLock = _focusBeforeLockButton ?? FocusManager?.GetFocusedElement();
    }

    /// <summary>Nur ein Popup, das sicher in einem anderen Fenster steht; lässt sich das Fenster nicht feststellen, gilt es als eigenes und bleibt hinter der Sperre zu.</summary>
    private bool IsOfOtherWindow(Popup popup) => OwnersOf(popup).OfType<Window>().FirstOrDefault() is { } window && window != this;

    /// <summary>Zum Beispiel der Hinweis am Auge des PIN-Felds.</summary>
    private static bool BelongsToLock(Popup popup) => OwnersOf(popup).OfType<LockView>().Any();

    private static IEnumerable<ILogical> OwnersOf(Popup popup) => (popup.PlacementTarget ?? popup.Parent as ILogical)?.GetSelfAndLogicalAncestors() ?? [];

    private void CloseBehindLock(Popup popup)
    {
        if (popup is CardPopup card)
        {
            _cardsBehindLock.Add(card);
            card.Hold();
        }
        else
        {
            // Menüs, Klapplisten und Hinweise öffnet eine Bedienung; sie bleiben nach dem Entsperren zu.
            popup.SetCurrentValue(Popup.IsOpenProperty, false);
        }
    }

    /// <summary>Was laut ViewModel noch offen ist, steht wieder da; was hinter der Sperre endete, bleibt zu.</summary>
    private void ReleaseCards(MainViewModel main)
    {
        var cards = _cardsBehindLock.Where(c => GetTopLevel(c) == this).ToList();
        _cardsBehindLock.Clear();
        if (main.IsIdleSigningOut)
        {
            // Diese Arbeitsfläche endet gerade; ihre Karten erscheinen nicht noch einmal.
            return;
        }

        foreach (var card in cards)
        {
            card.Release();
        }
    }

    private void OnLockChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.Lock) && _main?.Lock is null)
        {
            var target = _focusBeforeLock;
            _focusBeforeLock = null;
            Dispatcher.UIThread.Post(() => RestoreFocus(target), DispatcherPriority.Loaded);
        }
    }

    private void RestoreFocus(IInputElement? target)
    {
        if (_main is not { Lock: null } main)
        {
            return;
        }

        ReleaseCards(main);
        if (!main.CanShowContent)
        {
            return;
        }


        // Ging hinter der Sperre eine Rückfrage auf, gehört ihr der Fokus.
        if (main.DialogHost.HasDialog && this.GetVisualDescendants().OfType<ConfirmDialogView>().FirstOrDefault() is { } dialog
            && !(target is Visual inside && dialog.IsVisualAncestorOf(inside)))
        {
            target = dialog.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "CancelButton");
        }

        if (target is Visual { IsEffectivelyVisible: true } visual && GetTopLevel(visual) == this)
        {
            target.Focus();
        }
    }

    private void OnLockKey(object? sender, KeyEventArgs e)
    {
        if (_main is not { } main)
        {
            return;
        }

        if (main.Lock is null)
        {
            if (e is { Key: Key.L, KeyModifiers: KeyModifiers.Control } && main.Content is ShellViewModel shell)
            {
                e.Handled = true;
                shell.LockCommand.Execute(null);
            }
            else if (TryCloseCard(e))
            {
                e.Handled = true;
            }

            return;
        }

        if (main.Lock.SwallowsKey())
        {
            e.Handled = true;
            return;
        }

        var view = this.GetVisualDescendants().OfType<LockView>().FirstOrDefault();
        if (!IsLockKey(e.Key, e.KeyModifiers) && !(main.Lock.IsChoosingPerson && QuickSwitchPicker.InitialOf(e) is not null))
        {
            e.Handled = true;
        }
        else if (view is not null && !(e.Source is Visual source && view.IsVisualAncestorOf(source)))
        {
            // Der Fokus ist verloren gegangen (z. B. Klick neben die Karte): Die erste Taste holt ihn zurück.
            e.Handled = true;
            view.FocusStage();
        }
    }

    private void OnLockText(object? sender, TextInputEventArgs e) => e.Handled |= _main?.Lock?.SwallowsKey() == true;

    /// <summary>Tasten, mit denen man die PIN eingibt, die Knöpfe bedient oder das Fenster selbst steuert; alles andere erreicht niemanden (außer Anfangsbuchstaben im Raster „Andere Person“).</summary>
    private static bool IsLockKey(Key key, KeyModifiers modifiers) => modifiers switch
    {
        KeyModifiers.None => key is Key.Enter or Key.Space or Key.Escape or Key.Tab or Key.Back or Key.Delete or Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End
            or (>= Key.D0 and <= Key.D9) or (>= Key.NumPad0 and <= Key.NumPad9) or Key.None,
        KeyModifiers.Shift => key is Key.Tab or Key.LeftShift or Key.RightShift or (>= Key.D0 and <= Key.D9),
        KeyModifiers.Control => key is Key.V or Key.A or Key.LeftCtrl or Key.RightCtrl,
        KeyModifiers.Alt => key is Key.F4 or Key.Space or Key.LeftAlt or Key.RightAlt,
        _ => false,
    };
}
