# 0114. Typisierte Routen für schreibende Aufrufe der Windows-App, Typ- und Query-Prüfung im Pfad-Test

- **Status:** angenommen
- **Datum:** 06.12.2026
- **Entschieden von:** Auftraggeber (Frage vom 06.12.2026: „Lohnt sich ein streng typisierter API-Client für die Windows-App?“; Umsetzung freigegeben am 06.12.2026), Ausarbeitung Claude nach drei Reviews und einer Diskussionsrunde

## Kontext

[ADR 0113](0113-api-vertrag-und-geschwindigkeit-der-windows-app.md) hat den erzeugten .NET-Client zurückgestellt (Punkt 8) und stattdessen den Pfad-Test eingeführt (Punkt 2). Der Auftraggeber fragt nun, ob sich ein streng typisierter Client doch lohnt. Die Modelle teilen sich App und API schon über `AispaStudio.Contracts`; der Client soll sie verwenden.

**Stand am 06.12.2026 vor der Umsetzung, nach dem Entfernen ungenutzter Endpunkte (gemessen, nicht geschätzt):**

- Die Windows-App ruft die API über `IAispaApi` und `IWorkstationApi` mit Pfaden als Text auf: `GetAsync<T>(string path)`, `PostAsync<T>(path, object? body)` usw. (`src/AispaStudio.Client/IAispaApi.cs:44-64`, `src/AispaStudio.Desktop/Services/IWorkstationApi.cs:35`).
- `DesktopApiPathTests` (1046 Zeilen, Roslyn-Syntaxbaum) prüfte 614 Aufrufe streng auf Pfad und Methode gegen `web/openapi/aispa-api.json`; 100 von 106 zusammengesetzten Pfaden löst er auf.
- **Nicht geprüft** sind: ob das Typargument `T` zum Antwortschema passt, ob Query-Parameter existieren und Pflichtparameter gesetzt sind, ob der gesendete Rumpf zum Schema der Operation passt, und die Routen in den Stubs der Desktop-Tests.
- Das Dokument hat 632 Operationen, davon 355 schreibend (223 POST, 84 PUT, 46 DELETE, 2 PATCH); 317 davon liegen unter `/api/v1/` (312) und `/api/operator/` (5), 38 im Kundenbereich `/api/online/`. 128 schreibende Operationen haben keinen Rumpf, 81 keine Antwort mit Rumpf (204 oder 202), 5 nehmen oder liefern etwas anderes als JSON. Nur **9** schreibende Operationen haben Query-Parameter (7 in der Team-API, 2 im Kundenbereich), nur eine davon einen Pflichtparameter (`DELETE /api/v1/accounting/settings?country=`).
- Windows-App und Client enthielten **301 schreibende Aufrufe mit Pfad als Text** (`PostAsync`, `PutAsync`, `PatchAsync`, `DeleteAsync`, `PostFileAsync`, `PostOrQueueAsync`, gezählt wie die Sperrklinke, einschließlich zwei Weiterreichungen im `ApiClient`). Der größere Teil nennt den Pfad am Aufruf, der Rest setzt ihn aus Variablen zusammen; viele nennen `<object>` als Antworttyp oder senden `null` als Rumpf. Vier schreibende Aufrufe hängen eine Query an (`InboxViewModel.cs:962`, `RosterDayEditorViewModel.cs:389`, `AccountingViewModel.cs:632` und `:671`).
- Typ `T` gegen das 2xx-Schema: Bei einer Probemessung passten 494 bis 496 von 496 vergleichbaren Aufrufen; der erste Lauf des erweiterten Tests bestätigt es (siehe „Folgen und Stand“). Von den Schemas heißen alle bis auf sechs wie ihr Typ in `AispaStudio.Contracts`, alle `operationId` sind eindeutig.
- Der Rumpf ist an jedem Aufruf `object? body`. Nur rund 30 % der Rümpfe sind am Aufruf syntaktisch als Typ zu erkennen (`new XRequest(…)`); der Rest sind Variablen.
- Die Desktop-Tests stubben auf HTTP-Ebene (`tests/AispaStudio.Desktop.Tests/StubApi.cs`, ein `HttpMessageHandler`): rund 2626 Routen-Literale `"METHODE /api/…"`, 770 verschiedene, in 296 Dateien (nach Auflösung von Konstanten und Hilfsmethoden 3081 Routen). Niemand prüft, ob es diese Routen in der API gibt. Außer `HttpApiClient` und `ApiClient` setzt keine Klasse `IAispaApi` oder `IWorkstationApi` um; es gibt keine Interface-Attrappen.
- Der Pfadtext `api/…` ist die Währung der App: Schlüssel im `OfflineCache`, Pfad der vorgemerkten Aufrufe (`PendingChange.Path`, `Services/ApiClient.cs:166`, gesendet in `:339-343`), Sperrliste `OfflineCache.CanQueue` (`Services/Offline.cs:332`), Regex `^api/locations/…/calendar/days\?` (`Offline.cs:814`) und Schlüssel der Stubs ([ADR 0085](0085-api-version-in-den-pfaden.md), Punkt 6).
- **Historisch belegt ist kein einziger Fehler,** den ein typisierter Client verhindert hätte (Durchsicht von `git log` und PR-Protokoll). Der Pfad-Test fand beim ersten Lauf keine Abweichung.
- Dagegen steht: Den meisten Code schreiben Agenten. Ein erfundener Pfad oder ein falscher Rumpftyp fällt heute erst im Testlauf der API auf, ein falscher Rumpf gar nicht. Die App ist noch nie ausgerollt; Rücksicht auf alte Fassungen gibt es nicht.

