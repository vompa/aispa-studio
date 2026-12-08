using System.Net;
using System.Text.Json;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Das OpenAPI-Dokument beschreibt die Antworten so, wie die API sie schickt (ADR 0113, <c>System/OpenApiContract.cs</c>): jeder Erfolg mit Antwort,
/// jeder Fehler mit Rumpf, 401 neben 403. Die Regeln lesen nur <c>web/openapi/aispa-api.json</c>; ein Laufzeit-Test prüft Stichproben am Server.
/// </summary>
public sealed class OpenApiContractTests(ApiFixture fixture)
{
    /// <summary>Erfolg ohne Rumpf, mit Grund. Die Liste darf nur kürzer werden; ein Eintrag ohne Fundstelle schlägt fehl.</summary>
    private static readonly Dictionary<string, string> EmptyOk = new(StringComparer.Ordinal)
    {
        ["UnsubscribeOneClick"] = "Abmelden mit einem Klick (RFC 8058): das Mailprogramm liest nur den Status",
    };

    private static readonly string[] Verbs = ["get", "post", "put", "patch", "delete"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly Lazy<JsonDocument> Document = new(() =>
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "AispaStudio.slnx")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return JsonDocument.Parse(File.ReadAllText(Path.Combine(directory.FullName, "web", "openapi", "aispa-api.json")));
    });

    private static IEnumerable<(string Name, JsonElement Responses)> Operations() =>
        Document.Value.RootElement.GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject().Where(o => Verbs.Contains(o.Name))
                .Select(o => (o.Value.TryGetProperty("operationId", out var id) ? id.GetString()! : $"{o.Name.ToUpperInvariant()} {path.Name}",
                    o.Value.GetProperty("responses"))));

    /// <summary>Eine Antwort mit Inhalt, auch über einen Verweis auf <c>components/responses</c>.</summary>
    private static bool HasBody(JsonElement response)
    {
        if (response.TryGetProperty("$ref", out var reference))
        {
            var name = reference.GetString()!.Split('/')[^1];
            response = Document.Value.RootElement.GetProperty("components").GetProperty("responses").GetProperty(name);
        }

        return response.TryGetProperty("content", out var content) && content.EnumerateObject().Any();
    }

    [Fact]
    public void Jede_Operation_beschreibt_ihren_Erfolg()
    {
        var missing = new List<string>();
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (name, responses) in Operations())
        {
            var success = responses.EnumerateObject().Where(r => r.Name[0] is '2' or '3').ToList();
            if (success.Count == 0)
            {
                missing.Add($"{name}: keine Antwort mit 2xx oder 3xx");
            }
            else if (responses.TryGetProperty("200", out var ok) && !HasBody(ok))
            {
                if (EmptyOk.ContainsKey(name))
                {
                    used.Add(name);
                }
                else
                {
                    missing.Add($"{name}: 200 ohne Rumpf (Datei mit .ProducesFile, sonst 204)");
                }
            }
        }

        Assert.True(missing.Count == 0, string.Join(Environment.NewLine, missing));
        Assert.Empty(EmptyOk.Keys.Except(used));
    }

    [Fact]
    public void Jeder_Fehler_hat_einen_Rumpf()
    {
        var missing = Operations()
            .SelectMany(o => o.Responses.EnumerateObject().Where(r => r.Name[0] is '4' or '5' && !HasBody(r.Value)).Select(r => $"{o.Name}: {r.Name}"))
            .ToList();

        Assert.True(missing.Count == 0, string.Join(Environment.NewLine, missing));
    }

    /// <summary>Wer ein Recht braucht (403), braucht vorher eine Anmeldung (401). Keine Ausnahme bekannt.</summary>
    [Fact]
    public void Jede_Operation_mit_403_kennt_auch_401()
    {
        var missing = Operations()
            .Where(o => o.Responses.TryGetProperty("403", out _) && !o.Responses.TryGetProperty("401", out _))
            .Select(o => o.Name)
            .ToList();

        Assert.True(missing.Count == 0, $"403 ohne 401: {string.Join(", ", missing)}");
    }

    [Fact]
    public async Task Fehler_ohne_eigenen_Rumpf_kommen_als_ProblemDetails()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var anonymous = fixture.CreateClient();

        // TypedResults.NotFound() ohne Rumpf; UseStatusCodePages schreibt ProblemDetails.
        var notFound = await spa.Client.GetAsync($"/api/v1/customers/{Guid.NewGuid()}/vcard", Ct);
        // 401 aus dem Anmelde-Cookie (OnRedirectToLogin setzt nur den Status).
        var unauthorized = await anonymous.GetAsync("/api/v1/auth/me", Ct);

        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
        Assert.Equal("application/problem+json", notFound.Content.Headers.ContentType?.MediaType);
        Assert.Equal(404, JsonDocument.Parse(await notFound.Content.ReadAsStringAsync(Ct)).RootElement.GetProperty("status").GetInt32());
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.Equal("application/problem+json", unauthorized.Content.Headers.ContentType?.MediaType);
        Assert.Equal(401, JsonDocument.Parse(await unauthorized.Content.ReadAsStringAsync(Ct)).RootElement.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Passkey_Optionen_passen_zum_Schema_im_Dokument()
    {
        using var anonymous = fixture.CreateClient();
        using var signedIn = fixture.CreateClient(await TestUsers.RegisterAsync(fixture, Ct));

        var request = await anonymous.PostAsync("/api/v1/auth/passkey/request-options", null, Ct);
        var creation = await signedIn.PostAsync("/api/v1/auth/passkey/creation-options", null, Ct);

        request.EnsureSuccessStatusCode();
        creation.EnsureSuccessStatusCode();
        var problems = new List<string>();
        Check(JsonDocument.Parse(await request.Content.ReadAsStringAsync(Ct)).RootElement, Schema("PasskeyRequestOptions"), "request", problems);
        Check(JsonDocument.Parse(await creation.Content.ReadAsStringAsync(Ct)).RootElement, Schema("PasskeyCreationOptions"), "creation", problems);
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    private static JsonElement Schema(string name) => Document.Value.RootElement.GetProperty("components").GetProperty("schemas").GetProperty(name);

    /// <summary>Jeder Schlüssel der Antwort steht im Schema (auch verschachtelt), jeder Pflichtschlüssel ist da.</summary>
    private static void Check(JsonElement value, JsonElement schema, string where, List<string> problems)
    {
        if (value.ValueKind == JsonValueKind.Array && schema.TryGetProperty("items", out var items))
        {
            foreach (var item in value.EnumerateArray())
            {
                Check(item, items, $"{where}[]", problems);
            }

            return;
        }

        if (value.ValueKind != JsonValueKind.Object || !schema.TryGetProperty("properties", out var properties))
        {
            return;
        }

        foreach (var property in value.EnumerateObject())
        {
            if (properties.TryGetProperty(property.Name, out var inner))
            {
                Check(property.Value, inner, $"{where}.{property.Name}", problems);
            }
            else
            {
                problems.Add($"{where}.{property.Name} fehlt im Schema");
            }
        }

        foreach (var required in schema.TryGetProperty("required", out var list) ? list.EnumerateArray().Select(r => r.GetString()!) : [])
        {
            if (!value.TryGetProperty(required, out _))
            {
                problems.Add($"{where}.{required} ist Pflicht, kam aber nicht");
            }
        }
    }
}
