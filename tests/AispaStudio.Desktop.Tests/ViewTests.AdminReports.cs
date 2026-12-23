using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.VisualTree;
using static AispaStudio.Desktop.Tests.ReportSample;

namespace AispaStudio.Desktop.Tests;

/// <summary>R05 Slice 102 (Ä191): native Masken „Berichte“, „Kosten“, „Buchhaltung“ und „Betriebsinfo“ im Fenster: Reiter und Haken per Klick, Bildtests, Scans. Geprüft wird als Inhaberin.</summary>
public sealed partial class ViewTests
{
    private static readonly string[] OperationAreas = ["Kosten", "Buchhaltung"];

    private static readonly string[] AreasAfterReports = [.. OperationAreas, "Behandlungen"];

    private static StubApi ReportsApi() => AddBusinessInfo(AddCosts(AddReports(Api()), "2026-10"))
        .On("GET /api/pos/revenue-accounts", new List<RevenueAccountDto>())
        .On("GET /api/accounting/settings", new AccountingSettingsDto(null, null, 4, 1, "1370", "1000", "1360", "1200", "3250", "1460", "1370", "6960", "4960", "19=3;7=2"));

    private static async Task<(ShellViewModel Shell, ReportsViewModel Reports)> OpenReports(Window window, MainViewModel main, string tab)
    {
        var shell = await OpenAdminPage(window, main);
        shell.AdminPage.SelectedArea = shell.AdminPage.Areas.Single(a => a.Key == "reports");
        await Pump(Settling);
        await Pump(Settling);
        Assert.Same(shell.AdminPage.Reports, shell.AdminPage.Content);
        var reports = shell.AdminPage.Reports!;
        reports.SelectTabCommand.Execute(tab);
        await Pump(Settling);
        await Pump(Settling);
        return (shell, reports);
    }

    private static async Task<ShellViewModel> OpenArea(Window window, MainViewModel main, string title)
    {
        var shell = await OpenAdminPage(window, main);
        shell.AdminPage.SelectedArea = shell.AdminPage.Areas.Single(a => a.Title == title);
        await Pump(Settling);
        await Pump(Settling);
        return shell;
    }

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Verwaltung_Berichte_Management(string theme) => Render(theme, "verwaltung-berichte-management", async (window, main) =>
    {
        var (shell, reports) = await OpenReports(window, main, ReportsViewModel.ManagementTab);
        reports.Management.Compare = true;
        reports.Management.SelectedSection = ReportArea.Revenue;
        await Pump(Settling);
        Assert.True(Shows(window, "18.780,00 €"));
        Assert.True(Shows(window, "Umsatz nach Erlöskonto"));
        reports.Management.SelectedSection = ReportArea.Benchmark;
        await Pump(Settling);
        Assert.True(Shows(window, "Beispieldaten"));
        reports.Management.SelectedSection = ReportArea.Overview;
        await Pump(Settling);
        return shell.AdminPage;
    }, DashboardApi());

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Verwaltung_Berichte_im_Einzelplatz_ohne_Spa_Vergleich_und_ohne_Verbindungspille(bool standalone) =>
        Render("hell", $"verwaltung-berichte-{(standalone ? "einzelplatz" : "server")}", async (window, main) =>
        {
            // T-110: Im Einzelplatz fehlen der Vergleich mit anderen Spas (Modul aus) und die Pille „Online“ (sie zeigte nur den eigenen PC).
            var (shell, reports) = await OpenReports(window, main, ReportsViewModel.ManagementTab);
            Assert.True(reports.IsManagementTab);
            reports.Management.SelectedSection = ReportArea.Benchmark;
            await Pump(Settling);
            Assert.Equal(!standalone, Named<CheckBox>(window, "ManagementCompareField").IsEffectivelyVisible);
            Assert.Equal(!standalone, Named<Border>(window, "ConnectionPill").IsEffectivelyVisible);
            return shell.AdminPage;
        }, ReportsApi().On("GET /api/system/modules", new SystemModules(standalone, !standalone, !standalone, true, !standalone, !standalone, !standalone, !standalone)),
            local: standalone ? new SampleLocal() : null);

