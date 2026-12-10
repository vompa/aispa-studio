using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;

namespace AispaStudio.Desktop.Views;

/// <summary>Ansicht „Lohn“ im Bereich Team (R05 Slice 100); das Verhalten steht im Modell, der Speicherdialog kommt vom Fenster.</summary>
public partial class PayrollView : UserControl
{
    public PayrollView()
    {
        InitializeComponent();
        WindowBinding.Follow(this, window =>
        {
            if (DataContext is ISavesFiles model)
            {
                StorageFileSaver.BindWindow(model, window);
            }
        });
    }
}
