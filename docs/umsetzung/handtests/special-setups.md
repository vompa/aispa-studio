# Handtests: Prüfungen mit eigener Umgebung

Start: Jede Umgebung hat ihre eigene Startweise; sie steht in der Zeile `Start:` am Anfang des jeweiligen Abschnitts. Die Abschnitte sind unabhängig und lassen sich einzeln in beliebiger Reihenfolge prüfen. Nach jedem Compose-Abschnitt `docker compose down` ausführen, wenn der Abschnitt nichts anderes sagt.

## Mehrinstanz mit Compose: Rollen

Start: `docker compose up -d --build` im Repository-Ordner, danach eine zweite API-Instanz in einem eigenen Terminal mit `docker compose run --rm -p 127.0.0.1:5087:8080 -e Hosting__Role=<Rolle> api` (Rolle je Schritt).

1. `docker compose logs api` ansehen (die Instanz aus `compose.yaml` ohne Rolle).
Expected: Eine Zeile „Rolle All; Hintergrunddienste: …“ nennt unter anderem `DatabaseMigrator`, `PaymentRecovery`, `MailboxPoller`, `ReminderScheduler`, `HistoryCleanup` und `HrFileCleanup`.
Quelle: #020.1 (T-041) · Stand: Sonderumgebung: Compose

2. Die zweite Instanz mit `-e Hosting__Role=Worker` starten und ihr Protokoll ansehen; dann `curl -i http://127.0.0.1:5087/api/v1/system/modules` und `curl -i http://127.0.0.1:5087/health` aufrufen.
Expected: Die Zeile lautet „Rolle Worker; Hintergrunddienste: …“ mit denselben Diensten wie in Schritt 1. Die Module antworten mit 404, `/health` mit 200 (`Healthy`); auch `/openapi/v1.json` antwortet mit 404.
Quelle: #020.2, #020.3 (T-041) · Stand: Sonderumgebung: Compose

3. Die zweite Instanz mit Strg+C beenden und mit `-e Hosting__Role=Api` neu starten, dann `curl -i http://127.0.0.1:5087/api/v1/system/modules` aufrufen.
Expected: Die Zeile lautet „Rolle Api; Hintergrunddienste: …“ ohne `PaymentRecovery`, `MailboxPoller`, `ReminderScheduler`, `RebookScheduler`, `AccessExpiryScheduler`, `CalendarSubscriptionScheduler`, `SavedCardCleanup`, `UnsecuredBookingRelease`, `HistoryCleanup` und `HrFileCleanup` (es bleiben nur Dienste der Instanz wie `DatabaseMigrator`); die Module antworten mit 200 und JSON.
Quelle: #020.4 (T-041) · Stand: Sonderumgebung: Compose

4. Die zweite Instanz mit `-e Hosting__Role=Worker -e Hosting__Standalone=true` starten, danach mit `-e Hosting__Role=Backend`.
Expected: Beide Male bricht der Start sofort ab, zuerst mit „Der Einzelplatz läuft immer mit Hosting:Role=All …“, dann mit „Hosting:Role „Backend“ ist ungültig; erlaubt sind All, Api und Worker.“
Quelle: #020.5 (T-041) · Stand: Sonderumgebung: Compose

## Mehrinstanz mit Compose: Schlüsselring in der Datenbank

Start: `docker compose up -d --build` im Repository-Ordner (wie bisher mit `FileSystem`), danach in AISPA an dieser API (Port 5086) mit einem Testkonto anmelden. Am Ende `docker compose down`, danach wie gewohnt mit `docker compose up -d` und `FileSystem` weiter.

5. Unter **Verwaltung** › **Kassa & Geld** › **Zahlungen** eigene Stripe-Testschlüssel (`sk_test_…`) eintragen und speichern.
Expected: Der Zugang gilt als hinterlegt.
Quelle: #021.1 (T-042) · Stand: Sonderumgebung: Compose

6. `docker compose stop api`, danach in einem eigenen Terminal `docker compose run --rm -p 127.0.0.1:5086:8080 -e DataProtection__Store=Database api` starten und das Protokoll ansehen. Die Seite in AISPA neu laden und **Zahlungen** öffnen.
Expected: Eine Zeile „N Schlüssel aus /home/app/.aspnet/DataProtection-Keys übernommen“ mit N ab 1 steht vor den Zeilen der übrigen Migrationen; kein Fehler „An error occurred while reading the key ring“. Die Anmeldung besteht weiter, der Stripe-Zugang gilt weiter als hinterlegt.
Quelle: #021.2, #021.3 (T-042) · Stand: Sonderumgebung: Compose

7. `docker compose exec db psql -U postgres -d aispadb -c 'SELECT "FriendlyName" FROM system."DataProtectionKeys"'` ausführen.
Expected: Je Datei aus dem Volume `api-keys` eine Zeile `key-…`.
Quelle: #021.4 (T-042) · Stand: Sonderumgebung: Compose

8. Die Instanz mit Strg+C beenden und mit demselben Befehl neu starten.
Expected: Die Zeile lautet „0 Schlüssel aus … übernommen“, die Tabelle hat gleich viele Zeilen, die Anmeldung besteht weiter.
Quelle: #021.5 (T-042) · Stand: Sonderumgebung: Compose

