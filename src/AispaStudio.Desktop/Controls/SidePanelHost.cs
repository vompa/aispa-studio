using Avalonia;
using Avalonia.Controls;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Inhalt einer Verwaltungsmaske und rechts der Platz für ihre Seitenleisten (Design-Brief 5.12, T-212): erstes Kind ist der Inhalt, danach folgen die
/// <see cref="SidePanel"/>, von denen höchstens eine offen ist. Behält der Inhalt neben ihr mindestens <see cref="MinContentWidth"/>, wird er schmaler,
/// sonst liegt die Leiste rechtsbündig über ihm. Ohne sichtbare Leiste hat der Inhalt die volle Breite.
/// </summary>
public sealed class SidePanelHost : Panel
{
    public static readonly StyledProperty<double> MinContentWidthProperty = AvaloniaProperty.Register<SidePanelHost, double>(nameof(MinContentWidth));

    static SidePanelHost() => AffectsMeasure<SidePanelHost>(MinContentWidthProperty);

    /// <summary>Breite, die der Inhalt neben einer offenen Leiste mindestens braucht.</summary>
    public double MinContentWidth
    {
        get => GetValue(MinContentWidthProperty);
        set => SetValue(MinContentWidthProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var panel in Children.OfType<SidePanel>())
        {
            panel.Measure(availableSize);
        }

        var content = Children[0];
        var side = OpenPanelWidth();
        var beside = IsBeside(availableSize.Width, side);
        content.Measure(beside ? availableSize.WithWidth(availableSize.Width - side) : availableSize);
        var width = beside ? content.DesiredSize.Width + side : Math.Max(content.DesiredSize.Width, side);
        return new Size(width, Children.Max(c => c.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var side = OpenPanelWidth();
        Children[0].Arrange(new Rect(finalSize.WithWidth(IsBeside(finalSize.Width, side) ? finalSize.Width - side : finalSize.Width)));
        foreach (var panel in Children.OfType<SidePanel>())
        {
            panel.Arrange(new Rect(finalSize.Width - panel.DesiredSize.Width, 0, panel.DesiredSize.Width, finalSize.Height));
        }

        return finalSize;
    }

    /// <summary>Eine geschlossene oder von der Hilfe verdeckte Leiste ist unsichtbar und nimmt keinen Platz.</summary>
    private double OpenPanelWidth() => Children.OfType<SidePanel>().FirstOrDefault(p => p.IsVisible)?.DesiredSize.Width ?? 0;

    private bool IsBeside(double width, double side) => side > 0 && width - side >= MinContentWidth;
}
