using System.ComponentModel;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Trennlinie am linken Rand einer rechten Seitenleiste (Design-Brief 5.12, Punkt 1): ziehen oder mit den Pfeiltasten die Breite ändern. Sie setzt die Breite der Leiste
/// (<c>Border.sidepanel</c>), in der sie liegt, aus dem gemeinsamen <see cref="SidePanelLayout"/>, nie breiter als der Bereich um die Leiste. Ohne Zustand im Baum bleibt es bei 360.
/// Breit steht die Leiste neben dem Inhalt, wenn ihr Platz eine Auto-Spalte oder ein <see cref="SidePanelHost"/> ist und dem Inhalt genug bleibt; sonst nimmt sie die ganze Fläche
/// und blendet aus, was sie verdeckt (außer <see cref="StaysAboveProperty"/>), damit Tab, F6 und der Screenreader nicht dahinter geraten.
/// Weiter gezogen als der Platz hergibt, liegt sie in ihrer Breite rechts über dem Inhalt, statt ihn zu stauchen (T-402).
/// </summary>
public sealed class SidePanelGrip : Border
{
    private const double Step = 16;

    /// <summary>Klasse am Bereich um die Leiste, solange sie ihn breit ganz verdeckt; Stile räumen damit für das Platz, was sichtbar bleibt.</summary>
    private const string CoveredClass = "panelwide";

    /// <summary>Banner und Toasts neben der Leiste: sie bleiben auch sichtbar und bedienbar, wenn die breite Leiste die ganze Fläche nimmt.</summary>
    public static readonly AttachedProperty<bool> StaysAboveProperty = AvaloniaProperty.RegisterAttached<SidePanelGrip, Control, bool>("StaysAbove");

    /// <summary>
    /// Was nicht unter der darüberliegenden Leiste verschwinden darf, endet links von ihr: Banner und Meldungen mit Knöpfen am rechten Ende und der Browser der Hilfe,
    /// der über allem zeichnet. Gesetzt wird der rechte Außenabstand.
    /// </summary>
    public static readonly AttachedProperty<bool> StaysClearProperty = AvaloniaProperty.RegisterAttached<SidePanelGrip, Control, bool>("StaysClear");

    public static readonly AttachedProperty<SidePanelLayout?> LayoutProperty =
        AvaloniaProperty.RegisterAttached<SidePanelGrip, Control, SidePanelLayout?>("Layout", inherits: true);

    public static readonly StyledProperty<double> FloorProperty = AvaloniaProperty.Register<SidePanelGrip, double>(nameof(Floor), SidePanelLayout.MinimumWidth);

    public static readonly StyledProperty<double> MaxContentWidthProperty =
        AvaloniaProperty.Register<SidePanelGrip, double>(nameof(MaxContentWidth), SidePanelLayout.ContentWidth);

    public static readonly StyledProperty<double> MinBesideWidthProperty =
        AvaloniaProperty.Register<SidePanelGrip, double>(nameof(MinBesideWidth), SidePanelLayout.BesideBaseWidth);

    private readonly List<IDisposable> _covered = [];
    private Border? _panel;
    private Control? _container;
    private Control? _slot;
    private SidePanelLayout? _watched;
    private double? _dragStartX;
    private double _dragStartWidth;
    private bool _covers;
    private readonly List<IDisposable> _overlap = [];
    private double _overlapWidth;

    public SidePanelGrip()
    {
        Width = 6;
        HorizontalAlignment = HorizontalAlignment.Left;
        Background = Brushes.Transparent;
        Focusable = true;
        // Erster Tab-Stopp der Leiste (links oben, sonst spränge Tab aus der Reiterschiene nach oben); F6 geht nach der Reihenfolge im Baum und beginnt im Inhalt.
        KeyboardNavigation.SetTabIndex(this, 0);
        Cursor = new Cursor(StandardCursorType.SizeWestEast);
        Classes.Add("sidepanelgrip");
        this.Bind(AutomationProperties.NameProperty, new TExtension(TextKeys.Keys.Shell.Panel.GripName).ProvideValue());
        this.Bind(ToolTip.TipProperty, new TExtension(TextKeys.Keys.Shell.Panel.GripTip).ProvideValue());
        // Die Linie ist so hoch wie das Fenster, darunter und darüber ist kein Platz: die Kurzinfo steht links daneben.
        ToolTip.SetPlacement(this, PlacementMode.Left);
        ToolTip.SetHorizontalOffset(this, -ToolTipBehavior.Gap);
        ToolTip.SetVerticalOffset(this, 0);
        // Der Fokusrahmen läge auf der schmalen Linie und finge den Zeiger ab; den Fokus zeigt die Linie selbst in der Akzentfarbe (Styles.axaml).
        FocusAdorner = null;
    }