9. Die Instanz mit `-e DataProtection__Store=Redis` starten, danach mit `-e DataProtection__Store=Database -e Database__MigrateOnStartup=false` gegen eine neue, leere Datenbank (`-e ConnectionStrings__aispadb="Host=db;Database=leer;Username=postgres;Password=aispa-lokal"`, vorher `docker compose exec db createdb -U postgres leer`).
Expected: Beide Male bricht der Start sofort ab, zuerst mit „DataProtection:Store „Redis“ ist ungültig; erlaubt sind FileSystem und Database.“, dann mit „DataProtection:Store=Database braucht die Tabelle system."DataProtectionKeys", sie fehlt. …“.
Quelle: #021.6 (T-042) · Stand: Sonderumgebung: Compose

## Mehrinstanz mit Compose: Migration als eigener Befehl

Start: `docker compose down -v`, danach `docker compose up -d db`, damit der Datenbankserver mit der leeren Datenbank `aispadb` läuft (mit `-v` gehen die Daten des Compose-Aufbaus verloren).

10. `docker compose run --rm -e Database__MigrateOnStartup=false api migrate` ausführen und danach den Exitcode lesen (Bash `echo $?`, PowerShell `$LASTEXITCODE`). Dann `docker compose exec db psql -U postgres -d aispadb -c '\dn'`.
Expected: Die Ausgabe endet mit der Zeile „Migration abgeschlossen“, der Exitcode ist 0, und der Befehl kehrt von selbst zurück (kein Server, keine Zeile „Starting Wolverine“). Beim ersten Lauf stehen Zeilen mit „fail:“ von Entity Framework im Protokoll (Verlaufstabelle noch nicht da); sie sind kein Fehler. Die Schemata `aispa`, `online`, `health`, `hr` und `sync` sind da, `wolverine` fehlt (das legt erst der Start einer Instanz an).
Quelle: #022.1, #022.2 (T-043) · Stand: Sonderumgebung: Compose

11. Den Befehl aus Schritt 10 noch einmal ausführen.
Expected: Exitcode 0 und „Migration abgeschlossen“, keine neue Migration im Protokoll.
Quelle: #022.3 (T-043) · Stand: Sonderumgebung: Compose

12. `docker compose run --rm -e Database__MigrateOnStartup=false -e "ConnectionStrings__aispadb=Host=db;Database=aispadbx;Username=postgres;Password=aispa-lokal" api migrate`, danach `docker compose exec db psql -U postgres -c '\l'`.
Expected: Exitcode 1 und eine Meldung „Die Datenbank „aispadbx“ gibt es nicht. Zuerst anlegen …“; die Datenbank `aispadbx` wurde nicht angelegt.
Quelle: #022.4 (T-043) · Stand: Sonderumgebung: Compose

13. Zuerst einen Schlüssel ins Volume `api-keys` bringen: `docker compose run --rm -e Database__SeedDemoData=false api` starten und nach „Now listening on“ mit Strg+C beenden. Danach `docker compose run --rm -e Database__MigrateOnStartup=false -e DataProtection__Store=Database api migrate` ausführen und den Befehl noch einmal wiederholen.
Expected: Beim ersten Lauf Exitcode 0; die Protokollzeile „1 Schlüssel aus /home/app/.aspnet/DataProtection-Keys übernommen“ (N ab 1) steht vor „Migration abgeschlossen“, und `docker compose exec db psql -U postgres -d aispadb -c 'SELECT count(*) FROM system."DataProtectionKeys"'` zeigt mindestens 1. Beim zweiten Lauf Exitcode 0, die Zeile lautet „0 Schlüssel aus … übernommen“, die Zahl der Zeilen in der Tabelle ist unverändert.
Quelle: #022.5, #022.5a (T-043) · Stand: Sonderumgebung: Compose

14. `docker compose up -d --build` ausführen.
Expected: Die API startet wie bisher und meldet sich unter `http://localhost:5086`. Danach wie gewohnt weiter.
Quelle: #022.6 (T-043) · Stand: Sonderumgebung: Compose

## Mehrinstanz mit Compose: Proxy und Forwarded Headers

Start: `docker compose up -d --build` mit einer zusätzlichen Compose-Datei `compose.proxy.yaml` (nicht im Repository), die dem Netz das Subnetz `10.200.0.0/24` und dem Dienst `web` die feste Adresse `10.200.0.10` gibt und bei `api` `Hosting__ForwardedHeaders__Enabled=true` sowie `Hosting__ForwardedHeaders__KnownProxies=10.200.0.10` setzt (kein Netz wie `172.16.0.0/12`: es enthält das Gateway). `OnlineBooking__PublicRequestsPerMinute=5` setzen, damit das Rate Limit schnell greift.

15. Sechs Aufrufe als Client 203.0.113.7 über den Container `web` (seine Adresse steht in `KnownProxies`): `docker compose exec web wget -S -O /dev/null --header "X-Forwarded-For: 203.0.113.7" http://api:8080/api/online/anamnesis/form`, danach ein Aufruf mit `203.0.113.8`.
Expected: Die ersten fünf Aufrufe antworten mit 200 und der sechste mit „429 Too Many Requests“; der Aufruf als 203.0.113.8 antwortet danach noch mit 200 (eigener Topf je Client). Ohne die Einstellung `Enabled` zählen beide in einem Topf.
Quelle: #023.1 (T-044) · Stand: Sonderumgebung: Compose

