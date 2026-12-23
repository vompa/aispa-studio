using Avalonia;
using Avalonia.Controls;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Inhalt einer Verwaltungsmaske und rechts der Platz für ihre Seitenleisten (Design-Brief 5.12, T-212): erstes Kind ist der Inhalt, danach folgen die
/// <see cref="SidePanel"/>, von denen höchstens eine offen ist. Behält der Inhalt neben ihr mindestens <see cref="MinContentWidth"/>, wird er schmaler,
/// sonst liegt die Leiste rechtsbündig über ihm, oder sie ersetzt ihn (<see cref="ReplacesContent"/>). Ohne sichtbare Leiste hat der Inhalt die volle Breite.
/// </summary>
public sealed class SidePanelHost : Panel
{
    public static readonly StyledProperty<double> MinContentWidthProperty = AvaloniaProperty.Register<SidePanelHost, double>(nameof(MinContentWidth));

    public static readonly StyledProperty<bool> ReplacesContentProperty = AvaloniaProperty.Register<SidePanelHost, bool>(nameof(ReplacesContent));

    private bool _replacing;

    static SidePanelHost() => AffectsMeasure<SidePanelHost>(MinContentWidthProperty, ReplacesContentProperty);

    /// <summary>Breite, die der Inhalt neben einer offenen Leiste mindestens braucht.</summary>
    public double MinContentWidth
    {
        get => GetValue(MinContentWidthProperty);
        set => SetValue(MinContentWidthProperty, value);
    }

    /// <summary>
    /// Passt die Leiste nicht neben den Inhalt, blendet sie ihn aus, nimmt die ganze Fläche und zeigt „Zurück“, statt ihn halb zu verdecken. Dann darf der Inhalt seine
    /// Sichtbarkeit nicht selbst binden.
    /// </summary>
    public bool ReplacesContent
    {
        get => GetValue(ReplacesContentProperty);
        set => SetValue(ReplacesContentProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var open = OpenPanel();
        _replacing = ReplacesContent && open is not null && !IsBeside(availableSize.Width, open.OwnWidth);
        foreach (var panel in Children.OfType<SidePanel>())
        {
            panel.IsReplacing = _replacing && panel == open;
            panel.Measure(availableSize);
        }

        var content = Children[0];
        if (ReplacesContent)
        {
            // Ausgeblendet statt nur verdeckt: sonst erreichten Tab, F6 und der Screenreader weiter die Seite dahinter.
            content.IsVisible = !_replacing;
        }

        if (_replacing)
        {
            return open!.DesiredSize;
        }

        var side = open?.DesiredSize.Width ?? 0;
        var beside = IsBeside(availableSize.Width, side);
        content.Measure(beside ? availableSize.WithWidth(availableSize.Width - side) : availableSize);
        var width = beside ? content.DesiredSize.Width + side : Math.Max(content.DesiredSize.Width, side);
        return new Size(width, Children.Max(c => c.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var side = OpenPanel()?.DesiredSize.Width ?? 0;
        if (!_replacing)
        {
            Children[0].Arrange(new Rect(finalSize.WithWidth(IsBeside(finalSize.Width, side) ? finalSize.Width - side : finalSize.Width)));
        }

        foreach (var panel in Children.OfType<SidePanel>())
        {
            panel.Arrange(panel.IsReplacing ? new Rect(finalSize) : new Rect(finalSize.Width - panel.DesiredSize.Width, 0, panel.DesiredSize.Width, finalSize.Height));
        }

        return finalSize;
    }

    /// <summary>Eine geschlossene oder von der Hilfe verdeckte Leiste ist unsichtbar und nimmt keinen Platz.</summary>
    private SidePanel? OpenPanel() => Children.OfType<SidePanel>().FirstOrDefault(p => p.IsVisible);

    /// <summary>
    /// Die Toleranz von einem Punkt gleicht das Runden auf Bildpunkte aus (etwa bei 175 %): Die Leiste ist dann einen Bruchteil breiter als ihre eigene Breite, und ohne
    /// Toleranz läge sie über dem Inhalt, obwohl die Breite sie daneben stellt (T-304).
    /// </summary>
    private bool IsBeside(double width, double side) => side > 0 && width - side >= MinContentWidth - RoundingTolerance;

    private const double RoundingTolerance = 1;
}
