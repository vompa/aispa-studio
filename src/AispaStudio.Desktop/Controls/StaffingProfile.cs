using System.Globalization;
using System.Windows.Input;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Media;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Besetzung eines Tages als Stufenprofil (Brief 5.32): je Stufe Fläche mit Oberkante und darüber die Zahl, eine Lücke über die volle Höhe mit Warndreieck und „0“.
/// Zeigen mit der Maus oder Pfeiltasten links/rechts, Pos1 und Ende wählen eine Stunde (<see cref="HourCommand"/> mit <see cref="RosterHourPick"/>), Verlassen und Esc
/// heben die Wahl auf (<c>null</c>). Für Screenreader ist das Profil ein Schieberegler; der Wertetext ist <see cref="ReadingText"/> und wird höflich angesagt.
/// Gezeichnet, damit sieben Tage mit vielen Stufen leicht bleiben; Farben stehen in Styles.axaml („c|StaffingProfile“).
/// </summary>
public sealed class StaffingProfile : Control
{
    private const double TopLine = 2;

    private const double WarnSize = 14;

    /// <summary>Die gewählte Stunde liegt in accent mit Deckkraft 0,14 hinter dem Profil.</summary>
    private const double HighlightOpacity = 0.14;

    private static readonly Geometry WarnShape = Geometry.Parse(Icons.Warning);

    public static readonly StyledProperty<IReadOnlyList<StaffingStep>?> StepsProperty =
        AvaloniaProperty.Register<StaffingProfile, IReadOnlyList<StaffingStep>?>(nameof(Steps));

    public static readonly StyledProperty<RosterAxis?> AxisProperty = AvaloniaProperty.Register<StaffingProfile, RosterAxis?>(nameof(Axis));

    public static readonly StyledProperty<int> DayIndexProperty = AvaloniaProperty.Register<StaffingProfile, int>(nameof(DayIndex));

    public static readonly StyledProperty<int> SelectedDayProperty = AvaloniaProperty.Register<StaffingProfile, int>(nameof(SelectedDay), -1);

    public static readonly StyledProperty<int> SelectedHourProperty = AvaloniaProperty.Register<StaffingProfile, int>(nameof(SelectedHour), -1);

    public static readonly StyledProperty<string?> ReadingTextProperty = AvaloniaProperty.Register<StaffingProfile, string?>(nameof(ReadingText));

    public static readonly StyledProperty<ICommand?> HourCommandProperty = AvaloniaProperty.Register<StaffingProfile, ICommand?>(nameof(HourCommand));

    public static readonly StyledProperty<IBrush?> FillBrushProperty = AvaloniaProperty.Register<StaffingProfile, IBrush?>(nameof(FillBrush));

    public static readonly StyledProperty<IBrush?> EdgeBrushProperty = AvaloniaProperty.Register<StaffingProfile, IBrush?>(nameof(EdgeBrush));

    public static readonly StyledProperty<IBrush?> TextBrushProperty = AvaloniaProperty.Register<StaffingProfile, IBrush?>(nameof(TextBrush));

    public static readonly StyledProperty<IBrush?> GapBrushProperty = AvaloniaProperty.Register<StaffingProfile, IBrush?>(nameof(GapBrush));

    public static readonly StyledProperty<IBrush?> WarnBrushProperty = AvaloniaProperty.Register<StaffingProfile, IBrush?>(nameof(WarnBrush));

    public static readonly StyledProperty<IBrush?> HighlightBrushProperty = AvaloniaProperty.Register<StaffingProfile, IBrush?>(nameof(HighlightBrush));

    static StaffingProfile()
    {
        FocusableProperty.OverrideDefaultValue<StaffingProfile>(true);
        AutomationProperties.LiveSettingProperty.OverrideDefaultValue<StaffingProfile>(AutomationLiveSetting.Polite);
        AffectsRender<StaffingProfile>(StepsProperty, AxisProperty, DayIndexProperty, SelectedDayProperty, SelectedHourProperty, FillBrushProperty, EdgeBrushProperty,
            TextBrushProperty, GapBrushProperty, WarnBrushProperty, HighlightBrushProperty, TextElement.FontSizeProperty);
        ReadingTextProperty.Changed.AddClassHandler<StaffingProfile>((profile, e) => profile.AnnounceReading(e.OldValue as string, e.NewValue as string));
    }

