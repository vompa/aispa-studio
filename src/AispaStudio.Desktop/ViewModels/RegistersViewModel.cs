using System.Collections.ObjectModel;
using System.Security.Cryptography;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

public sealed class RegisterRow(CashRegisterDto register, string location, ITranslator? translator = null) : ObservableObject
{
    private readonly ITranslator _text = translator ?? Translations.German;
    private CashRegisterDto _register = register;

    public CashRegisterDto Register => _register;

    public string Location { get; } = location;

    public string Code => Register.Code;

    public string? FiscalIdText => Register.FiscalId is { } id ? _text.Translate(TextKeys.Keys.Pos.Paper.FiscalId, new { id }) : null;

    public string Country => Register.Country switch
    {
        FiscalCountry.AT => _text.Translate(TextKeys.Keys.Registers.Row.CountryAt),
        FiscalCountry.DE => _text.Translate(TextKeys.Keys.Registers.Row.CountryDe),
        FiscalCountry.CH => _text.Translate(TextKeys.Keys.Registers.Row.CountryCh),
        _ => Register.Country.ToString(),
    };

    public string Place => $"{Location} · {Country}";

    public string Status => (Register.IsActive, Register.OtherSite, Register.Readiness?.State) switch
    {
        (false, _, _) => _text.Translate(TextKeys.Keys.Registers.Row.Inactive),
        (_, true, _) => _text.Translate(TextKeys.Keys.Registers.Row.OtherSite),
        (_, _, FiscalReadinessState.Ready) => _text.Translate(TextKeys.Keys.Registers.Row.Ready),
        (_, _, FiscalReadinessState.Practice) => _text.Translate(TextKeys.Keys.Registers.Row.Practice),
        (_, _, FiscalReadinessState.NotReady) => _text.Translate(TextKeys.Keys.Registers.Row.NotReady),
        _ => _text.Translate(TextKeys.Keys.Registers.Row.Active),
    };

    public bool IsPractice => Register.IsPractice;

    public string Name
    {
        get
        {
            var name = $"{Code}, {Place}, {Status}";
            return IsPractice ? _text.Translate(TextKeys.Keys.Registers.Row.PracticeName, new { name }) : name;
        }
    }

    public IReadOnlyList<string> Reasons => Register.Readiness?.Reasons ?? [];

    internal void UpdateRegister(CashRegisterDto value)
    {
        _register = value;
        OnPropertyChanged(nameof(Register));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Reasons));
    }
}

public sealed partial class RegistersViewModel(IWorkstationApi api, ToastState toast, TimeProvider? time = null, ITranslator? translator = null) : LocalizedViewModel(translator, nameof(LoadStatusTitle), nameof(Title)), INativeArea
{
    private Guid? _requestedRegisterId;
    private Task? _loading;
    private int _registerVersion;

    public ObservableCollection<RegisterRow> Rows { get; } = [];

    public event Action? RegisterWizardRequested;

    public event Action<CashRegisterDto>? RegisterChanged;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    [NotifyCanExecuteChangedFor(nameof(DecommissionCommand))]
    public partial RegisterRow? SelectedRow { get; set; }

    [ObservableProperty]
    public partial RegisterFiscalViewModel? Fiscal { get; private set; }

    [ObservableProperty]
    public partial RegisterBankAccountViewModel? BankAccount { get; private set; }

    partial void OnSelectedRowChanged(RegisterRow? value)
    {
        Fiscal?.Stop();
        Fiscal = null;
        BankAccount = value?.Register is { IsActive: true, OtherSite: false } register
            ? new RegisterBankAccountViewModel(api, register.Id, toast, Translator)
            : null;
        _ = BankAccount?.LoadAsync();
        if (value is null || value.Register.OtherSite)
        {
            return;
        }

        var fiscal = new RegisterFiscalViewModel(api, value.Register, toast, (time ?? TimeProvider.System).LocalTimeZone, showProvider: true, Translator)
        {
            Dialogs = Dialogs,
        };
        fiscal.RegisterChanged += ApplyFiscalChange;
        Fiscal = fiscal;
        _ = fiscal.LoadProviderAsync();
    }

