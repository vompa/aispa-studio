using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.Tests;

/// <summary>Kundenkarte: Rechnungsempfänger und Rabatt ansehen, ändern und entfernen; neue Kundin mit nur einem Namen.</summary>
public sealed class CustomerCardTests
{
    [Fact]
    public async Task Stammdaten_in_der_Kundenkarte_bearbeiten()
    {
        var customer = SpaSample.Customers[0];
        var stub = new StubApi()
            .On("GET /api/customers?search=", SpaSample.Customers.ToList())
            .On($"GET /api/customers/{customer.Id}/appointments", new List<AppointmentDto>())
            .On($"PUT /api/customers/{customer.Id}", customer with { Phone = "+43 660 999", BirthDate = new DateOnly(1985, 3, 14) });
        var customers = new CustomersViewModel(stub.Client(), TimeProvider.System);
        await customers.InitializeAsync();
        customers.Selected = customers.Results[0];

        customers.EditContactCommand.Execute(null);
        Assert.True(customers.IsEditingContact);
        var form = customers.Contact!;
        Assert.Equal(customer.FirstName, form.FirstName);
        // Ohne Namen ist „Speichern“ aktiv; der Klick meldet den Fehler am Feld, setzt den Fokus dorthin und sendet nichts.
        string? focus = null;
        form.FocusRequested += field => focus = field;
        form.FirstName = form.LastName = " ";
        Assert.True(form.SaveCommand.CanExecute(null));
        await form.SaveCommand.ExecuteAsync(null);
        Assert.Equal("Bitte einen Vor- oder Nachnamen eintragen.", form.NameError);
        Assert.Equal(CustomerContactFormViewModel.NameField, focus);
        Assert.DoesNotContain(stub.Calls, c => c.Route.StartsWith("PUT ", StringComparison.Ordinal));
        form.FirstName = customer.FirstName;
        Assert.Null(form.NameError);
        form.Phone = "+43 660 999";
        form.BirthDate = "31.02.1985";
        await form.SaveCommand.ExecuteAsync(null);
        Assert.Equal("Den 31.02.1985 gibt es nicht.", form.BirthDateError);
        Assert.Null(form.Error);
        Assert.True(customers.IsEditingContact);

        // Ein Geburtstag braucht das Jahr (Design-Brief 5.17); ein zweistelliges Jahr liegt nie in der Zukunft.
        form.BirthDate = "14.3.";
        await form.SaveCommand.ExecuteAsync(null);
        Assert.Equal(UiText.DateError(DateInputParser.YearMissingErrorKey), form.BirthDateError);

        form.BirthDate = "14.3.85";
        await form.SaveCommand.ExecuteAsync(null);
        var sent = JsonSerializer.Deserialize<CustomerInput>(stub.Calls.Last(c => c.Route == $"PUT /api/customers/{customer.Id}").Body!, ApiClient.Json)!;

        Assert.Equal(("+43 660 999", new DateOnly(1985, 3, 14), ""), (sent.Phone, sent.BirthDate, sent.LastName));
        Assert.Null(form.Error);
        Assert.False(customers.IsEditingContact);
        Assert.Equal("+43 660 999", customers.Results[0].Phone);
        Assert.Equal("14. März 1985", customers.SelectedBirthday);
    }

    [Fact]
    public async Task Speichern_der_Stammdaten_ist_erst_nach_einer_Aenderung_bedienbar()
    {
        var stub = new StubApi()
            .On("GET /api/customers?search=", SpaSample.Customers.ToList())
            .On($"GET /api/customers/{SpaSample.Customers[0].Id}/appointments", new List<AppointmentDto>());
        var customers = new CustomersViewModel(stub.Client(), TimeProvider.System);
        await customers.InitializeAsync();
        customers.Selected = customers.Results[0];
        customers.EditContactCommand.Execute(null);
        var form = customers.Contact!;

        Assert.False(form.SaveCommand.CanExecute(null));
        form.Phone = "+43 660 999";
        Assert.True(form.SaveCommand.CanExecute(null));
        form.Phone = SpaSample.Customers[0].Phone ?? "";
        Assert.False(form.SaveCommand.CanExecute(null));
    }

