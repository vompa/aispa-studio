using System.Collections.Concurrent;
using System.IO.Compression;
using System.Reflection;
using AispaStudio.Api.Online;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace AispaStudio.Api.System;

/// <summary>
/// Komprimiert JSON-Antworten der Team-API mit Brotli oder gzip (ADR 0113, Punkt 3). Die Komprimierung liegt in der API und nicht im Proxy,
/// damit sie auch im Einzelplatz und auf Azure Container Apps wirkt.
/// <para>
/// Unter HTTPS ist Komprimieren nur unbedenklich, wenn eine Antwort kein Geheimnis neben einer Eingabe trägt, die ein Angreifer bestimmt (BREACH).
/// Deshalb nur die Team-API, deren Anmelde-Cookie <c>SameSite=Strict</c> ist, und nur Anfragen ohne <c>Sec-Fetch-Site</c> (Windows-App) oder
/// von derselben Herkunft: Eine Seite unter derselben Hauptdomain (z. B. <c>www.mein-spa.at</c> neben <c>buchen.mein-spa.at</c>) bekäme sonst
/// trotz <c>Strict</c> das Cookie mitgeschickt.
/// </para>
/// <para>
/// Nie komprimiert: Anmeldung (<c>/api/auth</c>), Anzeigen (<c>/api/display</c>), Kundenbereich, Webhooks, Betreiber, Endpunkte mit
/// <see cref="OnlineSetup.SensitiveRateLimit"/> oder <see cref="WithoutCompression{TBuilder}"/>, Endpunkte, deren Antworttyp ein mit
/// <see cref="SecretInBodyAttribute"/> gekennzeichneter Typ ist oder enthält, und Endpunkte ohne bekannten Antworttyp.
/// </para>
/// </summary>
internal static class ApiCompression
{
    private static readonly PathString Api = "/api";
    private static readonly PathString[] Excluded = ["/api/auth", "/api/display", "/api/online", "/api/hooks", "/api/operator"];

    /// <summary>Werte von <c>Sec-Fetch-Site</c>, die keine fremde Seite auslösen kann: Aufruf aus derselben Herkunft oder vom Menschen selbst.</summary>
    private static readonly string[] OwnSites = ["same-origin", "none"];

    private static readonly ConcurrentDictionary<Endpoint, bool> EndpointDecisions = new();

    /// <summary>Kennzeichnung eines Endpunkts, dessen Antwort ein Geheimnis trägt, das kein Vertragstyp ausweist.</summary>
    public sealed class NoCompressionMetadata;

    /// <summary>Antwort trägt ein Geheimnis außerhalb eines Vertragstyps und wird nie komprimiert (ADR 0113).</summary>
    public static TBuilder WithoutCompression<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(new NoCompressionMetadata());

    public static IServiceCollection AddApiCompression(this IServiceCollection services)
    {
        services.AddResponseCompression(o =>
        {
            o.EnableForHttps = true;
            o.MimeTypes = ["application/json", "application/problem+json"];
            o.Providers.Add<BrotliCompressionProvider>();
            o.Providers.Add<GzipCompressionProvider>();
        });
        services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
        services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
        services.Replace(ServiceDescriptor.Singleton<IResponseCompressionProvider, TeamApiCompressionProvider>());
        return services;
    }

    /// <summary>
    /// Darf die Antwort auf diese Anfrage komprimiert werden? Der Pfad ist hier schon ohne Version (<see cref="ApiVersion"/> schreibt vor der
    /// Pipeline um). Den Inhaltstyp prüft danach die Middleware selbst. Ohne Endpunkt (kein Treffer, Fehlerseite) gilt nur der Pfad.
    /// </summary>
    public static bool Allows(PathString path, Endpoint? endpoint, string? fetchSite)
    {
        if (!path.StartsWithSegments(Api) || Excluded.Any(p => path.StartsWithSegments(p)))
        {
            return false;
        }

        if (!string.IsNullOrEmpty(fetchSite) && !OwnSites.Contains(fetchSite, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        return endpoint is null || EndpointDecisions.GetOrAdd(endpoint, AllowsEndpoint);
    }

    /// <summary>Ein Endpunkt ist komprimierbar, wenn er einen bekannten Antworttyp ohne Geheimnis hat und keine Ausnahme trägt.</summary>
    internal static bool AllowsEndpoint(Endpoint endpoint)
    {
        if (endpoint.Metadata.GetMetadata<NoCompressionMetadata>() is not null
            || endpoint.Metadata.GetOrderedMetadata<EnableRateLimitingAttribute>().Any(a => a.PolicyName == OnlineSetup.SensitiveRateLimit))
        {
            return false;
        }

        var bodies = endpoint.Metadata.GetOrderedMetadata<IProducesResponseTypeMetadata>()
            .Where(m => m.StatusCode is >= 200 and < 300 && m.Type is { } type && type != typeof(void))
            .Select(m => m.Type!)
            .ToList();
        return bodies.Count > 0 && !bodies.Any(SecretBodies.Carries);
    }

    private sealed class TeamApiCompressionProvider(IServiceProvider services, IOptions<ResponseCompressionOptions> options)
        : ResponseCompressionProvider(services, options)
    {
        public override bool ShouldCompressResponse(HttpContext context) =>
            Allows(context.Request.Path, context.GetEndpoint(), context.Request.Headers["Sec-Fetch-Site"].ToString())
            && base.ShouldCompressResponse(context);
    }
}

/// <summary>Findet <see cref="SecretInBodyAttribute"/> in einem Antworttyp, auch in Eigenschaften, Listen und generischen Argumenten.</summary>
internal static class SecretBodies
{
    private static readonly ConcurrentDictionary<Type, bool> Known = new();

    public static bool Carries(Type type) => Known.GetOrAdd(type, t => Search(t, []));

    private static bool Search(Type type, HashSet<Type> visited)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (!visited.Add(type))
        {
            return false;
        }

        if (type.GetCustomAttribute<SecretInBodyAttribute>() is not null)
        {
            return true;
        }

        if (type.IsArray && Search(type.GetElementType()!, visited))
        {
            return true;
        }

        if (type.IsGenericType && type.GetGenericArguments().Any(a => Search(a, visited)))
        {
            return true;
        }

        // Typen des Frameworks tragen kein Geheimnis aus dem Vertrag; ihre Eigenschaften zu durchsuchen kostet nur Zeit.
        if (type.IsPrimitive || type.IsEnum || type.Namespace?.StartsWith("System", StringComparison.Ordinal) == true)
        {
            return false;
        }

        return type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.GetIndexParameters().Length == 0)
            .Any(p => Search(p.PropertyType, visited));
    }
}
