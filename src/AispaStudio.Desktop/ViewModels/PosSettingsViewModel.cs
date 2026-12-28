using System.ComponentModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Kassa-Einstellungen des Spas als native Maske der Verwaltung (R05 Slice 96): dieselben Felder und Hilfen wie <c>web/src/admin/PosTab.tsx</c>, Rabattgrenze und
/// Barzahlungsrabatt (<c>api/pos/settings</c>), dazu die Sperre nach dem Kassieren (T-477). An der Kassa-Logik, an RKSV und TSE ändert die Maske nichts (ADR 0010); was gilt, rechnet die API. Ohne Änderung
/// schickt „Speichern“ nichts. Der zweite Reiter pflegt die Aussteller fremder Gutscheine (<see cref="VoucherIssuersViewModel"/>, T-453).
/// </summary>
public sealed partial class PosSettingsViewModel(IWorkstationApi api, ToastState? toast = null, ITranslator? translator = null) : LocalizedViewModel(translator, nameof(Title)), INativeArea
{
    /// <summary>Feldkennung der Rabattgrenze, für den Fokus nach einem Fehler.</summary>
    public const string LimitField = "limit";

    private PosSettingsDto? _saved;
    private bool _applying;

    /// <summary>Der gespeicherte Stand; die Kassa übernimmt ihn nach <see cref="Saved"/>.</summary>
    public PosSettingsDto? Current => _saved;

    public string Title => T(TextKeys.Keys.Pos.Settings.AreaTitle);

    private VoucherIssuersViewModel? _issuers;