    [Fact]
    public async Task Speichern_in_den_Abschnitten_der_Kundenkarte_ist_erst_nach_einer_Aenderung_bedienbar()
    {
        var customer = SpaSample.Customers[0] with
        {
            Billing = new CustomerBilling("Müller Consulting GmbH", "Ringstraße 1\n1010 Wien"),
            Discount = new CustomerDiscount(10m),
            Booking = new CustomerBookingPreferences(SpaSample.Lena.Id, false, [DayOfWeek.Tuesday], new TimeOnly(12, 0)),
        };
        var at = new DateTimeOffset(2026, 11, 9, 9, 0, 0, TimeSpan.Zero);
        var stub = new StubApi()
            .On("GET /api/customers?search=", new List<CustomerDto> { customer })
            .On($"GET /api/customers/{customer.Id}/appointments", new List<AppointmentDto>())
            .On($"GET /api/customers/{customer.Id}/insights", SpaSample.Insights())
            .On($"GET /api/customers/{customer.Id}/marketing-consent", new MarketingConsentDto(MarketingConsentState.Confirmed, null, null, at, at, null, "Rezeption"))
            .On("GET /api/employees", new List<EmployeeDto> { SpaSample.Lena })
            .On($"GET /api/reports/customers/{customer.Id}/preferences", new CustomerPreferences(null, null, null, null, null, null, null, null))
            .On($"PUT /api/reports/customers/{customer.Id}/preferences", new CustomerPreferences("sanft", null, null, null, null, null, null, null))
            .On($"PUT /api/customers/{customer.Id}/booking-preferences", customer with { Booking = customer.Booking! with { Weekdays = [DayOfWeek.Monday, DayOfWeek.Tuesday] } })
            .On($"PUT /api/customers/{customer.Id}/marketing-consent", new MarketingConsentDto(MarketingConsentState.Refused, null, null, at, null, at, "Rezeption"))
            .On($"PUT /api/customers/{customer.Id}/billing", customer with { Billing = customer.Billing! with { VatId = "ATU12345678" } })
            .On($"PUT /api/customers/{customer.Id}/discount", customer with { Discount = new CustomerDiscount(12.5m) });
        var customers = new CustomersViewModel(stub.Client(), TimeProvider.System);
        await customers.InitializeAsync();
        customers.Selected = customers.Results[0];
        await customers.LoadVisitsAsync(customers.Selected);
        await Task.Yield();

        // Je Abschnitt: gesperrt nach dem Öffnen, bedienbar nach einer Änderung, nach dem Speichern und erneutem Öffnen wieder gesperrt.
        async Task<(bool Opened, bool Changed, bool Reopened)> Check(Func<Task> open, Action change, IAsyncRelayCommand save)
        {
            await open();
            var opened = save.CanExecute(null);
            change();
            var changed = save.CanExecute(null);
            await save.ExecuteAsync(null);
            await open();
            return (opened, changed, save.CanExecute(null));
        }

        static Func<Task> Open(IRelayCommand command) => () =>
        {
            command.Execute(null);
            return Task.CompletedTask;
        };

        // Ein Fehler beim Speichern lässt die Änderung und damit „Speichern“ stehen.
        customers.EditReceptionNoteCommand.Execute(null);
        customers.ReceptionNoteDraft = "Mann holt ab";
        await customers.SaveReceptionNoteCommand.ExecuteAsync(null);
        var afterError = (customers.Error is not null, customers.SaveReceptionNoteCommand.CanExecute(null));
        stub.On($"PUT /api/customers/{customer.Id}/reception-note", null, System.Net.HttpStatusCode.NoContent);

        Assert.Equal((true, true), afterError);
        Assert.Equal((false, true, false), await Check(Open(customers.EditReceptionNoteCommand), () => customers.ReceptionNoteDraft = "Kommt mit dem Rad", customers.SaveReceptionNoteCommand));
        Assert.Equal((false, true, false), await Check(Open(customers.EditWishesCommand), () => customers.WishPressure = "sanft", customers.SaveWishesCommand));
        Assert.Equal((false, true, false), await Check(() => customers.EditBookingCommand.ExecuteAsync(null), () => customers.Weekdays[0].IsChecked = true, customers.SaveBookingCommand));
        Assert.Equal((false, true, false), await Check(Open(customers.EditConsentCommand), () => customers.ConsentChoice = customers.ConsentChoices[1], customers.SaveConsentCommand));
        Assert.Equal((false, true, false), await Check(Open(customers.EditBillingCommand), () => customers.BillingVatId = "ATU12345678", customers.SaveBillingCommand));
        Assert.Equal((false, true, false), await Check(() => customers.EditDiscountCommand.ExecuteAsync(null), () => customers.DiscountPercent = "12,5", customers.SaveDiscountCommand));

        // Ein neues Kennzeichen hat keinen gespeicherten Stand: „Kennzeichen setzen“ bleibt bedienbar.
        customers.AddFlagCommand.Execute(null);
        Assert.True(customers.SaveFlagCommand.CanExecute(null));
    }

