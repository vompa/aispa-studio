using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Seite „Verlauf“: Zeitraum in Ortszeit des Standorts, Chips, Suche mit Wartezeit, Nachladen nach Tagen, Rechte der Chips und Leerzustände.</summary>
public sealed class ActivityTests
{
    private const string Today = "2027-03-01";

    private static readonly string HistoryRoute = $"GET /api/locations/{TestData.LocationId}/history";

    private static readonly TimeZoneInfo Vienna = TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");

    /// <summary>Uhr mit Zeitgebern, die der Test auslöst; die Ortszeit ist Wien.</summary>
    internal sealed class TimerTime(DateTimeOffset now) : TimeProvider
    {
        private readonly List<FakeTimer> _timers = [];
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public override TimeZoneInfo LocalTimeZone => Vienna;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new FakeTimer(callback, state, _now + dueTime);
            _timers.Add(timer);
            return timer;
        }

        public void Advance(TimeSpan by)
        {
            _now += by;
            foreach (var timer in _timers.Where(t => !t.Fired && t.Due <= _now).ToList())
            {
                timer.Fire();
            }
        }

        private sealed class FakeTimer(TimerCallback callback, object? state, DateTimeOffset due) : ITimer
        {
            public DateTimeOffset Due { get; } = due;

            public bool Fired { get; private set; }

            public void Fire()
            {
                Fired = true;
                callback(state);
            }

            public bool Change(TimeSpan dueTime, TimeSpan period) => true;

            public void Dispose()
            {
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    private static ActivityEntry Entry(long seq, DateTimeOffset at, ActivityKind kind = ActivityKind.Booked, string text = "Gebucht von Rita", string? customer = "Anna Huber",
        ActivityChannel channel = ActivityChannel.Reception, bool? late = null, IReadOnlyList<ActivityValue>? values = null, decimal? amount = null, string? method = null,
        string? receipt = null, string? treatment = null, string? employee = null, DateTimeOffset? start = null, int? more = null, string? original = null, decimal? fee = null,
        bool? noShowFee = null, decimal? unrefunded = null) =>
        new(seq, at, kind, text, "Rita", channel, Guid.NewGuid(), customer, Guid.NewGuid(), null, null, values ?? [], late, Amount: amount, PaymentMethod: method, ReceiptNumber: receipt,
            TreatmentName: treatment, EmployeeName: employee, AppointmentStart: start, MoreTreatments: more, OriginalReceiptNumber: original, FeeAmount: fee, IsNoShowFee: noShowFee,
            UnrefundedDeposit: unrefunded);

    /// <summary>Zeitpunkt am 1. März 2027 in Wiener Ortszeit (Winterzeit, UTC+1).</summary>
    private static DateTimeOffset Local(int hour, int minute = 0, int day = 1) => new(2027, 3, day, hour, minute, 0, TimeSpan.FromHours(1));

    private static ActivityViewModel Open(StubApi api, CurrentUser? user = null, TimeProvider? time = null) =>
        new(api.Client(), user ?? TestData.Owner(), time ?? new TimerTime(Local(10)))
        {
            LocationSource = () => TestData.Location,
        };

    private static StubApi Api(string query, params ActivityEntry[] items) => new StubApi().On($"{HistoryRoute}?{query}", new ActivityPage(items, null));

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.True(condition());
    }

    [Fact]
    public async Task Heute_ruft_den_Endpunkt_mit_den_Tagesgrenzen_des_Standorts_und_gruppiert_nach_Tag()
    {
        var api = Api($"from={Today}&until={Today}", Entry(2, Local(10, 5)), Entry(1, Local(9, 30), ActivityKind.Cancelled, "Storniert von Rita", late: true));
        var activity = Open(api);

        await activity.RefreshAsync();

        Assert.Equal([$"{HistoryRoute}?from={Today}&until={Today}"], api.Calls.Where(c => c.Route.StartsWith(HistoryRoute, StringComparison.Ordinal)).Select(c => c.Route));
        Assert.Equal(["Heute, Montag, 1. März", "Gebucht von Rita", "Storniert von Rita"], activity.Rows.Select(r => r is ActivityDayHeader h ? h.Title : r.AccessibleName));
        var row = Assert.IsType<ActivityRow>(activity.Rows[1]);
        // Ohne Behandlung und Termin bleibt vom Termin nur der Gast; die Person steht in der zweiten Zeile.
        Assert.Equal(("10:05", "Anna Huber", "Rita · Rezeption"), (row.Time, row.Core, row.Meta));
        Assert.Equal("Rita", row.Actor);
        Assert.True(((ActivityRow)activity.Rows[2]).IsLate);
        Assert.True(((ActivityRow)activity.Rows[2]).IsWarn);
    }

    private static async Task<ActivityRow> RowOfAsync(ActivityEntry entry)
    {
        var activity = Open(Api($"from={Today}&until={Today}", entry));
        await activity.RefreshAsync();
        return Assert.IsType<ActivityRow>(activity.Rows[1]);
    }

    [Fact]
    public async Task Eine_Zahlung_zeigt_Art_Gast_und_Betrag_Zahlart_und_Beleg_stehen_in_der_zweiten_Zeile_ein_Storno_Beleg_ist_negativ()
    {
        var paid = await RowOfAsync(Entry(2, Local(10, 5), ActivityKind.Paid, "Bezahlt bar", amount: 85m, method: "Bar", receipt: "2026-0412"));
        var voided = await RowOfAsync(Entry(3, Local(10, 6), ActivityKind.ReceiptVoided, "Beleg storniert", amount: -85m, method: "Bar", receipt: "2026-0413"));

        Assert.Equal(("Zahlung", "Anna Huber", "Rita", " · Rezeption · Bar · Beleg 2026-0412", "85,00 €", false),
            (paid.KindText, paid.Core, paid.Actor, paid.MetaTail, paid.AmountText, paid.IsNegativeAmount));
        Assert.Equal(("-85,00 €", true), (voided.AmountText, voided.IsNegativeAmount));
    }

