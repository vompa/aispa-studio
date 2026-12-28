using System.Net;
using System.Net.Http.Headers;
using System.Text;
using AispaStudio.Api.Importing;
using AispaStudio.Api.Stock;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>Import der Lagerartikel (T-312 Teil A): Analyse als reine Funktion, Vorschau ohne Wirkung, Vergabe der Codes, Wiederholung ohne Dubletten, alles oder nichts, Recht der Leitung.</summary>
public sealed class StockItemImportTests(ApiFixture fixture)
{
    private const string Preview = "/api/stock/items/import/preview";
    private const string Import = "/api/stock/items/import";
    private const string Header = "Code;Bezeichnung;Einheit;Einkaufspreis;Mindestbestand;Lieferant";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static StockImportCell T(string text) => new(text, false);

    private static StockImportCell N(string text) => new(text, true);

    private static StockImportSheet Sheet(params StockImportCell[][] rows) =>
        new(["Code", "Bezeichnung", "Einheit", "Einkaufspreis"], [.. rows.Select((cells, i) => new StockImportLine(i + 2, cells))]);

    private static StockItem Known(string name, string unit, string? code) => new() { Name = name, Unit = unit, Barcode = code };

    [Theory]
    [InlineData("Einkaufspreis")]
    [InlineData("Einstandspreis")]
    public void Given_der_heutige_oder_der_fruehere_Kopf_When_analysiert_wird_Then_liest_der_Import_den_Einkaufspreis(string header)
    {
        var sheet = new StockImportSheet(["Bezeichnung", "Einheit", header], [new StockImportLine(2, [T("Öl"), T("ml"), T("2,5")])]);

        var analysis = StockItemImportAnalyzer.Analyze(sheet, [], allowDuplicateNames: false);

        Assert.Empty(analysis.FileWarnings);
        Assert.Equal(2.5m, Assert.Single(analysis.Rows).Input!.UnitCost);
    }

    [Fact]
    public void Given_eine_Datei_When_analysiert_wird_Then_entscheidet_der_Code_und_Fehler_machen_die_Zeile_ungueltig()
    {
        var known = new[] { Known("Öl", "ml", "A-100"), Known("Salz", "g", "A-200"), Known("Zeder", "ml", null) };
        var sheet = Sheet(
            [T("A-100"), T(""), T(""), T("2,5")],
            [T("A-200"), T(""), T(""), T("")],
            [T("N-1"), T("Neu"), T("ml"), T("")],
            [T(""), T("zeder"), T("ML"), T("")],
            [T("D-1"), T("Doppelt"), T("g"), T("")],
            [T("D-1"), T("Doppelt"), T("g"), T("")],
            [T(""), T("Teuer"), T("ml"), T("1.234")],
            [T(""), T("=cmd"), T("ml"), T("")],
            [N("12345678901234567"), T("Lang"), T("ml"), T("")],
            [T(""), T("Zahl"), T("ml"), N("1.234")]);

        var analysis = StockItemImportAnalyzer.Analyze(sheet, known, allowDuplicateNames: false);

        Assert.Null(analysis.FileError);
        Assert.Equal(
            [StockImportRowStatus.Update, StockImportRowStatus.Unchanged, StockImportRowStatus.New, StockImportRowStatus.Invalid, StockImportRowStatus.Invalid,
                StockImportRowStatus.Invalid, StockImportRowStatus.Invalid, StockImportRowStatus.Invalid, StockImportRowStatus.Invalid, StockImportRowStatus.New],
            analysis.Rows.Select(r => r.Status));
        Assert.Equal((2.5m, "Öl"), (analysis.Rows[0].Input!.UnitCost, analysis.Rows[0].Input!.Name));
        Assert.False(analysis.Rows[2].Input!.AssignCode);
        Assert.Contains("Gibt es schon", analysis.Rows[3].Problems[0].Reason, StringComparison.Ordinal);
        Assert.Equal(["Code", "Code"], new[] { analysis.Rows[4], analysis.Rows[5] }.Select(r => r.Problems[0].Column));
        Assert.Equal(("Einkaufspreis", "1.234"), (analysis.Rows[6].Problems[0].Column, analysis.Rows[6].Problems[0].Value));
        Assert.Equal("Bezeichnung", analysis.Rows[7].Problems[0].Column);
        Assert.Equal("Code", analysis.Rows[8].Problems[0].Column);
        Assert.Equal((1.234m, true), (analysis.Rows[9].Input!.UnitCost, analysis.Rows[9].Input!.AssignCode));
    }

    [Fact]
    public async Task Given_Zeilen_ohne_Code_When_importiert_wird_Then_aendert_die_Vorschau_nichts_und_der_Import_vergibt_Codes()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var file = Csv("Öl;ml;0,04;100;Nord", "Salz;Stück;;;");

