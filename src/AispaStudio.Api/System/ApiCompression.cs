using System.IO.Compression;
using AispaStudio.Api.Online;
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
/// Deshalb nur die Team-API, deren Anmelde-Cookie <c>SameSite=Strict</c> ist: Eine fremde Seite kann die Anfragen nicht mit dem Cookie auslösen.
/// Ausgenommen bleiben Anmeldung (<c>/api/auth</c>), Anzeigen-Kopplung (<c>/api/display</c>), Kundenbereich, Webhooks, Betreiber, jeder Endpunkt
/// mit <see cref="OnlineSetup.SensitiveRateLimit"/> und jeder mit <see cref="WithoutCompression{TBuilder}"/>.
/// </para>
/// </summary>
internal static class ApiCompression
{
    /// <summary>Kleiner lohnt sich nicht: Der Kopf der komprimierten Antwort wöge den Gewinn auf.</summary>
    public const int MinimumLength = 1024;

    private static readonly PathString Api = "/api";
    private static readonly PathString[] Excluded = ["/api/auth", "/api/display", "/api/online", "/api/hooks", "/api/operator"];

    /// <summary>Kennzeichnung eines Endpunkts, dessen Antwort ein Geheimnis trägt (Token, Schlüssel, Einmal-Code).</summary>
    public sealed class NoCompressionMetadata;

    /// <summary>Antwort trägt ein Geheimnis (Token, Schlüssel, Einmal-Code) und wird nie komprimiert (ADR 0113).</summary>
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
    /// Pipeline um). Den Inhaltstyp prüft danach die Middleware selbst.
    /// </summary>
    public static bool Allows(PathString path, Endpoint? endpoint, long? contentLength)
    {
        if (!path.StartsWithSegments(Api) || Excluded.Any(p => path.StartsWithSegments(p)))
        {
            return false;
        }

        if (contentLength is < MinimumLength)
        {
            return false;
        }

        return endpoint is null
            || (endpoint.Metadata.GetMetadata<NoCompressionMetadata>() is null
                && endpoint.Metadata.GetOrderedMetadata<EnableRateLimitingAttribute>().All(a => a.PolicyName != OnlineSetup.SensitiveRateLimit));
    }

    private sealed class TeamApiCompressionProvider(IServiceProvider services, IOptions<ResponseCompressionOptions> options)
        : ResponseCompressionProvider(services, options)
    {
        public override bool ShouldCompressResponse(HttpContext context) =>
            Allows(context.Request.Path, context.GetEndpoint(), context.Response.ContentLength) && base.ShouldCompressResponse(context);
    }
}
