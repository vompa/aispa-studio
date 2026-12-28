using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Urlaubskonto einer Person auf ihrer Karte (ADR 0097): Anspruch und Übertrag eines Kalenderjahres trägt die Leitung ein,
/// genommene und geplante Tage zählt der Server aus dem veröffentlichten Dienstplan. Ohne Anspruch nennt das Konto keinen Rest.
/// </summary>
public sealed partial class LeaveAccountViewModel : LocalizedViewModel, IEditableArea
{
    private readonly TeamContext _context;
    private readonly Guid _employeeId;
    private LeaveAccountDto? _account;
    private bool _loaded;
    private int _version;

    public LeaveAccountViewModel(TeamContext context, Guid employeeId, ITranslator? translator = null)
        : base(translator, nameof(Heading), nameof(Title))
    {
        _context = context;
        _employeeId = employeeId;
        Year = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(context.Time.GetUtcNow(), context.Zone).DateTime).Year;
    }

    public string Title => T(TextKeys.Keys.Leave.Account.AreaTitle);

    /// <summary>Anspruch und Übertrag ändert, wer Standorte verwaltet; wer nur Personalunterlagen liest, sieht das Konto.</summary>
    public bool IsEditable => _context.CanPlan;

    public bool IsReadOnly => !IsEditable;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Heading))]
    public partial int Year { get; private set; }

    public string Heading => T(TextKeys.Keys.Leave.Account.Heading, new { year = Year });

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUnsavedChanges))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string EntitlementText { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUnsavedChanges))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string CarriedOverText { get; set; } = "";

    [ObservableProperty]
    public partial string TakenText { get; private set; } = "";

    [ObservableProperty]
    public partial string PlannedText { get; private set; } = "";

    [ObservableProperty]
    public partial string RemainingText { get; private set; } = "";

    /// <summary>Der Rest ist negativ: mehr Urlaub eingetragen, als Anspruch und Übertrag hergeben.</summary>
    [ObservableProperty]
    public partial bool IsOverdrawn { get; private set; }

    /// <summary>Wie gezählt wird, und was nicht zählt.</summary>
    [ObservableProperty]
    public partial string Hint { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsLoading))]
    public partial bool IsLoaded { get; private set; }

    /// <summary>Der Server gibt diesen Abschnitt für die Person nicht frei (403, anderer Standort): kein Fehler, nur der Hinweis <see cref="Controls.NoAccessHint"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsLoading))]
    public partial bool ShowsNoAccess { get; private set; }

    public bool ShowsLoading => !IsLoaded && !ShowsNoAccess;

    /// <summary>Der Toast der Shell: „Gespeichert“ nach dem Speichern des Urlaubskontos.</summary>
    public ToastState Toast => _context.Toast;

    public bool HasUnsavedChanges => IsEditable && _account is { } account
        && (EntitlementText.Trim() != Format(account.Entitlement) || CarriedOverText.Trim() != FormatCarried(account.CarriedOver));

    /// <summary>Anspruch oder Übertrag ist gespeichert; die Übersicht der Karte lädt neu.</summary>
    public event Action? Saved;

    public Task EnsureLoadedAsync() => _loaded ? Task.CompletedTask : LoadAsync();

    /// <summary>Nach einer Änderung im Dienstplan: Zahlen neu holen, eine angefangene Eingabe bleibt stehen.</summary>
    public Task RefreshAsync() => _loaded ? LoadAsync(keepInput: HasUnsavedChanges) : Task.CompletedTask;

    [RelayCommand]
    private Task PreviousYearAsync() => GoToAsync(Year - 1);

    [RelayCommand]
    private Task NextYearAsync() => GoToAsync(Year + 1);

    private async Task GoToAsync(int year)
    {
        if (year is < 2000 or > 2100)
        {
            return;
        }

        if (HasUnsavedChanges && !await SaveChangesAsync().ConfigureAwait(true))
        {
            return;
        }

        Year = year;
        await LoadAsync().ConfigureAwait(true);
    }

    public async Task LoadAsync(bool keepInput = false)
    {
        _loaded = true;
        var version = ++_version;
        ShowsNoAccess = false;
        var result = await _context.Api.GetAsync<LeaveAccountDto>($"api/employees/{_employeeId}/leave-account/{Year}").ConfigureAwait(true);
        if (version != _version)
        {
            return;
        }

        if (result.Status == HttpStatusCode.Forbidden)
        {
            _account = null;
            Error = null;
            IsLoaded = false;
            ShowsNoAccess = true;
            return;
        }

        if (!result.Ok || result.Value is null)
        {
            Error = result.Error ?? T(TextKeys.Keys.Leave.Account.Error.NotLoaded);
            IsLoaded = _account is not null;
            return;
        }

        Error = null;
        Show(result.Value, keepInput);
    }

    private bool CanSave() => HasUnsavedChanges;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync() => await SaveChangesAsync().ConfigureAwait(true);

    public async Task<bool> SaveChangesAsync()
    {
        if (!HasUnsavedChanges)
        {
            return true;
        }

        var entitlementText = EntitlementText.Trim();
        decimal? entitlement = null;
        if (entitlementText.Length > 0)
        {
            if (!TryParse(entitlementText, out var parsed))
            {
                Error = T(TextKeys.Keys.Leave.Account.Error.EntitlementInvalid, new { example = Format(12.5m) });
                return false;
            }

            entitlement = parsed;
        }

        var carried = 0m;
        if (CarriedOverText.Trim().Length > 0 && !TryParse(CarriedOverText.Trim(), out carried))
        {
            Error = T(TextKeys.Keys.Leave.Account.Error.CarriedInvalid, new { example = Format(2.5m) });
            return false;
        }

        var result = await _context.Api.PutAsync<LeaveAccountDto>($"api/employees/{_employeeId}/leave-account/{Year}", new LeaveEntitlementInput(entitlement, carried)).ConfigureAwait(true);
        if (!result.Ok || result.Value is null)
        {
            Error = result.Error ?? T(TextKeys.Keys.Leave.Account.Error.NotSaved);
            return false;
        }

        Error = null;
        Show(result.Value, keepInput: false);
        Toast.Show(T(TextKeys.Keys.Leave.Account.Saved));
        Saved?.Invoke();
        return true;
    }

    public void Discard()
    {
        if (_account is { } account)
        {
            Show(account, keepInput: false);
        }

        Error = null;
    }

    private void Show(LeaveAccountDto account, bool keepInput)
    {
        _account = account;
        if (!keepInput)
        {
            EntitlementText = Format(account.Entitlement);
            CarriedOverText = FormatCarried(account.CarriedOver);
        }

        TakenText = Days(account.Taken, Translator);
        PlannedText = Days(account.Planned, Translator);
        RemainingText = account.Remaining is { } rest ? Days(rest, Translator) : "–";
        IsOverdrawn = account.Remaining < 0;
        Hint = HintFor(account, Translator);
        IsLoaded = true;
        OnPropertyChanged(nameof(HasUnsavedChanges));
        SaveCommand.NotifyCanExecuteChanged();
    }

    internal static string HintFor(LeaveAccountDto account, ITranslator? translator = null)
    {
        var text = translator ?? Translations.German;
        var days = string.Join(", ", account.Workdays.Select(d => DisplayFormats.Names.DateTimeFormat.GetAbbreviatedDayName(d).TrimEnd('.')));
        List<string> sentences =
        [
            account.WorkdaysAssumed
                ? text.Translate(TextKeys.Keys.Leave.Account.CountedAssumed)
                : text.Translate(TextKeys.Keys.Leave.Account.CountedWorkdays, new { days }),
            text.Translate(TextKeys.Keys.Leave.Account.HalfDay),
        ];
        if (account.UncountedDays != 0)
        {
            sentences.Add(text.Translate(TextKeys.Keys.Leave.Account.Uncounted, new { count = account.UncountedDays }));
        }

        if (account.Entitlement is null)
        {
            sentences.Add(text.Translate(TextKeys.Keys.Leave.Account.NoEntitlement, new { year = account.Year }));
        }

        return string.Join(' ', sentences);
    }

    /// <summary>„1 Tag“, „24,5 Tage“; auch für die Übersicht der Personenkarte.</summary>
    internal static string Days(decimal value, ITranslator? translator = null) => value == 1
        ? (translator ?? Translations.German).Translate(TextKeys.Keys.Leave.Account.OneDay)
        : (translator ?? Translations.German).Translate(TextKeys.Keys.Leave.Account.Days, new { days = Format(value) });

    internal static string Format(decimal? value) => value?.ToString("0.#", DisplayFormats.Current.Numbers) ?? "";

    private static string FormatCarried(decimal value) => value == 0 ? "" : value.ToString("0.#", DisplayFormats.Current.Numbers);

    internal static bool TryParse(string text, out decimal value)
    {
        var read = GermanNumbers.ReadQuantity(text);
        value = read ?? 0;
        return read is not null;
    }
}
