using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Nacherfassung von Ersatzbelegen, die die Windows-App ohne Verbindung ausgegeben hat (ADR 0096).</summary>
public sealed class SubstituteReceiptTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Ersatzbeleg_wird_als_signierter_Beleg_nacherfasst_und_nennt_Nummer_und_Zeit_des_Ersatzbelegs()
    {
        // Given ein eingecheckter Termin über 79,00 und ein Artikel über 12,50, ohne Verbindung bar und mit Karte kassiert
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var article = await ArticleAsync(spa);
        var issuedAt = DateTimeOffset.UtcNow.AddHours(-2);
        var input = new SubstituteReceiptInput(Guid.CreateVersion7(), "E-EMPFANG1-20261116-001", issuedAt, spa.Customer.Id, [appointment.Id],
            [new SubstituteArticle(article.Id, 1)],
            [new PaymentInput(PaymentMethod.Card, 50m, null, null), new PaymentInput(PaymentMethod.Cash, 46.50m, null, null)], 91.50m, 5m);

        // When die App den Ersatzbeleg nacherfasst
        var receipt = await ReenterAsync(spa, register, input);

        // Then entsteht ein gewöhnlicher signierter Beleg mit dem Bezug auf den Ersatzbeleg
        Assert.Equal((91.50m, 5m, 0m), (receipt.Total, receipt.Tip, receipt.Change));
        Assert.Equal("E-EMPFANG1-20261116-001", receipt.SubstituteNumber);
        Assert.Equal(issuedAt.ToUnixTimeSeconds(), receipt.SubstituteIssuedAt!.Value.ToUnixTimeSeconds());
        Assert.True(receipt.IssuedAt > issuedAt.AddHours(1));
        Assert.NotNull(receipt.FiscalCode);
        Assert.False(receipt.SignatureDeviceFailed);
        Assert.Equal(2, receipt.Lines.Count);
        Assert.Equal(spa.Customer.Id, receipt.CustomerId);
        Assert.Equal(BillStatus.Settled, (await spa.GetAsync<BillDto>($"/api/pos/bills/{receipt.BillId}", Ct)).Status);

        // And der Bon nennt die Nacherfassung
        var text = await spa.Client.GetStringAsync($"/api/pos/receipts/{receipt.Id}/print?format=Text", Ct);
        Assert.Contains("Nacherfassung zu Ersatzbeleg", text, StringComparison.Ordinal);
        Assert.Contains("E-EMPFANG1-20261116-001", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Derselbe_Ersatzbeleg_noch_einmal_gesendet_liefert_denselben_Beleg_und_bucht_nichts_doppelt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var article = await ArticleAsync(spa);
        var input = new SubstituteReceiptInput(Guid.CreateVersion7(), "E-1", DateTimeOffset.UtcNow.AddMinutes(-30), null, null,
            [new SubstituteArticle(article.Id, 2)], [new PaymentInput(PaymentMethod.Cash, 25m, null, null)], 25m);

        var first = await ReenterAsync(spa, register, input);
        var second = await ReenterAsync(spa, register, input);

        Assert.Equal(first.Id, second.Id);
        Assert.Equal(first.Number, second.Number);
        var report = await spa.GetAsync<DayClosingDto>($"/api/pos/registers/{register.Id}/day-report", Ct);
        Assert.Equal((1, 25m), (report.ReceiptCount, report.Revenue));
    }

    [Fact]
    public async Task Weicht_die_Summe_vom_Stand_der_Kasse_ab_wird_nichts_gebucht_und_die_Meldung_nennt_beide_Betraege()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var article = await ArticleAsync(spa);
        var input = new SubstituteReceiptInput(Guid.CreateVersion7(), "E-2", DateTimeOffset.UtcNow.AddMinutes(-30), null, null,
            [new SubstituteArticle(article.Id, 1)], [new PaymentInput(PaymentMethod.Cash, 10m, null, null)], 10m);

        var response = await PostAsync(spa, register, input);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(Ct);
        Assert.Contains("E-2", body, StringComparison.Ordinal);
        Assert.Contains("10,00", body, StringComparison.Ordinal);
        Assert.Contains("12,50", body, StringComparison.Ordinal);
        var report = await spa.GetAsync<DayClosingDto>($"/api/pos/registers/{register.Id}/day-report", Ct);
        Assert.Equal(0, report.ReceiptCount);
    }

    [Fact]
    public async Task Ein_schon_abgerechneter_Termin_und_ungueltige_Angaben_werden_abgelehnt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);
        SubstituteReceiptInput Input(string number, DateTimeOffset at, IReadOnlyList<Guid>? appointments) => new(Guid.CreateVersion7(), number, at, null,
            appointments, null, [new PaymentInput(PaymentMethod.Cash, 79m, null, null)], 79m);

        var billed = await PostAsync(spa, register, Input("E-3", DateTimeOffset.UtcNow.AddMinutes(-5), [appointment.Id]));
        var future = await PostAsync(spa, register, Input("E-4", DateTimeOffset.UtcNow.AddHours(2), [appointment.Id]));
        var noNumber = await PostAsync(spa, register, Input(" ", DateTimeOffset.UtcNow.AddMinutes(-5), [appointment.Id]));
        var empty = await PostAsync(spa, register, Input("E-5", DateTimeOffset.UtcNow.AddMinutes(-5), null));

        Assert.Equal(HttpStatusCode.Conflict, billed.StatusCode);
        Assert.Contains("schon auf einer Rechnung", await billed.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, future.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noNumber.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
    }

    [Fact]
    public async Task Eine_ohne_Verbindung_begonnene_Rechnung_entsteht_einmal_und_steht_dem_Ersatzbeleg_nicht_im_Weg()
    {
        // Given eine am Gerät begonnene Rechnung mit Termin und zwei Artikeln; die Antwort der ersten Übernahme ging verloren
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var article = await ArticleAsync(spa);
        var takeOver = new BillInput(register.Id, null, [appointment.Id], null, [new SubstituteArticle(article.Id, 1)], Guid.CreateVersion7());
        await spa.PostAsync<BillDto>("/api/pos/bills", takeOver, Ct);

        // When die App sie mit einem Artikel mehr noch einmal sendet
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", takeOver with { Articles = [new SubstituteArticle(article.Id, 2)] }, Ct);

        // Then gibt es eine Rechnung mit dem letzten Stand
        Assert.Equal((takeOver.Id, 104m), (bill.Id, bill.Open));
        Assert.Equal(bill.Id, Assert.Single(await spa.GetAsync<List<BillDto>>($"/api/pos/registers/{register.Id}/bills", Ct)).Id);

        // When die Verbindung wieder weg war und dieselbe Rechnung mit einem Ersatzbeleg bezahlt wurde
        var input = new SubstituteReceiptInput(Guid.CreateVersion7(), "E-T1", DateTimeOffset.UtcNow.AddMinutes(-5), null, [appointment.Id],
            [new SubstituteArticle(article.Id, 2)], [new PaymentInput(PaymentMethod.Cash, 104m, null, null)], 104m, BillId: bill.Id);
        var receipt = await ReenterAsync(spa, register, input);

        // Then ist der Ersatzbeleg gebucht und nichts bleibt offen oder doppelt
        Assert.Equal(104m, receipt.Total);
        Assert.Empty(await spa.GetAsync<List<BillDto>>($"/api/pos/registers/{register.Id}/bills", Ct));

        // And eine schon bezahlte Rechnung wird weder ersetzt noch ein zweites Mal nacherfasst
        var paid = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [], null, [new SubstituteArticle(article.Id, 1)], Guid.CreateVersion7()), Ct);
        await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{paid.Id}/checkout", new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, 12.50m, null, null)]), Ct);
        var again = await PostAsync(spa, register, new SubstituteReceiptInput(Guid.CreateVersion7(), "E-T2", DateTimeOffset.UtcNow.AddMinutes(-5), null, null,
            [new SubstituteArticle(article.Id, 1)], [new PaymentInput(PaymentMethod.Cash, 12.50m, null, null)], 12.50m, BillId: paid.Id));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Eine_weiterbearbeitete_oder_stornierte_Rechnung_ersetzt_die_Uebernahme_nicht()
    {
        // Given eine Rechnung mit Gutschein und eine, die kassiert und storniert wurde
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var article = await ArticleAsync(spa);
        BillInput Input(Guid id) => new(register.Id, null, [], null, [new SubstituteArticle(article.Id, 1)], id);
        var edited = await spa.PostAsync<BillDto>("/api/pos/bills", Input(Guid.CreateVersion7()), Ct);
        await spa.PostAsync<BillDto>($"/api/pos/bills/{edited.Id}/lines",
            new BillLineInput(BillLineKind.Voucher, null, null, 1, 50m, 0, null, null, null, VoucherKind.MultiPurpose, null), Ct);
        var voided = await spa.PostAsync<BillDto>("/api/pos/bills", Input(Guid.CreateVersion7()), Ct);
        var receipt = await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{voided.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, 12.50m, null, null)]), Ct);
        await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/void", new VoidRequest("Test"), Ct);

        // When die App dieselben Ids noch einmal sendet
        foreach (var id in new[] { edited.Id, voided.Id })
        {
            var answer = await spa.Client.PostAsJsonAsync("/api/pos/bills", Input(id), TestSpa.Json, Ct);
            Assert.Equal(HttpStatusCode.Conflict, answer.StatusCode);
        }

        // Then ist die weiterbearbeitete unverändert, auch wenn die App ihre Rechnung verwirft
        Assert.Equal(HttpStatusCode.Conflict, (await spa.Client.DeleteAsync($"/api/pos/bills/{edited.Id}?takenOver=true", Ct)).StatusCode);
        Assert.Equal(62.50m, (await spa.GetAsync<BillDto>($"/api/pos/bills/{edited.Id}", Ct)).Open);
    }

    [Fact]
    public async Task Die_Nacherfassung_zieht_den_Kundenrabatt_nicht_ab_weil_der_Ersatzbeleg_ihn_nicht_gewaehrt_hat()
    {
        // Given eine Kundin mit 10 % Rabatt, ihr Termin ohne Verbindung zum vollen Preis kassiert
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        await spa.PutAsync<CustomerDto>($"/api/customers/{spa.Customer.Id}/discount", new CustomerDiscount(10m), Ct);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var input = new SubstituteReceiptInput(Guid.CreateVersion7(), "E-R1", DateTimeOffset.UtcNow.AddMinutes(-10), spa.Customer.Id, [appointment.Id],
            null, [new PaymentInput(PaymentMethod.Cash, 79m, null, null)], 79m);

        // When er nacherfasst wird
        var receipt = await ReenterAsync(spa, register, input);

        // Then steht auf dem Beleg, was auf dem Ersatzbeleg steht
        var line = Assert.Single(receipt.Lines);
        Assert.Equal((79m, 0m), (line.Amount, line.Discount));
    }

    [Theory]
    [InlineData(FiscalCountry.AT, 50, "FinanzOnline")]
    [InlineData(FiscalCountry.DE, 50, "dokumentieren")]
    [InlineData(FiscalCountry.AT, 2, null)]
    public async Task Nach_mehr_als_48_Stunden_nacherfasst_erinnert_die_Kasse_an_die_Meldung_des_Ausfalls(FiscalCountry country, int hours, string? expected)
    {
        // Given ein Ersatzbeleg, ausgegeben vor n Stunden
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await spa.PostAsync<CashRegisterDto>("/api/pos/registers",
            new CashRegisterInput(spa.Location.Id, $"T-{Guid.NewGuid():N}"[..14], country, "Test-Spa GmbH\nTeststraße 1", "Test-Spa GmbH", null, null), Ct);
        var article = await ArticleAsync(spa);
        var input = new SubstituteReceiptInput(Guid.CreateVersion7(), "E-9", DateTimeOffset.UtcNow.AddHours(-hours), null, null,
            [new SubstituteArticle(article.Id, 1)], [new PaymentInput(PaymentMethod.Cash, 12.50m, null, null)], 12.50m);

        // When er nacherfasst wird
        await ReenterAsync(spa, register, input);

        // Then warnt die Kasse nur nach mehr als 48 Stunden, in Österreich mit dem Weg über FinanzOnline
        var after = (await spa.GetAsync<List<CashRegisterDto>>($"/api/pos/registers?locationId={spa.Location.Id}", Ct)).Single(r => r.Id == register.Id);
        var warning = after.Warnings.FirstOrDefault(w => w.Contains("länger als 48 Stunden nicht erreichbar", StringComparison.Ordinal));
        if (expected is null)
        {
            Assert.Null(warning);
        }
        else
        {
            Assert.Contains(expected, warning, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData(FiscalCountry.AT, "ohne unnötigen Aufschub über FinanzOnline melden, im Allgemeinen längstens binnen einer Woche. Auch das Ende des Ausfalls melden.")]
    [InlineData(FiscalCountry.DE, "Ursache unverzüglich beheben lassen. Ausfallzeit und Ausfallgrund dokumentieren.")]
    [InlineData(FiscalCountry.CH, "Ursache beheben lassen und den Ausfall dokumentieren.")]
    public async Task Dauert_der_Signaturausfall_ueber_48_Stunden_warnt_die_Kasse_nach_den_Regeln_des_Landes(FiscalCountry country, string expected)
    {
        // Given eine Kasse, deren Signatureinrichtung seit 49 Stunden ausgefallen ist
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await spa.PostAsync<CashRegisterDto>("/api/pos/registers",
            new CashRegisterInput(spa.Location.Id, $"T-{Guid.NewGuid():N}"[..14], country, "Test-Spa GmbH\nTeststraße 1", "Test-Spa GmbH", null, null), Ct);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        await db.CashRegisters.Where(r => r.Id == register.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.SignatureDeviceFailedSince, DateTimeOffset.UtcNow.AddHours(-49)), Ct);

        // When die Kasse ihren Stand zeigt
        var warnings = (await spa.GetAsync<CashRegisterDto>($"/api/pos/registers/{register.Id}", Ct)).Warnings;

        // Then nennt die Warnung den Weg des Landes, FinanzOnline nur in Österreich
        var warning = Assert.Single(warnings, w => w.StartsWith("Der Ausfall", StringComparison.Ordinal));
        Assert.EndsWith(expected, warning, StringComparison.Ordinal);
        Assert.Equal(country == FiscalCountry.AT, warnings.Any(w => w.Contains("FinanzOnline", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Eintritt_wird_mit_dem_Artikel_des_Bereichs_je_Person_nacherfasst_und_nur_einmal()
    {
        // Given ein Eintritt für zwei Personen in die Sauna zu 32,00 je Person, ohne Verbindung kassiert
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var accounts = await spa.GetAsync<List<RevenueAccountDto>>("/api/pos/revenue-accounts", Ct);
        var dayPass = await spa.PostAsync<ArticleDto>("/api/pos/articles",
            new ArticleInput("Tageseintritt Sauna", 32m, TaxCategory.Reduced2, accounts.First(a => a.Code == "4100").Id), Ct);
        var sauna = await spa.PostAsync<RoomDto>($"/api/locations/{spa.Location.Id}/rooms",
            new RoomInput("Sauna", 0, 10, IsArea: true, AdmissionArticleId: dayPass.Id), Ct);
        var visit = await spa.PostAsync<AreaVisitDto>("/api/area-visits",
            new AreaVisitRequest(spa.Location.Id, sauna.Id, spa.Customer.Id, TestSpa.At(10), TestSpa.At(13), 2), Ct);
        SubstituteReceiptInput Input(string number) => new(Guid.CreateVersion7(), number, DateTimeOffset.UtcNow.AddMinutes(-20), null, null, null,
            [new PaymentInput(PaymentMethod.Card, 64m, null, null)], 64m, AreaVisitIds: [visit.Id]);

        // When er nacherfasst wird
        var receipt = await ReenterAsync(spa, register, Input("E-V1"));

        // Then steht der Eintritt mit zwei Personen auf dem signierten Beleg, und ein zweiter Ersatzbeleg dafür wird abgelehnt
        var line = Assert.Single(receipt.Lines);
        Assert.Equal((2, 64m), (line.Quantity, line.Amount));
        Assert.Equal(spa.Customer.Id, receipt.CustomerId);
        Assert.NotNull(receipt.FiscalCode);
        var again = await PostAsync(spa, register, Input("E-V2"));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Contains("Dieser Eintritt steht schon auf einer Rechnung.", await again.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    private static async Task<CashRegisterDto> CreateRegisterAsync(TestSpa spa) =>
        await spa.PostAsync<CashRegisterDto>("/api/pos/registers",
            new CashRegisterInput(spa.Location.Id, $"T-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien\nATU12345678",
                "Test-Spa GmbH", null, null), Ct);

    private static async Task<ArticleDto> ArticleAsync(TestSpa spa)
    {
        var accounts = await spa.GetAsync<List<RevenueAccountDto>>("/api/pos/revenue-accounts", Ct);
        return await spa.PostAsync<ArticleDto>("/api/pos/articles",
            new ArticleInput($"Tee {Guid.NewGuid():N}"[..12], 12.50m, TaxCategory.Normal, accounts.First(a => a.Code == "4100").Id), Ct);
    }

    private static Task<HttpResponseMessage> PostAsync(TestSpa spa, CashRegisterDto register, SubstituteReceiptInput input) =>
        spa.Client.PostAsJsonAsync($"/api/pos/registers/{register.Id}/substitute-receipts", input, TestSpa.Json, Ct);

    private static async Task<ReceiptDto> ReenterAsync(TestSpa spa, CashRegisterDto register, SubstituteReceiptInput input)
    {
        var response = await PostAsync(spa, register, input);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<ReceiptDto>(TestSpa.Json, Ct))!;
    }
}
