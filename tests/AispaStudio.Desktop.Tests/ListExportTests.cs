using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Das Menü „Ausgabe“ der Kassa (T-125) und der Knopf „Exportieren“ in Zeiterfassung, Dienstplan und Management-Bericht (Export/Import, Aufgabe D): wer ihn sieht, welche Einträge er hat, welchen Pfad ein Klick
/// aufruft und wie die Seite „Gespeichert: …“ meldet. Inhalt, Format und Rechte der Dateien prüfen die API-Tests.
/// </summary>
public sealed class ListExportTests
{
    private static readonly byte[] File = [1, 2, 3];

    private sealed class PosTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => SpaSample.At(11, 40);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
    }

    private static async Task Click(ExportViewModel export, string label) =>
        await export.ExportCommand.ExecuteAsync(Assert.Single(export.Options, o => o.Label == label));

    private static string[] Labels(ExportViewModel? export) => [.. export!.Options.Select(o => o.Label)];

    // ---------- Kassa ----------

    private static StubApi PosApi() => new StubApi()
        .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna })
        .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register })
        .On("GET /api/pos/articles", SpaSample.Articles)
        .On($"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19", SpaSample.DayList())
        .On($"GET /api/pos/registers/{SpaSample.Register.Id}/bills", new List<BillDto>());

    private static async Task<PosViewModel> Pos(StubApi api, bool ownerLevel)
    {
        var pos = new PosViewModel(api.Client(), new PosTime()) { OwnerLevel = ownerLevel };
        await pos.InitializeAsync(SpaSample.LocationId);
        return pos;
    }

    private static readonly CashRegisterDto Practice = SpaSample.Register with { Id = Guid.NewGuid(), Code = "WIEN-2", IsPractice = true };

    private static string ExportRoute(string query) => $"GET /api/pos/locations/{SpaSample.LocationId}/export?{query}";

    /// <summary>Klickt „Listen exportieren …“; <c>Running</c> endet, wenn das Fenster zu ist.</summary>
    private static async Task<(Task Running, PosExportDialogViewModel Dialog)> OpenExport(PosViewModel pos, FakeDialogs dialogs)
    {
        var running = pos.OpenExportCommand.ExecuteAsync(null);
        for (var i = 0; i < 200 && dialogs.Open is null && !running.IsCompleted; i++)
        {
            await Task.Delay(5);
        }

        return (running, Assert.IsType<PosExportDialogViewModel>(dialogs.Open));
    }

    private static async Task<(PosViewModel Pos, FakeDialogs Dialogs, FakeFileSaver Files)> Exporting(StubApi api)
    {
        var pos = await Pos(api, ownerLevel: true);
        var dialogs = new FakeDialogs();
        var files = new FakeFileSaver();
        pos.Dialogs = dialogs;
        pos.Files = files;
        return (pos, dialogs, files);
    }

    private static void Choose(PosExportDialogViewModel dialog, string list) => dialog.Choices.Single(c => c.List == list).IsSelected = true;

    [Fact]
    public async Task Kassa_Export_nimmt_Liste_Zeitraum_und_Dateityp_und_merkt_sich_die_Wahl()
    {
        var api = PosApi().OnFile(ExportRoute("list=revenue-days&from=2026-09-01&until=2026-09-30&format=csv"), File, "Umsatz_je_Tag.csv");
        var (pos, dialogs, files) = await Exporting(api);
        var (running, dialog) = await OpenExport(pos, dialogs);

        Choose(dialog, "revenue-days");
        dialog.ChooseRangeCommand.Execute("lastMonth");
        dialog.IsExcel = false;
        await dialog.ExportCommand.ExecuteAsync(null);
        await running;

        Assert.Equal(["Umsatz_je_Tag.csv"], files.Saved.Select(s => s.Name));
        Assert.Equal("Gespeichert: Umsatz_je_Tag.csv", pos.Toast.Text);
        var (_, next) = await OpenExport(pos, dialogs);
        Assert.Equal("revenue-days", next.Selected);
        Assert.False(next.IsExcel);
    }

    [Fact]
    public async Task Kassa_Export_Zeitraumfehler_des_Servers_steht_am_Feld_Bis_und_das_Fenster_bleibt_offen()
    {
        var api = PosApi().On(ExportRoute("list=receipts&from=2025-01-01&until=2026-10-19&format=xlsx"),
            new { errors = new Dictionary<string, string[]> { ["from"] = ["Höchstens ein Jahr auf einmal."] } }, System.Net.HttpStatusCode.BadRequest);
        var (pos, dialogs, _) = await Exporting(api);
        var (running, dialog) = await OpenExport(pos, dialogs);
        dialog.From = new DateOnly(2025, 1, 1);

        await dialog.ExportCommand.ExecuteAsync(null);

        Assert.Equal("Höchstens ein Jahr auf einmal.", dialog.Error);
        Assert.Null(dialog.Failure);
        Assert.False(running.IsCompleted);
        Assert.Equal(new DateOnly(2025, 1, 1), dialog.From);
        Assert.Null(pos.Error);
    }

    [Fact]
    public async Task Kassa_Export_ein_zweiter_Klick_startet_nichts_und_Abbrechen_im_Speicherdialog_laesst_das_Fenster_offen()
    {
        var route = ExportRoute("list=receipts&from=2026-10-19&until=2026-10-19&format=xlsx");
        var gate = new TaskCompletionSource();
        var api = PosApi().OnFile(route, File, "Belege.xlsx").Hold(route, gate.Task);
        var (pos, dialogs, _) = await Exporting(api);
        pos.Files = new FakeFileSaver { Cancels = true };
        var (running, dialog) = await OpenExport(pos, dialogs);

        var first = dialog.ExportCommand.ExecuteAsync(null);

        Assert.False(dialog.ExportCommand.CanExecute(null));
        Assert.False(dialog.CancelCommand.CanExecute(null));
        gate.SetResult();
        await first;
        Assert.Single(api.Calls, c => c.Route == route);
        Assert.False(running.IsCompleted);
        Assert.True(dialog.ExportCommand.CanExecute(null));

        // Jeder andere Fehler steht im Fenster; es bleibt offen und behält die Eingaben.
        api.On(route, null, System.Net.HttpStatusCode.InternalServerError);
        await dialog.ExportCommand.ExecuteAsync(null);
        Assert.False(string.IsNullOrEmpty(dialog.Failure));
        Assert.Null(dialog.Error);
        Assert.False(running.IsCompleted);
        Assert.Equal("receipts", dialog.Selected);
    }

    [Fact]
    public async Task Kassa_Export_ist_vorbelegt_nennt_die_Kassen_und_weist_nur_bei_Umsatzlisten_auf_die_Uebungskassa_hin()
    {
        var api = PosApi().On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register, Practice });
        var (pos, dialogs, _) = await Exporting(api);
        var (running, dialog) = await OpenExport(pos, dialogs);

        Assert.Equal((new DateOnly(2026, 10, 19), new DateOnly(2026, 10, 19)), (dialog.From!.Value, dialog.Until!.Value));
        Assert.Equal($"Standort {SpaSample.Vienna.Name}, alle Kassen: {SpaSample.Register.Code}, WIEN-2 (Übungskassa).", dialog.Message);
        Assert.Equal(["revenue-days", "revenue-payments", "revenue-treatments"], dialog.Choices.Where(c =>
        {
            c.IsSelected = true;
            return dialog.ShowsNotice;
        }).Select(c => c.List));
        Choose(dialog, "vouchers");
        Assert.False(dialog.ShowRange);
        dialog.CancelCommand.Execute(null);
        await running;

        pos.Mode = PosMode.Receipts;
        pos.ReceiptDaysBack = 2;
        var (_, receipts) = await OpenExport(pos, dialogs);

        Assert.Equal((new DateOnly(2026, 10, 17), new DateOnly(2026, 10, 17)), (receipts.From!.Value, receipts.Until!.Value));
        Assert.Equal("vouchers", receipts.Selected);
    }

    [Fact]
    public async Task Kassa_Menue_Ausgabe_zeigt_je_Rolle_nur_die_Eintraege_mit_Recht()
    {
        var reception = await Pos(PosApi(), ownerLevel: false);
        Assert.False(reception.HasOutput);

        var supervisor = await Pos(PosApi(), ownerLevel: false);
        supervisor.MaySuperviseCash = true;
        Assert.True(supervisor.HasOutput);
        Assert.True(supervisor.ShowsVoucherListGroup);
        Assert.False(supervisor.HasExport);

        var owner = await Pos(PosApi(), ownerLevel: true);
        Assert.True(owner.HasOutput);
        Assert.False(owner.ShowsVoucherListGroup);
        Assert.True(owner.HasExport);
    }

    // Lager: seit P7 ein Dialog statt Menü, siehe StockExportDialogTests.

    // ---------- Zeiterfassung und Dienstplan ----------

    private static TeamContext Team(CurrentUser user) =>
        new(new StubApi().Client(), user, new RosterTests.RosterClock(), false) { Data = new TeamData([], [], [], [RosterSample.Vienna, RosterSample.Graz], [], []) };

    private static string StaffRoute(string query) => $"GET /api/locations/{RosterSample.Vienna.Id}/staff/export?{query}";

    [Fact]
    public void Zeiten_nur_die_Leitung_sieht_Stundenliste_und_Abwesenheiten()
    {
        Assert.Equal(["Stundenliste (Excel)", "Stundenliste (CSV)", "Abwesenheiten (Excel)", "Abwesenheiten (CSV)"], Labels(new TimesheetViewModel(Team(TestData.Owner()), null).Export));
        Assert.Null(new TimesheetViewModel(Team(TestData.Manager()), null).Export);
        Assert.DoesNotContain(RosterExportKind.Table, new RosterPlanViewModel(Team(TestData.Reception()), null).ExportKinds);
    }

    [Fact]
    public async Task Zeiten_Stundenliste_nimmt_den_Monat_der_Woche_und_auf_der_Personenkarte_die_Person()
    {
        var lena = RosterSample.Lena.Id;
        var api = new StubApi()
            .OnFile(StaffRoute("list=hours&month=2027-03&format=xlsx"), File, "Stunden_2027-03.xlsx")
            .OnFile(StaffRoute($"list=hours&month=2027-03&employeeId={lena}&format=csv"), File, "Stunden_Lena_2027-03.csv")
            .OnFile(StaffRoute("list=absences&from=2027-03-01&until=2027-03-31&format=csv"), File, "Abwesenheiten_2027-03.csv");
        var files = new FakeFileSaver();
        var user = TestData.Owner();
        var team = new TeamContext(api.Client(), user, new RosterTests.RosterClock(), false) { Data = Team(user).Data };
        var all = new TimesheetViewModel(team, null);
        var card = new TimesheetViewModel(team, lena);
        all.Export!.Files = files;
        card.Export!.Files = files;

        await Click(all.Export, "Stundenliste (Excel)");
        Assert.Equal("Gespeichert: Stunden_2027-03.xlsx", team.Toast.Text);

        await Click(all.Export, "Abwesenheiten (CSV)");
        Assert.Equal("Gespeichert: Abwesenheiten_2027-03.csv", team.Toast.Text);

        await Click(card.Export, "Stundenliste (CSV)");
        Assert.Equal("Gespeichert: Stunden_Lena_2027-03.csv", team.Toast.Text);
    }

    [Fact]
    public void Zeiten_Menue_Ausgabe_zeigt_je_Rolle_und_Ansicht_nur_die_Gruppen_mit_Recht()
    {
        var lena = RosterSample.Lena.Id;
        var owner = Team(TestData.Owner());
        var ownerOverview = new TimesheetViewModel(owner, null);
        var ownerCard = new TimesheetViewModel(owner, lena);
        Assert.True(ownerOverview.HasOutput);
        Assert.False(ownerOverview.ShowsDocumentGroup);
        Assert.Null(ownerOverview.Document);
        Assert.True(ownerCard.HasOutput);
        Assert.True(ownerCard.ShowsDocumentGroup);
        Assert.True(ownerCard.HasExport);
        Assert.True(ownerCard.ShowsOutputSeparator);
        Assert.NotNull(ownerCard.Document);

        var manager = Team(TestData.Manager());
        Assert.False(new TimesheetViewModel(manager, null).HasOutput);
        var managerCard = new TimesheetViewModel(manager, lena);
        Assert.True(managerCard.HasOutput);
        Assert.True(managerCard.ShowsDocumentGroup);
        Assert.False(managerCard.HasExport);
        Assert.False(managerCard.ShowsOutputSeparator);

        Assert.False(new TimesheetViewModel(Team(TestData.Reception()), lena).HasOutput);
    }

    // Dienstplan und Abwesenheiten der Woche: seit T-346 in der Art „Tabelle“ des Export-Dialogs, siehe RosterExportDialogTests.

    // ---------- Management-Bericht ----------

    [Fact]
    public async Task Bericht_als_Arbeitsmappe_nimmt_Standort_und_Zeitraum_der_Seite()
    {
        var location = StockSample.Salzburg;
        var api = new StubApi()
            .On($"GET /api/reports/locations/{location.Id}/management?from=2026-10-01&until=2026-10-31",
                new ManagementReportDto(location.Id, new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31), [], [], [], [], [], [], false))
            .OnFile($"GET /api/reports/locations/{location.Id}/management/export?from=2026-10-01&until=2026-10-31&format=xlsx&content=report&benchmark=false", File, "Bericht_2026-10-01_bis_2026-10-31.xlsx")
            .OnFile($"GET /api/reports/locations/{location.Id}/management/export?from=2026-10-01&until=2026-10-31&format=docx&benchmark=false", File, "Management-Bericht-Salzburg-2026-10-01-bis-2026-10-31.docx");
        var report = new ManagementReportViewModel(api.Client(), new PosTime());
        report.SetRange(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31));
        await report.ShowAsync(location, new DateOnly(2026, 10, 19));
        report.Export.Files = new FakeFileSaver();

        Assert.Equal(["Bericht (Excel)", "Bericht (Word)", "Kennzahlen (CSV)"], Labels(report.Export));
        await Click(report.Export, "Bericht (Excel)");

        Assert.Equal("Gespeichert: Bericht_2026-10-01_bis_2026-10-31.xlsx", report.ExportSaved);

        await Click(report.Export, "Bericht (Word)");

        Assert.Equal("Gespeichert: Management-Bericht-Salzburg-2026-10-01-bis-2026-10-31.docx", report.ExportSaved);
    }
}
