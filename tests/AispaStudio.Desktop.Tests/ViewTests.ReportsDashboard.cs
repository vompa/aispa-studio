using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using static AispaStudio.Desktop.Tests.ReportSample;

namespace AispaStudio.Desktop.Tests;

/// <summary>„Management“ als Dashboard mit zwei Ebenen (ADR 0107, Paket 4b): Überblick mit „Das fällt auf“ und Leitkennzahlen, dazu sechs Reiter mit den Tabellen. Alle Fälle als Inhaberin, außer dem ohne Betragsrecht.</summary>
public sealed partial class ViewTests
{
    private static readonly string[] DetailTabs = ["ManagementRevenueTab", "ManagementUtilizationTab", "ManagementStaffTab", "ManagementGuestsTab", "ManagementLossesTab", "ManagementBenchmarkTab"];

    private static readonly (int Width, int Height)[] LossWindowSizes = [(1100, 680), (1440, 900)];

    private static readonly string[] LossTables = ["LossesByEmployeeTable", "LossesByTreatmentTable"];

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
            K("voucherLiabilities", "Offene Gutscheine (heute)", 450m, null, "€", null, RevenueGroup),
            K("appointments", "Behandlungen", 212m, 190m, "", true, "Auslastung"),
            K("staffUtilization", "Auslastung Personal", 67.2m, 64m, "%", true, "Auslastung"),
            K("roomUtilization", "Auslastung Räume", 61.7m, 60m, "%", true, "Auslastung"),
            K("openRequests", "Offene Anfragen (heute)", 3m, null, "", null, "Auslastung"),
            K("customers", "Gäste", 150m, 141m, "", true, "Gäste"),
            K("newCustomers", "Neue Gäste", 34m, 29m, "", true, "Gäste"),
            K("returningRate", "Stammgäste-Anteil", 52m, 55m, "%", true, "Gäste"),
            K("rebookingRate", "Folgetermin gebucht", 61m, 58m, "%", true, "Gäste"),
            K("lapsingRegulars", "Abwandernde Stammgäste (heute)", 7m, null, "", false, "Gäste"),
            K("noShowRate", "No-Show-Quote", 5.9m, 4.4m, "%", false, "Ausfälle"),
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
                new EmployeeKpi(PersonId, "Lisa Berger", 120m, 98m, 82, hidden ? null : 40m),
                new EmployeeKpi(Guid.Parse("10000000-0000-0000-0000-0000000000a2"), "Lena Huber", 110m, 80m, 73, hidden ? null : 38m),
                new EmployeeKpi(Guid.Parse("10000000-0000-0000-0000-0000000000a3"), "Marco Steiner", 100m, 70m, 70, hidden ? null : 36m),
                new EmployeeKpi(Guid.Parse("10000000-0000-0000-0000-0000000000a4"), "Nina Gruber", 90m, 60m, 67, hidden ? null : 34m),
                new EmployeeKpi(PaulId, "Paul Wagner", 80m, 28m, 35, hidden ? null : 49.29m),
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
        .On(ManagementRoute(new DateOnly(2026, 10, 1), Today).Replace(LocationId.ToString(), StockSample.Salzburg.Id.ToString(), StringComparison.Ordinal), DashboardReport(hidden))
        .On(BenchmarkRoute(30), new BenchmarkReport(LocationId, "Wien", Today.AddDays(-29), Today, "EUR", "Österreich, ähnliche Größe", 24, true,
        [
            new BenchmarkMetric("utilization", "Auslastung Personal", "%", 67.2m, 50m, 60m, 70m, true, BenchmarkRating.AboveMedian, null),
            new BenchmarkMetric("noShow", "No-Show-Quote", "%", 5.9m, 7m, 5m, 3m, false, BenchmarkRating.BelowMedian, "Anzahlung für Neukunden prüfen."),
            new BenchmarkMetric("cancellation", "Storno-Quote", "%", 4.2m, 8m, 6m, 4m, false, BenchmarkRating.AboveMedian, null),
        ],
        ["Vergleichswerte sind Beispieldaten."]));

