using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using AispaStudio.Api.Data;
using AispaStudio.Api.Importing;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Import der Lagerartikel (T-312 Teil B): Anfangsbestand als Wareneingang nur für neue Zeilen, Import-Protokoll mit Wiederholungsschutz, Ergebnisdatei und echte Excel-Zellen.</summary>
public sealed class StockItemImportOpeningTests(ApiFixture fixture)
{
    private const string Preview = "/api/stock/items/import/preview";
    private const string Import = "/api/stock/items/import";
    private const string Result = "/api/stock/items/import/result";
    private const string Header = "Code;Bezeichnung;Einheit;Einstandspreis;Anfangsbestand;Lagerort;Charge;Ablaufdatum";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Given_neue_Zeilen_mit_Anfangsbestand_When_importiert_wird_Then_ist_es_ein_Wareneingang_mit_Charge_und_Ablaufdatum_und_ein_unbekannter_Lagerort_ein_Fehler()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.PostAsync<StoragePlaceDto>($"/api/stock/locations/{spa.Location.Id}/storage-places", new StoragePlaceInput("Kühlschrank", null, StoragePlaceKind.Other, null), Ct);
        var file = Csv(";Öl;ml;0,04;250;kühlschrank;L-1;31.12.2030", ";Salz;g;;;;;", ";Zeder;ml;;5,5;;;2031-01-15", ";Rose;ml;;1;Keller;;");

        var withoutLocation = await PostAsync<StockImportPreview>(spa.Client, Preview, Form(file));
        var unknownPlace = await PostAsync<StockImportPreview>(spa.Client, Preview, Form(file, spa.Location.Id));
        var good = Csv(";Öl;ml;0,04;250;kühlschrank;L-1;31.12.2030", ";Salz;g;;;;;", ";Zeder;ml;;5,5;;;2031-01-15");
        var result = await PostAsync<StockImportResult>(spa.Client, Import, Form(good, spa.Location.Id));
        var movements = await spa.GetAsync<List<StockMovementDto>>(MovementsUrl(spa), Ct);

