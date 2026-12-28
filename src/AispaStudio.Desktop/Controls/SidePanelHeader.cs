using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Kopf aller rechten Seitenleisten (Fluent 2: ein Muster für Panels): Titel und Untertitel links, das Schließen-Kreuz rechts oben an
/// derselben Stelle, immer mit demselben Abstand. Davor kann ein Zeichen oder Avatar stehen (<see cref="Leading"/>); statt des Titeltexts
/// lässt sich eigener Inhalt zeigen (<see cref="TitleContent"/>, z. B. Name mit ♀/♂-Zeichen und Stift). Links vom Kreuz kann eine Aktion stehen
/// (<see cref="Action"/>, z. B. „Neuer Chat“ bei KI und Hilfe, Ä359); sie teilt sich die Spalte mit dem Kreuz, damit der Titel ohne Aktion gleich breit bleibt.
/// Das Kreuz sagt im Hinweis, wie die Leiste noch zu schließen ist (Esc, bei KI und Hilfe Strg+Leertaste).
/// Ersetzt die Leiste die Seite (<see cref="ShowsBack"/>), steht links vom Titel „Zurück“.
/// </summary>
public sealed class SidePanelHeader : Grid
{
    public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<SidePanelHeader, string?>(nameof(Title));

    public static readonly StyledProperty<string?> SubtitleProperty = AvaloniaProperty.Register<SidePanelHeader, string?>(nameof(Subtitle));

    public static readonly StyledProperty<ICommand?> CloseCommandProperty = AvaloniaProperty.Register<SidePanelHeader, ICommand?>(nameof(CloseCommand));

    public static readonly StyledProperty<string> CloseTipProperty = AvaloniaProperty.Register<SidePanelHeader, string>(nameof(CloseTip), "");

    public static readonly StyledProperty<Control?> LeadingProperty = AvaloniaProperty.Register<SidePanelHeader, Control?>(nameof(Leading));

    public static readonly StyledProperty<Control?> TitleContentProperty = AvaloniaProperty.Register<SidePanelHeader, Control?>(nameof(TitleContent));

    public static readonly StyledProperty<Control?> ActionProperty = AvaloniaProperty.Register<SidePanelHeader, Control?>(nameof(Action));

    public static readonly StyledProperty<bool> ShowsBackProperty = AvaloniaProperty.Register<SidePanelHeader, bool>(nameof(ShowsBack));

    public static readonly StyledProperty<string> BackTextProperty = AvaloniaProperty.Register<SidePanelHeader, string>(nameof(BackText), "");

    public static readonly StyledProperty<ICommand?> BackCommandProperty = AvaloniaProperty.Register<SidePanelHeader, ICommand?>(nameof(BackCommand));

    // Den Abstand zum Titel tragen Zurück, Leitzeichen und Endbereich als eigenen Rand: ein Spaltenabstand bliebe auch vor einer leeren Spalte stehen.
    private const double Gap = 12;

