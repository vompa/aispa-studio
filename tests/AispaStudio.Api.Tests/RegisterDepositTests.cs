using AispaStudio.Api.Data;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Anzahlung an der Kassa (T-265): ob und mit welchem Vorschlag sie sich kassieren lässt, und der Stand danach.</summary>
public sealed class RegisterDepositTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Route(Guid appointmentId) => $"/api/appointments/{appointmentId}/deposit/register";

    private static Task<LocationOnlineRules> PercentAsync(TestSpa spa, int percent) =>
        spa.PutAsync<LocationOnlineRules>($"/api/locations/{spa.Location.Id}/online-rules",
            new LocationOnlineRules(true, 60, 365, 24, 15, null, false, 0, 0, false, percent), Ct);

    private static Task<CashRegisterDto> CreateRegisterAsync(TestSpa spa) =>
        spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(
            spa.Location.Id, $"R-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien\nATU12345678",
            "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);

    private AsyncServiceScope Scope(TestSpa spa)
    {
        var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        return scope;
    }

    [Fact]
    public async Task Vorschlag_aus_dem_Prozentsatz_und_nach_dem_Kassieren_der_Stand_mit_Beleg()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await PercentAsync(spa, 30);
        var register = await CreateRegisterAsync(spa);
        var appointment = await spa.BookOkAsync(TestSpa.At(14), Ct);

        var before = await spa.GetAsync<RegisterDepositDto>(Route(appointment.Id), Ct);

        Assert.Equal((true, 23.70m, 79m, "EUR", null), (before.CanCollect, before.SuggestedAmount, before.Price, before.Currency, before.Paid));

        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, appointment.CustomerId, []), Ct);
        await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Deposit, appointment.Id, null, 1, 20m, 0, null, null, null, null, null), Ct);
        // Ohne Person kassiert wie in den Beispieldaten: bar an der Kassa bleibt trotzdem nicht „Online“ (V3).
        await using (var scope = Scope(spa))
        {
            var paid = await scope.ServiceProvider.GetRequiredService<PosService>()
                .CheckoutAsync(bill.Id, new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, 20m, null, null)]), null, Ct);
            Assert.NotNull(paid.Value);
        }

        var after = await spa.GetAsync<RegisterDepositDto>(Route(appointment.Id), Ct);

        Assert.False(after.CanCollect);
        Assert.Equal(20m, after.Paid!.Amount);
        Assert.StartsWith($"{register.Code} Nr. ", after.Paid.Receipt, StringComparison.Ordinal);
        var history = await spa.GetAsync<ActivityPage>($"/api/locations/{spa.Location.Id}/history?kinds=Deposit", Ct);
        Assert.Equal(ActivityChannel.Reception, Assert.Single(history.Items).Channel);
    }

    [Fact]
    public async Task Ohne_Prozentsatz_kein_Vorschlag_und_bei_Vorauszahlung_oder_Storno_kein_Kassieren()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await PercentAsync(spa, 0);
        var prepaid = await spa.BookOkAsync(TestSpa.At(10), Ct);
        var cancelled = await spa.BookOkAsync(TestSpa.At(14), Ct);

        var open = await spa.GetAsync<RegisterDepositDto>(Route(prepaid.Id), Ct);

        Assert.Equal((true, null), (open.CanCollect, open.SuggestedAmount));

        await using (var scope = Scope(spa))
        {
            var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
            await db.Appointments.Where(a => a.Id == prepaid.Id).ExecuteUpdateAsync(a => a
                .SetProperty(x => x.PlatformPayment, PlatformPayment.Prepaid).SetProperty(x => x.PrepaidAmount, 79m), Ct);
            await db.Appointments.Where(a => a.Id == cancelled.Id).ExecuteUpdateAsync(a => a.SetProperty(x => x.Status, AppointmentStatus.Cancelled), Ct);
        }

        Assert.False((await spa.GetAsync<RegisterDepositDto>(Route(prepaid.Id), Ct)).CanCollect);
        Assert.False((await spa.GetAsync<RegisterDepositDto>(Route(cancelled.Id), Ct)).CanCollect);
    }
}
