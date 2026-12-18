using Avalonia;
using Avalonia.Controls;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Spaltenteilung des Wochenplans (Brief 5.32): links die Namensspalte (<see cref="NameWidth"/>), dahinter sieben Tage. Geschlossene Tage (<see cref="ClosedDays"/>) sind 96 breit,
/// die übrigen teilen sich den Rest gleich. Kopf, jede Personenzeile und die Besetzung nutzen dieselbe Teilung; die Kanten liegen auf ganzen Pixeln, damit sie bündig sind.
/// Ein Kind sitzt über die angehängten Eigenschaften <c>Day</c> (−1 = Namensspalte, 0 bis 6) und <c>DaySpan</c> (Zahl der Tage, für einen mehrtägigen Abwesenheitsbalken).
/// </summary>
public sealed class RosterDayColumns : Panel
{
    /// <summary>Breite eines geschlossenen Tages.</summary>
    public const double ClosedWidth = 96;

    private const int DayCount = 7;

    public static readonly StyledProperty<double> NameWidthProperty = AvaloniaProperty.Register<RosterDayColumns, double>(nameof(NameWidth));

    public static readonly StyledProperty<IReadOnlyList<bool>?> ClosedDaysProperty =
        AvaloniaProperty.Register<RosterDayColumns, IReadOnlyList<bool>?>(nameof(ClosedDays));

    public static readonly AttachedProperty<int> DayProperty = AvaloniaProperty.RegisterAttached<RosterDayColumns, Control, int>("Day", -1);

    public static readonly AttachedProperty<int> DaySpanProperty = AvaloniaProperty.RegisterAttached<RosterDayColumns, Control, int>("DaySpan", 1);

    static RosterDayColumns()
    {
        AffectsMeasure<RosterDayColumns>(NameWidthProperty, ClosedDaysProperty);
        AffectsParentMeasure<RosterDayColumns>(DayProperty, DaySpanProperty);
    }

    public double NameWidth
    {
        get => GetValue(NameWidthProperty);
        set => SetValue(NameWidthProperty, value);
    }

    /// <summary>Je Tag, ob er geschlossen ist (<c>RosterTimeline.ClosedDays</c>); ohne Angabe sind alle Tage gleich breit.</summary>
    public IReadOnlyList<bool>? ClosedDays
    {
        get => GetValue(ClosedDaysProperty);
        set => SetValue(ClosedDaysProperty, value);
    }

    public static int GetDay(Control control) => control.GetValue(DayProperty);

    public static void SetDay(Control control, int value) => control.SetValue(DayProperty, value);

    public static int GetDaySpan(Control control) => control.GetValue(DaySpanProperty);

    public static void SetDaySpan(Control control, int value) => control.SetValue(DaySpanProperty, value);

    /// <summary>
    /// Die acht Kanten: Beginn jedes Tages und das rechte Ende. Gerundet wird die Summe, nicht jede Breite, damit Rundungsfehler sich nicht aufaddieren und jede Zeile
    /// dieselben Kanten hat.
    /// </summary>
    public static IReadOnlyList<double> Edges(double width, double nameWidth, IReadOnlyList<bool>? closedDays)
    {
        bool Closed(int day) => closedDays is not null && day < closedDays.Count && closedDays[day];
        var closedCount = Enumerable.Range(0, DayCount).Count(Closed);
        var openWidth = DayCount == closedCount ? 0 : Math.Max(0, width - nameWidth - closedCount * ClosedWidth) / (DayCount - closedCount);
        var edges = new double[DayCount + 1];
        var position = nameWidth;
        edges[0] = Math.Round(position);
        for (var day = 0; day < DayCount; day++)
        {
            position += Closed(day) ? ClosedWidth : openWidth;
            edges[day + 1] = Math.Round(position);
        }

        return edges;
    }

    private IReadOnlyList<double> EdgesFor(double width) =>
        Edges(double.IsInfinity(width) ? NameWidth + DayCount * ClosedWidth : width, NameWidth, ClosedDays);

    private static Rect SlotOf(Control child, IReadOnlyList<double> edges, double height)
    {
        var day = GetDay(child);
        if (day < 0)
        {
            return new Rect(0, 0, edges[0], height);
        }

        var first = Math.Clamp(day, 0, DayCount - 1);
        var last = Math.Clamp(first + Math.Max(1, GetDaySpan(child)), first + 1, DayCount);
        return new Rect(edges[first], 0, edges[last] - edges[first], height);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var edges = EdgesFor(availableSize.Width);
        var height = 0.0;
        foreach (var child in Children)
        {
            child.Measure(SlotOf(child, edges, availableSize.Height).Size);
            height = Math.Max(height, child.DesiredSize.Height);
        }

        return new Size(edges[DayCount], height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var edges = EdgesFor(finalSize.Width);
        foreach (var child in Children)
        {
            child.Arrange(SlotOf(child, edges, finalSize.Height));
        }

        return finalSize;
    }
}
