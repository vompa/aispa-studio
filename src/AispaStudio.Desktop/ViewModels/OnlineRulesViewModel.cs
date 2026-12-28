using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Raster der angebotenen Startzeiten in der Auswahl (<c>STEPS</c> in <c>OnlineRulesSection.tsx</c>).</summary>
public sealed record SlotStepOption(int Minutes, string Text)
{
    public override string ToString() => Text;
}

/// <summary>
/// Abschnitt „Online-Buchung“ eines Standorts (Standorte &amp; Räume, R05 Slice 95) wie <c>OnlineRulesSection.tsx</c>: die Regeln der Online-Buchung je Standort mit eigenem
/// Speichern („Regeln speichern“) und „Vorgaben wiederherstellen“. Prüfen macht die API. Ohne Recht (ManageLocation) sind die Felder gesperrt.
/// </summary>
public sealed partial class OnlineRulesViewModel : LocalizedViewModel
{
    private static readonly int[] StepMinutes = [5, 10, 15, 20, 30, 60];

    private readonly IWorkstationApi _api;
    private readonly Guid _locationId;
    private readonly ToastState _toast;

    public OnlineRulesViewModel(IWorkstationApi api, Guid locationId, bool canEdit, ToastState toast, ITranslator? translator = null)
        : base(translator, nameof(SaveDisabledHint))
    {
        _api = api;
        _toast = toast;
        _locationId = locationId;
        Steps = [.. StepMinutes.Select(StepOption)];
        SlotStep = Steps[0];
        CanEdit = canEdit;
    }

    public IReadOnlyList<SlotStepOption> Steps { get; }

    public bool CanEdit { get; }

