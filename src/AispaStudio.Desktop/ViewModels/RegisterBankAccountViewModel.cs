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

    /// <summary>Kontoinhaber und IBAN für den Ruhezustand der Karte, ohne Angaben der Hinweis darauf; <c>null</c>, solange nichts geladen ist.</summary>
    [ObservableProperty]
    public partial string? Summary { get; private set; }

    /// <summary>Lädt die Angaben für die Zeile im Ruhezustand. Scheitert das Laden, bleibt die Zeile leer; „Bearbeiten“ meldet den Fehler.</summary>
    public async Task LoadAsync()
    {
        var result = await api.GetAsync<RegisterBankAccountDto>(Path).ConfigureAwait(true);
        if (result.Value is { } account)
        {
            Summary = Describe(account);
        }
    }

    private string Describe(RegisterBankAccountDto account)
    {
        var iban = (account.Iban ?? "").Replace(" ", "", StringComparison.Ordinal);
        if (iban.Length == 0)
        {
            return T(TextKeys.Keys.Registers.Bank.None);
        }

        var grouped = string.Join(' ', iban.Chunk(4).Select(group => new string(group)));
        return string.IsNullOrWhiteSpace(account.PayeeName) ? grouped : $"{account.PayeeName.Trim()} · {grouped}";
    }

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
        Summary = Describe(account);
        IsEditing = true;
    });

    [RelayCommand(CanExecute = nameof(CanRun))]
    private Task SaveAsync() => RunAsync(async () =>
    {
        var result = await api.PutAsync<RegisterBankAccountDto>(Path, new RegisterBankAccountDto(PayeeName, Iban, Bic)).ConfigureAwait(true);
        if (result.Value is not { } saved)
        {
            Error = result.Error ?? T(TextKeys.Keys.Registers.Bank.SaveError);
            return;
        }

        Summary = Describe(saved);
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
