using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Kopfzeile des Kalenders: „Ganzes Team“ nur bei verborgenen Personen, stabile Spaltenbreite, Standort im Kopf (Schritt 14, Ä1/Ä11).</summary>
public sealed class CalendarHeaderTests
{
    private static readonly TimeZoneInfo Vienna = TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
    private static readonly EmployeeDto Clara = new(Guid.NewGuid(), "Clara", "#c27a2c", [], []);
    private static readonly EmployeeDto Dora = new(Guid.NewGuid(), "Dora", "#3f7fbf", [], []);

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => TestData.At(10);

        public override TimeZoneInfo LocalTimeZone => Vienna;
    }

    private static async Task<CalendarViewModel> OpenAsync(LocationResources resources, CalendarDay day, ISettingsStore? settings = null)
    {
        var api = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { TestData.Location })
            .On($"GET /api/locations/{TestData.LocationId}/resources", resources)
            .On($"GET /api/locations/{TestData.LocationId}/calendar?date=2027-03-01", day);
        var vm = new CalendarViewModel(api.Client(), TestData.Reception(), null, new FixedTime(), settings);
        await vm.InitializeAsync();
        await vm.LoadAsync();
        return vm;
    }

    private static LocationResources TeamWith(params EmployeeDto[] extra) =>
        new(TestData.Location, [TestData.Room], [], [TestData.Anna, TestData.Ben, .. extra], [TestData.Facial, TestData.MassageTreatment], []);

    [Fact]
    public async Task Ohne_verborgene_Personen_gibt_es_keine_Schaltflaeche()
    {
        var vm = await OpenAsync(TestData.Resources, TestData.Day());

        Assert.Equal(0, vm.HiddenStaffCount);
        Assert.False(vm.CanToggleAllStaff);
    }

    [Fact]
    public async Task Eine_Person_ohne_Dienst_zeigt_Ganzes_Team_und_nach_dem_Umschalten_Nur_im_Dienst()
    {
        var vm = await OpenAsync(TeamWith(Clara), TestData.Day());

        Assert.True(vm.CanToggleAllStaff);
        Assert.Equal("Ganzes Team", vm.AllStaffText);
        Assert.Equal(["Anna", "Ben"], vm.Columns.Select(c => c.Title));

        vm.ShowAllStaff = true;

        // Die Schaltfläche bleibt (sonst käme man nicht zurück) und die Zahl der verborgenen Personen bleibt gleich.
        Assert.True(vm.CanToggleAllStaff);
        Assert.Equal("Nur im Dienst", vm.AllStaffText);
        Assert.Equal(["Anna", "Ben", "Clara"], vm.Columns.Select(c => c.Title));
    }

    [Fact]
    public async Task Auch_Dienst_an_einem_anderen_Standort_zaehlt_als_verborgen_und_ein_Termin_nicht()
    {
        var day = TestData.Day() with { Elsewhere = [new CalendarElsewhere(Dora.Id, "Graz", TestData.At(10), TestData.At(18))] };

        var vm = await OpenAsync(TeamWith(Clara, Dora), day);

        Assert.Equal(2, vm.HiddenStaffCount);
        Assert.Equal("Ganzes Team", vm.AllStaffText);

        // Claras Termin (z. B. nach einer Planänderung) gibt ihr eine Spalte, also ist sie nicht mehr verborgen.
        var withAppointment = await OpenAsync(TeamWith(Clara, Dora), day with { Appointments = [TestData.Appointment(10, Clara)] });
        Assert.Equal(["Anna", "Ben", "Clara"], withAppointment.Columns.Select(c => c.Title));
        Assert.Equal(1, withAppointment.HiddenStaffCount);
    }

    [Fact]
    public async Task In_der_Raumansicht_gibt_es_keine_Schaltflaeche()
    {
        var vm = await OpenAsync(TeamWith(Clara), TestData.Day());

        vm.ShowRoomsCommand.Execute(null);

        Assert.False(vm.CanToggleAllStaff);
    }

    [Fact]
    public async Task Die_Spaltenbreite_bleibt_beim_Zuschalten_gleich_und_der_Kalender_scrollt_waagrecht()
    {
        var vm = await OpenAsync(TeamWith(Clara, Dora), TestData.Day());
        vm.SetViewport(1000, 800);
        var before = (vm.Scale.ColumnWidth, vm.ColumnsWidth);

        vm.ShowAllStaff = true;

        Assert.Equal(4, vm.Columns.Count);
        Assert.Equal(before.ColumnWidth, vm.Scale.ColumnWidth);
        Assert.True(vm.ColumnsWidth > before.ColumnsWidth);
        Assert.True(vm.ColumnsWidth > 1000);

        vm.ShowAllStaff = false;

        Assert.Equal(before, (vm.Scale.ColumnWidth, vm.ColumnsWidth));
    }

    [Fact]
    public async Task Die_Spaltenbreite_bleibt_auch_nach_Groessenaenderung_des_Fensters_stabil()
    {
        var vm = await OpenAsync(TeamWith(Clara, Dora), TestData.Day());
        vm.ShowAllStaff = true;

        vm.SetViewport(1000, 800);
        var on = vm.Scale.ColumnWidth;
        vm.ShowAllStaff = false;

        Assert.Equal(on, vm.Scale.ColumnWidth);
    }

    [Fact]
    public async Task Der_Kopf_einer_Person_von_einem_anderen_Standort_trennt_Standort_und_Dienstzeit()
    {
        var day = TestData.Day() with { Elsewhere = [new CalendarElsewhere(Dora.Id, "Graz", TestData.At(10), TestData.At(18))] };
        var vm = await OpenAsync(TeamWith(Dora), day);

        vm.ShowAllStaff = true;

        var dora = vm.Columns.Single(c => c.Title == "Dora");
        Assert.Equal("Graz", dora.Place);
        Assert.Equal("10:00–18:00", dora.ShiftText);
        // Der volle Text bleibt für die Rückfrage beim Buchen und Hinweise.
        Assert.Equal("Graz 10:00–18:00", dora.Subtitle);
        // Der Kopf hat genau zwei Zeilen: Standort und Dienstzeit stehen mit „·“ in der zweiten.
        Assert.Equal("Graz · 10:00–18:00", dora.SecondLine);
        var anna = vm.Columns.Single(c => c.Title == "Anna");
        Assert.Null(anna.Place);
        Assert.Equal(anna.Subtitle, anna.ShiftText);
        Assert.Equal(anna.Subtitle, anna.SecondLine);
    }

    [Fact]
    public async Task Der_Hinweis_am_Kopf_einer_Person_nennt_Dienstzeit_Standort_und_Sprachen_in_hoechstens_fuenf_Zeilen()
    {
        var day = TestData.Day() with { Elsewhere = [new CalendarElsewhere(Dora.Id, "Graz", TestData.At(10), TestData.At(18))] };
        var speaking = Dora with { Languages = ["en", "fr"] };
        var vm = await OpenAsync(TeamWith(speaking), day);
        vm.ShowAllStaff = true;

        var dora = vm.Columns.Single(c => c.Title == "Dora");
        Assert.Equal(
            [(Icons.Clock, "10:00–18:00"), (Icons.Pin, "Dienst in Graz"), (Icons.Chat, "Sprachen: Deutsch, Englisch, Französisch"), (Icons.Cursor, dora.FilterTip!)],
            dora.HeaderTipLines.Select(l => (l.Icon, l.Text)));

        // Ohne Dienst an einem anderen Standort und ohne Sprachen bleiben Dienstzeit und Klick-Hinweis.
        var anna = vm.Columns.Single(c => c.Title == "Anna");
        Assert.Equal([Icons.Clock, Icons.Cursor], anna.HeaderTipLines.Select(l => l.Icon));

        dora.Alert = new ColumnAlert(MessageSeverity.Warning, "Pause fehlt");
        Assert.Equal(5, dora.HeaderTipLines.Count);
    }

    [Fact]
    public async Task Die_Kopfzeile_wird_unter_1100_Pixel_Breite_kompakt()
    {
        var vm = await OpenAsync(TeamWith(Clara), TestData.Day());

        // Vor der ersten Meldung der Größe bleibt es bei der vollen Form.
        Assert.False(vm.IsCompactHeader);
        var changes = new List<string?>();
        vm.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

        vm.SetViewport(1200, 800);
        Assert.False(vm.IsCompactHeader);
        Assert.DoesNotContain(nameof(CalendarViewModel.IsCompactHeader), changes);

        vm.SetViewport(1000, 800);
        Assert.True(vm.IsCompactHeader);
        Assert.Contains(nameof(CalendarViewModel.IsCompactHeader), changes);
        // Kompakt: Symbol und Zahl, der Text steht im Hinweis.
        Assert.Equal(vm.Overview!.Appointments.ToString(System.Globalization.CultureInfo.InvariantCulture), vm.OverviewCompact);
        Assert.Empty(vm.AllStaffLabel);

        vm.SetViewport(1100, 800);
        Assert.False(vm.IsCompactHeader);
    }

    [Fact]
    public async Task Beim_Tageswechsel_steht_bis_zum_Laden_Wird_geladen_statt_der_Termine_des_alten_Tags()
    {
        var tuesday = $"GET /api/locations/{TestData.LocationId}/calendar?date=2027-03-02";
        var answer = new TaskCompletionSource();
        var api = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { TestData.Location })
            .On($"GET /api/locations/{TestData.LocationId}/resources", TestData.Resources)
            .On($"GET /api/locations/{TestData.LocationId}/calendar?date=2027-03-01", TestData.Day(TestData.Appointment(10, TestData.Anna)))
            .On(tuesday, TestData.Day() with { Date = TestData.Monday.AddDays(1) })
            .Hold(tuesday, answer.Task);
        var vm = new CalendarViewModel(api.Client(), TestData.Reception(), null, new FixedTime());
        await vm.InitializeAsync();
        await vm.LoadAsync();
        Assert.False(vm.IsDayLoading);

        vm.NextDayCommand.Execute(null);

        // Handtest T-253: bis zur Antwort stand der Montag mit „1 Termine“ unter „Dienstag“; ein Klick traf einen Termin vom falschen Tag.
        Assert.True(vm.IsDayLoading);
        Assert.Equal("Wird geladen …", vm.OverviewChip);

        answer.SetResult();
        for (var i = 0; i < 200 && vm.IsDayLoading; i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.False(vm.IsDayLoading);
        Assert.StartsWith("0 Termine", vm.OverviewChip, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Scheitert_der_Tageswechsel_steht_kein_Termin_des_alten_Tags_unter_dem_neuen_Datum()
    {
        var api = DayApi();
        var vm = await OpenedAsync(api);
        Assert.StartsWith("1 Termin ·", vm.OverviewChip, StringComparison.Ordinal);
        api.Down = true;

        vm.NextDayCommand.Execute(null);
        await UntilAsync(() => !vm.IsDayLoading);

        Assert.NotNull(vm.Error);
        Assert.True(vm.IsDayMissing);
        Assert.DoesNotContain(vm.Columns.SelectMany(c => c.Items), i => i.Appointment is not null);
        Assert.Empty(vm.Upcoming);
        Assert.Equal("–", vm.OverviewChip);

        // Zurück mit Verbindung: der Tag ist wieder da.
        api.Down = false;
        vm.PreviousDayCommand.Execute(null);
        await UntilAsync(() => !vm.IsDayLoading);
        Assert.False(vm.IsDayMissing);
        Assert.StartsWith("1 Termin ·", vm.OverviewChip, StringComparison.Ordinal);
    }

    /// <summary>Ohne Verbindung merkt die App Termine vor; ein nicht geladener Tag ist unbekannt, nicht geschlossen und nicht ohne Dienst.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Am_nicht_geladenen_Tag_oeffnet_sich_ein_neuer_Termin_ohne_falschen_Hinweis(bool byRoom)
    {
        var api = DayApi();
        var vm = await OpenedAsync(api);
        vm.ByRoom = byRoom;
        api.Down = true;
        vm.NextDayCommand.Execute(null);
        await UntilAsync(() => !vm.IsDayLoading);

        vm.NewAppointmentCommand.Execute(null);

        Assert.True(vm.IsDayMissing);
        Assert.Null(vm.OffDuty);
        Assert.False(vm.CanToggleAllStaff);
        var booking = Assert.IsType<BookingViewModel>(vm.Booking);
        Assert.Equal(TestData.Monday.AddDays(1), booking.Date);
        Assert.False(booking.HasDayNotice);
    }

    [Fact]
    public async Task Scheitert_der_Standortwechsel_waehrend_ein_Tag_laedt_endet_das_Laden_und_nichts_bleibt_vom_alten_Standort()
    {
        var gate = new TaskCompletionSource();
        var graz = TestData.Location with { Id = Guid.NewGuid(), Name = "Graz" };
        var api = DayApi().On("GET /api/locations", new List<LocationDto> { TestData.Location, graz })
            .Hold($"GET /api/locations/{TestData.LocationId}/calendar?date=2027-03-02", gate.Task);
        var vm = await OpenedAsync(api);
        Assert.NotEmpty(vm.Upcoming);
        vm.NextDayCommand.Execute(null);
        Assert.True(vm.IsDayLoading);

        // Graz hat keine Ressourcen im Stub: das Laden scheitert.
        vm.Location = graz;
        await UntilAsync(() => vm.Error is not null);

        Assert.False(vm.IsDayLoading);
        Assert.True(vm.IsDayMissing);
        Assert.Empty(vm.Upcoming);
        gate.SetResult();
    }

    [Fact]
    public async Task Scheitert_nur_das_Aktualisieren_bleibt_der_Tag_stehen()
    {
        var api = DayApi();
        var vm = await OpenedAsync(api);
        api.Down = true;

        await vm.LoadAsync();

        Assert.False(vm.IsDayMissing);
        Assert.Single(vm.Columns.SelectMany(c => c.Items), i => i.Appointment is not null);
    }

    [Fact]
    public async Task Eine_ueberholte_Fehlantwort_raeumt_den_richtigen_Tag_nicht_weg()
    {
        // Der Dienstag hat keine Antwort im Stub und scheitert erst, wenn der Montag längst wieder dasteht.
        var gate = new TaskCompletionSource();
        var api = DayApi().Hold($"GET /api/locations/{TestData.LocationId}/calendar?date=2027-03-02", gate.Task);
        var vm = await OpenedAsync(api);

        vm.NextDayCommand.Execute(null);
        vm.PreviousDayCommand.Execute(null);
        await UntilAsync(() => !vm.IsDayLoading);
        gate.SetResult();
        await Task.Delay(100, TestContext.Current.CancellationToken);

        Assert.False(vm.IsDayMissing);
        Assert.Null(vm.Error);
        Assert.Single(vm.Columns.SelectMany(c => c.Items), i => i.Appointment is not null);
    }

    private static StubApi DayApi() => new StubApi()
        .On("GET /api/locations", new List<LocationDto> { TestData.Location })
        .On($"GET /api/locations/{TestData.LocationId}/resources", TestData.Resources)
        .On($"GET /api/locations/{TestData.LocationId}/calendar?date=2027-03-01", TestData.Day(TestData.Appointment(10, TestData.Anna)));

    private static async Task<CalendarViewModel> OpenedAsync(StubApi api)
    {
        var vm = new CalendarViewModel(api.Client(), TestData.Reception(), null, new FixedTime());
        await vm.InitializeAsync();
        await vm.LoadAsync();
        return vm;
    }

    private static async Task UntilAsync(Func<bool> done)
    {
        for (var i = 0; i < 200 && !done(); i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.True(done());
    }
}
