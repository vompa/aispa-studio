using System.ComponentModel;
using System.Globalization;
using AispaStudio.Desktop.ViewModels.Pos;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Controls;

/// <summary>Ein Wert des <see cref="TagPicker"/>: Der Verwender liefert die Beschriftung, das Feld setzt nur <see cref="IsSelected"/>.</summary>
public interface ITagOption
{
    string Label { get; }

    bool IsSelected { get; set; }
}

/// <summary>
/// Mehrfachauswahl über sechs Werte (Design-Brief 5.26, masken.md R10): Im Feld stehen die gewählten Werte als Tags mit Kreuz, dahinter das Tippfeld;
/// die Liste darunter zeigt die noch nicht gewählten Werte. Tippen filtert (Wortanfang zuerst), ↑/↓ markieren, Enter wählt den markierten Eintrag,
/// die Liste bleibt offen; Esc schließt sie und leert die Eingabe; die Rücktaste im leeren Tippfeld entfernt das zuletzt gewählte Tag, ← geht auf ein Tag,
/// Entf entfernt es. Die Liste öffnet auch ohne Eingabe (Klick ins Feld, Pfeil rechts, ↓ oder Alt+↓); dann ist nichts markiert und Enter wählt nichts.
/// Die Liste öffnet mit 4 Abstand nach unten und reicht höchstens bis 8 vor den Fensterrand; passen dort keine vier Einträge, klappt sie nach oben.
/// Ändert sich die Fenstergröße, wird die offene Liste neu platziert; rollt die Seite, schließt sie. Ein Mausklick auf ein Kreuz lässt Eingabe und Liste stehen,
/// ebenso das Kontextmenü des Tippfelds. Der Fokusrahmen steht nur nach Tastaturbedienung.
/// Für die Sprachausgabe meldet das Feld auf- oder zugeklappt, die Einträge der Liste sind Listeneinträge, der markierte gilt als gewählt.
/// Das Feld lädt nichts: Werte, Platzhalter und Texte kommen vom Verwender, Aussehen und Vorlage stehen in <c>Styles.axaml</c>.
/// Die Tags stehen in der Reihenfolge des Wählens; beim Setzen von <see cref="Options"/> schon gewählte Werte stehen in deren Reihenfolge vorn.
/// </summary>
public sealed class TagPicker : TemplatedControl
{
    public const string TagClass = "tagpicker-tag";

    public const string RemoveClass = "tagpicker-remove";

    public const string OptionClass = "tagpicker-option";

    private const string CrossClass = "tagpicker-cross";

    private const string MarkClass = "mark";

    private const string ValueSlot = "{0}";

    private const double ListGap = 4;

    private const double WindowEdgeGap = 8;

    // Abstand der Einträge in der Vorlage (PART_Options).
    private const double RowGap = 2;

    private const int MaxVisibleRows = 8;

    private const int MinRowsBelow = 4;

    public static readonly StyledProperty<IEnumerable<ITagOption>?> OptionsProperty =
        AvaloniaProperty.Register<TagPicker, IEnumerable<ITagOption>?>(nameof(Options));

    public static readonly StyledProperty<string?> PlaceholderTextProperty =
        AvaloniaProperty.Register<TagPicker, string?>(nameof(PlaceholderText));

    public static readonly StyledProperty<string?> NoMatchFormatProperty =
        AvaloniaProperty.Register<TagPicker, string?>(nameof(NoMatchFormat));

    public static readonly StyledProperty<string?> RemoveNameFormatProperty =
        AvaloniaProperty.Register<TagPicker, string?>(nameof(RemoveNameFormat));

    public static readonly DirectProperty<TagPicker, bool> IsDropDownOpenProperty =
        AvaloniaProperty.RegisterDirect<TagPicker, bool>(nameof(IsDropDownOpen), picker => picker.IsDropDownOpen);

    private readonly List<ITagOption> _chosen = [];
    private readonly List<Button> _removeButtons = [];
    private List<ITagOption> _matches = [];
    private int _marked = -1;
    private bool _isDropDownOpen;
    private bool _isAttached;
    private bool _isSubscribed;
    private bool _crossPressedByPointer;
    private TopLevel? _watchedRoot;
    private Border? _field;
    private Border? _edge;
    private Border? _underline;
    private Border? _focusRing;
    private Control? _chevron;
    private TagFlowPanel? _tags;
    private TextBox? _input;
    private Popup? _popup;
    private Border? _list;
    private ScrollViewer? _scroll;
    private TextBlock? _noMatch;
    private Panel? _optionRows;

