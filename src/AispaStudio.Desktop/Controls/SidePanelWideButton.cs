using System.ComponentModel;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;

namespace AispaStudio.Desktop.Controls;

/// <summary>Umschalter „Breit anzeigen“ / „Normale Breite“ im Kopf einer Seitenleiste (Design-Brief 5.12, Punkt 1); ohne gemeinsamen Zustand im Baum fehlt er.</summary>
public sealed class SidePanelWideButton : Button
{
    private readonly Icon _icon = new() { Width = 16, Height = 16 };
    private SidePanelLayout? _watched;
    private bool _attached;

    public SidePanelWideButton()
    {
        VerticalAlignment = VerticalAlignment.Top;
        Classes.Add("ghost");
        Classes.Add("icon");
        Classes.Add("sidepanelwide");
        Content = _icon;
        IsVisible = false;
    }

    protected override Type StyleKeyOverride => typeof(Button);

    private SidePanelLayout? Layout => GetValue(SidePanelGrip.LayoutProperty);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        Watch(Layout);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        Watch(null);
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SidePanelGrip.LayoutProperty && _attached)
        {
            Watch(Layout);
        }
    }

    protected override void OnClick()
    {
        base.OnClick();
        if (Layout is { } layout)
        {
            layout.IsWide = !layout.IsWide;
            layout.Save();
        }
    }

    private void Watch(SidePanelLayout? layout)
    {
        if (_watched is not null)
        {
            _watched.PropertyChanged -= OnLayoutChanged;
        }

        _watched = layout;
        if (layout is null)
        {
            IsVisible = false;
            return;
        }

        layout.PropertyChanged += OnLayoutChanged;
        // Kein fester Wert: ein Stil blendet ihn aus, wenn die Leiste die Seite wegen des schmalen Fensters ersetzt.
        ClearValue(IsVisibleProperty);
        Refresh();
    }

    private void OnLayoutChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SidePanelLayout.IsWide))
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        var wide = _watched?.IsWide == true;
        Classes.Set("wide", wide);
        _icon.Data = wide ? Icons.Minimize : Icons.Maximize;
        var text = new TExtension(wide ? TextKeys.Keys.Shell.Panel.Narrow : TextKeys.Keys.Shell.Panel.Wide);
        this.Bind(AutomationProperties.NameProperty, text.ProvideValue());
        this.Bind(ToolTip.TipProperty, text.ProvideValue());
    }
}
