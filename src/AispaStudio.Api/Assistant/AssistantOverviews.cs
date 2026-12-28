using AispaStudio.Api.Access;
using AispaStudio.Api.Assistant.Answers;
using AispaStudio.Api.Data;
using AispaStudio.Api.Reporting;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Assistant;

/// <summary>Der Überblick beim Öffnen des Assistenten, aus Tagesbriefing und Kalender, nach Rechten gefiltert.</summary>
internal sealed class AssistantOverviews(
    AispaDbContext db,
    DailyReports reports,
    BusinessAnswers answers,
    IAssistantAvailability availability,
    TimeProvider time)
{
    public async Task<AssistantOverview> ForAsync(UserAccess access, Guid? locationId, CancellationToken ct)
    {
        var ai = await availability.AiConfiguredAsync(ct);
        var locations = (await db.Locations.AsNoTracking().OrderBy(l => l.Name).ToListAsync(ct)).Where(l => access.CanSee(l.Id)).ToList();
        var location = locations.FirstOrDefault(l => l.Id == locationId) ?? locations.FirstOrDefault();
        // Das Backoffice hat keinen Kalender (ADR 0070).
        if (location is null || !access.Has(AccessRight.ViewCalendar))
        {
            return new(ai, [], [], []);
        }

        var zone = LocalTime.Zone(location.TimeZone);
        var now = time.GetUtcNow();
        var context = new AnswerContext(access, location, zone, now, LocalTime.LocalDate(now, zone));
        var next = await answers.AnswerAsync(new BusinessQuestion(BusinessTopic.NextArrivals, "", null, null, null), context, ct);
        var (action, figures) = access.Has(AccessRight.Book)
            ? await ForReceptionAsync(location, context.Today, ct)
            : (new List<AssistantItem>(), await OwnDayAsync(context, ct));
        return new(ai, action, figures, next.Items ?? []);
    }

    private async Task<(List<AssistantItem>, List<AssistantFigure>)> ForReceptionAsync(Location location, DateOnly today, CancellationToken ct)
    {
        var briefing = (await reports.BriefingAsync(location.Id, today, ct))!;
        var action = briefing.ActionNeeded.Select(i => new AssistantItem(i.Text, null, null,
            i.AppointmentId is { } id
                ? new AssistantSuggestion(AssistantSuggestionKind.OpenAppointment, i.Text, location.Id, null, null, null, id, i.At)
                : null,
            null, i.AppointmentId is null ? "" : "Im Kalender zeigen")).ToList();
        var onDuty = briefing.Staff.Count(s => s.State == "Dienst");
        return (action,
        [
            Figure("Termine", briefing.Appointments.ToString(AnswerContext.German)),
            Figure("Auslastung", $"{briefing.Utilization} %"),
            Figure("Im Dienst", onDuty.ToString(AnswerContext.German)),
            Figure("Abwesend", (briefing.Staff.Count - onDuty).ToString(AnswerContext.German)),
        ]);
    }

    private async Task<List<AssistantFigure>> OwnDayAsync(AnswerContext context, CancellationToken ct)
    {
        var (from, until) = LocalTime.Day(context.Today, context.Zone);
        var count = await GuestFinder.Visible(db.Appointments.AsNoTracking(), context)
            .CountAsync(a => a.LocationId == context.Location.Id && a.Start >= from && a.Start < until && a.Status != AppointmentStatus.Cancelled, ct);
        return [Figure("Ihre Termine heute", count.ToString(AnswerContext.German))];
    }

    private static AssistantFigure Figure(string label, string value) => new(label, value, null);
}
