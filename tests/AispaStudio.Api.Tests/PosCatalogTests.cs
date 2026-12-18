using System.Net;
using System.Text.Json;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Artikelspalte der Kassa (T-347): Warengruppe, Bestand am Verkaufsort und „Häufig verkauft“ in einem Abruf.</summary>
public sealed class PosCatalogTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string StockUrl(TestSpa spa) => $"/api/stock/locations/{spa.Location.Id}";

    private static string CatalogUrl(TestSpa spa) => $"/api/pos/locations/{spa.Location.Id}/catalog";

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static async Task<(CashRegisterDto Register, Guid AccountId)> RegisterAsync(TestSpa spa, Guid? locationId = null)
    {
        var register = await spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(locationId ?? spa.Location.Id, $"K-{Guid.NewGuid():N}"[..14],
            FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien", "Test-Spa GmbH", null, null), Ct);
        return (register, (await spa.GetAsync<List<RevenueAccountDto>>("/api/pos/revenue-accounts", Ct))[0].Id);
    }

    private static Task<ArticleDto> ArticleAsync(TestSpa spa, Guid accountId, string name, string? category = null) =>
        spa.PostAsync<ArticleDto>("/api/pos/articles", new ArticleInput(name, 10m, TaxCategory.Normal, accountId, category), Ct);

    /// <summary>Verkauft die Artikel auf einer Rechnung bar und gibt den Beleg zurück.</summary>
    private static async Task<ReceiptDto> SellAsync(TestSpa spa, CashRegisterDto register, params (Guid ArticleId, int Quantity)[] lines)
    {
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        foreach (var (articleId, quantity) in lines)
        {
            bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
                new BillLineInput(BillLineKind.Article, null, articleId, quantity, null, 0, null, null, null, null, null), Ct);
        }

        return await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, bill.Open, null, null)]), Ct);
    }

    /// <summary>Katalog mit einer Uhr, die <paramref name="daysLater"/> Tage nach heute steht; angemeldet wird an dieser API (wie in <see cref="PosDayListTests"/>).</summary>
    private async Task<PosCatalogDto> CatalogAtAsync(TestSpa spa, int daysLater)
    {
        var clock = DateTimeOffset.UtcNow.AddDays(daysLater);
        await using var host = fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(new FixedTime(clock))));
        using var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var signIn = await anonymous.PostAsJsonAsync("/api/auth/dev/register",
            new DevRegistration($"test-{Guid.NewGuid():N}@aispa.test", "Test Person", StaffRole.Owner, [spa.Location.Id], null), TestSpa.Json, Ct);
        signIn.EnsureSuccessStatusCode();
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add("Cookie", string.Join("; ", signIn.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0])));
        return (await client.GetFromJsonAsync<PosCatalogDto>(CatalogUrl(spa), TestSpa.Json, Ct))!;
    }

    [Fact]
    public async Task Warengruppe_wird_beim_Anlegen_und_Aendern_gespeichert_getrimmt_und_ueber_60_Zeichen_abgelehnt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (_, accountId) = await RegisterAsync(spa);

        var created = await ArticleAsync(spa, accountId, "Massageöl", "  Pflege ");
        var changed = await spa.PutAsync<ArticleDto>($"/api/pos/articles/{created.Id}/category", new ArticleCategoryInput("Körper"), Ct);
        var tooLong = await spa.Client.PutAsJsonAsync($"/api/pos/articles/{created.Id}/category", new ArticleCategoryInput(new string('x', 61)), TestSpa.Json, Ct);
        var unknown = await spa.Client.PutAsJsonAsync($"/api/pos/articles/{Guid.NewGuid()}/category", new ArticleCategoryInput("Körper"), TestSpa.Json, Ct);
        var cleared = await spa.PutAsync<ArticleDto>($"/api/pos/articles/{created.Id}/category", new ArticleCategoryInput("  "), Ct);

        Assert.Equal(("Pflege", "Körper", null), (created.Category, changed.Category, cleared.Category));
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Contains("category", (await tooLong.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(TestSpa.Json, Ct))!.Errors.Keys);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task Artikel_aendern_laesst_Beleg_und_offene_Rechnungszeile_unveraendert()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, accountId) = await RegisterAsync(spa);
        var oil = await ArticleAsync(spa, accountId, "Öl", "Pflege");
        var receipt = await SellAsync(spa, register, (oil.Id, 1));
        var line = new BillLineInput(BillLineKind.Article, null, oil.Id, 1, null, 0, null, null, null, null, null);
        var open = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        open = await spa.PostAsync<BillDto>($"/api/pos/bills/{open.Id}/lines", line, Ct);

        var taxed = await spa.PutAsync<ArticleDto>($"/api/pos/articles/{oil.Id}", new ArticleUpdateInput(" Öl neu ", 10m, TaxCategory.Reduced1, true), Ct);
        var mixed = await spa.PostAsync<BillDto>($"/api/pos/bills/{open.Id}/lines", line, Ct);
        await spa.PutAsync<ArticleDto>($"/api/pos/articles/{oil.Id}", new ArticleUpdateInput("Öl neu", 15m, TaxCategory.Reduced1, true), Ct);
        var stored = await spa.GetAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}", Ct);
        var parked = await spa.GetAsync<BillDto>($"/api/pos/bills/{open.Id}", Ct);

        Assert.Equal(("Öl neu", TaxCategory.Reduced1, accountId, "Pflege"), (taxed.Name, taxed.TaxCategory, taxed.RevenueAccountId, taxed.Category));
        Assert.Equal(JsonSerializer.Serialize(receipt.Lines, TestSpa.Json), JsonSerializer.Serialize(stored.Lines, TestSpa.Json));
        Assert.Equal((receipt.Number, receipt.Total), (stored.Number, stored.Total));
        // Gleicher Preis, aber anderer Name und Steuersatz: eine neue Zeile, die alte bleibt, wie sie war.
        Assert.Equal([("Öl", 1, 10m, TaxCategory.Normal), ("Öl neu", 1, 10m, TaxCategory.Reduced1)],
            mixed.Lines.Select(l => (l.Description, l.Quantity, l.UnitPrice, l.TaxCategory)));
        Assert.Equal(JsonSerializer.Serialize(mixed.Lines, TestSpa.Json), JsonSerializer.Serialize(parked.Lines, TestSpa.Json));
    }

    [Fact]
    public async Task Nicht_mehr_verkaufen_nimmt_den_Artikel_aus_dem_Verkauf_und_der_Weg_zurueck_bringt_ihn_wieder()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, accountId) = await RegisterAsync(spa);
        var oil = await ArticleAsync(spa, accountId, "Öl");
        var url = $"/api/pos/articles/{oil.Id}";

        await spa.PutAsync<ArticleDto>(url, new ArticleUpdateInput("Öl", 10m, TaxCategory.Normal, false), Ct);
        var active = await spa.GetAsync<List<ArticleDto>>("/api/pos/articles", Ct);
        var all = await spa.GetAsync<List<ArticleDto>>("/api/pos/articles?includeInactive=true", Ct);
        var catalog = await spa.GetAsync<PosCatalogDto>(CatalogUrl(spa), Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        var add = await spa.Client.PostAsJsonAsync($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Article, null, oil.Id, 1, null, 0, null, null, null, null, null), TestSpa.Json, Ct);
        var back = await spa.PutAsync<ArticleDto>(url, new ArticleUpdateInput("Öl", 10m, TaxCategory.Normal, true), Ct);
        var invalid = await spa.Client.PutAsJsonAsync(url, new ArticleUpdateInput(" ", 0m, TaxCategory.Normal, true), TestSpa.Json, Ct);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        var forbidden = await reception.PutAsJsonAsync(url, new ArticleUpdateInput("Öl", 1m, TaxCategory.Normal, true), TestSpa.Json, Ct);

        Assert.DoesNotContain(active, a => a.Id == oil.Id);
        Assert.False(Assert.Single(all, a => a.Id == oil.Id).IsActive);
        Assert.DoesNotContain(catalog.Articles, a => a.Id == oil.Id);
        Assert.Equal(HttpStatusCode.NotFound, add.StatusCode);
        Assert.True(back.IsActive);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task Katalog_nennt_Bestand_am_Verkaufsregal_Barcode_und_Mindestbestand_und_laesst_sie_ohne_Material_leer()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (_, accountId) = await RegisterAsync(spa);
        var main = (await spa.GetAsync<List<StoragePlaceDto>>($"{StockUrl(spa)}/storage-places", Ct)).Single(p => p.Kind == StoragePlaceKind.Main);
        var shelf = await spa.PostAsync<StoragePlaceDto>($"{StockUrl(spa)}/storage-places",
            new StoragePlaceInput("Verkaufsregal Rezeption", null, StoragePlaceKind.Sales, null, true, null), Ct);
        var oil = await ArticleAsync(spa, accountId, "Öl", "Pflege");
        var item = await spa.PostAsync<StockItemDto>("/api/stock/items",
            new StockItemInput("Öl", "Stück", 4m, 2m, oil.Id, Barcode: $"90{Random.Shared.NextInt64(10_000_000_000, 99_999_999_999)}"), Ct);
        await spa.PostAsync<List<StockMovementDto>>($"{StockUrl(spa)}/movements", new StockMovementInput(item.Id, StockMovementKind.GoodsReceipt, 10m), Ct);
        await spa.PostAsync<List<StockMovementDto>>($"{StockUrl(spa)}/movements",
            new StockMovementInput(item.Id, StockMovementKind.Refill, 3m, StoragePlaceId: main.Id, TargetStoragePlaceId: shelf.Id), Ct);
        await ArticleAsync(spa, accountId, "Bademantel");

        var catalog = await spa.GetAsync<PosCatalogDto>(CatalogUrl(spa), Ct);

        Assert.Equal(["Bademantel", "Öl"], catalog.Articles.Select(a => a.Name));
        Assert.Equal((null, null, null), (catalog.Articles[0].Barcode, catalog.Articles[0].Stock, catalog.Articles[0].MinimumStock));
        Assert.Equal(("Pflege", item.Barcode, 3m, 2m), (catalog.Articles[1].Category, catalog.Articles[1].Barcode, catalog.Articles[1].Stock, catalog.Articles[1].MinimumStock));
        Assert.Empty(catalog.Frequent);
    }

    [Fact]
    public async Task Haeufig_verkauft_zaehlt_je_Artikel_zieht_Storno_ab_und_beachtet_Standort_90_Tage_und_Obergrenze_8()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, accountId) = await RegisterAsync(spa);
        var articles = new List<ArticleDto>();
        for (var i = 1; i <= 10; i++)
        {
            articles.Add(await ArticleAsync(spa, accountId, $"Artikel {i:00}"));
        }

        // Artikel 02 bis 10 mit 2 bis 10 Stück, Artikel 01 nur 1 Stück; ein Verkauf von 7 Stück Artikel 02 wird storniert.
        await SellAsync(spa, register, [.. articles.Skip(1).Select((a, i) => (a.Id, i + 2))]);
        var soldAgain = await SellAsync(spa, register, (articles[1].Id, 7));
        await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{soldAgain.Id}/void", new VoidRequest("Falsch kassiert"), Ct);
        await SellAsync(spa, register, (articles[0].Id, 1));
        var other = await spa.CreateLocationAsync("Zweiter Standort", [DayOfWeek.Monday], Ct);
        var (otherRegister, _) = await RegisterAsync(spa, other.Id);
        await SellAsync(spa, otherRegister, (articles[0].Id, 100));

        var now = await spa.GetAsync<PosCatalogDto>(CatalogUrl(spa), Ct);
        var soon = await CatalogAtAsync(spa, 89);
        var late = await CatalogAtAsync(spa, 91);

        // Artikel 10 bis 03 mit 10 bis 3 Stück; Artikel 02 (2 Stück nach Storno) und 01 (1 Stück, der Verkauf am anderen Standort zählt nicht) bleiben außen vor.
        Guid[] expected = [.. articles.Skip(2).Reverse().Select(a => a.Id)];
        Assert.Equal(expected, now.Frequent);
        Assert.Equal(expected, soon.Frequent);
        Assert.Empty(late.Frequent);
    }
}