16. In `compose.proxy.yaml` bei `KnownProxies` eine andere Adresse eintragen (zum Beispiel `10.200.0.99`), `docker compose up -d api` und Schritt 15 mit einer Wartezeit von einer Minute vor dem ersten Aufruf wiederholen.
Expected: Die Kopfzeile wird ignoriert: der Aufruf als 203.0.113.8 nach den ersten fünf antwortet ebenfalls mit 429, denn alle Aufrufe zählen zur Adresse von `web`. Danach wieder die Adresse von `web` eintragen.
Quelle: #023.2 (T-044) · Stand: Sonderumgebung: Compose

17. Im Browser unter `http://localhost:5086` anmelden und mit den Entwicklerwerkzeugen die Antwort der Anmeldung ansehen. Danach den Test über `https` (Ingress oder TLS-Proxy davor, der `X-Forwarded-Proto: https` setzt) wiederholen.
Expected: Hinter dem Proxy mit `https` trägt das Set-Cookie `aispa.auth` das Attribut `secure`. Bei der Google-Anmeldung im Kundenbereich beginnt die `redirect_uri` der Challenge mit `https://`. Mit `Enabled=false` fehlt `secure` weiter.
Quelle: #023.3 (T-044) · Stand: Sonderumgebung: Compose

18. In `compose.proxy.yaml` zusätzlich `Hosting__Standalone=true` setzen und `docker compose up -d api`.
Expected: Der Container beendet sich mit der Meldung „Der Einzelplatz läuft nie hinter einem Proxy …“. Dasselbe gilt für `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` im Einzelplatz.
Quelle: #023.4 (T-044) · Stand: Sonderumgebung: Compose

19. Beide Zusätze wieder entfernen und `docker compose up -d --build`.
Expected: Die API startet wie bisher.
Quelle: #023.5 (T-044) · Stand: Sonderumgebung: Compose

## Mehrinstanz mit Compose: Health-Endpunkte im Betrieb

Start: `docker compose down -v` (nur der lokale Testbetrieb: leert die Datenbank und den Schlüsselring), dann `docker compose up -d --build` mit einer zusätzlichen Compose-Datei `compose.health.yaml` (nicht im Repository), die bei `api` `ASPNETCORE_ENVIRONMENT=Production`, `Hosting__HealthEndpoints=true`, `Database__MigrateOnStartup=true` und `Database__SeedDemoData=true` setzt. Alternativ `docker compose run --rm -e ASPNETCORE_ENVIRONMENT=Production -e Hosting__HealthEndpoints=true -e Database__MigrateOnStartup=true -e Database__SeedDemoData=true -p 127.0.0.1:5086:8080 api`. Das Image `aspnet` hat weder `curl` noch `wget`; Aufrufe kommen vom Host oder aus dem Container `web`.

20. Vom Host sofort nach dem Start wiederholt `curl -i http://127.0.0.1:5086/health` und `curl -i http://127.0.0.1:5086/alive` aufrufen, bis beide antworten. Dann aus dem Netz der Container `docker compose exec web wget -S -O- http://api:8080/health`.
Expected: Während der Migration kommt gar keine Antwort (Verbindung abgelehnt), denn der Server lauscht erst danach. Beim Einspielen der Beispieldaten antwortet `/health` mit „503 Service Unavailable“ und `Unhealthy`, `/alive` mit „200 OK“ und `Healthy`. Danach antworten beide mit 200 und dem Text `Healthy`, ohne weitere Zeilen und ohne Namen oder Beschreibungen; der Aufruf aus dem Container `web` liefert dieselbe Antwort (200 und `Healthy`).
Quelle: #024.1, #024.2 (T-045) · Stand: Sonderumgebung: Compose

21. Über nginx `curl -i http://localhost:5173/health` und `curl -i http://localhost:5173/alive` aufrufen.
Expected: Beide antworten mit „404 Not Found“, nginx leitet sie nicht an die API.
Quelle: #024.3 (T-045) · Stand: Sonderumgebung: Compose

22. `Hosting__HealthEndpoints` aus der Compose-Datei entfernen (Umgebung bleibt `Production`), `docker compose up -d api` und Schritt 20 wiederholen.
Expected: `/health` und `/alive` antworten mit „404 Not Found“.
Quelle: #024.4 (T-045) · Stand: Sonderumgebung: Compose

23. Mit `Hosting__Standalone=true` zusammen mit `Hosting__HealthEndpoints=true` starten.
Expected: Der Container beendet sich mit der Meldung „Der Einzelplatz hat keine Health-Endpunkte im Betrieb …“.
Quelle: #024.5 (T-045) · Stand: Sonderumgebung: Compose

24. Beide Zusätze wieder entfernen und `docker compose up -d --build`.
Expected: Die API startet wie bisher in `Development`; `curl -i http://127.0.0.1:5086/health` zeigt den ausführlichen Bericht mit `startup: Healthy`.
Quelle: #024.6 (T-045) · Stand: Sonderumgebung: Compose

## Mehrinstanz mit Compose: Mail-Queue mit einem Verarbeiter im Worker

