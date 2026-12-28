using AispaStudio.Desktop.Localization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Ein Balken im Verlauf: Beschriftung („Mo 02.11.“), Wert für die Höhe, der Wert als Text („1.234,50 €“) und der Tag, für den der Balken steht (bei Wochen der erste);
/// ohne Tag stehen nur die erste und die letzte Beschriftung unter dem Diagramm.
/// </summary>
public sealed record TrendBar(string Label, double Value, string Text, DateOnly? Date = null);

/// <summary>
/// Einfaches Säulendiagramm für eine Reihe (Verlauf im Management-Bericht): Titel oben, Säulen gleicher Breite (höchstens 32) mit 4 px Abstand, oben 4 px gerundet, aus der Grundlinie
/// (1 px line), Füllung accent; darunter je Wochenbeginn (Montag) eine Datumsmarke samt erstem und letztem Tag (eine Marke, die neben einer anderen keinen Platz mehr hat, entfällt),
/// links die Skala 0, Mitte und Höchstwert in der <see cref="Unit"/> des Diagramms; mit der Klasse „compact“ steht links nur der Höchstwert. Der höchste Wert füllt die Höhe,
/// negative Werte stehen als 0. Jede Säule nennt im Tooltip Beschriftung und Wert. Für Screenreader sind die Säulen nur ein Bild: dieselben Werte stehen in der Tabelle
/// „Werte als Tabelle“ darunter (aufklappbar).
/// </summary>
public sealed class TrendBars : StackPanel
{
    /// <summary>Höhe der Zeichenfläche.</summary>
    public const double ChartHeight = 96;

    /// <summary>Breiteste Säule: bei wenigen Werten bleiben es Säulen statt einer Fläche.</summary>
    private const double MaxBarWidth = 32;

    public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<TrendBars, string?>(nameof(Title));

    /// <summary>Einheit der Werteskala: „€“, „%“ oder leer für Anzahlen.</summary>
    public static readonly StyledProperty<string?> UnitProperty = AvaloniaProperty.Register<TrendBars, string?>(nameof(Unit));

    public static readonly StyledProperty<IReadOnlyList<TrendBar>?> BarsProperty = AvaloniaProperty.Register<TrendBars, IReadOnlyList<TrendBar>?>(nameof(Bars));

    private bool _compact;
    private readonly TextBlock _title = new() { Name = "TrendTitle" };
    private readonly Grid _plot = new() { Name = "TrendPlot", Height = ChartHeight };
    private readonly Grid _scale = new() { Name = "TrendScale", Height = ChartHeight };
    private readonly DateAxis _axis = new() { Name = "TrendAxis" };
    private readonly Grid _table = new() { Name = "TrendTable", ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12, RowSpacing = 4 };
    private readonly Expander _tableToggle = new() { Name = "TrendTableToggle", Header = new TextBlock { Text = Translations.Current.Translate(TextKeys.Keys.Controls.TrendBars.Table), VerticalAlignment = VerticalAlignment.Center }, HorizontalAlignment = HorizontalAlignment.Stretch };

    static TrendBars()
    {
        TitleProperty.Changed.AddClassHandler<TrendBars>((chart, _) => chart.Rebuild());
        UnitProperty.Changed.AddClassHandler<TrendBars>((chart, _) => chart.Rebuild());
        BarsProperty.Changed.AddClassHandler<TrendBars>((chart, _) => chart.Rebuild());
    }

