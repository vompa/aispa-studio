using System.Net;
using System.Net.Http.Headers;
using AispaStudio.Contracts;
using SkiaSharp;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Betriebslogo (ADR 0120): Hochladen mit allen Varianten, Prüfung von Art, Größe und Inhalt, Standortlogo mit Rückfall auf den Betrieb, Mandantentrennung und Rechte.
/// </summary>
public sealed class BusinessLogoTests(ApiFixture fixture)
{
    private const string TenantLogo = "/api/tenant/logo";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static byte[] Image(int width, int height, SKEncodedImageFormat format, SKColor background, SKColor rectangle)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(background);
            using var paint = new SKPaint { Color = rectangle };
            canvas.DrawRect(width / 4f, height / 4f, width / 2f, height / 2f, paint);
        }

        using var image = SKImage.FromBitmap(bitmap);
        return image.Encode(format, 90).ToArray();
    }

    private static byte[] Png(int width = 800, int height = 200) =>
        Image(width, height, SKEncodedImageFormat.Png, SKColors.Transparent, new SKColor(200, 30, 30));

    private static MultipartFormDataContent Form(byte[] file, string contentType)
    {
        var content = new ByteArrayContent(file);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        return new MultipartFormDataContent { { content, "file", "logo" } };
    }

    private static async Task<BusinessLogoDto> PutAsync(HttpClient client, string path, byte[] file, string contentType)
    {
        using var response = await client.PutAsync(path, Form(file, contentType), Ct);
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(Ct)}");
        return (await response.Content.ReadFromJsonAsync<BusinessLogoDto>(TestSpa.Json, Ct))!;
    }

    private static async Task<SKBitmap> VariantAsync(HttpClient client, string path)
    {
        var bytes = await client.GetByteArrayAsync(path, Ct);
        return SKBitmap.Decode(bytes);
    }

    [Fact]
    public async Task PNG_wird_gespeichert_und_als_Farbe_Graustufen_und_1_Bit_Raster_geliefert()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        var logo = await PutAsync(spa.Client, TenantLogo, Png(), "image/png");

        using var color = await VariantAsync(spa.Client, $"{TenantLogo}/color");
        using var gray = await VariantAsync(spa.Client, $"{TenantLogo}/grayscale");
        using var mono384 = await VariantAsync(spa.Client, $"{TenantLogo}/mono384");
        using var mono576 = await VariantAsync(spa.Client, $"{TenantLogo}/mono576");
        var monoBytes = await spa.Client.GetByteArrayAsync($"{TenantLogo}/mono384", Ct);
        // Das rote Rechteck liegt auf Transparenz: in Graustufen und Raster entsteht Weiß ringsum und Dunkelgrau bzw. Schwarz darin.
        var grayCenter = gray.GetPixel(gray.Width / 2, gray.Height / 2);
        var rasterColors = Enumerable.Range(0, mono384.Width * mono384.Height).Select(i => mono384.GetPixel(i % mono384.Width, i / mono384.Width).Red).Distinct().Order().ToArray();

        Assert.Equal(("image/png", 600, 150, false), (logo.ContentType, logo.Width, logo.Height, logo.Inherited));
        Assert.Equal((600, 150), (color.Width, color.Height));
        Assert.Equal((384, 96, 576), (mono384.Width, mono384.Height, mono576.Width));
        Assert.Equal((grayCenter.Red, grayCenter.Red), (grayCenter.Green, grayCenter.Blue));
        Assert.Equal(1, monoBytes[24]); // IHDR: Bittiefe 1
        Assert.Equal([0, 255], rasterColors);
        Assert.Equal(logo.Version, (await spa.GetAsync<BusinessLogoDto>(TenantLogo, Ct)).Version);

        using var cached = new HttpRequestMessage(HttpMethod.Get, $"{TenantLogo}/color");
        using var first = await spa.Client.SendAsync(cached, Ct);
        using var again = new HttpRequestMessage(HttpMethod.Get, $"{TenantLogo}/color");
        again.Headers.IfNoneMatch.Add(first.Headers.ETag!);
        using var notModified = await spa.Client.SendAsync(again, Ct);
        Assert.Equal(HttpStatusCode.NotModified, notModified.StatusCode);
    }

    [Fact]
    public async Task JPEG_wird_angenommen_und_ein_kleines_Bild_nicht_vergroessert()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        var logo = await PutAsync(spa.Client, TenantLogo, Image(300, 100, SKEncodedImageFormat.Jpeg, SKColors.White, SKColors.Black), "image/jpeg");

        using var mono576 = await VariantAsync(spa.Client, $"{TenantLogo}/mono576");
        Assert.Equal(("image/jpeg", 300, 100), (logo.ContentType, logo.Width, logo.Height));
        Assert.Equal((300, 100), (mono576.Width, mono576.Height));
    }

    [Fact]
    public async Task Bonlogo_ist_hoechstens_25_mm_hoch_dunkle_Flaechen_sind_voll_schwarz_helle_bleiben_Muster()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await PutAsync(spa.Client, TenantLogo, Image(800, 800, SKEncodedImageFormat.Png, new SKColor(20, 70, 66), new SKColor(240, 217, 160)), "image/png");

        foreach (var variant in new[] { "mono384", "mono576" })
        {
            using var mono = await VariantAsync(spa.Client, $"{TenantLogo}/{variant}");

            Assert.Equal((200, 200), (mono.Width, mono.Height)); // 25 mm bei 203 dpi
            Assert.Equal([0], Shades(mono, 0, 0, mono.Width, 40));
            Assert.Equal([0, 255], Shades(mono, 80, 80, 40, 40));
        }

        await PutAsync(spa.Client, TenantLogo, Image(10, 4000, SKEncodedImageFormat.Png, SKColors.White, SKColors.Black), "image/png");
        using var tall = await VariantAsync(spa.Client, $"{TenantLogo}/mono576");
        Assert.Equal((1, 200), (tall.Width, tall.Height));

        static byte[] Shades(SKBitmap bitmap, int left, int top, int width, int height) =>
            [.. Enumerable.Range(0, width * height).Select(i => bitmap.GetPixel(left + i % width, top + i / width).Red).Distinct().Order()];
    }

    [Fact]
    public async Task GIF_zu_grosse_und_kaputte_Dateien_werden_mit_deutscher_Meldung_abgelehnt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        byte[] gif = [.. "GIF89a"u8, 1, 0, 1, 0, 0, 0, 0, 0x3B];
        var broken = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4 };
        var tooLarge = new byte[2 * 1024 * 1024 + 1];
        var jpegAsPng = Image(50, 50, SKEncodedImageFormat.Jpeg, SKColors.White, SKColors.Black);

        var responses = new List<(HttpStatusCode Status, string Body)>();
        foreach (var file in new[] { gif, broken, tooLarge, jpegAsPng.Take(10).ToArray() })
        {
            using var response = await spa.Client.PutAsync(TenantLogo, Form(file, "image/png"), Ct);
            responses.Add((response.StatusCode, await response.Content.ReadAsStringAsync(Ct)));
        }

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.BadRequest, r.Status));
        Assert.Contains("PNG oder JPEG", responses[0].Body);
        Assert.Contains("nicht lesen", responses[1].Body);
        Assert.Contains("höchstens 2 MB", responses[2].Body);
        using var none = await spa.Client.GetAsync(TenantLogo, Ct);
        Assert.Equal(HttpStatusCode.NotFound, none.StatusCode);
    }

    [Fact]
    public async Task Das_Logo_des_Standorts_geht_vor_dem_des_Betriebs_und_nach_dem_Loeschen_gilt_wieder_der_Betrieb()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var site = $"/api/locations/{spa.Location.Id}";
        using var noLogoYet = await spa.Client.GetAsync($"{site}/effective-logo", Ct);

        var company = await PutAsync(spa.Client, TenantLogo, Png(800, 200), "image/png");
        var inherited = await spa.GetAsync<BusinessLogoDto>($"{site}/effective-logo", Ct);
        var own = await PutAsync(spa.Client, $"{site}/logo", Png(400, 100), "image/png");
        var effective = await spa.GetAsync<BusinessLogoDto>($"{site}/effective-logo", Ct);
        using var effectiveImage = await VariantAsync(spa.Client, $"{site}/effective-logo/color");
        using var removed = await spa.Client.DeleteAsync($"{site}/logo", Ct);
        var fallback = await spa.GetAsync<BusinessLogoDto>($"{site}/effective-logo", Ct);
        using var ownGone = await spa.Client.GetAsync($"{site}/logo", Ct);

        Assert.Equal(HttpStatusCode.NotFound, noLogoYet.StatusCode);
        Assert.Equal((company.Version, true, (Guid?)null), (inherited.Version, inherited.Inherited, inherited.LocationId));
        Assert.Equal((own.Version, false, (Guid?)spa.Location.Id, 400), (effective.Version, effective.Inherited, effective.LocationId, effectiveImage.Width));
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal((company.Version, true), (fallback.Version, fallback.Inherited));
        Assert.Equal(HttpStatusCode.NotFound, ownGone.StatusCode);
    }

    [Fact]
    public async Task Ein_anderer_Betrieb_sieht_das_Logo_nicht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var other = await TestSpa.CreateAsync(fixture, Ct);
        _ = await PutAsync(spa.Client, TenantLogo, Png(), "image/png");

        using var own = await other.Client.GetAsync($"{TenantLogo}/color", Ct);
        using var foreignLocation = await other.Client.GetAsync($"/api/locations/{spa.Location.Id}/effective-logo", Ct);

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), (own.StatusCode, foreignLocation.StatusCode));
    }

    [Fact]
    public async Task Hochladen_und_Entfernen_nur_mit_dem_Recht_der_Firmendaten_Lesen_darf_der_Empfang()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        _ = await PutAsync(spa.Client, TenantLogo, Png(), "image/png");
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);

        using var put = await reception.PutAsync(TenantLogo, Form(Png(), "image/png"), Ct);
        using var putLocation = await reception.PutAsync($"/api/locations/{spa.Location.Id}/logo", Form(Png(), "image/png"), Ct);
        using var delete = await reception.DeleteAsync(TenantLogo, Ct);

        Assert.All([put, putLocation, delete], r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));
    }
}