Start: `docker compose up -d --build` im Repository-Ordner, danach `docker compose stop api`. Zwei Instanzen in eigenen Terminals: `docker compose run --rm -p 127.0.0.1:5086:8080 -e Hosting__Role=Api api` und `docker compose run --rm -e Hosting__Role=Worker api`. In AISPA an der API (Port 5086) als Inhaberin anmelden; der Mailversand geht an Mailpit (`http://localhost:8025`).

25. `docker compose exec db psql -U postgres -d aispadb -c '\dt wolverine_queues.*'` ausführen.
Expected: Die Tabellen der Queues `mail-intake` und `mailbox-check` stehen im Schema `wolverine_queues`.
Quelle: #027.1 (T-048) · Stand: Sonderumgebung: Compose

26. Im Posteingang einen Antwortentwurf öffnen und auf **Senden** klicken.
Expected: Die Antwort kommt in Mailpit an; im Protokoll des Workers steht der Versand, im Protokoll der API nicht.
Quelle: #027.2 (T-048) · Stand: Sonderumgebung: Compose

27. Den Worker mit Strg+C beenden, eine weitere Antwort senden und 30 Sekunden warten. Danach den Worker mit demselben Befehl neu starten und die Zeit bis zur Mail in Mailpit messen.
Expected: Solange der Worker steht, kommt in Mailpit nichts an, und die Antwort gilt im Posteingang noch nicht als gesendet. Nach dem Neustart kommt die Antwort nach höchstens rund 25 Sekunden an (gemessen: 4 bis 24 s).
Quelle: #027.3, #027.4 (T-048) · Stand: Sonderumgebung: Compose

28. Im Postfach des Spas auf **Jetzt prüfen** klicken.
Expected: Den Abruf zeigt das Protokoll des Workers, nicht das der API.
Quelle: #027.5 (T-048) · Stand: Sonderumgebung: Compose

29. `docker compose stop mailpit` ausführen, damit der Versand scheitert, dann eine Antwort senden und eine halbe Minute warten. Danach `docker compose start mailpit` und die Antwort erneut senden.
Expected: Im Protokoll des Workers steht „Mail-Queue: … nach 4 Versuchen in der Fehlerablage.“ mit der Stufe `Error`. Die Antwort ist wieder Entwurf und zeigt in der Windows-App die Warnung „Nicht gesendet: Der Versand ist mehrmals gescheitert. …“. Nach dem erneuten Senden kommt die Antwort an, die Warnung ist weg.
Quelle: #027.6, #027.7 (T-048) · Stand: Sonderumgebung: Compose

30. Die Abfrage für den Weg zurück auf `All` aus der Hilfe (Server, Abschnitt „Mail-Queue mit mehreren Instanzen“) ausführen, bis sie 0 ergibt. Dann beide Instanzen beenden und `docker compose up -d api` (Rolle `All`) starten, dann eine Antwort senden.
Expected: Die Antwort kommt an; `SELECT count(*) FROM wolverine.wolverine_incoming_envelopes WHERE received_at LIKE 'local://mail-intake%'` ergibt danach 0. Nach dem Test `docker compose down`.
Quelle: #027.8 (T-048) · Stand: Sonderumgebung: Compose

## Compose-Profil mit zwei API-Instanzen, Worker und Redis

Start: `docker compose down -v` (leert den lokalen Testbetrieb), danach `docker compose -f compose.yaml -f compose.scale.yaml up -d --build` im Repository-Ordner; Web unter `http://localhost:5173`, Mails unter `http://localhost:8025`. Die API hat in diesem Aufbau keinen Port 5086: die Windows-App meldet sich an `http://localhost:5173` an (nginx leitet `/api` und `/hubs` weiter). Das Beispiel-Spa legt der Worker an; die Testkonten erscheinen nach dem Einspielen, gemessen nach rund einer Minute (der Dienst `worker` wird erst dann `healthy`).

31. `docker compose -f compose.yaml -f compose.scale.yaml ps -a` ausführen, danach `docker compose -f compose.yaml -f compose.scale.yaml logs api worker | grep -E "Rolle |Live-Backplane"` (PowerShell: `… | Select-String "Rolle |Live-Backplane"`).
Expected: `migrate` ist mit Code 0 beendet; `api` hat zwei Zeilen (`aispa-api-1`, `aispa-api-2`), `worker` eine; `redis`, `db`, `mailpit` und `web` sind `healthy` (`web` erst, wenn auch der Worker das Beispiel-Spa eingespielt hat, rund eine Minute); `api` und `worker` zeigen keinen Zustand (T-177). Beide `api`-Instanzen melden „Rolle Api; Hintergrunddienste: keine“, der Worker „Rolle Worker; Hintergrunddienste: HrFileCleanup, …, MailboxPoller, ReminderScheduler, …“; alle drei „Live-Backplane: Redis; Meldungen gehen an alle Instanzen“. Kein anderer Container nennt Hintergrunddienste.
Quelle: #026.1, #026.2 (T-047) · Stand: Sonderumgebung: Compose

