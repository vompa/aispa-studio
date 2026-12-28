using System.ComponentModel;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Views;

/// <summary>
/// Reiter „Stammdaten“ (R05 Slice 98). Setzt den Fokus ins Namensfeld, wenn der Name beim Speichern fehlt (masken.md, R8), und führt Fokus und Tasten der
/// Aufklappfläche „Farbe im Kalender“ (Brief 5.38); was gewählt, vergeben oder zu hell ist, entscheidet das ViewModel.
/// </summary>
public partial class PersonDetailsView : UserControl
{
    private PersonDetailsViewModel? _model;
    private bool _colorOpenedByPointer;
    private bool _colorKeyInPanel;

    public PersonDetailsView()
    {
        InitializeComponent();
        // Womit das Farbfeld zuletzt bedient wurde; vor dem Knopf selbst, der Klick und Enter verbraucht.
        ColorButton.AddHandler(PointerPressedEvent, (_, _) => _colorOpenedByPointer = true, RoutingStrategies.Tunnel);
        ColorButton.AddHandler(KeyDownEvent, (_, _) => _colorOpenedByPointer = false, RoutingStrategies.Tunnel);
        // Womit in der Aufklappfläche zuletzt bedient wurde: Enter und Klick auf eine Farbe kommen beide als Klick an.
        ColorPanel.AddHandler(PointerPressedEvent, (_, _) => _colorKeyInPanel = false, RoutingStrategies.Tunnel);
        ColorPanel.AddHandler(KeyDownEvent, (_, _) => _colorKeyInPanel = true, RoutingStrategies.Tunnel);
        ((Flyout)ColorButton.Flyout!).CustomPopupPlacementCallback = PlaceColorFlyout;
        DataContextChanged += (_, _) =>
        {
            Detach();
            if (TopLevel.GetTopLevel(this) is not null)
            {
                Attach();
            }
        };
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Attach();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Detach();
        base.OnDetachedFromVisualTree(e);
    }

    private void Attach()
    {
        Detach();
        _model = DataContext as PersonDetailsViewModel;
        if (_model is not null)
        {
            _model.PropertyChanged += OnModelChanged;
            FocusRequested();
        }
    }