    public static SidePanelLayout? GetLayout(Control control) => control.GetValue(LayoutProperty);

    public static void SetLayout(Control control, SidePanelLayout? value) => control.SetValue(LayoutProperty, value);

    public static bool GetStaysClear(Control control) => control.GetValue(StaysClearProperty);

    public static void SetStaysClear(Control control, bool value) => control.SetValue(StaysClearProperty, value);

    public static bool GetStaysAbove(Control control) => control.GetValue(StaysAboveProperty);

    public static void SetStaysAbove(Control control, bool value) => control.SetValue(StaysAboveProperty, value);

    /// <summary>So breit ist diese Leiste mindestens, z. B. 560 mit dem Formular für die Kundendaten.</summary>
    public double Floor
    {
        get => GetValue(FloorProperty);
        set => SetValue(FloorProperty, value);
    }

    /// <summary>
    /// So breit bleibt der Inhalt dieser Leiste höchstens, wenn sie breit die ganze Fläche nimmt, z. B. beim Termin breiter als 640; daneben gilt kein Deckel.
    /// Eine <see cref="SidePanel"/> deckelt selbst (<see cref="SidePanel.CoversArea"/>).
    /// </summary>
    public double MaxContentWidth
    {
        get => GetValue(MaxContentWidthProperty);
        set => SetValue(MaxContentWidthProperty, value);
    }

    /// <summary>
    /// So viel braucht die Seite neben dieser Leiste bei Schrift „Normal“ mindestens, damit die breite Leiste daneben steht; die Schriftstufe rechnet <see cref="SidePanelLayout"/> ein.
    /// Vorgabe <see cref="SidePanelLayout.BesideBaseWidth"/>, der Kalender 530.
    /// </summary>
    public double MinBesideWidth
    {
        get => GetValue(MinBesideWidthProperty);
        set => SetValue(MinBesideWidthProperty, value);
    }

    private SidePanelLayout? Layout => GetValue(LayoutProperty);

    /// <summary>Die Spalte, in der die Leiste liegt, wenn sie sich die Breite mit anderen teilt (z. B. die Karte neben der Personenliste); sonst der ganze Bereich.</summary>
    private double Available => (OwnColumn()?.ActualWidth ?? _container?.Bounds.Width) is > 0 and var width ? width : double.PositiveInfinity;

    /// <summary>Ein Leistenplatz, der den Inhalt ersetzen würde, lässt ihm beim Ziehen seine Mindestbreite; die ganze Fläche gibt es nur über den Umschalter „breit“.</summary>
    private double Largest => _container is SidePanelHost { ReplacesContent: true } host && Available - host.MinContentWidth >= SidePanelLayout.MinimumWidth
        ? Available - host.MinContentWidth
        : Available;

    private double Current => _panel is SidePanel panel ? panel.OwnWidth : _panel?.Width ?? SidePanelLayout.MinimumWidth;

    private double Fit(double width) => Math.Min(Math.Min(Math.Max(width, Floor), Math.Max(Largest, SidePanelLayout.MinimumWidth)), Available);

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _panel = this.GetVisualAncestors().OfType<Border>().FirstOrDefault(b => b.Classes.Contains("sidepanel"));
        // Sonst gälte TabIndex 0 im ganzen Fenster, und die Linie wäre der erste Tab-Stopp der App statt der Leiste.
        if (_panel is not null)
        {
            KeyboardNavigation.SetTabNavigation(_panel, KeyboardNavigationMode.Local);
        }

        var parent = _panel?.GetVisualParent();
        // Ein bloßes Panel als Hülle (z. B. in den Berichten) ist nur so breit wie die Leiste selbst.
        while (parent is not null && parent.GetType() == typeof(Panel))
        {
            parent = parent.GetVisualParent();
        }

        _container = parent as Control;
        // Das Kind des Bereichs, in dem die Leiste steckt: sie selbst oder ihre Hülle.
        _slot = _panel?.GetSelfAndVisualAncestors().OfType<Control>().FirstOrDefault(c => c.GetVisualParent() == _container);
        if (_panel is not null)
        {
            _panel.PropertyChanged += OnSurroundingsChanged;
        }

        if (_slot is not null && _slot != _panel)
        {
            _slot.PropertyChanged += OnSurroundingsChanged;
        }

        if (_container is not null)
        {
            _container.PropertyChanged += OnSurroundingsChanged;
        }