        var preview = await PostAsync<StockImportPreview>(spa.Client, Preview, Form(file));
        var dry = await PostAsync<StockImportResult>(spa.Client, Import, Form(file, dryRun: true));
        var afterPreview = await spa.GetAsync<List<StockItemDto>>("/api/stock/items", Ct);
        var result = await PostAsync<StockImportResult>(spa.Client, Import, Form(file));
        var items = await spa.GetAsync<List<StockItemDto>>("/api/stock/items", Ct);
        var suppliers = await spa.GetAsync<List<StockSupplierDto>>("/api/stock/suppliers", Ct);

        Assert.Equal((2, 0, 0), (preview.New, preview.Updated, preview.Invalid));
        Assert.False(dry.Applied);
        Assert.Empty(afterPreview);
        Assert.True(result.Applied);
        Assert.Equal([2, 3], result.AssignedCodes.Select(c => c.Row));
        Assert.All(items, i => Assert.True(StockCodes.IsInternal(i.Barcode)));
        Assert.Equal(result.AssignedCodes.Select(c => c.Code).Order(), items.Select(i => i.Barcode!).Order());
        Assert.Equal(["Nord"], suppliers.Select(s => s.Name));
        Assert.Equal(0.04m, items.Single(i => i.Name == "Öl").UnitCost);
    }

    [Fact]
    public async Task Given_dieselbe_Datei_mit_den_vergebenen_Codes_When_erneut_importiert_wird_Then_ist_alles_unveraendert_und_leere_Zellen_loeschen_nichts()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await PostAsync<StockImportResult>(spa.Client, Import, Form(Csv("Öl;ml;0,04;100;Nord", "Salz;Stück;;;")));
        var items = await spa.GetAsync<List<StockItemDto>>("/api/stock/items", Ct);
        var oil = items.Single(i => i.Name == "Öl");
        var salt = items.Single(i => i.Name == "Salz");
        var same = Csv($"{oil.Barcode};;;;;", $"{salt.Barcode};Salz;Stück;;;");

        var again = await PostAsync<StockImportResult>(spa.Client, Import, Form(same));
        var changed = await PostAsync<StockImportResult>(spa.Client, Import, Form(Csv($"{oil.Barcode};;;3,5;;")));
        var after = await spa.GetAsync<List<StockItemDto>>("/api/stock/items", Ct);

        Assert.Equal((0, 0, 2), (again.New, again.Updated, again.Unchanged));
        Assert.Equal((0, 1, 0), (changed.New, changed.Updated, changed.Unchanged));
        Assert.Equal(2, after.Count);
        var updated = after.Single(i => i.Id == oil.Id);
        Assert.Equal((3.5m, 100m, "Nord", "Öl"), (updated.UnitCost, updated.MinimumQuantity, updated.Supplier, updated.Name));
    }

    [Fact]
    public async Task Given_ein_Fehler_in_einer_Zeile_When_importiert_wird_Then_wird_nichts_geschrieben_und_die_Fehlerzeile_gemeldet()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var file = Csv("Öl;ml;0,04;;", "Salz;Stück;1.234;;", "Zeder;;;;");

        var result = await PostAsync<StockImportResult>(spa.Client, Import, Form(file));
        var items = await spa.GetAsync<List<StockItemDto>>("/api/stock/items", Ct);

        Assert.False(result.Applied);
        Assert.Equal((1, 2), (result.New, result.Invalid));
        Assert.Equal([(3, "Einkaufspreis", "1.234"), (4, "Einheit", "")], result.Errors.Select(e => (e.Row, e.Column, e.Value)));
        Assert.Empty(items);
    }

    [Fact]
    public async Task Given_die_Rezeption_When_sie_importiert_Then_ist_es_verboten()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);

        using var preview = await reception.PostAsync(Preview, Form(Csv("Öl;ml;;;")), Ct);
        using var import = await reception.PostAsync(Import, Form(Csv("Öl;ml;;;")), Ct);

        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden), (preview.StatusCode, import.StatusCode));
    }

    /// <summary>Zeilen ohne Code: „Bezeichnung;Einheit;Preis;Mindestbestand;Lieferant“; mit Code, wenn die Zeile mit einem Code und Strichpunkt beginnt (<c>code;;;;;</c> hat 6 Zellen).</summary>
    private static byte[] Csv(params string[] rows) =>
        [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(string.Join("\r\n", [Header, .. rows.Select(WithCodeColumn)]) + "\r\n")];

    private static string WithCodeColumn(string row) => row.Count(c => c == ';') >= 5 ? row : ";" + row;

    private static MultipartFormDataContent Form(byte[] file, bool? dryRun = null)
    {
        var content = new ByteArrayContent(file);
        content.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        var form = new MultipartFormDataContent { { content, "file", "lager.csv" } };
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
