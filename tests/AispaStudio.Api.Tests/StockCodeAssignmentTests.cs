using System.Net;
using AispaStudio.Api.Stock;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>Automatische Vergabe hauseigener Lagercodes über die API (T-308).</summary>
public sealed class StockCodeAssignmentTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Given_AssignCode_When_ein_Material_angelegt_wird_Then_bekommt_es_mit_Artikel_einen_Verkaufscode_und_ohne_einen_Materialcode()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var article = await CreateArticleAsync(spa);

        var sale = await spa.PostAsync<StockItemDto>("/api/stock/items", Input("Lotion", article.Id, null, assign: true), Ct);
        var material = await spa.PostAsync<StockItemDto>("/api/stock/items", Input("Öl", null, null, assign: true), Ct);

        Assert.Equal(StockCodes.Format(StockCodeKind.Sale, 1), sale.Barcode);
        Assert.Equal(StockCodes.Format(StockCodeKind.Material, 1), material.Barcode);
    }

    [Fact]
    public async Task Given_AssignCode_und_ein_Code_When_gespeichert_wird_Then_lehnt_die_API_am_Feld_assignCode_ab()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        var response = await spa.Client.PostAsJsonAsync("/api/stock/items", Input("Öl", null, "ABC-123", assign: true), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("assignCode", await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Given_ein_Material_ohne_Code_When_der_Code_zweimal_vergeben_wird_Then_klappt_nur_das_erste_Mal_und_Unbekanntes_ist_404()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var item = await spa.PostAsync<StockItemDto>("/api/stock/items", Input("Öl", null, null), Ct);

        var first = await spa.Client.PostAsync($"/api/stock/items/{item.Id}/code", null, Ct);
        var second = await spa.Client.PostAsync($"/api/stock/items/{item.Id}/code", null, Ct);
        var unknown = await spa.Client.PostAsync($"/api/stock/items/{Guid.NewGuid()}/code", null, Ct);

        Assert.Equal(StockCodes.Format(StockCodeKind.Material, 1), (await TestSpa.ReadAsync<StockItemDto>(first, Ct)).Barcode);
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        Assert.Contains("schon einen Code", await second.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task Given_aktive_und_inaktive_Materialien_ohne_Code_When_der_Altbestand_vergeben_wird_Then_zählt_der_Probelauf_nur_und_die_Vergabe_trifft_nur_aktive_und_Rezeption_darf_nicht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        await spa.PostAsync<StockItemDto>("/api/stock/items", Input("Zeder", null, null), Ct);
        await spa.PostAsync<StockItemDto>("/api/stock/items", Input("Arnika", null, null), Ct);
        await spa.PostAsync<StockItemDto>("/api/stock/items", Input("Alt", null, null) with { IsActive = false }, Ct);

        var denied = await reception.PostAsync("/api/stock/items/codes/assign-missing?dryRun=false", null, Ct);
        var dry = await TestSpa.ReadAsync<StockCodeAssignmentDto>(await spa.Client.PostAsync("/api/stock/items/codes/assign-missing", null, Ct), Ct);
        var real = await TestSpa.ReadAsync<StockCodeAssignmentDto>(await spa.Client.PostAsync("/api/stock/items/codes/assign-missing?dryRun=false", null, Ct), Ct);
        var again = await TestSpa.ReadAsync<StockCodeAssignmentDto>(await spa.Client.PostAsync("/api/stock/items/codes/assign-missing?dryRun=false", null, Ct), Ct);
        var items = await spa.GetAsync<List<StockItemDto>>("/api/stock/items", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(2, dry.Count);
        Assert.Equal(["Arnika", "Zeder"], dry.Examples);
        Assert.False(dry.Applied);
        Assert.Equal((2, true), (real.Count, real.Applied));
        Assert.Equal(0, again.Count);
        Assert.Equal(StockCodes.Format(StockCodeKind.Material, 1), items.Single(i => i.Name == "Arnika").Barcode);
        Assert.Null(items.Single(i => i.Name == "Alt").Barcode);
    }

    [Fact]
    public async Task Given_ein_Code_mit_falscher_Prüfziffer_When_gespeichert_wird_Then_speichert_die_API_und_warnt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        var wrong = await spa.PostAsync<StockItemDto>("/api/stock/items", Input("Öl", null, "4006381333932"), Ct);
        var right = await spa.PostAsync<StockItemDto>("/api/stock/items", Input("Salz", null, "4006381333931"), Ct);

        Assert.Equal("4006381333932", wrong.Barcode);
        Assert.Contains("Prüfziffer", Assert.Single(wrong.Warnings!), StringComparison.Ordinal);
        Assert.Null(right.Warnings);
    }

    private static StockItemInput Input(string name, Guid? articleId, string? barcode, bool assign = false) =>
        new(name, "Stück", 1m, 0m, articleId, Barcode: barcode, AssignCode: assign);

    private static async Task<ArticleDto> CreateArticleAsync(TestSpa spa)
    {
        var accounts = await spa.GetAsync<List<RevenueAccountDto>>("/api/pos/revenue-accounts", Ct);
        return await spa.PostAsync<ArticleDto>("/api/pos/articles", new ArticleInput("Lotion", 29m, TaxCategory.Normal, accounts[0].Id), Ct);
    }
}
