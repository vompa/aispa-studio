using System.Text.Json;
using AispaStudio.Contracts;
using ClosedXML.Excel;
using DocumentFormat.OpenXml.Packaging;

namespace AispaStudio.Api.Tests;

/// <summary>Summen über Standorte mit verschiedenen Währungen (T-503): keine Zahl, sondern der Hinweis.</summary>
public sealed class CurrencyTotalsTests(ApiFixture fixture)
{
    private const string Hint = "Keine Summe: Standorte mit verschiedenen Währungen";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DateOnly ViennaToday =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna")).DateTime);

    [Fact]
    public async Task Offene_Gutscheine_haben_nur_in_einer_Währung_eine_Summe()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var vienna = await RegisterAsync(spa, spa.Location.Id, FiscalCountry.AT);
        await SellVoucherAsync(spa, vienna, 80m);
        var zurich = await ZurichAsync(spa);

        var one = await ReportAsync(spa, spa.Location.Id);
        var other = await ReportAsync(spa, zurich.Id);
        await SellVoucherAsync(spa, await RegisterAsync(spa, zurich.Id, FiscalCountry.CH), 50m);
        var two = await ReportAsync(spa, spa.Location.Id);
        var compliance = await JsonAsync(spa, $"/api/reports/locations/{spa.Location.Id}/compliance?date={ViennaToday:yyyy-MM-dd}");

