using System.Text.Json;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Jeder API-Pfad, den die Windows-App oder ihr Client als Text nennt, steht im OpenAPI-Dokument; jeder Aufruf trifft Pfad und Methode (ADR 0113, Punkt 2).
/// Ohne Server und ohne Datenbank: gelesen werden die Quelltexte von <c>src/AispaStudio.Desktop</c> und <c>src/AispaStudio.Client</c> als Syntaxbaum
/// und <c>web/openapi/aispa-api.json</c>.
/// </summary>
public sealed partial class DesktopApiPathTests
{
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
    };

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
        return (new Sources(files), Operations(Path.Combine(root, "web", "openapi", "aispa-api.json")));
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
    /// Streng: jeder Aufruf mit allen Pfaden, die er senden kann, trifft eine Operation mit seiner Methode. Ein Loch passt dabei nur auf einen
    /// Pfadparameter, nicht auf ein festes Segment (eine Aktion wie <c>approve</c> muss als Wert bekannt sein). Liest der Aufruf <c>&lt;object&gt;</c>,
    /// obwohl die Operation ein JSON-Schema liefert, ist das ein Fehler: der Typ steht dann in <c>AispaStudio.Contracts</c>.
    /// </summary>
    [Fact]
    public void Jeder_Aufruf_der_Windows_App_trifft_Pfad_und_Methode()
    {
        var (sources, operations) = App.Value;
        var problems = new List<string>();
        var usedExceptions = new HashSet<string>(StringComparer.Ordinal);
        var resolvedComposed = 0;
        var checkedCalls = 0;

        foreach (var call in sources.Calls())
        {
            var where = $"{call.File}:{call.Line}";
            var paths = call.Paths;
            if (CallExceptions.TryGetValue(call.Key, out var exception))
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
            else if (call.Composed)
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

                var matching = strict.Where(o => o.Methods.ContainsKey(method)).ToList();
                if (matching.Count == 0)
                {
                    var known = strict.SelectMany(o => o.Methods.Keys).Distinct().Order().Select(m => m.ToUpperInvariant());
                    problems.Add($"{where}: {method.ToUpperInvariant()} {Shown(path)} gibt es nicht, nur {string.Join(", ", known)}");
                }
                else if (call.TypeArgument == "object" && matching.Select(o => o.Methods[method]).FirstOrDefault(s => s is not null) is { } schema)
                {
                    problems.Add($"{where}: {method.ToUpperInvariant()} {Shown(path)} liefert {schema}, der Aufruf liest <object>");
                }
            }
        }

        Assert.True(checkedCalls > 500, $"Nur {checkedCalls} Aufrufe geprüft; liest der Test die richtigen Dateien?");
        Assert.True(resolvedComposed >= 95, $"Nur {resolvedComposed} zusammengesetzte Pfade aufgelöst; erwartet mindestens 95");
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
        var unused = CallExceptions.Keys.Where(k => !usedExceptions.Contains(k)).ToList();
        Assert.True(unused.Count == 0, $"Ausnahmen ohne Fundstelle, bitte aus der Liste nehmen: {string.Join(", ", unused)}");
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

    /// <summary>Eine Operation des Dokuments: Methode und, wenn eine 2xx-Antwort JSON mit Schema liefert, dessen Name.</summary>
    private sealed record Operation(string[] Segments, Dictionary<string, string?> Methods);

    private static List<Operation> Operations(string document)
    {
        using var json = JsonDocument.Parse(File.ReadAllText(document));
        string[] verbs = ["get", "post", "put", "patch", "delete"];
        return [.. json.RootElement.GetProperty("paths").EnumerateObject()
            .Select(p => new Operation(p.Name.Trim('/').Split('/'),
                p.Value.EnumerateObject().Where(o => verbs.Contains(o.Name)).ToDictionary(o => o.Name, o => JsonSchema(o.Value), StringComparer.Ordinal)))];
    }

    private static string? JsonSchema(JsonElement operation) =>
        operation.GetProperty("responses").EnumerateObject()
            .Where(r => r.Name.StartsWith('2') && r.Value.TryGetProperty("content", out _))
            .Select(r => r.Value.GetProperty("content"))
            .Where(c => c.TryGetProperty("application/json", out var media) && media.TryGetProperty("schema", out _))
            .Select(c => c.GetProperty("application/json").GetProperty("schema") is var schema && schema.TryGetProperty("$ref", out var reference)
                ? reference.GetString()!.Split('/')[^1]
                : "JSON")
            .FirstOrDefault();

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
