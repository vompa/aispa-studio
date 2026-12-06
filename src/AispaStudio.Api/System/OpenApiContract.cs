using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace AispaStudio.Api.System;

/// <summary>Metadaten eines Endpunkts, der mit 200 eine Datei dieses Typs liefert (PDF, CSV, Bild …); das OpenAPI-Dokument beschreibt sie als Binärdaten.</summary>
internal sealed record FileResponse(string ContentType);

/// <summary>Metadaten eines Endpunkts, der mit 200 WebAuthn-Optionen als JSON liefert; <see cref="SchemaId"/> ist eines der Schemas aus <see cref="OpenApiContract"/>.</summary>
internal sealed record PasskeyOptionsResponse(string SchemaId);

/// <summary>
/// Das OpenAPI-Dokument beschreibt, was die API wirklich antwortet (ADR 0113): jeder Fehler mit Rumpf, 401 bei angemeldeten Endpunkten, Dateien als Binärdaten
/// und die Passkey-Optionen mit Schema. Ohne das sieht der erzeugte Web-Client bei Fehlern und Dateien nur <c>never</c> oder nichts.
/// </summary>
internal static class OpenApiContract
{
    public const string UnauthorizedResponse = "Unauthorized";
    public const string PasskeyRequestOptions = "PasskeyRequestOptions";
    public const string PasskeyCreationOptions = "PasskeyCreationOptions";

    private const string ProblemJson = "application/problem+json";
    private const string ProblemSchema = "ProblemDetails";

    /// <summary>Ergebnistypen, deren Inhalt eine Datei ist; ohne <see cref="FileResponse"/> gilt dann <c>application/octet-stream</c>.</summary>
    private static readonly Type[] FileResults = [typeof(FileContentHttpResult), typeof(FileStreamHttpResult), typeof(PhysicalFileHttpResult)];

    public static OpenApiOptions AddApiContract(this OpenApiOptions options)
    {
        options.AddOperationTransformer(TransformOperation);
        options.AddDocumentTransformer(TransformDocument);
        return options;
    }

    /// <summary>Endpunkt liefert mit 200 eine Datei dieser Typen. <c>.Produces(200, contentType: …)</c> allein beschreibt keinen Rumpf.</summary>
    public static TBuilder ProducesFile<TBuilder>(this TBuilder builder, params string[] contentTypes)
        where TBuilder : IEndpointConventionBuilder
    {
        foreach (var contentType in contentTypes)
        {
            builder.WithMetadata(new FileResponse(contentType));
        }

        return builder;
    }

    /// <summary>Endpunkt liefert mit 200 WebAuthn-Optionen (<see cref="PasskeyRequestOptions"/> oder <see cref="PasskeyCreationOptions"/>).</summary>
    public static TBuilder ProducesPasskeyOptions<TBuilder>(this TBuilder builder, string schemaId)
        where TBuilder : IEndpointConventionBuilder => builder.WithMetadata(new PasskeyOptionsResponse(schemaId));

    private static Task TransformOperation(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken ct)
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        operation.Responses ??= [];

        var files = metadata.OfType<FileResponse>().Select(f => f.ContentType).Distinct(StringComparer.Ordinal).ToList();
        var method = metadata.OfType<global::System.Reflection.MethodInfo>().LastOrDefault();
        if (files.Count == 0 && method is not null && FileResults.Any(f => Returns(method.ReturnType, f)))
        {
            files.Add("application/octet-stream");
        }

