using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Kundenliste (T-288): Tipp-Pause vor der Suche, Zählerzeile mit der Gesamtzahl und „Weitere laden“.</summary>
public sealed class CustomerSearchPagingTests
{
    private static List<CustomerDto> Guests(int count) =>
        [.. Enumerable.Range(0, count).Select(i => SpaSample.Customers[0] with { Id = Guid.NewGuid(), LastName = $"Gast{i:00}" })];

    [Fact]
    public async Task Tippen_ohne_Pause_loest_nur_eine_Suche_mit_dem_letzten_Text_aus()
    {
        var time = new ManualTime();
        var stub = new StubApi()
            .On("GET /api/customers/hits?search=&skip=0&take=25", new CustomerSearchPage([], 0))
            .On("GET /api/customers/hits?search=ann&skip=0&take=25", new CustomerSearchPage(Guests(2), 2));
        var customers = new CustomersViewModel(stub.Client(), time);
        await customers.InitializeAsync();
        var before = stub.Calls.Count;

        var typing = new[] { customers.SearchAfterPauseAsync("a"), customers.SearchAfterPauseAsync("an"), customers.SearchAfterPauseAsync("ann") };
        Assert.Equal(before, stub.Calls.Count);
        time.FireAll();
        await Task.WhenAll(typing);

        Assert.Equal(["GET /api/customers/hits?search=ann&skip=0&take=25"], stub.Calls.Skip(before).Select(c => c.Route));
        Assert.Equal(2, customers.Results.Count);
    }

    [Fact]
    public async Task Die_Zaehlerzeile_nennt_alle_Treffer_und_Weitere_laden_haengt_die_naechste_Seite_an()
    {
        var all = Guests(30);
        var stub = new StubApi()
            .On("GET /api/customers/hits?search=gast&skip=0&take=25", new CustomerSearchPage(all[..25], 30, 4210))
            .On("GET /api/customers/hits?search=gast&skip=25&take=25", new CustomerSearchPage(all[25..], 30));
        var customers = new CustomersViewModel(stub.Client(), TimeProvider.System);

        customers.Query = "gast";
        await customers.SearchAsync("gast");
        var firstPage = (customers.HitCountText, customers.Results.Count, customers.ShowMore);
        await customers.LoadMoreAsync();

        Assert.Equal(("30 von 4.210 Kunden", 25, true), firstPage);
        // Die zweite Seite nennt die Zahl aller Kunden nicht mehr; die Zeile behält sie.
        Assert.Equal((30, false, "30 von 4.210 Kunden"), (customers.Results.Count, customers.ShowMore, customers.HitCountText));
        Assert.Equal(all.Select(c => c.Id), customers.Results.Select(c => c.Id));
    }

    [Fact]
    public async Task Die_leere_Suche_zeigt_die_zuletzt_geoeffneten_Karten_statt_der_Trefferliste()
    {
        var recent = Guests(2);
        var stub = new StubApi()
            .On("GET /api/customers/recent", recent)
            .On("GET /api/customers/hits?search=&skip=0&take=25", new CustomerSearchPage(Guests(25), 400));
        var customers = new CustomersViewModel(stub.Client(), TimeProvider.System);

        await customers.InitializeAsync();

        Assert.Equal(recent.Select(c => c.Id), customers.Results.Select(c => c.Id));
        Assert.Equal(("Zuletzt geöffnet", false), (customers.HitCountText, customers.ShowMore));
    }

    [Fact]
    public async Task Gastsuche_ruft_nach_dem_Tippen_erst_nach_der_Tipp_Pause_genau_einmal_die_API_auf()
    {
        var time = new ManualTime();
        var stub = new StubApi().On("GET /api/customers?search=ann", Guests(2));
        var search = new CustomerSearchViewModel(stub.Client(), time);

        search.Query = "an";
        search.Query = "ann";
        Assert.Empty(stub.Calls);
        time.FireAll();
        await Until(() => search.Results.Count == 2);

        Assert.Equal(["GET /api/customers?search=ann"], stub.Calls.Select(c => c.Route));
    }

    [Fact]
    public async Task Neuer_Termin_ruft_nach_dem_Tippen_erst_nach_der_Tipp_Pause_genau_einmal_die_API_auf()
    {
        var time = new ManualTime();
        var stub = new StubApi()
            .On("GET /api/customers?search=eva", Guests(2))
            .On("GET /api/locations", new List<LocationDto> { TestData.Location })
            .On($"GET /api/locations/{TestData.LocationId}/resources", TestData.Resources)
            .On($"GET /api/locations/{TestData.LocationId}/calendar?date=2027-03-01", TestData.Day());
        var calendar = new CalendarViewModel(stub.Client(), TestData.Reception(), null, time);
        await calendar.InitializeAsync();
        await calendar.LoadAsync();
        calendar.StartBooking(calendar.Columns[0], 30 * DayLayout.PixelsPerMinute);
        var booking = calendar.Booking!;
        var before = stub.Calls.Count;

        booking.CustomerQuery = "ev";
        booking.CustomerQuery = "eva";
        Assert.Equal(before, stub.Calls.Count);
        time.FireAll();
        await Until(() => booking.Customers.Count == 2);

        Assert.Equal(["GET /api/customers?search=eva"], stub.Calls.Skip(before).Select(c => c.Route));
    }

