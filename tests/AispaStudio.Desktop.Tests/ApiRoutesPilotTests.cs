using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Pilot Termine (ADR 0114): Die Routen aus <see cref="ApiRoutes"/>, die die Termin-Masken nutzen, haben Methode und Pfadtext der bisherigen Literale,
/// und ein ohne Verbindung vorgemerkter Aufruf über eine Route ist byte-gleich zu dem über Text (Pfad, Rumpf, <c>CanQueue</c>). Offline-Stand,
/// Vormerken und Cache-Schlüssel bleiben unverändert.
/// </summary>
public sealed class ApiRoutesPilotTests
{
    private static readonly Guid Id = Guid.Parse("3f0c7a52-9d2e-4a6b-8c11-5e7d2b9a4c60");
    private static readonly Guid Other = Guid.Parse("a1b2c3d4-0000-4000-8000-00000000f00d");
    private static readonly Guid Tenant = Guid.Parse("11111111-2222-4333-8444-555555555555");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static (string Method, string Path) Row<TBody, TResult>(ApiRoute<TBody, TResult> route) => (route.Method.Method, route.Path);

    [Fact]
    public void Routen_haben_Methode_und_Pfad_der_bisherigen_Literale()
    {
        var date = new DateOnly(2026, 10, 19);
        (string, string)[] expected =
        [
            ("POST", $"api/appointments/{Id}/deposit/request"),
            ("POST", $"api/appointments/{Id}/deposit-return"),
            ("PUT", $"api/appointments/{Id}/guest"),
            ("PUT", $"api/appointments/{Id}/note"),
            ("POST", $"api/appointments/{Id}/series/preview"),
            ("POST", $"api/appointments/{Id}/series"),
            ("POST", $"api/appointments/{Id}/series/cancel-following"),
            ("POST", $"api/appointments/{Id}/platform-accepted"),
            ("POST", $"api/appointments/{Id}/cancel"),
            ("PUT", $"api/appointments/{Id}/times"),
            ("POST", $"api/appointments/{Id}/status"),
            ("POST", $"api/appointments/{Id}/move"),
            ("POST", "api/appointments"),
            ("PUT", $"api/appointments/{Id}/late"),
            ("PUT", $"api/appointments/{Id}/room-care"),
            ("POST", $"api/appointments/{Id}/restore"),
            ("POST", $"api/locations/{Id}/appointment-groups/{Other}/cancel"),
            ("POST", $"api/locations/{Id}/appointment-groups/{Other}/move"),
            ("PUT", $"api/locations/{Id}/roster/{Other}/{date:yyyy-MM-dd}"),
            ("POST", $"api/locations/{Id}/calendar-notes"),
            ("PATCH", $"api/calendar-notes/{Id}"),
            ("DELETE", $"api/calendar-notes/{Id}"),
            ("PATCH", $"api/blocks/{Id}"),
            ("DELETE", $"api/blocks/{Id}"),
            ("POST", "api/gap-chains"),
            ("PUT", $"api/calendar-subscriptions/{Id}/show"),
            ("POST", $"api/calendar-subscriptions/{Id}/active"),
            ("POST", $"api/calendar-subscriptions/{Id}/report"),
            ("POST", $"api/calendar-subscriptions/{Id}/fetch"),
            ("POST", $"api/calendar-subscriptions/notices/{Id}/resolve"),
            ("POST", $"api/waitlist/{Id}/close"),
        ];
        (string, string)[] actual =
        [
            Row(ApiRoutes.Appointments.RequestDeposit(Id)),
            Row(ApiRoutes.Appointments.ReturnDeposit(Id)),
            Row(ApiRoutes.Appointments.AssignPlaceholderGuest(Id)),
            Row(ApiRoutes.Appointments.ChangeAppointmentNote(Id)),
            Row(ApiRoutes.Appointments.PreviewAppointmentSeries(Id)),
            Row(ApiRoutes.Appointments.CreateAppointmentSeries(Id)),
            Row(ApiRoutes.Appointments.CancelAppointmentSeriesFrom(Id)),
            Row(ApiRoutes.Appointments.ConfirmAppointmentPlatformAccepted(Id)),
            Row(ApiRoutes.Appointments.CancelAppointment(Id)),
            Row(ApiRoutes.Appointments.ChangeAppointmentTimes(Id)),
            Row(ApiRoutes.Appointments.ChangeAppointmentStatus(Id)),
            Row(ApiRoutes.Appointments.MoveAppointment(Id)),
            Row(ApiRoutes.Appointments.BookAppointment()),
            Row(ApiRoutes.Appointments.ReportLateArrival(Id)),
            Row(ApiRoutes.Appointments.CheckRoomCare(Id)),
            Row(ApiRoutes.Appointments.RestoreAppointment(Id)),
            Row(ApiRoutes.Locations.CancelAppointmentGroup(Id, Other)),
            Row(ApiRoutes.Locations.MoveAppointmentGroup(Id, Other)),
            Row(ApiRoutes.Locations.PlanRosterDay(Id, Other, date)),
            Row(ApiRoutes.Locations.CreateCalendarNote(Id)),
            Row(ApiRoutes.CalendarNotes.ChangeCalendarNote(Id)),
            Row(ApiRoutes.CalendarNotes.DeleteCalendarNote(Id)),
            Row(ApiRoutes.Blocks.ChangeBlock(Id)),
            Row(ApiRoutes.Blocks.DeleteBlock(Id)),
            Row(ApiRoutes.GapChains.MoveGapChain()),
            Row(ApiRoutes.CalendarSubscriptions.SetCalendarSubscriptionShow(Id)),
            Row(ApiRoutes.CalendarSubscriptions.SetCalendarSubscriptionActive(Id)),
            Row(ApiRoutes.CalendarSubscriptions.ReportCalendarSubscriptionDay(Id)),
            Row(ApiRoutes.CalendarSubscriptions.FetchCalendarSubscription(Id)),
            Row(ApiRoutes.CalendarSubscriptions.ResolveCalendarSubscriptionNotice(Id)),
            Row(ApiRoutes.Waitlist.CloseWaitlistEntry(Id)),
        ];

        Assert.Equal(expected, actual);
    }

