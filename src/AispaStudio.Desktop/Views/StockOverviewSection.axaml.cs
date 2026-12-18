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

    public StockOverviewSection()
    {
        InitializeComponent();
        SizeChanged += (_, _) => MeasureNarrow();
        DataContextChanged += (_, _) => MeasureNarrow();
        StockList.DoubleTapped += OnListDoubleTapped;
        // Im Tunnel, damit die Liste die Taste nicht vorher verbraucht.
        StockList.AddHandler(KeyDownEvent, OnListKey, RoutingStrategies.Tunnel);
    }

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
        Dispatcher.UIThread.Post(() =>
        {
            var row = StockList.SelectedItem is { } selected ? StockList.ContainerFromItem(selected) : null;
            (row ?? StockList).Focus(NavigationMethod.Tab);
        }, DispatcherPriority.Background);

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