        Assert.Equal(["Anfangsbestand", "Anfangsbestand", "Anfangsbestand"], withoutLocation.Errors.Select(e => e.Column));
        Assert.Equal([("Lagerort", "Keller")], unknownPlace.Errors.Select(e => (e.Column, e.Value)));
        Assert.True(result.Applied);
        Assert.Equal(2, result.OpeningBooked);
        var oil = movements.Single(m => m.ItemName == "Öl");
        Assert.Equal((StockMovementKind.GoodsReceipt, 250m, "Kühlschrank", "L-1", new DateOnly(2030, 12, 31), "Erstbefüllung per Import", 0.04m),
            (oil.Kind, oil.Quantity, oil.StoragePlaceName, oil.Batch, oil.ExpiresOn, oil.Reason, oil.UnitCost));
        var cedar = movements.Single(m => m.ItemName == "Zeder");
        Assert.Equal((5.5m, "Hauptlager", new DateOnly(2031, 1, 15)), (cedar.Quantity, cedar.StoragePlaceName, cedar.ExpiresOn));
        Assert.DoesNotContain(movements, m => m.ItemName == "Salz");
    }

    [Fact]
    public async Task Given_ein_Anfangsbestand_When_eine_neue_Datei_mit_denselben_Codes_importiert_wird_Then_bucht_sie_nichts_nochmal()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await PostAsync<StockImportResult>(spa.Client, Import, Form(Csv(";Öl;ml;0,04;250;;;"), spa.Location.Id));
        var oil = (await spa.GetAsync<List<StockItemDto>>("/api/stock/items", Ct)).Single();

        var again = Csv($"{oil.Barcode};Öl;ml;0,05;250;;;");
        var preview = await PostAsync<StockImportPreview>(spa.Client, Preview, Form(again, spa.Location.Id));
        var result = await PostAsync<StockImportResult>(spa.Client, Import, Form(again, spa.Location.Id));
        var movements = await spa.GetAsync<List<StockMovementDto>>(MovementsUrl(spa), Ct);

        Assert.Equal((0, 0, 1), (preview.OpeningStocks, result.OpeningBooked, movements.Count));
        Assert.Equal((0, 1), (result.New, result.Updated));
        Assert.Contains(preview.Warnings, w => w.Contains("nicht gebucht", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Given_dieselbe_Datei_When_sie_echt_zweimal_laeuft_Then_lehnt_der_zweite_Lauf_ab_und_Vorschau_und_Probelauf_warnen_nur()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var file = Csv(";Öl;ml;0,04;;;;", ";Salz;g;;;;;");
        var hash = Convert.ToHexStringLower(SHA256.HashData(file));

        var beforeRun = await PostAsync<StockImportPreview>(spa.Client, Preview, Form(file));
        var dry = await PostAsync<StockImportResult>(spa.Client, Import, Form(file, dryRun: true));
        var entriesAfterDry = await EntriesAsync(spa);
        var first = await PostAsync<StockImportResult>(spa.Client, Import, Form(file));
        var afterRun = await PostAsync<StockImportPreview>(spa.Client, Preview, Form(file));
        var afterDry = await PostAsync<StockImportResult>(spa.Client, Import, Form(file, dryRun: true));
        using var second = await spa.Client.PostAsync(Import, Form(file), Ct);
        var entries = await EntriesAsync(spa);

        Assert.DoesNotContain("Diese Datei wurde schon importiert.", beforeRun.Warnings.Concat(dry.Warnings));
        Assert.Empty(entriesAfterDry);
        Assert.True(first.Applied);
        Assert.Contains("Diese Datei wurde schon importiert.", afterRun.Warnings);
        Assert.Contains("Diese Datei wurde schon importiert.", afterDry.Warnings);
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        Assert.Contains("Diese Datei wurde schon importiert.", await second.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        var entry = Assert.Single(entries);
        Assert.Equal(("Lager", "lager.csv", hash, 2, 0, 0, 0), (entry.Kind, entry.FileName, entry.FileHash, entry.Created, entry.Merged, entry.Skipped, entry.Failed));
    }

    [Fact]
    public async Task Given_eine_Datei_mit_allen_Zeilenarten_When_die_Ergebnisdatei_geholt_wird_Then_steht_je_Zeile_Status_Code_und_Meldung_drin_und_nichts_ist_geaendert()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await PostAsync<StockImportResult>(spa.Client, Import, Form(Csv(";Öl;ml;0,04;;;;", ";Salz;g;;;;;")));
        var items = await spa.GetAsync<List<StockItemDto>>("/api/stock/items", Ct);
        var oil = items.Single(i => i.Name == "Öl").Barcode;
        var salt = items.Single(i => i.Name == "Salz").Barcode;
        var file = Csv($"{oil};;;3,5;;;;", $"{salt};;;;;;;", ";Neu;ml;;;;;", ";=Böse;ml;;;;;");

        using var response = await spa.Client.PostAsync(Result, Form(file), Ct);
        var sheet = Worksheet(await response.Content.ReadAsByteArrayAsync(Ct));
        var after = await spa.GetAsync<List<StockItemDto>>("/api/stock/items", Ct);

        Assert.Equal("lager-import-ergebnis.xlsx", response.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        Assert.Equal(["Zeile", "Status", "Code", "Bezeichnung", "Meldung"], Enumerable.Range(1, 5).Select(c => sheet.Cell(1, c).GetString()));
        Assert.Equal(["geändert", "unverändert", "neu", "Fehler"], Enumerable.Range(2, 4).Select(r => sheet.Cell(r, 2).GetString()));
        Assert.Equal([oil, salt, "(wird vergeben)", ""], Enumerable.Range(2, 4).Select(r => sheet.Cell(r, 3).GetString()));
        Assert.Equal([2, 3, 4, 5], Enumerable.Range(2, 4).Select(r => (int)sheet.Cell(r, 1).GetDouble()));
        Assert.Equal(("=Böse", false, true), (sheet.Cell(5, 4).GetString(), sheet.Cell(5, 4).HasFormula, sheet.Cell(5, 4).Style.IncludeQuotePrefix));
        Assert.StartsWith("Bezeichnung: ", sheet.Cell(5, 5).GetString(), StringComparison.Ordinal);
        Assert.Equal(2, after.Count);
        Assert.Equal(0.04m, after.Single(i => i.Name == "Öl").UnitCost);
    }

    [Fact]
    public async Task Given_ein_echter_Lauf_When_er_fertig_ist_Then_liefert_er_die_Ergebnisdatei_mit_dem_ausgefuehrten_Status_und_den_vergebenen_Codes()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await PostAsync<StockImportResult>(spa.Client, Import, Form(Csv(";Öl;ml;0,04;;;;")));
        var oil = (await spa.GetAsync<List<StockItemDto>>("/api/stock/items", Ct)).Single().Barcode!;

        var result = await PostAsync<StockImportResult>(spa.Client, Import, Form(Csv($"{oil};;;0,05;;;;", ";Salz;g;;;;;")));
        var sheet = Worksheet(result.ResultFile!);

        var salt = Assert.Single(result.AssignedCodes).Code;
        Assert.Equal([("geändert", oil), ("neu", salt)], Enumerable.Range(2, 2).Select(r => (sheet.Cell(r, 2).GetString(), sheet.Cell(r, 3).GetString())));
    }

    [Fact]
    public async Task Given_eine_echte_Excel_Datei_When_gelesen_wird_Then_bleibt_ein_Text_Code_mit_fuehrender_Null_und_eine_lange_Zahl_wird_abgelehnt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Lager");
        string[] headers = ["Code", "Bezeichnung", "Einheit"];
        for (var c = 0; c < headers.Length; c++)
        {
            sheet.Cell(1, c + 1).Value = headers[c];
        }

        sheet.Cell(2, 1).SetValue("0012345678905");
        sheet.Cell(2, 2).Value = "Textcode";
        sheet.Cell(2, 3).Value = "ml";
        sheet.Cell(3, 1).Value = 4006381333931d;
        sheet.Cell(3, 2).Value = "Zahlcode";
        sheet.Cell(3, 3).Value = "ml";
        sheet.Cell(4, 1).Value = 12345678901234567d;
        sheet.Cell(4, 2).Value = "Langcode";
        sheet.Cell(4, 3).Value = "ml";
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);

        var preview = await PostAsync<StockImportPreview>(spa.Client, Preview, Form(stream.ToArray(), name: "lager.xlsx"));

        Assert.Equal(("0012345678905", "4006381333931"), (preview.Sample[0].Code, preview.Sample[1].Code));
        Assert.Equal((2, 1), (preview.New, preview.Invalid));
        Assert.Single(preview.Warnings, w => w.Contains("als Zahl", StringComparison.Ordinal));
        Assert.Equal([(4, "Code")], preview.Errors.Select(e => (e.Row, e.Column)));
    }

    private static string MovementsUrl(TestSpa spa)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return $"/api/stock/locations/{spa.Location.Id}/movements?from={today.AddDays(-1):yyyy-MM-dd}&until={today.AddDays(1):yyyy-MM-dd}";
    }

    private static async Task<List<ImportEntry>> EntriesAsync(TestSpa spa)
    {
        await using var scope = spa.Fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        return await scope.ServiceProvider.GetRequiredService<AispaDbContext>().Imports.AsNoTracking().Where(i => i.Kind == "Lager").ToListAsync(Ct);
    }

    private static IXLWorksheet Worksheet(byte[] data) => new XLWorkbook(new MemoryStream(data)).Worksheets.First();

    private static byte[] Csv(params string[] rows) =>
        [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(string.Join("\r\n", [Header, .. rows]) + "\r\n")];

    private static MultipartFormDataContent Form(byte[] file, Guid? locationId = null, bool? dryRun = null, string name = "lager.csv")
    {
        var content = new ByteArrayContent(file);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        var form = new MultipartFormDataContent { { content, "file", name } };
        if (locationId is { } location)
        {
            form.Add(new StringContent(location.ToString()), "locationId");
        }

        if (dryRun is { } dry)
        {
            form.Add(new StringContent(dry ? "true" : "false"), "dryRun");
        }

        return form;
    }

    private static async Task<T> PostAsync<T>(HttpClient client, string path, MultipartFormDataContent form)
    {
        using var response = await client.PostAsync(path, form, Ct);
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(Ct)}");
        return (await response.Content.ReadFromJsonAsync<T>(TestSpa.Json, Ct))!;
    }
}
