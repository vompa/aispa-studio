using System.Security.Cryptography;
using AispaStudio.Api.Access;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Net.Http.Headers;

namespace AispaStudio.Api.Branding;

/// <summary>
/// Logo des Betriebs und der Standorte (ADR 0120). Lesen wie die Firmendaten (<c>ViewCalendar</c>), Ändern wie die Firmendaten (<c>ManageOrganization</c>).
/// Die Oberflächen zeigen nur die Varianten an; Prüfung und Umrechnung geschehen hier beim Hochladen.
/// </summary>
internal static class BusinessLogoEndpoints
{
    /// <summary>Höchstgröße der hochgeladenen Datei (Auftraggeber, 13.12.2026).</summary>
    public const int MaxBytes = 2 * 1024 * 1024;

    public static IEndpointRouteBuilder MapBusinessLogoEndpoints(this IEndpointRouteBuilder routes)
    {
        var tenant = routes.MapGroup("/api/tenant/logo").WithTags("Unternehmen");
        tenant.MapGet("/", (IBusinessLogoRepository logos, CancellationToken ct) => DescribeAsync(logos.FindOwnAsync(null, ct), false))
            .WithName("GetTenantLogo")
            .RequirePermission(AccessRight.ViewCalendar)
            .WithSummary("Das Logo des Betriebs (Maße und Version); 404, wenn es keines gibt.");
        tenant.MapGet("/{variant}", (string variant, HttpContext http, IBusinessLogoRepository logos, CancellationToken ct) =>
                ImageAsync(variant, http, logos.FindOwnAsync(null, ct)))
            .WithName("GetTenantLogoImage")
            .RequirePermission(AccessRight.ViewCalendar)
            .WithSummary("Eine Variante des Betriebslogos als PNG: color, grayscale, mono384 oder mono576 (mit ETag).");
        tenant.MapPut("/", (IFormFile? file, IBusinessLogoRepository logos, ILogoImageProcessor processor, TimeProvider time, CancellationToken ct) =>
                SaveAsync(null, file, logos, processor, time, ct))
            .WithName("PutTenantLogo")
            .RequirePermission(AccessRight.ManageOrganization)
            .DisableAntiforgery()
            .WithSummary("Logo des Betriebs hochladen (Formularfeld file; PNG oder JPEG bis 2 MB) und alle Varianten erzeugen.");
        tenant.MapDelete("/", (IBusinessLogoRepository logos, CancellationToken ct) => DeleteAsync(null, logos, ct))
            .WithName("DeleteTenantLogo")
            .RequirePermission(AccessRight.ManageOrganization)
            .WithSummary("Logo des Betriebs entfernen.");

        var location = routes.MapGroup("/api/locations/{locationId:guid}").WithTags("Stammdaten");
        location.MapGet("/logo", async Task<Results<Ok<BusinessLogoDto>, NotFound>> (Guid locationId, IBusinessLogoRepository logos, CancellationToken ct) =>
                await logos.LocationExistsAsync(locationId, ct) ? await DescribeAsync(logos.FindOwnAsync(locationId, ct), false) : TypedResults.NotFound())
            .WithName("GetLocationLogo")
            .RequirePermission(AccessRight.ViewCalendar)
            .WithSummary("Das eigene Logo des Standorts (ohne Rückgriff auf den Betrieb); 404, wenn es keines gibt.");
        location.MapGet("/logo/{variant}", async Task<Results<FileContentHttpResult, NotFound>> (
                Guid locationId, string variant, HttpContext http, IBusinessLogoRepository logos, CancellationToken ct) =>
                await logos.LocationExistsAsync(locationId, ct) ? await ImageAsync(variant, http, logos.FindOwnAsync(locationId, ct)) : TypedResults.NotFound())
            .WithName("GetLocationLogoImage")
            .RequirePermission(AccessRight.ViewCalendar)
            .WithSummary("Eine Variante des eigenen Standortlogos als PNG (mit ETag).");
        location.MapGet("/effective-logo", async Task<Results<Ok<BusinessLogoDto>, NotFound>> (Guid locationId, IBusinessLogoRepository logos, CancellationToken ct) =>
                await logos.LocationExistsAsync(locationId, ct) ? await DescribeAsync(logos.FindEffectiveAsync(locationId, ct), true, locationId) : TypedResults.NotFound())
            .WithName("GetEffectiveLogo")
            .RequirePermission(AccessRight.ViewCalendar)
            .WithSummary("Das Logo, das für den Standort gilt: sein eigenes, sonst das des Betriebs; 404, wenn keines von beiden da ist.");
        location.MapGet("/effective-logo/{variant}", async Task<Results<FileContentHttpResult, NotFound>> (
                Guid locationId, string variant, HttpContext http, IBusinessLogoRepository logos, CancellationToken ct) =>
                await logos.LocationExistsAsync(locationId, ct) ? await ImageAsync(variant, http, logos.FindEffectiveAsync(locationId, ct)) : TypedResults.NotFound())
            .WithName("GetEffectiveLogoImage")
            .RequirePermission(AccessRight.ViewCalendar)
            .WithSummary("Eine Variante des geltenden Logos eines Standorts als PNG: color, grayscale, mono384 oder mono576 (mit ETag).");
        location.MapGet("/receipt-logo", async Task<Results<FileContentHttpResult, NoContent, NotFound, ValidationProblem>> (
                Guid locationId, int? width, IBusinessLogoRepository logos, ReceiptLogos raster, CancellationToken ct) =>
                await logos.LocationExistsAsync(locationId, ct) ? await ReceiptBlockAsync(locationId, width, raster, ct) : TypedResults.NotFound())
            .WithName("GetReceiptLogoEscPos")
            .RequirePermission(AccessRight.ViewCalendar)
            .WithSummary("Das geltende Logo eines Standorts als fertiger ESC/POS-Block (Raster, zentriert) für die Papierbreite aus width (Zeichen je Zeile); 204, wenn es kein Logo gibt. Die Windows-App setzt ihn für Probedruck und Ersatzbeleg unverändert vor ihre Bytes.");
        routes.MapGet("/api/tenant/receipt-logo", (int? width, ReceiptLogos raster, CancellationToken ct) => ReceiptBlockAsync(null, width, raster, ct))
            .WithTags("Unternehmen")
            .WithName("GetTenantReceiptLogoEscPos")
            .RequirePermission(AccessRight.ViewCalendar)
            .WithSummary("Das Logo des Betriebs als fertiger ESC/POS-Block wie beim Standort; für einen PC ohne Standort. 204, wenn es kein Logo gibt.");
        location.MapPut("/logo", async Task<Results<Ok<BusinessLogoDto>, ValidationProblem, NotFound>> (
                Guid locationId, IFormFile? file, IBusinessLogoRepository logos, ILogoImageProcessor processor, TimeProvider time, CancellationToken ct) =>
                await logos.LocationExistsAsync(locationId, ct) ? await SaveAsync(locationId, file, logos, processor, time, ct) : TypedResults.NotFound())
            .WithName("PutLocationLogo")
            .RequirePermission(AccessRight.ManageOrganization)
            .DisableAntiforgery()
            .WithSummary("Eigenes Logo des Standorts hochladen (Formularfeld file; PNG oder JPEG bis 2 MB). Ohne eigenes Logo gilt das des Betriebs.");
        location.MapDelete("/logo", async Task<Results<NoContent, NotFound>> (Guid locationId, IBusinessLogoRepository logos, CancellationToken ct) =>
                await logos.LocationExistsAsync(locationId, ct) ? await DeleteAsync(locationId, logos, ct) : TypedResults.NotFound())
            .WithName("DeleteLocationLogo")
            .RequirePermission(AccessRight.ManageOrganization)
            .WithSummary("Eigenes Logo des Standorts entfernen; danach gilt wieder das Logo des Betriebs.");

        return routes;
    }

