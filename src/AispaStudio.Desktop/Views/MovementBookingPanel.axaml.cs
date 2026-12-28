using AispaStudio.Desktop.ViewModels;
using Avalonia;

namespace AispaStudio.Desktop.Views;

/// <summary>Leiste „Bewegung buchen“ im Lager (R05 Slice 101).</summary>
public partial class MovementBookingPanel : FocusRequestView
{
    public MovementBookingPanel()
    {
        InitializeComponent();
        // Nach dem Einhängen kann das Modell noch folgen; die Grundlage hat dann schon zugehört.
        DataContextChanged += (_, _) => FocusRequested();
        ScanGuard.Attach(this, (field, before, typed) => field.Name == MovementBookingViewModel.AmountField && DataContext is MovementBookingViewModel model && model.TakeScan(before, typed));
    }

    /// <summary>Der Inhalt der Seitenleiste entsteht erst beim ersten Öffnen: ein schon verlangtes Feld (z. B. die Menge nach einem Scan) gilt dann noch.</summary>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        FocusRequested();
    }
}
