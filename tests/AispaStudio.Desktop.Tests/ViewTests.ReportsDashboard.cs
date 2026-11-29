using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using static AispaStudio.Desktop.Tests.ReportSample;

namespace AispaStudio.Desktop.Tests;

/// <summary>„Management“ als Dashboard mit zwei Ebenen (ADR 0107, Paket 4b): Überblick mit „Das fällt auf“ und Leitkennzahlen, dazu sechs Reiter mit den Tabellen. Alle Fälle als Inhaberin, außer dem ohne Betragsrecht.</summary>
public sealed partial class ViewTests
{
    private static readonly string[] DetailTabs = ["ManagementRevenueTab", "ManagementUtilizationTab", "ManagementStaffTab", "ManagementGuestsTab", "ManagementLossesTab", "ManagementBenchmarkTab"];

    private static readonly string[] LapsingNames = ["Karl Huber", "Anna Lechner", "Peter Maier", "Sonja Weiss", "Tobias Koch", "Julia Brandl", "Franz Aigner"];

    private static readonly string[] FollowUpNames = ["Maria Berger", "Eva Moser", "Lukas Pichler", "Sabine Roth", "Martin Haas", "Claudia Fink"];

    private static readonly Guid PaulId = Guid.Parse("10000000-0000-0000-0000-0000000000a5");
    private static readonly Guid HamamId = Guid.Parse("a0000000-0000-0000-0000-000000000002");

