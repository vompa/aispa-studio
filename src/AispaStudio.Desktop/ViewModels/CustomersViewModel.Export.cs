using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Auswahl in der Kundenkarte: Ja, Nein oder nicht gefragt.</summary>
public sealed record ConsentChoice(MarketingConsentState State, string Label)
{
    public static IReadOnlyList<ConsentChoice> For(ITranslator? translator = null)
    {
        var text = translator ?? Translations.German;
        return
        [
            new(MarketingConsentState.Confirmed, text.Translate(TextKeys.Keys.Customers.Consent.Yes)),
            new(MarketingConsentState.Refused, text.Translate(TextKeys.Keys.Customers.Consent.No)),
            new(MarketingConsentState.None, text.Translate(TextKeys.Keys.Customers.Consent.NotAsked)),
        ];
    }

    public override string ToString() => Label;
}

// ---------- Export der Kundenliste, Kontakt als vCard, Werbe-Einwilligung am Empfang (Export/Import, Aufgabe B) ----------
public partial class CustomersViewModel
{
    private ExportViewModel? _export;
    private IReadOnlyList<ConsentChoice>? _consentChoices;

    /// <summary>Der Knopf „Exportieren“ über der Liste: Excel, CSV, Portal-CSV, vCard, für die Leitung dazu die Newsletter-Liste; jeder Eintrag nimmt die aktuelle Suche mit.</summary>
    public ExportViewModel Export => _export ??= new ExportViewModel(api, ExportOptions(), translator: Translator)
    {
        Saved = text => Toast.Show(text),
        Failed = text => Error = text,
    };

    /// <summary>„…“ › „Kontakt als vCard“: die ausgewählte Kundin als eine Datei.</summary>
    public ExportOption VCardOption => ExportOption.For(ExportFormat.Vcf, () => $"api/customers/{Selected?.Id}/vcard", T(TextKeys.Keys.Customers.View.ForLabel));

    private List<ExportOption> ExportOptions()
    {
        var options = new List<ExportOption>
        {
            ExportOption.For(ExportFormat.Xlsx, () => ExportPath("xlsx")),
            ExportOption.For(ExportFormat.Csv, () => ExportPath("csv")),
            ExportOption.For(ExportFormat.Portal, () => ExportPath("portal")),
            ExportOption.For(ExportFormat.Vcf, () => ExportPath("vcf")),
        };
        if (IsLeadership)
        {
            options.Add(ExportOption.For(ExportFormat.Csv, () => $"{ExportPath("csv")}&list=newsletter", T(TextKeys.Keys.Customers.Export.NewsletterList)));
        }

        return options;
    }

    private string ExportPath(string format) => $"api/customers/export?format={format}&search={Uri.EscapeDataString(Query.Trim())}";

