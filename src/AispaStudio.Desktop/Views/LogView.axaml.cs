using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.Input;

namespace AispaStudio.Desktop.Views;

/// <summary>Maske „Protokolle“; das Verhalten steht im <see cref="LogViewModel"/>, der Speicherdialog für den Export kommt vom Fenster.</summary>
public partial class LogView : UserControl
{
    public LogView()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => BindFileSaver();
        DataContextChanged += (_, _) => BindFileSaver();
        KeyDown += OnKeyDown;
    }

    /// <summary>F5 liest neu, Esc schließt das Seitenpanel (steht im Tooltip von „Aktualisieren“ und des Kreuzes).</summary>
    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not LogViewModel model || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        if (e.Key == Key.F5)
        {
            model.RefreshCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && model.HasPanel)
        {
            model.ClosePanelCommand.Execute(null);
            this.FindControl<ListBox>("List")?.Focus();
            e.Handled = true;
        }
    }

    private void BindFileSaver()
    {
        if (DataContext is LogViewModel model && TopLevel.GetTopLevel(this) is { } window)
        {
            StorageFileSaver.BindWindow(model, window);
        }
    }
}
