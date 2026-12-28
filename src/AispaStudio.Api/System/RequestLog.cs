using System.Diagnostics;
using System.Security.Claims;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Diagnostics;
using OpenTelemetry;
using OpenTelemetry.Logs;

namespace AispaStudio.Api.System;

/// <summary>
/// Zusammenhang je Anfrage: <c>CorrelationId</c>, <c>TenantId</c> und <c>UserId</c> als Scope für alle Einträge und ein Eintrag je Anfrage.
/// Nie der rohe Pfad oder der Query-String: öffentliche Links tragen Token im Pfad, die Kundensuche Namen im Query.
/// </summary>
internal sealed partial class RequestLog(RequestDelegate next, ILogger<RequestLog> logger)
{
    private const int MaxCorrelationIdLength = 64;
    private const string NoRoute = "(ohne Route)";

    /// <summary>Schlüssel in <see cref="HttpContext.Items"/> für die Felder des Scopes; Werte, die erst später feststehen, kommen dort dazu.</summary>
    private static readonly object FieldsKey = new();

    public async Task InvokeAsync(HttpContext context)
    {
        var fields = new Dictionary<string, object>
        {
            [LogFields.CorrelationId] = CorrelationIdFrom(context.Request.Headers[LogFields.CorrelationIdHeader], context.TraceIdentifier),
        };
        context.Items[FieldsKey] = fields;
        using var scope = logger.BeginScope(fields);

        var started = Stopwatch.GetTimestamp();
        // Bleibt stehen, wenn eine Ausnahme bis hierher durchläuft (Antwort schon begonnen).
        var status = StatusCodes.Status500InternalServerError;
        try
        {
            await next(context);
            status = context.Response.StatusCode;
        }
        finally
        {
            Write(context, status, Stopwatch.GetElapsedTime(started));
        }
    }

    /// <summary>Ergänzt Mandant und Person, sobald sie feststehen; was fehlt, bleibt weg.</summary>
    public static IReadOnlyDictionary<string, object>? FieldsOf(HttpContext? context) =>
        context?.Items[FieldsKey] as IReadOnlyDictionary<string, object>;

    public static void AddIdentity(HttpContext context)
    {
        if (context.Items[FieldsKey] is not Dictionary<string, object> fields)
        {
            return;
        }

        if (context.RequestServices.GetRequiredService<TenantContext>().TenantId is { } tenantId)
        {
            fields[LogFields.TenantId] = tenantId;
        }

        if (context.User.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } userId)
        {
            fields[LogFields.UserId] = userId;
        }
    }

    /// <summary>Die Kennung kommt von außen: nur ASCII-Buchstaben, Ziffern und <c>- : _ .</c>, höchstens 64 Zeichen.</summary>
    internal static string CorrelationIdFrom(string? header, string fallback)
    {
        var cleaned = string.Concat((header ?? "").Where(c => char.IsAsciiLetterOrDigit(c) || c is '-' or ':' or '_' or '.')
            .Take(MaxCorrelationIdLength));
        return cleaned.Length > 0 ? cleaned : fallback;
    }

    private void Write(HttpContext context, int status, TimeSpan duration)
    {
        var request = context.Request;
        if (request.Path.StartsWithSegments("/health") || request.Path.StartsWithSegments("/alive"))
        {
            return;
        }

        // Öffentliche Abläufe setzen den Mandanten erst im Endpunkt.
        AddIdentity(context);

        var level = status >= StatusCodes.Status500InternalServerError ? LogLevel.Error
            : status < StatusCodes.Status400BadRequest && (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method)) ? LogLevel.Debug
            : LogLevel.Information;
        // Die Fehlerbehandlung von ASP.NET Core entfernt den Endpunkt und merkt ihn sich in ihrem Feature.
        var endpoint = context.GetEndpoint() ?? context.Features.Get<IExceptionHandlerFeature>()?.Endpoint;
        var route = (endpoint as RouteEndpoint)?.RoutePattern.RawText ?? NoRoute;
        LogRequest(level, request.Method, route, status, duration.TotalMilliseconds);
    }

    [LoggerMessage(Message = "{Method} {Route} → {Status} in {DurationMs} ms")]
    private partial void LogRequest(LogLevel level, string method, string route, int status, double durationMs);
}

/// <summary>
/// Hängt CorrelationId, TenantId und UserId an jeden OpenTelemetry-Eintrag einer Anfrage. Die Bereiche bleiben dort aus, weil der
/// Bereich der Anfrage den Pfad mit seinem Geheimnis trägt.
/// </summary>
internal sealed class RequestFields(IHttpContextAccessor accessor) : BaseProcessor<LogRecord>
{
    public override void OnEnd(LogRecord data)
    {
        if (RequestLog.FieldsOf(accessor.HttpContext) is { } fields)
        {
            data.Attributes = [.. data.Attributes ?? [], .. fields.Select(f => new KeyValuePair<string, object?>(f.Key, f.Value))];
        }
    }
}

internal static class RequestLogExtensions
{
    public static IServiceCollection AddRequestLogFields(this IServiceCollection services) =>
        services.AddHttpContextAccessor()
            .ConfigureOpenTelemetryLoggerProvider((provider, logging) =>
                logging.AddProcessor(new RequestFields(provider.GetRequiredService<IHttpContextAccessor>())));

    /// <summary>Vor der Fehlerbehandlung einhängen, damit auch ihr Eintrag die Kennung trägt und der endgültige Status feststeht.</summary>
    public static IApplicationBuilder UseRequestLog(this IApplicationBuilder app) => app.UseMiddleware<RequestLog>();

    /// <summary>Nach Anmeldung und Mandant einhängen, damit die Einträge der Endpunkte <c>TenantId</c> und <c>UserId</c> tragen.</summary>
    public static IApplicationBuilder UseRequestLogIdentity(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            RequestLog.AddIdentity(context);
            return next(context);
        });
}
