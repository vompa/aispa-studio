using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Maske mit rollendem Inhalt und festem Fuß (design.md 5.1, masken.md R5): Das erste Kind ist der Inhalt, das zweite der Fuß mit der Knopfleiste. Der Fuß steht direkt unter dem
/// Inhalt; ist der Inhalt höher als der Platz, bekommt er nur den Rest und rollt in sich, der Fuß bleibt am unteren Rand sichtbar. Die Reihenfolge der Kinder bleibt die Tab-Reihenfolge.
/// Solange die Maustaste auf dem Fuß gedrückt ist, bleibt er stehen: Das Drücken nimmt dem Feld den Fokus, eine Fehlerzeile erscheint oder verschwindet, und der Knopf wäre beim Loslassen woanders.
/// </summary>
public sealed class FooterPanel : Panel
{
    /// <summary>Die Höhe des Inhalts beim Drücken der Maustaste auf dem Fuß; sonst null.</summary>
    private double? _held;

    public FooterPanel()
    {
        AddHandler(PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel);
        AddHandler(PointerReleasedEvent, (_, _) => Release(), RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerCaptureLostEvent, OnCaptureLost, RoutingStrategies.Direct | RoutingStrategies.Bubble, handledEventsToo: true);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Children.Count != 2)
        {
            throw new InvalidOperationException("FooterPanel braucht genau zwei Kinder: Inhalt und Fuß.");
        }

        var (content, footer) = (Children[0], Children[1]);
        footer.Measure(availableSize.WithHeight(double.PositiveInfinity));
        content.Measure(availableSize.WithHeight(Math.Max(0, availableSize.Height - footer.DesiredSize.Height)));
        return new Size(Math.Max(content.DesiredSize.Width, footer.DesiredSize.Width), content.DesiredSize.Height + footer.DesiredSize.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (content, footer) = (Children[0], Children[1]);
        var footerHeight = Math.Min(footer.DesiredSize.Height, finalSize.Height);
        var contentHeight = Math.Min(_held ?? content.DesiredSize.Height, finalSize.Height - footerHeight);
        content.Arrange(new Rect(0, 0, finalSize.Width, contentHeight));
        footer.Arrange(new Rect(0, contentHeight, finalSize.Width, footerHeight));
        return finalSize;
    }

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        if (Children.Count == 2 && e.GetPosition(Children[1]).Y >= 0)
        {
            _held = Children[0].Bounds.Height;
        }
    }

    // Übernimmt ein Knopf im Fuß die Maus, ist sie noch gedrückt.
    private void OnCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (e.Pointer.Captured is not Visual captured || !this.IsVisualAncestorOf(captured))
        {
            Release();
        }
    }

    // Der Klick zählt noch an der alten Stelle: Angeordnet wird erst danach.
    private void Release()
    {
        if (_held is not null)
        {
            _held = null;
            InvalidateArrange();
        }
    }
}