    public TrendBars()
    {
        Spacing = 4;
        _title.Classes.Add("group");
        _title.TextWrapping = TextWrapping.Wrap;
        AutomationProperties.SetAccessibilityView(_plot, AccessibilityView.Raw);
        AutomationProperties.SetAccessibilityView(_scale, AccessibilityView.Raw);
        AutomationProperties.SetAccessibilityView(_axis, AccessibilityView.Raw);
        Classes.CollectionChanged += (_, _) => RebuildOnCompactChange();
        var baseline = new Border { Height = 1 };
        baseline.Bind(Border.BackgroundProperty, baseline.GetResourceObservable("LineBrush"));
        AutomationProperties.SetAccessibilityView(baseline, AccessibilityView.Raw);
        var chart = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto") };
        Grid.SetColumn(_plot, 1);
        Grid.SetColumn(baseline, 1);
        Grid.SetRow(baseline, 1);
        Grid.SetColumn(_axis, 1);
        Grid.SetRow(_axis, 2);
        chart.Children.AddRange([_scale, _plot, baseline, _axis]);
        _tableToggle.Content = _table;
        Children.AddRange([_title, chart, _tableToggle]);
    }

    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string? Unit
    {
        get => GetValue(UnitProperty);
        set => SetValue(UnitProperty, value);
    }

    public IReadOnlyList<TrendBar>? Bars
    {
        get => GetValue(BarsProperty);
        set => SetValue(BarsProperty, value);
    }

    /// <summary>Die Balken mit einer Datumsmarke: der erste, der letzte und jeder, dessen Tag ein Montag ist (ohne Tag nur der erste und der letzte).</summary>
    public static IReadOnlyList<int> MarkerIndexes(IReadOnlyList<TrendBar> bars) =>
    [
        .. Enumerable.Range(0, bars.Count).Where(i => i == 0 || i == bars.Count - 1 || bars[i].Date?.DayOfWeek == DayOfWeek.Monday),
    ];

    /// <summary>„Mo 19.10.“ aus dem Tag des Balkens, sonst seine Beschriftung.</summary>
    public static string MarkerText(TrendBar bar) => bar.Date is { } date ? $"{AispaStudio.Desktop.ViewModels.WeekdayNames.Short(date.DayOfWeek, Translations.Current)} {DisplayFormats.Current.PaddedDayMonth(date)}" : bar.Label;

    /// <summary>Werte der Skala von oben nach unten (Höchstwert, Mitte, 0) mit Einheit: Tausenderpunkt, Dezimalkomma, ab 10 ganze Zahlen, darunter eine Nachkommastelle nur wenn nötig.</summary>
    public static IReadOnlyList<string> ScaleTexts(double max, string? unit)
    {
        var digits = max >= 10 ? 0 : 1;
        var pattern = digits == 0 ? "#,##0" : "#,##0.#";
        var suffix = string.IsNullOrEmpty(unit) ? "" : $" {unit}";
        string Text(double value) => Math.Round(value, digits, MidpointRounding.AwayFromZero).ToString(pattern, GermanNumbers.Format) + suffix;
        return [Text(max), Text(max / 2), Text(0)];
    }

    // Pseudoklassen (:pointerover, :focus-within) ändern ebenfalls Classes; nur ein Wechsel von „compact“ baut neu, sonst ginge der Tooltip unter dem Zeiger verloren.
    private void RebuildOnCompactChange()
    {
        var compact = Classes.Contains("compact");
        if (compact == _compact)
        {
            return;
        }

        _compact = compact;
        Rebuild();
    }