    [Fact]
    public async Task Rechnungsempfaenger_eintragen_aendern_und_entfernen()
    {
        var customer = SpaSample.Customers[0];
        var billing = new CustomerBilling("Müller Consulting GmbH", "Ringstraße 1\n1010 Wien", "ATU12345678");
        var stub = new StubApi()
            .On("GET /api/customers?search=", SpaSample.Customers.ToList())
            .On($"GET /api/customers/{customer.Id}/appointments", new List<AppointmentDto>())
            .On($"PUT /api/customers/{customer.Id}/billing", customer with { Billing = billing });
        var customers = new CustomersViewModel(stub.Client(), TimeProvider.System);
        await customers.InitializeAsync();
        customers.Selected = customers.Results[0];
        var before = customers.BillingText;

        customers.EditBillingCommand.Execute(null);
        // Ohne Angaben ist „Speichern“ aktiv; der Klick meldet die Fehler an den Feldern, setzt den Fokus ins erste und sendet nichts.
        var canSaveEmpty = customers.SaveBillingCommand.CanExecute(null);
        await customers.SaveBillingCommand.ExecuteAsync(null);
        var emptyErrors = (customers.BillingNameError, customers.BillingAddressError, customers.FocusTarget);
        Assert.DoesNotContain(stub.Calls, c => c.Route.StartsWith("PUT ", StringComparison.Ordinal));
        customers.BillingName = billing.Name;
        Assert.Null(customers.BillingNameError);
        Assert.NotNull(customers.BillingAddressError);
        customers.BillingAddress = billing.Address;
        customers.BillingVatId = " ATU12345678 ";
        await customers.SaveBillingCommand.ExecuteAsync(null);
        var saved = JsonSerializer.Deserialize<CustomerBilling>(stub.Calls.Last(c => c.Route.StartsWith("PUT ", StringComparison.Ordinal)).Body!, ApiClient.Json);

        Assert.Empty(before); // ohne Empfänger kein Abschnitt, nur „…“ → „Rechnungsempfänger“ (Slice 141)
        Assert.True(canSaveEmpty);
        Assert.Equal(("Bitte den Empfänger (Name oder Firma) eintragen.", "Bitte die Anschrift eintragen.", CustomersViewModel.BillingNameField), emptyErrors);
        Assert.Equal(billing, saved);
        Assert.False(customers.IsEditingBilling);
        Assert.Equal("Müller Consulting GmbH\nRingstraße 1\n1010 Wien\nUID ATU12345678", customers.BillingText);
        Assert.Equal(billing, customers.Results[0].Billing);

        customers.EditBillingCommand.Execute(null);
        Assert.Equal(billing.Address, customers.BillingAddress);
        stub.On($"PUT /api/customers/{customer.Id}/billing", customer);
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Cancelled).Answer(ConfirmChoice.Confirmed);
        customers.Dialogs = dialogs;
        await customers.AskRemoveBillingCommand.ExecuteAsync(null);
        Assert.DoesNotContain(stub.Calls.Where(c => c.Route.StartsWith("PUT ", StringComparison.Ordinal)), c => c.Body!.Contains("\"name\":\"\"", StringComparison.Ordinal));
        Assert.Equal("Rechnungsanschrift entfernen?", dialogs.Asked[0].Title);
        dialogs.AssertRules();
        await customers.AskRemoveBillingCommand.ExecuteAsync(null);
        Assert.Equal(new CustomerBilling("", ""), JsonSerializer.Deserialize<CustomerBilling>(stub.Calls.Last(c => c.Route.StartsWith("PUT ", StringComparison.Ordinal)).Body!, ApiClient.Json));
        Assert.Null(customers.Selected!.Billing);
    }

    [Fact]
    public async Task Rabatt_in_Prozent_mit_Geltungsbereich_eintragen_und_entfernen()
    {
        var customer = SpaSample.Customers[0];
        var discount = new CustomerDiscount(12.5m, CustomerDiscountScope.Products);
        var stub = new StubApi()
            .On("GET /api/customers?search=", SpaSample.Customers.ToList())
            .On($"GET /api/customers/{customer.Id}/appointments", new List<AppointmentDto>())
            .On($"PUT /api/customers/{customer.Id}/discount", customer with { Discount = discount });
        var customers = new CustomersViewModel(stub.Client(), TimeProvider.System);
        await customers.InitializeAsync();
        customers.Selected = customers.Results[0];
        var before = customers.DiscountText;

        await customers.EditDiscountCommand.ExecuteAsync(null);
        // Ohne lesbaren Rabatt ist „Speichern“ aktiv; der Klick meldet den Fehler am Feld, setzt den Fokus dorthin und sendet nichts.
        var canSaveEmpty = customers.SaveDiscountCommand.CanExecute(null);
        await customers.SaveDiscountCommand.ExecuteAsync(null);
        var emptyError = (customers.DiscountPercentError, customers.FocusTarget);
        customers.DiscountPercent = "100";
        Assert.Null(customers.DiscountPercentError);
        await customers.SaveDiscountCommand.ExecuteAsync(null);
        var hundredError = customers.DiscountPercentError;
        Assert.DoesNotContain(stub.Calls, c => c.Route.StartsWith("PUT ", StringComparison.Ordinal));
        customers.DiscountPercent = "12,5 %";
        customers.DiscountScope = customers.DiscountScopes.Single(o => o.Scope == CustomerDiscountScope.Products);
        await customers.SaveDiscountCommand.ExecuteAsync(null);
        var saved = JsonSerializer.Deserialize<CustomerDiscount>(stub.Calls.Last(c => c.Route.StartsWith("PUT ", StringComparison.Ordinal)).Body!, ApiClient.Json);

        Assert.Empty(before); // ohne Rabatt kein Abschnitt, nur „…“ → „Stammrabatt“ (Slice 141)
        Assert.True(canSaveEmpty);
        Assert.Equal(("Bitte einen Rabatt zwischen 0,01 und 99,99 % eintragen.", CustomersViewModel.DiscountPercentField), emptyError);
        Assert.Equal("Bitte einen Rabatt zwischen 0,01 und 99,99 % eintragen.", hundredError);
        Assert.Equal(discount, saved);
        Assert.False(customers.IsEditingDiscount);
        Assert.StartsWith("12,5 % nur auf Produkte", customers.DiscountText, StringComparison.Ordinal);

        await customers.EditDiscountCommand.ExecuteAsync(null);
        Assert.Equal("12,5", customers.DiscountPercent);
        stub.On($"PUT /api/customers/{customer.Id}/discount", customer);
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);
        customers.Dialogs = dialogs;
        await customers.AskRemoveDiscountCommand.ExecuteAsync(null);
        Assert.Equal("Stammrabatt entfernen?", dialogs.Asked.Single().Title);
        dialogs.AssertRules();
        Assert.Equal(0m, JsonSerializer.Deserialize<CustomerDiscount>(stub.Calls.Last(c => c.Route.StartsWith("PUT ", StringComparison.Ordinal)).Body!, ApiClient.Json)!.Percent);
        Assert.Null(customers.Selected!.Discount);
    }

    [Fact]
    public async Task Neue_Kundin_ohne_Namen_meldet_den_Fehler_am_Feld_und_sendet_nichts()
    {
        var stub = new StubApi();
        var customers = new CustomersViewModel(stub.Client(), TimeProvider.System);

        Assert.True(customers.CreateCommand.CanExecute(null));
        Assert.True(customers.CreateAndBookCommand.CanExecute(null));
        await customers.CreateCommand.ExecuteAsync(null);

        Assert.Equal("Bitte einen Vor- oder Nachnamen eintragen.", customers.NewNameError);
        Assert.Equal(CustomersViewModel.NewFirstNameField, customers.FocusTarget);
        Assert.Empty(stub.Calls);
        customers.NewLastName = "Huber";
        Assert.Null(customers.NewNameError);
    }

    private static readonly PreferenceChip PackageChip = new("Paket Hot-Stone-Massage: 7 von 10 offen", Tip: "Paket Hot-Stone-Massage: 7 von 10 offen, gültig bis 30.06.2027");

    [Fact]
    public async Task Offene_Gutscheine_und_letzte_Kaeufe_im_Verlauf()
    {
        var customer = SpaSample.Customers[0];
        var insights = SpaSample.Insights() with
        {
            Vouchers = [new(VoucherKind.MultiPurpose, "4F2K", null, 35m, "EUR", new DateOnly(2026, 12, 31)), new(VoucherKind.SinglePurpose, "AB12", "Massage", 21m, "EUR", null)],
            Purchases = [new(new DateOnly(2026, 11, 3), "Massageöl", 2, 24m, "EUR"), new(new DateOnly(2026, 10, 20), "Kerze", 1, 5m, "EUR")],
        };
        var stub = new StubApi()
            .On("GET /api/customers?search=", SpaSample.Customers.ToList())
            .On($"GET /api/customers/{customer.Id}/appointments", new List<AppointmentDto>())
            .On($"GET /api/customers/{customer.Id}/insights", insights);
        var customers = new CustomersViewModel(stub.Client(), TimeProvider.System);
        await customers.InitializeAsync();
        customers.Selected = customers.Results[0];
        await customers.LoadVisitsAsync(customers.Selected);

        // Pakete, Gutscheine und Käufe stehen als Chips; den vollen Wortlaut trägt der Tooltip.
        Assert.Equal(
            [
                PackageChip,
                new PreferenceChip("Gutschein 35,00 €", Tip: "Wertgutschein …4F2K: 35,00 € offen, gültig bis 31.12.2026"),
                new PreferenceChip("Gutschein Massage 21,00 €", Tip: "Massage …AB12: 21,00 € offen"),
                new PreferenceChip("Letzter Kauf: Massageöl 2× · 24,00 €", Tip: "03.11.2026 · Massageöl 2× · 24,00 €\n20.10.2026 · Kerze · 5,00 €"),
            ],
            customers.SideChips);

        // Ohne das Recht zu buchen liefert die API nichts: nur das Paket bleibt.
        stub.On($"GET /api/customers/{customer.Id}/insights", SpaSample.Insights());
        await customers.LoadVisitsAsync(customers.Selected);
        Assert.Equal([PackageChip], customers.SideChips);
    }

    [Fact]
    public async Task Kennzahlen_Sterne_Wuensche_und_Rezeptionsvermerk()
    {
        var customer = SpaSample.Customers[0];
        var stub = new StubApi()
            .On("GET /api/customers?search=", SpaSample.Customers.ToList())
            .On($"GET /api/customers/{customer.Id}/appointments", new List<AppointmentDto>())
            .On($"GET /api/customers/{customer.Id}/insights", SpaSample.Insights(finance: true))
            .On($"GET /api/reports/customers/{customer.Id}/preferences", new CustomerPreferences(null, null, null, null, null, null, null, null))
            .On($"PUT /api/customers/{customer.Id}/reception-note", null, System.Net.HttpStatusCode.NoContent)
            .On($"PUT /api/reports/customers/{customer.Id}/preferences", new CustomerPreferences("sanft", null, null, null, true, null, null, null));
        var customers = new CustomersViewModel(stub.Client(), TimeProvider.System);
        await customers.InitializeAsync();
        customers.Selected = customers.Results[0];
        await customers.LoadVisitsAsync(customers.Selected);

        Assert.Equal("★★", customers.StarsGlyph);
        Assert.Equal(("★★ Stammgast", "Stammgast, 2 Sterne"), (customers.StarsChipText, customers.StarsName));
        Assert.Equal(CustomersViewModel.Stats(SpaSample.Insights(finance: true), DateOnly.FromDateTime(DateTime.Now)), customers.StatsLine);
        Assert.Contains("845,00 € Umsatz in 12 Monaten (1.602,00 € gesamt)", customers.StatsLine, StringComparison.Ordinal);
        Assert.Equal("1× nicht erschienen · 1 späte Absage", customers.StatsWarning);
        Assert.Equal("Nicht erschienen: 10.07.2026\nSpäte Absagen: 02.03.2026", customers.StatsWarningTip);
        Assert.Equal([PackageChip], customers.SideChips);
        // „Je Person“ geht im Verlauf auf: jeder Termin nennt die Person.
        Assert.Empty(customers.WishChips);
        Assert.True(customers.MissingWishes);

        customers.EditReceptionNoteCommand.Execute(null);
        Assert.Equal(SpaSample.Insights().ReceptionNote, customers.ReceptionNoteDraft);
        customers.ReceptionNoteDraft = "Kommt mit dem Rad; schwanger";
        Assert.Contains("„schwanger“", customers.ReceptionNoteWarning, StringComparison.Ordinal);
        customers.ReceptionNoteDraft = " Mann holt ab ";
        Assert.Null(customers.ReceptionNoteWarning);
        await customers.SaveReceptionNoteCommand.ExecuteAsync(null);
        Assert.Equal(new CustomerReceptionNoteInput("Mann holt ab"),
            JsonSerializer.Deserialize<CustomerReceptionNoteInput>(stub.Calls.Last(c => c.Route.StartsWith("PUT ", StringComparison.Ordinal)).Body!, ApiClient.Json));
        Assert.Equal(("Mann holt ab", false), (customers.ReceptionNoteText, customers.IsEditingReceptionNote));

        customers.EditWishesCommand.Execute(null);
        customers.WishPressure = "sanft";
        customers.WishQuiet = true;
        customers.WishOther = "Allergie gegen Mandelöl";
        Assert.NotNull(customers.WishesWarning);
        customers.WishOther = "";
        await customers.SaveWishesCommand.ExecuteAsync(null);
        var wishes = JsonSerializer.Deserialize<CustomerPreferences>(stub.Calls.Last(c => c.Route.StartsWith("PUT ", StringComparison.Ordinal)).Body!, ApiClient.Json);
        Assert.Equal(new CustomerPreferences("sanft", null, null, null, true, null, null, null), wishes);
        Assert.Equal(["Druck: sanft", "Gespräch: wenig"], customers.WishChips.Select(c => c.Text));
    }

    [Fact]
    public void Gesundheitswoerter_werden_erkannt_alltaegliches_nicht()
    {
        Assert.Equal("Nussallergie", HealthWords.Find("Nussallergie, sonst alles gut"));
        Assert.Equal("Schwangerschaft", HealthWords.Find("Schwangerschaft 5. Monat"));
        Assert.Null(HealthWords.Find("mag Lavendel, wenig Gespräch, zahlt mit Karte"));
        Assert.Null(HealthWords.Find(null));
    }

    [Fact]
    public async Task Kennzeichen_nach_Rolle_anbieten_setzen_und_aufheben()
    {
        var customer = SpaSample.Customers[0];
        var mine = new CustomerFlagDto(Guid.NewGuid(), CustomerFlagKind.NotWithMe, SpaSample.Lena.Id, SpaSample.Lena.DisplayName, null, new DateOnly(2026, 10, 3), true);
        var stop = new CustomerFlagDto(Guid.NewGuid(), CustomerFlagKind.DoNotBook, null, null, "Zweimal nicht erschienen", new DateOnly(2026, 10, 19), false);
        var stub = new StubApi()
            .On("GET /api/customers?search=", SpaSample.Customers.ToList())
            .On($"GET /api/customers/{customer.Id}/appointments", new List<AppointmentDto>())
            .On($"GET /api/customers/{customer.Id}/flags", new List<CustomerFlagDto> { stop })
            .On($"POST /api/customers/{customer.Id}/flags", new List<CustomerFlagDto> { mine, stop })
            .On($"DELETE /api/customers/{customer.Id}/flags/{mine.Id}", new List<CustomerFlagDto> { stop });
        var therapist = new CurrentUser("u2", "lena@aispa.test", "Lena Huber", 1, null, SpaSample.Lena.Id, [AccessRight.ViewCalendar, AccessRight.ChangeStatus]);
        var customers = new CustomersViewModel(stub.Client(), TimeProvider.System) { User = therapist };
        await customers.InitializeAsync();
        customers.Selected = customers.Results[0];
        await customers.LoadVisitsAsync(customers.Selected);

        var row = Assert.Single(customers.Flags);
        Assert.Equal(("Nicht mehr buchen", "Grund: Zweimal nicht erschienen · seit 19.10.2026", false), (row.Title, row.Reason, row.MayRemove));

        customers.AddFlagCommand.Execute(null);
        Assert.Equal([CustomerFlagKind.NotWithMe], customers.FlagChoices.Select(c => c.Kind));
        Assert.Contains("Lena Huber", customers.FlagHint, StringComparison.Ordinal);
        await customers.SaveFlagCommand.ExecuteAsync(null);
        var sent = JsonSerializer.Deserialize<CustomerFlagInput>(stub.Calls.Last(c => c.Route.StartsWith("POST ", StringComparison.Ordinal)).Body!, ApiClient.Json);
        Assert.Equal(new CustomerFlagInput(CustomerFlagKind.NotWithMe), sent);
        Assert.Equal(["Nicht bei Lena Huber", "Nicht mehr buchen"], customers.Flags.Select(f => f.Title));

        await customers.RemoveFlagCommand.ExecuteAsync(customers.Flags[0]);
        Assert.Single(customers.Flags);

        // Die Leitung bekommt alle Kennzeichen; „Nicht mehr buchen“ braucht einen Grund.
        var manager = therapist with { EmployeeId = null, Rights = [AccessRight.ViewCalendar, AccessRight.Book, AccessRight.ManageLocation] };
        var lead = new CustomersViewModel(stub.Client(), TimeProvider.System) { User = manager };
        lead.AddFlagCommand.Execute(null);
        Assert.Equal([CustomerFlagKind.MoreTime, CustomerFlagKind.InformManagement, CustomerFlagKind.DoNotBook], lead.FlagChoices.Select(c => c.Kind));
        lead.NewFlag = lead.FlagChoices[^1];
        // Ohne Grund ist „Kennzeichen setzen“ aktiv; der Klick meldet den Fehler am Feld, setzt den Fokus dorthin und sendet nichts.
        Assert.True(lead.SaveFlagCommand.CanExecute(null));
        var posts = stub.Calls.Count(c => c.Route.StartsWith("POST ", StringComparison.Ordinal));
        await lead.SaveFlagCommand.ExecuteAsync(null);
        Assert.Equal("Bitte einen Grund eintragen.", lead.FlagReasonError);
        Assert.Equal(CustomersViewModel.FlagReasonField, lead.FocusTarget);
        Assert.Equal(posts, stub.Calls.Count(c => c.Route.StartsWith("POST ", StringComparison.Ordinal)));
        lead.NewFlagReason = "offene Rechnungen";
        Assert.Null(lead.FlagReasonError);
    }

    [Fact]
    public async Task Kennzeichen_Vorschlaege_uebernehmen_und_verwerfen()
    {
        var customer = SpaSample.Customers[0];
        var flag = new CustomerFlagDto(Guid.NewGuid(), CustomerFlagKind.MoreTime, null, null, "In den letzten 12 Monaten 2-mal mindestens 10 Minuten zu spät gekommen.",
            new DateOnly(2026, 10, 19), true);
        var stub = new StubApi()
            .On("GET /api/customers?search=", SpaSample.Customers.ToList())
            .On($"GET /api/customers/{customer.Id}/appointments", new List<AppointmentDto>())
            .On($"GET /api/customers/{customer.Id}/flags", new List<CustomerFlagDto>())
            .On($"GET /api/customers/{customer.Id}/flags/suggestions", new List<CustomerFlagSuggestion>
            {
                new(CustomerFlagKind.MoreTime, "In den letzten 12 Monaten 2-mal mindestens 10 Minuten zu spät gekommen."),
                new(CustomerFlagKind.InformManagement, "In den letzten 12 Monaten 2-mal nicht erschienen."),
            })
            .On($"POST /api/customers/{customer.Id}/flags", new List<CustomerFlagDto> { flag })
            .On($"POST /api/customers/{customer.Id}/flags/suggestions/InformManagement/dismiss", null, System.Net.HttpStatusCode.NoContent);
        var lead = new CurrentUser("u1", "leitung@aispa.test", "Lea Leitung", 1, null, null, [AccessRight.ViewCalendar, AccessRight.Book, AccessRight.ManageLocation]);
        var customers = new CustomersViewModel(stub.Client(), TimeProvider.System) { User = lead };
        await customers.InitializeAsync();
        customers.Selected = customers.Results[0];
        await customers.LoadVisitsAsync(customers.Selected);

        Assert.Equal(["Vorschlag: Braucht mehr Zeit", "Vorschlag: Leitung informieren"], customers.FlagSuggestions.Select(s => s.Heading));
        Assert.True(customers.FlagsSectionVisible);
        Assert.Empty(customers.Flags);

        await customers.AcceptFlagSuggestionCommand.ExecuteAsync(customers.FlagSuggestions[0]);
        var sent = JsonSerializer.Deserialize<CustomerFlagInput>(stub.Calls.Last(c => c.Route == $"POST /api/customers/{customer.Id}/flags").Body!, ApiClient.Json);
        Assert.Equal(new CustomerFlagInput(CustomerFlagKind.MoreTime, null, "In den letzten 12 Monaten 2-mal mindestens 10 Minuten zu spät gekommen."), sent);
        Assert.Equal(["Braucht mehr Zeit"], customers.Flags.Select(f => f.Title));

        await customers.DismissFlagSuggestionCommand.ExecuteAsync(Assert.Single(customers.FlagSuggestions));
        Assert.Contains(stub.Calls, c => c.Route == $"POST /api/customers/{customer.Id}/flags/suggestions/InformManagement/dismiss");
        Assert.Empty(customers.FlagSuggestions);
        Assert.Null(customers.Error);
    }

    [Fact]
    public async Task Die_Kundenkarte_nennt_neben_dem_Geburtsdatum_Alter_und_den_naechsten_Geburtstag()
    {
        var customer = SpaSample.Customers[0] with { BirthDate = new DateOnly(1981, 3, 13) };
        var insights = new CustomerInsights(3, 2, null, null, 1, "Stammgast", [], [], [], null, [], false, null, Birthday: new GuestBirthday(new(2027, 3, 13), 12, 46, 45));
        var stub = new StubApi()
            .On("GET /api/customers?search=", new List<CustomerDto> { customer })
            .On($"GET /api/customers/{customer.Id}/appointments", new List<AppointmentDto>())
            .On($"GET /api/customers/{customer.Id}/insights", insights);
        var customers = new CustomersViewModel(stub.Client(), TimeProvider.System);
        await customers.InitializeAsync();

        Assert.Null(customers.BirthdayInfo);
        customers.Selected = customers.Results[0];
        for (var wait = 0; wait < 100 && customers.BirthdayInfo is null; wait++)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }


        Assert.Equal("13. März 1981", customers.SelectedBirthday);
        Assert.Equal("45 Jahre · Nächster Geburtstag in 12 Tagen", customers.BirthdayInfo);
    }

    [Theory]
    [InlineData(250, 250, true)]
    [InlineData(null, 3, false)] // ältere gespeicherte Antwort ohne das Feld
    [InlineData(0, 3, false)] // offline: der Server kennt die vorgemerkten Termine noch nicht
    public async Task Alle_Termine_nennt_die_wahre_Zahl_und_sagt_wenn_die_Liste_gekuerzt_ist(int? onServer, int total, bool cut)
    {
        var customer = SpaSample.Customers[0];
        var start = new DateTimeOffset(2026, 3, 2, 10, 0, 0, TimeSpan.Zero);
        var appointments = Enumerable.Range(0, 3).Select(i => new AppointmentDto(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Massage", customer.Id,
            customer.InHouseName, Guid.NewGuid(), Guid.NewGuid(), null, start.AddDays(-i), start.AddDays(-i).AddHours(1), start.AddDays(-i), start.AddDays(-i).AddHours(1),
            AppointmentStatus.Completed, 79m, null, start)).ToList();
        var stub = new StubApi()
            .On("GET /api/customers?search=", new List<CustomerDto> { customer })
            .On($"GET /api/customers/{customer.Id}/appointments", appointments)
            .On($"GET /api/customers/{customer.Id}/insights", new CustomerInsights(3, 3, null, null, 0, "", [], [], [], null, [], false, null, AppointmentCount: onServer));
        var customers = new CustomersViewModel(stub.Client(), TimeProvider.System);
        await customers.InitializeAsync();
        customers.Selected = customers.Results[0];
        await customers.LoadVisitsAsync(customers.Selected);

        Assert.Equal(total, customers.AppointmentTotal);
        Assert.Null(customers.VisitsCutHint);
        customers.ToggleAllVisitsCommand.Execute(null);
        Assert.Equal(cut ? "Gezeigt werden die letzten 3." : null, customers.VisitsCutHint);
    }

    [Fact]
    public void Kennzeichen_stehen_im_Kalender_und_in_der_Hover_Karte()
    {
        var guest = new CalendarGuest(Guid.NewGuid(), 4, 4, 0, null, null,
            Flags: [CustomerFlagKind.MoreTime, CustomerFlagKind.InformManagement, CustomerFlagKind.DoNotBook]);
        var flags = DayLayout.Flags(guest);

        Assert.Equal(["+10", "L", "STOP", "★"], flags.Select(f => f.Symbol));
        Assert.True(flags.Single(f => f.Symbol == "STOP").IsNote);
        Assert.False(flags.Single(f => f.Symbol == "+10").IsNote);
    }

    [Fact]
    public async Task Daten_als_Datei_laedt_den_Export_der_API_speichert_ihn_und_meldet_den_Dateinamen()
    {
        var customer = SpaSample.Customers[0];
        var stub = new StubApi()
            .On("GET /api/customers?search=", SpaSample.Customers.ToList())
            .On($"GET /api/customers/{customer.Id}/appointments", new List<AppointmentDto>())
            .OnFile($"GET /api/customers/{customer.Id}/export", [0x7B, 0x7D], "Daten-Eva-Muster.json", "application/json");
        var customers = new CustomersViewModel(stub.Client(), TimeProvider.System);
        await customers.InitializeAsync();
        customers.Selected = customers.Results[0];
        var saver = new RecordingFileSaver();
        customers.Export.Files = saver;

        await customers.SaveDataExportCommand.ExecuteAsync(null);

        Assert.Equal("Daten-Eva-Muster.json", saver.SavedName);
        Assert.Equal("Gespeichert: Daten-Eva-Muster.json", customers.DataAccessMessage);
    }

    private sealed class RecordingFileSaver : IFileSaver
    {
        public string? SavedName { get; private set; }

        public Task<bool> SaveAsync(string suggestedName, string typeName, IReadOnlyList<string> patterns, byte[] content)
        {
            SavedName = suggestedName;
            return Task.FromResult(true);
        }
    }

    [Fact]
    public async Task Auskunft_als_PDF_oeffnet_den_Knopfblock_ohne_Senden_speichert_mit_dem_Namen_der_API_und_schliesst_beim_Wechsel_der_Kundin()
    {
        var customer = SpaSample.Customers[0];
        var stub = new StubApi()
            .On("GET /api/customers?search=", SpaSample.Customers.ToList())
            .On($"GET /api/customers/{customer.Id}/appointments", new List<AppointmentDto>())
            .OnFile($"GET /api/customers/{customer.Id}/history/pdf", [0x25, 0x50, 0x44, 0x46], "Auskunft-Eva-Muster.pdf");
        var customers = new CustomersViewModel(stub.Client(), TimeProvider.System);
        await customers.InitializeAsync();
        customers.Selected = customers.Results[0];
        Assert.False(customers.IsDataAccessOpen);

        customers.ToggleDataAccessCommand.Execute(null);
        var saver = new RecordingFileSaver();
        customers.DataAccessDocument!.Files = saver;
        await customers.DataAccessDocument.SaveCommand.ExecuteAsync(null);

        Assert.True(customers.IsDataAccessOpen);
        Assert.False(customers.DataAccessDocument.HasSend);
        Assert.Equal($"api/customers/{customer.Id}/history/pdf", customers.DataAccessDocument.Source.PdfPath);
        Assert.Equal("Auskunft-Eva-Muster.pdf", saver.SavedName);
        Assert.Equal("Gespeichert: Auskunft-Eva-Muster.pdf", customers.DataAccessMessage);

        customers.Selected = customers.Results[1];
        Assert.False(customers.IsDataAccessOpen);
        Assert.Null(customers.DataAccessMessage);
    }

    [Fact]
    public async Task Ein_Termin_fuer_einen_Gast_ohne_Namen_ist_in_Kundenkarte_und_Uebersicht_gekennzeichnet()
    {
        var customer = SpaSample.Customers[0];
        // Fest in Zukunft und Vergangenheit, damit der Test nicht von der Uhr abhängt.
        AppointmentDto At(int year, int hour, int? guest) =>
            TestData.Appointment(hour, TestData.Anna) with { Start = new(year, 3, 1, hour, 0, 0, TimeSpan.Zero), PlaceholderGuest = guest };
        var stub = new StubApi()
            .On("GET /api/customers?search=", SpaSample.Customers.ToList())
            .On($"GET /api/customers/{customer.Id}", customer)
            .On($"GET /api/customers/{customer.Id}/appointments",
                new List<AppointmentDto> { At(2099, 12, null), At(2099, 11, 2), At(2099, 10, 1), At(2020, 10, 3) });
        var customers = new CustomersViewModel(stub.Client(), TimeProvider.System);
        await customers.InitializeAsync();
        customers.Selected = customers.Results[0];
        await customers.LoadVisitsAsync(customers.Selected);
        var overview = new CustomerOverviewViewModel(stub.Client(), customer.Id, TimeProvider.System, null, null);
        await overview.LoadAsync();

        Assert.Equal(["Massage · für Gast 1", "Massage · für Gast 2", "Massage", "Massage · für Gast 3"],
            customers.VisitGroups.SelectMany(g => g.Visits).Select(v => v.Treatment));
        Assert.Equal("Massage · für Gast 1", customers.NextVisit!.Text);
        Assert.Equal(["Massage · für Gast 2", "Massage"], customers.LaterEntries.Select(e => e.Text));
        Assert.Equal("Massage · für Gast 3", Assert.Single(customers.RecentEntries).Text);
        Assert.Equal(["Massage · für Gast 1", "Massage · für Gast 2", "Massage"], overview.Next.Select(line => line[(line.IndexOf(" · ", StringComparison.Ordinal) + 3)..]));
    }

    [Fact]
    public async Task Die_Karte_der_Auskunft_nennt_bei_Sitz_in_der_Schweiz_Art_25_DSG()
    {
        var customer = SpaSample.Customers[0];
        var stub = new StubApi()
            .On("GET /api/customers?search=", SpaSample.Customers.ToList())
            .On($"GET /api/customers/{customer.Id}/appointments", new List<AppointmentDto>())
            .On("GET /api/tenant", new TenantDto(Guid.NewGuid(), "Day-Spa Zürich", "CH", CompanyProfile.Empty, "Art. 25 DSG"));
        var customers = new CustomersViewModel(stub.Client(), TimeProvider.System);
        await customers.InitializeAsync();
        customers.Selected = customers.Results[0];

        await customers.ToggleDataAccessCommand.ExecuteAsync(null);

        Assert.Contains("(Art. 25 DSG)", customers.DataAccessNotice, StringComparison.Ordinal);
        Assert.DoesNotContain("DSGVO", customers.DataAccessNotice, StringComparison.Ordinal);
    }
}
