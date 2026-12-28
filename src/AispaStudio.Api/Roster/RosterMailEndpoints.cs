using System.Security.Claims;
using AispaStudio.Api.Access;
using AispaStudio.Api.Documents;
using AispaStudio.Api.MailIntake;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace AispaStudio.Api.Roster;

/// <summary>
/// Persönliche Dienstpläne per Mail (Vorschau und Versand). Recht Leitung (<c>ManageLocation</c>); den Standort prüft der Mandantenfilter, ein fremder oder eine Person, die nicht zum Standort
/// gehört, ist „nicht gefunden“. Die Fachlogik liegt in <see cref="IRosterMails"/>.
/// </summary>
internal static class RosterMailEndpoints
{
    public static IEndpointRouteBuilder MapRosterMailEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/locations/{locationId:guid}/roster/personal/send").WithTags("Dienstplan").RequirePermission(AccessRight.ManageLocation);

        group.MapGet("", async Task<Results<Ok<PersonalRosterRecipients>, NotFound, ValidationProblem>> (
                Guid locationId, DateOnly? from, int? weeks, Guid? employeeId, ClaimsPrincipal user, IRosterMails mails, CancellationToken ct) =>
            {
                if (PersonalRosterEndpoints.RangeError(from, weeks) is { } error)
                {
                    return error;
                }

                return await mails.PrepareAsync(locationId, from!.Value, weeks ?? 1, employeeId, user, ct) is { } prepared
                    ? TypedResults.Ok(RosterMails.Preview(prepared))
                    : TypedResults.NotFound();
            })
            .WithName("PersonalRosterRecipients")
            .WithSummary("Wer die persönlichen Dienstpläne per Mail bekäme: Personen mit Eintrag im Zeitraum (mit employeeId nur diese) und gültigem Anmeldekonto, dazu die Personen ohne Adresse. Mit employeeId auch eine Person, die am Standort nur als Entwurf eingeteilt ist.");

        group.MapPost("", async Task<Results<Ok<PersonalRosterSendResult>, NotFound, ValidationProblem>> (
                Guid locationId, SendPersonalRostersRequest request, ClaimsPrincipal user, IRosterMails mails, SpaMailSender route, CancellationToken ct) =>
            {
                if (PersonalRosterEndpoints.RangeError(request.From, request.Weeks) is { } error)
                {
                    return error;
                }

                if (await mails.PrepareAsync(locationId, request.From!.Value, request.Weeks, request.EmployeeId, user, ct) is not { } prepared)
                {
                    return TypedResults.NotFound();
                }

                if (await DocumentMails.NoRouteAsync(route, ct) is { } noRoute)
                {
                    return TypedResults.ValidationProblem(noRoute);
                }

                return TypedResults.Ok(await mails.SendAsync(prepared, user, ct));
            })
            .WithName("SendPersonalRosters")
            .WithSummary("Persönliche Dienstpläne per Mail senden (über die Queue): je Person eine eigene Mail an ihr Anmeldekonto mit PDF und Kalenderdatei (nur Dienste), nur der veröffentlichte Stand; mit EmployeeId nur diese Person, sonst alle mit Eintrag im Zeitraum. Personen ohne Adresse stehen unter Skipped. from ist Pflicht (sonst 400).");

        return routes;
    }
}
