# 0113. API-Vertrag und Geschwindigkeit der Windows-App: Pfade prüfen, komprimieren, zwischenspeichern; kein Rust

- **Status:** angenommen
- **Datum:** 06.12.2026
- **Entschieden von:** Auftraggeber (Auftrag „Alle empfohlenen Punkte in ein ADR“ und „Angenommen, setz Punkt 2 und 3 um“, 06.12.2026), Ausarbeitung Claude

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
   - `AddResponseCompression` mit Brotli und gzip, Stufe `Fastest`, `EnableForHttps = true`, für `application/json` und `application/problem+json` (`src/AispaStudio.Api/System/ApiCompression.cs`). Die Komprimierung liegt in der API und nicht im Proxy, damit sie auch im Einzelplatz und auf Azure wirkt.
   - **Nur die Team-API.** Ihr Anmelde-Cookie ist `SameSite=Strict`, eine fremde Seite kann die Anfragen also nicht mit dem Cookie auslösen. Das ist die Voraussetzung, unter der eine komprimierte Antwort mit Geheimnis über ihre Länge etwas verraten könnte (BREACH). Es gilt nur, wenn AISPA auf einer eigenen Site läuft. Liegt unter derselben Hauptdomain fremder Inhalt (z. B. `www.mein-spa.at` neben `buchen.mein-spa.at`), sendet der Browser das Cookie auch von dort. Die API komprimiert deshalb nur Anfragen ohne `Sec-Fetch-Site` (Windows-App) oder mit `same-origin` oder `none`.
   - **Nie komprimiert:** Anmeldung (`/api/auth`), Kopplung und Sitzung der Anzeigen (`/api/display`), der ganze Kundenbereich (`/api/online`, Cookie nur `Lax`, Tokens in vielen Antworten), Webhooks (`/api/hooks`), Betreiber (`/api/operator`), jeder Endpunkt mit dem Rate-Limit `online-sensitive` und jeder Endpunkt mit `.WithoutCompression()` (für Geheimnisse, die kein Vertragstyp ausweist). Antworttypen mit Geheimnis tragen in `AispaStudio.Contracts` das Attribut `[SecretInBody]`. Die API nimmt jeden Endpunkt aus, dessen Antworttyp es enthält, auch verschachtelt. Ein Endpunkt ohne bekannten Antworttyp bleibt unkomprimiert. Gekennzeichnet sind heute Einladung, Gerätecode, Kopplung der Anzeige, Fiskal-Registrierung, Anamnese-Link und Papierbogen, Kalender-Feed, Kalender-Abo, Zahlungskonto (Einrichtungslink von Stripe), Gutscheinbestellung, Anzahlung und Kartenhinterlegung (Zahlungslinks von Stripe) und die Bestätigungen von Gutscheinkauf, Warteliste und Online-Buchung.
   - **Gutscheincodes bleiben komprimiert.** Sie stehen in Belegen und Listen der Kassa und auf jedem Ausdruck. Die Abfrage nach Code antwortet nur auf den ganzen Code und spiegelt keine Teileingabe.
   - Nicht betroffen sind `/hubs/` (SignalR), Seiten und Dateien der Oberfläche und alles, was nicht JSON ist (PDF, XLSX, DOCX, ZIP, Bilder, ESC/POS).
   - Die Windows-App setzt im `HttpClientHandler` `AutomaticDecompression = DecompressionMethods.Brotli | DecompressionMethods.GZip`.
   - `ApiCompressionTests` prüfen: Liste der Team-API mit `br` und mit `gzip` komprimiert und lesbar; `/api/v1/auth/me`, Anfragen mit `Sec-Fetch-Site: same-site` oder `cross-site`, der Kalender-Feed und eine Anfrage ohne `Accept-Encoding` unkomprimiert; ein Scan über alle Endpunkte, der jeden Endpunkt mit gekennzeichnetem Antworttyp als ausgenommen nachweist; ein Wächter, der jede Text-Eigenschaft auf `Token`, `Secret`, `Password`, `Url`, `Link` oder `Path` in einem Antworttyp ohne Kennzeichen meldet, sofern sie nicht mit Grund in `NotSecret` steht.
   - Der Service Worker von „Mein Tag“ legt den Tagesplan ohne `Content-Encoding` und `Content-Length` der Netzantwort ab (`web/public/mein-tag/sw.js`, Test `web/src/myday/sw.test.ts`).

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

