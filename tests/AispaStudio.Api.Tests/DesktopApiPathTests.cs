using System.Text.Json;
using System.Text.RegularExpressions;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Jeder API-Pfad, den die Windows-App oder ihr Client als Text nennt, steht im OpenAPI-Dokument; jeder Aufruf trifft Pfad und Methode (ADR 0113, Punkt 2).
/// Ohne Server und ohne Datenbank: gelesen werden die Quelltexte von <c>src/AispaStudio.Desktop</c> und <c>src/AispaStudio.Client</c> als Syntaxbaum
/// und <c>web/openapi/aispa-api.json</c>.
/// </summary>
public sealed partial class DesktopApiPathTests
{
    [GeneratedRegex(@"^(?:System\.Collections\.Generic\.)?(?:List|IReadOnlyList)<(.+)>$")]
    private static partial Regex ListType();

    /// <summary>Pfad-Literale, die der Test nicht prüfen kann. Die Liste darf nur kürzer werden; ein Eintrag ohne Fundstelle schlägt fehl.</summary>
    private static readonly Dictionary<string, string> Exceptions = new(StringComparer.Ordinal)
    {
        ["api/auth/dev/accounts"] = "Testkonten nur in Development, mit ExcludeFromDescription nicht im Dokument",
        ["api/auth/dev/login"] = "Anmeldung ohne Passkey nur in Development, mit ExcludeFromDescription nicht im Dokument (HttpApiClient)",
        ["api/hooks/"] = "Präfix ohne Version in HttpApiClient.SkipPrefixes; die Webhooks stehen mit ExcludeFromDescription nicht im Dokument",
        ["api/pos/locations"] = "Präfix eines Offline-Stands (Services/Offline.cs), kein eigener Endpunkt",
        ["api/"] = "Präfix beim Normalisieren der Offline-Schlüssel (Services/Offline.cs, HttpApiClient, Design/DesignApi.cs)",
        ["api/v1/"] = "Präfix beim Normalisieren der Offline-Schlüssel (Services/Offline.cs, HttpApiClient, Design/DesignApi.cs)",
    };

    /// <summary>Ausnahme für einen Aufruf: warum er nicht aufgelöst wird oder welche Werte ein Loch annimmt (dann wird mit ihnen streng geprüft).</summary>
    private sealed record CallException(string Reason, params string[] Values);

    /// <summary>
    /// Aufrufe, deren Pfad der Test nicht auflösen kann, Schlüssel „Datei: Methode(Argument)“. Die Liste darf nur kürzer werden; ein Eintrag ohne
    /// Fundstelle schlägt fehl.
    /// </summary>
    private static readonly Dictionary<string, CallException> CallExceptions = new(StringComparer.Ordinal)
    {
        ["DocumentActionsViewModel.cs: PostAsync(printedPath)"] = new("Pfad aus DocumentSource.PrintedPath; jede Maske mit Dokument setzt ihn selbst"),
        ["DocumentActionsViewModel.cs: GetAsync(path)"] = new("Pfad aus DocumentSource.SendPath; jede Maske mit Dokument setzt ihn selbst"),
        ["DocumentActionsViewModel.cs: PostAsync(path)"] = new("Pfad aus DocumentSource.SendPath; jede Maske mit Dokument setzt ihn selbst"),
        ["DocumentActionsViewModel.cs: GetFileAsync(path)"] = new("Pfad aus DocumentSource.PdfPath über LoadAsync; jede Maske mit Dokument setzt ihn selbst"),
        ["ExportViewModel.cs: GetFileAsync(option.Path())"] = new("Pfad aus einem Delegaten je Exportart (ExportOption.Path)"),
        ["ReportTabViewModel.cs: GetBytesAsync(path)"] = new("Pfad aus den Unterklassen der Berichte über SaveFileAsync, mit Zeitraum und Standort"),
        ["ApiClient.cs: PostAsync(path)"] = new("Pfad der Weiterreichung beim Vormerken (StartPost, PostOrQueueAsync): er kommt jetzt nur noch aus Routen (route.Path) und aus Aufrufen mit Text, die der Test an deren Stelle prüft"),
        ["LoginViewModel.cs: GetAsync(\"api/auth/dev/accounts\")"] = new("Testkonten nur in Development, mit ExcludeFromDescription nicht im Dokument"),
        ["ClosuresViewModel.cs: PostAsync($\"api/locations/{locationId}/closures/{closure.Id}/notices/{row.Notice.Id}/{change}\")"] =
            new("change kommt über einen Delegaten der Zeile (ChangeNoticeAsync)", "send-now", "cancel"),
    };

    /// <summary>HTTP-Methode je Aufruf der API.</summary>
    private static readonly Dictionary<string, string> Methods = new(StringComparer.Ordinal)
    {
        ["GetAsync"] = "get",
        ["GetBytesAsync"] = "get",
        ["GetFileAsync"] = "get",
        ["GetListAsync"] = "get",
        ["PostAsync"] = "post",
        ["PostFileAsync"] = "post",
        ["PostOrQueueAsync"] = "post",
        ["StartPost"] = "post",
        ["PutAsync"] = "put",
        ["PatchAsync"] = "patch",
        ["DeleteAsync"] = "delete",
        ["SendAsync"] = "route",
        ["SendFileAsync"] = "route",
    };

    /// <summary>Aufrufe, die einen Pfad als Text senden und schreiben; ein Aufruf mit Route aus <c>ApiRoutes</c> zählt nicht (ADR 0114, Punkt 4).</summary>
    private static readonly string[] TextWriteCalls = ["PostAsync", "PutAsync", "PatchAsync", "DeleteAsync", "PostFileAsync", "PostOrQueueAsync"];

    // Wie HttpApiClient.Versioned (ADR 0085): diese Bereiche haben keine Version oder sind schon versioniert.
    private static readonly string[] UnversionedPrefixes = ["api/v1/", "api/online/", "api/hooks/", "api/operator/"];