    /// <summary>
    /// EIN stimmiger Beispielbericht (1.10. bis 19.10.2026, Vergleich Vormonat) wie eine echte API-Antwort: 19 Tage Verlauf, fünf Personen, sechs Behandlungen.
    /// Summen gelten quer durch den Bericht: Behandlungsstunden ÷ Dienststunden = Auslastung Personal (336 ÷ 500 = 67,2 %), No-Shows 14 und Stornos 9 (Gäste) plus 1 (Betrieb)
    /// je Person wie je Behandlung, No-Show-Quote 14 ÷ (212 + 14 + 10) = 5,9 %, Verlauf 14.900,00 € = Umsatz ohne Gutscheinverkauf (netto), Kanäle und Räume zählen 212 Behandlungen.
    /// Ohne Betragsrecht (<paramref name="hidden"/>) fehlen alle Beträge wie in der API.
    /// </summary>
    private static ManagementReportDto DashboardReport(bool hidden)
    {
        const string RevenueGroup = "Umsatz und Ertrag";
        Kpi K(string key, string label, decimal value, decimal? previous, string unit, bool? higher, string group, string? note = null) => new(key, label, value, previous, unit, higher, group, note);
        List<Kpi> all =
        [
            K("revenue", "Umsatz brutto", 18780m, 17420m, "€", true, RevenueGroup),
            K("revenueNet", "Umsatz netto", 15800m, 14650m, "€", true, RevenueGroup),
            K("averageTicket", "Durchschnittsbon netto", 83.16m, 80.10m, "€", true, RevenueGroup),
            K("serviceRevenueNet", "Umsatz ohne Gutscheinverkauf (netto)", 14900m, 13100m, "€", true, RevenueGroup),
            K("serviceAverageTicket", "Durchschnittsbon ohne Gutscheinverkauf (netto)", 78.42m, 74.30m, "€", true, RevenueGroup),
            K("vouchersSold", "Gutscheine verkauft", 900m, 750m, "€", null, RevenueGroup),
            K("vouchersRedeemed", "Gutscheine eingelöst", 1700m, 1520m, "€", null, RevenueGroup),
            K("contributionMargin", "Deckungsbeitrag", 5660m, 5480m, "€", true, RevenueGroup),
            K("contributionMarginRate", "Deckungsbeitrag in Prozent", 38m, 39m, "%", true, RevenueGroup),
            K("serviceRevenuePerShiftHour", "Umsatz je Dienststunde", 29.80m, 31.10m, "€", true, RevenueGroup),
            K("serviceRevenuePerTreatmentHour", "Umsatz je Behandlungsstunde", 44.35m, 45.20m, "€", true, RevenueGroup),
            K("productShare", "Produktanteil am Umsatz", 13.4m, 12.1m, "%", true, RevenueGroup),
            K("productRevenuePerAppointment", "Produktumsatz je Behandlung", 9.43m, 8.60m, "€", true, RevenueGroup),
            K("revenuePerGuest", "Umsatz je Gast", 99.33m, 94.10m, "€", true, RevenueGroup),
            K("voucherLiabilities", "Offene Gutscheine (heute)", 4200m, null, "€", null, RevenueGroup),
            K("appointments", "Behandlungen", 212m, 190m, "", true, "Auslastung"),
            K("staffUtilization", "Auslastung Personal", 67.2m, 64m, "%", true, "Auslastung"),
            K("roomUtilization", "Auslastung Räume", 61.7m, 60m, "%", true, "Auslastung"),
            K("openRequests", "Offene Anfragen (heute)", 3m, null, "", null, "Auslastung"),
            K("customers", "Gäste", 150m, 141m, "", true, "Gäste"),
            K("newCustomers", "Neue Gäste", 34m, 29m, "", true, "Gäste"),
            K("returningRate", "Stammgäste-Anteil", 52m, 55m, "%", true, "Gäste"),
            K("rebookingRate", "Folgetermin gebucht", 61m, 58m, "%", true, "Gäste"),
            K("lapsingRegulars", "Abwandernde Stammgäste (heute)", 7m, null, "", false, "Gäste"),
            K("noShowRate", "No-Show-Quote", 5.9m, 4.2m, "%", false, "Ausfälle"),
            K("cancellationRate", "Storno-Quote", 4.2m, 4.9m, "%", false, "Ausfälle"),
            K("lostRevenueNoShow", "Entgangen durch No-Show", 1260m, 980m, "€", false, "Ausfälle"),
            K("lostRevenueCancellation", "Entgangen durch Storno", 750m, 810m, "€", false, "Ausfälle"),
        ];
        var kpis = hidden ? [.. all.Where(k => k.Unit != "€" && k.Key != "contributionMarginRate" && k.Key != "productShare")] : all;

        // 19 Tage; sonntags geschlossen; der letzte Tag nimmt den Rest, damit die Summe stimmt (Umsatz 14.900,00 €, 212 Behandlungen)
        decimal[] revenue = [880m, 970m, 1100m, 0m, 690m, 830m, 880m, 950m, 1030m, 1140m, 0m, 710m, 840m, 910m, 980m, 1060m, 1180m, 0m];
        int[] appointments = [12, 13, 15, 0, 9, 11, 12, 13, 14, 16, 0, 10, 12, 13, 14, 15, 17, 0];
        var from = new DateOnly(2026, 10, 1);
        var trend = Enumerable.Range(0, 19).Select(i =>
        {
            var day = from.AddDays(i);
            var last = i == 18;
            var amount = last ? 14900m - revenue.Sum() : revenue[i];
            var count = last ? 212 - appointments.Sum() : appointments[i];
            return new TrendPoint(day, day, hidden ? null : amount, count, count == 0 ? 0m : 52m + (i * 7 % 30));
        }).ToList();

        return new ManagementReportDto(LocationId, from, Today, kpis,
            hidden ? [] : [new RevenueLine("Behandlungen", "SPA", 15480m, 12900m), new RevenueLine("Waren", "SHOP", 2400m, 2000m), new RevenueLine("Gutscheinverkauf", null, 900m, 900m)],
            hidden ? [] : [new RevenueLine("Karte", null, 11200m, 0m), new RevenueLine("Bar", null, 5880m, 0m), new RevenueLine("Gutschein", null, 1700m, 0m)],
            [
                new EmployeeKpi(PersonId, "Lisa Berger", 120m, 98m, 82, hidden ? null : 52m),
                new EmployeeKpi(Guid.Parse("10000000-0000-0000-0000-0000000000a2"), "Lena Huber", 110m, 80m, 73, hidden ? null : 46.5m),
                new EmployeeKpi(Guid.Parse("10000000-0000-0000-0000-0000000000a3"), "Marco Steiner", 100m, 70m, 70, hidden ? null : 44m),
                new EmployeeKpi(Guid.Parse("10000000-0000-0000-0000-0000000000a4"), "Nina Gruber", 90m, 60m, 67, hidden ? null : 41.2m),
                new EmployeeKpi(PaulId, "Paul Wagner", 80m, 28m, 35, hidden ? null : 38m),
            ],
            [
                new TreatmentKpi(TreatmentId, "Klassische Massage", 62, hidden ? null : 3720m, hidden ? null : 21m),
                new TreatmentKpi(HamamId, "Hamam-Ritual", 38, hidden ? null : 3040m, hidden ? null : -2.5m),
                new TreatmentKpi(Guid.Parse("a0000000-0000-0000-0000-000000000003"), "Fußreflexzonenmassage", 34, hidden ? null : 2040m, hidden ? null : 12m),
                new TreatmentKpi(Guid.Parse("a0000000-0000-0000-0000-000000000004"), "Aromaölmassage", 30, hidden ? null : 1980m, hidden ? null : 14.5m),
                new TreatmentKpi(Guid.Parse("a0000000-0000-0000-0000-000000000005"), "Hot-Stone-Massage", 26, hidden ? null : 1170m, hidden ? null : 9m),
                new TreatmentKpi(Guid.Parse("a0000000-0000-0000-0000-000000000006"), "Gesichtsbehandlung", 22, hidden ? null : 950m, hidden ? null : 11m),
            ],
            [], hidden, NoShows: 14, Cancellations: 10, Promotions: ReportSample.Promotions(hidden), Trend: trend,
            CompareFrom: new DateOnly(2026, 9, 1), CompareUntil: new DateOnly(2026, 9, 19))
        {
            Insights =
            [
                new("noShowRate", "No-Show-Quote 5,9 % (Grenzwert: ab 5 %).", ReportSections.Losses, false),
                new("employeeUtilization:" + PaulId, "Paul Wagner zu 35 % ausgelastet, 32 Punkte unter dem Mittel von 67 %.", ReportSections.Staff, false),
                .. hidden ? [] : new[] { new ReportInsight("treatmentMargin:" + HamamId, "Hamam-Ritual: Verlust von 2,50 € je Termin (Vollkosten).", ReportSections.Revenue, true) },
            ],
            CancelledByBusiness = 1,
            LossesByEmployee =
            [
                new(PersonId, "Lisa Berger", 4, 2, 1, hidden ? null : 540m), new(Guid.Parse("10000000-0000-0000-0000-0000000000a2"), "Lena Huber", 3, 2, 0, hidden ? null : 440m),
                new(Guid.Parse("10000000-0000-0000-0000-0000000000a3"), "Marco Steiner", 3, 1, 0, hidden ? null : 340m), new(Guid.Parse("10000000-0000-0000-0000-0000000000a4"), "Nina Gruber", 2, 2, 0, hidden ? null : 360m),
                new(PaulId, "Paul Wagner", 2, 2, 0, hidden ? null : 330m),
            ],
            LossesByTreatment =
            [
                new(TreatmentId, "Klassische Massage", 5, 3, 1, hidden ? null : 680m), new(HamamId, "Hamam-Ritual", 3, 2, 0, hidden ? null : 470m),
                new(Guid.Parse("a0000000-0000-0000-0000-000000000003"), "Fußreflexzonenmassage", 2, 1, 0, hidden ? null : 250m), new(Guid.Parse("a0000000-0000-0000-0000-000000000004"), "Aromaölmassage", 2, 1, 0, hidden ? null : 250m),
                new(Guid.Parse("a0000000-0000-0000-0000-000000000005"), "Hot-Stone-Massage", 1, 1, 0, hidden ? null : 190m), new(Guid.Parse("a0000000-0000-0000-0000-000000000006"), "Gesichtsbehandlung", 1, 1, 0, hidden ? null : 170m),
            ],
            LostGuests =
            [
                new(CustomerId, "Maria Berger", Today.AddDays(-2), "Klassische Massage", true), new(Guid.NewGuid(), "Karl Huber", Today.AddDays(-3), "Hamam-Ritual", false),
                new(Guid.NewGuid(), "Eva Moser", Today.AddDays(-5), "Aromaölmassage", true),
            ],
            LapsingGuests = [.. LapsingNames
                .Select((name, i) => new LapsingGuest(Guid.NewGuid(), name, new DateOnly(2026, 6, 30).AddDays(-i * 4), 7 - (i % 4)))],
            GuestsWithoutFollowUp = [.. FollowUpNames
                .Select((name, i) => new GuestWithoutFollowUp(Guid.NewGuid(), name, Today.AddDays(-2 - i), i % 2 == 0 ? "Klassische Massage" : "Hamam-Ritual"))],
            GuestsWithoutFollowUpCount = 6,
            RoomLoadAhead = [.. Enumerable.Range(0, 14).Select(i => new RoomDayLoad(Today.AddDays(i), i % 7 == 6 ? 0 : 48 + (i * 9 % 40), 8 + (i % 6)))],
            Forecast =
            [
                new ForecastWeek(Today, Today.AddDays(6), 42, hidden ? null : 3318m, 68.5m), new ForecastWeek(Today.AddDays(7), Today.AddDays(13), 37, hidden ? null : 2960m, 61m),
                new ForecastWeek(Today.AddDays(14), Today.AddDays(20), 24, hidden ? null : 1880m, 40.5m), new ForecastWeek(Today.AddDays(21), Today.AddDays(27), 11, hidden ? null : 790m, 18m),
            ],
            ForecastAsOf = Today,
            Rooms = [new RoomKpi(Guid.NewGuid(), "Raum Lotus", 66, 78), new RoomKpi(Guid.NewGuid(), "Raum Zen", 61, 70), new RoomKpi(Guid.NewGuid(), "Raum Salz", 58, 64)],
            Channels =
            [
                new ChannelKpi(AppointmentSource.Reception, "Rezeption", 98), new ChannelKpi(AppointmentSource.Online, "Online-Buchung", 71),
                new ChannelKpi(AppointmentSource.Phone, "Telefon", 31), new ChannelKpi(AppointmentSource.Email, "Mail", 12),
            ],
            TopGuests = [.. new[] { ("Maria Berger", 6, 540m), ("Eva Moser", 5, 455m), ("Lukas Pichler", 5, 430m), ("Sabine Roth", 4, 360m), ("Martin Haas", 4, 345m) }
                .Select(g => new GuestKpi(Guid.NewGuid(), g.Item1, g.Item2, hidden ? null : g.Item3))],
            LoadByWeekday =
            [
                new WeekdayLoad(DayOfWeek.Monday, 40m, 72.5m, 55m, null), new WeekdayLoad(DayOfWeek.Tuesday, 62m, 80m, 71m, 48m),
                new WeekdayLoad(DayOfWeek.Wednesday, 58m, 76m, 69m, 52m), new WeekdayLoad(DayOfWeek.Thursday, 64m, 82m, 74m, 55m),
                new WeekdayLoad(DayOfWeek.Friday, 70m, 88m, 81m, 66m), new WeekdayLoad(DayOfWeek.Saturday, 88m, 91.5m, 76m, 64m),
            ],
            WeakLoadBelow = 50m,
        };
    }