    [Fact]
    public Task Verwaltung_Berichte_Management_mit_KI_Kommentar() => Render("hell", "verwaltung-berichte-management-ki", async (window, main) =>
    {
        var (shell, reports) = await OpenReports(window, main, ReportsViewModel.ManagementTab);
        await Pump(Settling);
        Assert.True(Shows(window, "Mehr Umsatz als im Vormonat bei etwas höherer Auslastung. Das Hamam-Ritual bringt je Termin Verlust: Preis oder Vollkosten prüfen."));
        Named<Border>(window, "ManagementAiSummary").BringIntoView();
        await Pump();
        return shell.AdminPage;
    }, ReportsApi().On($"GET /api/reports/locations/{ReportSample.LocationId}/management?from=2026-10-01&until={ReportSample.Today:yyyy-MM-dd}&compare=month",
        DashboardReport(hidden: false) with
        {
            AiSummary = "Mehr Umsatz als im Vormonat bei etwas höherer Auslastung. Das Hamam-Ritual bringt je Termin Verlust: Preis oder Vollkosten prüfen.",
            AiNotice = "Von der KI aus den Zahlen dieses Berichts kommentiert. Maßgeblich sind die Zahlen selbst.",
        }));

    [Fact]
    public Task Verwaltung_Berichte_Management_mit_Aktionen() => Render("hell", "verwaltung-berichte-management-aktionen", async (window, main) =>
    {
        var (shell, reports) = await OpenReports(window, main, ReportsViewModel.ManagementTab);
        reports.Management.SelectedSection = ReportArea.Revenue;
        await Pump(Settling);
        Assert.True(Shows(window, "Last Minute"));
        Assert.True(Shows(window, "davon neu"));
        Named<StackPanel>(window, "ManagementPromotions").BringIntoView();
        await Pump();
        return shell.AdminPage;
    }, ReportsApi().On($"GET /api/reports/locations/{ReportSample.LocationId}/management?from=2026-10-01&until={ReportSample.Today:yyyy-MM-dd}&compare=month",
        DashboardReport(hidden: false)));

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Verwaltung_Berichte_Tagesstart(string theme) => Render(theme, "verwaltung-berichte-tagesstart", async (window, main) =>
    {
        var (shell, _) = await OpenReports(window, main, ReportsViewModel.BriefingTab);
        Assert.True(Shows(window, "Ein ruhiger Tag mit einem Erstbesuch."));
        Assert.True(Shows(window, "Von der KI zusammengefasst."));
        Assert.True(Shows(window, "Bereitstellen"));
        return shell.AdminPage;
    }, ReportsApi());

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Verwaltung_Berichte_Tagesplan(string theme) => Render(theme, "verwaltung-berichte-tagesplan", async (window, main) =>
    {
        var (shell, _) = await OpenReports(window, main, ReportsViewModel.DayTab);
        Assert.True(Shows(window, "Vorbereitung"));
        Assert.True(Shows(window, "Letzte Behandlungen"));
        return shell.AdminPage;
    }, ReportsApi().On(DayPlanRoute, LavaDay()));

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Verwaltung_Berichte_Hygiene(string theme) => Render(theme, "verwaltung-berichte-hygiene", async (window, main) =>
    {
        var (shell, _) = await OpenReports(window, main, ReportsViewModel.HygieneTab);
        Assert.True(Shows(window, "Tagesstart je Raum"));
        Assert.True(Shows(window, "überfällig"));
        return shell.AdminPage;
    }, ReportsApi());

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Verwaltung_Berichte_Pflichtberichte(string theme) => Render(theme, "verwaltung-berichte-pflichtberichte", async (window, main) =>
    {
        var (shell, _) = await OpenReports(window, main, ReportsViewModel.ComplianceTab);
        Assert.True(Shows(window, "Kassa AT1 (AT)"));
        Assert.True(Shows(window, "Arbeitszeitaufzeichnung laut Dienstplan"));
        Assert.True(Shows(window, "160,5"));
        Named<WorkingTimeTable>(window, "WorkingTimeTable").BringIntoView();
        await Pump();
        return shell.AdminPage;
    }, ReportsApi());

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Verwaltung_Kosten(string theme) => Render(theme, "verwaltung-kosten", async (window, main) =>
    {
        var shell = await OpenArea(window, main, "Kosten");
        Assert.Same(shell.AdminPage.Costs, shell.AdminPage.Content);
        Assert.True(Shows(window, "Klassische Massage"));
        // Zweites Hilfebild: die aufgeklappte Rechnung einer Behandlung; danach steht die Tabelle wieder zu.
        var row = shell.AdminPage.Costs!.Rows.Single(r => r.Name == "Klassische Massage");
        row.IsOpen = true;
        await Pump(Settling);
        SaveShot(window, "verwaltung-kosten-rechnung", theme);
        row.IsOpen = false;
        await Pump(Settling);
        return shell.AdminPage;
    }, ReportsApi().On($"GET /api/costs/locations/{LocationId}/analysis?month=2026-10", CostAnalysisWithStaffRate()));

