using System.Collections.ObjectModel;
using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Auswahl, wofür der Kundenrabatt gilt.</summary>
public sealed record DiscountScopeOption(CustomerDiscountScope Scope, string Label)
{
    public static IReadOnlyList<DiscountScopeOption> For(ITranslator? translator = null)
    {
        var text = translator ?? Translations.German;
        return
        [
            new(CustomerDiscountScope.All, text.Translate(TextKeys.Keys.Customers.DiscountScope.All)),
            new(CustomerDiscountScope.Treatments, text.Translate(TextKeys.Keys.Customers.DiscountScope.Treatments)),
            new(CustomerDiscountScope.Products, text.Translate(TextKeys.Keys.Customers.DiscountScope.Products)),
        ];
    }

    public override string ToString() => Label;
}

/// <summary>
/// Kundenstamm an der Rezeption: suchen (Name, Telefon, E-Mail), Kundenkarte mit Kontakt, Notiz und allen Terminen,
/// neue Kundin oder neuen Kunden anlegen. Der Kundenstamm ist standortübergreifend, Termine zeigt der Server je Zugang.
/// </summary>
public partial class CustomersViewModel(IWorkstationApi api, TimeProvider time, ToastState? toast = null, ITranslator? translator = null) : LocalizedViewModel(translator, nameof(SelectedLanguage), nameof(SelectedSymbolText), nameof(SelectedGreeting), nameof(BirthdayInfo), nameof(AnonymizedNotice), nameof(BookingText), nameof(VCardOption), nameof(StarsName), nameof(StarsChipText), nameof(StatsLine), nameof(StatsWarning), nameof(StatsWarningTip), nameof(FlagHint), nameof(ReceptionNoteWarning), nameof(WishesWarning), nameof(FlagReasonWarning), nameof(ConsentText), nameof(DiscountText), nameof(CreatedFromText), nameof(BillingText), nameof(VisitsCutHint), nameof(HitCountText)), ITakesNewLocation
{
    /// <summary>Die eine Bestätigung der App (Toast der Shell), z. B. nach dem Export.</summary>
    public ToastState Toast { get; } = toast ?? new ToastState(time);

    private int _searchVersion;
    private int _detailVersion;
    private Dictionary<Guid, string>? _currencies;

    public void AddLocation(LocationDto location)
    {
        _currencies?.TryAdd(location.Id, location.Currency);
        if (_initialization is not null)
        {
            _countries = [.. _countries.Append(PersonNames.CountryOfTimeZone(location.TimeZone)).Distinct().Order()];
            OnPropertyChanged(nameof(SelectedGreeting));
        }
    }

    public ObservableCollection<CustomerDto> Results { get; } = [];

