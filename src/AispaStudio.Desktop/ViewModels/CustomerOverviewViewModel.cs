using System.Collections.ObjectModel;
using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Kundenübersicht als Flyout im Termin-Panel (Klick auf Initialen oder Namen im Kopf): wer ist der Gast, wie erreicht man ihn, wie oft war er da,
/// was kommt als Nächstes, was ist zu beachten. Alles aus vorhandenen Endpunkten (Kunde, Kennzahlen, Kennzeichen, Wünsche, Termine); die Kundenkarte
/// und „Bearbeiten“ sind eine Handbreit entfernt. Gesundheitsdaten stehen hier nie.
/// </summary>
public sealed partial class CustomerOverviewViewModel : LocalizedViewModel
{
    private readonly IWorkstationApi _api;
    private readonly Guid _customerId;
    private readonly TimeProvider _time;
    private readonly Func<Task>? _openCard;
    private readonly Action? _edit;
    private int _version;

    public CustomerOverviewViewModel(IWorkstationApi api, Guid customerId, TimeProvider time, Func<Task>? openCard, Action? edit, ITranslator? translator = null)
        : base(translator)
    {
        _api = api;
        _customerId = customerId;
        _time = time;
        _openCard = openCard;
        _edit = edit;
        Copy = new CopyFeedback(time);
    }

    public Guid CustomerId => _customerId;

    /// <summary>Zwischenablage der gerade offenen Ansicht; sie setzt sich beim Anhängen selbst ein (T-031), Tests setzen ein Doppel.</summary>
    public IContactActions? ContactActions { get; set; }

    /// <summary>Kurze Bestätigung neben Telefon und E-Mail (T-031): „Kopiert.“ oder „Nicht kopiert.“.</summary>
    public CopyFeedback Copy { get; }

    [RelayCommand]
    private Task CopyPhoneAsync() => Copy.CopyAsync(ContactActions, Phone);

    [RelayCommand]
    private Task CopyEmailAsync() => Copy.CopyAsync(ContactActions, Email);

    public bool CanOpenCard => _openCard is not null;

    public bool CanEdit => _edit is not null;

    [ObservableProperty]
    public partial bool IsLoading { get; private set; } = true;

    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>Der volle Name (Vorname und Nachname); der Rufname steht in <see cref="PreferredNameText"/>.</summary>
    [ObservableProperty]
    public partial string Name { get; private set; } = "";

    /// <summary>♀/♂ aus der Anrede; null ohne Anrede oder bei „divers“.</summary>
    [ObservableProperty]
    public partial string? SymbolIcon { get; private set; }

    [ObservableProperty]
    public partial string? Pronouns { get; private set; }

    /// <summary>Gültiger Name mit Anrede und Titeln, wie auf Belegen: „Frau Mag. Stefanie Huber, MSc“.</summary>
    [ObservableProperty]
    public partial string? AddressLine { get; private set; }

    /// <summary>„Rufname Steffi“, nur wenn einer eingetragen ist.</summary>
    [ObservableProperty]
    public partial string? PreferredNameText { get; private set; }

    [ObservableProperty]
    public partial string? PostalAddress { get; private set; }

    [ObservableProperty]
    public partial string? Phone { get; private set; }

    [ObservableProperty]
    public partial string? Email { get; private set; }

    /// <summary>„3 Besuche in zwölf Monaten“.</summary>
    [ObservableProperty]
    public partial string? VisitsText { get; private set; }

    /// <summary>„Letzter Besuch 3.10.2026“ bzw. „Noch kein Besuch“.</summary>
    [ObservableProperty]
    public partial string? LastVisitText { get; private set; }

    [ObservableProperty]
    public partial string? Note { get; private set; }

    /// <summary>Wünsche des Gastes in einer Zeile („Druck: kräftig · Duft: Lavendel“).</summary>
    [ObservableProperty]
    public partial string? WishesText { get; private set; }

    /// <summary>Die nächsten drei Termine: „Do. 22.10. 10:00 · Hot-Stone-Massage“.</summary>
    public ObservableCollection<string> Next { get; } = [];

    /// <summary>Kennzeichen wie „Braucht mehr Zeit“, „Nicht bei Lena Huber“.</summary>
    public ObservableCollection<string> Flags { get; } = [];

    /// <summary>Offene Pakete: „Massage 10er-Block: 7 von 10 offen, gültig bis 31.12.2026“.</summary>
    public ObservableCollection<string> Packages { get; } = [];

    public bool HasNext => Next.Count > 0;

    public bool HasFlags => Flags.Count > 0;

    public bool HasPackages => Packages.Count > 0;

    public bool HasPhone => !string.IsNullOrEmpty(Phone);

    public bool HasEmail => !string.IsNullOrEmpty(Email);

    /// <summary>Lädt den Stand neu; beim Öffnen des Flyouts, damit er nie veraltet ist.</summary>
    public async Task LoadAsync()
    {
        var version = ++_version;
        IsLoading = true;
        Error = null;
        var customer = _api.GetAsync<CustomerDto>($"api/customers/{_customerId}");
        var insights = _api.GetAsync<CustomerInsights>($"api/customers/{_customerId}/insights");
        var flags = _api.GetAsync<List<CustomerFlagDto>>($"api/customers/{_customerId}/flags");
        var wishes = _api.GetAsync<CustomerPreferences>($"api/reports/customers/{_customerId}/preferences");
        var appointments = _api.GetAsync<List<AppointmentDto>>($"api/customers/{_customerId}/appointments");
        await Task.WhenAll(customer, insights, flags, wishes, appointments).ConfigureAwait(true);
        if (version != _version)
        {
            return;
        }

        if (customer.Result.Value is not { } c)
        {
            Error = customer.Result.Error ?? T(TextKeys.Keys.Customer.Overview.Error);
            IsLoading = false;
            return;
        }

        Show(c, insights.Result.Value, flags.Result.Value ?? [], wishes.Result.Value, appointments.Result.Value ?? []);
        IsLoading = false;
    }

