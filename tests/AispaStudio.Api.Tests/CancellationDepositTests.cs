using System.Net;
using AispaStudio.Api.Online;
using AispaStudio.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Was die Rückfragen beim Absagen einer Serie oder einer ganzen Buchung zu bezahlten Anzahlungen nennen (T-274).</summary>
public sealed class CancellationDepositTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DateOnly Week(int weeks) => TestSpa.Monday.AddDays(7 * weeks);

    private static Task<CashRegisterDto> CreateRegisterAsync(TestSpa spa) =>
        spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(
            spa.Location.Id, $"T-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien\nATU12345678",
            "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);

    private static async Task PayCashAsync(TestSpa spa, CashRegisterDto register, AppointmentDto appointment, decimal amount)
    {
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, appointment.CustomerId, []), Ct);
        await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Deposit, appointment.Id, null, 1, amount, 0, null, null, null, null, null), Ct);
        await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout", new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, amount, null, null)]), Ct);
    }

    [Fact]
    public async Task Serie_zaehlt_nur_bezahlte_nicht_retournierte_Anzahlungen_ab_dem_geoeffneten_Termin()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var first = await spa.BookOkAsync(TestSpa.At(10), Ct, employee: spa.Anna.Id);
        var series = (await spa.PostAsync<SeriesResult>($"/api/appointments/{first.Id}/series", new SeriesCreate(new SeriesInput(1, Until: Week(4)),
            [.. Enumerable.Range(1, 4).Select(w => new SeriesPick(TestSpa.At(10, date: Week(w)), spa.Anna.Id))]), Ct)).Changed;
        // Der erste liegt vor dem geöffneten, der vierte ist schon retourniert, der fünfte online bezahlt und noch ohne Beleg.
        await PayCashAsync(spa, register, series[0], 11m);
        await PayCashAsync(spa, register, series[1], 20m);
        await PayCashAsync(spa, register, series[2], 25m);
        await PayCashAsync(spa, register, series[3], 13m);
        await spa.PostAsync<ReceiptDto>($"/api/appointments/{series[3].Id}/deposit-return", new DepositReturnRequest("Kulanz"), Ct);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var online = scope.ServiceProvider.GetRequiredService<OnlineDbContext>();
            online.Deposits.Add(new DepositOrder
            {
                AppointmentId = series[4].Id,
                LocationId = spa.Location.Id,
                CustomerId = series[4].CustomerId,
                Email = "gast@example.at",
                Language = "de",
                Percent = 10,
                Amount = 7.90m,
                Currency = "EUR",
                AcceptedAt = DateTimeOffset.UtcNow,
                Status = OnlineDepositStatus.Paid,
                Provider = "Test",
            });
            await online.SaveChangesAsync(Ct);
        }

        var deposits = await spa.GetAsync<PaidDepositSummary>($"/api/appointments/{series[1].Id}/series/following-deposits", Ct);

        Assert.Equal(new PaidDepositSummary(3, 52.90m, "EUR"), deposits with { Returnable = null });
    }

    [Fact]
    public async Task Ganze_Buchung_zaehlt_nur_Anzahlungen_der_noch_offenen_Termine()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var guest = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Paul", $"Gast{Guid.NewGuid():N}", null, null, null, null), Ct);
        var booked = await spa.Client.PostAsJsonAsync("/api/appointment-groups", new GroupBookingRequest(spa.Location.Id, TestSpa.At(10),
            [new GroupBookingItem(spa.MassageTreatment.Id, spa.Customer.Id, 0), new GroupBookingItem(spa.MassageTreatment.Id, guest.Id, 1)], 0), TestSpa.Json, Ct);
        var group = await TestSpa.ReadAsync<GroupBookingResult>(booked, Ct);
        await PayCashAsync(spa, register, group.Appointments[0], 20m);
        await PayCashAsync(spa, register, group.Appointments[1], 30m);
        await spa.PostAsync<AppointmentDto>($"/api/appointments/{group.Appointments[0].Id}/cancel", new CancelAppointmentRequest("Einzeln abgesagt"), Ct);

        var deposits = await spa.GetAsync<PaidDepositSummary>($"/api/locations/{spa.Location.Id}/appointment-groups/{group.GroupId}/deposits", Ct);
        var unknown = await spa.Client.GetAsync($"/api/locations/{spa.Location.Id}/appointment-groups/{Guid.NewGuid()}/deposits", Ct);

        Assert.Equal(new PaidDepositSummary(1, 30m, "EUR"), deposits with { Returnable = null });
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }
}
