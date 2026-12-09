using System.Net;
using System.Net.Http.Json;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>Voller Abzug neben bezahlter Anzahlung (T-236) und gleichzeitiges Senden eines Ersatzbelegs (T-255).</summary>
public sealed class DepositDeductionTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(null)]
    [InlineData(2)]
    public async Task Voller_Abzug_neben_Anzahlung_mindert_keine_fremde_Position(int? units)
    {
        // Given ein Gutschein oder Paket zum vollen Preis, ein Termin mit 30,00 Anzahlung und eine fremde Position über 50,00
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        var full = await SellVoucherAsync(spa, register, 79m * (units ?? 1), units);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        var deposit = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        await spa.PostAsync<BillDto>($"/api/pos/bills/{deposit.Id}/lines",
            new BillLineInput(BillLineKind.Deposit, appointment.Id, null, 1, 30m, 0, null, null, null, null, null), Ct);
        await CheckoutAsync(spa, deposit.Id, Cash(30m));
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);
        bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Custom, null, null, 1, 50m, 0, "Fremde Position", TaxCategory.Normal, null, null, null), Ct);

        // When mit dem vollen Abzug und dem Rest bar kassiert wird
        var refused = await spa.Client.PostAsJsonAsync($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Voucher, 0, full.Code, null), Cash(20m)]), TestSpa.Json, Ct);

        // Then lehnt die Kassa ab und nennt die Anzahlung; Rechnung und Gutschein bleiben, wie sie waren
        var body = await refused.Content.ReadAsStringAsync(Ct);
        Assert.True(refused.StatusCode == HttpStatusCode.BadRequest, body);
        Assert.Contains("Auf dem Termin liegt eine Anzahlung von", body, StringComparison.Ordinal);
        var open = await spa.GetAsync<BillDto>($"/api/pos/bills/{bill.Id}", Ct);
        Assert.Equal((bill.Open, 0m), (open.Open, open.Lines.Sum(l => l.PaidAmount)));
        var untouched = await spa.GetAsync<VoucherDto>($"/api/pos/vouchers/{full.Code}", Ct);
        Assert.Equal((full.Balance, full.UnitsLeft), (untouched.Balance, untouched.UnitsLeft));

        // And ein Gutschein genau über den Rest nach der Anzahlung geht weiter, die fremde Position wird voll bezahlt
        if (units is null)
        {
            var rest = await SellVoucherAsync(spa, register, 49m, null);
            var receipt = await CheckoutAsync(spa, bill.Id, new PaymentInput(PaymentMethod.Voucher, 0, rest.Code, null), Cash(50m));
            Assert.Equal(50m, receipt.Total);
            Assert.Equal(50m, Assert.Single(receipt.Lines, l => l.Description == "Fremde Position").Amount);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData(2)]
    public async Task Gutschein_und_Paket_nehmen_zuerst_den_Termin_ohne_Anzahlung(int? units)
    {
        // Given mehr gleiche Termine als Einheiten; die Anzahlung liegt auf dem Termin, der als erster auf der Rechnung steht
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        var voucher = await SellVoucherAsync(spa, register, 79m * (units ?? 1), units);
        var appointments = new List<AppointmentDto>();
        foreach (var hour in Enumerable.Range(0, (units ?? 1) + 1).Select(i => 10 + (2 * i)))
        {
            appointments.Add(await spa.BookOkAsync(TestSpa.At(hour), Ct));
        }

        var deposit = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        await spa.PostAsync<BillDto>($"/api/pos/bills/{deposit.Id}/lines",
            new BillLineInput(BillLineKind.Deposit, appointments[0].Id, null, 1, 30m, 0, null, null, null, null, null), Ct);
        await CheckoutAsync(spa, deposit.Id, Cash(30m));
        foreach (var appointment in appointments)
        {
            await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        }

        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [.. appointments.Select(a => a.Id)]), Ct);

        // When mit Gutschein oder Paket und dem Rest bar kassiert wird, Then mindert der Abzug nur Termine ohne Anzahlung
        var receipt = await CheckoutAsync(spa, bill.Id, new PaymentInput(PaymentMethod.Voucher, 0, voucher.Code, null), Cash(49m));
        Assert.Equal(49m, receipt.Total);
    }

    [Fact]
    public async Task Derselbe_Ersatzbeleg_gleichzeitig_gesendet_ergibt_einen_Beleg()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var input = new SubstituteReceiptInput(Guid.CreateVersion7(), "E-GLEICHZEITIG", DateTimeOffset.UtcNow, null, [appointment.Id], null,
            [Cash(appointment.Price)], appointment.Price);
        var path = $"/api/pos/registers/{register.Id}/substitute-receipts";

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => spa.Client.PostAsJsonAsync(path, input, TestSpa.Json, Ct)));

        var ids = new List<Guid>();
        foreach (var response in responses)
        {
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Ct));
            ids.Add((await response.Content.ReadFromJsonAsync<ReceiptDto>(TestSpa.Json, Ct))!.Id);
        }

        Assert.Single(ids.Distinct());
    }

    private static PaymentInput Cash(decimal amount) => new(PaymentMethod.Cash, amount, null, null);

    private static async Task<CashRegisterDto> RegisterAsync(TestSpa spa) =>
        await spa.PostAsync<CashRegisterDto>("/api/pos/registers",
            new CashRegisterInput(spa.Location.Id, $"T-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststrasse 1, 1010 Wien\nATU12345678",
                "Test-Spa GmbH", null, null), Ct);

    private static async Task<ReceiptDto> CheckoutAsync(TestSpa spa, Guid billId, params PaymentInput[] payments) =>
        await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{billId}/checkout", new CheckoutRequest(null, payments), Ct);

    private static async Task<VoucherDto> SellVoucherAsync(TestSpa spa, CashRegisterDto register, decimal price, int? units)
    {
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, spa.Customer.Id, []), Ct);
        await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Voucher, null, null, 1, price, 0, null, null, null, VoucherKind.SinglePurpose, spa.MassageTreatment.Id, Units: units), Ct);
        return Assert.Single((await CheckoutAsync(spa, bill.Id, Cash(price))).IssuedVouchers);
    }
}
