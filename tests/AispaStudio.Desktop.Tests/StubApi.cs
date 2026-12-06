using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;

namespace AispaStudio.Desktop.Tests;

/// <summary>Antwortet je „METHODE pfad“ mit festen Daten und merkt sich die Anfragen.</summary>
internal sealed class StubApi : HttpMessageHandler
{
    private readonly Dictionary<string, Func<HttpRequestMessage, HttpResponseMessage>> _routes = [];
    private readonly Dictionary<string, Task> _gates = [];
    private MemorySessionStore? _deviceStore;

    public List<(string Route, string? Body)> Calls { get; } = [];

    /// <summary>Anfragen, für die es keine Antwort gibt (die API hätte geantwortet, der Test hat nur nichts vorbereitet); ohne Wiederholungen.</summary>
    public IReadOnlyList<string> Unrouted =>
        [.. Calls.Select(c => c.Route).Where(r => !_routes.ContainsKey(r) && !_routes.ContainsKey(WithoutCompare(r)) && DayRoutes(r) is null).Distinct()];

    /// <summary>Die echten Adressen der Anfragen (mit Version); <see cref="Calls"/> und der Abgleich lesen den Pfad ohne <c>/v1</c>.</summary>
    public List<string> Requests { get; } = [];

    /// <summary>Netz weg: jeder Aufruf scheitert wie ohne Verbindung.</summary>
    public bool Down { get; set; }

    public StubApi On(string route, object? body, HttpStatusCode status = HttpStatusCode.OK)
    {
        _routes[route] = _ => new HttpResponseMessage(status) { Content = body is null ? null : JsonContent.Create(body, body.GetType(), options: ApiClient.Json) };
        return this;
    }