    [Fact]
    public async Task Verschoben_zeigt_im_Kern_alt_nach_neu_des_Termins_und_in_der_zweiten_Zeile_hoechstens_zwei_weitere_Paare()
    {
        // 14:00 Dienstag → 10:30 Mittwoch in der Schreibweise des Servers (Ortszeit); der Beginn steht nur im Kern, nicht noch einmal als Paar.
        ActivityValue[] two = [new("Beginn", "2.3.2027 14:00", "3.3.2027 10:30"), new("Raum", "Zeder", null)];
        var moved = await RowOfAsync(Entry(2, Local(10, 5), ActivityKind.Moved, "Verschoben von Rita", treatment: "Rückenmassage", employee: "Lena", values: two));
        var many = await RowOfAsync(Entry(3, Local(10, 6), ActivityKind.Moved, "Verschoben von Rita", values: [.. two, new ActivityValue("Dauer", "60", "90"), new ActivityValue("Preis", "1", "2")]));

        Assert.Equal("Anna Huber · Rückenmassage · Di 14:00 → Mi 10:30 · bei Lena", moved.Core);
        Assert.Equal("Rita · Rezeption · Raum Zeder → –", moved.Meta);
        Assert.Equal("Rita · Rezeption · Raum Zeder → – · Dauer 60 → 90 · + 1 weitere", many.Meta);
    }

    [Fact]
    public async Task Verschoben_nennt_den_Feldnamen_nicht_doppelt_wenn_der_Wert_schon_damit_beginnt()
    {
        ActivityValue[] rooms = [new("Raum", "Raum Lavendel", "Raum Zeder")];
        var moved = await RowOfAsync(Entry(2, Local(10, 5), ActivityKind.Moved, "Verschoben von Rita", values: rooms));

        Assert.Equal("Rita · Rezeption · Raum Lavendel → Raum Zeder", moved.Meta);
    }

    [Fact]
    public async Task Eine_Zahlung_nennt_Behandlung_Termin_und_weitere_Behandlungen_der_Stornobeleg_den_Beleg_und_sein_Original()
    {
        var start = new DateTimeOffset(2027, 3, 3, 14, 0, 0, TimeSpan.Zero);
        var paid = await RowOfAsync(Entry(2, Local(10, 5), ActivityKind.Deposit, "Anzahlung", amount: 30m, treatment: "Hot-Stone-Massage", more: 2, start: start, method: "Karte", receipt: "412"));
        var voided = await RowOfAsync(Entry(3, Local(10, 6), ActivityKind.ReceiptVoided, "Beleg storniert", amount: -85m, receipt: "413", original: "410"));

        Assert.Equal("Anna Huber · Hot-Stone-Massage + 2 weitere · Mi 03.03., 15:00", paid.Core);
        Assert.Equal("Rita · Rezeption · Karte · Beleg 412", paid.Meta);
        Assert.Equal(("Beleg storniert", "Anna Huber · Beleg 413 · zu Beleg 410", true), (voided.KindText, voided.Core, voided.IsNegativeAmount));
    }

    [Fact]
    public async Task Eine_belastete_Ausfallgebuehr_steht_als_Text_in_der_zweiten_Zeile_nie_in_der_Betragsspalte_und_der_Beleg_der_Gebuehr_heisst_Ausfallgebuehr()
    {
        var cancelled = await RowOfAsync(Entry(2, Local(10, 5), ActivityKind.Cancelled, "Storniert von Rita", fee: 30m));
        var feeReceipt = await RowOfAsync(Entry(3, Local(10, 6), ActivityKind.Paid, "Ausfallgebühr bezahlt", amount: 30m, noShowFee: true));
        var plain = await RowOfAsync(Entry(4, Local(10, 7), ActivityKind.Paid, "Bezahlt", amount: 30m));

        Assert.Equal(("Rita · Rezeption · Ausfallgebühr 30,00 € von der Karte belastet", ""), (cancelled.Meta, cancelled.AmountText));
        Assert.Equal(("Ausfallgebühr", "30,00 €"), (feeReceipt.KindText, feeReceipt.AmountText));
        Assert.DoesNotContain("belastet", feeReceipt.Meta, StringComparison.Ordinal);
        Assert.Equal("Zahlung", plain.KindText);
    }

    [Fact]
    public async Task Eine_nicht_erstattete_Anzahlung_steht_in_der_zweiten_Zeile_und_Status_heisst_Terminstatus()
    {
        var cancelled = await RowOfAsync(Entry(2, Local(10, 5), ActivityKind.Cancelled, "Storniert von Rita", unrefunded: 30m));
        var status = await RowOfAsync(Entry(3, Local(10, 6), ActivityKind.StatusChanged, "Eingecheckt von Rita"));

        Assert.Equal("Rita · Rezeption · Anzahlung 30,00 € nicht erstattet", cancelled.Meta);
        Assert.Equal(("", "Terminstatus"), (cancelled.AmountText, status.KindText));
    }

    [Fact]
    public async Task Eine_Buchung_zeigt_Gast_Behandlung_Terminbeginn_in_Ortszeit_und_die_Person()
    {
        // 14:00 UTC im März 2027 ist 15:00 in Wien.
        var start = new DateTimeOffset(2027, 3, 3, 14, 0, 0, TimeSpan.Zero);
        var row = await RowOfAsync(Entry(2, Local(10, 5), text: "Angelegt von Rita", treatment: "Hot-Stone-Massage", employee: "Lena", start: start));

        Assert.Equal(("Buchung", "Anna Huber · Hot-Stone-Massage · Mi 03.03., 15:00 · bei Lena"), (row.KindText, row.Core));
    }

    [Fact]
    public async Task Kurz_nach_Mitternacht_in_Wien_gilt_schon_der_naechste_Tag()
    {
        // 23:30 UTC am 1. März ist 00:30 am 2. März in Wien: „Heute“ ist der 2. März.
        var api = Api("from=2027-03-02&until=2027-03-02");
        var activity = Open(api, time: new TimerTime(new DateTimeOffset(2027, 3, 1, 23, 30, 0, TimeSpan.Zero)));

        await activity.RefreshAsync();

        Assert.Contains(api.Calls, c => c.Route == $"{HistoryRoute}?from=2027-03-02&until=2027-03-02");
    }