    // ---------- Werbe-Einwilligung: Stand aus der bestehenden Einwilligung (ADR 0040), am Empfang als Ja, Nein oder nicht gefragt erfasst ----------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConsentText), nameof(ConsentSectionVisible))]
    public partial MarketingConsentDto? Consent { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditingAny), nameof(ConsentSectionVisible))]
    public partial bool IsEditingConsent { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveConsentCommand))]
    public partial ConsentChoice ConsentChoice { get; set; } = ConsentChoice.For(translator)[2];

    /// <summary>Die Wahl beim Öffnen, abgeleitet aus der gespeicherten Einwilligung; „Speichern“ erst, wenn eine andere gewählt ist.</summary>
    private MarketingConsentState? _savedConsentChoice;

    private bool HasConsentChanges => _savedConsentChoice is not null && ConsentChoice.State != _savedConsentChoice;

    public IReadOnlyList<ConsentChoice> ConsentChoices => _consentChoices ??= ConsentChoice.For(Translator);

    public bool ConsentSectionVisible => Consent is not null || IsEditingConsent;

    /// <summary>
    /// Die Quelle getrennt lesbar, weil sie der Nachweis ist (Art. 7 Abs. 1 DSGVO, ADR 0040): „Ja, am Empfang erfasst am 9.11.2026 von Lena“ gegen „Ja, per Mail bestätigt am …“
    /// oder „Ja, aus dem Import übernommen am …“; dazu „Nein, am Empfang erfasst am …“, „Angefragt am …“, „Widerrufen am …“ oder „Nicht gefragt“.
    /// </summary>
    public string ConsentText => Consent switch
    {
        null => "",
        { State: MarketingConsentState.Confirmed, Source: ReceptionSource } c => ByReception(c, c.ConfirmedAt, TextKeys.Keys.Customers.Consent.YesReception, TextKeys.Keys.Customers.Consent.YesReceptionBy),
        { State: MarketingConsentState.Confirmed, Source: ImportSource } c => T(TextKeys.Keys.Customers.Consent.YesImport, new { date = Day(c.ConfirmedAt) }),
        { State: MarketingConsentState.Confirmed } c => T(TextKeys.Keys.Customers.Consent.YesMail, new { date = Day(c.ConfirmedAt), email = c.Email ?? "" }),
        { State: MarketingConsentState.Refused, Source: ReceptionSource } c => ByReception(c, c.WithdrawnAt, TextKeys.Keys.Customers.Consent.NoReception, TextKeys.Keys.Customers.Consent.NoReceptionBy),
        { State: MarketingConsentState.Refused } c => T(TextKeys.Keys.Customers.Consent.NoSince, new { date = Day(c.WithdrawnAt) }),
        { State: MarketingConsentState.Pending } c => T(TextKeys.Keys.Customers.Consent.Pending, new { date = Day(c.RequestedAt), email = c.Email ?? "" }),
        { State: MarketingConsentState.Withdrawn } c => T(TextKeys.Keys.Customers.Consent.Withdrawn, new { date = Day(c.WithdrawnAt) }),
        _ => T(TextKeys.Keys.Customers.View.ConsentText),
    };

    /// <summary>Quellen wie in der API (<c>MarketingConsents.SourceReception</c> und <c>SourceImport</c>).</summary>
    private const string ReceptionSource = "Rezeption";

    private const string ImportSource = "Import";

    private string ByReception(MarketingConsentDto consent, DateTimeOffset? moment, string key, string keyWithName) => consent.RecordedBy is { Length: > 0 } name
        ? T(keyWithName, new { date = Day(moment), name })
        : T(key, new { date = Day(moment) });

    private string Day(DateTimeOffset? moment) => moment is { } value ? TimeZoneInfo.ConvertTime(value, time.LocalTimeZone).ToString("d.M.yyyy", CultureInfo.InvariantCulture) : "–";

    private async Task LoadConsentAsync(CustomerDto? customer)
    {
        Consent = null;
        if (customer is null)
        {
            return;
        }

        var version = _detailVersion;
        var result = await api.GetAsync<MarketingConsentDto>($"api/customers/{customer.Id}/marketing-consent").ConfigureAwait(true);
        if (version == _detailVersion && Selected?.Id == customer.Id)
        {
            Consent = result.Value;
        }
    }

    [RelayCommand]
    private void EditConsent()
    {
        if (Selected is null)
        {
            return;
        }

        CloseEditors();
        Error = null;
        ConsentChoice = Consent?.State switch
        {
            MarketingConsentState.Confirmed => ConsentChoices[0],
            MarketingConsentState.Refused or MarketingConsentState.Withdrawn => ConsentChoices[1],
            _ => ConsentChoices[2],
        };
        _savedConsentChoice = ConsentChoice.State;
        SaveConsentCommand.NotifyCanExecuteChanged();
        IsEditingConsent = true;
    }

    [RelayCommand]
    private void CancelConsent() => IsEditingConsent = false;

    [RelayCommand(CanExecute = nameof(HasConsentChanges))]
    private async Task SaveConsentAsync()
    {
        if (Selected is not { } customer)
        {
            return;
        }

        if (ConsentChoice.State == MarketingConsentState.Confirmed && Consent?.State != MarketingConsentState.Confirmed && !await ConfirmConsentGivenAsync(customer))
        {
            return;
        }

        var result = await api.PutAsync<MarketingConsentDto>($"api/customers/{customer.Id}/marketing-consent", new MarketingConsentDecision(ConsentChoice.State)).ConfigureAwait(true);
        if (result.Value is not { } consent)
        {
            Error = result.Error ?? T(TextKeys.Keys.Customers.View.Error);
            return;
        }

        Consent = consent;
        IsEditingConsent = false;
        Toast.Show(T(TextKeys.Keys.Customers.View.Show));
    }

    /// <summary>„Ja“ am Empfang ersetzt die Bestätigung per Mail; die Rückfrage hält fest, dass der Gast mündlich oder schriftlich zugestimmt hat (meldungen.md, Dialog).</summary>
    private async Task<bool> ConfirmConsentGivenAsync(CustomerDto customer)
    {
        var address = string.IsNullOrWhiteSpace(customer.Email) ? "" : $" an {customer.Email}";
        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Customers.View.Text5),
            T(TextKeys.Keys.Customers.View.Text6, new { firstName = customer.FirstName, lastName = customer.LastName, address }),
            T(TextKeys.Keys.Customers.Consent.Record), IsDestructive: false)).ConfigureAwait(true);
        return answer.IsConfirmed;
    }
}
