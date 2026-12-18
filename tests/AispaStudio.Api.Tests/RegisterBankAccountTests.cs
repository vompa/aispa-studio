using System.Net;
using System.Text.Json;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>Bankverbindung einer Kassa nachträglich ändern (T-379).</summary>
public sealed class RegisterBankAccountTests(ApiFixture fixture)
{
    private const string Iban = "AT611904300234573201";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Task<CashRegisterDto> RegisterAsync(TestSpa spa) =>
        spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(spa.Location.Id, $"K-{Guid.NewGuid():N}"[..14],
            FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien", null, null, null), Ct);

    private static string Url(CashRegisterDto register) => $"/api/pos/registers/{register.Id}/bank-account";

    private static string Json<T>(T value) => JsonSerializer.Serialize(value, TestSpa.Json);

    [Fact]
    public async Task Aendern_laesst_Belegkopf_Kassa_und_ausgestellten_Beleg_unveraendert()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        var issued = await spa.PostAsync<ReceiptDto>($"/api/pos/registers/{register.Id}/null-receipt", new { }, Ct);
        var receiptUrl = $"/api/pos/receipts/{issued.Id}";
        var receiptBefore = Json(await spa.GetAsync<ReceiptDto>(receiptUrl, Ct));
        var registerBefore = Json(await spa.GetAsync<CashRegisterDto>($"/api/pos/registers/{register.Id}", Ct));

        var saved = await spa.PutAsync<RegisterBankAccountDto>(Url(register),
            new RegisterBankAccountDto(" Test-Spa GmbH ", "at61 1904 3002 3457 3201", "bkauatww"), Ct);

        Assert.Equal(new RegisterBankAccountDto("Test-Spa GmbH", Iban, "BKAUATWW"), saved);
        Assert.Equal(saved, await spa.GetAsync<RegisterBankAccountDto>(Url(register), Ct));
        Assert.Equal(registerBefore, Json(await spa.GetAsync<CashRegisterDto>($"/api/pos/registers/{register.Id}", Ct)));
        Assert.Equal(receiptBefore, Json(await spa.GetAsync<ReceiptDto>(receiptUrl, Ct)));
    }

    [Fact]
    public async Task Steuerzeichen_kommen_weder_an_die_Kassa_noch_in_den_QR_Code()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        async Task<HttpStatusCode> PutAsync(string payee, string bic)
        {
            using var response = await spa.Client.PutAsJsonAsync(Url(register), new RegisterBankAccountDto(payee, Iban, bic), TestSpa.Json, Ct);
            return response.StatusCode;
        }

        async Task<HttpStatusCode> CreateAsync(string payee, string bic)
        {
            using var response = await spa.Client.PostAsJsonAsync("/api/pos/registers", new CashRegisterInput(spa.Location.Id, $"K-{Guid.NewGuid():N}"[..14],
                FiscalCountry.AT, "Test-Spa", payee, Iban, bic), TestSpa.Json, Ct);
            return response.StatusCode;
        }

        Assert.Equal(HttpStatusCode.BadRequest, await PutAsync("Test-Spa\nDE89370400440532013000", "BKAUATWW"));
        Assert.Equal(HttpStatusCode.BadRequest, await PutAsync("Test-Spa", "BKAU\rATWW"));
        Assert.Equal(HttpStatusCode.BadRequest, await CreateAsync("Test-Spa\rGmbH", "BKAUATWW"));
        Assert.Equal(HttpStatusCode.BadRequest, await CreateAsync("Test-Spa", "BKAU\nATWW"));

        var tenant = await spa.GetAsync<TenantDto>("/api/tenant", Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        foreach (var (holder, bic, expected) in new[]
        {
            ("Test-Spa GmbH", "BKAUATWW", HttpStatusCode.OK),
            ("Test-Spa\nDE89370400440532013000", "BKAUATWW", HttpStatusCode.BadRequest),
            ("Test-Spa GmbH", "BKAU\nATWW", HttpStatusCode.BadRequest),
        })
        {
            await spa.PutAsync<TenantDto>("/api/tenant", new TenantInput(tenant.Name, tenant.Country,
                new CompanyProfile(null, null, null, null, null, null, null, null, null, null, holder, Iban, bic, null, null, null)), Ct);
            using var qr = await spa.Client.GetAsync($"/api/pos/bills/{bill.Id}/instant-transfer", Ct);
            Assert.Equal(expected, qr.StatusCode);
        }
    }

    [Fact]
    public async Task Pruefung_Leeren_und_Recht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        var url = Url(register);
        async Task<HttpStatusCode> PutAsync(HttpClient client, string? payee, string? iban)
        {
            using var response = await client.PutAsJsonAsync(url, new RegisterBankAccountDto(payee, iban, null), TestSpa.Json, Ct);
            return response.StatusCode;
        }

        Assert.Equal(HttpStatusCode.OK, await PutAsync(spa.Client, "Test-Spa GmbH", Iban));
        Assert.Equal(HttpStatusCode.BadRequest, await PutAsync(spa.Client, "Test-Spa GmbH", "AT611904300234573202"));
        Assert.Equal(HttpStatusCode.BadRequest, await PutAsync(spa.Client, " ", Iban));
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        Assert.Equal(HttpStatusCode.Forbidden, await PutAsync(reception, null, null));
        Assert.Equal(new RegisterBankAccountDto("Test-Spa GmbH", Iban, null), await spa.GetAsync<RegisterBankAccountDto>(url, Ct));
        Assert.Equal(HttpStatusCode.OK, await PutAsync(spa.Client, null, null));
        Assert.Equal(new RegisterBankAccountDto(null, null, null), await spa.GetAsync<RegisterBankAccountDto>(url, Ct));
    }
}
