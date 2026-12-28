using System.Text;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Dialog „Dienstplan exportieren“ (Brief 5.27a, ADR 0123): Arten je Rolle, die Vorschau (überholte Antworten, Zeitüberschreitung, Fehler mit „Erneut versuchen“), der Entwurfshinweis,
/// das Senden nach der Rückfrage und die Tabelle, deren Vorschau der Server ohne Export-Abruf liefert. Inhalt der PDFs und der Versand prüfen die API-Tests.
/// </summary>
public sealed class RosterExportDialogTests
{
    // A4 quer mit einem schwarzen Balken; PDFium baut die fehlende Querverweistabelle selbst auf (wie in PdfPageRendererTests).
    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes(
        "%PDF-1.4\n"
        + "1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n"
        + "2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n"
        + "3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 842 595]/Contents 4 0 R>>endobj\n"
        + "4 0 obj<</Length 33>>stream\n0 g 100 100 400 200 re f\nendstream endobj\n"
        + "trailer<</Root 1 0 R>>\n%%EOF\n");

    private static readonly byte[] File = [1, 2, 3];

    private static readonly Guid Location = RosterSample.Vienna.Id;

    private static string Route(string query) => $"GET /api/locations/{Location}/{query}";

    private sealed class NoPrinter : IDocumentPrinter
    {
        public Task<string?> PrintAsync(string fileName, byte[] pdf, CancellationToken ct) => Task.FromResult<string?>(null);
    }

    /// <summary>Zählt die gezeichneten Seiten, damit der Test weiß, wann eine überholte Antwort angekommen wäre.</summary>
    private sealed class CountingRenderer : IPdfPageRenderer
    {
        private readonly PdfiumPageRenderer _inner = new();

        public int Rendered { get; private set; }

        public int PageCount(byte[] pdf) => _inner.PageCount(pdf);

        public async Task<Avalonia.Media.Imaging.Bitmap> RenderPageAsync(byte[] pdf, int pageIndex, int pixelWidth, CancellationToken ct)
        {
            var bitmap = await _inner.RenderPageAsync(pdf, pageIndex, pixelWidth, ct);
            Rendered++;
            return bitmap;
        }
    }

    private static RosterWeek Week(int drafts = 0)
    {
        var dates = Enumerable.Range(0, 7).Select(RosterSample.Monday.AddDays).ToList();
        RosterCell Cell(DateOnly d) => d.DayOfWeek == DayOfWeek.Monday
            ? new(d, RosterSource.Plan, [new RosterEntry(RosterKind.Work, Location, new TimeOnly(9, 0), new TimeOnly(17, 0))], null, [])
            : d.DayOfWeek is DayOfWeek.Tuesday or DayOfWeek.Wednesday ? new(d, RosterSource.Plan, [new RosterEntry(RosterKind.Vacation, null, null, null)], null, [])
            : new(d, RosterSource.Pattern, [], null, []);
        return new(Location, RosterSample.Monday, dates, [new RosterRow(RosterSample.Lena.Id, "Lena Huber", "#2f6f5e", [.. dates.Select(Cell)], 8, [])], drafts);
    }

    private static RosterExportDialogViewModel Dialog(StubApi api, IReadOnlyList<RosterExportKind> kinds, ToastState toast, IFileSaver? files = null, bool leadership = true, int drafts = 0,
        IPdfPageRenderer? renderer = null) =>
        new(new RosterExportSetup(Location, "Wien", RosterSample.Monday, Week(drafts), kinds, null, null, leadership, RosterSample.Monday.AddDays(1)),
            new RosterExportServices(api.Client(), renderer ?? new PdfiumPageRenderer(), new NoPrinter(), files, TimeProvider.System, text => toast.Show(text)), _ => { });