    static TagPicker() => FocusableProperty.OverrideDefaultValue<TagPicker>(false);

    public TagPicker()
    {
        AddHandler(KeyDownEvent, OnKeyDownFirst, RoutingStrategies.Tunnel);
        AddHandler(PointerPressedEvent, OnFieldPointerPressed, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    /// <summary>Alle wählbaren Werte in der Reihenfolge der Liste. Eine andere Menge kommt als neue Liste; meldet ein Wert Änderungen (<see cref="INotifyPropertyChanged"/>), folgt das Feld.</summary>
    public IEnumerable<ITagOption>? Options
    {
        get => GetValue(OptionsProperty);
        set => SetValue(OptionsProperty, value);
    }

    /// <summary>Beispiel im leeren Feld („z. B. Englisch“); verschwindet mit dem ersten Tag.</summary>
    public string? PlaceholderText
    {
        get => GetValue(PlaceholderTextProperty);
        set => SetValue(PlaceholderTextProperty, value);
    }

    /// <summary>Text der Liste ohne Treffer; <c>{0}</c> steht für die Eingabe („Keine Sprache mit „{0}“.“).</summary>
    public string? NoMatchFormat
    {
        get => GetValue(NoMatchFormatProperty);
        set => SetValue(NoMatchFormatProperty, value);
    }

    /// <summary>Name des Kreuzes an einem Tag für die Sprachausgabe; <c>{0}</c> steht für den Wert („{0} entfernen“).</summary>
    public string? RemoveNameFormat
    {
        get => GetValue(RemoveNameFormatProperty);
        set => SetValue(RemoveNameFormatProperty, value);
    }

    /// <summary>Ob die Liste offen ist; dann gehört Esc dem Feld (<see cref="FieldBehaviors.HasPendingChange"/>).</summary>
    public bool IsDropDownOpen
    {
        get => _isDropDownOpen;
        private set
        {
            if (SetAndRaise(IsDropDownOpenProperty, ref _isDropDownOpen, value))
            {
                (ControlAutomationPeer.FromElement(this) as TagPickerPeer)?.StateChanged(!value, value);
            }
        }
    }

    private bool HasInput => !string.IsNullOrEmpty(_input?.Text);

    protected override AutomationPeer OnCreateAutomationPeer() => new TagPickerPeer(this);

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (_input is not null)
        {
            _input.PropertyChanged -= OnInputPropertyChanged;
            _input.TemplateApplied -= OnInputTemplateApplied;
            _input.GotFocus -= OnInputGotFocus;
        }

        if (_field is not null)
        {
            _field.PropertyChanged -= OnFieldPropertyChanged;
        }

        _field = e.NameScope.Find<Border>("PART_Field");
        _edge = e.NameScope.Find<Border>("PART_Edge");
        _underline = e.NameScope.Find<Border>("PART_Underline");
        _focusRing = e.NameScope.Find<Border>("PART_FocusRing");
        _chevron = e.NameScope.Find<Control>("PART_Chevron");
        _tags = e.NameScope.Find<TagFlowPanel>("PART_Tags");
        _input = e.NameScope.Find<TextBox>("PART_Input");
        _popup = e.NameScope.Find<Popup>("PART_Popup");
        _list = e.NameScope.Find<Border>("PART_List");
        _scroll = e.NameScope.Find<ScrollViewer>("PART_Scroll");
        _noMatch = e.NameScope.Find<TextBlock>("PART_NoMatch");
        _optionRows = e.NameScope.Find<Panel>("PART_Options");
        if (_popup is not null)
        {
            _popup.PlacementTarget = _field;
        }

        if (_field is not null)
        {
            _field.PropertyChanged += OnFieldPropertyChanged;
        }

        if (_input is not null)
        {
            _input.PropertyChanged += OnInputPropertyChanged;
            _input.TemplateApplied += OnInputTemplateApplied;
            _input.GotFocus += OnInputGotFocus;
            // Den Fokus hat das Tippfeld; Name, Beschriftung und Hilfetext hängen am Feld (wie bei der AutoCompleteBox in AccessibleNames).
            _input.Bind(AutomationProperties.NameProperty, this.GetObservable(AutomationProperties.NameProperty));
            _input.Bind(AutomationProperties.LabeledByProperty, this.GetObservable(AutomationProperties.LabeledByProperty));
            _input.Bind(AutomationProperties.HelpTextProperty, this.GetObservable(AutomationProperties.HelpTextProperty));
        }

        Sync();
        MirrorState();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == OptionsProperty)
        {
            Unsubscribe(change.OldValue as IEnumerable<ITagOption>);
            Subscribe();
            _chosen.Clear();
            Sync();
        }
        else if (change.Property == PlaceholderTextProperty || change.Property == NoMatchFormatProperty || change.Property == RemoveNameFormatProperty)
        {
            Sync();
        }
        else if (change.Property == IsKeyboardFocusWithinProperty || change.Property == IsPointerOverProperty || change.Property == IsEnabledProperty)
        {
            MirrorState();
            if (change.Property == IsKeyboardFocusWithinProperty && !IsKeyboardFocusWithin)
            {
                // Erst nach dem laufenden Fokuswechsel: Das Kontextmenü des Tippfelds gilt erst als offen, wenn es den Fokus schon hat.
                Dispatcher.UIThread.Post(CloseWhenFocusLeft);
            }
        }
    }