        // Given nur ein Euro-Gutschein; Then zeigt der Bericht in Euro die Summe, der in Franken keine
        Assert.Equal(80m, Tile(one).GetProperty("value").GetDecimal());
        Assert.Equal(80m, one.GetProperty("openVouchers").GetProperty("balance").GetDecimal());
        Assert.Equal(JsonValueKind.Null, Tile(other).GetProperty("value").ValueKind);
        Assert.Equal(Hint, Tile(other).GetProperty("note").GetString());
        // When ein Franken-Gutschein dazukommt; Then fehlt die Summe überall, die Anzahl und die Zeilen mit ihrer Währung bleiben
        Assert.Equal(JsonValueKind.Null, Tile(two).GetProperty("value").ValueKind);
        Assert.Equal(Hint, Tile(two).GetProperty("note").GetString());
        Assert.Equal(JsonValueKind.Null, two.GetProperty("openVouchers").GetProperty("balance").ValueKind);
        Assert.Equal(2, two.GetProperty("openVouchers").GetProperty("count").GetInt32());
        Assert.Equal(["CHF", "EUR"], two.GetProperty("openVouchers").GetProperty("rows").EnumerateArray().Select(r => r.GetProperty("currency").GetString()).Order());
        Assert.Equal(JsonValueKind.Null, compliance.GetProperty("voucherLiabilities").ValueKind);
        Assert.True(compliance.GetProperty("mixedCurrencies").GetBoolean());
    }

    [Fact]
    public async Task PDF_Word_und_CSV_nennen_den_Hinweis_statt_der_gemischten_Summe()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await SellVoucherAsync(spa, await RegisterAsync(spa, spa.Location.Id, FiscalCountry.AT), 80m);
        var zurich = await ZurichAsync(spa);
        await SellVoucherAsync(spa, await RegisterAsync(spa, zurich.Id, FiscalCountry.CH), 51m);
        var root = $"/api/reports/locations/{spa.Location.Id}/management";
        var range = $"from={ViennaToday:yyyy-MM-dd}&until={ViennaToday:yyyy-MM-dd}";

        var csv = await spa.Client.GetStringAsync($"{root}/export?{range}&format=csv", Ct);
        var pdf = PdfText.Text(await spa.Client.GetByteArrayAsync($"{root}/pdf?{range}", Ct));

        using var word = WordprocessingDocument.Open(new MemoryStream(await spa.Client.GetByteArrayAsync($"{root}/export?{range}&format=docx&content=report", Ct)), false);
        var text = word.MainDocumentPart!.Document!.Body!.InnerText;
        using var excel = new XLWorkbook(new MemoryStream(await spa.Client.GetByteArrayAsync($"{root}/export?{range}&format=xlsx&content=report", Ct)));
        var cells = excel.Worksheets.SelectMany(s => s.CellsUsed()).Select(c => c.GetString()).ToList();

        // 80 € + 51 CHF wären 131: Die Zahl steht nirgends, der Hinweis steht da
        Assert.Contains(Hint, csv, StringComparison.Ordinal);
        Assert.DoesNotContain("131", csv, StringComparison.Ordinal);
        Assert.Contains("Keine Summe", pdf, StringComparison.Ordinal);
        Assert.DoesNotContain("131,00", pdf, StringComparison.Ordinal);
        Assert.Contains(Hint, text, StringComparison.Ordinal);
        Assert.DoesNotContain("131,00", text, StringComparison.Ordinal);
        Assert.Contains(Hint, cells);
        Assert.Contains("CHF 51,00", cells.Select(c => c.Replace('\u00a0', ' ')));
        Assert.DoesNotContain("131", cells);
    }

    [Fact]
    public async Task Lagerwert_entfällt_nur_ohne_Preis_in_der_Währung_des_Standorts()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var oil = await spa.PostAsync<StockItemDto>("/api/stock/items", new StockItemInput("Massageöl", "Stück", 2m, 0m, null), Ct);
        var zurich = await ZurichAsync(spa);
        await ReceiveAsync(spa, spa.Location.Id, oil.Id, 10m, 2m);
        await ReceiveAsync(spa, zurich.Id, oil.Id, 10m, 3m);
        var path = $"/api/stock/locations/{spa.Location.Id}";

        // Jeder Standort rechnet mit dem Preis seiner Währung
        var both = await JsonAsync(spa, path);
        Assert.Equal(20m, both.GetProperty("totalValue").GetDecimal());
        Assert.False(both.GetProperty("mixedCurrencies").GetBoolean());
        Assert.Equal(30m, (await JsonAsync(spa, $"/api/stock/locations/{zurich.Id}")).GetProperty("totalValue").GetDecimal());

        // Ein nur in Franken gekauftes Material hat in Wien keinen Preis, auch nicht 0
        var salt = await spa.PostAsync<StockItemDto>("/api/stock/items", new StockItemInput("Badesalz", "Stück", null, 0m, null), Ct);
        await ReceiveAsync(spa, zurich.Id, salt.Id, 5m, 3m);
        await TransferAsync(spa, zurich.Id, spa.Location.Id, salt.Id, 2m);
        var without = await JsonAsync(spa, path);
        Assert.Equal(JsonValueKind.Null, without.GetProperty("totalValue").ValueKind);
        Assert.Equal(salt.Id, Assert.Single(without.GetProperty("foreignItems").EnumerateArray()).GetGuid());
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        // Ohne das Recht auf die Einkaufspreise kommt auch der Hinweis nicht
        Assert.False(JsonElement.Parse(await reception.GetStringAsync(path, Ct)).GetProperty("mixedCurrencies").GetBoolean());
    }

    [Fact]
    public async Task Umbuchung_in_eine_andere_Währung_nimmt_keinen_Preis_mit()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var oil = await spa.PostAsync<StockItemDto>("/api/stock/items", new StockItemInput("Massageöl", "Stück", 10m, 0m, null), Ct);
        var zurich = await ZurichAsync(spa);
        await ReceiveAsync(spa, spa.Location.Id, oil.Id, 10m, 10m);

        var moved = await TransferAsync(spa, spa.Location.Id, zurich.Id, oil.Id, 4m);

        Assert.Equal(10m, moved.Single(m => m.LocationId == spa.Location.Id).UnitCost);
        Assert.Null(moved.Single(m => m.LocationId == zurich.Id).UnitCost);
        // Der erste Zugang in Franken setzt genau seinen Preis, der Bestand ohne Preis zählt nicht mit 0
        await ReceiveAsync(spa, zurich.Id, oil.Id, 10m, 20m);
        var item = Assert.Single((await spa.Client.GetFromJsonAsync<List<StockItemDto>>("/api/stock/items", TestSpa.Json, Ct))!);
        Assert.Equal((10m, 20m), (item.PriceIn("EUR"), item.PriceIn("CHF")));
    }

    [Fact]
    public async Task Lieferung_ohne_bekannten_Preis_legt_keinen_Preis_0_an()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var oil = await spa.PostAsync<StockItemDto>("/api/stock/items", new StockItemInput("Massageöl", "Stück", 10m, 0m, null), Ct);
        var zurich = await ZurichAsync(spa);
        var draft = await spa.PostAsync<PurchaseOrderDto>($"/api/stock/locations/{zurich.Id}/orders",
            new PurchaseOrderInput("Aroma GmbH", [new PurchaseOrderLineInput(oil.Id, 5m)]), Ct);
        Assert.Null(Assert.Single(draft.Lines).UnitCost);
        Assert.Null(draft.Total);
        await spa.PostAsync<PurchaseOrderDto>($"/api/stock/orders/{draft.Id}/ordered", new { }, Ct);

        await spa.PostAsync<PurchaseOrderDto>($"/api/stock/orders/{draft.Id}/deliveries",
            new PurchaseOrderDeliveryInput([new PurchaseOrderDeliveryLineInput(draft.Lines[0].Id, 5m)]), Ct);

        var item = Assert.Single((await spa.Client.GetFromJsonAsync<List<StockItemDto>>("/api/stock/items", TestSpa.Json, Ct))!);
        Assert.Null(item.PriceIn("CHF"));
    }

    [Fact]
    public async Task Vollkosten_ohne_Preis_in_der_Währung_sind_unbekannt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var oil = await spa.PostAsync<StockItemDto>("/api/stock/items", new StockItemInput("Massageöl", "ml", null, 0m, null), Ct);
        var zurich = await ZurichAsync(spa);
        await ReceiveAsync(spa, zurich.Id, oil.Id, 100m, 0.2m);
        await spa.PutAsync<List<MaterialLine>>($"/api/costs/treatments/{spa.MassageTreatment.Id}/materials",
            new List<MaterialLine> { new("Massageöl", 30m, "ml", 0m, oil.Id) }, Ct);

        var analysis = await spa.Client.GetFromJsonAsync<CostAnalysisDto>(
            $"/api/costs/locations/{spa.Location.Id}/analysis?month={ViennaToday:yyyy-MM}", TestSpa.Json, Ct);

        var massage = analysis!.Treatments.Single(t => t.TreatmentId == spa.MassageTreatment.Id);
        Assert.Null(massage.Material);
        Assert.Null(massage.Total);
        Assert.Contains("Kein Einkaufspreis in EUR für: Massageöl.", massage.Missing);
    }

    [Fact]
    public async Task Tagessumme_im_Verlauf_fehlt_nur_bei_zwei_Währungen_und_kommt_mit_einem_Standort_wieder()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await SellVoucherAsync(spa, await RegisterAsync(spa, spa.Location.Id, FiscalCountry.AT), 80m);
        var zurich = await ZurichAsync(spa);
        await SellVoucherAsync(spa, await RegisterAsync(spa, zurich.Id, FiscalCountry.CH), 50m);

        var all = Assert.Single((await JsonAsync(spa, "/api/history?kinds=Paid")).GetProperty("daySums").EnumerateArray());
        var single = Assert.Single((await JsonAsync(spa, $"/api/locations/{zurich.Id}/history?kinds=Paid")).GetProperty("daySums").EnumerateArray());

        Assert.Equal(JsonValueKind.Null, all.GetProperty("payments").ValueKind);
        Assert.Equal(50m, single.GetProperty("payments").GetDecimal());
        Assert.Equal("CHF", single.GetProperty("currency").GetString());
    }

    [Fact]
    public async Task Offene_Rechnungen_eines_Gasts_in_zwei_Währungen_haben_keine_Summe()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var vienna = await RegisterAsync(spa, spa.Location.Id, FiscalCountry.AT);
        var zurich = await ZurichAsync(spa);
        var swiss = await RegisterAsync(spa, zurich.Id, FiscalCountry.CH);
        await OpenVoucherBillAsync(spa, vienna, spa.Customer.Id, 80m);
        var path = $"/api/customers/{spa.Customer.Id}/summary";

        var one = (await JsonAsync(spa, path)).GetProperty("open");
        await OpenVoucherBillAsync(spa, swiss, spa.Customer.Id, 50m);
        var two = (await JsonAsync(spa, path)).GetProperty("open");

        Assert.Equal((80m, "EUR"), (one.GetProperty("openAmount").GetDecimal(), one.GetProperty("currency").GetString()));
        Assert.Equal(JsonValueKind.Null, two.GetProperty("openAmount").ValueKind);
    }

    [Fact]
    public async Task Assistent_nennt_jeden_Betrag_in_der_Währung_seines_Standorts()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var steiner = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Christian", "Steiner", null, null, null, null), Ct);
        var register = await RegisterAsync(spa, spa.Location.Id, FiscalCountry.AT);
        var sale = await OpenVoucherBillAsync(spa, register, steiner.Id, 50m);
        var sold = await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{sale.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, 50m, null, null)]), Ct);
        await OpenVoucherBillAsync(spa, register, steiner.Id, 30m);
        var visit = await spa.BookOkAsync(TestSpa.At(14, date: TestSpa.Monday.AddDays(7)), Ct, spa.Ben.Id, customer: steiner.Id);
        var deposit = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, steiner.Id, []), Ct);
        deposit = await spa.PostAsync<BillDto>($"/api/pos/bills/{deposit.Id}/lines",
            new BillLineInput(BillLineKind.Deposit, visit.Id, null, 1, 20m, 0, null, null, null, null, null), Ct);
        await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{deposit.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, 20m, null, null)]), Ct);
        var zurich = await ZurichAsync(spa);
        var kit = new AnswerKit(fixture);

        // When in Zürich (Franken) nach den Wiener Beträgen gefragt wird
        var balance = await kit.AnswerAsync(spa, "offene rechnung und anzahlung herr steiner", role: StaffRole.Reception, locationId: zurich.Id);
        var vouchers = await kit.AnswerAsync(spa, "hat herr steiner noch einen gutschein", role: StaffRole.Reception, locationId: zurich.Id);
        var one = await kit.AnswerAsync(spa, $"Wie viel ist auf Gutschein {Assert.Single(sold.IssuedVouchers).Code} noch drauf?", role: StaffRole.Reception,
            locationId: zurich.Id);

        // Then stehen sie in Euro da
        Assert.StartsWith("30,00 EUR", Assert.Single(balance.Items!, i => i.Title == "Offene Rechnung").Detail, StringComparison.Ordinal);
        Assert.StartsWith("20,00 EUR", Assert.Single(balance.Items!, i => i.Title == "Anzahlung").Detail, StringComparison.Ordinal);
        Assert.StartsWith("Rest 50,00 EUR", Assert.Single(vouchers.Items!).Detail, StringComparison.Ordinal);
        Assert.Contains("noch 50,00 EUR (ursprünglich 50,00 EUR)", one.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Zugang_in_Franken_ändert_den_Einkaufspreis_eines_Euro_Standorts_nicht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var oil = await spa.PostAsync<StockItemDto>("/api/stock/items", new StockItemInput("Massageöl", "Stück", 10m, 0m, null), Ct);
        var zurich = await ZurichAsync(spa);
        await ReceiveAsync(spa, spa.Location.Id, oil.Id, 10m, 10m);

        await ReceiveAsync(spa, zurich.Id, oil.Id, 10m, 20m);

        var items = await spa.Client.GetFromJsonAsync<List<StockItemDto>>("/api/stock/items", TestSpa.Json, Ct);
        Assert.Equal(10m, Assert.Single(items!).PriceIn("EUR"));
    }

    private static async Task<List<StockMovementDto>> TransferAsync(TestSpa spa, Guid from, Guid to, Guid itemId, decimal quantity) =>
        await spa.PostAsync<List<StockMovementDto>>($"/api/stock/locations/{from}/movements",
            new StockMovementInput(itemId, StockMovementKind.Transfer, quantity, TargetLocationId: to, StoragePlaceId: await MainPlaceAsync(spa, from)), Ct);

    private static async Task<Guid> MainPlaceAsync(TestSpa spa, Guid locationId) =>
        (await JsonAsync(spa, $"/api/stock/locations/{locationId}/storage-places")).EnumerateArray().First().GetProperty("id").GetGuid();

    private static JsonElement Tile(JsonElement report) =>
        report.GetProperty("kpis").EnumerateArray().Single(k => k.GetProperty("key").GetString() == "voucherLiabilities");

    private static async Task<JsonElement> JsonAsync(TestSpa spa, string path) =>
        JsonElement.Parse(await spa.Client.GetStringAsync(path, Ct));

    private static Task<JsonElement> ReportAsync(TestSpa spa, Guid locationId) =>
        JsonAsync(spa, $"/api/reports/locations/{locationId}/management?from={ViennaToday:yyyy-MM-dd}&until={ViennaToday:yyyy-MM-dd}");

    private static Task<LocationDto> ZurichAsync(TestSpa spa) =>
        spa.PostAsync<LocationDto>("/api/locations", new LocationInput("Zürich", "Europe/Zurich", "CHF", []), Ct);

    private static Task<CashRegisterDto> RegisterAsync(TestSpa spa, Guid locationId, FiscalCountry country) =>
        spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(locationId, $"R-{Guid.NewGuid():N}"[..14],
            country, "Test-Spa GmbH", "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);

    private static async Task<BillDto> OpenVoucherBillAsync(TestSpa spa, CashRegisterDto register, Guid? customerId, decimal amount)
    {
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, customerId, []), Ct);
        return await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Voucher, null, null, 1, amount, 0, null, null, null, VoucherKind.MultiPurpose, null), Ct);
    }

    private static async Task SellVoucherAsync(TestSpa spa, CashRegisterDto register, decimal amount)
    {
        var bill = await OpenVoucherBillAsync(spa, register, null, amount);
        await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, bill.Open, null, null)]), Ct);
    }

    private static Task<List<StockMovementDto>> ReceiveAsync(TestSpa spa, Guid locationId, Guid itemId, decimal quantity, decimal unitCost) =>
        spa.PostAsync<List<StockMovementDto>>($"/api/stock/locations/{locationId}/movements",
            new StockMovementInput(itemId, StockMovementKind.GoodsReceipt, quantity, unitCost), Ct);
}
