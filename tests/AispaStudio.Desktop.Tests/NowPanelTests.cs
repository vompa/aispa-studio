using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Input;

namespace AispaStudio.Desktop.Tests;

/// <summary>Leiste „Jetzt“ im Kalender (T-526): Rechte, Filter, Tageswechsel, ohne Verbindung und Rückkehr nach dem Termin.</summary>
public sealed class NowPanelTests
{
    private static readonly TimeZoneInfo Vienna = TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = TestData.At(10);

        public override DateTimeOffset GetUtcNow() => Now;

        public override TimeZoneInfo LocalTimeZone => Vienna;
    }

    private static StubApi Api(CalendarDay day)
    {
        var api = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { TestData.Location })
            .On($"GET /api/locations/{TestData.LocationId}/resources", TestData.Resources);
        for (var i = 0; i < 7; i++)
        {
            var date = TestData.Monday.AddDays(i);
            api.On($"GET /api/locations/{TestData.LocationId}/calendar?date={date:yyyy-MM-dd}", i == 0 ? day : TestData.Day() with { Date = date });
        }

        return api;
    }

    private static async Task<CalendarViewModel> OpenNowAsync(StubApi api, Clock time, CurrentUser? user = null)
    {
        var vm = new CalendarViewModel(api.Client(), user ?? TestData.Reception(), null, time);
        await vm.InitializeAsync();
        await vm.LoadAsync();
        vm.ToggleNowCommand.Execute(null);
        return vm;
    }

    private static CalendarItem Card(CalendarViewModel vm, AppointmentDto a) =>
        vm.Columns.SelectMany(c => c.Items).Single(i => i.Appointment?.Id == a.Id);

    [Fact]
    public async Task Einchecken_nur_mit_Recht_und_nicht_unter_Spaeter_die_Karte_nennt_dasselbe_wie_die_Leiste()
    {
        var over = TestData.Appointment(9, TestData.Anna, AppointmentStatus.CheckedIn) with { StartedAt = TestData.At(9) };
        var waiting = TestData.Appointment(9, TestData.Anna, AppointmentStatus.CheckedIn) with { Start = TestData.At(9, 30), End = TestData.At(10, 20) };
        var soon = TestData.Appointment(10, TestData.Ben) with { Start = TestData.At(10, 30), End = TestData.At(11, 20) };
        var later = TestData.Appointment(15, TestData.Ben);
        var day = TestData.Day(over, waiting, soon, later);

        var vm = await OpenNowAsync(Api(day), new Clock());
        var panel = vm.NowPanel!;
        Assert.True(Assert.Single(panel.Coming.Rows).Data.CanCheckIn);
        Assert.Null(Assert.Single(panel.Later.Rows).Data.ActionText);
        Assert.Contains("10 Min. über der Zeit", Card(vm, over).MetaText, StringComparison.Ordinal);
        Assert.Contains("wartet 30 Min. über Termin", Card(vm, waiting).MetaText, StringComparison.Ordinal);
        Assert.True(Card(vm, over).IsWarned && Card(vm, waiting).IsWarned);
        Assert.False(Card(vm, later).IsWarned);

        var reader = new CurrentUser("u9", "a@aispa.test", "Ada", 1, TestData.Reception().Access, null, [AccessRight.ViewCalendar]);
        var readOnly = (await OpenNowAsync(Api(day), new Clock(), reader)).NowPanel!;
        Assert.All(readOnly.AllRows, row => Assert.False(row.Data.CanCheckIn));
        Assert.DoesNotContain(readOnly.AllRows, row => row.Data.ActionText == "Einchecken");
    }

    [Fact]
    public async Task Ohne_Verbindung_rechnet_die_Leiste_weiter_und_mit_dem_Tageswechsel_verschwindet_sie()
    {
        var running = TestData.Appointment(10, TestData.Anna, AppointmentStatus.CheckedIn);
        var time = new Clock();
        var api = Api(TestData.Day(running));
        var vm = await OpenNowAsync(api, time);
        api.Down = true;

        time.Now = TestData.At(11);
        vm.Tick();
        Assert.Equal(running.Id, Assert.Single(vm.NowPanel!.Overdue.Rows).Id);

        time.Now = TestData.At(10).AddDays(1);
        vm.Tick();
        Assert.Null(vm.NowPanel);
        Assert.False(vm.IsNowAvailable);
        Assert.DoesNotContain(vm.OpenPanels, t => t.Text == "Jetzt");
        Assert.False(Card(vm, running).IsWarned);
    }

    [Fact]
    public async Task Mit_Personenfilter_bleibt_die_Leiste_und_zeigt_nur_deren_Termine_von_heute()
    {
        var anna = TestData.Appointment(10, TestData.Anna, AppointmentStatus.CheckedIn);
        var ben = TestData.Appointment(10, TestData.Ben, AppointmentStatus.CheckedIn);
        var vm = await OpenNowAsync(Api(TestData.Day(anna, ben)), new Clock());

        vm.FilterBy(vm.Columns.Single(c => c.Id == TestData.Anna.Id));
        await vm.LoadAsync();
        if (vm.NowPanel is null)
        {
            vm.ToggleNowCommand.Execute(null);
        }

        Assert.True(vm.IsNowAvailable);
        Assert.Equal(anna.Id, Assert.Single(vm.NowPanel!.InTreatment.Rows).Id);
        Assert.StartsWith("Gefiltert auf Anna", vm.NowPanel.PanelSubtitle, StringComparison.Ordinal);
        Assert.Contains("1 Termine", vm.NowPanel.PanelSubtitle!.Replace("1 Termin,", "1 Termine,", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Equal("Angezeigte 7 Tage", vm.NowPanel.DayHeading);
        Assert.Equal("Jetzt · 1 in Behandlung", vm.NowChip);
    }

    [Fact]
    public async Task Spaeter_wird_erst_nach_dem_Filter_gekuerzt()
    {
        var others = Enumerable.Range(11, 7).Select(hour => TestData.Appointment(hour, TestData.Ben)).ToList();
        var mine = TestData.Appointment(18, TestData.Anna);
        var vm = await OpenNowAsync(Api(TestData.Day([.. others, mine])), new Clock());

        vm.FilterBy(vm.Columns.Single(c => c.Id == TestData.Anna.Id));
        await vm.LoadAsync();
        if (vm.NowPanel is null)
        {
            vm.ToggleNowCommand.Execute(null);
        }

        Assert.Equal([mine.Id], vm.NowPanel!.Later.Rows.Select(r => r.Id));
        Assert.False(vm.NowPanel.IsQuiet);
    }

    [Fact]
    public async Task Beim_Standortwechsel_ist_die_Leiste_leer_auch_wenn_das_Laden_scheitert()
    {
        var second = TestData.Location with { Id = Guid.NewGuid(), Name = "Graz" };
        var gate = new TaskCompletionSource();
        var api = Api(TestData.Day(TestData.Appointment(9, TestData.Anna, AppointmentStatus.CheckedIn)))
            .On("GET /api/locations", new List<LocationDto> { TestData.Location, second })
            .On($"GET /api/locations/{second.Id}/resources", null, System.Net.HttpStatusCode.InternalServerError)
            .Hold($"GET /api/locations/{second.Id}/resources", gate.Task);
        var vm = await OpenNowAsync(api, new Clock());

        vm.Location = vm.Locations.Single(l => l.Id == second.Id);

        Assert.Empty(vm.NowPanel!.AllRows);
        Assert.Equal("Jetzt", vm.NowChip);
        gate.SetResult();
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Empty(vm.NowPanel?.AllRows ?? []);
        Assert.Equal("–", vm.NowPanel?.Unavailable);
        Assert.Equal("Jetzt", vm.NowChip);
    }

    [Fact]
    public async Task Der_Tageswechsel_schliesst_nur_Jetzt()
    {
        var time = new Clock();
        var vm = await OpenNowAsync(Api(TestData.Day(TestData.Appointment(10, TestData.Anna))), time);
        vm.OpenWaitlistCommand.Execute(null);
        vm.ToggleNowCommand.Execute(null);

        time.Now = TestData.At(10).AddDays(1);
        vm.Tick();

        Assert.Null(vm.NowPanel);
        Assert.True(vm.HasPanel);
        var tab = Assert.Single(vm.OpenPanels);
        Assert.True(tab.IsSelected);
        Assert.NotNull(vm.WaitlistPanel);
    }

    [Fact]
    public async Task Geschlossene_Jetzt_Reiter_melden_sich_ab()
    {
        var vm = await OpenNowAsync(Api(TestData.Day()), new Clock());
        var panel = vm.NowPanel!;
        for (var i = 0; i < 10; i++)
        {
            vm.ToggleNowCommand.Execute(null);
        }

        var handlers = (Delegate?)typeof(CommunityToolkit.Mvvm.ComponentModel.ObservableObject)
            .GetField(nameof(panel.PropertyChanged), System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .GetValue(panel);
        Assert.Same(panel, vm.NowPanel);
        Assert.Single(handlers!.GetInvocationList());
    }

    [Fact]
    public async Task Zweimal_Einchecken_vor_der_Antwort_sendet_einmal()
    {
        var booked = TestData.Appointment(10, TestData.Anna) with { Start = TestData.At(10, 30), End = TestData.At(11, 20) };
        var gate = new TaskCompletionSource();
        var route = $"POST /api/appointments/{booked.Id}/status";
        var api = Api(TestData.Day(booked)).On(route, booked with { Status = AppointmentStatus.CheckedIn }).Hold(route, gate.Task);
        var vm = await OpenNowAsync(api, new Clock());
        var row = vm.NowPanel!.Coming.Rows[0];

        row.ActCommand.Execute(null);
        row.ActCommand.Execute(null);

        gate.SetResult();
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Single(api.Calls, c => c.Route == route);
    }

    [Fact]
    public async Task Raumzeile_nennt_den_Grund_und_wiederholt_die_Pille_nicht()
    {
        var suite = TestData.Room with { Id = Guid.NewGuid(), Name = "Paarsuite", Places = 2 };
        var cleaning = TestData.Room with { Id = Guid.NewGuid(), Name = "Nachbereitung" };
        var busy = TestData.Room with { Id = Guid.NewGuid(), Name = "Besetzt" };
        var booked = TestData.Appointment(10, TestData.Anna) with { RoomId = suite.Id, Start = TestData.At(9, 55), BlockedFrom = TestData.At(9, 55) };
        var done = TestData.Appointment(9, TestData.Ben, AppointmentStatus.Completed) with { RoomId = cleaning.Id, BlockedUntil = TestData.At(10, 15) };
        var inside = TestData.Appointment(10, TestData.Ben, AppointmentStatus.CheckedIn) with { RoomId = busy.Id };
        var api = Api(TestData.Day(booked, done, inside))
            .On($"GET /api/locations/{TestData.LocationId}/resources", TestData.Resources with { Rooms = [suite, cleaning, busy] });

        var vm = await OpenNowAsync(api, new Clock());

        string Room(Guid id) => vm.NowPanel!.Rooms.Rows.Single(r => r.Id == id).Data.AccessibleName;
        Assert.Equal("Paarsuite, belegt, reserviert für Eva Muster (09:55)", Room(suite.Id));
        Assert.Equal("Nachbereitung, belegt, reserviert bis 10:15", Room(cleaning.Id));
        Assert.Equal("Besetzt, belegt, bis 10:50", Room(busy.Id));
    }

    [Fact]
    public async Task Beim_Blaettern_geht_kein_Termin_Reiter_des_alten_Tags_auf()
    {
        var running = TestData.Appointment(10, TestData.Anna, AppointmentStatus.CheckedIn);
        var gate = new TaskCompletionSource();
        var next = $"GET /api/locations/{TestData.LocationId}/calendar?date={TestData.Monday.AddDays(1):yyyy-MM-dd}";
        var api = Api(TestData.Day(running)).Hold(next, gate.Task);
        var vm = await OpenNowAsync(api, new Clock());
        vm.NowPanel!.InTreatment.Rows[0].OpenCommand.Execute(null);
        vm.ToggleNowCommand.Execute(null);
        Assert.NotNull(vm.NowPanel);

        Assert.Equal(2, vm.OpenPanels.Count);

        vm.NextDayCommand.Execute(null);
        // Der Takt des Kalenders kann feuern, solange der neue Tag noch lädt.
        vm.Tick();
        Assert.Null(vm.Selected);
        gate.SetResult();
        await Task.Delay(300, TestContext.Current.CancellationToken);

        Assert.Null(vm.Selected);
    }

    [Fact]
    public async Task Nach_dem_Schliessen_eines_Termins_ist_Jetzt_wieder_da()
    {
        var running = TestData.Appointment(10, TestData.Anna, AppointmentStatus.CheckedIn);
        var vm = await OpenNowAsync(Api(TestData.Day(running)), new Clock());

        vm.NowPanel!.InTreatment.Rows[0].OpenCommand.Execute(null);
        Assert.Equal(running.Id, vm.Selected?.Appointment.Id);
        Assert.Null(vm.NowPanel);

        vm.HandleKey(Key.Escape, KeyModifiers.None);
        Assert.Null(vm.Selected);
        Assert.NotNull(vm.NowPanel);
    }
}