## Optionen

| Option | Bewertung |
| --- | --- |
| A: Nichts weiter, der Pfad-Test genügt | Verworfen als alleinige Lösung. Typ `T`, Query und Stub-Routen bleiben ungeprüft, obwohl die Prüfung wenig kostet. |
| A+: Pfad-Test erweitern (Typ `T` gegen 2xx-Schema, Query-Namen und Pflichtparameter, Stub-Routen der Desktop-Tests) | **Gewählt, sofort.** 2 bis 3 Tage, kein Eingriff in die App. Der Rumpftyp bleibt damit ungeprüft: syntaktisch sind nur rund 30 % erkennbar, ein semantisches Modell (Compilation statt Syntaxbaum) wäre teuer und brüchig. |
| B: Fremder Generator (Kiota, NSwag, Refitter) | Verworfen. Ersetzt `HttpApiClient` mit Sitzung, Gerätebindung, `ApiResult` und Offline-Haken. Zweite DTO-Welt oder Mapping auf `AispaStudio.Contracts`. Umgang mit OpenAPI 3.1 (`type: [x, "null"]`) nicht durchgehend ausgereift. |
| C: Eigene typisierte Fassade für alle Aufrufe, als Roslyn-Source-Generator im Build | Verworfen in dieser Form. 10 bis 13 Tage bis 3 Wochen für 657 Aufrufstellen, Generator im Build verlängert jeden Build und ist schwer zu debuggen. Für lesende Aufrufe fehlt der belegte Nutzen, und die Query müsste byte-gleich zu den heutigen Cache-Schlüsseln formatiert werden (Datum, Enum, weggelassene Werte). |
| C-dünn: Eingecheckte Routen-Datei aus `aispa-api.json`, nur für schreibende Aufrufe, Überladungen über den bestehenden Text-Methoden | **Gewählt, nach A+, mit Pilot und Abbruchkriterium.** Schließt die Rumpftyp-Lücke, die der Test nicht schließen kann. Pfadtext bleibt byte-gleich, Warteschlange, Cache, ETag und `StubApi` bleiben unverändert. |
| D: Geteilte Endpunkt-Konstanten in `AispaStudio.Contracts`, die Server (`MapGet`) und Client nutzen | Verworfen. 659 `Map*`-Aufrufe in 99 Gruppen umbauen, die Typbindung wäre auf dem Server nicht erzwungen, dritte Wahrheit neben Code und Dokument. Für SignalR gibt es das schon (`LiveHubContract`) und bleibt so. |
| E: Roslyn-Analyzer, der Text-Aufrufe im Editor meldet | Zurückgestellt. Die Sperrklinke im Test (Punkt 4) leistet dasselbe in der CI ohne ein weiteres Projekt im Build. Ein Analyzer lohnt erst, wenn die Regel trotz Test wiederholt verletzt wird. |
| Interface-Attrappen statt `StubApi` | Verworfen. `StubApi` prüft den echten HTTP-Weg samt Version, Cookie und Serialisierung; 296 Testdateien hängen daran. |

