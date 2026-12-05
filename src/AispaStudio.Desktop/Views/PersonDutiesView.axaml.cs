using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;

namespace AispaStudio.Desktop.Views;

/// <summary>Reiter „Zuständigkeiten“ der Personenkarte (R05 Slice 117); das Verhalten steht im Modell, das Formular in <see cref="PersonDutiesPanel"/>, Dateiauswahl und Speicherdialog gibt das Fenster.</summary>
public partial class PersonDutiesView : UserControl
{
    public PersonDutiesView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is PersonDutiesViewModel model)
            {
                model.Picker ??= new StorageFilePicker(this);
                model.Files ??= new StorageFileSaver(this);
            }
        };
    }
}
