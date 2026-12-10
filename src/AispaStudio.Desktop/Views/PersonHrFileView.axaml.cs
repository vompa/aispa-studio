using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;

namespace AispaStudio.Desktop.Views;

/// <summary>Reiter „Personalakte“ der Personenkarte (R05 Slice 110); das Verhalten steht im Modell, das Formular in <see cref="PersonHrFilePanel"/>, den Speicherdialog gibt das Fenster.</summary>
public partial class PersonHrFileView : UserControl
{
    public PersonHrFileView()
    {
        InitializeComponent();
        WindowBinding.Follow(this, window =>
        {
            if (DataContext is PersonHrFileViewModel model)
            {
                StorageFileSaver.BindWindow(model, window);
            }
        });
    }
}
