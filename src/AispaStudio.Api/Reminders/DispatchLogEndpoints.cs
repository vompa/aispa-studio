using System.Globalization;
using AispaStudio.Api.Access;
using AispaStudio.Api.Data;
using AispaStudio.Api.Exports;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using static AispaStudio.Api.Exports.ExportRequests;

namespace AispaStudio.Api.Reminders;

/// <summary>
/// Versandprotokoll (P8, 17.11.2026): Terminerinnerungen und Wiederbuchungs-Hinweise in einer Liste, filterbar nach Art, Kanal und Ergebnis, mit Zusammenfassung
/// der letzten Tage und Export als Excel oder CSV. Es zeigt nur, was die beiden Dienste schon aufgezeichnet haben; verschickt wird weiter über deren Queue.
/// Erinnerungen, die mit einem anderen Termin des Gastes am selben Tag zusammengefasst wurden, stehen nicht einzeln darin, denn sie haben nichts versendet.
/// </summary>
internal static class DispatchLogEndpoints
{
    private const int DefaultDays = 30;

    private const int MaxDays = 366;

    private const int DefaultLimit = 200;

    private const int MaxLimit = 500;

    public static IEndpointRouteBuilder MapDispatchLogEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/dispatch-log").WithTags("Versandprotokoll").RequirePermission(AccessRight.ManageOrganization);

        group.MapGet("", async Task<Results<Ok<List<DispatchLogEntryDto>>, ValidationProblem>> (
                string? kind, string? channel, string? result, int? days, int? limit, IDispatchLogQuery dispatches, TimeProvider time, CancellationToken ct) =>
            {
                if (Parse(kind, channel, result, days) is not { } filter)
                {
                    return Problem("filter", FilterMessage);
                }

                var size = Math.Clamp(limit ?? DefaultLimit, 1, MaxLimit);
                return TypedResults.Ok(await dispatches.ListAsync(filter, time.GetUtcNow(), size, ct));
            })
            .WithName("ListDispatchLog")
            .WithSummary("Versandprotokoll: Terminerinnerungen und Wiederbuchungs-Hinweise der letzten Tage (Vorgabe 30, höchstens 366), neueste zuerst. "
                + "Filter: kind (reminder, rebook), channel (email, sms, whatsapp), result (sent, failed, skipped, queued).");

        group.MapGet("/count", async Task<Results<Ok<ListCountDto>, ValidationProblem>> (
                string? kind, string? channel, string? result, int? days, IDispatchLogQuery dispatches, TimeProvider time, CancellationToken ct) =>
            {
                if (Parse(kind, channel, result, days) is not { } filter)
                {
                    return Problem("filter", FilterMessage);
                }

                return TypedResults.Ok(new ListCountDto(await dispatches.CountAsync(filter, time.GetUtcNow(), ct)));
            })
            .WithName("CountDispatchLog")
            .WithSummary("Zahl der Einträge des Versandprotokolls mit denselben Filtern wie die Liste, ohne deren Grenze.");

        group.MapGet("/summary", async Task<Results<Ok<DispatchSummaryDto>, ValidationProblem>> (int? days, AispaDbContext db, TimeProvider time, CancellationToken ct) =>
            {
                if (Parse(null, null, null, days) is not { } filter)
                {
                    return Problem("days", FilterMessage);
                }

                var since = time.GetUtcNow().AddDays(-filter.Days);
                var reminders = await db.AppointmentReminders.AsNoTracking().Where(r => r.BundledWithId == null && (r.SentAt ?? r.CreatedAt) >= since)
                    .GroupBy(r => r.State).Select(g => new { State = g.Key, Count = g.Count() }).ToListAsync(ct);
                var rebooks = await db.RebookReminders.AsNoTracking().Where(r => (r.SentAt ?? r.CreatedAt) >= since)
                    .GroupBy(r => r.State).Select(g => new { State = g.Key, Count = g.Count() }).ToListAsync(ct);
                return TypedResults.Ok(new DispatchSummaryDto(filter.Days,
                    Summary(reminders.ToDictionary(r => r.State, r => r.Count)), Summary(rebooks.ToDictionary(r => r.State, r => r.Count))));
            })
            .WithName("GetDispatchSummary")
            .WithSummary("Zahlen des Versandprotokolls der letzten Tage (Vorgabe 30), je Art: verschickt, fehlgeschlagen, entfallen.");