    public VoucherIssuersViewModel Issuers => _issuers ??= new VoucherIssuersViewModel(this, api, Translator);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSettingsTab))]
    public partial bool IsIssuersTab { get; private set; }

    public bool IsSettingsTab => !IsIssuersTab;

    [RelayCommand]
    private void ShowSettings() => IsIssuersTab = false;

    /// <summary>Die Aussteller lädt erst ihre Seite, bei jedem Öffnen neu, damit Änderungen anderer Arbeitsplätze ankommen; mit Ungespeichertem nicht.</summary>
    [RelayCommand]
    private async Task ShowIssuersAsync()
    {
        IsIssuersTab = true;
        if (!Issuers.HasUnsavedChanges)
        {
            await Issuers.LoadAsync().ConfigureAwait(true);
        }
    }

    /// <summary>Die Einstellungen wurden gespeichert; die Leiste „KI und Hilfe“ bietet dann an, eine Frage zu wiederholen.</summary>
    public event Action? Saved;

    [ObservableProperty]
    public partial bool IsLoaded { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoadError))]
    public partial string? LoadError { get; private set; }

    public bool HasLoadError => LoadError is not null;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool IsSaving { get; private set; }

    /// <summary>Rabatt ohne Freigabe bis (%).</summary>
    [ObservableProperty]
    public partial decimal? DiscountLimit { get; set; }

    /// <summary>Barzahlungsrabatt (%, 0 = aus); leer heißt aus.</summary>
    [ObservableProperty]
    public partial decimal? CashDiscount { get; set; }

    /// <summary>„Nach dem Kassieren sperren“: gilt am Empfangsgerät und nur für Konten mit PIN (T-477).</summary>
    [ObservableProperty]
    public partial bool LockAfterCheckout { get; set; }

    /// <summary>Fehler am Feld der Rabattgrenze (Pflichtfeld).</summary>
    [ObservableProperty]
    public partial string? LimitError { get; private set; }

    /// <summary>Fehler der API beim Speichern, über der Leiste.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    /// <summary>Der Toast der Shell für die Bestätigung nach dem Speichern.</summary>
    public ToastState Toast { get; } = toast ?? new ToastState(TimeProvider.System);

    /// <summary>Das Feld, das den Fokus bekommen soll; die Ansicht setzt ihn und leert die Angabe.</summary>
    [ObservableProperty]
    public partial string? FocusTarget { get; set; }

    /// <summary>Ungespeichertes in einem der beiden Reiter; danach fragt die Verwaltung beim Verlassen.</summary>
    public bool HasUnsavedChanges => HasSettingsChanges || _issuers is { HasUnsavedChanges: true };

    /// <summary>Nur die Einstellungen; so meint „Verwerfen“ im ersten Reiter nicht die Aussteller.</summary>
    public bool HasSettingsChanges => _saved is not null && (DiscountLimit != _saved.DiscountLimitPercent || (CashDiscount ?? 0) != _saved.CashDiscountPercent
        || LockAfterCheckout != _saved.LockAfterCheckout);

    /// <summary>Lädt die Einstellungen, beim ersten Öffnen und über „Erneut laden“.</summary>
    [RelayCommand]
    public async Task LoadAsync()
    {
        LoadError = null;
        var result = await api.GetAsync<PosSettingsDto>("api/pos/settings").ConfigureAwait(true);
        if (result.Value is not { } settings)
        {
            LoadError = result.Error ?? T(TextKeys.Keys.Pos.Settings.LoadError);
            return;
        }

        Apply(settings);
        IsLoaded = true;
    }

    public Task EnsureLoadedAsync() => IsLoaded ? Task.CompletedTask : LoadAsync();

    private bool CanSave => !IsSaving;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync() => await SaveSettingsAsync().ConfigureAwait(true);

    public async Task<bool> SaveChangesAsync()
    {
        if (_issuers is { HasUnsavedChanges: true })
        {
            if (!await _issuers.SaveChangesAsync().ConfigureAwait(true))
            {
                IsIssuersTab = true;
                return false;
            }

            if (!HasSettingsChanges)
            {
                return true;
            }
        }

        var saved = await SaveSettingsAsync().ConfigureAwait(true);
        IsIssuersTab &= saved;
        return saved;
    }

    private async Task<bool> SaveSettingsAsync()
    {
        if (IsSaving || _saved is null)
        {
            return false;
        }

        if (!HasSettingsChanges)
        {
            Toast.ShowSaved(T(TextKeys.Keys.Common.State.Saved));
            return true;
        }

        if (DiscountLimit is not { } limit)
        {
            LimitError = T(TextKeys.Keys.Pos.Settings.LimitError);
            FocusTarget = LimitField;
            return false;
        }

        Error = null;
        IsSaving = true;
        var result = await api.PutAsync<PosSettingsDto>("api/pos/settings", new PosSettingsInput(limit, CashDiscount ?? 0, LockAfterCheckout)).ConfigureAwait(true);
        IsSaving = false;
        if (result.Value is not { } settings)
        {
            Error = result.Error ?? T(TextKeys.Keys.Pos.Settings.Error);
            return false;
        }

        Apply(settings);
        Toast.ShowSaved(T(TextKeys.Keys.Common.State.Saved));
        Saved?.Invoke();
        return true;
    }

    public void Discard()
    {
        DiscardSettings();
        _issuers?.Discard();
    }

    [RelayCommand]
    private void DiscardSettings()
    {
        if (_saved is not null)
        {
            Apply(_saved);
        }

        LimitError = null;
        Error = null;
    }

    [RelayCommand]
    private void CloseError() => Error = null;

    /// <summary>Die Kassa-Einstellungen haben einen Eintrag und keine Abschnitte; es zählt nur das Feld.</summary>
    public void Open(Guid? id, string? section, string? field)
    {
        // Ein Sprung meint die Einstellungen, auch ohne Feld (z. B. „Kassa einrichten“). Eine Eingabe bei den Ausstellern bleibt erhalten.
        IsIssuersTab = false;
        FocusTarget = field;
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (_applying || e.PropertyName is not (nameof(DiscountLimit) or nameof(CashDiscount) or nameof(LockAfterCheckout)))
        {
            return;
        }

        if (e.PropertyName == nameof(DiscountLimit))
        {
            LimitError = null;
        }

        OnPropertyChanged(nameof(HasSettingsChanges));
    }

    private void Apply(PosSettingsDto settings)
    {
        _applying = true;
        _saved = settings;
        DiscountLimit = settings.DiscountLimitPercent;
        CashDiscount = settings.CashDiscountPercent;
        LockAfterCheckout = settings.LockAfterCheckout;
        _applying = false;
        OnPropertyChanged(nameof(HasSettingsChanges));
    }
}
