using Avalonia;

namespace AispaStudio.Desktop.Views;

/// <summary>Leiste „Material anlegen“ bzw. „Material ändern“ im Lager (R05 Slice 101, T-212).</summary>
public partial class StockItemFormSection : FocusRequestView
{
    public StockItemFormSection()
    {
        InitializeComponent();
        // Nach dem Einhängen kann das Modell noch folgen; die Grundlage hat dann schon zugehört.
        DataContextChanged += (_, _) => FocusRequested();
    }

    /// <summary>Der Inhalt der Seitenleiste entsteht erst beim ersten Öffnen: ein schon verlangtes Feld gilt dann noch.</summary>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        FocusRequested();
    }
}
