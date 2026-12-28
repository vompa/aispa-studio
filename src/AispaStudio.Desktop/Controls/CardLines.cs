using Avalonia;
using Avalonia.Controls;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Die Zeilen einer Terminkarte untereinander: Jede steht ganz da oder gar nicht, nie halb abgeschnitten (T-525).
/// Das erste Kind ist der Name und steht immer. Danach bekommen die Zeilen mit <c>IsKept</c> ihren Platz (von unten her, die Uhrzeit zuerst),
/// dann der Name seine zweite Zeile, dann der Rest von oben nach unten.
/// </summary>
public sealed class CardLines : Panel
{
    /// <summary>Die Zeile geht dem Umbruch des Namens vor.</summary>
    public static readonly AttachedProperty<bool> IsKeptProperty = AvaloniaProperty.RegisterAttached<CardLines, Control, bool>("IsKept");

    /// <summary>Höhe einer Textzeile des Namens; so viel bleibt ihm immer.</summary>
    public static readonly StyledProperty<double> NameLineHeightProperty = AvaloniaProperty.Register<CardLines, double>(nameof(NameLineHeight));

    /// <summary>Höhe einer Zeile darunter; in weniger Platz wird eine umbrechende Zeile nicht mehr gesetzt.</summary>
    public static readonly StyledProperty<double> LineHeightProperty = AvaloniaProperty.Register<CardLines, double>(nameof(LineHeight));

    private const double Spacing = 1;

    static CardLines()
    {
        AffectsParentMeasure<CardLines>(IsKeptProperty);
        AffectsMeasure<CardLines>(NameLineHeightProperty, LineHeightProperty);
    }

    public double NameLineHeight
    {
        get => GetValue(NameLineHeightProperty);
        set => SetValue(NameLineHeightProperty, value);
    }

    public double LineHeight
    {
        get => GetValue(LineHeightProperty);
        set => SetValue(LineHeightProperty, value);
    }

    public static bool GetIsKept(Control control) => control.GetValue(IsKeptProperty);

    public static void SetIsKept(Control control, bool value) => control.SetValue(IsKeptProperty, value);

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Children.Count == 0)
        {
            return default;
        }

        var (name, rows) = (Children[0], Children.Skip(1).Where(c => c.IsVisible).ToList());
        var left = availableSize.Height - NameLineHeight;
        var shown = new Dictionary<Control, double>();
        foreach (var row in rows.Where(GetIsKept).Reverse())
        {
            Offer(row, availableSize.Width, ref left, shown);
        }

        name.Measure(new Size(availableSize.Width, NameLineHeight + Math.Max(0, left)));
        left -= Math.Max(0, name.DesiredSize.Height - NameLineHeight);
        foreach (var row in rows.Where(r => !GetIsKept(r)))
        {
            Offer(row, availableSize.Width, ref left, shown);
        }

        foreach (var row in rows.Where(r => !shown.ContainsKey(r)))
        {
            row.Measure(new Size(availableSize.Width, 0));
        }

        var width = shown.Keys.Append(name).Max(c => c.DesiredSize.Width);
        return new Size(width, name.DesiredSize.Height + shown.Values.Sum(h => h + Spacing));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var top = 0.0;
        for (var i = 0; i < Children.Count; i++)
        {
            var child = Children[i];
            var height = child.DesiredSize.Height;
            child.Arrange(new Rect(0, top, finalSize.Width, height));
            if (height > 0)
            {
                top += height + Spacing;
            }
        }

        return finalSize;
    }

    private void Offer(Control row, double width, ref double left, Dictionary<Control, double> shown)
    {
        row.Measure(new Size(width, double.PositiveInfinity));
        var height = row.DesiredSize.Height;
        if (height + Spacing > left)
        {
            // Zweizeilig passt nicht, einzeilig schon: die Zeile kürzt dann mit „…“.
            if (LineHeight + Spacing > left || height <= LineHeight)
            {
                return;
            }

            row.Measure(new Size(width, left - Spacing));
            height = row.DesiredSize.Height;
        }

        shown[row] = height;
        left -= height + Spacing;
    }
}
