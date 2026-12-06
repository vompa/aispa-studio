using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Jeder API-Pfad, den die Windows-App als Text nennt, steht im OpenAPI-Dokument; bei einem erkennbaren HTTP-Aufruf auch mit dieser Methode
/// (ADR 0113, Punkt 2). Ohne Server und ohne Datenbank: gelesen werden die Quelltexte der App und <c>web/openapi/aispa-api.json</c>.
/// </summary>
public sealed partial class DesktopApiPathTests
{
    /// <summary>Pfade, die der Test nicht prüfen kann. Die Liste darf nur kürzer werden; ein Eintrag ohne Fundstelle schlägt fehl.</summary>
    private static readonly Dictionary<string, string> Exceptions = new(StringComparer.Ordinal)
    {
        ["api/auth/dev/accounts"] = "Testkonten nur in Development, mit ExcludeFromDescription nicht im Dokument",
        ["api/pos/locations"] = "Präfix eines Offline-Stands (Services/Offline.cs), kein eigener Endpunkt",
        ["api/"] = "Präfix beim Normalisieren der Offline-Schlüssel (Services/Offline.cs)",
        ["api/v1/"] = "Präfix beim Normalisieren der Offline-Schlüssel (Services/Offline.cs)",
    };

    /// <summary>Aufrufe, deren HTTP-Methode feststeht. Andere Fundstellen (Offline-Schlüssel, eigene Hilfsmethoden) prüft der Test nur auf den Pfad.</summary>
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

    /// <summary>Platzhalter für einen interpolierten Teil des Pfads; passt auf jedes Segment.</summary>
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