    [Theory]
    [InlineData(ActivityPeriod.Yesterday, "2027-02-28", "2027-02-28")]
    [InlineData(ActivityPeriod.Week, "2027-02-23", "2027-03-01")]
    [InlineData(ActivityPeriod.Month, "2027-01-31", "2027-03-01")]
    public async Task Zeitraum_Chips_setzen_von_und_bis_in_Ortszeit(ActivityPeriod period, string from, string until)
    {
        var api = Api($"from={Today}&until={Today}").On($"{HistoryRoute}?from={from}&until={until}", new ActivityPage([], null));
        var activity = Open(api);
        await activity.RefreshAsync();

        activity.SetPeriodCommand.Execute(period);
        await WaitUntilAsync(() => api.Calls.Any(c => c.Route == $"{HistoryRoute}?from={from}&until={until}"));
    }

    [Fact]
    public async Task Art_Chips_setzen_kinds_und_Stornos_umfassen_Storno_und_Ruecknahme()
    {
        var api = Api($"from={Today}&until={Today}")
            .On($"{HistoryRoute}?from={Today}&until={Today}&kinds=Cancelled&kinds=Restored", new ActivityPage([Entry(1, Local(9), ActivityKind.Cancelled, "Storniert")], null));
        var activity = Open(api);
        await activity.RefreshAsync();

        activity.KindChips.Single(c => c.Label == "Stornos").ToggleCommand.Execute(null);

        await WaitUntilAsync(() => activity.Rows.Count == 2);
        Assert.True(activity.HasFilter);
        Assert.Contains(api.Calls, c => c.Route == $"{HistoryRoute}?from={Today}&until={Today}&kinds=Cancelled&kinds=Restored");
    }

    [Fact]
    public async Task Suche_wartet_300_Millisekunden_und_fragt_dann_einmal()
    {
        var time = new TimerTime(Local(10));
        var api = Api($"from={Today}&until={Today}").On($"{HistoryRoute}?from={Today}&until={Today}&search=Huber", new ActivityPage([Entry(1, Local(9))], null));
        var activity = Open(api, time: time);
        await activity.RefreshAsync();
        var before = api.Calls.Count;

        activity.Query = "H";
        activity.Query = "Hu";
        activity.Query = "Huber";
        time.Advance(TimeSpan.FromMilliseconds(299));
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.Equal(before, api.Calls.Count);

        time.Advance(TimeSpan.FromMilliseconds(1));
        await WaitUntilAsync(() => activity.Rows.Count == 2);

        Assert.Equal([$"{HistoryRoute}?from={Today}&until={Today}&search=Huber"], api.Calls.Skip(before).Select(c => c.Route));
    }

    [Fact]
    public async Task Nachladen_haengt_die_zweite_Seite_an_und_haelt_den_Tag_zusammen()
    {
        var first = new ActivityPage([Entry(4, Local(10)), Entry(3, Local(9))], 3);
        var second = new ActivityPage([Entry(2, Local(8)), Entry(1, new DateTimeOffset(2027, 2, 28, 18, 0, 0, TimeSpan.FromHours(1)))], null);
        var api = new StubApi()
            .On($"{HistoryRoute}?from=2027-02-23&until={Today}", first)
            .On($"{HistoryRoute}?from=2027-02-23&until={Today}&before=3", second)
            .On($"{HistoryRoute}?from={Today}&until={Today}", new ActivityPage([], null));
        var activity = Open(api);
        await activity.RefreshAsync();
        activity.SetPeriodCommand.Execute(ActivityPeriod.Week);
        await WaitUntilAsync(() => activity.Rows.Count == 3);
        Assert.True(activity.HasMore);

        await activity.LoadMoreAsync();

        // Ein Kopf für den 1. März (zwei Einträge der ersten und einer der zweiten Seite) und einer für den Vortag.
        Assert.Equal(["H", "E", "E", "E", "H", "E"], activity.Rows.Select(r => r is ActivityDayHeader ? "H" : "E"));
        Assert.Equal(["Heute, Montag, 1. März", "Gestern, Sonntag, 28. Februar"], activity.Rows.OfType<ActivityDayHeader>().Select(h => h.Title));
        Assert.False(activity.HasMore);
    }

    [Fact]
    public async Task Alle_Arten_nennt_Gruppen_nach_Recht_und_zaehlt_nur_Arten_ohne_Chip()
    {
        var reception = Open(Api($"from={Today}&until={Today}"), TestData.Reception());
        var owner = Open(Api($"from={Today}&until={Today}"), TestData.Owner());
        var calendarOnly = Open(Api($"from={Today}&until={Today}"), new CurrentUser("u9", "k@aispa.test", "Kim", 1, TestData.Reception().Access, null, [AccessRight.ViewCalendar]));

        // Rezeption: kein Dienstplan und keine Benutzer-Zugänge; ohne Recht zu buchen auch keine Zahlungen und Anfragen (die Gruppe „Geld“ entfällt).
        Assert.Equal([("Termine", "Buchungen, Verschoben, Stornos, Terminstatus, Anfragen"), ("Geld", "Zahlungen"), ("Kunden", "Neue Kunden, Kundendaten"), ("Betrieb", "Behandlungen")],
            reception.KindGroups.Select(g => (g.Title, string.Join(", ", g.Kinds.Select(k => k.Label)))));
        Assert.Equal("Behandlungen, Dienstplan, Benutzer-Zugänge, Exporte und Importe", string.Join(", ", owner.KindGroups[^1].Kinds.Select(k => k.Label)));
        Assert.DoesNotContain(calendarOnly.KindGroups, g => g.Title == "Geld");
        Assert.DoesNotContain(calendarOnly.KindChips, c => c.Label is "Zahlungen" or "Anfragen");
        Assert.Equal(["Buchungen", "Verschoben", "Stornos", "Zahlungen"], owner.QuickChips.Select(c => c.Label));
        Assert.Equal([ActivityKind.Request], reception.KindChips.Single(c => c.Label == "Anfragen").Kinds);

        // Die Liste und die Chips teilen den Stand; der Zähler nennt nur Arten, die kein Chip zeigt.
        await owner.RefreshAsync();
        Assert.Equal(UiText.T("activity.view.kindGroupList.automationName"), owner.AllKindsLabel);
        owner.KindChips.Single(c => c.Label == "Stornos").IsOn = true;
        Assert.Equal(UiText.T("activity.view.kindGroupList.automationName"), owner.AllKindsLabel);
        owner.KindChips.Single(c => c.Label == "Terminstatus").IsOn = true;
        owner.KindChips.Single(c => c.Label == "Dienstplan").IsOn = true;
        Assert.Equal(("Alle Arten · 2 gewählt", true), (owner.AllKindsLabel, owner.HasHiddenKinds));
    }

