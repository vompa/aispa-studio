using System.IO.Compression;
using Microsoft.AspNetCore.ResponseCompression;

namespace AispaStudio.Api.System;

/// <summary>
/// Brotli oder Gzip für gelesene JSON-Antworten (ADR 0124). Antworten mit Geheimnissen bleiben wegen BREACH unkomprimiert. Die Middleware
/// läuft für sie gar nicht: <c>HttpsCompressionMode</c> reicht nicht, weil die API hinter Router oder Proxy oft http sieht.
/// </summary>
internal static class JsonResponseCompression
{
    /// <summary>Anmeldung und Kundenbereich (Links mit Token, Zahlungsadressen, Gutscheincodes) als Ganzes.</summary>
    private static readonly PathString[] UncompressedAreas = ["/api/auth", "/api/online"];

    public static IServiceCollection AddJsonResponseCompression(this IServiceCollection services)
    {
        services.AddResponseCompression(o =>
        {
            o.EnableForHttps = true;
            o.MimeTypes = ["application/json", "application/problem+json"];
            o.Providers.Add<BrotliCompressionProvider>();
            o.Providers.Add<GzipCompressionProvider>();
        });
        services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Optimal);
        services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Optimal);
        return services;
    }

    public static IApplicationBuilder UseJsonResponseCompression(this IApplicationBuilder app) =>
        app.UseWhen(MayCompress, branch => branch.UseResponseCompression());

    /// <summary>Für GET-Endpunkte, deren Antwort ein Geheimnis trägt, z. B. einen einlösbaren Gutscheincode.</summary>
    public static TBuilder WithoutResponseCompression<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(new Uncompressed());

    // Andere Methoden geben teils frisch erzeugte Tokens aus und bleiben deshalb immer unkomprimiert.
    private static bool MayCompress(HttpContext context)
    {
        var path = context.Request.Path;
        return HttpMethods.IsGet(context.Request.Method)
            && path.StartsWithSegments("/api")
            && !UncompressedAreas.Any(area => path.StartsWithSegments(area))
            && context.GetEndpoint()?.Metadata.GetMetadata<Uncompressed>() is null;
    }

    private sealed class Uncompressed;
}
