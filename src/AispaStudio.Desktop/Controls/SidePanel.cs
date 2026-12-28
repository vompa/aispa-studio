using System.Windows.Input;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Rechte Seitenleiste einer Verwaltungsmaske (Design-Brief 5.12, ADR 0098): Breite ab 360 (<see cref="SidePanelGrip"/>), Kopf wie alle Leisten (<see cref="SidePanelHeader"/>) mit Trenner, darunter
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

    private readonly SidePanelGrip _grip;
    private double _ownWidth;
    private bool _isReplacing;
    private bool _coversArea;
    private readonly SidePanelHeader _header = new() { Margin = new Thickness(20, 16, 12, 12) };
    private readonly ContentControl _body = new() { Padding = new Thickness(0) };
    private IInputElement? _before;
    private InputElement? _focusAtClose;
    // Der Auslöser vor dem Schließen: Geht die Leiste für eine Rückfrage wieder auf, bleibt er das Ziel beim endgültigen Schließen (sonst landet der Fokus nach „Verwerfen“ in der Navigation, Handtest T-212).
    private IInputElement? _beforeAtClose;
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
        _header.BackCommand = _header.CloseCommand;
        _header.Bind(SidePanelHeader.BackTextProperty, new TExtension(TextKeys.Keys.Shell.Panel.Back).ProvideValue());
        _header.Bind(SidePanelHeader.CloseTipProperty, new TExtension(TextKeys.Keys.Shell.Panel.CloseTip).ProvideValue());
        var divider = new Border();
        divider.Classes.Add("divider");
        Grid.SetRow(divider, 1);
        Grid.SetRow(_body, 2);
        // Die Trennlinie zuletzt im Baum: F6 und der Fokus beim Öffnen beginnen im Inhalt, und sie liegt über ihm.
        var grip = new SidePanelGrip();
        Grid.SetRowSpan(grip, 3);
        Child = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*"), Children = { _header, divider, _body, grip } };
        _grip = grip;
    }

    /// <summary>So breit ist diese Leiste mindestens, z. B. 560 mit dem Formular eines Postfachs.</summary>
    public double Floor
    {
        get => _grip.Floor;
        set => _grip.Floor = value;
    }

    /// <summary>Ohne diesen Schlüssel griffe der Stil <c>Border.sidepanel</c> nicht (Fläche, Rahmen, Bewegung), und die Leiste wäre durchsichtig.</summary>
    protected override Type StyleKeyOverride => typeof(Border);

    /// <summary>Die Breite, die die Leiste neben dem Inhalt hat, auch während sie ihn ersetzt.</summary>
    internal double OwnWidth
    {
        get => _isReplacing ? _ownWidth : Width;
        set
        {
            if (!_isReplacing)
            {
                Width = value;
            }
            else if (value != _ownWidth)
            {
                _ownWidth = value;
                (Parent as Layoutable)?.InvalidateMeasure();
            }
        }
    }

    /// <summary>Die breite Leiste nimmt die ganze Fläche, weil daneben zu wenig Platz bleibt (<see cref="SidePanelGrip"/>): Kopf und Inhalt wie beim Ersetzen.</summary>
    internal bool CoversArea
    {
        set
        {
            _coversArea = value;
            LimitContentWidth();
        }
    }

    /// <summary>
    /// Die Leiste steht statt des Inhalts da (<see cref="SidePanelHost.ReplacesContent"/>): volle Breite ohne Trennlinie, Kopf und Inhalt mittig und höchstens
    /// <see cref="SidePanelLayout.ContentWidth"/> breit, im Kopf „Zurück“.
    /// </summary>
    internal bool IsReplacing
    {
        get => _isReplacing;
        set
        {
            if (value == _isReplacing)
            {
                return;
            }

            if (value)
            {
                _ownWidth = Width;
            }

            _isReplacing = value;
            Width = value ? double.NaN : _ownWidth;
            LimitContentWidth();
            Classes.Set("replacing", value);
            _header.ShowsBack = value;
        }
    }

    private void LimitContentWidth() => Child!.MaxWidth = _isReplacing || _coversArea ? SidePanelLayout.ContentWidth : double.PositiveInfinity;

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
                _before = _beforeAtClose ?? _before;
                _beforeAtClose = null;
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
            _beforeAtClose = _focusAtClose is not null ? back : null;
            Dispatcher.UIThread.Post(() =>
            {
                // Die Leiste ist wirklich zu: Beim nächsten Öffnen gilt der gemerkte Platz nicht mehr.
                _focusAtClose = IsOpen ? _focusAtClose : null;
                _beforeAtClose = IsOpen ? _beforeAtClose : null;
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
