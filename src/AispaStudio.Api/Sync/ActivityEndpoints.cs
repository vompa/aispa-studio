using AispaStudio.Api.Access;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Sync;

/// <summary>
/// Verlauf je Standort für die Seite „Verlauf“ (Arbeitsanweisung Verlauf, Aufgabe A): alles, was im Betrieb passiert ist, seitenweise, neueste zuerst. Die Rechte
/// folgen den Verlauf-Endpunkten je Datensatz (<see cref="HistoryEndpoints"/>, ADR 0082 Punkt 5): Termine, Kunden und Behandlungen mit dem Kalenderrecht, Zahlungen
/// und Anfragen mit dem Recht der Kassa und der Anfragen (Termine buchen), Dienstplan, Zugänge und Firmendaten nur für Inhaber und Manager. Arten außerhalb der Rechte fehlen still; 403 nur, wenn ausschließlich
/// verbotene Arten angefragt sind.
/// </summary>
internal static class ActivityEndpoints
{
    private const string PaymentsOnly = "Zahlungen im Verlauf sieht, wer die Kassa sieht.";

    private const string RequestsOnly = "Anfragen im Verlauf sieht, wer die Anfragen sieht.";

    private static readonly ActivityKind[] CalendarKinds =
    [
        ActivityKind.Booked, ActivityKind.Moved, ActivityKind.Cancelled, ActivityKind.Restored, ActivityKind.StatusChanged, ActivityKind.AppointmentChanged,
        ActivityKind.CustomerCreated, ActivityKind.CustomerChanged, ActivityKind.TreatmentChanged,
    ];

    internal static readonly ActivityKind[] PaymentKinds = [ActivityKind.Paid, ActivityKind.Deposit, ActivityKind.ReceiptVoided];

    private static readonly ActivityKind[] RequestKinds = [ActivityKind.Request];

    private static readonly ActivityKind[] LeadershipKinds = [ActivityKind.RosterChanged, ActivityKind.AccessChanged, ActivityKind.CompanyChanged, ActivityKind.Exported, ActivityKind.Imported];

    /// <summary>Welche Arten dieser Zugang sehen darf; die App zeigt nur dafür Chips.</summary>
    public static IReadOnlySet<ActivityKind> AllowedKinds(UserAccess access)
    {
        var allowed = new HashSet<ActivityKind>(CalendarKinds);
        if (access.Has(AccessRight.Book))
        {
            allowed.UnionWith(PaymentKinds);
            allowed.UnionWith(RequestKinds);
        }

        if (access.IsOwnerLevel)
        {
            allowed.UnionWith(LeadershipKinds);
        }

        return allowed;
    }

    /// <summary>Die Filter der Seite, wie sie die Liste und der Export gemeinsam annehmen.</summary>
    internal sealed record Filter(
        DateOnly? From, DateOnly? Until, ActivityKind[]? Kinds, string? Actor, ActivityChannel? Channel, Guid? CustomerId, string? Search,
        TimeOnly? TimeFrom = null, TimeOnly? TimeUntil = null, Guid? AppointmentId = null, DateOnly? AppointmentDay = null);

    /// <summary>Die Anfrage an den Verlauf: die angefragten Arten auf die erlaubten beschränkt; <c>null</c>, wenn ausschließlich verbotene Arten angefragt sind (dann 403 mit <paramref name="forbidden"/>).</summary>
    internal static ActivityFeed.Query? QueryFor(
        IReadOnlyList<Guid> locationIds, Filter filter, IReadOnlySet<ActivityKind> allowed, long? before, int take, bool excludeHealth, out string? forbidden)
    {
        forbidden = null;
        var requested = filter.Kinds is { Length: > 0 } ? filter.Kinds.ToHashSet() : null;
        if (requested is not null && !requested.Overlaps(allowed))
        {
            forbidden = requested.IsSubsetOf(PaymentKinds) ? PaymentsOnly : requested.IsSubsetOf(RequestKinds) ? RequestsOnly : HistoryEndpoints.LeadershipOnly;
            return null;
        }

        var effective = requested is null ? allowed : requested.Intersect(allowed).ToHashSet();
        return new ActivityFeed.Query(locationIds, filter.From, filter.Until, effective, string.IsNullOrWhiteSpace(filter.Actor) ? null : filter.Actor, filter.Channel,
            filter.CustomerId, string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim(), before, take, excludeHealth, filter.TimeFrom, filter.TimeUntil, filter.AppointmentId,
            Visible: allowed, AppointmentDay: filter.AppointmentDay);
    }

    /// <summary>Die Tagessummen sind Zahlen des Tagesabschlusses und gibt der Server nur mit „Berichte mit Beträgen“ heraus; die einzelnen Zahlungszeilen bleiben für alle mit Zahlungsrecht sichtbar.</summary>
    private static ActivityPage WithoutAmountsUnlessAllowed(ActivityPage page, UserAccess access) =>
        access.Has(AccessRight.ViewAmountReports) ? page : page with { DaySums = null };