- **Umgesetzt (06.12.2026):** Punkt 2 (`tests/AispaStudio.Api.Tests/DesktopApiPathTests.cs`) und Punkt 3 (`src/AispaStudio.Api/System/ApiCompression.cs`, `Program.cs`, `HttpApiClient.CreateTransport`, Tests in `ApiCompressionTests`). Der Pfad-Test fand beim ersten Lauf keine Abweichung: 632 der 637 Pfad-Literale sind geprüft. Die übrigen fünf Fundstellen deckt die Ausnahmeliste mit Grund ab: drei Präfixe des Offline-Stands und der Endpunkt `api/auth/dev/accounts`, der nur in Development besteht und nicht im Dokument steht.
- **Grenzen des Pfad-Tests (Stand 06.12.2026, erste Fassung):** Ein interpolierter Teil passte auf jedes Segment, also auch auf eine Aktion wie `{decision}`. Pfade, die erst zur Laufzeit zusammengesetzt werden, sah er nicht. Beides behebt Paket 2.
- **Paket 2, Vertrag geschärft (06.12.2026):**
  - **Dokument:** `System/OpenApiContract.cs` beschreibt, was die API wirklich antwortet. Jeder Fehler ohne Rumpf bekommt `application/problem+json` mit `ProblemDetails` (wie `AddProblemDetails` mit `UseStatusCodePages` zur Laufzeit). Jeder Endpunkt mit Anmeldung und jeder, der selbst `Unauthorized` zurückgibt, nennt 401 über die gemeinsame Antwort `components/responses/Unauthorized` (589 Operationen). Dateien beschreibt `.ProducesFile(…)` als Binärdaten, ohne Angabe `application/octet-stream`, wenn der Handler eine Datei zurückgibt (`.Produces(200, contentType: …)` allein beschreibt keinen Rumpf). Vorher hatten 42 Operationen keine Erfolgsantwort und 8 eine 200 ohne Rumpf; jetzt hat jede Operation eine Erfolgsantwort, und nur `UnsubscribeOneClick` (RFC 8058) antwortet bewusst ohne Rumpf. Die Passkey-Optionen haben die Schemas `PasskeyRequestOptions` und `PasskeyCreationOptions`; das Web holt sie über `api.POST` statt über `fetch`.
  - **Web:** `web/src/api/problem.ts` ersetzt sechs eigene Umwandlungen des Fehlerrumpfs.
  - **Windows-App:** Sieben Aufrufe mit `<object>` lesen jetzt den Typ aus `AispaStudio.Contracts`.
  - **Pfad-Test:** liest Windows-App und `AispaStudio.Client` als Syntaxbaum (Roslyn ohne semantisches Modell, Paket `Microsoft.CodeAnalysis.CSharp`). 657 Pfad-Literale sind großzügig geprüft. 614 Aufrufe sind streng geprüft: Pfad und Methode, ein Loch passt nur auf einen Pfadparameter, und ein Aufruf mit `<object>` auf eine Operation mit JSON-Schema ist ein Fehler. Von 106 zusammengesetzten Pfaden löst der Test 100 auf (Felder, lokale Variablen, Tupel, Hilfsmethoden, Parameter über alle Aufrufstellen). Sechs stehen mit Grund in der Ausnahmeliste, dazu der Aktionswert in `ClosuresViewModel` mit seinen zwei Werten und `api/auth/dev/accounts`.
  - **Neue Tests:** `OpenApiContractTests` (Regeln über das ganze Dokument, Laufzeit-Stichprobe für 404 und 401 als ProblemDetails und für die Schlüssel der Passkey-Optionen), `problem.test.ts`, `passkeys.test.ts`.
- **Punkt 7.2 begonnen (06.12.2026), ohne Traces, nach Durchsicht des Codes:** Neuer Endpunkt `GET /api/locations/{id}/calendar/days?date=…&days=1..7` (`CalendarDayReader`, auch hinter dem Endpunkt für einen Tag). Die 7-Tage-Ansicht und das Vorladen brauchen damit einen Aufruf statt sieben; der lokale Stand legt die Tage weiter einzeln ab. Kalender, Team, Lager, Behandlungen und Kassa laden ihre voneinander unabhängigen Abfragen gleichzeitig statt nacheinander; die Zahl der Aufrufe bleibt dort gleich, die Wartestufen sinken. Zahlen im [PR-Protokoll](../umsetzung/pr-protokoll.md). „Mein Tag“ (Woche) lud schon gleichzeitig und bleibt unverändert. Operationen ohne Client sind in [api-ohne-client.md](../umsetzung/api-ohne-client.md) gesammelt, gelöscht ist nichts.
- **Punkt 8 ersetzt durch [ADR 0114](0114-typisierte-routen-fuer-schreibende-aufrufe.md) (06.12.2026):** kein fremder Generator, dafür Typ- und Query-Prüfung im Pfad-Test und eine eingecheckte Routen-Datei für schreibende Aufrufe.
- **Offen:** Punkt 4 (ETags), Punkt 5 (Source-Generation), Punkt 7.2 für weitere Masken und Punkt 7.3, sobald Traces aus einem Spa mit echten Daten vorliegen. Neue Antworttypen mit Geheimnis bekommen `[SecretInBody]`. Der Wächter erkennt nur Namen; Felder wie `Code` oder `Key` bleiben Sache der Durchsicht.
- **Neue Pakete:** keine für die API. `Microsoft.AspNetCore.ResponseCompression` gehört zum Framework. Der Pfad-Test nennt `Microsoft.CodeAnalysis.CSharp` 5.0.0 ausdrücklich; die Fassung kam über Wolverine und EF Core Design schon mit.
- **Unberührt:** [ADR 0085](0085-api-version-in-den-pfaden.md) (Version im Pfad, Offline-Stand behält `api/…`), [ADR 0005](0005-offline-windows-app-am-empfang.md) (Offline-Betrieb), [ADR 0016](0016-hosting-azure-portabel.md) (Hosting).

## Quellen

- Durchsicht vom 06.12.2026: `web/openapi/aispa-api.json`, `src/AispaStudio.Client/HttpApiClient.cs`, `src/AispaStudio.Client/IAispaApi.cs`, `src/AispaStudio.Api/Program.cs`, `compose.https.yaml`, `docker/nginx.conf`
- [ADR 0006](0006-backend-modularer-monolith.md), [ADR 0085](0085-api-version-in-den-pfaden.md), [ADR 0110](0110-welcher-test-wohin.md)
- [Response compression in ASP.NET Core](https://learn.microsoft.com/aspnet/core/performance/response-compression), [BREACH](https://www.breachattack.com/)
