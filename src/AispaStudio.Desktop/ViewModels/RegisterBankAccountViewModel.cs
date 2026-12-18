using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Bankverbindung einer Kassa für die Sofortüberweisung: erst „Bearbeiten“ lädt die Angaben (T-379).</summary>
public sealed partial class RegisterBankAccountViewModel(IWorkstationApi api, Guid registerId, ToastState toast, ITranslator? translator = null)
    : LocalizedViewModel(translator)
{
    private string Path => $"api/pos/registers/{registerId}/bank-account";

    [ObservableProperty]
    public partial bool IsEditing { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EditCommand), nameof(SaveCommand))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    public partial string PayeeName { get; set; } = "";

    [ObservableProperty]
    public partial string Iban { get; set; } = "";

    [ObservableProperty]
    public partial string Bic { get; set; } = "";

    private bool CanRun() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanRun))]
    private Task EditAsync() => RunAsync(async () =>
    {
        var result = await api.GetAsync<RegisterBankAccountDto>(Path).ConfigureAwait(true);
        if (result.Value is not { } account || result.CachedAt is not null)
        {
            Error = result.Error ?? T(TextKeys.Keys.Registers.Bank.LoadError);
            return;
        }

        (PayeeName, Iban, Bic) = (account.PayeeName ?? "", account.Iban ?? "", account.Bic ?? "");
        IsEditing = true;
    });

    [RelayCommand(CanExecute = nameof(CanRun))]
    private Task SaveAsync() => RunAsync(async () =>
    {
        var result = await api.PutAsync<RegisterBankAccountDto>(Path, new RegisterBankAccountDto(PayeeName, Iban, Bic)).ConfigureAwait(true);
        if (result.Value is null)
        {
            Error = result.Error ?? T(TextKeys.Keys.Registers.Bank.SaveError);
            return;
        }

        IsEditing = false;
        toast.Show(T(TextKeys.Keys.Registers.Bank.Saved));
    });

    [RelayCommand]
    private void Cancel()
    {
        IsEditing = false;
        Error = null;
    }

    private async Task RunAsync(Func<Task> work)
    {
        IsBusy = true;
        Error = null;
        try
        {
            await work().ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }
    }
}
