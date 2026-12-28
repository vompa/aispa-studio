namespace AispaStudio.Api.Access;

/// <summary>
/// Für anonyme Endpunkte, die ein Anmelde-Cookie setzen: Eine fremde Seite darf niemanden in ein Konto anmelden. Windows-App und
/// andere Programme schicken keinen der beiden Köpfe und kommen durch. Nicht für die Rückkehr von Google und Apple.
/// </summary>
internal static class SameOrigin
{
    public static TBuilder RequireSameOrigin<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter(async (context, next) => IsForeign(context.HttpContext.Request)
            ? TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Anfrage von einer fremden Seite.")
            : await next(context));

    private static bool IsForeign(HttpRequest request)
    {
        var site = request.Headers["Sec-Fetch-Site"].ToString();
        if (site.Length > 0)
        {
            return site is not ("same-origin" or "none");
        }

        var origin = request.Headers.Origin.ToString();
        return origin.Length > 0
            && !(Uri.TryCreate(origin, UriKind.Absolute, out var uri) && uri.Authority.Equals(request.Host.Value, StringComparison.OrdinalIgnoreCase));
    }
}
