using AispaStudio.Api.Data;
using AispaStudio.Api.Reporting;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>KI-Kommentar zum Managementbericht: über die Queue, nur Zahlen aus dem Bericht, erst ab sieben Tagen.</summary>
public sealed class ManagementSummaryTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Path(TestSpa spa, DateOnly from, DateOnly until) =>
        $"/api/reports/locations/{spa.Location.Id}/management?from={from:yyyy-MM-dd}&until={until:yyyy-MM-dd}";

    private static async Task<ManagementReportDto> WaitAsync(HttpClient client, string path, Func<ManagementReportDto, bool> done)
    {
        for (var i = 0; ; i++)
        {
            var report = (await client.GetFromJsonAsync<ManagementReportDto>(path, TestSpa.Json, Ct))!;
            if (done(report) || i == 100)
            {
                return report;
            }

            await Task.Delay(100, Ct);
        }
    }

    [Fact]
    public async Task KI_Kommentar_kommt_ueber_die_Queue_aus_den_Zahlen_des_Berichts()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        var (from, until) = (TestSpa.Monday, TestSpa.Monday.AddDays(6));
        var period = $"Zeitraum: {from:dd.MM.yyyy} bis {until:dd.MM.yyyy}, verglichen mit dem gleich langen Zeitraum davor.";

        var report = await WaitAsync(spa.Client, Path(spa, from, until), r => r.AiSummary is not null);

        Assert.Equal($"Kommentar zu: {period}", report.AiSummary);
        Assert.Equal(ManagementSummaries.Notice, report.AiNotice);
        Assert.False(report.AiSummaryPending);
        var facts = FakeManagementSummarizer.Requests.First(f => f.StartsWith(period, StringComparison.Ordinal));
        Assert.Contains("Kennzahlen:", facts, StringComparison.Ordinal);
        Assert.Contains("- Behandlungen: ", facts, StringComparison.Ordinal);
        Assert.Contains("(davor ", facts, StringComparison.Ordinal);
        Assert.Contains("Nicht erschienen: 0; storniert: 0", facts, StringComparison.Ordinal);
        // Keine Gästenamen an die KI.
        Assert.DoesNotContain(spa.Customer.LastName, facts, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Wer_die_Marge_nicht_sieht_bekommt_eine_eigene_Fassung_ohne_sie_und_laesst_die_der_Inhaberin_stehen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        // Neun Tage: diesen Zeitraum fragt kein anderer Test ab, die Attrappe merkt sich die Anfragen aller Tests.
        var (from, until) = (TestSpa.Monday, TestSpa.Monday.AddDays(8));
        var path = Path(spa, from, until);
        using var backoffice = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Backoffice, [spa.Location.Id]);

        var written = await WaitAsync(spa.Client, path, r => r.AiSummary is not null);
        var reduced = await WaitAsync(backoffice, path, r => r.AiSummary is not null);
        var again = await spa.GetAsync<ManagementReportDto>(path, Ct);

        // Then bekommt das Backoffice einen Kommentar, und sein Aufruf wirft den der Inhaberin nicht weg
        Assert.NotNull(written.AiSummary);
        Assert.NotNull(reduced.AiSummary);
        Assert.Equal((written.AiSummary, false), (again.AiSummary, again.AiSummaryPending));
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var rows = await scope.ServiceProvider.GetRequiredService<AispaDbContext>().ManagementSummaries.AsNoTracking()
            .Where(s => s.LocationId == spa.Location.Id).OrderBy(s => s.FullCosts).Select(s => new { s.Amounts, s.FullCosts }).ToListAsync(Ct);
        Assert.Equal([new { Amounts = true, FullCosts = false }, new { Amounts = true, FullCosts = true }], rows);
        // And die KI hat zweimal geschrieben: einmal mit Deckungsbeitrag, einmal mit Beträgen, aber ohne ihn
        var facts = FakeManagementSummarizer.Requests.Where(f => f.StartsWith($"Zeitraum: {from:dd.MM.yyyy} bis {until:dd.MM.yyyy},", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, facts.Count);
        Assert.Contains("€", Assert.Single(facts, f => !f.Contains("Deckungsbeitrag", StringComparison.Ordinal)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Kommentar_mit_erfundener_Zahl_wird_verworfen_und_ein_einzelner_Tag_bekommt_keinen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        var (from, until) = (TestSpa.Monday.AddDays(7), TestSpa.Monday.AddDays(20));
        FakeManagementSummarizer.Answers[$"Zeitraum: {from:dd.MM.yyyy} bis {until:dd.MM.yyyy}, verglichen mit dem gleich langen Zeitraum davor."] =
            "Der Umsatz stieg um 12345 Euro.";

        var rejected = await WaitAsync(spa.Client, Path(spa, from, until), r => !r.AiSummaryPending);
        var day = await spa.GetAsync<ManagementReportDto>(Path(spa, TestSpa.Monday, TestSpa.Monday), Ct);

        Assert.Null(rejected.AiSummary);
        Assert.False(rejected.AiSummaryPending);
        Assert.Null(day.AiSummary);
        Assert.False(day.AiSummaryPending);
    }

    [Fact]
    public async Task KI_Kommentar_gilt_auch_beim_Vergleich_mit_dem_Vormonat_und_nennt_den_Vergleichszeitraum()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        // Die Vorwoche hat einen Termin, der Vormonat nicht: die Zahlen weichen vom Vergleich „davor“ ab.
        await spa.BookOkAsync(TestSpa.At(10, date: TestSpa.Monday.AddDays(-7)), Ct, spa.Anna.Id);
        var (from, until) = (TestSpa.Monday, TestSpa.Monday.AddDays(6));

        var report = await WaitAsync(spa.Client, Path(spa, from, until) + "&compare=month", r => r.AiSummary is not null);

        var period = $"Zeitraum: {from:dd.MM.yyyy} bis {until:dd.MM.yyyy}, verglichen mit dem Zeitraum {report.CompareFrom:dd.MM.yyyy} bis {report.CompareUntil:dd.MM.yyyy}.";
        Assert.False(report.AiSummaryPending);
        Assert.Equal($"Kommentar zu: {period}", report.AiSummary);
    }
}