    private const string ListSummary = "Neueste zuerst: Buchungen, Verschiebungen, Stornos, Status, Zahlungen (auch Verkäufe ohne Termin), Anfragen, Kunden, Behandlungen, Dienstplan und Zugänge "
        + "mit Filtern nach Zeitraum (Ortszeit), Uhrzeit (timeFrom bis timeUntil, an jedem Tag des Zeitraums; timeFrom nach timeUntil gilt über Mitternacht), Arten, Person, Kanal, Gast, Termin (appointmentId), Termintag (appointmentDay) und Suchtext; seitenweise über before und take (höchstens 200). "
        + "appointmentDay zeigt nur Einträge zu Terminen, die an diesem Tag (Ortszeit) beginnen, gleich wann der Eintrag entstand (zum Beispiel alle Stornos der Termine eines Tages); Zahlungen und Anfragen fehlen dann. "
        + "Arten außerhalb der Rechte fehlen; 403 nur, wenn ausschließlich verbotene Arten angefragt sind. "
        + "Die erste Seite (ohne before) nennt zusätzlich die Treffer je Art ohne den Filter Art (kindCounts) und die Tagessummen der Zahlungen und Stornos (daySums, nur mit dem Recht „Berichte mit Beträgen“) sowie die Zahl der Treffer (matching) und der Einträge ohne die übrigen Filter (all). ";

    public static IEndpointRouteBuilder MapActivityEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/locations/{locationId:guid}/history", AispaStudio.Api.System.StartupBoundHandler.Of(async Task<IResult> (
                Guid locationId, DateOnly? from, DateOnly? until, ActivityKind[]? kinds, string? actor, ActivityChannel? channel, Guid? customerId, string? search,
                TimeOnly? timeFrom, TimeOnly? timeUntil, Guid? appointmentId, DateOnly? appointmentDay, long? before, int? take, AccessService accessService, ActivityFeed feed, CancellationToken ct) =>
            {
                var access = (await accessService.CurrentAsync(ct))!;
                var query = QueryFor([locationId], new Filter(from, until, kinds, actor, channel, customerId, search, timeFrom, timeUntil, appointmentId, appointmentDay), AllowedKinds(access), before, Math.Clamp(take ?? 50, 1, 200),
                    excludeHealth: false, out var forbidden);
                if (query is null)
                {
                    return PermissionExtensions.Forbidden(forbidden!);
                }

                return await feed.ReadAsync(query, ct) is { } page ? TypedResults.Ok(WithoutAmountsUnlessAllowed(page, access)) : TypedResults.NotFound();
            }))
            .WithTags("Verlauf")
            .WithName("GetLocationHistory")
            .WithSummary("Verlauf eines Standorts. " + ListSummary + "Jeder Eintrag nennt seinen Standort (locationName), außer mandantenweite Einträge.")
            .Produces<ActivityPage>().ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status403Forbidden)
            .RequirePermission(AccessRight.ViewCalendar);

        routes.MapGet("/api/history", AispaStudio.Api.System.StartupBoundHandler.Of(async Task<IResult> (
                DateOnly? from, DateOnly? until, ActivityKind[]? kinds, string? actor, ActivityChannel? channel, Guid? customerId, string? search,
                TimeOnly? timeFrom, TimeOnly? timeUntil, Guid? appointmentId, DateOnly? appointmentDay, long? before, int? take, AccessService accessService, ActivityFeed feed, CancellationToken ct) =>
            {
                var access = (await accessService.CurrentAsync(ct))!;
                var query = QueryFor(await feed.VisibleLocationsAsync(access, ct), new Filter(from, until, kinds, actor, channel, customerId, search, timeFrom, timeUntil, appointmentId, appointmentDay), AllowedKinds(access), before,
                    Math.Clamp(take ?? 50, 1, 200), excludeHealth: false, out var forbidden);
                return query is null ? PermissionExtensions.Forbidden(forbidden!) : TypedResults.Ok(WithoutAmountsUnlessAllowed((await feed.ReadAsync(query, ct))!, access));
            }))
            .WithTags("Verlauf")
            .WithName("GetHistory")
            .WithSummary("Verlauf aller Standorte, auf die die angemeldete Person Zugriff hat. " + ListSummary
                + "Einträge anderer Standorte fehlen; mandantenweite Einträge (Kunden, Behandlungen, Zugänge, Firmendaten) stehen einmal darin.")
            .Produces<ActivityPage>().ProducesProblem(StatusCodes.Status403Forbidden)
            .RequirePermission(AccessRight.ViewCalendar);

        return routes;
    }
}
