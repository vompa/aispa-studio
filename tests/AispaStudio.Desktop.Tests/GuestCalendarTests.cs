using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Input;

namespace AispaStudio.Desktop.Tests;

/// <summary>Gast ohne Namen im Kalender: <c>CustomerId</c> bleibt die buchende Person, die Oberfläche darf sie nicht als den Gast zeigen (T-261, T-262).</summary>
public sealed class GuestCalendarTests
{
    private static readonly TimeZoneInfo Vienna = TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => TestData.At(10);

        public override TimeZoneInfo LocalTimeZone => Vienna;
    }

    private static AppointmentDto Guest() => TestData.Appointment(10, TestData.Anna) with { PlaceholderGuest = 2 };

    private static StubApi Api(AppointmentDto appointment, CalendarGuest? booker = null) => new StubApi()
        .On("GET /api/locations", new List<LocationDto> { TestData.Location })
        .On($"GET /api/locations/{TestData.LocationId}/resources", TestData.Resources)
        .On($"GET /api/locations/{TestData.LocationId}/calendar?date=2027-03-01", booker is null ? TestData.Day(appointment) : TestData.Day(appointment) with { Guests = [booker] });

    private static async Task<CalendarViewModel> OpenAsync(AppointmentDto appointment, StubApi? api = null)
    {
        var vm = new CalendarViewModel((api ?? Api(appointment)).Client(), TestData.Reception(), null, new FixedTime());
        await vm.InitializeAsync();
        await vm.LoadAsync();
        vm.Mark(vm.Columns[0].Items[0]);
        return vm;
    }

    [Fact]
    public async Task Strg_Enter_oeffnet_beim_Gast_ohne_Namen_nicht_die_Karte_der_buchenden_Person()
    {
        var vm = await OpenAsync(Guest());
        var opened = new List<Guid>();
        vm.CustomerRequested = id =>
        {
            opened.Add(id);
            return Task.CompletedTask;
        };

        vm.HandleKey(Key.Enter, KeyModifiers.Control);

        Assert.Empty(opened);
        Assert.Contains("Gast 2 · Name folgt", vm.Toast.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Verschieben_zu_einer_anderen_Person_meldet_beim_Gast_ohne_Namen_keine_feste_Therapeutin()
    {
        var appointment = Guest();
        var api = Api(appointment, new CalendarGuest(appointment.CustomerId, 0, 0, 0, null, null, new CustomerBookingPreferences(TestData.Anna.Id, EmployeeFixed: true)));
        var vm = await OpenAsync(appointment, api);
        api.On($"POST /api/appointments/{appointment.Id}/move", appointment with { EmployeeId = TestData.Ben.Id, UpdatedAt = TestData.At(9) });

        vm.HandleKey(Key.Right, KeyModifiers.Alt);
        for (var i = 0; i < 100 && !vm.CanUndo; i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.True(vm.CanUndo);
        Assert.Null(vm.Problem);
    }

    [Fact]
    public async Task F_ist_beim_Gast_ohne_Namen_gesperrt_und_sagt_warum()
    {
        var vm = await OpenAsync(Guest());

        vm.HandleKey(Key.F, KeyModifiers.None);

        Assert.Null(vm.Booking);
        Assert.Contains("Kein Folgetermin", vm.Toast.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Die_Suche_nach_der_buchenden_Person_findet_den_Termin_und_zeigt_Gast_n()
    {
        var vm = await OpenAsync(Guest());

        await vm.SearchAsync("eva");

        Assert.Equal("Gast 2 · Name folgt", Assert.Single(vm.SearchHits).Title);
    }

    private static async Task<string?> ConfirmErrorAsync(object body, HttpStatusCode status)
    {
        var customerId = Guid.NewGuid();
        var scanId = Guid.NewGuid();
        var path = $"api/customers/{customerId}/anamnesis";
        var scan = new AnamnesisScanDto(scanId, customerId, null, AnamnesisScanStatus.ReadyForReview, TestData.At(9), "Manuell",
            [new ExtractedAnswer("allergy", false, null, false, null)], "Eva Muster", false, true, null, null);
        var form = new AnamnesisFormDefinition("1", "de", "", "", [new AnamnesisQuestion("allergy", AnamnesisQuestionKind.YesNo, "Allergien", null, true)]);
        var api = new StubApi()
            .On($"GET /{path}/scans/{scanId}", scan)
            .On("GET /api/online/anamnesis/form?language=de", form)
            .On($"POST /{path}/scans/{scanId}/confirm", body, status);
        using var dialog = new ScanReviewDialogViewModel(api.Client(), path, scanId, new FixedTime(), _ => { });
        await dialog.LoadAsync();
        dialog.IsSigned = true;

        await dialog.AcceptCommand.ExecuteAsync(null);

        return dialog.Error;
    }

    [Fact]
    public async Task Foto_pruefen_meldet_nach_dem_Laden_der_Fragen_dass_Uebernehmen_moeglich_ist()
    {
        var customerId = Guid.NewGuid();
        var scanId = Guid.NewGuid();
        var path = $"api/customers/{customerId}/anamnesis";
        var scan = new AnamnesisScanDto(scanId, customerId, null, AnamnesisScanStatus.ReadyForReview, TestData.At(9), "Manuell", [], null, false, null, null, null);
        var form = new AnamnesisFormDefinition("1", "de", "", "", [new AnamnesisQuestion("allergy", AnamnesisQuestionKind.YesNo, "Allergien", null, true)]);
        var api = new StubApi()
            .On($"GET /{path}/scans/{scanId}", scan)
            .On("GET /api/online/anamnesis/form?language=de", form);
        using var dialog = new ScanReviewDialogViewModel(api.Client(), path, scanId, new FixedTime(), _ => { });
        var reported = new List<string?>();
        dialog.PropertyChanged += (_, e) => reported.Add(e.PropertyName);
        Assert.False(dialog.CanAccept);

        await dialog.LoadAsync();

        Assert.True(dialog.CanAccept);
        Assert.Contains(nameof(ScanReviewDialogViewModel.CanAccept), reported);
    }

    [Fact]
    public async Task Foto_bestaetigen_zeigt_den_Grund_des_Servers()
    {
        var error = await ConfirmErrorAsync(new { detail = "Der Bogen gehört zu einem anderen Gast." }, HttpStatusCode.Conflict);

        Assert.Contains("Der Bogen gehört zu einem anderen Gast.", error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Foto_bestaetigen_zeigt_bei_einem_Serverfehler_den_Text_mit_Weg_statt_der_Fehlerueberschrift()
    {
        var error = await ConfirmErrorAsync(new { title = "An error occurred while processing your request.", status = 500 }, HttpStatusCode.InternalServerError);

        Assert.DoesNotContain("An error occurred", error, StringComparison.Ordinal);
        Assert.Contains("Alle Fragen", error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Kommt_spaeter_nennt_beim_Gast_ohne_Namen_den_Gast_und_nicht_die_buchende_Person()
    {
        var guest = Guest();
        var api = Api(guest).On($"PUT /api/appointments/{guest.Id}/late", guest with { LateMinutes = 15 });
        var vm = await OpenAsync(guest, api);

        await vm.ReportLateAsync(guest, 15);

        Assert.Contains("Gast 2 · Name folgt", vm.Toast.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Eva", vm.Toast.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Vormerkung_ohne_Verbindung_nennt_beim_Gast_ohne_Namen_den_Gast_bei_Absage_und_gemeinsamem_Einchecken()
    {
        var group = Guid.NewGuid();
        var named = TestData.Appointment(10, TestData.Anna) with { GroupId = group };
        var guest = TestData.Appointment(10, TestData.Ben) with { GroupId = group, PlaceholderGuest = 2, CustomerId = named.CustomerId };
        var stub = Api(named);
        stub.On($"GET /api/locations/{TestData.LocationId}/calendar?date=2027-03-01", TestData.Day(named, guest));
        var cache = new OfflineCache(new MemoryOfflineStore(), new FixedTime()) { Tenant = TestData.Reception().Access!.TenantId };
        var vm = new CalendarViewModel(stub.Client(cache), TestData.Reception(), null, new FixedTime());
        await vm.InitializeAsync();
        await vm.LoadAsync();
        vm.Mark(vm.Columns.SelectMany(c => c.Items).First(i => i.Appointment?.Id == guest.Id));
        vm.HandleKey(Key.Enter, KeyModifiers.None);
        var panel = vm.Selected!;
        stub.Down = true;

        await panel.CheckInGroupCommand.ExecuteAsync(null);
        await panel.CancelAppointmentCommand.ExecuteAsync(null);

        var pending = cache.Pending.Select(p => p.Description).ToList();
        Assert.Equal(3, pending.Count);
        Assert.Contains(pending, d => d.StartsWith("Gast 2 · Name folgt", StringComparison.Ordinal) && d.Contains("stornieren", StringComparison.Ordinal));
        Assert.Contains(pending, d => d.StartsWith("Gast 2 · Name folgt", StringComparison.Ordinal) && d.Contains("Eingecheckt", StringComparison.Ordinal));
    }
}