    [Fact]
    public void Arten_je_Rolle_Inhaberin_vier_Leitung_drei_Rezeption_mein_Plan_und_Tag_Personenkarte_nur_Tabelle()
    {
        RosterPlanViewModel Plan(CurrentUser user, Guid? card = null) =>
            new(new TeamContext(new StubApi().Client(), user, new RosterTests.RosterClock(), false) { Data = new TeamData([], [], [], [RosterSample.Vienna], [], []) }, card);

        Assert.Equal([RosterExportKind.Notice, RosterExportKind.Personal, RosterExportKind.DutyDay, RosterExportKind.Table], Plan(TestData.Owner()).ExportKinds);
        Assert.Equal([RosterExportKind.Notice, RosterExportKind.Personal, RosterExportKind.DutyDay], Plan(TestData.Manager()).ExportKinds);
        Assert.Equal([RosterExportKind.Personal, RosterExportKind.DutyDay], Plan(TestData.Reception(RosterSample.Lena.Id)).ExportKinds);
        Assert.Equal([RosterExportKind.DutyDay], Plan(TestData.Reception()).ExportKinds);
        Assert.Equal([RosterExportKind.Table], Plan(TestData.Owner(), RosterSample.Lena.Id).ExportKinds);
        Assert.False(Plan(TestData.Manager(), RosterSample.Lena.Id).CanExport);
    }

