using System.Security.Claims;
using AispaStudio.Api.Access;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace AispaStudio.Api.Online;

/// <summary>
/// Google und Apple im Kundenkonto verbinden und lösen, und die eigene Kontaktadresse statt Apples verborgener. Alles nur angemeldet und
/// erst nach einem Code.
/// </summary>
internal static class CustomerSignInLinkEndpoints
{
    public static void MapSignInLinks(this RouteGroupBuilder group)
    {
        group.MapGet("/links", ListAsync)
            .RequireCustomer()
            .RequireRateLimiting(OnlineSetup.PublicRateLimit)
            .WithName("ListCustomerSignInLinks")
            .WithSummary("Eingerichtete Anbieter, ob sie mit dem Konto verbunden sind, und ein Verbinden, das auf den Code wartet.");

        group.MapGet("/links/{provider}", async Task<Results<ChallengeHttpResult, NotFound>> (
                string provider, string? returnUrl, ClaimsPrincipal principal, IAuthenticationSchemeProvider schemes,
                IOptions<OnlineBookingOptions> options, IOptions<IdentityOptions> identity) =>
            {
                if (await CustomerAuthEndpoints.SchemeAsync(provider, schemes, options.Value) is not { } scheme)
                {
                    return TypedResults.NotFound();
                }

                var complete = "/api/online/auth/external/complete?returnUrl="
                    + Uri.EscapeDataString(CustomerAuthEndpoints.SafeReturnUrl(returnUrl));
                var properties = new AuthenticationProperties { RedirectUri = complete };
                // Läuft geschützt im state mit: Die Rückkehr gilt nur für dieses Konto mit diesem Stand der Anmeldung.
                properties.Items[CustomerAuth.LinkAccountItem] = principal.FindFirstValue(ClaimTypes.NameIdentifier);
                properties.Items[CustomerAuth.LinkStampItem] = principal.FindFirstValue(identity.Value.ClaimsIdentity.SecurityStampClaimType);
                return TypedResults.Challenge(properties, [scheme]);
            })
            .RequireCustomer()
            .ExcludeFromDescription();

        group.MapPost("/links/code", SendCodeAsync)
            .RequireCustomer()
            .RequireSameOrigin()
            .WithName("RequestCustomerLinkCode")
            .WithSummary("Schickt den Code, der Verbinden oder Lösen bestätigt, an die Adresse des Kontos.");

        group.MapPost("/links/confirm", ConfirmAsync)
            .RequireCustomer()
            .RequireSameOrigin()
            .WithName("ConfirmCustomerSignInLink")
            .WithSummary("Verbindet den beim Anbieter angemeldeten Zugang nach dem Code mit dem Konto.");

        group.MapPost("/links/{provider}/remove", RemoveAsync)
            .RequireCustomer()
            .RequireSameOrigin()
            .WithName("RemoveCustomerSignInLink")
            .WithSummary("Löst die Verbindung nach dem Code; alle anderen Sitzungen des Kontos enden.");

        group.MapPost("/contact-address/current-code", SendCurrentAddressCodeAsync)
            .RequireCustomer()
            .RequireSameOrigin()
            .WithName("RequestCustomerCurrentAddressCode")
            .WithSummary("Nur mit Apples verborgener Adresse: schickt den ersten Code an die gespeicherte Adresse.");

        group.MapPost("/contact-address/code", SendContactCodeAsync)
            .RequireCustomer()
            .RequireSameOrigin()
            .WithName("RequestCustomerContactCode")
            .WithSummary("Prüft den Code an die gespeicherte Adresse und schickt den zweiten an die eigene Adresse.");

        group.MapPost("/contact-address", ChangeContactAsync)
            .RequireCustomer()
            .RequireSameOrigin()
            .WithName("SetCustomerContactAddress")
            .WithSummary("Ersetzt Apples verborgene Adresse durch die eigene, bestätigte Adresse.");
    }

    private static async Task<Results<Ok<CustomerSignInLinks>, UnauthorizedHttpResult>> ListAsync(
        ClaimsPrincipal principal, HttpContext http, UserManager<CustomerAccount> users, IOptions<OnlineBookingOptions> options,
        ExternalSignInTickets tickets, CancellationToken ct)
    {
        if (await users.GetUserAsync(principal) is not { } account)
        {
            return TypedResults.Unauthorized();
        }

        var linked = (await users.GetLoginsAsync(account)).Select(l => l.LoginProvider).ToHashSet(StringComparer.Ordinal);
        var providers = CustomerAuth.ExternalProviders(options.Value).Select(p => new CustomerSignInLink(p, linked.Contains(p)));
        var pending = await PendingLinkAsync(http, account, tickets, ct);
        return TypedResults.Ok(new CustomerSignInLinks(
            [.. providers], pending is null ? null : new PendingSignInLink(pending.Provider, pending.Email)));
    }

