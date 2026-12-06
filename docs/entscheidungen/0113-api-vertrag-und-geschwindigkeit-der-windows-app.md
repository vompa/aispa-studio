# 0113. API-Vertrag und Geschwindigkeit der Windows-App: Pfade prüfen, komprimieren, zwischenspeichern; kein Rust

- **Status:** vorgeschlagen
- **Datum:** 06.12.2026
- **Entschieden von:** Auftraggeber (Auftrag „Alle empfohlenen Punkte in ein ADR“, 06.12.2026), Ausarbeitung Claude

## Kontext

Der Auftraggeber hat gefragt, ob ein Backend in Rust mit OpenAPI und einem .NET-Client für Windows schneller wäre, und was davon in AISPA Studio noch fehlt. Die Durchsicht am 06.12.2026 ergab folgenden Stand:

**Schon vorhanden:**

- Die API (ASP.NET Core 10) erzeugt beim Build ihr OpenAPI-Dokument `web/openapi/aispa-api.json` (OpenAPI 3.1.1, 532 Pfade, 649 Operationen). Die CI bricht ab, wenn es veraltet ist (`.github/workflows/ci.yml`, Schritt „OpenAPI-Dokument ist aktuell“).
- Das Web nutzt einen daraus erzeugten, typisierten Client (`openapi-typescript`, `openapi-fetch`).
- ProblemDetails, Rate-Limiting, Health-Checks, OpenTelemetry, Resilience für ausgehende Aufrufe, SignalR mit Redis-Backplane und die API-Version im Pfad ([ADR 0085](0085-api-version-in-den-pfaden.md)).
- Vor dem Server stehen Caddy (TLS, HTTP/2) und nginx (`compose.https.yaml`, `docker/nginx.conf`).

**Lücken:**

1. **Die Windows-App ruft die API über Pfade als Text auf.** `src/AispaStudio.Desktop` enthält 637 Pfad-Literale `"api/…"` (460 verschiedene, 438 davon mit Platzhaltern) in 173 Dateien, z. B. `Api.GetAsync<PayrollSettingsDto>("api/payroll/settings")`. Die DTOs teilen sich App und API über `AispaStudio.Contracts`, die sind also sicher. Ob Pfad und HTTP-Methode in der API existieren, prüft dagegen niemand. Ein Tippfehler oder ein umbenannter Endpunkt fällt erst zur Laufzeit auf, in der Windows-App womöglich erst beim Kunden.
2. **Antworten werden nicht komprimiert.** Die API ruft kein `UseResponseCompression` auf. Weder Caddy (`encode`) noch nginx (`gzip`) komprimieren. Der `HttpClientHandler` der Windows-App (`src/AispaStudio.Client/HttpApiClient.cs`, `CreateTransport`) setzt keine `AutomaticDecompression`. Im Einzelplatz und auf Azure Container Apps steht ohnehin kein eigener Proxy davor.
3. **Nichts wird über ETag zwischengespeichert.** Stammdaten wie Behandlungen, Räume, Preisregeln und Einstellungen kommen bei jedem Abruf vollständig.
4. **Die App serialisiert JSON über Reflection.** `ApiJson.Options` nutzt kein `JsonSerializerContext`.

**Zur Frage nach Rust:** Die Zeit einer Anfrage geht in PostgreSQL, im Netzwerk und in der Zahl der Aufrufe je Maske verloren, nicht beim Rechnen in ASP.NET Core. Ein Backend in Rust wäre messbar, aber an der Rezeption nicht spürbar schneller. Es würde Verträge, Tests, Migrationen und die Regeln für die Agenten verdoppeln.

## Optionen

| Option | Bewertung |
| --- | --- |
| A: Backend ganz oder teilweise in Rust (axum, utoipa), .NET-Client aus der Spec | Verworfen. Kein spürbarer Gewinn bei Datenbank- und Netzwerklast. Zweiter Stack neben [ADR 0006](0006-backend-modularer-monolith.md), doppelte Contracts, eigene Prüfkette. Die Domänenlogik (Kassa, TSE/RKSV, Buchung) müsste neu entstehen. |
| B: Typisierten .NET-Client erzeugen (NSwag, Kiota oder Refitter) und die App darauf umstellen | Zurückgestellt. Volle Prüfung beim Kompilieren, aber 637 Aufrufstellen in 173 Dateien müssten umgestellt werden. Offline-Stand und vorgemerkte Aufrufe speichern Pfade als `api/…` ([ADR 0085](0085-api-version-in-den-pfaden.md), Punkt 6), ein erzeugter Client müsste sich daran anpassen. Zweite DTO-Welt neben `AispaStudio.Contracts`. Der Umgang der Generatoren mit OpenAPI 3.1 (`type: [x, "null"]`) ist nicht durchgehend ausgereift. |
| C: Pfad-Test gegen das OpenAPI-Dokument, dazu Komprimierung, ETags und JSON-Source-Generation, Rangfolge nach Messung | Gewählt. Kleine, einzeln prüfbare Schritte. Der Code der App bleibt, wie er ist. Wirkt in allen Betriebsarten (Einzelplatz, Server, Azure). |
| D: Nichts tun | Verworfen. Abweichungen zwischen App und API fallen weiter erst zur Laufzeit auf, Listen gehen unkomprimiert über WLAN und zwischen Standorten. |