        if (files.Count > 0)
        {
            var ok = Ok(operation);
            foreach (var contentType in files)
            {
                ok.Content![contentType] = new OpenApiMediaType { Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "binary" } };
            }
        }

        if (metadata.OfType<PasskeyOptionsResponse>().LastOrDefault() is { } passkey)
        {
            var ok = Ok(operation);
            ok.Content!.Clear();
            ok.Content["application/json"] = new OpenApiMediaType { Schema = new OpenApiSchemaReference(passkey.SchemaId, context.Document) };
        }

        // Wie Channels.RequiresSignIn: angemeldet heißt Autorisierung verlangt und nicht anonym freigegeben. Dazu Endpunkte, die selbst 401 antworten
        // (TypedResults.Unauthorized beschreibt sich nicht im Dokument).
        var signIn = metadata.OfType<IAuthorizeData>().Any() && !metadata.OfType<IAllowAnonymous>().Any();
        if ((signIn || (method is not null && Returns(method.ReturnType, typeof(UnauthorizedHttpResult)))) && !operation.Responses.ContainsKey("401"))
        {
            operation.Responses["401"] = new OpenApiResponseReference(UnauthorizedResponse, context.Document);
        }

        // AddProblemDetails mit UseStatusCodePages schreibt jeden Fehler ohne eigenen Rumpf als ProblemDetails.
        foreach (var (status, response) in operation.Responses)
        {
            if (status.Length == 3 && status[0] is '4' or '5' && response is OpenApiResponse concrete && (concrete.Content is null || concrete.Content.Count == 0))
            {
                concrete.Content = Problem(context.Document);
            }
        }

        return Task.CompletedTask;
    }

    private static async Task TransformDocument(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken ct)
    {
        document.Components ??= new OpenApiComponents();
        document.Components.Schemas ??= new Dictionary<string, IOpenApiSchema>(StringComparer.Ordinal);
        if (!document.Components.Schemas.ContainsKey(ProblemSchema))
        {
            document.Components.Schemas[ProblemSchema] = await context.GetOrCreateSchemaAsync(typeof(ProblemDetails), cancellationToken: ct);
        }

        document.Components.Responses ??= new Dictionary<string, IOpenApiResponse>(StringComparer.Ordinal);
        document.Components.Responses[UnauthorizedResponse] = new OpenApiResponse
        {
            Description = "Unauthorized",
            Content = Problem(document),
        };

        document.Components.Schemas[PasskeyRequestOptions] = RequestOptionsSchema();
        document.Components.Schemas[PasskeyCreationOptions] = CreationOptionsSchema();
    }

    private static OpenApiResponse Ok(OpenApiOperation operation)
    {
        if (operation.Responses!.TryGetValue("200", out var existing) && existing is OpenApiResponse response)
        {
            response.Content ??= new Dictionary<string, OpenApiMediaType>(StringComparer.Ordinal);
            // Ein beschriebener Rumpf ohne Schema (etwa aus .Produces(200, contentType: …)) wird durch die Datei ersetzt.
            foreach (var key in response.Content.Where(c => c.Value.Schema is null).Select(c => c.Key).ToList())
            {
                response.Content.Remove(key);
            }

            return response;
        }

        response = new OpenApiResponse { Description = "OK", Content = new Dictionary<string, OpenApiMediaType>(StringComparer.Ordinal) };
        operation.Responses["200"] = response;
        return response;
    }

    private static Dictionary<string, OpenApiMediaType> Problem(OpenApiDocument? document) => new(StringComparer.Ordinal)
    {
        [ProblemJson] = new OpenApiMediaType { Schema = new OpenApiSchemaReference(ProblemSchema, document) },
    };

    /// <summary>Der Rückgabetyp ist <paramref name="result"/> oder enthält ihn (<c>Task&lt;Results&lt;…&gt;&gt;</c>).</summary>
    private static bool Returns(Type type, Type result) =>
        type == result || (type.IsGenericType && type.GetGenericArguments().Any(t => Returns(t, result)));

    // WebAuthn-Optionen, wie ASP.NET Core Identity sie schreibt (die Typen dort sind internal). Felder und Pflichtangaben folgen
    // PublicKeyCredentialRequestOptionsJSON und PublicKeyCredentialCreationOptionsJSON aus lib.dom; optionale Felder sind nicht nullable,
    // damit der erzeugte TypeScript-Typ direkt an PublicKeyCredential.parse…OptionsFromJSON passt.

    private static OpenApiSchema RequestOptionsSchema() => Object(
        new()
        {
            ["challenge"] = Text(),
            ["timeout"] = Number(),
            ["rpId"] = Text(),
            ["allowCredentials"] = Array(Descriptor()),
            ["userVerification"] = Text(),
            ["hints"] = Array(Text()),
            ["extensions"] = Extensions(),
        },
        "challenge");

    private static OpenApiSchema CreationOptionsSchema() => Object(
        new()
        {
            ["rp"] = Object(new() { ["id"] = Text(), ["name"] = Text() }, "name"),
            ["user"] = Object(new() { ["id"] = Text(), ["name"] = Text(), ["displayName"] = Text() }, "id", "name", "displayName"),
            ["challenge"] = Text(),
            ["pubKeyCredParams"] = Array(Object(new() { ["type"] = Text("public-key"), ["alg"] = Number() }, "type", "alg")),
            ["timeout"] = Number(),
            ["excludeCredentials"] = Array(Descriptor()),
            ["authenticatorSelection"] = Object(new()
            {
                ["authenticatorAttachment"] = Text("platform", "cross-platform"),
                ["requireResidentKey"] = new OpenApiSchema { Type = JsonSchemaType.Boolean },
                ["residentKey"] = Text("discouraged", "preferred", "required"),
                ["userVerification"] = Text("discouraged", "preferred", "required"),
            }),
            ["attestation"] = Text(),
            // Schreibt Identity mit; lib.dom kennt das Feld (noch) nicht, der Browser übergeht es.
            ["attestationFormats"] = Array(Text()),
            ["hints"] = Array(Text()),
            ["extensions"] = Extensions(),
        },
        "rp", "user", "challenge", "pubKeyCredParams");

    private static OpenApiSchema Descriptor() => Object(new() { ["type"] = Text(), ["id"] = Text(), ["transports"] = Array(Text()) }, "type", "id");

    /// <summary>Erweiterungen reicht der Browser unverändert durch; ohne Eigenschaften wird daraus ein leeres Objekt im Typ.</summary>
    private static OpenApiSchema Extensions() => new() { Type = JsonSchemaType.Object };

    private static OpenApiSchema Object(Dictionary<string, IOpenApiSchema> properties, params string[] required) => new()
    {
        Type = JsonSchemaType.Object,
        Properties = properties,
        Required = required.Length == 0 ? null : new HashSet<string>(required, StringComparer.Ordinal),
    };

    private static OpenApiSchema Text(params string[] values) => new()
    {
        Type = JsonSchemaType.String,
        Enum = values.Length == 0 ? null : [.. values.Select(v => (global::System.Text.Json.Nodes.JsonNode)v)],
    };

    private static OpenApiSchema Number() => new() { Type = JsonSchemaType.Integer, Format = "int32" };

    private static OpenApiSchema Array(IOpenApiSchema items) => new() { Type = JsonSchemaType.Array, Items = items };
}