    public StubApi OnSignIn(string route, CurrentUser user)
    {
        _routes[route] = _ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(user, options: ApiClient.Json) };
            response.Headers.Add("Set-Cookie", $"aispa.auth={Guid.NewGuid():N}; Path=/; HttpOnly");
            return response;
        };
        return this;
    }

    public StubApi OnDeviceRegistration(SharedDeviceDto device)
    {
        _routes["POST /api/auth/shared-device"] = _ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(device, options: ApiClient.Json) };
            response.Headers.Add("Set-Cookie", $"aispa.device={Guid.NewGuid():N}; Path=/; HttpOnly");
            return response;
        };
        return this;
    }

    public StubApi OnDeviceCheck(SharedDeviceDto device, IReadOnlyList<QuickSwitchPerson> people)
    {
        _deviceStore = new MemorySessionStore();
        _deviceStore.Save("test-device");
        return On("GET /api/auth/quick-switch", new QuickSwitchState(device, people));
    }

    /// <summary>Antwortet je nach Körper der Anfrage (zum Beispiel ein Schalter, der den gesendeten Wert zurückgibt).</summary>
    public StubApi OnJson(string route, Func<string?, object> respond, HttpStatusCode status = HttpStatusCode.OK)
    {
        _routes[route] = request =>
        {
            var answer = respond(request.Content?.ReadAsStringAsync().GetAwaiter().GetResult());
            return new HttpResponseMessage(status) { Content = JsonContent.Create(answer, answer.GetType(), options: ApiClient.Json) };
        };
        return this;
    }

    /// <summary>Hält die Antwort auf diese Anfrage zurück, bis <paramref name="gate"/> abgeschlossen ist (eine langsame Antwort des Servers).</summary>
    public StubApi Hold(string route, Task gate)
    {
        _gates[route] = gate;
        return this;
    }

    /// <summary>Eine HTML-Seite, z. B. die Seite „Anmelden“ unter „/anmelden/“.</summary>
    public StubApi OnHtml(string route, string html = "<!doctype html><title>AISPA Studio</title>", Uri? redirectedTo = null)
    {
        _routes[route] = _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(html, System.Text.Encoding.UTF8, "text/html"),
            RequestMessage = redirectedTo is null ? null : new HttpRequestMessage(HttpMethod.Get, redirectedTo),
        };
        return this;
    }

    /// <summary>Eine Datei mit Namen, z. B. ein PDF der Dokumente (ADR 0092) oder ein Export (ADR 0091): <c>Content-Disposition: attachment; filename*=…</c> wie bei <c>TypedResults.File</c>.</summary>
    public StubApi OnFile(string route, byte[] body, string fileName, string contentType = "application/pdf")
    {
        _routes[route] = _ =>
        {
            var content = new ByteArrayContent(body);
            content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            content.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment") { FileNameStar = fileName };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        };
        return this;
    }

    /// <summary>Rohdaten, z. B. ESC/POS für den Bondrucker.</summary>
    public StubApi OnBytes(string route, byte[] body)
    {
        _routes[route] = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) };
        return this;
    }

    public ApiClient Client(OfflineCache? offline = null, ISessionStore? session = null, ISessionStore? deviceStore = null) =>
        new(new Uri("http://localhost/"), session ?? new MemorySessionStore(), this, offline, deviceStore: deviceStore ?? _deviceStore);

    /// <summary>
    /// Die Maske „Berichte“ sendet <c>compare</c> immer (ADR 0107); eine Route ohne den Parameter bedient darum auch einen Pfad mit <c>&amp;compare=…</c>, solange kein Test genau diesen Pfad
    /// registriert hat. Ein Test, der den Vergleich prüft, registriert die Route mit <c>compare</c>.
    /// </summary>
    private static string WithoutCompare(string route) => System.Text.RegularExpressions.Regex.Replace(route, "&compare=[^&]*", "");

    /// <summary>
    /// Die 7-Tage-Ansicht und das Vorladen holen mehrere Tage über <c>calendar/days</c> (ADR 0113, Punkt 7.2). Ohne eigene Route setzt der Stub die Antwort aus den
    /// Routen der einzelnen Tage zusammen, so wie der Server sie liefert; die Tests bereiten weiter je Tag vor. Fehlt ein Tag, gilt die Anfrage als nicht vorbereitet.
    /// </summary>
    private HttpResponseMessage? ComposeDays(string route, HttpRequestMessage request)
    {
        if (DayRoutes(route) is not { } routes)
        {
            return null;
        }

        var days = new List<JsonNode?>();
        foreach (var respond in routes)
        {
            var response = respond(request);
            if (!response.IsSuccessStatusCode)
            {
                return response;
            }

            days.Add(JsonNode.Parse(response.Content!.ReadAsStringAsync().GetAwaiter().GetResult()));
        }

        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(new JsonArray([.. days]).ToJsonString(), System.Text.Encoding.UTF8, "application/json") };
    }

    /// <summary>Die Routen der einzelnen Tage zu einer Anfrage über <c>calendar/days</c>; <c>null</c>, wenn es keine solche Anfrage ist oder ein Tag fehlt.</summary>
    private List<Func<HttpRequestMessage, HttpResponseMessage>>? DayRoutes(string route)
    {
        var match = System.Text.RegularExpressions.Regex.Match(route, @"^GET /api/locations/([^/]+)/calendar/days\?date=(\d{4}-\d{2}-\d{2})&days=(\d+)$");
        if (!match.Success)
        {
            return null;
        }

        var start = DateOnly.ParseExact(match.Groups[2].Value, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var routes = new List<Func<HttpRequestMessage, HttpResponseMessage>>();
        for (var i = 0; i < int.Parse(match.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture); i++)
        {
            if (!_routes.TryGetValue($"GET /api/locations/{match.Groups[1].Value}/calendar?date={start.AddDays(i):yyyy-MM-dd}", out var respond))
            {
                return null;
            }

            routes.Add(respond);
        }

        return routes;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request.RequestUri!.PathAndQuery);
        var path = request.RequestUri.PathAndQuery.StartsWith("/api/v1/", StringComparison.Ordinal)
            ? "/api/" + request.RequestUri.PathAndQuery["/api/v1/".Length..]
            : request.RequestUri.PathAndQuery;
        var route = $"{request.Method} {path}";
        if (Down)
        {
            throw new HttpRequestException("Verbindung verweigert");
        }

        Calls.Add((route, request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken)));
        if (_gates.TryGetValue(route, out var gate))
        {
            await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        // „GET localhost:5173/“ gilt nur für diesen Rechner und Port, „GET /“ für jede Adresse.
        var hostRoute = $"{request.Method} {request.RequestUri.Authority}{path}";
        return _routes.TryGetValue(hostRoute, out var exact) ? exact(request)
            : request.RequestUri.Authority != "localhost" ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : _routes.TryGetValue(route, out var respond) || _routes.TryGetValue(WithoutCompare(route), out respond) ? respond(request)
            : ComposeDays(route, request) is { } days ? days
            : route == "GET /api/auth/quick-switch" ? new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new QuickSwitchState(null, []), options: ApiClient.Json),
            }
            : new HttpResponseMessage(HttpStatusCode.NotFound);
    }
}