32. In der Windows-App (Server `http://localhost:5173`) als Inhaberin anmelden. Unter **Verwaltung** › **Kassa & Geld** › **Zahlungen** einen eigenen Stripe-Testschlüssel (`sk_test_…`) eintragen und speichern. Dann `docker compose -f compose.yaml -f compose.scale.yaml restart api` ausführen und in der Windows-App weiterarbeiten (Seite wechseln, **Zahlungen** öffnen).
Expected: Die Anmeldung klappt, der Zugang gilt als hinterlegt. Nach dem Neustart bleibt die Windows-App angemeldet (kein Anmeldebildschirm), der Stripe-Zugang gilt weiter als hinterlegt. Die Live-Verbindung baut sich nach kurzer Zeit wieder auf.
Quelle: #026.3, #026.4 (T-047) · Stand: Sonderumgebung: Compose

33. `http://localhost:5173/dashboard/` im Browser öffnen und koppeln, in der Windows-App im selben Standort mehrere Termine nacheinander verschieben, einchecken und absagen.
Expected: Jede Änderung erscheint ohne Neuladen auf der Tafel, ob sie an `aispa-api-1` oder `aispa-api-2` hängt (Protokolle mit `docker compose … logs -f api` ansehen: die Anfragen verteilen sich auf beide).
Quelle: #026.5 (T-047) · Stand: Sonderumgebung: Compose

34. `docker stop aispa-api-2` ausführen, in der Windows-App einen Termin anlegen und im Browser unter `http://localhost:5173/buchen/` eine Online-Buchung beginnen.
Expected: Beides funktioniert weiter (nur die erste Anfrage kann einen Augenblick länger dauern). Danach `docker start aispa-api-2`; sobald sie `/health` mit 200 beantwortet (`docker exec aispa-web-1 wget -q -O /dev/null http://aispa-api-2:8080/health`, Exitcode 0), bekommt sie wieder Anfragen (T-177: `api` hat keinen eigenen Healthcheck mehr).
Quelle: #026.6 (T-047) · Stand: Sonderumgebung: Compose

35. Den Posteingang mit einem Antwortentwurf öffnen und auf **Senden** klicken.
Expected: Die Antwort kommt in Mailpit an; im Protokoll des Workers steht der Versand, in keinem der beiden `api`-Protokolle (Einzelheiten der Mail-Queue: Schritte 25 bis 30).
Quelle: #026.7 (T-047) · Stand: Sonderumgebung: Compose

36. Nur wenn ein Google-Zugang für den Kundenbereich eingerichtet ist: Anmeldung mit Google im Kundenbereich, deren Rückruf über die zweite Instanz läuft (state und Correlation-Cookie sind mit dem Schlüsselring geschützt).
Expected: Die Anmeldung schließt ab, auch wenn Hinweg und Rückruf an verschiedenen Instanzen enden. Ohne Google-Zugang entfällt der Schritt.
Quelle: #026.8 (T-047) · Stand: Sonderumgebung: Compose

37. `docker compose -f compose.yaml -f compose.scale.yaml down -v`, danach `docker compose up -d --build` ohne Zusatzdatei.
Expected: Der alte Aufbau startet wie bisher mit einer API unter `http://localhost:5086`, ohne Redis und Worker; die Windows-App meldet sich dort an. Danach `docker compose down`.
Quelle: #026.9 (T-047) · Stand: Sonderumgebung: Compose

## Mehrinstanz mit Aspire und Redis

Start: Docker Desktop läuft; `cd web && npm install`, danach `dotnet run --project src/AispaStudio.AppHost --launch-profile https -- --Live:Backplane=Redis` (eine API-Instanz), im Dashboard die Ressource `windows-app` starten und anmelden. Schritt 41 braucht den Aufbau ohne `-- --Live:Backplane=Redis`, Schritt 42 den Compose-Aufbau.

38. Im Dashboard die Ressourcen ansehen, dann das Protokoll der Ressource `api`.
Expected: Die Ressource `redis` läuft, `api` startet erst danach. Im Protokoll steht eine Zeile „Live-Backplane: Redis; Meldungen gehen an alle Instanzen“, in keiner Zeile steht ein Kennwort oder die Verbindungszeichenfolge.
Quelle: #025.1 (T-046) · Stand: Sonderumgebung: Compose

39. In der Windows-App den Kalender öffnen, einen Termin anlegen, verschieben und absagen. Danach `docker exec <redis-container> redis-cli -a "<Passwort aus dem Dashboard, Ressource redis>" PUBSUB CHANNELS "aispa*"` aufrufen.
Expected: Der Termin erscheint, wandert und verschwindet ohne Neuladen; die Meldungen laufen über Redis und kommen an derselben Instanz an. Der Aufruf zeigt mehrere Kanäle mit dem Präfix `aispa` (einer je Gruppe und je Verbindung).
Quelle: #025.2 (T-046) · Stand: Sonderumgebung: Compose

40. Die Ressource `redis` im Dashboard stoppen und in der Windows-App einen weiteren Termin anlegen. Danach `redis` wieder starten und einen Termin anlegen.
Expected: Bei gestopptem Redis wird der Termin gespeichert und erscheint nach dem Neuladen des Kalenders, aber nicht live. Im Protokoll der API steht je Meldung eine Warnung „Live-Meldung „Terminänderung“ nicht zugestellt: Redis (Live:Backplane) ist nicht erreichbar …“, keine Wiederholung, und die Ressource `api` bleibt „Healthy“. Nach dem Neustart von Redis kommen nach kurzer Zeit (die Instanz verbindet im Hintergrund neu) Meldungen wieder live an; sonst die Windows-App neu starten und melden.
Quelle: #025.4, #025.5 (T-046) · Stand: Sonderumgebung: Compose

