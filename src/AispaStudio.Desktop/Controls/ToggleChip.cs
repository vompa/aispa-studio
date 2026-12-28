using Avalonia.Controls.Primitives;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Chip, der eine Ansicht auf- und zuklappt (Leiste „Jetzt“): für Screenreader ein Umschaltknopf mit Zustand, Aussehen die des <see cref="Avalonia.Controls.Button"/>.
/// </summary>
public sealed class ToggleChip : ToggleButton
{
    protected override Type StyleKeyOverride => typeof(Avalonia.Controls.Button);
}
