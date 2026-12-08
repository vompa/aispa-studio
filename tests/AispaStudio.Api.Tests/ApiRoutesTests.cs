using System.Text;
using System.Text.Json;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace AispaStudio.Api.Tests;

/// <summary>
/// <c>src/AispaStudio.Client/ApiRoutes.g.cs</c> ist aus <c>web/openapi/aispa-api.json</c> erzeugt und eingecheckt (ADR 0114); dieser Test erzeugt sie noch
/// einmal und vergleicht. Ohne Server, ohne Datenbank. Mit der Umgebungsvariablen <c>AISPA_ROUTEN_SCHREIBEN=1</c> schreibt der Test die Datei neu,
/// statt zu vergleichen. Der Erzeuger steht in <c>ApiRoutesTests.Generator.cs</c>.
/// </summary>
public sealed partial class ApiRoutesTests
{
    private const string WriteVariable = "AISPA_ROUTEN_SCHREIBEN";

    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "AispaStudio.slnx")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return directory.FullName;
    }

    private static string DocumentPath() => Path.Combine(Root(), "web", "openapi", "aispa-api.json");

    private static string RoutesPath() => Path.Combine(Root(), "src", "AispaStudio.Client", "ApiRoutes.g.cs");

    private static string GenerateFromRepository() => Generate(File.ReadAllText(DocumentPath()), typeof(AispaStudio.Contracts.AppointmentDto).Assembly);

    [Fact]
    public void ApiRoutes_g_cs_ist_aktuell()
    {
        var generated = GenerateFromRepository();
        if (Environment.GetEnvironmentVariable(WriteVariable) == "1")
        {
            File.WriteAllText(RoutesPath(), generated);
            return;
        }

        var current = File.Exists(RoutesPath()) ? File.ReadAllText(RoutesPath()).Replace("\r\n", "\n", StringComparison.Ordinal) : string.Empty;
        Assert.True(
            current == generated,
            "src/AispaStudio.Client/ApiRoutes.g.cs ist veraltet. Neu erzeugen: AISPA_ROUTEN_SCHREIBEN=1 tests/AispaStudio.Api.Tests/bin/Release/net10.0/AispaStudio.Api.Tests "
            + "-class AispaStudio.Api.Tests.ApiRoutesTests, danach die Datei zusammen mit aispa-api.json committen.");
    }

    /// <summary>
    /// Jede erzeugte Methode, als Syntaxbaum gelesen: ihre Vorlage mit den Namen der Parameter anstelle der Löcher und <c>/api/v1/</c> statt <c>api/</c>
    /// (außer bei <c>api/operator/</c>) ist wörtlich ein Pfad des Dokuments mit dieser Methode; es gibt je schreibender Operation genau eine; Formatangaben
    /// gibt es nur als <c>yyyy-MM-dd</c> bei <c>DateOnly</c>.
    /// </summary>
    [Fact]
    public void Jede_Route_entspricht_einer_schreibenden_Operation_des_Dokuments()
    {
        var document = File.ReadAllText(DocumentPath());
        var problems = Verify(File.ReadAllText(RoutesPath()), document, out var count, out var expected);

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
        Assert.Equal(expected, count);
        Assert.True(count > 300, $"Nur {count} Routen; liest der Test die richtige Datei?");
    }

    private static List<string> Verify(string source, string document, out int count, out int expected)
    {
        using var json = JsonDocument.Parse(document);
        var operations = json.RootElement.GetProperty("paths").EnumerateObject()
            .Where(p => p.Name.StartsWith("/api/v1/", StringComparison.Ordinal) || p.Name.StartsWith("/api/operator/", StringComparison.Ordinal))
            .SelectMany(p => p.Value.EnumerateObject().Where(o => WriteMethods.Split(' ').Contains(o.Name)).Select(o => $"{o.Name} {p.Name}"))
            .ToHashSet(StringComparer.Ordinal);
        expected = operations.Count;

        var problems = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var methods = CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().ToList();
        count = methods.Count;
        foreach (var method in methods)
        {
            var where = $"{method.Identifier.ValueText}";
            if (method.ExpressionBody?.Expression is not ImplicitObjectCreationExpressionSyntax { ArgumentList.Arguments: [{ Expression: MemberAccessExpressionSyntax verb }, { Expression: var path }] })
            {
                problems.Add($"{where}: keine Form „new(HttpMethod.X, Pfad)“");
                continue;
            }

            var parameters = method.ParameterList.Parameters.ToDictionary(p => p.Identifier.ValueText.TrimStart('@'), p => p.Type!.ToString(), StringComparer.Ordinal);
            var template = path switch
            {
                LiteralExpressionSyntax literal => literal.Token.ValueText,
                InterpolatedStringExpressionSyntax interpolated => Template(interpolated, parameters, problems, where),
                _ => null,
            };
            if (template is null)
            {
                problems.Add($"{where}: Pfad ist weder Text noch interpolierter Text");
                continue;
            }

            var documented = template.StartsWith("api/operator/", StringComparison.Ordinal) ? "/" + template : "/api/v1/" + template["api/".Length..];
            var key = $"{verb.Name.Identifier.ValueText.ToLowerInvariant()} {documented}";
            if (!operations.Contains(key))
            {
                problems.Add($"{where}: {key} steht nicht im Dokument");
            }
            else if (!seen.Add(key))
            {
                problems.Add($"{where}: {key} kommt zweimal vor");
            }
        }

        problems.AddRange(operations.Where(o => !seen.Contains(o)).Select(o => $"{o}: keine Route"));
        return problems;
    }

    /// <summary>Die Vorlage einer interpolierten Zeichenkette: jedes Loch muss ein Parameter sein, mit Format nur <c>yyyy-MM-dd</c> bei <c>DateOnly</c>.</summary>
    private static string Template(InterpolatedStringExpressionSyntax interpolated, Dictionary<string, string> parameters, List<string> problems, string where)
    {
        var text = new StringBuilder();
        foreach (var content in interpolated.Contents)
        {
            switch (content)
            {
                case InterpolatedStringTextSyntax literal:
                    text.Append(literal.TextToken.ValueText);
                    break;
                case InterpolationSyntax hole when hole.Expression is IdentifierNameSyntax name && parameters.TryGetValue(name.Identifier.ValueText.TrimStart('@'), out var type):
                    var format = hole.FormatClause?.FormatStringToken.ValueText;
                    if (format is not null && !(format == "yyyy-MM-dd" && type == "DateOnly"))
                    {
                        problems.Add($"{where}: Format „{format}“ bei {type}");
                    }

                    text.Append('{').Append(name.Identifier.ValueText.TrimStart('@')).Append('}');
                    break;
                default:
                    problems.Add($"{where}: Loch {content} ist kein Parameter");
                    break;
            }
        }

        return text.ToString();
    }

    private const string SmallDocument = """
        {"paths":{
          "/api/v1/appointments":{"post":{"operationId":"BookAppointment",
            "requestBody":{"required":true,"content":{"application/json":{"schema":{"$ref":"#/components/schemas/AppointmentRequest"}}}},
            "responses":{"201":{"content":{"application/json":{"schema":{"$ref":"#/components/schemas/AppointmentDto"}}}}}}},
          "/api/v1/appointments/{appointmentId}/move":{"post":{"operationId":"MoveAppointment",
            "parameters":[{"name":"appointmentId","in":"path","required":true,"schema":{"type":"string","format":"uuid"}}],
            "requestBody":{"required":true,"content":{"application/json":{"schema":{"$ref":"#/components/schemas/MoveAppointmentRequest"}}}},
            "responses":{"200":{"content":{"application/json":{"schema":{"$ref":"#/components/schemas/AppointmentDto"}}}}}}},
          "/api/v1/appointments/{appointmentId}":{"delete":{"operationId":"DeleteAppointment",
            "parameters":[{"name":"appointmentId","in":"path","required":true,"schema":{"type":"string","format":"uuid"}}],
            "responses":{"204":{"description":"leer"}}}},
          "/api/v1/locations/{locationId}/roster/{employeeId}/{date}":{"put":{"operationId":"SetRosterDay",
            "parameters":[
              {"name":"locationId","in":"path","required":true,"schema":{"type":"string","format":"uuid"}},
              {"name":"employeeId","in":"path","required":true,"schema":{"type":"string","format":"uuid"}},
              {"name":"date","in":"path","required":true,"schema":{"type":"string","format":"date"}}],
            "requestBody":{"content":{"application/json":{"schema":{"oneOf":[{"type":"null"},{"$ref":"#/components/schemas/AppointmentRequest"}]}}}},
            "responses":{"200":{"content":{"application/json":{"schema":{"type":"array","items":{"$ref":"#/components/schemas/AppointmentDto"}}}}}}}},
          "/api/v1/pos/registers/{registerId}/confirmations/{kind}":{"put":{"operationId":"Confirm",
            "parameters":[
              {"name":"registerId","in":"path","required":true,"schema":{"type":"string","format":"uuid"}},
              {"name":"kind","in":"path","required":true,"schema":{"$ref":"#/components/schemas/RegisterConfirmationKind"}}],
            "responses":{"200":{"description":"leer"},"202":{"content":{"application/json":{"schema":{"$ref":"#/components/schemas/AppointmentDto"}}}}}}},
          "/api/v1/customers/import/preview":{"post":{"operationId":"PreviewImport",
            "requestBody":{"required":true,"content":{"multipart/form-data":{"schema":{"properties":{"file":{"$ref":"#/components/schemas/IFormFile"}}}}}},
            "responses":{"200":{"content":{"application/octet-stream":{"schema":{"type":"string","format":"binary"}}}}}}},
          "/api/v1/treatments/{treatmentId}/recommended-articles":{"put":{"operationId":"SetArticles",
            "parameters":[{"name":"treatmentId","in":"path","required":true,"schema":{"type":"string","format":"uuid"}}],
            "requestBody":{"required":true,"content":{"application/json":{"schema":{"type":"array","items":{"type":"string","format":"uuid"}}}}},
            "responses":{"204":{"description":"leer"}}}},
          "/api/v1/stock/items":{"get":{"operationId":"ListItems","responses":{"200":{"description":"nur lesend"}}}},
          "/api/operator/routes":{"post":{"operationId":"CreateOperatorRoute",
            "requestBody":{"required":true,"content":{"application/json":{"schema":{"$ref":"#/components/schemas/AppointmentRequest"}}}},
            "responses":{"204":{"description":"leer"}}}},
          "/api/online/book":{"post":{"operationId":"OnlineBook","responses":{"204":{"description":"nicht Teil der Routen"}}}}
        }}
        """;

    private static string Small(string replace = "", string with = "") =>
        Generate(replace.Length == 0 ? SmallDocument : SmallDocument.Replace(replace, with, StringComparison.Ordinal), typeof(AispaStudio.Contracts.AppointmentDto).Assembly);

    [Fact]
    public void Erzeugt_Formen_Pfadtext_und_Typen()
    {
        var generated = Small();

        Assert.Contains("public static ApiRoute<AppointmentRequest, AppointmentDto> BookAppointment() =>\n            new(HttpMethod.Post, \"api/appointments\");", generated, StringComparison.Ordinal);
        Assert.Contains("ApiRoute<MoveAppointmentRequest, AppointmentDto> MoveAppointment(Guid appointmentId) =>\n            new(HttpMethod.Post, $\"api/appointments/{appointmentId}/move\");", generated, StringComparison.Ordinal);
        Assert.Contains("ApiRoute<NoBody, object> DeleteAppointment(Guid appointmentId)", generated, StringComparison.Ordinal);
        Assert.Contains("ApiRoute<AppointmentRequest?, IReadOnlyList<AppointmentDto>> SetRosterDay(Guid locationId, Guid employeeId, DateOnly date) =>\n            new(HttpMethod.Put, $\"api/locations/{locationId}/roster/{employeeId}/{date:yyyy-MM-dd}\");", generated, StringComparison.Ordinal);
        Assert.Contains("ApiRoute<NoBody, AppointmentDto> Confirm(Guid registerId, RegisterConfirmationKind kind)", generated, StringComparison.Ordinal);
        Assert.Contains("ApiRoute<HttpContent, ApiFile> PreviewImport()", generated, StringComparison.Ordinal);
        Assert.Contains("ApiRoute<IReadOnlyList<Guid>, object> SetArticles(Guid treatmentId)", generated, StringComparison.Ordinal);
        Assert.Contains("new(HttpMethod.Post, \"api/operator/routes\")", generated, StringComparison.Ordinal);
        Assert.Contains("public static class Operator\n", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("ListItems", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("OnlineBook", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void Erzeugte_Datei_besteht_die_eigene_Pruefung()
    {
        var problems = Verify(Small(), SmallDocument, out var count, out var expected);

        Assert.Empty(problems);
        Assert.Equal(expected, count);
        Assert.Equal(8, count);
    }

    [Fact]
    public void Pruefung_findet_Pfad_der_nicht_im_Dokument_steht_und_fehlende_Routen()
    {
        var generated = Small().Replace("api/appointments/{appointmentId}/move", "api/appointments/{appointmentId}/shift", StringComparison.Ordinal)
            .Replace("{date:yyyy-MM-dd}", "{date:dd.MM.yyyy}", StringComparison.Ordinal);

        var problems = Verify(generated, SmallDocument, out _, out _);

        Assert.Contains(problems, p => p.Contains("post /api/v1/appointments/{appointmentId}/shift steht nicht im Dokument", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("post /api/v1/appointments/{appointmentId}/move: keine Route", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("Format „dd.MM.yyyy“ bei DateOnly", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("MoveAppointmentRequest", "GibtEsNicht", "POST /api/v1/appointments/{appointmentId}/move: Schema GibtEsNicht ist kein Typ in AispaStudio.Contracts")]
    [InlineData("RegisterConfirmationKind", "AppointmentDto", "Pfadparameter mit Schema AppointmentDto, aber das ist keine Aufzählung")]
    [InlineData("AppointmentDto", "ProblemDetails", "Schema ProblemDetails ist hier nicht erlaubt")]
    [InlineData("\"operationId\":\"MoveAppointment\"", "\"operationId\":\"BookAppointment\"", "operationId BookAppointment kommt in der Gruppe Appointments mehrfach vor")]
    [InlineData("\"operationId\":\"Confirm\"", "\"operationId\":\"default\"", "operationId default ist kein gültiger Methodenname")]
    [InlineData("\"operationId\":\"Confirm\"", "\"operationId\":\"Pos\"", "operationId Pos heißt wie ihre Gruppe")]
    [InlineData("\"format\":\"date\"", "\"format\":\"date-time\"", "Pfadparameter date hat eine Form, die der Erzeuger nicht kennt")]
    [InlineData("\"name\":\"kind\"", "\"name\":\"typ\"", "Pfadparameter kind ist nicht beschrieben")]
    [InlineData("\"200\":{\"description\":\"leer\"},\"202\"", "\"200\":{\"content\":{\"application/json\":{\"schema\":{\"$ref\":\"#/components/schemas/AppointmentDto\"}}}},\"202\"", "mehrere 2xx-Antworten mit Inhalt")]
    [InlineData("multipart/form-data", "text/csv", "Rumpf mit text/csv nicht unterstützt")]
    [InlineData("IFormFile", "Blob", "multipart ohne Datei")]
    public void Bricht_bei_Unbekanntem_mit_Operation_und_Schema_ab(string replace, string with, string message)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Small(replace, with));

        Assert.Contains(message, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Bricht_ab_wenn_eine_Gruppe_wie_ein_genannter_Typ_heisst()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Small("\"/api/v1/appointments\"", "\"/api/v1/appointment-dto\""));

        Assert.Contains("Die Gruppe AppointmentDto heißt wie ein Typ", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Escapet_Schluesselwoerter_als_Parametername()
    {
        var generated = Generate(
            SmallDocument.Replace("{treatmentId}", "{event}", StringComparison.Ordinal).Replace("\"name\":\"treatmentId\"", "\"name\":\"event\"", StringComparison.Ordinal),
            typeof(AispaStudio.Contracts.AppointmentDto).Assembly);

        Assert.Contains("SetArticles(Guid @event)", generated, StringComparison.Ordinal);
        Assert.Contains("$\"api/treatments/{@event}/recommended-articles\"", generated, StringComparison.Ordinal);
        Assert.Empty(Verify(generated, SmallDocument.Replace("{treatmentId}", "{event}", StringComparison.Ordinal), out _, out _));
    }
}