    // Hat das eigene Kontextmenü den Fokus, bleiben Eingabe und Liste stehen (Ausschneiden, Kopieren, Einfügen per Maus); nach dem Schließen wird neu geprüft.
    private void CloseWhenFocusLeft()
    {
        if (IsKeyboardFocusWithin)
        {
            return;
        }

        if (_input?.ContextFlyout is { IsOpen: true } menu)
        {
            menu.Closed -= OnContextMenuClosed;
            menu.Closed += OnContextMenuClosed;
            return;
        }

        CloseAndClear();
    }

    private void OnContextMenuClosed(object? sender, EventArgs e)
    {
        if (sender is FlyoutBase menu)
        {
            menu.Closed -= OnContextMenuClosed;
        }

        Dispatcher.UIThread.Post(CloseWhenFocusLeft);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _isAttached = true;
        Subscribe();
        Sync();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _isAttached = false;
        Close();
        Unsubscribe(Options);
    }

    // Solange das Feld im Fenster steht, folgt es Werten, die ihre Änderung melden (eine andere Person in derselben Karte).
    private void Subscribe()
    {
        if (_isSubscribed || !_isAttached)
        {
            return;
        }

        _isSubscribed = true;
        foreach (var option in (Options ?? []).OfType<INotifyPropertyChanged>())
        {
            option.PropertyChanged += OnOptionChanged;
        }
    }

    private void Unsubscribe(IEnumerable<ITagOption>? options)
    {
        if (!_isSubscribed)
        {
            return;
        }

        _isSubscribed = false;
        foreach (var option in (options ?? []).OfType<INotifyPropertyChanged>())
        {
            option.PropertyChanged -= OnOptionChanged;
        }
    }

