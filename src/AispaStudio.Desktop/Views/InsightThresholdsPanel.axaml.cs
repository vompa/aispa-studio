using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Views;

/// <summary>Seitenleiste „Grenzwerte“; nach einer abgelehnten Eingabe steht der Fokus im fehlerhaften Feld.</summary>
public partial class InsightThresholdsPanel : UserControl
{
    private InsightThresholdsViewModel? _model;

    public InsightThresholdsPanel()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_model is not null)
            {
                _model.InvalidRowFound -= Focus;
            }

            _model = DataContext as InsightThresholdsViewModel;
            if (_model is not null)
            {
                _model.InvalidRowFound += Focus;
            }
        };
    }

    private void Focus(ThresholdRow row)
    {
        if (this.GetVisualDescendants().OfType<NumberField>().FirstOrDefault(f => f.DataContext == row) is { } field)
        {
            field.BringIntoView();
            field.Focus();
        }
    }
}
