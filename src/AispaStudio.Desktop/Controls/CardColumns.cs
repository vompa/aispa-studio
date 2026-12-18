using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Spaltenraster für Karten unterschiedlicher Höhe (Design-Brief 5.5, T-152): so viele gleich breite Spalten, wie mit <see cref="MinColumnWidth"/> und <see cref="Spacing"/> in die Breite passen,
/// höchstens so viele wie sichtbare Karten. Jede Karte kommt der Reihe nach in die aktuell kürzeste Spalte (bei Gleichstand die linke) und ist so hoch wie ihr Inhalt, nicht gestreckt.
/// Eine Karte mit <see cref="ColumnSpanProperty"/> n liegt in den n benachbarten Spalten, deren größte Höhe am kleinsten ist, und setzt sie alle auf ihre Unterkante.
/// Eine Karte mit <see cref="ColumnProperty"/> steht ab zwei Spalten fest in dieser Spalte unter ihrem Vorgänger dort; bei einer Spalte stehen alle Karten der Reihe nach untereinander.
/// Ein ausgeblendetes oder leeres Kind nimmt keinen Platz. Die Reihenfolge der Kinder ist die Tab-Reihenfolge; haben Karten eine feste Spalte, führt Tab ab zwei Spalten
/// erst durch die linke, dann durch die nächste Spalte (jede Karte eine Gruppe mit ihrer Spalte als <see cref="KeyboardNavigation.TabIndexProperty"/>), bei einer Spalte wieder der Reihe nach.
/// </summary>
public sealed class CardColumns : Panel
{
    public static readonly StyledProperty<double> MinColumnWidthProperty = AvaloniaProperty.Register<CardColumns, double>(nameof(MinColumnWidth), 380);

    public static readonly StyledProperty<double> SpacingProperty = AvaloniaProperty.Register<CardColumns, double>(nameof(Spacing));

    /// <summary>Zahl der Spalten, über die sich eine Karte erstreckt (Vorgabe 1, höchstens die Spaltenzahl).</summary>
    public static readonly AttachedProperty<int> ColumnSpanProperty = AvaloniaProperty.RegisterAttached<CardColumns, Control, int>("ColumnSpan", 1);

    /// <summary>Feste Spalte einer Karte (0 = links); ohne Angabe (-1) kommt sie in die kürzeste Spalte. Bei einer Spalte ohne Wirkung.</summary>
    public static readonly AttachedProperty<int> ColumnProperty = AvaloniaProperty.RegisterAttached<CardColumns, Control, int>("Column", -1);

    /// <summary>Höchstzahl der Spalten (Vorgabe unbegrenzt), z. B. zwei beim Termin in der breiten Leiste.</summary>
    public static readonly StyledProperty<int> MaxColumnsProperty = AvaloniaProperty.Register<CardColumns, int>(nameof(MaxColumns), int.MaxValue);

    static CardColumns()
    {
        AffectsMeasure<CardColumns>(MinColumnWidthProperty, SpacingProperty, MaxColumnsProperty);
        ColumnSpanProperty.Changed.AddClassHandler<Control>((control, _) => (control.Parent as CardColumns)?.InvalidateMeasure());
        ColumnProperty.Changed.AddClassHandler<Control>((control, _) => (control.Parent as CardColumns)?.InvalidateMeasure());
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

    /// <summary>Höchstzahl der Spalten, auch wenn mehr in die Breite passen.</summary>
    public int MaxColumns
    {
        get => GetValue(MaxColumnsProperty);
        set => SetValue(MaxColumnsProperty, value);
    }

    private double _measuredWidth = double.NaN;
    private int _measuredColumns = 1;

    /// <summary>Spalten bei der letzten Anordnung.</summary>
    public int Columns { get; private set; } = 1;

    public static int GetColumnSpan(Control control) => control.GetValue(ColumnSpanProperty);

    public static void SetColumnSpan(Control control, int value) => control.SetValue(ColumnSpanProperty, value);

    public static int GetColumn(Control control) => control.GetValue(ColumnProperty);

    public static void SetColumn(Control control, int value) => control.SetValue(ColumnProperty, value);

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

        OrderTabs(visible, rects, columnWidth);
        return finalSize;
    }

    /// <summary>Tab spaltenweise, sobald Karten mit fester Spalte nebeneinander stehen; Verwender ohne feste Spalte bleiben unberührt.</summary>
    private void OrderTabs(List<Control> visible, List<Rect> rects, double columnWidth)
    {
        if (!Children.Any(c => GetColumn(c) >= 0))
        {
            return;
        }

        var byColumn = Columns > 1;
        KeyboardNavigation.SetTabNavigation(this, byColumn ? KeyboardNavigationMode.Local : KeyboardNavigationMode.Continue);
        foreach (var child in Children)
        {
            var index = visible.IndexOf(child);
            if (byColumn && index >= 0)
            {
                KeyboardNavigation.SetTabNavigation(child, KeyboardNavigationMode.Local);
                KeyboardNavigation.SetTabIndex(child, (int)Math.Round(rects[index].X / (columnWidth + Spacing)));
            }
            else
            {
                child.ClearValue(KeyboardNavigation.TabNavigationProperty);
                child.ClearValue(KeyboardNavigation.TabIndexProperty);
            }
        }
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
            var first = columns > 1 && GetColumn(child) >= 0 ? Math.Min(GetColumn(child), columns - span) : FirstColumn(bottoms, span);
            var top = bottoms.Skip(first).Take(span).Max();
            var height = child.DesiredSize.Height;
            rects.Add(new Rect(first * (columnWidth + Spacing), top, SpanWidth(columnWidth, span), height));
            // Ein leeres Kind (etwa ein ContentControl ohne Inhalt) bekommt keinen Abstand, sonst stünde dort eine Lücke.
            if (height <= 0)
            {
                continue;
            }

            for (var column = first; column < first + span; column++)
            {
                bottoms[column] = top + height + Spacing;
            }
        }

        return (rects, Math.Max(0, bottoms.Max() - Spacing));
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
        Math.Max(1, Math.Min(Math.Min((int)Math.Floor((width + Spacing) / (MinColumnWidth + Spacing)), cards), MaxColumns));

    private double ColumnWidth(double width, int columns) => Math.Max(0, (width - (columns - 1) * Spacing) / columns);
}
