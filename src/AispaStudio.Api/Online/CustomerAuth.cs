using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AispaStudio.Api.Online;

/// <summary>
/// Anmeldung im Kundenbereich: ohne Passwort per Einmal-Code an die E-Mail-Adresse, per Passkey oder mit Google bzw. Apple.
/// Eigenes Cookie und eigene Kontentabelle: Ein Kundenkonto öffnet keinen Endpunkt der Rezeption, denn deren Endpunkte prüfen
/// nur das Cookie des Teams (Standardschema).
/// </summary>
internal static class CustomerAuth
{
    public const string Scheme = "Customer";
    public const string ExternalScheme = "Customer.External";
    public const string Policy = "Customer";
    public const string GoogleScheme = "Google";
    public const string AppleScheme = "Apple";
    public const string LinkAccountItem = "aispa.link.account";
    public const string LinkStampItem = "aispa.link.stamp";

    /// <summary>
    /// Anmeldeseite mit dem Ergebnis der Rückkehr von Google oder Apple (<c>?anmeldung=…</c>). Das Spa aus dem Rückkehrziel
    /// (<c>?spa=…</c>) bleibt in der Adresse.
    /// </summary>
    public static string SignInPageUrl(string result, string? returnUrl = null) => PageUrl("anmeldung", result, returnUrl, "#/anmelden");

    /// <summary>Konto („Meine Termine“) mit dem Ergebnis des Verbindens (<c>?verknuepfung=…</c>).</summary>
    public static string AccountPageUrl(string result, string? returnUrl = null) => PageUrl("verknuepfung", result, returnUrl, "#/termine");

    private static string PageUrl(string name, string result, string? returnUrl, string route)
    {
        var spa = QueryValue(returnUrl, "spa");
        return $"/buchen/?{name}={result}{(spa is null ? "" : $"&spa={Uri.EscapeDataString(spa)}")}{route}";
    }

    private static string? QueryValue(string? url, string name)
    {
        var path = url?.Split('#')[0];
        var start = path?.IndexOf('?', StringComparison.Ordinal) ?? -1;
        return start >= 0 && QueryHelpers.ParseQuery(path![start..]).TryGetValue(name, out var value) ? value.ToString() : null;
    }

    public static IServiceCollection AddCustomerAuth(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(OnlineBookingOptions.Section).Get<OnlineBookingOptions>() ?? new();

        var auth = services.AddAuthentication()
            .AddCookie(Scheme, o =>
            {
                o.Cookie.Name = "aispa.kunde";
                // Lax statt Strict: nach der Rückkehr von Google/Apple muss das Cookie beim ersten Seitenaufruf mitgehen.
                o.Cookie.SameSite = SameSiteMode.Lax;
                o.Cookie.HttpOnly = true;
                o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                o.ExpireTimeSpan = TimeSpan.FromDays(30);
                o.SlidingExpiration = true;
                // Nach dem Lösen einer Anmeldung enden die anderen Sitzungen: Der Stempel im Cookie muss noch stimmen.
                o.Events.OnValidatePrincipal = async ctx =>
                {
                    if (!await IsCurrentAsync(ctx.HttpContext, ctx.Principal!))
                    {
                        ctx.RejectPrincipal();
                    }
                };
                o.Events.OnCheckSlidingExpiration = async ctx =>
                    ctx.ShouldRenew = ctx.ShouldRenew && await IsCurrentAsync(ctx.HttpContext, ctx.Principal!);
                o.Events.OnRedirectToLogin = ctx =>
                {
                    ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
                o.Events.OnRedirectToAccessDenied = ctx =>
                {
                    ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                };
            })
            .AddCookie(ExternalScheme, o =>
            {
                o.Cookie.Name = "aispa.kunde.extern";
                o.Cookie.SameSite = SameSiteMode.Lax;
                // Zwischenstand bis zur Bestätigung per Code: läuft fest nach zehn Minuten ab.
                o.ExpireTimeSpan = ExternalSignInTickets.Lifetime;
                o.SlidingExpiration = false;
            });

        if (options.Google.IsConfigured)
        {
            auth.AddGoogle(GoogleScheme, o =>
            {
                o.SignInScheme = ExternalScheme;
                o.ClientId = options.Google.ClientId!;
                o.ClientSecret = options.Google.ClientSecret!;
                o.CallbackPath = "/api/online/auth/external/google-callback";
                o.BackchannelTimeout = BackchannelTimeout;
                o.Events.OnRemoteFailure = ReturnToSignInPageAsync;
                o.Events.OnTicketReceived = IssueTicketAsync;
            });
        }

        if (options.Apple.IsConfigured)
        {
            auth.AddApple(AppleScheme, o =>
            {
                o.SignInScheme = ExternalScheme;
                o.ClientId = options.Apple.ClientId!;
                o.TeamId = options.Apple.TeamId!;
                o.KeyId = options.Apple.KeyId!;
                o.CallbackPath = "/api/online/auth/external/apple-callback";
                o.BackchannelTimeout = BackchannelTimeout;
                o.Events.OnRemoteFailure = ReturnToSignInPageAsync;
                o.Events.OnTicketReceived = IssueTicketAsync;
                o.GenerateClientSecret = true;
                o.PrivateKey = (keyId, _) => Task.FromResult(options.Apple.PrivateKey!.AsMemory());
            });
        }

        services.AddAuthorizationBuilder()
            .AddPolicy(Policy, p => p.AddAuthenticationSchemes(Scheme).RequireAuthenticatedUser());

        // Zweite Identity für Kundenkonten, registriert nach der des Teams. Keine Standard-Token-Anbieter, die gehören dem Team.
        services.AddIdentityCore<CustomerAccount>()
            .AddEntityFrameworkStores<OnlineDbContext>()
            .AddSignInManager<CustomerSignInManager>();

        // AddSignInManager registriert die Prüfer des Sicherheitsstempels ohne Typparameter im Dienstnamen und würde damit die
        // des Teams ersetzen. Das Kunden-Cookie nutzt sie nicht, also wieder entfernen.
        foreach (var descriptor in services.Where(d =>
                     d.ServiceType == typeof(ISecurityStampValidator) || d.ServiceType == typeof(ITwoFactorSecurityStampValidator))
                 .Where(d => d.ImplementationType?.GenericTypeArguments.Contains(typeof(CustomerAccount)) == true)
                 .ToList())
        {
            services.Remove(descriptor);
        }

        return services;
    }

    /// <summary>Der Gast wartet im Browser auf die Antwort des Anbieters.</summary>
    private static readonly TimeSpan BackchannelTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Abbruch oder Fehler beim Anbieter: zurück zur Anmeldeseite statt Fehlerseite.</summary>
    private static Task ReturnToSignInPageAsync(RemoteFailureContext context)
    {
        LogFailure(context);
        var returnUrl = QueryValue(context.Properties?.RedirectUri, "returnUrl");
        context.Response.Redirect(context.Properties?.Items.ContainsKey(LinkAccountItem) == true
            ? AccountPageUrl(IsCancelled(context) ? "abgebrochen" : "fehlgeschlagen", returnUrl)
            : SignInPageUrl("fehlgeschlagen", returnUrl));
        context.HandleResponse();
        return Task.CompletedTask;
    }

    /// <summary>Ein Ausfall beim Anbieter (z. B. abgelaufenes Geheimnis) muss im Protokoll stehen; ein Abbruch durch den Gast ist keiner.</summary>
    private static void LogFailure(RemoteFailureContext context)
    {
        var logger = context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(CustomerAuth).FullName!);
        var level = IsCancelled(context) ? LogLevel.Information : LogLevel.Warning;
        if (logger.IsEnabled(level))
        {
            var scheme = context.Scheme.Name;
            var type = context.Failure?.GetType().Name;
            // Nie die Meldung selbst: Sie enthält Text aus der Antwort des Anbieters bzw. aus der Adresse der Rückkehr.
            var code = ShortCode(context.Failure?.Data["error"] as string);
            logger.Log(level, "Anmeldung über {Scheme} nicht abgeschlossen: {FailureType} {ErrorCode}", scheme, type, code);
        }
    }

