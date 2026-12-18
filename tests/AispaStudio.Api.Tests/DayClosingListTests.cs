using System.Text.Json;
using AispaStudio.Api.Data;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Frühere Tagesabschlüsse einer Kassa (T-351): seitenweise, neueste zuerst; <c>NextBefore</c> führt bis zum ersten Abschluss zurück.</summary>
public sealed class DayClosingListTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(IDayClosingQuery.PageSize, 1)]
    [InlineData(IDayClosingQuery.PageSize + 2, 2)]
    public async Task Blaettern_liefert_jeden_Abschluss_der_Kassa_genau_einmal_und_endet_ohne_leere_Seite(int count, int pages)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        var expected = await AddClosingsAsync(spa, register.Id, count);
        await AddClosingsAsync(spa, (await RegisterAsync(spa)).Id, 1);

        var read = new List<Guid>();
        var requests = 0;
        Guid? before = null;
        do
        {
            var page = await spa.GetAsync<DayClosingPage>($"/api/pos/registers/{register.Id}/day-closings" + (before is { } id ? $"?before={id}" : ""), Ct);
            read.AddRange(page.Items.Select(c => c.Id));
            before = page.NextBefore;
            requests++;
        }
        while (before is not null && requests <= pages);

        Assert.Equal(expected, read);
        Assert.Equal(pages, requests);
    }

    private static Task<CashRegisterDto> RegisterAsync(TestSpa spa) =>
        spa.PostAsync<CashRegisterDto>("/api/pos/registers",
            new CashRegisterInput(spa.Location.Id, $"A-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien\nATU12345678",
                "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);

    /// <summary>Ein Abschluss je Tag, zurückgegeben neueste zuerst. Der Zeitpunkt im Bericht ist feiner als in der Datenbank, wie im Betrieb.</summary>
    private static async Task<List<Guid>> AddClosingsAsync(TestSpa spa, Guid registerId, int count)
    {
        await using var scope = spa.Fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var ids = new List<Guid>();
        for (var day = 0; day < count; day++)
        {
            var until = new DateTimeOffset(2026, 1, 1, 18, 0, 0, TimeSpan.Zero).AddDays(day).AddTicks(7);
            var report = new DayClosingDto(Guid.NewGuid(), registerId, until.AddDays(-1), until, 1, 0, 10m, [], [], [], 0, 0, 0, 10m, 10m, 0, null);
            db.DayClosings.Add(new DayClosing
            {
                Id = report.Id,
                RegisterId = registerId,
                From = report.From,
                Until = until,
                CountedCash = 10m,
                Report = JsonSerializer.Serialize(report, PosJson.Options),
            });
            ids.Insert(0, report.Id);
        }

        await db.SaveChangesAsync(Ct);
        return ids;
    }
}