    [Fact]
    public void Jeder_Pfad_der_Windows_App_steht_im_OpenAPI_Dokument()
    {
        var root = RepositoryRoot();
        var operations = Operations(Path.Combine(root, "web", "openapi", "aispa-api.json"));
        var desktop = Path.Combine(root, "src", "AispaStudio.Desktop");
        var checkedPaths = 0;
        var problems = new List<string>();
        var usedExceptions = new HashSet<string>(StringComparer.Ordinal);

        foreach (var file in Directory.EnumerateFiles(desktop, "*.cs", SearchOption.AllDirectories)
                     .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                         && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)))
        {
            var source = File.ReadAllText(file);
            foreach (var literal in ApiLiterals(source))
            {
                var where = $"{Path.GetRelativePath(root, file).Replace('\\', '/')}:{literal.Line}";
                var text = literal.Path.Replace(Hole.ToString(), "{…}", StringComparison.Ordinal);
                if (Exceptions.ContainsKey(literal.Path))
                {
                    usedExceptions.Add(literal.Path);
                    continue;
                }

                var segments = Segments(literal.Path);
                var methods = operations.Where(o => Matches(o.Segments, segments)).SelectMany(o => o.Methods).ToHashSet(StringComparer.Ordinal);
                checkedPaths++;
                if (methods.Count == 0)
                {
                    problems.Add($"{where}: {text} steht nicht im OpenAPI-Dokument");
                }
                else if (literal.Call is { } call && Methods.TryGetValue(call, out var method) && !methods.Contains(method))
                {
                    problems.Add($"{where}: {method.ToUpperInvariant()} {text} gibt es nicht, nur {string.Join(", ", methods.Order().Select(m => m.ToUpperInvariant()))}");
                }
            }
        }

        Assert.True(checkedPaths > 500, $"Nur {checkedPaths} Pfade gefunden; liest der Test die richtigen Dateien?");
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
        var unused = Exceptions.Keys.Where(k => !usedExceptions.Contains(k)).ToList();
        Assert.True(unused.Count == 0, $"Ausnahmen ohne Fundstelle, bitte aus der Liste nehmen: {string.Join(", ", unused)}");
    }

    [Theory]
    [InlineData("await api.GetAsync<X>(\"api/customers\")", "api/customers", "GetAsync")]
    [InlineData("api.PostAsync<X>($\"api/appointments/{a.Id}/move\", body)", "api/appointments/\0/move", "PostAsync")]
    [InlineData("api.GetAsync<X>($\"api/days/{day:yyyy-MM-dd}?locationId={id}\")", "api/days/\0?locationId=\0", "GetAsync")]
    [InlineData("api.GetAsync<X>($\"api/x/{(flag ? \"a\" : \"b\")}/y\")", "api/x/\0/y", "GetAsync")]
    [InlineData("Read($\"api/a/{{b}}\")", "api/a/{b}", "Read")]
    public void Liest_Pfade_aus_dem_Quelltext(string source, string path, string call)
    {
        var literal = Assert.Single(ApiLiterals(source));

        Assert.Equal(path, literal.Path);
        Assert.Equal(call, literal.Call);
    }

    [Theory]
    [InlineData("api/customers/\0", "/api/v1/customers/{id}", true)]
    [InlineData("api/customers/\0?page=\0", "/api/v1/customers/{id}", true)]
    [InlineData("api/customers?page=1", "/api/v1/customers", true)]
    [InlineData("api/customers\0", "/api/v1/customers", true)]
    [InlineData("api/absence-requests/\0/\0", "/api/v1/absence-requests/{id}/approve", true)]
    [InlineData("api/online/catalog", "/api/online/catalog", true)]
    [InlineData("api/customer", "/api/v1/customers", false)]
    [InlineData("api/customers/\0/notes", "/api/v1/customers/{id}", false)]
    public void Vergleicht_Pfade_wie_die_App_sie_sendet(string path, string documented, bool expected)
    {
        Assert.Equal(expected, Matches(documented.Trim('/').Split('/'), Segments(path)));
    }

    private sealed record Operation(string[] Segments, HashSet<string> Methods);

    private sealed record ApiLiteral(string Path, string? Call, int Line);

    private static List<Operation> Operations(string document)
    {
        using var json = JsonDocument.Parse(File.ReadAllText(document));
        string[] verbs = ["get", "post", "put", "patch", "delete"];
        return [.. json.RootElement.GetProperty("paths").EnumerateObject()
            .Select(p => new Operation(p.Name.Trim('/').Split('/'),
                p.Value.EnumerateObject().Select(o => o.Name).Where(verbs.Contains).ToHashSet(StringComparer.Ordinal)))];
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

    /// <summary>Ein Segment mit interpoliertem Teil passt auf jedes dokumentierte Segment (Id, aber auch eine Aktion wie <c>{decision}</c>).</summary>
    private static bool Matches(string[] documented, string[] sent) =>
        documented.Length == sent.Length
        && documented.Zip(sent).All(p => p.First.StartsWith('{') || p.Second.Contains(Hole) || string.Equals(p.First, p.Second, StringComparison.Ordinal));

    /// <summary>
    /// Alle Zeichenketten, die mit <c>api/</c> beginnen, auch interpolierte. Ein Loch <c>{…}</c> wird zu <see cref="Hole"/>, <c>{{</c> zu <c>{</c>.
    /// Dazu der Name der Methode, die die Zeichenkette als erstes Argument bekommt.
    /// </summary>
    private static IEnumerable<ApiLiteral> ApiLiterals(string source)
    {
        var index = 0;
        while ((index = source.IndexOf("\"api/", index, StringComparison.Ordinal)) >= 0)
        {
            var interpolated = index > 0 && source[index - 1] == '$';
            var start = interpolated ? index - 1 : index;
            var text = new StringBuilder();
            var depth = 0;
            var i = index + 1;
            while (i < source.Length)
            {
                var c = source[i];
                if (interpolated && depth == 0 && (c == '{' || c == '}') && i + 1 < source.Length && source[i + 1] == c)
                {
                    text.Append(c);
                    i += 2;
                    continue;
                }

                if (interpolated && c == '{')
                {
                    if (depth++ == 0)
                    {
                        text.Append(Hole);
                    }

                    i++;
                    continue;
                }

                if (interpolated && depth > 0)
                {
                    if (c == '}')
                    {
                        depth--;
                    }
                    else if (c == '"')
                    {
                        // Zeichenkette innerhalb eines Lochs überspringen.
                        i++;
                        while (i < source.Length && source[i] != '"')
                        {
                            i += source[i] == '\\' ? 2 : 1;
                        }
                    }

                    i++;
                    continue;
                }

                if (c == '\\')
                {
                    text.Append(source, i, Math.Min(2, source.Length - i));
                    i += 2;
                    continue;
                }

                if (c == '"')
                {
                    break;
                }

                text.Append(c);
                i++;
            }

            var before = source[Math.Max(0, start - 120)..start];
            var call = CallBefore().Match(before) is { Success: true } m ? m.Groups[1].Value : null;
            var line = 1 + source.AsSpan(0, index).Count('\n');
            // Mehrere Löcher hintereinander sind ein Pfadteil.
            yield return new(CollapsedHoles().Replace(text.ToString(), Hole.ToString()), call, line);
            index = i + 1;
        }
    }

    [GeneratedRegex(@"(\w+)\s*(?:<[^()]*>)?\s*\(\s*$")]
    private static partial Regex CallBefore();

    [GeneratedRegex("\0+")]
    private static partial Regex CollapsedHoles();
}