    private readonly Button _back = new() { Name = "PanelBackButton", VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, Gap, 0), IsVisible = false };
    private readonly TextBlock _backText = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _title = new() { VerticalAlignment = VerticalAlignment.Center, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly TextBlock _subtitle = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap, Margin = new Thickness(0, -3, 0, 0) };
    private readonly ContentControl _leading = new() { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, Gap, 0), IsVisible = false };
    private readonly ContentControl _titleContent = new() { IsVisible = false, Padding = new Thickness(0) };
    private readonly Button _close = new() { VerticalAlignment = VerticalAlignment.Top };
    private readonly ContentControl _action = new() { VerticalAlignment = VerticalAlignment.Center, IsVisible = false };

    static SidePanelHeader()
    {
        TitleProperty.Changed.AddClassHandler<SidePanelHeader>((h, _) => h.Refresh());
        SubtitleProperty.Changed.AddClassHandler<SidePanelHeader>((h, _) => h.Refresh());
        LeadingProperty.Changed.AddClassHandler<SidePanelHeader>((h, _) => h.Refresh());
        TitleContentProperty.Changed.AddClassHandler<SidePanelHeader>((h, _) => h.Refresh());
        ActionProperty.Changed.AddClassHandler<SidePanelHeader>((h, _) => h.Refresh());
        CloseTipProperty.Changed.AddClassHandler<SidePanelHeader>((h, e) => ToolTip.SetTip(h._close, e.NewValue));
        CloseCommandProperty.Changed.AddClassHandler<SidePanelHeader>((h, e) => h._close.Command = e.NewValue as ICommand);
        ShowsBackProperty.Changed.AddClassHandler<SidePanelHeader>((h, e) => h._back.IsVisible = e.NewValue is true);
        BackCommandProperty.Changed.AddClassHandler<SidePanelHeader>((h, e) => h._back.Command = e.NewValue as ICommand);
        BackTextProperty.Changed.AddClassHandler<SidePanelHeader>((h, e) =>
        {
            h._backText.Text = e.NewValue as string;
            AutomationProperties.SetName(h._back, e.NewValue as string);
        });
    }

    public SidePanelHeader()
    {
        ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto");
        // Erste Zeile: Titel und Kopfknöpfe auf einer Mitte, auch mit Untertitel; er steht in der Zeile darunter.
        RowDefinitions = new RowDefinitions("Auto,Auto");
        Classes.Add("sidepanelheader");
        _title.Classes.Add("h2");
        _subtitle.Classes.Add("muted");
        _subtitle.Classes.Add("small");
        var titles = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Children = { _titleContent, _title } };
        SetColumn(titles, 1);
        SetColumn(_subtitle, 1);
        SetRow(_subtitle, 1);
        _close.Classes.Add("ghost");
        _close.Classes.Add("icon");
        _close.Content = new Icon { Data = Icons.Close };
        ToolTip.SetTip(_close, CloseTip);
        AutomationProperties.SetName(_close, "Schließen");
        var end = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(Gap, 0, 0, 0),
            Children = { _action, new SidePanelWideButton(), _close },
        };
        SetColumn(end, 2);
        _back.Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new Icon { Data = Icons.ChevronLeft, Width = 16, Height = 16 }, _backText } };
        var start = new StackPanel { Orientation = Orientation.Horizontal, Children = { _back, _leading } };
        SetRowSpan(start, 2);
        Children.Add(start);
        Children.Add(titles);
        Children.Add(_subtitle);
        Children.Add(end);
        Refresh();
    }

    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string? Subtitle
    {
        get => GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    /// <summary>Was das Kreuz tut; meist der Schließen-Befehl des Panels.</summary>
    public ICommand? CloseCommand
    {
        get => GetValue(CloseCommandProperty);
        set => SetValue(CloseCommandProperty, value);
    }

    /// <summary>Hinweis am Kreuz; ohne eigenen Wert setzt der Stil den Katalogtext <c>shell.panel.closeTip</c>.</summary>
    public string CloseTip
    {
        get => GetValue(CloseTipProperty);
        set => SetValue(CloseTipProperty, value);
    }

    /// <summary>Zeigt „Zurück“ links vom Titel.</summary>
    public bool ShowsBack
    {
        get => GetValue(ShowsBackProperty);
        set => SetValue(ShowsBackProperty, value);
    }

    /// <summary>Beschriftung von „Zurück“.</summary>
    public string BackText
    {
        get => GetValue(BackTextProperty);
        set => SetValue(BackTextProperty, value);
    }

    /// <summary>Was „Zurück“ tut; bei einer Seitenleiste dasselbe wie das Kreuz.</summary>
    public ICommand? BackCommand
    {
        get => GetValue(BackCommandProperty);
        set => SetValue(BackCommandProperty, value);
    }

    /// <summary>Zeichen oder Avatar vor dem Titel.</summary>
    public Control? Leading
    {
        get => GetValue(LeadingProperty);
        set => SetValue(LeadingProperty, value);
    }

    /// <summary>Eigener Inhalt statt des Titeltexts.</summary>
    public Control? TitleContent
    {
        get => GetValue(TitleContentProperty);
        set => SetValue(TitleContentProperty, value);
    }

    /// <summary>
    /// Aktion links vom Kreuz, meist ein Knopf; ihre Sichtbarkeit steuert sie selbst. Den Abstand zum Kreuz trägt sie als eigenen Rand: so nimmt eine ausgeblendete
    /// Aktion dem Titel keinen Platz (ein Abstand am Platzhalter bliebe stehen).
    /// </summary>
    public Control? Action
    {
        get => GetValue(ActionProperty);
        set => SetValue(ActionProperty, value);
    }

    private void Refresh()
    {
        _title.Text = Title;
        _title.IsVisible = TitleContent is null && !string.IsNullOrEmpty(Title);
        _subtitle.Text = Subtitle;
        _subtitle.IsVisible = !string.IsNullOrEmpty(Subtitle);
        _leading.Content = Leading;
        _leading.IsVisible = Leading is not null;
        _titleContent.Content = TitleContent;
        _titleContent.IsVisible = TitleContent is not null;
        _action.Content = Action;
        _action.IsVisible = Action is not null;
    }
}
