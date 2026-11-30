using System.Globalization;
using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Eine Zeile der Rangbalken: Name, Wert für die Länge des Balkens und der Wert als Text („61,5 %“). <paramref name="Flagged"/> markiert eine Zeile, die auch unter
/// „Das fällt auf“ steht (Balken in warn, Warndreieck vor dem Namen). <paramref name="Spoken"/> ersetzt den Namen für den Screenreader („Lena Huber: 61,5 % Auslastung“).
/// </summary>
public sealed record RankBar(string Name, double Value, string Text, bool Flagged = false, string? Spoken = null);

/// <summary>
/// Rangbalken (Design-Brief 5.34): Titel, darunter je Zeile Name (gekürzt, voller Name im Tooltip), Balken (Höhe 12, Radius 4, accent bzw. warn auf surface-3) und Wert.
/// Alle Balken teilen eine Skala: der größte Wert füllt die Breite, oder <see cref="MaxValue"/> (bei Prozentwerten 100). Die Reihenfolge ist die gelieferte, es erscheinen
/// höchstens <see cref="MaxRows"/> Zeilen. Mit <see cref="MoreLabel"/> steht darunter ein Link, der <see cref="MoreCommand"/> ausführt. Für Screenreader eine Liste
/// aus Zeilen mit Namen; nichts darin ist fokussierbar.
/// </summary>
public sealed class RankBars : StackPanel
{
    /// <summary>Höchstzahl der Zeilen.</summary>
    public const int MaxRows = 8;

    private const double RowHeight = 28;
    private const double BarHeight = 12;

    /// <summary>Die Namensspalte teilt sich die Breite mit dem Balken (3 zu 2), ist in allen Zeilen gleich breit und höchstens so breit; darüber wird gekürzt (voller Name im Tooltip). Der Wert wird nie gekürzt.</summary>
    private const double MaxNameWidth = 190;

    private const double MinBarWidth = 80;

    public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<RankBars, string?>(nameof(Title));

    public static readonly StyledProperty<IReadOnlyList<RankBar>?> RowsProperty = AvaloniaProperty.Register<RankBars, IReadOnlyList<RankBar>?>(nameof(Rows));

    public static readonly StyledProperty<string?> MoreLabelProperty = AvaloniaProperty.Register<RankBars, string?>(nameof(MoreLabel));

    public static readonly StyledProperty<ICommand?> MoreCommandProperty = AvaloniaProperty.Register<RankBars, ICommand?>(nameof(MoreCommand));

    public static readonly StyledProperty<double?> MaxValueProperty = AvaloniaProperty.Register<RankBars, double?>(nameof(MaxValue));

    private readonly TextBlock _title = new() { Name = "RankTitle" };
    private readonly RankList _list = new() { Name = "RankList", Spacing = 4 };
    private readonly Button _more = new() { Name = "RankMore", HorizontalAlignment = HorizontalAlignment.Left, IsVisible = false };

    static RankBars()
    {
        TitleProperty.Changed.AddClassHandler<RankBars>((bars, _) => bars.Rebuild());
        RowsProperty.Changed.AddClassHandler<RankBars>((bars, _) => bars.Rebuild());
        MoreLabelProperty.Changed.AddClassHandler<RankBars>((bars, _) => bars.Rebuild());
        MaxValueProperty.Changed.AddClassHandler<RankBars>((bars, _) => bars.Rebuild());
        MoreCommandProperty.Changed.AddClassHandler<RankBars>((bars, e) => bars._more.Command = e.NewValue as ICommand);
    }

    public RankBars()
    {
        Spacing = 8;
        _title.Classes.Add("h3");
        _title.TextWrapping = TextWrapping.Wrap;
        _more.Classes.Add("link");
        // Die Spalte mit dem Wert ist in allen Zeilen gleich breit, damit alle Balken dieselbe Länge als Skala haben.
        Grid.SetIsSharedSizeScope(_list, true);
        Children.AddRange([_title, _list, _more]);
    }

    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public IReadOnlyList<RankBar>? Rows
    {
        get => GetValue(RowsProperty);
        set => SetValue(RowsProperty, value);
    }

    /// <summary>Text des Links unter der Liste („Alle Personen im Reiter Personal“); ohne Text kein Link.</summary>
    public string? MoreLabel
    {
        get => GetValue(MoreLabelProperty);
        set => SetValue(MoreLabelProperty, value);
    }