    [Fact]
    public async Task Leerzustand_ohne_Filter_und_mit_Filter()
    {
        var api = Api($"from={Today}&until={Today}").On($"{HistoryRoute}?from={Today}&until={Today}&kinds=Booked", new ActivityPage([], null));
        var activity = Open(api);
        await activity.RefreshAsync();

        Assert.True(activity.ShowEmpty);
        Assert.Equal(("Heute ist noch nichts passiert.", true), (activity.EmptyText, activity.ShowWeekOffer));

        activity.KindChips.Single(c => c.Label == "Buchungen").ToggleCommand.Execute(null);
        await WaitUntilAsync(() => api.Calls.Any(c => c.Route.EndsWith("kinds=Booked", StringComparison.Ordinal)));
        await WaitUntilAsync(() => !activity.IsLoading);

        Assert.True(activity.ShowEmpty);
        Assert.Equal(("Nichts gefunden.", false), (activity.EmptyText, activity.ShowWeekOffer));
    }

    [Fact]
    public async Task Zuruecksetzen_leert_die_Filter_behaelt_den_Zeitraum_und_geht_auch_waehrend_eines_Ladens()
    {
        var week = $"{HistoryRoute}?from=2027-02-23&until={Today}";
        var slow = new TaskCompletionSource();
        var api = Api($"from={Today}&until={Today}")
            .On(week, new ActivityPage([Entry(1, Local(9))], null))
            .On($"{week}&kinds=Paid&kinds=Deposit&kinds=ReceiptVoided&channel=Online&search=bar", new ActivityPage([], null))
            .Hold(week, slow.Task);
        var time = new TimerTime(Local(10));
        var activity = Open(api, time: time);
        await activity.RefreshAsync();
        activity.SetPeriodCommand.Execute(ActivityPeriod.Week);
        activity.KindChips.Single(c => c.Label == "Zahlungen").ToggleCommand.Execute(null);
        activity.Channel = activity.Channels.Single(c => c.Channel == ActivityChannel.Online);
        activity.Query = "bar";
        time.Advance(ActivityViewModel.SearchDelay);
        await WaitUntilAsync(() => api.Calls.Any(c => c.Route.EndsWith("search=bar", StringComparison.Ordinal)));
        var before = api.Calls.Count;

        // Das Laden des Zeitraums ohne Filter steht noch aus (gehalten); der Befehl läuft trotzdem und wird nicht gesperrt.
        var reset = activity.ResetAsync();
        Assert.True(activity.ResetCommand.CanExecute(null));
        slow.SetResult();
        await reset;

        Assert.False(activity.HasFilter);
        Assert.Equal((ActivityPeriod.Week, ""), (activity.Period, activity.Query));
        Assert.Equal([week], api.Calls.Skip(before).Select(c => c.Route));
        Assert.Equal(2, activity.Rows.Count);
    }

    [Fact]
    public async Task Oeffnen_ueber_die_Navigation_stellt_auf_Anfang_nach_dem_Sprung_aus_dem_Kalender_nicht()
    {
        var api = Api($"from={Today}&until={Today}")
            .On($"{HistoryRoute}?from=2027-02-23&until={Today}&channel=Online", new ActivityPage([], null))
            .On($"{HistoryRoute}?appointmentDay=2027-02-28&kinds=Cancelled&kinds=Restored", new ActivityPage([], null));
        var activity = Open(api);
        activity.SetPeriodCommand.Execute(ActivityPeriod.Week);
        activity.Channel = activity.Channels.Single(c => c.Channel == ActivityChannel.Online);

        await activity.OpenAsync();

        Assert.Equal((ActivityPeriod.Today, false), (activity.Period, activity.HasFilter));
        Assert.Equal($"{HistoryRoute}?from={Today}&until={Today}", api.Calls[^1].Route);

        await activity.ShowDayAsync(new DateOnly(2027, 2, 28), ActivityKind.Cancelled);
        await activity.OpenAsync();

        Assert.Equal((ActivityPeriod.None, true), (activity.Period, activity.HasFilter));
        Assert.Equal($"{HistoryRoute}?appointmentDay=2027-02-28&kinds=Cancelled&kinds=Restored", api.Calls[^1].Route);
    }

    [Fact]
    public async Task Ohne_Verbindung_zeigt_die_Seite_die_Meldung_und_keine_Rueckfrage()
    {
        var api = Api($"from={Today}&until={Today}");
        api.Down = true;
        var activity = Open(api);

        await activity.RefreshAsync();

        Assert.NotNull(activity.Error);
        Assert.True(activity.HasError);
        Assert.False(activity.ShowEmpty);
    }

    [Fact]
    public async Task Enter_meldet_den_gewaehlten_Eintrag_und_Tageskoepfe_sind_nicht_waehlbar()
    {
        var api = Api($"from={Today}&until={Today}", Entry(1, Local(9)));
        var activity = Open(api);
        await activity.RefreshAsync();
        ActivityEntry? opened = null;
        activity.EntryOpened += entry => opened = entry;

        activity.SelectedItem = activity.Rows[0];
        Assert.Null(activity.Selected);
        activity.SelectedItem = activity.Rows[1];
        activity.OpenSelectedCommand.Execute(null);

        Assert.Equal(1, opened?.Seq);
    }

