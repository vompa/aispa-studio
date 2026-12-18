using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Die Spalte für Kästchen und Kreis in der Vorlage von <see cref="CheckBox"/> und <see cref="RadioButton"/> (T-301). Das Fluent-Thema legt sie fest auf 20 an, und ein
/// Stil kann Spalten nicht setzen; mit der Schriftgröße wächst das Zeichen, also muss die Spalte mit, damit der Abstand zur Beschriftung gleich bleibt.
/// </summary>
public static class ToggleMark
{
    public static readonly AttachedProperty<double> ColumnWidthProperty =
        AvaloniaProperty.RegisterAttached<ToggleButton, double>("ColumnWidth", typeof(ToggleMark), double.NaN);

    static ToggleMark()
    {
        ColumnWidthProperty.Changed.AddClassHandler<ToggleButton>((toggle, _) => Apply(toggle));
        TemplatedControl.TemplateAppliedEvent.AddClassHandler<ToggleButton>((toggle, _) => Apply(toggle));
    }

    public static double GetColumnWidth(ToggleButton toggle) => toggle.GetValue(ColumnWidthProperty);

    public static void SetColumnWidth(ToggleButton toggle, double value) => toggle.SetValue(ColumnWidthProperty, value);

    private static void Apply(ToggleButton toggle)
    {
        var width = GetColumnWidth(toggle);
        if (double.IsNaN(width))
        {
            return;
        }

        // Kästchen oder Kreis liegen in einem Behälter, der in der ersten Spalte der Vorlage steht
        var mark = toggle.GetVisualDescendants().OfType<Control>()
            .FirstOrDefault(c => c is Border { Name: "NormalRectangle" } or Ellipse { Name: "OuterEllipse" });
        if (mark?.Parent?.Parent is Grid { ColumnDefinitions.Count: > 0 } grid)
        {
            grid.ColumnDefinitions[0].Width = new GridLength(width);
        }
    }
}
