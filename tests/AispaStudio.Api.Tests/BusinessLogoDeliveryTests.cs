using System.Net.Http.Headers;
using AispaStudio.Api.Mail;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.Extensions.DependencyInjection;
using MimeKit;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using SkiaSharp;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Betriebslogo in Mails an Gäste und im Gutschein-PDF (ADR 0120, Paket L3): eingebettetes Bild mit Content-Id statt Adresse im Netz, Standortlogo vor dem Logo des Betriebs,
/// ohne Logo unveränderte Mail und PDF ohne Bild.
/// </summary>
public sealed class BusinessLogoDeliveryTests(ApiFixture fixture)
{
    private static readonly MailboxAddress From = new("Day-Spa Wien", "noreply@aispa.local");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    internal static byte[] Png(int width, int height, SKColor color)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            using var paint = new SKPaint { Color = color };
            canvas.DrawRect(width / 4f, height / 4f, width / 2f, height / 2f, paint);
        }

        using var image = SKImage.FromBitmap(bitmap);
        return image.Encode(SKEncodedImageFormat.Png, 100).ToArray();
    }

    internal static async Task UploadAsync(HttpClient client, string path, byte[] png)
    {
        var content = new ByteArrayContent(png);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse("image/png");
        using var response = await client.PutAsync(path, new MultipartFormDataContent { { content, "file", "logo.png" } }, Ct);
        response.EnsureSuccessStatusCode();
    }

    internal static int ImageCount(byte[] pdf)
    {
        using var document = PdfText.Open(pdf);
        return document.Pages.Cast<PdfPage>()
            .Select(page => page.Resources.Elements.GetDictionary("/XObject"))
            .Where(xObjects => xObjects is not null)
            .SelectMany(xObjects => xObjects!.Elements.Values)
            .Select(item => (item as PdfReference)?.Value as PdfDictionary ?? item as PdfDictionary)
            .Count(entry => entry?.Elements.GetName("/Subtype") == "/Image");
    }

    [Fact]
    public void Mail_mit_Logo_traegt_genau_ein_eingebettetes_PNG_und_verweist_per_cid_darauf()
    {
        var mail = new OutgoingMail("eva@example.at", "Ihr Termin", "Guten Tag,\nSie finden uns unter https://spa.example/termin/abc.\n<b>Danke</b>",
            Logo: new MailLogo(Png(60, 20, SKColors.Red), "Day-Spa Wien"));

        var message = MailMessages.Build(mail, From);

        var image = Assert.Single(message.BodyParts.OfType<MimePart>(), p => p.ContentType.MimeType == "image/png");
        Assert.False(string.IsNullOrEmpty(image.ContentId));
        Assert.Contains($"<img src=\"cid:{image.ContentId}\" alt=\"Day-Spa Wien\"", message.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("<a href=\"https://spa.example/termin/abc\">", message.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("&lt;b&gt;Danke&lt;/b&gt;", message.HtmlBody, StringComparison.Ordinal);
        Assert.Equal(mail.Text, message.TextBody?.ReplaceLineEndings("\n"));
        Assert.Empty(message.Attachments);
    }

    [Fact]
    public void Mail_ohne_Logo_bleibt_eine_reine_Textmail()
    {
        var message = MailMessages.Build(new OutgoingMail("eva@example.at", "Ihr Termin", "Text"), From);

        Assert.Null(message.HtmlBody);
        Assert.DoesNotContain(message.BodyParts.OfType<MimePart>(), p => p.ContentType.MimeType == "image/png");
    }

    [Fact]
    public async Task Das_Logo_des_Standorts_geht_vor_dem_Logo_des_Betriebs()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await UploadAsync(spa.Client, "/api/tenant/logo", Png(800, 200, SKColors.Red));
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var logos = scope.ServiceProvider.GetRequiredService<MailLogos>();
        var plain = new OutgoingMail("eva@example.at", "Ihr Termin", "Text");

        var withTenantLogo = await logos.ApplyAsync(plain with { LocationId = spa.Location.Id }, "Day-Spa Wien", Ct);
        await UploadAsync(spa.Client, $"/api/locations/{spa.Location.Id}/logo", Png(400, 100, SKColors.Blue));
        var withLocationLogo = await logos.ApplyAsync(plain with { LocationId = spa.Location.Id }, "Day-Spa Wien", Ct);
        var withoutLocation = await logos.ApplyAsync(plain, "Day-Spa Wien", Ct);

        Assert.Equal(await spa.Client.GetByteArrayAsync("/api/tenant/logo/color", Ct), withTenantLogo.Logo!.Png);
        Assert.Equal(await spa.Client.GetByteArrayAsync($"/api/locations/{spa.Location.Id}/logo/color", Ct), withLocationLogo.Logo!.Png);
        Assert.Equal(withTenantLogo.Logo.Png, withoutLocation.Logo!.Png);
        Assert.NotEqual(withTenantLogo.Logo.Png, withLocationLogo.Logo.Png);
        Assert.Equal("Day-Spa Wien", withLocationLogo.Logo.AltText);
    }

    [Fact]
    public async Task Mail_ohne_hinterlegtes_Logo_bekommt_keines()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);

        var mail = await scope.ServiceProvider.GetRequiredService<MailLogos>()
            .ApplyAsync(new OutgoingMail("eva@example.at", "Ihr Termin", "Text", LocationId: spa.Location.Id), "Day-Spa Wien", Ct);

        Assert.Null(mail.Logo);
    }

    [Fact]
    public async Task Das_Gutschein_PDF_zeigt_das_Logo_nur_wenn_eines_hinterlegt_ist()
    {
        var withLogo = await TestSpa.CreateAsync(fixture, Ct);
        var withoutLogo = await TestSpa.CreateAsync(fixture, Ct);
        await UploadAsync(withLogo.Client, "/api/tenant/logo", Png(800, 200, SKColors.Red));
        var (_, voucherWith) = await VoucherPdfTests.SellVoucherAsync(withLogo);
        var (_, voucherWithout) = await VoucherPdfTests.SellVoucherAsync(withoutLogo);

        var pdfWith = await withLogo.Client.GetByteArrayAsync($"/api/pos/vouchers/{voucherWith.Id}/pdf", Ct);
        var pdfWithout = await withoutLogo.Client.GetByteArrayAsync($"/api/pos/vouchers/{voucherWithout.Id}/pdf", Ct);

        Assert.Equal((1, 0), (ImageCount(pdfWith), ImageCount(pdfWithout)));
    }

    [Fact]
    public async Task Beleg_per_Mail_traegt_im_Kopf_das_Logo_des_Standorts_wie_das_PDF_im_Anhang()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await UploadAsync(spa.Client, "/api/tenant/logo", Png(800, 200, SKColors.Red));
        await UploadAsync(spa.Client, $"/api/locations/{spa.Location.Id}/logo", Png(400, 100, SKColors.Blue));
        var receipt = await ReceiptPdfTests.SellTeaAsync(spa);
        var to = $"anna-{Guid.NewGuid():N}@example.at";

        var response = await spa.Client.PostAsJsonAsync($"/api/pos/receipts/{receipt.Id}/send", new SendDocumentRequest(to), TestSpa.Json, Ct);

        response.EnsureSuccessStatusCode();
        var mail = await fixture.Mailbox.WaitForAsync(to, m => m.Attachments is { Count: > 0 }, Ct);
        Assert.Equal(await spa.Client.GetByteArrayAsync($"/api/locations/{spa.Location.Id}/logo/color", Ct), mail.Logo!.Png);
        Assert.NotEqual(await spa.Client.GetByteArrayAsync("/api/tenant/logo/color", Ct), mail.Logo.Png);
    }

    [Fact]
    public async Task Gutschein_per_Mail_traegt_im_Kopf_das_Logo_des_Standorts()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await UploadAsync(spa.Client, "/api/tenant/logo", Png(800, 200, SKColors.Red));
        await UploadAsync(spa.Client, $"/api/locations/{spa.Location.Id}/logo", Png(400, 100, SKColors.Blue));
        var (_, voucher) = await VoucherPdfTests.SellVoucherAsync(spa);
        var to = $"anna-{Guid.NewGuid():N}@example.at";

        var response = await spa.Client.PostAsJsonAsync($"/api/pos/vouchers/{voucher.Id}/send", new SendDocumentRequest(to), TestSpa.Json, Ct);

        response.EnsureSuccessStatusCode();
        var mail = await fixture.Mailbox.WaitForAsync(to, m => m.Attachments is { Count: > 0 }, Ct);
        Assert.Equal(await spa.Client.GetByteArrayAsync($"/api/locations/{spa.Location.Id}/logo/color", Ct), mail.Logo!.Png);
    }
}
