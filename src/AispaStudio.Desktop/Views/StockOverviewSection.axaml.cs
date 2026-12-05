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
    public StockOverviewSection()
    {
        InitializeComponent();
        StockList.DoubleTapped += OnListDoubleTapped;
        // Im Tunnel, damit die Liste die Taste nicht vorher verbraucht.
        StockList.AddHandler(KeyDownEvent, OnListKey, RoutingStrategies.Tunnel);
    }

    private StockOverviewViewModel? Model => DataContext as StockOverviewViewModel;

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
