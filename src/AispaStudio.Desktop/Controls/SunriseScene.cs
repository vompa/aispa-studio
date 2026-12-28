using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Sonnenaufgang über dem Wasser auf der Markenfläche (Design-Brief 5.31): Sonne mit zwei Ringen, zwei Hügel, Spiegelung und Wellen. Alle Maße sind Anteile
/// der eigenen Größe, die Farben kommen als Token aus der Ansicht; das Installationsbild (<c>packaging/setup-splash.html</c>) zeichnet dieselbe Szene.
/// Reine Zierde: ohne Bewegung und für Screenreader nicht vorhanden.
/// </summary>
public sealed class SunriseScene : Control
{
    /// <summary>Höhe des Wasserspiegels als Anteil der Höhe.</summary>
    private const double Horizon = 0.70;

    private const int Glints = 6;
    private const int Waves = 5;

    public static readonly StyledProperty<IBrush?> SunProperty = AvaloniaProperty.Register<SunriseScene, IBrush?>(nameof(Sun));

    public static readonly StyledProperty<IBrush?> OuterRingProperty = AvaloniaProperty.Register<SunriseScene, IBrush?>(nameof(OuterRing));

    public static readonly StyledProperty<IBrush?> InnerRingProperty = AvaloniaProperty.Register<SunriseScene, IBrush?>(nameof(InnerRing));

    public static readonly StyledProperty<IBrush?> FrontHillProperty = AvaloniaProperty.Register<SunriseScene, IBrush?>(nameof(FrontHill));

    /// <summary>Farbe des hinteren Hügels und der Wellen.</summary>
    public static readonly StyledProperty<IBrush?> BackHillProperty = AvaloniaProperty.Register<SunriseScene, IBrush?>(nameof(BackHill));

    static SunriseScene()
    {
        AffectsRender<SunriseScene>(SunProperty, OuterRingProperty, InnerRingProperty, FrontHillProperty, BackHillProperty);
        IsHitTestVisibleProperty.OverrideDefaultValue<SunriseScene>(false);
    }

    public SunriseScene() => AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);

    public IBrush? Sun
    {
        get => GetValue(SunProperty);
        set => SetValue(SunProperty, value);
    }

    public IBrush? OuterRing
    {
        get => GetValue(OuterRingProperty);
        set => SetValue(OuterRingProperty, value);
    }

    public IBrush? InnerRing
    {
        get => GetValue(InnerRingProperty);
        set => SetValue(InnerRingProperty, value);
    }

    public IBrush? FrontHill
    {
        get => GetValue(FrontHillProperty);
        set => SetValue(FrontHillProperty, value);
    }

    public IBrush? BackHill
    {
        get => GetValue(BackHillProperty);
        set => SetValue(BackHillProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var (width, height) = (Bounds.Width, Bounds.Height);
        if (width <= 0 || height <= 0)
        {
            return;
        }

        // Auf ganze Gerätepixel: zwischen zwei Pixeln schiene die Sonne an der Kante als Haarlinie durch den Hügel.
        var water = LayoutHelper.RoundLayoutValue(height * Horizon, LayoutHelper.GetLayoutScale(this));
        var radius = Math.Min(width, height) * 0.15;
        var sun = new Point(width * 0.68, water - radius * 0.35);
        using (context.PushClip(new Rect(0, 0, width, water)))
        {
            context.DrawEllipse(OuterRing, null, sun, radius * 1.75, radius * 1.75);
            context.DrawEllipse(InnerRing, null, sun, radius * 1.35, radius * 1.35);
            context.DrawEllipse(Sun, null, sun, radius, radius);
            context.DrawGeometry(BackHill, null, Hill(width, water, peak: water - radius, center: 0.10, end: 0.62));
            context.DrawGeometry(FrontHill, null, Hill(width, water, peak: water - radius * 0.55, center: 0.30, end: 0.80));
        }

        DrawReflection(context, sun.X, water, height, radius);
        DrawWaves(context, width, water, height, radius);
    }

    private void DrawReflection(DrawingContext context, double centerX, double water, double height, double radius)
    {
        var pen = new Pen(Sun, Math.Max(2, radius * 0.035), lineCap: PenLineCap.Round);
        for (var i = 0; i < Glints; i++)
        {
            var half = radius * (0.95 - i * 0.13);
            using (context.PushOpacity(0.9 - i * 0.13))
            {
                context.DrawGeometry(null, pen, Wave(new Point(centerX - half, water + (height - water) * (0.10 + i * 0.12)), half * 2, radius * 0.05));
            }
        }
    }

    private void DrawWaves(DrawingContext context, double width, double water, double height, double radius)
    {
        var pen = new Pen(BackHill, Math.Max(2, radius * 0.03), lineCap: PenLineCap.Round);
        for (var i = 0; i < Waves; i++)
        {
            var start = new Point(width * (i % 2 == 0 ? 0.12 : 0.04), water + (height - water) * (0.18 + i * 0.17));
            context.DrawGeometry(null, pen, Wave(start, width * (0.30 - i * 0.02), radius * 0.07));
        }
    }

    /// <summary>Sanfte Kuppe mit dem Gipfel bei <paramref name="center"/>, die bei <paramref name="end"/> (Anteile der Breite) flach ins Wasser läuft.</summary>
    private static StreamGeometry Hill(double width, double water, double peak, double center, double end)
    {
        var geometry = new StreamGeometry();
        using var path = geometry.Open();
        path.BeginFigure(new Point(-width * 0.2, water), isFilled: true);
        path.CubicBezierTo(new Point(width * (center - 0.30), water), new Point(width * (center - 0.18), peak), new Point(width * center, peak));
        path.CubicBezierTo(new Point(width * (center + 0.18), peak), new Point(width * (end - 0.22), water), new Point(width * end, water));
        path.EndFigure(isClosed: true);
        return geometry;
    }

    /// <summary>Eine Linie mit einem Bogen nach oben und einem nach unten.</summary>
    private static StreamGeometry Wave(Point start, double length, double rise)
    {
        var geometry = new StreamGeometry();
        using var path = geometry.Open();
        var middle = new Point(start.X + length / 2, start.Y);
        path.BeginFigure(start, isFilled: false);
        path.QuadraticBezierTo(new Point(start.X + length / 4, start.Y - rise), middle);
        path.QuadraticBezierTo(new Point(start.X + length * 3 / 4, start.Y + rise), new Point(start.X + length, start.Y));
        path.EndFigure(isClosed: false);
        return geometry;
    }
}
