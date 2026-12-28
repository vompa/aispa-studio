using System.IO.Compression;
using AispaStudio.Api.Documents;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Betriebslogo auf A4-Beleg und Management-Bericht als PDF (ADR 0120, Paket L4): ein Bild nur mit hinterlegtem Logo, der Bon bleibt ohne, ohne Logo und für Berichte
/// ohne Standort gilt das Logo des Betriebs.
/// </summary>
public sealed class BusinessLogoDocumentTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Der_A4_Beleg_zeigt_das_Logo_nur_wenn_eines_hinterlegt_ist_und_der_Bon_nie()
    {
        var withLogo = await TestSpa.CreateAsync(fixture, Ct);
        var withoutLogo = await TestSpa.CreateAsync(fixture, Ct);
        await BusinessLogoDeliveryTests.UploadAsync(withLogo.Client, "/api/tenant/logo", BusinessLogoDeliveryTests.Png(800, 200, SKColors.Red));
        var receiptWith = await ReceiptPdfTests.SellTeaAsync(withLogo);
        var receiptWithout = await ReceiptPdfTests.SellTeaAsync(withoutLogo);

        var a4With = await withLogo.Client.GetByteArrayAsync($"/api/pos/receipts/{receiptWith.Id}/pdf", Ct);
        var a4Without = await withoutLogo.Client.GetByteArrayAsync($"/api/pos/receipts/{receiptWithout.Id}/pdf", Ct);
        var bonWith = await withLogo.Client.GetByteArrayAsync($"/api/pos/receipts/{receiptWith.Id}/pdf?format=Receipt", Ct);

        Assert.Equal((1, 0, 0), (BusinessLogoDeliveryTests.ImageCount(a4With), BusinessLogoDeliveryTests.ImageCount(a4Without), BusinessLogoDeliveryTests.ImageCount(bonWith)));
        Assert.Contains("Signierter Belegcode (RKSV)", PdfText.Text(a4With), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Der_Management_Bericht_als_PDF_zeigt_das_Logo_nur_wenn_eines_hinterlegt_ist()
    {
        var withLogo = await TestSpa.CreateAsync(fixture, Ct);
        var withoutLogo = await TestSpa.CreateAsync(fixture, Ct);
        await BusinessLogoDeliveryTests.UploadAsync(withLogo.Client, $"/api/locations/{withLogo.Location.Id}/logo", BusinessLogoDeliveryTests.Png(800, 200, SKColors.Red));
        string Path(TestSpa spa) => $"/api/reports/locations/{spa.Location.Id}/management/pdf?from=2027-03-01&until=2027-03-07";

        var pdfWith = await withLogo.Client.GetByteArrayAsync(Path(withLogo), Ct);
        var pdfWithout = await withoutLogo.Client.GetByteArrayAsync(Path(withoutLogo), Ct);

        Assert.Equal((1, 0), (BusinessLogoDeliveryTests.ImageCount(pdfWith), BusinessLogoDeliveryTests.ImageCount(pdfWithout)));
        Assert.Contains("Management-Bericht", PdfText.Text(pdfWith), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ohne_Standort_und_an_einem_Standort_ohne_eigenes_Logo_gilt_das_Logo_des_Betriebs()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await BusinessLogoDeliveryTests.UploadAsync(spa.Client, "/api/tenant/logo", BusinessLogoDeliveryTests.Png(800, 200, SKColors.Red));
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var headers = scope.ServiceProvider.GetRequiredService<DocumentHeaders>();

        var overall = await headers.ForAsync(null, null, Ct, withLogo: true);
        var atLocation = await headers.ForAsync(spa.Location.Id, null, Ct, withLogo: true);
        var withoutRequest = await headers.ForAsync(spa.Location.Id, null, Ct, withLogo: false);

        Assert.Equal(await spa.Client.GetByteArrayAsync("/api/tenant/logo/color", Ct), overall.LogoPng);
        Assert.Equal(overall.LogoPng, atLocation.LogoPng);
        Assert.Null(withoutRequest.LogoPng);
    }

    [Fact]
    public async Task Alle_weiteren_A4_Dokumente_zeigen_das_Logo_nur_wenn_eines_hinterlegt_ist()
    {
        var withLogo = await TestSpa.CreateAsync(fixture, Ct);
        var withoutLogo = await TestSpa.CreateAsync(fixture, Ct);
        await BusinessLogoDeliveryTests.UploadAsync(withLogo.Client, "/api/tenant/logo", BusinessLogoDeliveryTests.Png(800, 200, SKColors.Red));
        var closingWith = await ClosingPathAsync(withLogo);
        var closingWithout = await ClosingPathAsync(withoutLogo);
        string[] Paths(TestSpa spa, string closing) =>
        [
            closing,
            $"/api/locations/{spa.Location.Id}/roster/pdf?week=2027-03-03",
            $"/api/locations/{spa.Location.Id}/day-plan/pdf?date=2027-03-01",
            $"/api/locations/{spa.Location.Id}/waitlist/pdf?date=2027-03-03",
            $"/api/pos/locations/{spa.Location.Id}/vouchers/pdf",
            $"/api/locations/{spa.Location.Id}/stock/expiring/pdf?days=30",
            $"/api/customers/{spa.Customer.Id}/card/pdf",
        ];

        foreach (var (with, without) in Paths(withLogo, closingWith).Zip(Paths(withoutLogo, closingWithout)))
        {
            var counts = (BusinessLogoDeliveryTests.ImageCount(await withLogo.Client.GetByteArrayAsync(with, Ct)),
                BusinessLogoDeliveryTests.ImageCount(await withoutLogo.Client.GetByteArrayAsync(without, Ct)));
            Assert.True(counts == (1, 0), $"{with}: mit Logo {counts.Item1}, ohne Logo {counts.Item2} Bilder");
        }
    }

    [Fact]
    public async Task Der_Management_Bericht_als_Word_Datei_traegt_das_Logo_im_Kopf_nur_wenn_eines_hinterlegt_ist()
    {
        var withLogo = await TestSpa.CreateAsync(fixture, Ct);
        var withoutLogo = await TestSpa.CreateAsync(fixture, Ct);
        await BusinessLogoDeliveryTests.UploadAsync(withLogo.Client, "/api/tenant/logo", BusinessLogoDeliveryTests.Png(800, 200, SKColors.Red));
        string Path(TestSpa spa) => $"/api/reports/locations/{spa.Location.Id}/management/export?from=2027-03-01&until=2027-03-07&format=docx";

        var wordWith = await withLogo.Client.GetByteArrayAsync(Path(withLogo), Ct);
        var wordWithout = await withoutLogo.Client.GetByteArrayAsync(Path(withoutLogo), Ct);

        Assert.Equal((1, 0), (MediaCount(wordWith), MediaCount(wordWithout)));
    }

    private static int MediaCount(byte[] docx)
    {
        using var archive = new ZipArchive(new MemoryStream(docx));
        return archive.Entries.Count(e => e.FullName.EndsWith(".png", StringComparison.Ordinal));
    }

    private static async Task<string> ClosingPathAsync(TestSpa spa)
    {
        var receipt = await ReceiptPdfTests.SellTeaAsync(spa);
        var closing = await spa.PostAsync<DayClosingDto>($"/api/pos/registers/{receipt.RegisterId}/day-closings", new DayClosingInput(25m, null), Ct);
        return $"/api/pos/registers/{receipt.RegisterId}/day-closings/{closing.Id}/pdf";
    }
}
