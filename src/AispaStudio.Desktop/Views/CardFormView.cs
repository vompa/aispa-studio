using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.Threading;

namespace AispaStudio.Desktop.Views;

/// <summary>Grundlage der Formulare der Personenkarte in ihrer Seitenleiste (T-212): setzt den Fokus, den das Modell verlangt (<see cref="CardFormViewModel.FocusRequested"/>).</summary>
public class CardFormView : UserControl
{
    private CardFormViewModel? _model;

    public CardFormView() =>
        DataContextChanged += (_, _) =>
        {
            if (_model is not null)
            {
                _model.FocusRequested -= FocusField;
            }

            _model = DataContext as CardFormViewModel;
            if (_model is not null)
            {
                _model.FocusRequested += FocusField;
            }
        };

    /// <summary>Erst nach dem Einblenden der Leiste lässt sich ein Feld fokussieren.</summary>
    private void FocusField(string name) => Dispatcher.UIThread.Post(
        () =>
        {
            if (this.FindControl<Control>(name) is { } field)
            {
                field.BringIntoView();
                field.Focus();
            }
        },
        DispatcherPriority.Loaded);
}