    [Fact]
    public Task Ueberholte_Vorschau_wird_nie_angezeigt_und_ein_Fehler_bietet_Erneut_versuchen() => ViewTests.Session.Dispatch(async () =>
    {
        var a4 = $"api/locations/{Location}/roster/pdf?week=2027-03-01";
        var a3 = $"{a4}&format=a3";
        var slow = new TaskCompletionSource();
        var api = new StubApi()
            .OnFile("GET /" + a4, Pdf, "Dienstplan-Wien-2027-03-01.pdf").Hold("GET /" + a4, slow.Task)
            .OnFile("GET /" + a3, Pdf, "Dienstplan-Wien-2027-03-01-A3.pdf");
        var renderer = new CountingRenderer();
        var dialog = Dialog(api, [RosterExportKind.Notice, RosterExportKind.DutyDay], new ToastState(TimeProvider.System), renderer: renderer);
        Assert.True(dialog.IsLoading);
        Assert.False(dialog.PrintCommand.CanExecute(null));

        dialog.ChooseA3Command.Execute(null);
        await RosterTests.Until(() => dialog.ShownPath == a3 && !dialog.IsLoading);
        slow.SetResult();
        // Die überholte Anfrage ist schon abgebrochen; alles, was sie noch in die Oberfläche gestellt hat, läuft vor dieser Arbeit niedrigerer Priorität.
        await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() => { }, Avalonia.Threading.DispatcherPriority.Background);

        Assert.Equal(1, renderer.Rendered);
        Assert.Equal(a3, dialog.ShownPath);
        Assert.Equal("Dienstplan-Wien-2027-03-01-A3.pdf", dialog.FileName);
        Assert.True(dialog.PrintCommand.CanExecute(null));

        // „Dienste am Tag“ ohne Antwort des Servers: Fehler an der Stelle der Vorschau, „Erneut versuchen“ lädt neu.
        dialog.Kinds[1].IsSelected = true;
        await RosterTests.Until(() => dialog.HasPreviewError);
        Assert.False(dialog.HasPreviewImage);
        Assert.False(dialog.PrintCommand.CanExecute(null));

        api.OnFile(Route("roster/day/pdf?date=2027-03-02"), Pdf, "Dienste-Wien-2027-03-02.pdf");
        dialog.RetryCommand.Execute(null);
        await RosterTests.Until(() => !dialog.HasPreviewError && !dialog.IsLoading && dialog.HasPreviewImage);
        Assert.Equal("Dienste-Wien-2027-03-02.pdf", dialog.FileName);
        dialog.Dispose();
        return true;
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Zeitueberschreitung_verwirft_das_alte_Dokument_und_zeigt_einen_Fehler() => ViewTests.Session.Dispatch(async () =>
    {
        var a4 = $"api/locations/{Location}/roster/pdf?week=2027-03-01";
        var a3 = $"{a4}&format=a3";
        // Ein Abbruch, der nicht vom Dialog kommt, hat die Form der Zeitüberschreitung des HttpClient.
        var api = new StubApi()
            .OnFile("GET /" + a4, Pdf, "Dienstplan-Wien-2027-03-01.pdf")
            .OnFile("GET /" + a3, Pdf, "Dienstplan-Wien-2027-03-01-A3.pdf").Hold("GET /" + a3, Task.FromCanceled(new CancellationToken(true)));
        var dialog = Dialog(api, [RosterExportKind.Notice], new ToastState(TimeProvider.System));
        await RosterTests.Until(() => dialog.ShownPath == a4 && !dialog.IsLoading);

        dialog.ChooseA3Command.Execute(null);
        await RosterTests.Until(() => !dialog.IsLoading);

        Assert.True(dialog.HasPreviewError);
        Assert.Null(dialog.ShownPath);
        Assert.False(dialog.PrintCommand.CanExecute(null));
        dialog.Dispose();
        return true;
    }, TestContext.Current.CancellationToken);

    [Fact]
    public void Ohne_Kalenderrecht_gibt_es_Mein_Dienstplan_nicht()
    {
        var user = TestData.Reception(RosterSample.Lena.Id) with { Rights = [AccessRight.Book] };
        var plan = new RosterPlanViewModel(new TeamContext(new StubApi().Client(), user, new RosterTests.RosterClock(), false)
        {
            Data = new TeamData([], [], [], [RosterSample.Vienna], [], []),
        }, null);

        Assert.Empty(plan.ExportKinds);
    }

    // Rot, wenn ein geschlossener Tag zur Wahl steht, ein geschlossener Tag mit Dienst fehlt, „Heute“ nicht dabeisteht oder die Wahl ohne Öffnungszeiten und Dienste leer ist.
    [Fact]
    public void Dienste_am_Tag_bietet_nur_offene_Tage_und_Tage_mit_Dienst_und_nennt_heute()
    {
        RosterExportDialogViewModel With(RosterWeek week) => new(
            new RosterExportSetup(Location, "Wien", RosterSample.Monday, week, [RosterExportKind.Personal, RosterExportKind.DutyDay], null, null, true, RosterSample.Monday.AddDays(1)),
            new RosterExportServices(new StubApi().Client(), new PdfiumPageRenderer(), new NoPrinter(), null, TimeProvider.System, _ => { }), _ => { });
        RosterOpening Open(int day) => new(RosterSample.Monday.AddDays(day), new TimeOnly(9, 0), new TimeOnly(18, 0));

        // Montag nur mit Dienst, Dienstag (heute) und Donnerstag offen.
        using var dialog = With(Week() with { Openings = [Open(1), Open(3)] });
        Assert.Equal([0, 1, 3], dialog.Days.Select(d => d.Date.DayNumber - RosterSample.Monday.DayNumber));
        Assert.Equal("Heute, Di. 02.03.", dialog.SelectedDay!.Label);
        Assert.Equal("Mo. 01.03.", dialog.Days[0].Label);
        Assert.Equal("Alle Personen", dialog.People[0].ToString());

        using var empty = With(Week() with { Openings = [], Employees = [] });
        Assert.Equal(7, empty.Days.Count);
    }

    [Fact]
    public void Entwurfshinweis_zaehlt_je_Art_nur_die_Entwuerfe_im_Dokument()
    {
        var dates = Enumerable.Range(0, 7).Select(RosterSample.Monday.AddDays).ToList();
        RosterRow Row(Guid id, string name, params int[] draftDays) => new(id, name, "#2f6f5e",
            [.. dates.Select((d, i) => new RosterCell(d, RosterSource.Plan, [], null, [], draftDays.Contains(i)))], 0, []);
        var week = new RosterWeek(Location, RosterSample.Monday, dates, [Row(RosterSample.Lena.Id, "Lena Huber", 0, 1), Row(RosterSample.Marco.Id, "Marco Berger", 1)], 3);
        var dialog = new RosterExportDialogViewModel(
            new RosterExportSetup(Location, "Wien", RosterSample.Monday, week, [RosterExportKind.Notice, RosterExportKind.Personal, RosterExportKind.DutyDay], null, null, true,
                RosterSample.Monday.AddDays(1)),
            new RosterExportServices(new StubApi().Client(), new PdfiumPageRenderer(), new NoPrinter(), null, TimeProvider.System, _ => { }), _ => { });
        var missing = "roster.exportDialog.draftsMissing";

        Assert.Equal(UiText.T(missing, new { count = 3 }), dialog.DraftHint);

        // Dienste am Tag: nur der gewählte Tag (Dienstag zwei, Montag einer, Sonntag keiner).
        dialog.Kinds[2].IsSelected = true;
        Assert.Equal(UiText.T(missing, new { count = 2 }), dialog.DraftHint);
        dialog.SelectedDay = dialog.Days[0];
        Assert.Equal(UiText.T("roster.exportDialog.draftMissing"), dialog.DraftHint);
        dialog.SelectedDay = dialog.Days[6];
        Assert.Null(dialog.DraftHint);

        // Persönlich mit einer Person: nur ihre; bei vier Wochen kennt die App die übrigen Wochen nicht.
        dialog.Kinds[1].IsSelected = true;
        dialog.SelectedPerson = dialog.People.Single(p => p.Id == RosterSample.Marco.Id);
        Assert.Equal(UiText.T("roster.exportDialog.draftMissing"), dialog.DraftHint);
        dialog.ChooseFourWeeksCommand.Execute(null);
        Assert.Equal(UiText.T("roster.exportDialog.draftsUnknown"), dialog.DraftHint);
        dialog.Dispose();
    }

    [Fact]
    public void Vier_Wochen_nennen_den_Entwurfsstand_auch_ohne_Entwurf_in_der_geladenen_Woche()
    {
        var dates = Enumerable.Range(0, 7).Select(RosterSample.Monday.AddDays).ToList();
        var lena = new RosterRow(RosterSample.Lena.Id, "Lena Huber", "#2f6f5e", [.. dates.Select(d => new RosterCell(d, RosterSource.Plan, [], null, []))], 0, []);

        // Die App kennt nur die erste Woche, der Hinweis darf deshalb nicht fehlen.
        using var weeks = new RosterExportDialogViewModel(
            new RosterExportSetup(Location, "Wien", RosterSample.Monday, new RosterWeek(Location, RosterSample.Monday, dates, [lena], 0), [RosterExportKind.Personal], null, null, true, RosterSample.Monday),
            new RosterExportServices(new StubApi().Client(), new PdfiumPageRenderer(), new NoPrinter(), null, TimeProvider.System, _ => { }), _ => { });
        Assert.Null(weeks.DraftHint);
        weeks.ChooseFourWeeksCommand.Execute(null);
        Assert.Equal(UiText.T("roster.exportDialog.draftsUnknown"), weeks.DraftHint);
    }

    [Fact]
    public Task Senden_erst_nach_der_Rueckfrage_genau_einmal_auch_beim_Doppelklick_und_Uebersprungene_im_Toast() => ViewTests.Session.Dispatch(async () =>
    {
        var post = $"POST /api/locations/{Location}/roster/personal/send";
        var gate = new TaskCompletionSource();
        var api = new StubApi()
            .OnFile(Route("roster/personal/pdf?from=2027-03-01&weeks=1"), Pdf, "Dienstplan-Wien-persönlich-2027-03-01.pdf")
            .On(Route("roster/personal/send?from=2027-03-01&weeks=1"), new PersonalRosterRecipients(
                [new(RosterSample.Lena.Id, "Lena Huber", "lena@aispa.test")], [new(RosterSample.Marco.Id, "Marco Berger")]))
            .On(post, new PersonalRosterSendResult(1, ["Marco Berger"])).Hold(post, gate.Task);
        var toast = new ToastState(TimeProvider.System);
        var dialog = Dialog(api, [RosterExportKind.Personal], toast);
        await RosterTests.Until(() => dialog.SendCommand.CanExecute(null));
        Assert.True(dialog.ShowsMissing);
        Assert.Equal("Marco Berger", dialog.MissingNames);

        dialog.SendCommand.Execute(null);
        Assert.True(dialog.IsConfirmingSend);
        Assert.Equal(UiText.T("roster.exportDialog.sendTitleOne"), dialog.SendTitle);
        Assert.False(dialog.CancelCommand.CanExecute(null));
        Assert.DoesNotContain(api.Calls, c => c.Route == post);

        var first = dialog.ConfirmSendCommand.ExecuteAsync(null);
        var second = dialog.ConfirmSendCommand.ExecuteAsync(null);
        gate.SetResult();
        await Task.WhenAll(first, second);

        Assert.Single(api.Calls, c => c.Route == post);
        Assert.False(dialog.IsConfirmingSend);
        Assert.Equal(UiText.T("roster.exportDialog.sentOne") + UiText.T("roster.exportDialog.skipped", new { count = 1 }), toast.Text);

        // Lehnt der Server ab, steht der Fehler im Dialog und niemand liest „Gesendet“.
        api.On(post, new { title = "Versand nicht möglich." }, System.Net.HttpStatusCode.Conflict);
        dialog.SendCommand.Execute(null);
        await dialog.ConfirmSendCommand.ExecuteAsync(null);
        Assert.True(dialog.HasActionError);
        Assert.False(dialog.IsConfirmingSend);
        dialog.Dispose();
        return true;
    }, TestContext.Current.CancellationToken);

    [Fact]
    public async Task Tabelle_zeigt_die_Vorschau_des_Servers_und_speichert_ueber_die_bisherigen_Pfade()
    {
        static string Preview(string list) => Route($"staff/export/preview?list={list}&from=2027-03-01&until=2027-03-07");
        var api = new StubApi()
            .On(Preview("roster"), new ExportPreview(["Tag", "Lena Huber"], [["Mo. 01.03.2027", "9:00–17:00"]]))
            .On(Preview("absences"), new ExportPreview(["Person", "Tage"], [["Lena Huber", "2"]]))
            .OnFile(Route("staff/export?list=roster&from=2027-03-01&format=xlsx"), File, "Dienstplan_2027-03-01.xlsx")
            .OnFile(Route("staff/export?list=absences&from=2027-03-01&until=2027-03-07&format=csv"), File, "Abwesenheiten_2027-03-01.csv");
        var toast = new ToastState(TimeProvider.System);
        var dialog = Dialog(api, [RosterExportKind.Table], toast, new FakeFileSaver(), drafts: 2);

        Assert.False(dialog.ShowsKinds);
        await RosterTests.Until(() => !dialog.IsLoading && dialog.TableRows.Count == 1);
        Assert.Equal(["Tag", "Lena Huber"], dialog.TableColumns);
        Assert.Equal(UiText.T("roster.exportDialog.tableDrafts", new { count = 2 }), dialog.DraftHint);
        Assert.Equal("Dienstplan_2027-03-01.xlsx", dialog.FileName);
        Assert.DoesNotContain(api.Calls, c => c.Route.Contains("/staff/export?", StringComparison.Ordinal));

        await dialog.SaveTableCommand.ExecuteAsync(null);
        Assert.Equal(UiText.T("common.state.savedFile", new { name = "Dienstplan_2027-03-01.xlsx" }), toast.Text);

        dialog.ChooseAbsenceTableCommand.Execute(null);
        dialog.ChooseCsvCommand.Execute(null);
        await RosterTests.Until(() => !dialog.IsLoading && dialog.TableColumns.Count == 2 && dialog.TableColumns[0] == "Person");
        Assert.Equal("Abwesenheiten_2027-03-01.csv", dialog.FileName);
        await dialog.SaveTableCommand.ExecuteAsync(null);
        Assert.Equal(UiText.T("common.state.savedFile", new { name = "Abwesenheiten_2027-03-01.csv" }), toast.Text);
        Assert.Equal(2, api.Calls.Count(c => c.Route.Contains("/staff/export?", StringComparison.Ordinal)));

        // Auf der Personenkarte enthalten Vorschau und Datei nur diese Person.
        var card = new RosterExportDialogViewModel(new RosterExportSetup(Location, "Wien", RosterSample.Monday, Week(), [RosterExportKind.Table], null, null, true, RosterSample.Monday,
            RosterSample.Lena.Id), new RosterExportServices(api.Client(), new PdfiumPageRenderer(), new NoPrinter(), null, TimeProvider.System, _ => { }), _ => { });
        Assert.Contains($"&employeeId={RosterSample.Lena.Id}", card.TablePreviewPath(), StringComparison.Ordinal);
        Assert.Contains($"&employeeId={RosterSample.Lena.Id}", card.TablePath(), StringComparison.Ordinal);
        card.Dispose();
        dialog.Dispose();
    }
}