41. AppHost beenden und ohne `-- --Live:Backplane=Redis` neu starten.
Expected: Es gibt keine Ressource `redis`; im Protokoll der API steht „Live-Backplane: aus; Meldungen erreichen nur die Clients dieser Instanz“, der Kalender verhält sich wie vorher.
Quelle: #025.6 (T-046) · Stand: Sonderumgebung: Compose

42. `docker compose run --rm -e Live__Backplane=Redis api`, danach mit `-e Live__Backplane=1`.
Expected: Beide Male bricht der Start sofort ab, zuerst mit „Live:Backplane=Redis braucht die Verbindungszeichenfolge ConnectionStrings:redis …“, dann mit „Live:Backplane „1“ ist ungültig; erlaubt sind None (Standard) und Redis.“ Danach `docker compose down`.
Quelle: #025.7 (T-046) · Stand: Sonderumgebung: Compose

## Drucker

Start: `dotnet run --project src/AispaStudio.AppHost`, Ressource `windows-app`, als Inhaberin anmelden; in Windows „Microsoft Print to PDF“ oder OneNote als Standarddrucker, ein zweiter Drucker ist eingerichtet.

43. **Team** › **Wochenplan**, eine veröffentlichte Woche wählen, **Ausgabe** › **Drucken …** (Gruppe „Aushang · veröffentlichter Stand“). Im Dialog den zweiten Drucker wählen, die Ausrichtung ansehen, **Querformat** wählen und drucken.
Expected: Nach ein bis zwei Sekunden öffnet sich der Druckdialog von Windows („Microsoft Edge WebView2 – Drucken“), unten steht kurz „Druckdialog geöffnet“. Es öffnet sich weder OneNote noch eine Frage nach dem Speicherort. Kein zusätzliches Fenster der App und kein Eintrag in der Taskleiste. Der zweite Drucker ist wählbar; notieren, ob die Ausrichtung auf Hoch- oder Querformat vorbelegt war. Der Ausdruck zeigt den ganzen Aushang auf einer Seite quer, mit scharfer Schrift, nicht leer.
Quelle: #124.1, #124.2 (T-099) · Stand: Sonderumgebung: Drucker

44. **Ausgabe** › **Drucken …** noch einmal wählen und im Dialog **Abbrechen**.
Expected: Der Dialog geht wieder auf und schließt ohne Druck, in der App steht keine Fehlermeldung, die Druckerwarteschlange bleibt leer.
Quelle: #124.3 (T-099) · Stand: Sonderumgebung: Drucker

45. **Kassa**, einen Beleg öffnen, **A4 drucken**, im Dialog „Microsoft Print to PDF“ wählen und in eine Datei drucken.
Expected: Das PDF zeigt die Rechnung mit Rändern und Schrift wie bei **PDF speichern**.
Quelle: #124.4 (T-099) · Stand: Sonderumgebung: Drucker

46. Einen Gutschein verkaufen, unter dem Beleg **Drucken**, im Dialog **Abbrechen**; danach **Gutscheinliste …** › **PDF speichern**.
Expected: In der Spalte „Versand“ steht beim Gutschein „Zum Drucken geöffnet am <Datum>“.
Quelle: #124.5 (T-099) · Stand: Sonderumgebung: Drucker

47. Die App mit dem Kreuz schließen.
Expected: Die App beendet sich ganz; im Task-Manager bleibt kein Prozess „AispaStudio.Desktop“.
Quelle: #124.6 (T-099) · Stand: Sonderumgebung: Drucker

## Setup und Updates

Start: Ein Windows-PC ohne AISPA Studio; ein grüner Stand auf `main` hat das Release „Windows-Setup“ gefüllt. `AispaStudioApp-win-Setup.exe` aus dem Release „Windows-Setup“ laden und starten.

48. Die Warnung von SmartScreen über „Weitere Informationen“ und „Trotzdem ausführen“ bestätigen. Dann ein Spa einrichten, einen Kunden anlegen, die App schließen.
Expected: Das Setup läuft ohne Administratorrechte durch, holt fehlende Voraussetzungen nach und startet die App mit der Startauswahl. Im Startmenü steht „AISPA Studio“. Das Programm liegt unter `%LOCALAPPDATA%\AispaStudioApp`, die Daten unter `%LOCALAPPDATA%\AispaStudio`.
Quelle: #147.1, #147.2 (T-131) · Stand: Sonderumgebung: zweiter PC

49. Nach einem neueren Stand auf `main` die App starten, zwei Minuten warten, schließen und wieder starten.
Expected: Der zweite Start spielt das Update ein und zeigt danach die Anmeldung. Der Kunde ist noch da.
Quelle: #147.3 (T-131) · Stand: Sonderumgebung: zweiter PC

50. Die Sicherung einrichten und die Windows-Aufgabe „AISPA Studio Sicherung“ von Hand ausführen, während die App offen ist und ein Update bereitliegt.
Expected: Die Sicherung läuft, die offene App bleibt offen. `app.log` nennt keinen Fehler der Update-Prüfung.
Quelle: #147.4 (T-131) · Stand: Sonderumgebung: zweiter PC

