using AispaStudio.Api.Access;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace AispaStudio.Api.Reporting;

/// <summary>
/// Grenzwerte von „Das fällt auf“ je Standort lesen und ändern. Beides nur mit dem Recht, den Standort zu verwalten: Das Recht „Berichte mit Beträgen“ lässt sich auch der
/// Rezeption geben, sie soll die Einstellung aber nicht erreichen.
/// </summary>
internal static class InsightThresholdEndpoints
{
    private const int MaxShiftHours = 1000;

    public static RouteGroupBuilder MapInsightThresholdEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/locations/{locationId:guid}/insight-thresholds", async Task<Results<Ok<InsightThresholdsDto>, NotFound>> (
                Guid locationId, IReportSettingsRepository settings, CancellationToken ct) =>
                await settings.LocationExistsAsync(locationId, ct)
                    ? TypedResults.Ok(await settings.InsightThresholdsForAsync(locationId, ct))
                    : TypedResults.NotFound())
            .WithName("GetInsightThresholds")
            .WithSummary("Grenzwerte von „Das fällt auf“ eines Standorts; ohne eigene Einstellung die Vorgaben.")
            .RequirePermission(AccessRight.ManageLocation);

        group.MapPut("/locations/{locationId:guid}/insight-thresholds", async Task<Results<Ok<InsightThresholdsDto>, NotFound, ValidationProblem>> (
                Guid locationId, InsightThresholdsDto input, IReportSettingsRepository settings, CancellationToken ct) =>
            {
                if (!await settings.LocationExistsAsync(locationId, ct))
                {
                    return TypedResults.NotFound();
                }

                if (Validate(input) is { Any: true } errors)
                {
                    return errors.Problem();
                }

                await settings.SaveInsightThresholdsAsync(locationId, input, ct);
                return TypedResults.Ok(input);
            })
            .WithName("SetInsightThresholds")
            .WithSummary("Grenzwerte von „Das fällt auf“ eines Standorts speichern.")
            .RequirePermission(AccessRight.ManageLocation);

        return group;
    }

    private static Errors Validate(InsightThresholdsDto t)
    {
        var errors = new Errors();
        Range(errors, nameof(t.NoShowRatePercent), t.NoShowRatePercent, 1, 100);
        Range(errors, nameof(t.CancellationRatePercent), t.CancellationRatePercent, 1, 100);
        Range(errors, nameof(t.StaffUtilizationFloorPercent), t.StaffUtilizationFloorPercent, 0, 100);
        Range(errors, nameof(t.StaffUtilizationCeilingPercent), t.StaffUtilizationCeilingPercent, 1, 100);
        Range(errors, nameof(t.RoomUtilizationFloorPercent), t.RoomUtilizationFloorPercent, 0, 100);
        Range(errors, nameof(t.MarginRateFloorPercent), t.MarginRateFloorPercent, 0, 100);
        Range(errors, nameof(t.MarginDropPoints), t.MarginDropPoints, 1, 100);
        Range(errors, nameof(t.RevenueDropPercent), t.RevenueDropPercent, 1, 100);
        Range(errors, nameof(t.EmployeeGapPoints), t.EmployeeGapPoints, 1, 100);
        Range(errors, nameof(t.EmployeeMinShiftHours), t.EmployeeMinShiftHours, 0, MaxShiftHours);
        errors.Check(t.StaffUtilizationFloorPercent < t.StaffUtilizationCeilingPercent, nameof(t.StaffUtilizationFloorPercent),
            "Die Untergrenze der Auslastung liegt unter der Obergrenze.");
        return errors;
    }

    private static void Range(Errors errors, string field, int value, int minimum, int maximum) =>
        errors.Check(value >= minimum && value <= maximum, field, $"Wert von {minimum} bis {maximum}.");
}
