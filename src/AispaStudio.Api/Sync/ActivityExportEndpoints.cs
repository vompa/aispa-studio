using AispaStudio.Api.Access;
using AispaStudio.Api.Exports;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;
using static AispaStudio.Api.Exports.ExportRequests;

namespace AispaStudio.Api.Sync;

/// <summary>
/// Export des Verlaufs als Excel oder CSV (ADR 0091) für einen Standort oder alle Standorte mit Zugriff, mit den Filtern der Liste. Nur die Leitung exportiert; Zeitraum von höchstens
/// 366 Tagen und höchstens 50.000 Zeilen; Zeilen zu Gesundheitsdaten fehlen; jede Datei steht im Export-Protokoll.
/// </summary>
internal static class ActivityExportEndpoints
{
    private const string Summary = "Der Verlauf als Excel (xlsx) oder CSV mit denselben Filtern wie die Liste, aber mit Pflichtzeitraum (from und until, höchstens ein Jahr); mit appointmentDay entfällt der Zeitraum. "
        + "Nur für die Leitung. Zeilen zu Gesundheitsdaten stehen nicht darin. Je geändertem Wert eine Zeile (Feld, Alt, Neu).";

    public static IEndpointRouteBuilder MapActivityExportEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/locations/{locationId:guid}/history/export", AispaStudio.Api.System.StartupBoundHandler.Of(async Task<Results<FileContentHttpResult, ValidationProblem, NotFound, ProblemHttpResult>> (
                Guid locationId, string? format, DateOnly? from, DateOnly? until, ActivityKind[]? kinds, string? actor, ActivityChannel? channel, Guid? customerId, string? search,
                TimeOnly? timeFrom, TimeOnly? timeUntil, Guid? appointmentId, DateOnly? appointmentDay, AccessService accessService, ActivityFeed feed, ActivityExport export, ExportLog log, CancellationToken ct) =>
            await ExportAsync([locationId], format, new ActivityEndpoints.Filter(from, until, kinds, actor, channel, customerId, search, timeFrom, timeUntil, appointmentId, appointmentDay), accessService, feed, export, log, ct)))
            .WithTags("Verlauf")
            .WithName("ExportLocationHistory")
            .WithSummary("Verlauf eines Standorts als Datei. " + Summary)
            .RequirePermission(AccessRight.ViewCalendar);

        routes.MapGet("/api/history/export", AispaStudio.Api.System.StartupBoundHandler.Of(async Task<Results<FileContentHttpResult, ValidationProblem, NotFound, ProblemHttpResult>> (
                string? format, DateOnly? from, DateOnly? until, ActivityKind[]? kinds, string? actor, ActivityChannel? channel, Guid? customerId, string? search,
                TimeOnly? timeFrom, TimeOnly? timeUntil, Guid? appointmentId, DateOnly? appointmentDay, AccessService accessService, ActivityFeed feed, ActivityExport export, ExportLog log, CancellationToken ct) =>
            await ExportAsync(null, format, new ActivityEndpoints.Filter(from, until, kinds, actor, channel, customerId, search, timeFrom, timeUntil, appointmentId, appointmentDay), accessService, feed, export, log, ct)))
            .WithTags("Verlauf")
            .WithName("ExportHistory")
            .WithSummary("Verlauf aller Standorte mit Zugriff als Datei. " + Summary)
            .RequirePermission(AccessRight.ViewCalendar);

        return routes;
    }

    /// <summary><paramref name="locationIds"/> <c>null</c>: alle Standorte, auf die die Person zugreift.</summary>
    private static async Task<Results<FileContentHttpResult, ValidationProblem, NotFound, ProblemHttpResult>> ExportAsync(
        IReadOnlyList<Guid>? locationIds, string? format, ActivityEndpoints.Filter filter, AccessService accessService, ActivityFeed feed, ActivityExport export, ExportLog log,
        CancellationToken ct)
    {
        var access = (await accessService.CurrentAsync(ct))!;
        if (!access.IsOwnerLevel)
        {
            return (ProblemHttpResult)PermissionExtensions.Forbidden(LeadershipOnly);
        }

        if (TableFormat(format) is not { } fileFormat)
        {
            return Problem("format", TableFormatsOnly);
        }

        // Mit appointmentDay entscheidet der Termintag, nicht die Änderungszeit: dann gibt es keinen Pflichtzeitraum.
        if (filter.AppointmentDay is null && RangeError(filter.From, filter.Until) is { } rangeError)
        {
            return Problem("from", rangeError);
        }

        var ids = locationIds ?? await feed.VisibleLocationsAsync(access, ct);
        if (await feed.ZoneAsync(ids, ct) is not { } zone)
        {
            return locationIds is null ? Problem("format", "Kein Standort mit Zugriff.") : TypedResults.NotFound();
        }

        var query = ActivityEndpoints.QueryFor(ids, filter, ActivityEndpoints.AllowedKinds(access), before: null, take: 1, excludeHealth: true, out _)!;
        if (await export.TableAsync(query, zone, ct) is not { } table)
        {
            return Problem("from", TableExport.TooLargeMessage);
        }

        var period = filter.AppointmentDay is { } day ? $"Termine am {Day(day)}" : $"{Day(filter.From!.Value)} bis {Day(filter.Until!.Value)}";
        return await FileAsync(table, fileFormat, "Verlauf", locationIds is null ? $"{period}, alle Standorte" : period, "Verlauf", filter.AppointmentDay ?? filter.From, log, ct);
    }
}
