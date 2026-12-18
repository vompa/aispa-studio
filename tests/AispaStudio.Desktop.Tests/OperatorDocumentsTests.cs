using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;
using static AispaStudio.Desktop.Tests.StockSample;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// PDF-Ausgaben F (ADR 0092): Die Masken des Betreibers tragen den Knopfblock für ihr Dokument: Dienstplan („Aushang als PDF“), Zeiten einer Person („Stundenliste als PDF“), Inventur
/// („Zählliste“ und „Inventurliste“), Bestellungen (mit Senden an den Lieferanten und dem Vermerk „Gesendet am … an …“) und die Ablauf-Aufgaben („Ablaufliste als PDF“). Den Inhalt der PDFs
/// prüft die API (<c>RosterPdfTests</c>, <c>TimesheetPdfTests</c>, <c>StockCountPdfTests</c>, <c>PurchaseOrderPdfTests</c>, <c>PurchaseOrderSendTests</c>, <c>ExpiringStockPdfTests</c>).
/// </summary>
public sealed class OperatorDocumentsTests
{
    private static readonly byte[] Pdf = [0x25, 0x50, 0x44, 0x46, 9];

    // Eine echte Seite für die Vorschau des Export-Dialogs (wie in PdfPageRendererTests).
    private static readonly byte[] ValidPdf = System.Text.Encoding.ASCII.GetBytes(
        "%PDF-1.4\n1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n"
        + "3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 842 595]/Contents 4 0 R>>endobj\n4 0 obj<</Length 33>>stream\n0 g 100 100 400 200 re f\nendstream endobj\n"
        + "trailer<</Root 1 0 R>>\n%%EOF\n");

    private static readonly Guid CabinetSessionId = Guid.Parse("00000000-0000-0000-0000-0000000c1701");

