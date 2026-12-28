using System.ComponentModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels.Pos;

/// <summary>
/// Steuersatz und Erlöskonto einer Behandlung an der Kassa (T-373), auf der Karte der Behandlung. Solange nichts geladen ist, zeigt die Karte keine Felder und
/// nichts gilt als geändert: ein Speichern kann gespeicherte Werte nie mit Vorgaben überschreiben.
/// </summary>
public sealed partial class TreatmentPosSettingsViewModel : LocalizedViewModel
{
    /// <summary>Vorgabe einer neuen Behandlung, wie sie auch der Server ohne Eintrag liefert.</summary>
    private const string DefaultAccountCode = "4000";

    private readonly IWorkstationApi _api;
    private readonly Action _changed;
    private IReadOnlyList<TaxCategoryChoice>? _taxChoices;
    private IReadOnlyList<FiscalCountry> _countries = [];
    private TaxCategoryChoice _tax;
    private RevenueAccountChoice? _account;
    private TreatmentPosSettings? _saved;
    private Guid? _treatmentId;

    public TreatmentPosSettingsViewModel(IWorkstationApi api, Action changed, ITranslator? translator = null)
        : base(translator)
    {
        _api = api;
        _changed = changed;
        _tax = TaxChoices[0];
    }

    public IReadOnlyList<TaxCategoryChoice> TaxChoices => CachedChoices(ref _taxChoices, texts => TaxCategoryChoice.CreateFor(texts, _countries, _saved?.TaxCategory));

    public TaxCategoryChoice SelectedTax
    {
        get => _tax;
        set => SetChoice(ref _tax, value);
    }

    public RevenueAccountChoice? SelectedAccount
    {
        get => _account;
        set => SetChoice(ref _account, value);
    }

    [ObservableProperty]
    public partial IReadOnlyList<RevenueAccountChoice> Accounts { get; private set; } = [];

    [ObservableProperty]
    public partial bool IsLoaded { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoadError))]
    public partial string? LoadError { get; private set; }

    public bool HasLoadError => LoadError is not null;

    public bool IsDirty => IsLoaded && Current() != _saved;

    /// <summary>Lädt die Erlöskonten und die Einstellung der Behandlung; ohne Id (neue Behandlung) gelten Normalsatz und Konto 4000.</summary>
    public async Task LoadAsync(Guid? treatmentId)
    {
        _treatmentId = treatmentId;
        LoadError = null;
        var accounts = await _api.GetAsync<List<RevenueAccountDto>>("api/pos/revenue-accounts").ConfigureAwait(true);
        if (accounts.Value is null)
        {
            LoadError = accounts.Error ?? T(TextKeys.Keys.Treatment.PosSettings.LoadError);
            return;
        }

        // Die Länder der Standorte stehen an deren Kassen.
        var registers = await _api.GetAsync<List<CashRegisterDto>>("api/pos/registers").ConfigureAwait(true);
        if (registers.Value is null)
        {
            LoadError = registers.Error ?? T(TextKeys.Keys.Treatment.PosSettings.LoadError);
            return;
        }

        _countries = registers.Value.Count > 0 ? [.. registers.Value.Select(r => r.Country).Distinct()] : Enum.GetValues<FiscalCountry>();

        TreatmentPosSettings? settings;
        if (treatmentId is { } id)
        {
            var result = await _api.GetAsync<TreatmentPosSettings>(Path(id)).ConfigureAwait(true);
            settings = result.Value;
        }
        else
        {
            settings = accounts.Value.FirstOrDefault(a => a.Code == DefaultAccountCode) is { } account ? new TreatmentPosSettings(TaxCategory.Normal, account.Id) : null;
        }

        if (settings is null)
        {
            LoadError = T(TextKeys.Keys.Treatment.PosSettings.LoadError);
            return;
        }

        Accounts = [.. accounts.Value.Select(a => new RevenueAccountChoice(a.Id, $"{a.Code} {a.Name}"))];
        Apply(settings);
        IsLoaded = true;
    }

    [RelayCommand]
    private Task ReloadAsync() => LoadAsync(_treatmentId);

    /// <summary>Speichert die Einstellung; liefert den Text des Fehlers oder <c>null</c>.</summary>
    public async Task<string?> SaveAsync(Guid treatmentId)
    {
        var result = await _api.PutAsync<TreatmentPosSettings>(Path(treatmentId), Current()!).ConfigureAwait(true);
        if (result.Value is not { } saved)
        {
            return result.Error ?? T(TextKeys.Keys.Treatment.PosSettings.SaveError);
        }

        _treatmentId = treatmentId;
        Apply(saved);
        return null;
    }

    public void Discard()
    {
        if (_saved is { } saved)
        {
            Apply(saved);
        }
    }

    protected override void RenewChoiceLists()
    {
        var tax = _tax.Value;
        _taxChoices = null;
        OnPropertyChanged(nameof(TaxChoices));
        _tax = TaxChoices.First(c => c.Value == tax);
        OnPropertyChanged(nameof(SelectedTax));
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(SelectedTax) or nameof(SelectedAccount))
        {
            _changed();
        }
    }

    private static string Path(Guid treatmentId) => $"api/pos/treatments/{treatmentId}/settings";

    private TreatmentPosSettings? Current() => _saved is { } saved ? new TreatmentPosSettings(_tax.Value, _account?.Id ?? saved.RevenueAccountId) : null;

    private void Apply(TreatmentPosSettings settings)
    {
        _saved = settings;
        _taxChoices = null;
        OnPropertyChanged(nameof(TaxChoices));
        _tax = TaxChoices.First(c => c.Value == settings.TaxCategory);
        _account = Accounts.FirstOrDefault(a => a.Id == settings.RevenueAccountId);
        OnPropertyChanged(nameof(SelectedTax));
        OnPropertyChanged(nameof(SelectedAccount));
    }
}
