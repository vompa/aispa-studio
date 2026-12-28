using System.Net;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>Gleiche Artikelzeilen zusammenführen und die Menge einer Zeile ändern (T-347, Paket 2).</summary>
public sealed class PosLineQuantityTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static BillLineInput ArticleLine(Guid articleId, int quantity) =>
        new(BillLineKind.Article, null, articleId, quantity, null, 0, null, null, null, null, null);

    private static async Task<(CashRegisterDto Register, ArticleDto Article)> RegisterWithArticleAsync(TestSpa spa)
    {
        var register = await spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(spa.Location.Id, $"Q-{Guid.NewGuid():N}"[..14],
            FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien", "Test-Spa GmbH", null, null), Ct);
        var account = (await spa.GetAsync<List<RevenueAccountDto>>("/api/pos/revenue-accounts", Ct))[0];
        var article = await spa.PostAsync<ArticleDto>("/api/pos/articles", new ArticleInput("Massageöl", 10m, TaxCategory.Normal, account.Id), Ct);
        return (register, article);
    }

    private static Task<BillDto> NewBillAsync(TestSpa spa, CashRegisterDto register, Guid? customerId) =>
        spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, customerId, []), Ct);

    private static Task<BillDto> AddAsync(TestSpa spa, Guid billId, BillLineInput line) =>
        spa.PostAsync<BillDto>($"/api/pos/bills/{billId}/lines", line, Ct);

    private static Task<HttpResponseMessage> SetQuantityAsync(TestSpa spa, Guid billId, Guid lineId, int quantity) =>
        spa.Client.PutAsJsonAsync($"/api/pos/bills/{billId}/lines/{lineId}/quantity", new LineQuantityInput(quantity), TestSpa.Json, Ct);

    private static Task<BillDto> GetAsync(TestSpa spa, Guid billId) => spa.GetAsync<BillDto>($"/api/pos/bills/{billId}", Ct);

    /// <summary>Bezahlt 5 € der ersten Position bar, danach ist sie teilbezahlt.</summary>
    private static Task<ReceiptDto> PayPartAsync(TestSpa spa, BillDto bill) =>
        spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest([new LineAllocation(bill.Lines[0].Id, 5m)], [new PaymentInput(PaymentMethod.Cash, 5m, null, null)]), Ct);

    [Fact]
    public async Task Derselbe_Artikel_wird_zu_einer_Zeile_mit_neu_gerechnetem_Kundenrabatt_aber_nicht_bei_Rabatt_von_Hand_oder_Teilzahlung()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, article) = await RegisterWithArticleAsync(spa);
        await spa.PutAsync<CustomerDto>($"/api/customers/{spa.Customer.Id}/discount", new CustomerDiscount(10m), Ct);

        var bill = await NewBillAsync(spa, register, spa.Customer.Id);
        await AddAsync(spa, bill.Id, ArticleLine(article.Id, 1));
        bill = await AddAsync(spa, bill.Id, ArticleLine(article.Id, 2));
        var merged = Assert.Single(bill.Lines);
        Assert.Equal((3, 3m, 27m, "Kundenrabatt 10 %"), (merged.Quantity, merged.Discount, merged.Amount, merged.DiscountNote));

        var withManual = await spa.PutAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines/{merged.Id}/discount", new LineDiscountInput(2m), Ct);
        withManual = await AddAsync(spa, withManual.Id, ArticleLine(article.Id, 1));
        Assert.Equal([3, 1], withManual.Lines.Select(l => l.Quantity));

        var partlyPaid = await NewBillAsync(spa, register, null);
        partlyPaid = await AddAsync(spa, partlyPaid.Id, ArticleLine(article.Id, 2));
        await PayPartAsync(spa, partlyPaid);
        partlyPaid = await AddAsync(spa, partlyPaid.Id, ArticleLine(article.Id, 1));
        Assert.Equal([2, 1], partlyPaid.Lines.Select(l => l.Quantity));
    }

    [Fact]
    public async Task Zusammenfuehren_folgt_dem_Rabatt_der_Zeile_nicht_der_Kundenkartei()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, article) = await RegisterWithArticleAsync(spa);
        await spa.PutAsync<CustomerDto>($"/api/customers/{spa.Customer.Id}/discount", new CustomerDiscount(10m), Ct);

        // Kundenrabatt an der Zeile zurückgenommen: bleibt ohne Rabatt.
        var withdrawn = await AddAsync(spa, (await NewBillAsync(spa, register, spa.Customer.Id)).Id, ArticleLine(article.Id, 1));
        withdrawn = await spa.PutAsync<BillDto>($"/api/pos/bills/{withdrawn.Id}/lines/{withdrawn.Lines[0].Id}/discount", new LineDiscountInput(0m), Ct);
        withdrawn = await AddAsync(spa, withdrawn.Id, ArticleLine(article.Id, 1));
        var none = Assert.Single(withdrawn.Lines);
        Assert.Equal((2, 0m, 20m), (none.Quantity, none.Discount, none.Amount));

        // Kartei ändert sich bei offener Rechnung: die Zeile rechnet weiter mit ihren 10 %.
        var open = await AddAsync(spa, (await NewBillAsync(spa, register, spa.Customer.Id)).Id, ArticleLine(article.Id, 1));
        await spa.PutAsync<CustomerDto>($"/api/customers/{spa.Customer.Id}/discount", new CustomerDiscount(20m), Ct);
        open = await AddAsync(spa, open.Id, ArticleLine(article.Id, 1));
        var kept = Assert.Single(open.Lines);
        Assert.Equal((2, 2m, 18m, "Kundenrabatt 10 %"), (kept.Quantity, kept.Discount, kept.Amount, kept.DiscountNote));
    }

    [Fact]
    public async Task Menge_einer_Artikelzeile_aendern_rechnet_Rabatt_neu_und_lehnt_bezahlt_Rabatt_von_Hand_und_andere_Art_ab()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, article) = await RegisterWithArticleAsync(spa);
        await spa.PutAsync<CustomerDto>($"/api/customers/{spa.Customer.Id}/discount", new CustomerDiscount(10m), Ct);

        var bill = await AddAsync(spa, (await NewBillAsync(spa, register, spa.Customer.Id)).Id, ArticleLine(article.Id, 1));
        var line = bill.Lines.Single();
        bill = await spa.PutAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines/{line.Id}/quantity", new LineQuantityInput(4), Ct);
        Assert.Equal((4, 4m, 36m, false), (bill.Lines[0].Quantity, bill.Lines[0].Discount, bill.Lines[0].Amount, bill.Lines[0].QuantityLocked));
        foreach (var outOfRange in new[] { 0, 1000 })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await SetQuantityAsync(spa, bill.Id, line.Id, outOfRange)).StatusCode);
        }

        // Hinzufügen mit unsinniger Menge: keine Zeile, kein Überlauf beim Zusammenführen.
        var overflow = await spa.Client.PostAsJsonAsync($"/api/pos/bills/{bill.Id}/lines", ArticleLine(article.Id, int.MaxValue), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, overflow.StatusCode);

        // Rabatt von Hand sperrt die Menge, bis er zurückgenommen ist.
        bill = await spa.PutAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines/{line.Id}/discount", new LineDiscountInput(2m), Ct);
        Assert.Equal(HttpStatusCode.BadRequest, (await SetQuantityAsync(spa, bill.Id, line.Id, 2)).StatusCode);
        Assert.True(bill.Lines[0].QuantityLocked);
        Assert.Contains("Rabatt", bill.Lines[0].QuantityLockedReason, StringComparison.Ordinal);

        // Andere Art als Artikel.
        bill = await AddAsync(spa, bill.Id, new BillLineInput(BillLineKind.Custom, null, null, 1, 12.50m, 0, "Tee", TaxCategory.Normal, null, null, null));
        var custom = bill.Lines.Single(l => l.Kind == BillLineKind.Custom);
        Assert.Equal(HttpStatusCode.BadRequest, (await SetQuantityAsync(spa, bill.Id, custom.Id, 2)).StatusCode);
        Assert.True(custom.QuantityLocked);

        // Teilbezahlt.
        var paid = await AddAsync(spa, (await NewBillAsync(spa, register, null)).Id, ArticleLine(article.Id, 2));
        await PayPartAsync(spa, paid);
        paid = await GetAsync(spa, paid.Id);
        Assert.Equal(HttpStatusCode.BadRequest, (await SetQuantityAsync(spa, paid.Id, paid.Lines[0].Id, 3)).StatusCode);
        Assert.True(paid.Lines[0].QuantityLocked);
        Assert.Contains("bezahlt", paid.Lines[0].QuantityLockedReason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Menge_3_wird_mit_Betrag_Steuer_und_Signatur_kassiert_und_der_Storno_traegt_Menge_3_und_Betrag_negativ()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, article) = await RegisterWithArticleAsync(spa);
        var bill = await AddAsync(spa, (await NewBillAsync(spa, register, null)).Id, ArticleLine(article.Id, 1));
        bill = await spa.PutAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines/{bill.Lines[0].Id}/quantity", new LineQuantityInput(3), Ct);

        var receipt = await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, bill.Open, null, null)]), Ct);
        var voided = await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/void", new VoidRequest("Falsch kassiert"), Ct);

        Assert.Equal((3, 30m), (receipt.Lines.Single().Quantity, receipt.Lines.Single().Amount));
        var tax = receipt.Taxes.Single();
        Assert.Equal((30m, 25m, 5m), (tax.Gross, tax.Net, tax.Tax));
        Assert.False(string.IsNullOrWhiteSpace(receipt.FiscalCode));
        Assert.False(string.IsNullOrWhiteSpace(voided.FiscalCode));
        Assert.Equal((3, -30m), (voided.Lines.Single().Quantity, voided.Lines.Single().Amount));
    }
}