## Entscheidung

1. **A+ zuerst.** `DesktopApiPathTests` prüft zusätzlich:
   - **Typargument `T` gegen das 2xx-Schema** der Operation. Der Schemaname ist der Name des Typs in `AispaStudio.Contracts`; `uuid` entspricht `Guid`; `List<T>`, `IReadOnlyList<T>` und `T[]` gelten als gleich. `<object>` ist nur bei einer Operation ohne Antwortrumpf erlaubt.
   - **Query-Namen** aus dem Pfad-Literal gegen `parameters` der Operation. Ein unbekannter Name und ein fehlender Pflichtparameter sind Fehler.
   - **Stub-Routen der Desktop-Tests** (`"METHODE /api/…"`): Pfad und Methode müssen im Dokument stehen. Bewusste 404-Stubs stehen in einer kurzen Ausnahmeliste mit Grund.
   - **Nicht** den Rumpftyp. Diese Lücke bleibt für jeden Text-Aufruf bestehen und wird hier ausdrücklich als ungeprüft benannt.
   - Was der erste Lauf findet, steht mit Zahl und Fundstelle im [PR-Protokoll](../umsetzung/pr-protokoll.md).

2. **Routen-Datei für schreibende Operationen.**
   - `src/AispaStudio.Client/ApiRoutes.g.cs` entsteht aus `web/openapi/aispa-api.json`, ist eingecheckt, und die CI bricht ab, wenn sie veraltet ist (wie `web/src/api/schema.d.ts`). Kein Source-Generator im Build, kein fremder Generator.
   - Je schreibender Operation unter `/api/v1/` gibt es eine Fabrikmethode nach Tag und `operationId`, zum Beispiel `ApiRoutes.Appointments.Move(appointmentId)`. Sie liefert `ApiRoute<TBody, TResult>` mit HTTP-Methode und Pfadtext `api/…`. Der Text ist byte-gleich zum heutigen Literal; `/v1` hängt weiter `HttpApiClient` an.
   - Typen kommen nur aus `AispaStudio.Contracts`. Operationen ohne Rumpf und ohne Antwortrumpf bekommen eigene Formen der Route (kein `object`). Pfadparameter sind typisiert (`Guid`, `DateOnly` als `yyyy-MM-dd`, `int`, `long`, Enum, Text).
   - **Die Query bleibt Text beim Aufrufer.** Das betrifft 9 schreibende Operationen im Dokument und 4 Aufrufe in der App. Den Namen der Query prüft der Test aus Punkt 1.
   - Datei-Antworten, Rümpfe ohne JSON (5 Operationen) und die 6 Schemas ohne Typ in `AispaStudio.Contracts` (`DayOfWeek`, `ProblemDetails`, `HttpValidationProblemDetails`, `IFormFile`, `PasskeyRequestOptions`, `PasskeyCreationOptions`) bekommen keine Route oder eine von Hand benannte Zuordnung im Erzeuger; sie bleiben sonst Text-Aufrufe.

3. **Überladungen statt neuem Client.** `IAispaApi` und `IWorkstationApi` bekommen `SendAsync(route, body)` und `PostOrQueueAsync(route, body, description, preview, queuedBody)`. Sie reichen an die bestehenden Text-Methoden durch. `PostOrQueueAsync` nimmt nur Routen mit Antworttyp `AppointmentDto`; `queuedBody` hat den Typ des Rumpfs. Offline-Warteschlange, Cache-Schlüssel, ETag und `StubApi` ändern sich nicht.