## Entscheidung

1. **Kein Rust.** Das Backend bleibt ASP.NET Core nach [ADR 0006](0006-backend-modularer-monolith.md). Ein anderer Stack braucht einen eigenen ADR mit einer Messung, die einen Engpass beim Rechnen in .NET belegt.

2. **Pfad-Test für die Windows-App.** Ein Test liest alle Aufrufe `Api.<Methode>Async(...)` mit Pfad-Literal aus `src/AispaStudio.Desktop` und prüft sie gegen `web/openapi/aispa-api.json`:
   - Platzhalter in interpolierten Pfaden (`$"api/customers/{id}"`) gelten als Pfadparameter, der Query-Teil (`?…`) fällt weg, das Präfix `api/` wird wie in `HttpApiClient` zu `/api/v1/`.
   - Die Methode ergibt sich aus dem Aufruf (`GetAsync`, `GetBytesAsync` und `GetFileAsync` → `get`, `PostAsync` und `PostFileAsync` → `post` usw.). Jede Kombination aus Pfad und Methode muss im Dokument stehen.
   - Pfade, die der Test nicht auflösen kann (zusammengesetzt aus Variablen), führt eine Ausnahmeliste mit Begründung. Sie darf nur kürzer werden.
   - Der Test liegt in `tests/AispaStudio.Api.Tests`, weil die Desktop-Tests nur unter Windows laufen. Er braucht keinen Server und keine Datenbank. Das ist nach [ADR 0110](0110-welcher-test-wohin.md) die tiefste Ebene, auf der er prüfen kann.
   - Damit gilt für Web und Windows-App dasselbe: Das OpenAPI-Dokument ist der Vertrag, und die CI prüft beide dagegen.

3. **Antworten komprimieren, in der API selbst.**
   - `AddResponseCompression` mit Brotli und gzip, Stufe `Fastest`, `EnableForHttps = true`, für `application/json` und `application/problem+json`. Die Komprimierung liegt in der API und nicht im Proxy, damit sie auch im Einzelplatz und auf Azure wirkt.
   - Ausgenommen sind Antworten, die ein Geheimnis im Rumpf tragen und Eingaben der Anfrage spiegeln können (Schutz vor BREACH): Anmeldung, Einmal-Codes, Gerätebindung, Wiederherstellungscodes, Zugangsdaten. Diese Endpunkte bekommen eine Kennzeichnung, und die Komprimierung lässt sie aus.
   - Kein Komprimieren für `/hubs/` (SignalR), Webhooks, Dateien, die schon komprimiert sind (PDF, XLSX, DOCX, ZIP, Bilder), und Antworten unter 1 KB.
   - Die Windows-App setzt im `HttpClientHandler` `AutomaticDecompression = DecompressionMethods.Brotli | DecompressionMethods.GZip`.
   - Ein API-Test prüft beides: komprimiert bei einer großen Liste mit `Accept-Encoding: br`, nicht komprimiert bei einem ausgenommenen Endpunkt.

4. **ETags für Stammdaten.**
   - Lesende Endpunkte für Daten, die sich selten ändern (Behandlungen, Räume, Geräte, Preisregeln, Einstellungen, Öffnungszeiten), liefern ein schwaches ETag. `If-None-Match` beantworten sie mit `304 Not Modified`.
   - Das ETag entsteht als Hash über den serialisierten Rumpf. Das spart keine Datenbankabfrage, aber die Übertragung. Ein ETag aus der Zeilenversion (`xmin`) folgt nur dort, wo die Messung es verlangt.
   - Die Windows-App merkt sich das ETag je Pfad neben dem `OfflineCache` und schickt es mit. Kommt `304`, nimmt sie den gespeicherten Stand.
   - Welche Endpunkte zuerst ein ETag bekommen, entscheidet die Messung (Punkt 7).

5. **JSON-Source-Generation in der Windows-App.** Ein `JsonSerializerContext` für die Typen aus `AispaStudio.Contracts` wird vor `ApiJson.Options` gehängt. Reflection bleibt als Rückfall in der `TypeInfoResolverChain`, damit `GetAsync<T>` für jeden Typ weiter funktioniert. Umgesetzt wird das nur, wenn eine Messung von Start oder Maskenwechsel einen Gewinn zeigt.

