using System.Globalization;
using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Belege suchen im Reiter „Belege“ der Kassa (T-287): nach Belegnummer oder Gast über alle Tage der Kassa, ohne Tag. Recht wie die Belegliste,
/// ein fremdes Spa sieht nichts.
/// </summary>
public sealed class ReceiptSearchTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Url(CashRegisterDto register, string? q) =>
        $"/api/pos/registers/{register.Id}/receipts" + (q is null ? "" : $"?q={Uri.EscapeDataString(q)}");

    private static string CountUrl(CashRegisterDto register, string q) => $"/api/pos/registers/{register.Id}/receipts/count?q={Uri.EscapeDataString(q)}";

    private static DateOnly ViennaToday => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "Europe/Vienna").DateTime);

    private static async Task<CashRegisterDto> RegisterAsync(TestSpa spa) =>
        await spa.PostAsync<CashRegisterDto>("/api/pos/registers",
            new CashRegisterInput(spa.Location.Id, $"S-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien\nATU12345678",
                "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);

    private static async Task<ReceiptDto> SellAsync(TestSpa spa, CashRegisterDto register, Guid? buyer)
    {
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, buyer, []), Ct);
        bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Voucher, null, null, 1, 50m, 0, null, null, null, VoucherKind.MultiPurpose, null), Ct);
        return await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, bill.Open, null, null)]), Ct);
    }

    private static Task<List<ReceiptDto>> SearchAsync(TestSpa spa, CashRegisterDto register, string? q) =>
        spa.GetAsync<List<ReceiptDto>>(Url(register, q), Ct);

    [Fact]
    public async Task Die_Suche_findet_Beleg_nach_Nummer_und_nach_Gast_auch_an_einem_frueheren_Tag()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        var ofGuest = await SellAsync(spa, register, spa.Customer.Id);
        var anonymous = await SellAsync(spa, register, null);
        await using (var scope = spa.Fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            await scope.ServiceProvider.GetRequiredService<AispaDbContext>().Receipts.Where(r => r.Id == ofGuest.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.IssuedAt, DateTimeOffset.UtcNow.AddDays(-40)), Ct);
        }

        var byNumber = await SearchAsync(spa, register, $"Nr. {anonymous.Number}");
        var byGuest = await SearchAsync(spa, register, spa.Customer.LastName.ToUpperInvariant());
        var byFullName = await SearchAsync(spa, register, $"{spa.Customer.LastName} {spa.Customer.FirstName}");
        var none = await SearchAsync(spa, register, "kein-treffer-xyz");

        Assert.Equal(anonymous.Id, Assert.Single(byNumber).Id);
        Assert.Equal(ofGuest.Id, Assert.Single(byGuest).Id);
        Assert.Equal(ofGuest.Id, Assert.Single(byFullName).Id);
        Assert.Empty(none);
    }

    [Fact]
    public async Task Die_Suche_findet_die_ganze_Rechnungsnummer_aber_nicht_die_einer_anderen_Kassa()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, other) = (await RegisterAsync(spa), await RegisterAsync(spa));
        var (wanted, elsewhere) = (await SellAsync(spa, register, null), await SellAsync(spa, other, null));
        var number = RegisterCodes.InvoiceNumber(wanted);

        Assert.Equal(wanted.Number, elsewhere.Number);
        foreach (var term in new[] { number, $"Rechnung Nr. {number}", number.ToLowerInvariant() })
        {
            Assert.Equal(wanted.Id, Assert.Single(await SearchAsync(spa, register, term)).Id);
        }

        Assert.Empty(await SearchAsync(spa, register, RegisterCodes.InvoiceNumber(elsewhere)));
        Assert.Empty(await SearchAsync(spa, register, $"X{number}"));
    }

    [Fact]
    public async Task Ein_anderes_Spa_findet_nichts_und_ohne_Tag_und_Suchtext_ist_die_Anfrage_ungueltig()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var other = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        var foreign = await SellAsync(other, await RegisterAsync(other), other.Customer.Id);

        Assert.Empty(await SearchAsync(spa, register, other.Customer.LastName));
        Assert.Empty(await SearchAsync(spa, register, foreign.Number.ToString(CultureInfo.InvariantCulture)));
        Assert.Equal(HttpStatusCode.BadRequest, (await spa.Client.GetAsync(Url(register, null), Ct)).StatusCode);
    }

    [Fact]
    public async Task Die_Suche_braucht_dasselbe_Recht_wie_die_Belegliste()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        await SellAsync(spa, register, spa.Customer.Id);

        foreach (var (role, expected) in new[] { (StaffRole.Reception, HttpStatusCode.OK), (StaffRole.Therapist, HttpStatusCode.Forbidden) })
        {
            using var client = await TestUsers.ClientAsync(fixture, Ct, role, [spa.Location.Id]);
            Assert.Equal(expected, (await client.GetAsync(Url(register, spa.Customer.LastName), Ct)).StatusCode);
        }
    }

    [Fact]
    public async Task Die_Zahl_zaehlt_alle_Treffer_auch_ueber_die_Grenze_der_Liste_und_alle_Belege_nur_dieser_Kassa()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        for (var i = 0; i < IReceiptSearchQuery.MaximumHits + 1; i++)
        {
            await SellAsync(spa, register, spa.Customer.Id);
        }

        await SellAsync(spa, register, null);
        await SellAsync(spa, await RegisterAsync(spa), spa.Customer.Id);

        var count = await spa.GetAsync<ReceiptCountDto>(CountUrl(register, spa.Customer.LastName), Ct);
        var everyDay = await spa.GetAsync<List<ReceiptDto>>($"/api/pos/registers/{register.Id}/receipts?date={ViennaToday:yyyy-MM-dd}", Ct);

        Assert.Equal(IReceiptSearchQuery.MaximumHits, (await SearchAsync(spa, register, spa.Customer.LastName)).Count);
        Assert.Equal(new ReceiptCountDto(IReceiptSearchQuery.MaximumHits + 1, everyDay.Count), count);
    }

    [Fact]
    public async Task Die_Zahl_braucht_dasselbe_Recht_wie_die_Belegliste_einen_Suchtext_und_die_eigene_Kassa()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var other = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);

        foreach (var (role, expected) in new[] { (StaffRole.Reception, HttpStatusCode.OK), (StaffRole.Backoffice, HttpStatusCode.OK), (StaffRole.Therapist, HttpStatusCode.Forbidden) })
        {
            using var client = await TestUsers.ClientAsync(fixture, Ct, role, [spa.Location.Id]);
            Assert.Equal(expected, (await client.GetAsync(CountUrl(register, "x"), Ct)).StatusCode);
            Assert.Equal(expected, (await client.GetAsync(Url(register, "x"), Ct)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await spa.Client.GetAsync(CountUrl(register, " "), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await spa.Client.GetAsync(CountUrl(await RegisterAsync(other), "x"), Ct)).StatusCode);
    }
}