4. **Sperrklinke.** Ein Test zählt die schreibenden Text-Aufrufe (`PostAsync`, `PutAsync`, `PatchAsync`, `DeleteAsync`, `PostFileAsync`, `PostOrQueueAsync` mit Pfad als Text; Startwert nach dem Pilot 262). Die Zahl darf nur sinken. Neue schreibende Aufrufe nutzen Routen. Lesende Text-Aufrufe bleiben erlaubt. Aufrufe über eine Route gelten im Pfad-Test als geprüft.

5. **Pilot: Termine.** Umgestellt werden die 7 Aufrufe von `PostOrQueueAsync` (`CalendarViewModel.cs:1410` und `:1480`, `BookingViewModel.cs:673`, `AppointmentViewModel.cs:311`, `:602`, `:696`, `PosViewModel.Substitute.cs:218`) und die 32 schreibenden Aufrufe mit Pfad am Aufruf in `AppointmentViewModel*`, `CalendarViewModel*` und `BookingViewModel`. Die 9 zusammengesetzten Aufrufe dort (`AnamnesisPath`, `CardPath`, `ConsentPath`, Schließzeiten) bleiben vorerst Text.

6. **Abbruch.** Der Pilot endet und es bleibt bei A+ allein, wenn
   - die Umstellung der Aufrufstellen länger als 2 Arbeitstage dauert,
   - eine Zeile in `Offline.cs`, an `PendingChange`, an den Cache-Schlüsseln oder an der Serialisierung des vorgemerkten Rumpfs geändert werden muss,
   - ein Desktop-Test seine Stub-Route oder den erwarteten Rumpf ändern muss,
   - mehr als 5 der 31 Operationen des Piloten eine Sonderbehandlung im Erzeuger brauchen.
   
   Dann werden Routen-Datei und Überladungen wieder entfernt; A+ bleibt.

7. **Bestand.** Die übrigen rund 260 schreibenden Aufrufe werden nicht in einem Zug umgestellt, sondern je Modul, wenn dort ohnehin gearbeitet wird, oder als eigenes Paket von 2 bis 3 Tagen je Modul in der Reihenfolge Kassa, Stammdaten, Lager, Kunden, Terminannahme, Rest.

8. **Wiedervorlage.** Routen auch für lesende Aufrufe und die vollständige Umstellung des Bestands werden wieder geprüft, wenn
   - der erste Lauf von A+ mehr als 5 echte Typ- oder Query-Funde bringt,
   - der Test in einem Quartal mehr als 3 echte Abweichungen findet,
   - eine der Ausnahmelisten netto wächst oder mehr als 10 Einträge hat,
   - ein zweiter .NET-Client außerhalb der Windows-App dazukommt.

9. **Verhältnis zu anderen Entscheidungen.**
   - Dieser ADR **ersetzt [ADR 0113](0113-api-vertrag-und-geschwindigkeit-der-windows-app.md) Punkt 8.** Ein fremder Generator (dort Kiota oder NSwag) ist nicht mehr der vorgesehene Weg; kommt je ein vollständiger Client, dann als eigene Fassade aus `aispa-api.json` mit den Typen aus `AispaStudio.Contracts`. Alle anderen Punkte von ADR 0113 gelten weiter; Punkt 2 (Pfad-Test) wird erweitert.
   - **[ADR 0085](0085-api-version-in-den-pfaden.md) Punkt 6 bleibt unberührt:** ViewModels, Offline-Stand und vorgemerkte Aufrufe behalten `api/…`, die Version hängt allein `HttpApiClient` an. Die Routen-Datei enthält deshalb kein `/v1`.

## Begründung

Es gibt keinen belegten Fehler, der einen vollständigen Client rechtfertigt, und 494 bis 496 von 496 Typen passen schon. Der billige Teil des Nutzens (Typ, Query, Stub-Routen) lässt sich im Test holen, ohne die App anzufassen.

