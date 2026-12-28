using System.Windows.Input;
using AispaStudio.Desktop.Localization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Eine Auffälligkeit: <paramref name="Key"/> kennt der Server, <paramref name="Text"/> ist der Satz mit Wert und Grenzwert, <paramref name="Section"/> der Reiter, in dem
/// die Einzelheiten stehen, <paramref name="LinkLabel"/> dessen Name für den Link am Zeilenende.
/// </summary>
public sealed record InsightRow(string Key, string Text, string Section, string LinkLabel);

/// <summary>
/// Liste der Auffälligkeiten (Design-Brief 5.33): je Zeile (mindestens 36 hoch, getrennt durch 1 px line) Warndreieck 16 in warn, der Satz und am Ende ein Link auf den
/// Reiter mit den Einzelheiten; der Link führt <see cref="OpenCommand"/> mit der Zeile als Parameter aus. Ohne Zeilen steht Haken und <see cref="EmptyText"/>.
/// Titel und Karte setzt die Maske. Für Screenreader eine Liste „Das fällt auf, 3 Einträge“, jeder Link nennt den Fund.
/// </summary>
public sealed class InsightList : StackPanel
{
    /// <summary>Vorgabe für den Leerzustand.</summary>
    public static string DefaultEmptyText => Translations.Current.Translate(TextKeys.Keys.Controls.InsightList.Empty);

    private const double RowMinHeight = 36;

    public static readonly StyledProperty<IReadOnlyList<InsightRow>?> ItemsProperty = AvaloniaProperty.Register<InsightList, IReadOnlyList<InsightRow>?>(nameof(Items));

    public static readonly StyledProperty<ICommand?> OpenCommandProperty = AvaloniaProperty.Register<InsightList, ICommand?>(nameof(OpenCommand));

    public static readonly StyledProperty<string?> EmptyTextProperty = AvaloniaProperty.Register<InsightList, string?>(nameof(EmptyText));

    static InsightList()
    {
        ItemsProperty.Changed.AddClassHandler<InsightList>((list, _) => list.Rebuild());
        OpenCommandProperty.Changed.AddClassHandler<InsightList>((list, _) => list.Rebuild());
        EmptyTextProperty.Changed.AddClassHandler<InsightList>((list, _) => list.Rebuild());
    }

    public InsightList()
    {
        Rebuild();
    }

    public IReadOnlyList<InsightRow>? Items
    {
        get => GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    public ICommand? OpenCommand
    {
        get => GetValue(OpenCommandProperty);
        set => SetValue(OpenCommandProperty, value);
    }

    public string? EmptyText
    {
        get => GetValue(EmptyTextProperty);
        set => SetValue(EmptyTextProperty, value);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new InsightListPeer(this);

    private void Rebuild()
    {
        Children.Clear();
        var items = Items ?? [];
        AutomationProperties.SetName(this, Translations.Current.Translate(TextKeys.Keys.Controls.InsightList.Name, new { count = items.Count }));
        if (items.Count == 0)
        {
            Children.Add(BuildEmpty());
            return;
        }

        for (var i = 0; i < items.Count; i++)
        {
            Children.Add(BuildRow(items[i], separated: i > 0));
        }
    }

    private Grid BuildEmpty()
    {
        var empty = new Grid { Name = "InsightEmpty", ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 8, MinHeight = RowMinHeight };
        var check = new Icon { Data = Icons.Check, Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center };
        check.Classes.Add("ok");
        var text = new TextBlock { Text = EmptyText ?? DefaultEmptyText, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        text.Classes.Add("muted");
        Grid.SetColumn(text, 1);
        empty.Children.AddRange([check, text]);
        return empty;
    }

    private ListEntry BuildRow(InsightRow item, bool separated)
    {
        var line = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 8, MinHeight = RowMinHeight };
        var warning = new Icon { Data = Icons.Warning, Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center };
        warning.Classes.Add("warn");
        var text = new TextBlock { Text = item.Text, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        var link = new Button
        {
            Name = "InsightLink",
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { new TextBlock { Text = item.LinkLabel, VerticalAlignment = VerticalAlignment.Center, TextDecorations = TextDecorations.Underline }, new Icon { Data = Icons.ChevronRight, Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center } } },
            Command = OpenCommand,
            CommandParameter = item,
            VerticalAlignment = VerticalAlignment.Center,
        };
        link.Classes.Add("link");
        AutomationProperties.SetName(link, Translations.Current.Translate(TextKeys.Keys.Controls.InsightList.Open, new { text = item.Text.TrimEnd('.'), link = item.LinkLabel }));
        Grid.SetColumn(text, 1);
        Grid.SetColumn(link, 2);
        line.Children.AddRange([warning, text, link]);

        // Trennlinie 1 px line zwischen zwei Zeilen, nicht über der ersten.
        var entry = new ListEntry { Child = line, BorderThickness = new Thickness(0, separated ? 1 : 0, 0, 0) };
        entry.Bind(Border.BorderBrushProperty, entry.GetResourceObservable("LineBrush"));
        return entry;
    }

    private sealed class InsightListPeer(InsightList owner) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.List;
    }

    private sealed class ListEntry : Border
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new EntryPeer(this);

        private sealed class EntryPeer(ListEntry owner) : ControlAutomationPeer(owner)
        {
            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ListItem;

            protected override bool IsContentElementCore() => true;

            protected override bool IsControlElementCore() => true;
        }
    }
}