51. AISPA Studio über „Apps“ in den Windows-Einstellungen deinstallieren.
Expected: Der Ordner `AispaStudioApp` ist weg, der Datenordner `AispaStudio` mit der Datenbank ist noch da.
Quelle: #147.5 (T-131) · Stand: Sonderumgebung: zweiter PC

## Einzelplatz ohne Einrichtung

Start: Auf einem PC ohne laufenden Server die Datei `%LOCALAPPDATA%\AispaStudio\einstellungen.json` umbenennen (die Umgebungsvariable `AISPA_API_URL` ist nicht gesetzt), dann `AispaStudio.Desktop.exe` ohne Schalter starten. Für die Schritte ab 57 ein Einzelplatz ohne Spa (frischer Datenordner oder nach **Neues Spa auf diesem PC einrichten**).

52. Den Start abwarten.
Expected: Nach wenigen Sekunden steht „Willkommen bei AISPA Studio“ mit **Neues Spa auf diesem PC einrichten** und drei Nebenwegen. Der Hauptknopf hat den Fokus.
Quelle: #146.1 (T-132) · Stand: Sonderumgebung: Einzelplatz

53. **Mit einem vorhandenen Spa verbinden** wählen.
Expected: Die Karte „Keine Verbindung“ mit Netzwerk- und Server-Verbindung erscheint, der Fokus steht auf **Erneut versuchen**. **Erneut versuchen** zeigt die Startauswahl nicht wieder.
Quelle: #146.2 (T-132) · Stand: Sonderumgebung: Einzelplatz

54. Die App schließen, neu starten und **Beispiel-Spa ansehen** wählen.
Expected: Die App startet neu und richtet das Beispiel-Spa ein. Nach dem Schließen und einem Start ohne Schalter steht wieder die Startauswahl.
Quelle: #146.3 (T-132) · Stand: Sonderumgebung: Einzelplatz

55. **Neues Spa auf diesem PC einrichten** wählen und die Karte ansehen.
Expected: Die App startet neu im Einzelplatz und zeigt „Spa einrichten“ mit „Schritt 1 von 3“ und den Feldern „Name des Spas“ und „Land“. Der Fokus steht im Namen, **Weiter** ist grau. Jeder weitere Start läuft als Einzelplatz, ohne Startauswahl.
Quelle: #146.4 (T-132), #148.1 (T-133) · Stand: Sonderumgebung: Einzelplatz

56. Einen Namen eintragen und Enter drücken, danach **Zurück** wählen.
Expected: Schritt 2 mit „Erster Standort“; „Aus einer Sicherung wiederherstellen“ und „Mit einem bestehenden Spa verbinden“ sind nicht mehr zu sehen. Nach **Zurück** steht Schritt 1 mit dem eingetragenen Namen.
Quelle: #148.2, #148.3 (T-133) · Stand: Sonderumgebung: Einzelplatz

57. „Aus einer Sicherung wiederherstellen“ aufklappen, in das Feld „Wiederherstellungsschlüssel“ klicken und Enter drücken.
Expected: Die Seite bleibt in Schritt 1, der Bereich bleibt offen.
Quelle: #148.4 (T-133) · Stand: Sonderumgebung: Einzelplatz

58. Den Bereich schließen, mit **Weiter** bis Schritt 3 gehen, Name, Benutzername und zwei verschiedene Passwörter mit je 8 Zeichen eintragen und **Spa einrichten** wählen. Danach die Wiederholung an das Passwort angleichen und **Spa einrichten** noch einmal wählen.
Expected: Zuerst steht die Meldung, dass die Passwörter nicht übereinstimmen, in Schritt 3; die Eingaben bleiben. Danach meldet die App an und zeigt das leere Spa mit dem Assistenten „Betrieb einrichten“.
Quelle: #148.5, #148.6 (T-133) · Stand: Sonderumgebung: Einzelplatz

59. Nach der Anmeldung die Ansicht ansehen.
Expected: Der Assistent „Betrieb einrichten“ steht beim Schritt Öffnungszeiten, Montag bis Samstag 09:00 bis 18:00 als Vorschlag, **Speichern** ist der Hauptknopf.
Quelle: #149.1 (T-135) · Stand: Sonderumgebung: Einzelplatz

60. Den Beginn am Montag auf 08:00 ändern, Enter drücken.
Expected: „Gespeichert“; der Assistent bleibt im Schritt, der Schritt gilt als erledigt. Unter „Standorte & Räume“ stehen später dieselben Zeiten.
Quelle: #149.2 (T-135) · Stand: Sonderumgebung: Einzelplatz

61. **Weiter** wählen, einen Raumnamen eintragen, Enter drücken; einen zweiten Namen tippen und Esc drücken.
Expected: Der erste Raum steht in der Liste. Esc leert das Feld und holt nicht den ersten Namen zurück; der Assistent bleibt offen.
Quelle: #149.3 (T-135) · Stand: Sonderumgebung: Einzelplatz