    /// <summary>Platzhalter für einen Teil des Pfads, dessen Wert der Test nicht kennt (Id, Datum).</summary>
    private const char Hole = '\0';

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "AispaStudio.slnx")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return directory.FullName;
    }

    private static readonly Lazy<(Sources Sources, List<Operation> Operations)> App = new(() =>
    {
        var root = RepositoryRoot();
        var files = new[] { "AispaStudio.Desktop", "AispaStudio.Client" }
            .SelectMany(project => Directory.EnumerateFiles(Path.Combine(root, "src", project), "*.cs", SearchOption.AllDirectories))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Select(f => (Path.GetRelativePath(root, f).Replace('\\', '/'), File.ReadAllText(f)));
        return (new Sources(files), Operations(File.ReadAllText(Path.Combine(root, "web", "openapi", "aispa-api.json"))));
    });

    [Fact]
    public void Jeder_Pfad_der_Windows_App_steht_im_OpenAPI_Dokument()
    {
        var (sources, operations) = App.Value;
        var checkedPaths = 0;
        var problems = new List<string>();
        var usedExceptions = new HashSet<string>(StringComparer.Ordinal);

        foreach (var literal in sources.Literals())
        {
            if (Exceptions.ContainsKey(literal.Path))
            {
                usedExceptions.Add(literal.Path);
                continue;
            }

            checkedPaths++;
            if (!operations.Any(o => Matches(o.Segments, Segments(literal.Path))))
            {
                problems.Add($"{literal.File}:{literal.Line}: {Shown(literal.Path)} steht nicht im OpenAPI-Dokument");
            }
        }

        Assert.True(checkedPaths > 500, $"Nur {checkedPaths} Pfade gefunden; liest der Test die richtigen Dateien?");
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
        var unused = Exceptions.Keys.Where(k => !usedExceptions.Contains(k)).ToList();
        Assert.True(unused.Count == 0, $"Ausnahmen ohne Fundstelle, bitte aus der Liste nehmen: {string.Join(", ", unused)}");
    }

    /// <summary>
    /// Streng: jeder Aufruf mit allen Pfaden, die er senden kann, trifft eine Operation mit seiner Methode (ADR 0113 Punkt 2, ADR 0114 Punkt 1). Dazu
    /// gilt für die Operation, die der Aufruf trifft:
    /// <list type="bullet">
    /// <item>Das Typargument passt zum 2xx-Schema (Name des Typs in <c>AispaStudio.Contracts</c>, <c>uuid</c> als <c>Guid</c>; <c>List</c>, <c>IReadOnlyList</c>
    /// und Feld sind gleich, <c>?</c> und der Namensraum zählen nicht). Ohne JSON-Antwort ist nur <c>&lt;object&gt;</c> erlaubt. Ist das Typargument ein Typparameter
    /// der umgebenden Methode, prüft der Test nur, ob es eine Liste ist.</item>
    /// <item>Ein Aufruf einer Datei (<c>GetBytesAsync</c>, <c>GetFileAsync</c>, <c>PostFileAsync</c>) trifft eine Operation mit einer Antwort, die kein JSON ist.</item>
    /// <item>Jeder Name in der Query steht in den Parametern der Operation; ein Pflichtparameter fehlt in keiner Variante, es sei denn, die Variante hat
    /// einen Teil, den der Test nicht kennt (<c>?{query}</c>); die Zahl solcher Varianten darf nur sinken.</item>
    /// </list>
    /// <b>Ungeprüft bleibt der Rumpftyp</b> jedes Aufrufs mit Pfad als Text: der Test liest nur den Syntaxbaum, und nur etwa 30 % der Rümpfe sind dort als Typ
    /// erkennbar. Das schließen erst die Routen aus <c>ApiRoutes</c> (ADR 0114).
    /// </summary>
    [Fact]
    public void Jeder_Aufruf_der_Windows_App_trifft_Pfad_und_Methode()
    {
        var (sources, operations) = App.Value;
        var report = CheckCalls(sources, operations, CallExceptions);

        Assert.True(report.CheckedCalls + report.RouteCalls > 500, $"Nur {report.CheckedCalls + report.RouteCalls} Aufrufe geprüft; liest der Test die richtigen Dateien?");
        Assert.True(report.RouteCalls == report.MappedRoutes, "Route keiner Operation zugeordnet; liest der Test ApiRoutes.g.cs?");
        Assert.True(report.RouteCalls >= MinimumRouteCalls, $"Nur {report.RouteCalls} Aufrufe mit Route gefunden; erwartet mindestens {MinimumRouteCalls}");
        Assert.True(report.ResolvedComposed >= 48, $"Nur {report.ResolvedComposed} zusammengesetzte lesende Pfade aufgelöst; erwartet mindestens 48");
        Assert.True(report.Problems.Count == 0, string.Join(Environment.NewLine, report.Problems));
        var unused = CallExceptions.Keys.Where(k => !report.UsedExceptions.Contains(k)).ToList();
        Assert.True(unused.Count == 0, $"Ausnahmen ohne Fundstelle, bitte aus der Liste nehmen: {string.Join(", ", unused)}");
        Assert.True(
            report.OpaqueRequired == OpaqueRequiredCalls,
            $"{report.OpaqueRequired} Aufrufvarianten mit unbekanntem Query-Teil auf einer Operation mit Pflichtparameter, erwartet {OpaqueRequiredCalls}: "
            + $"{(report.OpaqueRequired > OpaqueRequiredCalls ? "den Query-Teil nennen" : $"{nameof(OpaqueRequiredCalls)} senken")}");
    }

    /// <summary>
    /// Sperrklinke je Datei (ADR 0114, Punkt 4 und Nachtrag): die schreibenden Aufrufe mit Pfad als Text (<c>PostAsync</c>, <c>PutAsync</c>, <c>PatchAsync</c>,
    /// <c>DeleteAsync</c>, <c>PostFileAsync</c>, <c>PostOrQueueAsync</c>) in <c>src/AispaStudio.Desktop</c> und <c>src/AispaStudio.Client</c> sind je Datei mit Grund erfasst;
    /// jede Zahl darf nur sinken. Neue schreibende Aufrufe nutzen eine Route aus <c>ApiRoutes</c>; lesende Aufrufe bleiben Text.
    /// </summary>
    [Fact]
    public void Schreibende_Aufrufe_mit_Pfad_als_Text_werden_nicht_mehr()
    {
        var problems = TextWriteProblems(App.Value.Sources, TextWritesPerFile);

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    private static readonly Dictionary<string, (int Count, string Reason)> TextWritesPerFile = new(StringComparer.Ordinal)
    {
        ["src/AispaStudio.Desktop/ViewModels/RegisterFiscalViewModel.cs"] = (6, "2 Query über suffix (bleibt); 4 auf geschützten Pfaden, nicht ohne Anlass"),
        ["src/AispaStudio.Desktop/ViewModels/PersonDutiesViewModel.cs"] = (4, "Hilfsmethoden mit Pfad als Parameter (Welle 2)"),
        ["src/AispaStudio.Desktop/ViewModels/AppointmentViewModel.Anamnesis.cs"] = (3, "Präfix-Pfad, einfach, bei Gelegenheit"),
        ["src/AispaStudio.Desktop/ViewModels/ClosuresViewModel.cs"] = (3, "2 Präfix-Pfad, einfach, bei Gelegenheit; 1 Aktion im Pfad (Welle 2)"),
        ["src/AispaStudio.Desktop/ViewModels/PersonHrFileViewModel.cs"] = (3, "Präfix-Pfad, einfach, bei Gelegenheit"),
        ["src/AispaStudio.Desktop/ViewModels/PersonRegulationsViewModel.cs"] = (3, "Hilfsmethoden mit Pfad als Parameter (Welle 2)"),
        ["src/AispaStudio.Desktop/ViewModels/StoragePlacesViewModel.cs"] = (3, "Präfix-Pfad, einfach, bei Gelegenheit"),
        ["src/AispaStudio.Desktop/ViewModels/AccountingViewModel.cs"] = (2, "Query (bleibt)"),
        ["src/AispaStudio.Desktop/Services/ApiClient.cs"] = (2, "Weiterreichung beim Vormerken (bleibt)"),
        ["src/AispaStudio.Desktop/ViewModels/AppointmentViewModel.CardGuarantee.cs"] = (2, "Präfix-Pfad, einfach, bei Gelegenheit"),
        ["src/AispaStudio.Desktop/ViewModels/AppointmentViewModel.Consent.cs"] = (2, "Präfix-Pfad, einfach, bei Gelegenheit"),
        ["src/AispaStudio.Desktop/ViewModels/CalendarViewModel.Closures.cs"] = (2, "Präfix-Pfad, einfach, bei Gelegenheit"),
        ["src/AispaStudio.Desktop/ViewModels/DocumentActionsViewModel.cs"] = (2, "Pfad aus DocumentSource.PrintedPath (bleibt); Query im SendPath (bleibt)"),
        ["src/AispaStudio.Desktop/ViewModels/DutyOverviewViewModel.cs"] = (2, "Präfix-Pfad, einfach, bei Gelegenheit"),
        ["src/AispaStudio.Desktop/ViewModels/InboxViewModel.cs"] = (2, "Guid? im Pfad, nur über CanExecute geprüft (bleibt, Nachtrag Punkt 4); Query (bleibt)"),
        ["src/AispaStudio.Desktop/ViewModels/RightsTableViewModel.cs"] = (2, "Hilfsmethoden mit Pfad als Parameter (Welle 2)"),
        ["src/AispaStudio.Desktop/ViewModels/RosterDayEditorViewModel.cs"] = (2, "1 Präfix-Pfad, einfach, bei Gelegenheit; 1 Query (bleibt)"),
        ["src/AispaStudio.Desktop/ViewModels/ScanReviewDialogViewModel.cs"] = (2, "braucht customerId im Konstruktor, nicht ohne Anlass"),
        ["src/AispaStudio.Desktop/ViewModels/TimeDayEditorViewModel.cs"] = (2, "Präfix-Pfad, einfach, bei Gelegenheit"),
        ["src/AispaStudio.Desktop/ViewModels/AbsenceRequestsViewModel.cs"] = (1, "Aktion im Pfad (Welle 2)"),
        ["src/AispaStudio.Desktop/ViewModels/DayPlanReportViewModel.cs"] = (1, "Hilfsmethode mit Pfad als Parameter (Welle 2)"),
        ["src/AispaStudio.Desktop/ViewModels/InsightThresholdsViewModel.cs"] = (1, "Präfix-Pfad, einfach, bei Gelegenheit"),
        ["src/AispaStudio.Desktop/ViewModels/ManagementAnalysisViewModel.cs"] = (1, "Präfix-Pfad, einfach, bei Gelegenheit"),
        ["src/AispaStudio.Desktop/ViewModels/StockSuppliersViewModel.cs"] = (1, "Präfix-Pfad, einfach, bei Gelegenheit"),
    };

    private static List<string> TextWriteProblems(Sources sources, Dictionary<string, (int Count, string Reason)> allowed)
    {
        var problems = new List<string>();
        var perFile = sources.Calls().Where(c => !c.IsRoute && TextWriteCalls.Contains(c.Name)).GroupBy(c => c.File, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.OrderBy(c => c.Line).ToList(), StringComparer.Ordinal);

        foreach (var (file, calls) in perFile.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            var max = allowed.TryGetValue(file, out var entry) ? entry.Count : 0;
            if (calls.Count > max)
            {
                problems.Add($"{file}: {calls.Count} schreibende Aufrufe mit Pfad als Text, erlaubt {max}: {string.Join(", ", calls.Select(c => $"{c.File}:{c.Line}"))}; "
                    + "neue schreibende Aufrufe nutzen eine Route aus ApiRoutes, außer bei einer Operation mit Query (ADR 0114, Nachtrag Punkt 2)");
            }
        }

        foreach (var (file, entry) in allowed.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            var found = perFile.TryGetValue(file, out var calls) ? calls.Count : 0;
            if (found < entry.Count)
            {
                problems.Add(found == 0
                    ? $"{file}: nur noch 0 schreibende Aufrufe mit Pfad als Text; Eintrag aus {nameof(TextWritesPerFile)} entfernen"
                    : $"{file}: nur noch {found} schreibende Aufrufe mit Pfad als Text; Eintrag in {nameof(TextWritesPerFile)} auf {found} senken");
            }
        }

        return problems;
    }

    private static int TextWrites(Sources sources) => sources.Calls().Count(c => !c.IsRoute && TextWriteCalls.Contains(c.Name));

    [Theory]
    [InlineData("_api.PostAsync<object>(\"api/items\", null); _api.PostAsync<object>(\"api/items\", null)", 2, 1, "A.cs:1")]
    [InlineData("_api.PostAsync<object>(\"api/items\", null)", 1, 2, "senken")]
    [InlineData("_api.PostAsync<object>(\"api/items\", null)", 1, 1, null)]
    [InlineData("_api.PostAsync<object>(\"api/items\", null)", 1, 0, "A.cs:1")]
    [InlineData("_api.GetAsync<X>(\"api/items\")", 0, 1, "entfernen")]
    public void Meldet_Text_Aufrufe_je_Datei_ueber_und_unter_dem_Soll(string calls, int found, int allowed, string? expectedMessage)
    {
        var sources = new Sources([("A.cs", $"class A {{ async Task M() {{ await {calls.Replace("; ", "; await ", StringComparison.Ordinal)}; }} }}")]);
        var table = allowed == 0 ? new Dictionary<string, (int Count, string Reason)>() : new Dictionary<string, (int Count, string Reason)> { ["A.cs"] = (allowed, "Test") };

        var problems = TextWriteProblems(sources, table);

        Assert.Equal(found, TextWrites(sources));
        if (expectedMessage is null)
        {
            Assert.Empty(problems);
        }
        else
        {
            Assert.Contains(problems, p => p.Contains(expectedMessage, StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData("_api.PostAsync<object>(\"api/items\", null)", 1)]
    [InlineData("_api.PostAsync<object>(\"api/items\", null); _api.DeleteAsync<object>($\"api/items/{id}\"); _api.PutAsync<X>(p, b)", 3)]
    [InlineData("_api.GetAsync<X>(\"api/items\")", 0)]
    [InlineData("_api.PostOrQueueAsync($\"api/appointments/{id}/move\", b, \"d\", p)", 1)]
    [InlineData("_api.SendAsync(ApiRoutes.Items.Create(), body)", 0)]
    [InlineData("_api.PostOrQueueAsync(ApiRoutes.Appointments.Move(id), b, \"d\", p)", 0)]
    [InlineData("_api.SendAsync(AispaStudio.Client.ApiRoutes.Items.Delete(id))", 0)]
    [InlineData("client.PostAsync<object>(\"api/items\", null)", 1)]
    [InlineData("_api!.DeleteAsync<object>($\"api/items/{id}\")", 1)]
    [InlineData("_context.Api?.PutAsync<X>(\"api/items\", b)", 1)]
    [InlineData("client.PostAsync<X>(path, b)", 0)]
    [InlineData("this.DeleteAsync(\"api/items\")", 0)]
    public void Zaehlt_schreibende_Aufrufe_mit_Pfad_als_Text(string calls, int expected)
    {
        Assert.Equal(expected, TextWrites(new Sources([("A.cs", $"class A {{ async Task M() {{ await {calls.Replace("; ", "; await ", StringComparison.Ordinal)}; }} }}")])));
    }

    [Theory]
    [InlineData("_api.SendAsync(ApiRoutes.Items.Create(), body)")]
    [InlineData("_api.SendAsync(ApiRoutes.Items.Delete(id))")]
    [InlineData("_api.SendFileAsync(ApiRoutes.Items.Import(), content)")]
    [InlineData("_api.PostOrQueueAsync(ApiRoutes.Appointments.Move(id), body, \"x\", preview)")]
    public void Nimmt_Aufrufe_mit_Route_als_geprueft_und_zaehlt_sie(string call)
    {
        var report = CheckSmall($"class A {{ async Task M() {{ await {call}; }} }}");

        Assert.Empty(report.Problems);
        Assert.Equal(1, report.RouteCalls);
        Assert.Equal(0, report.CheckedCalls);
    }

    private const string QueryDocument = """
        {"paths":{
          "/api/v1/things":{
            "delete":{"parameters":[{"name":"force","in":"query"}],"responses":{"204":{"description":"leer"}}},
            "post":{"responses":{"201":{"content":{"application/json":{"schema":{"$ref":"#/components/schemas/ThingDto"}}}}}}}
        }}
        """;

    private const string ThingRoutes =
        "public static class ApiRoutes { public static class Things { "
        + "public static ApiRoute<NoBody, object> Reset() => new(HttpMethod.Delete, \"api/things\"); "
        + "public static ApiRoute<ThingInput, object> Create() => new(HttpMethod.Post, \"api/things\"); } }";

    [Theory]
    [InlineData("_api.SendAsync(ApiRoutes.Things.Reset())", 1, 1)]
    [InlineData("_api.SendAsync(ApiRoutes.Things.Create(), body)", 0, 1)]
    [InlineData("_api.SendAsync(ApiRoutes.Other.X())", 0, 0)]
    public void Meldet_Route_auf_Operation_mit_Query(string call, int problems, int mapped)
    {
        var sources = new Sources([("ApiRoutes.g.cs", ThingRoutes), ("A.cs", $"class A {{ async Task M() {{ await {call}; }} }}")]);

        var report = CheckCalls(sources, Operations(QueryDocument), new Dictionary<string, CallException>());

        Assert.Equal(problems, report.Problems.Count);
        Assert.All(report.Problems, p => Assert.Contains("Query", p, StringComparison.Ordinal));
        Assert.Equal(1, report.RouteCalls);
        Assert.Equal(mapped, report.MappedRoutes);
    }

    [Fact]
    public void Meldet_die_Route_der_Team_API_auf_eine_Operation_mit_Query_am_echten_Dokument()
    {
        var root = RepositoryRoot();
        var sources = new Sources([
            ("src/AispaStudio.Client/ApiRoutes.g.cs", File.ReadAllText(Path.Combine(root, "src", "AispaStudio.Client", "ApiRoutes.g.cs"))),
            ("A.cs", "class A { async Task M() { await _api.SendAsync(ApiRoutes.Accounting.ResetAccountingSettings()); } }")]);

        var report = CheckCalls(sources, App.Value.Operations, new Dictionary<string, CallException>());

        Assert.Contains("Query", Assert.Single(report.Problems), StringComparison.Ordinal);
        Assert.Equal(1, report.MappedRoutes);
    }

    [Theory]
    [InlineData("_api.SendAsync(route, body)", "ohne Route")]
    [InlineData("_api.SendAsync(Routes.Items.Create(), body)", "ohne Route")]
    [InlineData("_api.SendFileAsync(import, content)", "ohne Route")]
    public void Meldet_SendAsync_ohne_Route(string call, string problem)
    {
        var report = CheckSmall($"class A {{ async Task M() {{ await {call}; }} }}");

        Assert.Contains(problem, Assert.Single(report.Problems), StringComparison.Ordinal);
    }

    /// <summary>Aufrufvarianten, deren Query einen unbekannten Teil hat (<c>?{query}</c>) und deren Operation einen Pflichtparameter kennt; der Test kann ihn nicht sehen. Nur sinkend.</summary>
    private const int OpaqueRequiredCalls = 0;

    /// <summary>Aufrufe mit Route, die der Pilot Termine hinterlassen hat; ein Wert darunter heißt, dass die Erkennung nicht mehr greift.</summary>
    private const int MinimumRouteCalls = 247;

    private sealed record CallReport(
        List<string> Problems, HashSet<string> UsedExceptions, int CheckedCalls, int ResolvedComposed, int OpaqueRequired, int RouteCalls, int MappedRoutes);

    private static CallReport CheckCalls(Sources sources, List<Operation> operations, IReadOnlyDictionary<string, CallException> exceptions)
    {
        var problems = new List<string>();
        var usedExceptions = new HashSet<string>(StringComparer.Ordinal);
        var resolvedComposed = 0;
        var checkedCalls = 0;
        var opaqueRequired = 0;
        var routeCalls = 0;
        var mappedRoutes = 0;
        var routes = sources.ApiRoutesOf();

        foreach (var call in sources.Calls())
        {
            var where = $"{call.File}:{call.Line}";
            if (call.IsRoute)
            {
                // Pfad und Typen der Route prüft ApiRoutesTests; hier nur, dass die Operation keine Query hat (ADR 0114, Nachtrag Punkt 2).
                routeCalls++;
                if (RouteKey(call.Argument) is { } key && routes.TryGetValue(key, out var route)
                    && operations.Where(o => Strict(o.Segments, Segments(route.Path)) && o.Methods.ContainsKey(route.Method))
                        .OrderBy(o => o.Segments.Count(s => s.Contains('{'))).FirstOrDefault() is { } routeOperation)
                {
                    mappedRoutes++;
                    var query = routeOperation.Methods[route.Method].Query;
                    if (query.Count > 0)
                    {
                        problems.Add($"{where}: Route {key} trifft {route.Method.ToUpperInvariant()} {Shown(route.Path)}, eine Operation mit Query-Parametern ({Listed(query)}); "
                            + "die Route sendet keine Query. Text-Aufruf mit Query verwenden (ADR 0114, Nachtrag Punkt 2)");
                    }
                }

                continue;
            }

            if (call.Name is "SendAsync" or "SendFileAsync")
            {
                problems.Add($"{where}: {call.Name}({call.Argument}) ohne Route; eine Route aus ApiRoutes nennen (src/AispaStudio.Client/ApiRoutes.g.cs)");
                continue;
            }

            var paths = call.Paths;
            if (exceptions.TryGetValue(call.Key, out var exception))
            {
                usedExceptions.Add(call.Key);
                if (exception.Values.Length == 0)
                {
                    continue;
                }

                paths = [.. (paths ?? []).SelectMany(p => exception.Values.Select(v => Fill(p, v)))];
            }
            else if (paths is null)
            {
                problems.Add($"{where}: Pfad von {call.Name}({call.Argument}) nicht auflösbar; auflösen oder mit Grund in {nameof(CallExceptions)} als „{call.Key}“");
                continue;
            }
            // zählt nur lesende, damit das Umstellen schreibender Aufrufe die Schwelle nicht berührt
            else if (call.Composed && Methods[call.Name] == "get")
            {
                resolvedComposed++;
            }

            checkedCalls++;
            var method = Methods[call.Name];
            foreach (var path in paths)
            {
                var segments = Segments(path);
                var strict = operations.Where(o => Strict(o.Segments, segments)).ToList();
                if (strict.Count == 0)
                {
                    problems.Add(operations.Any(o => Matches(o.Segments, segments))
                        ? $"{where}: {Shown(path)}: Aktionswert unbekannt; ein Loch trifft nur ein festes Segment. Wert auflösbar machen oder in {nameof(CallExceptions)} nennen"
                        : $"{where}: {Shown(path)} steht nicht im OpenAPI-Dokument");
                    continue;
                }

                var matching = strict.Where(o => o.Methods.ContainsKey(method)).OrderBy(o => o.Segments.Count(s => s.Contains('{'))).ToList();
                if (matching.Count == 0)
                {
                    var known = strict.SelectMany(o => o.Methods.Keys).Distinct().Order().Select(m => m.ToUpperInvariant());
                    problems.Add($"{where}: {method.ToUpperInvariant()} {Shown(path)} gibt es nicht, nur {string.Join(", ", known)}");
                    continue;
                }

                var operation = matching[0].Methods[method];
                if (TypeProblem(call, operation) is { } typeProblem)
                {
                    problems.Add($"{where}: {method.ToUpperInvariant()} {Shown(path)}: {typeProblem}");
                }

                var query = QueryOf(path);
                foreach (var name in query.Names.Where(n => !operation.Query.Contains(n)).Distinct())
                {
                    problems.Add($"{where}: {method.ToUpperInvariant()} {Shown(path)}: Query-Parameter „{name}“ gibt es nicht, nur {Listed(operation.Query)}");
                }

                var missing = operation.Required.Where(r => !query.Names.Contains(r)).Order().ToList();
                if (missing.Count > 0 && query.Opaque)
                {
                    opaqueRequired++;
                }
                else if (missing.Count > 0)
                {
                    problems.Add($"{where}: {method.ToUpperInvariant()} {Shown(path)}: Pflichtparameter {string.Join(", ", missing)} fehlt");
                }
            }
        }

        return new(problems, usedExceptions, checkedCalls, resolvedComposed, opaqueRequired, routeCalls, mappedRoutes);
    }

    /// <summary>Schlüssel <c>Gruppe.Methode</c> aus dem Argument <c>[AispaStudio.Client.]ApiRoutes.Gruppe.Methode(…)</c>.</summary>
    private static string? RouteKey(string argument)
    {
        var match = RouteKeyPattern().Match(argument);
        return match.Success ? $"{match.Groups[1].Value}.{match.Groups[2].Value}" : null;
    }

    [GeneratedRegex(@"^(?:AispaStudio\.Client\.)?ApiRoutes\.(\w+)\.(\w+)")]
    private static partial Regex RouteKeyPattern();

    private static string Listed(IEnumerable<string> names) => names.Any() ? string.Join(", ", names.Order()) : "keine";

    /// <summary>Was am Typargument des Aufrufs nicht zur Antwort der Operation passt, oder <c>null</c>.</summary>
    private static string? TypeProblem(ApiCall call, Op operation)
    {
        if (call.Name is "GetBytesAsync" or "GetFileAsync" or "PostFileAsync")
        {
            return operation.NonJson ? null : "liefert keine Datei, der Aufruf erwartet eine";
        }

        // PostOrQueueAsync liest immer einen Termin.
        var read = call.Name == "PostOrQueueAsync" ? "AppointmentDto" : call.TypeArgument is { } argument ? Normalized(argument, call.TypeParameters) : null;
        if (read is null)
        {
            return null;
        }

        if (read == "object")
        {
            return operation.Json is { } schema ? $"liefert {schema}, der Aufruf liest <object>" : null;
        }

        if (read.StartsWith("TypeParameter:", StringComparison.Ordinal))
        {
            // Nur die Hülle: eine Liste bleibt eine Liste.
            var wrapped = read.EndsWith('[');
            return operation.Json is null
                ? "liefert keinen JSON-Rumpf, der Aufruf liest einen Typparameter"
                : wrapped && !operation.Json.StartsWith("List<", StringComparison.Ordinal)
                    ? $"liefert {operation.Json}, der Aufruf liest eine Liste"
                    : !wrapped && operation.Json.StartsWith("List<", StringComparison.Ordinal)
                        ? $"liefert {operation.Json}, der Aufruf liest keine Liste"
                        : null;
        }

        var shown = call.TypeArgument ?? read;
        return operation.Json is null
            ? $"liefert keinen JSON-Rumpf, der Aufruf liest <{shown}>"
            : operation.Json == "JSON" || operation.Json == read ? null : $"liefert {operation.Json}, der Aufruf liest <{shown}>";
    }

    /// <summary>
    /// Typargument in der Form des Dokuments: ohne <c>?</c> und Namensraum, <c>IReadOnlyList&lt;X&gt;</c> und <c>X[]</c> als <c>List&lt;X&gt;</c>. Ein Typparameter
    /// der umgebenden Methode wird <c>TypeParameter:T</c>, eine Liste davon <c>TypeParameter:T[</c>.
    /// </summary>
    private static string Normalized(string type, IReadOnlySet<string> typeParameters)
    {
        type = type.Trim().TrimEnd('?').Trim();
        if (type.EndsWith("[]", StringComparison.Ordinal))
        {
            return AsList(Normalized(type[..^2], typeParameters));
        }

        if (ListType().Match(type) is { Success: true } list)
        {
            return AsList(Normalized(list.Groups[1].Value, typeParameters));
        }

        if (typeParameters.Contains(type))
        {
            return $"TypeParameter:{type}";
        }

        return type.Contains('<', StringComparison.Ordinal) ? type : type[(type.LastIndexOf('.') + 1)..];
    }

    private static string AsList(string inner) => inner.StartsWith("TypeParameter:", StringComparison.Ordinal) ? inner + "[" : $"List<{inner}>";

    /// <summary>Die Query eines Pfads: die Namen, die der Test kennt, und ob ein Teil bleibt, den er nicht kennt (<c>?{query}</c>, <c>&amp;{range}</c>, <c>api/customers{query}</c>).</summary>
    private sealed record QueryParts(List<string> Names, bool Opaque);

    private static QueryParts QueryOf(string path)
    {
        var start = path.IndexOf('?', StringComparison.Ordinal);
        if (start < 0)
        {
            var last = path.Split('/')[^1];
            return new([], last.Length > 1 && last.EndsWith(Hole) && last.TrimEnd(Hole).Length > 0 && !last.TrimEnd(Hole).Contains(Hole));
        }

        var names = new List<string>();
        var opaque = false;
        foreach (var part in path[(start + 1)..].Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var name = part.Split('=')[0];
            if (name.Length == 0 || name.Contains(Hole))
            {
                opaque = true;
            }
            else
            {
                names.Add(name);
            }
        }

        return new(names, opaque);
    }

    [Fact]
    public void Ein_Parameter_ueberspringt_Aufrufstellen_die_den_Pfad_einer_Route_weiterreichen()
    {
        var call = Assert.Single(new Sources([("A.cs", "class A { Task<R> Post(string path) => _api.PostAsync<R>(path, b); Task<R> Post<B>(ApiRoute<B, R> route) => Post(route.Path); void N() { Post(\"api/items\"); } }")]).Calls());

        Assert.Equal(["api/items"], call.Paths!);
    }

    [Theory]
    [InlineData("class A { void M() { Read(\"api/customers\"); } }", "api/customers")]
    [InlineData("class A { void M() { Read($\"api/appointments/{a.Id}/move\"); } }", "api/appointments/\0/move")]
    [InlineData("class A { void M() { Read($\"api/days/{day:yyyy-MM-dd}?locationId={id}\"); } }", "api/days/\0?locationId=\0")]
    [InlineData("class A { void M() { Read($\"api/x/{(flag ? \"a\" : \"b\")}/y\"); } }", "api/x/\0/y")]
    [InlineData("class A { void M() { Read($\"api/a/{{b}}\"); } }", "api/a/{b}")]
    [InlineData("class A { void M() { Read($@\"api/a/{id}\\b\"); } }", "api/a/\0\\b")]
    [InlineData("class A { const string P = \"\"\"api/raw\"\"\"; }", "api/raw")]
    [InlineData("class A { void M() { Read(\"/api/v1/customers\"); } }", "api/v1/customers")]
    [InlineData("class A { // Read(\"api/kommentar\")\n void M() { /* \"api/block\" */ Read(\"api/echt\"); } }", "api/echt")]
    public void Liest_Pfad_Literale_aus_dem_Syntaxbaum(string source, string path)
    {
        var literal = Assert.Single(new Sources([("A.cs", source)]).Literals());

        Assert.Equal(path, literal.Path);
    }

    [Theory]
    // Feld und Interpolation darauf
    [InlineData("class A { private readonly string _path = $\"api/customers/{id}\"; async Task M() { await _api.DeleteAsync<X>($\"{_path}/x\"); } }",
        "api/customers/\0/x")]
    // Hilfsmethode mit gebundenem Argument
    [InlineData("class A { private string Path(string s) => $\"api/registers/{Id}/{s}\"; async Task M() { await _api.GetAsync<X>(Path(\"fiscal-check\")); } }",
        "api/registers/\0/fiscal-check")]
    // Tupel aus einem switch
    [InlineData("class A { async Task M() { var (p, b) = k switch { 1 => (\"notes\", 1), _ => (\"rules\", 2) }; await Api.PostAsync<X>($\"api/e/{id}/{p}\", b); } }",
        "api/e/\0/notes|api/e/\0/rules")]
    // Parameter einer privaten Methode über alle Aufrufstellen
    [InlineData("class A { void M() { Remove(\"api/a\"); Remove($\"api/b/{id}\"); } async Task Remove(string path) { await _context.Api.DeleteAsync<X>(path); } }",
        "api/a|api/b/\0")]
    // Primärkonstruktor über new
    [InlineData("class B(string root) { Task M() => api.GetAsync<X>($\"{root}/list\"); } class C { void N() { new B(\"api/stock\"); } }", "api/stock/list")]
    // is { } x und +
    [InlineData("class A { string? Source => \"api/s\"; async Task M() { if (Source is { } p) { await api.GetAsync<X>(p + \"?all=true\"); } } }", "api/s?all=true")]
    // ?? und ?: mit null
    [InlineData("class A { const string Base = \"api/s\"; async Task M(bool b) { var p = (b ? null : \"api/t\") ?? Base; await api.GetAsync<X>(p); } }", "api/t|api/s")]
    // Konstante einer anderen Klasse
    [InlineData("static class W { public const string P = \"api/setup/progress\"; } class A { Task M() => api.GetAsync<X>(W.P + \"&x=1\"); }", "api/setup/progress&x=1")]
    public void Loest_zusammengesetzte_Pfade_auf(string source, string paths)
    {
        var call = Assert.Single(new Sources([("A.cs", source)]).Calls());

        Assert.Equal(paths.Split('|').Order(StringComparer.Ordinal), call.Paths!.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("class A { Task M(Source s) => api.GetAsync<X>(s.Path); }")]
    [InlineData("class A { Task M() => api.GetAsync<X>(option.Path()); }")]
    [InlineData("class A { Task M() => Run(p => api.GetAsync<X>(p)); }")]
    public void Unbekannte_Pfade_bleiben_unaufgeloest(string source)
    {
        Assert.Null(Assert.Single(new Sources([("A.cs", source)]).Calls()).Paths);
    }

    [Theory]
    [InlineData("api/customers/\0", "/api/v1/customers/{id}", true, true)]
    [InlineData("api/absence-requests/\0/\0", "/api/v1/absence-requests/{id}/approve", true, false)]
    [InlineData("api/absence-requests/\0/approve", "/api/v1/absence-requests/{id}/approve", true, true)]
    [InlineData("api/customers/\0?page=\0", "/api/v1/customers/{id}", true, true)]
    [InlineData("api/customers?page=1", "/api/v1/customers", true, true)]
    [InlineData("api/customers\0", "/api/v1/customers", true, true)]
    [InlineData("api/online/catalog", "/api/online/catalog", true, true)]
    [InlineData("api/customer", "/api/v1/customers", false, false)]
    [InlineData("api/customers/\0/notes", "/api/v1/customers/{id}", false, false)]
    public void Vergleicht_Pfade_wie_die_App_sie_sendet(string path, string documented, bool loose, bool strict)
    {
        var segments = documented.Trim('/').Split('/');

        Assert.Equal(loose, Matches(segments, Segments(path)));
        Assert.Equal(strict, Strict(segments, Segments(path)));
    }

    /// <summary>Ein kleines Dokument für die Gegenproben: Liste, Einzelnes, uuid-Liste, 204, Datei, Pflichtparameter, Parameter am Pfad.</summary>
    private const string SmallDocument = """
        {"paths":{
          "/api/v1/items":{
            "get":{"responses":{"200":{"content":{"application/json":{"schema":{"type":"array","items":{"$ref":"#/components/schemas/ItemDto"}}}}}}},
            "post":{"responses":{"201":{"content":{"application/json":{"schema":{"$ref":"#/components/schemas/ItemDto"}}}}}}},
          "/api/v1/items/{id}":{
            "get":{"responses":{"200":{"content":{"application/json":{"schema":{"$ref":"#/components/schemas/ItemDto"}}}}}},
            "delete":{"responses":{"204":{"description":"leer"}}}},
          "/api/v1/items/{id}/pdf":{"get":{"responses":{"200":{"content":{"application/pdf":{"schema":{"type":"string","format":"binary"}}}}}}},
          "/api/v1/items/{id}/export":{"post":{"responses":{"200":{"content":{"application/octet-stream":{"schema":{"type":"string","format":"binary"}}}}}}},
          "/api/v1/ids":{"get":{"responses":{"200":{"content":{"application/json":{"schema":{"type":"array","items":{"type":"string","format":"uuid"}}}}}}}},
          "/api/v1/appointments":{"post":{"responses":{"201":{"content":{"application/json":{"schema":{"$ref":"#/components/schemas/AppointmentDto"}}}}}}},
          "/api/v1/report":{"get":{
            "parameters":[{"name":"from","in":"query","required":true},{"name":"until","in":"query"}],
            "responses":{"200":{"content":{"application/json":{"schema":{"$ref":"#/components/schemas/ReportDto"}}}}}}},
          "/api/v1/things":{
            "parameters":[{"name":"since","in":"query"}],
            "get":{"responses":{"200":{"content":{"application/json":{"schema":{"$ref":"#/components/schemas/ThingDto"}}}}}}}
        }}
        """;

    [Theory]
    // falsches T, T bei Array, Liste von Text bei uuid, <X> bei 204, <object> bei Rumpf
    [InlineData("_api.GetAsync<ThingDto>(\"api/items\")", "liefert List<ItemDto>, der Aufruf liest <ThingDto>")]
    [InlineData("_api.GetAsync<ItemDto>(\"api/items\")", "liefert List<ItemDto>, der Aufruf liest <ItemDto>")]
    [InlineData("_api.GetAsync<List<string>>(\"api/ids\")", "liefert List<Guid>, der Aufruf liest <List<string>>")]
    [InlineData("_api.DeleteAsync<ItemDto>($\"api/items/{id}\")", "liefert keinen JSON-Rumpf, der Aufruf liest <ItemDto>")]
    [InlineData("_api.GetAsync<object>($\"api/items/{id}\")", "liefert ItemDto, der Aufruf liest <object>")]
    [InlineData("_api.PostOrQueueAsync(\"api/items\", body, \"x\", preview)", "liefert ItemDto, der Aufruf liest <AppointmentDto>")]
    // Datei
    [InlineData("_api.GetBytesAsync($\"api/items/{id}\")", "liefert keine Datei")]
    [InlineData("_api.PostFileAsync($\"api/items/{id}/pdf\", content)", "gibt es nicht, nur GET")]
    // Typparameter der umgebenden Methode: nur die Hülle
    [InlineData("_api.GetAsync<T>(\"api/items\")", "liefert List<ItemDto>, der Aufruf liest keine Liste")]
    [InlineData("_api.GetAsync<List<T>>($\"api/items/{id}\")", "liefert ItemDto, der Aufruf liest eine Liste")]
    // Query: Tippfehler, fehlender Pflichtparameter (auch im Zweig eines ?:), Aufruf ganz ohne Query
    [InlineData("_api.GetAsync<ReportDto>(\"api/report?frm=1&from=2\")", "Query-Parameter „frm“ gibt es nicht, nur from, until")]
    [InlineData("_api.GetAsync<ReportDto>(\"api/report?until=1\")", "Pflichtparameter from fehlt")]
    [InlineData("_api.GetAsync<ReportDto>(flag ? \"api/report?from=1\" : \"api/report?until=1\")", "Pflichtparameter from fehlt")]
    [InlineData("_api.GetAsync<ReportDto>(\"api/report\")", "Pflichtparameter from fehlt")]
    [InlineData("_api.GetAsync<ThingDto>(\"api/things?sinse=1\")", "Query-Parameter „sinse“ gibt es nicht, nur since")]
    public void Meldet_Typ_Datei_und_Query_Fehler(string call, string problem)
    {
        var report = CheckSmall($"class A {{ async Task M<T>() {{ await {call}; }} }}");

        Assert.Contains(problem, Assert.Single(report.Problems), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("_api.GetAsync<List<ItemDto>>(\"api/items\")")]
    [InlineData("_api.GetAsync<IReadOnlyList<ItemDto>>(\"api/items\")")]
    [InlineData("_api.GetAsync<ItemDto[]>(\"api/items\")")]
    [InlineData("_api.GetAsync<ItemDto?>($\"api/items/{id}\")")]
    [InlineData("_api.GetAsync<AispaStudio.Contracts.ItemDto>($\"api/items/{id}\")")]
    [InlineData("_api.GetAsync<IReadOnlyList<Guid>>(\"api/ids\")")]
    [InlineData("_api.DeleteAsync<object>($\"api/items/{id}\")")]
    [InlineData("_api.PostAsync<ItemDto>(\"api/items\", body)")]
    [InlineData("_api.PostOrQueueAsync(\"api/appointments\", body, \"x\", preview)")]
    [InlineData("_api.GetBytesAsync($\"api/items/{id}/pdf\")")]
    [InlineData("_api.PostFileAsync($\"api/items/{id}/export\", content)")]
    [InlineData("_api.GetAsync<List<T>>(\"api/items\")")]
    [InlineData("_api.GetAsync<T>($\"api/items/{id}\")")]
    [InlineData("_api.GetAsync<ReportDto>(\"api/report?from=1&until=2\")")]
    [InlineData("_api.GetAsync<ThingDto>(\"api/things?since=1\")")]
    [InlineData("_api.GetAsync<ThingDto>($\"api/things{query}\")")]
    [InlineData("_api.GetAsync<ThingDto>($\"api/things?{query}\")")]
    public void Lasst_passende_Aufrufe_durch(string call)
    {
        var report = CheckSmall($"class A {{ async Task M<T>() {{ await {call}; }} }}");

        Assert.Empty(report.Problems);
    }

    [Theory]
    [InlineData("_api.GetAsync<ReportDto>($\"api/report?{query}\")", 1)]
    [InlineData("_api.GetAsync<ReportDto>($\"api/report?until=1&{query}\")", 1)]
    [InlineData("_api.GetAsync<ReportDto>($\"api/report{query}\")", 1)]
    [InlineData("_api.GetAsync<ReportDto>($\"api/report?from={a}&{query}\")", 0)]
    public void Zahlt_einen_unbekannten_Query_Teil_bei_Pflichtparameter(string call, int opaque)
    {
        var report = CheckSmall($"class A {{ async Task M() {{ await {call}; }} }}");

        Assert.Empty(report.Problems);
        Assert.Equal(opaque, report.OpaqueRequired);
    }

    [Fact]
    public void Wertet_string_Create_in_der_Query_aus()
    {
        var report = CheckSmall("class A { async Task M() { var q = string.Create(Culture, $\"frm={x:yyyy}&from={y}\"); await _api.GetAsync<ReportDto>($\"api/report?{q}\"); } }");

        Assert.Contains("Query-Parameter „frm“", Assert.Single(report.Problems), StringComparison.Ordinal);
    }

    private static CallReport CheckSmall(string source) =>
        CheckCalls(new Sources([("A.cs", source)]), Operations(SmallDocument), new Dictionary<string, CallException>());

    /// <summary>
    /// Eine Methode einer Operation des Dokuments: <see cref="Json"/> ist die Form der 2xx-Antwort mit JSON-Schema (Name, <c>List&lt;Name&gt;</c>, <c>Guid</c>,
    /// <c>List&lt;Guid&gt;</c> oder <c>JSON</c> für alles andere), <see cref="NonJson"/> sagt, dass eine 2xx-Antwort etwas anderes liefert (Datei, Text).
    /// </summary>
    private sealed record Op(string? Json, bool NonJson, IReadOnlySet<string> Query, IReadOnlySet<string> Required);

    private sealed record Operation(string[] Segments, Dictionary<string, Op> Methods);

    private static List<Operation> Operations(string document)
    {
        using var json = JsonDocument.Parse(document);
        string[] verbs = ["get", "post", "put", "patch", "delete"];
        return [.. json.RootElement.GetProperty("paths").EnumerateObject()
            .Select(p => new Operation(p.Name.Trim('/').Split('/'),
                p.Value.EnumerateObject().Where(o => verbs.Contains(o.Name)).ToDictionary(o => o.Name, o => OperationOf(p.Value, o.Value), StringComparer.Ordinal)))];
    }

    private static Op OperationOf(JsonElement pathItem, JsonElement operation)
    {
        var responses = operation.GetProperty("responses").EnumerateObject().Where(r => r.Name.StartsWith('2')).ToList();
        string? shape = null;
        var nonJson = false;
        foreach (var content in responses.Where(r => r.Value.TryGetProperty("content", out _)).Select(r => r.Value.GetProperty("content")))
        {
            if (content.TryGetProperty("application/json", out var media) && media.TryGetProperty("schema", out var schema))
            {
                shape ??= Shape(schema);
            }
            else
            {
                nonJson = true;
            }
        }

        var parameters = (pathItem.TryGetProperty("parameters", out var shared) ? shared.EnumerateArray() : Enumerable.Empty<JsonElement>())
            .Concat(operation.TryGetProperty("parameters", out var own) ? own.EnumerateArray() : Enumerable.Empty<JsonElement>())
            .Where(p => p.GetProperty("in").GetString() == "query")
            .ToList();
        return new(
            shape,
            nonJson,
            parameters.Select(p => p.GetProperty("name").GetString()!).ToHashSet(StringComparer.Ordinal),
            parameters.Where(p => p.TryGetProperty("required", out var required) && required.GetBoolean()).Select(p => p.GetProperty("name").GetString()!).ToHashSet(StringComparer.Ordinal));
    }

    /// <summary>Name des Schemas, <c>List&lt;…&gt;</c> für eine Liste, <c>Guid</c> für <c>uuid</c>; alles andere ist <c>JSON</c>.</summary>
    private static string Shape(JsonElement schema)
    {
        if (schema.TryGetProperty("$ref", out var reference))
        {
            return reference.GetString()!.Split('/')[^1];
        }

        if (schema.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String)
        {
            if (type.GetString() == "array" && schema.TryGetProperty("items", out var items))
            {
                return $"List<{Shape(items)}>";
            }

            if (type.GetString() == "string" && schema.TryGetProperty("format", out var format) && format.GetString() == "uuid")
            {
                return "Guid";
            }
        }

        return "JSON";
    }

    private static string Shown(string path) => path.Replace(Hole.ToString(), "{…}", StringComparison.Ordinal);

    /// <summary>Ersetzt das letzte Loch im Pfadteil (vor der Query) durch einen bekannten Wert.</summary>
    private static string Fill(string path, string value)
    {
        var end = path.IndexOf('?', StringComparison.Ordinal) is var q and >= 0 ? q : path.Length;
        var index = path.LastIndexOf(Hole, end - 1);
        return index < 0 ? path : path[..index] + value + path[(index + 1)..];
    }

    /// <summary>
    /// Segmente, wie die App sie sendet: Query weg, Version wie in <c>HttpApiClient</c>. Ein interpolierter Rest direkt hinter einem Wort am Ende
    /// (<c>api/customers{query}</c>) gilt als Query, ein endender Schrägstrich als folgender Pfadteil.
    /// </summary>
    private static string[] Segments(string path)
    {
        path = path.Split('?')[0];
        if (path.EndsWith('/'))
        {
            path += Hole;
        }

        if (!UnversionedPrefixes.Any(p => path.StartsWith(p, StringComparison.Ordinal)))
        {
            path = "api/v1/" + path["api/".Length..];
        }

        var segments = path.Split('/');
        var last = segments[^1];
        if (last.Length > 1 && last.EndsWith(Hole) && last.TrimEnd(Hole).Length > 0 && !last.TrimEnd(Hole).Contains(Hole))
        {
            segments[^1] = last.TrimEnd(Hole);
        }

        return segments;
    }

    /// <summary>Großzügig: ein Segment mit Loch passt auf jedes dokumentierte Segment (Id, aber auch eine Aktion wie <c>{decision}</c>).</summary>
    private static bool Matches(string[] documented, string[] sent) =>
        documented.Length == sent.Length
        && documented.Zip(sent).All(p => p.First.StartsWith('{') || p.Second.Contains(Hole) || string.Equals(p.First, p.Second, StringComparison.Ordinal));

    /// <summary>Streng: ein Segment mit Loch passt nur auf einen Pfadparameter; ein festes Segment muss gleich sein oder auf einen Parameter fallen.</summary>
    private static bool Strict(string[] documented, string[] sent) =>
        documented.Length == sent.Length
        && documented.Zip(sent).All(p => p.First.Contains('{') || (!p.Second.Contains(Hole) && string.Equals(p.First, p.Second, StringComparison.Ordinal)));
}
