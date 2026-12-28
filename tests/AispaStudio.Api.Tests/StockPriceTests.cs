using AispaStudio.Api.Data;
using AispaStudio.Api.Sync;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Einkaufspreise je Währung (T-510): keine Zeile heißt unbekannt, 0 heißt kostenlos.</summary>
[Collection(typeof(SyncAlone))]
public sealed class StockPriceTests(ApiFixture fixture)
{
    private const string Password = "seeblick-2026";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Gleichzeitige_Zugänge_gehen_alle_durch_und_mitteln_richtig()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var oil = await ItemAsync(spa, 10m);
        var zurich = await ZurichAsync(spa);
        Task<HttpResponseMessage[]> EightAsync(Guid location) => Task.WhenAll(Enumerable.Range(0, 8).Select(_ => spa.Client.PostAsJsonAsync(
            $"/api/stock/locations/{location}/movements", new StockMovementInput(oil.Id, StockMovementKind.GoodsReceipt, 10m, 20m), TestSpa.Json, Ct)));

        // Given noch kein Frankenpreis; When acht erste Zugänge zugleich; Then gehen alle durch
        Assert.All(await EightAsync(zurich.Id), r => Assert.Equal(global::System.Net.HttpStatusCode.OK, r.StatusCode));
        // Given 10 Stück zu 10 EUR; When acht Zugänge zu 20 zugleich; Then steht der Durchschnitt über alle 90 Stück
        await ReceiveAsync(spa, spa.Location.Id, oil.Id, 10m, 10m);
        Assert.All(await EightAsync(spa.Location.Id), r => Assert.Equal(global::System.Net.HttpStatusCode.OK, r.StatusCode));
        var item = await OnlyItemAsync(spa);
        Assert.Equal(18.89m, decimal.Round(item.PriceIn("EUR")!.Value, 2));
        Assert.Equal(20m, item.PriceIn("CHF"));

