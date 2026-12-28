using System.Net;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>Lager: Prüfungen beim Anlegen und Ändern von Material (Lieferant, Kassa-Artikel, Packung).</summary>
public sealed class StockItemValidationTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Given_ein_unbekannter_Lieferant_When_das_Material_gespeichert_wird_Then_lehnt_die_API_am_Feld_supplierId_ab()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        await AssertRejectedAsync(spa, Input("Massageöl") with { SupplierId = Guid.NewGuid() }, "supplierId");
    }

    [Fact]
    public async Task Given_ein_unbekannter_Kassa_Artikel_When_das_Material_gespeichert_wird_Then_lehnt_die_API_am_Feld_articleId_ab()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        await AssertRejectedAsync(spa, Input("Massageöl") with { ArticleId = Guid.NewGuid() }, "articleId");
    }

    [Fact]
    public async Task Given_ein_Kassa_Artikel_ist_schon_verknuepft_When_ein_anderes_Material_ihn_nimmt_Then_lehnt_die_API_ab_und_das_erste_darf_ihn_behalten()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var accounts = await spa.GetAsync<List<RevenueAccountDto>>("/api/pos/revenue-accounts", Ct);
        var article = await spa.PostAsync<ArticleDto>("/api/pos/articles", new ArticleInput("Körperlotion", 29m, TaxCategory.Normal, accounts[0].Id), Ct);
        var first = await spa.PostAsync<StockItemDto>("/api/stock/items", Input("Körperlotion") with { ArticleId = article.Id }, Ct);

        await AssertRejectedAsync(spa, Input("Handcreme") with { ArticleId = article.Id }, "articleId");
        var kept = await spa.PutAsync<StockItemDto>($"/api/stock/items/{first.Id}", Input("Körperlotion neu") with { ArticleId = article.Id }, Ct);

        Assert.Equal(article.Id, kept.ArticleId);
    }

    [Fact]
    public async Task Given_eine_Packung_ohne_Menge_je_Packung_When_das_Material_gespeichert_wird_Then_lehnt_die_API_am_Feld_packSize_ab()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        await AssertRejectedAsync(spa, Input("Massageöl") with { PackUnit = "Flasche" }, "packSize");
    }

    private static async Task AssertRejectedAsync(TestSpa spa, StockItemInput input, string field)
    {
        var response = await spa.Client.PostAsJsonAsync("/api/stock/items", input, TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains($"\"{field}\"", await response.Content.ReadAsStringAsync(Ct));
    }

    private static StockItemInput Input(string name) => new(name, "Stück", 2m, 0m, null);
}