Der Rumpftyp ist die eine Lücke, die ein Test nicht sinnvoll schließt. Sie liegt bei den schreibenden Aufrufen, und genau dort ist ein Fehler am teuersten: Ein falscher Rumpf beim Verschieben oder Buchen wird ohne Verbindung vorgemerkt und scheitert erst beim Abgleich. Schreibende Operationen haben fast nie eine Query (9 von 359), die schwierigste Frage eines Clients stellt sich dort also kaum.

Die dünne Fassung hält alles, woran Offline-Betrieb und Tests hängen: Der Pfadtext bleibt dieselbe Zeichenfolge. Eine eingecheckte Datei ist im Review lesbar, kostet keine Build-Zeit und folgt dem Muster, das das Web mit `schema.d.ts` schon hat. Die Sperrklinke macht aus der Regel eine Prüfung, was bei Code von Agenten mehr zählt als eine Zeile in der Anleitung.

Der Pilot mit hartem Abbruch begrenzt den Einsatz auf wenige Tage, falls die Annahme „byte-gleich ohne Eingriff“ nicht hält.

## Folgen und Stand

- **Aufwand:** A+ 2 bis 3 Tage geschätzt, Erzeuger, `ApiRoute`, Überladungen, Sperrklinke und Pilot 3 bis 6 Tage geschätzt; Bestand je Modul 2 bis 3 Tage, freiwillig. Tatsächlich war die Umsetzung von A+ bis Pilot eine Sitzung, weil kein Abbruchkriterium griff.
- **Reihenfolge:** nach dem Entfernen ungenutzter Endpunkte (Paket 4 zu ADR 0113 Punkt 7, [api-ohne-client.md](../umsetzung/api-ohne-client.md)), damit die Routen-Datei nicht für Operationen entsteht, die wegfallen.
- **Betroffene Dateien:** `tests/AispaStudio.Api.Tests/DesktopApiPathTests*.cs`, neu `src/AispaStudio.Client/ApiRoute.cs` und `ApiRoutes.g.cs`, `IAispaApi.cs`, `IWorkstationApi.cs`, `Services/ApiClient.cs`, die ViewModels des Piloten, `.github/workflows/ci.yml` (Prüfung „Routen-Datei ist aktuell“), `docs/development.md` (Konventionen).
- **Unverändert:** `Services/Offline.cs`, `StubApi`, alle bestehenden Desktop-Tests, alle lesenden Aufrufe, das Web.
- **Bekannte Lücke:** Der Rumpftyp bleibt bei jedem Text-Aufruf ungeprüft, bis der Aufruf eine Route nutzt. Die Query schreibender Aufrufe prüft nur der Test, nicht der Compiler.
- **Neue Pakete:** keine.
- **Umgesetzt (06.12.2026):**
  - **A+:** `DesktopApiPathTests` prüft Typargument, Query-Namen, Pflichtparameter und die Stub-Routen (neue Datei `DesktopApiPathTests.Stubs.cs`). Erster Lauf: 574 Aufrufe mit Text-Pfad nach dem Pilot (615 davor) und 3081 Stub-Routen geprüft; **keine echte Abweichung** bei Typ, Query oder Stub-Routen. Die einzige Ausnahme der Stubs ist `GET /api/x/pdf` (`PosVoucherListTests`, bewusst ein 404); die Anmelde-Routen nur für Development stehen schon in der Ausnahmeliste der Pfade. Aufrufe mit unbekanntem Query-Teil auf einer Operation mit Pflichtparameter: 0; Stub-Routen mit unbekanntem Pfadanfang: 0 (die Auflösung folgt Konstanten, `string.Create` und Hilfsmethoden über `using static`). Gegenproben gegen ein kleines Inline-Dokument stehen im Test.
  - **Erzeuger:** `tests/AispaStudio.Api.Tests/ApiRoutesTests.cs` und `.Generator.cs` erzeugen `src/AispaStudio.Client/ApiRoutes.g.cs` aus dem Dokument: 317 Routen in 43 Gruppen. Der Test `ApiRoutes_g_cs_ist_aktuell` vergleicht (mit `AISPA_ROUTEN_SCHREIBEN=1` schreibt er die Datei); eine zweite Prüfung liest jede erzeugte Methode als Syntaxbaum zurück gegen das Dokument. Kein eigener CI-Schritt: die Klasse beginnt mit `A` und läuft in Gruppe 0; der Hinweistext in `ci.yml` nennt die Datei.
  - **Überladungen:** `SendAsync(route, body)`, `SendAsync(route)`, `SendFileAsync(route, body)` in `IAispaApi`/`HttpApiClient`, `PostOrQueueAsync(route, …)` in `IWorkstationApi`/`ApiClient`; alle reichen an die Text-Fassung durch, der Rumpf wird nach seinem tatsächlichen Typ serialisiert wie bisher.
  - **Sperrklinke:** `Schreibende_Aufrufe_mit_Pfad_als_Text_werden_nicht_mehr`, Startwert **262** (301 vor dem Pilot). Der Pfad-Test erkennt `ApiRoutes.…` als erstes Argument als geprüft; `SendAsync` ohne Route ist ein Fehler.
  - **Pilot Termine:** 39 Aufrufe umgestellt (32 direkte, 7 `PostOrQueueAsync`) auf 31 Routen. Kein Abbruchkriterium griff: kein Eingriff in `Offline.cs`, `PendingChange`, Cache-Schlüssel oder Serialisierung, kein bestehender Desktop-Test geändert (nur die neue Datei `ApiRoutesPilotTests`), keine Operation brauchte eine Sonderbehandlung im Erzeuger. Der Compiler zeigte zwei Stellen, an denen eine Id im Pfad `Guid?` ist (`Appointment.GroupId` bei den Gruppenaktionen, `SubscriptionNoticeDto.SubscriptionId` beim erneuten Abruf); beide Aufrufer prüfen den Wert vorher, die Routen bekommen `!.Value`.
