using AispaStudio.Api.Stock;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Vergabe hauseigener Lagercodes je Spa (T-307).</summary>
public sealed class StockCodeAllocatorTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Given_zwei_Spas_und_ein_belegter_Code_When_Codes_vergeben_werden_Then_zählt_jedes_Spa_für_sich_ohne_Doppelte_und_überspringt_Belegtes()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var other = await TestSpa.CreateAsync(fixture, Ct);
        await spa.PostAsync<StockItemDto>("/api/stock/items", new StockItemInput("Importiert", "Stück", 2m, 0m, null, Barcode: StockCodes.Format(StockCodeKind.Sale, 2)), Ct);

        var first = await NextAsync(spa.TenantId, StockCodeKind.Sale);
        var skipped = await NextAsync(spa.TenantId, StockCodeKind.Sale);
        var material = await NextAsync(spa.TenantId, StockCodeKind.Material);
        var otherFirst = await NextAsync(other.TenantId, StockCodeKind.Sale);
        var otherSecond = await NextAsync(other.TenantId, StockCodeKind.Sale);
        var parallel = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => NextAsync(spa.TenantId, StockCodeKind.Sale)));

        Assert.Equal(StockCodes.Format(StockCodeKind.Sale, 1), first);
        Assert.Equal(StockCodes.Format(StockCodeKind.Sale, 3), skipped);
        Assert.Equal(StockCodes.Format(StockCodeKind.Material, 1), material);
        Assert.Equal(StockCodes.Format(StockCodeKind.Sale, 1), otherFirst);
        Assert.Equal(StockCodes.Format(StockCodeKind.Sale, 2), otherSecond);
        Assert.Equal(20, parallel.Distinct().Count());
        Assert.All(parallel, code => Assert.True(StockCodes.IsInternal(code)));
    }

    private async Task<string> NextAsync(Guid tenantId, StockCodeKind kind)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(tenantId);
        return await scope.ServiceProvider.GetRequiredService<IStockCodeAllocator>().NextAsync(kind, Ct);
    }
}
