using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Seite „Verlauf“ (Arbeitsanweisung Verlauf, Aufgabe B): Einträge aller Arten in Hell und Dunkel, als Inhaberin und als Rezeption, Leerzustand.</summary>
public sealed partial class ViewTests
{
    private static readonly string ActivityToday = $"GET /api/locations/{SpaSample.LocationId}/history?from=2026-10-19&until=2026-10-19";

    private static readonly string[] SecondRow = ["KindChip", "AllKindsButton", "PersonBox", "ChannelBox", "ResetChip"];

    private static readonly string[] FirstRow = ["SearchBox", "PeriodBar", "TimeButton"];

    private static readonly string[] QuickKindChips = ["Buchungen", "Verschoben", "Stornos", "Zahlungen"];

    private static ActivityEntry Activity(long seq, DateTimeOffset at, ActivityKind kind, string text, string? customer = "Brigitte Müller", string? actor = "Rita",
        ActivityChannel channel = ActivityChannel.Reception, bool? late = null, IReadOnlyList<ActivityValue>? values = null, decimal? amount = null, string? method = null,
        string? receipt = null, string? treatment = null, string? employee = null, DateTimeOffset? start = null, int? more = null, string? original = null, decimal? fee = null,
        bool? noShowFee = null, decimal? unrefunded = null) =>
        new(seq, at, kind, text, actor, channel, Guid.NewGuid(), customer, Guid.NewGuid(), null, null, values ?? [], late, Amount: amount, PaymentMethod: method, ReceiptNumber: receipt,
            TreatmentName: treatment, EmployeeName: employee, AppointmentStart: start, MoreTreatments: more, OriginalReceiptNumber: original, FeeAmount: fee, IsNoShowFee: noShowFee,
            UnrefundedDeposit: unrefunded);