    // ---------- Feld „Person“ aus den Personen der Antwort (Aufgabe E) ----------

    private static readonly ActivityActor[] Actors = [new("u-lena", "Lena"), new("u-rita", "Rita")];

    private static StubApi ApiWithActors(IReadOnlyList<ActivityActor>? actors, string query = "") => new StubApi()
        .On($"{HistoryRoute}?from={Today}&until={Today}{query}", new ActivityPage([Entry(1, Local(9))], null, actors));

    private static bool CalledStaff(StubApi api) => api.Calls.Any(c => c.Route.StartsWith("GET /api/staff", StringComparison.Ordinal));

    [Fact]
    public async Task Die_Rezeption_sieht_das_Feld_Person_mit_genau_den_Personen_der_Antwort_und_ruft_api_staff_nicht_auf()
    {
        var api = ApiWithActors(Actors);
        var activity = Open(api, TestData.Reception());

        await activity.RefreshAsync();

        Assert.True(activity.HasPersonChoice);
        Assert.Equal(["Alle Personen", "Ich (Rita)", "Lena", "Rita"], activity.People.Select(p => p.Name));
        Assert.Equal([null, "u1", "u-lena", "u-rita"], activity.People.Select(p => p.UserId));
        Assert.False(CalledStaff(api));
    }

    [Fact]
    public async Task Auch_die_Inhaberin_bekommt_die_Personen_aus_der_Antwort_und_nicht_aus_api_staff()
    {
        var api = ApiWithActors(Actors);
        var activity = Open(api);

        await activity.RefreshAsync();

        Assert.Equal(["Alle Personen", "Ich (Katrin)", "Lena", "Rita"], activity.People.Select(p => p.Name));
        Assert.False(CalledStaff(api));
    }

    [Fact]
    public async Task Ohne_Personen_in_der_Antwort_bleibt_das_Feld_Person_weg()
    {
        var activity = Open(ApiWithActors(null), TestData.Reception());

        await activity.RefreshAsync();

        Assert.False(activity.HasPersonChoice);
        Assert.Equal(["Alle Personen", "Ich (Rita)"], activity.People.Select(p => p.Name));
    }

    [Fact]
    public async Task Beim_Neuladen_bleibt_die_gewaehlte_Person_und_neue_Personen_der_Antwort_kommen_dazu()
    {
        var api = ApiWithActors(Actors)
            .On($"{HistoryRoute}?from={Today}&until={Today}&actor=u-rita", new ActivityPage([Entry(2, Local(9))], null, [.. Actors, new ActivityActor("u-tom", "Tom")]));
        var activity = Open(api, TestData.Reception());
        await activity.RefreshAsync();

        activity.Person = activity.People[3];
        await WaitUntilAsync(() => activity.People.Count == 5);

        Assert.Equal("Rita", activity.Person.Name);
        Assert.Equal(["Alle Personen", "Ich (Rita)", "Lena", "Rita", "Tom"], activity.People.Select(p => p.Name));
        Assert.Same(activity.People[3], activity.Person);
    }

    [Fact]
    public async Task Eine_gewaehlte_Person_bleibt_in_der_Liste_auch_wenn_die_Antwort_sie_nicht_mehr_nennt()
    {
        var api = ApiWithActors(Actors)
            .On($"{HistoryRoute}?from={Today}&until={Today}&actor=u-rita", new ActivityPage([], null, [Actors[0]]));
        var activity = Open(api, TestData.Reception());
        await activity.RefreshAsync();

        activity.Person = activity.People[3];
        await WaitUntilAsync(() => activity.People.Count == 4 && !activity.IsLoading);

        Assert.Equal("Rita", activity.Person.Name);
        Assert.Equal(["Alle Personen", "Ich (Rita)", "Lena", "Rita"], activity.People.Select(p => p.Name));
    }

    private static readonly Guid SharedAppointment = Guid.NewGuid();

    private static readonly ActivityValue[] FourChanges = [new("Raum", "Zeder", "Lotus"), new("Dauer", "60", "90"), new("Preis", "79", "99"), new("Person", "Lena", "Tom")];

    [Fact]
    public async Task Weitere_Aenderungen_klappen_auf_und_zu_und_nennen_ihre_Zahl_im_Namen()
    {
        var row = await RowOfAsync(Entry(2, Local(10, 5), ActivityKind.AppointmentChanged, "Geändert von Rita", values: FourChanges));

        Assert.Equal(("Rita · Rezeption · Raum Zeder → Lotus · Dauer 60 → 90 · + 2 weitere", "+ 2 weitere", "Alle 4 Änderungen zeigen"), (row.Meta, row.ChangesLabel, row.ChangesName));
        Assert.Equal(" · Rezeption · Raum Zeder → Lotus · Dauer 60 → 90 · ", row.MetaHead);

        row.ToggleChangesCommand.Execute(null);

        Assert.Equal((" · Rezeption · Raum Zeder → Lotus · Dauer 60 → 90 · Preis 79 → 99 · Person Lena → Tom · ", "Weniger zeigen", "Weniger zeigen"), (row.MetaHead, row.ChangesLabel, row.ChangesName));
    }

