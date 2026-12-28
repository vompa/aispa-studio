using System.Collections.ObjectModel;
using System.ComponentModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Ein Aussteller in der Liste; ohne Kennung ist es der Eintrag „Neuer Aussteller“, den die Liste nicht zeigt.</summary>
public sealed record VoucherIssuerRow(Guid? Id, string Name, string Sub)
{
    public bool IsNew => Id is null;

    public string Summary => Sub.Length == 0 ? Name : $"{Name}, {Sub}";

    public override string ToString() => Summary;
}

/// <summary>
/// Aussteller fremder Gutscheine (T-453, ADR 0133), Reiter der Kassa-Einstellungen nach dem Vorbild der Lieferanten: links die Liste, rechts das Formular. Stillgelegt wird über „Aktiv“,
/// Löschen gibt es nicht. An der Kassa ändert die Maske nichts; was gilt, prüft die API.
/// </summary>
public sealed partial class VoucherIssuersViewModel : LocalizedViewModel, IFocusTarget, IEditableArea
{
    public const string NameField = "IssuerNameField";

    private const string Path = "api/voucher-issuers";

    private readonly PosSettingsViewModel _owner;
    private readonly IWorkstationApi _api;
    private readonly SynchronizationContext? _ui = SynchronizationContext.Current;
    private IReadOnlyList<ThirdPartyVoucherIssuerDto> _issuers = [];
    private ThirdPartyVoucherIssuerDto? _current;
    private string? _savedSignature;
    private int _forms;
    private int _saves;
    private bool _applying;
    private bool _switching;
    private bool _reverting;

    internal VoucherIssuersViewModel(PosSettingsViewModel owner, IWorkstationApi api, ITranslator? translator) : base(translator, nameof(Title), nameof(HeadingText))
    {
        _owner = owner;
        _api = api;
    }

    public string Title => T(TextKeys.Keys.Pos.VoucherIssuers.Title);

    public ObservableCollection<VoucherIssuerRow> Rows { get; } = [];

