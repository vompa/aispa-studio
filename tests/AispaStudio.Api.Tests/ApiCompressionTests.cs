using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using AispaStudio.Api.System;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>JSON der Team-API kommt komprimiert, Antworten mit Geheimnis nie (ADR 0113, Punkt 3).</summary>
public sealed partial class ApiCompressionTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    /// Eigenschaften, deren Name nach Geheimnis klingt, die aber keines tragen. Jede neue Fundstelle braucht <see cref="SecretInBodyAttribute"/>
    /// am Typ oder hier einen Grund; die Liste darf nur kürzer werden.
    /// </summary>
    private static readonly Dictionary<string, string> NotSecret = new(StringComparer.Ordinal)
    {
        ["PaymentAccountDto.WebhookUrl"] = "öffentliche Adresse des eigenen Webhooks",
        ["TeamWebInfo.Url"] = "Adresse der Team-Seiten im Netz des Spa",
        ["EmbeddingSettings.BookingUrl"] = "öffentliche Buchungsseite",
        ["SubscriptionSource.Url"] = "öffentliche Feiertagsquelle",
        ["RegisterCompliance.ExportPath"] = "Pfad der API für den Export, ohne Schlüssel; der Abruf braucht die Anmeldung",
    };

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

    [Theory]
    [InlineData("/api/v1/auth/me", null)]
    [InlineData("/api/v1/locations", "same-site")]
    [InlineData("/api/v1/locations", "cross-site")]
    public async Task Anmeldung_und_fremde_Seiten_bekommen_nie_komprimiert(string path, string? fetchSite)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("br"));
        if (fetchSite is not null)
        {
            request.Headers.Add("Sec-Fetch-Site", fetchSite);
        }

        using var response = await spa.Client.SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(response.Content.Headers.ContentEncoding);
    }

    [Fact]
    public async Task Kalender_Feed_mit_geheimem_Pfad_kommt_nie_komprimiert()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.PostAsync<CalendarFeedDto>($"/api/locations/{spa.Location.Id}/calendar-feeds",
            new CalendarFeedInput("Treatwell Anna", spa.Anna.Id, BookingChannel.Treatwell), Ct);
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/locations/{spa.Location.Id}/calendar-feeds");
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
    public void Kein_Endpunkt_mit_gekennzeichnetem_Antworttyp_wird_komprimiert()
    {
        var endpoints = Endpoints();
        var secret = endpoints.Where(e => ResponseTypes(e).Any(SecretBodies.Carries)).ToList();

        // Gekennzeichnet sind unter anderem Einladung, Fiskal-Registrierung, Anamnese-Links und Kalender-Feeds.
        Assert.True(secret.Count >= 10, $"Nur {secret.Count} Endpunkte mit Geheimnis gefunden.");
        var compressed = secret.Where(e => ApiCompression.Allows(new PathString(e.RoutePattern.RawText), e, null))
            .Select(e => e.RoutePattern.RawText).ToList();
        Assert.True(compressed.Count == 0, "Würden komprimiert: " + string.Join(", ", compressed));
    }

    [Fact]
    public void Jede_Eigenschaft_mit_Namen_eines_Geheimnisses_ist_gekennzeichnet_oder_begruendet()
    {
        var unmarked = new SortedSet<string>(StringComparer.Ordinal);
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var type in Endpoints().SelectMany(ResponseTypes).SelectMany(Reachable).Distinct())
        {
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                         .Where(p => p.PropertyType == typeof(string) && SecretName().IsMatch(p.Name)))
            {
                var key = $"{type.Name}.{property.Name}";
                if (NotSecret.ContainsKey(key))
                {
                    used.Add(key);
                }
                else if (type.GetCustomAttribute<SecretInBodyAttribute>() is null)
                {
                    unmarked.Add(key);
                }
            }
        }

        Assert.True(unmarked.Count == 0, "Ohne [SecretInBody] und ohne Grund in NotSecret: " + string.Join(", ", unmarked));
        var unused = NotSecret.Keys.Where(k => !used.Contains(k)).ToList();
        Assert.True(unused.Count == 0, "Gründe ohne Fundstelle, bitte aus NotSecret nehmen: " + string.Join(", ", unused));
    }

    [Fact]
    public void Findet_das_Kennzeichen_auch_verschachtelt()
    {
        Assert.True(SecretBodies.Carries(typeof(AnamnesisTabletLink)));
        Assert.True(SecretBodies.Carries(typeof(List<CalendarFeedDto>)));
        Assert.True(SecretBodies.Carries(typeof(Wrapper)));
        Assert.True(SecretBodies.Carries(typeof(InvitationCreated[])));
        Assert.False(SecretBodies.Carries(typeof(LocationDto)));
        Assert.False(SecretBodies.Carries(typeof(Cycle)));
    }

    [Theory]
    [InlineData("/api/customers", null, true)]
    [InlineData("/api/customers", "", true)]
    [InlineData("/api/customers", "same-origin", true)]
    [InlineData("/api/customers", "none", true)]
    [InlineData("/api/customers", "same-site", false)]
    [InlineData("/api/customers", "cross-site", false)]
    [InlineData("/api/auth/me", null, false)]
    [InlineData("/api/display/session", null, false)]
    [InlineData("/api/online/catalog", null, false)]
    [InlineData("/api/hooks/stripe", null, false)]
    [InlineData("/api/operator/tenants", null, false)]
    [InlineData("/hubs/live", null, false)]
    [InlineData("/assets/app.js", null, false)]
    public void Pfad_und_Herkunft_entscheiden(string path, string? fetchSite, bool expected)
    {
        Assert.Equal(expected, ApiCompression.Allows(new PathString(path), null, fetchSite));
    }

    private sealed record Wrapper(IReadOnlyList<Inner> Items);

    private sealed record Inner(AnamnesisPaperSheet? Sheet);

    private sealed record Cycle(string Name, Cycle? Next);

    private List<RouteEndpoint> Endpoints() =>
        fixture.Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToList();

    private static IEnumerable<Type> ResponseTypes(Endpoint endpoint) =>
        endpoint.Metadata.GetOrderedMetadata<IProducesResponseTypeMetadata>()
            .Where(m => m.StatusCode is >= 200 and < 300 && m.Type is { } t && t != typeof(void))
            .Select(m => m.Type!);

    /// <summary>Der Typ selbst und alle Vertragstypen darin (Eigenschaften, Listen, generische Argumente).</summary>
    private static IEnumerable<Type> Reachable(Type root)
    {
        var seen = new HashSet<Type>();
        var queue = new Queue<Type>([root]);
        while (queue.TryDequeue(out var type))
        {
            type = Nullable.GetUnderlyingType(type) ?? type;
            if (!seen.Add(type))
            {
                continue;
            }

            if (type.IsArray)
            {
                queue.Enqueue(type.GetElementType()!);
            }

            foreach (var argument in type.IsGenericType ? type.GetGenericArguments() : [])
            {
                queue.Enqueue(argument);
            }

            if (type.Namespace?.StartsWith("AispaStudio", StringComparison.Ordinal) != true)
            {
                continue;
            }

            yield return type;
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                queue.Enqueue(property.PropertyType);
            }
        }
    }

    [GeneratedRegex("(Token|Secret|Password|Url|Link|Path)$")]
    private static partial Regex SecretName();
}
