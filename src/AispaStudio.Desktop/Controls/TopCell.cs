using Avalonia;
using Avalonia.Controls;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Zelle für ein Kind, das oben steht und so hoch ist wie sein Inhalt, höchstens so hoch wie die Zelle (T-506: Karte „Bezahlen“ der Kassa). Die Zelle selbst füllt ihren Platz.
/// Sie gleicht eine Lücke der Anordnung aus: Misst ein Elternelement neu (ein Raster misst Zellen in einer Spalte mit automatischer Breite und einer Zeile mit dem Rest der Höhe
/// mehrmals mit verschiedener Höhe), ändert sich die gewünschte Größe des Kindes, ohne dass dessen Anordnung ungültig wird; bekommt es danach dieselbe Fläche, wird das Anordnen
/// übersprungen und das Kind behält seine alte Höhe. Die Zelle merkt sich deshalb die gewünschte Größe des Kindes und ordnet neu an, sobald eine Messung sie ändert.
/// </summary>
public sealed class TopCell : Decorator
{
    private Size _childSize;

    protected override Size MeasureOverride(Size availableSize)
    {
        var size = base.MeasureOverride(availableSize);
        var childSize = Child?.DesiredSize ?? default;
        // Nur bei einer Änderung: sonst stieße jede Messung eine Anordnung an.
        if (childSize != _childSize)
        {
            _childSize = childSize;
            InvalidateArrange();
        }

        return size;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var area = new Rect(finalSize).Deflate(Padding);
        Child?.Arrange(new Rect(area.X, area.Y, area.Width, Math.Min(Child.DesiredSize.Height, area.Height)));
        return finalSize;
    }
}