    /// <summary>
    /// Vollkosten ohne fehlende Angaben und mit den Werten, die der Standard-Stundensatz ergibt (30 € ÷ 60 × 50 Minuten ÷ 80 % Produktivität = 31,25 €);
    /// ein Hinweis „Kein Stundensatz“ gibt es nur, wenn dieser Satz 0 ist (CostAnalysis.cs).
    /// </summary>
    private static CostAnalysisDto CostAnalysisWithStaffRate() => CostAnalysis("2026-10") with
    {
        Treatments = [.. CostAnalysis("2026-10").Treatments.Select(t => t with { Staff = 31.25m, Total = 55.45m, Margin = 19.55m, MarginPercent = 26.07m, ContributionTotal = 527.85m, Missing = [] })],
    };

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Verwaltung_Betriebsinfo(string theme) => Render(theme, "verwaltung-betriebsinfo", async (window, main) =>
    {
        var (shell, reports) = await OpenReports(window, main, ReportsViewModel.BusinessInfoTab);
        reports.BusinessInfo!.SelectedRow = reports.BusinessInfo.Rows.Single(r => r.Id == ContactId);
        await Pump(Settling);
        Assert.True(Shows(window, "Haftpflicht"));
        return shell.AdminPage;
    }, ReportsApi());

    [Fact]
    public Task Betriebsinfo_Zustaendig_fuer_und_Adresse_fuellen_das_Formular() => Render("hell", "verwaltung-betriebsinfo-breite", async (window, main) =>
    {
        var (shell, reports) = await OpenReports(window, main, ReportsViewModel.BusinessInfoTab);
        reports.BusinessInfo!.SelectedRow = reports.BusinessInfo.Rows.Single(r => r.Id == ContactId);
        await Pump(Settling);

        // Die Fill-Felder enden an der Kante des Formulars (720), nicht an den zwei Spalten darüber (280 + 12 + 280)
        Assert.InRange(Named<TextBox>(window, "BusinessResponsibilityField").Bounds.Width, 719, 722);
        Assert.InRange(Named<TextBox>(window, "BusinessAddressField").Bounds.Width, 719, 722);
        return shell.AdminPage;
    }, ReportsApi());