    private void Detach()
    {
        if (_model is not null)
        {
            _model.PropertyChanged -= OnModelChanged;
            _model = null;
        }
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PersonDetailsViewModel.FocusTarget))
        {
            FocusRequested();
        }
    }

    private void FocusRequested()
    {
        if (_model is not { FocusTarget: PersonDetailsViewModel.NameField } model || TopLevel.GetTopLevel(this) is null)
        {
            return;
        }

        model.FocusTarget = null;
        // Erst nach dem Layout: der Reiter wird mit der Auswahl sichtbar.
        Dispatcher.UIThread.Post(() =>
        {
            PersonNameField.BringIntoView();
            PersonNameField.Focus();
        }, DispatcherPriority.Loaded);
    }

    private const int ColorColumns = 6;

    /// <summary>Abstand der Aufklappfläche zum Feld, nach unten wie nach oben (Brief 5.38).</summary>
    private const double ColorFlyoutGap = 4;

    /// <summary>So weit bleibt die Aufklappfläche vom Fensterrand, bevor sie nach oben klappt (wie die Liste des Tag-Pickers, Brief 5.26).</summary>
    private const double WindowEdgeGap = 8;

    private List<Button> Swatches => [.. ColorGrid.GetVisualDescendants().OfType<Button>()];

    /// <summary>Alt+↓ öffnet die Aufklappfläche wie bei einer Auswahlliste; Enter und Leertaste öffnet der Knopf selbst.</summary>
    private void OnColorButtonKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down && e.KeyModifiers == KeyModifiers.Alt)
        {
            ColorButton.Flyout?.ShowAt(ColorButton);
            e.Handled = true;
        }
    }

    /// <summary>
    /// Der Fokus steht beim Öffnen auf der gewählten Farbe, bei einer eigenen Farbe in deren Feld (dort ist keine Farbe der Palette vorgemerkt).
    /// Den Fokusring zeigt nur, wer mit der Tastatur geöffnet hat (Brief 4.5); nach einem Mausklick liegt der Fokus dort ohne Ring.
    /// </summary>
    private void OnColorFlyoutOpened(object? sender, EventArgs e)
    {
        _model?.ResetColorChoice();
        var method = _colorOpenedByPointer ? NavigationMethod.Pointer : NavigationMethod.Directional;
        Dispatcher.UIThread.Post(() =>
        {
            InputElement target = Swatches.FirstOrDefault(b => b.DataContext is PersonColorOption { IsSelected: true }) is { } selected ? selected : CustomColorField;
            if (target.IsFocused)
            {
                // Die Aufklappfläche setzt den Fokus beim Öffnen selbst auf ihr erstes Ziel, ohne Bedienart: neu setzen, damit der Ring zur Bedienart passt.
                ColorButton.Focus(method);
            }

            target.Focus(method);
        }, DispatcherPriority.Loaded);
    }

    /// <summary>
    /// Ein gültiger Farbcode im Feld „Eigene Farbe“ gilt auch ohne Enter (Klick daneben); Esc und die Wahl im Raster haben das Feld vorher zurückgestellt.
    /// Der Fokus kehrt auf das Feld zurück; nach Enter oder Esc steht er dort schon mit Fokusring (<see cref="HideColorFlyout"/>).
    /// </summary>
    private void OnColorFlyoutClosed(object? sender, EventArgs e)
    {
        _model?.CloseColorChoice();
        ColorButton.Focus(NavigationMethod.Pointer);
    }

    /// <summary>
    /// Schließt nach einer Wahl oder Esc: der Fokus geht vorher auf das Feld, mit Fokusring nur nach Tastaturbedienung (Brief 4.5).
    /// Die Aufklappfläche gibt den Fokus beim Schließen sonst selbst ohne Bedienart zurück, und ein zweites Setzen auf dasselbe Ziel ändert den Ring nicht.
    /// </summary>
    private void HideColorFlyout(bool byKey)
    {
        ColorButton.Focus(byKey ? NavigationMethod.Directional : NavigationMethod.Pointer);
        ColorButton.Flyout?.Hide();
    }

    /// <summary>
    /// Nach unten mit 4 Abstand zum Feld; reicht der Platz bis 8 vor dem Fensterrand nicht und passt die Fläche über das Feld, nach oben mit demselben Abstand.
    /// Die eingebaute Platzierung behält beim Umklappen den Versatz nach unten, die Fläche läge dann 4 auf dem Feld.
    /// </summary>
    private void PlaceColorFlyout(CustomPopupPlacement placement)
    {
        var height = placement.PopupSize.Height + ColorFlyoutGap + WindowEdgeGap;
        var opensUp = TopLevel.GetTopLevel(ColorButton) is { } window && ColorButton.TranslatePoint(default, window) is { } origin
            && origin.Y + ColorButton.Bounds.Height + height > window.ClientSize.Height && origin.Y >= height;
        placement.Anchor = opensUp ? PopupAnchor.TopLeft : PopupAnchor.BottomLeft;
        placement.Gravity = opensUp ? PopupGravity.TopRight : PopupGravity.BottomRight;
        placement.Offset = new Point(0, opensUp ? -ColorFlyoutGap : ColorFlyoutGap);
    }

    /// <summary>Pfeile bewegen den Fokus im Raster, ohne zu wählen und ohne Umlauf; Esc schließt ohne Änderung.</summary>
    private void OnColorPanelKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            _model?.ResetColorChoice();
            HideColorFlyout(byKey: true);
            e.Handled = true;
            return;
        }

        var swatches = Swatches;
        var index = e.Source is Button source ? swatches.IndexOf(source) : -1;
        var step = e.Key switch
        {
            Key.Left => -1,
            Key.Right => 1,
            Key.Up => -ColorColumns,
            Key.Down => ColorColumns,
            _ => 0,
        };
        if (index < 0 || step == 0)
        {
            return;
        }

        // Die Taste gehört dem Raster, auch am Rand: der Fokus springt nicht aus ihm heraus.
        e.Handled = true;
        var next = index + step;
        var staysInRow = Math.Abs(step) != 1 || next / ColorColumns == index / ColorColumns;
        if (next >= 0 && next < swatches.Count && staysInRow)
        {
            swatches[next].Focus(NavigationMethod.Directional);
        }
    }

    /// <summary>Klick oder Enter auf einer Farbe wählt sie und schließt die Aufklappfläche.</summary>
    private void OnSwatchClick(object? sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.DataContext is PersonColorOption option)
        {
            _model?.SelectColorCommand.Execute(option);
            HideColorFlyout(_colorKeyInPanel);
        }
    }

    /// <summary>Hinweiszeile und Vorschau folgen dem Fokus: auf einer Farbe gilt diese, im Feld „Eigene Farbe“ wieder die gewählte.</summary>
    private void OnColorPanelGotFocus(object? sender, FocusChangedEventArgs e) =>
        _model?.PreviewedColor = (e.Source as Button)?.DataContext as PersonColorOption;

    /// <summary>Hinweiszeile und Vorschau folgen dem Zeiger.</summary>
    private void OnSwatchEntered(object? sender, PointerEventArgs e) =>
        _model?.PreviewedColor = (sender as Button)?.DataContext as PersonColorOption;

    private void OnSwatchLeft(object? sender, PointerEventArgs e)
    {
        // Verlässt der Zeiger eine Farbe, gilt wieder die Farbe mit dem Fokus, sonst die gewählte.
        _model?.PreviewedColor = Swatches.FirstOrDefault(b => b.IsFocused)?.DataContext as PersonColorOption;
    }

    /// <summary>
    /// Enter im Feld „Eigene Farbe“ übernimmt den Farbcode; die Aufklappfläche bleibt offen und zeigt Warnung und Vorschau.
    /// Der übernommene Stand gilt als bestätigt: sonst holt das nächste Esc den Text zurück, statt die Aufklappfläche zu schließen.
    /// </summary>
    private void OnCustomColorKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None)
        {
            _model?.ApplyCustomColorCommand.Execute(null);
            if (_model?.CustomColorError is null)
            {
                FieldBehaviors.Confirm(CustomColorField);
            }

            e.Handled = true;
        }
    }
}
