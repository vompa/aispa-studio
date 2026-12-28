using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Sprache der Bestätigungsmail an den Gast.</summary>
public sealed record ConsentLanguage(string Code, string Name)
{
    public static IReadOnlyList<ConsentLanguage> For(ITranslator? translator = null)
    {
        var text = translator ?? Translations.German;
        return
        [
            new("de", text.Translate(TextKeys.Keys.Appointment.ConsentLanguage.German)), new("en", text.Translate(TextKeys.Keys.Appointment.ConsentLanguage.English)),
            new("fr", text.Translate(TextKeys.Keys.Appointment.ConsentLanguage.French)), new("it", text.Translate(TextKeys.Keys.Appointment.ConsentLanguage.Italian)),
        ];
    }
}

// ---------- Einwilligung für Wiederbuchungs-Hinweise (Ä292) ----------
public partial class AppointmentViewModel
{
    private string ConsentPath => $"api/customers/{Appointment.CustomerId}/marketing-consent";

    /// <summary>Stand der Einwilligung des Gastes; leer, solange er nicht geladen ist.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasConsent), nameof(ConsentText), nameof(CanRequestConsent), nameof(CanWithdrawConsent))]
    public partial MarketingConsentDto? Consent { get; private set; }

    public ConsentLanguage ConsentMailLanguage
    {
        get;
        set => SetChoice(ref field, value);
    } = ConsentLanguage.For(translator)[0];

    private IReadOnlyList<ConsentLanguage>? _consentLanguages;

    public IReadOnlyList<ConsentLanguage> ConsentLanguages => CachedChoices(ref _consentLanguages, ConsentLanguage.For);

    private void RenewConsentLanguages()
    {
        var mail = PositionOf(_consentLanguages, ConsentMailLanguage);
        var anamnesis = PositionOf(_consentLanguages, AnamnesisLanguage);
        _consentLanguages = null;
        OnPropertyChanged(nameof(ConsentLanguages));
        ConsentMailLanguage = ConsentLanguages[mail];
        AnamnesisLanguage = ConsentLanguages[anamnesis];
    }

    public bool HasConsent => Consent is not null;

    /// <summary>Anfragen und Widerrufen brauchen das Recht zum Buchen; der Server prüft es ebenso.</summary>
    public bool CanRequestConsent => MayBook && Consent is { State: not MarketingConsentState.Confirmed };

    public bool CanWithdrawConsent => MayBook && Consent is { State: MarketingConsentState.Confirmed or MarketingConsentState.Pending };

    public string ConsentText => Consent switch
    {
        null => "",
        { State: MarketingConsentState.Confirmed } c => T(TextKeys.Keys.Appointment.Consent.Confirmed, new { date = Day(c.ConfirmedAt), email = c.Email }),
        { State: MarketingConsentState.Pending } c => T(TextKeys.Keys.Appointment.Consent.Pending, new { date = Day(c.RequestedAt), email = c.Email }),
        { State: MarketingConsentState.Withdrawn } c => T(TextKeys.Keys.Appointment.Consent.Withdrawn, new { date = Day(c.WithdrawnAt) }),
        { State: MarketingConsentState.Refused } c => T(TextKeys.Keys.Appointment.Consent.Refused, new { date = Day(c.WithdrawnAt) }),
        _ => T(TextKeys.Keys.Appointment.View.ConsentText),
    };

    private string Day(DateTimeOffset? moment) => moment is { } value ? DisplayFormats.Current.Date(DayLayout.Local(value, Zone)) : "";

    /// <summary>Lädt den Stand; bei einem Fehler und bei einem Gast ohne Namen zeigt das Panel die Karte nicht.</summary>
    public async Task LoadConsentAsync()
    {
        // Der Termin ohne Namen läuft auf die buchende Person: ihre Einwilligung gehört nicht hierher.
        if (IsPlaceholder)
        {
            return;
        }

        Consent = (await Api.GetAsync<MarketingConsentDto>(ConsentPath).ConfigureAwait(true)).Value;
    }

    /// <summary>Fragt den Gast per Mail um Einwilligung (Double-Opt-in); der neue Stand kommt aus der Antwort.</summary>
    [RelayCommand]
    private async Task RequestConsentAsync()
    {
        var result = await Api.PostAsync<MarketingConsentDto>(ConsentPath, new MarketingConsentRequest(ConsentMailLanguage.Code)).ConfigureAwait(true);
        if (result.Value is not { } consent)
        {
            ShowFailure(T(TextKeys.Keys.Appointment.Consent.NotRequested), result.Error);
            return;
        }

        Consent = consent;
        ShowToast?.Invoke(consent.State == MarketingConsentState.Confirmed ? T(TextKeys.Keys.Appointment.Consent.AlreadyGiven) : T(TextKeys.Keys.Appointment.Consent.MailSent));
    }

    /// <summary>Widerruf, wenn der Gast am Empfang sagt, er möchte keine Erinnerungen mehr.</summary>
    [RelayCommand]
    private async Task WithdrawConsentAsync()
    {
        var result = await Api.DeleteAsync<MarketingConsentDto>(ConsentPath).ConfigureAwait(true);
        if (result.Value is not { } consent)
        {
            ShowFailure(T(TextKeys.Keys.Appointment.Consent.NotWithdrawn), result.Error);
            return;
        }

        Consent = consent;
        ShowToast?.Invoke(T(TextKeys.Keys.Appointment.Consent.WithdrawnToast));
    }
}
