using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia.Controls;

namespace AispaStudio.Desktop.Controls;

/// <summary>Feld „Logo“ mit Vorschau (T-336, ADR 0120); das Verhalten steht im <see cref="LogoFieldViewModel"/>, der Dateidialog kommt vom Fenster.</summary>
public partial class LogoField : UserControl
{
    public LogoField()
    {
        InitializeComponent();
        WindowBinding.Follow(this, window =>
        {
            if (DataContext is LogoFieldViewModel model)
            {
                StorageFilePicker.BindWindow(model.Files, model, window, picker => model.Files = picker);
            }
        });
    }
}
