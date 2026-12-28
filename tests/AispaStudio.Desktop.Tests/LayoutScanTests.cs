namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Wächter M14 (Arbeitsanweisung „Masken final“, Abschnitt 5, Punkte 1 und 2): Eingaben, Feldklassen, Hilfe-Knopf und Knopf-Ausrichtung in den AXAML-Ansichten.
/// Die Listen unten sind der Stand vom 13.12.2026 und dürfen nur kleiner werden; ein neuer Verstoß, der nicht darin steht, macht den Test rot.
/// </summary>
public sealed class LayoutScanTests
{
    private const string Legacy = "Altbestand: Maske steht nicht in M4/M5, die Breite ist noch nicht auf eine Breitenklasse umgestellt";

    // M4 und M5 haben diese Masken auf Breitenklassen umgestellt: Jedes Feld mit Inhalt trägt dort ausdrücklich Size.
    private static readonly string[] SizedViews =
    [
        "PersonAccessView", "PersonDetailsView", "LocationsView", "RoomsSection", "CompanyView", "HandbookView", "SubscriptionsView", "DevicesView",
        "AccountingView", "PosSettingsView", "RegisterWizardView", "PaymentsView", "PromotionsView", "RemindersView", "IntakeView", "BusinessInfoView",
        "StockSuppliersSection", "StoragePlacesSection", "CustomersView", "CustomerContactForm",
    ];

    // Eingaben mit HorizontalAlignment="Stretch" (erste Zahl) oder fester Width (zweite Zahl) je Datei, mit Grund.
    private static readonly Dictionary<string, (int Stretch, int Width, string Reason)> InputExceptions = new()
    {
        ["CalendarView.axaml"] = (11, 0, "Seitenleisten des Kalenders: M4 nimmt sie ausdrücklich aus"),
        ["ClosuresPageView.axaml"] = (0, 1, Legacy),
        ["ConfirmDialogView.axaml"] = (4, 0, Legacy),
        ["CostsView.axaml"] = (0, 2, Legacy),
        ["DayPlanReportView.axaml"] = (0, 8, Legacy),
        ["DutyOverviewView.axaml"] = (0, 1, Legacy),
        ["FreeTimeView.axaml"] = (5, 0, Legacy),
        ["HygieneReportView.axaml"] = (0, 2, Legacy),
        ["InboxView.axaml"] = (1, 0, Legacy),
        ["LeaveAccountView.axaml"] = (0, 2, Legacy),
        ["LoginView.axaml"] = (2, 0, Legacy),
        ["ManagementAnalysisPanel.axaml"] = (1, 0, Legacy),
        ["ManagementReportView.axaml"] = (0, 3, Legacy),
        ["MovementBookingPanel.axaml"] = (4, 0, Legacy),
        ["OnlineRulesSection.axaml"] = (0, 6, Legacy),
        ["PayrollView.axaml"] = (0, 12, Legacy),
        ["PersonCardView.axaml"] = (2, 0, Legacy),
        ["PersonDutiesPanel.axaml"] = (3, 1, Legacy),
        ["PersonHrFilePanel.axaml"] = (1, 0, Legacy),
        ["PersonPayrollView.axaml"] = (0, 1, Legacy),
        ["PersonRegulationsPanel.axaml"] = (3, 0, Legacy),
        ["PosView.axaml"] = (3, 0, Legacy),
        ["ReportsView.axaml"] = (0, 1, Legacy),
        ["RosterDayEditorView.axaml"] = (1, 0, Legacy),
        ["SenderRulesSection.axaml"] = (4, 0, Legacy),
        ["StockBatchTraceSection.axaml"] = (0, 1, Legacy),
        ["StockCountSection.axaml"] = (0, 1, Legacy),
        ["StockItemFormSection.axaml"] = (2, 0, Legacy),
        ["StockMovementsSection.axaml"] = (0, 2, Legacy),
        ["StockOrdersSection.axaml"] = (0, 1, Legacy),
        ["StockView.axaml"] = (0, 3, Legacy),
        ["TeamView.axaml"] = (1, 0, "Auswahlfeld „Standort“ über der Personenliste in voller Breite der Listenspalte (design.md, Personenkarte; Auftraggeber 21.12.2026)"),
        ["TreatmentEditorView.axaml"] = (7, 2, "Karte der Behandlung: festes Raster, Felder füllen ihre Spalte (E3)"),
    };