    public ICommand? MoreCommand
    {
        get => GetValue(MoreCommandProperty);
        set => SetValue(MoreCommandProperty, value);
    }

    /// <summary>Wert, der die ganze Breite füllt (Prozentwerte: 100); null nimmt den größten Wert der Liste.</summary>
    public double? MaxValue
    {
        get => GetValue(MaxValueProperty);
        set => SetValue(MaxValueProperty, value);
    }

    private static string Star(double share) => share.ToString("0.####", CultureInfo.InvariantCulture) + "*";

    private void Rebuild()
    {
        var rows = (Rows ?? []).Take(MaxRows).ToList();
        _title.Text = Title;
        _title.IsVisible = !string.IsNullOrEmpty(Title);
        AutomationProperties.SetName(_list, Title);
        _more.Content = MoreLabel;
        _more.IsVisible = !string.IsNullOrEmpty(MoreLabel);

        var scale = MaxValue ?? (rows.Count == 0 ? 0 : rows.Max(r => r.Value));
        _list.Children.Clear();
        foreach (var row in rows)
        {
            _list.Children.Add(BuildRow(row, scale));
        }
    }

    private static RankRow BuildRow(RankBar row, double scale)
    {
        var fraction = scale > 0 ? Math.Clamp(row.Value / scale, 0, 1) : 0;
        var line = new RankRow
        {
            Height = RowHeight,
            ColumnDefinitions = new ColumnDefinitions("3*,2*,Auto"),
            ColumnSpacing = 12,
        };
        line.ColumnDefinitions[0].MaxWidth = MaxNameWidth;
        line.ColumnDefinitions[1].MinWidth = MinBarWidth;
        line.ColumnDefinitions[2].SharedSizeGroup = "RankValue";
        AutomationProperties.SetName(line, row.Spoken ?? $"{row.Name}: {row.Text}");

        var name = new TextBlock { Text = row.Name, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(name, row.Name);
        var nameCell = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 4 };
        if (row.Flagged)
        {
            var warning = new Icon { Name = "RankWarning", Data = Icons.Warning, Width = 14, Height = 14, VerticalAlignment = VerticalAlignment.Center };
            warning.Classes.Add("warn");
            nameCell.Children.Add(warning);
        }

        Grid.SetColumn(name, 1);
        nameCell.Children.Add(name);

        var track = new Grid
        {
            Name = "RankTrack",
            Height = BarHeight,
            VerticalAlignment = VerticalAlignment.Center,
            ColumnDefinitions = new ColumnDefinitions($"{Star(fraction)},{Star(1 - fraction)}"),
        };
        var ground = new Border { CornerRadius = new CornerRadius(4) };
        ground.Bind(Border.BackgroundProperty, ground.GetResourceObservable("Surface3Brush"));
        Grid.SetColumnSpan(ground, 2);
        var fill = new Border { Name = "RankFill", CornerRadius = new CornerRadius(4) };
        fill.Bind(Border.BackgroundProperty, fill.GetResourceObservable(row.Flagged ? "WarnBrush" : "AccentBrush"));
        track.Children.Add(ground);
        track.Children.Add(fill);

        var value = new TextBlock { Text = row.Text, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Right };
        value.Classes.Add("num");
        Grid.SetColumn(track, 1);
        Grid.SetColumn(value, 2);
        line.Children.AddRange([nameCell, track, value]);
        return line;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new RankBarsPeer(this);

    private sealed class RankBarsPeer(RankBars owner) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;
    }

    /// <summary>Die Zeilen als Liste für Screenreader.</summary>
    private sealed class RankList : StackPanel
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new ListPeer(this);

        private sealed class ListPeer(RankList owner) : ControlAutomationPeer(owner)
        {
            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.List;

            protected override bool IsContentElementCore() => true;

            protected override bool IsControlElementCore() => true;
        }
    }

    private sealed class RankRow : Grid
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new RowPeer(this);

        private sealed class RowPeer(RankRow owner) : ControlAutomationPeer(owner)
        {
            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ListItem;

            protected override bool IsContentElementCore() => true;

            protected override bool IsControlElementCore() => true;
        }
    }
}
