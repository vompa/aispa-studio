using Avalonia;
using Avalonia.Controls;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Legt Dienst-Balken eines Tages nach ihrer Uhrzeit in die Breite (Brief 5.8, 5.32): Anfang und Ende als Anteil der Achse (angehängte Eigenschaften <c>Start</c> und <c>End</c>).
/// Ein Balken ist mindestens 42 breit und nie schmaler als sein Text (nie „…“). Wird er dadurch breiter als sein Anteil, bleibt er innerhalb der Spalte und schiebt sich
/// nicht über den nächsten Balken eines geteilten Dienstes. Reicht die Spalte nicht für alle Balken in Textbreite (geteilter Dienst in einer schmalen Spalte),
/// teilen sie sich die Spalte im Verhältnis ihrer Breiten: kein Balken liegt über einem anderen, zwischen Nachbarn bleiben 2 px, wenn die Breite es hergibt.
/// Ein Balken, der schmaler wird als sein Inhalt, misst ihn noch einmal in der endgültigen Breite, damit ein langer Standortname mit „…“ kürzt statt herauszuragen.
/// </summary>
public sealed class ShiftLane : Panel
{
    /// <summary>Mindestbreite eines Balkens.</summary>
    public const double MinBarWidth = 42;

    /// <summary>Abstand zwischen Nachbarbalken, auch beim Schrumpfen, solange die Breite es hergibt.</summary>
    public const double BarGap = 2;

    public static readonly AttachedProperty<double> StartProperty = AvaloniaProperty.RegisterAttached<ShiftLane, Control, double>("Start");

    public static readonly AttachedProperty<double> EndProperty = AvaloniaProperty.RegisterAttached<ShiftLane, Control, double>("End");

    /// <summary>Breite jedes Balkens, in der sein Inhalt ungekürzt Platz hat.</summary>
    private readonly Dictionary<Control, double> _naturalWidths = [];

    static ShiftLane()
    {
        AffectsParentMeasure<ShiftLane>(StartProperty, EndProperty);
    }

    public static double GetStart(Control control) => control.GetValue(StartProperty);

    public static void SetStart(Control control, double value) => control.SetValue(StartProperty, value);

    public static double GetEnd(Control control) => control.GetValue(EndProperty);

    public static void SetEnd(Control control, double value) => control.SetValue(EndProperty, value);

    protected override Size MeasureOverride(Size availableSize)
    {
        _naturalWidths.Clear();
        foreach (var child in Children)
        {
            child.Measure(new Size(double.PositiveInfinity, availableSize.Height));
            _naturalWidths[child] = child.DesiredSize.Width;
        }

        if (!double.IsInfinity(availableSize.Width))
        {
            foreach (var (bar, _, width) in PlacesOf(availableSize.Width).Where(p => p.Width < _naturalWidths[p.Bar]))
            {
                bar.Measure(new Size(width, availableSize.Height));
            }
        }

        var height = Children.Select(c => c.DesiredSize.Height).DefaultIfEmpty(0).Max();
        return new Size(double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (var (bar, left, width) in PlacesOf(finalSize.Width))
        {
            bar.Arrange(new Rect(left, 0, width, finalSize.Height));
        }

        return finalSize;
    }

    /// <summary>Lage und Breite jedes Balkens in einer Spalte der Breite <paramref name="width"/>.</summary>
    private List<(Control Bar, double Left, double Width)> PlacesOf(double width)
    {
        var bars = Children.OrderBy(GetStart).ToList();
        var widths = bars.Select(bar => Math.Min(width, Math.Max(Math.Max(MinBarWidth, _naturalWidths.GetValueOrDefault(bar)), (GetEnd(bar) - GetStart(bar)) * width))).ToArray();
        var gaps = BarGap * Math.Max(0, bars.Count - 1);
        var room = width - gaps > 0 ? width - gaps : width;
        var total = widths.Sum();
        var scale = total > room && total > 0 ? room / total : 1;
        var gap = room < width ? BarGap : 0;
        var places = bars.Select((bar, i) =>
        {
            var barWidth = widths[i] * scale;
            return (Left: Math.Clamp(GetStart(bar) * width, 0, Math.Max(0, width - barWidth)), Width: barWidth);
        }).ToArray();

        // Erst nach rechts aus der Überdeckung schieben, dann vom rechten Rand zurück; so bleiben alle Balken in der Spalte und nebeneinander.
        for (var i = 1; i < places.Length; i++)
        {
            places[i].Left = Math.Max(places[i].Left, places[i - 1].Left + places[i - 1].Width + gap);
        }

        for (var i = places.Length - 1; i >= 0; i--)
        {
            var right = i == places.Length - 1 ? width : places[i + 1].Left - gap;
            places[i].Left = Math.Max(0, Math.Min(places[i].Left, right - places[i].Width));
        }

        return [.. bars.Select((bar, i) => (bar, Math.Round(places[i].Left), Math.Round(places[i].Width)))];
    }
}
