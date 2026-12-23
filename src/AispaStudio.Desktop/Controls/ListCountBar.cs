using System.Windows.Input;
using AispaStudio.Desktop.Localization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Zählzeile über einer Liste mit Suche (design.md 5.6, „Anzahl über Listen mit Suche“): links die Anzahl („24 Personen“ bzw. „9 von 24 Personen“), rechts „Zurücksetzen“ als
/// Link. Die Zeile hat immer dieselbe Höhe, nur der Knopf erscheint mit <see cref="HasFilter"/>; so springt die Liste darunter nicht. Text, Schalter und Befehl kommen von außen.
/// Passen Anzahl und „Zurücksetzen“ nicht nebeneinander, zeigt der Knopf von selbst nur das Kreuz; Kurzinfo und Name für Screenreader nennen immer „Filter zurücksetzen“.
/// Die Wahl hängt nur von der Breite der Zeile und der Anzahl ab, nicht vom vorigen Zustand, deshalb flackert sie an der Grenze nicht.
/// </summary>
public sealed class ListCountBar : Panel
{
    public static readonly StyledProperty<string?> TextProperty = AvaloniaProperty.Register<ListCountBar, string?>(nameof(Text));

    public static readonly StyledProperty<bool> HasFilterProperty = AvaloniaProperty.Register<ListCountBar, bool>(nameof(HasFilter));

    public static readonly StyledProperty<ICommand?> ResetCommandProperty = AvaloniaProperty.Register<ListCountBar, ICommand?>(nameof(ResetCommand));

    private const double Gap = 8;

    private readonly TextBlock _count = new() { Name = "ListCountText", VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, };
    private readonly Button _reset = new() { Name = "ListResetButton", IsVisible = false, VerticalAlignment = VerticalAlignment.Center, };

    static ListCountBar()
    {
        TextProperty.Changed.AddClassHandler<ListCountBar>((bar, e) => bar._count.Text = e.NewValue as string);
        HasFilterProperty.Changed.AddClassHandler<ListCountBar>((bar, e) => bar._reset.IsVisible = e.NewValue is true);
        ResetCommandProperty.Changed.AddClassHandler<ListCountBar>((bar, e) => bar._reset.Command = e.NewValue as ICommand);
        AffectsMeasure<ListCountBar>(HasFilterProperty);
    }

    public ListCountBar()
    {
        _count.Classes.Add("muted");
        // Höflich: Der Screenreader sagt die neue Anzahl an, wenn er Zeit hat, und nur, wenn sich der Text ändert.
        AutomationProperties.SetLiveSetting(_count, AutomationLiveSetting.Polite);
        _reset.Classes.Add("link");
        _reset.Bind(AutomationProperties.NameProperty, new TExtension(TextKeys.Keys.Controls.ListCountBar.Reset).ProvideValue());
        _reset.Bind(ToolTip.TipProperty, new TExtension(TextKeys.Keys.Controls.ListCountBar.ResetTip).ProvideValue());
        var label = new TextBlock { Name = "ListResetLabel", VerticalAlignment = VerticalAlignment.Center, };
        label.Bind(TextBlock.TextProperty, new TExtension(TextKeys.Keys.Controls.ListCountBar.ResetShort).ProvideValue());
        var content = new LabelOrSymbol(label, new Icon { Data = Icons.Close, Width = 16, Height = 16, });
        _reset.Content = content;
        Children.Add(_count);
        Children.Add(_reset);
        // Feste Höhe der Zeile und der Klickfläche: so hoch wie ein Knopf, auch solange er fehlt.
        var height = this.GetResourceObservable("ControlMinHeight");
        this.Bind(MinHeightProperty, height);
        _reset.Bind(MinHeightProperty, height);
        content.Bind(LabelOrSymbol.SymbolWidthProperty, height);
    }

    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public bool HasFilter
    {
        get => GetValue(HasFilterProperty);
        set => SetValue(HasFilterProperty, value);
    }

    public ICommand? ResetCommand
    {
        get => GetValue(ResetCommandProperty);
        set => SetValue(ResetCommandProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        _count.Measure(availableSize.WithWidth(double.PositiveInfinity));
        var width = _count.DesiredSize.Width;
        var height = _count.DesiredSize.Height;
        if (_reset.IsVisible)
        {
            // Der Knopf bekommt, was neben der ganzen Anzahl bleibt; reicht das nicht für das Wort, nimmt er das Kreuz. Danach bekommt die Anzahl den Rest.
            _reset.Measure(availableSize.WithWidth(Math.Max(0, availableSize.Width - width - Gap)));
            _count.Measure(availableSize.WithWidth(Math.Max(0, availableSize.Width - _reset.DesiredSize.Width - Gap)));
            width += Gap + _reset.DesiredSize.Width;
            height = Math.Max(height, _reset.DesiredSize.Height);
        }

        return new Size(Math.Min(width, availableSize.Width), height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var reset = _reset.IsVisible ? Math.Min(_reset.DesiredSize.Width, finalSize.Width) : 0;
        _count.Arrange(new Rect(0, 0, Math.Max(0, finalSize.Width - (reset > 0 ? reset + Gap : 0)), finalSize.Height));
        if (_reset.IsVisible)
        {
            _reset.Arrange(new Rect(finalSize.Width - reset, 0, reset, finalSize.Height));
        }

        return finalSize;
    }

    /// <summary>Inhalt des Knopfs: das Wort, wenn es in die angebotene Breite passt, sonst das Symbol in einer Fläche von <see cref="SymbolWidth"/>.</summary>
    private sealed class LabelOrSymbol : Panel
    {
        public static readonly StyledProperty<double> SymbolWidthProperty = AvaloniaProperty.Register<LabelOrSymbol, double>(nameof(SymbolWidth), 32);

        private readonly TextBlock _label;
        private readonly Icon _symbol;
        private bool _showsLabel = true;

        static LabelOrSymbol() => AffectsMeasure<LabelOrSymbol>(SymbolWidthProperty);

        public LabelOrSymbol(TextBlock label, Icon symbol)
        {
            (_label, _symbol) = (label, symbol);
            ClipToBounds = true;
            Children.Add(label);
            Children.Add(symbol);
        }

        public double SymbolWidth
        {
            get => GetValue(SymbolWidthProperty);
            set => SetValue(SymbolWidthProperty, value);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            _label.Measure(Size.Infinity);
            _symbol.Measure(Size.Infinity);
            _showsLabel = _label.DesiredSize.Width <= availableSize.Width;
            return _showsLabel ? _label.DesiredSize : new Size(SymbolWidth, _symbol.DesiredSize.Height);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            // Der nicht gezeigte Teil bekommt keine Fläche und ist durchsichtig; die Sichtbarkeit bleibt, sonst würde das Messen sich selbst neu auslösen.
            (_label.Opacity, _symbol.Opacity) = _showsLabel ? (1, 0) : (0, 1);
            _label.Arrange(_showsLabel ? new Rect(finalSize) : default);
            _symbol.Arrange(_showsLabel ? default : new Rect((finalSize.Width - _symbol.DesiredSize.Width) / 2, (finalSize.Height - _symbol.DesiredSize.Height) / 2, _symbol.DesiredSize.Width, _symbol.DesiredSize.Height));
            return finalSize;
        }
    }
}
