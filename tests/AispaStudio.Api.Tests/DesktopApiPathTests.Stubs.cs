using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using IoPath = global::System.IO.Path;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Die Stub-Routen der Desktop-Tests (<c>"GET /api/…"</c> für <c>StubApi</c>) stehen im OpenAPI-Dokument: Pfad und Methode, Query nur mit bekannten Namen.
/// Ohne diese Prüfung testet ein Desktop-Test gegen eine Route, die es in der API nicht gibt, und bleibt trotzdem grün.
/// </summary>
public sealed partial class DesktopApiPathTests
{
    /// <summary>
    /// Stub-Routen, die der Test nicht gegen das Dokument prüft, Schlüssel „Datei: Route“. Die Liste darf nur kürzer werden; ein Eintrag ohne Fundstelle
    /// schlägt fehl. Die Routen der Anmeldung nur in Development stehen in <see cref="Exceptions"/>.
    /// </summary>
    private static readonly Dictionary<string, string> StubExceptions = new(StringComparer.Ordinal)
    {
        ["PosVoucherListTests.cs: GET /api/x/pdf"] = "bewusst eine Route, die es nicht gibt: der Test prüft die Fehlermeldung bei einer Antwort 404",
    };

    /// <summary>Stub-Routen mit einem Pfadanfang, den der Test nicht kennt (<c>$"GET {Base}/x"</c>); er kann sie nicht prüfen. Nur sinkend.</summary>
    private const int OpaqueStubRoutes = 0;

    /// <summary>Eine Route einer Attrappe: <see cref="Prefix"/>, wenn der Text nur der Anfang einer Route ist (<c>StartsWith</c>, <c>IndexOf</c>, endender Schrägstrich).</summary>
    private sealed record StubRoute(string File, int Line, string Method, string Path, bool Prefix)
    {
        public string Key => $"{IoPath.GetFileName(File)}: {Method.ToUpperInvariant()} /{Path}";
    }