        Watch(Layout);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Watch(null);
        Cover(false);
        Overlap(0);
        if (_slot is not null && _slot != _panel)
        {
            _slot.PropertyChanged -= OnSurroundingsChanged;
        }

        if (_panel is not null)
        {
            _panel.PropertyChanged -= OnSurroundingsChanged;
        }

        if (_container is not null)
        {
            _container.PropertyChanged -= OnSurroundingsChanged;
        }

        (_panel, _container, _slot) = (null, null, null);
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LayoutProperty && _panel is not null)
        {
            Watch(Layout);
        }
        else if (change.Property == FloorProperty || change.Property == MaxContentWidthProperty || change.Property == MinBesideWidthProperty)
        {
            Apply();
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (Layout is not null && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _dragStartX = e.GetPosition(_container).X;
            _dragStartWidth = Current;
            e.Pointer.Capture(this);
            e.Handled = true;
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_dragStartX is { } start)
        {
            Resize(_dragStartWidth + start - e.GetPosition(_container).X);
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        EndDrag();
        e.Pointer.Capture(null);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        EndDrag();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.KeyModifiers != KeyModifiers.None || Layout is null)
        {
            return;
        }

        // Die Linie wandert mit dem Pfeil: nach links wird die Leiste breiter.
        double? width = e.Key switch
        {
            Key.Left => Current + Step,
            Key.Right => Current - Step,
            Key.Home => SidePanelLayout.MinimumWidth,
            Key.End => Largest,
            _ => null,
        };
        if (width is { } asked)
        {
            Resize(asked);
            Layout.Save();
            e.Handled = true;
        }
    }

    private void EndDrag()
    {
        if (_dragStartX is not null)
        {
            _dragStartX = null;
            Layout?.Save();
        }
    }

    /// <summary>Nur eine sichtbare Änderung wird gemerkt: an Mindest- oder Höchstbreite bliebe sonst ein Wert stehen, den niemand eingestellt hat.</summary>
    private void Resize(double width)
    {
        var fitted = Fit(width);
        if (Layout is { } layout && Math.Abs(fitted - Current) >= 0.5)
        {
            layout.Width = fitted;
        }
    }

    private void Watch(SidePanelLayout? layout)
    {
        if (_watched is not null)
        {
            _watched.PropertyChanged -= OnLayoutChanged;
        }

        _watched = layout;
        if (layout is not null)
        {
            layout.PropertyChanged += OnLayoutChanged;
        }

        Apply();
    }

    private void OnLayoutChanged(object? sender, PropertyChangedEventArgs e) => Apply();

    private void OnSurroundingsChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == BoundsProperty && sender == _container || e.Property == IsVisibleProperty && sender != _container)
        {
            Apply();
        }
    }

    private void Apply()
    {
        if (_panel is null)
        {
            return;
        }

        var layout = Layout;
        var wide = layout?.IsWide == true;
        var wideWidth = Math.Max(layout?.WideWidth ?? 0, Floor);
        var beside = wide && StandsBeside(layout!, wideWidth);
        var covers = wide && !beside;
        var width = covers && double.IsFinite(Available) ? Available
            : beside ? wideWidth
            : Fit(layout?.Width ?? SidePanelLayout.MinimumWidth);
        Classes.Set("wide", wide);
        // Die Inhaltsbreite zuerst: wer auf die neue Breite hört, liest sie mit.
        if (_panel is SidePanel panel)
        {
            panel.CoversArea = covers;
            panel.OwnWidth = width;
        }
        else
        {
            if (_panel.Child is { } child)
            {
                child.MaxWidth = covers ? MaxContentWidth : double.PositiveInfinity;
            }

            _panel.Width = width;
        }

        var isShown = _panel.IsVisible && _slot?.IsVisible == true;
        Cover(covers && isShown);
        Overlap(isShown && !wide && IsDraggedOverContent(layout, width) ? width : 0);
    }

    /// <summary>
    /// Von Hand breiter gezogen als die Mindestbreite dieser Leiste, und dem Inhalt bliebe daneben weniger, als ihm im kleinsten Fenster neben der normalen Leiste bleibt.
    /// Einen Leistenplatz (<see cref="SidePanelHost"/>) betrifft das nicht, er legt seine Leiste selbst über den Inhalt.
    /// </summary>
    private bool IsDraggedOverContent(SidePanelLayout? layout, double width) =>
        layout is not null && layout.Width > Math.Max(Floor, SidePanelLayout.MinimumWidth) && IsInAutoColumn() && double.IsFinite(Available)
        && Available - width < layout.MinBesideWidth(Math.Min(MinBesideWidth, SidePanelLayout.BesideDraggedWidth));

    /// <summary>Zieht die Leiste um ihre Breite nach links aus der Spalte; die Spalte wird 0 breit und der Inhalt so breit wie die Seite. Rang wie bei <see cref="Cover"/>.</summary>
    private void Overlap(double width)
    {
        if (width == _overlapWidth)
        {
            return;
        }

        _overlap.ForEach(margin => margin.Dispose());
        _overlap.Clear();
        _overlapWidth = width;
        if (width <= 0 || _slot is null || _container is null)
        {
            return;
        }

        void SetMargin(Control control, Thickness margin)
        {
            if (control.SetValue(MarginProperty, margin, BindingPriority.Animation) is { } set)
            {
                _overlap.Add(set);
            }
        }

        SetMargin(_slot, new Thickness(-width, 0, 0, 0));
        foreach (var clear in _container.GetVisualDescendants().OfType<Control>().Where(GetStaysClear).ToList())
        {
            SetMargin(clear, clear.Margin + new Thickness(0, 0, width, 0));
        }
    }

    /// <summary>
    /// Die breite Leiste steht neben dem Inhalt, wenn ihr Platz mitwächst (Auto-Spalte) oder der Leistenplatz sie daneben stellt, und dem Inhalt mindestens
    /// <see cref="MinBesideWidth"/> (mit der Schriftstufe) bleibt, im Leistenplatz auch dessen <see cref="SidePanelHost.MinContentWidth"/>. Die Antwort hängt nur an der Breite des Bereichs,
    /// nicht an der Leiste: so schaukelt das Layout nicht.
    /// </summary>
    private bool StandsBeside(SidePanelLayout layout, double width)
    {
        var host = _container as SidePanelHost;
        return (host is not null || IsInAutoColumn()) && double.IsFinite(Available) && Available - width >= Math.Max(layout.MinBesideWidth(MinBesideWidth), host?.MinContentWidth ?? 0);
    }

    private bool IsInAutoColumn() => _container is Grid { ColumnDefinitions.Count: > 1 } grid && _slot is not null && grid.ColumnDefinitions[Grid.GetColumn(_slot)].Width.IsAuto;

    private ColumnDefinition? OwnColumn() => _container is Grid { ColumnDefinitions.Count: > 1 } grid && _slot is not null
        && grid.ColumnDefinitions[Grid.GetColumn(_slot)] is { Width.IsAuto: false } column
            ? column
            : null;

    /// <summary>
    /// Ausblenden mit dem Rang einer Animation: er liegt über Bindungen und eigenen Werten, und beim Freigeben gilt wieder, was die Seite selbst will.
    /// </summary>
    private void Cover(bool cover)
    {
        if (cover == _covers)
        {
            return;
        }

        _covers = cover;
        _container?.Classes.Set(CoveredClass, cover);
        if (!cover)
        {
            _covered.ForEach(hidden => hidden.Dispose());
            _covered.Clear();
            return;
        }

        if (_container is Panel container && _slot is not null)
        {
            foreach (var sibling in container.Children.Where(IsCovered).ToList())
            {
                if (sibling.SetValue(IsVisibleProperty, false, BindingPriority.Animation) is { } hidden)
                {
                    _covered.Add(hidden);
                }
            }
        }
    }

    private bool IsCovered(Control sibling)
    {
        if (sibling == _slot || IsPanelSlot(sibling) || GetStaysAbove(sibling))
        {
            return false;
        }

        if (_container is not Grid)
        {
            return true;
        }

        var sharesRows = Grid.GetRow(sibling) < Grid.GetRow(_slot!) + Grid.GetRowSpan(_slot!) && Grid.GetRow(_slot!) < Grid.GetRow(sibling) + Grid.GetRowSpan(sibling);
        return sharesRows && (OwnColumn() is null || Grid.GetColumn(sibling) == Grid.GetColumn(_slot!));
    }

    /// <summary>Eine andere Leiste oder ihre Hülle: Sie blendet sich selbst ein und aus.</summary>
    private static bool IsPanelSlot(Control control) => control is Border border && border.Classes.Contains("sidepanel")
        || control.GetType() == typeof(Panel) && ((Panel)control).Children is { Count: > 0 } children && children.All(IsPanelSlot);

    private sealed class Peer(SidePanelGrip owner) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Thumb;

        protected override bool IsContentElementCore() => true;

        protected override bool IsControlElementCore() => true;
    }
}
