using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using AispaStudio.Api.System;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>JSON der Team-API kommt komprimiert, Antworten mit Geheimnis nie (ADR 0113, Punkt 3).</summary>
public sealed class ApiCompressionTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Antworttypen mit Token, Schlüssel oder Einmal-Code im Rumpf.</summary>
    private static readonly Type[] SecretResponses =
    [
        typeof(DisplayPairingStart), typeof(InvitationCreated), typeof(DeviceCode), typeof(FiscalRegistrationDto),
        typeof(VoucherOrderStarted), typeof(WaitlistConfirmation), typeof(OnlineBookingConfirmation),
    ];

    /// <summary>Endpunkte mit Geheimnis im Rumpf, die ihren Antworttyp nicht im Dokument nennen.</summary>
    private static readonly string[] SecretEndpointNames = ["CreateInvitation", "GetFiscalRegistration", "StartDisplayPairing"];

    [Theory]
    [InlineData("br")]
    [InlineData("gzip")]
    public async Task Liste_der_Team_API_kommt_komprimiert(string encoding)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/locations");
        request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue(encoding));

        using var response = await spa.Client.SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([encoding], response.Content.Headers.ContentEncoding);
        Assert.Contains("Accept-Encoding", response.Headers.Vary);
        await using var body = await response.Content.ReadAsStreamAsync(Ct);
        await using Stream unpacked = encoding == "br" ? new BrotliStream(body, CompressionMode.Decompress) : new GZipStream(body, CompressionMode.Decompress);
        var locations = await JsonSerializer.DeserializeAsync<List<LocationDto>>(unpacked, TestSpa.Json, Ct);
        Assert.Contains(locations!, l => l.Id == spa.Location.Id);
    }

    [Fact]
    public async Task Anmeldung_kommt_nie_komprimiert()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("br"));

        using var response = await spa.Client.SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(response.Content.Headers.ContentEncoding);
    }

    [Fact]
    public async Task Ohne_Accept_Encoding_kommt_die_Antwort_unkomprimiert()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        using var response = await spa.Client.GetAsync("/api/v1/locations", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(response.Content.Headers.ContentEncoding);
    }

    [Fact]
    public void Kein_Endpunkt_mit_Geheimnis_im_Rumpf_wird_komprimiert()
    {
        var endpoints = fixture.Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToList();
        var secret = endpoints
            .Where(e => e.Metadata.GetOrderedMetadata<IProducesResponseTypeMetadata>().Any(m => m.Type is { } t && SecretResponses.Contains(t))
                || e.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName is { } name && SecretEndpointNames.Contains(name))
            .ToList();

        var names = secret.Select(e => e.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName).ToHashSet();
        Assert.All(SecretEndpointNames, n => Assert.Contains(n, names));
        Assert.True(secret.Count >= SecretEndpointNames.Length + 3, $"Nur {secret.Count} Endpunkte mit Geheimnis gefunden.");
        var compressed = secret.Where(e => ApiCompression.Allows(new PathString(e.RoutePattern.RawText), e, null))
            .Select(e => e.RoutePattern.RawText).ToList();
        Assert.True(compressed.Count == 0, "Würden komprimiert: " + string.Join(", ", compressed));
    }

    [Theory]
    [InlineData("/api/customers", null, true)]
    [InlineData("/api/customers", 200L, false)]
    [InlineData("/api/customers", 4000L, true)]
    [InlineData("/api/auth/me", null, false)]
    [InlineData("/api/display/session", null, false)]
    [InlineData("/api/online/catalog", null, false)]
    [InlineData("/api/hooks/stripe", null, false)]
    [InlineData("/api/operator/tenants", null, false)]
    [InlineData("/hubs/live", null, false)]
    [InlineData("/assets/app.js", null, false)]
    public void Pfad_und_Groesse_entscheiden(string path, long? length, bool expected)
    {
        Assert.Equal(expected, ApiCompression.Allows(new PathString(path), null, length));
    }
}