6. **HTTP/2 bleibt, wie es ist.** Caddy spricht mit den Clients schon HTTP/2 (`protocols h1 h2`). Im Einzelplatz läuft alles auf demselben PC, dort bringt HTTP/2 nichts. HTTP/3 bleibt aus, solange UDP 443 nicht freigegeben ist.

7. **Erst messen, dann verbessern, in dieser Reihenfolge:**
   1. Komprimierung (Punkt 3).
   2. Masken mit vielen Aufrufen beim Öffnen. Aus den OpenTelemetry-Traces werden die Masken bestimmt, die beim Öffnen mehr als drei Aufrufe brauchen. Dort fasst ein Endpunkt die Daten zusammen.
   3. Datenbank: die langsamsten Abfragen aus den Traces mit `EXPLAIN` prüfen, N+1 auflösen, Indizes ergänzen.
   4. ETags (Punkt 4).
   5. JSON-Source-Generation (Punkt 5).
   
   Jeder Schritt hält vorher und nachher eine Zahl im PR-Protokoll fest: übertragene Bytes, Aufrufe je Maske oder Dauer im Trace.

8. **Ein erzeugter .NET-Client wird erst wieder geprüft,** wenn ein zweiter .NET-Client außerhalb der Windows-App dazukommt oder der Pfad-Test in einem Quartal mehr als drei echte Abweichungen findet. Dann gilt Option B mit Kiota oder NSwag, beide gegen OpenAPI 3.1.1 vorher erprobt.

## Begründung

Was an der Rezeption langsam wirkt, sind Netzwerk, Datenbank und viele Aufrufe je Maske. Daran ändert Rust nichts, wohl aber die Schritte aus Punkt 7. Die Komprimierung ist mit wenigen Zeilen gebaut und spart bei JSON-Listen erfahrungsgemäß 70 bis 90 % der Bytes. Das spürt man über WLAN, mit vielen Geräten und zwischen Standorten.

Der Pfad-Test schließt die eigentliche Lücke zwischen App und API, ohne 637 Aufrufstellen umzubauen. Die DTOs sind über `AispaStudio.Contracts` schon gemeinsam. Offen sind nur Pfad und Methode, und die stehen im OpenAPI-Dokument, das die CI ohnehin aktuell hält.

Mit der Ausnahme für Geheimnisse bleibt die Komprimierung unter HTTPS vertretbar. Ohne sie wäre ein BREACH-Angriff auf Antworten mit Einmal-Codes oder Gerätetokens denkbar.

## Folgen und Stand

- **Gebaut ist nichts.** Das ADR ist vorgeschlagen. Mit der Annahme durch den Auftraggeber werden die Punkte 2 und 3 die erste Umsetzung. Sie sind unabhängig voneinander und je ein eigener PR.
- **Betroffen:** `src/AispaStudio.Api/Program.cs` (Komprimierung, Kennzeichnung der Ausnahmen), `src/AispaStudio.Client/HttpApiClient.cs` (`CreateTransport`, später ETag), `src/AispaStudio.Client/ApiJson.cs` (Source-Generation), `tests/AispaStudio.Api.Tests` (Pfad-Test, Komprimierungstest).
- **Neue Pakete:** keine. `Microsoft.AspNetCore.ResponseCompression` gehört zum Framework, die Source-Generation zu `System.Text.Json`.
- **Offen:** die Liste der Endpunkte mit Geheimnis im Rumpf (vor der Umsetzung von Punkt 3 vollständig aus den Endpunkten mit `RequireRateLimiting(OnlineSetup.SensitiveRateLimit)` und den Anmeldepfaden ableiten) und die Masken für Punkt 7.2, sobald Traces aus einem Spa mit echten Daten vorliegen.
- **Unberührt:** [ADR 0085](0085-api-version-in-den-pfaden.md) (Version im Pfad, Offline-Stand behält `api/…`), [ADR 0005](0005-offline-windows-app-am-empfang.md) (Offline-Betrieb), [ADR 0016](0016-hosting-azure-portabel.md) (Hosting).

## Quellen

- Durchsicht vom 06.12.2026: `web/openapi/aispa-api.json`, `src/AispaStudio.Client/HttpApiClient.cs`, `src/AispaStudio.Client/IAispaApi.cs`, `src/AispaStudio.Api/Program.cs`, `compose.https.yaml`, `docker/nginx.conf`
- [ADR 0006](0006-backend-modularer-monolith.md), [ADR 0085](0085-api-version-in-den-pfaden.md), [ADR 0110](0110-welcher-test-wohin.md)
- [Response compression in ASP.NET Core](https://learn.microsoft.com/aspnet/core/performance/response-compression), [BREACH](https://www.breachattack.com/)