    private static StubApi DashboardApi(bool hidden = false) => ReportsApi()
        .On(ManagementRoute(new DateOnly(2026, 10, 1), Today), DashboardReport(hidden))
        .On(BenchmarkRoute(30), new BenchmarkReport(LocationId, "Wien", Today.AddDays(-29), Today, "EUR", "Österreich, ähnliche Größe", 24, true,
        [
            new BenchmarkMetric("utilization", "Auslastung Personal", "%", 67.2m, 50m, 60m, 70m, true, BenchmarkRating.AboveMedian, null),
            new BenchmarkMetric("noShow", "No-Show-Quote", "%", 5.9m, 7m, 5m, 3m, false, BenchmarkRating.BelowMedian, "Anzahlung für Neukunden prüfen."),
            new BenchmarkMetric("cancellation", "Storno-Quote", "%", 4.2m, 8m, 6m, 4m, false, BenchmarkRating.AboveMedian, null),
        ],
        ["Vergleichswerte sind Beispieldaten."]));

    private static IEnumerable<TextBlock> VisibleBlocks(Control root) => root.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible);

    [Fact]
    public Task Management_Ueberblick_zeigt_Auffaelligkeiten_und_fuenf_Leitkennzahlen_aber_keine_Detailtabellen() => Render("hell", "berichte-dashboard-ueberblick", async (window, main) =>
    {
        // Given der Bericht der Inhaberin mit drei Auffälligkeiten; When der Überblick offen ist (Vorgabe)
        var (shell, _) = await OpenReports(window, main, ReportsViewModel.ManagementTab);
        await Pump(Settling);

        // Then stehen „Das fällt auf“ mit drei Zeilen und fünf gleich breite Leitkennzahlen da, die Tabellen der Reiter aber nicht
        var insights = Named<Border>(window, "ManagementInsights");
        Assert.Equal(3, insights.GetVisualDescendants().OfType<Button>().Count(b => b.Name == "InsightLink" && b.IsEffectivelyVisible));
        var tiles = Named<ItemsControl>(window, "ManagementLeadTiles").GetVisualDescendants().OfType<Controls.StatTile>().ToList();
        Assert.Equal(["Umsatz ohne Gutscheinverkauf", "Auslastung Personal", "No-Shows und Stornos", "Umsatz je Dienststunde", "Offene Gutscheine (heute)"], tiles.Select(t => t.Label));
        Assert.Equal("ganzer Betrieb, Stand heute", tiles[4].Hint);
        Assert.Contains("netto gesamt 15.800,00 €", tiles[0].Hint);
        var scroll = Named<ScrollViewer>(window, "FormScroll");
        // Die Zeilen A bis C liegen vollständig im sichtbaren Bereich (ohne Rollen bei 1440 × 900); KI-Kommentar und Standorte dürfen darunter stehen
        string[] rows = ["OverviewRowA", "ManagementLeadTiles", "OverviewRowC"];
        Assert.All(rows, name => Assert.True(BottomOf(window, Named<Control>(window, name)) <= BottomOf(window, scroll) + 0.5, name));
        Assert.Single(tiles.Select(t => Math.Round(t.Bounds.Width)).Distinct());
        Assert.All(DetailTabs, name => Assert.False(Named<StackPanel>(window, name).IsEffectivelyVisible, name));
        Assert.False(Shows(window, "Umsatz nach Erlöskonto"));
        return shell.AdminPage;
    }, DashboardApi());

    [Fact]
    public Task Management_Klick_auf_eine_Auffaelligkeit_oeffnet_den_Reiter_mit_seiner_Tabelle() => Render("hell", "berichte-dashboard-auffaelligkeit-reiter", async (window, main) =>
    {
        // Given der Überblick, vom Boden der Seite aus gesehen; When man den Link der zweiten Auffälligkeit anklickt („No-Shows und Stornos“)
        var (shell, reports) = await OpenReports(window, main, ReportsViewModel.ManagementTab);
        var scroll = Named<ScrollViewer>(window, "FormScroll");
        scroll.Offset = new Avalonia.Vector(0, 40);
        var link = Named<Border>(window, "ManagementInsights").GetVisualDescendants().OfType<Button>().Where(b => b.Name == "InsightLink").ElementAt(0);
        await ClickScrolled(window, link);
        await Pump(Settling);

        // Then ist der Reiter offen, seine Tabelle sichtbar, die Seite an ihrem Anfang und der Fokus auf der ersten Überschrift des Reiters
        Assert.Equal(ReportArea.Losses, reports.Management.SelectedSection);
        Assert.True(Named<StackPanel>(window, "LossesByEmployeeTable").IsEffectivelyVisible);
        Assert.False(Named<StackPanel>(window, "ManagementOverview").IsEffectivelyVisible);
        Assert.Equal(0, scroll.Offset.Y);
        var heading = VisibleBlocks(Named<StackPanel>(window, "ManagementContent")).First(t => t.Classes.Contains("h2"));
        Assert.Same(heading, TopLevel.GetTopLevel(window)!.FocusManager!.GetFocusedElement());

        // And eine Auffälligkeit zu einer Behandlung öffnet den Reiter Umsatz und rollt die Tabelle „Behandlungen“ ins Bild, mit dem Fokus auf deren Überschrift
        reports.Management.SelectedSection = ReportArea.Overview;
        await Pump(Settling);
        var marginLink = Named<Border>(window, "ManagementInsights").GetVisualDescendants().OfType<Button>().Where(b => b.Name == "InsightLink").ElementAt(2);
        await ClickScrolled(window, marginLink);
        await Pump(Settling);
        var treatments = Named<StackPanel>(window, "ManagementTreatments");
        Assert.Equal(ReportArea.Revenue, reports.Management.SelectedSection);
        Assert.InRange(TopOf(window, treatments), TopOf(window, scroll) - 1, BottomOf(window, scroll) - 40);
        Assert.Equal("Behandlungen", ((TextBlock)TopLevel.GetTopLevel(window)!.FocusManager!.GetFocusedElement()!).Text);
        SaveShot(window, "berichte-dashboard-sprung-behandlungen", "hell");

        // Die Bilder der sechs Reiter für die Hilfe entstehen hier, wenn der Lauf Bildschirmfotos schreibt.
        if (Environment.GetEnvironmentVariable("AISPA_SCREENSHOTS") is { Length: > 0 })
        {
            foreach (var (area, name) in new[] { (ReportArea.Revenue, "umsatz"), (ReportArea.Utilization, "auslastung"), (ReportArea.Staff, "personal"), (ReportArea.Guests, "gaeste"),
                (ReportArea.Losses, "no-shows-stornos"), (ReportArea.Benchmark, "vergleich") })
            {
                reports.Management.SelectedSection = area;
                reports.Management.Compare = area == ReportArea.Benchmark;
                await Pump(Settling);
                SaveShot(window, $"berichte-dashboard-reiter-{name}", "hell");
                if (area == ReportArea.Revenue)
                {
                    // zweites Bild: gerollt bis Erlöskonto, Zahlungsart und Behandlungen
                    scroll.Offset = new Avalonia.Vector(0, scroll.Offset.Y + TopOf(window, Named<Control>(window, "ManagementRevenueColumns")) - TopOf(window, scroll) - 8);
                    await Pump(Settling);
                    SaveShot(window, "berichte-dashboard-reiter-umsatz-tabellen", "hell");
                    scroll.Offset = default;
                }
            }
        }

        return shell.AdminPage;
    }, DashboardApi());

    [Fact]
    public Task Management_Reiterleiste_hat_einen_Tab_Stopp_Pfeil_rechts_bewegt_den_Fokus_und_Enter_waehlt() => Render("hell", "berichte-dashboard-reiterleiste", async (window, main) =>
    {
        // Given der Überblick und der Fokus auf dem gewählten Reiter
        var (shell, reports) = await OpenReports(window, main, ReportsViewModel.ManagementTab);
        var strip = Named<Border>(window, "ManagementSections");
        var tabs = strip.GetVisualDescendants().OfType<Controls.TabButton>().ToList();
        Assert.Equal(7, tabs.Count);
        Assert.Equal(["Überblick"], tabs.Where(t => t.IsTabStop).Select(t => t.Content as string));
        tabs[0].Focus(NavigationMethod.Tab);

        // When Pfeil rechts gedrückt wird; Then wandert der Fokus zum nächsten Reiter, ohne zu wählen
        Press(window, PhysicalKey.ArrowRight, RawInputModifiers.None);
        await Pump(Settling);
        Assert.Same(tabs[1], TopLevel.GetTopLevel(window)!.FocusManager!.GetFocusedElement());
        Assert.Equal(ReportArea.Overview, reports.Management.SelectedSection);

        // And Enter wählt ihn
        Press(window, PhysicalKey.Enter, RawInputModifiers.None);
        await Pump(Settling);
        Assert.Equal(ReportArea.Revenue, reports.Management.SelectedSection);
        Assert.True(tabs[1].IsSelected);
        return shell.AdminPage;
    }, DashboardApi());

    [Fact]
    public Task Management_ohne_Betragsrecht_zeigt_fuenf_Kacheln_ohne_Euro_und_keine_Umsatzspalten() => Render("hell", "berichte-dashboard-ohne-betraege", async (window, main) =>
    {
        // Given eine Person ohne das Recht „Berichte mit Beträgen“, die den Bericht sieht
        var (shell, reports) = await OpenReports(window, main, ReportsViewModel.ManagementTab);

        // Then zeigt der Überblick fünf Kacheln, keine mit einem Euro-Wert, und keine Umsatzbalken
        var tiles = Named<ItemsControl>(window, "ManagementLeadTiles").GetVisualDescendants().OfType<Controls.StatTile>().ToList();
        Assert.Equal(["Auslastung Personal", "Auslastung Räume", "No-Shows und Stornos", "Offene Anfragen (heute)", "Abwandernde Stammgäste (heute)"], tiles.Select(t => t.Label));
        Assert.DoesNotContain(tiles, t => t.Value?.Contains('€', StringComparison.Ordinal) == true);
        Assert.False(Named<Controls.RankBars>(window, "OverviewTreatmentRevenueBars").IsEffectivelyVisible);
        Assert.True(Named<Controls.RankBars>(window, "OverviewTreatmentCountBars").IsEffectivelyVisible);

        // And im Reiter „No-Shows und Stornos“ fehlt die Spalte „Entgangener Umsatz“
        reports.Management.SelectedSection = ReportArea.Losses;
        await Pump(Settling);
        Assert.DoesNotContain(VisibleBlocks(Named<StackPanel>(window, "ManagementLossesTab")), t => t.Text?.StartsWith("Entgangener Umsatz", StringComparison.Ordinal) == true || t.Text?.Contains('€', StringComparison.Ordinal) == true);
        reports.Management.SelectedSection = ReportArea.Overview;
        await Pump(Settling);
        return shell.AdminPage;
    }, ReportsApi().On("GET /api/auth/me", Owner() with { Rights = [.. Owner().Rights.Where(r => r != AccessRight.ViewAmountReports)] })
        .On(ManagementRoute(new DateOnly(2026, 10, 1), Today), DashboardReport(hidden: true)));

    [Fact]
    public Task Management_Ueberblick_haelt_bei_1100_mal_680_die_Breite_ein() => Render("hell", "berichte-dashboard-ueberblick-1100", async (window, main) =>
    {
        // Given das Fenster am Minimum und der Überblick mit Beträgen
        var (shell, _) = await OpenReports(window, main, ReportsViewModel.ManagementTab);
        window.MinWidth = window.MinHeight = 0;
        (window.Width, window.Height) = (1100, 680);
        await Pump(Settling);
        await Pump(Settling);

        // Then liegt nichts rechts vom sichtbaren Bereich (kein waagrechter Rollbalken) und nichts ragt aus der Ansicht
        var scroll = Named<ScrollViewer>(window, "FormScroll");
        var view = window.GetVisualDescendants().OfType<Views.ManagementReportView>().Single();
        Assert.True(scroll.Extent.Width <= scroll.Viewport.Width + 0.5, $"Inhalt {scroll.Extent.Width} breiter als der Bereich {scroll.Viewport.Width}");
        var limit = RightOf(window, view) + 1.5;
        var outside = view.GetVisualDescendants().OfType<Control>().Where(c => c.IsEffectivelyVisible && c.Bounds.Width > 0 && c.GetVisualAncestors().All(a => a is not (Controls.Icon or ComboBox)) && RightOf(window, c) > limit)
            .Select(c => $"{c.GetType().Name} {c.Name} {RightOf(window, c):F0} > {limit:F0}").ToList();
        Assert.Empty(outside);

        // And „Das fällt auf“ und die Leitkennzahlen liegen vollständig im sichtbaren Bereich (Reihenfolge Auffälligkeiten, Kennzahlen, Verlauf)
        Assert.True(BottomOf(window, Named<Control>(window, "ManagementInsights")) <= BottomOf(window, scroll) + 0.5, "Das fällt auf");
        Assert.True(BottomOf(window, Named<Control>(window, "ManagementLeadTiles")) <= BottomOf(window, scroll) + 0.5, "Leitkennzahlen");
        return shell.AdminPage;
    }, DashboardApi());
}
