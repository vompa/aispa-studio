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

    private static ManagementReportDto DashboardReport(bool hidden)
    {
        Kpi Amount(string key, string label, decimal value, string unit = "€", string group = "Umsatz und Ertrag") => new(key, label, value, value * 0.9m, unit, true, group);
        List<Kpi> kpis =
        [
            new("staffUtilization", "Auslastung Personal", 48m, 52m, "%", true, "Auslastung"),
            new("roomUtilization", "Auslastung Räume", 58m, 60m, "%", true, "Auslastung"),
            new("openRequests", "Offene Anfragen (heute)", 3m, null, "", null, "Auslastung"),
            new("appointments", "Behandlungen", 212m, 190m, "", true, "Auslastung"),
            new("lapsingRegulars", "Abwandernde Stammgäste (heute)", 7m, null, "", false, "Gäste"),
            new("customers", "Gäste", 150m, 150m, "", true, "Gäste"),
            new("noShowRate", "No-Show-Quote", 5m, 8m, "%", false, "Ausfälle"),
        ];
        if (!hidden)
        {
            kpis.AddRange(
            [
                Amount("revenue", "Umsatz brutto", 19250.97m),
                Amount("revenueNet", "Umsatz netto", 16041.48m),
                Amount("serviceRevenueNet", "Umsatz ohne Gutscheinverkauf (netto)", 12850.39m),
                Amount("serviceRevenuePerShiftHour", "Umsatz je Dienststunde", 48.2m),
                new("voucherLiabilities", "Offene Gutscheine (heute)", 4200m, null, "€"),
                Amount("lostRevenueNoShow", "Entgangen durch No-Show", 316m, group: "Ausfälle"),
            ]);
        }

        var days = Enumerable.Range(0, 14).Select(i => new TrendPoint(Today.AddDays(i - 14), Today.AddDays(i - 14), hidden ? null : 400m + (i * 37 % 300), 6 + (i % 5), 55m + (i * 3 % 30))).ToList();
        return new ManagementReportDto(LocationId, new DateOnly(2026, 10, 1), Today, kpis,
            hidden ? [] : [new RevenueLine("Behandlungen (SPA)", null, 15420.47m, 12850.39m), new RevenueLine("Waren", null, 3830.50m, 3191.09m)],
            hidden ? [] : [new RevenueLine("Karte", null, 12680.97m, 0m), new RevenueLine("Bar", null, 6570.00m, 0m)],
            [
                new EmployeeKpi(PersonId, "Lisa Berger", 120m, 98m, 82, hidden ? null : 54m),
                new EmployeeKpi(Guid.NewGuid(), "Lena Huber", 110m, 76m, 69, hidden ? null : 47m),
                new EmployeeKpi(Guid.NewGuid(), "Marco Steiner", 100m, 48m, 48, hidden ? null : 39m),
            ],
            [
                new TreatmentKpi(TreatmentId, "Klassische Massage", 62, hidden ? null : 4960m, hidden ? null : 21m),
                new TreatmentKpi(Guid.NewGuid(), "Hamam-Ritual", 31, hidden ? null : 3100m, hidden ? null : -2.5m),
                new TreatmentKpi(Guid.NewGuid(), "Fußreflexzonenmassage", 28, hidden ? null : 1960m, hidden ? null : 12m),
            ],
            [], hidden, NoShows: 7, Cancellations: 9, Trend: days, CompareFrom: new DateOnly(2026, 9, 1), CompareUntil: new DateOnly(2026, 9, 19))
        {
            Insights =
            [
                new("noShowRate", "No-Show-Quote 5,0 %, über dem Grenzwert von 5 %.", ReportSections.Losses, false),
                new("staffUtilizationLow", "Auslastung Personal 48 %, unter dem Grenzwert von 55 %.", ReportSections.Utilization, false),
                hidden ? new("uncashed", "2 Termine noch nicht kassiert.", ReportSections.Revenue, false)
                    : new("treatmentMargin:" + TreatmentId, "Hamam-Ritual: Verlust von 2,50 € je Termin (Vollkosten).", ReportSections.Revenue, true),
            ],
            LossesByEmployee = [new(PersonId, "Lisa Berger", 3, 2, 1, hidden ? null : 180m), new(Guid.NewGuid(), "Lena Huber", 2, 3, 0, hidden ? null : 130m)],
            LossesByTreatment = [new(TreatmentId, "Klassische Massage", 4, 3, 1, hidden ? null : 250m)],
            LostGuests = [new(CustomerId, "Maria Berger", Today.AddDays(-2), "Klassische Massage", true)],
            GuestsWithoutFollowUp = [new(CustomerId, "Karl Huber", Today.AddDays(-5), "Hamam-Ritual")],
            GuestsWithoutFollowUpCount = 73,
            RoomLoadAhead = [.. Enumerable.Range(0, 14).Select(i => new RoomDayLoad(Today.AddDays(i), 40 + (i * 7 % 50), 8 + (i % 6)))],
            Forecast = [new ForecastWeek(Today, Today.AddDays(6), 42, hidden ? null : 3318m, 68.5m), new ForecastWeek(Today.AddDays(7), Today.AddDays(13), 25, hidden ? null : 1975m, 41m)],
            ForecastAsOf = Today,
            Rooms = [new RoomKpi(Guid.NewGuid(), "Raum Lotus", 64, 38)],
            Channels = [new ChannelKpi(AppointmentSource.Reception, "Rezeption", 51), new ChannelKpi(AppointmentSource.Online, "Online-Buchung", 23)],
            TopGuests = [new GuestKpi(Guid.NewGuid(), "Maria Berger", 4, hidden ? null : 612m)],
            LapsingGuests = [new LapsingGuest(Guid.NewGuid(), "Karl Huber", new DateOnly(2026, 6, 30), 7)],
            LoadByWeekday = [new WeekdayLoad(DayOfWeek.Monday, 40m, 72.5m, 55m, null)],
            WeakLoadBelow = 50m,
        };
    }

    private static StubApi DashboardApi(bool hidden = false) => ReportsApi().On(ManagementRoute(new DateOnly(2026, 10, 1), Today), DashboardReport(hidden));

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
        Assert.Equal(["Umsatz ohne Gutscheinverkauf (netto)", "Auslastung Personal", "No-Shows und Stornos", "Umsatz je Dienststunde", "Offene Gutscheine (heute)"], tiles.Select(t => t.Label));
        Assert.Equal("ganzer Betrieb, Stand heute", tiles[4].Hint);
        Assert.Contains("netto gesamt 16.041,48 €", tiles[0].Hint);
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
        Assert.DoesNotContain(VisibleBlocks(Named<StackPanel>(window, "ManagementLossesTab")), t => t.Text == "Entgangener Umsatz" || t.Text?.Contains('€', StringComparison.Ordinal) == true);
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
        return shell.AdminPage;
    }, DashboardApi());
}