    private static readonly StockCountSessionDto CabinetSession = new(CabinetSessionId, Vienna.Id, CabinetId, "Schrank Zeder", StockCountSessionStatus.Submitted, "Lena Huber",
        new DateTimeOffset(2027, 2, 28, 8, 30, 0, TimeSpan.Zero), new DateTimeOffset(2027, 2, 28, 8, 50, 0, TimeSpan.Zero), null,
        [new StockCountLineDto(OilId, "Massageöl", "Flasche", 8m, 10m)]);

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => TestData.At(10);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
    }

    private sealed class RecordingFileSaver : IFileSaver
    {
        public string? SavedName { get; private set; }

        public Task<bool> SaveAsync(string suggestedName, string typeName, IReadOnlyList<string> patterns, byte[] content)
        {
            SavedName = suggestedName;
            return Task.FromResult(true);
        }
    }

    private static async Task<StockViewModel> Stock(StubApi api, CurrentUser? user = null)
    {
        var stock = new StockViewModel(api.Client(), user ?? TestData.Owner(), new FixedTime()) { Dialogs = new FakeDialogs() };
        await stock.EnsureLoadedAsync();
        return stock;
    }

    // ---------- Dienstplan ----------

    private static StubApi RosterApi()
    {
        var (api, _) = RosterTests.Setup();
        return api
            .OnFile($"GET /api/locations/{RosterSample.Vienna.Id}/roster/pdf?week=2027-03-01", Pdf, "Dienstplan-Wien-2027-03-01.pdf")
            .OnFile($"GET /api/locations/{RosterSample.Vienna.Id}/roster/pdf?week=2027-03-08", Pdf, "Dienstplan-Wien-2027-03-08.pdf");
    }

    private static async Task<RosterPlanViewModel> Plan(TeamViewModel team)
    {
        Assert.True(await team.SwitchToAsync(TeamViewModel.RosterMode));
        await RosterTests.Until(() => team.Plan!.IsLoaded);
        return team.Plan!;
    }

    /// <summary>Öffnet den Dialog „Dienstplan exportieren“ des Wochenplans; er bleibt offen, bis der Test ihn schließt.</summary>
    private static async Task<RosterExportDialogViewModel> OpenExport(RosterPlanViewModel plan, FakeDialogs dialogs)
    {
        _ = plan.OpenExportCommand.ExecuteAsync(null);
        await RosterTests.Until(() => dialogs.Open is RosterExportDialogViewModel);
        return (RosterExportDialogViewModel)dialogs.Open!;
    }

    [Fact]
    public async Task Der_Aushang_im_Exportdialog_nimmt_die_gezeigte_Woche_ohne_Senden_und_auf_Wunsch_Notizen_und_A3()
    {
        var dialogs = new FakeDialogs();
        var team = await RosterTests.Loaded(RosterApi(), dialogs: dialogs);
        var plan = await Plan(team);
        await plan.MoveToAsync(RosterSample.Monday.AddDays(7));

        var dialog = await OpenExport(plan, dialogs);

        Assert.True(dialog.IsNotice);
        Assert.False(dialog.ShowsSend);
        Assert.Equal($"api/locations/{RosterSample.Vienna.Id}/roster/pdf?week=2027-03-08", dialog.PdfPath());
        dialog.WithNotes = true;
        dialog.ChooseA3Command.Execute(null);
        Assert.EndsWith("week=2027-03-08&notes=true&format=a3", dialog.PdfPath(), StringComparison.Ordinal);
        dialog.CancelCommand.Execute(null);
        Assert.Null(dialogs.Open);
    }

    [Fact]
    public Task Speichern_des_Aushangs_nimmt_die_Bytes_der_Vorschau_und_den_Dateinamen_der_API_und_meldet_ihn_als_Toast() => ViewTests.Session.Dispatch(async () =>
    {
        var dialogs = new FakeDialogs();
        var api = RosterApi().OnFile($"GET /api/locations/{RosterSample.Vienna.Id}/roster/pdf?week=2027-03-01", ValidPdf, "Dienstplan-Wien-2027-03-01.pdf");
        var team = await RosterTests.Loaded(api, dialogs: dialogs);
        var plan = await Plan(team);
        var files = new RecordingFileSaver();
        plan.Files = files;
        var dialog = await OpenExport(plan, dialogs);
        await RosterTests.Until(() => dialog.SavePdfCommand.CanExecute(null));
        var loads = api.Calls.Count(c => c.Route.Contains("/roster/pdf?", StringComparison.Ordinal));

        await dialog.SavePdfCommand.ExecuteAsync(null);

        Assert.Equal("Dienstplan-Wien-2027-03-01.pdf", files.SavedName);
        Assert.Equal("Gespeichert: Dienstplan-Wien-2027-03-01.pdf", team.Toast.Text);
        Assert.Equal(loads, api.Calls.Count(c => c.Route.Contains("/roster/pdf?", StringComparison.Ordinal)));
        Assert.Same(dialog, dialogs.Open);
        dialog.CancelCommand.Execute(null);
        return true;
    }, TestContext.Current.CancellationToken);

    [Fact]
    public async Task Auf_der_Karte_einer_Person_gibt_es_nur_die_Tabelle()
    {
        var api = RosterApi();
        var team = await RosterTests.Loaded(api);
        var plan = await Plan(team);
        Assert.Contains(RosterExportKind.Notice, plan.ExportKinds);

        team.SelectedEntry = team.Entries.Single(e => e.Title == "Lena Huber");
        await RosterTests.Until(() => team.Card?.Entry.Title == "Lena Huber");
        team.Card!.SelectTab(PersonCardViewModel.RosterTab);
        await RosterTests.Until(() => team.Card.Roster!.IsLoaded);
        Assert.Equal([RosterExportKind.Table], team.Card.Roster!.ExportKinds);
    }

    // ---------- Stundenliste ----------

    [Fact]
    public async Task Die_Stundenliste_gibt_es_auf_der_Karte_einer_Person_fuer_den_Monat_der_Woche()
    {
        var (api, _) = RosterTests.Setup();
        api.OnFile($"GET /api/employees/{RosterSample.Lena.Id}/timesheet/pdf?month=2027-03", Pdf, "Stundenliste-Lena-Huber-2027-03.pdf")
            .OnFile($"GET /api/employees/{RosterSample.Lena.Id}/timesheet/pdf?month=2027-02", Pdf, "Stundenliste-Lena-Huber-2027-02.pdf");
        var team = await RosterTests.Loaded(api);
        team.SelectedEntry = team.Entries.Single(e => e.Title == "Lena Huber");
        await RosterTests.Until(() => team.Card?.Entry.Title == "Lena Huber");
        var card = team.Card!;
        card.SelectTab(PersonCardViewModel.TimesTab);
        await RosterTests.Until(() => card.Times!.IsLoaded);
        var times = card.Times!;
        Assert.True(times.CanOfferDocument);

        var document = times.Document!;
        Assert.Equal($"api/employees/{RosterSample.Lena.Id}/timesheet/pdf?month=2027-03", document.Source.PdfPath);
        Assert.False(document.HasSend);

        await times.MoveToAsync(RosterSample.Monday.AddDays(-7));

        Assert.EndsWith("month=2027-02", times.Document!.Source.PdfPath, StringComparison.Ordinal);
        var files = new RecordingFileSaver();
        times.Document.Files = files;
        await times.Document.SaveCommand.ExecuteAsync(null);
        Assert.Equal("Stundenliste-Lena-Huber-2027-02.pdf", files.SavedName);
        Assert.Equal("Gespeichert: Stundenliste-Lena-Huber-2027-02.pdf", team.Toast.Text);
    }

    [Fact]
    public async Task In_der_Uebersicht_aller_Zeiten_gibt_es_keine_Stundenliste()
    {
        var (api, _) = RosterTests.Setup();
        var team = await RosterTests.Loaded(api);
        Assert.True(await team.SwitchToAsync(TeamViewModel.TimesMode));
        await RosterTests.Until(() => team.Times!.IsLoaded);

        Assert.False(team.Times!.CanOfferDocument);
    }

    // ---------- Inventur ----------

    [Fact]
    public async Task Die_Zaehlliste_des_Lagerorts_gibt_es_vor_und_waehrend_der_Zaehlung_und_folgt_dem_Lagerort()
    {
        var api = StockSample.Api().OnFile($"GET /api/locations/{Vienna.Id}/storage-places/{MainId}/count-sheet/pdf", Pdf, "Zählliste-Hauptlager-2027-03-01.pdf");
        var stock = await Stock(api);
        stock.SetTab(StockTab.Count);
        var count = stock.Count;
        Assert.Equal("Zählliste drucken …", count.DocumentButtonText);

        count.ToggleDocumentCommand.Execute(null);

        var document = count.Document!;
        Assert.Equal($"api/locations/{Vienna.Id}/storage-places/{MainId}/count-sheet/pdf", document.Source.PdfPath);
        Assert.False(document.HasSend);
        Assert.Equal("Zählliste Hauptlager", document.Source.Title);

        count.SelectedPlace = count.PlaceOptions.Single(p => p.Id == ShopId);
        Assert.EndsWith($"{ShopId}/count-sheet/pdf", count.Document!.Source.PdfPath, StringComparison.Ordinal);

        count.SelectedPlace = count.PlaceOptions.Single(p => p.Id == MainId);
        await count.StartCommand.ExecuteAsync(null);
        Assert.NotNull(count.Document);
        var files = new RecordingFileSaver();
        count.Document.Files = files;
        await count.Document.SaveCommand.ExecuteAsync(null);
        Assert.Equal("Zählliste-Hauptlager-2027-03-01.pdf", files.SavedName);
        Assert.Equal("Gespeichert: Zählliste-Hauptlager-2027-03-01.pdf", count.DocumentMessage);
    }

    [Fact]
    public async Task Eine_uebernommene_Zaehlung_vom_Handy_traegt_die_Inventurliste_mit_der_Zaehlung_im_Pfad()
    {
        var api = StockSample.Api()
            .On($"GET {Route("/count-sessions?status=Submitted")}", new List<StockCountSessionDto> { CabinetSession })
            .On($"GET {Route($"/count-sessions/{CabinetSessionId}")}", CabinetSession);
        var stock = await Stock(api);
        stock.SetTab(StockTab.Count);
        await stock.Count.LoadHandySessionsAsync();
        stock.Count.ToggleDocumentCommand.Execute(null);
        Assert.Contains("count-sheet", stock.Count.Document!.Source.PdfPath, StringComparison.Ordinal);

        stock.Count.HandySessions.Single().AdoptCommand!.Execute(null);
        await RosterTests.Until(() => stock.Count.IsAdopted);

        Assert.Equal("Inventurliste drucken …", stock.Count.DocumentButtonText);
        Assert.Equal($"api/locations/{Vienna.Id}/stock-counts/{CabinetSessionId}/pdf", stock.Count.Document!.Source.PdfPath);
        Assert.Equal("Inventurliste Schrank Zeder", stock.Count.Document.Source.Title);
    }

    [Fact]
    public async Task Die_Inventur_ohne_das_Recht_der_Leitung_hat_gesperrte_Knoepfe_mit_Hinweis()
    {
        var stock = await Stock(StockSample.Api(), new CurrentUser("u9", "recht@aispa.test", "Rolf", 1, new CurrentAccess(Guid.NewGuid(), "Test-Spa", StaffRole.Manager, true, []), null,
            [AccessRight.ViewCalendar, AccessRight.Book]));
        stock.SetTab(StockTab.Count);

        stock.Count.ToggleDocumentCommand.Execute(null);

        Assert.False(stock.Count.Document!.IsAllowed);
        Assert.Equal("Die Inventur druckt nur die Standortleitung.", stock.Count.Document.DisabledHint);
    }

    // ---------- Bestellungen ----------

    [Fact]
    public async Task Jede_Bestellung_traegt_den_Knopfblock_mit_PDF_und_Versand_an_den_Lieferanten()
    {
        var stock = await Stock(StockSample.Api());

        var card = Assert.Single(stock.Orders.Orders);

        Assert.Equal($"api/purchase-orders/{OrderId}/pdf", card.Document.Source.PdfPath);
        Assert.Equal($"api/purchase-orders/{OrderId}/send", card.Document.Source.SendPath);
        Assert.Equal("Bestellung 7", card.Document.Source.Title);
        Assert.True(card.Document.HasSend);
        Assert.False(card.HasSentMails);
    }

    [Fact]
    public async Task Die_Vermerke_stehen_als_Gesendet_am_an_unter_der_Bestellung()
    {
        var sent = new[]
        {
            new SentDocumentDto("bestellung@lavendelhof.example", new DateTimeOffset(2027, 2, 28, 9, 12, 0, TimeSpan.Zero), "Anna"),
            new SentDocumentDto("lager@lavendelhof.example", new DateTimeOffset(2027, 3, 1, 8, 0, 0, TimeSpan.Zero), null),
        };
        var stock = await Stock(StockSample.Api(startOrder: DraftOrder with { SentMails = sent }));

        var card = Assert.Single(stock.Orders.Orders);

        Assert.True(card.HasSentMails);
        Assert.Equal(["Gesendet am 28.02.2027 10:12 an bestellung@lavendelhof.example von Anna", "Gesendet am 01.03.2027 09:00 an lager@lavendelhof.example"], card.SentMailLines);
    }

    [Fact]
    public async Task Senden_der_Bestellung_fragt_mit_der_Adresse_des_Lieferanten_und_laedt_danach_den_Vermerk_neu()
    {
        var order = DraftOrder;
        var api = StockSample.Api(startOrder: order)
            .OnJson($"GET {Route("/orders")}", _ => new List<PurchaseOrderDto> { order })
            .On($"GET /api/purchase-orders/{OrderId}/send", new DocumentMailDraft("bestellung@lavendelhof.example", "Bestellung 7 vom 19.10.2026", "Guten Tag,"))
            .OnJson($"POST /api/purchase-orders/{OrderId}/send", _ =>
            {
                order = order with { SentMails = [new SentDocumentDto("bestellung@lavendelhof.example", new DateTimeOffset(2027, 3, 1, 9, 0, 0, TimeSpan.Zero), "Anna")] };
                return new { };
            }, HttpStatusCode.Accepted);
        var stock = await Stock(api);
        var dialogs = (FakeDialogs)stock.Dialogs!;
        var card = Assert.Single(stock.Orders.Orders);

        var sending = card.Document.SendCommand.ExecuteAsync(null);
        var dialog = Assert.IsType<SendDocumentDialogViewModel>(await Until(() => dialogs.Open));
        Assert.Equal("Bestellung 7 per Mail senden?", dialog.Title);
        Assert.Equal("bestellung@lavendelhof.example", dialog.To);
        dialog.SendCommand.Execute(null);
        await sending;
        await RosterTests.Until(() => stock.Orders.Orders.Single().HasSentMails);

        Assert.Equal("Gesendet an bestellung@lavendelhof.example", stock.Toast.Text);
        Assert.Equal(["Gesendet am 01.03.2027 10:00 an bestellung@lavendelhof.example von Anna"], stock.Orders.Orders.Single().SentMailLines);
    }

    private static async Task<T> Until<T>(Func<T?> read)
        where T : class
    {
        for (var i = 0; i < 200; i++)
        {
            if (read() is { } value)
            {
                return value;
            }

            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException("Der Dialog kam nicht.");
    }

    // ---------- Ablauf-Aufgaben ----------

    [Fact]
    public async Task Die_Ablaufliste_traegt_den_Zeitraum_im_Pfad_und_folgt_der_Wahl()
    {
        var api = StockSample.Api()
            .OnFile($"GET /api/locations/{Vienna.Id}/stock/expiring/pdf?days=30", Pdf, "Ablaufliste-Wien-2027-03-01.pdf")
            .OnFile($"GET /api/locations/{Vienna.Id}/stock/expiring/pdf?days=60", Pdf, "Ablaufliste-Wien-2027-03-01.pdf");
        var stock = await Stock(api);
        var tasks = stock.Tasks;
        Assert.Null(tasks.Document);
        Assert.Equal([7, 14, 30, 60, 90], tasks.DaysOptions);

        tasks.ToggleDocumentCommand.Execute(null);

        Assert.Equal($"api/locations/{Vienna.Id}/stock/expiring/pdf?days=30", tasks.Document!.Source.PdfPath);
        Assert.False(tasks.Document.HasSend);

        tasks.SelectedDays = 60;

        Assert.Equal($"api/locations/{Vienna.Id}/stock/expiring/pdf?days=60", tasks.Document!.Source.PdfPath);
        var files = new RecordingFileSaver();
        tasks.Document.Files = files;
        await tasks.Document.SaveCommand.ExecuteAsync(null);
        Assert.Equal("Ablaufliste-Wien-2027-03-01.pdf", files.SavedName);
        Assert.Equal("Gespeichert: Ablaufliste-Wien-2027-03-01.pdf", tasks.DocumentMessage);
    }
}
