using System.Net;
using System.Text.RegularExpressions;
using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Der Import der Lagerartikel in der App (Export/Import, Aufgabe E): „Importieren“ nur für die Leitung, Prüfen mit Zählern und Fehlerliste, der echte Lauf mit Standort, Ergebnis und
/// Ergebnisdatei und der Fehler der API. Zeilen, Codes und Anfangsbestände rechnet die API, ihre Tests prüfen das.
/// </summary>
public sealed class StockItemImportTests
{
    private const string PreviewRoute = "POST /api/stock/items/import/preview";
    private const string ImportRoute = "POST /api/stock/items/import";

    private static readonly string[] AlreadyImported = ["Diese Datei wurde schon importiert."];

    private static readonly byte[] ResultFile = [7, 7];

    private static readonly byte[] Csv = "Code;Bezeichnung\nA-1;Massageöl\n"u8.ToArray();

    internal static StockImportPreview Preview(int invalid = 0) => new(
        "artikel.csv",
        3,
        2,
        1,
        0,
        invalid,
        ["Diese Datei wurde schon einmal geprüft."],
        [new StockImportRowPreview(2, StockImportRowStatus.New, null, "Massageöl", null)],
        invalid == 0 ? [] : [new StockImportProblem(4, "Mindestbestand", "12x", "Kein gültiger Wert.")],
        1);

    private static StubApi Api(StockImportPreview? preview = null) => new StubApi()
        .On(PreviewRoute, preview ?? Preview())
        .On(ImportRoute, new StockImportResult(false, true, 2, 1, 0, 0, [], [], [new StockImportAssignedCode(2, "ML-0001"), new StockImportAssignedCode(3, "ML-0002")], 1, ResultFile));

    private static string? Field(string? body, string name)
    {
        var match = Regex.Match(body ?? "", $"name=\"?{name}\"?(?:; filename=[^\\r\\n]*)?\\r?\\n\\r?\\n(.*?)\\r?\\n--", RegexOptions.Singleline);
        return match.Success ? match.Groups[1].Value : null;
    }

    private static string? BodyOf(StubApi api, string route) => api.Calls.Where(c => c.Route == route).Select(c => c.Body).FirstOrDefault();

    private static async Task<StockItemImportViewModel> ChosenAsync(StubApi api, FakeFileSaver? saver = null)
    {
        var picker = new FakeFilePicker { Picked = new PickedBytes("artikel.csv", Csv.Length, Csv) };
        var dialog = new StockItemImportViewModel(api.Client(), picker, () => saver, StockSample.Vienna.Id, "Wien", _ => { });
        await dialog.ChooseFileCommand.ExecuteAsync(null);
        return dialog;
    }

    [Fact]
    public async Task Nach_Datei_waehlen_meldet_Pruefen_sich_als_bereit()
    {
        var picker = new FakeFilePicker { Picked = new PickedBytes("artikel.csv", Csv.Length, Csv) };
        var dialog = new StockItemImportViewModel(Api().Client(), picker, () => null, StockSample.Vienna.Id, "Wien", _ => { });
        var announced = new List<bool>();
        dialog.CheckCommand.CanExecuteChanged += (_, _) => announced.Add(dialog.CheckCommand.CanExecute(null));

        await dialog.ChooseFileCommand.ExecuteAsync(null);

        Assert.True(announced.Count > 0 && announced[^1], "Der Knopf „Prüfen“ hört nur auf CanExecuteChanged; nach dem Wählen muss die letzte Meldung „bereit“ sein.");
    }