    private void Show(CustomerDto customer, CustomerInsights? insights, IReadOnlyList<CustomerFlagDto> flags, CustomerPreferences? wishes, IReadOnlyList<AppointmentDto> appointments)
    {
        // Der volle Name steht als Titel, damit man den Gast an der Leiste daneben wiedererkennt; der Rufname steht darunter (Durchsicht, Befund 13a).
        Name = customer.LegalName;
        SymbolIcon = Controls.Icons.Salutation(PersonNames.Symbol(customer.Salutation));
        Pronouns = string.IsNullOrWhiteSpace(customer.Pronouns) ? null : $"({customer.Pronouns.Trim()})";
        AddressLine = PersonNames.AddressLine(customer.Salutation, customer.TitlesBefore, customer.FirstName, customer.LastName, customer.TitlesAfter);
        PreferredNameText = string.IsNullOrWhiteSpace(customer.PreferredName) ? null : T(TextKeys.Keys.Customer.Overview.PreferredName, new { name = customer.PreferredName.Trim() });
        PostalAddress = customer.Address is { } address ? CustomersViewModel.PostalText(address) : null;
        Phone = customer.Phone;
        Email = customer.Email;
        Note = string.IsNullOrWhiteSpace(customer.Note) ? null : customer.Note.Trim();
        OnPropertyChanged(nameof(HasPhone));
        OnPropertyChanged(nameof(HasEmail));

        VisitsText = insights is null ? null : insights.VisitsLastYear == 1 ? T(TextKeys.Keys.Customer.Overview.VisitsText) : T(TextKeys.Keys.Customer.Overview.VisitsText2, new { visitsLastYear = insights.VisitsLastYear });
        LastVisitText = insights is null ? null
            : insights.LastVisit is { } last ? T(TextKeys.Keys.Customer.Overview.LastVisitDate, new { date = last.ToString("d.M.yyyy", CultureInfo.InvariantCulture) }) : T(TextKeys.Keys.Customer.Overview.LastVisitText);
        WishesText = wishes is null ? null : WishLine(wishes, Translator);

        var zone = _time.LocalTimeZone;
        var now = _time.GetUtcNow();
        Replace(Next, appointments
            .Where(a => a.Start > now && a.Status is AppointmentStatus.Booked or AppointmentStatus.CheckedIn)
            .OrderBy(a => a.Start).Take(3)
            .Select(a => $"{DayLayout.ShortDayTime(a.Start, zone)} · {TreatmentText(a, Translator)}"));
        Replace(Flags, flags.Select(f => CustomersViewModel.Title(f, Translator)));
        Replace(Packages, (insights?.Packages ?? []).Where(p => p.UnitsLeft > 0).Select(p => p.ValidUntil is { } until
            ? T(TextKeys.Keys.Customer.Overview.PackageLineValid, new { treatment = p.TreatmentName, left = p.UnitsLeft, total = p.Units, date = until.ToString("d.M.yyyy", CultureInfo.InvariantCulture) })
            : T(TextKeys.Keys.Customer.Overview.PackageLine, new { treatment = p.TreatmentName, left = p.UnitsLeft, total = p.Units })));
        OnPropertyChanged(nameof(HasNext));
        OnPropertyChanged(nameof(HasFlags));
        OnPropertyChanged(nameof(HasPackages));
    }

    /// <summary>Die Behandlung eines Termins in der Karte der buchenden Person; für einen Gast ohne Namen mit „für Gast n“.</summary>
    internal static string TreatmentText(AppointmentDto appointment, ITranslator translator) => appointment.PlaceholderGuest is { } number
        ? translator.Translate(TextKeys.Keys.Appointment.Guest.TreatmentFor, new { treatment = appointment.TreatmentName, number })
        : appointment.TreatmentName;

    private static void Replace(ObservableCollection<string> target, IEnumerable<string> items)
    {
        target.Clear();
        foreach (var item in items)
        {
            target.Add(item);
        }
    }

    internal static string? WishLine(CustomerPreferences p, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        string Line(string key, string value) => texts.Translate(key, new { value });
        var parts = new[]
        {
            p.Pressure is { } pressure ? Line(TextKeys.Keys.Treatment.WishLine.Pressure, pressure) : null,
            p.Scent is { } scent ? Line(TextKeys.Keys.Treatment.WishLine.Scent, scent) : null,
            p.RoomTemperature is { } temperature ? Line(TextKeys.Keys.Customer.Overview.WishRoom, temperature) : null,
            p.Music is { } music ? Line(TextKeys.Keys.Treatment.WishLine.Music, music) : null,
            p.PrefersQuiet == true ? texts.Translate(TextKeys.Keys.Customer.Overview.WishQuiet) : null,
            p.FocusAreas is { } focus ? Line(TextKeys.Keys.Treatment.WishLine.Focus, focus) : null,
            p.AvoidAreas is { } avoid ? Line(TextKeys.Keys.Customer.Overview.WishAvoid, avoid) : null,
            p.Other,
        }.Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
        return parts.Count == 0 ? null : string.Join(" · ", parts);
    }

    [RelayCommand]
    private Task OpenCardAsync() => _openCard?.Invoke() ?? Task.CompletedTask;

    [RelayCommand]
    private void Edit() => _edit?.Invoke();
}