    [ObservableProperty]
    public partial bool IsLoaded { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoadError))]
    public partial string? LoadError { get; private set; }

    public bool HasLoadError => LoadError is not null;

    [ObservableProperty]
    public partial VoucherIssuerRow? SelectedRow { get; set; }

    [ObservableProperty]
    public partial string IssuerName { get; set; } = "";

    [ObservableProperty]
    public partial string ReceptionNote { get; set; } = "";

    [ObservableProperty]
    public partial bool NumberRequired { get; set; }

    [ObservableProperty]
    public partial bool BalanceStaysWithIssuer { get; set; }

    [ObservableProperty]
    public partial bool IsServiceVoucher { get; set; }

    [ObservableProperty]
    public partial bool IsActive { get; set; } = true;

    [ObservableProperty]
    public partial string? NameError { get; private set; }

    [ObservableProperty]
    public partial string? FocusTarget { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool IsSaving { get; private set; }

    public string HeadingText => _current?.Name ?? T(TextKeys.Keys.Pos.VoucherIssuers.NewIssuer);

    /// <summary>„Sonstiger Aussteller“ behält seinen Namen.</summary>
    public bool CanRename => _current is not { IsOther: true };

    public bool IsNewIssuer => _current is null;

    public bool HasUnsavedChanges => _savedSignature is not null && Signature() != _savedSignature;

    private bool CanSave => !IsSaving;

    /// <summary>Lädt die Liste, beim Öffnen des Reiters und über „Erneut laden“. Eine angefangene Eingabe und die Auswahl bleiben stehen.</summary>
    [RelayCommand]
    public async Task LoadAsync()
    {
        LoadError = null;
        var saves = _saves;
        var result = await _api.GetAsync<List<ThirdPartyVoucherIssuerDto>>(Path).ConfigureAwait(true);
        if (result.Value is not { } issuers)
        {
            LoadError = result.Error ?? T(TextKeys.Keys.Pos.VoucherIssuers.LoadError);
            return;
        }

        // Inzwischen gespeichert: Die Antwort ist älter als die Liste.
        if (saves != _saves)
        {
            return;
        }

        var select = IsLoaded ? _current?.Id : issuers.FirstOrDefault()?.Id;
        var keepInput = HasUnsavedChanges;
        Rebuild(issuers, select);
        if (!keepInput)
        {
            Apply(issuers.FirstOrDefault(i => i.Id == select));
        }

        IsLoaded = true;
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync() => await SaveChangesAsync().ConfigureAwait(true);

    public async Task<bool> SaveChangesAsync()
    {
        if (IsSaving)
        {
            return false;
        }

        var name = IssuerName.Trim();
        if (name.Length == 0)
        {
            NameError = T(TextKeys.Keys.Pos.VoucherIssuers.NameMissing);
            FocusTarget = NameField;
            return false;
        }

        Error = null;
        IsSaving = true;
        var (form, sent) = (_forms, Signature());
        var body = new ThirdPartyVoucherIssuerInput(name, ReceptionNote.Trim(), NumberRequired, BalanceStaysWithIssuer, IsServiceVoucher, IsActive);
        var result = _current is { } known
            ? await _api.PutAsync<ThirdPartyVoucherIssuerDto>($"{Path}/{known.Id}", body).ConfigureAwait(true)
            : await _api.PostAsync<ThirdPartyVoucherIssuerDto>(Path, body).ConfigureAwait(true);
        IsSaving = false;
        if (result.Value is not { } saved)
        {
            Error = result.Error ?? T(TextKeys.Keys.Pos.VoucherIssuers.SaveError);
            return false;
        }

        _saves++;
        // Die Antwort kommt örtlich in die Liste, in der Reihenfolge des Servers: kein Nachladen, das über neue Eingaben schreibt.
        IReadOnlyList<ThirdPartyVoucherIssuerDto> issuers = [.. _issuers.Where(i => i.Id != saved.Id).Append(saved)
            .OrderBy(i => i.IsOther).ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(i => i.Id)];
        if (form != _forms)
        {
            // Inzwischen steht ein anderer Eintrag im Formular.
            Rebuild(issuers, _current?.Id);
        }
        else if (Signature() != sent)
        {
            // Weitergetippt: die Eingabe bleibt und gilt gegenüber dem gespeicherten Stand als ungespeichert.
            _current = saved;
            _savedSignature = Signature(saved);
            Rebuild(issuers, saved.Id);
            NotifyFormChanged();
        }
        else
        {
            Rebuild(issuers, saved.Id);
            Apply(saved);
        }

        _owner.Toast.ShowSaved(T(TextKeys.Keys.Common.State.Saved));
        return true;
    }

    [RelayCommand]
    public void Discard()
    {
        Apply(_current);
        Error = null;
    }

    [RelayCommand]
    private async Task NewAsync()
    {
        if (await UnsavedChanges.ConfirmLeaveAsync(_owner.Dialogs, this, Translator).ConfigureAwait(true))
        {
            Select(null);
        }
    }

    [RelayCommand]
    private void CloseError() => Error = null;

    private void Rebuild(IReadOnlyList<ThirdPartyVoucherIssuerDto> issuers, Guid? select)
    {
        _issuers = issuers;
        _switching = true;
        Rows.Clear();
        foreach (var issuer in issuers)
        {
            Rows.Add(new VoucherIssuerRow(issuer.Id, issuer.Name, Describe(issuer)));
        }

        Rows.Add(new VoucherIssuerRow(null, T(TextKeys.Keys.Pos.VoucherIssuers.NewIssuer), ""));
        SelectedRow = Rows.FirstOrDefault(r => r.Id == select) ?? Rows[^1];
        _switching = false;
    }

    private string Describe(ThirdPartyVoucherIssuerDto issuer)
    {
        var parts = new List<string>();
        if (!issuer.IsActive)
        {
            parts.Add(T(TextKeys.Keys.Pos.VoucherIssuers.RowInactive));
        }

        if (issuer.IsServiceVoucher)
        {
            parts.Add(T(TextKeys.Keys.Pos.VoucherIssuers.RowService));
        }

        if (issuer.NumberRequired)
        {
            parts.Add(T(TextKeys.Keys.Pos.VoucherIssuers.RowNumber));
        }

        return string.Join(", ", parts);
    }

    partial void OnSelectedRowChanged(VoucherIssuerRow? oldValue, VoucherIssuerRow? newValue)
    {
        if (_reverting || _switching || newValue is null)
        {
            return;
        }

        if (HasUnsavedChanges)
        {
            // Erst fragen, dann wechseln: die Liste bleibt beim alten Eintrag, bis die Antwort da ist.
            Revert(() => SelectedRow = oldValue);
            _ = LeaveToRowAsync(newValue.Id);
            return;
        }

        Select(newValue.Id);
    }

    private async Task LeaveToRowAsync(Guid? id)
    {
        if (await UnsavedChanges.ConfirmLeaveAsync(_owner.Dialogs, this, Translator).ConfigureAwait(true))
        {
            Select(id);
        }
    }

    private void Revert(Action restore)
    {
        void Restore()
        {
            _reverting = true;
            try
            {
                restore();
            }
            finally
            {
                _reverting = false;
            }
        }

        if (_ui is null)
        {
            Restore();
        }
        else
        {
            _ui.Post(_ => Restore(), null);
        }
    }

    private void Select(Guid? id)
    {
        _switching = true;
        SelectedRow = Rows.FirstOrDefault(r => r.Id == id) ?? Rows.LastOrDefault();
        _switching = false;
        Apply(_issuers.FirstOrDefault(i => i.Id == id));
    }

    private void Apply(ThirdPartyVoucherIssuerDto? issuer)
    {
        _forms++;
        _applying = true;
        _current = issuer;
        IssuerName = issuer?.Name ?? "";
        ReceptionNote = issuer?.ReceptionNote ?? "";
        NumberRequired = issuer?.NumberRequired ?? false;
        BalanceStaysWithIssuer = issuer?.BalanceStaysWithIssuer ?? false;
        IsServiceVoucher = issuer?.IsServiceVoucher ?? false;
        IsActive = issuer?.IsActive ?? true;
        NameError = null;
        _applying = false;
        _savedSignature = Signature();
        NotifyFormChanged();
    }

    private void NotifyFormChanged()
    {
        OnPropertyChanged(nameof(HeadingText));
        OnPropertyChanged(nameof(CanRename));
        OnPropertyChanged(nameof(IsNewIssuer));
        OnPropertyChanged(nameof(HasUnsavedChanges));
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (_applying || e.PropertyName is not (nameof(IssuerName) or nameof(ReceptionNote) or nameof(NumberRequired) or nameof(BalanceStaysWithIssuer)
            or nameof(IsServiceVoucher) or nameof(IsActive)))
        {
            return;
        }

        if (e.PropertyName == nameof(IssuerName))
        {
            NameError = null;
        }

        OnPropertyChanged(nameof(HasUnsavedChanges));
    }

    private string Signature() => string.Join('\u001f', IssuerName, ReceptionNote, NumberRequired, BalanceStaysWithIssuer, IsServiceVoucher, IsActive);

    private static string Signature(ThirdPartyVoucherIssuerDto issuer) =>
        string.Join('\u001f', issuer.Name, issuer.ReceptionNote ?? "", issuer.NumberRequired, issuer.BalanceStaysWithIssuer, issuer.IsServiceVoucher, issuer.IsActive);
}
