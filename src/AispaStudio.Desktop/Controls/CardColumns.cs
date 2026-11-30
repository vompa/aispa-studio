using Avalonia;
using Avalonia.Controls;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Spaltenraster für Karten unterschiedlicher Höhe (Design-Brief 5.5, T-152): so viele gleich breite Spalten, wie mit <see cref="MinColumnWidth"/> und <see cref="Spacing"/> in die Breite passen,
/// höchstens so viele wie sichtbare Karten. Jede Karte kommt der Reihe nach in die aktuell kürzeste Spalte (bei Gleichstand die linke) und ist so hoch wie ihr Inhalt, nicht gestreckt.
/// Eine Karte mit <see cref="ColumnSpanProperty"/> n liegt in den n benachbarten Spalten, deren größte Höhe am kleinsten ist, und setzt sie alle auf ihre Unterkante.
/// Ein ausgeblendetes Kind nimmt keinen Platz; die Reihenfolge der Kinder bleibt die Tab-Reihenfolge.
/// </summary>
public sealed class CardColumns : Panel
{
    public static readonly StyledProperty<double> MinColumnWidthProperty = AvaloniaProperty.Register<CardColumns, double>(nameof(MinColumnWidth), 380);

    public static readonly StyledProperty<double> SpacingProperty = AvaloniaProperty.Register<CardColumns, double>(nameof(Spacing));

    /// <summary>Zahl der Spalten, über die sich eine Karte erstreckt (Vorgabe 1, höchstens die Spaltenzahl).</summary>
    public static readonly AttachedProperty<int> ColumnSpanProperty = AvaloniaProperty.RegisterAttached<CardColumns, Control, int>("ColumnSpan", 1);

    static CardColumns()
    {
        AffectsMeasure<CardColumns>(MinColumnWidthProperty, SpacingProperty);
        ColumnSpanProperty.Changed.AddClassHandler<Control>((control, _) => (control.Parent as CardColumns)?.InvalidateMeasure());
    }

    /// <summary>Mindestbreite einer Spalte; darunter entfällt eine Spalte.</summary>
    public double MinColumnWidth
    {
        get => GetValue(MinColumnWidthProperty);
        set => SetValue(MinColumnWidthProperty, value);
    }

    /// <summary>Abstand zwischen Spalten und zwischen Karten.</summary>
    public double Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    private double _measuredWidth = double.NaN;
    private int _measuredColumns = 1;

    /// <summary>Spalten bei der letzten Anordnung.</summary>
    public int Columns { get; private set; } = 1;

    public static int GetColumnSpan(Control control) => control.GetValue(ColumnSpanProperty);

    public static void SetColumnSpan(Control control, int value) => control.SetValue(ColumnSpanProperty, value);

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? MinColumnWidth : availableSize.Width;
        var visible = Children.Where(c => c.IsVisible).ToList();
        var columns = ColumnsFor(width, visible.Count);
        var columnWidth = ColumnWidth(width, columns);
        MeasureCards(visible, columns, columnWidth);
        _measuredWidth = width;
        _measuredColumns = columns;
        return new Size(width, Place(visible, columns, columnWidth).Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var visible = Children.Where(c => c.IsVisible).ToList();
        // Gemessene Aufteilung beibehalten: bei gebrochener Breite (1155,5 gemessen, 1156 angeordnet) läge sonst eine andere Spaltenzahl an, als die Karten gemessen wurden.
        if (Math.Abs(finalSize.Width - _measuredWidth) <= 1 && _measuredColumns <= Math.Max(1, visible.Count))
        {
            Columns = _measuredColumns;
        }
        else
        {
            Columns = ColumnsFor(finalSize.Width, visible.Count);
            MeasureCards(visible, Columns, ColumnWidth(finalSize.Width, Columns));
        }

        var columnWidth = ColumnWidth(finalSize.Width, Columns);
        var (rects, _) = Place(visible, Columns, columnWidth);
        for (var i = 0; i < visible.Count; i++)
        {
            visible[i].Arrange(rects[i]);
        }

        return finalSize;
    }

    private void MeasureCards(List<Control> visible, int columns, double columnWidth)
    {
        foreach (var child in visible)
        {
            child.Measure(new Size(SpanWidth(columnWidth, SpanOf(child, columns)), double.PositiveInfinity));
        }
    }

    private (List<Rect> Rects, double Height) Place(List<Control> visible, int columns, double columnWidth)
    {
        var bottoms = new double[columns];
        var rects = new List<Rect>(visible.Count);
        foreach (var child in visible)
        {
            var span = SpanOf(child, columns);
            var first = FirstColumn(bottoms, span);
            var top = bottoms.Skip(first).Take(span).Max();
            var height = child.DesiredSize.Height;
            rects.Add(new Rect(first * (columnWidth + Spacing), top, SpanWidth(columnWidth, span), height));
            for (var column = first; column < first + span; column++)
            {
                bottoms[column] = top + height + Spacing;
            }
        }

        return (rects, visible.Count == 0 ? 0 : bottoms.Max() - Spacing);
    }

    private static int FirstColumn(double[] bottoms, int span)
    {
        var best = 0;
        var bestTop = double.MaxValue;
        for (var first = 0; first + span <= bottoms.Length; first++)
        {
            var top = bottoms.Skip(first).Take(span).Max();
            if (top < bestTop)
            {
                best = first;
                bestTop = top;
            }
        }

        return best;
    }

    private static int SpanOf(Control child, int columns) => Math.Clamp(GetColumnSpan(child), 1, columns);

    private double SpanWidth(double columnWidth, int span) => span * columnWidth + (span - 1) * Spacing;

    private int ColumnsFor(double width, int cards) =>
        Math.Max(1, Math.Min((int)Math.Floor((width + Spacing) / (MinColumnWidth + Spacing)), cards));

    private double ColumnWidth(double width, int columns) => Math.Max(0, (width - (columns - 1) * Spacing) / columns);
}