    internal void ApplyFiscalChange(CashRegisterDto register)
    {
        var row = Rows.FirstOrDefault(item => item.Register.Id == register.Id);
        if (row is { Register.IsActive: false } && register.IsActive)
        {
            return;
        }

        _registerVersion++;
        row?.UpdateRegister(register);
        Fiscal?.ApplySnapshot(register);
        RegisterChanged?.Invoke(register);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmpty), nameof(LoadStatusTitle))]
    public partial bool IsLoaded { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DecommissionCommand), nameof(LoadCommand))]
    public partial bool IsLoading { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmpty))]
    public partial string? LoadError { get; private set; }

    public string LoadStatusTitle => IsLoaded ? T(TextKeys.Keys.Registers.View.LoadStatusTitle) : T(TextKeys.Keys.Registers.View.LoadStatusTitle2);

    [ObservableProperty]
    public partial string? Error { get; private set; }

    public bool ShowEmpty => IsLoaded && Rows.Count == 0 && LoadError is null;

    public bool HasSelection => SelectedRow is not null;

    public string Title => T(TextKeys.Keys.Registers.View.AreaTitle);

    public bool HasUnsavedChanges => false;

    public Task<bool> SaveChangesAsync() => Task.FromResult(true);

    public void Discard() { }

    public void Open(Guid? id, string? section, string? field)
    {
        if (id is not { } registerId)
        {
            return;
        }

        if (IsLoaded)
        {
            SelectedRow = Rows.FirstOrDefault(row => row.Register.Id == registerId) ?? SelectedRow;
        }
        else
        {
            _requestedRegisterId = registerId;
        }
    }

    public Task EnsureLoadedAsync() => LoadAsync();

    internal async Task RefreshAfterCreationAsync(CashRegisterDto register, string? location)
    {
        _registerVersion++;
        await LoadAsync().ConfigureAwait(true);
        var row = Rows.FirstOrDefault(item => item.Register.Id == register.Id);
        if (row is null)
        {
            row = new RegisterRow(register, location ?? T(TextKeys.Keys.Registers.Row.UnknownLocation), Translator);
            Rows.Add(row);
        }

        SelectedRow = row;
        OnPropertyChanged(nameof(ShowEmpty));
    }

    [RelayCommand(CanExecute = nameof(CanLoad))]
    public Task LoadAsync() => _loading is { IsCompleted: false } active ? active : _loading = LoadLatestAsync();

    private async Task LoadLatestAsync()
    {
        IsLoading = true;
        try
        {
            ApiResult<List<LocationDto>>? locations = null;
            while (true)
            {
                var version = _registerVersion;
                var registersTask = api.GetAsync<List<CashRegisterDto>>("api/pos/registers");
                var reuseLocations = locations is { Ok: true, CachedAt: null, Value: not null };
                if (!reuseLocations)
                {
                    var locationsTask = api.GetAsync<List<LocationDto>>("api/locations");
                    await Task.WhenAll(registersTask, locationsTask).ConfigureAwait(true);
                    locations = await locationsTask.ConfigureAwait(true);
                }

                var registers = await registersTask.ConfigureAwait(true);
                if (version != _registerVersion)
                {
                    continue;
                }

                if (reuseLocations && locations?.Value is { } loadedLocations && registers.Value is { } loadedRegisters
                    && loadedRegisters.Any(register => !loadedLocations.Exists(location => location.Id == register.LocationId)))
                {
                    locations = await api.GetAsync<List<LocationDto>>("api/locations").ConfigureAwait(true);
                    if (version != _registerVersion)
                    {
                        continue;
                    }
                }

                if (registers.Value is null || locations?.Value is null)
                {
                    LoadError = registers.Error ?? locations?.Error ?? T(TextKeys.Keys.Registers.View.LoadError);
                    return;
                }

                var cached = registers.CachedAt is not null || locations.CachedAt is not null;
                LoadError = cached ? T(TextKeys.Keys.Registers.View.LoadError2) : null;
                if (cached && IsLoaded)
                {
                    return;
                }

                var selectedId = _requestedRegisterId ?? SelectedRow?.Register.Id;
                _requestedRegisterId = null;
                var names = locations.Value.ToDictionary(location => location.Id, location => location.Name);
                Rows.Clear();
                foreach (var register in registers.Value)
                {
                    Rows.Add(new RegisterRow(register, names.GetValueOrDefault(register.LocationId, T(TextKeys.Keys.Registers.Row.UnknownLocation)), Translator));
                }

                SelectedRow = Rows.FirstOrDefault(row => row.Register.Id == selectedId) ?? Rows.FirstOrDefault();
                IsLoaded = true;
                OnPropertyChanged(nameof(ShowEmpty));
                return;
            }
        }
        finally
        {
            IsLoading = false;
        }
    }

    private bool CanLoad() => !IsLoading;

    [RelayCommand]
    private void StartRegisterWizard() => RegisterWizardRequested?.Invoke();

    private bool CanDecommission() => !IsLoading && SelectedRow?.Register is { IsActive: true, OtherSite: false };

    [RelayCommand(CanExecute = nameof(CanDecommission))]
    private async Task DecommissionAsync()
    {
        if (!CanDecommission() || SelectedRow is not { } row)
        {
            return;
        }

        var register = row.Register;
        Error = null;
        if (HasUnresolvedSubstitute(register.Id))
        {
            return;
        }

        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Registers.View.Text),
            T(TextKeys.Keys.Registers.View.Text2, new { code = register.Code }), T(TextKeys.Keys.Registers.View.Text3),
            Notice: register.Country == FiscalCountry.AT && !register.IsPractice ? T(TextKeys.Keys.Registers.View.Text4) : null)).ConfigureAwait(true);
        if (!answer.IsConfirmed || HasUnresolvedSubstitute(register.Id))
        {
            return;
        }

        var result = await api.PostAsync<ReceiptDto>($"api/pos/registers/{register.Id}/decommission", null).ConfigureAwait(true);
        if (result.Value is null)
        {
            Error = result.Error ?? T(TextKeys.Keys.Registers.View.Error);
            return;
        }

        var updated = register with { IsActive = false, Readiness = null };
        _registerVersion++;
        Rows.FirstOrDefault(item => item.Register.Id == register.Id)?.UpdateRegister(updated);
        Fiscal?.ApplySnapshot(updated);
        if (SelectedRow?.Register.Id == register.Id)
        {
            BankAccount = null;
        }

        DecommissionCommand.NotifyCanExecuteChanged();
        RegisterChanged?.Invoke(updated);

        try
        {
            api.Offline?.MarkRegisterDecommissioned(register.Id);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or CryptographicException)
        {
            Error = T(TextKeys.Keys.Registers.View.Error2);
            return;
        }

        toast.Show(T(TextKeys.Keys.Registers.View.Show));
    }

    private bool HasUnresolvedSubstitute(Guid registerId)
    {
        if (api.Offline?.HasUnresolvedSubstitute(registerId) != true)
        {
            return false;
        }

        Error = T(TextKeys.Keys.Registers.View.Error3);
        return true;
    }
}