    // Restliste der Masken ohne Size: FormField mit Inhalt, die keine Breitenklasse und kein Kurzfeld mit eigener Breite tragen (Datei, Zahl). Sie darf nur kleiner werden.
    private static readonly Dictionary<string, int> FieldsWithoutSize = new()
    {
        ["BackupView.axaml"] = 1,
        ["CalendarView.axaml"] = 22,
        ["ChecklistSection.axaml"] = 2,
        ["ClosuresPageView.axaml"] = 1,
        ["ClosuresView.axaml"] = 2,
        ["CompanionContent.axaml"] = 5,
        ["ConfirmDialogView.axaml"] = 15,
        ["CostsView.axaml"] = 2,
        ["DayPlanReportView.axaml"] = 9,
        ["DutyOverviewView.axaml"] = 3,
        ["EquipmentSection.axaml"] = 1,
        ["FreeTimeView.axaml"] = 4,
        ["HygieneReportView.axaml"] = 2,
        ["InboxView.axaml"] = 5,
        ["InvoiceRecipientForm.axaml"] = 7,
        ["JoinView.axaml"] = 2,
        ["LeaveAccountView.axaml"] = 2,
        ["LoginView.axaml"] = 17,
        ["ManagementAnalysisPanel.axaml"] = 2,
        ["ManagementReportView.axaml"] = 3,
        ["MovementBookingPanel.axaml"] = 8,
        ["NetworkConnectView.axaml"] = 2,
        ["OnlineRulesSection.axaml"] = 9,
        ["PayrollView.axaml"] = 13,
        ["PersonDutiesPanel.axaml"] = 5,
        ["PersonHrFilePanel.axaml"] = 4,
        ["PersonPayrollView.axaml"] = 2,
        ["PersonQualificationsView.axaml"] = 2,
        ["PersonRegulationsPanel.axaml"] = 6,
        ["PosView.axaml"] = 10,
        ["ReportsView.axaml"] = 1,
        ["RestoreView.axaml"] = 2,
        ["RoomClosuresView.axaml"] = 2,
        ["RosterDayEditorView.axaml"] = 1,
        ["SenderRulesSection.axaml"] = 7,
        ["ServerConnectView.axaml"] = 1,
        ["SetupWizardView.axaml"] = 3,
        ["StockBatchTraceSection.axaml"] = 2,
        ["StockCountSection.axaml"] = 1,
        ["StockDemandSection.axaml"] = 1,
        ["StockItemFormSection.axaml"] = 14,
        ["StockMovementsSection.axaml"] = 2,
        ["StockOrdersSection.axaml"] = 5,
        ["StockTasksSection.axaml"] = 1,
        ["StockUsageSection.axaml"] = 1,
        ["StockView.axaml"] = 3,
        ["SyncView.axaml"] = 2,
        ["TimeDayEditorView.axaml"] = 1,
        ["TreatmentEditorView.axaml"] = 9,
        ["VoucherSearchView.axaml"] = 1,
    };

    // HelpButton in einer Zeile „*,Auto“ (am rechten Rand statt am Titel): erlaubte Zahl je Datei, mit Grund.
    private static readonly Dictionary<string, (int Count, string Reason)> HelpAtRowEnd = new()
    {
        ["CalendarView.axaml"] = (1, "Hilfe neben einem Erklärsatz der Warteliste, kein Titel"),
        ["ClosuresView.axaml"] = (1, "Hilfe neben der Aufklappzeile des Protokolls (AccordionHeader), nicht am Titel"),
        ["CustomerContactForm.axaml"] = (1, "Hilfe neben der Aufklappzeile „Weitere Angaben“ (AccordionHeader)"),
        ["CustomersView.axaml"] = (1, "Hilfe neben der Aufklappzeile „Weitere Angaben“ (AccordionHeader)"),
        ["FreeTimeView.axaml"] = (1, "Hilfe neben dem Erklärsatz der Suche, kein Titel; mit „Auto,Auto“ wurde der Satz abgeschnitten (T-433)"),
        ["OnlineRulesSection.axaml"] = (1, "Hilfe neben dem Feld der Stornoregel, kein Titel"),
        ["VoucherIssuersSection.axaml"] = (1, "Hilfe neben dem breiten Hinweisfeld des Ausstellers, kein Titel"),
    };

    // Button mit eigenem HorizontalContentAlignment: erlaubte Zahl je Datei, mit Grund.
    private static readonly Dictionary<string, (int Count, string Reason)> ButtonContentAlignment = new()
    {
        ["CalendarView.axaml"] = (11, "Zeilen- und Kartenknöpfe der Kalenderlisten füllen ihre Zeile; der Datumsknopf ist ein Textknopf"),
        ["CompanionContent.axaml"] = (2, "Zeilenknöpfe der Verlaufsliste des Assistenten"),
        ["ConflictNoticeView.axaml"] = (1, "Hinweiszeile als Knopf mit Symbol und Text"),
        ["NowPanelView.axaml"] = (6, "Zahlenzeilen der Gruppe „Tag“: Jeder Knopf füllt seine Zeile, Name links und Zahl rechts"),
        ["PosView.axaml"] = (6, "Artikel- und Gruppenzeilen, Kacheln und offene Rechnungen der Kassa füllen ihre Zeile"),
        ["RemindersView.axaml"] = (1, "Zeilenknopf zum Aufklappen eines Erinnerungseintrags"),
        ["ShellView.axaml"] = (1, "Zeile der Schriftgrößen-Auswahl"),
        ["StockUsageSection.axaml"] = (1, "Textknopf mit Symbol links zum Aufklappen"),
    };

