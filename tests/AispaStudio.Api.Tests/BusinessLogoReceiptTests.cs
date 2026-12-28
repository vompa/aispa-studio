using AispaStudio.Api.Branding;
using AispaStudio.Api.Pos;
using SkiaSharp;

namespace AispaStudio.Api.Tests;

/// <summary>Betriebslogo auf dem Bon (ADR 0120, Paket L5): Raster bitgenau in ESC/POS, Breite nach Papier, ohne Logo unveränderte Bytes. Es wird nichts gedruckt.</summary>
public sealed class BusinessLogoReceiptTests(ApiFixture fixture)
{
    private static readonly byte[] RasterCommand = [0x1D, 0x76, 0x30, 0];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public void Ein_Muster_wird_bitgenau_als_Raster_in_den_Befehl_gesetzt()
    {
        // 16 × 2 Punkte, linke Hälfte schwarz: je Zeile 0xFF, 0x00.
        var black = Enumerable.Range(0, 32).Select(i => i % 16 < 8).ToArray();

        var raster = ReceiptLogoRaster.FromMonoPng(OneBitPng.Write(black, 16, 2));
        var bytes = new List<byte>();
        raster!.WriteEscPos(bytes);

        Assert.Equal([16, 2, 0xFF, 0x00, 0xFF, 0x00], new byte[] { (byte)raster.Width, (byte)raster.Height }.Concat(raster.Data));
        Assert.Equal(new byte[] { 0x1B, 0x61, 1, 0x1D, 0x76, 0x30, 0, 2, 0, 2, 0, 0xFF, 0x00, 0xFF, 0x00, 0x0A, 0x1B, 0x61, 0 }, bytes);
    }

    [Fact]
    public async Task Der_Logo_Block_fuer_die_App_hat_Druckerbreite_ist_ohne_Logo_leer_und_lehnt_eine_unsinnige_Breite_ab()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var url = $"/api/locations/{spa.Location.Id}/receipt-logo";
        var without = await spa.Client.GetAsync($"{url}?width=42", Ct);

        await BusinessLogoDeliveryTests.UploadAsync(spa.Client, "/api/tenant/logo", BusinessLogoDeliveryTests.Png(800, 200, SKColors.Black));
        var wide = await spa.Client.GetByteArrayAsync($"{url}?width=42", Ct);
        var narrow = await spa.Client.GetByteArrayAsync($"{url}?width=32", Ct);
        var invalid = await spa.Client.GetAsync($"{url}?width=10", Ct);

        Assert.Equal(global::System.Net.HttpStatusCode.NoContent, without.StatusCode);
        Assert.Equal(global::System.Net.HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(new byte[] { 0x1B, 0x61, 1, 0x1D, 0x76, 0x30, 0, 72, 0 }, wide.Take(9));
        Assert.Equal(new byte[] { 0x1B, 0x61, 1, 0x1D, 0x76, 0x30, 0, 48, 0 }, narrow.Take(9));
        Assert.Equal(new byte[] { 0x0A, 0x1B, 0x61, 0 }, wide.TakeLast(4));
        Assert.Equal(wide, await spa.Client.GetByteArrayAsync("/api/tenant/receipt-logo?width=42", Ct));
    }

    [Theory]
    [InlineData(42, 72)]
    [InlineData(32, 48)]
    public async Task Der_Bon_enthaelt_das_Logo_genau_einmal_in_Druckerbreite_und_ohne_Logo_nichts(int columns, int rowBytes)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var receipt = await ReceiptPdfTests.SellTeaAsync(spa);
        var url = $"/api/pos/receipts/{receipt.Id}/print?format=EscPos&width={columns}";
        var plain = await spa.Client.GetByteArrayAsync(url, Ct);

        await BusinessLogoDeliveryTests.UploadAsync(spa.Client, "/api/tenant/logo", BusinessLogoDeliveryTests.Png(800, 200, SKColors.Black));
        var withLogo = await spa.Client.GetByteArrayAsync(url, Ct);

        Assert.Equal(-1, plain.AsSpan().IndexOf(RasterCommand));
        var at = withLogo.AsSpan().IndexOf(RasterCommand);
        Assert.Equal(-1, withLogo.AsSpan(at + 1).IndexOf(RasterCommand));
        var header = withLogo.AsSpan(at + 4, 4);
        Assert.Equal(rowBytes, header[0] + header[1] * 256);
        var rows = header[2] + header[3] * 256;
        Assert.Equal(rowBytes * rows, withLogo.Length - plain.Length - 3 - 8 - 4);
        // Logo steht ganz oben: Initialisierung, dann Raster; der übrige Bon ist unverändert.
        Assert.Equal(plain.Skip(5), withLogo.Skip(5 + 3 + 8 + rowBytes * rows + 4));
    }
}
