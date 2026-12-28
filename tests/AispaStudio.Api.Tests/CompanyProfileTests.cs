using System.Net;
using AispaStudio.Api.Online;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Firmendaten des Spas (ADR 0052): pflegen, Impressum, Rechnung und Sofortüberweisung an Standorten ohne eigene Angaben.</summary>
public sealed class CompanyProfileTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly CompanyProfile Profile = new("Test-Spa GmbH", "Teststraße 1", "1010", "Wien", "+43 1 234 56 78", "office@test-spa.at",
        "https://test-spa.at", " atu12345678 ", "FN 123456a", "Handelsgericht Wien", "Test-Spa GmbH", "at61 1904 3002 3457 3201", "bkauatww",
        "Betrieb eines Day-Spas", "Magistratisches Bezirksamt für den 1. Bezirk", "Mitglied der WKO Wien; Gewerbeordnung");

    [Fact]
    public async Task Firmendaten_speichern_pruefen_und_als_Impressum_zeigen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var page = spa.OnlineClient();
        var tenant = await spa.GetAsync<TenantDto>("/api/tenant", Ct);
        var before = await page.GetFromJsonAsync<OnlineImprint>("/api/online/imprint", TestSpa.Json, Ct);

        var invalid = await spa.Client.PutAsJsonAsync("/api/tenant",
            new TenantInput(tenant.Name, tenant.Country, Profile with { Iban = "AT00 1234", Email = "kein-mail" }), TestSpa.Json, Ct);
        var saved = await spa.PutAsync<TenantDto>("/api/tenant", new TenantInput("Test-Spa am Ring", tenant.Country, Profile), Ct);
        var renamedOnly = await spa.PutAsync<TenantDto>("/api/tenant", new TenantInput("Test-Spa am Ring", tenant.Country), Ct);
        var imprint = await page.GetFromJsonAsync<OnlineImprint>("/api/online/imprint", TestSpa.Json, Ct);

        Assert.False(before!.Complete);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var problem = await invalid.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(TestSpa.Json, Ct);
        Assert.Equal(["email", "iban"], problem!.Errors.Keys.Order());
        Assert.Equal(Profile with { VatId = "ATU12345678", Iban = "AT611904300234573201", Bic = "BKAUATWW" }, saved.Company);
        Assert.Equal(saved.Company, renamedOnly.Company);
        Assert.Equal(("Test-Spa am Ring", "Test-Spa GmbH", "Teststraße 1", "ATU12345678", "Mitglied der WKO Wien; Gewerbeordnung", true),
            (imprint!.SpaName, imprint.LegalName, imprint.Street, imprint.VatId, imprint.ChamberAndRules, imprint.Complete));
        Assert.DoesNotContain("AT611904300234573201", await page.GetStringAsync("/api/online/imprint", Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Die_Adresse_der_Datenschutzerklaerung_nimmt_nur_https()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var tenant = await spa.GetAsync<TenantDto>("/api/tenant", Ct);

        foreach (var address in new[] { "http://test-spa.at/datenschutz", "javascript:alert(1)", "test-spa.at/datenschutz", "https:///datenschutz" })
        {
            var refused = await spa.Client.PutAsJsonAsync("/api/tenant",
                new TenantInput(tenant.Name, tenant.Country, Profile with { PrivacyUrl = address }), TestSpa.Json, Ct);

            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            var problem = await refused.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(TestSpa.Json, Ct);
            Assert.Equal(["privacyUrl"], problem!.Errors.Keys);
        }
    }

    [Fact]
    public async Task Die_Adresse_der_Datenschutzerklaerung_wird_gespeichert_und_im_Kundenbereich_genannt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var page = spa.OnlineClient();
        var tenant = await spa.GetAsync<TenantDto>("/api/tenant", Ct);

        await spa.PutAsync<TenantDto>("/api/tenant",
            new TenantInput(tenant.Name, tenant.Country, Profile with { PrivacyUrl = " https://test-spa.at/datenschutz " }), Ct);
        var loaded = await spa.GetAsync<TenantDto>("/api/tenant", Ct);
        var imprint = await page.GetFromJsonAsync<OnlineImprint>("/api/online/imprint", TestSpa.Json, Ct);

        Assert.Equal("https://test-spa.at/datenschutz", loaded.Company!.PrivacyUrl);
        Assert.Equal("https://test-spa.at/datenschutz", imprint!.PrivacyUrl);
        var locations = await page.GetFromJsonAsync<List<OnlineLocation>>("/api/online/locations", TestSpa.Json, Ct);
        Assert.Equal("https://test-spa.at/datenschutz", Assert.Single(locations!).PrivacyUrl);
    }

    [Fact]
    public async Task Ohne_eingetragene_Datenschutzerklaerung_wird_keine_Fassung_als_bestaetigt_gespeichert()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var without = await BookedVersionAsync(spa, TestSpa.At(10));
        var tenant = await spa.GetAsync<TenantDto>("/api/tenant", Ct);
        await spa.PutAsync<TenantDto>("/api/tenant",
            new TenantInput(tenant.Name, tenant.Country, Profile with { PrivacyUrl = "https://test-spa.at/datenschutz" }), Ct);
        var with = await BookedVersionAsync(spa, TestSpa.At(12));

        Assert.Equal(("no-policy", "2026-10"), (without, with));
    }

    private async Task<string> BookedVersionAsync(TestSpa spa, DateTimeOffset start)
    {
        using var page = spa.OnlineClient();
        var response = await page.PostAsJsonAsync("/api/online/bookings", new OnlineBookingRequest(spa.Location.Id, spa.MassageTreatment.Id, start,
            new OnlineContact("Lena", "Gast", $"kundin-{Guid.NewGuid():N}@example.at", "+43 1 234"), null, true, "de"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var booked = await TestSpa.ReadAsync<OnlineBookingConfirmation>(response, Ct);

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<OnlineDbContext>().OnlineBookings.IgnoreQueryFilters().AsNoTracking()
            .Where(b => b.AppointmentId == booked.Appointment.Id).Select(b => b.PrivacyNoticeVersion).SingleAsync(Ct);
    }

    [Fact]
    public async Task Belege_behalten_ihre_Firma_und_Sofortueberweisung_nimmt_die_Firmendaten_nur_ohne_eigene_am_Standort()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var tenant = await spa.GetAsync<TenantDto>("/api/tenant", Ct);
        var register = await spa.PostAsync<CashRegisterDto>("/api/pos/registers",
            new CashRegisterInput(spa.Location.Id, $"T-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa\nTeststraße 1, 1010 Wien", null, null, null), Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Custom, null, null, 1, 12.50m, 0, "Tee", TaxCategory.Normal, null, null, null), Ct);

        var withoutAccount = await spa.Client.GetAsync($"/api/pos/bills/{bill.Id}/instant-transfer", Ct);
        await spa.PutAsync<TenantDto>("/api/tenant", new TenantInput(tenant.Name, tenant.Country, Profile), Ct);
        var qr = await spa.GetAsync<InstantTransferQr>($"/api/pos/bills/{bill.Id}/instant-transfer", Ct);
        var receipt = await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, 12.50m, null, null)]), Ct);

        // Eigene Gesellschaft am Standort: deren Angaben, und kein Konto einer anderen Gesellschaft für die Sofortüberweisung.
        var location = (await spa.GetAsync<List<LocationDto>>("/api/locations", Ct)).Single(l => l.Id == spa.Location.Id);
        await spa.PutAsync<LocationDto>($"/api/locations/{location.Id}", new LocationInput(location.Name, location.TimeZone, location.Currency,
            location.OpeningHours, location.Region, null, new LocationCompany("Test-Spa Ring GmbH", "ATU87654321", null, null)), Ct);
        var own = await spa.GetAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}", Ct);
        var next = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        next = await spa.PostAsync<BillDto>($"/api/pos/bills/{next.Id}/lines",
            new BillLineInput(BillLineKind.Custom, null, null, 1, 5m, 0, "Tee", TaxCategory.Normal, null, null, null), Ct);
        var sold = await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{next.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, 5m, null, null)]), Ct);
        var voided = await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/void", new VoidRequest("Irrtum"), Ct);
        var reprint = await spa.Client.GetStringAsync($"/api/pos/receipts/{receipt.Id}/print?format=Text&width=42&copy=true", Ct);
        next = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        next = await spa.PostAsync<BillDto>($"/api/pos/bills/{next.Id}/lines",
            new BillLineInput(BillLineKind.Custom, null, null, 1, 5m, 0, "Tee", TaxCategory.Normal, null, null, null), Ct);
        var ownWithoutAccount = await spa.Client.GetAsync($"/api/pos/bills/{next.Id}/instant-transfer", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, withoutAccount.StatusCode);
        var lines = qr.Payload.Split('\n');
        Assert.Equal(("BKAUATWW", "Test-Spa GmbH", "AT611904300234573201"), (lines[4], lines[5], lines[6]));
        Assert.Equal(new LocationCompany("Test-Spa GmbH", "ATU12345678", "FN 123456a", "Handelsgericht Wien"), receipt.Company);
        // Der alte Beleg behält die Angaben vom Ausstellen, auch im Nachdruck; neuer Verkauf und Storno tragen die neuen.
        Assert.Equal(receipt.Company, own.Company);
        Assert.Contains("UID ATU12345678", reprint, StringComparison.Ordinal);
        Assert.DoesNotContain("ATU87654321", reprint, StringComparison.Ordinal);
        Assert.Equal(new LocationCompany("Test-Spa Ring GmbH", "ATU87654321", null, null), sold.Company);
        Assert.Equal(sold.Company, voided.Company);
        Assert.Equal(HttpStatusCode.BadRequest, ownWithoutAccount.StatusCode);
    }
}
