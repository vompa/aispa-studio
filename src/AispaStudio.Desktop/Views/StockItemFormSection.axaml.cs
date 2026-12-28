using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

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

    /// <summary>Beim ersten Feld beginnt die Leiste ganz oben: Der Fokus holt sonst nur das Feld ins Bild, und seine Beschriftung bliebe verdeckt (T-524).</summary>
    protected override void Reveal(Control control)
    {
        base.Reveal(control);
        if (control == ItemNameField && control.FindAncestorOfType<ScrollViewer>() is { } scroll)
        {
            scroll.Offset = default;
        }
    }

    /// <summary>Die Preisfelder der weiteren Währungen entstehen aus einer Vorlage und haben keinen eigenen Namen.</summary>
    protected override Control? Find(string field) => field.StartsWith(StockItemFormViewModel.OtherPriceField, StringComparison.Ordinal)
        ? this.FindControl<ItemsControl>("ItemOtherPrices")?.GetVisualDescendants().OfType<TextBox>()
            .FirstOrDefault(t => t.DataContext is CurrencyPriceField price && field.EndsWith(price.Currency, StringComparison.Ordinal))
        : base.Find(field);

    /// <summary>Der Inhalt der Seitenleiste entsteht erst beim ersten Öffnen: ein schon verlangtes Feld gilt dann noch.</summary>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        FocusRequested();
    }
}