    private static async Task<Results<FileContentHttpResult, NoContent, NotFound, ValidationProblem>> ReceiptBlockAsync(
        Guid? locationId, int? width, ReceiptLogos raster, CancellationToken ct)
    {
        var columns = width ?? 42;
        if (columns is < 32 or > 64)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["width"] = ["Zeichen je Zeile: 32 bis 64."] });
        }

        return await raster.ForAsync(locationId, columns, ct) is { } logo
            ? TypedResults.File(logo.ToEscPos(), "application/octet-stream")
            : TypedResults.NoContent();
    }

    private static async Task<Results<Ok<BusinessLogoDto>, NotFound>> DescribeAsync(Task<BusinessLogo?> find, bool effective, Guid? forLocation = null) =>
        await find is { } logo ? TypedResults.Ok(ToDto(logo, effective && logo.LocationId != forLocation)) : TypedResults.NotFound();

    private static BusinessLogoDto ToDto(BusinessLogo l, bool inherited) =>
        new(l.LocationId, l.ContentType, l.Width, l.Height, l.Version, l.UpdatedAt, inherited);

    private static async Task<Results<FileContentHttpResult, NotFound>> ImageAsync(string variant, HttpContext http, Task<BusinessLogo?> find)
    {
        if (await find is not { } logo)
        {
            return TypedResults.NotFound();
        }

        var bytes = variant switch
        {
            "color" => logo.Color,
            "grayscale" => logo.Grayscale,
            "mono384" => logo.Mono384,
            "mono576" => logo.Mono576,
            _ => null,
        };
        if (bytes is null)
        {
            return TypedResults.NotFound();
        }

        // Je Variante ein eigener ETag; Prüfung bei jedem Abruf (private, no-cache), weil das Bild nur mit Anmeldung ausgeliefert wird.
        http.Response.Headers.CacheControl = "private, no-cache";
        return TypedResults.File(bytes, "image/png", null, false, logo.UpdatedAt, new EntityTagHeaderValue($"\"{logo.Version[..16]}-{variant}\""));
    }

    private static async Task<Results<Ok<BusinessLogoDto>, ValidationProblem, NotFound>> SaveAsync(
        Guid? locationId, IFormFile? file, IBusinessLogoRepository logos, ILogoImageProcessor processor, TimeProvider time, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
        {
            return Invalid("Bitte eine Bilddatei mitsenden.");
        }

        if (file.Length > MaxBytes)
        {
            return Invalid("Die Datei ist zu groß. Das Logo darf höchstens 2 MB haben.");
        }

        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);
        var original = buffer.ToArray();
        if (!processor.TryProcess(original, out var images, out var error))
        {
            return Invalid(error!);
        }

        var logo = await logos.SaveAsync(locationId, images!, original, Convert.ToHexStringLower(SHA256.HashData(original)), time.GetUtcNow(), ct);
        return TypedResults.Ok(ToDto(logo, false));
    }

    private static ValidationProblem Invalid(string message)
    {
        var errors = new Errors();
        errors.Add("file", message);
        return errors.Problem();
    }

    private static async Task<Results<NoContent, NotFound>> DeleteAsync(Guid? locationId, IBusinessLogoRepository logos, CancellationToken ct) =>
        await logos.DeleteAsync(locationId, ct) ? TypedResults.NoContent() : TypedResults.NotFound();
}