        // Given Material ohne Frankenpreis; When das Formular ihn zugleich mit ersten Zugängen anlegt; Then geht beides durch
        for (var round = 0; round < 5; round++)
        {
            var next = await spa.PostAsync<StockItemDto>("/api/stock/items", new StockItemInput($"Öl {round}", "Stück", null, 0m, null, Prices: [new StockPriceDto("EUR", 1m)]), Ct);
            var form = Enumerable.Range(0, 4).Select(_ => spa.Client.PutAsJsonAsync($"/api/stock/items/{next.Id}",
                new StockItemInput(next.Name, "Stück", null, 0m, null, Prices: [new StockPriceDto("CHF", 3m)]), TestSpa.Json, Ct));
            var receipts = Enumerable.Range(0, 4).Select(_ => spa.Client.PostAsJsonAsync($"/api/stock/locations/{zurich.Id}/movements",
                new StockMovementInput(next.Id, StockMovementKind.GoodsReceipt, 10m, 20m), TestSpa.Json, Ct));
            Assert.All(await Task.WhenAll([.. form, .. receipts]), r => Assert.Equal(global::System.Net.HttpStatusCode.OK, r.StatusCode));
        }
    }

    [Fact]
    public async Task Abgleich_führt_den_ersten_Preis_zweier_Stellen_ohne_Konflikt_zusammen()
    {
        var localDb = await fixture.CreateDatabaseAsync(Ct);
        var centralDb = await fixture.CreateDatabaseAsync(Ct);
        await using var local = Host(localDb);
        await using var central = Host(centralDb);
        _ = central.Server;
        using var here = await SetupAsync(local);
        var item = await TestSpa.ReadAsync<StockItemDto>(await here.PostAsJsonAsync("/api/stock/items", new StockItemInput("Massageöl", "Stück", 10m, 0m, null), TestSpa.Json, Ct), Ct);
        _ = await TestSpa.ReadAsync<LocationDto>(await here.PostAsJsonAsync("/api/locations", new LocationInput("Zürich", "Europe/Zurich", "CHF", []), TestSpa.Json, Ct), Ct);
        var runner = new SyncRunner(localDb, centralDb, "preise");
        var conflicts = new List<int> { (await runner.RunOnceAsync(Ct)).Conflicts };
        using var centralAnonymous = central.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var there = Team(central, await centralAnonymous.PostAsJsonAsync("/api/auth/standalone/login", new PasswordLogin("preis-owner", Password), TestSpa.Json, Ct));
        async Task PriceAsync(HttpClient client, decimal eur, decimal chf) => _ = await TestSpa.ReadAsync<StockItemDto>(await client.PutAsJsonAsync($"/api/stock/items/{item.Id}",
            new StockItemInput("Massageöl", "Stück", eur, 0m, null, Prices: [new StockPriceDto("EUR", eur), new StockPriceDto("CHF", chf)]), TestSpa.Json, Ct), Ct);
        async Task<(decimal?, decimal?)> ReadAsync(HttpClient client)
        {
            var dto = Assert.Single((await client.GetFromJsonAsync<List<StockItemDto>>("/api/stock/items", TestSpa.Json, Ct))!);
            return (dto.PriceIn("EUR"), dto.PriceIn("CHF"));
        }

        // Given beide Stellen legen den ersten Frankenpreis an; When abgeglichen wird; Then ohne Konflikt und auf beiden Seiten derselbe Preis
        await PriceAsync(here, 11m, 20m);
        await PriceAsync(there, 12m, 30m);
        conflicts.Add((await runner.RunOnceAsync(Ct)).Conflicts);
        conflicts.Add((await runner.RunOnceAsync(Ct)).Conflicts);
        await PriceAsync(here, 13m, 25m);
        conflicts.Add((await runner.RunOnceAsync(Ct)).Conflicts);
        conflicts.Add((await runner.RunOnceAsync(Ct)).Conflicts);

        Assert.Equal([0, 0, 0, 0, 0], conflicts);
        Assert.Equal((13m, 25m), await ReadAsync(here));
        Assert.Equal((13m, 25m), await ReadAsync(there));
    }

    [Fact]
    public async Task Null_heißt_kostenlos_und_leer_heißt_unbekannt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        _ = await spa.PostAsync<StockSupplierDto>("/api/stock/suppliers", new StockSupplierInput("Aroma GmbH", MinimumOrderValue: 100m), Ct);
        var oil = await ItemAsync(spa, 10m);
        var zurich = await ZurichAsync(spa);
        Task<PurchaseOrderDto> OrderAsync(Guid location, Guid item) => spa.PostAsync<PurchaseOrderDto>($"/api/stock/locations/{location}/orders",
            new PurchaseOrderInput("Aroma GmbH", [new PurchaseOrderLineInput(item, 5m)]), Ct);

        // Given eine Gratislieferung in Franken; Then steht überall 0, nicht „unbekannt“
        var free = await ReceiveAsync(spa, zurich.Id, oil.Id, 10m, 0m);
        var swiss = await spa.GetAsync<StockOverviewDto>($"/api/stock/locations/{zurich.Id}", Ct);
        Assert.Equal(0m, free[0].UnitCost);
        Assert.Equal((0m, false), (swiss.TotalValue, swiss.MixedCurrencies));
        Assert.Equal(0m, (await OrderAsync(zurich.Id, oil.Id)).Total);

        // Given ein Material ohne Preis mit Bestand; Then sind Lagerwert, Bestellsumme und Mindestbestellwert nicht bekannt
        var towel = await TestSpa.ReadAsync<StockItemDto>(await spa.Client.PostAsJsonAsync("/api/stock/items",
            new { name = "Handtuch", unit = "Stück", unitCost = (decimal?)null, minimumQuantity = 0m, articleId = (Guid?)null }, TestSpa.Json, Ct), Ct);
        await ReceiveAsync(spa, spa.Location.Id, towel.Id, 10m, null);
        var vienna = await spa.GetAsync<StockOverviewDto>($"/api/stock/locations/{spa.Location.Id}", Ct);
        var order = await spa.Client.PostAsJsonAsync($"/api/stock/locations/{spa.Location.Id}/orders",
            new PurchaseOrderInput("Aroma GmbH", [new PurchaseOrderLineInput(towel.Id, 5m)]), TestSpa.Json, Ct);
        using var json = global::System.Text.Json.JsonDocument.Parse(await order.Content.ReadAsStringAsync(Ct));
        Assert.Null(vienna.TotalValue);
        Assert.Equal(global::System.Text.Json.JsonValueKind.Null, json.RootElement.GetProperty("total").ValueKind);
        Assert.Equal(global::System.Text.Json.JsonValueKind.Null, json.RootElement.GetProperty("missingToMinimum").ValueKind);

        // Then gilt der erste echte Preis allein, er wird nicht mit dem unbekannten Bestand gemittelt
        await ReceiveAsync(spa, spa.Location.Id, towel.Id, 10m, 5m);
        Assert.Equal(5m, (await spa.GetAsync<List<StockItemDto>>("/api/stock/items", Ct)).Single(i => i.Id == towel.Id).PriceIn("EUR"));
    }

    [Fact]
    public async Task Dieselbe_Währung_zweimal_wird_abgewiesen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var oil = await ItemAsync(spa, 10m);

        var response = await spa.Client.PutAsJsonAsync($"/api/stock/items/{oil.Id}",
            new StockItemInput("Massageöl", "Stück", null, 0m, null, Prices: [new StockPriceDto("EUR", null), new StockPriceDto("EUR", 5m)]), TestSpa.Json, Ct);

        Assert.Equal(global::System.Net.HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Jede Währung nur einmal angeben.", await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal(10m, (await OnlyItemAsync(spa)).PriceIn("EUR"));
    }

    [Fact]
    public async Task Offene_Bestellung_nimmt_ihren_Preis_nicht_in_eine_andere_Währung_mit()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var oil = await ItemAsync(spa, 10m);
        Task<PurchaseOrderDto> OrderAsync() => spa.PostAsync<PurchaseOrderDto>($"/api/stock/locations/{spa.Location.Id}/orders",
            new PurchaseOrderInput("Aroma GmbH", [new PurchaseOrderLineInput(oil.Id, 5m)]), Ct);
        var sent = await OrderAsync();
        var draft = await OrderAsync();
        _ = await spa.PostAsync<PurchaseOrderDto>($"/api/stock/orders/{sent.Id}/ordered", new { }, Ct);
        _ = await spa.PutAsync<LocationDto>($"/api/locations/{spa.Location.Id}", new LocationInput(spa.Location.Name, spa.Location.TimeZone, "CHF", []), Ct);

        // Given eine Bestellung in Euro; When nach dem Wechsel ohne Preis geliefert wird; Then ist der Frankenpreis unbekannt
        var delivered = await spa.PostAsync<PurchaseOrderDto>($"/api/stock/orders/{sent.Id}/deliveries", new PurchaseOrderDeliveryInput([new(sent.Lines[0].Id, 5m)]), Ct);
        Assert.Null((await OnlyItemAsync(spa)).PriceIn("CHF"));
        Assert.Equal("EUR", delivered.Currency);

        // Given ein Entwurf in Euro; When nur die Menge geändert wird und die App den alten Preis mitschickt; Then steht er nicht als Franken da
        var changed = await spa.PutAsync<PurchaseOrderDto>($"/api/stock/orders/{draft.Id}",
            new PurchaseOrderInput("Aroma GmbH", [new PurchaseOrderLineInput(oil.Id, 6m, draft.Lines[0].UnitCost)]), Ct);
        Assert.Equal(("CHF", (decimal?)null), (changed.Currency, changed.Lines[0].UnitCost));
    }

    [Fact]
    public async Task Migration_übernimmt_Preise_nur_bei_einer_Währung()
    {
        var database = await fixture.CreateDatabaseAsync(Ct);
        await using var host = Host(database);
        using var client = await SetupAsync(host);
        async Task<StockItemDto> NewAsync(string name, decimal price) => await TestSpa.ReadAsync<StockItemDto>(
            await client.PostAsJsonAsync("/api/stock/items", new StockItemInput(name, "Stück", price, 0m, null), TestSpa.Json, Ct), Ct);
        var oil = await NewAsync("Massageöl", 10m);
        var sample = await NewAsync("Probe", 0m);
        var location = Assert.Single((await client.GetFromJsonAsync<List<LocationDto>>("/api/locations", TestSpa.Json, Ct))!);
        _ = await TestSpa.ReadAsync<PurchaseOrderDto>(await client.PostAsJsonAsync($"/api/stock/locations/{location.Id}/orders",
            new PurchaseOrderInput("Aroma GmbH", [new PurchaseOrderLineInput(sample.Id, 5m)]), TestSpa.Json, Ct), Ct);
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var migrator = db.GetService<IMigrator>();
        async Task UpgradeAsync(decimal downPrice, decimal oldOilPrice)
        {
            // Down schreibt den Preis eines Betriebs mit einer Währung in die alte Spalte zurück, sonst 0
            await migrator.MigrateAsync("20261228004141_InitialCreate", Ct);
            Assert.Equal(downPrice, await db.Database.SqlQuery<decimal>($"""SELECT "UnitCost" AS "Value" FROM aispa."StockItems" WHERE "Id" = {oil.Id}""").SingleAsync(Ct));
            await db.Database.ExecuteSqlAsync($"""UPDATE aispa."StockItems" SET "UnitCost" = {oldOilPrice} WHERE "Id" = {oil.Id}""", Ct);
            await migrator.MigrateAsync(null, Ct);
        }

        async Task<decimal?> PriceAsync(Guid item, string currency) =>
            (await client.GetFromJsonAsync<List<StockItemDto>>("/api/stock/items", TestSpa.Json, Ct))!.Single(i => i.Id == item).PriceIn(currency);

        // Given ein Bestand vor T-510 mit einer Währung; Then wandert der Preis über 0 in die Tabelle, eine 0 bleibt unbekannt
        await UpgradeAsync(10m, 12m);
        Assert.Equal(12m, await PriceAsync(oil.Id, "EUR"));
        Assert.Null(await PriceAsync(sample.Id, "EUR"));
        var order = Assert.Single((await client.GetFromJsonAsync<List<PurchaseOrderDto>>($"/api/stock/locations/{location.Id}/orders", TestSpa.Json, Ct))!);
        Assert.Null(order.Total);

        // Given zwei Währungen; Then ist der alte Mischpreis in keiner Währung ein Preis
        _ = await TestSpa.ReadAsync<List<StockMovementDto>>(await client.PostAsJsonAsync($"/api/stock/locations/{location.Id}/movements",
            new StockMovementInput(sample.Id, StockMovementKind.GoodsReceipt, 5m), TestSpa.Json, Ct), Ct);
        _ = await TestSpa.ReadAsync<LocationDto>(await client.PostAsJsonAsync("/api/locations", new LocationInput("Zürich", "Europe/Zurich", "CHF", []), TestSpa.Json, Ct), Ct);
        await UpgradeAsync(0m, 15m);
        Assert.Null(await PriceAsync(oil.Id, "EUR"));
        Assert.Null(await PriceAsync(oil.Id, "CHF"));

        // Given eine offene Position mit Preis bei zwei Währungen; Then steht nach der Umstellung keiner mehr da
        var zurich = (await client.GetFromJsonAsync<List<LocationDto>>("/api/locations", TestSpa.Json, Ct))!.Single(l => l.Currency == "CHF");
        _ = await TestSpa.ReadAsync<PurchaseOrderDto>(await client.PostAsJsonAsync($"/api/stock/locations/{zurich.Id}/orders",
            new PurchaseOrderInput("Aroma GmbH", [new PurchaseOrderLineInput(oil.Id, 10m, 15m)]), TestSpa.Json, Ct), Ct);
        await UpgradeAsync(0m, 15m);
        var open = Assert.Single((await client.GetFromJsonAsync<List<PurchaseOrderDto>>($"/api/stock/locations/{zurich.Id}/orders", TestSpa.Json, Ct))!);
        Assert.Equal(("CHF", (decimal?)null), (open.Currency, open.Lines[0].UnitCost));
    }

    private WebApplicationFactory<Program> Host(string database) => fixture.Factory.WithWebHostBuilder(b =>
    {
        b.UseSetting("ConnectionStrings:aispadb", database);
        b.UseSetting("Hosting:Standalone", "true");
    });

    private static async Task<HttpClient> SetupAsync(WebApplicationFactory<Program> host)
    {
        using var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        return Team(host, await anonymous.PostAsJsonAsync("/api/auth/standalone/setup",
            new StandaloneSetup("Preis-Spa", "AT", "Wien", "Prüfkonto", "preis-owner", Password), TestSpa.Json, Ct));
    }

    private static HttpClient Team(WebApplicationFactory<Program> host, HttpResponseMessage signedIn)
    {
        signedIn.EnsureSuccessStatusCode();
        var client = host.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add("Cookie", string.Join("; ", signedIn.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0])));
        return client;
    }

    private static Task<StockItemDto> ItemAsync(TestSpa spa, decimal unitCost) =>
        spa.PostAsync<StockItemDto>("/api/stock/items", new StockItemInput("Massageöl", "Stück", unitCost, 0m, null), Ct);

    private static async Task<StockItemDto> OnlyItemAsync(TestSpa spa) => Assert.Single(await spa.GetAsync<List<StockItemDto>>("/api/stock/items", Ct));

    private static Task<LocationDto> ZurichAsync(TestSpa spa) =>
        spa.PostAsync<LocationDto>("/api/locations", new LocationInput("Zürich", "Europe/Zurich", "CHF", []), Ct);

    private static Task<List<StockMovementDto>> ReceiveAsync(TestSpa spa, Guid locationId, Guid itemId, decimal quantity, decimal? unitCost) =>
        spa.PostAsync<List<StockMovementDto>>($"/api/stock/locations/{locationId}/movements",
            new StockMovementInput(itemId, StockMovementKind.GoodsReceipt, quantity, unitCost), Ct);
}
