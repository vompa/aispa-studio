using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Views;

/// <summary>
/// Bestand im Lager (R05 Slice 101). Wie im Verlauf (T-212): Ein Klick wählt nur, Doppelklick oder Enter öffnet die Detailleiste der Zeile, Esc schließt sie auch aus der Liste.
/// </summary>
public partial class StockOverviewSection : UserControl
{
    /// <summary>Breite der Spalte „Reicht für“ samt Abstand; so viel braucht die Liste über <c>StockListMinWidth</c> hinaus, damit neben ihr die Namen Platz haben.</summary>
    private const double ReachColumnWidth = 156;

    /// <summary>So viele Schriftgrößen breit sind „100 von 100 Materialien“ und „Zurücksetzen“ nebeneinander; so viel braucht die Zählzeile in der Titelzeile.</summary>
    private const double CountWidthInLetters = 19;

    public StockOverviewSection()
    {
        InitializeComponent();
        SizeChanged += (_, _) => MeasureNarrow();
        TitleRow.SizeChanged += (_, _) => Classes.Set("countfits", TitleRow.ColumnDefinitions[2].ActualWidth >= CountWidthInLetters * FontSize);
        DataContextChanged += (_, _) =>
        {
            MeasureNarrow();
            FollowReset();
        };
        StockList.DoubleTapped += OnListDoubleTapped;
        // Im Tunnel, damit die Liste die Taste nicht vorher verbraucht.
        StockList.AddHandler(KeyDownEvent, OnListKey, RoutingStrategies.Tunnel);
    }

    private bool _listHadFocus;
    private StockOverviewViewModel? _followed;

    private void FollowReset()
    {
        _followed?.FiltersReset -= FocusSearch;
        _followed = Model;
        _followed?.FiltersReset += FocusSearch;
    }

    /// <summary>Nach „Zurücksetzen“ steht der Fokus im Suchfeld; es sitzt im Kopf des Lagers (StockView), außerhalb dieses Abschnitts.</summary>
    private void FocusSearch() =>
        Dispatcher.UIThread.Post(() => this.FindAncestorOfType<StockView>()?.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(t => t.Name == "ScanField")?.Focus(), DispatcherPriority.Background);

    internal void RememberFocus() => _listHadFocus = StockList.IsKeyboardFocusWithin;

    /// <summary>Eine Buchung von einem anderen Gerät hat die Zeile mit dem Fokus ersetzt: er gehört zurück in die Liste.</summary>
    internal void RestoreFocus()
    {
        if (_listHadFocus && !StockList.IsKeyboardFocusWithin)
        {
            Dispatcher.UIThread.Post(() =>
            {
                // Die Seite bleibt stehen, wo sie ist: Wer weitergerollt hat, liest gerade etwas anderes.
                var scrolls = StockList.GetVisualDescendants().Concat(StockList.GetVisualAncestors()).OfType<ScrollViewer>().Where(s => s.BringIntoViewOnFocusChange).ToList();
                scrolls.ForEach(s => s.BringIntoViewOnFocusChange = false);
                // Außerhalb des Bildes gibt es die Zeile nicht als Control; dann nimmt eine sichtbare den Fokus, die Auswahl bleibt.
                (SelectedContainer ?? StockList.GetRealizedContainers().FirstOrDefault())?.Focus(NavigationMethod.Tab);
                scrolls.ForEach(s => s.BringIntoViewOnFocusChange = true);
            }, DispatcherPriority.Background);
        }
    }

    /// <summary>Die Liste rollt nicht von selbst zur Auswahl, sonst spränge sie bei jeder Buchung von einem anderen Gerät; nach einem Sprung schon.</summary>
    internal void ShowSelectedRow() =>
        Dispatcher.UIThread.Post(() =>
        {
            if (StockList.SelectedItem is { } selected)
            {
                StockList.ScrollIntoView(selected);
            }
        }, DispatcherPriority.Background);

    private StockOverviewViewModel? Model => DataContext as StockOverviewViewModel;

    private void MeasureNarrow()
    {
        if (Model is { } model && Bounds.Width > 0 && this.TryFindResource("StockListMinWidth", out var minimum) && minimum is double width)
        {
            model.IsNarrow = Bounds.Width < width + ReachColumnWidth;
        }
    }

    /// <summary>Nach Esc oder dem Kreuz der Detailleiste steht der Fokus wieder auf der gewählten Zeile.</summary>
    internal void FocusSelectedRow() =>
        Dispatcher.UIThread.Post(() => (SelectedContainer ?? StockList).Focus(NavigationMethod.Tab), DispatcherPriority.Background);

    private Control? SelectedContainer => StockList.SelectedItem is { } selected ? StockList.ContainerFromItem(selected) : null;

    private void OnListDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is Visual source && source.GetSelfAndVisualAncestors().OfType<ListBoxItem>().Any())
        {
            Model?.OpenSelected();
        }
    }

    private void OnListKey(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None || Model is not { } model)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            e.Handled = model.OpenSelected();
        }
        else if (e.Key == Key.Escape && model.IsDetailOpen)
        {
            model.CloseDetailCommand.Execute(null);
            e.Handled = true;
        }
    }
}