    [Fact]
    public async Task Kalendersuche_zeigt_Treffer_des_Tages_sofort_und_fragt_die_Kunden_erst_nach_der_Tipp_Pause_genau_einmal()
    {
        var time = new ManualTime();
        var stub = new StubApi()
            .On("GET /api/customers?search=0660", new List<CustomerDto>())
            .On("POST /api/customers/matching", new List<Guid>())
            .On("GET /api/locations", new List<LocationDto> { TestData.Location })
            .On($"GET /api/locations/{TestData.LocationId}/resources", TestData.Resources)
            .On($"GET /api/locations/{TestData.LocationId}/calendar?date=2027-03-01", TestData.Day(TestData.Appointment(10, TestData.Anna)));
        var calendar = new CalendarViewModel(stub.Client(), TestData.Reception(), null, time);
        await calendar.InitializeAsync();
        await calendar.LoadAsync();
        var before = stub.Calls.Count;

        calendar.SearchText = "06";
        calendar.SearchText = "0660";
        Assert.Equal(before, stub.Calls.Count);
        time.FireAll();
        await Until(() => stub.Calls.Count > before + 1);

        // Telefonnummern stehen nicht im Termin: erst die passenden Gäste des Tages, dann die Kundensuche, beides genau einmal.
        Assert.Equal(["POST /api/customers/matching", "GET /api/customers?search=0660"], stub.Calls.Skip(before).Select(c => c.Route));
    }

    /// <summary>Tastendrücke starten die Suche im Hintergrund; ohne feste Wartezeit abgeben, bis sie fertig ist.</summary>
    private static async Task Until(Func<bool> condition)
    {
        for (var i = 0; i < 1000 && !condition(); i++)
        {
            await Task.Yield();
        }

        Assert.True(condition());
    }

    /// <summary>Eine Uhr, deren Wartezeiten erst mit <see cref="FireAll"/> ablaufen.</summary>
    private sealed class ManualTime : TimeProvider
    {
        private readonly List<TimerCallback> _waiting = [];

        public override DateTimeOffset GetUtcNow() => TestData.At(10);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            _waiting.Add(_ => callback(state));
            return new Waiter();
        }

        public void FireAll()
        {
            var due = _waiting.ToList();
            _waiting.Clear();
            due.ForEach(callback => callback(null));
        }

        private sealed class Waiter : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;

            public void Dispose()
            {
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    [Fact]
    public async Task Die_Zaehlzeile_nennt_ohne_Suche_alle_Kunden_mit_Suche_x_von_y_und_ohne_Gesamtzahl_nur_die_Treffer()
    {
        var stub = new StubApi()
            .On("GET /api/customers/hits?search=&skip=0&take=25", new CustomerSearchPage(Guests(25), 4210))
            .On("GET /api/customers/hits?search=nichts&skip=0&take=25", new CustomerSearchPage([], 0, 4210))
            .On("GET /api/customers?search=alt", Guests(2));
        var customers = new CustomersViewModel(stub.Client(), TimeProvider.System);

        await customers.SearchAsync("");
        Assert.Equal("4.210 Kunden", customers.HitCountText);
        await customers.SearchAsync("nichts");
        Assert.Equal(("0 von 4.210 Kunden", true), (customers.HitCountText, customers.HasHits));
        await customers.SearchAsync("alt");
        Assert.Equal("2 Treffer", customers.HitCountText);
        await customers.SearchAsync("");
        Assert.Equal("4.210 Kunden", customers.HitCountText);
    }

    [Fact]
    public async Task Eine_neu_angelegte_Kundin_zaehlt_in_der_Zaehlzeile_mit_und_die_naechste_Suche_zaehlt_neu()
    {
        var created = SpaSample.Customers[0] with { Id = Guid.NewGuid(), LastName = "Gruber" };
        var existing = SpaSample.Customers[1] with { Id = Guid.NewGuid() };
        var stub = new StubApi()
            .On("GET /api/customers/hits?search=gruber&skip=0&take=25", new CustomerSearchPage([], 0, 4210))
            .On("GET /api/customers/hits?search=&skip=0&take=25", new CustomerSearchPage([created], 1))
            .On("POST /api/customers", created)
            .On($"GET /api/customers/{existing.Id}", existing);
        var customers = new CustomersViewModel(stub.Client(), TimeProvider.System);
        await customers.SearchAsync("gruber");
        Assert.Equal("0 von 4.210 Kunden", customers.HitCountText);

        customers.NewFirstName = "Eva";
        customers.NewLastName = "Gruber";
        await customers.CreateCommand.ExecuteAsync(null);
        Assert.Equal((1, "1 von 4.211 Kunden"), (customers.Results.Count, customers.HitCountText));

        // Eine vorhandene Karte aus dem Kalender steht in der Liste, ist aber kein neuer Kunde.
        await customers.ShowAsync(existing.Id);
        Assert.Equal((2, "2 von 4.211 Kunden"), (customers.Results.Count, customers.HitCountText));

        await customers.SearchAsync("");
        Assert.Equal("1 Kunde", customers.HitCountText);
    }

    [Fact]
    public async Task Die_Zaehlzeile_meldet_beim_Wechsel_von_Zuletzt_geoeffnet_zur_Suche_keinen_Zwischenstand()
    {
        var stub = new StubApi()
            .On("GET /api/customers/recent", Guests(5))
            .On("GET /api/customers/hits?search=ann&skip=0&take=25", new CustomerSearchPage(Guests(1), 1, 4210));
        var customers = new CustomersViewModel(stub.Client(), TimeProvider.System);
        await customers.InitializeAsync();
        var texts = new List<string>();
        customers.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CustomersViewModel.HitCountText))
            {
                texts.Add(customers.HitCountText);
            }
        };

        await customers.SearchAsync("ann");

        Assert.Equal(["1 von 4.210 Kunden"], texts);
    }
}