    private static readonly Lazy<Sources> StubSources = new(() =>
    {
        var root = RepositoryRoot();
        var files = Directory.EnumerateFiles(Path.Combine(root, "tests", "AispaStudio.Desktop.Tests"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Select(f => (Path.GetRelativePath(root, f).Replace('\\', '/'), File.ReadAllText(f)));
        return new Sources(files);
    });

    [Fact]
    public void Jede_Stub_Route_der_Desktop_Tests_steht_im_OpenAPI_Dokument()
    {
        var operations = App.Value.Operations;
        var report = CheckStubs(StubSources.Value, operations, StubExceptions);

        Assert.True(report.Checked > 2500, $"Nur {report.Checked} Stub-Routen gefunden; liest der Test die richtigen Dateien?");
        Assert.True(report.Problems.Count == 0, string.Join(Environment.NewLine, report.Problems));
        var unused = StubExceptions.Keys.Where(k => !report.UsedExceptions.Contains(k)).ToList();
        Assert.True(unused.Count == 0, $"Ausnahmen ohne Fundstelle, bitte aus der Liste nehmen: {string.Join(", ", unused)}");
        Assert.True(
            report.Opaque == OpaqueStubRoutes,
            $"{report.Opaque} Stub-Routen mit unbekanntem Pfadanfang, erwartet {OpaqueStubRoutes}: "
            + $"{(report.Opaque > OpaqueStubRoutes ? "den Anfang auflösbar machen" : $"{nameof(OpaqueStubRoutes)} senken")}{Environment.NewLine}{string.Join(Environment.NewLine, report.OpaqueSites.Take(100))}");
    }

    private sealed record StubReport(List<string> Problems, HashSet<string> UsedExceptions, int Checked, List<string> OpaqueSites)
    {
        public int Opaque => OpaqueSites.Count;
    }

    private static StubReport CheckStubs(Sources sources, List<Operation> operations, Dictionary<string, string> exceptions)
    {
        var problems = new List<string>();
        var used = new HashSet<string>(StringComparer.Ordinal);
        var checkedRoutes = 0;
        var opaque = new List<string>();
        foreach (var route in sources.Routes())
        {
            var where = $"{route.File}:{route.Line}";
            if (route.Path.Length == 0)
            {
                opaque.Add($"{where}: {route.Method.ToUpperInvariant()}");
                continue;
            }

            if (exceptions.ContainsKey(route.Key))
            {
                used.Add(route.Key);
                continue;
            }

            var withoutQuery = route.Path.Split('?')[0];
            if (Exceptions.ContainsKey(withoutQuery))
            {
                used.Add(withoutQuery);
                continue;
            }

            checkedRoutes++;
            var shown = $"{route.Method.ToUpperInvariant()} /{Shown(route.Path)}{(route.Prefix ? "…" : string.Empty)}";
            var candidates = (route.Prefix ? PrefixOperations(operations, route.Path) : operations.Where(o => Strict(o.Segments, Segments(route.Path)))).ToList();
            if (candidates.Count == 0)
            {
                problems.Add($"{where}: {shown} steht nicht im OpenAPI-Dokument");
                continue;
            }

            var matching = candidates.Where(o => o.Methods.ContainsKey(route.Method)).OrderBy(o => o.Segments.Count(s => s.Contains('{'))).ToList();
            if (matching.Count == 0)
            {
                var known = candidates.SelectMany(o => o.Methods.Keys).Distinct().Order().Select(m => m.ToUpperInvariant());
                problems.Add($"{where}: {shown} gibt es nicht, nur {string.Join(", ", known)}");
                continue;
            }

            // Eine Route, die nur einen Anfang nennt, hat keine vollständige Query; sonst gelten nur die Namen.
            var allowed = matching.SelectMany(o => o.Methods[route.Method].Query).ToHashSet(StringComparer.Ordinal);
            foreach (var name in QueryOf(route.Path).Names.Where(n => !allowed.Contains(n)).Distinct())
            {
                problems.Add($"{where}: {shown}: Query-Parameter „{name}“ gibt es nicht, nur {Listed(allowed)}");
            }
        }

        return new(problems, used, checkedRoutes, opaque);
    }

    /// <summary>Operationen, deren Pfad mit den Segmenten der Route anfängt; das letzte Segment darf nur der Anfang eines Segments sein (<c>api/appointments/x</c> trifft <c>…/xyz</c>).</summary>
    private static IEnumerable<Operation> PrefixOperations(List<Operation> operations, string path)
    {
        var segments = Segments(path.Split('?')[0]);
        // Ein endender Schrägstrich ist ein Loch; als Anfang bedeutet er nur „es folgt etwas“.
        var whole = segments[..^1];
        var last = path.EndsWith('/') ? null : segments[^1];
        return operations.Where(o => o.Segments.Length >= whole.Length + (last is null ? 0 : 1)
            && whole.Zip(o.Segments).All(p => p.Second.Contains('{') || (!p.First.Contains(Hole) && string.Equals(p.First, p.Second, StringComparison.Ordinal)))
            && (last is null || o.Segments[whole.Length].Contains('{') || o.Segments[whole.Length].StartsWith(last.TrimEnd(Hole), StringComparison.Ordinal)));
    }

    private static List<StubRoute> StubRoutesOf(string source) => [.. new Sources([("A.cs", source)]).Routes()];

    [Theory]
    [InlineData("Add(\"GET /api/itemz\", r)", "GET /api/itemz steht nicht im OpenAPI-Dokument")]
    [InlineData("Add(\"PUT /api/items\", r)", "PUT /api/items gibt es nicht, nur GET, POST")]
    [InlineData("Add(\"DELETE /api/items/x/pdf\", r)", "DELETE /api/items/x/pdf gibt es nicht, nur GET")]
    [InlineData("Add(\"GET /api/report?frm=1\", r)", "Query-Parameter „frm“ gibt es nicht, nur from, until")]
    [InlineData("Add($\"POST /api/items/{id}/zip\", r)", "steht nicht im OpenAPI-Dokument")]
    [InlineData("if (route.StartsWith(\"GET /api/nothing/\", StringComparison.Ordinal)) { }", "GET /api/nothing/… steht nicht im OpenAPI-Dokument")]
    [InlineData("if (route.StartsWith(\"PUT /api/items\", StringComparison.Ordinal)) { }", "PUT /api/items… gibt es nicht, nur DELETE, GET, POST")]
    public void Meldet_falsche_Stub_Routen(string source, string problem)
    {
        var report = CheckStubs(new Sources([("A.cs", $"class A {{ void M() {{ {source}; }} }}")]), Operations(SmallDocument), []);

        Assert.Contains(problem, Assert.Single(report.Problems), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Add(\"GET /api/items\", r)")]
    [InlineData("Add($\"GET /api/items/{id}\", r)")]
    [InlineData("Add(\"POST /api/items\", r)")]
    [InlineData("Add(\"GET /api/report?from=2026-01-01\", r)")]
    [InlineData("Add(\"GET /api/items/x/pdf\", r)")]
    [InlineData("Add(\"GET /api/v1/items\", r)")]
    [InlineData("Add(\"GET localhost:5173/index.html\", r)")]
    [InlineData("Add(\"GET /anmelden/\", r)")]
    [InlineData("Add(\"GET /\", r)")]
    [InlineData("Add(\"GET /api/items/\", r)")]
    [InlineData("Add(\"GET /api/items/x/\", r)")]
    [InlineData("if (route.StartsWith(\"GET /api/ite\", StringComparison.Ordinal)) { }")]
    [InlineData("if (route.IndexOf(\"GET /api/items\", StringComparison.Ordinal) > 0) { }")]
    [InlineData("Add(string.Create(Culture, $\"GET /api/report?from={from:yyyy-MM-dd}&until={until:yyyy-MM-dd}\"), r)")]
    public void Lasst_richtige_Stub_Routen_durch(string source)
    {
        var report = CheckStubs(new Sources([("A.cs", $"class A {{ void M() {{ {source}; }} }}")]), Operations(SmallDocument), []);

        Assert.Empty(report.Problems);
    }

    [Fact]
    public void Loest_Konstanten_in_Stub_Routen_auf_und_zaehlt_den_Rest()
    {
        var known = StubRoutesOf("class A { const string Base = \"/api/items\"; void M() { Add($\"GET {Base}/x\", r); } }");
        var unknown = StubRoutesOf("class A { void M() { Add($\"GET {Base}/x\", r); } }");

        Assert.Equal("api/items/x", Assert.Single(known).Path);
        Assert.Equal(string.Empty, Assert.Single(unknown).Path);
    }

    [Fact]
    public void Nimmt_Ausnahmen_mit_Fundstelle_aus_und_meldet_unbenutzte()
    {
        var report = CheckStubs(
            new Sources([("A.cs", "class A { void M() { Add(\"GET /api/gone\", r); } }")]),
            Operations(SmallDocument),
            new() { ["A.cs: GET /api/gone"] = "bewusst" });

        Assert.Empty(report.Problems);
        Assert.Contains("A.cs: GET /api/gone", report.UsedExceptions);
    }

    private sealed partial class Sources
    {
        private static readonly string[] HttpMethods = ["GET", "POST", "PUT", "PATCH", "DELETE"];

        /// <summary>
        /// Jede Zeichenkette <c>"METHODE /api/…"</c>, auch interpolierte, deren Anfang über <see cref="Eval"/> aufgelöst wird (Konstanten, <c>string.Create</c>).
        /// Routen auf andere Hosts (<c>GET localhost:5173/…</c>) und alles, was nicht unter <c>/api/</c> liegt, sind keine Routen der API. Ein Pfad, der mit einem
        /// unbekannten Teil beginnt, kommt mit leerem Pfad zurück.
        /// </summary>
        public IEnumerable<StubRoute> Routes()
        {
            foreach (var (tree, file) in _trees)
            {
                foreach (var node in tree.GetRoot().DescendantNodes())
                {
                    if (node is not (LiteralExpressionSyntax or InterpolatedStringExpressionSyntax) || !StartsWithMethod(node))
                    {
                        continue;
                    }

                    var values = Eval((ExpressionSyntax)node, Scope.Empty, 0) ?? [node is InterpolatedStringExpressionSyntax interpolated ? Template(interpolated) : string.Empty];
                    var prefix = node.Parent is ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax call } }
                        && Called(call) is "StartsWith" or "IndexOf";
                    foreach (var value in values.Distinct(StringComparer.Ordinal))
                    {
                        var space = value.IndexOf(' ', StringComparison.Ordinal);
                        if (space < 0 || !HttpMethods.Contains(value[..space]))
                        {
                            continue;
                        }

                        var rest = CollapsedHoles().Replace(value[(space + 1)..], Hole.ToString());
                        if (rest.StartsWith(Hole))
                        {
                            // „GET {Address.Authority}/api/…“ ist eine Route für einen Host, nicht für die API.
                            if (node is InterpolatedStringExpressionSyntax host && host.Contents.OfType<InterpolationSyntax>().FirstOrDefault() is { } first
                                && first.Expression.ToString().EndsWith("Authority", StringComparison.Ordinal))
                            {
                                continue;
                            }

                            yield return new(file, Line(node), value[..space].ToLowerInvariant(), string.Empty, false);
                            continue;
                        }

                        if (rest.StartsWith("/api/", StringComparison.Ordinal))
                        {
                            yield return new(file, Line(node), value[..space].ToLowerInvariant(), rest[1..], prefix || rest.EndsWith('/'));
                        }
                    }
                }
            }
        }

        /// <summary>Der Text beginnt (vor einer Auflösung) mit einer Methode und einem Leerzeichen oder mit einem Loch, das eine Methode sein kann.</summary>
        private static bool StartsWithMethod(SyntaxNode node)
        {
            var text = node switch
            {
                LiteralExpressionSyntax literal when literal.Token.Value is string value => value,
                InterpolatedStringExpressionSyntax interpolated => Template(interpolated),
                _ => string.Empty,
            };
            return HttpMethods.Any(m => text.StartsWith(m + " ", StringComparison.Ordinal));
        }
    }
}
