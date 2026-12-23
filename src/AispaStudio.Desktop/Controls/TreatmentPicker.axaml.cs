using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Controls;

/// <summary>Behandlung wählen mit Kategorien und Tippfilter; alles kommt aus <see cref="TreatmentPickerViewModel"/>.</summary>
public partial class TreatmentPicker : UserControl
{
    public TreatmentPicker()
    {
        InitializeComponent();
    }

    /// <summary>Nach einer Wahl mit Maus oder Tastatur, damit die umgebende Maske den Fokus weiterführen kann.</summary>
    public event EventHandler? Chosen;

    /// <summary>Fokus ins Filterfeld; ist die Liste zugeklappt, auf die Kopfzeile.</summary>
    public void FocusEntry()
    {
        if (TreatmentList.IsVisible)
        {
            TreatmentFilter.Focus(NavigationMethod.Tab);
        }
        else
        {
            TreatmentHeader.Focus(NavigationMethod.Tab);
        }
    }

    /// <summary>Ob der Fokus in Filter oder Liste liegt: dort gehören Enter und Pfeiltasten der Auswahl.</summary>
    public bool ListContains(Control control) => TreatmentList.IsVisualAncestorOf(control);

    private void OnItemClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: TreatmentCard card } && DataContext is TreatmentPickerViewModel picker)
        {
            picker.Choose(card);
            AfterChoice(picker);
        }
    }

    // Klappt der Nutzer die Liste selbst auf, gehört das Tippen danach dem Filter (Handtest T-341); öffnet das Programm sie, bleibt der Fokus, wo er ist.
    private void OnHeaderClick(object? sender, RoutedEventArgs e)
    {
        if (TreatmentHeader.IsChecked == true)
        {
            Dispatcher.UIThread.Post(() => TreatmentFilter.Focus(NavigationMethod.Tab));
        }
    }

    private void OnFilterKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None && DataContext is TreatmentPickerViewModel picker && picker.ChooseFirstMatch())
        {
            e.Handled = true;
            AfterChoice(picker);
        }
    }

    private void AfterChoice(TreatmentPickerViewModel picker)
    {
        if (picker.Collapsible)
        {
            Dispatcher.UIThread.Post(() => TreatmentHeader.Focus(NavigationMethod.Tab));
        }

        Chosen?.Invoke(this, EventArgs.Empty);
    }
}
