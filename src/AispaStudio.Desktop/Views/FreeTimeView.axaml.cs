using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace AispaStudio.Desktop.Views;

/// <summary>„Freie Zeit suchen“ im Kalender und im Posteingang; ein Tipp auf eine Zeit wählt sie.</summary>
public partial class FreeTimeView : UserControl
{
    public static readonly StyledProperty<bool> ActionInFootProperty = AvaloniaProperty.Register<FreeTimeView, bool>(nameof(ActionInFoot));

    public FreeTimeView()
    {
        InitializeComponent();
    }

    /// <summary>Der Knopf „Buchen“ steht dann im festen Fuß der umgebenden Seitenleiste (Kalender), nicht in dieser Ansicht.</summary>
    public bool ActionInFoot
    {
        get => GetValue(ActionInFootProperty);
        set => SetValue(ActionInFootProperty, value);
    }

    private void OnSlotTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Control { DataContext: FreeSlotRow row } && DataContext is FreeTimeViewModel freeTime)
        {
            freeTime.Choose(row);
        }
    }
}