    [Fact]
    public async Task Vorgemerkter_Termin_ueber_Route_ist_byte_gleich_zu_dem_ueber_Text()
    {
        var start = SpaSample.Selected.Start;
        var move = new MoveAppointmentRequest(start.AddHours(1), Guid.Parse("00000000-0000-4000-8000-000000000001"), null, null, 3);
        var status = new AppointmentStatusChange(AppointmentStatus.CheckedIn, 3);
        var cancel = new CancelAppointmentRequest("Gast krank", 3);

        await AssertSameQueue(
            api => api.PostOrQueueAsync(ApiRoutes.Appointments.MoveAppointment(Id), move, "verschoben", SpaSample.Selected, ct: Ct),
            api => api.PostOrQueueAsync($"api/appointments/{Id}/move", move, "verschoben", SpaSample.Selected, ct: Ct));
        await AssertSameQueue(
            api => api.PostOrQueueAsync(ApiRoutes.Appointments.ChangeAppointmentStatus(Id), status, "eingecheckt", SpaSample.Selected, ct: Ct),
            api => api.PostOrQueueAsync($"api/appointments/{Id}/status", status, "eingecheckt", SpaSample.Selected, ct: Ct));
        await AssertSameQueue(
            api => api.PostOrQueueAsync(ApiRoutes.Appointments.CancelAppointment(Id), cancel, "storniert", SpaSample.Selected, ct: Ct),
            api => api.PostOrQueueAsync($"api/appointments/{Id}/cancel", cancel, "storniert", SpaSample.Selected, ct: Ct));
    }

    [Fact]
    public async Task Vorgemerkte_Buchung_mit_queuedBody_ist_byte_gleich_zu_der_ueber_Text()
    {
        var request = new AppointmentRequest(SpaSample.LocationId, Guid.NewGuid(), Guid.NewGuid(), SpaSample.Selected.Start, null, null, null, "Notiz",
            ClientId: Guid.Parse("00000000-0000-7000-8000-000000000002"));
        var queued = request with { RulesConfirmed = true };

        await AssertSameQueue(
            api => api.PostOrQueueAsync(ApiRoutes.Appointments.BookAppointment(), request, "gebucht", SpaSample.Selected, queued, Ct),
            api => api.PostOrQueueAsync("api/appointments", request, "gebucht", SpaSample.Selected, queued, Ct));
        await AssertSameQueue(
            api => api.PostOrQueueAsync(ApiRoutes.Appointments.BookAppointment(), request, "gebucht", SpaSample.Selected, ct: Ct),
            api => api.PostOrQueueAsync("api/appointments", request, "gebucht", SpaSample.Selected, ct: Ct));
    }

