using System.Globalization;
using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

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

    [Fact]
    public async Task Ersatzbeleg_mit_abgezogener_Anzahlung_wird_nacherfasst_ueber_den_vollen_Preis_nicht()
    {
        // Given ein Termin über 79,00 mit 30,00 bezahlter Anzahlung
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Deposit, appointment.Id, null, 1, 30m, 0, null, null, null, null, null), Ct);
        var paid = await CheckoutAsync(spa, bill.Id, Cash(30m));
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var path = $"/api/pos/registers/{register.Id}/substitute-receipts";
        SubstituteReceiptInput Input(decimal total) => new(Guid.CreateVersion7(), "E-ANZAHLUNG", DateTimeOffset.UtcNow, null, [appointment.Id], null,
            [Cash(total)], total);

        // When der Ersatzbeleg den vollen Preis nennt, Then bucht die Kassa nichts und nennt den Rest
        var refused = await spa.Client.PostAsJsonAsync(path, Input(79m), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains("49,00", await refused.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);

        // When er die Anzahlung abzieht, Then wird er mit der Anzahlung als eigener Zeile nacherfasst
        var receipt = await spa.PostAsync<ReceiptDto>(path, Input(49m), Ct);
        Assert.Equal(49m, receipt.Total);
        Assert.Equal(-30m, Assert.Single(receipt.Lines, l => l.Description.StartsWith("Anzahlung verrechnet (Beleg ", StringComparison.Ordinal)).Amount);

        // And die Anzahlung ist verrechnet: ihr Beleg lässt sich nicht mehr stornieren
        var storno = await spa.Client.PostAsJsonAsync($"/api/pos/receipts/{paid.Id}/void", new VoidRequest("Anzahlung zurück"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, storno.StatusCode);
        Assert.Contains("schon beim Beleg der Behandlung verrechnet", await storno.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(FiscalCountry.AT, false)]
    [InlineData(FiscalCountry.DE, false)]
    [InlineData(FiscalCountry.AT, true)]
    public async Task Anzahlung_ueber_den_ganzen_Preis_ergibt_einen_signierten_Beleg_ueber_null(FiscalCountry country, bool substitute)
    {
        // Given ein Termin, dessen bezahlte Anzahlung den ganzen Preis deckt
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa, country);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        var deposit = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        await spa.PostAsync<BillDto>($"/api/pos/bills/{deposit.Id}/lines",
            new BillLineInput(BillLineKind.Deposit, appointment.Id, null, 1, appointment.Price, 0, null, null, null, null, null), Ct);
        await CheckoutAsync(spa, deposit.Id, Cash(appointment.Price));
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);

        // When ohne Zahlung kassiert oder der Ersatzbeleg über 0,00 nacherfasst wird
        ReceiptDto receipt;
        if (substitute)
        {
            receipt = await spa.PostAsync<ReceiptDto>($"/api/pos/registers/{register.Id}/substitute-receipts",
                new SubstituteReceiptInput(Guid.CreateVersion7(), "E-NULL", DateTimeOffset.UtcNow, null, [appointment.Id], null, [], 0), Ct);
        }
        else
        {
            var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);
            Assert.Equal(0m, bill.Open);
            receipt = await CheckoutAsync(spa, bill.Id);
        }

        // Then nennt der signierte Beleg Behandlung und verrechnete Anzahlung, die Summe ist 0
        Assert.Equal((0m, 0m), (receipt.Total, receipt.Change));
        Assert.Empty(receipt.Payments);
        Assert.Equal([appointment.Price, -appointment.Price], receipt.Lines.Select(l => l.Amount));
        Assert.StartsWith("Anzahlung verrechnet (Beleg ", receipt.Lines[1].Description, StringComparison.Ordinal);
        Assert.False(string.IsNullOrEmpty(receipt.FiscalCode));
        Assert.False(receipt.SignatureDeviceFailed);

        // And die Rechnung ist geschlossen, der Termin gilt als abgerechnet
        Assert.Equal(BillStatus.Settled, (await spa.GetAsync<BillDto>($"/api/pos/bills/{receipt.BillId}", Ct)).Status);
        var day = await spa.GetAsync<PosDayListDto>(
            $"/api/pos/locations/{spa.Location.Id}/day-list?date={TestSpa.Monday:yyyy-MM-dd}", Ct);
        Assert.Contains(day.Done, e => e.Appointment?.Id == appointment.Id);
    }

    [Theory]
    [InlineData("89.90", "17.98", "71.90")]
    [InlineData("89.92", "0", "89.90")]
    public async Task Bar_gerundeter_Ersatzbeleg_der_Schweiz_wird_nacherfasst(string price, string deposit, string total)
    {
        // Given eine Schweizer Kassa und ein Termin, dessen offener Betrag kein Vielfaches von 5 Rappen ist
        decimal Of(string value) => decimal.Parse(value, CultureInfo.InvariantCulture);
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa, FiscalCountry.CH);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            await scope.ServiceProvider.GetRequiredService<AispaDbContext>().Appointments.Where(a => a.Id == appointment.Id)
                .ExecuteUpdateAsync(a => a.SetProperty(x => x.Price, Of(price)), Ct);
        }

        if (Of(deposit) > 0)
        {
            var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
            await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
                new BillLineInput(BillLineKind.Deposit, appointment.Id, null, 1, Of(deposit), 0, null, null, null, null, null), Ct);
            await CheckoutAsync(spa, bill.Id, new PaymentInput(PaymentMethod.Card, Of(deposit), null, null));
        }

        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);

        // When der bar bezahlte Ersatzbeleg die gerundete Summe nennt, Then wird er so nacherfasst
        var receipt = await spa.PostAsync<ReceiptDto>($"/api/pos/registers/{register.Id}/substitute-receipts",
            new SubstituteReceiptInput(Guid.CreateVersion7(), "E-RAPPEN", DateTimeOffset.UtcNow, null, [appointment.Id], null, [Cash(Of(total))], Of(total)), Ct);
        Assert.Equal(Of(total), receipt.Total);
    }

    private static PaymentInput Cash(decimal amount) => new(PaymentMethod.Cash, amount, null, null);

    private static async Task<CashRegisterDto> RegisterAsync(TestSpa spa, FiscalCountry country = FiscalCountry.AT) =>
        await spa.PostAsync<CashRegisterDto>("/api/pos/registers",
            new CashRegisterInput(spa.Location.Id, $"T-{Guid.NewGuid():N}"[..14], country, "Test-Spa GmbH\nTeststrasse 1, 1010 Wien\nATU12345678",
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