    private static ActivityPage ActivitySample(bool leadership, bool rich = false)
    {
        var yesterday = SpaSample.At(17, 20).AddDays(-1);
        List<ActivityEntry> items =
        [
            Activity(22, SpaSample.At(11, 45), ActivityKind.Paid, "Ausfallgebühr 30,00 € bezahlt", amount: 30m, method: "Karte", receipt: "2026-0414", noShowFee: true),
            Activity(21, SpaSample.At(11, 40), ActivityKind.StatusChanged, "Als nicht erschienen markiert von Rita", values: [new("Status", "Gebucht", "Nicht erschienen")],
                treatment: "Fußreflexzonenmassage", employee: "Katrin", start: SpaSample.At(11, 0), fee: 30m),
            Activity(20, SpaSample.At(11, 12), ActivityKind.Paid, "Bezahlt bar: 85,00 € (Beleg 2026-0412)", amount: 85m, method: "Bar", receipt: "2026-0412",
                treatment: "Gesichtsbehandlung", more: 1, start: SpaSample.At(9, 0)),
            Activity(19, SpaSample.At(10, 55), ActivityKind.Booked, "Angelegt von Online-Buchung", customer: "Anna Huber", actor: "Online-Buchung", channel: ActivityChannel.Online,
                treatment: "Hot-Stone-Massage", employee: "Lena", start: SpaSample.At(15, 0).AddDays(1)),
            Activity(18, SpaSample.At(10, 30), ActivityKind.Restored, "Stornierung zurückgenommen von Rita", treatment: "Rückenmassage", employee: "Lena", start: SpaSample.At(14, 0)),
            Activity(17, SpaSample.At(10, 5), ActivityKind.Cancelled, "Storniert von Rita: Krank", late: true, values: [new("Status", "Gebucht", "Storniert"), new("Grund", null, "Krank")],
                treatment: "Rückenmassage", employee: "Lena", start: SpaSample.At(14, 0), fee: 30m, unrefunded: 30m),
            Activity(16, SpaSample.At(9, 50), ActivityKind.Moved, "Verschoben von Lena", actor: "Lena", treatment: "Gesichtsbehandlung", employee: "Katrin", start: SpaSample.At(10, 30).AddDays(1),
                values: [new("Beginn", "19.10.2026 14:00", "20.10.2026 10:30"), new("Raum", "Zeder", "Lotus")]),
            Activity(15, SpaSample.At(9, 40), ActivityKind.StatusChanged, "Eingecheckt von Rita", values: [new("Status", "Gebucht", "Eingecheckt")], treatment: "Rückenmassage", start: SpaSample.At(10, 0)),
            Activity(14, SpaSample.At(9, 30), ActivityKind.AppointmentChanged, "Geändert von Rita", treatment: "Rückenmassage", start: SpaSample.At(13, 0),
                values: [new("Raum", "Zeder", "Lotus"), new("Dauer", "60 Min.", "90 Min."), new("Preis", "79,00 €", "99,00 €")]),
            Activity(13, SpaSample.At(9, 20), ActivityKind.Deposit, "Anzahlung 30,00 € bar", actor: "Rita", amount: 30m, method: "Bar", receipt: "2026-0411",
                treatment: "Aromaöl-Massage", start: SpaSample.At(11, 0).AddDays(1)),
            Activity(12, SpaSample.At(9, 10), ActivityKind.ReceiptVoided, "Beleg storniert", actor: "Rita", amount: -85m, method: "Bar", receipt: "2026-0413", original: "2026-0409"),
            Activity(11, SpaSample.At(9, 0), ActivityKind.CustomerCreated, "Angelegt von Rita", customer: "Paul Muster"),
            Activity(10, SpaSample.At(8, 50), ActivityKind.CustomerChanged, "Geändert von Rita: Telefon 0664 111 → 0664 222"),
            Activity(9, SpaSample.At(8, 40), ActivityKind.TreatmentChanged, "Preis geändert von Katrin: 79,00 € → 89,00 €", customer: null, actor: "Katrin"),
            Activity(8, SpaSample.At(8, 30), ActivityKind.Booked, "Angelegt von der Terminannahme", actor: null, treatment: "Gesichtsbehandlung", channel: ActivityChannel.Background),
        ];
        if (leadership)
        {
            items.Add(Activity(7, SpaSample.At(8, 20), ActivityKind.RosterChanged, "Dienst eingetragen von Katrin: Lena 09:00–17:00", customer: null, actor: "Katrin"));
            items.Add(Activity(6, SpaSample.At(8, 10), ActivityKind.AccessChanged, "Rolle geändert von Katrin: Rezeption → Leitung", customer: null, actor: "Katrin"));
        }

        if (!rich)
        {
            items.Add(Activity(5, yesterday, ActivityKind.Booked, "Angelegt von Rita", treatment: "Rückenmassage"));
            return new ActivityPage(items, null, Matching: items.Count, All: items.Count);
        }

        // Mit Trefferzahlen und Tagessumme (T-154): der Server zählt, was die Liste zeigt, darum nur Einträge des gewählten Tages und alle Zeilen am Standort „Wien Innere Stadt“.
        var counts = items.GroupBy(i => i.Kind).ToDictionary(g => g.Key, g => g.Count());
        var sums = new[] { new ActivityDaySum(new DateOnly(2026, 10, 19), 145m, -85m) };
        ActivityActor[] actors = [new("u1", "Katrin Aigner"), new("u2", "Rita Steiner"), new("u3", "Lena Huber")];
        return new ActivityPage([.. items.Select(i => i with { LocationName = "Wien Innere Stadt" })], null, actors, counts, sums, items.Count, items.Count);
    }

    /// <summary>Öffnet die Liste „Alle Arten“ und gibt die Namen ihrer Häkchen zurück.</summary>
    private static async Task<List<string?>> OpenAllKinds(Window window)
    {
        var button = Named<Button>(window.GetVisualDescendants().OfType<ActivityView>().Single(), "AllKindsButton");
        button.Flyout!.ShowAt(button);
        await Pump(Settling);
        return [.. window.GetVisualDescendants().OfType<CheckBox>().Where(c => c.Name == "KindCheck").Select(c => (c.Content as ActivityKindChip)?.Label)];
    }

    private static List<string?> VisibleChips(Window window) =>
        [.. window.GetVisualDescendants().OfType<ActivityView>().Single().GetVisualDescendants().OfType<Button>()
            .Where(b => b.Name == "KindChip" && b.IsEffectivelyVisible).Select(b => (b.DataContext as ActivityKindChip)?.Label)];