    private void OnOptionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is null or nameof(ITagOption.IsSelected))
        {
            Sync();
        }
    }

    /// <summary>Gleicht Tags und Liste mit den Werten ab: Abgewählte fallen weg, neu Gewählte kommen ans Ende.</summary>
    private void Sync()
    {
        var options = Options?.ToList() ?? [];
        _chosen.RemoveAll(option => !option.IsSelected || !options.Contains(option));
        _chosen.AddRange(options.Where(option => option.IsSelected && !_chosen.Contains(option)));
        BuildTags();
        Filter();
    }

    private void BuildTags()
    {
        if (_tags is null || _input is null)
        {
            return;
        }

        _tags.Children.RemoveAll(_tags.Children.Where(child => !ReferenceEquals(child, _input)).ToList());
        _removeButtons.Clear();
        for (var i = 0; i < _chosen.Count; i++)
        {
            _tags.Children.Insert(i, TagFor(_chosen[i]));
        }

        _input.PlaceholderText = _chosen.Count == 0 ? PlaceholderText : null;
    }

    private Border TagFor(ITagOption option)
    {
        // Der Knopf ist die Klickfläche 24 × 24, die Fläche des Zeichens darin der sichtbare Kreis 16 (Styles.axaml).
        var cross = new Border { Child = new Icon { Data = Icons.Close, Width = 16, Height = 16 } };
        cross.Classes.Add(CrossClass);
        var remove = new Button { Content = cross, IsTabStop = false, Tag = option };
        remove.Classes.Add(RemoveClass);
        AutomationProperties.SetName(remove, (RemoveNameFormat ?? ValueSlot).Replace(ValueSlot, option.Label, StringComparison.Ordinal));
        remove.Click += OnRemoveClick;
        _removeButtons.Add(remove);
        var label = new TextBlock { Text = option.Label, VerticalAlignment = VerticalAlignment.Center };
        label.Classes.Add("small");
        var tag = new Border { Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { label, remove } } };
        tag.Classes.Add(TagClass);
        return tag;
    }

    /// <summary>Die noch nicht gewählten Werte, die zur Eingabe passen: zuerst die mit einem Wort, das so beginnt, dann die übrigen Treffer.</summary>
    private void Filter()
    {
        var query = (_input?.Text ?? "").Trim();
        var hits = (Options ?? []).Where(option => !option.IsSelected).Select(option => (Option: option, Hit: Match.In(option.Label, query))).Where(hit => hit.Hit is not null).ToList();
        var ordered = hits.Where(hit => hit.Hit!.IsWordStart).Concat(hits.Where(hit => !hit.Hit!.IsWordStart)).ToList();
        _matches = [.. ordered.Select(hit => hit.Option)];
        _marked = query.Length > 0 && _matches.Count > 0 ? 0 : -1;
        if (_optionRows is not null)
        {
            _optionRows.Children.Clear();
            _optionRows.Children.AddRange(ordered.Select(hit => RowFor(hit.Option, hit.Hit!)));
            ShowMark();
        }

        if (_noMatch is not null)
        {
            _noMatch.IsVisible = _matches.Count == 0;
            _noMatch.Text = (NoMatchFormat ?? "").Replace(ValueSlot, query, StringComparison.Ordinal);
        }

        ShowList();
    }

    private OptionRow RowFor(ITagOption option, Match hit)
    {
        var row = new OptionRow { Child = new HighlightedText { Segments = hit.Segments(option.Label), TextTrimming = TextTrimming.CharacterEllipsis }, Tag = option };
        row.Classes.Add(OptionClass);
        AutomationProperties.SetName(row, option.Label);
        row.Tapped += OnRowTapped;
        return row;
    }

    private void Mark(int index)
    {
        if (_matches.Count == 0)
        {
            return;
        }

        _marked = Math.Clamp(index, 0, _matches.Count - 1);
        ShowMark();
        _optionRows?.Children[_marked].BringIntoView();
    }

    private void ShowMark()
    {
        for (var i = 0; i < (_optionRows?.Children.Count ?? 0); i++)
        {
            ((OptionRow)_optionRows!.Children[i]).IsMarked = i == _marked;
        }
    }

    private void Pick(ITagOption option)
    {
        option.IsSelected = true;
        _input?.Clear();
        Sync();
    }

    // Der Fokus geht vor dem Abgleich ins Tippfeld: Das Kreuz, das ihn trägt, fällt beim Abgleich weg, und ohne Fokus im Feld gingen Eingabe und Liste verloren.
    private void Remove(ITagOption option, NavigationMethod method)
    {
        if (IsKeyboardFocusWithin)
        {
            _input?.Focus(method);
        }

        option.IsSelected = false;
        Sync();
    }

    // Sind alle Werte gewählt und nichts getippt, gibt es nichts zu zeigen: Die Liste bleibt dann zu und Esc gehört der Maske.
    private void Open()
    {
        if (IsDropDownOpen || (!HasInput && (Options ?? []).All(option => option.IsSelected)))
        {
            return;
        }

        IsDropDownOpen = true;
        _watchedRoot = TopLevel.GetTopLevel(this);
        if (_watchedRoot is not null)
        {
            _watchedRoot.AddHandler(PointerPressedEvent, OnPointerPressedAnywhere, RoutingStrategies.Tunnel, handledEventsToo: true);
            _watchedRoot.AddHandler(ScrollViewer.ScrollChangedEvent, OnScrolledAnywhere, RoutingStrategies.Bubble, handledEventsToo: true);
            _watchedRoot.PropertyChanged += OnRootPropertyChanged;
        }

        Filter();
    }

    private void Close()
    {
        if (!IsDropDownOpen)
        {
            return;
        }

        IsDropDownOpen = false;
        if (_watchedRoot is not null)
        {
            _watchedRoot.RemoveHandler(PointerPressedEvent, OnPointerPressedAnywhere);
            _watchedRoot.RemoveHandler(ScrollViewer.ScrollChangedEvent, OnScrolledAnywhere);
            _watchedRoot.PropertyChanged -= OnRootPropertyChanged;
        }

        _watchedRoot = null;
        ShowList();
    }

    private void CloseAndClear()
    {
        _input?.Clear();
        Close();
    }

    // Wird der letzte freie Wert gewählt, während die Liste offen ist, verschwindet sie, bis wieder etwas zu zeigen ist.
    private void ShowList()
    {
        if (_popup is null || _list is null || _field is null)
        {
            return;
        }

        _list.Width = _field.Bounds.Width;
        PlaceList();
        _popup.IsOpen = IsDropDownOpen && (_matches.Count > 0 || HasInput);
    }

    /// <summary>
    /// Richtung und Höhe der Liste (Brief 5.26): nach unten, so hoch wie der Platz bis 8 vor dem Fensterrand, höchstens acht Einträge; passen unten
    /// keine vier Einträge (bei weniger Treffern: nicht alle) und ist oben mehr Platz, nach oben. In beiden Richtungen 4 Abstand zum Feld.
    /// </summary>
    private void PlaceList()
    {
        if (_popup is null || _list is null || _field is null || _scroll is null
            || TopLevel.GetTopLevel(this) is not { } window || _field.TranslatePoint(default, window) is not { } origin)
        {
            return;
        }

        var row = this.TryFindResource("ItemMinHeight", out var value) && value is double height ? height : 32;
        double HeightOf(int rows) => (rows * row) + ((rows - 1) * RowGap);
        var frame = _list.BorderThickness.Top + _list.BorderThickness.Bottom + _list.Padding.Top + _list.Padding.Bottom;
        var below = window.ClientSize.Height - origin.Y - _field.Bounds.Height - ListGap - WindowEdgeGap - frame;
        var above = origin.Y - ListGap - WindowEdgeGap - frame;
        var opensUp = below < HeightOf(Math.Clamp(_matches.Count, 1, MinRowsBelow)) && above > below;
        _popup.Placement = opensUp ? PlacementMode.TopEdgeAlignedLeft : PlacementMode.BottomEdgeAlignedLeft;
        _popup.VerticalOffset = opensUp ? -ListGap : ListGap;
        _scroll.MaxHeight = Math.Max(row, Math.Min(HeightOf(MaxVisibleRows), opensUp ? above : below));
    }

    // Wächst das Feld um eine Zeile, während die Liste offen ist, rückt die Liste nach.
    private void OnFieldPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == BoundsProperty && IsDropDownOpen)
        {
            ShowList();
        }
    }

    // Andere Fenstergröße bei offener Liste: Richtung und Höhe neu bestimmen, nach dem Layout, damit die Lage des Feldes schon stimmt.
    private void OnRootPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TopLevel.ClientSizeProperty)
        {
            Dispatcher.UIThread.Post(
                () =>
                {
                    if (IsDropDownOpen)
                    {
                        ShowList();
                    }
                },
                DispatcherPriority.Loaded);
        }
    }

    // Rollt ein Bereich, in dem das Feld liegt, stünde die Liste nicht mehr am Feld: Sie schließt wie bei einem Klick daneben.
    // Ohne Versatz (nur Inhalt oder Sichtbereich anders groß) bleibt sie offen.
    private void OnScrolledAnywhere(object? sender, ScrollChangedEventArgs e)
    {
        if (e.OffsetDelta != default && e.Source is Visual scrolled && scrolled.IsVisualAncestorOf(this))
        {
            CloseAndClear();
        }
    }

    private void MirrorState()
    {
        _edge?.Classes.Set("hover", IsPointerOver && IsEffectivelyEnabled);
        _underline?.Classes.Set("on", IsKeyboardFocusWithin);
    }

    private bool IsInList(Visual visual) => _list is not null && (ReferenceEquals(visual, _list) || _list.IsVisualAncestorOf(visual));

    // Liste und Kontextmenü liegen in eigenen Flächen; ihre Ereignisse steigen trotzdem bis zum Feld auf.
    private bool IsInField(Visual visual) => ReferenceEquals(visual, this) || this.IsVisualAncestorOf(visual);

    private void OnInputPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TextBox.TextProperty)
        {
            if (HasInput)
            {
                Open();
            }

            Filter();
        }
        else if (e.Property == IsFocusedProperty && _focusRing is not null && _input is { IsFocused: false })
        {
            _focusRing.IsVisible = false;
        }
    }

    // Die Vorlage setzt den Platzhalter mit 50 % Deckkraft; fg-2 voll deckend erreicht 4,5:1 (Brief 5.2). Das Tippfeld trägt keine Streifen von FieldChrome, deshalb hier.
    private static void OnInputTemplateApplied(object? sender, TemplateAppliedEventArgs e)
    {
        foreach (var name in new[] { "PART_Placeholder", "PART_FloatingPlaceholder" })
        {
            if (e.NameScope.Find<TextBlock>(name) is { } placeholder)
            {
                placeholder.Opacity = 1;
            }
        }
    }

    // Tastaturfokus (Brief 4.5): Der Rahmen liegt um das ganze Feld, nicht um das Tippfeld darin. Er steht nur nach Tab oder Pfeiltaste,
    // nicht nach Mausklick, Fensterwechsel oder Fokus aus dem Code (wie der Tooltip bei Fokus in ToolTipBehavior).
    private void OnInputGotFocus(object? sender, FocusChangedEventArgs e)
    {
        if (_focusRing is not null)
        {
            _focusRing.IsVisible = e.NavigationMethod is NavigationMethod.Tab or NavigationMethod.Directional;
        }
    }

    private void OnRemoveClick(object? sender, RoutedEventArgs e)
    {
        var method = _crossPressedByPointer ? NavigationMethod.Pointer : NavigationMethod.Directional;
        _crossPressedByPointer = false;
        if (sender is Button { Tag: ITagOption option })
        {
            Remove(option, method);
        }
    }

    private void OnRowTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Border { Tag: ITagOption option })
        {
            Pick(option);
            e.Handled = true;
        }
    }

    // Ein Klick mit der linken Taste ins Feld setzt den Fokus ins Tippfeld und öffnet die Liste; der Pfeil öffnet oder schließt. Die Kreuze, die Liste und
    // das Kontextmenü des Tippfelds (rechte Taste) behandeln ihren Klick selbst.
    // Nach allen anderen (Bubble), damit der Fokus im Tippfeld bleibt, auch wenn ein Bereich um das Feld ihn beim Klick an sich zieht.
    private void OnFieldPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_input is null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || e.Source is not Visual source || !IsInField(source))
        {
            return;
        }

        if (source.FindAncestorOfType<Button>(includeSelf: true) is not null)
        {
            // Der Klick des Kreuzes folgt beim Loslassen; er soll dann als Mausbedienung gelten.
            _crossPressedByPointer = true;
            return;
        }

        if (!_input.IsFocused)
        {
            _input.Focus(NavigationMethod.Pointer);
        }

        if (IsDropDownOpen && _chevron is not null && (ReferenceEquals(source, _chevron) || _chevron.IsVisualAncestorOf(source)))
        {
            CloseAndClear();
        }
        else
        {
            Open();
        }
    }

    // Ein Klick neben Feld und Liste schließt die Liste, auch wenn der Fokus dabei im Tippfeld bleibt. Solange das Kontextmenü des Tippfelds offen ist,
    // gehört der Klick dem Menü; nach dessen Schließen entscheidet der Fokus (CloseWhenFocusLeft).
    private void OnPointerPressedAnywhere(object? sender, PointerPressedEventArgs e)
    {
        if (e.Source is Visual source && !IsInField(source) && !IsInList(source) && _input?.ContextFlyout is not { IsOpen: true })
        {
            CloseAndClear();
        }
    }

    // Vor dem Tippfeld (Tunnel), damit Enter, Esc und die Pfeile der Liste gehören, solange sie etwas zu tun haben; sonst gehen sie an Feld und Maske weiter.
    private void OnKeyDownFirst(object? sender, KeyEventArgs e)
    {
        _crossPressedByPointer = false;
        if (e.Handled || _input is null)
        {
            return;
        }

        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None && (IsDropDownOpen || HasInput))
        {
            CloseAndClear();
            e.Handled = true;
        }
        else if (ReferenceEquals(e.Source, _input))
        {
            e.Handled = OnInputKey(e.Key, e.KeyModifiers);
        }
        else if (e.Source is Button { Tag: ITagOption option } && e.KeyModifiers == KeyModifiers.None)
        {
            e.Handled = OnTagKey(e.Key, option);
        }
    }

    private bool OnInputKey(Key key, KeyModifiers modifiers)
    {
        var plain = modifiers == KeyModifiers.None;
        switch (key)
        {
            case Key.Down when !IsDropDownOpen && (plain || modifiers == KeyModifiers.Alt):
                Open();
                return true;
            case Key.Down when plain:
                Mark(_marked + 1);
                return true;
            case Key.Up when plain && IsDropDownOpen:
                if (_marked > 0)
                {
                    Mark(_marked - 1);
                }

                return true;
            // Mit Eingabe ohne Treffer bleibt Enter beim Feld, damit der Standardknopf der Maske nicht mit halb Getipptem auslöst.
            case Key.Enter when plain && IsDropDownOpen && (_marked >= 0 || HasInput):
                if (_marked >= 0)
                {
                    Pick(_matches[_marked]);
                }

                return true;
            case Key.Back when plain && !HasInput && _chosen.Count > 0:
                Remove(_chosen[^1], NavigationMethod.Directional);
                return true;
            case Key.Left when plain && !HasInput && _chosen.Count > 0:
                _removeButtons[^1].Focus(NavigationMethod.Directional);
                return true;
            default:
                return false;
        }
    }

    private bool OnTagKey(Key key, ITagOption option)
    {
        var index = _chosen.IndexOf(option);
        switch (key)
        {
            case Key.Left:
                _removeButtons[Math.Max(0, index - 1)].Focus(NavigationMethod.Directional);
                return true;
            case Key.Right when index < _chosen.Count - 1:
                _removeButtons[index + 1].Focus(NavigationMethod.Directional);
                return true;
            case Key.Right:
                _input?.Focus(NavigationMethod.Directional);
                return true;
            case Key.Delete or Key.Back:
                Remove(option, NavigationMethod.Directional);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Fundstelle der Eingabe in einer Beschriftung; ohne Eingabe passt jede Beschriftung und nichts ist hervorgehoben.</summary>
    private sealed record Match(int Start, int Length, bool IsWordStart)
    {
        public static Match? In(string label, string query)
        {
            if (query.Length == 0)
            {
                return new Match(0, 0, true);
            }

            // Die Länge der Fundstelle kommt vom Vergleich, nicht von der Eingabe: Ein zerlegter Umlaut (a + U+0308) trifft „ä“, unsichtbare Zeichen zählen nicht.
            var compare = CultureInfo.CurrentCulture.CompareInfo;
            Match? first = null;
            var from = 0;
            while (from <= label.Length)
            {
                var at = compare.IndexOf(label.AsSpan(from), query, CompareOptions.IgnoreCase, out var length);
                if (at < 0)
                {
                    break;
                }

                at += from;
                if (at == 0 || !char.IsLetterOrDigit(label[at - 1]))
                {
                    return new Match(at, length, true);
                }

                first ??= new Match(at, length, false);
                from = at + 1;
            }

            return first;
        }

        public IReadOnlyList<TextSegment> Segments(string label)
        {
            TextSegment[] parts = [new(label[..Start], false), new(label.Substring(Start, Length), true), new(label[(Start + Length)..], false)];
            return [.. parts.Where(part => part.Text.Length > 0)];
        }
    }

    /// <summary>Eintrag der Liste: für die Sprachausgabe ein Listeneintrag, der per Tastatur markierte gilt als gewählt (der Fokus bleibt im Tippfeld).</summary>
    private sealed class OptionRow : Border
    {
        private bool _isMarked;

        public bool IsMarked
        {
            get => _isMarked;
            set
            {
                if (_isMarked == value)
                {
                    return;
                }

                _isMarked = value;
                Classes.Set(MarkClass, value);
                (ControlAutomationPeer.FromElement(this) as OptionRowPeer)?.MarkChanged(!value, value);
            }
        }

        protected override Type StyleKeyOverride => typeof(Border);

        protected override AutomationPeer OnCreateAutomationPeer() => new OptionRowPeer(this);

        private sealed class OptionRowPeer(OptionRow owner) : ControlAutomationPeer(owner), ISelectionItemProvider
        {
            public bool IsSelected => owner.IsMarked;

            public ISelectionProvider? SelectionContainer => null;

            // Wählen per Screenreader-Befehl gibt es nicht; die Markierung gehört den Pfeiltasten im Tippfeld.
            public void AddToSelection()
            {
            }

            public void RemoveFromSelection()
            {
            }

            public void Select()
            {
            }

            public void MarkChanged(bool wasMarked, bool isMarked) =>
                RaisePropertyChangedEvent(SelectionItemPatternIdentifiers.IsSelectedProperty, wasMarked, isMarked);

            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ListItem;

            protected override bool IsContentElementCore() => true;

            protected override bool IsControlElementCore() => true;
        }
    }

    /// <summary>Das Feld als Auswahlfeld mit Zustand auf- oder zugeklappt; den Fokus und den Text trägt das Tippfeld darin.</summary>
    private sealed class TagPickerPeer(TagPicker owner) : ControlAutomationPeer(owner), IExpandCollapseProvider
    {
        public bool ShowsMenu => false;

        public ExpandCollapseState ExpandCollapseState => owner.IsDropDownOpen ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed;

        public void Expand() => owner.Open();

        public void Collapse() => owner.CloseAndClear();

        public void StateChanged(bool wasExpanded, bool isExpanded) =>
            RaisePropertyChangedEvent(ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty,
                wasExpanded ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed,
                isExpanded ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed);

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ComboBox;
    }
}

/// <summary>
/// Anordnung im <see cref="TagPicker"/>: Die Kinder stehen nebeneinander mit 8 Abstand und brechen um (Zeilenabstand 8); das letzte Kind, das Tippfeld,
/// füllt den Rest seiner Zeile und rutscht in eine neue, wenn weniger als 96 bleiben.
/// </summary>
public sealed class TagFlowPanel : Panel
{
    private const double Gap = 8;

    private const double MinFillWidth = 96;

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children)
        {
            child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        }

        var rows = Rows(availableSize.Width);
        var width = double.IsInfinity(availableSize.Width) ? rows.Max(row => row.Right) : availableSize.Width;
        return new Size(width, rows[^1].Bottom);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (var row in Rows(finalSize.Width))
        {
            foreach (var (child, x, width) in row.Items)
            {
                child.Arrange(new Rect(x, row.Top, width, row.Height));
            }
        }

        return finalSize;
    }

    private List<Row> Rows(double available)
    {
        var rows = new List<Row> { new(0) };
        var visible = Children.Where(child => child.IsVisible).ToList();
        for (var i = 0; i < visible.Count; i++)
        {
            var child = visible[i];
            var fills = i == visible.Count - 1;
            var needed = fills ? Math.Max(MinFillWidth, child.DesiredSize.Width) : child.DesiredSize.Width;
            var row = rows[^1];
            if (row.Items.Count > 0 && row.Right + Gap + needed > available)
            {
                row = new Row(row.Bottom + Gap);
                rows.Add(row);
            }

            var x = row.Items.Count == 0 ? 0 : row.Right + Gap;
            var width = fills && !double.IsInfinity(available) ? Math.Max(needed, available - x) : needed;
            row.Items.Add((child, x, width));
            row.Right = x + width;
            row.Height = Math.Max(row.Height, child.DesiredSize.Height);
        }

        return rows;
    }

    private sealed class Row(double top)
    {
        public List<(Control Child, double X, double Width)> Items { get; } = [];

        public double Top { get; } = top;

        public double Height { get; set; }

        public double Right { get; set; }

        public double Bottom => Top + Height;
    }
}
