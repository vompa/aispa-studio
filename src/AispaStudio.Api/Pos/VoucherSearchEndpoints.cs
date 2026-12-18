using System.Security.Claims;
using AispaStudio.Api.Access;
using AispaStudio.Api.System;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace AispaStudio.Api.Pos;

/// <summary>
/// Gutschein an der Kassa suchen, wenn der Gast den Code nicht dabei hat. Recht wie das Einlösen. Die Treffer zeigen den Code nur maskiert,
/// als Sichtschutz am Tresen und nicht als Zugriffsschutz: Mit demselben Recht liefern auch Gutschein-PDF und Paketliste den vollen Code.
/// Das Übernehmen eines Treffers schreibt eine Zeile ins Serverprotokoll.
/// </summary>
internal static partial class VoucherSearchEndpoints
{
    public static IEndpointRouteBuilder MapVoucherSearchEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/pos/vouchers").WithTags("Kassa").RequirePermission(AccessRight.Book).WithoutResponseCompression();

        group.MapGet("/search", async Task<Results<Ok<VoucherSearchResult>, ValidationProblem>> (
                string? q, Guid? customerId, IVoucherSearchQuery vouchers, CancellationToken ct) =>
            {
                var term = q?.Trim() ?? "";
                if (!VoucherSearchTerm.IsSearchable(term) && customerId is null)
                {
                    return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["q"] = ["Mindestens 3 Zeichen eingeben, beim Restwert 2."] });
                }

                return TypedResults.Ok(await vouchers.SearchAsync(term, customerId, ct));
            })
            .WithName("SearchVouchers")
            .WithSummary(
                "Sucht Gutscheine mit Rest nach Code-Teil, Name von Käufer oder Empfänger oder genauem Restwert (q, mindestens 3 Zeichen; eine Zahl ab 2 Ziffern sucht nur den Restwert). "
                + "Mit customerId stehen die Gutscheine dieses Gastes zuerst, ohne q nur seine. Höchstens 25 Treffer mit maskiertem Code, dazu die Gesamtzahl.");

        group.MapPost("/{voucherId:guid}/pick", async Task<Results<Ok<VoucherDto>, NotFound>> (
                Guid voucherId, ClaimsPrincipal user, IVoucherSearchQuery vouchers, ILogger<VoucherSearchQuery> log, CancellationToken ct) =>
            {
                if (await vouchers.FindOpenAsync(voucherId, ct) is not { } voucher)
                {
                    return TypedResults.NotFound();
                }

                var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
                LogPicked(log, voucher.Id, userId);
                return TypedResults.Ok(PosService.ToDto(voucher));
            })
            .WithName("PickVoucher")
            .WithSummary("Übernimmt einen Treffer der Gutscheinsuche und liefert den Gutschein mit vollem Code; 404, wenn er keinen Rest mehr hat.");

        return routes;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Gutschein {VoucherId} aus der Suche übernommen von Benutzer {UserId}")]
    private static partial void LogPicked(ILogger logger, Guid voucherId, string? userId);
}
