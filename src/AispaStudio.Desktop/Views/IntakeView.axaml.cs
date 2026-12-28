using AispaStudio.Desktop.ViewModels;
using Avalonia.Interactivity;

namespace AispaStudio.Desktop.Views;

/// <summary>Postfach &amp; Nummern in der Verwaltung (R05 Slice 97).</summary>
public partial class IntakeView : FocusRequestView
{
    public IntakeView()
    {
        InitializeComponent();
        // Wer die Maske verlässt, wartet nicht weiter auf eine Prüfung oder Testmail.
        Unloaded += (_, _) => (DataContext as IntakeViewModel)?.StopWaiting();
    }

    private void OnAddressLostFocus(object? sender, RoutedEventArgs e) => (DataContext as IntakeViewModel)?.Editor.FillUserName();
}
