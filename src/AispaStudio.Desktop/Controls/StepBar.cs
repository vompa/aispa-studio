using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Media;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Schrittleiste von „Spa einrichten“: je Schritt eine Linie mit nummeriertem Namen, erledigte Schritte mit Häkchen, der aktuelle halbfett. Nur Anzeige, nichts zum Anklicken;
/// für Screenreader zählt der Name der ganzen Leiste („Schritt 1 von 3“), den der Verwender setzt.
/// </summary>
public sealed class StepBar : Grid
{
    public static readonly StyledProperty<IReadOnlyList<string>?> StepsProperty = AvaloniaProperty.Register<StepBar, IReadOnlyList<string>?>(nameof(Steps));

    /// <summary>Index des aktuellen Schritts; gleich der Anzahl der Schritte, wenn alle erledigt sind.</summary>
    public static readonly StyledProperty<int> CurrentProperty = AvaloniaProperty.Register<StepBar, int>(nameof(Current));

    static StepBar()
    {
        StepsProperty.Changed.AddClassHandler<StepBar>((bar, _) => bar.Rebuild());
        CurrentProperty.Changed.AddClassHandler<StepBar>((bar, _) => bar.Rebuild());
    }

    public StepBar()
    {
        ColumnSpacing = 8;
        AutomationProperties.SetControlTypeOverride(this, AutomationControlType.Text);
        AutomationProperties.SetAccessibilityView(this, AccessibilityView.Content);
    }

    public IReadOnlyList<string>? Steps
    {
        get => GetValue(StepsProperty);
        set => SetValue(StepsProperty, value);
    }

    public int Current
    {
        get => GetValue(CurrentProperty);
        set => SetValue(CurrentProperty, value);
    }

    private void Rebuild()
    {
        Children.Clear();
        ColumnDefinitions.Clear();
        var steps = Steps ?? [];
        for (var i = 0; i < steps.Count; i++)
        {
            ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var step = Step($"{(i + 1).ToString(CultureInfo.InvariantCulture)}. {steps[i]}", isDone: i < Current, isCurrent: i == Current);
            SetColumn(step, i);
            Children.Add(step);
        }
    }

    private static StackPanel Step(string text, bool isDone, bool isCurrent)
    {
        var line = new Border { Height = 4, CornerRadius = new CornerRadius(2) };
        line.Bind(Border.BackgroundProperty, line.GetResourceObservable(isDone || isCurrent ? "AccentBrush" : "LineStrongBrush"));

        var label = new TextBlock { Text = text, FontWeight = isCurrent ? FontWeight.SemiBold : FontWeight.Normal, TextTrimming = TextTrimming.CharacterEllipsis };
        label.Bind(TextBlock.ForegroundProperty, label.GetResourceObservable(isDone || isCurrent ? "FgBrush" : "Fg2Brush"));

        var caption = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 6 };
        if (isDone)
        {
            var check = new Icon { Data = Icons.Check, Width = 16, Height = 16 };
            check.Bind(Icon.ForegroundProperty, check.GetResourceObservable("AccentBrush"));
            caption.Children.Add(check);
        }

        caption.Children.Add(label);
        var step = new StackPanel { Spacing = 8, Children = { line, caption } };
        foreach (var part in new Control[] { line, caption, label })
        {
            AutomationProperties.SetAccessibilityView(part, AccessibilityView.Raw);
        }

        return step;
    }
}