    public IReadOnlyList<StaffingStep>? Steps
    {
        get => GetValue(StepsProperty);
        set => SetValue(StepsProperty, value);
    }

    /// <summary>Achse der Woche; bestimmt, welche Stunde unter dem Zeiger liegt.</summary>
    public RosterAxis? Axis
    {
        get => GetValue(AxisProperty);
        set => SetValue(AxisProperty, value);
    }

    /// <summary>Welcher Tag (0 bis 6) dieses Profil ist.</summary>
    public int DayIndex
    {
        get => GetValue(DayIndexProperty);
        set => SetValue(DayIndexProperty, value);
    }

    /// <summary>Tag der gewählten Stunde aus dem ViewModel (−1 ohne Wahl); nur wenn er <see cref="DayIndex"/> ist, hebt dieses Profil die Stunde hervor.</summary>
    public int SelectedDay
    {
        get => GetValue(SelectedDayProperty);
        set => SetValue(SelectedDayProperty, value);
    }

    public int SelectedHour
    {
        get => GetValue(SelectedHourProperty);
        set => SetValue(SelectedHourProperty, value);
    }

    /// <summary>Lesezeile der gewählten Stunde („Di. 15.12., 11–12 Uhr: 4 Personen“), der Wertetext des Schiebereglers.</summary>
    public string? ReadingText
    {
        get => GetValue(ReadingTextProperty);
        set => SetValue(ReadingTextProperty, value);
    }

    public ICommand? HourCommand
    {
        get => GetValue(HourCommandProperty);
        set => SetValue(HourCommandProperty, value);
    }

    public IBrush? FillBrush
    {
        get => GetValue(FillBrushProperty);
        set => SetValue(FillBrushProperty, value);
    }

    public IBrush? EdgeBrush
    {
        get => GetValue(EdgeBrushProperty);
        set => SetValue(EdgeBrushProperty, value);
    }

    public IBrush? TextBrush
    {
        get => GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    public IBrush? GapBrush
    {
        get => GetValue(GapBrushProperty);
        set => SetValue(GapBrushProperty, value);
    }

    public IBrush? WarnBrush
    {
        get => GetValue(WarnBrushProperty);
        set => SetValue(WarnBrushProperty, value);
    }

    /// <summary>Farbe der gewählten Stunde (accent); gezeichnet mit Deckkraft 0,14. Den Tastaturfokus zeigt der <c>FocusAdorner</c> aus dem Style.</summary>
    public IBrush? HighlightBrush
    {
        get => GetValue(HighlightBrushProperty);
        set => SetValue(HighlightBrushProperty, value);
    }

    private bool IsSelected => SelectedDay == DayIndex && SelectedHour >= 0;

    /// <summary>Schriftgrad der Zahlen aus dem Style (<c>FontSizeText</c>), damit er mit der Einstellung „Schrift“ wächst.</summary>
    private double NumberSize => GetValue(TextElement.FontSizeProperty);

    /// <summary>Platz über der höchsten Stufe für ihre Zahl.</summary>
    private double NumberSpace => Math.Ceiling(NumberSize * 1.6);

    public override void Render(DrawingContext context)
    {
        var width = Bounds.Width;
        var height = Bounds.Height;
        if (Axis is not { Hours: > 0 } axis || width <= 0)
        {
            return;
        }

        // Durchsichtige Fläche, damit das Zeigen auch über niedrigen Stufen und geschlossenen Stunden ankommt.
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));

        // Die gewählte Stunde liegt hinter den Stufen, damit Fläche und Zahl lesbar bleiben.
        if (IsSelected && HighlightBrush is { } highlight)
        {
            var from = axis.OffsetOf(SelectedHour) * width;
            using (context.PushOpacity(HighlightOpacity))
            {
                context.FillRectangle(highlight, new Rect(from, 0, axis.OffsetOf(SelectedHour + 1) * width - from, height));
            }
        }

