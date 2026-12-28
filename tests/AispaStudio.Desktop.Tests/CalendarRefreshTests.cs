using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Input;

namespace AispaStudio.Desktop.Tests;

/// <summary>Neue Personen, Räume und Standorte erscheinen im Kalender ohne Neustart der App (T-436).</summary>
public sealed class CalendarRefreshTests
{
    private static readonly EmployeeDto Clara = new(Guid.NewGuid(), "Clara", "#3a6ea5", [], []);
    private static readonly string ResourcesRoute = $"GET /api/locations/{TestData.LocationId}/resources";
    private static readonly string DayRoute = $"GET /api/locations/{TestData.LocationId}/calendar?date=2027-03-01";

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => TestData.At(10);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
    }

    private static LocationResources WithClara() => TestData.Resources with { Employees = [TestData.Anna, TestData.Ben, Clara] };

    /// <summary>Clara hat schon Dienst; ihre Spalte fehlt nur, solange die App ihre Person nicht kennt.</summary>
    private static StubApi Api()
    {
        var day = TestData.Day();
        return new StubApi()
            .On("GET /api/locations", new List<LocationDto> { TestData.Location })
            .On(ResourcesRoute, TestData.Resources)
            .On(DayRoute, day with { Shifts = [.. day.Shifts, new EmployeeShift(Clara.Id, TestData.At(9), TestData.At(17))] });
    }

    private static async Task<ShellViewModel> OpenAsync(StubApi api, string[]? columns = null)
    {
        var shell = new ShellViewModel(api.Client(), TestData.Owner(), null, new FixedTime(), new ThemeController(new MemorySettingsStore()), "Test", () => Task.CompletedTask);
        await shell.Calendar.InitializeAsync();
        await shell.Calendar.LoadAsync();
        Assert.Equal(columns ?? ["Anna", "Ben"], Titles(shell.Calendar));
        return shell;
    }

    private static IEnumerable<string> Titles(CalendarViewModel calendar) => calendar.Columns.Select(c => c.Title);

    private static void Show(ShellViewModel shell, object page) => shell.SelectedPage = shell.Pages.Single(p => ReferenceEquals(p.Page, page));

    private static int Days(StubApi api) => api.Calls.Count(c => c.Route == DayRoute);

    private static async Task Until(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.True(condition());
    }

    [Fact]
    public async Task F5_zeigt_eine_neu_angelegte_Person()
    {
        var api = Api();
        var shell = await OpenAsync(api);
        api.On(ResourcesRoute, WithClara());

        shell.Calendar.HandleKey(Key.F5, KeyModifiers.None);

        await Until(() => Titles(shell.Calendar).Contains("Clara"));
    }

    [Fact]
    public async Task Der_Umweg_von_der_Verwaltung_ueber_die_Kunden_zum_Kalender_zeigt_eine_neue_Person()
    {
        var api = Api();
        var shell = await OpenAsync(api);
        Show(shell, shell.AdminPage);
        api.On(ResourcesRoute, WithClara());
        Show(shell, shell.Customers);
        var before = Days(api);

        Show(shell, shell.Calendar);

        await Until(() => Titles(shell.Calendar).Contains("Clara"));
        var calls = -1;
        while (calls != api.Calls.Count)
        {
            calls = api.Calls.Count;
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        Assert.Equal(before + 1, Days(api));
    }

    [Fact]
    public async Task Termin_buchen_wartet_nach_der_ersten_Person_auf_die_Spalten()
    {
        var api = Api().On(ResourcesRoute, TestData.Resources with { Employees = [] });
        var shell = await OpenAsync(api, []);
        Show(shell, shell.AdminPage);
        var gate = new TaskCompletionSource();
        var before = Days(api);
        api.On(ResourcesRoute, WithClara()).Hold(DayRoute, gate.Task);
        Show(shell, shell.Customers);

        shell.Customers.BookRequested!(new CustomerDto(Guid.NewGuid(), "Eva", "Test", null, null, null, null));
        await Until(() => Days(api) == before + 1);
        gate.SetResult();

        await Until(() => shell.Calendar.Booking is not null);
    }

    [Fact]
    public async Task Eine_spaete_alte_Antwort_ersetzt_die_neuere_nicht()
    {
        var api = Api();
        var calendar = (await OpenAsync(api)).Calendar;
        using var gate = new ManualResetEventSlim();
        using var waiting = new ManualResetEventSlim();
        var reads = 0;
        api.OnJson(ResourcesRoute, _ =>
        {
            if (Interlocked.Increment(ref reads) > 1)
            {
                return WithClara();
            }

            waiting.Set();
            gate.Wait(TestContext.Current.CancellationToken);
            return TestData.Resources;
        });

        var older = Task.Run(calendar.RefreshAsync, TestContext.Current.CancellationToken);
        waiting.Wait(TestContext.Current.CancellationToken);
        await calendar.RefreshAsync();
        gate.Set();
        await older;

        Assert.Contains("Clara", Titles(calendar));
    }

    [Fact]
    public async Task Schliesst_der_Assistent_ueber_dem_Kalender_steht_die_neue_Person_da()
    {
        var api = Api().On("GET /api/setup/progress?includeRegister=false", new SetupProgressDto([]));
        var shell = await OpenAsync(api);
        Show(shell, shell.Calendar);
        await shell.OpenSetupWizardAsync();
        api.On(ResourcesRoute, WithClara());

        shell.SetupWizard!.CloseCommand.Execute(null);

        await Until(() => Titles(shell.Calendar).Contains("Clara"));
    }

    [Fact]
    public async Task Neuer_und_umbenannter_Standort_stehen_zur_Wahl_und_die_offene_Warteliste_bleibt()
    {
        var api = Api();
        var calendar = (await OpenAsync(api)).Calendar;
        calendar.OpenWaitlistCommand.Execute(null);
        var graz = TestData.Location with { Id = Guid.NewGuid(), Name = "Graz" };
        api.On("GET /api/locations", new List<LocationDto> { graz, TestData.Location with { Name = "Wien Mitte" } });

        var suffixTold = false;
        calendar.PropertyChanged += (_, e) => suffixTold |= e.PropertyName == nameof(calendar.LocationSuffix);
        calendar.HandleKey(Key.F5, KeyModifiers.None);

        await Until(() => calendar.Locations.Count == 2);
        Assert.True(suffixTold);
        Assert.Equal("Wien Mitte", calendar.Location?.Name);
        Assert.Contains(calendar.Location, calendar.Locations);
        Assert.NotNull(calendar.WaitlistPanel);
    }

    [Fact]
    public async Task Scheitern_Stammdaten_und_Tag_holt_der_Takt_beides_nach()
    {
        var api = Api();
        var shell = await OpenAsync(api);
        Show(shell, shell.Calendar);
        api.On(ResourcesRoute, null, HttpStatusCode.ServiceUnavailable).On(DayRoute, null, HttpStatusCode.ServiceUnavailable);
        await shell.Calendar.RefreshAsync();
        Assert.NotNull(shell.Calendar.Error);
        api.On(ResourcesRoute, TestData.Resources).On(DayRoute, TestData.Day());
        var before = Days(api);

        await shell.CheckInAsync(ct: TestContext.Current.CancellationToken);

        Assert.Null(shell.Calendar.Error);
        Assert.Equal(before + 1, Days(api));
    }

    [Fact]
    public async Task Scheitert_das_Neulesen_bleiben_die_Spalten_und_das_naechste_Anzeigen_holt_es_nach()
    {
        var api = Api();
        var shell = await OpenAsync(api);
        api.On(ResourcesRoute, null, HttpStatusCode.InternalServerError);
        shell.Calendar.HandleKey(Key.F5, KeyModifiers.None);
        await Until(() => shell.Calendar.Error is not null);
        Assert.Equal(["Anna", "Ben"], Titles(shell.Calendar));
        api.On(ResourcesRoute, WithClara());
        Show(shell, shell.Customers);

        Show(shell, shell.Calendar);

        await Until(() => Titles(shell.Calendar).Contains("Clara"));
        Assert.Null(shell.Calendar.Error);
    }
}
