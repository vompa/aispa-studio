using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Views;

/// <summary>Seite „Verlauf“: Strg+F fokussiert die Suche, Enter öffnet den gewählten Eintrag im Seitenpanel, Esc schließt es, am Ende der Liste lädt die nächste Seite nach.</summary>
public partial class ActivityView : UserControl
{
    /// <summary>Abstand zum Ende der Liste in Pixeln, ab dem die nächste Seite geladen wird.</summary>
    private const double LoadMoreDistance = 80;

    public ActivityView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Subscribe();
        KeyDown += OnKeyDown;
        AddHandler(KeyDownEvent, OnTunnelKey, RoutingStrategies.Tunnel);
        List.AddHandler(ScrollViewer.ScrollChangedEvent, OnScrollChanged);
        List.DoubleTapped += OnListDoubleTapped;
        SizeChanged += (_, e) => _activity?.SetBarWidth(e.NewSize.Width);
        WindowBinding.Follow(this, window =>
        {
            if (DataContext is ActivityViewModel model)
            {
                StorageFileSaver.BindWindow(model.Files, model, window, saver => model.Files = saver);
            }
        });
    }

    private ActivityViewModel? _activity;

    private void Subscribe()
    {
        if (_activity is not null)
        {
            _activity.EntryOpened -= FocusPanel;
            _activity.PanelClosed -= FocusList;
        }

        _activity = DataContext as ActivityViewModel;
        if (_activity is not null)
        {
            _activity.EntryOpened += FocusPanel;
            _activity.SetBarWidth(Bounds.Width);
            _activity.PanelClosed += FocusList;
        }
    }

    /// <summary>Beim Öffnen bekommt der primäre Knopf des Panels den Fokus (5.12 Punkt 9); ohne einen den ersten Knopf unter dem Kopf.</summary>
    private void FocusPanel(ActivityEntry entry) =>
        Dispatcher.UIThread.Post(() =>
        {
            var buttons = SidePanel.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible && b.IsEffectivelyEnabled && b.Focusable).ToList();
            if ((buttons.FirstOrDefault(b => b.Classes.Contains("primary")) ?? buttons.FirstOrDefault(b => b.Name is not null)) is { } target)
            {
                ToolTipBehavior.FocusWithoutTip(target);
            }
        }, DispatcherPriority.Background);

    /// <summary>Nach Esc oder Schließen steht der Fokus wieder auf dem gewählten Eintrag der Liste.</summary>
    private void FocusList() =>
        Dispatcher.UIThread.Post(() =>
        {
            var item = _activity?.SelectedItem is { } selected ? List.ContainerFromItem(selected) as Control : null;
            (item ?? List).Focus(NavigationMethod.Tab);
        }, DispatcherPriority.Background);

    /// <summary>Ein Doppelklick auf einen Verweis in der Zeile („+ n weitere“, „zu Beleg …“) ist kein Doppelklick auf die Zeile.</summary>
    private void OnListDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is not Visual source || !source.GetSelfAndVisualAncestors().OfType<Button>().Any())
        {
            _activity?.OpenSelected();
        }
    }

    /// <summary>
    /// Strg+F und Enter auf einer Zeile kommen schon im Tunnel an, damit weder die Liste noch ein Chip mit Fokus die Taste vorher verbrauchen.
    /// Hat nichts den Fokus (nach einem Klick auf eine freie Stelle), landet die Taste im Fenster; <see cref="OnKeyWithoutFocus"/> reicht sie dann hierher.
    /// </summary>
    private void OnTunnelKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F && e.KeyModifiers == KeyModifiers.Control)
        {
            SearchBox.Focus(NavigationMethod.Tab);
            SearchBox.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None && (e.Source is ListBoxItem || ReferenceEquals(e.Source, List)) && DataContext is ActivityViewModel activity)
        {
            activity.OpenSelected();
            e.Handled = true;
        }
    }

    private void OnKeyWithoutFocus(object? sender, KeyEventArgs e)
    {
        if (e.Handled || !IsEffectivelyVisible)
        {
            return;
        }

        // Strg+F gilt auch, wenn der Fokus außerhalb der Seite steht (nach dem Öffnen liegt er in der Navigation), nur nicht aus einem fremden Textfeld.
        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        var searchFromOutside = e.Key == Key.F && e.KeyModifiers == KeyModifiers.Control && focused is not TextBox && !IsInside(focused, this);
        if (focused is null || searchFromOutside)
        {
            OnTunnelKey(sender, e);
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        TopLevel.GetTopLevel(this)?.AddHandler(KeyDownEvent, OnKeyWithoutFocus, RoutingStrategies.Tunnel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        TopLevel.GetTopLevel(this)?.RemoveHandler(KeyDownEvent, OnKeyWithoutFocus);
        base.OnDetachedFromVisualTree(e);
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None && _activity is { HasPanel: true } && !IsInside(e.Source, SearchBox))
        {
            _activity.ClosePanel();
            e.Handled = true;
        }
    }

    private void OnScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (e.Source is ScrollViewer scroll && DataContext is ActivityViewModel { ShowMore: true } activity
            && scroll.Offset.Y + scroll.Viewport.Height >= scroll.Extent.Height - LoadMoreDistance)
        {
            Dispatcher.UIThread.Post(() => _ = activity.LoadMoreAsync(), DispatcherPriority.Background);
        }
    }

    private static bool IsInside(object? source, Control container) => source is Visual visual && (ReferenceEquals(visual, container) || visual.GetVisualAncestors().Contains(container));
}
