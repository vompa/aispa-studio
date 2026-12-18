using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;

namespace AispaStudio.Desktop.Views;

/// <summary>Reiter „Zuständigkeiten“ der Personenkarte (R05 Slice 117); das Verhalten steht im Modell, das Formular in <see cref="PersonDutiesPanel"/>, Dateiauswahl und Speicherdialog gibt das Fenster.</summary>
public partial class PersonDutiesView : UserControl
{
    public PersonDutiesView()
    {
        InitializeComponent();
        WindowBinding.Follow(this, window =>
        {
            if (DataContext is PersonDutiesViewModel model)
            {
                StorageFilePicker.BindWindow(model.Picker, model, window, picker => model.Picker = picker);
                StorageFileSaver.BindWindow(model, window);
            }
        });
    }
}