    /// <summary>Die Regeln wurden gespeichert oder auf die Vorgaben zurückgesetzt.</summary>
    public event Action? Saved;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SaveDisabledHint))]
    public partial bool IsLoaded { get; private set; }

    /// <summary>Warum „Regeln speichern“ gesperrt ist: vor dem Laden fehlen die Regeln, danach fehlt eine Änderung.</summary>
    public string SaveDisabledHint => IsLoaded
        ? T(TextKeys.Keys.Controls.SaveBar.SaveDisabled)
        : T(TextKeys.Keys.Online.Rules.Button.SaveDisabledNotLoaded);

    /// <summary>Fehler beim Laden oder Speichern der Regeln.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    /// <summary>Es gelten die Vorgaben für alle Standorte, nicht eigene Regeln.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanReset))]
    public partial bool IsDefault { get; private set; }

    public bool CanReset => CanEdit && !IsDefault;

    /// <summary>Der Server meldet, dass Mails des Spas nicht hinausgehen; unbekannt (Laden gescheitert) gilt als eingerichtet.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowMailWarning))]
    [NotifyPropertyChangedFor(nameof(ShowPrivacyWarning))]
    public partial bool MailMissing { get; private set; }

    /// <summary>Warnung über den Regeln: online buchbar, aber Gäste bekommen weder Bestätigung noch Anmeldecode.</summary>
    public bool ShowMailWarning => BookingEnabled && MailMissing;

    /// <summary>In den Firmendaten fehlt die Adresse der Datenschutzerklärung; unbekannt (Laden gescheitert) gilt als eingetragen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPrivacyWarning))]
    public partial bool PrivacyUrlMissing { get; private set; }

    /// <summary>
    /// Warnung über den Regeln: online buchbar, aber Gäste können keinen Datenschutzhinweis öffnen. Eine Leiste zur Zeit
    /// (masken.md R14): Fehlt auch der Mailversand, steht zuerst dessen Warnung.
    /// </summary>
    public bool ShowPrivacyWarning => BookingEnabled && PrivacyUrlMissing && !MailMissing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowMailWarning))]
    [NotifyPropertyChangedFor(nameof(ShowPrivacyWarning))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool BookingEnabled { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial decimal? MinLeadMinutes { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial decimal? MaxDaysAhead { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial decimal? CancellationDeadlineHours { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial decimal? NoShowFeePercent { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial decimal? DepositPercent { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial decimal? CardHoldHours { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial SlotStepOption SlotStep { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool NewCustomersOnly { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string GuestNote { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string CancellationPolicy { get; set; } = "";

    /// <summary>Die geladenen oder zuletzt gespeicherten Regeln, so wie „Speichern“ sie schreibt; null bis zum Laden.</summary>
    private LocationOnlineRules? _savedRules;

    private bool HasChanges => _savedRules is not null && Input() != _savedRules;

    private SlotStepOption StepOption(int minutes) => new(minutes, T(TextKeys.Keys.Online.Rules.SlotStep, new { count = minutes }));

    public async Task LoadAsync()
    {
        var result = await _api.GetAsync<LocationOnlineRules>($"api/locations/{_locationId}/online-rules").ConfigureAwait(true);
        if (result.Value is not { } rules)
        {
            Error = result.Error ?? T(TextKeys.Keys.Online.Rules.Error.NotLoaded);
            return;
        }

        Error = null;
        Apply(rules);
        await LoadMailStatusAsync().ConfigureAwait(true);
        await LoadPrivacyUrlAsync().ConfigureAwait(true);
    }

    /// <summary>Auch beim Wiederöffnen des Bereichs: Die Adresse steht in den Firmendaten und kann inzwischen eingetragen sein.</summary>
    public async Task LoadPrivacyUrlAsync()
    {
        if (CanEdit)
        {
            var tenant = await _api.GetAsync<TenantDto>("api/tenant").ConfigureAwait(true);
            PrivacyUrlMissing = tenant.Value is { } spa && string.IsNullOrWhiteSpace(spa.Company?.PrivacyUrl);
        }
    }

    /// <summary>Den Status liest nur, wer Standorte verwalten darf; ein Fehler dabei stört die Maske nicht.</summary>
    private async Task LoadMailStatusAsync()
    {
        if (CanEdit)
        {
            var status = await _api.GetAsync<OnlineMailStatus>("api/online/mail-status").ConfigureAwait(true);
            MailMissing = status.Value is { CanSend: false };
        }
    }

    [RelayCommand(CanExecute = nameof(HasChanges))]
    private async Task SaveAsync()
    {
        var result = await _api.PutAsync<LocationOnlineRules>($"api/locations/{_locationId}/online-rules", Input()).ConfigureAwait(true);
        if (result.Value is not { } rules)
        {
            Error = result.Error ?? T(TextKeys.Keys.Online.Rules.Error.NotSaved);
            return;
        }

        Error = null;
        Apply(rules);
        _toast.Show(T(TextKeys.Keys.Common.State.Saved));
        Saved?.Invoke();
    }

    [RelayCommand(CanExecute = nameof(CanReset))]
    private async Task ResetAsync()
    {
        var result = await _api.DeleteAsync<LocationOnlineRules>($"api/locations/{_locationId}/online-rules").ConfigureAwait(true);
        if (result.Value is not { } rules)
        {
            Error = result.Error ?? T(TextKeys.Keys.Online.Rules.Error.NotRestored);
            return;
        }

        Error = null;
        Apply(rules);
        _toast.Show(T(TextKeys.Keys.Online.Rules.Toast.Restored));
        Saved?.Invoke();
    }

    private void Apply(LocationOnlineRules rules)
    {
        IsDefault = rules.IsDefault;
        BookingEnabled = rules.BookingEnabled;
        MinLeadMinutes = rules.MinLeadMinutes;
        MaxDaysAhead = rules.MaxDaysAhead;
        CancellationDeadlineHours = rules.CancellationDeadlineHours;
        NoShowFeePercent = rules.NoShowFeePercent;
        DepositPercent = rules.DepositPercent;
        CardHoldHours = rules.CardHoldHours;
        SlotStep = Steps.FirstOrDefault(s => s.Minutes == rules.SlotStepMinutes) ?? StepOption(rules.SlotStepMinutes);
        NewCustomersOnly = rules.NoShowFeeNewCustomersOnly;
        GuestNote = rules.GuestNote ?? "";
        CancellationPolicy = rules.CancellationPolicy ?? "";
        IsLoaded = true;
        _savedRules = Input();
        SaveCommand.NotifyCanExecuteChanged();
        ResetCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Was gespeichert würde; leere Zahlenfelder gelten als 0 und leere Texte als „keine Angabe“ wie im Web.</summary>
    private LocationOnlineRules Input() => new(
        BookingEnabled, Whole(MinLeadMinutes), Whole(MaxDaysAhead), Whole(CancellationDeadlineHours), SlotStep.Minutes, Text(GuestNote), IsDefault,
        Whole(NoShowFeePercent), Whole(CardHoldHours), NewCustomersOnly, Whole(DepositPercent), Text(CancellationPolicy));

    private static int Whole(decimal? value) => (int)(value ?? 0);

    private static string? Text(string value) => value.Length == 0 ? null : value;
}