    [Fact]
    public Task Betriebskontakt_archiviert_im_Menue_und_hat_keinen_eigenen_Knopf_Archivieren()
    {
        var api = ReportsApi().On($"POST /api/business-contacts/{ContactId}/archive", Contact(archived: true));
        return Render("hell", "probe-betriebsinfo-menue", async (window, main) =>
        {
            var (shell, reports) = await OpenReports(window, main, ReportsViewModel.BusinessInfoTab);
            reports.BusinessInfo!.Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);
            reports.BusinessInfo.SelectedRow = reports.BusinessInfo.Rows.Single(r => r.Id == ContactId);
            await Pump(Settling);

            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible && b is not MoreMenuButton && b.Content as string == "Archivieren");
            Assert.Equal("Alles kopieren", Named<Button>(window, "CopyAllButton").Content);
            var more = Named<MoreMenuButton>(window, "BusinessMoreMenu");
            Assert.True(more.IsEffectivelyVisible);
            Assert.Equal("Weitere Aktionen zu Haftpflicht", Avalonia.Automation.AutomationProperties.GetName(more));
            ClickCenter(window, more);
            await Pump(Settling);
            var items = Assert.IsType<MenuFlyout>(more.Flyout).Items.OfType<MenuItem>().ToList();
            Assert.Equal(["Archivieren"], items.Select(i => i.Header as string));
            Assert.DoesNotContain("danger", items[0].Classes);
            items[0].Command!.Execute(null);
            more.Flyout!.Hide();
            await Pump(Settling);
            await Pump(Settling);

            Assert.Single(api.Calls, c => c.Route == $"POST /api/business-contacts/{ContactId}/archive");
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Menue_mit_zweitem_Eintrag_zeigt_ihn_zwischen_dem_ersten_und_Loeschen_nur_mit_Befehl()
    {
        return Render("hell", "probe-menue-zweiter-eintrag", (window, main) =>
        {
            var command = new CommunityToolkit.Mvvm.Input.RelayCommand(() => { });
            var button = new MoreMenuButton { DeactivateCommand = command, DeleteCommand = command };
            Assert.Equal(["Nicht mehr verwenden", "Löschen …"], Items(button));

            button.SecondaryText = "Archivieren";
            Assert.Equal(["Nicht mehr verwenden", "Löschen …"], Items(button));

            button.SecondaryCommand = command;
            Assert.Equal(["Nicht mehr verwenden", "Archivieren", "Löschen …"], Items(button));
            var items = ((MenuFlyout)button.Flyout!).Items.OfType<MenuItem>().ToList();
            Assert.DoesNotContain("danger", items[1].Classes);
            Assert.Contains("danger", items[2].Classes);

            button.SecondaryCommand = null;
            Assert.Equal(["Nicht mehr verwenden", "Löschen …"], Items(button));
            return Task.FromResult<object>(main);

            static List<string?> Items(MoreMenuButton b) => ((MenuFlyout)b.Flyout!).Items.OfType<MenuItem>().Select(i => i.Header as string).ToList();
        });
    }

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Verwaltung_Buchhaltung(string theme) => Render(theme, "verwaltung-buchhaltung", async (window, main) =>
    {
        var shell = await OpenArea(window, main, "Buchhaltung");
        Assert.Same(shell.AdminPage.Accounting, shell.AdminPage.Content);
        Assert.True(Shows(window, "Export für die Buchhaltung"));
        // Das Fragezeichen steht direkt neben der Überschrift.
        var title = window.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == "Export für die Buchhaltung");
        var help = window.GetVisualDescendants().OfType<Controls.HelpButton>().First(h => h.Topic == "buchhaltung" && h.Section == "export");
        var gap = Avalonia.VisualExtensions.TranslatePoint(help, default, window)!.Value.X - Avalonia.VisualExtensions.TranslatePoint(title, new Avalonia.Point(title.Bounds.Width, 0), window)!.Value.X;
        Assert.InRange(gap, 0, 12);
        return shell.AdminPage;
    }, ReportsApi());

    [Fact]
    public Task Buchhaltung_Steuerschluessel_fuellen_die_Breite_des_Formulars() => Render("hell", "verwaltung-buchhaltung-breite", async (window, main) =>
    {
        var shell = await OpenArea(window, main, "Buchhaltung");
        await Pump(Settling);

        // Die Listenfelder enden an der Kante des Formulars (720), nicht an den zwei Spalten darüber (280 + 12 + 280)
        Assert.InRange(Named<TextBox>(window, "DatevTaxKeysField").Bounds.Width, 719, 722);
        Assert.InRange(Named<TextBox>(window, "RevenueCodesField").Bounds.Width, 719, 722);
        return shell.AdminPage;
    }, ReportsApi());

