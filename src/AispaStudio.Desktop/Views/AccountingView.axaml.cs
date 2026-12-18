using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Views;

public partial class AccountingView : FocusRequestView
{
    public AccountingView()
    {
        InitializeComponent();
        WindowBinding.Follow(this, window =>
        {
            if (DataContext is ISavesFiles model)
            {
                StorageFileSaver.BindWindow(model, window);
            }
        });
    }
}
