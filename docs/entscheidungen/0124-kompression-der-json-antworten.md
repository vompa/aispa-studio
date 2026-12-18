# 0124. Kompression der JSON-Antworten, Antworten mit Geheimnissen ausgenommen

- **Status:** angenommen
- **Datum:** 17.12.2026
- **Entschieden von:** Auftraggeber (Maßnahme 1 aus dem Prüfbericht), Ausgestaltung Claude, autonom nach ADR 0019

## Kontext

Weder API noch nginx haben komprimiert, und die Windows-App hat keine Kompression angefragt (Prüfbericht). Kompression über HTTPS kann Geheimnisse verraten, die zusammen mit beeinflussbarem Text in einer Antwort stehen (BREACH): Die Länge der komprimierten Antwort verrät, ob ein geratener Text dem Geheimnis gleicht.

## Optionen

| Option | Bewertung |
| --- | --- |
| A: in der API, nur `GET`, Ausnahmen am Endpunkt | gewählt: wirkt unabhängig vom Hosting, im Test prüfbar |
| B: `gzip on` in nginx | verworfen: fehlt im Einzelplatz und bei jedem anderen Aufbau, Ausnahmen lägen weit weg vom Endpunkt |
| C: in der API für alles, Ausnahmen über `HttpsCompressionMode` | verworfen: greift nur, wenn die API selbst HTTPS sieht, und hinter Router oder Proxy sieht sie http |

## Entscheidung

- Komprimiert werden `application/json` und `application/problem+json` auf `GET` unter `/api`, mit Brotli, ersatzweise Gzip.
- Nie komprimiert werden alle anderen Methoden, alles unter `/api/auth` und `/api/online` und jeder Endpunkt mit `.WithoutResponseCompression()`. Beim Anlegen dieses ADR sind das: Kalender-Abos (private iCal-Adressen), Kalender-Feeds eines Standorts (Token in der ICS-Adresse), der Datenexport eines Gastes (Gutscheincodes neben Terminnotizen), Gutscheine unter `/api/pos/vouchers`, Belege einer Kassa und einzelne Belege, Pakete eines Gastes (alle drei mit einlösbarem Gutscheincode), Zahlungskonto und Fiskal-Anmeldung einer Kassa (Umsatzzählerschlüssel).
- **Regel für neue Endpunkte:** Trägt die Antwort eines `GET` ein Token, einen Schlüssel, eine Adresse mit Token oder einen einlösbaren Code, bekommt der Endpunkt `.WithoutResponseCompression()` und einen Fall in `JsonResponseCompressionTests`.
- Stufe `Optimal`, ohne Schalter, auch im Einzelplatz.
- Die Windows-App setzt `AutomaticDecompression` am `HttpClientHandler`.

## Begründung

Gemessen mit Brotli in .NET 11 an drei Antworten aus den Beispieldaten:

| Antwort | roh | `Fastest` | `Optimal` |
| --- | ---: | ---: | ---: |
| Kalendertag | 72.924 B | 8.427 B in 0,08 ms | 7.428 B in 0,37 ms |
| Kundenliste (100) | 50.911 B | 6.725 B in 0,05 ms | 5.984 B in 0,26 ms |
| Managementbericht | 52.480 B | 10.195 B in 0,08 ms | 9.366 B in 0,36 ms |

`Optimal` spart weitere 8 bis 12 % und kostet unter 0,4 ms bei Antwortzeiten von 20 bis 150 ms. In der Gesamtmessung war kein Unterschied der Antwortzeit zu sehen.

## Folgen und Stand

- Die sechs Endpunkte der Baseline antworten 67 bis 90 % kleiner, direkt und über nginx.
- Ein künftiger Endpunkt mit Geheimnis ohne Markierung wäre komprimiert; das hält nur die Regel oben. Die Cookies des Teams sind `SameSite=Strict`, fremde Seiten können damit keine angemeldeten Anfragen auslösen.
- Die Terminnotiz enthielt bei einer Online-Buchung mit Gutschein den vollen Code neben dem freien Text des Gastes und wäre damit über BREACH ableitbar gewesen. Seit T-382 (17.12.2026) hängt der Gutschein per Id am Termin, die Notiz nennt keinen Code, und die Kassa holt ihn über den unkomprimierten Endpunkt `pick`. Das gilt für neue Buchungen; vorher gebuchte Termine behalten ihre alte Notiz.
- Bewusst offen: Kompression der statischen Dateien der Web-Oberflächen.
