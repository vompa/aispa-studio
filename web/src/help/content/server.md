---
art: einstellung
bereich: Betrieb
oberflaeche: verwaltung
rollen: inhaber, manager
---
# Server-Einstellungen

Diese Seite beschreibt jede Einstellung, die der AISPA-Server beim Start liest. Die Seite ist für die Person, die den AISPA-Server betreibt. Wer den Server nicht selbst betreibt, gibt diese Seite an die IT-Betreuung weiter.

Gemeint ist ein eigener Server mit Docker oder eine andere Installation der API. Beim Einzelplatz setzt die Windows-App die nötigen Werte selbst. Dort ist diese Seite nur zum Nachschlagen oder für Sonderfälle nötig.

Alles, was das Spa selbst in der Oberfläche einstellt, steht in den anderen Hilfethemen. Dazu gehören Standorte, Online-Regeln je Standort, Zahlungskonto und eigene Postfächer. Hier geht es nur um Einstellungen des Servers.

## Werte setzen {#werte-setzen}

Jede Einstellung hat einen Schlüssel aus Abschnitt und Name, getrennt durch Doppelpunkte. Ein Beispiel ist `Mail:Smtp:Host`. Beim Schlüssel ist es gleich, ob er groß oder klein geschrieben ist. Für einen Wert gibt es mehrere Wege. Gibt es ihn mehrfach, gilt der spätere in dieser Reihenfolge:

1. `appsettings.json` neben dem Programm, für alle Umgebungen.
2. `appsettings.Development.json` oder `appsettings.Production.json`, je nach Umgebung in `ASPNETCORE_ENVIRONMENT`.
3. User-Secrets, nur in der Entwicklungsumgebung.
4. Umgebungsvariablen, zum Beispiel in Docker oder im Windows-Dienst.
5. Befehlszeilenargumente.

Nach jeder Änderung den Server neu starten. Der Server liest die Werte nur beim Start.

### Als Umgebungsvariable {#umgebungsvariablen}

In Umgebungsvariablen steht statt jedes Doppelpunkts ein doppelter Unterstrich. `Mail:Smtp:Host` heißt dort `Mail__Smtp__Host`. `OnlineVouchers:Stripe:Connect` heißt dort `OnlineVouchers__Stripe__Connect`. In Docker Compose steht das unter `environment:`, zum Beispiel `Mail__Smtp__Host: smtp.example.at`.

### In der Entwicklung mit User-Secrets {#user-secrets}

Auf einem Entwicklungsrechner gehören Schlüssel in die User-Secrets. Die User-Secrets liegen im Benutzerprofil, nicht im Projektordner:

- `dotnet user-secrets set "Ai:Claude:ApiKey" "<schlüssel>" --project src/AispaStudio.Api`
- `dotnet user-secrets list --project src/AispaStudio.Api` zeigt, was gesetzt ist.

User-Secrets gelten nur, wenn die Umgebung `Development` ist.

### Listen {#listen}

Einstellungen mit mehreren Werten bekommen einen Index. Ein Beispiel ist `OnlineVouchers:SuggestedAmounts`. Die Schlüssel lauten dann `OnlineVouchers:SuggestedAmounts:0`, `OnlineVouchers:SuggestedAmounts:1` und so weiter. Als Umgebungsvariable heißt das `OnlineVouchers__SuggestedAmounts__0`. In `appsettings.json` steht eine normale JSON-Liste.

### Geheimnisse {#geheimnisse}

Diese Werte gehören nie in eine Datei im Repository, auch nicht in `appsettings.json`:

- API-Schlüssel
- Passwörter
- Verbindungszeichenfolgen mit Passwort
- die Schlüssel für Gesundheitsdaten

Diese Werte kommen in einen Geheimnisspeicher oder in Umgebungsvariablen. Die Umgebungsvariablen kommen zum Beispiel aus einer Datei `.env`, die nicht ins Repository kommt. In der Entwicklung kommen die Werte in die User-Secrets. Die Beispielwerte in `appsettings.Development.json` sind nur für die Entwicklung. Im Echtbetrieb dürfen sie nie gelten.

## Grundbetrieb {#grundbetrieb}

### Umgebung {#umgebung}

`ASPNETCORE_ENVIRONMENT` gibt es nur als Umgebungsvariable. Erlaubt sind `Development` oder `Production`. Ohne Angabe gilt `Production`. Nur in `Development` gilt Folgendes:

- `appsettings.Development.json` und die User-Secrets gelten.
- Es gibt die Anmeldung mit Testkonten ohne Passkey.
- Es gibt das Test-Postfach der Terminannahme.
- Es gibt die Health-Endpunkte unter `/health` und `/alive`. Im Betrieb gibt es sie nur mit `Hosting:HealthEndpoints`.
- Es gibt das OpenAPI-Dokument.
- Mails und Kurznachrichten ohne eingerichteten Versand landen im Log.

Ein öffentlich erreichbarer Server läuft immer mit `Production`.