        foreach (var step in Steps ?? [])
        {
            var left = step.Start * width;
            var stepWidth = (step.End - step.Start) * width;
            if (step.IsGap)
            {
                context.FillRectangle(GapBrush ?? Brushes.Transparent, new Rect(left, 0, stepWidth, height));
                DrawWarning(context, new Point(left + stepWidth / 2, height / 2));
                DrawNumber(context, "0", left + stepWidth / 2, height / 2 + WarnSize / 2 + 2);
                continue;
            }

            if (step.Count == 0)
            {
                continue;
            }

            var top = height - step.Height * (height - NumberSpace);
            context.FillRectangle(FillBrush ?? Brushes.Transparent, new Rect(left, top, stepWidth, height - top));
            context.FillRectangle(EdgeBrush ?? Brushes.Transparent, new Rect(left, top, stepWidth, TopLine));
            DrawNumber(context, step.Count.ToString(CultureInfo.InvariantCulture), left + stepWidth / 2, top - NumberSpace + 2);
        }
    }

    private void DrawNumber(DrawingContext context, string text, double centerX, double top)
    {
        var formatted = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface(GetValue(TextElement.FontFamilyProperty), FontStyle.Normal, FontWeight.SemiBold), NumberSize, TextBrush ?? Brushes.Black);
        context.DrawText(formatted, new Point(centerX - formatted.Width / 2, top));
    }

    private void DrawWarning(DrawingContext context, Point center)
    {
        var scale = WarnSize / 24;
        using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(center.X - WarnSize / 2, center.Y - WarnSize)))
        {
            context.DrawGeometry(null, new Pen(WarnBrush ?? Brushes.Black, 2 / scale), WarnShape);
        }
    }

    // ---------- Eingabe ----------

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (Axis is { Hours: > 0 } axis && Bounds.Width > 0)
        {
            var hour = axis.StartHour + (int)Math.Floor(Math.Clamp(e.GetPosition(this).X / Bounds.Width, 0, 0.9999) * axis.Hours);
            Pick(hour);
        }
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Clear();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Axis is not { Hours: > 0 } axis || e.Handled)
        {
            return;
        }

        int? hour = e.Key switch
        {
            Key.Left => IsSelected ? Math.Max(axis.StartHour, SelectedHour - 1) : axis.StartHour,
            Key.Right => IsSelected ? Math.Min(axis.EndHour - 1, SelectedHour + 1) : axis.StartHour,
            Key.Home => axis.StartHour,
            Key.End => axis.EndHour - 1,
            _ => null,
        };
        if (hour is { } chosen)
        {
            Pick(chosen);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && IsSelected)
        {
            Clear();
            e.Handled = true;
        }
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        Clear();
    }

    private void Pick(int hour)
    {
        if (!IsSelected || SelectedHour != hour)
        {
            HourCommand?.Execute(new RosterHourPick(DayIndex, hour));
        }
    }

    private void Clear()
    {
        if (IsSelected)
        {
            HourCommand?.Execute(null);
        }
    }

    // ---------- Automation ----------

    private void AnnounceReading(string? oldValue, string? newValue)
    {
        if (IsSelected && ControlAutomationPeer.FromElement(this) is { } peer)
        {
            peer.RaisePropertyChangedEvent(ValuePatternIdentifiers.ValueProperty, oldValue, newValue);
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ProfilePeer(this);

    /// <summary>Schieberegler über die Stunden der Achse; der Wert ist die Stunde, der Wertetext die Lesezeile.</summary>
    private sealed class ProfilePeer(StaffingProfile owner) : ControlAutomationPeer(owner), IRangeValueProvider, IValueProvider
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Slider;

        private RosterAxis Axis => owner.Axis ?? new RosterAxis(0, 1);

        public bool IsReadOnly => false;

        public double Minimum => Axis.StartHour;

        public double Maximum => Axis.EndHour - 1;

        public double Value => owner.IsSelected ? owner.SelectedHour : Axis.StartHour;

        public double SmallChange => 1;

        public double LargeChange => 3;

        string IValueProvider.Value => owner.IsSelected ? owner.ReadingText ?? string.Empty : string.Empty;

        public void SetValue(double value) => owner.Pick((int)Math.Clamp(Math.Round(value), Minimum, Maximum));

        public void SetValue(string? value)
        {
            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var hour))
            {
                SetValue(hour);
            }
        }
    }
}
