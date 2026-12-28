using System.Security.Claims;
using AispaStudio.Api.Access;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace AispaStudio.Api.Online;

/// <summary>Anmeldung im Kundenbereich ohne Passwort: Einmal-Code per Mail, Passkey, Google oder Apple.</summary>
internal static class CustomerAuthEndpoints
{
    public static IEndpointRouteBuilder MapCustomerAuthEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/online/auth").WithTags("Kundenbereich: Anmeldung")
            .RequireRateLimiting(OnlineSetup.SensitiveRateLimit);

        group.MapGet("/providers", (IOptions<OnlineBookingOptions> options) =>
                new CustomerSignInProviders(CustomerAuth.ExternalProviders(options.Value)))
            .RequireRateLimiting(OnlineSetup.PublicRateLimit)
            .WithName("ListCustomerSignInProviders")
            .WithSummary("Eingerichtete Anmeldungen über Google oder Apple.");

        group.MapPost("/code", RequestCodeAsync)
            .WithName("RequestCustomerSignInCode")
            .WithSummary("Schickt einen sechsstelligen Anmeldecode per Mail. Antwortet immer gleich, ob es die Adresse gibt oder nicht; 409 ohne Mailversand.");

        group.MapPost("/code/verify", VerifyCodeAsync)
            .RequireSameOrigin()
            .WithName("VerifyCustomerSignInCode")
            .WithSummary("Meldet mit dem Code an; beim ersten Mal entsteht dabei das Kundenkonto.");

        group.MapPost("/passkey/request-options", async (CustomerSignInManager signIn) =>
                TypedResults.Text(await signIn.MakePasskeyRequestOptionsAsync(user: null), "application/json"))
            // Der Vorschlag im Mailfeld ruft das bei jedem Öffnen ab: Es gibt nur eine Zufallsaufgabe aus und darf den Gästen im
            // selben WLAN nicht das knappe Kontingent für den Code wegnehmen.
            .RequireRateLimiting(OnlineSetup.PublicRateLimit)
            .WithName("GetCustomerPasskeyRequestOptions")
            .WithSummary("Optionen für navigator.credentials.get() im Kundenbereich.");

        group.MapPost("/passkey/login", async Task<Results<Ok<CustomerSession>, UnauthorizedHttpResult>> (
                PasskeyCredential credential, HttpContext http, CustomerSignInManager signIn, CustomerAccounts accounts,
                ExternalSignInTickets tickets, CancellationToken ct) =>
            {
                try
                {
                    var assertion = await signIn.PerformPasskeyAssertionAsync(credential.CredentialJson);
                    if (!assertion.Succeeded)
                    {
                        return TypedResults.Unauthorized();
                    }

                    // Zähler und Zustand des Passkeys müssen gespeichert sein, sonst gilt die Anmeldung nicht.
                    if (await accounts.WriteAsync(assertion.User, a => signIn.UserManager.AddOrUpdatePasskeyAsync(a, assertion.Passkey))
                        is not { } account)
                    {
                        return TypedResults.Unauthorized();
                    }

                    await DiscardExternalAsync(http, tickets, ct);
                    await signIn.SignInAsync(account, isPersistent: true, authenticationMethod: "passkey");
                    return TypedResults.Ok((await accounts.SessionAsync(account.Id, ct))!);
                }
                catch (InvalidOperationException)
                {
                    // Keine laufende Anmeldung (Optionen nicht abgerufen oder abgelaufen).
                    return TypedResults.Unauthorized();
                }
            })
            .RequireSameOrigin()
            .WithName("LoginCustomerWithPasskey");

        group.MapPost("/passkey/creation-options", async Task<Results<ContentHttpResult, UnauthorizedHttpResult>> (
                ClaimsPrincipal principal, CustomerSignInManager signIn) =>
            {
                var user = await signIn.UserManager.GetUserAsync(principal);
                if (user is null)
                {
                    return TypedResults.Unauthorized();
                }

                var entity = new PasskeyUserEntity { Id = user.Id.ToString(), Name = user.Email!, DisplayName = user.Email! };
                return TypedResults.Text(await signIn.MakePasskeyCreationOptionsAsync(entity), "application/json");
            })
            .RequireCustomer()
            // Ab .NET 11 fehlt die 200-Antwort sonst in der API-Beschreibung.
            .Produces(StatusCodes.Status200OK)
            .WithName("GetCustomerPasskeyCreationOptions")
            .WithSummary("Optionen für navigator.credentials.create(): Passkey für das Kundenkonto anlegen.");

