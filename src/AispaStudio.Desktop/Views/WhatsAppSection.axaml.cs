using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;

namespace AispaStudio.Desktop.Views;

/// <summary>WhatsApp-Verbindungen im Bereich „Postfach &amp; Nummern“ (T-448).</summary>
public partial class WhatsAppSection : UserControl
{
    public WhatsAppSection()
    {
        InitializeComponent();
        WindowBinding.Follow(this, window =>
        {
            if (DataContext is WhatsAppSectionViewModel model)
            {
                CalendarView.WindowContactActions.BindWindow(model.ContactActions, model, window, actions => model.ContactActions = actions);
            }
        });
    }
}
