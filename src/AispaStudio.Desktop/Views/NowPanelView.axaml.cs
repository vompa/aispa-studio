using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Views;

/// <summary>
/// Leiste „Jetzt“. Wechselt ein Eintrag beim Neurechnen die Gruppe, entsteht seine Karte neu; der Fokus geht dann auf dieselbe Karte in der neuen Gruppe.
/// Verschwindet, was in der Leiste den Fokus hatte (Karte, Gruppenkopf, Fragezeichen), bleibt er auf der Leiste selbst: Sonst träfen E und Enter den im Kalender
/// markierten Termin.
/// </summary>
public partial class NowPanelView : UserControl
{
    private NowPanelViewModel? _panel;
    private Guid? _focused;
    private bool _hadFocus;

    public NowPanelView() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Watch(DataContext as NowPanelViewModel);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Watch(DataContext as NowPanelViewModel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Watch(null);
    }

    private void Watch(NowPanelViewModel? panel)
    {
        if (_panel is not null)
        {
            _panel.Updating -= OnUpdating;
            _panel.Updated -= OnUpdated;
        }

        _panel = panel;
        if (panel is not null)
        {
            panel.Updating += OnUpdating;
            panel.Updated += OnUpdated;
        }
    }

    /// <summary>Auch der Knopf daneben („Einchecken“) zählt: Danach steht der Fokus auf der Karte desselben Eintrags.</summary>
    private void OnUpdating()
    {
        var focused = FocusedElement() as Visual;
        _hadFocus = focused is not null && (focused == this || this.IsVisualAncestorOf(focused));
        _focused = _hadFocus && focused is Button { DataContext: NowRow row } ? row.Id : null;
    }

    /// <summary>
    /// Tasten in der Leiste: ↑ ↓ wählen einen Eintrag, E checkt ihn ein, J schließt. Enter öffnet (der Eintrag ist ein Knopf), Esc schließt der Kalender.
    /// </summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.KeyModifiers != KeyModifiers.None || DataContext is not NowPanelViewModel panel)
        {
            return;
        }

        var focused = FocusedElement() as Button;
        switch (e.Key)
        {
            case Key.Up or Key.Down:
                var cards = this.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("messagecard") && b.IsEffectivelyVisible).ToList();
                if (cards.Count == 0)
                {
                    return;
                }

                // Auch „Einchecken“ gehört zu seiner Karte.
                var at = cards.FindIndex(c => c.DataContext == focused?.DataContext);
                var next = at < 0 ? 0 : Math.Clamp(at + (e.Key == Key.Up ? -1 : 1), 0, cards.Count - 1);
                cards[next].Focus(NavigationMethod.Directional);
                break;
            case Key.E when focused?.DataContext is NowRow { Data.CanCheckIn: true } row:
                row.ActCommand.Execute(null);
                break;
            case Key.J:
                panel.Calendar.ToggleNowCommand.Execute(null);
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private IInputElement? FocusedElement() => TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();

    private void OnUpdated()
    {
        if (!_hadFocus)
        {
            return;
        }

        var id = _focused;
        (_hadFocus, _focused) = (false, null);
        var scroll = this.FindAncestorOfType<ScrollViewer>();
        var offset = scroll?.Offset;
        if (IsLost(FocusedElement()))
        {
            Focus();
            KeepOffset(scroll, offset);
        }

        // Erst nach dem Layout stehen die neuen Karten im Baum.
        Dispatcher.UIThread.Post(() =>
        {
            // Ist der Fokus inzwischen anderswo (außerhalb der Leiste), bleibt er dort.
            var now = FocusedElement();
            if (!IsLost(now) && now is Visual visual && visual != this && !this.IsVisualAncestorOf(visual))
            {
                return;
            }

            // Erst das Layout blendet eine leere Gruppe samt Kopf aus.
            if (IsLost(now))
            {
                Focus();
                KeepOffset(scroll, offset);
            }

            var target = this.GetVisualDescendants().OfType<Button>()
                .FirstOrDefault(b => b.Classes.Contains("messagecard") && b.DataContext is NowRow row && row.Id == id && b.IsEffectivelyVisible);
            if (target is null || target.IsFocused)
            {
                return;
            }

            target.Focus(NavigationMethod.Directional);
            KeepOffset(scroll, offset);
        }, DispatcherPriority.Background);
    }

    private static bool IsLost(IInputElement? focused) => focused is not Visual visual || !visual.IsAttachedToVisualTree() || !visual.IsEffectivelyVisible;

    /// <summary>Der Fokus rollt sein Ziel ins Bild; der Rollstand soll bleiben.</summary>
    private static void KeepOffset(ScrollViewer? scroll, Vector? offset)
    {
        if (scroll is not null && offset is { } kept)
        {
            Dispatcher.UIThread.Post(() => scroll.Offset = kept, DispatcherPriority.Background);
        }
    }
}