    [Fact]
    public Task Reiter_und_Haken_der_Berichte_reagieren_auf_den_Klick()
    {
        var api = ReportsApi().On($"PUT /api/rooms/{RoomId}/start-checks/{CheckId}", new { });
        return Render("hell", "verwaltung-berichte-klick", async (window, main) =>
        {
            var (shell, reports) = await OpenReports(window, main, ReportsViewModel.DayTab);
            ClickCenter(window, Named<Controls.TabButton>(window, "ReportHygieneTab"));
            await Pump(Settling);
            await Pump(Settling);
            Assert.True(reports.IsHygieneTab);

            var box = window.GetVisualDescendants().OfType<CheckBox>().Single(c => c.Content as string == "Liege desinfiziert");
            ClickCenter(window, box);
            await Pump(Settling);
            await Pump(Settling);
            Assert.Equal(1, CallsTo(api, $"PUT /api/rooms/{RoomId}/start-checks/{CheckId}"));
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Berichte_und_Betriebsmasken_melden_keine_Bindungsfehler() => Render("hell", "bindungen-berichte", async (window, main) =>
    {
        await WithBindingLog(async log =>
        {
            var shell = await OpenAdminPage(window, main);
            await AssertNoBindingErrors(log, "Zahlen", () =>
            {
                shell.AdminPage.SelectedArea = shell.AdminPage.Areas.Single(a => a.Key == "reports");
                return Task.CompletedTask;
            });
            var reports = shell.AdminPage.Reports!;
            foreach (var tab in new[] { ReportsViewModel.BriefingTab, ReportsViewModel.HygieneTab, ReportsViewModel.ComplianceTab, ReportsViewModel.ManagementTab, ReportsViewModel.BusinessInfoTab, ReportsViewModel.DayTab })
            {
                await AssertNoBindingErrors(log, tab, () =>
                {
                    reports.SelectTabCommand.Execute(tab);
                    return Task.CompletedTask;
                });
            }

            await AssertNoBindingErrors(log, "Vergleich", () =>
            {
                reports.SelectTabCommand.Execute(ReportsViewModel.ManagementTab);
                reports.Management.Compare = true;
                return Task.CompletedTask;
            });
            foreach (var title in AreasAfterReports)
            {
                await AssertNoBindingErrors(log, title, () =>
                {
                    shell.AdminPage.SelectedArea = shell.AdminPage.Areas.Single(a => a.Title == title);
                    return Task.CompletedTask;
                });
            }

            log.AssertClean();
            return shell.AdminPage;
        });
        return true;
    }, ReportsApi());

    [Fact]
    public Task Jede_Seite_Zahlen_Kosten_Buchhaltung_hat_fuer_jedes_bedienbare_Element_einen_lesbaren_Namen() => Render("hell", "namen-berichte", async (window, main) =>
    {
        var problems = new SortedSet<string>(StringComparer.Ordinal);

        void Scan(string state)
        {
            ScanNames(window, state, problems, onlyEnabled: true);
        }

        var (shell, reports) = await OpenReports(window, main, ReportsViewModel.DayTab);
        reports.DayPlan.Cards[0].EditPreferencesCommand.Execute(null);
        await Pump(Settling);
        Scan(UiText.T("reports.view.reportDayTab.content"));
        foreach (var tab in new[] { ReportsViewModel.BriefingTab, ReportsViewModel.HygieneTab, ReportsViewModel.ComplianceTab, ReportsViewModel.ManagementTab })
        {
            reports.SelectTabCommand.Execute(tab);
            await Pump(Settling);
            await Pump(Settling);
            Scan(tab);
        }

        reports.Management.Compare = true;
        await Pump(Settling);
        Scan("Vergleich");
        reports.SelectTabCommand.Execute(ReportsViewModel.BusinessInfoTab);
        await Pump(Settling);
        await Pump(Settling);
        Scan("Betriebsinfo");
        var info = reports.BusinessInfo!;
        info.SelectedRow = info.Rows.Single(r => r.Id == ContactId);
        await Pump(Settling);
        Scan("Eintrag");
        foreach (var title in OperationAreas)
        {
            shell.AdminPage.SelectedArea = shell.AdminPage.Areas.Single(a => a.Title == title);
            await Pump(Settling);
            await Pump(Settling);
            Scan(title);
        }

        Assert.True(problems.Count == 0, $"{problems.Count} Elemente:{Environment.NewLine}{string.Join(Environment.NewLine, problems)}");
        return shell.AdminPage;
    }, ReportsApi());
}