    /// <summary>Die Rückkehr vom Anbieter, die für genau dieses Konto auf den Code wartet.</summary>
    private static async Task<CustomerAuthEndpoints.ExternalIdentity?> PendingLinkAsync(
        HttpContext http, CustomerAccount account, ExternalSignInTickets tickets, CancellationToken ct) =>
        await CustomerAuthEndpoints.ReadExternalAsync(http, linking: true) is { } external && external.LinkAccount == account.Id.ToString()
            && await tickets.IsAwaitingCodeAsync(external.Properties, ct)
            ? external
            : null;

    private static async Task<Results<Accepted, ProblemHttpResult, UnauthorizedHttpResult>> SendCodeAsync(
        CustomerLinkCodeRequest request, ClaimsPrincipal principal, UserManager<CustomerAccount> users, CustomerCodes codes,
        CancellationToken ct)
    {
        if (await users.GetUserAsync(principal) is not { Email: { } address })
        {
            return TypedResults.Unauthorized();
        }

        if (!await codes.CanSendAsync(ct))
        {
            return CustomerAuthEndpoints.MailUnavailable();
        }

        await codes.IssueAsync(address, CustomerCodes.Link, code => OnlineMails.LinkCode(address, code, request.Language), ct);
        return TypedResults.Accepted((string?)null);
    }

