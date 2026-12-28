using AispaStudio.Api.Assistant.Answers;
using AispaStudio.Api.MailIntake.Assistant;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Assistant;

/// <summary>
/// Antwort als Bausteine: jeder Baustein läuft über den Weg, der die Rechte prüft und die Sätze schreibt; die KI wählt nur Art, Name und Zeitraum.
/// </summary>
internal sealed partial class RoleAssistant
{
    private const int PersonDays = 10;
    private const int AppointmentDays = 14;

    private sealed record Composed(List<AssistantBlock> Blocks, List<AssistantSuggestion> Suggestions, IReadOnlyList<AssistantFigure> Figures);

    /// <summary>Die Absicht laut KI, oder <c>null</c>, wenn ihre Antwort ausbleibt oder unbrauchbar ist; das Tageslimit geht an den Aufrufer weiter und zeigt seine eigene Meldung.</summary>
    private async Task<AssistantIntent?> ClassifyAsync(string question, DateTimeOffset now, string timeZone, CancellationToken ct)
    {
        try
        {
            return await classifier.ClassifyAsync(question, now, timeZone, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is not AiLimitException)
        {
            LogUnusable(log, ex);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Die KI hat die Frage nicht brauchbar beantwortet; es bleiben Suche und Hilfe.")]
    private static partial void LogUnusable(ILogger log, Exception ex);

    /// <summary>Die Frage, wenn sie nur aus dem Namen (mit Anrede) einer Person aus dem Team oder eines Gastes besteht, sonst <c>null</c>.</summary>
    private async Task<string?> NamedPersonAsync(string question, CancellationToken ct)
    {
        var text = question.Trim().TrimEnd('?', '.', '!').Trim();
        var tokens = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var name = NameMatch.ParseName(text);
        if (name.IsEmpty || tokens.Length != name.Words.Count + (name.Salutation is null ? 0 : 1))
        {
            return null;
        }

        return (await TeamNamedAsync(text, ct)).Count > 0 || await guests.ExistsAsync(text, ct) ? text : null;
    }

    private async Task<List<Employee>> TeamNamedAsync(string? subject, CancellationToken ct)
    {
        var words = NameMatch.ParseName(subject).Words;
        if (words.Count == 0)
        {
            return [];
        }

        var team = await db.Employees.AsNoTracking().Where(e => e.IsActive).ToListAsync(ct);
        return NameMatch.Best(team, e => NameMatch.Fit(words, e.InHouseName, e.DisplayName, e.PreferredName));
    }

    private async Task<Composed> ComposeAsync(IReadOnlyList<AssistantPart> parts, string question, AnswerContext context, CancellationToken ct)
    {
        var blocks = new List<AssistantBlock>();
        var suggestions = new List<AssistantSuggestion>();
        IReadOnlyList<AssistantFigure> figures = [];
        foreach (var part in parts)
        {
            AssistantBlock block;
            switch (part.Type)
            {
                case AssistantBlockType.Person:
                    block = await PersonPartAsync(part, suggestions, context, ct);
                    break;
                case AssistantBlockType.Appointments:
                    block = await AppointmentsPartAsync(part, context, ct);
                    break;
                case AssistantBlockType.FreeTimes:
                    block = await FreeTimesPartAsync(question, suggestions, context, ct);
                    break;
                case AssistantBlockType.Figures:
                    (block, figures) = await FiguresPartAsync(part, context, ct);
                    break;
                default:
                    var stock = part.Subject is null ? BusinessTopic.StockLow : BusinessTopic.StockLevel;
                    block = await answers.AnswerAsync(new BusinessQuestion(stock, part.Subject ?? question, part.Subject, part.From, part.Until), context, ct);
                    break;
            }

            blocks.Add(block with { Type = part.Type });
        }

        return new(blocks, suggestions, figures);
    }

    private async Task<AssistantBlock> PersonPartAsync(AssistantPart part, List<AssistantSuggestion> suggestions, AnswerContext context, CancellationToken ct)
    {
        if ((await TeamNamedAsync(part.Subject, ct)).Count > 0)
        {
            var from = part.From ?? context.Today;
            var until = part.Until ?? from.AddDays(PersonDays - 1);
            // Ohne Anrede: der Dienstplan sucht jedes Wort im Namen.
            var name = string.Join(' ', NameMatch.ParseName(part.Subject).Words);
            return await answers.AnswerAsync(new BusinessQuestion(BusinessTopic.PersonAvailable, part.Subject!, name, from, until), context, ct);
        }

        if (!context.Has(AccessRight.Book))
        {
            return await answers.AnswerAsync(new BusinessQuestion(BusinessTopic.GuestLastVisit, part.Subject ?? "", part.Subject, null, null), context, ct);
        }

        // Derselbe Gastfinder wie beim Termine-Baustein (Anrede, Tippfehler); Nummer, Mailadresse und Namensteile sucht die Kundensuche.
        var subject = part.Subject ?? "";
        var named = subject.Contains('@', StringComparison.Ordinal) || subject.Any(char.IsDigit)
            ? []
            : (await guests.FindAsync(new BusinessQuestion(BusinessTopic.GuestLastVisit, subject, subject, null, null), context, "Kundenstamm", ct)).Guests;
        var (text, actions, list) = named.Count > 0
            ? await CustomerListAsync(await db.Customers.AsNoTracking().Where(c => named.Select(g => g.Id).Contains(c.Id))
                .OrderBy(c => c.LastName).ThenBy(c => c.FirstName).ToListAsync(ct), context, ct)
            : await FindCustomersAsync(part.Subject, context, ct);
        suggestions.AddRange(actions);
        return list ?? Blocks.NotFound(BusinessTopic.GuestLastVisit, text, "Kundenstamm");
    }

    private async Task<AssistantBlock> AppointmentsPartAsync(AssistantPart part, AnswerContext context, CancellationToken ct)
    {
        const string Topic = nameof(AssistantTask.DayOverview);
        if (!context.Has(AccessRight.ViewCalendar))
        {
            return Blocks.Denied(Topic, "Dieser Zugang sieht den Kalender nicht.");
        }

        if (part.Subject is null)
        {
            return await OverviewAsync(context.Location, part.From ?? context.Today, context.OwnOnly ? context.Access.EmployeeId ?? Guid.Empty : null, null, ct);
        }

        if (await TeamNamedAsync(part.Subject, ct) is not [var employee])
        {
            var detail = part.From is null ? "next" : null;
            return await answers.AnswerAsync(new BusinessQuestion(BusinessTopic.GuestNextVisit, part.Subject, part.Subject, part.From, part.Until, detail), context, ct);
        }

        if (context.OwnOnly && employee.Id != context.Access.EmployeeId)
        {
            return Blocks.Denied(Topic, "Dieser Zugang sieht nur die eigenen Termine.");
        }

        var first = part.From ?? context.Today;
        var from = part.From is null ? context.Now : LocalTime.Day(first, context.Zone).From;
        var until = LocalTime.Day(part.Until ?? first.AddDays(AppointmentDays - 1), context.Zone).Until;
        var appointments = await GuestFinder.Visible(db.Appointments.AsNoTracking(), context).Include(a => a.Treatment).Include(a => a.Customer)
            .Where(a => a.EmployeeId == employee.Id && a.LocationId == context.Location.Id && a.Start >= from && a.Start < until && a.Status != AppointmentStatus.Cancelled)
            .OrderBy(a => a.Start).Take(Blocks.MaxItems).ToListAsync(ct);
        var items = appointments.Select(a =>
        {
            var lead = $"{GuestFinder.Local(a.Start, context):dd.MM.} {context.Time(a.Start)}";
            var show = new AssistantSuggestion(AssistantSuggestionKind.OpenAppointment, $"{lead} {a.Treatment.Name}", a.LocationId, a.TreatmentId, a.EmployeeId,
                a.CustomerId, a.Id, a.Start);
            return new AssistantItem(a.Customer.InHouseName, a.Treatment.Name, lead, show, null, "Im Kalender zeigen");
        }).ToList();
        var count = items.Count == 0 ? "keine Termine" : $"{items.Count} Termin{(items.Count == 1 ? "" : "e")}";
        return Blocks.List(Topic, $"Termine von {employee.InHouseName}: {count}.", $"Kalender des {context.PlaceOf}", items);
    }

    private async Task<AssistantBlock> FreeTimesPartAsync(string question, List<AssistantSuggestion> suggestions, AnswerContext context, CancellationToken ct)
    {
        const string Topic = nameof(AssistantTask.FreeSlots);
        if (!context.Has(AccessRight.ViewCalendar))
        {
            return Blocks.Denied(Topic, "Dieser Zugang sieht den Kalender nicht.");
        }

        // Mit „unknown: false“ liefert die Suche immer eine Antwort (Zeiten oder Rückfrage).
        var (text, actions, list) = (await SlotsAsync(question, context.Location, context.Has(AccessRight.Book), false, ct))!.Value;
        suggestions.AddRange(actions);
        return list ?? Blocks.List(Topic, text, $"Kalender und Dienstplan des Standorts {context.Location.Name}", []);
    }

    private async Task<(AssistantBlock, IReadOnlyList<AssistantFigure>)> FiguresPartAsync(AssistantPart part, AnswerContext context, CancellationToken ct)
    {
        const string Topic = nameof(AssistantTask.Figures);
        if (!context.Has(AccessRight.ViewAmountReports))
        {
            return (Blocks.Denied(Topic, "Auswertungen mit Beträgen brauchen das Recht „Berichte mit Beträgen“."), []);
        }

        var from = part.From ?? context.Today.AddDays(-6);
        var until = part.Until ?? context.Today;
        // Ein laufender Zeitraum endet heute.
        if (from <= context.Today && until > context.Today)
        {
            until = context.Today;
        }

        var (figures, summary) = await FiguresAsync(context.Location, from, until, ct);
        return (Blocks.List(Topic, summary, "Kalender und Kassa", []), figures);
    }

    /// <summary>Die Art des Bausteins zu einem Thema oder einer Art der Frage.</summary>
    internal static AssistantBlockType TypeOf(string topic) => topic switch
    {
        nameof(BusinessTopic.PersonAvailable) or nameof(BusinessTopic.WhoWorks) or nameof(BusinessTopic.PersonBreak) or nameof(BusinessTopic.WhoOffers)
            or nameof(BusinessTopic.DutyHolders) or nameof(BusinessTopic.GuestBalance) or nameof(BusinessTopic.GuestHistory) or nameof(BusinessTopic.GuestAnamnesis)
            or nameof(BusinessTopic.GuestLastVisit) or nameof(AssistantTask.FindCustomer) => AssistantBlockType.Person,
        nameof(BusinessTopic.NextArrivals) or nameof(BusinessTopic.NotCheckedIn) or nameof(BusinessTopic.CancelledToday) or nameof(BusinessTopic.RemainingAppointments)
            or nameof(BusinessTopic.GuestNextVisit) or nameof(BusinessTopic.Waitlist) or nameof(BusinessTopic.CancellationFee)
            or nameof(AssistantTask.DayOverview) => AssistantBlockType.Appointments,
        nameof(BusinessTopic.RoomFree) or nameof(BusinessTopic.RoomFreeTimes) or nameof(AssistantTask.FreeSlots) => AssistantBlockType.FreeTimes,
        nameof(BusinessTopic.StockLevel) or nameof(BusinessTopic.StockLow) or nameof(BusinessTopic.OpenOrders) => AssistantBlockType.Stock,
        nameof(BusinessTopic.DayLoad) or nameof(BusinessTopic.TopTreatments) or nameof(BusinessTopic.TopGuests) or nameof(BusinessTopic.TopTherapist)
            or nameof(BusinessTopic.Utilization) or nameof(BusinessTopic.RevenueByTreatment) or nameof(BusinessTopic.NoShows)
            or nameof(AssistantTask.Figures) => AssistantBlockType.Figures,
        _ => AssistantBlockType.Info,
    };
}