    [Fact]
    public async Task Der_Sprung_zum_Originalbeleg_meldet_dessen_Id_und_Zeitpunkt_nur_mit_Kassenrecht()
    {
        var original = Guid.NewGuid();
        var voided = Entry(2, Local(10, 5), ActivityKind.ReceiptVoided, "Beleg storniert", amount: -85m, receipt: "413", original: "410") with
        {
            ReceiptId = Guid.NewGuid(),
            OriginalReceiptId = original,
            OriginalReceiptIssuedAt = Local(9, 0),
        };
        var api = Api($"from={Today}&until={Today}", voided);
        var activity = Open(api);
        (Guid, DateTimeOffset)? requested = null;
        activity.ReceiptRequested = (id, at) =>
        {
            requested = (id, at);
            return Task.CompletedTask;
        };
        await activity.RefreshAsync();
        var row = Assert.IsType<ActivityRow>(activity.Rows[1]);

        Assert.True(row.IsOriginalLink);
        await row.OpenOriginalCommand.ExecuteAsync(null);

        Assert.Equal((original, voided.OriginalReceiptIssuedAt!.Value), requested);
        Assert.Equal(("zu Beleg 410", ""), (row.OriginalText, row.OriginalPlain));

        // Im Panel stehen beim Storno-Beleg zwei Knöpfe; der zweite öffnet ebenfalls das Original.
        requested = null;
        ShowPanelOf(activity, 1);
        Assert.Equal(("Stornobeleg öffnen", true, true), (activity.ReceiptButtonText, activity.ShowReceipt, activity.ShowOriginalReceipt));
        await activity.ShowOriginalReceiptCommand.ExecuteAsync(null);
        Assert.Equal(original, requested?.Item1);

        // Der Beleg einer Ausfallgebühr heißt im Panel wie in der Zeile „Ausfallgebühr“.
        var fee = Open(Api($"from={Today}&until={Today}", Entry(3, Local(10, 6), ActivityKind.Paid, "Ausfallgebühr bezahlt", amount: 30m, noShowFee: true)));
        await fee.RefreshAsync();
        ShowPanelOf(fee, 1);
        Assert.Equal("Ausfallgebühr", fee.PanelTitle);

        var viewer = Open(Api($"from={Today}&until={Today}", voided), new CurrentUser("u9", "k@aispa.test", "Kim", 1, TestData.Reception().Access, null, [AccessRight.ViewCalendar]));
        await viewer.RefreshAsync();
        var plain = Assert.IsType<ActivityRow>(viewer.Rows[1]);
        Assert.False(plain.IsOriginalLink);
        Assert.Equal("zu Beleg 410", plain.OriginalPlain);
        Assert.False(viewer.CanOpenReceipt);
    }

    [Fact]
    public async Task Die_gewaehlte_Zeile_hebt_genau_die_anderen_Zeilen_desselben_Termins_hervor()
    {
        ActivityEntry Of(long seq, Guid? appointment) => Entry(seq, Local(10, (int)seq)) with { AppointmentId = appointment };
        var activity = Open(Api($"from={Today}&until={Today}", Of(4, SharedAppointment), Of(3, Guid.NewGuid()), Of(2, SharedAppointment), Of(1, null)));
        await activity.RefreshAsync();
        var rows = activity.Rows.OfType<ActivityRow>().ToList();

        activity.SelectedItem = rows[0];
        Assert.Equal([false, false, true, false], rows.Select(r => r.IsRelated));
        Assert.Equal("Gebucht von Rita, gehört zum gewählten Termin", rows[2].AccessibleName);

        activity.SelectedItem = rows[3];
        Assert.All(rows, r => Assert.False(r.IsRelated));
    }

    [Fact]
    public async Task Alle_Eintraege_zu_einem_Termin_filtert_30_Tage_lang_und_Zuruecksetzen_entfernt_den_Filter()
    {
        var entry = Entry(2, Local(10, 5), start: Local(14), treatment: "Rückenmassage") with { AppointmentId = SharedAppointment };
        var api = Api($"from={Today}&until={Today}", entry)
            .On($"{HistoryRoute}?from=2027-01-31&until={Today}&appointmentId={SharedAppointment}", new ActivityPage([entry], null));
        var activity = Open(api);
        await activity.RefreshAsync();
        ShowPanelOf(activity, 1);

        await activity.ShowAppointmentEntriesCommand.ExecuteAsync(null);

        Assert.Equal(("Termin: Mo 01.03., 14:00 · Anna Huber", ActivityPeriod.Month, true), (activity.AppointmentFilter?.Label, activity.Period, activity.HasFilter));
        Assert.Equal("Mo 01.03., 14:00 · Anna Huber", activity.AppointmentFilter?.Text);
        Assert.Equal($"{HistoryRoute}?from=2027-01-31&until={Today}&appointmentId={SharedAppointment}", api.Calls.Last(c => c.Route.StartsWith(HistoryRoute, StringComparison.Ordinal)).Route);

        await activity.ResetAsync();

        Assert.Equal((null, false, ActivityPeriod.Month), (activity.AppointmentFilter, activity.HasFilter, activity.Period));
    }

    [Fact]
    public async Task Alle_Eintraege_zu_einem_Termin_setzt_auch_die_Uhrzeit_zurueck()
    {
        var entry = Entry(2, Local(10, 5), start: Local(14), treatment: "Rückenmassage") with { AppointmentId = SharedAppointment };
        var timed = $"{HistoryRoute}?from={Today}&until={Today}&timeFrom=08:00&timeUntil=12:00";
        var appointmentRoute = $"{HistoryRoute}?from=2027-01-31&until={Today}&appointmentId={SharedAppointment}";
        var api = Api($"from={Today}&until={Today}", entry).On(timed, new ActivityPage([entry], null)).On(appointmentRoute, new ActivityPage([entry], null));
        var activity = Open(api);
        await activity.RefreshAsync();
        activity.TimeFrom = new TimeOnly(8, 0);
        activity.TimeUntil = new TimeOnly(12, 0);
        await WaitUntilAsync(() => api.Calls.Any(c => c.Route == timed));
        ShowPanelOf(activity, 1);

        await activity.ShowAppointmentEntriesCommand.ExecuteAsync(null);

        Assert.Equal(appointmentRoute, api.Calls.Last(c => c.Route.StartsWith(HistoryRoute, StringComparison.Ordinal)).Route);
        Assert.Equal((null, null), (activity.TimeFrom, activity.TimeUntil));
    }

    private static void ShowPanelOf(ActivityViewModel activity, int index)
    {
        activity.SelectedItem = activity.Rows[index];
        activity.OpenSelectedCommand.Execute(null);
    }

