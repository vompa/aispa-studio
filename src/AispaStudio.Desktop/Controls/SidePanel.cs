using System.Windows.Input;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Views;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Rechte Seitenleiste einer Verwaltungsmaske (Design-Brief 5.12, ADR 0098): Breite 360, Kopf wie alle Leisten (<see cref="SidePanelHeader"/>) mit Trenner, darunter
/// der Inhalt (<see cref="Body"/>), F6-Bereich. Esc und das Kreuz schließen (<see cref="IsOpen"/> wird falsch, dazu läuft <see cref="CloseCommand"/>);
/// beim Öffnen geht der Fokus in die Leiste, beim Schließen zurück auf das Element, das ihn vorher hatte, außer er steht dann schon woanders. Grundlage von <see cref="HistoryPanel"/> und der Leiste „Anträge“ im Wochenplan.
/// </summary>
public class SidePanel : Border
{
    public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<SidePanel, string?>(nameof(Title));

    public static readonly StyledProperty<string?> SubtitleProperty = AvaloniaProperty.Register<SidePanel, string?>(nameof(Subtitle));

    public static readonly StyledProperty<bool> IsOpenProperty = AvaloniaProperty.Register<SidePanel, bool>(nameof(IsOpen), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<ICommand?> CloseCommandProperty = AvaloniaProperty.Register<SidePanel, ICommand?>(nameof(CloseCommand));

    public static readonly StyledProperty<Control?> BodyProperty = AvaloniaProperty.Register<SidePanel, Control?>(nameof(Body));

    public static readonly StyledProperty<Control?> HeaderActionProperty = AvaloniaProperty.Register<SidePanel, Control?>(nameof(HeaderAction));

    private readonly SidePanelHeader _header = new() { Margin = new Thickness(20, 16, 12, 12) };
    private readonly ContentControl _body = new() { Padding = new Thickness(0) };
    private IInputElement? _before;
    private InputElement? _focusAtClose;
    private SidePanelLayer? _layer;

    static SidePanel()
    {
        IsOpenProperty.Changed.AddClassHandler<SidePanel>((panel, e) => panel.OnIsOpenChanged(e.NewValue is true));
        TitleProperty.Changed.AddClassHandler<SidePanel>((panel, e) =>
        {
            panel._header.Title = e.NewValue as string;
            AutomationProperties.SetName(panel, e.NewValue as string);
        });
        SubtitleProperty.Changed.AddClassHandler<SidePanel>((panel, e) => panel._header.Subtitle = e.NewValue as string);
        BodyProperty.Changed.AddClassHandler<SidePanel>((panel, e) => panel._body.Content = e.NewValue);
        HeaderActionProperty.Changed.AddClassHandler<SidePanel>((panel, e) => panel._header.Action = e.NewValue as Control);
    }

    public SidePanel()
    {
        Width = 360;
        Padding = new Thickness(0);
        Classes.Add("sidepanel");
        IsVisible = false;
        RegionNavigation.SetIsRegion(this, true);
        _header.CloseCommand = new RelayCommand(Close);
        _header.Bind(SidePanelHeader.CloseTipProperty, new TExtension(TextKeys.Keys.Shell.Panel.CloseTip).ProvideValue());
        var divider = new Border();
        divider.Classes.Add("divider");
        Grid.SetRow(divider, 1);
        Grid.SetRow(_body, 2);
        Child = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*"), Children = { _header, divider, _body } };
    }

    /// <summary>Ohne diesen Schlüssel griffe der Stil <c>Border.sidepanel</c> nicht (Fläche, Rahmen, Bewegung), und die Leiste wäre durchsichtig.</summary>
    protected override Type StyleKeyOverride => typeof(Border);

    /// <summary>Titel im Kopf, zugleich der Name der Leiste für den Screenreader.</summary>
    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>Untertitel unter dem Titel, z. B. wessen Verlauf das ist.</summary>
    public string? Subtitle
    {
        get => GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    public bool IsOpen
    {
        get => GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    /// <summary>Läuft zusätzlich, wenn die Leiste per Kreuz oder Esc geschlossen wird.</summary>
    public ICommand? CloseCommand
    {
        get => GetValue(CloseCommandProperty);
        set => SetValue(CloseCommandProperty, value);
    }

    /// <summary>Inhalt unter dem Kopf; er rollt selbst, wenn er höher als die Leiste ist.</summary>
    public Control? Body
    {
        get => GetValue(BodyProperty);
        set => SetValue(BodyProperty, value);
    }

    /// <summary>
    /// Für eine Leiste, die nach dem Schließen (Esc, Kreuz oder „Abbrechen“ im Inhalt) gleich wieder aufgeht, um vor dem Verwerfen zu fragen: Der Fokus kehrt dabei auf das Element
    /// in der Leiste zurück, das ihn beim Schließen hatte. So findet ihn die Rückfrage als Auslöser und gibt ihn nach „Abbrechen“ dorthin zurück.
    /// </summary>
    public bool RestoresFocusOnReopen { get; set; }

    /// <summary>Knopf links vom Kreuz, z. B. das Fragezeichen der Hilfe.</summary>
    public Control? HeaderAction
    {
        get => GetValue(HeaderActionProperty);
        set => SetValue(HeaderActionProperty, value);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _layer = SidePanelLayer.GetCurrent(this);
        if (_layer is not null)
        {
            _layer.CoveredChanged += OnCoveredChanged;
            OnCoveredChanged();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_layer is not null)
        {
            _layer.CoveredChanged -= OnCoveredChanged;
            _layer = null;
        }

        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>Die Hilfe in „KI und Hilfe“ liegt darüber (<see cref="SidePanelLayer"/>): ausblenden und offen lassen; danach wieder zeigen.</summary>
    private void OnCoveredChanged() => IsVisible = IsOpen && _layer?.IsCovered != true;

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None && IsOpen)
        {
            Close();
            e.Handled = true;
        }
    }

    private void Close()
    {
        IsOpen = false;
        CloseCommand?.Execute(null);
    }

    private InputElement? FirstInBody() => _body.GetVisualDescendants().OfType<InputElement>()
        .FirstOrDefault(e => e.Focusable && e.IsTabStop && e.IsEffectivelyVisible && e.IsEffectivelyEnabled);

    private void OnIsOpenChanged(bool open)
    {
        // Vor dem Ausblenden merken, denn danach hat die Leiste den Fokus verloren; gilt auch, wenn das Modell sie schließt.
        if (!open)
        {
            _focusAtClose = RestoresFocusOnReopen && TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is InputElement focused && this.IsVisualAncestorOf(focused)
                ? focused
                : null;
        }

        // Wie bei der Seitenleiste im Kalender: sichtbar und „open“ zugleich, die Bewegung kommt aus den Stilen. Steht die Hilfe, macht sie Platz (nur eine Leiste rechts).
        if (open)
        {
            _layer?.ReportOpened();
        }

        IsVisible = open && _layer?.IsCovered != true;
        Classes.Set("open", open);
        if (open)
        {
            _before = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
            if (_focusAtClose is { } asked)
            {
                _focusAtClose = null;
                ToolTipBehavior.FocusWithoutTip(asked);
            }

            // Zuerst das erste Bedienelement des Inhalts (bei „Anträge“ der erste Antrag), nicht das Fragezeichen im Kopf; ohne eines wie bisher das Ziel des Bereichs.
            Dispatcher.UIThread.Post(() =>
            {
                // Hat ein Formular den Fokus inzwischen selbst in die Leiste gesetzt (z. B. auf ein bestimmtes Feld), bleibt er dort. Steht er in einer Rückfrage (die Leiste öffnet nach
                // Esc oder Kreuz wieder, während gefragt wird), bleibt er im Dialog.
                if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is Visual focused
                    && (this.IsVisualAncestorOf(focused) || focused.FindAncestorOfType<ConfirmDialogView>() is not null))
                {
                    return;
                }

                if ((FirstInBody() ?? RegionNavigation.Target(this)) is { } target)
                {
                    ToolTipBehavior.FocusWithoutTip(target);
                }
            }, DispatcherPriority.Background);
        }
        else
        {
            var back = _before;
            _before = null;
            Dispatcher.UIThread.Post(() =>
            {
                // Die Leiste ist wirklich zu: Beim nächsten Öffnen gilt der gemerkte Platz nicht mehr.
                _focusAtClose = IsOpen ? _focusAtClose : null;
                // Hat inzwischen etwas außerhalb den Fokus (Suchfeld, ein Formular, die nachfolgende Leiste), bleibt er dort.
                if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is Visual { IsEffectivelyVisible: true } focused && !this.IsVisualAncestorOf(focused))
                {
                    return;
                }

                if (back is InputElement { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } element && !this.IsVisualAncestorOf(element))
                {
                    element.Focus(NavigationMethod.Tab);
                }
            }, DispatcherPriority.Background);
        }
    }
}
