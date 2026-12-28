using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.Online;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Das Team sagt einen einzelnen Termin mit Anzahlung ab (ADR 0047, T-269): Bei „Spa sagt ab“ geht eine online bezahlte Anzahlung selbst über den Storno-Beleg zurück,
/// eine bar bezahlte bleibt zum Retournieren von Hand; ohne die Angabe bleibt alles wie bisher.
/// </summary>
public sealed class TeamCancellationDepositTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<TestSpa> SpaWithRegisterAsync(ApiFixture fixture)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(
            spa.Location.Id, $"A-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien\nATU12345678",
            "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);
        return spa;
    }

    private static async Task<OnlineBookingConfirmation> BookOnlineAsync(TestSpa spa)
    {
        await spa.PutAsync<LocationOnlineRules>($"/api/locations/{spa.Location.Id}/online-rules",
            new LocationOnlineRules(true, 60, 365, 24, 15, null, false, 0, 0, false, 30), Ct);
        using var client = spa.OnlineClient();
        var response = await client.PostAsJsonAsync("/api/online/bookings", new OnlineBookingRequest(spa.Location.Id, spa.MassageTreatment.Id, TestSpa.At(10),
            new OnlineContact("Ida", "Anzahl", $"absage-{Guid.NewGuid():N}@example.at", null), null, true, "de", true), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await TestSpa.ReadAsync<OnlineBookingConfirmation>(response, Ct);
    }

    private static async Task<DepositStaffDto> WaitForAsync(TestSpa spa, Guid appointmentId, Func<DepositStaffDto, bool> done)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        while (true)
        {
            var deposit = await spa.GetAsync<DepositStaffDto>($"/api/appointments/{appointmentId}/deposit", Ct);
            if (done(deposit))
            {
                return deposit;
            }

            await Task.Delay(50, timeout.Token);
        }
    }

    private static async Task<DepositStaffDto> PayOnlineAsync(TestSpa spa, OnlineBookingConfirmation booked)
    {
        using var client = spa.OnlineClient();
        var paid = await client.PostAsJsonAsync($"/api/online/bookings/{booked.ManageToken}/deposit/test", new TestPaymentResult(true), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.OK, paid.StatusCode);
        return await WaitForAsync(spa, booked.Appointment.Id, d => d.Status == OnlineDepositStatus.Receipted);
    }

    private static async Task CancelAsync(HttpClient client, Guid appointmentId, bool byBusiness)
    {
        var response = await client.PostAsJsonAsync($"/api/appointments/{appointmentId}/cancel",
            new CancelAppointmentRequest("An der Rezeption storniert", ByBusiness: byBusiness), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<T> InSpaAsync<T>(TestSpa spa, Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        return await work(scope.ServiceProvider);
    }

    private Task<int> VoidCountAsync(TestSpa spa, Guid receiptId) =>
        InSpaAsync(spa, s => s.GetRequiredService<AispaDbContext>().Receipts.CountAsync(r => r.VoidsReceiptId == receiptId, Ct));

    private Task<bool> ByBusinessAsync(TestSpa spa, Guid appointmentId) =>
        InSpaAsync(spa, s => s.GetRequiredService<AispaDbContext>().Appointments.Where(a => a.Id == appointmentId).Select(a => a.CancelledByBusiness).SingleAsync(Ct));

    [Fact]
    public async Task Rechtzeitig_abgesagt_geht_die_Online_Anzahlung_aus_der_Rueckfrage_zurueck()
    {
        var spa = await SpaWithRegisterAsync(fixture);
        var booked = await BookOnlineAsync(spa);
        var paid = await PayOnlineAsync(spa, booked);
        await CancelAsync(spa.Client, booked.Appointment.Id, byBusiness: false);

        var response = await spa.Client.PostAsJsonAsync($"/api/appointments/{booked.Appointment.Id}/deposit-return",
            new DepositReturnRequest("Rechtzeitig abgesagt", AfterTimelyCancellation: true), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await WaitForAsync(spa, booked.Appointment.Id, d => d.Status == OnlineDepositStatus.Refunded);
        Assert.Equal(1, await VoidCountAsync(spa, paid.ReceiptId!.Value));
    }

    [Fact]
    public async Task Spa_sagt_ab_die_Online_Anzahlung_geht_genau_einmal_zurueck_auch_wenn_die_Rezeption_absagt()
    {
        var spa = await SpaWithRegisterAsync(fixture);
        var booked = await BookOnlineAsync(spa);
        var paid = await PayOnlineAsync(spa, booked);
        var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);

        await CancelAsync(reception, booked.Appointment.Id, byBusiness: true);

        var refunded = await WaitForAsync(spa, booked.Appointment.Id, d => d.Status == OnlineDepositStatus.Refunded);
        Assert.False(refunded.Kept);
        Assert.Contains("Vom Betrieb abgesagt", refunded.Hint, StringComparison.Ordinal);
        Assert.DoesNotContain("Schließzeit", refunded.Hint, StringComparison.Ordinal);

        // Ein zweites Absagen und ein Retournieren von Hand erzeugen keine zweite Rückzahlung.
        await CancelAsync(reception, booked.Appointment.Id, byBusiness: true);
        var again = await spa.Client.PostAsJsonAsync($"/api/appointments/{booked.Appointment.Id}/deposit-return", new DepositReturnRequest("Kulanz"), TestSpa.Json, Ct);
        Assert.False(again.IsSuccessStatusCode);
        Assert.Equal(1, await VoidCountAsync(spa, paid.ReceiptId!.Value));
        Assert.True(await ByBusinessAsync(spa, booked.Appointment.Id));
    }

    [Fact]
    public async Task Kommt_die_Zahlung_erst_nach_der_Absage_des_Spa_nennt_der_Storno_Beleg_keine_Schliesszeit()
    {
        var spa = await SpaWithRegisterAsync(fixture);
        var booked = await BookOnlineAsync(spa);
        await CancelAsync(spa.Client, booked.Appointment.Id, byBusiness: true);

        await InSpaAsync(spa, async s =>
        {
            var order = await s.GetRequiredService<OnlineDbContext>().Deposits.AsNoTracking().SingleAsync(d => d.AppointmentId == booked.Appointment.Id, Ct);
            await s.GetRequiredService<Deposits>().ConfirmPaymentAsync(order.Id, order.ProviderReference!, Ct);
            return true;
        });

        var refunded = await WaitForAsync(spa, booked.Appointment.Id, d => d.Status == OnlineDepositStatus.Refunded);
        Assert.Contains("Vom Betrieb abgesagt", refunded.Hint, StringComparison.Ordinal);
        Assert.DoesNotContain("Schließzeit", refunded.Hint, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Kommt_die_Zahlung_nach_einer_Schliesszeit_Absage_nennt_der_Storno_Beleg_weiter_die_Schliesszeit()
    {
        var spa = await SpaWithRegisterAsync(fixture);
        var booked = await BookOnlineAsync(spa);
        await InSpaAsync(spa, async s =>
        {
            // Wie die Absage einer Schließzeit: Absage des Betriebs, deren Grund mit „Schließzeit (“ beginnt.
            var outcome = await s.GetRequiredService<BookingService>().CancelAsync(booked.Appointment.Id, "Schließzeit (Umbau): geschlossen", Ct, byBusiness: true);
            Assert.IsType<BookingOutcome.Success>(outcome);
            var order = await s.GetRequiredService<OnlineDbContext>().Deposits.AsNoTracking().SingleAsync(d => d.AppointmentId == booked.Appointment.Id, Ct);
            await s.GetRequiredService<Deposits>().ConfirmPaymentAsync(order.Id, order.ProviderReference!, Ct);
            return true;
        });

        var refunded = await WaitForAsync(spa, booked.Appointment.Id, d => d.Status == OnlineDepositStatus.Refunded);
        Assert.Contains("Schließzeit", refunded.Hint, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Spa_sagt_ab_eine_bar_bezahlte_Anzahlung_bleibt_zum_Retournieren_von_Hand()
    {
        var spa = await SpaWithRegisterAsync(fixture);
        var register = Assert.Single(await spa.GetAsync<List<CashRegisterDto>>("/api/pos/registers", Ct));
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, appointment.CustomerId, []), Ct);
        await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Deposit, appointment.Id, null, 1, 20m, 0, null, null, null, null, null), Ct);
        var receipt = await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, 20m, null, null)]), Ct);

        await CancelAsync(spa.Client, appointment.Id, byBusiness: true);

        var open = await spa.GetAsync<DepositReturnInfo>($"/api/appointments/{appointment.Id}/deposit-return", Ct);
        Assert.Equal((receipt.Id, 20m), (open.ReceiptId, open.Amount));
        Assert.Equal(0, await VoidCountAsync(spa, receipt.Id));
    }

    [Fact]
    public async Task Ohne_die_Angabe_bleibt_die_Online_Anzahlung_wie_bisher_beim_Spa()
    {
        var spa = await SpaWithRegisterAsync(fixture);
        var booked = await BookOnlineAsync(spa);
        var paid = await PayOnlineAsync(spa, booked);

        var response = await spa.Client.PostAsJsonAsync($"/api/appointments/{booked.Appointment.Id}/cancel", new { reason = "Gast hat angerufen" }, TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var deposit = await spa.GetAsync<DepositStaffDto>($"/api/appointments/{booked.Appointment.Id}/deposit", Ct);
        Assert.Equal((OnlineDepositStatus.Receipted, false), (deposit.Status, deposit.Voided));
        Assert.Equal("Rechtzeitig storniert, die Anzahlung ist nicht erstattet. Zum Erstatten „Anzahlung retournieren“ wählen (Inhaber und Manager).", deposit.Hint);
        Assert.Equal(0, await VoidCountAsync(spa, paid.ReceiptId!.Value));
        Assert.False(await ByBusinessAsync(spa, booked.Appointment.Id));
    }
}