    [Fact]
    public void Given_Ansichten_When_Eingaben_gescannt_Then_keine_feste_Breite_kein_Stretch_und_Size_an_jedem_Feld_ausser_den_benannten_Ausnahmen()
    {
        var files = ViewFiles();
        var excess = files.SelectMany(f =>
        {
            var found = ArchitectureScan.InputsWithFixedWidth(f.Name, f.Text);
            var stretch = found.Where(x => x.Contains("HorizontalAlignment", StringComparison.Ordinal)).ToList();
            var width = found.Except(stretch).ToList();
            var allowed = InputExceptions.GetValueOrDefault(Path.GetFileName(f.Name));
            return stretch.Skip(allowed.Stretch).Concat(width.Skip(allowed.Width));
        }).ToList();
        var views = files.ToDictionary(f => Path.GetFileName(f.Name), f => ArchitectureScan.FormFieldsWithoutSize(f.Text).Count);
        var unsized = SizedViews.Where(v => views.GetValueOrDefault($"{v}.axaml") > 0).ToList();
        var grown = views.Where(v => v.Value > FieldsWithoutSize.GetValueOrDefault(v.Key)).Select(v => $"{v.Key}: {v.Value} statt höchstens {FieldsWithoutSize.GetValueOrDefault(v.Key)}").ToList();

        Assert.True(excess.Count == 0, "Neue Eingabe mit Stretch oder fester Width (statt Size am FormField):" + Environment.NewLine + string.Join(Environment.NewLine, excess));
        Assert.True(unsized.Count == 0, "FormField ohne Size in einer Maske aus M4/M5: " + string.Join(", ", unsized));
        Assert.True(grown.Count == 0, "FormField ohne Size über der Restliste:" + Environment.NewLine + string.Join(Environment.NewLine, grown));
        Assert.DoesNotContain(SizedViews.Select(v => $"{v}.axaml"), FieldsWithoutSize.ContainsKey);
    }

    [Fact]
    public void Given_Ansichten_When_Titelzeilen_und_Knoepfe_gescannt_Then_Hilfe_nicht_am_Rand_und_keine_lokale_Inhaltsausrichtung_ausser_den_benannten_Ausnahmen()
    {
        var help = Excess(ViewFiles(), (path, text) => ArchitectureScan.HelpButtonsAtRowEnd(path, text), HelpAtRowEnd);
        var buttons = Excess(ViewFiles(), (path, text) => ArchitectureScan.ButtonsWithContentAlignment(path, text), ButtonContentAlignment);

        Assert.True(help.Count == 0, "HelpButton in einer Zeile „*,Auto“ (E6: 6 px hinter dem Titel):" + Environment.NewLine + string.Join(Environment.NewLine, help));
        Assert.True(buttons.Count == 0, "Button mit eigenem HorizontalContentAlignment:" + Environment.NewLine + string.Join(Environment.NewLine, buttons));
    }

    [Fact]
    public void Given_FormField_mit_Kurzfeld_When_gescannt_Then_klassiert_ausser_mit_lokaler_Breite_oder_Stretch()
    {
        const string Xaml = """
            <StackPanel>
              <FormField Label="Datum"><DateField /></FormField>
              <FormField Label="Datum"><DateField HorizontalAlignment="Stretch" /></FormField>
              <FormField Label="Betrag"><MoneyField Width="300" /></FormField>
              <FormField Label="Name"><TextBox /></FormField>
            </StackPanel>
            """;

        Assert.Equal([3, 4, 5], ArchitectureScan.FormFieldsWithoutSize(Xaml));
    }

    [Fact]
    public void Given_Ansichten_When_Listennamen_gescannt_Then_jeder_gekuerzte_Name_zeigt_den_vollen_Text_im_Tooltip()
    {
        var missing = ViewFiles().SelectMany(f => ArchitectureScan.TrimmedListNamesWithoutToolTip(f.Name, f.Text)).ToList();

        Assert.True(missing.Count == 0, "Gekürzter Listenname ohne ToolTip.Tip (Handtest T-207):" + Environment.NewLine + string.Join(Environment.NewLine, missing));
    }

    private static List<string> Excess(IEnumerable<(string Name, string Text)> files, Func<string, string, IReadOnlyList<string>> scan, Dictionary<string, (int Count, string Reason)> allowed) =>
        [.. files.SelectMany(f => scan(f.Name, f.Text).Skip(allowed.GetValueOrDefault(Path.GetFileName(f.Name)).Count))];

    private static List<(string Name, string Text)> ViewFiles() =>
        [.. ArchitectureScan.ViewAxamlFiles().Select(f => (Path.GetRelativePath(ArchitectureScan.RepoRoot, f).Replace('\\', '/'), File.ReadAllText(f)))];
}
