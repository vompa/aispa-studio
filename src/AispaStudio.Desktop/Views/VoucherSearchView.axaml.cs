using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace AispaStudio.Desktop.Views;

public partial class VoucherSearchView : UserControl
{
    public VoucherSearchView()
    {
        InitializeComponent();
        // Per Tunnel: Suchfeld und Liste behandeln Pfeiltasten und Enter selbst und ließen sie sonst nicht durch.
        VoucherSearchBox.AddHandler(KeyDownEvent, OnSearchKeyDown, RoutingStrategies.Tunnel);
        VoucherHitList.AddHandler(KeyDownEvent, OnListKeyDown, RoutingStrategies.Tunnel);
    }

    /// <summary>Pfeil nach unten im Suchfeld wählt den ersten Treffer und gibt ihm den Fokus.</summary>
    private void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down && VoucherHitList.ItemCount > 0)
        {
            VoucherHitList.SelectedIndex = 0;
            VoucherHitList.ContainerFromIndex(0)?.Focus(NavigationMethod.Directional);
            e.Handled = true;
        }
    }

    /// <summary>Enter übernimmt den gewählten Treffer; die Pfeiltasten wählen nur.</summary>
    private void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Pick();
            e.Handled = true;
        }
    }

    /// <summary>Ein Klick auf eine Zeile übernimmt sie; ein Klick daneben (Bildlaufleiste, freie Fläche) nichts.</summary>
    private void OnHitTapped(object? sender, TappedEventArgs e)
    {
        if ((e.Source as Control)?.DataContext is VoucherSearchRow row && DataContext is VoucherSearchViewModel search)
        {
            search.Selected = row;
            Pick();
        }
    }

    private void Pick()
    {
        if (DataContext is VoucherSearchViewModel search && search.PickCommand.CanExecute(null))
        {
            search.PickCommand.Execute(null);
        }
    }
}
