using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Views;

public partial class BusinessInfoView : FocusRequestView
{
    public BusinessInfoView()
    {
        InitializeComponent();
        WindowBinding.Follow(this, window =>
        {
            if (DataContext is BusinessInfoViewModel model)
            {
                CalendarView.WindowContactActions.BindWindow(model.ContactActions, model, window, actions => model.ContactActions = actions);
            }
        });
    }
}