    [Fact]
    public void Pfade_der_Routen_sind_vormerkbar()
    {
        Assert.True(OfflineCache.CanQueue(ApiRoutes.Appointments.MoveAppointment(Id).Path));
        Assert.True(OfflineCache.CanQueue(ApiRoutes.Appointments.ChangeAppointmentStatus(Id).Path));
        Assert.True(OfflineCache.CanQueue(ApiRoutes.Appointments.CancelAppointment(Id).Path));
        Assert.True(OfflineCache.CanQueue(ApiRoutes.Appointments.BookAppointment().Path));
    }

    [Fact]
    public async Task PostOrQueueAsync_nimmt_nur_POST()
    {
        var api = new StubApi().Client();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            api.PostOrQueueAsync(new ApiRoute<MoveAppointmentRequest, AppointmentDto>(HttpMethod.Put, "api/appointments/x/move"),
                new MoveAppointmentRequest(SpaSample.Selected.Start, null, null, null), "x", SpaSample.Selected, ct: Ct));
    }

    [Fact]
    public async Task SendAsync_sendet_Methode_Pfad_und_Rumpf_wie_der_Aufruf_mit_Text()
    {
        var change = new AppointmentStatusChange(AppointmentStatus.CheckedIn, 5);
        var answer = SpaSample.Selected;
        var viaRoute = new StubApi().On($"POST /api/appointments/{Id}/status", answer);
        var viaText = new StubApi().On($"POST /api/appointments/{Id}/status", answer);

        var first = await viaRoute.Client().SendAsync(ApiRoutes.Appointments.ChangeAppointmentStatus(Id), change, Ct);
        var second = await viaText.Client().PostAsync<AppointmentDto>($"api/appointments/{Id}/status", change, Ct);

        Assert.Equal(second.Value, first.Value);
        Assert.Equal(viaText.Calls, viaRoute.Calls);
        Assert.Equal(viaText.Requests, viaRoute.Requests);
        Assert.Equal($"/api/v1/appointments/{Id}/status", Assert.Single(viaRoute.Requests));
    }

    [Fact]
    public async Task SendAsync_ohne_Rumpf_sendet_keinen()
    {
        var stub = new StubApi().On($"DELETE /api/blocks/{Id}", null);

        var result = await stub.Client().SendAsync(ApiRoutes.Blocks.DeleteBlock(Id), Ct);

        Assert.True(result.Ok);
        Assert.Equal(($"DELETE /api/blocks/{Id}", (string?)null), Assert.Single(stub.Calls));
    }

    private static async Task AssertSameQueue(Func<ApiClient, Task<ApiResult<AppointmentDto>>> viaRoute, Func<ApiClient, Task<ApiResult<AppointmentDto>>> viaText)
    {
        var routed = await Queue(viaRoute);
        var texted = await Queue(viaText);

        Assert.Equal(texted.Path, routed.Path);
        Assert.Equal(texted.Body, routed.Body);
        Assert.Equal(texted.Description, routed.Description);
        Assert.Equal(texted.TenantId, routed.TenantId);
        Assert.Equal(texted.Preview, routed.Preview);
    }

    /// <summary>Ruft ohne Verbindung auf und gibt den einen vorgemerkten Aufruf zurück.</summary>
    private static async Task<PendingChange> Queue(Func<ApiClient, Task<ApiResult<AppointmentDto>>> call)
    {
        var cache = new OfflineCache(new MemoryOfflineStore())
        {
            Tenant = Tenant,
        };
        var stub = new StubApi { Down = true };
        var result = await call(stub.Client(cache));

        Assert.True(result.Queued);
        return Assert.Single(cache.Pending);
    }
}