62. **Weiter** wählen. Im Schritt Behandlungen ein Paket anhaken und **Behandlungen anlegen** wählen, danach dasselbe Paket noch einmal anlegen.
Expected: Eine Meldung nennt, wie viele Behandlungen angelegt und übersprungen wurden; im Paket steht „vorhanden“. Der Hinweis auf fehlende Preise bleibt. Beim zweiten Anlegen: 0 angelegt, alle übersprungen; in der Verwaltung steht keine Behandlung doppelt.
Quelle: #149.4, #149.5 (T-135) · Stand: Sonderumgebung: Einzelplatz

63. **Weiter** wählen. Im Schritt Team Vorname und Nachname eintragen und **Person hinzufügen** wählen.
Expected: Die Person steht in der Liste; im Bereich „Team“ hat sie die Qualifikationen und die Öffnungszeiten als Arbeitszeit.
Quelle: #149.6 (T-135) · Stand: Sonderumgebung: Einzelplatz

64. **Schließen** wählen, „Unternehmen“ öffnen und auf der Karte „Betrieb einrichten“ **Assistent starten** wählen.
Expected: Die Karte zeigt den neuen Stand; der Assistent öffnet beim ersten offenen Schritt.
Quelle: #149.7 (T-135) · Stand: Sonderumgebung: Einzelplatz

65. Im Assistenten einen Vornamen tippen und Esc drücken; danach in der Seitenleiste „Kalender“ wählen.
Expected: Esc schließt nicht. Der Klick in die Seitenleiste schließt den Assistenten.
Quelle: #149.8 (T-135) · Stand: Sonderumgebung: Einzelplatz

66. „Unternehmen“ öffnen, auf der Karte „Betrieb einrichten“ **Assistent starten** wählen und mit **Weiter** und **Überspringen** bis hinter den letzten Schritt gehen.
Expected: „Das Spa ist bereit für den ersten Termin“ mit Behandlung, Tag, Uhrzeit und Standort. Unter „Noch zu tun“ stehen die Kassa und der Hinweis auf fehlende Preise.
Quelle: #150.1 (T-136) · Stand: Sonderumgebung: Einzelplatz

67. Bei „Behandlungen anlegen“ **Zum Schritt** wählen, dann im Schritt Team in das Feld „Nachname“ klicken und einen Namen tippen.
Expected: Der Assistent steht im Schritt Behandlungen. Im Schritt Team bleibt der Fokus beim Tippen im Feld „Nachname“.
Quelle: #150.2 (T-136) · Stand: Sonderumgebung: Einzelplatz

68. Zur Abschlussseite zurückgehen und **Probetermin im Kalender** wählen.
Expected: Der Assistent schließt, der Kalender zeigt den genannten Tag am genannten Standort mit dem Raum und der Person aus dem Assistenten. Ein Termin mit einer Behandlung aus dem Paket lässt sich dort anlegen.
Quelle: #150.3 (T-136) · Stand: Sonderumgebung: Einzelplatz

69. Auf einem zweiten frischen Einzelplatz den Assistenten ohne Eingaben bis zum Ende überspringen.
Expected: „Noch nicht buchbar“ mit dem Grund; **Zurück** ist der Hauptknopf und gut lesbar. Esc schließt den Assistenten.
Quelle: #150.4 (T-136) · Stand: Sonderumgebung: Einzelplatz

70. Die Hilfe öffnen und „Erste Schritte“ suchen.
Expected: Das Thema zeigt den Weg von der Startauswahl bis zum Probetermin mit drei Bildern; die Verweise unter „Danach“ öffnen ihre Themen.
Quelle: #150.5 (T-136) · Stand: Sonderumgebung: Einzelplatz

71. Die App schließen und die umbenannte `einstellungen.json` zurücklegen.
Expected: Der PC startet wie vor dem Test.
Quelle: #146.5 (T-132) · Stand: Sonderumgebung: Einzelplatz

## Technische Prüfungen im Repository

Start: Repository-Ordner, Bash oder PowerShell; keine Docker-Umgebung nötig.

72. Nacheinander mit je einer gesetzten Umgebungsvariablen bauen: `Hosting__Role=Worker`, `DataProtection__Store=Database` und `Live__Backplane=Redis`, jeweils `dotnet build src/AispaStudio.Api --no-incremental` (Bash: `Hosting__Role=Worker dotnet build …`; PowerShell: `$env:Hosting__Role = "Worker"; dotnet build src/AispaStudio.Api --no-incremental; $env:Hosting__Role = $null`). Nach jedem Build `git status web/openapi` ausführen.
Expected: Alle drei Builds laufen durch, `web/openapi/aispa-api.json` ist unverändert (die OpenAPI-Erzeugung gilt immer als `All`, `FileSystem` und `Live:Backplane=None`).
Quelle: #020.6 (T-041), #021.7 (T-042), #025.8 (T-046) · Stand: offen

## Gestrichen

- #020.7 (T-041): doppelt, ein Hinweis auf bekannte Grenzen und kein Prüfschritt („Kein Fehler dieser Aufgabe“); die Grenzen (Live-Nachrichten aus dem Worker, Mail-Queue je Instanz) sind seit T-046 und T-048 behoben und in den Schritten 38 bis 42 und 25 bis 30 geprüft
- #021.8 (T-042): doppelt zu Schritt 36 (#026.8); der Block nennt selbst, dass dies kein Schritt des Blocks ist, sondern ein Vormerken für den Handtest von T-047

Result: ☐
