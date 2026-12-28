using AispaStudio.Api.Access;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace AispaStudio.Api.Pos;

/// <summary>Aussteller fremder Gutscheine pflegen; dasselbe Recht wie die Kassa-Einstellungen. Kein endgültiges Löschen.</summary>
internal static class ThirdPartyVoucherIssuerEndpoints
{
    public static IEndpointRouteBuilder MapThirdPartyVoucherIssuerEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/voucher-issuers").WithTags("Kassa").RequirePermission(AccessRight.ManageOrganization);

        group.MapGet("/", (ThirdPartyVoucherIssuers issuers, CancellationToken ct) => issuers.ListAsync(ct))
            .WithName("ListVoucherIssuers")
            .WithSummary("Aussteller fremder Gutscheine, auch stillgelegte. Die Kassa nimmt fremde Gutscheine noch nicht als Zahlungsart an.");

        group.MapPost("/", async Task<Results<Created<ThirdPartyVoucherIssuerDto>, ValidationProblem>> (
                ThirdPartyVoucherIssuerInput input, ThirdPartyVoucherIssuers issuers, CancellationToken ct) =>
            {
                var (issuer, errors) = await issuers.CreateAsync(input, ct);
                return issuer is null ? errors!.Problem() : TypedResults.Created($"/api/voucher-issuers/{issuer.Id}", issuer);
            })
            .WithName("CreateVoucherIssuer")
            .WithSummary("Legt einen Aussteller an.");

        group.MapPut("/{issuerId:guid}", async Task<Results<Ok<ThirdPartyVoucherIssuerDto>, NotFound, ValidationProblem>> (
                Guid issuerId, ThirdPartyVoucherIssuerInput input, IThirdPartyVoucherIssuerRepository repository, ThirdPartyVoucherIssuers issuers, CancellationToken ct) =>
            {
                if (await repository.FindAsync(issuerId, ct) is not { } known)
                {
                    return TypedResults.NotFound();
                }

                var (issuer, errors) = await issuers.UpdateAsync(known, input, ct);
                return issuer is null ? errors!.Problem() : TypedResults.Ok(issuer);
            })
            .WithName("UpdateVoucherIssuer")
            .WithSummary("Ändert einen Aussteller oder legt ihn still. „Sonstiger Aussteller“ behält seinen Namen.");

        return routes;
    }
}