        group.MapGet("/export", async Task<Results<FileContentHttpResult, ValidationProblem>> (
                string? kind, string? channel, string? result, int? days, string? format, AispaDbContext db, IDispatchLogQuery dispatches, ExportLog log, TimeProvider time, CancellationToken ct) =>
            {
                if (TableFormat(format) is not { } fileFormat)
                {
                    return Problem("format", TableFormatsOnly);
                }

                if (Parse(kind, channel, result, days) is not { } filter)
                {
                    return Problem("filter", FilterMessage);
                }

                var now = time.GetUtcNow();
                var entries = await dispatches.ListAsync(filter, now, TableExport.MaxRows + 1, ct);
                if (entries.Count > TableExport.MaxRows)
                {
                    return Problem("days", TableExport.TooLargeMessage);
                }

                var zoneId = await db.Locations.AsNoTracking().OrderBy(l => l.Name).Select(l => l.TimeZone).FirstOrDefaultAsync(ct);
                var zone = zoneId is not null && LocalTime.IsKnownZone(zoneId) ? LocalTime.Zone(zoneId) : TimeZoneInfo.Utc;
                var table = ToTable(entries, zone);
                var description = $"letzte {filter.Days} Tage"
                    + string.Join("", new[] { kind, channel, result }.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => $", {p!.Trim().ToLowerInvariant()}"));
                return await FileAsync(table, fileFormat, "Versandprotokoll", description, "Versandprotokoll", DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime), log, ct) switch
                {
                    { Result: FileContentHttpResult file } => file,
                    { Result: ValidationProblem problem } => problem,
                    _ => Problem("format", TableFormatsOnly),
                };
            })
            .WithName("ExportDispatchLog")
            .WithSummary("Das Versandprotokoll als Excel oder CSV mit denselben Filtern wie die Liste (höchstens so viele Zeilen wie jeder Export).");

        return routes;
    }

    private const string FilterMessage = "Filter unbekannt. kind: reminder oder rebook; channel: email, sms oder whatsapp; result: sent, failed, skipped oder queued; days: 1 bis 366.";

    private static DispatchLogFilter? Parse(string? kind, string? channel, string? result, int? days)
    {
        if (days is < 1 or > MaxDays)
        {
            return null;
        }

        DispatchKind? parsedKind = null;
        if (!string.IsNullOrWhiteSpace(kind))
        {
            if (!Enum.TryParse<DispatchKind>(kind.Trim(), true, out var k) || !Enum.IsDefined(k))
            {
                return null;
            }

            parsedKind = k;
        }

        ReminderChannel? parsedChannel = null;
        if (!string.IsNullOrWhiteSpace(channel))
        {
            if (!Enum.TryParse<ReminderChannel>(channel.Trim(), true, out var c) || !Enum.IsDefined(c))
            {
                return null;
            }

            parsedChannel = c;
        }

        ReminderState? parsedResult = null;
        if (!string.IsNullOrWhiteSpace(result))
        {
            if (!Enum.TryParse<ReminderState>(result.Trim(), true, out var r) || !Enum.IsDefined(r))
            {
                return null;
            }

            parsedResult = r;
        }

        return new DispatchLogFilter(parsedKind, parsedChannel, parsedResult, days ?? DefaultDays);
    }

    private static DispatchKindSummaryDto Summary(Dictionary<ReminderState, int> counts) =>
        new(counts.GetValueOrDefault(ReminderState.Sent), counts.GetValueOrDefault(ReminderState.Failed), counts.GetValueOrDefault(ReminderState.Skipped));

    private static ExportTable ToTable(IReadOnlyList<DispatchLogEntryDto> entries, TimeZoneInfo zone) => new("Versandprotokoll",
        [
            new ExportColumn("Datum", ColumnKind.Date),
            new ExportColumn("Uhrzeit", ColumnKind.Time),
            new ExportColumn("Art", ColumnKind.Text),
            new ExportColumn("Gast", ColumnKind.Text),
            new ExportColumn("Behandlung", ColumnKind.Text),
            new ExportColumn("Termin", ColumnKind.Text),
            new ExportColumn("Kanal", ColumnKind.Text),
            new ExportColumn("Ergebnis", ColumnKind.Text),
            new ExportColumn("Text", ColumnKind.Text),
            new ExportColumn("Fehler", ColumnKind.Text),
        ],
        [.. entries.Select(e =>
        {
            var at = TimeZoneInfo.ConvertTime(e.At, zone);
            return new object?[]
            {
                DateOnly.FromDateTime(at.DateTime), TimeOnly.FromDateTime(at.DateTime),
                e.Kind == DispatchKind.Reminder ? "Terminerinnerung" : "Wiederbuchung", e.Recipient, e.Subject,
                e.AppointmentStart is { } start ? TimeZoneInfo.ConvertTime(start, zone).ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture) : null,
                e.Channel switch { ReminderChannel.Sms => "SMS", ReminderChannel.WhatsApp => "WhatsApp", _ => "Mail" },
                StateText(e.State), e.Text, e.Error,
            };
        })]);

    private static string StateText(string state) => state switch
    {
        nameof(ReminderState.Sent) => "Gesendet",
        nameof(ReminderState.Failed) => "Fehlgeschlagen",
        nameof(ReminderState.Skipped) => "Entfallen",
        nameof(ReminderState.Queued) => "Wird geschrieben",
        _ => state,
    };
}
