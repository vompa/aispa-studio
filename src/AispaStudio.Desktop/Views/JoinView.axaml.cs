using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace AispaStudio.Desktop.Views;

public partial class JoinView : UserControl
{
    public JoinView()
    {
        InitializeComponent();
    }

    /// <summary>Beim Aufklappen verschwindet der Knopf; der Fokus geht auf das erste Feld.</summary>
    private void FocusFirstField(object? sender, RoutedEventArgs e) => Dispatcher.UIThread.Post(() => ConnectionBox.Focus(), DispatcherPriority.Background);

    /// <summary>Nach dem Zuklappen steht der Fokus wieder auf dem Knopf, der die Karte geöffnet hat, statt im Nichts.</summary>
    private void ReturnFocus(object? sender, RoutedEventArgs e) => Dispatcher.UIThread.Post(() => OpenButton.Focus(), DispatcherPriority.Background);

    /// <summary>Enter in einem Feld des Bereichs verbindet; „Weiter“ ist bei offenem Bereich kein Standardknopf.</summary>
    private void SubmitOnEnter(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && e.Source is TextBox && DataContext is JoinViewModel join && join.JoinCommand.CanExecute(null))
        {
            join.JoinCommand.Execute(null);
            e.Handled = true;
        }
    }
}