    [Fact]
    public async Task Pruefen_fuellt_Zaehler_und_Fehlerliste_und_Importieren_bleibt_bei_Fehlern_gesperrt()
    {
        var api = Api(Preview(invalid: 1));
        var dialog = await ChosenAsync(api);
        Assert.Equal("artikel.csv", dialog.FileName);
        Assert.Equal("Anfangsbestände werden in Wien gebucht.", dialog.LocationText);
        Assert.False(dialog.ImportCommand.CanExecute(null));

        await dialog.CheckCommand.ExecuteAsync(null);

        Assert.Equal(["2 neu", "1 geändert", "0 unverändert", "1 fehlerhaft", "1 mit Anfangsbestand"], dialog.Counters.Select(c => $"{c.Value} {c.Label}"));
        var problem = Assert.Single(dialog.Problems);
        Assert.Equal("Zeile 4, Spalte „Mindestbestand“", problem.Title);
        Assert.Equal("Wert „12x“: Kein gültiger Wert.", problem.Detail);
        Assert.Equal(["Diese Datei wurde schon einmal geprüft."], dialog.Warnings);
        Assert.Single(dialog.SampleLines);
        Assert.False(dialog.CanRun);
        Assert.False(dialog.ImportCommand.CanExecute(null));
        Assert.Equal(StockSample.Vienna.Id.ToString(), Field(BodyOf(api, PreviewRoute), "locationId"));
    }

    [Fact]
    public async Task Importieren_ruft_den_echten_Lauf_mit_Standort_auf_und_zeigt_das_Ergebnis_samt_Ergebnisdatei()
    {
        var api = Api();
        var saver = new FakeFileSaver();
        var dialog = await ChosenAsync(api, saver);
        dialog.AllowDuplicateNames = true;
        Assert.False(dialog.ImportCommand.CanExecute(null));
        await dialog.CheckCommand.ExecuteAsync(null);
        Assert.True(dialog.ImportCommand.CanExecute(null));

        await dialog.ImportCommand.ExecuteAsync(null);

        var body = BodyOf(api, ImportRoute);
        Assert.Equal("false", Field(body, "dryRun"));
        Assert.Equal("true", Field(body, "allowDuplicateNames"));
        Assert.Equal(StockSample.Vienna.Id.ToString(), Field(body, "locationId"));
        Assert.True(dialog.IsDone);
        Assert.Equal("2 neu, 1 geändert, 0 unverändert; 2 Codes vergeben; 1 Anfangsbestand gebucht", dialog.ResultText);
        Assert.False(dialog.ImportCommand.CanExecute(null));

        await dialog.SaveResultCommand.ExecuteAsync(null);

        var saved = Assert.Single(saver.Saved);
        Assert.Equal("lager-import-ergebnis.xlsx", saved.Name);
        Assert.Equal(ResultFile, saved.Content);
        Assert.Equal("Gespeichert: lager-import-ergebnis.xlsx", dialog.SavedText);

        await dialog.ChooseFileCommand.ExecuteAsync(null);

        Assert.Null(dialog.SavedText);
        Assert.False(dialog.SaveResultCommand.CanExecute(null));
    }

    [Fact]
    public async Task Fehler_der_API_wird_im_Dialog_angezeigt_und_nichts_gilt_als_importiert()
    {
        var api = Api().On(ImportRoute, new { errors = new { file = AlreadyImported } }, HttpStatusCode.BadRequest);
        var dialog = await ChosenAsync(api);
        await dialog.CheckCommand.ExecuteAsync(null);

        await dialog.ImportCommand.ExecuteAsync(null);

        Assert.Equal("Diese Datei wurde schon importiert.", dialog.Error);
        Assert.True(dialog.HasError);
        Assert.False(dialog.IsDone);
    }

    [Fact]
    public async Task Importieren_steht_nur_der_Leitung_zur_Verfuegung()
    {
        async Task<StockViewModel> OpenAs(CurrentUser user)
        {
            var stock = new StockViewModel(StockSample.Api().Client(), user, new StockSample.FixedTime()) { Dialogs = new FakeDialogs() };
            await stock.EnsureLoadedAsync();
            return stock;
        }

        var owner = await OpenAs(TestData.Owner());
        var general = await OpenAs(TestData.Owner(StaffRole.GeneralManager));
        var manager = await OpenAs(TestData.Manager());

        Assert.True(owner.CanImport);
        Assert.True(owner.OpenImportCommand.CanExecute(null));
        Assert.True(general.CanImport);
        Assert.False(manager.CanImport);
        Assert.False(manager.OpenImportCommand.CanExecute(null));
    }
}
