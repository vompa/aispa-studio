using System.Globalization;
using System.Text.Json;
using AispaStudio.Api.Access;
using AispaStudio.Api.Data;
using AispaStudio.Api.Online;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace AispaStudio.Api.Sync;

/// <summary>
/// Verlauf eines Standorts für die Seite „Verlauf“ (Arbeitsanweisung Verlauf, Aufgabe A): die Zeilen aus <c>sync.history</c> (ADR 0082) und die Zahlungen aus der Kassa
/// aus der Kassa in einer Reihenfolge, neueste zuerst, gefiltert und seitenweise. Filtern, Suchen und Seiten rechnet die Datenbank: eine Abfrage mit festen
/// Bedingungstexten und allen Werten als Parameter liefert die Schlüssel der Seite (Zeit, Nummer, Art); danach werden nur diese Zeilen gelesen und mit den
/// vorhandenen Satzbildnern (<see cref="EntityHistory"/>, <see cref="AppointmentHistory"/>, <see cref="PaymentHistory"/>) beschrieben, damit Termin-Panel,
/// Kundenkarte und Verlaufsseite denselben Wortlaut zeigen. Der Seitenzeiger ist die Nummer der letzten Zeile; Belege tragen eine negative Pseudo-Nummer.
/// </summary>
internal sealed class ActivityFeed(
    AispaDbContext db, OnlineDbContext online, TenantContext tenants, EntityHistory entities, AppointmentHistory appointments, PaymentHistory payments, ICancellationDeadlines cancellationDeadlines)
{
    /// <summary>
    /// Die Anfrage der Seite; <c>Kinds</c> sind die Arten, die diese Person sehen darf und angefragt hat, <c>LocationIds</c> die Standorte (einer oder alle mit Zugriff);
    /// <c>ExcludeHealth</c> lässt Zeilen zu Gesundheitsdaten (Schema <c>health</c>) weg, wie der Export es verlangt.
    /// <c>TimeFrom</c>/<c>TimeUntil</c> begrenzen die Uhrzeit (Ortszeit) an jedem Tag des Zeitraums, <c>TimeFrom</c> von, <c>TimeUntil</c> bis ausschließlich; ist <c>TimeFrom</c> später als
    /// <c>TimeUntil</c>, gilt die Spanne über Mitternacht. <c>AppointmentId</c> beschränkt auf einen Termin mit seinen Zahlungen. <c>Visible</c> sind alle Arten, die die Person sehen darf
    /// (Grundlage der Trefferzahlen je Art; ohne Angabe <c>Kinds</c>); <c>WithTotals</c> schaltet Trefferzahlen und Tagessummen auf der ersten Seite ein.
    /// <c>AppointmentDay</c> beschränkt auf Einträge zu Terminen, die an diesem Tag (Ortszeit) beginnen, gleich wann der Eintrag entstand; Zahlungen und Anfragen fehlen dann.
    /// </summary>
    public sealed record Query(
        IReadOnlyList<Guid> LocationIds, DateOnly? From, DateOnly? Until, IReadOnlySet<ActivityKind> Kinds, string? Actor, ActivityChannel? Channel, Guid? CustomerId,
        string? Search, long? Before, int Take, bool ExcludeHealth = false, TimeOnly? TimeFrom = null, TimeOnly? TimeUntil = null, Guid? AppointmentId = null,
        IReadOnlySet<ActivityKind>? Visible = null, bool WithTotals = true, DateOnly? AppointmentDay = null);

    private sealed class TotalRow
    {
        public required string Kind { get; init; }
        public DateOnly? Day { get; init; }
        public int Count { get; init; }
        public decimal Amount { get; init; }
    }

    private sealed record LocationFact(Guid Id, string Name, string TimeZone);

    private static readonly string[] RosterTables = ["RosterDays", "RosterDayEntries"];

    /// <summary>Die Standorte dieses Mandanten, auf die der Zugang zugreift, nach Namen.</summary>
    public async Task<IReadOnlyList<Guid>> VisibleLocationsAsync(UserAccess access, CancellationToken ct) =>
        [.. (await db.Locations.AsNoTracking().OrderBy(l => l.Name).Select(l => l.Id).ToListAsync(ct)).Where(access.CanSee)];

    /// <summary>Zeitzone für Zeiträume und Uhrzeiten: die des ersten der Standorte nach Namen; <c>null</c>, wenn keiner davon zum Mandanten gehört.</summary>
    public async Task<TimeZoneInfo?> ZoneAsync(IReadOnlyList<Guid> locationIds, CancellationToken ct) =>
        (await FactsAsync(locationIds, ct)).FirstOrDefault() is { } first ? LocalTime.Zone(first.TimeZone) : null;

    private async Task<List<LocationFact>> FactsAsync(IReadOnlyList<Guid> locationIds, CancellationToken ct) =>
        await db.Locations.AsNoTracking().Where(l => locationIds.Contains(l.Id)).OrderBy(l => l.Name).Select(l => new LocationFact(l.Id, l.Name, l.TimeZone)).ToListAsync(ct);

    /// <summary><c>null</c>, wenn es keinen der Standorte (für diesen Mandanten) gibt; ohne Standorte ist die Seite leer.</summary>
    public async Task<ActivityPage?> ReadAsync(Query query, CancellationToken ct)
    {
        if (query.LocationIds.Count == 0)
        {
            return new ActivityPage([], null, []);
        }

        var locations = await FactsAsync(query.LocationIds, ct);
        if (locations.Count == 0 || tenants.TenantId is not { } tenantId)
        {
            return null;
        }

        var zone = LocalTime.Zone(locations[0].TimeZone);
        var locationIds = locations.Select(l => l.Id).ToArray();
        var staff = await db.Employees.AsNoTracking().Where(e => e.WorkingHours.Any(w => locationIds.Contains(w.LocationId))).Select(e => e.Id.ToString()).ToArrayAsync(ct);
        var keys = await KeysAsync(query, locationIds, tenantId, zone, staff, ct);
        var actors = await ActorsAsync(query, locationIds, tenantId, zone, staff, ct);
        var more = keys.Count > query.Take;
        var page = keys.Take(query.Take).ToList();

        var seqs = page.Where(k => k.Receipt is null).Select(k => k.Seq).ToArray();
#pragma warning disable EF1002
        var rows = seqs.Length == 0
            ? []
            : await db.Database.SqlQueryRaw<HistoryRow>($$"""SELECT {{HistoryRow.Columns}} FROM sync.history h WHERE h.seq = ANY ({0})""", seqs).ToDictionaryAsync(r => r.Seq, ct);
#pragma warning restore EF1002
        var events = (await payments.ForReceiptsAsync([.. page.Select(k => k.Receipt).OfType<Guid>()], ct)).ToDictionary(e => e.ReceiptId);

        var appointmentRows = page.Select(k => rows.GetValueOrDefault(k.Seq)).OfType<HistoryRow>().Where(r => r.Table == "Appointments").ToList();
        var otherRows = page.Select(k => rows.GetValueOrDefault(k.Seq)).OfType<HistoryRow>().Where(r => r.Table != "Appointments").ToList();
        var facts = await AppointmentFactsAsync(appointmentRows, ct);
        var appointmentTexts = await appointments.DescribeAsync(appointmentRows, r => facts[r.Seq].Source, zone, ct);
        var otherTexts = await entities.DescribeAsync(otherRows, ct);
        var described = appointmentRows.Select((r, i) => (r.Seq, Text: appointmentTexts[i])).Concat(otherRows.Select((r, i) => (r.Seq, Text: otherTexts[i])))
            .ToDictionary(p => p.Seq, p => p.Text);

        var userIds = rows.Values.Select(r => r.UserId).Concat(rows.Values.Where(r => r.Table == "StaffAccess").Select(r => r.Subject)).OfType<string>().Distinct().ToList();
        var people = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);
        var customerIds = rows.Values.Select(r => r.CustomerId).Concat(facts.Values.Select(f => f.CustomerId)).Concat(events.Values.Select(e => e.CustomerId))
            .OfType<Guid>().Distinct().ToList();
        var customers = await db.Customers.AsNoTracking().Where(c => customerIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => PersonNames.InHouse(c.FirstName, c.LastName, c.PreferredName), ct);
        var treatmentIds = facts.Values.Select(f => f.TreatmentId).Concat(rows.Values.Select(TreatmentSubject)).Concat(events.Values.SelectMany(e => e.Appointments).Select(a => (Guid?)a.TreatmentId)).OfType<Guid>().Distinct().ToList();
        var treatmentNames = await db.Treatments.AsNoTracking().Where(t => treatmentIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.Name, ct);
        var employeeIds = facts.Values.Select(f => f.EmployeeId).Concat(rows.Values.Select(RosterSubject)).Concat(events.Values.SelectMany(e => e.Appointments).Select(a => (Guid?)a.EmployeeId)).OfType<Guid>().Distinct().ToList();
        var employeeNames = await db.Employees.AsNoTracking().Where(e => employeeIds.Contains(e.Id)).ToDictionaryAsync(e => e.Id, e => e.DisplayName, ct);
        var deadlines = await cancellationDeadlines.HoursForAsync(
            [.. facts.Values.Where(f => f.Id is not null).Select(f => (f.Id!.Value, f.LocationId ?? locations[0].Id))], ct);

        var locationNames = await LocationNamesAsync(page, rows, facts, ct);
        var money = await AppointmentMoneyAsync(
            page.Select(k => rows.GetValueOrDefault(k.Seq)).OfType<HistoryRow>().Where(r => facts.ContainsKey(r.Seq) && IsCancelledOrNoShow(r)).Select(r => facts[r.Seq].Id), ct);

        var items = new List<ActivityEntry>(page.Count);
        foreach (var key in page)
        {
            if (key.Receipt is { } receiptId)
            {
                if (events.TryGetValue(receiptId, out var e))
                {
                    items.Add(new ActivityEntry(e.Seq, e.At, e.Kind, e.Text, e.Actor, e.Channel, e.CustomerId, Name(customers, e.CustomerId), e.AppointmentId, e.TreatmentId, null, [], null,
                        e.ReceiptId, Amount: e.Amount, PaymentMethod: e.Method, ReceiptNumber: e.ReceiptNumber, TreatmentName: NameOf(treatmentNames, e.First?.TreatmentId),
                        EmployeeName: NameOf(employeeNames, e.First?.EmployeeId), AppointmentStart: e.First?.Start, LocationName: locationNames.GetValueOrDefault(e.Seq),
                        MoreTreatments: e.Appointments.Count > 1 ? e.Appointments.Count - 1 : null, OriginalReceiptNumber: e.OriginalReceiptNumber, IsNoShowFee: e.IsNoShowFee ? true : null,
                        OriginalReceiptId: e.OriginalReceiptId, OriginalReceiptIssuedAt: e.OriginalReceiptIssuedAt,
                        Treatments: e.Appointments.Count > 1
                            ? [.. e.Appointments.Select(a => new ActivityTreatment(NameOf(treatmentNames, a.TreatmentId), NameOf(employeeNames, a.EmployeeId), a.Start))]
                            : null,
                        ActorInText: InText(e.Actor)));
                }

                continue;
            }

            if (!rows.TryGetValue(key.Seq, out var row) || !Enum.TryParse<ActivityKind>(key.Kind, out var kind))
            {
                continue;
            }

            var text = described[row.Seq];
            var actor = row.UserId is { } userId ? people.GetValueOrDefault(userId, HistoryActor.DeletedPersonName) : null;
            var channel = ChannelOf(HistoryActor.Channel(row.Channel));
            var fact = facts.GetValueOrDefault(row.Seq);
            var treatmentId = fact?.TreatmentId ?? TreatmentSubject(row);
            var employeeId = fact?.EmployeeId ?? RosterSubject(row);
            var employeeName = row is { Table: "StaffAccess", Subject: { } account } ? people.GetValueOrDefault(account) : NameOf(employeeNames, employeeId);
            var customerId = row.CustomerId ?? fact?.CustomerId;
            var requestId = row.Table == "InboundMails" ? IdOf(row.RowKey) : null;
            var appointmentId = fact?.Id ?? (requestId is null ? null : GuidInContext(row.Context, "AppointmentId"));
            var deadline = TimeSpan.FromHours(fact?.Id is { } appointment ? deadlines[appointment] : 0);
            bool? late = kind == ActivityKind.Cancelled && fact?.Start is { } start
                ? deadline > TimeSpan.Zero && row.ChangedAt <= start && start - row.ChangedAt < deadline
                : null;
            var owed = fact?.Id is { } factId ? money.GetValueOrDefault(factId) : null;
            var isCancelledOrNoShow = IsCancelledOrNoShow(row);
            items.Add(new ActivityEntry(row.Seq, row.ChangedAt, kind, WithoutKind(kind, text.Text), actor, channel, customerId, Name(customers, customerId), appointmentId, treatmentId, employeeId,
                text.Values, late, RequestId: requestId, TreatmentName: NameOf(treatmentNames, treatmentId), EmployeeName: employeeName,
                AppointmentStart: fact?.Start, LocationName: locationNames.GetValueOrDefault(row.Seq),
                FeeAmount: isCancelledOrNoShow ? owed?.FeeAmount : null, FeeReceiptNumber: isCancelledOrNoShow ? owed?.FeeReceiptNumber : null,
                UnrefundedDeposit: isCancelledOrNoShow ? owed?.UnrefundedDeposit : null, ActorInText: InText(actor)));
        }

        var totals = query is { Before: null, WithTotals: true } ? await TotalsAsync(query, locationIds, tenantId, zone, staff, ct) : null;
        return new ActivityPage(items, more && page.Count > 0 ? page[^1].Seq : null, actors, totals?.KindCounts, totals?.DaySums, totals?.Matching, totals?.All);
    }

    private static ActivityDaySum DaySum(DateOnly day, List<(string Currency, TotalRow Row)> rows)
    {
        var currencies = rows.Where(r => r.Row.Amount != 0).Select(r => r.Currency).Distinct().ToList();
        if (currencies.Count > 1)
        {
            return new ActivityDaySum(day, null, null);
        }

        return new ActivityDaySum(day, rows.Where(r => r.Row.Kind != nameof(ActivityKind.ReceiptVoided)).Sum(r => r.Row.Amount),
            rows.Where(r => r.Row.Kind == nameof(ActivityKind.ReceiptVoided)).Sum(r => r.Row.Amount), currencies.FirstOrDefault() ?? rows[0].Currency);
    }

    private static string? InText(string? actor) => actor == HistoryActor.DeletedPersonName ? HistoryActor.DeletedPerson : null;

    /// <summary>„Export“ und „Import“ stehen schon als Art vor dem Satz; im Satz stünde das Wort doppelt („Export · Export Kundenliste“).</summary>
    private static string WithoutKind(ActivityKind kind, string text) => kind switch
    {
        ActivityKind.Exported => text["Export ".Length..],
        ActivityKind.Imported => text["Import ".Length..],
        _ => text,
    };

    private sealed record Totals(IReadOnlyDictionary<ActivityKind, int> KindCounts, IReadOnlyList<ActivityDaySum>? DaySums, int Matching, int All);

    /// <summary>
    /// Trefferzahlen je erlaubter Art (alle Filter außer „Art“), die Zahl aller Treffer, die Zahl ohne Filter und Tagessummen der Zahlungen (alle Filter) über dieselbe Feed-Tabelle wie die Liste; die Beträge sind die
    /// der Einträge (<see cref="FeedCte"/>, Spalte <c>amount</c>). Tagessummen fehlen, wenn die Person keine Zahlungen sehen darf.
    /// </summary>
    private async Task<Totals> TotalsAsync(Query query, Guid[] locationIds, Guid tenantId, TimeZoneInfo zone, string[] staff, CancellationToken ct)
    {
        var visible = query.Visible ?? query.Kinds;
        var rows = await RowsAsync(query, locationIds);
        var counts = visible.ToDictionary(k => k, _ => 0);
        foreach (var row in rows)
        {
            counts[Enum.Parse<ActivityKind>(row.Kind)] += row.Count;
        }

        // Der Rahmen ohne die Filter der Liste: Standort und Zeitraum oder Termintag. Ohne Filter sind es dieselben Einträge, dann fragt niemand ein zweites Mal.
        var frame = query with { Actor = null, Channel = null, CustomerId = null, Search = null, TimeFrom = null, TimeUntil = null, AppointmentId = null };
        var unfiltered = frame == query ? counts.Values.Sum() : (await RowsAsync(frame, locationIds)).Sum(r => r.Count);
        var matching = counts.Where(c => query.Kinds.Contains(c.Key)).Sum(c => c.Value);
        if (!visible.Overlaps(ActivityEndpoints.PaymentKinds))
        {
            return new Totals(counts, null, matching, unfiltered);
        }

        // Je Währung eigens gezählt: Ein Tag hat nur dann eine Summe, wenn seine Zahlungen aus Standorten einer Währung kommen.
        var currencies = (await db.Locations.AsNoTracking().Where(l => locationIds.Contains(l.Id)).Select(l => new { l.Id, l.Currency }).ToListAsync(ct))
            .GroupBy(l => l.Currency, l => l.Id).ToList();
        var paid = new List<(string Currency, TotalRow Row)>();
        foreach (var currency in currencies)
        {
            var own = currencies.Count == 1 ? rows : await RowsAsync(query, [.. currency]);
            paid.AddRange(own.Where(r => r.Day is not null && query.Kinds.Contains(Enum.Parse<ActivityKind>(r.Kind))).Select(r => (currency.Key, r)));
        }

        var days = paid.GroupBy(p => p.Row.Day!.Value).OrderByDescending(g => g.Key).Select(g => DaySum(g.Key, [.. g])).ToList();
        return new Totals(counts, days, matching, unfiltered);

        async Task<List<TotalRow>> RowsAsync(Query filters, Guid[] locations)
        {
#pragma warning disable EF1002
            return await db.Database.SqlQueryRaw<TotalRow>(TotalsSql, Parameters(filters with { Kinds = visible }, locations, tenantId, zone, staff, filters.Actor)).ToListAsync(ct);
#pragma warning restore EF1002
        }
    }

    /// <summary>Rezeption (Team, Mitarbeiter-App), online vom Gast, Terminannahme über einen Kanal oder die KI, sonst Hintergrund (Job, Abgleich). Gegenstück zum SQL in <see cref="KeysAsync"/>.</summary>
    internal static ActivityChannel ChannelOf(ChangeChannel channel) => channel switch
    {
        ChangeChannel.Team or ChangeChannel.StaffApp => ActivityChannel.Reception,
        ChangeChannel.Online => ActivityChannel.Online,
        ChangeChannel.Job or ChangeChannel.Sync => ActivityChannel.Background,
        _ => ActivityChannel.Assistant,
    };

    private sealed record AppointmentMoney(decimal? FeeAmount, string? FeeReceiptNumber, decimal? UnrefundedDeposit);

    /// <summary>Der Termin wurde storniert oder als nicht erschienen markiert (Zeile mit Statuswechsel auf <c>Cancelled</c> oder <c>NoShow</c>).</summary>
    private static bool IsCancelledOrNoShow(HistoryRow row)
    {
        if (row is not { Table: "Appointments", Operation: "U", Changes: { } changes })
        {
            return false;
        }

        using var document = JsonDocument.Parse(changes);
        return document.RootElement.TryGetProperty("Status", out var status) && status.ValueKind == JsonValueKind.Array && status.GetArrayLength() == 2
            && status[1].GetString() is nameof(AppointmentStatus.Cancelled) or nameof(AppointmentStatus.NoShow);
    }

    /// <summary>
    /// Zu stornierten und nicht erschienenen Terminen: die belastete Ausfallgebühr (Kartengarantie im Online-Modul; ohne das Modul ist die Tabelle leer) mit Beleg und die
    /// Anzahlung, die weder storniert (<c>VoidedAt</c>) noch auf eine Rechnung angerechnet ist (<c>SettledOnReceiptId</c>); ob sie einbehalten wird, entscheidet <see cref="Deposits"/>, nicht der Verlauf.
    /// </summary>
    private async Task<Dictionary<Guid, AppointmentMoney>> AppointmentMoneyAsync(IEnumerable<Guid?> appointmentIds, CancellationToken ct)
    {
        var ids = appointmentIds.OfType<Guid>().Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        var guarantees = await online.CardGuarantees.AsNoTracking().Where(g => ids.Contains(g.AppointmentId) && g.Status == CardGuaranteeStatus.Charged && g.ReceiptId != null)
            .Select(g => new { g.AppointmentId, g.FeeAmount, ReceiptId = g.ReceiptId!.Value, Note = g.Error }).ToListAsync(ct);
        var receiptIds = guarantees.Select(g => g.ReceiptId).ToList();
        var numbers = receiptIds.Count == 0
            ? []
            : await db.Receipts.AsNoTracking().Where(r => receiptIds.Contains(r.Id)).Join(db.CashRegisters, r => r.RegisterId, c => c.Id, (r, c) => new { r.Id, c.Code, r.Number, r.Total })
                .ToDictionaryAsync(r => r.Id, r => (Number: $"{r.Code} Nr. {r.Number}", r.Total), ct);
        var open = (await db.AppointmentDeposits.AsNoTracking().Where(d => ids.Contains(d.AppointmentId) && d.VoidedAt == null && d.SettledOnReceiptId == null)
            .Select(d => new { d.AppointmentId, d.Amount }).ToListAsync(ct)).GroupBy(d => d.AppointmentId).ToDictionary(g => g.Key, g => g.Sum(d => d.Amount));

        var fee = guarantees.GroupBy(g => g.AppointmentId).ToDictionary(g => g.Key, g => g.First());
        return ids.Where(id => fee.ContainsKey(id) || open.ContainsKey(id)).ToDictionary(id => id, id => new AppointmentMoney(
            // Ein Vermerk an der belasteten Gebühr heißt Teilerstattung: Dann gilt der Betrag des Belegs.
            fee.TryGetValue(id, out var charged) ? charged.Note is not null && numbers.TryGetValue(charged.ReceiptId, out var booked) ? booked.Total : charged.FeeAmount : null,
            fee.TryGetValue(id, out var feeOf) && numbers.TryGetValue(feeOf.ReceiptId, out var receipt) ? receipt.Number : null,
            open.TryGetValue(id, out var unrefunded) ? unrefunded : null));
    }

    private static string? Name(Dictionary<Guid, string> customers, Guid? customerId) => customerId is { } id ? customers.GetValueOrDefault(id) : null;

    private static string? NameOf(Dictionary<Guid, string> names, Guid? id) => id is { } known ? names.GetValueOrDefault(known) : null;

    private static Guid? TreatmentSubject(HistoryRow row) => row.Table is "Treatments" or "TreatmentLocationPrices" or "TreatmentPriceRules" ? GuidOf(row.Subject) : null;

    private static Guid? RosterSubject(HistoryRow row) => RosterTables.Contains(row.Table) ? GuidOf(row.Subject) : null;

    private static Guid? GuidOf(string? value) => Guid.TryParse(value, out var id) ? id : null;

    /// <summary>
    /// Der Name des Standorts je Eintrag (Schlüssel: Nummer des Eintrags): Termine, Dienstplan und Anfragen aus Verlaufszeile oder Datensatz, Zahlungen über die Kassa des Belegs.
    /// Mandantenweite Einträge (Kunden, Behandlungen, Zugänge, Firmendaten, Exporte und Importe) haben keinen.
    /// </summary>
    private async Task<Dictionary<long, string>> LocationNamesAsync(List<FeedKey> page, Dictionary<long, HistoryRow> rows, Dictionary<long, AppointmentFact> facts, CancellationToken ct)
    {
        var bySeq = facts.Where(f => f.Value.LocationId is not null).ToDictionary(f => f.Key, f => f.Value.LocationId!.Value);
        foreach (var row in rows.Values.Where(r => RosterTables.Contains(r.Table)))
        {
            if (GuidInContext(row.Context, "LocationId") is { } rosterLocation)
            {
                bySeq[row.Seq] = rosterLocation;
            }
        }

        var mailRows = rows.Values.Where(r => r.Table == "InboundMails").ToList();
        var mailIds = mailRows.Select(r => IdOf(r.RowKey)).OfType<Guid>().Distinct().ToList();
        var mailLocations = mailIds.Count == 0
            ? []
            : await db.InboundMails.AsNoTracking().Where(m => mailIds.Contains(m.Id) && m.LocationId != null).ToDictionaryAsync(m => m.Id, m => m.LocationId!.Value, ct);
        foreach (var row in mailRows)
        {
            var location = IdOf(row.RowKey) is { } id && mailLocations.TryGetValue(id, out var stored) ? stored : GuidInContext(row.Context, "LocationId");
            if (location is { } known)
            {
                bySeq[row.Seq] = known;
            }
        }

        var receiptIds = page.Select(k => k.Receipt).OfType<Guid>().ToList();
        var receiptLocations = receiptIds.Count == 0
            ? []
            : await db.Receipts.AsNoTracking().Where(r => receiptIds.Contains(r.Id)).Join(db.CashRegisters, r => r.RegisterId, g => g.Id, (r, g) => new { r.Id, g.LocationId })
                .ToDictionaryAsync(r => r.Id, r => r.LocationId, ct);
        foreach (var (receiptId, location) in receiptLocations)
        {
            bySeq[PaymentHistory.PseudoSeq(receiptId)] = location;
        }

        var ids = bySeq.Values.Distinct().ToList();
        var names = await db.Locations.AsNoTracking().Where(l => ids.Contains(l.Id)).ToDictionaryAsync(l => l.Id, l => l.Name, ct);
        return bySeq.Where(p => names.ContainsKey(p.Value)).ToDictionary(p => p.Key, p => names[p.Value]);
    }

    /// <summary>Standort, Behandlung, Gast, Person, Beginn und Quelle eines Termins zur Zeile: aus <c>context</c> (seit dieser Aufgabe), sonst aus dem Termin selbst.</summary>
    private async Task<Dictionary<long, AppointmentFact>> AppointmentFactsAsync(List<HistoryRow> rows, CancellationToken ct)
    {
        var ids = rows.ToDictionary(r => r.Seq, r => IdOf(r.RowKey));
        var missing = rows.Where(r => r.Context is null).Select(r => ids[r.Seq]).OfType<Guid>().Distinct().ToList();
        var stored = missing.Count == 0
            ? []
            : await db.Appointments.AsNoTracking().Where(a => missing.Contains(a.Id))
                .Select(a => new AppointmentFact(a.Id, a.TreatmentId, a.CustomerId, a.EmployeeId, a.Start, a.Source, a.LocationId)).ToDictionaryAsync(a => a.Id!.Value, ct);

        var facts = new Dictionary<long, AppointmentFact>();
        foreach (var row in rows)
        {
            var id = ids[row.Seq];
            if (row.Context is { } json)
            {
                using var context = JsonDocument.Parse(json);
                var root = context.RootElement;
                facts[row.Seq] = new AppointmentFact(id, GuidIn(root, "TreatmentId"), GuidIn(root, "CustomerId"), GuidIn(root, "EmployeeId"),
                    root.TryGetProperty("Start", out var start) && start.ValueKind == JsonValueKind.String ? start.GetDateTimeOffset() : null,
                    root.TryGetProperty("Source", out var source) && Enum.TryParse<AppointmentSource>(source.GetString(), out var parsed) ? parsed : AppointmentSource.Reception,
                    GuidIn(root, "LocationId"));
            }
            else
            {
                facts[row.Seq] = id is { } known && stored.TryGetValue(known, out var fact) ? fact : new AppointmentFact(id, null, null, null, null, AppointmentSource.Reception, null);
            }
        }

        return facts;
    }

    private static Guid? IdOf(string? rowKey)
    {
        if (rowKey is null)
        {
            return null;
        }

        using var key = JsonDocument.Parse(rowKey);
        return GuidIn(key.RootElement, "Id");
    }

    private static Guid? GuidInContext(string? context, string name)
    {
        if (context is null)
        {
            return null;
        }

        using var document = JsonDocument.Parse(context);
        return GuidIn(document.RootElement, name);
    }

    private static Guid? GuidIn(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && Guid.TryParse(value.GetString(), out var id) ? id : null;

    private sealed record AppointmentFact(Guid? Id, Guid? TreatmentId, Guid? CustomerId, Guid? EmployeeId, DateTimeOffset? Start, AppointmentSource Source, Guid? LocationId);

    /// <summary>Ein Schlüssel der Seite: Nummer (Verlaufszeile oder Pseudo-Nummer des Belegs), Zeit, Art und bei Belegen die Beleg-Id.</summary>
    private sealed class FeedKey
    {
        public long Seq { get; init; }
        public DateTimeOffset At { get; init; }
        public required string Kind { get; init; }
        public Guid? Receipt { get; init; }
    }

    /// <summary>
    /// Die Schlüssel der Seite plus einen (für <c>NextBefore</c>). Verlaufszeilen des Mandanten, am Standort (Termine über Standort in <c>context</c> oder am Termin;
    /// Dienstplan über Standort in <c>context</c> oder die Personen des Standorts; Kunden, Behandlungen, Zugänge und Firmendaten mandantenweit) und Belege der
    /// Kassen des Standorts; Anfragen des Standorts und ohne Standort (Eingang, Buchung, Vorschlag, Erledigt, Storno, Antwort freigegeben); die Art wird in SQL so
    /// bestimmt wie in den Satzbildnern.
    /// </summary>
    private async Task<List<FeedKey>> KeysAsync(Query query, Guid[] locationIds, Guid tenantId, TimeZoneInfo zone, string[] staff, CancellationToken ct)
    {
        // Fester Abfragetext; alle Werte sind Parameter ({0} … {14} sind die Parameter in dieser Reihenfolge).
#pragma warning disable EF1002
        return await db.Database.SqlQueryRaw<FeedKey>(KeysSql, Parameters(query, locationIds, tenantId, zone, staff, query.Actor)).ToListAsync(ct);
#pragma warning restore EF1002
    }

    /// <summary>Die Personen, die im Zeitraum unter den übrigen Filtern vorkommen, ohne den Filter „Person“ selbst; die Pseudo-Benutzer der Online-Zahlungen bleiben weg.</summary>
    private async Task<List<ActivityActor>> ActorsAsync(Query query, Guid[] locationIds, Guid tenantId, TimeZoneInfo zone, string[] staff, CancellationToken ct)
    {
#pragma warning disable EF1002
        var ids = await db.Database.SqlQueryRaw<string>(ActorsSql, Parameters(query, locationIds, tenantId, zone, staff, actor: null)).ToListAsync(ct);
#pragma warning restore EF1002
        var people = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).Select(u => new ActivityActor(u.Id, u.DisplayName)).ToListAsync(ct);
        return [.. people.OrderBy(p => p.Name, StringComparer.Create(CultureInfo.GetCultureInfo("de-AT"), ignoreCase: true))];
    }

    private static object[] Parameters(Query query, Guid[] locationIds, Guid tenantId, TimeZoneInfo zone, string[] staff, string? actor)
    {
        var from = query.From is { } f ? LocalTime.Day(f, zone).From : (DateTimeOffset?)null;
        var until = query.Until is { } u ? LocalTime.Day(u, zone).Until : (DateTimeOffset?)null;
        return
        [
            new NpgsqlParameter("tenant", NpgsqlDbType.Uuid) { Value = tenantId },
            new NpgsqlParameter("kinds", NpgsqlDbType.Array | NpgsqlDbType.Text) { Value = query.Kinds.Select(k => k.ToString()).ToArray() },
            new NpgsqlParameter("locations", NpgsqlDbType.Array | NpgsqlDbType.Uuid) { Value = locationIds },
            new NpgsqlParameter("staff", NpgsqlDbType.Array | NpgsqlDbType.Text) { Value = staff },
            new NpgsqlParameter("from", NpgsqlDbType.TimestampTz) { Value = (object?)from ?? DBNull.Value },
            new NpgsqlParameter("until", NpgsqlDbType.TimestampTz) { Value = (object?)until ?? DBNull.Value },
            new NpgsqlParameter("actor", NpgsqlDbType.Text) { Value = (object?)actor ?? DBNull.Value },
            new NpgsqlParameter("channel", NpgsqlDbType.Text) { Value = (object?)query.Channel?.ToString() ?? DBNull.Value },
            new NpgsqlParameter("customer", NpgsqlDbType.Uuid) { Value = (object?)query.CustomerId ?? DBNull.Value },
            new NpgsqlParameter("search", NpgsqlDbType.Text) { Value = query.Search is { } s ? $"%{Escape(s)}%" : DBNull.Value },
            new NpgsqlParameter("company", NpgsqlDbType.Array | NpgsqlDbType.Text) { Value = EntityHistory.CompanyColumns },
            new NpgsqlParameter("before", NpgsqlDbType.Bigint) { Value = (object?)query.Before ?? DBNull.Value },
            new NpgsqlParameter("take", NpgsqlDbType.Integer) { Value = query.Take + 1 },
            new NpgsqlParameter("onlineUsers", NpgsqlDbType.Array | NpgsqlDbType.Text) { Value = PaymentHistory.OnlineUsers },
            new NpgsqlParameter("excludeHealth", NpgsqlDbType.Boolean) { Value = query.ExcludeHealth },
            new NpgsqlParameter("timeFrom", NpgsqlDbType.Time) { Value = (object?)query.TimeFrom ?? DBNull.Value },
            new NpgsqlParameter("timeUntil", NpgsqlDbType.Time) { Value = (object?)query.TimeUntil ?? DBNull.Value },
            new NpgsqlParameter("zone", NpgsqlDbType.Text) { Value = zone.Id },
            new NpgsqlParameter("appointment", NpgsqlDbType.Uuid) { Value = (object?)query.AppointmentId ?? DBNull.Value },
            new NpgsqlParameter("appointmentDay", NpgsqlDbType.Date) { Value = (object?)query.AppointmentDay ?? DBNull.Value },
        ];
    }

    /// <summary>Uhrzeit in Ortszeit an jedem Tag; Platzhalter {15} von, {16} bis (ausschließlich), {17} Zone. Von nach bis ergibt die Spanne über Mitternacht.</summary>
    private static string TimeOfDaySql(string at) => $$"""
        ({15}::time IS NULL AND {16}::time IS NULL
         OR CASE WHEN {15}::time IS NULL THEN ({{at}} AT TIME ZONE {17}::text)::time < {16}
                 WHEN {16}::time IS NULL THEN ({{at}} AT TIME ZONE {17}::text)::time >= {15}
                 WHEN {15} <= {16} THEN ({{at}} AT TIME ZONE {17}::text)::time >= {15} AND ({{at}} AT TIME ZONE {17}::text)::time < {16}
                 ELSE ({{at}} AT TIME ZONE {17}::text)::time >= {15} OR ({{at}} AT TIME ZONE {17}::text)::time < {16} END)
        """;

    private static string Escape(string search) =>
        search.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);

    private const string HistoryKindSql = """
        CASE
            WHEN h.table_schema = 'health' THEN 'CustomerChanged'
            WHEN h.table_name = 'Appointments' THEN CASE
                WHEN h.operation = 'I' THEN 'Booked'
                WHEN h.operation = 'D' THEN 'AppointmentChanged'
                WHEN h.changes ? 'Status' THEN CASE
                    WHEN h.changes -> 'Status' ->> 1 = 'Cancelled' THEN 'Cancelled'
                    WHEN h.changes -> 'Status' ->> 0 IN ('Cancelled', 'NoShow') AND h.changes -> 'Status' ->> 1 = 'Booked' THEN 'Restored'
                    ELSE 'StatusChanged' END
                WHEN h.changes ?| ARRAY['Start', 'EmployeeId', 'RoomId'] THEN 'Moved'
                ELSE 'AppointmentChanged' END
            WHEN h.table_name = 'Customers' AND h.operation = 'I' THEN 'CustomerCreated'
            WHEN h.table_name IN ('Customers', 'CustomerEmails') THEN 'CustomerChanged'
            WHEN h.table_name IN ('Treatments', 'TreatmentLocationPrices', 'TreatmentPriceRules') THEN 'TreatmentChanged'
            WHEN h.table_name IN ('RosterDays', 'RosterDayEntries') THEN 'RosterChanged'
            WHEN h.table_name = 'StaffAccess' THEN 'AccessChanged'
            WHEN h.table_name = 'Tenants' THEN 'CompanyChanged'
            WHEN h.table_name = 'Exports' THEN 'Exported'
            WHEN h.table_name = 'Imports' THEN 'Imported'
            WHEN h.table_name = 'InboundMails' THEN CASE
                WHEN h.operation = 'I' THEN 'Request'
                WHEN h.changes -> 'Status' ->> 1 IN ('Booked', 'Proposed', 'Ignored', 'Cancelled') THEN 'Request'
                WHEN h.changes -> 'ReplyStatus' ->> 1 = 'Sending' THEN 'Request' END
        END
        """;

    /// <summary>Die Zahlart wie der Nutzer sie liest („Bar“, „Karte“), für die Suche; Gegenstück zu <see cref="PaymentMethods.Label"/> für die Zeile <c>p</c> von <c>ReceiptPayment</c>.</summary>
    private static readonly string PaymentMethodLabelSql =
        $"CASE p.\"Method\" {string.Concat(Enum.GetValues<PaymentMethod>().Select(m => $"WHEN '{m}' THEN '{PaymentMethods.Label(m)}' "))}ELSE p.\"Method\" END";

    private const string HistoryChannelSql = """
        CASE WHEN h.channel IN ('Team', 'StaffApp') THEN 'Reception' WHEN h.channel = 'Online' THEN 'Online' WHEN h.channel IN ('Job', 'Sync') THEN 'Background' ELSE 'Assistant' END
        """;

    private const string ReceiptKindSql = """
        CASE WHEN r."Kind" = 'Void' THEN 'ReceiptVoided'
             WHEN EXISTS (SELECT 1 FROM aispa."AppointmentDeposits" d WHERE d."ReceiptId" = r."Id") THEN 'Deposit'
             ELSE 'Paid' END
        """;

    /// <summary>Die Zeilen des Verlaufs und die Belege des Standorts in einer Reihe (mit allen Filtern außer dem Seitenzeiger); Basis für <see cref="KeysSql"/> und <see cref="ActorsSql"/>.</summary>
    private static readonly string FeedCte = $$"""
        WITH feed AS (
            SELECT h.seq AS seq, h.changed_at AS at, k.kind AS kind, NULL::uuid AS receipt, h.user_id AS actor, NULL::numeric AS amount
              FROM sync.history h
              LEFT JOIN aispa."Appointments" a ON h.table_name = 'Appointments' AND a."Id" = (h.row_key ->> 'Id')::uuid
              LEFT JOIN aispa."Customers" c ON c."Id" = h.customer_id
              LEFT JOIN aispa."Treatments" t ON t."Id" = CASE
                  WHEN h.table_name = 'Appointments' THEN COALESCE((h.context ->> 'TreatmentId')::uuid, a."TreatmentId")
                  WHEN h.table_name IN ('Treatments', 'TreatmentLocationPrices', 'TreatmentPriceRules') THEN h.subject::uuid END
              LEFT JOIN aispa."AspNetUsers" u ON u."Id" = h.user_id
              LEFT JOIN aispa."AspNetUsers" s ON h.table_name = 'StaffAccess' AND s."Id" = h.subject
              LEFT JOIN aispa."Employees" e ON e."Id" = CASE WHEN h.table_name IN ('RosterDays', 'RosterDayEntries') THEN h.subject::uuid END
              LEFT JOIN aispa."InboundMails" m ON h.table_name = 'InboundMails' AND m."Id" = (h.row_key ->> 'Id')::uuid
              CROSS JOIN LATERAL (SELECT {{HistoryKindSql}} AS kind) k
             WHERE h.tenant_id = {0}
               AND k.kind = ANY ({1})
               AND NOT ({14}::boolean AND h.table_schema = 'health')
               AND (
                    (h.table_name = 'Appointments' AND COALESCE((h.context ->> 'LocationId')::uuid, a."LocationId") = ANY ({2}))
                 OR (h.table_name IN ('RosterDays', 'RosterDayEntries') AND ((h.context ->> 'LocationId')::uuid = ANY ({2}) OR h.subject = ANY ({3})))
                 OR (h.table_name = 'InboundMails' AND (COALESCE(m."LocationId", (h.context ->> 'LocationId')::uuid) IS NULL
                                                                 OR COALESCE(m."LocationId", (h.context ->> 'LocationId')::uuid) = ANY ({2})))
                 OR h.table_name NOT IN ('Appointments', 'RosterDays', 'RosterDayEntries', 'InboundMails'))
               AND ({4}::timestamptz IS NULL OR h.changed_at >= {4})
               AND ({5}::timestamptz IS NULL OR h.changed_at < {5})
               AND ({6}::text IS NULL OR h.user_id = {6})
               AND ({7}::text IS NULL OR {{HistoryChannelSql}} = {7})
               AND ({8}::uuid IS NULL OR h.customer_id = {8})
               AND {{TimeOfDaySql("h.changed_at")}}
               AND ({19}::date IS NULL OR (h.table_name = 'Appointments' AND (a."Start" AT TIME ZONE {17}::text)::date = {19}))
               AND ({18}::uuid IS NULL
                    OR (h.table_name = 'Appointments' AND (h.row_key ->> 'Id')::uuid = {18})
                    OR (h.table_name = 'InboundMails' AND (h.context ->> 'AppointmentId')::uuid = {18}))
               AND ({9}::text IS NULL
                    OR (c."FirstName" || ' ' || c."LastName") ILIKE {9} OR c."PreferredName" ILIKE {9} OR t."Name" ILIKE {9} OR u."DisplayName" ILIKE {9} OR s."DisplayName" ILIKE {9} OR e."DisplayName" ILIKE {9}
                    OR (h.changes -> 'CancelReason' ->> 1) ILIKE {9} OR m."Subject" ILIKE {9} OR m."FromName" ILIKE {9} OR m."From" ILIKE {9}
                    OR (h.table_name IN ('Exports', 'Imports') AND ((h.context ->> 'Kind') ILIKE {9} OR (h.context ->> 'Filter') ILIKE {9} OR (h.context ->> 'File') ILIKE {9})))
               AND NOT (h.table_name = 'RosterDays' AND h.operation = 'I'
                        AND EXISTS (SELECT 1 FROM sync.history x WHERE x.table_name = 'RosterDayEntries' AND x.subject = h.subject AND x.changed_at = h.changed_at))
               AND NOT (h.table_name = 'Tenants' AND h.operation = 'U' AND NOT (h.changes ?| {10}))
            UNION ALL
            SELECT {{PaymentHistory.PseudoSeqSql}} AS seq, r."IssuedAt" AS at, k.kind AS kind, r."Id" AS receipt,
                   CASE WHEN r."CreatedByUserId" <> ALL ({13}) THEN r."CreatedByUserId" END AS actor,
                   CASE k.kind WHEN 'ReceiptVoided' THEN -o."Total"
                               WHEN 'Deposit' THEN (SELECT SUM(d."Amount") FROM aispa."AppointmentDeposits" d WHERE d."ReceiptId" = r."Id")
                               ELSE r."Total" END AS amount
              FROM aispa."Receipts" r
              JOIN aispa."CashRegisters" g ON g."Id" = r."RegisterId"
              LEFT JOIN aispa."Receipts" o ON o."Id" = r."VoidsReceiptId"
              LEFT JOIN aispa."Customers" c ON c."Id" = r."CustomerId"
              LEFT JOIN aispa."AspNetUsers" u ON u."Id" = r."CreatedByUserId"
              CROSS JOIN LATERAL (SELECT {{ReceiptKindSql}} AS kind) k
             WHERE g."LocationId" = ANY ({2})
               AND r."Kind" IN ('Sale', 'Void')
               AND {19}::date IS NULL
               AND k.kind = ANY ({1})
               AND ({4}::timestamptz IS NULL OR r."IssuedAt" >= {4})
               AND ({5}::timestamptz IS NULL OR r."IssuedAt" < {5})
               AND ({6}::text IS NULL OR r."CreatedByUserId" = {6})
               AND ({7}::text IS NULL OR CASE WHEN r."CreatedByUserId" = ANY ({13}) THEN 'Online' WHEN r."CreatedByUserId" IS NOT NULL THEN 'Reception' WHEN k.kind = 'Deposit' THEN 'Online' ELSE 'Background' END = {7})
               AND ({8}::uuid IS NULL OR r."CustomerId" = {8})
               AND {{TimeOfDaySql("r.\"IssuedAt\"")}}
               AND ({18}::uuid IS NULL
                    OR EXISTS (SELECT 1 FROM aispa."ReceiptLine" x WHERE x."ReceiptId" = COALESCE(o."Id", r."Id") AND x."AppointmentId" = {18})
                    OR EXISTS (SELECT 1 FROM aispa."AppointmentDeposits" y WHERE y."ReceiptId" = COALESCE(o."Id", r."Id") AND y."AppointmentId" = {18})
                    OR EXISTS (SELECT 1 FROM online."CardGuarantees" z WHERE z."ReceiptId" = COALESCE(o."Id", r."Id") AND z."AppointmentId" = {18}))
               AND ({9}::text IS NULL
                    OR (c."FirstName" || ' ' || c."LastName") ILIKE {9} OR c."PreferredName" ILIKE {9} OR u."DisplayName" ILIKE {9}
                    OR (g."Code" || ' Nr. ' || COALESCE(o."Number", r."Number")::text) ILIKE {9} OR (g."Code" || ' Nr. ' || r."Number"::text) ILIKE {9}
                    OR EXISTS (SELECT 1 FROM aispa."ReceiptPayment" p WHERE p."ReceiptId" = r."Id" AND {{PaymentMethodLabelSql}} ILIKE {9})
                    OR EXISTS (SELECT 1 FROM aispa."ReceiptLine" l WHERE l."ReceiptId" = COALESCE(o."Id", r."Id") AND l."Description" ILIKE {9}))
        )
        """;

    private static readonly string KeysSql = FeedCte + """
        SELECT f.seq AS "Seq", f.at AS "At", f.kind AS "Kind", f.receipt AS "Receipt"
          FROM feed f
         WHERE ({11}::bigint IS NULL OR (f.at, f.seq) < (SELECT p.at, p.seq FROM feed p WHERE p.seq = {11}))
         ORDER BY f.at DESC, f.seq DESC
         LIMIT {12}
        """;

    private static readonly string ActorsSql = FeedCte + """
        SELECT DISTINCT f.actor AS "Value"
          FROM feed f
         WHERE f.actor IS NOT NULL AND {11}::bigint IS NULL AND {12}::integer > 0
        """;

    /// <summary>Je Art und (bei Zahlungen) Tag in Ortszeit: Zahl der Zeilen und Summe der Beträge; {1} sind hier alle sichtbaren Arten, der Filter „Art“ der Liste wirkt erst in C#.</summary>
    private static readonly string TotalsSql = FeedCte + """
        SELECT f.kind AS "Kind",
               CASE WHEN f.kind IN ('Paid', 'Deposit', 'ReceiptVoided') THEN (f.at AT TIME ZONE {17}::text)::date END AS "Day",
               COUNT(*)::int AS "Count", COALESCE(SUM(f.amount), 0) AS "Amount"
          FROM feed f
         WHERE {11}::bigint IS NULL AND {12}::integer > 0
         GROUP BY 1, 2
        """;
}
