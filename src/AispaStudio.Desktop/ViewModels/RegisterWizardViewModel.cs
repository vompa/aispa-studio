using System.Text.RegularExpressions;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

public sealed partial class RegisterWizardViewModel(IWorkstationApi api, CurrentAccess access, Guid? preferredLocation,
    ToastState? toast = null, TimeProvider? time = null, ITranslator? translator = null) : LocalizedViewModel(translator, nameof(CodeError), nameof(StepText), nameof(StepTitle), nameof(FinishText))
{
    private const int PlaceStep = 1;
    private const int ProviderStep = 2;
    private const int DetailsStep = 3;
    private const int CreateStep = 4;
    private const int FinishStep = 5;

    public event Action? CloseRequested;
    public event Func<CashRegisterDto, Task>? RegisterCreated;
    public event Action<CashRegisterDto>? RegisterUpdated;

    private IReadOnlyList<CountryOption>? _countries;

    public IReadOnlyList<CountryOption> Countries => CachedChoices(ref _countries, CountryOption.For);

    /// <summary>
    /// Beim Sprachwechsel entsteht die Länderliste neu; die Wahl folgt dem Ländercode. Sie wird am Setter vorbei gesetzt: Das Land ändert sich nicht,
    /// Anbieter und getippte Zugangsdaten bleiben.
    /// </summary>
    protected override void RenewChoiceLists()
    {
        var code = _country.Code;
        _countries = null;
        OnPropertyChanged(nameof(Countries));
        _country = Countries.First(option => option.Code == code);
        OnPropertyChanged(nameof(Country));
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowNoLocations))]
    public partial IReadOnlyList<LocationDto> Locations { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowNoLocations))]
    public partial bool LocationsLoaded { get; private set; }

    public bool ShowNoLocations => LocationsLoaded && Locations.Count == 0;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(NextCommand), nameof(CreateCommand))]
    public partial LocationDto? Location { get; set; }

    private CountryOption _country = CountryOption.For(translator)[0];

    public CountryOption Country
    {
        get => _country;
        set
        {
            if (SetChoice(ref _country, value))
            {
                Provider = null;
                Providers = [];
                Error = null;
                NextCommand.NotifyCanExecuteChanged();
                CreateCommand.NotifyCanExecuteChanged();
            }
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowNoProviders))]
    public partial IReadOnlyList<FiscalProviderDto> Providers { get; private set; } = [];

    public bool ShowNoProviders => Providers.Count == 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPracticeChoice), nameof(IsPractice))]
    [NotifyCanExecuteChangedFor(nameof(NextCommand), nameof(CreateCommand))]
    public partial FiscalProviderDto? Provider { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCredentialFields))]
    public partial IReadOnlyList<FiscalCredentialEntry> CredentialFields { get; private set; } = [];

    public bool HasCredentialFields => CredentialFields.Count != 0;

    public bool ShowPracticeChoice => Provider is { IsTest: false };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPractice))]
    [NotifyCanExecuteChangedFor(nameof(NextCommand), nameof(CreateCommand))]
    public partial bool PracticeMode { get; set; }

    public bool IsPractice => Provider?.IsTest == true || PracticeMode;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(NextCommand), nameof(CreateCommand))]
    public partial bool PracticeConfirmed { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CodeError))]
    [NotifyCanExecuteChangedFor(nameof(NextCommand), nameof(CreateCommand))]
    public partial string Code { get; set; } = "";

    public string? CodeError => Code.Length != 0 && !RegisterCode().IsMatch(Code.Trim())
        ? T(TextKeys.Keys.Register.Wizard.CodeError)
        : null;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(NextCommand), nameof(CreateCommand))]
    public partial string ReceiptHeader { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StepText), nameof(StepTitle), nameof(ShowPlace), nameof(ShowProvider), nameof(ShowDetails), nameof(ShowCreate), nameof(ShowFinish), nameof(ShowNext), nameof(ShowBack))]
    [NotifyCanExecuteChangedFor(nameof(NextCommand), nameof(BackCommand), nameof(CreateCommand))]
    public partial int Step { get; private set; } = PlaceStep;

    public string StepText => T(TextKeys.Keys.Register.Wizard.StepText, new { step = Step, finishStep = FinishStep });

    public string StepTitle => Step switch
    {
        PlaceStep => T(TextKeys.Keys.Register.Wizard.StepTitle),
        ProviderStep => T(TextKeys.Keys.Register.Wizard.StepTitle2),
        DetailsStep => T(TextKeys.Keys.Register.Wizard.StepTitle3),
        CreateStep => T(TextKeys.Keys.Register.Wizard.StepTitle4),
        _ => T(TextKeys.Keys.Register.Wizard.StepTitle5),
    };

    public bool ShowPlace => Step == PlaceStep;
    public bool ShowProvider => Step == ProviderStep;
    public bool ShowDetails => Step == DetailsStep;
    public bool ShowCreate => Step == CreateStep;
    public bool ShowFinish => Step == FinishStep;
    public bool ShowNext => Step < CreateStep;
    public bool ShowBack => Step is > PlaceStep and < FinishStep;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoadCommand), nameof(NextCommand), nameof(BackCommand), nameof(CreateCommand), nameof(CloseCommand))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FinishText), nameof(ShowPracticeFinish))]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    public partial CashRegisterDto? Created { get; private set; }

    [ObservableProperty]
    public partial RegisterFiscalViewModel? Fiscal { get; private set; }

    public bool ShowPracticeFinish => Created?.IsPractice == true;

    public string FinishText => (Created?.Country, ShowPracticeFinish) switch
    {
        (FiscalCountry.AT, true) => T(TextKeys.Keys.Register.Wizard.FinishText),
        (FiscalCountry.AT, false) => T(TextKeys.Keys.Register.Wizard.FinishText2),
        (FiscalCountry.DE, true) => T(TextKeys.Keys.Register.Wizard.FinishText3),
        (FiscalCountry.DE, false) => T(TextKeys.Keys.Register.Wizard.FinishText4),
        (_, true) => T(TextKeys.Keys.Register.Wizard.FinishText5),
        _ => T(TextKeys.Keys.Register.Wizard.FinishText6),
    };

    partial void OnProviderChanged(FiscalProviderDto? value)
    {
        ClearCredentials();
        CredentialFields = [.. (value?.Fields ?? []).Select(field => new FiscalCredentialEntry(field, NotifyCredentialChanged, Translator))];
        NotifyCredentialChanged();
        PracticeMode = false;
        PracticeConfirmed = false;
    }

    partial void OnPracticeModeChanged(bool value) => PracticeConfirmed = false;

    private bool CanLoad() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanLoad))]
    public async Task LoadAsync()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        Error = null;
        try
        {
            var result = await api.GetAsync<List<LocationDto>>("api/locations").ConfigureAwait(true);
            if (result.Value is null)
            {
                Error = result.Error ?? T(TextKeys.Keys.Register.Wizard.Error);
                return;
            }

            Locations = [.. result.Value.Where(location => access.AllLocations || access.LocationIds.Contains(location.Id))];
            Location = Locations.FirstOrDefault(location => location.Id == preferredLocation) ?? (Locations.Count > 0 ? Locations[0] : null);
            if (Location is { } selected)
            {
                var region = selected.Region?.Split('-', 2)[0];
                var country = region ?? (selected.Currency == "CHF" ? "CH" : null);
                Country = Countries.FirstOrDefault(option => option.Code == country) ?? Countries[0];
            }

            LocationsLoaded = true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanNext() => !IsBusy && (Step switch
    {
        PlaceStep => Location is not null,
        ProviderStep => ValidProvider,
        DetailsStep => ValidDetails,
        _ => false,
    });

    private bool ValidProvider => Provider is not null && (!IsPractice || PracticeConfirmed)
        && CredentialFields.All(entry => !string.IsNullOrWhiteSpace(entry.Value));

    private bool ValidDetails => RegisterCode().IsMatch(Code.Trim()) && !string.IsNullOrWhiteSpace(ReceiptHeader);

    [RelayCommand(CanExecute = nameof(CanNext))]
    private async Task NextAsync()
    {
        if (!CanNext())
        {
            return;
        }

        Error = null;
        if (ShowPlace)
        {
            IsBusy = true;
            try
            {
                var result = await api.GetAsync<List<FiscalProviderDto>>($"api/pos/fiscal/providers?country={Country.Code}").ConfigureAwait(true);
                if (result.Value is null)
                {
                    Error = result.Error ?? T(TextKeys.Keys.Register.Wizard.Error2);
                    return;
                }

                var selected = Provider;
                Providers = result.Value;
                Provider = Providers.FirstOrDefault(provider => provider.Id == selected?.Id)
                    ?? (Providers.Count == 1 ? Providers[0] : null);
            }
            finally
            {
                IsBusy = false;
            }
        }

        Step++;
    }

    private bool CanBack() => !IsBusy && ShowBack;

    [RelayCommand(CanExecute = nameof(CanBack))]
    private void Back()
    {
        if (CanBack())
        {
            Error = null;
            Step--;
        }
    }

    private bool CanCreate() => !IsBusy && ShowCreate && Created is null && Location is not null && ValidProvider && ValidDetails;

    [RelayCommand(CanExecute = nameof(CanCreate))]
    private async Task CreateAsync()
    {
        if (!CanCreate() || Location is not { } location || Provider is not { } provider)
        {
            return;
        }

        IsBusy = true;
        Error = null;
        try
        {
            var country = Enum.Parse<FiscalCountry>(Country.Code);
            var input = new CashRegisterInput(location.Id, Code.Trim(), country, ReceiptHeader.Trim(), null, null, null, provider.Id, IsPractice,
                FiscalCredentialEntry.Values(CredentialFields));
            var result = await api.PostAsync<CashRegisterDto>("api/pos/registers", input).ConfigureAwait(true);
            if (result.Value is not { } created)
            {
                Error = result.Error ?? T(TextKeys.Keys.Register.Wizard.Error3);
                return;
            }

            Created = created;
            ClearCredentials();
            var clock = time ?? TimeProvider.System;
            Fiscal = new RegisterFiscalViewModel(api, created, toast ?? new ToastState(clock), clock.LocalTimeZone, showProvider: false, Translator)
            {
                Dialogs = Dialogs,
            };
            Fiscal.RegisterChanged += refreshed => RegisterUpdated?.Invoke(refreshed);
            Step = FinishStep;
            if (RegisterCreated is { } afterCreate)
            {
                await afterCreate(created).ConfigureAwait(true);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanClose() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanClose))]
    internal void Close()
    {
        if (CanClose())
        {
            ClearCredentials();
            Fiscal?.Stop();
            CloseRequested?.Invoke();
        }
    }

    private void NotifyCredentialChanged()
    {
        NextCommand.NotifyCanExecuteChanged();
        CreateCommand.NotifyCanExecuteChanged();
    }

    private void ClearCredentials()
    {
        foreach (var field in CredentialFields)
        {
            field.Value = "";
        }
    }

    [GeneratedRegex("^[A-Za-z0-9-]{1,50}$")]
    private static partial Regex RegisterCode();
}