    private void Rebuild()
    {
        var bars = Bars ?? [];
        _title.Text = Title;
        // Sichtbar steht nur „Werte als Tabelle“ (der Titel steht schon darüber); der Screenreader hört, zu welcher Reihe die Tabelle gehört.
        AutomationProperties.SetName(_tableToggle, Translations.Current.Translate(TextKeys.Keys.Controls.TrendBars.TableName, new { title = Title }));
        var max = bars.Count == 0 ? 0 : bars.Max(b => b.Value);
        RebuildScale(max);
        _axis.Set([.. MarkerIndexes(bars).Select(i => (i, MarkerText(bars[i])))], bars.Count);

        _plot.Children.Clear();
        _plot.ColumnDefinitions.Clear();
        for (var i = 0; i < bars.Count; i++)
        {
            _plot.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var height = max > 0 ? Math.Max(0, bars[i].Value) / max * ChartHeight : 0;
            var column = new Border
            {
                Height = height,
                VerticalAlignment = VerticalAlignment.Bottom,
                MaxWidth = MaxBarWidth,
                Margin = new Thickness(2, 0),
                CornerRadius = new CornerRadius(4, 4, 0, 0),
                Background = Brushes.Transparent,
            };
            column.Bind(Border.BackgroundProperty, column.GetResourceObservable("AccentBrush"));
            ToolTip.SetTip(column, $"{bars[i].Label}: {bars[i].Text}");
            Grid.SetColumn(column, i);
            _plot.Children.Add(column);
        }

        _table.Children.Clear();
        _table.RowDefinitions.Clear();
        for (var i = 0; i < bars.Count; i++)
        {
            _table.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var label = new TextBlock { Text = bars[i].Label };
            var value = new TextBlock { Text = bars[i].Text, HorizontalAlignment = HorizontalAlignment.Right };
            value.Classes.Add("num");
            Grid.SetRow(label, i);
            Grid.SetRow(value, i);
            Grid.SetColumn(value, 1);
            _table.Children.Add(label);
            _table.Children.Add(value);
        }
    }

    private void RebuildScale(double max)
    {
        _scale.Children.Clear();
        if (max <= 0)
        {
            return;
        }

        var texts = ScaleTexts(max, Unit);
        VerticalAlignment[] places = [VerticalAlignment.Top, VerticalAlignment.Center, VerticalAlignment.Bottom];
        for (var i = 0; i < (_compact ? 1 : 3); i++)
        {
            var label = new TextBlock { Text = texts[i], VerticalAlignment = places[i], HorizontalAlignment = HorizontalAlignment.Right, Padding = new Thickness(0, 0, 8, 0) };
            label.Classes.Add("muted");
            label.Classes.Add("small");
            label.Classes.Add("num");
            _scale.Children.Add(label);
        }
    }

    /// <summary>Datumszeile unter der Grundlinie: jede Marke steht mittig unter ihrem Balken; was neben einer schon gesetzten Marke keinen Platz mehr hat, entfällt (erste und letzte bleiben).</summary>
    private sealed class DateAxis : Panel
    {
        private const double Gap = 8;

        private IReadOnlyList<(int Index, string Text)> _markers = [];
        private int _count;

        internal void Set(IReadOnlyList<(int Index, string Text)> markers, int count)
        {
            _markers = markers;
            _count = count;
            Children.Clear();
            foreach (var (_, text) in markers)
            {
                var label = new TextBlock { Text = text, ClipToBounds = true, TextWrapping = TextWrapping.NoWrap };
                label.Classes.Add("muted");
                label.Classes.Add("small");
                label.Classes.Add("num");
                Children.Add(label);
            }
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            var height = 0.0;
            foreach (var child in Children)
            {
                child.Measure(Size.Infinity);
                height = Math.Max(height, child.DesiredSize.Height);
            }

            return new Size(double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width, height);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            double Width(int k) => Children[k].DesiredSize.Width;
            var lefts = _markers.Select((m, k) => Math.Clamp((m.Index + 0.5) / _count * finalSize.Width - Width(k) / 2, 0, Math.Max(0, finalSize.Width - Width(k)))).ToList();
            var lastLeft = lefts.Count > 1 ? lefts[^1] : double.PositiveInfinity;
            var edge = double.NegativeInfinity;
            for (var k = 0; k < _markers.Count; k++)
            {
                var isEnd = k == 0 || k == _markers.Count - 1;
                var shown = isEnd || (lefts[k] >= edge + Gap && lefts[k] + Width(k) + Gap <= lastLeft);
                Children[k].Arrange(shown ? new Rect(lefts[k], 0, Width(k), Children[k].DesiredSize.Height) : default);
                if (shown)
                {
                    edge = lefts[k] + Width(k);
                }
            }

            return finalSize;
        }
    }
}
