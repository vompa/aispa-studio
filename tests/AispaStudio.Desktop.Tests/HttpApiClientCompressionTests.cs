using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;
using AispaStudio.Contracts;

namespace AispaStudio.Desktop.Tests;

/// <summary>Die App fragt komprimierte Antworten an und liest sie (ADR 0124). Geprüft am Standard-Handler, ohne eingeschobenen.</summary>
public sealed class HttpApiClientCompressionTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Der_Client_sendet_Accept_Encoding_und_liest_eine_Brotli_Antwort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var address = new Uri($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/");
        var served = ServeBrotliAsync(listener, """{"url":"https://team.example"}""");

        var api = new HttpApiClient(address, new MemorySessionStore());
        var result = await api.GetAsync<TeamWebInfo>("api/system/team-web", Ct);

        Assert.Contains("br", await served, StringComparison.Ordinal);
        Assert.Equal("https://team.example", result.Value?.Url);
    }

    /// <summary>Beantwortet eine Anfrage und liefert ihren Accept-Encoding-Kopf, leer ohne Kopf.</summary>
    private static async Task<string> ServeBrotliAsync(TcpListener listener, string json)
    {
        using var connection = await listener.AcceptTcpClientAsync(Ct);
        var stream = connection.GetStream();
        var accepted = "";
        using (var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true))
        {
            while (await reader.ReadLineAsync(Ct) is { Length: > 0 } line)
            {
                if (line.StartsWith("Accept-Encoding:", StringComparison.OrdinalIgnoreCase))
                {
                    accepted = line;
                }
            }
        }

        using var body = new MemoryStream();
        await using (var brotli = new BrotliStream(body, CompressionLevel.Fastest, leaveOpen: true))
        {
            await brotli.WriteAsync(Encoding.UTF8.GetBytes(json), Ct);
        }

        var head = $"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Encoding: br\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(head), Ct);
        await stream.WriteAsync(body.ToArray(), Ct);
        return accepted;
    }
}