- **Nachtrag vom 07.12.2026 zu den Punkten 2, 4, 7 und 8 (Bestand).** Entschieden von: Auftraggeber für den Gegenstand (Bestand der schreibenden Aufrufe auf Routen umstellen, 07.12.2026); Variante B der Ausarbeitung (statt „nur Paket 0“) und `InboxViewModel.cs:817` als Text hat Claude nach einstimmiger Empfehlung von drei Fable-Erarbeitern, zwei Fable-Reviewern und drei Opus-Reviewern gewählt und dem Auftraggeber im Bericht mitgeteilt.
  1. **Berichtigung der Messung (Kontext).** Die App hat **7** schreibende Aufrufe mit Query, nicht 4: zusätzlich `RegisterFiscalViewModel.cs:272` und `:282` (Query über `suffix`) und `DocumentActionsViewModel.cs:144` (Query im `SendPath` des Management-Berichts). Seit dem Pilot löst der Pfad-Test 98 von 106 zusammengesetzten Pfaden auf; die zwei Weiterreichungen in `ApiClient.cs` stehen in `CallExceptions`. Das Dokument hat 355 schreibende Operationen; „9 von 359“ in der Begründung heißt richtig 9 von 355.
  2. **Neu gefundene Lücke, geschlossen (zu Punkt 2).** `ApiRoutes.g.cs` enthält auch für die 7 Operationen der Team-API mit Query-Parametern eine Route, aber ohne Query (zum Beispiel `ResetAccountingSettings()` ohne den Pflichtparameter `country`). Der Pfad-Test meldet jetzt jeden Aufruf mit einer Route auf eine Operation mit Query-Parametern als Fehler. Solche Operationen werden mit Text aufgerufen. Für sie gilt der Satz „Neue schreibende Aufrufe nutzen Routen“ aus Punkt 4 nicht; ein solcher Text-Aufruf darf ohne Entscheidung in die Tabelle (Punkt 5 dieses Nachtrags) eingetragen werden, Grund „Query“.
  3. **Punkt 7 ist für die Aufrufe mit Pfad am Aufruf aufgehoben.** Die 208 schreibenden Aufrufe mit Pfad-Literal und genau einer passenden Route werden in einem Zug mit einem Werkzeug umgestellt, in Commits je Modul. Die Schätzung „2 bis 3 Tage je Modul“ gilt für sie nicht. Eine Stelle ändert die Bytes auf der Leitung: „Standort wieder öffnen“ (`LocationsViewModel.cs`) sendet keinen leeren Rumpf `{}` mehr; der Endpunkt hat keinen Rumpfparameter.
  4. **Die übrigen 54.** Umgestellt werden auch die 10 Aufrufe über Hilfsmethoden (der Aufrufer reicht das Senden mit der Route herein) und 2 der 3 Aufrufe mit einer Aktion als letztem Segment. Danach bleiben 42 schreibende Text-Aufrufe in 19 Dateien:
     - **fest Text (11):** die 7 mit Query, die 2 Weiterreichungen in `ApiClient.cs`, `DocumentActionsViewModel.cs:85` (Pfad aus `DocumentSource.PrintedPath`) und `InboxViewModel.cs:817` (Pfadparameter `Guid?`, nur über `CanExecute` geprüft; eine Umstellung bräuchte einen neuen Wächter oder `!.Value`);
     - **bei Gelegenheit (31):** 25 einfache, 6 nicht ohne Anlass. Für sie gilt Punkt 7 weiter: Wer die Datei ohnehin ändert, stellt um und senkt die Zahl.
  5. **Sperrklinke je Datei (zu Punkt 4).** Die eine Zahl wird durch eine Tabelle im Pfad-Test ersetzt: je Datei die erlaubte Zahl schreibender Text-Aufrufe und der Grund. Jede Zahl darf nur sinken; eine Datei, die nicht in der Tabelle steht, hat 0. Die Summe am Abschluss (42) ist die Obergrenze. Ein neuer oder erhöhter Eintrag braucht eine Entscheidung des Auftraggebers, außer mit Grund „Query“ (Punkt 2).
  6. **Verhältnis zu Punkt 8.** Die Schwelle „mehr als 10 Einträge“ gilt für die Ausnahmelisten des Pfad-Tests (`Exceptions`, `CallExceptions`, Stub-Ausnahmen), nicht für diese Tabelle. Die Wiedervorlage „vollständige Umstellung des Bestands“ betrifft nach diesem Nachtrag nur noch die 31 Aufrufe „bei Gelegenheit“; die Wiedervorlage für Routen lesender Aufrufe bleibt unverändert.
  7. **Nicht geändert** werden `ApiRoute.cs`, der Erzeuger, die Überladungen (`IAispaApi`, `IWorkstationApi`, `HttpApiClient`), `Offline.cs`, `ApiClient.cs`, `StubApi` und die bestehenden Desktop-Tests.
- **Bestand umgesetzt (07.12.2026):** 220 Aufrufe umgestellt, 42 schreibende Text-Aufrufe in 19 Dateien, 274 Aufrufe mit Route; Einzelheiten im PR-Protokoll.

## Quellen

- Reviews und Diskussion vom 06.12.2026 (Architektur, Belege und Aufwand, Gegenstimme); Messung über `web/openapi/aispa-api.json` und `src/AispaStudio.Desktop` am selben Tag
- `src/AispaStudio.Client/IAispaApi.cs`, `src/AispaStudio.Desktop/Services/IWorkstationApi.cs`, `Services/ApiClient.cs`, `Services/Offline.cs`, `tests/AispaStudio.Desktop.Tests/StubApi.cs`, `tests/AispaStudio.Api.Tests/DesktopApiPathTests.cs`
- [ADR 0085](0085-api-version-in-den-pfaden.md), [ADR 0110](0110-welcher-test-wohin.md), [ADR 0113](0113-api-vertrag-und-geschwindigkeit-der-windows-app.md)
