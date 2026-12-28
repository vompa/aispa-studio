using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Die Knöpfe der Speichern-Leiste und die Bestätigung dazu (Häkchen und Text): rechts daneben, solange beides in die Breite passt, sonst in einer eigenen Zeile
/// darüber, dort umbrechend. So verschiebt sie die Knöpfe nicht zur Seite und wird nie gekürzt. Stehen die Knöpfe rechtsbündig in einer Kopfzeile
/// (<see cref="Before"/>), steht sie links davor: Die Knöpfe bleiben an ihrem Platz.
/// </summary>
internal sealed class ConfirmationRow : Panel
{
    private const double Beside = 16;
    private const double Between = 8;

    private readonly Control _buttons;
    private readonly TextBlock _text = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, };
    private readonly DockPanel _note = new() { Name = "SaveConfirmation", HorizontalSpacing = 6, IsVisible = false, };

    public ConfirmationRow(Control buttons)
    {
        _buttons = buttons;
        var check = new Icon { Data = Icons.Check, Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center, };
        check.Bind(Icon.ForegroundProperty, check.GetResourceObservable("OkBrush"));
        DockPanel.SetDock(check, Dock.Left);
        _note.Children.Add(check);
        _note.Children.Add(_text);
        AutomationProperties.SetLiveSetting(_note, AutomationLiveSetting.Polite);
        Children.Add(buttons);
        Children.Add(_note);
    }

    public bool Before { get; set; }

    public void Show(string text)
    {
        _text.Text = text;
        _note.IsVisible = true;
        InvalidateMeasure();
    }

    public void Clear()
    {
        _note.IsVisible = false;
        _text.Text = null;
        InvalidateMeasure();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        _buttons.Measure(Size.Infinity);
        _note.Measure(Size.Infinity);
        var buttons = _buttons.DesiredSize;
        if (!_note.IsVisible)
        {
            return buttons;
        }

        if (FitsBeside(availableSize.Width))
        {
            return new Size(buttons.Width + Beside + _note.DesiredSize.Width, Math.Max(buttons.Height, _note.DesiredSize.Height));
        }

        _note.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        return new Size(Math.Max(buttons.Width, _note.DesiredSize.Width), _note.DesiredSize.Height + Between + buttons.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var buttons = _buttons.DesiredSize;
        var note = _note.DesiredSize;
        if (!_note.IsVisible || FitsBeside(finalSize.Width))
        {
            var before = _note.IsVisible && Before;
            _buttons.Arrange(new Rect(before ? note.Width + Beside : 0, 0, buttons.Width, buttons.Height));
            _note.Arrange(new Rect(before ? 0 : buttons.Width + Beside, Math.Max(0, (buttons.Height - note.Height) / 2), note.Width, note.Height));
        }
        else
        {
            _note.Arrange(new Rect(0, 0, note.Width, note.Height));
            _buttons.Arrange(new Rect(0, note.Height + Between, buttons.Width, buttons.Height));
        }

        return finalSize;
    }

    // Die halbe Einheit fängt Rundungen zwischen Messen und Anordnen ab.
    private bool FitsBeside(double width) => _buttons.DesiredSize.Width + Beside + _note.DesiredSize.Width <= width + 0.5;
}
