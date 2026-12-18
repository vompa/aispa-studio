using System.Net;
using System.Text;
using AispaStudio.Contracts;
using ClosedXML.Excel;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Artikelstamm des Lagers als Excel oder CSV (Code, Bezeichnung, Packung …), die Vorlage dazu, der Schutz vor Formeln, der Code in den PDFs und die Zählliste als Datei.
/// </summary>
public sealed class StockItemExportTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly string[] Headers =
    [
        "Code", "Bezeichnung", "Einheit", "Einstandspreis", "Mindestbestand", "Lieferant", "Lieferanten-Artikelnummer", "Packung", "Menge je Packung", "Gebinde",
        "Packungen je Gebinde", "Menge je Behandlung", "Ablaufwarnung (Tage)", "Aktiv", "Kassa-Artikel",
    ];

    private async Task<(TestSpa Spa, StockItemDto Oil)> SpaAsync(string oilName = "Massageöl")
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var oil = await spa.PostAsync<StockItemDto>("/api/stock/items",
            new StockItemInput(oilName, "ml", 0.04m, 100m, null, Supplier: "Lieferant Nord", SupplierArticleNumber: "N-1", PackUnit: "Flasche", PackSize: 500m, CaseUnit: "Karton",
                PacksPerCase: 4, TreatmentDose: 10m, Barcode: "0042"), Ct);
        return (spa, oil);
    }

    [Fact]
    public async Task Der_Artikelstamm_hat_den_Code_als_Textzelle_in_der_Reihenfolge_der_Spalten_und_nur_die_Leitung_darf_ihn()
    {
        var (spa, _) = await SpaAsync();
        using var manager = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Manager, [spa.Location.Id]);

        using var file = await spa.Client.GetAsync("/api/stock/items/export", Ct);
        using var forManager = await manager.GetAsync("/api/stock/items/export", Ct);

        var sheet = await ExportResponses.SheetAsync(file, Ct);
        Assert.Equal(Headers, ExportResponses.Headers(sheet));
        var row = sheet.Row(2);
        Assert.Equal(XLDataType.Text, row.Cell(1).DataType);
        Assert.Equal(("0042", "Massageöl", "ml", "Lieferant Nord", "N-1", "Flasche", 500d, "Karton", 4d, 10d, 30d, "Ja"),
            (row.Cell(1).GetString(), row.Cell(2).GetString(), row.Cell(3).GetString(), row.Cell(6).GetString(), row.Cell(7).GetString(), row.Cell(8).GetString(),
                row.Cell(9).GetDouble(), row.Cell(10).GetString(), row.Cell(11).GetDouble(), row.Cell(12).GetDouble(), row.Cell(13).GetDouble(), row.Cell(14).GetString()));
        Assert.Equal(HttpStatusCode.Forbidden, forManager.StatusCode);
    }

    [Fact]
    public async Task Die_Vorlage_hat_nur_die_Kopfzeile_und_eine_Beispielzeile_ohne_Code()
    {
        var (spa, _) = await SpaAsync();

        using var response = await spa.Client.GetAsync("/api/stock/items/export?template=true", Ct);

        var sheet = await ExportResponses.SheetAsync(response, Ct);
        Assert.Contains("vorlage", ExportResponses.FileName(response), StringComparison.Ordinal);
        Assert.Equal(Headers, ExportResponses.Headers(sheet));
        Assert.Equal(2, sheet.LastRowUsed()!.RowNumber());
        Assert.StartsWith("Beispiel", sheet.Cell(2, 2).GetString(), StringComparison.Ordinal);
        Assert.True(sheet.Cell(2, 1).IsEmpty());
    }

    [Fact]
    public async Task Der_Formelschutz_setzt_in_der_CSV_ein_Apostroph_und_Excel_behaelt_den_Text()
    {
        var (spa, _) = await SpaAsync("=1+1");

        using var xlsx = await spa.Client.GetAsync("/api/stock/items/export", Ct);
        using var csv = await spa.Client.GetAsync("/api/stock/items/export?format=csv", Ct);

        var sheet = await ExportResponses.SheetAsync(xlsx, Ct);
        // In Excel ist die Zelle Text, keine Formel.
        Assert.Equal("=1+1", sheet.Cell(2, 2).GetString());
        Assert.False(sheet.Cell(2, 2).HasFormula);
        Assert.Equal(XLDataType.Number, sheet.Cell(2, 4).DataType);
        var text = Encoding.UTF8.GetString(await csv.Content.ReadAsByteArrayAsync(Ct));
        Assert.Contains(";'=1+1;", text, StringComparison.Ordinal);
        Assert.Contains(";0,04;", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Die_Zaehlliste_als_PDF_nennt_den_Code_neben_der_Bezeichnung()
    {
        var (spa, _) = await SpaAsync();
        var main = (await spa.GetAsync<List<StoragePlaceDto>>($"/api/stock/locations/{spa.Location.Id}/storage-places", Ct)).Single(p => p.Kind == StoragePlaceKind.Main);

        using var response = await spa.Client.GetAsync($"/api/locations/{spa.Location.Id}/storage-places/{main.Id}/count-sheet/pdf", Ct);

        response.EnsureSuccessStatusCode();
        var text = PdfText.Text(await response.Content.ReadAsByteArrayAsync(Ct));
        Assert.Contains("Code", text, StringComparison.Ordinal);
        Assert.Contains("0042", text, StringComparison.Ordinal);
        Assert.Contains("Massageöl", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Die_Zaehlliste_als_Datei_hat_das_Soll_nur_auf_Wunsch()
    {
        var (spa, oil) = await SpaAsync();
        var basePath = $"/api/stock/locations/{spa.Location.Id}";
        _ = await spa.PostAsync<List<StockMovementDto>>($"{basePath}/movements", new StockMovementInput(oil.Id, StockMovementKind.GoodsReceipt, 500m), Ct);

        using var withStock = await spa.Client.GetAsync($"{basePath}/export?list=countsheet&format=xlsx", Ct);
        using var without = await spa.Client.GetAsync($"{basePath}/export?list=countsheet&includeStock=false&format=xlsx", Ct);

        var full = await ExportResponses.SheetAsync(withStock, Ct);
        var bare = await ExportResponses.SheetAsync(without, Ct);
        Assert.Equal(["Code", "Material", "Einheit", "Lagerort", "Soll", "Gezählt"], ExportResponses.Headers(full));
        Assert.Equal(("0042", "Massageöl", 500d), (full.Cell(2, 1).GetString(), full.Cell(2, 2).GetString(), full.Cell(2, 5).GetDouble()));
        Assert.Equal(["Code", "Material", "Einheit", "Lagerort", "Gezählt"], ExportResponses.Headers(bare));
    }
}