    /// <summary>Rollt so, dass die Oberkante des Controls an der Oberkante des sichtbaren Bereichs liegt (soweit die Seite reicht), damit die Bilder die Karten und nicht das Seitenende zeigen.</summary>
    private static void ScrollToTopOf(ScrollViewer scroll, Control target)
    {
        var top = target.TranslatePoint(new Point(0, 0), (Visual)scroll.Content!)?.Y ?? 0;
        scroll.Offset = new Avalonia.Vector(0, Math.Clamp(top - 8, 0, Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height)));
    }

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
        Assert.Contains("netto gesamt 15.800,00 €", tiles[0].Hint);
        var scroll = Named<ScrollViewer>(window, "FormScroll");
        // Die Zeilen A und B liegen bei 1440 × 900 vollständig im sichtbaren Bereich; Zeile C beginnt dort mit Überschrift und ersten Zeilen, ihr Rest braucht rund 30 px Rollen,
        // seit der Bericht rechts 76 px für den Knopf „KI und Hilfe“ frei lässt (Entscheidung des Auftraggebers vom 30.11.2026: der Knopf verdeckt keine Werte)
        string[] rows = ["OverviewRowA", "ManagementLeadTiles"];
        Assert.All(rows, name => Assert.True(BottomOf(window, Named<Control>(window, name)) <= BottomOf(window, scroll) + 0.5, $"{name} endet bei {BottomOf(window, Named<Control>(window, name)):F0}, Bereich bei {BottomOf(window, scroll):F0}"));
        string[] started = ["OverviewEmployeeCard", "OverviewTreatmentCard", "OverviewForecastCard"];
        Assert.All(started, name => Assert.True(TopOf(window, Named<Control>(window, name)) + 120 <= BottomOf(window, scroll), $"{name} beginnt bei {TopOf(window, Named<Control>(window, name)):F0}, Bereich endet bei {BottomOf(window, scroll):F0}"));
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

    private static StubApi FiguresApi() => DashboardApi()
        .On(ManagementRoute(new DateOnly(2026, 10, 1), Today), DashboardReport(false) with
        {
            CashDifferences = [new CashDifferenceDay(new DateOnly(2026, 10, 2), 2, 1.38m, -2.50m, -1.12m), new CashDifferenceDay(new DateOnly(2026, 10, 3), 1, 0m, -12m, -12m)],
            OpenVouchers = new OpenVoucherList(132, 9_480.50m,
            [
                new OpenVoucherRow("••••9RDT", "Wertgutschein", new DateOnly(2021, 4, 12), new DateOnly(2026, 4, 12), 50m, null, true),
                new OpenVoucherRow("••••K2PA", "Paket", new DateOnly(2025, 11, 3), new DateOnly(2028, 12, 31), 420m, 6, false),
                new OpenVoucherRow("••••77QM", "Leistungsgutschein", new DateOnly(2026, 9, 20), null, 79m, null, false),
            ]),
            LateCancellations = new LateCancellationSummary(3, 8, 1, 0),
            SickLeave = new SickLeaveSummary(7, 3),
            TaxByRate = [new TaxLineDto(TaxCategory.Normal, 20m, 19_320m, 16_100m, 3_220m), new TaxLineDto(TaxCategory.Reduced1, 10m, 1_100m, 1_000m, 100m)],
            NotTaxable = [new NonTaxableAmount("Wertgutscheine (nicht steuerbar)", 1_450m)],
            LaborCosts =
            [
                new LaborCostRow(PersonId, "Anna", 142.5m, 36m, false, 5_130m), new LaborCostRow(Guid.NewGuid(), "Ben", 80m, 30m, true, 2_400m),
                new LaborCostRow(Guid.NewGuid(), "Chiara", 12m, null, false, null),
            ],
        });

    [Fact]
    public Task Management_Zahlentabellen_stehen_mit_Zeilen_und_Summe_in_ihrem_Reiter() => Render("hell", "berichte-dashboard-zahlentabellen", async (window, main) =>
    {
        // Given ein Bericht mit Kassendifferenzen an zwei Tagen; When der Reiter Umsatz offen ist
        var (shell, reports) = await OpenReports(window, main, ReportsViewModel.ManagementTab);
        reports.Management.SelectedSection = ReportArea.Revenue;
        await Pump(Settling);

        // Then steht die Tabelle mit beiden Tagen und der Summe sichtbar da
        var scroll = Named<ScrollViewer>(window, "FormScroll");
        var cash = Named<ContentControl>(window, "ManagementCashDifferences");
        var taxes = Named<ContentControl>(window, "ManagementTaxes");
        ScrollToTopOf(scroll, taxes);
        await Pump(Settling);
        Assert.True(taxes.IsEffectivelyVisible);
        Assert.Contains("3.320,00 €", VisibleBlocks(taxes).Select(t => t.Text));
        Assert.Contains(VisibleBlocks(taxes), t => t.Text?.EndsWith("Nicht in der Tabelle, weil nicht steuerbar: Wertgutscheine 1.450,00 €.", StringComparison.Ordinal) == true);
        Assert.True(cash.IsEffectivelyVisible);
        var texts = VisibleBlocks(cash).Select(t => t.Text).ToList();
        Assert.Contains("Kassendifferenz je Tag", texts);
        Assert.Contains("-14,50 €", texts);
        SaveShot(window, "t-148-umsatz", "hell");

        // And die offenen Gutscheine stehen mit gekürztem Code und der Summe aller da
        var vouchers = Named<ContentControl>(window, "ManagementOpenVouchers");
        ScrollToTopOf(scroll, vouchers);
        await Pump(Settling);
        var voucherTexts = VisibleBlocks(vouchers).Select(t => t.Text).ToList();
        Assert.Contains("••••K2PA · Paket, 6 offen", voucherTexts);
        Assert.Contains("Summe aller 132", voucherTexts);
        Assert.False(Named<Button>(window, "ManagementVoucherToggle").IsEffectivelyVisible);
        SaveShot(window, "t-149-gutscheine", "hell");

        // And im Reiter No-Shows und Stornos stehen die Stornos nach dem Zeitpunkt der Absage
        reports.Management.SelectedSection = ReportArea.Losses;
        await Pump(Settling);
        var notice = Named<ContentControl>(window, "ManagementLateCancellations");
        ScrollToTopOf(scroll, notice);
        await Pump(Settling);
        Assert.Contains("Unter 24 Stunden vor Beginn", VisibleBlocks(notice).Select(t => t.Text));
        SaveShot(window, "t-149-stornos", "hell");

        // And im Reiter Personal stehen die Lohnkosten; die Summe sagt, dass eine Person ohne Satz fehlt
        reports.Management.SelectedSection = ReportArea.Staff;
        await Pump(Settling);
        var wages = Named<ContentControl>(window, "ManagementLaborCosts");
        ScrollToTopOf(scroll, wages);
        await Pump(Settling);
        Assert.True(wages.IsEffectivelyVisible);
        var sick = Named<ContentControl>(window, "ManagementSickLeave");
        ScrollToTopOf(scroll, sick);
        await Pump(Settling);
        Assert.Contains("Im Vergleichszeitraum", VisibleBlocks(sick).Select(t => t.Text));
        SaveShot(window, "t-149-personal", "hell");
        var wageTexts = VisibleBlocks(wages).Select(t => t.Text).ToList();
        Assert.Contains("Summe ohne 1 Person ohne Satz", wageTexts);
        Assert.Contains("7.530,00 €", wageTexts);
        SaveShot(window, "t-148-personal", "hell");
        return shell.AdminPage;
    }, FiguresApi());

    [Fact]
    public Task Management_Gutscheine_Alle_zeigen_wechselt_zwischen_zehn_und_allen_geladenen_Zeilen() => Render("hell", "berichte-dashboard-gutscheine-alle", async (window, main) =>
    {
        // Given 100 geladene offene Gutscheine bei 132 insgesamt; When der Reiter Umsatz offen ist
        var (shell, reports) = await OpenReports(window, main, ReportsViewModel.ManagementTab);
        reports.Management.SelectedSection = ReportArea.Revenue;
        await Pump(Settling);
        var scroll = Named<ScrollViewer>(window, "FormScroll");
        var vouchers = Named<ContentControl>(window, "ManagementOpenVouchers");
        var toggle = Named<Button>(window, "ManagementVoucherToggle");
        ScrollToTopOf(scroll, vouchers);
        await Pump(Settling);
        int Rows() => VisibleBlocks(vouchers).Count(t => t.Text?.StartsWith("••••", StringComparison.Ordinal) == true);

        // Then stehen zuerst zehn Zeilen da, der Knopf heißt „Alle zeigen“ und der Hinweis nennt zehn von 132
        Assert.Equal(10, Rows());
        Assert.Equal("Alle zeigen", toggle.Content);
        Assert.Equal("Alle zeigen: alle geladenen offenen Gutscheine", AutomationProperties.GetName(toggle));
        Assert.Contains(VisibleBlocks(vouchers), t => t.Text?.EndsWith("Gezeigt: 10 von 132.", StringComparison.Ordinal) == true);

        // And nach dem Klick stehen alle 100 da, der Fokus bleibt am Knopf und die Ansicht springt nicht ans Listenende
        var offsetBefore = scroll.Offset.Y;
        ClickCenter(window, toggle);
        await Pump(Settling);
        Assert.Equal(offsetBefore, scroll.Offset.Y);
        Assert.Equal(100, Rows());
        Assert.Equal("Weniger zeigen", toggle.Content);
        Assert.Contains(VisibleBlocks(vouchers), t => t.Text?.EndsWith("Gezeigt: 100 von 132.", StringComparison.Ordinal) == true);
        Assert.True(toggle.IsFocused);

        // And nach dem zweiten Klick wieder zehn, und der Knopf liegt im sichtbaren Bereich (die Tabelle ist kürzer geworden)
        toggle.BringIntoView();
        await Pump(Settling);
        ClickCenter(window, toggle);
        await Pump(Settling);
        Assert.Equal(10, Rows());
        Assert.Equal("Alle zeigen", toggle.Content);
        var inViewport = toggle.TranslatePoint(new Point(0, toggle.Bounds.Height), scroll)?.Y;
        Assert.InRange(inViewport ?? double.MaxValue, 0, scroll.Viewport.Height);
        return shell.AdminPage;
    }, VouchersApi());

    private static StubApi VouchersApi() => DashboardApi()
        .On(ManagementRoute(new DateOnly(2026, 10, 1), Today), DashboardReport(false) with
        {
            OpenVouchers = new OpenVoucherList(132, 9_480.50m,
            [
                .. Enumerable.Range(1, 100).Select(i => new OpenVoucherRow($"••••{i:D4}", "Wertgutschein", new DateOnly(2026, 9, 20), new DateOnly(2027, 1, 1).AddDays(i), 10m + i, null, false)),
            ]),
        });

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

        // And die Pflichtkarten stehen mit dem Recht auf die Pflichtberichte da, die Gutscheine ohne Betrag und ohne falschen Hinweis
        var vouchers = Named<Border>(window, "OverviewVoucherCard");
        Assert.True(vouchers.IsEffectivelyVisible);
        Assert.True(Named<Border>(window, "OverviewWorkingTimeCard").IsEffectivelyVisible);
        var voucherTexts = VisibleBlocks(vouchers).Select(t => t.Text).ToList();
        Assert.Contains(reports.Compliance.OpenVoucherText, voucherTexts);
        Assert.DoesNotContain(voucherTexts, t => t?.Contains('€', StringComparison.Ordinal) == true || t?.Contains("Verbindlichkeit", StringComparison.Ordinal) == true);
        return shell.AdminPage;
    }, ReportsApi().On("GET /api/auth/me", Owner() with { Rights = [.. Owner().Rights.Where(r => r != AccessRight.ViewAmountReports)] })
        .On(ManagementRoute(new DateOnly(2026, 10, 1), Today), DashboardReport(hidden: true))
        .On(ComplianceRoute, Compliance(hidden: true)));

    [Fact]
    public Task Management_Ueberblick_schneidet_bei_1440_mal_900_in_keiner_Karte_einen_Text_ab() => Render("hell", "berichte-dashboard-ueberblick-karten", async (window, main) =>
    {
        // Given der Überblick mit zwei Standorten bei 1440 × 900
        var (shell, _) = await OpenReports(window, main, ReportsViewModel.ManagementTab);
        await Pump(Settling);
        await Pump(Settling);

        // Then ragt kein sichtbarer Text über den rechten Rand seiner Karte, und kein Text ohne Kürzung ist schmaler als sein Inhalt
        var cards = Named<Controls.CardColumns>(window, "OverviewCards");
        var blocks = VisibleBlocks(cards).Where(t => !string.IsNullOrEmpty(t.Text)).ToList();
        Assert.NotEmpty(blocks);
        var overhang = blocks.Select(t => (Block: t, Card: t.GetVisualAncestors().OfType<Border>().First(b => b.Classes.Contains("card"))))
            .Where(p => RightOf(window, p.Block) > RightOf(window, p.Card) + 0.5 || (p.Block.TextTrimming == TextTrimming.None && p.Block.Bounds.Width < p.Block.DesiredSize.Width - 0.5))
            .Select(p => $"{p.Block.Text} {RightOf(window, p.Block):F0} > {RightOf(window, p.Card):F0}").ToList();
        Assert.Empty(overhang);

        // And jede Zeile der Standorte hat einen sichtbaren Namen (Breite über 0), mit Wien und Salzburg
        var locations = Named<Border>(window, "OverviewLocations");
        Assert.True(locations.IsEffectivelyVisible);
        var names = VisibleBlocks(locations).Where(t => t.Text is "Wien" or "Salzburg").ToList();
        Assert.NotEmpty(names);
        Assert.All(names, t => Assert.True(t.Bounds.Width > 0, t.Text));

        // Bildschirmfotos (nur mit AISPA_SCREENSHOTS): unteres Ende bei 1440 und die breite Anordnung bei 2000
        var scroll = Named<ScrollViewer>(window, "FormScroll");
        ScrollToTopOf(scroll, cards);
        await Pump(Settling);
        SaveShot(window, "berichte-dashboard-ueberblick-karten-unten", "hell");
        window.MinWidth = window.MinHeight = 0;
        (window.Width, window.Height) = (2000, 1000);
        await Pump(Settling);
        await Pump(Settling);
        ScrollToTopOf(scroll, cards);
        await Pump(Settling);
        SaveShot(window, "berichte-dashboard-ueberblick-karten-2000", "hell");
        return shell.AdminPage;
    }, DashboardApi());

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
        // Der Bildlauf endet 72 px über dem Fensterrand (Platz für „KI und Hilfe“, T-327); die Kennzahlen dürfen in diesen Streifen hineinragen, aber nicht darüber hinaus
        Assert.True(BottomOf(window, Named<Control>(window, "ManagementLeadTiles")) <= BottomOf(window, scroll) + 72 + 0.5, $"Leitkennzahlen enden bei {BottomOf(window, Named<Control>(window, "ManagementLeadTiles")):F0}, Bereich bei {BottomOf(window, scroll):F0}, Tiles {Named<Control>(window, "ManagementLeadTiles").Bounds.Height:F0}, Auffälligkeiten {Named<Control>(window, "ManagementInsights").Bounds.Height:F0}");

        // And die Hinweise der Leitkennzahlen sind auf zwei Zeilen gekürzt, der volle Text steht im Tooltip
        var hints = Named<Control>(window, "ManagementLeadTiles").GetVisualDescendants().OfType<TextBlock>().Where(t => t.Name == "StatTileHint" && t.IsEffectivelyVisible).ToList();
        Assert.NotEmpty(hints);
        Assert.All(hints, t => Assert.Equal((2, t.Text), (t.MaxLines, ToolTip.GetTip(t))));
        return shell.AdminPage;
    }, DashboardApi());

    [Theory]
    [InlineData(TextSize.Normal)]
    [InlineData(TextSize.Large)]
    [InlineData(TextSize.ExtraLarge)]
    public async Task Management_Ausfaelle_halten_beide_Tabellen_bei_1100_und_1440_innerhalb_der_Karte(TextSize size)
    {
        try
        {
            await Render("hell", $"berichte-dashboard-ausfaelle-breite-{size}", (window, main) => LossTablesFit(window, main, size), DashboardApi());
        }
        finally
        {
            await Session.Dispatch(() =>
            {
                ResetTextSize();
                return Task.FromResult(true);
            }, CancellationToken.None);
        }
    }

    private static async Task<object> LossTablesFit(Window window, MainViewModel main, TextSize size)
    {
        // Given der Reiter „No-Shows und Stornos“ mit Beträgen, in der Schriftstufe
        var (shell, reports) = await OpenReports(window, main, ReportsViewModel.ManagementTab);
        reports.Management.SelectedSection = ReportArea.Losses;
        ChooseTextSize(main, size);
        window.MinWidth = window.MinHeight = 0;
        foreach (var (width, height) in LossWindowSizes)
        {
            (window.Width, window.Height) = (width, height);
            await Pump(Settling);
            await Pump(Settling);

            // Then liegt in beiden Tabellen jeder Text ganz in der Karte, und kein Text ist schmaler als sein Inhalt
            foreach (var name in LossTables)
            {
                var table = Named<StackPanel>(window, name);
                var card = table.GetVisualAncestors().OfType<Border>().First(b => b.Classes.Contains("card"));
                var limit = RightOf(window, card) - card.Padding.Right + 0.5;
                var cut = VisibleBlocks(table).Where(t => !string.IsNullOrEmpty(t.Text))
                    .Where(t => RightOf(window, t) > limit || t.Bounds.Width < t.DesiredSize.Width - 0.5)
                    .Select(t => $"{width}: {name} „{t.Text}“ rechts {RightOf(window, t):F0} > {limit:F0}").ToList();
                Assert.Empty(cut);

                // And kein Spaltenkopf braucht mehr als zwei Zeilen (drei Zeilen heißt: ein Wort bricht in der Mitte)
                var tall = VisibleBlocks(table).Where(t => t.Classes.Contains("tablehead") && t.TextLayout.TextLines.Count > 2)
                    .Select(t => $"{width}: {name} „{t.Text}“ {t.TextLayout.TextLines.Count} Zeilen").ToList();
                Assert.Empty(tall);
            }
        }

        return shell.AdminPage;
    }

    [Fact]
    public Task Management_Berichte_lassen_in_jeder_Bildlaufstellung_den_KI_Knopf_frei() => Render("hell", "berichte-ki-knopf-bildlauf", async (window, main) =>
    {
        // Given Überblick und Gäste bei Minimum und 1440, jeweils am Anfang, in der Mitte und am Ende des Bildlaufs
        var (shell, reports) = await OpenReports(window, main, ReportsViewModel.ManagementTab);
        window.MinWidth = window.MinHeight = 0;
        var scroll = Named<ScrollViewer>(window, "FormScroll");
        var covered = new List<string>();
        foreach (var area in new[] { ReportArea.Overview, ReportArea.Guests })
        {
            reports.Management.SelectedSection = area;
            foreach (var (width, height) in LossWindowSizes)
            {
                (window.Width, window.Height) = (width, height);
                await Pump(Settling);
                await Pump(Settling);
                var maxOffset = Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height);
                foreach (var offset in new[] { 0, maxOffset / 2, maxOffset })
                {
                    scroll.Offset = new Vector(0, offset);
                    await Pump(Settling);

                    // Then überschneidet kein sichtbarer Text des Berichts den Knopf
                    var knob = InWindow(window, Named<Button>(window, "CompanionFab"));
                    var area2 = InWindow(window, scroll);
                    covered.AddRange(VisibleBlocks(scroll).Where(t => !string.IsNullOrWhiteSpace(t.Text))
                        .Where(t => InWindow(window, t) is var r && r.Intersects(area2) && r.Intersects(knob))
                        .Select(t => $"{area} {width}x{height} @{offset:F0}: „{t.Text}“ {InWindow(window, t)}"));
                }
            }
        }

        Assert.True(covered.Count == 0, $"Der Knopf verdeckt Text: {string.Join("; ", covered)}");
        return shell.AdminPage;
    }, DashboardApi());

    [Fact]
    public Task Management_Gaeste_Kanalkarte_endet_nahe_unter_ihrer_letzten_Zeile() => Render("hell", "berichte-dashboard-gaeste-kanaele", async (window, main) =>
    {
        // Given der Reiter „Gäste“ mit der kurzen Karte „Buchungen nach Kanal“ neben „Beste Gäste“
        var (shell, reports) = await OpenReports(window, main, ReportsViewModel.ManagementTab);
        reports.Management.SelectedSection = ReportArea.Guests;
        await Pump(Settling);
        await Pump(Settling);

        // Then ist die Kanalkarte nicht auf die Höhe der Nachbarkarte gezogen, sondern endet nahe unter der letzten Zeile
        var channels = Named<StackPanel>(window, "ManagementChannels");
        var card = channels.GetVisualAncestors().OfType<Border>().First(b => b.Classes.Contains("card"));
        var neighbour = Named<StackPanel>(window, "ManagementTopGuests").GetVisualAncestors().OfType<Border>().First(b => b.Classes.Contains("card"));
        Assert.True(neighbour.Bounds.Height > card.Bounds.Height + 20, $"Kanalkarte {card.Bounds.Height:F0} hoch, Nachbarkarte {neighbour.Bounds.Height:F0}");
        Assert.True(BottomOf(window, card) - BottomOf(window, channels) <= card.Padding.Bottom + 1, $"Karte endet {BottomOf(window, card) - BottomOf(window, channels):F0} unter dem Inhalt");
        return shell.AdminPage;
    }, DashboardApi());

    [Fact]
    public Task Management_Kopfzeile_verweist_beim_Fragezeichen_der_KI_Auswertung_auf_deren_Hilfe() => Render("hell", "berichte-dashboard-hilfe-ki", async (window, main) =>
    {
        // Given der Management-Bericht mit dem Knopf „Mit KI auswerten“
        var (shell, _) = await OpenReports(window, main, ReportsViewModel.ManagementTab);
        var button = Named<Button>(window, "ManagementAnalyzeButton");

        // Then öffnet das Fragezeichen direkt daneben das Hilfethema zur KI-Auswertung
        var help = ((Panel)button.GetVisualParent()!).Children.OfType<Controls.HelpButton>().Single();
        Assert.Equal("berichte-mit-ki-auswerten", help.Topic);
        return shell.AdminPage;
    }, DashboardApi());

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Management_Ueberblick_zeigt_Gutscheine_und_Arbeitszeit_mit_denselben_Zahlen_wie_die_Pflichtberichte(string theme) => Render(theme, "berichte-dashboard-ueberblick-pflichtkarten", async (window, main) =>
    {
        // Given der Überblick mit den Pflichtberichten, die die Karten mit der Pflichtberichts-Ansicht teilen
        var (shell, reports) = await OpenReports(window, main, ReportsViewModel.ManagementTab);
        Assert.Same(reports.Compliance, reports.Management.Compliance);

        // Then zeigen die Karten Anzahl und Betrag der Gutscheine, die Pakete und die Zeile der Arbeitszeit wie die Pflichtberichte unten
        var vouchers = Named<Border>(window, "OverviewVoucherCard");
        var working = Named<Border>(window, "OverviewWorkingTimeCard");
        Assert.True(vouchers.IsEffectivelyVisible);
        Assert.True(working.IsEffectivelyVisible);
        var voucherTexts = VisibleBlocks(vouchers).Select(t => t.Text).ToList();
        Assert.Contains(reports.Compliance.OpenVoucherText, voucherTexts);
        Assert.Contains(reports.Compliance.VoucherAmountText, voucherTexts);
        Assert.Contains(reports.Compliance.PackageUnitsText, voucherTexts);
        var row = reports.Compliance.WorkingTime.Single();
        Assert.Contains(row.Name, VisibleBlocks(working).Select(t => t.Text));
        Assert.Contains(row.Hours, VisibleBlocks(working).Select(t => t.Text));
        Assert.Equal(2, Controls.CardColumns.GetColumnSpan(working));

        // And die Karte nennt den Monat
        Assert.Contains(VisibleBlocks(working), t => t.Text?.Contains("Oktober 2026", StringComparison.Ordinal) == true);
        ScrollToTopOf(Named<ScrollViewer>(window, "FormScroll"), vouchers);
        await Pump(Settling);
        SaveShot(window, "berichte-dashboard-ueberblick-pflichtkarten", theme);
        return shell.AdminPage;
    }, DashboardApi());

    [Fact]
    public Task Management_Ueberblick_blendet_Krank_ohne_das_Recht_darauf_aus() => Render("hell", "berichte-dashboard-ueberblick-ohne-krank", async (window, main) =>
    {
        // Given Pflichtberichte, in denen der Server den Krankenstand zurückhält
        var (shell, _) = await OpenReports(window, main, ReportsViewModel.ManagementTab);

        // Then fehlen in der Karte die Spalte und ihre Werte, die übrigen Spalten bleiben
        var texts = VisibleBlocks(Named<Border>(window, "OverviewWorkingTimeCard")).Select(t => t.Text).ToList();
        Assert.Contains("Urlaub (Tage)", texts);
        Assert.DoesNotContain("Krank (Tage)", texts);
        Assert.DoesNotContain("0", texts);
        return shell.AdminPage;
    }, DashboardApi().On(ComplianceRoute, Compliance() with { SickLeaveHidden = true, WorkingTime = [Compliance().WorkingTime[0] with { SickDays = 0, Warnings = [] }] }));

    [Fact]
    public Task Management_Ueberblick_zeigt_ohne_offene_Gutscheine_und_Dienste_die_Leerzustaende() => Render("hell", "berichte-dashboard-ueberblick-pflichtkarten-leer", async (window, main) =>
    {
        // Given Pflichtberichte ohne Gutscheine, Pakete und Dienste
        var (shell, _) = await OpenReports(window, main, ReportsViewModel.ManagementTab);

        // Then sagen beide Karten, dass nichts offen ist
        Assert.True(Shows(window, "Keine offenen Gutscheine oder Pakete."));
        Assert.Contains(VisibleBlocks(Named<Border>(window, "OverviewWorkingTimeCard")), t => t.Text == "Keine Dienste im Zeitraum.");
        return shell.AdminPage;
    }, DashboardApi().On(ComplianceRoute, Compliance() with { OpenVouchers = 0, VoucherLiabilities = 0m, OpenPackages = 0, PackageUnitsLeft = 0, WorkingTime = [] }));

    [Fact]
    public Task Management_Verlauf_zeigt_Datumsmarken_ohne_Ueberlappung_und_Skala_im_Reiter_Umsatz_und_kompakt_im_Ueberblick() => Render("hell", "berichte-verlauf-achsen", async (window, main) =>
    {
        // Given der Überblick mit den kompakten Diagrammen
        var (shell, reports) = await OpenReports(window, main, ReportsViewModel.ManagementTab);
        await Pump(Settling);

        // Then steht links nur der Höchstwert, und unter dem Umsatzverlauf (1. bis 19.10.2026) steht je Montag eine Marke samt erstem und letztem Tag
        var compact = window.GetVisualDescendants().OfType<Controls.TrendBars>().First(c => c.IsEffectivelyVisible && c.Classes.Contains("compact") && c.Title is null);
        Assert.Equal(["1.180 €"], ScaleOf(compact));
        Assert.Equal(["Do 01.10.", "Mo 05.10.", "Mo 12.10.", "Mo 19.10."], ShownDates(compact));
        var rooms = window.GetVisualDescendants().OfType<Controls.TrendBars>().First(c => c.IsEffectivelyVisible && c.Title is { } t && t.StartsWith("Auslastung der Räume", StringComparison.Ordinal));
        Assert.Single(ScaleOf(rooms));
        Assert.EndsWith(" %", ScaleOf(rooms)[0], StringComparison.Ordinal);
        AssertAxisInside(compact);
        AssertAxisInside(rooms);
        SaveShot(window, "berichte-verlauf-ueberblick", "hell");

        // And im Reiter Umsatz stehen links Höchstwert, Mitte und 0, und die Marken liegen im Diagramm und berühren sich nicht
        reports.Management.SelectedSection = ReportArea.Revenue;
        await Pump(Settling);
        var revenue = Named<Controls.TrendBars>(window, "TrendRevenueChart");
        revenue.BringIntoView();
        await Pump(Settling);
        Assert.Equal(["1.180 €", "590 €", "0 €"], ScaleOf(revenue));
        // (die Karten stehen bei 1440 px in zwei Spalten, seit der Bericht rechts 76 px frei lässt; im Diagramm von rund 590 px Breite haben alle vier Marken Platz)
        Assert.Equal(["Do 01.10.", "Mo 05.10.", "Mo 12.10.", "Mo 19.10."], ShownDates(revenue));
        AssertAxisInside(revenue);
        Assert.Equal(["17", "9", "0"], ScaleOf(Named<Controls.TrendBars>(window, "TrendAppointmentsChart")));
        SaveShot(window, "berichte-verlauf-umsatz", "hell");
        return shell.AdminPage;
    }, DashboardApi());

    private static List<string> ScaleOf(Controls.TrendBars chart) =>
        [.. chart.GetVisualDescendants().OfType<Grid>().Single(g => g.Name == "TrendScale").Children.OfType<TextBlock>().Select(t => t.Text ?? "")];

    private static List<string> ShownDates(Controls.TrendBars chart) =>
        [.. chart.GetVisualDescendants().OfType<Panel>().Single(g => g.Name == "TrendAxis").Children.OfType<TextBlock>().Where(t => t.Bounds.Width > 0).Select(t => t.Text ?? "")];

    private static void AssertAxisInside(Controls.TrendBars chart)
    {
        var axis = chart.GetVisualDescendants().OfType<Panel>().Single(g => g.Name == "TrendAxis");
        var shown = axis.Children.OfType<TextBlock>().Where(t => t.Bounds.Width > 0).OrderBy(t => t.Bounds.X).ToList();
        Assert.All(shown, t => Assert.True(t.Bounds.X >= -0.5 && t.Bounds.Right <= axis.Bounds.Width + 0.5, $"{t.Text} ragt aus der Achse"));
        Assert.All(shown.Zip(shown.Skip(1)), pair => Assert.True(pair.First.Bounds.Right <= pair.Second.Bounds.X, $"{pair.First.Text} berührt {pair.Second.Text}"));
    }
}