    private static readonly LocationDto Salzburg = TestData.Location with { Id = Guid.NewGuid(), Name = "Salzburg" };

    private static ActivityViewModel OpenWithLocations(StubApi api, CurrentUser user) =>
        new(api.Client(), user, new TimerTime(Local(10)))
        {
            LocationSource = () => TestData.Location,
            LocationsSource = () => [TestData.Location, Salzburg],
        };

    private static CurrentUser NotAllLocations() =>
        new("u9", "k@aispa.test", "Kim", 1, new CurrentAccess(Guid.NewGuid(), "Test-Spa", StaffRole.Reception, false, [TestData.LocationId, Salzburg.Id]), null, [AccessRight.ViewCalendar, AccessRight.Book]);

    [Fact]
    public async Task Standort_Alle_Standorte_gibt_es_nur_mit_Zugang_zu_allen_und_ruft_den_Endpunkt_aller_Standorte_mit_Standort_je_Zeile()
    {
        var allRoute = $"GET /api/history?from={Today}&until={Today}";
        var api = Api($"from={Today}&until={Today}", Entry(1, Local(9)))
            .On(allRoute, new ActivityPage([Entry(2, Local(10)) with { LocationName = "Salzburg" }, Entry(1, Local(9)) with { LocationName = "Wien" }], null));
        var owner = OpenWithLocations(api, TestData.Owner());
        var limited = OpenWithLocations(api, NotAllLocations());
        var single = Open(api);

        await owner.OpenAsync();
        await limited.OpenAsync();
        await single.OpenAsync();

        // Vorbelegung aus dem Kalender; „Alle Standorte“ steht nur im Feld der Person mit Zugang zu allen, ein einzelner Standort hat kein Feld.
        Assert.Equal(["Alle Standorte", "Wien", "Salzburg"], owner.Locations.Select(o => o.Name));
        Assert.Equal(["Wien", "Salzburg"], limited.Locations.Select(o => o.Name));
        Assert.Equal(("Wien", true, false), (owner.LocationChoice?.Name, owner.HasLocationChoice, owner.IsAllLocations));
        Assert.False(single.HasLocationChoice);
        Assert.DoesNotContain(owner.Rows.OfType<ActivityRow>(), r => r.LocationTail.Length > 0);

        owner.LocationChoice = owner.Locations[0];
        await WaitUntilAsync(() => api.Calls.Any(c => c.Route == allRoute) && owner.Rows.OfType<ActivityRow>().Count() == 2);

        Assert.True(owner.IsAllLocations);
        Assert.Equal(["Rita · Rezeption · Salzburg", "Rita · Rezeption · Wien"], owner.Rows.OfType<ActivityRow>().Select(r => r.Meta + r.LocationTail));
    }

    [Fact]
    public async Task Ausgabe_gibt_es_nur_fuer_die_Leitung_und_nimmt_die_Filter_der_Liste_mit()
    {
        var api = Api($"from={Today}&until={Today}");
        var owner = OpenWithLocations(api, TestData.Owner());
        var reception = Open(api, TestData.Reception());
        await owner.OpenAsync();

        Assert.Null(reception.Export);
        owner.TimeFrom = new TimeOnly(8, 0);
        owner.TimeUntil = new TimeOnly(12, 0);
        owner.KindChips.Single(c => c.Label == "Stornos").IsOn = true;
        var wien = $"api/locations/{TestData.LocationId}/history/export?format=xlsx&from={Today}&until={Today}&timeFrom=08:00&timeUntil=12:00&kinds=Cancelled&kinds=Restored";
        Assert.Equal(["Verlauf (Excel)", "Verlauf (CSV)"], owner.Export!.Options.Select(o => o.Label));
        Assert.Equal(wien, owner.Export.Options[0].Path());

        owner.LocationChoice = owner.Locations[0];
        Assert.Equal($"api/history/export?format=csv&from={Today}&until={Today}&timeFrom=08:00&timeUntil=12:00&kinds=Cancelled&kinds=Restored", owner.Export.Options[1].Path());
    }

    [Fact]
    public async Task Uhrzeit_und_Ich_senden_ihre_Parameter_stehen_am_Knopf_und_zaehlen_fuer_Filter_zuruecksetzen()
    {
        var timed = $"{HistoryRoute}?from={Today}&until={Today}&timeFrom=08:00&timeUntil=12:00";
        var mine = $"{timed}&actor=u3";
        var api = Api($"from={Today}&until={Today}").On(timed, new ActivityPage([], null)).On(mine, new ActivityPage([], null));
        var activity = Open(api);
        await activity.OpenAsync();
        Assert.Equal(("Uhrzeit", false, false), (activity.TimeFilterText, activity.HasTimeFilter, activity.HasFilter));

        activity.TimeFrom = new TimeOnly(8, 0);
        activity.TimeUntil = new TimeOnly(12, 0);
        await WaitUntilAsync(() => api.Calls.Any(c => c.Route == timed));
        // „Ich (Katrin)“ steht als erster Eintrag nach „Alle Personen“ im Feld „Person“.
        Assert.Equal(["Alle Personen", "Ich (Katrin)"], activity.People.Select(p => p.Name));
        activity.Person = activity.People[1];
        await WaitUntilAsync(() => api.Calls.Any(c => c.Route == mine));

        Assert.Equal(("08:00–12:00", true, true), (activity.TimeFilterText, activity.HasTimeFilter, activity.HasFilter));

        // „Filter zurücksetzen“ leert auch die Uhrzeit und die Person.
        await activity.ResetAsync();
        Assert.Equal(("Uhrzeit", false, false), (activity.TimeFilterText, activity.HasTimeFilter, activity.HasFilter));
        Assert.Null(activity.Person.UserId);
    }

