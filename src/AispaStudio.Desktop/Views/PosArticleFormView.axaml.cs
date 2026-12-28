using Avalonia;

namespace AispaStudio.Desktop.Views;

/// <summary>Seitenleiste „Artikel anlegen“ in der Kassa (T-373).</summary>
public partial class PosArticleFormView : FocusRequestView
{
    public PosArticleFormView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => FocusRequested();
    }

    /// <summary>Der Inhalt der Seitenleiste entsteht erst beim ersten Öffnen: ein schon verlangtes Feld gilt dann noch.</summary>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        FocusRequested();
    }
}