    private static bool IsCancelled(RemoteFailureContext context) =>
        context.Failure?.Data["error"] is "access_denied" or "user_cancelled_authorize";

    private static async Task<bool> IsCurrentAsync(HttpContext http, ClaimsPrincipal principal)
    {
        var id = AccountId(principal);
        var claim = http.RequestServices.GetRequiredService<IOptions<IdentityOptions>>().Value.ClaimsIdentity.SecurityStampClaimType;
        var stamp = principal.FindFirstValue(claim);
        return id is not null && await http.RequestServices.GetRequiredService<OnlineDbContext>().Users
            .AnyAsync(u => u.Id == id && u.SecurityStamp == stamp, http.RequestAborted);
    }

    /// <summary>Ein Fehlerkürzel wie <c>invalid_client</c>; alles andere kann von außen stammen und bleibt draußen.</summary>
    private static string? ShortCode(string? error) =>
        error is { Length: > 0 and <= 40 } && error.All(c => char.IsAsciiLetter(c) || c == '_') ? error : null;

    private static Task IssueTicketAsync(TicketReceivedContext context) =>
        context.HttpContext.RequestServices.GetRequiredService<ExternalSignInTickets>()
            .IssueAsync(context.Properties!, awaitsCode: false, context.HttpContext.RequestAborted);

    public static Guid? AccountId(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    /// <summary>Kundenkonto aus dem Cookie lesen, auch auf Endpunkten, die ohne Anmeldung funktionieren (z. B. Buchen).</summary>
    public static async Task<Guid?> TryGetAccountIdAsync(HttpContext context)
    {
        var result = await context.AuthenticateAsync(Scheme);
        return result.Succeeded ? AccountId(result.Principal) : null;
    }

    public static IReadOnlyList<string> ExternalProviders(OnlineBookingOptions options) =>
        [.. new[] { (GoogleScheme, options.Google.IsConfigured), (AppleScheme, options.Apple.IsConfigured) }
            .Where(p => p.Item2).Select(p => p.Item1)];
}

/// <summary>SignInManager für Kundenkonten: meldet mit dem Kunden-Cookie an statt mit dem des Teams.</summary>
internal sealed class CustomerSignInManager : SignInManager<CustomerAccount>
{
    public CustomerSignInManager(
        UserManager<CustomerAccount> userManager,
        IHttpContextAccessor contextAccessor,
        IUserClaimsPrincipalFactory<CustomerAccount> claimsFactory,
        IOptions<IdentityOptions> optionsAccessor,
        ILogger<SignInManager<CustomerAccount>> logger,
        IAuthenticationSchemeProvider schemes,
        IUserConfirmation<CustomerAccount> confirmation)
        : base(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes, confirmation)
    {
        AuthenticationScheme = CustomerAuth.Scheme;
    }

    public override async Task SignOutAsync()
    {
        await Context.SignOutAsync(CustomerAuth.Scheme);
        await Context.SignOutAsync(CustomerAuth.ExternalScheme);
    }
}

internal static class CustomerPolicyExtensions
{
    public static TBuilder RequireCustomer<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder => builder.RequireAuthorization(CustomerAuth.Policy);
}
