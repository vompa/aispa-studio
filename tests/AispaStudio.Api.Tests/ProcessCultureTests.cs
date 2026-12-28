using System.Globalization;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Im Einzelplatz läuft die API als eigener Prozess auf dem Rechner des Spas und erbt dessen Region (T-504). Daten in Exporten, Belegnummern, Dateinamen und Links
/// bleiben trotzdem gregorianisch.
/// Die Klasse ändert die Kultur des ganzen Prozesses und läuft deshalb allein.
/// </summary>
[CollectionDefinition(DisableParallelization = true)]
[Collection(typeof(ProcessCultureTests))]
public sealed class ProcessCultureTests
{
    [Fact]
    public async Task Given_Region_mit_eigenem_Kalender_When_die_API_startet_Then_traegt_der_Exportname_das_gregorianische_Jahr()
    {
        var ct = TestContext.Current.CancellationToken;
        var before = CultureInfo.DefaultThreadCurrentCulture;
        try
        {
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("th-TH");
            await using var api = new ApiFixture();
            await api.InitializeAsync();
            var spa = await TestSpa.CreateAsync(api, ct);

            var response = await spa.Client.GetAsync("/api/accounting/export?format=Datev&from=2026-01-01&until=2026-01-31", ct);

            Assert.Equal("EXTF_Buchungsstapel_20260101_20260131.csv", response.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        }
        finally
        {
            CultureInfo.DefaultThreadCurrentCulture = before;
        }
    }
}
