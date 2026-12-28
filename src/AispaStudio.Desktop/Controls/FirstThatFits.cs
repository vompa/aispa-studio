using Avalonia;
using Avalonia.Controls;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Zeigt das erste Kind, das in voller Breite Platz hat, sonst das letzte; die anderen bekommen keine Fläche und brauchen <c>ClipToBounds</c>.
/// Für die Uhrzeit der Terminkarte: Passt „15:45–16:35“ nicht, steht der Beginn ganz da statt einer gekürzten Spanne (T-525).
/// </summary>
public sealed class FirstThatFits : Panel
{
    private Control? _shown;

    protected override Size MeasureOverride(Size availableSize)
    {
        var whole = availableSize.WithWidth(double.PositiveInfinity);
        _shown = Children.FirstOrDefault(child =>
        {
            child.Measure(whole);
            return child.DesiredSize.Width <= availableSize.Width;
        }) ?? Children.LastOrDefault();

        foreach (var child in Children)
        {
            child.Measure(child == _shown ? availableSize : default);
        }

        return _shown?.DesiredSize ?? default;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (var child in Children)
        {
            child.Arrange(child == _shown ? new Rect(finalSize) : default);
        }

        return finalSize;
    }
}