`ASPNETCORE_URLS` ist eine Umgebungsvariable mit Adresse und Port, an denen die API Anfragen annimmt. Das Docker-Image setzt `http://+:8080`. Davor gehört ein Webserver mit HTTPS, zum Beispiel nginx. Dieser Webserver liefert auch die Web-Oberfläche aus. Mit Docker Compose übernimmt das Caddy, siehe [HTTPS mit Caddy](#https).

### Datenbank {#datenbank}

- `ConnectionStrings:aispadb`: Verbindung zur PostgreSQL-Datenbank, zum Beispiel `Host=db;Database=aispadb;Username=aispa;Password=<passwort>`. Die Einstellung ist Pflicht. Ohne sie startet der Server nicht.
- Die Datenbank `aispadb` muss vor dem ersten Start existieren. `ConnectionStrings:aispadb` enthält ein Passwort. Deshalb nur als Umgebungsvariable oder aus dem Geheimnisspeicher setzen.
- Unter Aspire setzt der AppHost `ConnectionStrings:aispadb` selbst.
- `Database:MigrateOnStartup`: `true` oder `false`, Standard `false`. In der Umgebung `Development` gilt `true`, auch mit `compose.yaml`.
- Mit `Database:MigrateOnStartup` = `true` bringt der Server beim Start die Datenbank auf den neuesten Stand. Das betrifft beide Datenbankbereiche und das Änderungsprotokoll für den Abgleich. Mit `DataProtection:Store` = `Database` betrifft es auch den Schlüsselring.

### Datenbank aktualisieren {#datenbank-aktualisieren}

- Ohne `Database:MigrateOnStartup` mit dem Befehl `migrate` migrieren, siehe unten. Für einen einzelnen Server ist `true` der einfachste Weg. Die Windows-App setzt es immer.
- Laufen mehrere Instanzen, migriert besser ein eigener Lauf mit `migrate` je Update. Die Instanzen laufen dann ohne `Database:MigrateOnStartup`.

### Der Befehl migrate {#befehl-migrate}

- Befehl `migrate`: `dotnet AispaStudio.Api.dll migrate` bringt die Datenbank auf den neuesten Stand. Danach beendet sich der Befehl, ohne den Server zu starten.
- Der Befehl `migrate` erfasst beide Datenbankbereiche und das Änderungsprotokoll für den Abgleich. Mit `DataProtection:Store` = `Database` erfasst er auch den Schlüsselring samt Übernahme aus `DataProtection:ImportFolder`.
- Der Befehl `migrate` nimmt dieselbe Konfiguration wie der Server, mindestens `ConnectionStrings:aispadb`.
- Im Docker-Image hängt `docker compose run --rm api migrate` oder `docker run … <image> migrate` das Wort an den Start der API an.
- Der Exitcode von `migrate` ist 0 bei Erfolg und 1, wenn die Migration scheitert. Beispiele für einen Konfigurationsfehler vor dem Start sind keine Verbindung oder eine ungültige Rolle. Ein solcher Fehler endet mit einem anderen Code ungleich 0.

### Sperre und Wiederholung {#migrate-sperre}

- Eine Sperre in der Datenbank sorgt dafür, dass gleichzeitige Läufe nacheinander ablaufen. Das gilt auch für den Befehl neben einer Instanz mit `Database:MigrateOnStartup`.
- Ein Lauf, der auf einen anderen warten muss, meldet „Warte auf die Migrationssperre“. Er wartet ohne Zeitlimit, bis der andere Lauf fertig ist. Strg+C bricht den wartenden Lauf ab.
- Trotzdem gehört je Update ein Lauf von `migrate`.
- Die Datenbank `aispadb` muss vor `migrate` existieren. Der Befehl legt sie nicht an, sondern bricht mit einer Meldung ab. So erzeugt ein Tippfehler im Namen keine zweite, leere Datenbank.
- Der Befehl `migrate` darf beliebig oft laufen. Das Schema von Wolverine legt jede Instanz weiter selbst beim Start an.
- Beim ersten Lauf fehlt die Verlaufstabelle noch. Solange sie fehlt, schreibt Entity Framework Zeilen mit „fail:“ ins Protokoll.
- Die Zeilen mit „fail:“ sind kein Fehler. Der Lauf endet trotzdem mit 0.

### Beispieldaten {#beispieldaten}

- `Database:SeedDemoData`: `true` oder `false`, Standard `false`. Die Einstellung legt beim Start in einer leeren Datenbank das Beispiel-Spa mit Testdaten an.
- Mit `Database:SeedDemoData` dauert der erste Start rund eine halbe Minute. Das Einspielen läuft im Hintergrund. `GET /api/v1/system/status` meldet den Stand (`startup`).
- Ist das Einspielen abgebrochen, meldet der Server „Beispieldaten unvollständig“ und löscht nichts. Dann die Datenbank leeren.
- `Database:SeedDemoData` ist nur für Entwicklung und Vorführung, nie für den Echtbetrieb.
- `DemoData:WeeksBack`: Wochen Vergangenheit für die Beispieldaten, Standard `8`. Die Einstellung gilt nur mit `Database:SeedDemoData`.
- `DemoData:WeeksAhead`: Wochen in die Zukunft für die Beispieldaten, Standard `4`. Die Einstellung gilt nur mit `Database:SeedDemoData`.
- `DemoData:Mode`: `Bulk` oder `Services`, Standard `Bulk`. Die Einstellung gilt nur mit `Database:SeedDemoData`.
- Mit `Bulk` erzeugt der Server den Verlauf der Beispieldaten im Speicher. Er spielt ihn mit einem `COPY` je Tabelle ein. Das dauert rund 20 Sekunden.
- Mit `Services` bucht und kassiert der Server jeden Schritt über die Dienste wie im Betrieb. Das dauert rund 12 Minuten und dient nur zum Vergleichen.

### Protokoll und Überwachung {#protokoll}

- `Logging:LogLevel:Default`: wie viel der Server ins Protokoll schreibt, Standard `Information`. Erlaubt sind `Trace`, `Debug`, `Information`, `Warning`, `Error`, `Critical` und `None`.
- Für einzelne Bereiche gibt es eigene Einstellungen. Ein Beispiel ist `Logging:LogLevel:Microsoft.AspNetCore` mit dem Standard `Warning`.
- `OTEL_EXPORTER_OTLP_ENDPOINT` ist eine Umgebungsvariable mit der Adresse eines OpenTelemetry-Sammlers. Ist sie gesetzt, schickt der Server Protokoll, Messwerte und Ablaufspuren dorthin. Ohne Angabe schickt der Server nichts dorthin.
- `AllowedHosts`: Hostnamen, unter denen der Server antwortet, getrennt durch Strichpunkt. Standard `*` (alle). Hinter einem Webserver, der den Host prüft, reicht das.

## Betriebsart und Module {#betriebsart}

- `Hosting:Standalone`: `true` oder `false`, Standard `false`. `true` ist der Einzelplatz-Betrieb der Windows-App: Anmeldung mit Benutzername und Passwort, Einrichtung beim ersten Start, alle Webmodule aus. Die Windows-App schaltet die Terminannahme dort selbst ein, solange keine zentrale Datenbank eingetragen ist.
- Bei `Hosting:Standalone` ist `false` der Server-Betrieb: Anmeldung mit Passkey, Einladungen per Link, alle Webmodule an.
- `Hosting:Role`: `All`, `Api` oder `Worker`, Standard `All`. Die Rolle ist nur für den Server-Betrieb mit mehreren Instanzen.
- Die Rolle `All` beantwortet Anfragen und führt die Hintergrundläufe aus, wie bisher. Zu den Hintergrundläufen gehören Zahlungsabgleich, Postfachabruf, Erinnerungen und Aufräumen.
- Die Rolle `Api` beantwortet Anfragen und startet diese Hintergrundläufe nicht. Die Mail-Queue mit ihren KI-Aufrufen gibt sie an den Worker weiter. Das gilt auch für **Postfach prüfen** im Postfach, siehe [Mail-Queue mit mehreren Instanzen](#mail-queue).
- Die Rolle `Worker` führt nur die Hintergrundläufe aus. Mit der Rolle `Worker` läuft genau eine Instanz.
- Die Rolle `Worker` beantwortet außer den Health-Endpunkten nichts. Im Betrieb gibt es die Health-Endpunkte nur mit `Hosting:HealthEndpoints`.
- Im Einzelplatz gilt immer `All`. Eine andere Rolle zusammen mit `Hosting:Standalone` bricht den Start mit einer Meldung ab.
- `Hosting:Role` nimmt die drei Namen groß oder klein geschrieben an.
- Beim Start steht die Rolle mit den zuständigen Hintergrunddiensten im Protokoll. Ein Dienst, den sein eigener Schalter abschaltet (zum Beispiel `Reminders:PollSeconds=0`), steht trotzdem in der Liste.
- `Hosting:HealthEndpoints`: `true` oder `false`, Standard `false`. Leer gilt als `false`. Jeder andere Wert (zum Beispiel `1` oder `yes`) bricht den Start ab.
- Ohne Angabe von `Hosting:HealthEndpoints` gibt es `/health` und `/alive` nur in `Development`. Mit `true` antwortet jede Instanz in jeder Umgebung, auch die mit `Hosting:Role=Worker`. Das ist für die Proben von Container Apps, Kubernetes oder einem Load Balancer.
- `/alive` ist die Lebendprüfung. Die Lebendprüfung antwortet mit 200, solange der Prozess Anfragen annimmt.
- `/health` ist die Bereitschaftsprüfung. Die Bereitschaftsprüfung antwortet mit 200 und `Healthy`, wenn die Instanz Anfragen bedienen kann.
- `/health` antwortet mit 503 und `Unhealthy`, solange der Server das Beispiel-Spa einspielt. Dasselbe gilt, solange die Datenbank nicht erreichbar ist, und nach einem gescheiterten Start.
- Mit `Database:MigrateOnStartup` wartet der Start die Migration ab, bevor der Server Anfragen annimmt. In dieser Zeit antwortet die Instanz gar nicht, auch `/alive` nicht. Im Betrieb deshalb den Befehl `migrate` nutzen oder der Startprobe genug Zeit geben.
- `/health` und `/alive` melden nur den Status als Text: `Healthy`, `Degraded` oder `Unhealthy`. Namen oder Beschreibungen der Prüfungen melden sie nie.
- Die Health-Endpunkte haben keine Anmeldung und kein Rate Limit. Deshalb darf Port `8080` der Instanz nicht öffentlich erreichbar sein.
- Jeder Abruf von `/health` fragt die Datenbank zweimal ab. Deshalb dürfen die Proben nicht zu oft laufen.
- Die Proben kommen aus dem internen Netz der Plattform direkt an die Instanz. Der Weg führt nicht über nginx.
- Öffentlich geht es nur über nginx oder den Ingress, der `/health` und `/alive` nicht weitergibt. nginx antwortet dort mit 404.
- Ist `AllowedHosts` nicht `*`, müssen die Proben einen erlaubten Host senden. In Kubernetes geht das mit `httpGet.httpHeaders` mit `Host`. Sonst antworten beide Endpunkte mit 400.
- Eine nicht bereite Instanz schreibt je Probe und je nicht bestandener Prüfung eine Protokollzeile. Die Zeile hat die Stufe `Error` und kommt von `DefaultHealthCheckService`. Ohne Datenbank sind es mindestens zwei Zeilen.
- Die Einstellung `Logging:LogLevel:Microsoft.Extensions.Diagnostics.HealthChecks.DefaultHealthCheckService` ändert die Stufe dieser Zeilen.
- Im Einzelplatz bricht `Hosting:Standalone` zusammen mit `Hosting:HealthEndpoints` den Start mit einer Meldung ab.
- Im Docker-Image fehlen `curl` und `wget`. Ein `HEALTHCHECK` im Image braucht ein eigenes Werkzeug.
- `Live:Backplane`: `None` oder `Redis`, Standard `None`. Leer gilt als `None`, die Schreibweise spielt keine Rolle. Jeder andere Wert (zum Beispiel `1` oder `true`) bricht den Start ab.
- Live-Meldungen betreffen Termine im Kalender, die Tafel im Pausenraum, den Posteingang und den Betrieb. Ohne Backplane erreicht eine Live-Meldung nur die Clients, die mit derselben Instanz verbunden sind. Mit einer Instanz genügt das.
- Mit `Redis` verteilt Redis jede Meldung an alle Instanzen, auch an die des Workers. Der Worker erledigt zum Beispiel den Postfach-Abruf und die Freigabe ungesicherter Buchungen.
- Mit `Redis` ist `ConnectionStrings:redis` Pflicht, zum Beispiel `redis-host:6379,password=…`. Fehlt sie oder ist sie ungültig, bricht der Start ab. Auch `Redis` zusammen mit `Hosting:Standalone` bricht den Start ab.
- Alle Instanzen einschließlich des Workers brauchen denselben Redis. Beim Start steht eine Zeile im Protokoll. Die Verbindungszeichenfolge steht dort nie.
- Einzelheiten zur Backplane stehen unter [Live-Meldungen mit mehreren Instanzen](#live-backplane).
- `Modules:OnlineBooking`: Online-Buchung und Kundenbereich.
- `Modules:BookingIntake`: KI-Terminannahme über Mail, SMS, WhatsApp und Anrufe.
- `Modules:Assistant`: Assistent in der Oberfläche.
- `Modules:Reminders`: Terminerinnerungen.
- `Modules:Rebooking`: Wiederbuchungs-Hinweise (Werbe-Mail einige Wochen nach der letzten Behandlung).
- `Modules:Benchmark`: Vergleich mit anderen Spas.

Jedes Modul nimmt `true` oder `false`. Ohne Angabe ist es im Server-Betrieb an und im Einzelplatz aus. Ein ausgeschaltetes Modul antwortet mit „Dieses Modul ist ausgeschaltet.“. Zusätzlich gilt die Abo-Stufe des Spas. Ein Modul außerhalb der Stufe des Spas bleibt für dieses Spa gesperrt, auch eingeschaltet.

### Hinter Proxy oder Ingress {#proxy}

Vor der API kann ein Proxy, ein Load Balancer oder ein Ingress stehen. Die API sieht dann von sich aus nur dessen Adresse und `http`. Die Zahl der Anfragen je Adresse zählt dann alle Kundinnen und Kunden zusammen. Das betrifft die Online-Buchung und die Anmeldung am Gerät. Außerdem fehlt `Secure` an den Cookies. Mit dem Schalter `Hosting:ForwardedHeaders:Enabled` (siehe unten) übernimmt die API Adresse und Schema aus `X-Forwarded-For` und `X-Forwarded-Proto`. Das gilt nur für Proxys, denen die API vertraut.

- `Hosting:ForwardedHeaders:Enabled`: `true` oder `false`, Standard `false`. Ohne Angabe bleibt alles wie bisher. Die Einstellung gilt nur im Server-Betrieb.
- Mit `Hosting:Standalone` bricht `Hosting:ForwardedHeaders:Enabled` den Start ab. Der Grund: Der Einzelplatz erlaubt Einrichtung und Passwort-Wiederherstellung nur vom eigenen PC. Ein gefälschtes `X-Forwarded-For: 127.0.0.1` umgeht sonst diese Prüfung.
- `Hosting:ForwardedHeaders:KnownNetworks`: Liste der Netze mit Präfixlänge, deren Proxys die API vertraut. Ein Beispiel ist das Netz des Ingress, `10.0.8.0/24`.
- Das Netz in `KnownNetworks` so eng wie möglich wählen. Netze mit einer Präfixlänge unter 8 (zum Beispiel `0.0.0.0/0`) lehnt der Start ab.
- Mehrere Netze in `KnownNetworks` mit `:0`, `:1` oder in einem Text mit Kommas eintragen. Jeder Eintrag ist die Adresse ohne Hostanteil, dann `/` und die Präfixlänge. Ein anderer Eintrag bricht den Start mit einer Meldung ab.
- `Hosting:ForwardedHeaders:KnownProxies`: Liste einzelner Proxy-Adressen, zum Beispiel `10.0.0.5`.
- `Hosting:ForwardedHeaders:ForwardLimit`: Zahl der Proxys, die hintereinander vor der API stehen. Erlaubt ist eine ganze Zahl ab 1, Standard `1`. Stehen Ingress und nginx hintereinander, ist es `2`.

Ohne `KnownNetworks` und `KnownProxies` vertraut die API nur Loopback (`127.0.0.1`, `::1`). Eine Einstellung „allen vertrauen“ gibt es nicht. Kopfzeilen von jedem anderen Absender ignoriert die API. Wer zu große Netze einträgt, vertraut jedem Rechner darin. Dort kann jemand die Adresse eines beliebigen Kunden vortäuschen. So umgeht er das Rate Limit. Deshalb nur das Netz des Proxys eintragen, nicht das ganze Firmennetz. Mit `ForwardLimit` 2 gehören die Adresse von nginx **und** das Netz des Ingress hinein.

Beispiel für Docker Compose mit einem Proxy: Das nginx aus dem Docker-Image steht direkt vor der API. Eine zusätzliche Compose-Datei gibt dem Netz ein festes Subnetz. Der Dienst `web` (nginx) bekommt dort eine feste Adresse, zum Beispiel `10.200.0.10`. Nur diese Adresse gilt als Proxy:

```
Hosting__ForwardedHeaders__Enabled=true
Hosting__ForwardedHeaders__KnownProxies=10.200.0.10
```

Ein ganzes Docker-Netz wie `172.16.0.0/12` eignet sich nicht. Es enthält das Gateway und jeden Nachbarcontainer. Verbindungen über einen veröffentlichten API-Port kommen im Container von der Gateway-Adresse an (zum Beispiel `172.17.0.1`). Wer die API so an nginx vorbei erreicht, gilt dann als vertrauter Proxy. Er kann dann seine Adresse frei wählen. Mit `Enabled` deshalb den API-Port nicht veröffentlichen. Anderer Weg: nur `KnownProxies` mit der festen Adresse von nginx verwenden.

Beispiel für Container Apps oder einen anderen Ingress vor dem nginx, also mit zwei Proxys: `ForwardLimit` auf `2` setzen. In `KnownNetworks` zusätzlich das Netz des Ingress eintragen. Dieses Netz hängt vom Betreiber ab und steht nicht in der Hilfe. Das Netz aus der Umgebung ermitteln.

Das nginx aus `docker/nginx.conf` setzt `X-Forwarded-For` und `X-Forwarded-Proto`. Das gilt für `/api/`, `/hubs/` und die Unteranfrage der Buchungsseite. Ein `X-Forwarded-Proto` übernimmt nginx nur von einem Ingress davor. Das Netz dieses Ingress steht in `docker/nginx.conf` im Block `geo` (`$from_ingress`). Ohne Eintrag gilt immer das Schema der Verbindung zu nginx, nie der Wert eines Clients.

Davon hängen ab:

- das Rate Limit je Adresse
- `Secure` an den Cookies der Anmeldung (`aispa.auth`, Kunden-Cookies, Gerät, Anzeige)
- die Adresse der Rückkehr (`redirect_uri`) bei Google und Apple
- die Signaturadresse der SMS- und Twilio-Webhooks ohne `TextChannels:Twilio:WebhookUrl`

Passkeys hängen nicht davon ab. Die Prüfung vergleicht den Ursprung aus den Daten des Browsers mit dem `Origin` der Anfrage. Der Ingress muss deshalb `Host` und `Origin` unverändert durchreichen. Im Betrieb mit mehreren Instanzen `Passkeys:ServerDomain` fest setzen und `TextChannels:Twilio:WebhookUrl` eintragen. Der Grund: Die API wertet `X-Forwarded-Host` nicht aus. Außerdem reicht nginx den `Host` des Clients ungeprüft weiter.

Die Umgebungsvariable `ASPNETCORE_FORWARDEDHEADERS_ENABLED` von ASP.NET Core nicht setzen. Der Schlüssel dazu heißt `ForwardedHeaders_Enabled`. Diese Variable leert die Listen. ASP.NET Core vertraut dann jedem Absender. Ist die Variable gesetzt, bricht mit `Hosting:Standalone` der Start ab. Im Server-Betrieb steht dann eine Warnung im Protokoll. Mit `Hosting:ForwardedHeaders:Enabled` gelten trotzdem nur die eingetragenen Netze.

### Live-Meldungen mit mehreren Instanzen {#live-backplane}

Kalender, Tafel im Pausenraum und Posteingang aktualisieren sich über eine Live-Verbindung. Bei mehreren Instanzen ist jeder Client mit einer davon verbunden. Eine Änderung entsteht aber oft an einer anderen Instanz oder im Worker. Mit `Live:Backplane=Redis` gehen alle Meldungen über einen gemeinsamen Redis. Jeder Client bekommt sie dann, egal mit welcher Instanz er verbunden ist.

#### Redis absichern {#redis-absichern}

- Redis nur im internen Netz der Instanzen erreichbar machen, nie öffentlich. Ein Passwort setzen (`password=…` in der Verbindungszeichenfolge). Außerhalb des eigenen Hosts zusätzlich `ssl=true` setzen.
- Die Meldungen über Redis tragen Termine mit Gastnamen. Redis speichert sie nicht (Pub/Sub). Ein Volume und eine Sicherung braucht Redis nicht.
- Das Kennwort für Redis ohne Komma wählen. Ein Komma trennt in der Verbindungszeichenfolge die Endpunkte.
- Bei einem Komma im Kennwort zählt der Rest des Kennworts als Adresse. Dieser Rest kann dann in Meldungen und im Protokoll stehen.
#### Zeitlimits und Präfix {#redis-zeitlimits}

- Die Zeitlimits für Redis sind standardmäßig 1 s für den Verbindungsaufbau. Für Befehle sind es 2 s. So blockiert ein Ausfall die Instanz nicht lange.
- Für einen verwalteten Redis mit TLS sind höhere Zeitlimits in der Verbindungszeichenfolge möglich. Das betrifft etwa Verbindungen über Zonen hinweg. Ein Beispiel ist `connectTimeout=4000,asyncTimeout=6000`, in Millisekunden.
- Die Kanäle in Redis haben das Präfix `aispa`. Zwei Installationen brauchen je einen eigenen Redis oder ein eigenes `channelPrefix=`. Das gilt zum Beispiel für Test und Betrieb oder für zwei Kunden. Sonst kommen die Meldungen der einen Installation bei den Clients der anderen an.
- Das eigene `channelPrefix=` steht in der Verbindungszeichenfolge, zum Beispiel `redis-host:6379,password=…,channelPrefix=kunde2`.
#### Sticky Sessions am Ingress {#redis-sticky-sessions}

- Die Windows-App und die Tafel legen den Transport nicht fest. Fallen WebSockets aus (Proxy, Firewall), wechseln sie auf Server-Sent Events oder Long Polling.
- Bei Server-Sent Events und Long Polling gehören mehrere Anfragen zu einer Verbindung. Diese Anfragen müssen dieselbe Instanz erreichen, sonst bricht die Verbindung ab.
- Der Ingress braucht deshalb Session-Affinität. In Azure Container Apps ist das `stickySessions` mit `affinity: sticky`.
- Die Session-Affinität in Azure Container Apps läuft über ein Cookie. Diese Affinität gibt es nur im Einzel-Revisionsmodus und mit Ingress für Web-Anfragen.
- Auch zwischen nginx und mehreren API-Instanzen braucht `/hubs/` eine feste Zuordnung. `compose.scale.yaml` nutzt dafür `hash $remote_addr;`, siehe [Mehrere Instanzen mit Docker Compose](#compose-scale).
- Steht ein Ingress vor nginx, sieht nginx nur dessen Adresse. Dann landen alle Clients auf einer Instanz. In diesem Fall muss der Ingress die Zuordnung übernehmen.
- Die Backplane ersetzt die Session-Affinität nicht. Die Backplane verteilt die Meldungen, die Verbindung selbst bleibt an einer Instanz.
#### Wenn Redis ausfällt {#redis-ausfall}

- Fällt Redis aus, läuft die Instanz weiter und verbindet im Hintergrund neu. Es fehlen nur die Live-Meldungen.
- Eine Live-Meldung, die während des Ausfalls von Redis entsteht, geht verloren. Der Server wiederholt sie nicht. Buchungen und alle anderen Anfragen funktionieren.
- Die Ansicht zeigt die Änderung erst beim nächsten Laden (Seitenwechsel, Neuladen) oder Neuverbinden der Live-Verbindung. Denn die Verbindung zur Instanz bleibt bestehen.
- Je verlorener Meldung steht die Warnung „Live-Meldung … nicht zugestellt“ im Protokoll. In der Fehlerablage steht dazu kein Eintrag.
- Wer sich während eines Ausfalls von Redis am Live-Kanal anmeldet, scheitert. Das passiert zum Beispiel beim Öffnen eines Kalenders.
- Beim Anmelden während des Ausfalls kommt bei Long Polling ein Serverfehler (500). Bei WebSockets schließt die Instanz die Verbindung.
- Der Server speichert eine solche Anmeldung nicht halb. Der Client meldet sich beim nächsten Versuch erneut an.
- Einen Aussetzer von Redis bis zu zwei Sekunden überbrückt der Server. Hängt Redis nur, steht nach zwei Sekunden dieselbe Warnung im Protokoll.
- Redis steht nicht in `/health`. Ein Ausfall von Redis nimmt keine Instanz aus der Verteilung.

### Mail-Queue mit mehreren Instanzen {#mail-queue}

Die Terminannahme arbeitet der Reihe nach ab: eingehende Mails, Antwortentwürfe, Übersetzungen und den Versand der Antworten. Mit der Rolle `All` geschieht das in der Instanz selbst. Mit `Api` und `Worker` stehen diese Aufträge in einer gemeinsamen Queue in der Datenbank. Die API-Instanzen stellen die Aufträge nur ein. Der Worker arbeitet sie in der Reihenfolge des Eingangs ab. Auch **Postfach prüfen** im Postfach läuft dann im Worker. So rufen nie zwei Instanzen dasselbe Postfach zugleich ab.

- **Keine Kopien mit der Rolle `All`.** Zwei Instanzen mit `All` arbeiten jede für sich. KI-Aufrufe laufen dann doppelt.
- Bei zwei Instanzen mit `All` ist die Reihenfolge der Mails eines Spas nicht gesichert. Mehr als eine Instanz nur mit `Api` und `Worker` betreiben.
- **Genau ein Worker.** Beim Austausch den alten Worker zuerst beenden, dann den neuen starten. Mit zwei Workern zugleich laufen die Hintergrundläufe (Zahlungsabgleich, Postfachabruf, Erinnerungen) doppelt.
- **Ohne Worker bleiben die Aufträge liegen.** Die API nimmt Mails und **Senden** weiter an, arbeitet aber nichts ab.
- Ohne Worker laufen auch geplante Nachrichten nicht. Auch das Zurückholen von Nachrichten einer ausgefallenen API-Instanz läuft dann nicht. Der Grund: Nur der Worker verteilt diese Arbeit.
- Startet der Worker wieder, arbeitet er die wartenden Aufträge in der Reihenfolge des Eingangs ab. Ausnahme: Aufträge, die ein abgestürzter Worker schon abgeholt hatte, können nach später eingegangenen kommen.
- **Die Übernahme dauert einige Sekunden.** Ein neu gestarteter Worker übernimmt die Queue nach höchstens rund 25 Sekunden (gemessen: 4 bis 24 s). So lange warten Mails und Antworten.

Scheitert ein Auftrag, versucht der Worker ihn noch dreimal, nach 1, 5 und 15 Sekunden. Die Queue wartet in dieser Zeit. So bleibt die Reihenfolge erhalten, zum Beispiel Buchung vor Storno. Scheitert auch der letzte Versuch, legt der Worker den Auftrag in die Fehlerablage. Die Fehlerablage ist die Tabelle `wolverine.wolverine_dead_letters`. Der Worker schreibt dazu diese Zeile mit der Stufe `Error` ins Protokoll: „Mail-Queue: … nach 4 Versuchen in der Fehlerablage.“ Danach geht es mit dem nächsten Auftrag weiter.

Ist der Auftrag der Versand einer Antwort, ist die Antwort wieder ein Entwurf. Im Posteingang trägt sie dann den Hinweis „Nicht gesendet: Der Versand ist mehrmals gescheitert. …“. Die Rezeption kann sie dort prüfen und erneut senden. Das gilt in jeder Rolle. Für alle anderen Aufträge gilt mit der Rolle `All` weiter die allgemeine Regel: Der Server plant einen gescheiterten Auftrag später noch einmal ein.

Die Queue legt beim ersten Start eigene Tabellen im Schema `wolverine_queues` an. Der Datenbankbenutzer der Instanzen braucht dafür das Recht `CREATE` auf der Datenbank. Dasselbe Recht braucht er für das Schema `wolverine`.

Beim Wechsel von `All` auf `Api` und `Worker`: Die bisherige Instanz erst beenden, wenn sie keine Mail mehr in Arbeit hat. Keine Mail ist in Arbeit, wenn diese Abfrage 0 ergibt: `SELECT count(*) FROM wolverine.wolverine_incoming_envelopes WHERE received_at LIKE 'local://mail-intake%' AND status <> 'Handled'`. Erledigte Einträge tragen den Status `Handled`. Sie bleiben noch rund fünf Minuten in der Tabelle. Die Abfrage zählt sie deshalb nicht mit. Sonst laufen diese Aufträge nach dem Wechsel auf einer beliebigen Instanz. Das kann auch eine API-Instanz sein. Die Aufträge laufen dann außerhalb der Reihenfolge der Mail-Queue.

Für den Weg zurück von `Api` und `Worker` auf `All` gilt dasselbe umgekehrt. Den Worker erst beenden, wenn die Queues leer sind. Die Queues sind leer, wenn diese Abfrage 0 ergibt: `SELECT (SELECT count(*) FROM wolverine_queues.wolverine_queue_mail_intake) + (SELECT count(*) FROM wolverine_queues.wolverine_queue_mail_intake_scheduled) + (SELECT count(*) FROM wolverine_queues.wolverine_queue_mailbox_check) + (SELECT count(*) FROM wolverine_queues.wolverine_queue_mailbox_check_scheduled) + (SELECT count(*) FROM wolverine.wolverine_incoming_envelopes WHERE received_at LIKE 'postgresql://%' AND status <> 'Handled')`. Eine Instanz mit `All` liest diese Queues nicht. Was dort liegt, bleibt ohne Fehlermeldung liegen. Antworten stehen dann weiter auf „Wird gesendet“.

### Mehrere Instanzen mit Docker Compose {#compose-scale}

Zum Ausprobieren des Betriebs mit mehreren Instanzen auf einem Rechner liegt `compose.scale.yaml` neben `compose.yaml`. Der Aufruf nimmt beide Dateien, in dieser Reihenfolge:

```
docker compose -f compose.yaml -f compose.scale.yaml up -d --build
```

Der Aufruf startet einen Migrationslauf (Befehl `migrate`, danach beendet). Außerdem startet er zwei API-Instanzen (`Hosting__Role=Api`), genau einen Worker (`Hosting__Role=Worker`), Redis und nginx. Alle Instanzen nutzen diese Einstellungen:

- den Schlüsselring in der Datenbank (`DataProtection__Store=Database`)
- Redis als Backplane (`Live__Backplane=Redis`)
- `Hosting__ForwardedHeaders__Enabled=true` mit der festen Adresse von nginx als einzigem vertrauten Proxy
- `Hosting__HealthEndpoints=true`

Wie `compose.yaml` läuft der Aufbau in der Entwicklungsumgebung mit Testkonten ohne Passkey. Deshalb diesen Aufbau nie öffentlich betreiben.

- **Web, Mails und Anmeldung.** Die Web-Oberfläche liegt wie bisher unter `http://localhost:5173`. Die Mails liegen unter `http://localhost:8025`. Die API hat keinen eigenen Port, denn zwei Instanzen können sich keinen teilen.
- Die Windows-App meldet sich an `http://localhost:5173` an. nginx leitet `/api/` reihum an die Instanzen. `/hubs/` leitet nginx mit fester Zuordnung je Client-Adresse weiter.
- **Der Worker legt das Beispiel-Spa an** (`Database__SeedDemoData`), die API-Instanzen nicht. Die Testkonten erscheinen nach dem Einspielen. Bis dahin ist der Dienst `web` nicht `healthy`.
- **Adressen der Instanzen.** nginx löst den Namen `api` nur beim Start auf. Nach einem Neuanlegen der API-Instanzen deshalb `docker compose -f compose.yaml -f compose.scale.yaml restart web` ausführen. Neuanlegen heißt zum Beispiel `up -d --build` mit neuem Image, nicht `restart`.
- Die Zahl der Instanzen steht in `compose.scale.yaml` bei `api` unter `deploy.replicas`. Der Worker bleibt bei einer Instanz.
- **Healthchecks.** Das Image der API hat keine Shell, kein `curl` und kein `wget`. Die Probe sitzt deshalb im Dienst `web`: Er ruft im internen Netz `/health` von `api` und `worker` auf (Port 8080, nicht über nginx). `web` gilt erst als `healthy`, wenn beide antworten; `api` und `worker` zeigen selbst keinen Zustand.
- Die API-Instanzen warten auf `migrate` (erfolgreich beendet) und Redis. nginx wartet nur, bis sie gestartet sind. Der Zustand der API steht beim Dienst `web`.
- **Redis** läuft in diesem Aufbau ohne Passwort und ohne Port nach außen. Im Betrieb ein Passwort setzen, siehe [Live-Meldungen mit mehreren Instanzen](#live-backplane).

### Fertige Images statt Bauen {#fertige-images}

Ein Server muss nicht aus dem Quellcode bauen. Bei jeder Version legt die CI beide Images in ghcr.io ab: `ghcr.io/vompa/aispa-studio-api` und `ghcr.io/vompa/aispa-studio-web`. Der Tag ist die Versionsnummer ohne `v`. Endgültige Versionen tragen zusätzlich `latest`.

Neben `compose.yaml` genügt die Datei `compose.images.yaml`. Der Aufruf nennt die Version:

```
AISPA_VERSION=1.2.3 docker compose -f compose.yaml -f compose.images.yaml up -d
```

`AISPA_VERSION` ist Pflicht. Eine feste Nummer statt `latest` verhindert, dass ein Neustart still aktualisiert. Für einen neuen Stand die neue Nummer setzen, dann `pull` und `up -d` ausführen. Die Images sind zusammen etwa 341 MB groß. Für `compose.scale.yaml` gibt es keine Fassung mit Images.

### HTTPS mit Caddy {#https}

Ein Server im Netz braucht HTTPS. Die Datei `compose.https.yaml` stellt Caddy als Reverse Proxy vor nginx. Caddy holt das Zertifikat und erneuert es selbst. Nach außen hören nur die Ports 80 und 443. Port 80 leitet auf HTTPS um.

Voraussetzung ist ein DNS-Name, der auf den Server zeigt. Die Ports 80 und 443 müssen frei sein. Die Einstellungen stehen in einer Datei `.env` neben `compose.yaml`:

```
AISPA_DOMAIN=spa.example.org
AISPA_ACME_EMAIL=<mailadresse-des-betreibers>
```

Der Aufruf hängt die Datei an:

```
docker compose -f compose.yaml -f compose.https.yaml up -d --build
```

Mit fertigen Images kommt `compose.images.yaml` vor `compose.https.yaml`. Diese Images müssen aus einem Stand mit `compose.https.yaml` stammen.

- `AISPA_TLS_MODE=acme` ist der Standard. Caddy holt das Zertifikat von Let's Encrypt. `AISPA_ACME_EMAIL` ist dann Pflicht.
- `AISPA_TLS_MODE=internal` gilt für einen Server im Haus ohne öffentlichen Namen. Caddy stellt das Zertifikat selbst aus. `AISPA_DOMAIN` ist ein Name im Netz, nie eine IP-Adresse.
- Bei `internal` muss jedes Gerät das Stammzertifikat annehmen. Sonst lehnt die Windows-App die Verbindung ab. Der Browser erlaubt dann auch keinen Passkey.
- `AISPA_TLS_MODE=files` nutzt ein eigenes Zertifikat. `AISPA_CERTS` zeigt auf einen Ordner mit `fullchain.pem` und `privkey.pem`.
- `AISPA_HTTP_PORT` und `AISPA_HTTPS_PORT` ändern die Ports auf dem Host. Bei einem anderen HTTPS-Port setzt `AISPA_PUBLIC_URL` die Adresse für Links in Mails.

Die Datei setzt für den Betrieb hinter zwei Proxys:

- `ASPNETCORE_ENVIRONMENT=Production` ohne Testkonten und ohne Beispiel-Spa
- `Hosting__ForwardedHeaders__Enabled=true` mit `ForwardLimit` `2`
- Caddy und nginx als einzige vertraute Proxys, mit festen Adressen im Netz `10.201.0.0/24`

Das Volume `caddy-data` enthält die Zertifikate. Es nicht löschen, denn Let's Encrypt begrenzt neue Zertifikate je Name. `/health` und `/alive` bleiben von außen unerreichbar. Einen `Strict-Transport-Security`-Header setzt die Datei nicht. Die Windows-App verbindet sich mit `https://` und dem Namen des Servers, ohne Port.

### Azure Container Apps {#azure}

Für Azure liegt die Infrastruktur als Bicep im Repository unter `infra/azure/`. Die Anleitung ist `docs/installation/azure.md`.

- Die Web-Oberfläche und die API laufen in einer App mit zwei Containern. Der Worker ist eine eigene App mit genau einer Instanz.
- Das Ingress hat Sticky Sessions (`stickySessions` mit `affinity: sticky`). Die Proben prüfen `/health` und `/alive`.
- Ein Job führt `migrate` aus. Er startet von Hand, vor jedem Update der Apps.
- `minReplicas` ist ein Parameter. Bei `0` gibt es einen Kaltstart. Der Worker bleibt immer an.
- Der Aufbau ist beschrieben, aber noch nicht in Azure ausgeführt.

### Nur für die Windows-App {#windows-app}

Diese Werte setzt die Windows-App beim Start der API selbst. Von Hand sind sie nur nötig, um die API ohne Windows-App auszuliefern.

- `Hosting:WebRoot`: Ordner mit der gebauten Web-Oberfläche. Ist er gesetzt und enthält eine `index.html`, liefert die API die Oberfläche selbst aus. Dann braucht es keinen eigenen Webserver.
- Ohne `Hosting:WebRoot` liefert die API keine Oberfläche aus. In der Entwicklung leitet die Startseite dann auf `OnlineBooking:PublicUrl` weiter.
- `Hosting:StopFile`: Pfad einer Datei. Legt jemand diese Datei an, beendet sich die API geordnet. So beendet die Windows-App die API ohne Konsole.
- Ohne `Hosting:StopFile` ist das Beenden über eine Datei aus.
- `Hosting:RecoveryFile`: Pfad der Datei mit dem verschlüsselten Schlüssel für Gesundheitsdaten. Diese Datei gehört zum Wiederherstellungsschlüssel. Damit ist am PC mit der Datenbank das Neusetzen eines vergessenen Passworts möglich.

## Anmeldung des Teams {#anmeldung}

`Passkeys:ServerDomain`: die Domain, an die Passkeys gebunden sind, zum Beispiel `app.mein-spa.at`. In der Entwicklung ist das `localhost`. Ohne Angabe nimmt der Server die Adresse der Anfrage. Im Echtbetrieb fest eintragen: Passkeys gelten nur für genau diese Domain. Nach einem Wechsel muss jede Person ihren Passkey neu anlegen. Die Einstellung gilt nur im Server-Betrieb. Im Einzelplatz gibt es keine Passkeys.

### Weitere Spas registrieren {#weitere-spas}

Das erste Spa legt die Inhaberin auf der Seite „Anmelden“ mit **Neues Spa registrieren** an. Das geht auf einer leeren Datenbank immer. Weitere Spas auf demselben Server lässt erst der Betreiber zu.

- `Tenancy:AllowSignup`: `true` oder `false`, Standard `false`. Leer gilt als `false`. Jeder andere Wert bricht den Start ab.
- Mit `false` lehnt der Server jede Registrierung ab, sobald ein Spa angelegt ist.
- Mit `true` kann jede Person, die den Server erreicht, ohne Anmeldung ein Spa registrieren. Den Wert nach dem Anlegen wieder entfernen.
- Als Umgebungsvariable heißt der Schlüssel `Tenancy__AllowSignup`. Mit `compose.https.yaml` reicht `AISPA_ALLOW_SIGNUP=true` in der Datei `.env`.
- `compose.yaml` allein läuft in der Entwicklung und setzt den Wert auf `true`.
- Die Einstellung gilt nur im Server-Betrieb. Im Einzelplatz gibt es die Registrierung nicht.

## Mailversand {#mail}

Über diesen Zugang gehen alle Mails des Servers: Anmeldecodes, Buchungsbestätigungen, Erinnerungen und Antworten der Terminannahme. Erinnerungen und Antworten der Terminannahme gehen so, solange das Spa kein eigenes Postfach verbunden hat.

- `Mail:Smtp:Host`: SMTP-Server, zum Beispiel `smtp.example.at`. Ohne Angabe verschickt der Server keine Mails. In der Entwicklung stehen die Mails dann im Log.
- Ohne `Mail:Smtp:Host` steht im Echtbetrieb im Log nur eine Warnung. Dann kommen auch Anmeldecodes für den Kundenbereich nicht an.
- `Mail:Smtp:Port`: Standard `587`.
- `Mail:Smtp:Security`: `StartTls` (Standard), `SslOnConnect` (meist mit Port `465`) oder `None`. `None` nur für ein lokales Test-Postfach wie Mailpit.
- `Mail:Smtp:UserName`: Benutzername am SMTP-Server. Ohne Angabe meldet sich der Server nicht an.
- `Mail:Smtp:Password`: Passwort dazu. Nur über Geheimnisspeicher oder Umgebungsvariable setzen.
- `Mail:FromAddress`: Absenderadresse, Standard `noreply@aispa.local`. Im Echtbetrieb immer auf eine Adresse der eigenen Domain setzen. Der SMTP-Server muss von dieser Adresse versenden dürfen.
- `Mail:FromName`: Absendername, Standard `AISPA Studio`. Mails eines Spas tragen meist den Namen des Spas.

## Online-Buchung {#online-buchung}

Der Abschnitt `OnlineBooking` gilt für den Kundenbereich. Mehrere Werte sind nur Vorgaben. Diese Vorgaben gelten nur für Standorte ohne eigene Regel in der Oberfläche.

- `OnlineBooking:PublicUrl`: öffentliche Adresse der Web-Oberfläche, zum Beispiel `https://buchen.mein-spa.at`, Standard `http://localhost:5173`. Links in Mails (Anmeldung, Buchung, Anamnese, Zahlung) zeigen dorthin. Im Echtbetrieb immer setzen.
- `OnlineBooking:MinLeadMinutes`: Vorgabe, wie viele Minuten vor Beginn ein Termin spätestens online buchbar ist. Standard `120`.
- `OnlineBooking:MaxDaysAhead`: Vorgabe, wie viele Tage im Voraus online buchbar ist. Standard `90`.
- `OnlineBooking:CancellationDeadlineHours`: Vorgabe, bis wie viele Stunden vor Beginn Gäste online stornieren können. Standard `24`.
- `OnlineBooking:MaxGuestMoves`: wie oft Gäste einen Termin selbst online verschieben können. Standard `2`, `0` schaltet das Verschieben ab.
- `OnlineBooking:SlotStepMinutes`: Vorgabe für das Raster der angebotenen Startzeiten. Erlaubt `5`, `10`, `15`, `20`, `30` oder `60`, Standard `15`. Ein anderer Wert gilt als `15`.
- `OnlineBooking:NoShowFeePercent`: Vorgabe für die Ausfallgebühr in Prozent des Preises, `0` bis `100`. Standard `0`, also keine Kartenhinterlegung.
- `OnlineBooking:NoShowFeeNewCustomersOnly`: Vorgabe, die Ausfallgebühr nur von Gästen ohne abgeschlossene Behandlung im Spa zu verlangen. Standard `false`.
- `OnlineBooking:CardHoldHours`: Vorgabe, nach wie vielen Stunden ein online gebuchter Termin ohne hinterlegte Karte wieder frei ist. `0` bis `168`, Standard `0` (nie).
- `OnlineBooking:CardHoldPollSeconds`: wie oft der Server nach solchen Terminen sucht, in Sekunden. Standard `300`, mindestens `30`, `0` schaltet die Suche ab.
- `OnlineBooking:CardRetentionDays`: so viele Tage nach dem Termin ist das Belasten der Ausfallgebühr noch möglich. Danach löscht der Server die hinterlegte Karte beim Zahlungsanbieter. Standard `14`.
- `OnlineBooking:CardCleanupPollSeconds`: wie oft der Server nach solchen Karten sucht, in Sekunden. Standard `3600`, mindestens `60`, `0` schaltet das Löschen ab.
- `OnlineBooking:PaymentRecoveryPollSeconds`: wie oft der Server nach unvollständigen Online-Zahlungen sucht. Gemeint sind bezahlte Online-Zahlungen, denen nach 15 Minuten noch Beleg, Gutschein oder Erstattung fehlt.
- Bei `OnlineBooking:PaymentRecoveryPollSeconds` versucht es der Server bis zu zwei Tage lang erneut. Standard `600`, mindestens `60`, `0` schaltet die Suche ab.
- `Queue:RetrySeconds`: nach wie vielen Sekunden der Server eine fehlgeschlagene Aufgabe wiederholt. Ein Beispiel ist eine Mail bei einem Ausfall des Mailservers.
- Bei `Queue:RetrySeconds` ist jeder Wert ein Versuch. Standard `60`, `300`, `900`. Scheitert auch der letzte Versuch, kommt die Aufgabe in die Fehlerablage.
- `OnlineBooking:PrivacyNoticeVersion`: Kennung des Datenschutzhinweises, den Gäste beim Buchen bestätigen. Standard `2026-10`. Nach einer Änderung des Hinweises die Kennung erhöhen. So bleibt nachvollziehbar, wer welche Fassung bestätigt hat. Ohne Adresse der Datenschutzerklärung in den Firmendaten speichert AISPA Studio statt der Kennung `no-policy`.
- `OnlineBooking:AnamnesisValidMonths`: so viele Monate gilt ein Anamnesebogen. Danach bittet AISPA Studio vor dem nächsten Termin um einen neuen. Standard `12`.
- `OnlineBooking:SensitiveRequestsPerMinute`: höchstens so viele Anfragen je IP-Adresse und Minute an Anmeldecode und Buchung. Standard `10`. Die Grenze schützt vor dem Durchprobieren von Codes.
- `OnlineBooking:PublicRequestsPerMinute`: höchstens so viele lesende Anfragen je IP-Adresse und Minute. Standard `300`.

Wer mehr Anfragen schickt, bekommt die Antwort 429 und muss bis zur nächsten Minute warten. Steht der Server hinter einem Webserver, muss dieser die echte Adresse der Gäste weiterreichen. Sonst teilen sich alle Gäste eine Grenze.

### Anmeldung mit Google und Apple {#google-apple}

Gäste können sich im Kundenbereich auch mit Google oder Apple anmelden. Beides ist nur aktiv, wenn alle Werte gesetzt sind. Sonst gibt es nur den Code per Mail und den Passkey.

Beim ersten Mal bestätigt der Gast seine E-Mail-Adresse mit einem Code aus einer Mail. Erst dann ist Google oder Apple mit seinem Konto verbunden. Ab dem zweiten Mal genügt die Anmeldung beim Anbieter. Für die erste Anmeldung muss der Server also E-Mails verschicken können.

- `OnlineBooking:Google:ClientId` und `OnlineBooking:Google:ClientSecret`: aus der Google Cloud Console (OAuth-Client vom Typ Webanwendung). Die Weiterleitungsadresse dort ist die öffentliche Adresse plus `/api/online/auth/external/google-callback`.
- `OnlineBooking:Apple:ClientId` (die Service-ID), `OnlineBooking:Apple:TeamId`, `OnlineBooking:Apple:KeyId` und `OnlineBooking:Apple:PrivateKey` (der Inhalt der `.p8`-Datei von Apple): aus dem Apple-Developer-Konto. Die Weiterleitungsadresse dort ist die öffentliche Adresse plus `/api/online/auth/external/apple-callback`. Apple verlangt dafür eine eigene App im App Store, die „Mit Apple anmelden“ nutzt. Ohne eine solche App diese Werte leer lassen; der Knopf erscheint dann nicht.

ClientSecret und PrivateKey nur über Geheimnisspeicher oder Umgebungsvariable setzen.

## Online-Zahlungen und Gutscheine {#online-zahlungen}

Das Hilfethema „Zahlungen“ beschreibt im Abschnitt „Stripe Connect als Plattform einrichten“ zwei Dinge. Es beschreibt, wie ein Spa sein Stripe-Konto verbindet. Außerdem beschreibt es die Anmeldung des Servers als Stripe-Connect-Plattform. Hier steht nur die Übersicht der Schlüssel.

- `OnlineVouchers:PaymentProvider`: leer oder `Stripe` (Standard) heißt Online-Zahlung über das Stripe-Konto des Spas.
- Mit `Test` gibt es zusätzlich eine Testzahlung für Spas ohne Konto. Dabei fließt kein Geld. `Test` nie im Echtbetrieb nutzen.
- Mit `None` gibt es am ganzen Server keine Online-Zahlung. Es gibt dann keine Gutscheine online und keine Ausfallgebühr.
- `OnlineVouchers:Stripe:Connect`: `true`, wenn der Server als Stripe-Connect-Plattform angemeldet ist. Standard `false`.
- `OnlineVouchers:Stripe:SecretKey`: geheimer Stripe-Schlüssel der Plattform oder, ohne Connect, des Servers.
- `OnlineVouchers:Stripe:WebhookSecret`: Signaturgeheimnis des Webhooks für den Schlüssel des Servers.
- `OnlineVouchers:Stripe:ConnectWebhookSecret`: Signaturgeheimnis des Webhooks für die verbundenen Konten.
- `OnlineVouchers:Stripe:SessionMinutes`: so lange bleibt die Zahlungsseite bei Stripe offen, Standard `60`. Stripe erlaubt `30` bis `1440`. Werte außerhalb setzt der Server auf die nächste Grenze.
- `OnlineVouchers:MinAmount` und `OnlineVouchers:MaxAmount`: kleinster und größter Wertgutschein, den Gäste online kaufen können. Standard `10` und `500` in der Währung des Standorts.
- `OnlineVouchers:SuggestedAmounts`: vorgeschlagene Beträge, Standard `25`, `50`, `100` und `150`. Als Liste setzen, siehe „Listen“ oben.

Die Stripe-Schlüssel nur über Geheimnisspeicher oder Umgebungsvariable setzen.

## Gesundheitsdaten {#gesundheitsdaten}

Anamnesebögen und andere Gesundheitsdaten speichert der Server verschlüsselt. Den Schlüssel dafür gibt der Betreiber vor.

- `HealthData:CurrentKeyId`: Kennung des Schlüssels, mit dem der Server neu verschlüsselt, zum Beispiel `2026-1`. Die Kennung ist frei wählbar.
- `HealthData:Keys:<kennung>`: der Schlüssel zur Kennung als Base64, aus 32 zufälligen Byte. Den Schlüssel zum Beispiel mit `openssl rand -base64 32` erzeugen. Als Umgebungsvariable heißt er zum Beispiel `HealthData__Keys__2026-1`.
- `HealthData:ShareCode`: Schlüsselcode des Spas für den Abgleich mehrerer Stellen. Mit ihm tauschen die Stellen ihre Schlüssel verschlüsselt über die zentrale Datenbank aus. Nur nötig mit „Abgleich“, siehe unten.

Ohne gültigen Schlüssel zu `CurrentKeyId` kann der Server keine Gesundheitsdaten speichern. Der Versuch endet mit einem Fehler. Den Schlüssel sicher aufbewahren. Ist er verloren, sind die damit verschlüsselten Daten nicht mehr lesbar. Der Schlüssel kommt nie an diese Orte:

- in die Datenbank
- in eine Sicherung neben der Datenbank
- ins Repository

Den Schlüssel so wechseln:

1. Einen neuen Schlüssel mit neuer Kennung dazugeben.
2. `CurrentKeyId` auf die neue Kennung setzen.
3. Den alten Schlüssel stehen lassen.

Mit dem alten Schlüssel liest der Server weiter die früher verschlüsselten Daten.

Beim Einzelplatz erzeugt die Windows-App Schlüssel und Kennung selbst und gibt sie der API mit.

## Abgleich mit der zentralen Datenbank {#abgleich}

Ein Einzelplatz oder ein Standort kann seine Daten mit einer zentralen Datenbank abgleichen. Der Abgleich läuft nur, wenn `Sync:CentralConnectionString` gesetzt ist.

- `Sync:CentralConnectionString`: Verbindung zur zentralen PostgreSQL-Datenbank, mit TLS und eigenem Konto. Die Verbindung enthält ein Passwort. Deshalb nur über Geheimnisspeicher oder Umgebungsvariable setzen.
- Die Windows-App setzt `Sync:CentralConnectionString` aus ihren eigenen Einstellungen.
- `Sync:SiteId`: Name dieser Stelle im Protokoll der zentralen Seite. Standard ist der Rechnername.
- `Sync:IntervalSeconds`: Abstand zwischen zwei Abgleichen in Sekunden, Standard `60`, mindestens `10`. Fehlt die Verbindung, versucht es der Server beim nächsten Mal wieder.
- `Sync:CentralRetentionDays`: so viele Tage bleiben Änderungen im Protokoll der zentralen Datenbank, Standard `90`. `0` heißt nie aufräumen.
- Nach der Frist aus `Sync:CentralRetentionDays` holt jeder neue PC den ganzen Bestand des Spas. Das gilt auch für eine Stelle, die länger nicht abgeglichen hat.

## KI {#ki}

Claude übernimmt diese Aufgaben: Terminannahme, Assistent, Zusammenfassungen, Texte für die Wiederbuchungs-Hinweise und das Lesen von Anamnesebögen auf Papier. Ohne Schlüssel liest das lokale Modell, wenn es eingerichtet ist. Ohne beides läuft die Terminannahme nach festen Regeln. Papierbögen überträgt das Team von Hand. Pflichtzahlen wie Kassa und Steuer rechnet nie die KI.

- `Ai:Claude:ApiKey`: API-Schlüssel von Anthropic. Ist er gesetzt, ist die KI an. Nur über Geheimnisspeicher, Umgebungsvariable oder in der Entwicklung über User-Secrets setzen.
- In Docker Compose kommt `Ai:Claude:ApiKey` zum Beispiel aus der Variable `AISPA_CLAUDE_API_KEY` in einer Datei `.env`.
- `Ai:Provider`: `RuleBased` schaltet die KI ganz ab, auch wenn ein Schlüssel gesetzt ist. Auch das lokale Modell ist dann aus. Ohne Angabe gilt der Schlüssel.
- `Ai:Claude:Model`: Modell für Texte, die Menschen lesen (Antworten an Gäste, Übersetzungen, Zusammenfassungen, Auswertungen), Standard `claude-opus-5-5`.
- `Ai:Claude:ModelExtract`: kleineres Modell für das Auslesen fester Angaben, Standard `claude-haiku-5-5`. Dazu gehören Terminwünsche, Treatwell-Mails, Lieferscheine, Anamnesebögen und das Verstehen von Fragen an den Assistenten. Es kostet weniger als das Modell für Texte.
- `Ai:Claude:Effort`: Denktiefe, zum Beispiel `low`, `medium` oder `high`. Ohne Angabe nimmt die Terminannahme `low` und das Lesen von Anamnesebögen `medium`. Ein gesetzter Wert gilt für beide.
- `Ai:Local:Url`, `Ai:Local:Model` und weitere: das lokale KI-Modell ohne Internet. Es ist kein Pflichtfeld. Das Hilfethema „KI“ beschreibt es im Abschnitt „Einstellungen am Server“. Leer heißt aus.

## Terminannahme und Postfach {#terminannahme}

Die Terminannahme liest Anfragen aus einem Postfach, schlägt Termine vor und schreibt Antworten. Spas verbinden ihr eigenes Postfach meist in der Oberfläche. Die Einstellungen hier gelten für ein Postfach, das der Server selbst abfragt.

- `MailIntake:Mailbox`: `Imap`, `Graph` (Microsoft 365) oder leer. Leer heißt Test-Postfach im Speicher. Mails dort einwerfen geht nur in der Entwicklung.
- `MailIntake:TenantId`: Kennung des Spas, dem dieses Postfach gehört. Ohne Angabe gilt das einzige Spa auf dem Server. Gibt es mehrere Spas, ist die Kennung Pflicht.
- `MailIntake:AutoBook`: `true` trägt einen genau gewünschten, freien Termin gleich ein. Standard `false`: Die Terminannahme schlägt nur vor. Bestätigt das Postfach den Absender nicht, bleibt es beim Vorschlag. Treatwell-Buchungen und [Absender-Regeln](hilfe:postfach#absender-regeln) mit „automatisch“ gelten unabhängig davon.
- `MailIntake:AutoSend`: `true` sendet Antworten ohne Prüfung durch die Rezeption. Standard `false`. Erst einschalten, wenn das Team den Antworten vertraut.
- `MailIntake:PollSeconds`: wie oft der Server die Postfächer abfragt, in Sekunden. Standard `30`, mindestens `5`.
- `MailIntake:SpaName`: Name in der Grußformel, Standard `Ihr Spa-Team`.
- `MailIntake:MaxProposals`: höchstens so viele Terminvorschläge in einer Antwort, Standard `3`.
- `MailIntake:SearchDays`: so viele Tage ab dem Wunschtermin sucht die Terminannahme nach Alternativen, Standard `14`.
- `MailIntake:MinLeadMinutes`: frühester Termin, den die Terminannahme vergibt, gerechnet ab Eingang der Mail. Standard `60`.
- Welche Absender als Treatwell oder andere Buchungsplattform gelten, steht nicht mehr in der Server-Konfiguration. Das steht jetzt je Spa unter „Verwaltung“ › „Kontakt“ › „Postfach & Nummern“ › [Absender-Regeln](hilfe:postfach#absender-regeln). Die frühere Option `MailIntake:TreatwellSenderDomains` entfällt.

Die Terminannahme sendet über den Mailversand, siehe „Mailversand“.

### IMAP {#imap}

Diese Einstellungen gelten mit `MailIntake:Mailbox` = `Imap`.

- `MailIntake:Imap:Host`: IMAP-Server.
- `MailIntake:Imap:Port`: Standard `993`.
- `MailIntake:Imap:Security`: `SslOnConnect` (Standard), `StartTls` oder `None`.
- `MailIntake:Imap:UserName` und `MailIntake:Imap:Password`: Zugang zum Postfach. Das Passwort nur über Geheimnisspeicher oder Umgebungsvariable setzen.
- `MailIntake:Imap:Folder`: Ordner, den der Server liest, Standard `INBOX`.
- `MailIntake:Imap:ProcessedFolder`: Ordner, in den der Server verarbeitete Mails verschiebt. Ohne Angabe bleiben die Mails im Ordner, und der Server markiert sie nur.
- `MailIntake:Imap:LookbackDays`: nur Mails der letzten so vielen Tage abrufen, Standard `7`. So landet ein volles Postfach nicht auf einmal in der Warteschlange.
- `MailIntake:Imap:TrustedAuthServers`: Kennungen der eigenen Empfangsserver in der Kopfzeile „Authentication-Results“. Ohne Angabe gilt beim serverweiten Postfach kein Absender als bestätigt. Die Postfächer der Spas lernen die Kennung aus ihrer Testmail; die Angabe hier gilt zusätzlich.

### Microsoft 365 {#graph}

Diese Einstellungen gelten mit `MailIntake:Mailbox` = `Graph`. Dafür braucht es eine App-Registrierung in Microsoft Entra mit Zugriff auf das Postfach.

- `MailIntake:Graph:TenantId`: Verzeichnis-ID (Mandant) bei Microsoft. Diese ID ist nicht dasselbe wie `MailIntake:TenantId`.
- `MailIntake:Graph:ClientId` und `MailIntake:Graph:ClientSecret`: aus der App-Registrierung. Das Geheimnis nur über Geheimnisspeicher oder Umgebungsvariable setzen.
- `MailIntake:Graph:Mailbox`: Adresse oder ID des Postfachs, zum Beispiel `termine@mein-spa.at`.
- `MailIntake:Graph:Folder`: Ordner, Standard `inbox`. Erlaubt ist der Name eines bekannten Ordners oder dessen ID.
- `MailIntake:Graph:ProcessedCategory`: Kategorie, mit der der Server verarbeitete Mails markiert, Standard `AISPA verarbeitet`. Die Kategorie ist in Outlook sichtbar.
- `MailIntake:Graph:LookbackDays`: Standard `7`, wie bei IMAP.
- `MailIntake:Graph:TrustedAuthServers`: wie bei IMAP. Nennt die Kopfzeile keine dieser Kennungen, bleibt der Absender unbestätigt.

## SMS, WhatsApp und Anrufe {#textkanaele}

Ohne Anbieter verschickt der Server keine SMS und keine WhatsApp-Nachrichten. In der Entwicklung stehen die Nachrichten dann im Log. Im Echtbetrieb steht dort nur eine Warnung.

- `TextChannels:SmsProvider`: `Twilio` oder leer.
- `TextChannels:WhatsAppProvider`: `Twilio`, `Meta` (WhatsApp Cloud API) oder leer. Erinnerungen per WhatsApp gehen zusätzlich nur mit einer freigegebenen Vorlage. Diese Vorlage trägt das Spa in den Erinnerungen ein.

### Twilio {#twilio}

Twilio ist aktiv, wenn `AccountSid` und `AuthToken` gesetzt sind.

- `TextChannels:Twilio:AccountSid` und `TextChannels:Twilio:AuthToken`: aus der Twilio-Konsole. Das Token nur über Geheimnisspeicher oder Umgebungsvariable setzen.
- `TextChannels:Twilio:SmsFrom`: Absendernummer für SMS, zum Beispiel `+43676800123`.
- `TextChannels:Twilio:WhatsAppFrom`: freigeschaltete WhatsApp-Business-Nummer.
- `TextChannels:Twilio:WebhookUrl`: öffentliche Adresse des Webhooks genau so, wie sie in Twilio eingetragen ist. Ein Beispiel ist `https://app.mein-spa.at/api/hooks/twilio/messages`.
- Twilio signiert über die Adresse aus `TextChannels:Twilio:WebhookUrl`. Hinter einem Webserver weicht die interne Adresse ab. Deshalb hier die öffentliche Adresse eintragen.

### WhatsApp über Meta {#meta}

Meta ist für eingehende Nachrichten aktiv, wenn `AppSecret` und `VerifyToken` gesetzt sind. Die Webhook-Adresse in Meta ist die öffentliche Adresse plus `/api/hooks/whatsapp`.

- `TextChannels:Meta:AccessToken`: Zugriffstoken der WhatsApp Cloud API, zum Senden.
- `TextChannels:Meta:PhoneNumberId`: ID der Absendernummer bei Meta.
- `TextChannels:Meta:AppSecret`: App-Geheimnis, mit dem der Server die Signatur eingehender Nachrichten prüft.
- `TextChannels:Meta:VerifyToken`: frei gewählter Text. Denselben Text beim Einrichten des Webhooks auch bei Meta eintragen.

Token und Geheimnis nur über Geheimnisspeicher oder Umgebungsvariable setzen.

### Anrufe und Sprachnachrichten {#anrufe}

- `TextChannels:Voice:ApiKey`: Schlüssel, mit dem eine Telefonanlage Aufnahmen an `/api/hooks/voice/recordings` schickt (Kopfzeile `X-Aispa-Voice-Key`). Ohne Angabe nimmt der Server dort nichts an. Den Schlüssel frei wählen, lang und zufällig.
- `TextChannels:Voice:MaxRecordingBytes`: größte angenommene Aufnahme in Byte, Standard `20971520` (20 MB).
- `TextChannels:Voice:MaxRecordingSeconds`: längste Aufnahme eines Anrufs über Twilio in Sekunden, Standard `120`.
- `TextChannels:Voice:SpeechProvider`: `Azure` schaltet die Spracherkennung mit Azure AI Speech ein. Ohne Angabe gibt es keine echte Spracherkennung.
- `TextChannels:Voice:Azure:Key`: Schlüssel des Azure-Speech-Dienstes. Nur über Geheimnisspeicher oder Umgebungsvariable setzen.
- `TextChannels:Voice:Azure:Region`: Region des Dienstes, Standard `westeurope`. Erlaubt sind nur Regionen in der EU und der Schweiz: `westeurope`, `northeurope`, `germanywestcentral`, `francecentral`, `swedencentral`, `italynorth`, `polandcentral`, `spaincentral`, `switzerlandnorth` und `switzerlandwest`.
- `TextChannels:Voice:Azure:Locales`: Sprachen, unter denen der Dienst die passende erkennt, Standard `de-DE` und `en-US`. Als Liste setzen.

Mit `Azure` prüft der Server die Werte schon beim Start. Fehlt etwas oder ist die Region nicht erlaubt, startet der Server nicht.

## Betreiber-Zugang {#betreiber}

`Operator:ApiKey`: Schlüssel für die Betreiber-Oberfläche unter `/betreiber/`. Dort sieht der Betreiber alle Spas. Dort ordnet er den Spas Nummern und Adressen für die Terminannahme zu. Ohne Schlüssel gibt es die Betreiber-Oberfläche nicht. Den Schlüssel frei wählen, lang und zufällig. Nur über Geheimnisspeicher oder Umgebungsvariable setzen.

## Hintergrundaufgaben {#hintergrund}

Der Server sucht regelmäßig nach Arbeit. `0` schaltet die jeweilige Aufgabe ab.

- `Reminders:PollSeconds`: wie oft der Server nach fälligen Terminerinnerungen sucht, in Sekunden. Standard `300`, mindestens `30`.
- `Retention:PollSeconds`: wie oft der Server nach Gästen sucht, die einen Wiederbuchungs-Hinweis bekommen möchten. Standard `3600`, mindestens `60`.
- `AccessExpiry:PollSeconds`: wie oft der Server nach befristeten Zugängen des Teams sucht, die bald enden. Standard `3600`, mindestens `60`.
- `AccessExpiry:NoticeDays`: so viele Tage vor dem Ende eines befristeten Zugangs gibt der Server Bescheid. Standard `7`, mindestens `1`.

## Kassa {#kassa-server}

- `Payments:DigitalEuro`: `true` bietet an Kassen in Euro-Ländern den digitalen Euro als Zahlungsart an. Standard `false`. Erst einschalten, wenn die EZB ihn ausgibt und der Zahlungsdienstleister ihn abwickelt.
- `Fiscal:TestTse` gilt für ältere deutsche Anlageanfragen ohne ausdrückliche Anbieter- oder Übungsauswahl. Mit `true` dürfen diese Anfragen eine Kassa mit Test-TSE anlegen. Die TSE ist das Pflichtgerät für Kassen in Deutschland.
- Ohne Konfiguration gilt für `Fiscal:TestTse` in `Development` die Entwicklungs-Vorgabe und sonst `false`. Ein ausdrücklich gesetztes `false` gilt auch in `Development`.
- Unabhängig von `Fiscal:TestTse` bleibt der Testanbieter für ausdrücklich gewählte Übungskassen verfügbar.
- Der österreichische Jahresabschluss prüft am 31. Dezember ab 23:30 Uhr Ortszeit, ob der Abschluss fehlt. Dazu muss die API laufen. Im Einzelplatz läuft sie zusammen mit der App.
- Die weiteren Auslöser des Jahresabschlusses stehen unter [Österreichischer Jahresbeleg](hilfe:kassa-einrichten#jahresbeleg).
- `VatIdCheck:Provider`: `Test` prüft UID-Nummern ohne Netz. Nummern mit `000` am Ende gelten als ungültig. Bei `999` am Ende antwortet der Dienst nicht.
- Ohne Angabe von `VatIdCheck:Provider` prüft der Server über VIES der EU. Im Echtbetrieb leer lassen.

## Schlüsselring des Servers {#schluesselring}

Der Server verschlüsselt Anmelde-Cookies mit einem eigenen Schlüsselring. Dasselbe gilt für die Geheimnisse, die Spas in der Oberfläche eintragen. Beispiele sind Passwörter eigener Postfächer und eigene Stripe-Schlüssel. Geht der Schlüsselring verloren, sind alle Anmeldungen beendet. Die Spas müssen dann Postfach-Passwörter und Stripe-Schlüssel neu eintragen.

- `DataProtection:Store`: `FileSystem` oder `Database`, Standard `FileSystem`. Die Schreibweise spielt keine Rolle. Ein anderer Wert bricht den Start mit einer Meldung ab.
- Mit `FileSystem` liegt der Schlüsselring wie bisher in einem Ordner, im Docker-Image unter `/home/app/.aspnet/DataProtection-Keys`. Diesen Ordner als Volume dauerhaft speichern und mitsichern.
- Mit `Database` liegt der Schlüsselring in der Tabelle `system."DataProtectionKeys"` derselben Datenbank. Alle Instanzen teilen ihn dann.
- Mit `Database` ist der Schlüsselring Teil der Datenbanksicherung. Ein eigenes Volume ist dann nicht nötig.
- Die Tabelle für `Database` legen der Befehl `migrate` und `Database:MigrateOnStartup` an. Fehlt sie, bricht der Start mit einer Meldung ab. Die Meldung weist auf beides hin.
- Alle Instanzen laufen im selben Programmordner, im Docker-Image `/app`. Der Grund: ASP.NET Core leitet den Zweck der Schlüssel davon ab.
- Mit `Database` stehen die Schlüssel ohne eigenen Schutz in der Datenbank. Wer die Datenbank oder ihre Sicherung liest, kann damit die Geheimnisse der Spas entschlüsseln.
- Ein Schutz über Azure Key Vault folgt mit dem echten Deployment.
- `DataProtection:ImportFolder`: Ordner, aus dem der Server mit `Database` die bisherigen Schlüssel übernimmt. Ohne Angabe gilt der Standardordner, im Docker-Image `/home/app/.aspnet/DataProtection-Keys`.
- Die Übernahme aus `DataProtection:ImportFolder` läuft bei jedem Start mit `Database`, auch ohne `Database:MigrateOnStartup`. Das geschieht, bevor der Server Anfragen annimmt.
- Die Übernahme trägt nur fehlende Schlüssel ein. Die Zahl der übernommenen Schlüssel steht im Protokoll. So bleiben Anmeldungen und gespeicherte Geheimnisse nach der Umstellung lesbar.
- Unter Windows schützt ASP.NET Core die Schlüssel im Standardordner mit `DPAPI`. Diese Schlüssel sind dann nur unter demselben Windows-Konto auf demselben Rechner lesbar. Das Protokoll warnt dann.
- Das Protokoll von Data Protection steht fest auf `Warning` (`Logging:LogLevel:Microsoft.AspNetCore.DataProtection`). Diese Stufe nicht auf `Debug` oder `Trace` senken. Sonst stehen die Schlüssel aus der Datenbank im Klartext im Protokoll.

## Vor dem Echtbetrieb prüfen {#checkliste}

1. `ASPNETCORE_ENVIRONMENT` ist `Production` oder nicht gesetzt.
2. `ConnectionStrings:aispadb` zeigt auf die echte Datenbank. Das Passwort kommt nicht aus einer Datei im Repository.
3. `Database:SeedDemoData`, `Fiscal:TestTse` und `VatIdCheck:Provider` = `Test` sind nicht gesetzt. `OnlineVouchers:PaymentProvider` ist nicht `Test`.
4. `HealthData:CurrentKeyId` und der Schlüssel dazu sind gesetzt und an einem sicheren Ort aufbewahrt. Der Schlüssel aus `appsettings.Development.json` gilt nicht.
5. `OnlineBooking:PublicUrl` und `Passkeys:ServerDomain` tragen die echte Adresse.
6. `Mail:Smtp:Host` und `Mail:FromAddress` sind gesetzt. Eine Probemail kommt an.
7. Der Schlüsselring liegt in einem dauerhaften Volume und ist Teil der Sicherung. Mit `DataProtection:Store` = `Database` liegt er in der Datenbank und ist mit ihr gesichert.
8. Mit Container Apps, Kubernetes oder einem Load Balancer: `Hosting:HealthEndpoints` ist `true`. Die Proben für Start, Bereitschaft (`/health`) und Lebendprüfung (`/alive`) gehen direkt an die Instanz.
  Diese Proben kommen aus dem internen Netz, nicht über nginx. Port `8080` ist nicht öffentlich erreichbar. Der Grund: Die Endpunkte haben keine Anmeldung und kein Rate Limit.
  Ist `AllowedHosts` nicht `*`, senden die Proben einen erlaubten Host (Kubernetes: `httpGet.httpHeaders`). Sonst antworten sie mit 400.
9. Hinter Proxy oder Ingress: `Hosting:ForwardedHeaders:Enabled` ist `true`. `KnownNetworks` enthält nur die Netze der Proxys. `ForwardLimit` stimmt mit der Zahl der Proxys überein.
  `ASPNETCORE_FORWARDEDHEADERS_ENABLED` ist nicht gesetzt. Mit mehreren Instanzen sind `Passkeys:ServerDomain` und `TextChannels:Twilio:WebhookUrl` fest gesetzt.
10. Mit mehreren Instanzen: `Live:Backplane` ist bei API und Worker `Redis` mit demselben `ConnectionStrings:redis`. Redis ist nur im internen Netz erreichbar und hat ein Passwort.
  Der Ingress hält die Verbindungen eines Clients bei derselben Instanz (Session-Affinität, in Container Apps `affinity: sticky`).
11. Mit mehreren Instanzen: Keine Instanz läuft mit `Hosting:Role` = `All`, genau eine mit `Worker`. Der Datenbankbenutzer darf das Schema `wolverine_queues` anlegen, siehe [Mail-Queue mit mehreren Instanzen](#mail-queue).
