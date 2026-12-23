using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Ein Ladefehler überschreibt und versteckt nichts (T-365): kein Speichern über einen nie geladenen Stand, kein „leer“ statt „nicht geladen“.</summary>
public sealed class LoadFailureTests
{
    private sealed class SampleTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => SpaSample.At(11, 40);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
    }

    private static StubApi CustomerApi(CustomerDto customer) => new StubApi()
        .On("GET /api/customers?search=", SpaSample.Customers.ToList())
        .On($"GET /api/customers/{customer.Id}/appointments", new List<AppointmentDto>())
        .On($"GET /api/customers/{customer.Id}/insights", SpaSample.Insights() with { MaySeeReceptionNote = true })
        .On($"GET /api/reports/customers/{customer.Id}/preferences", SpaSample.Wishes());

    [Fact]
    public async Task Nicht_geladene_Wuensche_lassen_sich_nicht_ueberschreiben()
    {
        var customer = SpaSample.Customers[0];
        var stub = CustomerApi(customer).On($"GET /api/reports/customers/{customer.Id}/preferences", null, HttpStatusCode.InternalServerError);
        var customers = new CustomersViewModel(stub.Client(), TimeProvider.System);
        await customers.InitializeAsync();
        customers.Selected = customers.Results[0];
        await customers.ReloadVisitsAsync();

        Assert.True(customers.HasCardLoadError);
        Assert.False(customers.MissingWishes);
        customers.EditWishesCommand.Execute(null);
        customers.WishPressure = "sanft";

        Assert.False(customers.IsEditingWishes);
        Assert.False(customers.SaveWishesCommand.CanExecute(null));
    }

    [Fact]
    public async Task Eine_nicht_geladene_Checkliste_laesst_sich_nicht_ersetzen()
    {
        var room = new ChecklistRoom(TestData.Room.Id, TestData.Room.Name);
        var stub = new StubApi().On($"GET /api/rooms/{room.Id}/start-checklist", null, HttpStatusCode.InternalServerError);
        var checklist = new RoomChecklistViewModel(stub.Client(), new ToastState(TimeProvider.System));
        checklist.SetRooms([TestData.Room]);
        await checklist.LoadAsync(room);

        Assert.True(checklist.HasLoadError);
        checklist.Text = "Sauna aufheizen";

        Assert.False(checklist.SaveCommand.CanExecute(null));
    }

    [Fact]
    public async Task Ein_gescheitertes_Neuladen_laesst_den_offenen_Rezeptionsvermerk_speichern()
    {
        var customer = SpaSample.Customers[0];
        var route = $"PUT /api/customers/{customer.Id}/reception-note";
        var stub = CustomerApi(customer).On(route, new { });
        var customers = new CustomersViewModel(stub.Client(), TimeProvider.System);
        await customers.InitializeAsync();
        customers.Selected = customers.Results[0];
        await customers.ReloadVisitsAsync();
        customers.EditReceptionNoteCommand.Execute(null);
        customers.ReceptionNoteDraft = "Kommt mit Hund";

        stub.On($"GET /api/customers/{customer.Id}/insights", null, HttpStatusCode.InternalServerError);
        await customers.ReloadVisitsAsync();

        Assert.True(customers.ReceptionNoteSectionVisible);
        await customers.SaveReceptionNoteCommand.ExecuteAsync(null);
        Assert.Contains(stub.Calls, c => c.Route == route);
    }

    [Fact]
    public async Task Nach_einem_Ladefehler_zeigt_die_naechste_Kundin_nichts_von_der_vorigen()
    {
        var first = SpaSample.Customers[0];
        var second = SpaSample.Customers[1];
        var stub = CustomerApi(first);
        var customers = new CustomersViewModel(stub.Client(), TimeProvider.System);
        await customers.InitializeAsync();
        customers.Selected = first;
        await customers.ReloadVisitsAsync();
        Assert.NotEmpty(customers.WishChips);

        stub.On($"GET /api/customers/{first.Id}/insights", null, HttpStatusCode.InternalServerError)
            .On($"GET /api/reports/customers/{first.Id}/preferences", null, HttpStatusCode.InternalServerError);
        await customers.ReloadVisitsAsync();
        stub.On($"GET /api/customers/{second.Id}/insights", null, HttpStatusCode.InternalServerError)
            .On($"GET /api/reports/customers/{second.Id}/preferences", null, HttpStatusCode.InternalServerError);
        customers.Selected = second;
        await customers.ReloadVisitsAsync();

        Assert.Null(customers.Wishes);
        Assert.Empty(customers.WishChips);
        Assert.Null(customers.Insights);
        Assert.Empty(customers.StatsLine);
        Assert.True(customers.HasCardLoadError);
    }

    [Fact]
    public async Task Ein_haengendes_Neuladen_laesst_die_geladenen_Termine_stehen()
    {
        var customer = SpaSample.Customers[0];
        var route = $"GET /api/customers/{customer.Id}/appointments";
        var stub = CustomerApi(customer).On(route, SpaSample.CustomerHistory());
        var customers = new CustomersViewModel(stub.Client(), new SampleTime());
        await customers.InitializeAsync();
        customers.Selected = customer;
        await customers.ReloadVisitsAsync();
        var shown = customers.Visits.Count;
        Assert.NotEqual(0, shown);

        var answer = new TaskCompletionSource();
        stub.Hold(route, answer.Task);
        var reload = customers.ReloadVisitsAsync();

        Assert.Equal(shown, customers.Visits.Count);
        Assert.False(customers.ShowNoVisits);
        answer.SetResult();
        await reload;
        Assert.Equal(shown, customers.Visits.Count);
    }

    [Fact]
    public async Task Nicht_geladene_Termine_gelten_nicht_als_keine_Termine()
    {
        var customer = SpaSample.Customers[0];
        var route = $"GET /api/customers/{customer.Id}/appointments";
        var stub = CustomerApi(customer).On(route, null, HttpStatusCode.InternalServerError);
        var customers = new CustomersViewModel(stub.Client(), new SampleTime());
        await customers.InitializeAsync();
        customers.Selected = customer;
        await customers.ReloadVisitsAsync();
        Assert.False(customers.ShowNoVisits);

        stub.On(route, new List<AppointmentDto>());
        await customers.ReloadVisitsAsync();
        Assert.True(customers.ShowNoVisits);
    }

    [Fact]
    public async Task Nicht_geladene_Raeume_gelten_nicht_als_keine_Raeume()
    {
        var route = $"GET /api/locations/{TestData.LocationId}/resources";
        var stub = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { TestData.Location })
            .On(route, null, HttpStatusCode.InternalServerError);
        var locations = new LocationsViewModel(stub.Client(), TestData.Owner());
        await locations.EnsureLoadedAsync();

        Assert.True(locations.HasResourcesError);

        stub.On(route, new LocationResources(TestData.Location, [TestData.Room], [], [], [], []));
        await locations.ReloadResourcesCommand.ExecuteAsync(null);

        Assert.False(locations.HasResourcesError);
        Assert.Contains(locations.Rooms, r => r.Id == TestData.Room.Id);
    }

    [Fact]
    public async Task Nicht_geladene_geparkte_Rechnungen_werden_gemeldet()
    {
        var route = $"GET /api/pos/registers/{SpaSample.Register.Id}/bills";
        var stub = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna })
            .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register })
            .On("GET /api/pos/articles", SpaSample.Articles)
            .On($"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19", SpaSample.DayList())
            .On(route, null, HttpStatusCode.InternalServerError);
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.LoadDayAsync();

        Assert.True(pos.HasOpenBillsError);

        stub.On(route, new List<BillDto> { SpaSample.Bill() });
        await pos.LoadDayAsync();

        Assert.False(pos.HasOpenBillsError);
        Assert.Single(pos.OpenBills);
    }
}