    [ObservableProperty]
    public partial string Query { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection), nameof(SelectedName), nameof(SelectedInitials), nameof(SelectedBirthday), nameof(SelectedLanguage), nameof(BillingText), nameof(DiscountText), nameof(BookingText), nameof(CreatedFromText))]
    [NotifyPropertyChangedFor(nameof(SelectedSymbol), nameof(SelectedSymbolIcon), nameof(SelectedSymbolText), nameof(SelectedPronouns), nameof(SelectedAddressLine), nameof(SelectedPostalAddress), nameof(SelectedGreeting))]
    [NotifyPropertyChangedFor(nameof(IsAnonymized), nameof(AnonymizedNotice), nameof(CanBook), nameof(CanCheckout), nameof(MayAnonymize))]
    public partial CustomerDto? Selected { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditingAny))]
    public partial bool ShowNew { get; set; }

    [ObservableProperty]
    public partial string NewFirstName { get; set; } = "";

    [ObservableProperty]
    public partial string NewLastName { get; set; } = "";

    [ObservableProperty]
    public partial string NewPhone { get; set; } = "";

    [ObservableProperty]
    public partial string NewEmail { get; set; } = "";

    [ObservableProperty]
    public partial string NewNote { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; set; }

    /// <summary>Der Abschnitt „Verlauf“ der ausgewählten Kundin (Ä184); lädt erst beim Aufklappen.</summary>
    [ObservableProperty]
    public partial HistorySectionViewModel? HistorySection { get; private set; }

    public bool HasSelection => Selected is not null;

    /// <summary>Kopf der Kundenkarte: der Name im Haus (Rufname statt Vorname); der gültige Name mit Titeln steht klein darunter.</summary>
    public string SelectedName => Selected?.InHouseName ?? "";

    public string SelectedInitials => DayLayout.Initials(SelectedName);

    public string? SelectedBirthday => Selected?.BirthDate is { } b
        ? b.ToString("d. MMMM yyyy", DisplayFormats.Names)
        : null;

    /// <summary>„Spricht Italienisch“; bei Deutsch nichts.</summary>
    public string? SelectedLanguage => GuestLanguageNames.Name(Translator, Selected?.Language) is { } name ? T(TextKeys.Keys.Customers.View.Speaks, new { name }) : null;

    private Task? _initialization;

    /// <summary>Beim ersten Öffnen: die ersten Einträge des Kundenstamms und die Länder der Standorte für die Anrede.</summary>
    public Task InitializeAsync() => _initialization ??= Task.WhenAll(SearchAsync(Query), LoadCountriesAsync());

    /// <summary>Treffer je Seite; „Weitere laden“ holt die nächste.</summary>
    private const int PageSize = 25;

    private readonly TypingDebounce _typing = new(time);

    /// <summary>Wie viele Treffer der Server schon geliefert hat (ohne die lokal eingefügten); ab hier lädt „Weitere laden“.</summary>
    private int _loaded;

    partial void OnQueryChanged(string value) => _ = SearchAfterPauseAsync(value);

    internal async Task SearchAfterPauseAsync(string value)
    {
        if (await _typing.SettledAsync().ConfigureAwait(true))
        {
            await SearchAsync(value).ConfigureAwait(true);
        }
    }

    /// <summary>Alle Treffer der Suche beim Server, nicht nur die geladenen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowMore))]
    public partial int Total { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowMore))]
    public partial bool IsLoadingMore { get; private set; }

    /// <summary>Die Liste zeigt statt einer Suche die zuletzt geöffneten Karten des Benutzers (leere Suche, Design-Brief 5.16).</summary>
    [ObservableProperty]
    public partial bool ShowsRecent { get; private set; }

    /// <summary>Alle Kunden des Unternehmens; <c>null</c>, wenn der Server sie nicht nennt (ohne Verbindung), dann steht nur die Trefferzahl da.</summary>
    private int? _allCustomers;

    /// <summary>Die Liste gehört zu einem Suchtext.</summary>
    private bool _isSearch;

    /// <summary>
    /// Seit der Suche von Hand hinzugekommene (oder anonymisierte) Zeilen und Kunden, damit die Zählzeile zur Liste passt; <see cref="Total"/> bleibt die Zahl des Servers,
    /// nach der „Weitere laden“ blättert.
    /// </summary>
    private (int Rows, int Customers) _sinceSearch;

    /// <summary>Zählzeile über der Liste: „3 von 4.210 Kunden“, bei der leeren Suche „Zuletzt geöffnet“ (Design-Brief 5.6 und 5.16).</summary>
    public string HitCountText => ShowsRecent ? T(TextKeys.Keys.Customers.View.RecentHeading)
        : _allCustomers is { } all ? ListCountText(TextKeys.Keys.Customers.View.Count, TextKeys.Keys.Customers.View.CountFiltered, Total + _sinceSearch.Rows, all + _sinceSearch.Customers, _isSearch)
        : T(TextKeys.Keys.Customers.View.HitCount, new { count = Total + _sinceSearch.Rows });

    public bool HasHits => Total + _sinceSearch.Rows > 0 || ShowsRecent || _allCustomers is not null;

    /// <summary>Einmal nach allen Werten: Die Zählzeile ist eine Live-Region, ein Zwischenstand würde vorgelesen.</summary>
    private void RaiseCount()
    {
        OnPropertyChanged(nameof(HitCountText));
        OnPropertyChanged(nameof(HasHits));
    }

    private void CountByHand(int rows, int customers)
    {
        _sinceSearch = (_sinceSearch.Rows + rows, _sinceSearch.Customers + customers);
        RaiseCount();
    }

    /// <summary>„Weitere laden“ unter der Liste, solange der Server mehr Treffer hat, als geladen sind.</summary>
    public bool ShowMore => !IsLoadingMore && _loaded < Total;

    partial void OnSelectedChanged(CustomerDto? value)
    {
        CloseEditors();
        if (value is not null)
        {
            ShowNew = false;
        }

        if (value is not null)
        {
            _ = api.PostAsync<object>($"api/customers/{value.Id}/opened", null);
        }

        Suggestion = null;
        DataAccessDocument = null;
        DataAccessMessage = null;
        MasterSheetDocument = null;
        MasterSheetMessage = null;
        ResetCard();
        HistorySection = value is null
            ? null
            : new HistorySectionViewModel(api, $"api/customers/{value.Id}/history", time.LocalTimeZone, T(TextKeys.Keys.Customers.View.HistorySectionViewModelTip),
                T(TextKeys.Keys.Customers.View.HistorySectionViewModelTitle), T(TextKeys.Keys.Customers.View.HistorySectionViewModelNotLoadedMessage), translator: Translator);
        _ = LoadVisitsAsync(value);
        _ = LoadEmailsAsync(value);
        _ = LoadConsentAsync(value);
    }

    /// <summary>„Schon vorhanden?“ beim Anlegen einer neuen Kundin: Treffer der Kundensuche zu Nachname, Telefon und Mailadresse.</summary>
    public NewCustomerMatchesViewModel Matches => _matches ??= new NewCustomerMatchesViewModel(api, TakeMatch, Translator);

    private NewCustomerMatchesViewModel? _matches;

    partial void OnNewLastNameChanged(string value)
    {
        NewNameError = null;
        CheckMatches();
    }

    // Der Vorname schärft die Erkennung „gleicher Name“ (L13).
    partial void OnNewFirstNameChanged(string value)
    {
        NewNameError = null;
        CheckMatches();
    }

    partial void OnNewPhoneChanged(string value) => CheckMatches();

    partial void OnNewEmailChanged(string value)
    {
        NewEmailError = null;
        CheckMatches();
    }

    private void CheckMatches() => _ = Matches.CheckAsync(NewLastName, NewPhone, NewEmail, NewFirstName);

    /// <summary>Land des Spas für die Vorwahl („AT“); erst beim ersten Verlassen des Telefonfelds geladen, gemerkt wird nur ein Erfolg.</summary>
    private string? _phoneCountry;

    /// <summary>
    /// Beim Verlassen des Telefonfelds: die Nummer im Format „+43 664 1234567“ zeigen, wie die API sie speichert (T-019). Ohne Land des Spas
    /// (keine Verbindung) und bei unlesbaren Nummern bleibt der Text wie getippt; wer während des Ladens weitertippt, wird nicht überschrieben.
    /// </summary>
    public async Task FormatNewPhoneAsync()
    {
        var typed = NewPhone;
        if (string.IsNullOrWhiteSpace(typed))
        {
            return;
        }

        _phoneCountry ??= (await api.GetAsync<TenantDto>("api/tenant").ConfigureAwait(true)).Value?.Country;
        if (_phoneCountry is { } country && NewPhone == typed && PhoneNumbers.Format(typed, country) is { Length: > 0 } formatted)
        {
            NewPhone = formatted;
        }
    }

    /// <summary>Zwischenablage des Fensters; die Ansicht setzt sie beim Anhängen, Tests setzen ein Doppel.</summary>
    public IContactActions? ContactActions { get; set; }

    /// <summary>Kurze Bestätigung neben Telefon und E-Mail im Kopf der Karte (T-024): „Kopiert.“ oder „Nicht kopiert.“.</summary>
    public CopyFeedback Copy => _copy ??= new(time);

    private CopyFeedback? _copy;

    [RelayCommand]
    private Task CopyPhoneAsync() => Copy.CopyAsync(ContactActions, Selected?.Phone);

    [RelayCommand]
    private Task CopyEmailAsync() => Copy.CopyAsync(ContactActions, Selected?.Email);

    /// <summary>„Diese Kundin nehmen“: die vorhandene Karte öffnen, statt neu anzulegen.</summary>
    private Task TakeMatch(CustomerDto customer)
    {
        Error = null;
        ShowNew = false;
        ClearNew();
        Matches.Clear();
        InsertIntoResults(customer);
        Selected = customer;
        return Task.CompletedTask;
    }

    // ---------- Stammdaten: Name, Telefon, E-Mail, Geburtstag, Sprache und Notiz nachträglich ändern ----------

    /// <summary>Das Formular für die Stammdaten (dasselbe wie im Seitenpanel des Kalenders); <c>null</c>, solange nichts bearbeitet wird.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditingContact))]
    [NotifyPropertyChangedFor(nameof(IsEditingAny))]
    public partial CustomerContactFormViewModel? Contact { get; private set; }

    public bool IsEditingContact => Contact is not null;

    /// <summary>Etwas ist im Bearbeiten-Zustand (Stammdaten, eine Karte oder „Neue Kundin“); dann ist „Neue Kundin“ oben kein Primärknopf.</summary>
    public bool IsEditingAny => ShowNew || IsEditingContact || IsAddingFlag || IsEditingWishes || IsEditingReceptionNote
        || IsEditingBooking || IsEditingBilling || IsEditingDiscount || IsAddingEmail || IsEditingConsent;

    /// <summary>Zählt jedes Schließen mit; ein Öffner, der auf den Server wartet, öffnet danach nur, wenn inzwischen nichts anderes geöffnet wurde.</summary>
    private int _editorGeneration;

    /// <summary>Höchstens eine Karte im Bearbeiten-Zustand: Öffnen einer Karte verwirft die Eingabe der offenen wie „Abbrechen“.</summary>
    private void CloseEditors()
    {
        _editorGeneration++;
        Contact = null;
        IsAddingFlag = false;
        IsEditingWishes = false;
        IsEditingReceptionNote = false;
        IsEditingBooking = false;
        IsEditingBilling = false;
        IsEditingDiscount = false;
        IsAddingEmail = false;
        IsEditingConsent = false;
    }

    /// <summary>Esc in einer Karte oder in „Neue Kundin“: schließt sie wie ihr „Abbrechen“; false, wenn keine offen war (Stammdaten zählen nicht).</summary>
    public bool CancelCard()
    {
        if (ShowNew)
        {
            CancelNew();
            return true;
        }

        if (!(IsAddingFlag || IsEditingWishes || IsEditingReceptionNote || IsEditingBooking || IsEditingBilling || IsEditingDiscount || IsAddingEmail || IsEditingConsent))
        {
            return false;
        }

        IsAddingFlag = false;
        IsEditingWishes = false;
        IsEditingReceptionNote = false;
        IsEditingBooking = false;
        IsEditingBilling = false;
        IsEditingDiscount = false;
        IsAddingEmail = false;
        IsEditingConsent = false;
        return true;
    }

    [RelayCommand]
    private void EditContact()
    {
        if (Selected is not { } customer)
        {
            return;
        }

        CloseEditors();
        Error = null;
        Contact = new CustomerContactFormViewModel(api, customer, _countries,
            updated =>
            {
                Replace(customer, updated);
                return Task.CompletedTask;
            },
            () => Contact = null, Translator);
    }

    // ---------- Rechnungsempfänger (z. B. Firma der Kundin), belegt die Rechnung an der Kassa vor ----------

    public string BillingText => Selected?.Billing is { } b
        ? string.Join('\n', new[] { b.Name, b.Address, b.VatId is { } vat ? T(TextKeys.Keys.Customers.Billing.VatId, new { vat }) : null }.Where(l => l is not null))
        : "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditingAny))]
    public partial bool IsEditingBilling { get; private set; }

    /// <summary>Namen der Felder des Rechnungsempfängers für <see cref="FocusTarget"/>: das erste ungültige Feld bekommt nach „Speichern“ den Fokus.</summary>
    public const string BillingNameField = "BillingNameBox";

    public const string BillingAddressField = "BillingAddressBox";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveBillingCommand))]
    public partial string BillingName { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveBillingCommand))]
    public partial string BillingAddress { get; set; } = "";

    /// <summary>Fehler an den Feldern (masken.md, R8); jeder verschwindet mit der nächsten Eingabe im Feld.</summary>
    [ObservableProperty]
    public partial string? BillingNameError { get; private set; }

    [ObservableProperty]
    public partial string? BillingAddressError { get; private set; }

    partial void OnBillingNameChanged(string value) => BillingNameError = null;

    partial void OnBillingAddressChanged(string value) => BillingAddressError = null;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveBillingCommand))]
    public partial string BillingVatId { get; set; } = "";

    /// <summary>Der gespeicherte Empfänger beim Öffnen; null, wenn keiner gespeichert ist (dann bleibt „Speichern“ bedienbar und meldet leere Felder am Feld).</summary>
    private CustomerBilling? _savedBilling;

    private bool HasBillingChanges => _savedBilling is null || EnteredBilling() != _savedBilling;

    private CustomerBilling EnteredBilling() => new(BillingName.Trim(), BillingAddress.Trim(), BillingVatId.Trim().Length == 0 ? null : BillingVatId.Trim());

    [RelayCommand]
    private void EditBilling()
    {
        CloseEditors();
        BillingName = Selected?.Billing?.Name ?? "";
        BillingAddress = Selected?.Billing?.Address ?? "";
        BillingVatId = Selected?.Billing?.VatId ?? "";
        BillingNameError = BillingAddressError = null;
        _savedBilling = Selected?.Billing is null ? null : EnteredBilling();
        SaveBillingCommand.NotifyCanExecuteChanged();
        IsEditingBilling = true;
    }

    [RelayCommand]
    private void CancelBilling() => IsEditingBilling = false;

    [RelayCommand(CanExecute = nameof(HasBillingChanges))]
    private Task SaveBillingAsync()
    {
        BillingNameError = BillingName.Trim().Length == 0 ? T(TextKeys.Keys.Customers.View.BillingNameError) : null;
        BillingAddressError = BillingAddress.Trim().Length == 0 ? T(TextKeys.Keys.Customers.View.BillingAddressError) : null;
        if (BillingNameError is not null || BillingAddressError is not null)
        {
            FocusTarget = BillingNameError is not null ? BillingNameField : BillingAddressField;
            return Task.CompletedTask;
        }

        return StoreBillingAsync(EnteredBilling());
    }

    /// <summary>„Entfernen“ fragt nach (Rückfragedialog, Design-Brief 5.27).</summary>
    [RelayCommand]
    private async Task AskRemoveBillingAsync()
    {
        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Customers.View.Text7),
            T(TextKeys.Keys.Customers.View.Text8), T(TextKeys.Keys.Customers.View.RemoveConfirm))).ConfigureAwait(true);
        if (answer.IsConfirmed)
        {
            await RemoveBillingAsync().ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private Task RemoveBillingAsync() => StoreBillingAsync(new CustomerBilling("", ""));

    private async Task StoreBillingAsync(CustomerBilling billing)
    {
        if (Selected is not { } customer)
        {
            return;
        }

        var result = await api.PutAsync<CustomerDto>($"api/customers/{customer.Id}/billing", billing).ConfigureAwait(true);
        if (result.Value is not { } updated)
        {
            Error = result.Error;
            return;
        }

        Error = null;
        Replace(customer, updated);
    }

    // ---------- Kundenrabatt: die Kassa zieht ihn bei neuen Positionen selbst ab und weist ihn auf dem Beleg aus ----------

    private IReadOnlyList<DiscountScopeOption>? _discountScopes;

    public IReadOnlyList<DiscountScopeOption> DiscountScopes => CachedChoices(ref _discountScopes, DiscountScopeOption.For);

    protected override void RenewChoiceLists()
    {
        var scope = PositionOf(_discountScopes, DiscountScope);
        _discountScopes = null;
        OnPropertyChanged(nameof(DiscountScopes));
        DiscountScope = DiscountScopes[scope];
        RenewSalutations();
    }

    public string DiscountText => Selected?.Discount is { } d
        ? T(d.Scope switch
        {
            CustomerDiscountScope.Treatments => TextKeys.Keys.Customers.Discount.TextTreatments,
            CustomerDiscountScope.Products => TextKeys.Keys.Customers.Discount.TextProducts,
            _ => TextKeys.Keys.Customers.Discount.TextAll,
        }, new { percent = d.Percent.ToString("0.##", DisplayFormats.Current.ThreadCulture) })
        : "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditingAny))]
    public partial bool IsEditingDiscount { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NeedsApproval))]
    [NotifyCanExecuteChangedFor(nameof(SaveDiscountCommand))]
    public partial string DiscountPercent { get; set; } = "";

    /// <summary>Der Rabatt zum Vergleich: gelesen („10“ wie „10,0 %“), unlesbar als Text, damit der Klick den Fehler am Feld meldet.</summary>
    private sealed record DiscountValues(decimal? Percent, string Text, CustomerDiscountScope Scope);

    /// <summary>Der gespeicherte Rabatt beim Öffnen; null, wenn keiner gespeichert ist (dann bleibt „Speichern“ bedienbar und meldet ein leeres Feld am Feld).</summary>
    private DiscountValues? _savedDiscount;

    private bool HasDiscountChanges => _savedDiscount is null || EnteredDiscount() != _savedDiscount;

    private DiscountValues EnteredDiscount() => new(ParsedPercent, ParsedPercent is null ? DiscountPercent.Trim() : "", DiscountScope.Scope);

    /// <summary>Namen der Felder des Rabatts für <see cref="FocusTarget"/>: das erste ungültige Feld bekommt nach „Speichern“ den Fokus.</summary>
    public const string DiscountPercentField = "DiscountPercentBox";

    public const string ApproverField = "DiscountApproverBox";

    public const string ApprovalPinField = "DiscountApprovalPinBox";

    /// <summary>Fehler an den Feldern (masken.md, R8); jeder verschwindet mit der nächsten Eingabe im Feld.</summary>
    [ObservableProperty]
    public partial string? DiscountPercentError { get; private set; }

    [ObservableProperty]
    public partial string? ApproverError { get; private set; }

    [ObservableProperty]
    public partial string? ApprovalPinError { get; private set; }

    partial void OnDiscountPercentChanged(string value) => DiscountPercentError = null;

    /// <summary>Die PIN gehört zur gewählten Person; eine andere Person beginnt mit leerem Feld.</summary>
    partial void OnApproverChanged(QuickSwitchPerson? oldValue, QuickSwitchPerson? newValue)
    {
        ApproverError = null;
        if (oldValue is not null)
        {
            ApprovalPin = "";
        }
    }

    partial void OnApprovalPinChanged(string value) => ApprovalPinError = null;

    private PosSettingsDto? _settings;

    /// <summary>Über der Rabattgrenze gibt Inhaber oder Standortleitung am selben Platz mit der eigenen PIN frei.</summary>
    public bool NeedsApproval => _settings is { MayExceedLimit: false } s && ParsedPercent is { } p && p > s.DiscountLimitPercent;

    public ObservableCollection<QuickSwitchPerson> Approvers { get; } = [];

    [ObservableProperty]
    public partial QuickSwitchPerson? Approver { get; set; }

    [ObservableProperty]
    public partial string ApprovalPin { get; set; } = "";

    public DiscountScopeOption DiscountScope
    {
        get;
        set
        {
            SetChoice(ref field, value);
            SaveDiscountCommand.NotifyCanExecuteChanged();
        }
    } = DiscountScopeOption.For(translator)[0];

    /// <summary>Rabattgrenze des Spas: bis dahin darf die Rezeption, darüber nur die Standortleitung.</summary>
    [ObservableProperty]
    public partial string DiscountLimitHint { get; private set; } = "";

    [RelayCommand]
    private async Task EditDiscountAsync()
    {
        CloseEditors();
        var generation = _editorGeneration;
        _settings = (await api.GetAsync<PosSettingsDto>("api/pos/settings").ConfigureAwait(true)).Value;
        if (_settings is { MayExceedLimit: false } settings)
        {
            DiscountLimitHint = T(TextKeys.Keys.Customers.Discount.LimitHint, new { percent = settings.DiscountLimitPercent.ToString("0.##", DisplayFormats.Current.ThreadCulture) });
            Approvers.Clear();
            foreach (var person in (await api.GetAsync<List<QuickSwitchPerson>>("api/pos/approvers").ConfigureAwait(true)).Value ?? [])
            {
                Approvers.Add(person);
            }

            Approver = Approvers.FirstOrDefault();
        }

        if (generation != _editorGeneration)
        {
            return;
        }

        ApprovalPin = "";
        DiscountPercentError = ApproverError = ApprovalPinError = null;

        DiscountPercent = Selected?.Discount is { } discount ? DiscountInput(discount.Percent) : "";
        DiscountScope = DiscountScopes.First(o => o.Scope == (Selected?.Discount?.Scope ?? CustomerDiscountScope.All));
        _savedDiscount = Selected?.Discount is null ? null : EnteredDiscount();
        SaveDiscountCommand.NotifyCanExecuteChanged();
        IsEditingDiscount = true;
    }

    [RelayCommand]
    private void CancelDiscount() => IsEditingDiscount = false;

    private decimal? ParsedPercent => ReadDiscount(DiscountPercent) is { } p && p > 0 && p < 100 ? p : null;

    /// <summary>Der Rabatt, wie er im Feld steht.</summary>
    internal static string DiscountInput(decimal percent) => percent.ToString("0.##", DisplayFormats.Current.Numbers);

    private static readonly NumberRules DiscountRules = new(DecimalPlaces: 2, PercentSign: true);

    /// <summary>
    /// Liest mit dem Leser des Zahlenfelds und den Zeichen der Region; ein Prozentzeichen am Ende gehört dazu. „1.5“ ist mit Dezimalkomma keine Zahl
    /// und nie 15 %, „1 2“ nie 12 (ein Leerzeichen gilt nur in Dreiergruppen).
    /// </summary>
    internal static decimal? ReadDiscount(string text) => NumberInputParser.TryParse(text, DiscountRules);

    [RelayCommand(CanExecute = nameof(HasDiscountChanges))]
    private Task SaveDiscountAsync()
    {
        var needsApproval = NeedsApproval;
        DiscountPercentError = ParsedPercent is null ? T(TextKeys.Keys.Customers.View.DiscountPercentError, new { min = DiscountInput(0.01m), max = DiscountInput(99.99m) }) : null;
        ApproverError = needsApproval && Approver is null ? T(TextKeys.Keys.Customers.View.ApproverError) : null;
        ApprovalPinError = needsApproval && ApprovalPin.Trim().Length < 4 ? T(TextKeys.Keys.Customers.View.ApprovalPinError) : null;
        if (DiscountPercentError is not null || ApproverError is not null || ApprovalPinError is not null)
        {
            FocusTarget = DiscountPercentError is not null ? DiscountPercentField : ApproverError is not null ? ApproverField : ApprovalPinField;
            return Task.CompletedTask;
        }

        return StoreDiscountAsync(new CustomerDiscountInput(ParsedPercent!.Value, DiscountScope.Scope,
            needsApproval ? new SupervisorApproval(Approver!.UserId, ApprovalPin.Trim()) : null));
    }

    /// <summary>„Entfernen“ fragt nach (Rückfragedialog, Design-Brief 5.27).</summary>
    [RelayCommand]
    private async Task AskRemoveDiscountAsync()
    {
        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Customers.View.Text9), T(TextKeys.Keys.Customers.View.Text10), T(TextKeys.Keys.Customers.View.RemoveConfirm))).ConfigureAwait(true);
        if (answer.IsConfirmed)
        {
            await RemoveDiscountAsync().ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private Task RemoveDiscountAsync() => StoreDiscountAsync(new CustomerDiscountInput(0));

    private async Task StoreDiscountAsync(CustomerDiscountInput discount)
    {
        if (Selected is not { } customer)
        {
            return;
        }

        var result = await api.PutAsync<CustomerDto>($"api/customers/{customer.Id}/discount", discount).ConfigureAwait(true);
        ApprovalPin = "";
        if (result.Value is not { } updated)
        {
            if (discount.Approval is not null && result.Status == HttpStatusCode.Forbidden)
            {
                Error = null;
                ApprovalPinError = result.Error;
                FocusTarget = ApprovalPinField;
                return;
            }

            Error = result.Error;
            return;
        }

        Error = null;
        Replace(customer, updated);
    }

    private void Replace(CustomerDto customer, CustomerDto updated)
    {
        var index = Results.IndexOf(customer);
        if (index >= 0)
        {
            Results[index] = updated;
        }

        Selected = updated;
    }

    /// <summary>Nach einem Verbindungsausfall die Trefferliste neu laden; eine offene Kundenkarte bleibt offen (die Liste wird dann nicht angefasst).</summary>
    public Task ReloadListAsync() => _initialization is null || Selected is not null ? Task.CompletedTask : SearchAsync(Query);

    /// <summary>Sucht ohne Tipp-Pause von vorn; eine ältere, langsamere Antwort überschreibt keine neuere.</summary>
    public async Task SearchAsync(string query)
    {
        var version = ++_searchVersion;
        var page = await LoadPageAsync(query, 0).ConfigureAwait(true);
        if (version != _searchVersion)
        {
            return;
        }

        if (page.Error is not null)
        {
            Error = page.Error;
            return;
        }

        Error = null;
        Results.Clear();
        foreach (var customer in page.Items)
        {
            Results.Add(customer);
        }

        _loaded = page.Items.Count;
        _isSearch = query.Trim().Length > 0;
        _allCustomers = page.All;
        _sinceSearch = default;
        ShowsRecent = page.Recent;
        Total = page.Total;
        RaiseCount();
        OnPropertyChanged(nameof(ShowMore));
        RefreshCreateOffer();
    }

    /// <summary>Hängt die nächste Seite der Suche an die Liste an.</summary>
    [RelayCommand]
    public async Task LoadMoreAsync()
    {
        if (!ShowMore)
        {
            return;
        }

        var version = _searchVersion;
        IsLoadingMore = true;
        try
        {
            var page = await LoadPageAsync(Query, _loaded).ConfigureAwait(true);
            if (version != _searchVersion)
            {
                return;
            }

            if (page.Error is not null)
            {
                Error = page.Error;
                return;
            }

            foreach (var customer in page.Items.Where(c => Results.All(r => r.Id != c.Id)))
            {
                Results.Add(customer);
            }

            _loaded += page.Items.Count;
            Total = page.Total;
            RaiseCount();
        }
        finally
        {
            IsLoadingMore = false;
        }
    }

    /// <summary>
    /// Eine Seite der Suche mit Gesamtzahl. Die leere Suche zeigt die zuletzt geöffneten Karten, wenn es welche gibt. Ohne Antwort der Seitensuche (ohne Verbindung,
    /// älterer Server) gilt die einfache Suche, deren Trefferzahl dann die Gesamtzahl ist.
    /// </summary>
    private async Task<(IReadOnlyList<CustomerDto> Items, int Total, int? All, bool Recent, string? Error)> LoadPageAsync(string query, int skip)
    {
        var text = Uri.EscapeDataString(query.Trim());
        if (text.Length == 0 && skip == 0
            && (await api.GetAsync<List<CustomerDto>>("api/customers/recent").ConfigureAwait(true)).Value is { Count: > 0 } recent)
        {
            return (recent, recent.Count, null, true, null);
        }

        var page = await api.GetAsync<CustomerSearchPage>($"api/customers/hits?search={text}&skip={skip}&take={PageSize}").ConfigureAwait(true);
        if (page.Value is { } found)
        {
            // Ohne Suchtext sind die Treffer schon alle Kunden.
            return (found.Items, found.Total, text.Length == 0 ? found.Total : found.All, false, null);
        }

        var list = await api.GetAsync<List<CustomerDto>>($"api/customers?search={text}").ConfigureAwait(true);
        return list.Value is { } all ? (skip == 0 ? all : [], all.Count, null, false, null) : ([], 0, null, false, list.Error);
    }

    /// <summary>Öffnet eine bestimmte Kundenkarte, z. B. aus dem Kalender.</summary>
    public async Task ShowAsync(Guid customerId)
    {
        var result = await api.GetAsync<CustomerDto>($"api/customers/{customerId}").ConfigureAwait(true);
        if (result.Value is { } customer)
        {
            InsertIntoResults(customer);
            var shown = Results.FirstOrDefault(c => c.Id == customer.Id) ?? customer;
            if (ReferenceEquals(Selected, shown))
            {
                await LoadVisitsAsync(shown).ConfigureAwait(true);
                return;
            }

            Selected = shown;
        }
    }

    /// <summary>Ein anonymisierter Gast kommt nie in die Liste; seine Karte lässt sich trotzdem öffnen.</summary>
    private void InsertIntoResults(CustomerDto customer, bool isNew = false)
    {
        if (customer.DeletedAt is null && Results.All(c => c.Id != customer.Id))
        {
            Results.Insert(0, customer);
            // Sind noch nicht alle Treffer geladen, kann ein vorhandener Gast schon darin gezählt sein.
            CountByHand(isNew || _loaded >= Total ? 1 : 0, isNew ? 1 : 0);
        }
    }

    /// <summary>Gast, dessen Termine die Karte gerade zeigt; null, solange keine geladen sind.</summary>
    private Guid? _visitsOf;

    /// <summary>„Noch keine Termine.“ nur, wenn die Termine geladen sind; ein laufender oder gescheiterter Abruf ist nicht „keine“ (T-395).</summary>
    public bool ShowNoVisits => _visitsOf is not null && Visits.Count == 0;

    /// <summary>Lädt die Termine der offenen Karte neu, z. B. wenn die Seite „Kunden“ wieder gezeigt wird.</summary>
    public Task ReloadVisitsAsync() => LoadVisitsAsync(Selected);

    public async Task LoadVisitsAsync(CustomerDto? customer)
    {
        var version = ++_detailVersion;
        // Ein Neuladen desselben Gasts lässt die geladenen Termine stehen, bis die neuen da sind; ein anderer Gast sieht nichts vom vorigen.
        if (customer?.Id != _visitsOf)
        {
            ClearVisits();
        }

        if (customer is null)
        {
            return;
        }

        var suggestion = LoadSuggestionAsync(customer, version);
        var insights = LoadInsightsAsync(customer, version);
        var flags = LoadFlagsAsync(customer, version);
        var employees = LoadEmployeesAsync();
        var result = await api.GetAsync<List<AppointmentDto>>($"api/customers/{customer.Id}/appointments").ConfigureAwait(true);
        await suggestion.ConfigureAwait(true);
        await insights.ConfigureAwait(true);
        await flags.ConfigureAwait(true);
        await employees.ConfigureAwait(true);
        if (version != _detailVersion || result.Value is null)
        {
            return;
        }

        // Preise in der Währung des jeweiligen Standorts (Schweiz: CHF).
        _currencies ??= (await api.GetAsync<List<LocationDto>>("api/locations").ConfigureAwait(true)).Value?.ToDictionary(l => l.Id, l => l.Currency);
        if (version != _detailVersion)
        {
            return;
        }

        var now = time.GetUtcNow();
        var zone = time.LocalTimeZone;
        var appointments = result.Value;
        Visits.Clear();
        _visitsOf = customer.Id;
        foreach (var a in appointments)
        {
            Visits.Add(a);
        }

        // Die Kennzahlen sind vor der Liste da; Zahl und Hinweis hängen an beiden.
        OnPropertyChanged(nameof(AppointmentTotal));
        OnPropertyChanged(nameof(VisitsCutHint));
        OnPropertyChanged(nameof(ShowNoVisits));
        ShowTimeline(appointments, now, zone);
        ShowVisitGroups();
    }

    private void ClearVisits()
    {
        _visitsOf = null;
        Visits.Clear();
        VisitGroups.Clear();
        _showOlderVisits = false;
        OlderVisitCount = 0;
        NextVisit = null;
        LaterEntries.Clear();
        RecentEntries.Clear();
        NoUpcomingPlanned = false;
        CheckoutAppointment = null;
        OnPropertyChanged(nameof(ShowNoVisits));
    }

    [RelayCommand]
    private void StartNew()
    {
        Selected = null;
        ShowNew = true;
        NewMoreOpen = false;
        // Suchbegriff als Vorschlag für den Namen übernehmen: „Anna Kern“ → Vorname Anna, Nachname Kern; ein einzelnes Wort ist der Nachname.
        var parts = Query.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length > 0 && parts.All(p => p.All(ch => char.IsLetter(ch) || ch == '-')))
        {
            (NewFirstName, NewLastName) = parts.Length > 1 ? (parts[0], parts[1]) : ("", parts[0]);
        }
    }

    [RelayCommand]
    private void CancelNew()
    {
        ShowNew = false;
        ClearNew();
        Matches.Clear();
    }

    /// <summary>Hinweis, der stehen bleibt: nach einer ohne Verbindung vorgemerkten Anlage und nach einem Import mit fehlerhaften Zeilen.</summary>
    [ObservableProperty]
    public partial string? Notice { get; private set; }

    [RelayCommand]
    private Task CreateAsync() => CreateCustomerAsync(thenBook: false);

    /// <summary>„Anlegen und Termin buchen“: legt an und öffnet die Buchung mit dem Gast.</summary>
    [RelayCommand]
    private Task CreateAndBookAsync() => CreateCustomerAsync(thenBook: true);

    private async Task CreateCustomerAsync(bool thenBook)
    {
        Error = null;
        var nameValid = ValidateNewName(focusOnError: true);
        if (!ValidateNewEmail(focusOnError: nameValid) || !nameValid)
        {
            return;
        }

        static string? Blank(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        var result = await api.CreateCustomerAsync(new CustomerInput(NewFirstName.Trim(), NewLastName.Trim(),
            Blank(NewEmail), Blank(NewPhone), null, Blank(NewNote), Salutation: NewSalutation.Value, PreferredName: Blank(NewPreferredName),
            TitlesBefore: Blank(NewTitlesBefore))).ConfigureAwait(true);
        if (result.Value is null)
        {
            Error = result.Error;
            return;
        }

        Notice = result.Queued
            ? T(TextKeys.Keys.Customers.View.Notice, new { inHouseName = result.Value.InHouseName })
            : null;

        ShowNew = false;
        ClearNew();
        Matches.Clear();
        InsertIntoResults(result.Value, isNew: true);
        Selected = result.Value;
        if (thenBook)
        {
            BookRequested?.Invoke(result.Value);
        }
    }

    private string StatusText(AppointmentStatus status) => T(status switch
    {
        AppointmentStatus.Booked => TextKeys.Keys.Customers.VisitStatus.Booked,
        AppointmentStatus.CheckedIn => TextKeys.Keys.Customers.VisitStatus.CheckedIn,
        AppointmentStatus.Completed => TextKeys.Keys.Customers.VisitStatus.Completed,
        AppointmentStatus.NoShow => TextKeys.Keys.Customers.VisitStatus.NoShow,
        _ => TextKeys.Keys.Customers.VisitStatus.Cancelled,
    });
}