    private static async Task<Results<NoContent, ValidationProblem, NotFound, Conflict, UnauthorizedHttpResult>> ConfirmAsync(
        CustomerLinkConfirmation request, ClaimsPrincipal principal, HttpContext http, UserManager<CustomerAccount> users,
        CustomerAccounts accounts, CustomerCodes codes, ExternalSignInTickets tickets, CancellationToken ct)
    {
        if (await users.GetUserAsync(principal) is not { Email: { } address } account)
        {
            return TypedResults.Unauthorized();
        }

        if (await PendingLinkAsync(http, account, tickets, ct) is not { } external)
        {
            return TypedResults.NotFound();
        }

        if (await codes.RedeemAsync(address, CustomerCodes.Link, request.Code, ct) is null)
        {
            return CustomerAuthEndpoints.InvalidCode();
        }

        var used = await tickets.UseAsync(external.Properties, awaitsCode: true, ct);
        await http.SignOutAsync(CustomerAuth.ExternalScheme);
        if (!used)
        {
            return TypedResults.NotFound();
        }

        if (!await accounts.AddLoginAsync(account, external.Provider, external.Key))
        {
            return TypedResults.Conflict();
        }

        await codes.SendAsync(OnlineMails.LinkAdded(address, external.Provider, request.Language), ct);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ValidationProblem, NotFound, ProblemHttpResult, UnauthorizedHttpResult>> RemoveAsync(
        string provider, CustomerLinkConfirmation request, ClaimsPrincipal principal, HttpContext http, CustomerSignInManager signIn,
        CustomerAccounts accounts, CustomerCodes codes, ExternalSignInTickets tickets, CancellationToken ct)
    {
        var users = signIn.UserManager;
        if (await users.GetUserAsync(principal) is not { Email: { } address } account)
        {
            return TypedResults.Unauthorized();
        }

        var logins = (await users.GetLoginsAsync(account))
            .Where(l => string.Equals(l.LoginProvider, provider, StringComparison.OrdinalIgnoreCase)).ToList();
        if (logins.Count == 0)
        {
            return TypedResults.NotFound();
        }

        // Der Code belegt, dass die Anmeldung per Mail-Code auch ohne den Anbieter geht.
        if (await codes.RedeemAsync(address, CustomerCodes.Link, request.Code, ct) is null)
        {
            return CustomerAuthEndpoints.InvalidCode();
        }

        foreach (var login in logins)
        {
            // Erneuert auch den Sicherheitsstempel: Jede andere Sitzung endet bei ihrer nächsten Anfrage.
            if (await accounts.WriteAsync(account, a => users.RemoveLoginAsync(a, login.LoginProvider, login.ProviderKey)) is not { } saved)
            {
                return TypedResults.Problem(statusCode: StatusCodes.Status409Conflict,
                    title: "Das Lösen hat nicht geklappt. Bitte versuchen Sie es noch einmal.");
            }

            account = saved;
        }

        await CustomerAuthEndpoints.DiscardExternalAsync(http, tickets, ct);
        await signIn.SignInAsync(account, isPersistent: true, authenticationMethod: "code");
        await codes.SendAsync(OnlineMails.LinkRemoved(address, logins[0].LoginProvider, request.Language), ct);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Accepted, ProblemHttpResult, NotFound, UnauthorizedHttpResult>> SendCurrentAddressCodeAsync(
        CustomerLinkCodeRequest request, ClaimsPrincipal principal, UserManager<CustomerAccount> users, CustomerCodes codes,
        CancellationToken ct)
    {
        if (await users.GetUserAsync(principal) is not { Email: { } address } account)
        {
            return TypedResults.Unauthorized();
        }

        if (!CustomerAccounts.NeedsContactAddress(account))
        {
            return TypedResults.NotFound();
        }

        if (!await codes.CanSendAsync(ct))
        {
            return CustomerAuthEndpoints.MailUnavailable();
        }

        await codes.IssueAsync(
            address, CustomerCodes.CurrentAddress + account.Id, code => OnlineMails.CurrentAddressCode(address, code, request.Language), ct);
        return TypedResults.Accepted((string?)null);
    }

    private static async Task<Results<Accepted, ValidationProblem, ProblemHttpResult, NotFound, UnauthorizedHttpResult>> SendContactCodeAsync(
        CustomerContactCodeRequest request, ClaimsPrincipal principal, UserManager<CustomerAccount> users, CustomerCodes codes,
        CancellationToken ct)
    {
        if (await users.GetUserAsync(principal) is not { Email: { } current } account)
        {
            return TypedResults.Unauthorized();
        }

        if (!CustomerAccounts.NeedsContactAddress(account))
        {
            return TypedResults.NotFound();
        }

        if (!CustomerAccounts.IsValidEmail(request.Email) || CustomerAccounts.IsHiddenByApple(request.Email))
        {
            return InvalidAddress();
        }

        if (!await codes.CanSendAsync(ct))
        {
            return CustomerAuthEndpoints.MailUnavailable();
        }

        // Ohne Nachweis der gespeicherten Adresse reichte eine offene Sitzung, um das Konto an ein fremdes Postfach zu hängen.
        if (await codes.RedeemAsync(current, CustomerCodes.CurrentAddress + account.Id, request.CurrentCode, ct) is null)
        {
            return CustomerAuthEndpoints.InvalidCode();
        }

        var address = request.Email.Trim();
        await codes.IssueAsync(
            address, CustomerCodes.ContactAddress + account.Id, code => OnlineMails.ContactCode(address, code, request.Language), ct);
        return TypedResults.Accepted((string?)null);
    }

    private static ValidationProblem InvalidAddress()
    {
        var errors = new Errors();
        errors.Add(nameof(SignInCodeRequest.Email), "Keine gültige eigene E-Mail-Adresse.");
        return errors.Problem();
    }

    private static async Task<Results<Ok<CustomerSession>, ValidationProblem, NotFound, ProblemHttpResult, UnauthorizedHttpResult>> ChangeContactAsync(
        SignInCodeVerification request, ClaimsPrincipal principal, CustomerSignInManager signIn, CustomerAccounts accounts,
        CustomerCodes codes, CancellationToken ct)
    {
        var users = signIn.UserManager;
        if (await users.GetUserAsync(principal) is not { } account)
        {
            return TypedResults.Unauthorized();
        }

        if (!CustomerAccounts.NeedsContactAddress(account))
        {
            return TypedResults.NotFound();
        }

        if (!CustomerAccounts.IsValidEmail(request.Email)
            || await codes.RedeemAsync(request.Email, CustomerCodes.ContactAddress + account.Id, request.Code, ct) is not { } address)
        {
            return CustomerAuthEndpoints.InvalidCode();
        }

        var previous = account.Email!;
        if (await accounts.UseContactAddressAsync(account, address, ct) is not { } current)
        {
            // Neutral: Die Meldung verrät nichts über das Konto, dem die Adresse gehört.
            return TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "Diese Adresse lässt sich nicht verwenden.");
        }

        // Die bisherige Adresse erfährt vom Wechsel.
        await codes.SendAsync(OnlineMails.ContactChanged(previous, current.Email!, request.Language), ct);
        await signIn.SignInAsync(current, isPersistent: true, authenticationMethod: "code");
        return TypedResults.Ok((await accounts.SessionAsync(current.Id, ct))!);
    }
}
