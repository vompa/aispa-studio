using System.Net;
using System.Net.Http.Json;
using AispaStudio.Api.Closures;
using AispaStudio.Api.Data;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Rückgängig für Stornieren und Einchecken (Ä95, Ä97): eine Stornierung lässt sich zurücknehmen, solange Zeit, Person und Raum frei sind; das Einchecken, solange nicht kassiert ist.
/// Die Nachricht an den Gast aus Slice 73 wartet noch (dann geht sie nie raus) oder ist schon raus (dann gibt es auf Wunsch eine Korrektur).
/// </summary>
public sealed class AppointmentUndoTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly DateOnly Day = TestSpa.Monday.AddDays(7);

    private static string Path(AppointmentDto appointment, string tail) => $"/api/appointments/{appointment.Id}/{tail}";

    private static Task<AppointmentDto> CancelAsync(TestSpa spa, AppointmentDto appointment) =>
        spa.PostAsync<AppointmentDto>(Path(appointment, "cancel"), new CancelAppointmentRequest("Versehen"), Ct);

    private static Task<AppointmentDto> RestoreAsync(TestSpa spa, AppointmentDto appointment, RestoreAppointmentRequest? request = null) =>
        spa.PostAsync<AppointmentDto>(Path(appointment, "restore"), request ?? new RestoreAppointmentRequest(), Ct);

    private static Task<HttpResponseMessage> RestoreRawAsync(TestSpa spa, AppointmentDto appointment, RestoreAppointmentRequest? request = null) =>
        spa.Client.PostAsJsonAsync(Path(appointment, "restore"), request ?? new RestoreAppointmentRequest(), TestSpa.Json, Ct);

    private static Task<HttpResponseMessage> SetStatusRawAsync(TestSpa spa, AppointmentDto appointment, AppointmentStatus status) =>
        spa.Client.PostAsJsonAsync(Path(appointment, "status"), new AppointmentStatusChange(status), TestSpa.Json, Ct);

    [Fact]
    public async Task Given_ein_stornierter_Termin_When_die_Stornierung_zurueckgenommen_wird_Then_steht_er_wieder_auf_Gebucht_und_blockiert_die_Zeit()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var booked = await spa.BookOkAsync(TestSpa.At(10, 0, Day), Ct);
        var cancelled = await CancelAsync(spa, booked);
        Assert.Equal(AppointmentStatus.Cancelled, cancelled.Status);

        var restored = await RestoreAsync(spa, cancelled);

        Assert.Equal(AppointmentStatus.Booked, restored.Status);
        Assert.Equal((booked.Start, booked.EmployeeId, booked.RoomId), (restored.Start, restored.EmployeeId, restored.RoomId));
        // Die Zeit ist wieder belegt: dieselbe Person zur selben Zeit lässt sich nicht noch einmal buchen.
        var second = await spa.BookAsync(TestSpa.At(10, 0, Day), Ct, employee: booked.EmployeeId, room: booked.RoomId);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Given_ein_stornierter_Termin_dessen_Zeit_inzwischen_belegt_ist_When_zurueckgenommen_Then_nennt_die_Antwort_den_Konflikt_und_der_Termin_bleibt_storniert()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var booked = await spa.BookOkAsync(TestSpa.At(10, 0, Day), Ct);
        var cancelled = await CancelAsync(spa, booked);
        var other = await spa.BookOkAsync(TestSpa.At(10, 0, Day), Ct, employee: booked.EmployeeId, room: booked.RoomId);

        var response = await RestoreRawAsync(spa, cancelled);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var rejected = (await response.Content.ReadFromJsonAsync<BookingRejected>(TestSpa.Json, Ct))!;
        Assert.Contains(rejected.Conflicts, c => c.AppointmentId == other.Id);
        var again = await spa.GetAsync<AppointmentDto>($"/api/appointments/{cancelled.Id}", Ct);
        Assert.Equal(AppointmentStatus.Cancelled, again.Status);
    }

    [Fact]
    public async Task Given_ein_stornierter_Termin_mit_belegter_Zeit_When_mit_neuem_Beginn_zurueckgenommen_Then_steht_er_dort_auf_Gebucht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var booked = await spa.BookOkAsync(TestSpa.At(10, 0, Day), Ct);
        var cancelled = await CancelAsync(spa, booked);
        await spa.BookOkAsync(TestSpa.At(10, 0, Day), Ct, employee: booked.EmployeeId, room: booked.RoomId);

        var restored = await RestoreAsync(spa, cancelled, new RestoreAppointmentRequest(TestSpa.At(15, 0, Day)));

        Assert.Equal(AppointmentStatus.Booked, restored.Status);
        Assert.Equal(TestSpa.At(15, 0, Day), restored.Start);
    }

    /// <summary>Anna arbeitet montags nur bis 17 Uhr, das Spa hat bis 20 Uhr offen: 18 Uhr geht nur mit „Trotzdem buchen“ der Rezeption.</summary>
    private static async Task<AppointmentDto> BookOutsideDutyAsync(TestSpa spa)
    {
        var response = await spa.Client.PostAsJsonAsync("/api/appointments", new AppointmentRequest(
            spa.Location.Id, spa.MassageTreatment.Id, spa.Customer.Id, TestSpa.At(18, 0, Day), spa.Anna.Id, null, null, null, OutsideHoursConfirmed: true), TestSpa.Json, Ct);
        return await TestSpa.ReadAsync<AppointmentDto>(response, Ct);
    }

    [Fact]
    public async Task Given_ein_ausserhalb_des_Dienstes_bestaetigt_gebuchter_Termin_When_die_Stornierung_zur_alten_Zeit_zurueckgenommen_wird_Then_steht_er_wieder_auf_Gebucht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var booked = await BookOutsideDutyAsync(spa);
        var cancelled = await CancelAsync(spa, booked);

        var restored = await RestoreAsync(spa, cancelled);

        Assert.Equal(AppointmentStatus.Booked, restored.Status);
        Assert.Equal((booked.Start, booked.EmployeeId), (restored.Start, restored.EmployeeId));
    }

    [Fact]
    public async Task Given_ein_ausserhalb_des_Dienstes_gebuchter_Termin_When_mit_neuem_Beginn_ausserhalb_des_Dienstes_zurueckgenommen_Then_bleibt_die_Ablehnung()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var cancelled = await CancelAsync(spa, await BookOutsideDutyAsync(spa));

        var response = await RestoreRawAsync(spa, cancelled, new RestoreAppointmentRequest(TestSpa.At(19, 0, Day)));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var again = await spa.GetAsync<AppointmentDto>($"/api/appointments/{cancelled.Id}", Ct);
        Assert.Equal(AppointmentStatus.Cancelled, again.Status);
    }

    [Fact]
    public async Task Given_ein_ausserhalb_des_Dienstes_gebuchter_Termin_dessen_Zeit_inzwischen_belegt_ist_When_zur_alten_Zeit_zurueckgenommen_Then_bleibt_die_Ablehnung()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var booked = await BookOutsideDutyAsync(spa);
        var cancelled = await CancelAsync(spa, booked);
        await spa.Client.PostAsJsonAsync("/api/appointments", new AppointmentRequest(
            spa.Location.Id, spa.MassageTreatment.Id, spa.Customer.Id, booked.Start, spa.Anna.Id, booked.RoomId, null, null, OutsideHoursConfirmed: true), TestSpa.Json, Ct);

        var response = await RestoreRawAsync(spa, cancelled);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Ein_Termin_der_nicht_storniert_ist_laesst_sich_nicht_zuruecknehmen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var booked = await spa.BookOkAsync(TestSpa.At(10, 0, Day), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, (await RestoreRawAsync(spa, booked)).StatusCode);
    }

    [Fact]
    public async Task Given_ein_eingecheckter_Termin_When_Booked_gesetzt_wird_Then_steht_er_wieder_auf_Gebucht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var booked = await spa.BookOkAsync(TestSpa.At(10, 0, Day), Ct);
        await spa.SetStatusAsync(booked.Id, AppointmentStatus.CheckedIn, Ct);

        var back = await spa.PostAsync<AppointmentDto>(Path(booked, "status"), new AppointmentStatusChange(AppointmentStatus.Booked), Ct);

        Assert.Equal(AppointmentStatus.Booked, back.Status);
    }

    [Fact]
    public async Task Given_ein_erledigter_oder_kassierter_Termin_When_Booked_gesetzt_wird_Then_lehnt_die_API_ab()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var done = await spa.BookOkAsync(TestSpa.At(10, 0, Day), Ct);
        await spa.SetStatusAsync(done.Id, AppointmentStatus.Completed, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, (await SetStatusRawAsync(spa, done, AppointmentStatus.Booked)).StatusCode);

        // Eingecheckt, aber schon auf einer Rechnung der Kassa: kassiert.
        var register = await spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(
            spa.Location.Id, $"A-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien\nATU12345678",
            "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);
        var billed = await spa.BookOkAsync(TestSpa.At(13, 0, Day), Ct);
        await spa.SetStatusAsync(billed.Id, AppointmentStatus.CheckedIn, Ct);
        await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [billed.Id]), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, (await SetStatusRawAsync(spa, billed, AppointmentStatus.Booked)).StatusCode);

        // Der Kalender des Tages nennt den kassierten Termin, damit die App den Eintrag gar nicht erst anbietet.
        var day = await spa.GetAsync<CalendarDay>($"/api/locations/{spa.Location.Id}/calendar?date={Day:yyyy-MM-dd}", Ct);
        Assert.Equal([billed.Id], day.BilledAppointmentIds);
    }

    [Fact]
    public async Task Given_ein_bezahlter_ein_geparkter_und_ein_stornierter_Beleg_When_der_Kalendertag_geladen_wird_Then_nennt_er_nur_den_bezahlten_Termin_als_abgerechnet()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(
            spa.Location.Id, $"A-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien\nATU12345678",
            "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);
        var paid = await spa.BookOkAsync(TestSpa.At(10, 0, Day), Ct, spa.Anna.Id);
        var parked = await spa.BookOkAsync(TestSpa.At(10, 0, Day), Ct, spa.Ben.Id);
        var voided = await spa.BookOkAsync(TestSpa.At(14, 0, Day), Ct, spa.Anna.Id);
        foreach (var appointment in new[] { paid, parked, voided })
        {
            await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        }

        var paidBill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [paid.Id]), Ct);
        await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{paidBill.Id}/checkout", new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, paid.Price, null, null)]), Ct);
        await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [parked.Id]), Ct);
        var voidedBill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [voided.Id]), Ct);
        var receipt = await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{voidedBill.Id}/checkout", new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, voided.Price, null, null)]), Ct);
        await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/void", new VoidRequest("Versehen"), Ct);

        var day = await spa.GetAsync<CalendarDay>($"/api/locations/{spa.Location.Id}/calendar?date={Day:yyyy-MM-dd}", Ct);

        Assert.Equal([paid.Id], day.SettledAppointmentIds);
    }

    [Fact]
    public async Task Ein_gebuchter_oder_nicht_erschienener_Termin_laesst_sich_nicht_auf_Gebucht_setzen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var booked = await spa.BookOkAsync(TestSpa.At(10, 0, Day), Ct);
        var noShow = await spa.BookOkAsync(TestSpa.At(13, 0, Day), Ct);
        await spa.SetStatusAsync(noShow.Id, AppointmentStatus.NoShow, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, (await SetStatusRawAsync(spa, booked, AppointmentStatus.Booked)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SetStatusRawAsync(spa, noShow, AppointmentStatus.Booked)).StatusCode);
    }

    // ---------- Nachricht an den Gast (Slice 73) ----------

    private static CancelClosureAppointmentsRequest Request(AppointmentDto appointment) =>
        new([appointment.Id], "Absage: {Behandlung}", "Guten Tag {Anrede},\n\nleider fällt Ihr Termin ({Behandlung}, {Zeit}) aus.\n\nHerzlich, das Team", false, false);

    private async Task<(TestSpa Spa, CustomerDto Guest, AppointmentDto Cancelled, ClosureDto Closure)> ClosureCancelledAsync(int delayMinutes)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.PutAsync<GuestMessageDelayDto>($"/api/locations/{spa.Location.Id}/guest-message-delay", new GuestMessageDelayDto(delayMinutes), Ct);
        var suffix = Guid.NewGuid().ToString("N");
        var guest = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Ida", $"Mail{suffix}", $"ida-{suffix}@example.at", null, null, null), Ct);
        var appointment = await spa.BookOkAsync(TestSpa.At(9, 30, Day), Ct, customer: guest.Id);
        var closure = await ClosureTests.CreateAsync(spa, ClosureTests.Input(Day, Day));
        await spa.PostAsync<CancelClosureAppointmentsResult>($"{ClosureTests.Path(spa)}/{closure.Id}/cancellation", Request(appointment), Ct);
        return (spa, guest, appointment with { Status = AppointmentStatus.Cancelled }, closure);
    }

    private static async Task<List<ClosureNoticeDto>> NoticesAsync(TestSpa spa, ClosureDto closure) =>
        await spa.GetAsync<List<ClosureNoticeDto>>($"{ClosureTests.Path(spa)}/{closure.Id}/notices", Ct);

    /// <summary>Zurücknehmen zu einer neuen Zeit eine Woche später (die Schließzeit allein verhindert das Zurücknehmen zur alten Zeit nicht).</summary>
    private static RestoreAppointmentRequest ElsewhereRequest(bool correction = false) => new(TestSpa.At(11, 0, Day.AddDays(7)), correction);

    [Fact]
    public async Task Given_die_Nachricht_wartet_noch_When_die_Absage_zurueckgenommen_wird_Then_geht_sie_nie_raus()
    {
        var (spa, guest, cancelled, closure) = await ClosureCancelledAsync(10);
        var notice = Assert.Single(await NoticesAsync(spa, closure));
        Assert.Equal(ClosureNoticeState.Queued, notice.State);
        var info = await spa.GetAsync<AppointmentRestoration>(Path(cancelled, "restoration"), Ct);
        Assert.Equal(CancellationNoticeState.Waiting, info.Notice);

        var restored = await RestoreAsync(spa, cancelled, ElsewhereRequest());

        Assert.Equal(AppointmentStatus.Booked, restored.Status);
        Assert.Equal(ClosureNoticeState.Cancelled, Assert.Single(await NoticesAsync(spa, closure)).State);
        await SendClosureNoticeHandler.Handle(new SendClosureNotice(notice.Id), fixture.Factory.Services.GetRequiredService<IServiceScopeFactory>(), Ct);
        Assert.Empty(fixture.Mailbox.To(guest.Email!));
    }

    [Fact]
    public async Task Given_die_Nachricht_ist_schon_raus_When_mit_Korrektur_zurueckgenommen_Then_bekommt_der_Gast_eine_Korrekturmail()
    {
        var (spa, guest, cancelled, closure) = await ClosureCancelledAsync(0);
        await fixture.Mailbox.WaitForAsync(guest.Email!, m => m.Subject.StartsWith("Absage", StringComparison.Ordinal), Ct);
        var info = await spa.GetAsync<AppointmentRestoration>(Path(cancelled, "restoration"), Ct);
        Assert.Equal(CancellationNoticeState.Sent, info.Notice);

        await RestoreAsync(spa, cancelled, ElsewhereRequest(correction: true));

        var correction = await fixture.Mailbox.WaitForAsync(guest.Email!, m => m.Subject.StartsWith("Ihr Termin", StringComparison.Ordinal), Ct);
        Assert.Contains("Irrtum", correction.Text, StringComparison.Ordinal);
        Assert.Equal(2, (await NoticesAsync(spa, closure)).Count);
    }

    [Fact]
    public async Task Given_die_Nachricht_ist_schon_raus_When_ohne_Korrektur_zurueckgenommen_Then_geht_keine_weitere_Nachricht_raus()
    {
        var (spa, guest, cancelled, closure) = await ClosureCancelledAsync(0);
        await fixture.Mailbox.WaitForAsync(guest.Email!, m => m.Subject.StartsWith("Absage", StringComparison.Ordinal), Ct);

        await RestoreAsync(spa, cancelled, ElsewhereRequest(correction: false));
        await Task.Delay(500, Ct);

        Assert.Single(await NoticesAsync(spa, closure));
        Assert.Single(fixture.Mailbox.To(guest.Email!));
    }

    // ---------- Gescheitertes Zurücknehmen nach zugestellter Absage (T-156) ----------

    private static async Task<List<FailedRestoreDto>> FailedRestoresAsync(TestSpa spa) =>
        await spa.GetAsync<List<FailedRestoreDto>>($"/api/locations/{spa.Location.Id}/failed-restores", Ct);

    /// <summary>Ein anderer Gast belegt Zeit, Person und Raum des abgesagten Termins: zur alten Zeit scheitert das Zurücknehmen.</summary>
    private static Task<AppointmentDto> OccupyAsync(TestSpa spa, AppointmentDto cancelled) =>
        spa.BookOkAsync(cancelled.Start, Ct, employee: cancelled.EmployeeId, room: cancelled.RoomId);

    [Fact]
    public async Task Given_die_Absage_ist_raus_When_das_Zuruecknehmen_scheitert_Then_bleibt_der_Fall_offen_und_die_Korrektur_geht_erst_nach_dem_Wiederherstellen_raus()
    {
        var (spa, guest, cancelled, closure) = await ClosureCancelledAsync(0);
        await fixture.Mailbox.WaitForAsync(guest.Email!, m => m.Subject.StartsWith("Absage", StringComparison.Ordinal), Ct);

        await OccupyAsync(spa, cancelled);

        // Zur alten Zeit ist inzwischen belegt: das Zurücknehmen scheitert, obwohl die Korrektur gewünscht ist.
        var failed = await RestoreRawAsync(spa, cancelled, new RestoreAppointmentRequest(SendCorrection: true));

        Assert.False(failed.IsSuccessStatusCode);
        var open = Assert.Single(await FailedRestoresAsync(spa));
        Assert.Equal((cancelled.Id, cancelled.Start), (open.AppointmentId, open.Start));
        Assert.Single(await NoticesAsync(spa, closure));

        await RestoreAsync(spa, cancelled, ElsewhereRequest(correction: true));

        await fixture.Mailbox.WaitForAsync(guest.Email!, m => m.Subject.StartsWith("Ihr Termin", StringComparison.Ordinal), Ct);
        Assert.Equal(2, (await NoticesAsync(spa, closure)).Count);
        Assert.Empty(await FailedRestoresAsync(spa));
    }

    [Fact]
    public async Task Given_die_Absage_wartet_noch_When_das_Zuruecknehmen_scheitert_Then_steht_kein_offener_Fall()
    {
        var (spa, _, cancelled, _) = await ClosureCancelledAsync(10);
        await OccupyAsync(spa, cancelled);

        var failed = await RestoreRawAsync(spa, cancelled);

        Assert.False(failed.IsSuccessStatusCode);
        Assert.Empty(await FailedRestoresAsync(spa));
    }

    [Fact]
    public async Task Given_die_Absage_ist_raus_When_die_Rueckfrage_die_alte_Zeit_als_belegt_meldet_Then_haelt_der_Server_den_Fall_nur_bei_belegter_Zeit_fest()
    {
        var (spa, guest, cancelled, _) = await ClosureCancelledAsync(0);
        await fixture.Mailbox.WaitForAsync(guest.Email!, m => m.Subject.StartsWith("Absage", StringComparison.Ordinal), Ct);
        var blocked = Path(cancelled, "restoration/blocked");

        // Noch frei: die Meldung des Rechners allein legt keinen Fall an.
        (await spa.Client.PostAsync(blocked, null, Ct)).EnsureSuccessStatusCode();
        Assert.Empty(await FailedRestoresAsync(spa));

        await OccupyAsync(spa, cancelled);
        (await spa.Client.PostAsync(blocked, null, Ct)).EnsureSuccessStatusCode();

        Assert.Equal(cancelled.Id, Assert.Single(await FailedRestoresAsync(spa)).AppointmentId);
    }

    [Fact]
    public async Task Given_ein_offener_Fall_When_fuer_den_Gast_ein_neuer_Termin_gebucht_wird_Then_ist_der_Fall_erledigt()
    {
        var (spa, guest, cancelled, _) = await ClosureCancelledAsync(0);
        await fixture.Mailbox.WaitForAsync(guest.Email!, m => m.Subject.StartsWith("Absage", StringComparison.Ordinal), Ct);
        await OccupyAsync(spa, cancelled);
        await RestoreRawAsync(spa, cancelled);
        Assert.Single(await FailedRestoresAsync(spa));

        await spa.BookOkAsync(TestSpa.At(11, 0, Day.AddDays(7)), Ct, customer: guest.Id);

        Assert.Empty(await FailedRestoresAsync(spa));
    }

    [Fact]
    public async Task Given_zwei_offene_Faelle_desselben_Gastes_When_ein_Ersatztermin_gebucht_wird_Then_bleibt_ein_Fall_offen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.PutAsync<GuestMessageDelayDto>($"/api/locations/{spa.Location.Id}/guest-message-delay", new GuestMessageDelayDto(0), Ct);
        var suffix = Guid.NewGuid().ToString("N");
        var guest = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Ida", $"Mail{suffix}", $"ida-{suffix}@example.at", null, null, null), Ct);
        var first = await spa.BookOkAsync(TestSpa.At(9, 30, Day), Ct, customer: guest.Id);
        var second = await spa.BookOkAsync(TestSpa.At(13, 0, Day), Ct, customer: guest.Id);
        var closure = await ClosureTests.CreateAsync(spa, ClosureTests.Input(Day, Day));
        await spa.PostAsync<CancelClosureAppointmentsResult>($"{ClosureTests.Path(spa)}/{closure.Id}/cancellation", Request(first), Ct);
        await spa.PostAsync<CancelClosureAppointmentsResult>($"{ClosureTests.Path(spa)}/{closure.Id}/cancellation", Request(second), Ct);
        await OccupyAsync(spa, first);
        await OccupyAsync(spa, second);
        Assert.False((await RestoreRawAsync(spa, first)).IsSuccessStatusCode);
        Assert.False((await RestoreRawAsync(spa, second)).IsSuccessStatusCode);
        Assert.Equal(2, (await FailedRestoresAsync(spa)).Count);

        await spa.BookOkAsync(TestSpa.At(11, 0, Day.AddDays(7)), Ct, customer: guest.Id);

        Assert.Single(await FailedRestoresAsync(spa));
    }

    [Fact]
    public async Task Given_ein_Ersatztermin_When_der_Gast_ihn_storniert_Then_lebt_der_Fall_nicht_wieder_auf()
    {
        var (spa, guest, cancelled, _) = await ClosureCancelledAsync(0);
        await fixture.Mailbox.WaitForAsync(guest.Email!, m => m.Subject.StartsWith("Absage", StringComparison.Ordinal), Ct);
        await OccupyAsync(spa, cancelled);
        await RestoreRawAsync(spa, cancelled);
        Assert.Single(await FailedRestoresAsync(spa));
        var replacement = await spa.BookOkAsync(TestSpa.At(11, 0, Day.AddDays(7)), Ct, customer: guest.Id);
        Assert.Empty(await FailedRestoresAsync(spa));

        await CancelAsync(spa, replacement);

        Assert.Empty(await FailedRestoresAsync(spa));
    }

    [Fact]
    public async Task Given_ein_offener_Fall_When_der_Gast_anonymisiert_wird_Then_ist_der_Fall_weg()
    {
        var (spa, guest, cancelled, _) = await ClosureCancelledAsync(0);
        await fixture.Mailbox.WaitForAsync(guest.Email!, m => m.Subject.StartsWith("Absage", StringComparison.Ordinal), Ct);
        await OccupyAsync(spa, cancelled);
        await RestoreRawAsync(spa, cancelled);
        Assert.Single(await FailedRestoresAsync(spa));

        Assert.Equal(HttpStatusCode.NoContent, (await spa.Client.PostAsync($"/api/customers/{guest.Id}/anonymize", null, Ct)).StatusCode);

        Assert.Empty(await FailedRestoresAsync(spa));
    }

    [Fact]
    public async Task Given_ein_Vermerk_Kein_Ersatz_und_ein_neuer_offener_Fall_When_der_Gast_anonymisiert_wird_Then_bleibt_nur_der_Vermerk()
    {
        var (spa, cancelled) = await OpenCaseAsync();
        (await DismissAsync(spa, cancelled.Id)).EnsureSuccessStatusCode();
        await RestoreRawAsync(spa, cancelled);
        Assert.Single(await FailedRestoresAsync(spa));

        Assert.Equal(HttpStatusCode.NoContent, (await spa.Client.PostAsync($"/api/customers/{cancelled.CustomerId}/anonymize", null, Ct)).StatusCode);

        Assert.Single(await DismissalsInHistoryAsync(spa, cancelled));
        await using var scope = spa.Fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<AispaStudio.Api.Tenancy.TenantContext>().Use(spa.TenantId);
        var rows = await scope.ServiceProvider.GetRequiredService<AispaDbContext>().RestoreFailures.AsNoTracking().Where(f => f.AppointmentId == cancelled.Id).ToListAsync(Ct);
        Assert.NotNull(Assert.Single(rows).DismissedAt);
    }

    [Fact]
    public async Task Given_die_alte_Zeit_ist_frei_When_nur_die_neue_Zeit_scheitert_Then_entsteht_kein_Fall()
    {
        var (spa, guest, cancelled, _) = await ClosureCancelledAsync(0);
        await fixture.Mailbox.WaitForAsync(guest.Email!, m => m.Subject.StartsWith("Absage", StringComparison.Ordinal), Ct);

        Assert.False((await RestoreRawAsync(spa, cancelled, new RestoreAppointmentRequest(TestSpa.At(19, 0, Day.AddDays(7))))).IsSuccessStatusCode);

        Assert.Empty(await FailedRestoresAsync(spa));
    }

    [Fact]
    public async Task Given_eine_belegte_alte_Zeit_When_zwoelf_Rechner_sie_gleichzeitig_melden_Then_antworten_alle_ohne_Fehler_und_es_gibt_einen_Fall()
    {
        var (spa, guest, cancelled, _) = await ClosureCancelledAsync(0);
        await fixture.Mailbox.WaitForAsync(guest.Email!, m => m.Subject.StartsWith("Absage", StringComparison.Ordinal), Ct);
        await OccupyAsync(spa, cancelled);
        var blocked = Path(cancelled, "restoration/blocked");

        var responses = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => spa.Client.PostAsync(blocked, null, Ct)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));
        Assert.Single(await FailedRestoresAsync(spa));
    }

    // ---------- „Kein Ersatz gewünscht“ (T-180) ----------

    /// <summary>Ein offener Fall: Absage raus, alte Zeit belegt, Zurücknehmen gescheitert.</summary>
    private async Task<(TestSpa Spa, AppointmentDto Cancelled)> OpenCaseAsync()
    {
        var (spa, guest, cancelled, _) = await ClosureCancelledAsync(0);
        await fixture.Mailbox.WaitForAsync(guest.Email!, m => m.Subject.StartsWith("Absage", StringComparison.Ordinal), Ct);
        await OccupyAsync(spa, cancelled);
        await RestoreRawAsync(spa, cancelled);
        Assert.Single(await FailedRestoresAsync(spa));
        return (spa, cancelled);
    }

    private static Task<HttpResponseMessage> DismissAsync(TestSpa spa, Guid appointmentId) =>
        spa.Client.PostAsync($"/api/appointments/{appointmentId}/restoration/dismissal", null, Ct);

    private static async Task<List<HistoryEntry>> DismissalsInHistoryAsync(TestSpa spa, AppointmentDto appointment) =>
        [.. (await spa.GetAsync<List<HistoryEntry>>(Path(appointment, "history"), Ct)).Where(e => e.Text.StartsWith("Kein Ersatz gewünscht, vermerkt von ", StringComparison.Ordinal))];

    [Fact]
    public async Task Given_ein_offener_Fall_When_kein_Ersatz_gewuenscht_ist_Then_schliesst_er_einmal_mit_Name_und_Zeit_im_Verlauf()
    {
        var (spa, cancelled) = await OpenCaseAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await DismissAsync(spa, cancelled.Id)).StatusCode);
        var first = Assert.Single(await DismissalsInHistoryAsync(spa, cancelled));
        Assert.Equal(HttpStatusCode.NoContent, (await DismissAsync(spa, cancelled.Id)).StatusCode);

        Assert.Empty(await FailedRestoresAsync(spa));
        Assert.Equal(first, Assert.Single(await DismissalsInHistoryAsync(spa, cancelled)));
        Assert.DoesNotContain("Unbekannt", first.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Given_ein_ohne_Ersatz_geschlossener_Fall_When_das_Zuruecknehmen_wieder_scheitert_Then_ist_er_wieder_offen_und_der_Vermerk_bleibt()
    {
        var (spa, cancelled) = await OpenCaseAsync();
        (await DismissAsync(spa, cancelled.Id)).EnsureSuccessStatusCode();

        await RestoreRawAsync(spa, cancelled);

        Assert.Equal(cancelled.Id, Assert.Single(await FailedRestoresAsync(spa)).AppointmentId);
        await RestoreAsync(spa, cancelled, ElsewhereRequest(correction: false));
        Assert.Empty(await FailedRestoresAsync(spa));
        Assert.Single(await DismissalsInHistoryAsync(spa, cancelled));
    }

    [Fact]
    public async Task Given_kein_Fall_oder_ein_fremder_Termin_When_kein_Ersatz_gemeldet_wird_Then_antwortet_der_Server_mit_404_und_der_Fall_bleibt()
    {
        var (spa, cancelled) = await OpenCaseAsync();
        var stranger = await TestSpa.CreateAsync(fixture, Ct);
        var without = await spa.BookOkAsync(TestSpa.At(15, 0, Day.AddDays(7)), Ct);

        Assert.Equal(HttpStatusCode.NotFound, (await DismissAsync(stranger, cancelled.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await DismissAsync(spa, without.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await DismissAsync(spa, Guid.NewGuid())).StatusCode);

        Assert.Single(await FailedRestoresAsync(spa));
    }

    [Fact]
    public async Task Given_ein_Ersatztermin_wird_selbst_zum_Fall_When_er_ohne_Ersatz_geschlossen_wird_Then_lebt_der_erste_Fall_weiter()
    {
        var (spa, first) = await OpenCaseAsync();
        var replacement = await spa.BookOkAsync(TestSpa.At(11, 0, Day.AddDays(7)), Ct, customer: first.CustomerId);
        var closure = await ClosureTests.CreateAsync(spa, ClosureTests.Input(Day.AddDays(7), Day.AddDays(7)));
        await spa.PostAsync<CancelClosureAppointmentsResult>($"{ClosureTests.Path(spa)}/{closure.Id}/cancellation", Request(replacement), Ct);
        await OccupyAsync(spa, replacement);
        Assert.False((await RestoreRawAsync(spa, replacement with { Status = AppointmentStatus.Cancelled })).IsSuccessStatusCode);
        Assert.Equal([first.Id, replacement.Id], (await FailedRestoresAsync(spa)).Select(f => f.AppointmentId));

        (await DismissAsync(spa, replacement.Id)).EnsureSuccessStatusCode();

        Assert.Equal(first.Id, Assert.Single(await FailedRestoresAsync(spa)).AppointmentId);
    }

    [Fact]
    public async Task Given_Vermerk_und_offener_Fall_zum_selben_Termin_When_die_Migration_zurueckgerollt_wird_Then_bleibt_nur_der_offene_Fall()
    {
        var connection = await fixture.CreateDatabaseAsync(Ct);
        await using var db = new AispaDbContextDesignTimeFactory().CreateDbContext([]);
        db.Database.SetConnectionString(connection);
        var migrator = db.GetInfrastructure().GetRequiredService<IMigrator>();
        await migrator.MigrateAsync(null, Ct);
        await using var sql = new NpgsqlConnection(connection);
        await sql.OpenAsync(Ct);
        // Ohne Fremdschlüssel: für den Rückweg zählen nur die Zeilen der Tabelle, nicht Termin und Betrieb dahinter.
        await using var insert = new NpgsqlCommand("""
            SET session_replication_role = replica;
            INSERT INTO aispa."RestoreFailures" ("Id", "AppointmentId", "TenantId", "FailedAt", "DismissedAt")
            VALUES (gen_random_uuid(), '11111111-1111-1111-1111-111111111111', gen_random_uuid(), now(), now()),
                   (gen_random_uuid(), '11111111-1111-1111-1111-111111111111', gen_random_uuid(), now(), NULL),
                   (gen_random_uuid(), '22222222-2222-2222-2222-222222222222', gen_random_uuid(), now(), now());
            SET session_replication_role = origin;
            """, sql);
        await insert.ExecuteNonQueryAsync(Ct);

        await migrator.MigrateAsync("20261202062310_LocationReportSettings", Ct);

        await using var read = new NpgsqlCommand("""SELECT string_agg("AppointmentId"::text, ',') FROM aispa."RestoreFailures" """, sql);
        Assert.Equal("11111111-1111-1111-1111-111111111111", await read.ExecuteScalarAsync(Ct));
    }

    [Fact]
    public async Task Given_ein_von_Hand_stornierter_Termin_When_Restoration_gefragt_Then_gibt_es_keine_Nachricht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var cancelled = await CancelAsync(spa, await spa.BookOkAsync(TestSpa.At(10, 0, Day), Ct));

        var info = await spa.GetAsync<AppointmentRestoration>(Path(cancelled, "restoration"), Ct);

        Assert.Equal(new AppointmentRestoration(CancellationNoticeState.None, false), info);
    }
}
