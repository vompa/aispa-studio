using System.Security.Claims;
using AispaStudio.Api.Access;
using AispaStudio.Api.Documents;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace AispaStudio.Api.Roster;

/// <summary>
/// Persönlicher Dienstplan (eine Person, alle Personen eines Standorts) und „Dienste am Tag“ als PDF. Die Rechte sind je Endpunkt verschieden: alle Personen nur die Leitung
/// (<c>ManageLocation</c>), eine Person die Leitung oder sie selbst, „Dienste am Tag“ jede Person mit <c>ViewCalendar</c> (auch die Rezeption), darum nicht in der Gruppe des Aushangs.
/// Es gilt der veröffentlichte Stand und nur, was die angemeldete Person sehen darf (wie der Aushang).
/// </summary>
internal static class PersonalRosterEndpoints
{
    private const string OwnPlanOnly = "Den persönlichen Dienstplan einer Person drucken nur die Leitung und die Person selbst.";

    public static IEndpointRouteBuilder MapPersonalRosterEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapGroup("/api/locations/{locationId:guid}").WithTags("Dienstplan").RequirePermission(AccessRight.ManageLocation)
            .MapGet("/roster/personal/pdf", async Task<Results<FileContentHttpResult, NotFound, ValidationProblem>> (
                Guid locationId, DateOnly? from, int? weeks, ClaimsPrincipal user, IPersonalRosterQuery query, AccessService accessService, DocumentHeaders headers, CancellationToken ct) =>
            {
                if (RangeError(from, weeks) is { } error)
                {
                    return error;
                }

                if (await query.PlansOfLocationAsync(locationId, from!.Value, weeks ?? 1, (await accessService.CurrentAsync(ct))!, ct) is not { } data)
                {
                    return TypedResults.NotFound();
                }

                return DocumentFiles.Pdf(PersonalRosterDocument.Build(data, await headers.ForAsync(locationId, user, ct)), PersonalRosterDocument.FileName(data));
            })
            .WithName("PersonalRosterAllPdf")
            .WithSummary("Persönliche Dienstpläne aller eingeteilten Personen eines Standorts als PDF (A4 hoch), je Person eine Seite, für eine Woche (weeks=1, Standard) oder vier (weeks=4) ab dem Montag der Woche von from. Nur der veröffentlichte Stand; Abwesenheiten ohne Grund.");

        var group = routes.MapGroup("/api").WithTags("Dienstplan").RequirePermission(AccessRight.ViewCalendar);

        group.MapGet("/employees/{employeeId:guid}/roster/pdf", async Task<Results<FileContentHttpResult, NotFound, ValidationProblem, ProblemHttpResult>> (
                Guid employeeId, DateOnly? from, int? weeks, ClaimsPrincipal user, IPersonalRosterQuery query, AccessService accessService, DocumentHeaders headers, CancellationToken ct) =>
            {
                var access = (await accessService.CurrentAsync(ct))!;
                if (!access.Has(AccessRight.ManageLocation) && access.EmployeeId != employeeId)
                {
                    return (ProblemHttpResult)PermissionExtensions.Forbidden(OwnPlanOnly);
                }

                if (RangeError(from, weeks) is { } error)
                {
                    return error;
                }

                if (await query.PlanOfPersonAsync(employeeId, from!.Value, weeks ?? 1, access, ct) is not { } data)
                {
                    return TypedResults.NotFound();
                }

                return DocumentFiles.Pdf(PersonalRosterDocument.Build(data, await headers.ForAsync(data.LocationId, user, ct)), PersonalRosterDocument.FileName(data));
            })
            .WithName("PersonalRosterPdf")
            .WithSummary("Persönlicher Dienstplan einer Person als PDF (A4 hoch) für eine Woche (weeks=1, Standard) oder vier (weeks=4) ab dem Montag der Woche von from; die Leitung (nur für Personen, die an einem ihrer Standorte arbeiten oder eingeteilt sind) oder die Person selbst. Nur der veröffentlichte Stand; Abwesenheiten ohne Grund.");

        group.MapGet("/locations/{locationId:guid}/roster/day/pdf", async Task<Results<FileContentHttpResult, NotFound, ValidationProblem>> (
                Guid locationId, DateOnly? date, ClaimsPrincipal user, IPersonalRosterQuery query, AccessService accessService, DocumentHeaders headers, CancellationToken ct) =>
            {
                if (date is not { } day)
                {
                    return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["date"] = ["Bitte einen Tag angeben, z. B. 2027-03-01."] });
                }

                if (await query.DutyDayAsync(locationId, day, (await accessService.CurrentAsync(ct))!, ct) is not { } data)
                {
                    return TypedResults.NotFound();
                }

                return DocumentFiles.Pdf(DutyDayDocument.Build(data, await headers.ForAsync(locationId, user, ct)), DutyDayDocument.FileName(data));
            })
            .WithName("DutyDayPdf")
            .WithSummary("Dienste am Tag als PDF (A4 quer): je Person mit Dienst am Standort ein Balken auf der Zeitachse, darunter die Besetzung je Stunde und die Abwesenden ohne Grund. Nur der veröffentlichte Stand.");
        return routes;
    }

    internal static ValidationProblem? RangeError(DateOnly? from, int? weeks)
    {
        if (from is null)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["from"] = ["Bitte einen Tag der ersten Woche angeben, z. B. 2027-03-01."] });
        }

        return weeks is null or 1 or 4
            ? null
            : TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["weeks"] = ["Es gibt eine Woche (1) oder vier Wochen (4)."] });
    }
}