    [Fact]
    public async Task Trefferzahlen_und_Tagessummen_kommen_mit_der_ersten_Seite_und_bleiben_beim_Nachladen_stehen()
    {
        var counts = new Dictionary<ActivityKind, int> { [ActivityKind.Booked] = 5, [ActivityKind.Cancelled] = 2, [ActivityKind.Restored] = 1 };
        var sums = new[] { new ActivityDaySum(new DateOnly(2027, 3, 1), 120m, -20m) };
        var first = new ActivityPage([Entry(4, Local(10)), Entry(3, Local(9))], 3, null, counts, sums);
        var second = new ActivityPage([Entry(2, Local(8))], null);
        var filteredFirst = new ActivityPage([Entry(4, Local(10))], null, null, counts, sums);
        var api = new StubApi()
            .On($"{HistoryRoute}?from={Today}&until={Today}", first)
            .On($"{HistoryRoute}?from={Today}&until={Today}&before=3", second)
            .On($"{HistoryRoute}?from={Today}&until={Today}&channel=Reception", filteredFirst);
        var activity = Open(api);
        await activity.OpenAsync();

        Assert.Equal(["Buchungen 5", "Verschoben 0", "Stornos 3", "Zahlungen 0"], activity.QuickChips.Select(c => $"{c.Label} {c.CountText}"));
        Assert.Equal([false, true, false, true], activity.QuickChips.Select(c => c.IsEmpty));
        Assert.Equal("Zahlungen 120,00\u00a0€ · Stornos -20,00\u00a0€", activity.Rows.OfType<ActivityDayHeader>().Single().Sum);

        await activity.LoadMoreAsync();
        Assert.Equal(3, activity.Rows.OfType<ActivityRow>().Count());
        Assert.Equal("5", activity.QuickChips[0].CountText);
        Assert.StartsWith("Zahlungen 120", activity.Rows.OfType<ActivityDayHeader>().Single().Sum, StringComparison.Ordinal);

        // Unter einem Filter nennt der Tageskopf es dazu.
        activity.Channel = activity.Channels.Single(c => c.Channel == ActivityChannel.Reception);
        await WaitUntilAsync(() => activity.Rows.OfType<ActivityRow>().Count() == 1);
        Assert.EndsWith("(gefiltert)", activity.Rows.OfType<ActivityDayHeader>().Single().Sum, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Tagessumme_bei_Alle_Standorte_fehlt_bei_gemischten_Waehrungen_und_steht_bei_gleicher()
    {
        var allRoute = $"GET /api/history?from={Today}&until={Today}";
        var sums = new[] { new ActivityDaySum(new DateOnly(2027, 3, 1), 120m, 0m) };
        var api = Api($"from={Today}&until={Today}", Entry(1, Local(9))).On(allRoute, new ActivityPage([Entry(2, Local(10))], null, null, null, sums));
        var mixed = new ActivityViewModel(api.Client(), TestData.Owner(), new TimerTime(Local(10))) { LocationSource = () => TestData.Location, LocationsSource = () => [TestData.Location, Salzburg with { Currency = "CHF" }] };
        var same = OpenWithLocations(api, TestData.Owner());
        await mixed.OpenAsync();
        await same.OpenAsync();

        mixed.LocationChoice = mixed.Locations[0];
        same.LocationChoice = same.Locations[0];
        await WaitUntilAsync(() => api.Calls.Count(c => c.Route == allRoute) == 2 && same.Rows.OfType<ActivityDayHeader>().Any(h => h.HasSum));

        Assert.False(mixed.Rows.OfType<ActivityDayHeader>().Single().HasSum);
        Assert.StartsWith("Zahlungen 120", same.Rows.OfType<ActivityDayHeader>().Single().Sum, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Die_Zaehlzeile_nennt_alle_Eintraege_mit_Filter_x_von_y_und_bleibt_beim_Nachladen_stehen()
    {
        var frame = $"{HistoryRoute}?from={Today}&until={Today}";
        var api = new StubApi()
            .On(frame, new ActivityPage([Entry(4, Local(10)), Entry(3, Local(9))], 3, Matching: 1340, All: 1340))
            .On($"{frame}&before=3", new ActivityPage([Entry(2, Local(8))], null))
            .On($"{frame}&channel=Reception", new ActivityPage([Entry(4, Local(10))], null, Matching: 12, All: 1340))
            .On($"{frame}&channel=Online", null, System.Net.HttpStatusCode.InternalServerError);
        var activity = Open(api);
        Assert.False(activity.HasCount);
        await activity.OpenAsync();
        Assert.Equal("1.340 Einträge", activity.CountText);

        await activity.LoadMoreAsync();
        Assert.Equal((3, "1.340 Einträge"), (activity.Rows.OfType<ActivityRow>().Count(), activity.CountText));

        activity.Channel = activity.Channels.Single(c => c.Channel == ActivityChannel.Reception);
        await WaitUntilAsync(() => activity.CountText == "12 von 1.340 Einträgen");

        // Ein Fehler lässt keine alte Zahl über der leeren Liste stehen.
        activity.Channel = activity.Channels.Single(c => c.Channel == ActivityChannel.Online);
        await WaitUntilAsync(() => activity.Error is not null);
        Assert.False(activity.HasCount);
    }

    [Fact]
    public async Task Der_Termintag_ist_der_Rahmen_der_Zaehlzeile_und_kein_Filter()
    {
        var day = $"{HistoryRoute}?appointmentDay=2027-03-02";
        var api = Api($"from={Today}&until={Today}")
            .On($"{day}&kinds=Cancelled&kinds=Restored", new ActivityPage([Entry(1, Local(9), ActivityKind.Cancelled)], null, Matching: 1, All: 5))
            .On(day, new ActivityPage([Entry(1, Local(9))], null, Matching: 5, All: 5));
        var activity = Open(api);
        await activity.OpenAsync();

        await activity.ShowDayAsync(new DateOnly(2027, 3, 2), ActivityKind.Cancelled);
        Assert.Equal("1 von 5 Einträgen", activity.CountText);

        activity.KindChips.Single(c => c.IsOn).IsOn = false;
        await activity.ReloadAsync();
        Assert.Equal(("5 Einträge", true), (activity.CountText, activity.HasFilter));
    }
}