    private static async Task OpenActivity(ShellViewModel shell, Func<bool>? done = null)
    {
        shell.SelectedPage = shell.Pages.First(p => p.Page == shell.Activity);
        for (var i = 0; i < 40 && !(done?.Invoke() ?? shell.Activity.Rows.Count > 0); i++)
        {
            await Pump();
        }

        await Pump(Settling);
    }

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Verlauf_Seite_zeigt_als_Inhaberin_Eintraege_aller_Arten_nach_Tagen(string theme) => Render(theme, "verlauf-seite", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        await OpenActivity(shell);

        // Navigation: „Verlauf“ direkt nach „Kunden“.
        var titles = shell.Pages.Select(p => p.Title).ToList();
        Assert.Equal(titles.IndexOf("Kunden") + 1, titles.IndexOf("Verlauf"));

        // Vier Schnell-Arten und der Knopf „Alle Arten“; der Zeitraum ist ein Umschalter, „Filter zurücksetzen“ erst bei einem Filter.
        var page = window.GetVisualDescendants().OfType<ActivityView>().Single();
        Assert.Equal(QuickKindChips, VisibleChips(window));
        Assert.True(Named<Button>(page, "AllKindsButton").IsEffectivelyVisible);
        Assert.True(Named<Border>(page, "PeriodBar").IsEffectivelyVisible);
        Assert.False(Named<Button>(page, "ResetChip").IsEffectivelyVisible);

        var headers = shell.Activity.Rows.OfType<ActivityDayHeader>().Select(h => h.Title).ToList();
        Assert.Equal(["Heute, Montag, 19. Oktober", "Gestern, Sonntag, 18. Oktober"], headers);
        var rows = window.GetVisualDescendants().OfType<ActivityView>().Single().GetVisualDescendants().OfType<ListBoxItem>().ToList();
        Assert.Contains(rows, r => ControlAutomationPeer.CreatePeerForElement(r).GetName() == "Bezahlt bar: 85,00 € (Beleg 2026-0412)");
        Assert.All(rows, r => Assert.False(HasUnreadableName(r, out var name), name));
        Assert.Contains(window.GetVisualDescendants().OfType<Border>(), b => b.Classes.Contains("pill") && b.IsEffectivelyVisible && b.Child is TextBlock { Text: "Kurzfristig" });

        return calendar;
    }, Api().On(ActivityToday, ActivitySample(leadership: true)));

    [Fact]
    public Task Verlauf_Liste_Alle_Arten_nennt_Termine_Geld_Kunden_und_Betrieb_mit_Haekchen_fuer_Stornos() => Render("hell", "verlauf-alle-arten", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        await OpenActivity(shell);

        shell.Activity.KindChips.Single(c => c.Label == "Stornos").IsOn = true;
        Assert.Equal(["Buchungen", "Verschoben", "Stornos", "Terminstatus", "Anfragen", "Zahlungen", "Neue Kunden", "Kundendaten", "Behandlungen", "Dienstplan", "Benutzer-Zugänge", "Exporte und Importe"],
            await OpenAllKinds(window));
        return calendar;
    }, Api().On(ActivityToday, ActivitySample(leadership: true)).On($"{ActivityToday}&kinds=Cancelled&kinds=Restored", ActivitySample(leadership: true)));

    [Fact]
    public Task Verlauf_Seite_zeigt_als_Rezeption_keine_Chips_fuer_Dienstplan_und_Zugaenge() => Render("hell", "verlauf-rezeption", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        await OpenActivity(shell);

        Assert.Contains("Zahlungen", VisibleChips(window));
        var kinds = await OpenAllKinds(window);
        Assert.Contains("Terminstatus", kinds);
        Assert.DoesNotContain("Dienstplan", kinds);
        Assert.DoesNotContain("Benutzer-Zugänge", kinds);
        Assert.DoesNotContain("Exporte und Importe", kinds);
        Assert.False(shell.Activity.HasPersonChoice);
        return calendar;
    }, ReceptionApi().On(ActivityToday, ActivitySample(leadership: false)));

    [Fact]
    public Task Verlauf_Leerzustand_bietet_Letzte_7_Tage_und_mit_Filter_Filter_zuruecksetzen_an() => Render("hell", "verlauf-leer", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        await OpenActivity(shell, () => shell.Activity.ShowEmpty);
        var page = window.GetVisualDescendants().OfType<ActivityView>().Single();
        Assert.Equal("Heute ist noch nichts passiert.", Named<TextBlock>(page, "EmptyText").Text);
        Assert.False(Named<Button>(page, "EmptyResetButton").IsEffectivelyVisible);
        Assert.False(Named<Button>(page, "ResetChip").IsEffectivelyVisible);

        // „Letzte 7 Tage anzeigen“ wechselt den Zeitraum und zeigt die Liste.
        await ClickAndSettle(window, Named<Button>(page, "EmptyWeekButton"));
        Assert.Equal(ActivityPeriod.Week, shell.Activity.Period);
        Assert.True(shell.Activity.Rows.Count > 0);
        shell.Activity.SetPeriodCommand.Execute(ActivityPeriod.Today);
        await OpenActivity(shell, () => shell.Activity.ShowEmpty);

        shell.Activity.KindChips.Single(c => c.Label == "Stornos").ToggleCommand.Execute(null);
        for (var i = 0; i < 40 && shell.Activity.IsLoading; i++)
        {
            await Pump();
        }

        await Pump(Settling);
        Assert.Equal("Nichts gefunden.", Named<TextBlock>(page, "EmptyText").Text);
        Assert.True(Named<Button>(page, "EmptyResetButton").IsEffectivelyVisible);
        Assert.False(Named<Button>(page, "EmptyWeekButton").IsEffectivelyVisible);
        Assert.True(Named<Button>(page, "ResetChip").IsEffectivelyVisible);
        return calendar;
    }, Api().On(ActivityToday, new ActivityPage([], null))
        .On($"{ActivityToday}&kinds=Cancelled&kinds=Restored", new ActivityPage([], null))
        .On(ActivityToday.Replace("from=2026-10-19", "from=2026-10-13", StringComparison.Ordinal), ActivitySample(leadership: true)));

    /// <summary>Paket 1 (T-154): Die leere Liste lag über dem Leerzustand und fing den Klick auf „Filter zurücksetzen“ ab; beide Knöpfe müssen mit echtem Klick wirken.</summary>
    [Theory]
    [InlineData("ResetChip")]
    [InlineData("EmptyResetButton")]
    public Task Verlauf_Klick_auf_Filter_zuruecksetzen_leert_den_Kanal_und_behaelt_den_Zeitraum(string button) => Render("hell", "verlauf-reset", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        await OpenActivity(shell);
        var page = window.GetVisualDescendants().OfType<ActivityView>().Single();

        shell.Activity.Channel = shell.Activity.Channels.Single(c => c.Channel == ActivityChannel.Background);
        await OpenActivity(shell, () => shell.Activity.ShowEmpty);
        Assert.Equal("Nichts gefunden.", Named<TextBlock>(page, "EmptyText").Text);
        await ClickAndSettle(window, Named<Button>(page, button));

        Assert.Null(shell.Activity.Channel.Channel);
        Assert.Equal(ActivityPeriod.Today, shell.Activity.Period);
        Assert.True(shell.Activity.Rows.Count > 0);
        return calendar;
    }, Api().On(ActivityToday, ActivitySample(leadership: true))
        .On($"{ActivityToday}&channel=Background", new ActivityPage([], null)));

    [Theory]
    [InlineData("hell", 1440)]
    [InlineData("dunkel", 1440)]
    [InlineData("hell", 1100)]
    [InlineData("dunkel", 1100)]
    public Task Verlauf_Leiste_mit_Standort_Uhrzeit_Trefferzahlen_und_Tagessumme_hat_hoechstens_zwei_Zeilen(string theme, int width) => Render(theme, $"verlauf-leiste-{width}", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        window.Width = width;
        await OpenActivity(shell);
        var activity = shell.Activity;
        activity.LocationChoice = activity.Locations[0];
        activity.TimeFrom = new TimeOnly(8, 0);
        activity.TimeUntil = new TimeOnly(12, 0);
        await OpenActivity(shell, () => activity.Rows.Count > 0 && activity.IsAllLocations && activity.QuickChips.All(c => c.Count is not null));
        var page = window.GetVisualDescendants().OfType<ActivityView>().Single();

        SaveShot(window, $"verlauf-leiste-{width}", theme);
        // Zeile 1: Suche, Zeitraum, Uhrzeit (Standort und Ausgabe stehen in der Kopfzeile); Zeile 2: Arten mit Zahlen, Person, Kanal und Zurücksetzen. Nichts bricht in eine dritte Zeile um.
        Assert.Equal("08:00–12:00", Named<Button>(page, "TimeButton").GetVisualDescendants().OfType<TextBlock>().First().Text);
        var first = FirstRow.Select(n => Named<Control>(page, n).TranslatePoint(default, page)!.Value.Y).ToList();
        Assert.True(first.Max() - first.Min() < 12, string.Join(", ", first));
        var second = SecondRow.Select(n => Named<Control>(page, n).TranslatePoint(default, page)!.Value.Y).ToList();
        Assert.True(second.Max() - second.Min() < 12, string.Join(", ", second));
        Assert.True(second.Min() > first.Max() + 12, $"{string.Join(", ", first)} / {string.Join(", ", second)}");
        // „Filter zurücksetzen“: breit mit Text, bei 1100 nur das Symbol (Name und Tooltip bleiben).
        var reset = Named<Button>(page, "ResetChip");
        Assert.Equal(width == 1440, reset.GetVisualDescendants().OfType<TextBlock>().Any(t => t.IsEffectivelyVisible && t.Text == "Filter zurücksetzen"));
        Assert.Equal("Filter zurücksetzen", Avalonia.Automation.AutomationProperties.GetName(reset));
        Assert.True(Named<Button>(page, "OutputButton").IsEffectivelyVisible);
        Assert.Contains(page.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text is { } text && text.StartsWith("Zahlungen 145", StringComparison.Ordinal) && text.EndsWith("(gefiltert)", StringComparison.Ordinal));
        // Die Zahl am Chip ist die Zahl der Zeilen, die ein Klick auf ihn zeigt.
        Assert.Equal(activity.Rows.OfType<ActivityRow>().Count(r => r.Entry.Kind == ActivityKind.Booked), activity.QuickChips.Single(c => c.Label == "Buchungen").Count);
        Assert.Contains(page.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && string.Concat(t.Inlines?.OfType<Run>().Select(r => r.Text) ?? []).EndsWith("Wien Innere Stadt", StringComparison.Ordinal));
        // Der Trenner hängt am Ende des vorigen Teils: kein Textteil der zweiten Zeile, der beim Umbruch eine Zeile eröffnen kann, beginnt mit „·“ (hinter dem Knopf steht der Text im selben Block).
        Assert.DoesNotContain(page.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Parent is WrapPanel && string.Concat(t.Inlines?.OfType<Run>().Select(r => r.Text) ?? []).StartsWith('·'));
        return calendar;
    }, Api().On(ActivityToday, ActivitySample(leadership: true))
        .On("GET /api/history?from=2026-10-19&until=2026-10-19", ActivitySample(leadership: true))
        .On("GET /api/history?from=2026-10-19&until=2026-10-19&timeFrom=08:00", ActivitySample(leadership: true))
        .On("GET /api/history?from=2026-10-19&until=2026-10-19&timeFrom=08:00&timeUntil=12:00", ActivitySample(leadership: true, rich: true)));

    /// <summary>Die Spalte der Kennzeichen war über eine geteilte Breite an die gerade sichtbaren Zeilen gebunden; bei diesen Höhen endete das Layout nie („Infinite layout loop“).</summary>
    [Theory]
    [InlineData(680)]
    [InlineData(700)]
    [InlineData(740)]
    [InlineData(800)]
    public Task Verlauf_bei_1100_Breite_kommt_bei_jeder_Hoehe_zur_Ruhe_und_die_Kennzeichen_stehen_in_einer_Spalte(int height) => Render("hell", $"verlauf-hoehe-{height}", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        await SetWindowSize(window, 1100, height);
        await OpenActivity(shell);

        var rows = Named<ListBox>(window.GetVisualDescendants().OfType<ActivityView>().Single(), "List").GetVisualDescendants().OfType<Grid>().Where(g => g.ColumnDefinitions.Count == 5).ToList();
        Assert.True(rows.Count > 4);
        Assert.Single(rows.Select(r => Math.Round(r.ColumnDefinitions[4].ActualWidth)).Distinct());
        return calendar;
    }, Api().On(ActivityToday, ActivitySample(leadership: true, rich: true)));

    private static async Task ClickAndSettle(Window window, Button button)
    {
        ClickCenter(window, button);
        await Pump(Settling);
    }

    [Fact]
    public Task Verlauf_Leiste_hat_bei_1100_Breite_hoechstens_zwei_Zeilen() => Render("hell", "verlauf-1100", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        window.Width = 1100;
        await OpenActivity(shell);
        shell.Activity.Channel = shell.Activity.Channels.Single(c => c.Channel == ActivityChannel.Online);
        await Pump(Settling);
        var page = window.GetVisualDescendants().OfType<ActivityView>().Single();

        // Zeile 1: Suche und Zeitraum; Zeile 2: Arten, Person, Kanal und Zurücksetzen. Nichts bricht in eine dritte Zeile um.
        Assert.Equal(Named<Control>(page, "SearchBox").Bounds.Y, Named<Control>(page, "PeriodBar").Bounds.Y, 4);
        var second = SecondRow.Select(n => Named<Control>(page, n).TranslatePoint(default, page)!.Value.Y).ToList();
        Assert.True(second.Max() - second.Min() < 12, string.Join(", ", second));

        // Die Beträge stehen untereinander (gleiche rechte Kante), und nichts in den Zeilen ist abgeschnitten.
        var list = Named<ListBox>(page, "List");
        var amounts = list.GetVisualDescendants().OfType<TextBlock>().Where(t => t.Classes.Contains("amount") && !string.IsNullOrEmpty(t.Text)).ToList();
        Assert.True(amounts.Count >= 2);
        var edges = amounts.Select(t => t.TranslatePoint(new Point(t.Bounds.Width, 0), list)!.Value.X).ToList();
        Assert.True(edges.Max() - edges.Min() < 1, string.Join(", ", edges));
        Assert.All(list.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && !string.IsNullOrEmpty(t.Text)),
            t => Assert.True(t.TranslatePoint(new Point(t.Bounds.Width, 0), list)!.Value.X <= list.Bounds.Width + 0.5, t.Text));
        return calendar;
    }, Api().On(ActivityToday, ActivitySample(leadership: true)).On($"{ActivityToday}&channel=Online", ActivitySample(leadership: true)));

    private static readonly Guid ActivityAppointment = Guid.NewGuid();

    private static List<ActivityEntry> SharedAppointmentEntries(bool all)
    {
        List<ActivityEntry> items =
        [
            Activity(30, SpaSample.At(11, 50), ActivityKind.Paid, "Bezahlt bar: 85,00 € (Beleg 2026-0412)", amount: 85m, method: "Bar", receipt: "2026-0412", treatment: "Gesichtsbehandlung", more: 2,
                start: SpaSample.At(9, 0)) with { AppointmentId = ActivityAppointment, ReceiptId = Guid.NewGuid() },
            Activity(29, SpaSample.At(11, 10), ActivityKind.StatusChanged, "Eingecheckt von Rita", values: [new("Status", "Gebucht", "Eingecheckt")], treatment: "Gesichtsbehandlung",
                start: SpaSample.At(9, 0)) with { AppointmentId = ActivityAppointment },
            Activity(28, SpaSample.At(10, 40), ActivityKind.AppointmentChanged, "Geändert von Rita", treatment: "Gesichtsbehandlung", start: SpaSample.At(9, 0),
                values: [new("Raum", "Zeder", "Lotus"), new("Dauer", "60 Min.", "90 Min."), new("Preis", "79,00 €", "99,00 €"), new("Person", "Lena", "Katrin")]) with { AppointmentId = ActivityAppointment },
        ];
        if (all)
        {
            items.Add(Activity(27, SpaSample.At(10, 20), ActivityKind.ReceiptVoided, "Beleg storniert", amount: -85m, method: "Bar", receipt: "2026-0413", original: "2026-0409") with
            {
                ReceiptId = Guid.NewGuid(),
                OriginalReceiptId = Guid.NewGuid(),
                OriginalReceiptIssuedAt = SpaSample.At(9, 0).AddDays(-1),
            });
            items.Add(Activity(26, SpaSample.At(9, 30), ActivityKind.Booked, "Angelegt von Rita", customer: "Anna Huber", treatment: "Rückenmassage", start: SpaSample.At(14, 0)));
        }

        items.Add(Activity(25, SpaSample.At(9, 0), ActivityKind.Booked, "Angelegt von Rita", treatment: "Gesichtsbehandlung", start: SpaSample.At(9, 0)) with { AppointmentId = ActivityAppointment });
        return items;
    }

    /// <summary>
    /// Paket 4 (T-154): „+ n weitere“ klappt die Zeile auf, ohne das Panel zu öffnen (Klick und Tastatur); die Zeilen des gewählten Termins sind hervorgehoben;
    /// „Alles zu diesem Termin“ setzt den Chip, der die Leiste bei 1100 Breite nicht in eine dritte Zeile bricht und sich mit einem Klick entfernen lässt.
    /// </summary>
    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Verlauf_Verweise_klappen_auf_Zeilen_des_Termins_sind_hervorgehoben_und_der_Termin_Chip_bricht_nicht_um(string theme) => Render(theme, "verlauf-termin-chip-entfernt-1100", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        await OpenActivity(shell);
        var activity = shell.Activity;
        var page = window.GetVisualDescendants().OfType<ActivityView>().Single();
        var rows = activity.Rows.OfType<ActivityRow>().ToList();
        var changed = rows.Single(r => r.Entry.Kind == ActivityKind.AppointmentChanged);

        // Klick auf „+ 2 weitere“ klappt auf, öffnet das Panel nicht; Enter und Leertaste klappen zu und auf.
        var link = page.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "ChangesLink" && ReferenceEquals(b.DataContext, changed) && b.IsEffectivelyVisible);
        Assert.Equal("Alle 4 Änderungen zeigen", link.GetValue(Avalonia.Automation.AutomationProperties.NameProperty));
        await ClickAndSettle(window, link);
        Assert.True(changed.IsExpanded);
        Assert.False(activity.HasPanel);
        link.Focus(NavigationMethod.Tab);
        Press(window, PhysicalKey.Enter, RawInputModifiers.None);
        Assert.False(changed.IsExpanded);
        Press(window, PhysicalKey.Space, RawInputModifiers.None);
        Assert.True(changed.IsExpanded);
        Assert.False(activity.HasPanel);
        await Pump(Settling);
        SaveShot(window, "verlauf-aufgeklappt", theme);

        // Die gewählte Zeile hebt die anderen Zeilen desselben Termins hervor.
        activity.SelectedItem = rows.Single(r => r.Entry.Kind == ActivityKind.StatusChanged);
        await Pump(Settling);
        Assert.Equal(3, page.GetVisualDescendants().OfType<Border>().Count(b => b.Classes.Contains("relatedrow") && b.Classes.Contains("related")));
        Assert.Equal(3, rows.Count(r => r.IsRelated));
        SaveShot(window, "verlauf-termin-hervorgehoben", theme);
        window.Width = 1100;
        await Pump(Settling);
        SaveShot(window, "verlauf-aufgeklappt-1100", theme);
        window.Width = 1440;

        // Das Panel bietet den Filter an; der Chip steht in der Leiste, 30 Tage, die Liste zeigt nur den Termin.
        activity.OpenSelected();
        await Pump(Settling);
        await ClickAndSettle(window, Named<Button>(page, "AppointmentEntriesLink"));
        for (var i = 0; i < 40 && activity.IsLoading; i++)
        {
            await Pump();
        }

        await Pump(Settling);
        var chip = Named<Button>(page, "AppointmentChip");
        Assert.True(chip.IsEffectivelyVisible);
        Assert.Equal(("Termin: Mo 19.10., 09:00 · Brigitte Müller", ActivityPeriod.Month, 4), (activity.AppointmentFilter?.Label, activity.Period, activity.Rows.OfType<ActivityRow>().Count()));
        Assert.True(Named<Button>(page, "ResetChip").IsEffectivelyVisible);
        SaveShot(window, "verlauf-termin-chip", theme);

        // Bei 1100 Breite steht der Chip neben dem Zeitraum und die zweite Zeile (Arten, Person, Kanal, Zurücksetzen) bleibt eine Zeile.
        window.Width = 1100;
        await Pump(Settling);
        Assert.Equal(Named<Control>(page, "SearchBox").Bounds.Y, Named<Control>(page, "AppointmentChip").Bounds.Y, 4);
        var second = SecondRow.Select(n => Named<Control>(page, n).TranslatePoint(default, page)!.Value.Y).ToList();
        Assert.True(second.Max() - second.Min() < 12, string.Join(", ", second));
        SaveShot(window, "verlauf-termin-chip-1100", theme);

        // Ein Klick auf den Chip entfernt den Filter.
        await ClickAndSettle(window, chip);
        Assert.Null(activity.AppointmentFilter);
        Assert.False(Named<Button>(page, "AppointmentChip").IsEffectivelyVisible);
        return calendar;
    }, Api().On(ActivityToday, new ActivityPage(SharedAppointmentEntries(all: true), null))
        .On(ActivityToday.Replace("from=2026-10-19", "from=2026-09-20", StringComparison.Ordinal) + $"&appointmentId={ActivityAppointment}", new ActivityPage(SharedAppointmentEntries(all: false), null)));
}
