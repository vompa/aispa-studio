using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;

namespace AispaStudio.Desktop.ViewModels;

// ---------- Abschnitt „Kunde“ im Termin-Panel (Runde 5, Ä34) ----------
public partial class AppointmentViewModel
{
    private CustomerSectionViewModel? _customerSection;

    /// <summary>„Geburtstag heute · 42“ oder, drei Tage davor und danach, „Geburtstag am 25.10.“ (Ä45); der Server rechnet, <see cref="BirthdayText"/> setzt den Text.</summary>
    public string? Birthday { get; init; }

    public bool HasBirthday => Birthday is not null;

    /// <summary>Land des Standorts: seine Landesvorwahl ergänzt eine nationale Nummer für den WhatsApp-Link.</summary>
    public FiscalCountry DefaultCountry { get; init; } = FiscalCountry.AT;

    /// <summary>Öffnet einen anderen Termin des Gastes („Zuletzt“): der Kalender springt zu seinem Tag, markiert ihn und zeigt sein Panel (Id und Beginn).</summary>
    public Action<Guid, DateTimeOffset>? OpenOtherAppointment { get; init; }

    /// <summary>Kurze Rückmeldung unten im Kalender („Kopiert“).</summary>
    public Action<string>? ShowToast { get; init; }

    /// <summary>Öffnen von Links und Kopieren; das Fenster setzt es am Kalender, das Panel fragt es erst beim Klick ab.</summary>
    public Func<IContactActions?> ContactActions { get; init; } = () => null;

    /// <summary>
    /// Der Abschnitt „Kunde“; ein Gast ohne Namen hat keinen. Er lädt beim ersten Zeigen und nicht schon beim Bauen des Panels, damit jeder Klick auf einen
    /// Termin nur lädt, was die Ansicht auch zeigt.
    /// </summary>
    public CustomerSectionViewModel? CustomerSection
    {
        get
        {
            if (IsPlaceholder)
            {
                return null;
            }

            if (_customerSection is null)
            {
                _customerSection = new CustomerSectionViewModel(Api, Appointment.CustomerId, Title, DefaultCountry, Zone, Time, CanShowCustomer ? ShowCustomerAsync : null,
                    OpenOtherAppointment, ShowToast, ContactActions, Translator);
                _ = _customerSection.LoadAsync();
            }

            return _customerSection;
        }
    }

    /// <summary>Breit klappt „Kunde“ und „Verlauf“ auf, normal zu (T-345); dazwischen klappt der Nutzer selbst.</summary>
    public void ShowWide(bool wide) => OpenSections(wide, wide);

    /// <summary>Derselbe Termin neu aufgebaut (Live-Änderung, Konflikt): Kunde und Verlauf stehen auf oder zu wie zuvor.</summary>
    public void KeepSections(AppointmentViewModel previous) => OpenSections(previous._customerSection?.IsOpen == true, previous._historySection?.IsOpen == true);

    /// <summary>Zuklappen legt keinen Abschnitt an: der Kunde lädt erst beim Zeigen.</summary>
    private void OpenSections(bool customer, bool history)
    {
        if ((customer ? CustomerSection : _customerSection) is { } customerSection)
        {
            customerSection.IsOpen = customer;
        }

        if ((history ? HistorySection : _historySection) is { } historySection)
        {
            historySection.IsOpen = history;
        }
    }
}
