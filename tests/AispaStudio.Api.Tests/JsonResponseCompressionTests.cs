using System.IO.Compression;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AispaStudio.Api.Tests;

/// <summary>Kompression der JSON-Antworten und ihre Ausnahmen für Antworten mit Geheimnissen (ADR 0124).</summary>
public sealed class JsonResponseCompressionTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private const string Id = "0198f1a0-0000-7000-8000-000000000001";

    [Fact]
    public async Task Eine_Json_Antwort_kommt_als_Brotli_oder_Gzip_und_entpackt_unveraendert()
    {
        using var client = Client("http");
        var plain = await SendAsync(client, HttpMethod.Get, "/api/system/status", null);
        Assert.Empty(plain.Encoding);
        Assert.NotEmpty(plain.Body);

        var brotli = await SendAsync(client, HttpMethod.Get, "/api/system/status", "gzip, br");
        Assert.Equal(["br"], brotli.Encoding);
        Assert.Equal(Fields(plain.Body), Fields(await UnpackAsync(new BrotliStream(new MemoryStream(brotli.Body), CompressionMode.Decompress))));

        var gzip = await SendAsync(client, HttpMethod.Get, "/api/system/status", "gzip");
        Assert.Equal(["gzip"], gzip.Encoding);
        Assert.Equal(Fields(plain.Body), Fields(await UnpackAsync(new GZipStream(new MemoryStream(gzip.Body), CompressionMode.Decompress))));
    }

    [Theory]
    [InlineData("http")]
    [InlineData("https")]
    public async Task Auch_eine_Fehlermeldung_als_problem_json_wird_komprimiert(string scheme)
    {
        using var client = Client(scheme);

        var response = await SendAsync(client, HttpMethod.Get, "/api/v1/customers", "br");

        Assert.Equal("application/problem+json", response.MediaType);
        Assert.Equal(["br"], response.Encoding);
    }

    // Ohne Anmeldung antworten die Endpunkte mit JSON oder problem+json; die Ausnahme hängt am Endpunkt, nicht am Inhalt.
    [Theory]
    [InlineData("GET", "/api/v1/auth/me")]
    [InlineData("GET", "/api/online/me/appointments")]
    [InlineData("GET", "/api/v1/calendar-subscriptions")]
    [InlineData("GET", "/api/v1/pos/vouchers/ABC123")]
    [InlineData("GET", "/api/v1/pos/vouchers/search?q=abc")]
    [InlineData("GET", "/api/v1/pos/vouchers/" + Id + "/send")]
    [InlineData("GET", "/api/v1/pos/receipts/" + Id)]
    [InlineData("GET", "/api/v1/pos/registers/" + Id + "/receipts")]
    [InlineData("GET", "/api/v1/pos/customers/" + Id + "/packages")]
    [InlineData("GET", "/api/v1/tenant/payments")]
    [InlineData("GET", "/api/v1/customers/" + Id + "/export")]
    [InlineData("GET", "/api/v1/locations/" + Id + "/calendar-feeds")]
    [InlineData("GET", "/api/v1/pos/registers/" + Id + "/fiscal-registration")]
    [InlineData("GET", "/API/V1/pos/registers/" + Id + "/FISCAL-REGISTRATION/")]
    [InlineData("POST", "/api/v1/customers")]
    public async Task Antworten_mit_Geheimnissen_bleiben_ueber_http_und_https_unkomprimiert(string method, string path)
    {
        foreach (var scheme in new[] { "http", "https" })
        {
            using var client = Client(scheme);

            var response = await SendAsync(client, new HttpMethod(method), path, "br, gzip");

            Assert.True(response.MediaType is "application/json" or "application/problem+json", $"{scheme} {path}: {response.Status} {response.MediaType}");
            Assert.True(response.Encoding.Length == 0, $"{scheme} {path} kam komprimiert");
        }
    }

    private HttpClient Client(string scheme) =>
        fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri($"{scheme}://localhost"), AllowAutoRedirect = false });

    private static async Task<(HttpStatusCode Status, string? MediaType, string[] Encoding, byte[] Body)> SendAsync(
        HttpClient client, HttpMethod method, string path, string? acceptEncoding)
    {
        using var request = new HttpRequestMessage(method, path);
        if (method == HttpMethod.Post)
        {
            request.Content = new StringContent("{}", global::System.Text.Encoding.UTF8, "application/json");
        }

        if (acceptEncoding is not null)
        {
            request.Headers.Add("Accept-Encoding", acceptEncoding);
        }

        using var response = await client.SendAsync(request, Ct);
        return (response.StatusCode, response.Content.Headers.ContentType?.MediaType, [.. response.Content.Headers.ContentEncoding], await response.Content.ReadAsByteArrayAsync(Ct));
    }

    // Die Antwort trägt die Uhrzeit, deshalb zählen die Felder und nicht die Bytes.
    private static string[] Fields(byte[] json)
    {
        using var document = JsonDocument.Parse(json);
        return [.. document.RootElement.EnumerateObject().Select(p => p.Name)];
    }

    private static async Task<byte[]> UnpackAsync(Stream compressed)
    {
        await using (compressed)
        {
            using var plain = new MemoryStream();
            await compressed.CopyToAsync(plain, Ct);
            return plain.ToArray();
        }
    }
}
