using AispaStudio.Desktop.ViewModels.Pos;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace AispaStudio.Desktop.Controls;

/// <summary>Name mit hervorgehobenem Trefferteil: die Stücke einer Suche (<see cref="TextSegment"/>), der passende Teil steht halbfett. Gilt für die Artikelspalte und das Suchfeld links.</summary>
public sealed class HighlightedText : TextBlock
{
    public static readonly StyledProperty<IReadOnlyList<TextSegment>?> SegmentsProperty =
        AvaloniaProperty.Register<HighlightedText, IReadOnlyList<TextSegment>?>(nameof(Segments));

    static HighlightedText() => SegmentsProperty.Changed.AddClassHandler<HighlightedText>((text, _) => text.Build());

    protected override Type StyleKeyOverride => typeof(TextBlock);

    public IReadOnlyList<TextSegment>? Segments
    {
        get => GetValue(SegmentsProperty);
        set => SetValue(SegmentsProperty, value);
    }

    private void Build()
    {
        Inlines ??= [];
        Inlines.Clear();
        foreach (var segment in Segments ?? [])
        {
            Inlines.Add(new Run(segment.Text) { FontWeight = segment.IsMatch ? FontWeight.SemiBold : FontWeight.Normal });
        }
    }
}
