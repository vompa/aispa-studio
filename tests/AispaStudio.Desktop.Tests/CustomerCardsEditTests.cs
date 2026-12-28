using System.Collections.Specialized;
using System.Net;
using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Kundenkarten nach R01 Slice 15: auch bei langsamer Antwort des Servers bleibt höchstens eine Karte im Bearbeiten-Zustand,
/// der spätere Klick gewinnt.
/// </summary>
public sealed class CustomerCardsEditTests
{
    /// <summary>Hält die Antwort auf eine Route zurück, bis der Test sie freigibt.</summary>
    private sealed class HeldRoute(StubApi inner, string route) : DelegatingHandler(inner)
    {
        private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Release() => _release.SetResult();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if ($"{request.Method} {request.RequestUri!.PathAndQuery}" == route)
            {
                await _release.Task.WaitAsync(cancellationToken);
            }

            return await base.SendAsync(request, cancellationToken);
        }
    }

    private static readonly CustomerDto Customer = SpaSample.Customers[0];

    private static StubApi Api() => new StubApi()
        .On("GET /api/customers?search=", SpaSample.Customers.ToList())
        .On($"GET /api/customers/{Customer.Id}/appointments", new List<AppointmentDto>())
        .On("GET /api/employees", new List<EmployeeDto> { SpaSample.Marco, SpaSample.Lena })
        .On($"GET /api/reports/customers/{Customer.Id}/preferences", new CustomerPreferences(null, null, null, null, null, null, null, null))
        .On("GET /api/pos/settings", new PosSettingsDto(10m, false))
        .On("GET /api/pos/approvers", new List<QuickSwitchPerson>())
        .On($"GET /api/customers/{Customer.Id}/booking-preferences/suggestion", new CustomerPreferenceSuggestion(
            5, SpaSample.Lena.Id, SpaSample.Lena.DisplayName, 4, DayOfWeek.Tuesday, 4, new TimeOnly(12, 0), new TimeOnly(17, 0),
            "4 von 5 Besuchen bei Lena Huber · meist Dienstag · meist nachmittags"));

    private static async Task<CustomersViewModel> SelectedCustomer(HttpMessageHandler handler)
    {
        var customers = new CustomersViewModel(new ApiClient(new Uri("http://localhost/"), new MemorySessionStore(), handler), TimeProvider.System);
        await customers.InitializeAsync();
        customers.Selected = customers.Results[0];
        return customers;
    }

    private static bool[] States(CustomersViewModel c) =>
        [c.IsAddingFlag, c.IsEditingWishes, c.IsEditingReceptionNote, c.IsEditingBooking, c.IsEditingBilling, c.IsEditingDiscount, c.IsEditingContact];

    [Fact]
    public async Task Rabatt_mit_langsamer_Antwort_dann_Wuensche_bearbeiten_laesst_nur_Wuensche_offen()
    {
        var held = new HeldRoute(Api(), "GET /api/v1/pos/settings");
        var customers = await SelectedCustomer(held);

        // Given „Rabatt ändern“ wartet noch auf den Server
        var discount = customers.EditDiscountCommand.ExecuteAsync(null);
        // When währenddessen „Wünsche“ geöffnet wird und danach die Antwort kommt
        customers.EditWishesCommand.Execute(null);
        held.Release();
        await discount;

        // Then ist nur die Karte „Wünsche“ im Bearbeiten-Zustand.
        Assert.Equal([false, true, false, false, false, false, false], States(customers));
        Assert.False(customers.IsEditingDiscount);
    }

    [Fact]
    public async Task Termine_mit_langsamer_Antwort_dann_Stammdaten_bearbeiten_laesst_nur_Stammdaten_offen()
    {
        var held = new HeldRoute(Api(), "GET /api/v1/employees");
        var customers = await SelectedCustomer(held);

        var booking = customers.EditBookingCommand.ExecuteAsync(null);
        customers.EditContactCommand.Execute(null);
        held.Release();
        await booking;

        Assert.Equal([false, false, false, false, false, false, true], States(customers));
    }

    [Fact]
    public async Task Termine_oeffnen_waehrend_die_Kundin_laedt_ruft_die_Therapeutinnen_nur_einmal_ab()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stub = Api().Hold("GET /api/employees", release.Task);
        var customers = await SelectedCustomer(stub);
        var rebuilds = 0;
        customers.EmployeeChoices.CollectionChanged += (_, e) => rebuilds += e.Action == NotifyCollectionChangedAction.Reset ? 1 : 0;

        // Given die Auswahl der Kundin wartet noch auf die Therapeut:innen. When „Termine“ geöffnet wird und danach die Antwort kommt.
        var booking = customers.EditBookingCommand.ExecuteAsync(null);
        var requests = stub.Calls.Count(c => c.Route == "GET /api/employees");
        release.SetResult();
        await booking;

        // Then gab es nur einen Abruf, und die Auswahl wurde nur einmal aufgebaut: eine spätere Antwort kann die offene Karte nicht leeren.
        Assert.Equal(1, requests);
        Assert.Equal(1, rebuilds);
        Assert.Equal(["Keine Vorliebe", "Lena Huber", "Marco Berger"], customers.EmployeeChoices.Select(c => c.Label));
    }

    [Fact]
    public async Task Nach_gescheitertem_Abruf_der_Therapeutinnen_laedt_der_naechste_Klick_neu()
    {
        var stub = Api().On("GET /api/employees", null, HttpStatusCode.InternalServerError);
        var customers = await SelectedCustomer(stub);
        await customers.EditBookingCommand.ExecuteAsync(null);
        Assert.Empty(customers.EmployeeChoices);

        stub.On("GET /api/employees", new List<EmployeeDto> { SpaSample.Marco, SpaSample.Lena });
        await customers.EditBookingCommand.ExecuteAsync(null);

        Assert.Equal(3, customers.EmployeeChoices.Count);
    }

    private static CustomerPreferenceSuggestion SuggestionFor(Guid? employeeId) =>
        new(5, employeeId, null, 4, DayOfWeek.Tuesday, 4, null, null, "meist Dienstag");

    /// <summary>Kundin mit fester Therapeut:in; die Auswahl vom Server enthält nur die genannten Personen.</summary>
    private static (StubApi Stub, CustomerDto Fixed) FixedToLena(params EmployeeDto[] active)
    {
        var guest = Customer with { Booking = new CustomerBookingPreferences(SpaSample.Lena.Id, true) };
        var stub = Api()
            .On("GET /api/customers?search=", new List<CustomerDto> { guest, SpaSample.Customers[1] })
            .On("GET /api/employees", active.ToList())
            .On($"GET /api/customers/{SpaSample.Customers[1].Id}/appointments", new List<AppointmentDto>())
            .On($"PUT /api/customers/{guest.Id}/booking-preferences", guest);
        return (stub, guest);
    }

    private static CustomerBookingPreferences Sent(StubApi stub) => JsonSerializer.Deserialize<CustomerBookingPreferences>(
        stub.Calls.Last(c => c.Route.StartsWith("PUT ", StringComparison.Ordinal)).Body!, ApiClient.Json)!;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Ohne_Therapeutinnen_oeffnet_Termine_nicht_und_meldet_den_Fehler(bool takeSuggestion)
    {
        var (stub, _) = FixedToLena();
        stub.On("GET /api/employees", null, HttpStatusCode.InternalServerError);
        var customers = await SelectedCustomer(stub);
        await customers.LoadVisitsAsync(customers.Selected);

        await (takeSuggestion ? customers.TakeSuggestionCommand : customers.EditBookingCommand).ExecuteAsync(null);

        // Mit leerer Auswahl würde „Speichern“ die feste Therapeut:in löschen.
        Assert.False(customers.IsEditingBooking);
        Assert.NotNull(customers.Error);
    }

    [Fact]
    public async Task Nicht_aktive_feste_Therapeutin_bleibt_beim_Speichern_erhalten()
    {
        var (stub, _) = FixedToLena(SpaSample.Marco);
        var customers = await SelectedCustomer(stub);

        // When nur die Uhrzeit geändert wird
        await customers.EditBookingCommand.ExecuteAsync(null);
        customers.BookingFrom = "14:00";
        await customers.SaveBookingCommand.ExecuteAsync(null);

        // Then bleibt die feste Therapeut:in
        Assert.Equal((SpaSample.Lena.Id, true), (Sent(stub).EmployeeId, Sent(stub).EmployeeFixed));

        // und ihr Ersatzeintrag steht bei der nächsten Kundin nicht mehr zur Wahl.
        customers.Selected = customers.Results[1];
        await customers.EditBookingCommand.ExecuteAsync(null);
        Assert.Equal([null, SpaSample.Marco.Id], customers.EmployeeChoices.Select(c => c.Id));
    }

    [Fact]
    public async Task Vorschlag_mit_nicht_aktiver_Person_laesst_die_feste_Therapeutin_stehen()
    {
        var former = Guid.NewGuid();
        var (stub, guest) = FixedToLena(SpaSample.Marco, SpaSample.Lena);
        stub.On($"GET /api/customers/{guest.Id}/booking-preferences/suggestion", SuggestionFor(former));
        var customers = await SelectedCustomer(stub);
        await customers.LoadVisitsAsync(customers.Selected);

        await customers.TakeSuggestionCommand.ExecuteAsync(null);
        await customers.SaveBookingCommand.ExecuteAsync(null);

        Assert.Equal((SpaSample.Lena.Id, true), (Sent(stub).EmployeeId, Sent(stub).EmployeeFixed));
        Assert.Equal([DayOfWeek.Tuesday], Sent(stub).Weekdays);
    }

    [Fact]
    public async Task Kennzeichen_offen_dann_Vorschlag_uebernehmen_laesst_nur_Termine_offen()
    {
        var customers = await SelectedCustomer(Api());
        await customers.LoadVisitsAsync(customers.Selected);
        customers.AddFlagCommand.Execute(null);

        await customers.TakeSuggestionCommand.ExecuteAsync(null);

        Assert.Equal([false, false, false, true, false, false, false], States(customers));
    }

    [Fact]
    public async Task Neue_Kundin_offen_dann_eine_Kundin_waehlen_schliesst_Neue_Kundin()
    {
        var customers = await SelectedCustomer(Api());
        customers.StartNewCommand.Execute(null);
        Assert.True(customers.IsEditingAny);

        customers.Selected = customers.Results[0];

        Assert.False(customers.ShowNew);
        Assert.False(customers.IsEditingAny);
    }
}