        group.MapPost("/passkey", async Task<Results<NoContent, ValidationProblem, UnauthorizedHttpResult>> (
                PasskeyCredential credential, ClaimsPrincipal principal, CustomerSignInManager signIn) =>
            {
                var user = await signIn.UserManager.GetUserAsync(principal);
                if (user is null)
                {
                    return TypedResults.Unauthorized();
                }

                var attestation = await signIn.PerformPasskeyAttestationAsync(credential.CredentialJson);
                if (!attestation.Succeeded)
                {
                    return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["credentialJson"] = [attestation.Failure.Message],
                    });
                }

                var stored = await signIn.UserManager.AddOrUpdatePasskeyAsync(user, attestation.Passkey);
                return stored.Succeeded
                    ? TypedResults.NoContent()
                    : TypedResults.ValidationProblem(stored.Errors.ToDictionary(e => e.Code, e => new[] { e.Description }));
            })
            .RequireCustomer()
            .WithName("AddCustomerPasskey");

        group.MapGet("/external/{provider}", async Task<Results<ChallengeHttpResult, NotFound>> (
                string provider, string? returnUrl, IAuthenticationSchemeProvider schemes, IOptions<OnlineBookingOptions> options) =>
            {
                if (await SchemeAsync(provider, schemes, options.Value) is not { } scheme)
                {
                    return TypedResults.NotFound();
                }

                var complete = $"/api/online/auth/external/complete?returnUrl={Uri.EscapeDataString(SafeReturnUrl(returnUrl))}";
                return TypedResults.Challenge(new AuthenticationProperties { RedirectUri = complete }, [scheme]);
            })
            .WithName("StartCustomerExternalSignIn")
            .WithSummary("Leitet zu Google oder Apple weiter; danach zurück in den Kundenbereich.");

        group.MapGet("/external/complete", CompleteExternalAsync)
            .RequireRateLimiting(OnlineSetup.PublicRateLimit)
            .ExcludeFromDescription();

        group.MapGet("/external/pending", async Task<Results<Ok<PendingExternalSignIn>, NotFound>> (
                    HttpContext http, ExternalSignInTickets tickets, CancellationToken ct) =>
                await ReadExternalAsync(http, linking: false) is { } external && CustomerAccounts.IsValidEmail(external.Email)
                    && await tickets.IsAwaitingCodeAsync(external.Properties, ct)
                    ? TypedResults.Ok(new PendingExternalSignIn(external.Provider, external.Email!))
                    : TypedResults.NotFound())
            .RequireRateLimiting(OnlineSetup.PublicRateLimit)
            .WithName("GetPendingCustomerExternalSignIn")
            .WithSummary("Anmeldung über Google oder Apple, die noch auf den Code an die Mailadresse wartet.");

        group.MapPost("/external/confirm", ConfirmExternalAsync)
            .RequireSameOrigin()
            .WithName("ConfirmCustomerExternalSignIn")
            .WithSummary("Verknüpft die offene Anmeldung nach dem Code an ihre Mailadresse und meldet an; den Code verschickt „/code“.");

        group.MapSignInLinks();

        group.MapPost("/logout", async (HttpContext http, CustomerSignInManager signIn, ExternalSignInTickets tickets, CancellationToken ct) =>
            {
                await DiscardExternalAsync(http, tickets, ct);
                await signIn.SignOutAsync();
                return TypedResults.NoContent();
            })
            .WithName("LogoutCustomer");

        return routes;
    }

    /// <summary>Das Anmeldeschema eines eingerichteten Anbieters.</summary>
    public static async Task<string?> SchemeAsync(string provider, IAuthenticationSchemeProvider schemes, OnlineBookingOptions options)
    {
        var scheme = CustomerAuth.ExternalProviders(options).FirstOrDefault(p => string.Equals(p, provider, StringComparison.OrdinalIgnoreCase));
        return scheme is not null && await schemes.GetSchemeAsync(scheme) is not null ? scheme : null;
    }

    public static ProblemHttpResult MailUnavailable() =>
        TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, type: OnlineBookingProblems.MailUnavailable,
            title: "Die Anmeldung per Code ist gerade nicht möglich, weil keine E-Mails verschickt werden können. Bitte rufen Sie uns an.");

    private static async Task<Results<Accepted, ValidationProblem, ProblemHttpResult>> RequestCodeAsync(
        SignInCodeRequest request, CustomerAccounts accounts, CustomerCodes codes, CancellationToken ct)
    {
        if (!CustomerAccounts.IsValidEmail(request.Email))
        {
            var errors = new Errors();
            errors.Add(nameof(request.Email), "Keine gültige E-Mail-Adresse.");
            return errors.Problem();
        }

        // Steht vor der Drosselung, damit die Antwort nichts über die Adresse verrät.
        if (!await codes.CanSendAsync(ct))
        {
            return MailUnavailable();
        }

        var sentTo = await accounts.StoredAddressAsync(request.Email.Trim(), ct);
        await codes.IssueAsync(sentTo, CustomerCodes.SignIn, code => OnlineMails.SignInCode(sentTo, code, request.Language), ct);
        return TypedResults.Accepted((string?)null);
    }

    private static async Task<Results<Ok<CustomerSession>, ValidationProblem>> VerifyCodeAsync(
        SignInCodeVerification request, HttpContext http, CustomerAccounts accounts, CustomerCodes codes,
        CustomerSignInManager signIn, ExternalSignInTickets tickets, CancellationToken ct)
    {
        if (!CustomerAccounts.IsValidEmail(request.Email)
            || await codes.RedeemAsync(request.Email, CustomerCodes.SignIn, request.Code, ct) is not { } sentTo)
        {
            return InvalidCode();
        }

        // Eine offene Anmeldung über Google oder Apple verfällt: Am geteilten Gerät hinge sonst eine fremde Kennung am nächsten Konto.
        await DiscardExternalAsync(http, tickets, ct);
        if (await accounts.FindOrCreateAsync(sentTo, ct) is not { } account)
        {
            return InvalidCode();
        }

        await signIn.SignInAsync(account, isPersistent: true, authenticationMethod: "code");
        return TypedResults.Ok((await accounts.SessionAsync(account.Id, ct))!);
    }

    public static ValidationProblem InvalidCode()
    {
        var invalid = new Errors();
        invalid.Add(nameof(SignInCodeVerification.Code), "Der Code stimmt nicht oder ist abgelaufen. Bitte einen neuen Code anfordern.");
        return invalid.Problem();
    }

    private static async Task<RedirectHttpResult> CompleteExternalAsync(
        string? returnUrl, HttpContext http, CustomerSignInManager signIn, ExternalSignInTickets tickets, CancellationToken ct)
    {
        var target = SafeReturnUrl(returnUrl);
        // Der Zwischenstand der Rückkehr gilt genau für diesen einen Aufruf.
        var linking = (await http.AuthenticateAsync(CustomerAuth.ExternalScheme)).Properties?.Items
            .ContainsKey(CustomerAuth.LinkAccountItem) == true;
        if (await ReadExternalAsync(http, linking) is not { } external || !await tickets.UseAsync(external.Properties, awaitsCode: false, ct))
        {
            return TypedResults.Redirect(linking
                ? CustomerAuth.AccountPageUrl("fehlgeschlagen", target)
                : CustomerAuth.SignInPageUrl("fehlgeschlagen", target));
        }

        // Beim Verbinden meldet die Kennung nie an, auch wenn sie schon an einem Konto hängt.
        if (linking)
        {
            return TypedResults.Redirect(CustomerAuth.AccountPageUrl(await AwaitLinkCodeAsync(external, http, signIn, tickets, ct), target));
        }

        if (await signIn.UserManager.FindByLoginAsync(external.Provider, external.Key) is { } account)
        {
            await http.SignOutAsync(CustomerAuth.ExternalScheme);
            await signIn.SignInAsync(account, isPersistent: true, authenticationMethod: external.Provider);
            return TypedResults.Redirect(target);
        }

        // Neue Kennung: Die Adresse des Anbieters ist kein Nachweis. Weiter geht es nur noch mit dem Code an diese Adresse.
        if (CustomerAccounts.IsValidEmail(external.Email))
        {
            await tickets.IssueAsync(external.Properties, awaitsCode: true, ct);
            await http.SignInAsync(CustomerAuth.ExternalScheme, external.Principal, external.Properties);
            return TypedResults.Redirect(CustomerAuth.SignInPageUrl("bestaetigen", target));
        }

        await http.SignOutAsync(CustomerAuth.ExternalScheme);
        return TypedResults.Redirect(CustomerAuth.SignInPageUrl("ohne-email", target));
    }

    /// <summary>Prüft die Rückkehr zum Verbinden gegen die laufende Sitzung; verbunden wird erst nach dem Code.</summary>
    private static async Task<string> AwaitLinkCodeAsync(
        ExternalIdentity external, HttpContext http, CustomerSignInManager signIn, ExternalSignInTickets tickets, CancellationToken ct)
    {
        var session = (await http.AuthenticateAsync(CustomerAuth.Scheme)).Principal;
        var stampClaim = signIn.UserManager.Options.ClaimsIdentity.SecurityStampClaimType;
        var same = session?.FindFirstValue(ClaimTypes.NameIdentifier) == external.LinkAccount
            && external.Properties.Items.TryGetValue(CustomerAuth.LinkStampItem, out var stamp)
            && session?.FindFirstValue(stampClaim) == stamp;
        var owner = same ? await signIn.UserManager.FindByLoginAsync(external.Provider, external.Key) : null;
        if (!same || owner is not null)
        {
            await http.SignOutAsync(CustomerAuth.ExternalScheme);
            return !same ? "fehlgeschlagen" : owner!.Id.ToString() == external.LinkAccount ? "schon" : "vergeben";
        }

        await tickets.IssueAsync(external.Properties, awaitsCode: true, ct);
        await http.SignInAsync(CustomerAuth.ExternalScheme, external.Principal, external.Properties);
        return "bestaetigen";
    }

    private static async Task<Results<Ok<CustomerSession>, ValidationProblem, NotFound>> ConfirmExternalAsync(
        ExternalSignInConfirmation request, HttpContext http, CustomerAccounts accounts, CustomerCodes codes,
        CustomerSignInManager signIn, ExternalSignInTickets tickets, CancellationToken ct)
    {
        if (await ReadExternalAsync(http, linking: false) is not { } external || !CustomerAccounts.IsValidEmail(external.Email)
            || !await tickets.IsAwaitingCodeAsync(external.Properties, ct))
        {
            return TypedResults.NotFound();
        }

        // Die Adresse kommt nur aus dem Zwischenstand, nie aus der Anfrage.
        var email = external.Email!;
        if (await codes.RedeemAsync(email, CustomerCodes.SignIn, request.Code, ct) is not { } sentTo)
        {
            return InvalidCode();
        }

        var used = await tickets.UseAsync(external.Properties, awaitsCode: true, ct);
        await http.SignOutAsync(CustomerAuth.ExternalScheme);
        if (!used)
        {
            return TypedResults.NotFound();
        }

        if (await accounts.FindOrCreateAsync(sentTo, ct) is not { } account)
        {
            return InvalidCode();
        }

        var isNew = await signIn.UserManager.FindByLoginAsync(external.Provider, external.Key) is null;
        // Mit einem anderen Konto verknüpft bleibt es bei 404.
        if (!await accounts.AddLoginAsync(account, external.Provider, external.Key))
        {
            return TypedResults.NotFound();
        }

        // Nach einem zweiten Schreibversuch ist das geladene Objekt veraltet; die Anmeldung braucht den gespeicherten Stempel.
        account = (await signIn.UserManager.FindByIdAsync(account.Id.ToString()))!;
        if (isNew)
        {
            await codes.SendAsync(OnlineMails.LinkAdded(account.Email!, external.Provider, request.Language), ct);
        }

        await signIn.SignInAsync(account, isPersistent: true, authenticationMethod: external.Provider);
        return TypedResults.Ok((await accounts.SessionAsync(account.Id, ct))!);
    }

    public static async Task DiscardExternalAsync(HttpContext http, ExternalSignInTickets tickets, CancellationToken ct)
    {
        await tickets.DiscardAsync((await http.AuthenticateAsync(CustomerAuth.ExternalScheme)).Properties, ct);
        await http.SignOutAsync(CustomerAuth.ExternalScheme);
    }

    internal sealed record ExternalIdentity(
        string Provider, string Key, string? Email, string? LinkAccount, ClaimsPrincipal Principal, AuthenticationProperties Properties);

    /// <summary>
    /// Rückkehr von Google oder Apple aus dem kurzlebigen Cookie dieses Browsers; <c>null</c>, wenn keine vorliegt oder sie zu einem
    /// anderen Zweck begonnen wurde: Anmelden und Verbinden lösen einander nie ein.
    /// </summary>
    public static async Task<ExternalIdentity?> ReadExternalAsync(HttpContext http, bool linking)
    {
        var result = await http.AuthenticateAsync(CustomerAuth.ExternalScheme);
        var provider = result.Properties?.Items.TryGetValue(".AuthScheme", out var scheme) == true ? scheme : null;
        var key = result.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var account = result.Properties?.Items.TryGetValue(CustomerAuth.LinkAccountItem, out var id) == true ? id : null;
        return result.Succeeded && provider is not null && key is not null && account is not null == linking
            ? new ExternalIdentity(provider, key, result.Principal!.FindFirstValue(ClaimTypes.Email), account, result.Principal!, result.Properties!)
            : null;
    }

    /// <summary>Nur Ziele im Kundenbereich, damit die Anmeldung nicht als Weiterleitung auf fremde Seiten missbraucht wird.</summary>
    public static string SafeReturnUrl(string? returnUrl) =>
        returnUrl is not null && returnUrl.StartsWith("/buchen/", StringComparison.Ordinal) && !returnUrl.Contains("//", StringComparison.Ordinal)
            && !returnUrl.Contains('\\', StringComparison.Ordinal)
            ? returnUrl
            : "/buchen/";
}
