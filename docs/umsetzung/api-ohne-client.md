# API ohne Client: Operationen, die weder Web noch Windows-App aufrufen

Stand: 06.12.2026, erstellt zu [ADR 0113](../entscheidungen/0113-api-vertrag-und-geschwindigkeit-der-windows-app.md) Punkt 7. Nach dem Review vom 06.12.2026 hat der Auftraggeber die Liste freigegeben; was ungenutzt war, ist entfernt ([ADR 0085](../entscheidungen/0085-api-version-in-den-pfaden.md), Nachtrag 06.12.2026: vor der ersten Auslieferung der Windows-App ohne Übergangszeit). Diese Seite hält fest, was entfernt ist, was bleibt und warum.

## Wie geprüft

- Grundlage: `web/openapi/aispa-api.json` (vorher 650 Operationen, jetzt 632) gegen `src/AispaStudio.Desktop`, `src/AispaStudio.Client`, `web/src` (ohne `web/src/api/schema.d.ts`) und `web/public`; Tests getrennt davon (`tests/`, `*.test.ts(x)`).
- Ein Skript suchte je Operation den Pfad als Text, mit Platzhaltern für interpolierte Teile, und die Methode in derselben oder der Zeile davor. Es fand 202 Operationen ohne Treffer. Die meisten davon sind Fehlalarme: Die Windows-App setzt viele Pfade aus Variablen zusammen (zum Beispiel `$"{path}/batches"` im Lager, Dateien über `GetFileAsync(path)`), das sieht eine Textsuche nicht.
- Die Einträge unten sind darum einzeln nachgeprüft: Suche nach dem kennzeichnenden Pfadteil (zum Beispiel `repropose`, `unbilled-`, `calendar-feeds`) in allen Clients, dazu die Methode an jeder Fundstelle. Vor dem Entfernen ist auch geprüft, dass kein Server-Text (Assistent, Hilfe, `Location`-Kopf, der gelesen würde) auf den Pfad zeigt.
- Ein automatischer Test „Operationen ohne Client“ mit einer Ausnahmeliste, die nur kürzer werden darf, ist **nicht** gebaut: Er bräuchte für die Windows-App dieselbe Auflösung zusammengesetzter Pfade wie `DesktopApiPathTests` in umgekehrter Richtung und für das Web die Aufrufe von `openapi-fetch`. Umgekehrt sichert `DesktopApiPathTests`, dass kein Aufruf der App auf einen entfernten Pfad zeigt.

## Entfernt (06.12.2026)

Entfernt sind nur die Endpunkte. Dienste, Tabellen und Enum-Werte bleiben, wenn etwas anderes sie nutzt; eine Migration gab es nicht.

| Operation | Beleg | Was bleibt, wie die Tests jetzt prüfen |
| --- | --- | --- |
| `GET /api/time/me`, `POST /api/time/me/clock-in`, `POST /api/time/me/clock-out` | Stempeluhr seit T-015 ohne Oberfläche; [ADR 0031](../entscheidungen/0031-zeiterfassung-abschnitte-mit-protokoll.md) Nachtrag 06.12.2026 hebt „bleiben für den Arbeitsplatz-Kanal“ auf. | `TimeRecordSource.Clock` für alte Abschnitte. Mit fallen `ClockInput`, `MyTimeStatus`. `ChannelTests` prüft die Kanal-Sperre der Mitarbeiter-App jetzt am Kalender. |
| `GET /api/pos/locations/{id}/unbilled-appointments`, `…/unbilled-visits` | Ersetzt durch `GET …/day-list` (`PosViewModel`). | `PosTests` lesen die Tagesliste. |
| `GET /api/promotions/active` | Die Kassa holt passende Aktionen je Rechnung (`GET /api/pos/bills/{id}/promotions`). | `PromotionService.GetActiveAsync` (Assistent); `PromotionTests` rufen den Dienst. `TodayAsync` fiel mit (nur hier benutzt). |
| `GET /api/promotions/{id}` | Die App liest Aktionen aus der Liste. | Mit fällt `PromotionService.GetAsync`; `POST` antwortet ohne `Location`. |
| `GET /api/stock/orders/{id}` | Bestellungen kommen aus `…/locations/{id}/orders`. | `PurchaseOrders.GetAsync` (PDF, Lieferschein-Scan); Tests lesen die Liste. Das Senden als PDF antwortet ohne `Location`; `POST …/locations/{id}/orders` (nicht angefasst) nennt weiter `/api/stock/orders/{id}`, dort gibt es `PUT` und die Unterpfade, kein Client liest den Kopf. |
| `GET /api/stock/locations/{id}/demand/booking` | Keine Vorschau in der App; die Warnung steht nach dem Buchen in `Warnings`. | `StockDemandService.BookingCheckAsync` (Buchen). |
| `POST /api/system/ping` | Probe aus dem Grundgerüst, nur `SystemEndpointTests`. | `PingRequested`, Pong im `LiveHub`; die Tests stellen den Ping direkt in den Bus (wie `LiveBackplaneTests`). Mit fallen `PingRequest`, `PingAccepted`. |
| `GET /api/locations/{id}/holidays` | Die App zeigt Feiertage im Kalenderkopf (`CalendarDay.Facts`). | `HolidayCalendar`; Tests über `TestSpa.HolidaysAsync` (Dienst). Mit fällt `PublicHolidayDto`. |
| `GET /api/retention/reminders` | Keine Oberfläche zeigt die Liste. | `RetentionTests` lesen die Datenbank. Mit fällt `RebookReminderDto` (auch im Web-Typ-Export). |
| `POST /api/inbox/{id}/repropose` | Die App bot „Neu vorschlagen“ nie an. | Spalten `Reproposing`, `WishNote` und die DTO-Felder `Reproposing`, `CanRepropose` (die App liest `CanRepropose`). Mit fallen `ReproposeRequested` samt Handler, `ReproposeAsync`, `ReproposeInput` und der Zweig `fromReception` im Prozessor. Antworten des Gastes auf einen Vorschlag (`ProposalRound`, `RejectedStarts`) unverändert, Test `MailIntakeGuestAnswerTests`. |
| `GET /api/reports/appointments/{id}/card` | „Mein Tag“ und der Tagesplan der App lesen die Karten aus `…/day-plan`. | `TreatmentCards.BuildAsync`; die Tests holen die Karte aus dem Tagesplan (`TestSpa.CardAsync`). |
| `GET /api/pos/registers/{id}/day-closings` (Liste) | Kein Aufrufer; die App legt Abschlüsse an (`POST`) und öffnet das PDF, die Liste kommt als Export (`…/export?list=day-closings`). | `RolesTests` prüfen das Recht „Berichte mit Beträgen“ an `…/tse-exports`. |
| `GET /api/pos/vat-checks?vatId=` (Verlauf) | Die App startet Prüfungen und fragt sie einzeln ab. | Mit fällt `VatIdChecks.HistoryAsync`; jede Abfrage bleibt gespeichert. |
| `GET /api/locations/{id}/closures`, `GET /api/locations/{id}/room-closures` (Listen) | Die Seite „Schließzeiten“ liest `…/closure-overview`, dazu die Einzelabrufe. | `ClosureService.ListAsync`, `RoomClosureService.ListAsync` (Übersicht); Tests lesen die Übersicht. |

## Behalten

### Bewusst ohne eigene Oberfläche oder für Dritte

| Operation | Beleg und Grund |
| --- | --- |
| `GET /ics/{token}.ics`, `GET /api/online/consent/{token}/unsubscribe` u. a. | Ruft ein fremdes Programm (Kalender, Mailprogramm) auf, nicht ein Client von AISPA. |
| `GET /api/operator/routes` | Die Betreiberseite legt Routen an und löscht sie, liest die Liste aber nicht über diesen Endpunkt; bleibt für den Betrieb. |
| `GET /api/operator/queue-health` | Fehlerablage der Queue für den Betreiber; die fehlende Anzeige steht in [stand-und-offene-punkte.md](../stand-und-offene-punkte.md). |
| `GET /api/exports/history` | Export-Protokoll der Leitung ([ADR 0091](../entscheidungen/0091-exporte-ueber-einen-gemeinsamen-dienst.md)); 13 Testdateien prüfen darüber das Protokoll. |
| `POST /api/inbox/{id}/accept` | **Lücke:** Die App ruft ihn nicht. `hold` und `hold/confirm` decken aber nicht dieselbe Buchung ab: `hold` lehnt Treatwell-Buchungen ab, und nur `accept` bucht eine Treatwell-Buchung im Modus „Nur Vorschlag“ mit Quelle Treatwell, Vorauszahlung, Hinweis „In Treatwell noch annehmen“ und Verknüpfung (`ChannelBooking`), über die spätere Änderungen und Absagen den Termin finden (`MailIntakePlatformTests`). Darum nicht entfernt; die Maske fehlt (unten). |

### Fehlende Maske (zugesagte Funktion, API ohne Oberfläche)

Die Liste mit Reihenfolge steht in [stand-und-offene-punkte.md](../stand-und-offene-punkte.md) unter „Fehlende Masken: API ohne Oberfläche“: Verkaufsartikel anlegen (`POST api/pos/articles`), Steuersatz und Erlöskonto je Behandlung (`api/pos/treatments/{id}/settings`), Nullbeleg (`POST …/null-receipt`), Kalender-Feeds (`api/locations/{id}/calendar-feeds`, `DELETE api/calendar-feeds/{id}`), Treatwell-Zuordnungen (`api/channels/{channel}/mappings`), Gerät ändern (`PUT api/equipment/{id}`), Qualifikation löschen (`GET …/deletion-check`, `DELETE api/qualifications/{id}`), freie Bestellung (`POST api/stock/locations/{id}/orders`) und die Übernahme einer Treatwell-Buchung im Modus „Nur Vorschlag“ (`POST api/inbox/{id}/accept`).

## Geprüft und benutzt (kein Eintrag)

- `POST /api/pos/vat-checks` und `GET /api/pos/vat-checks/{id}`: UID-Prüfung an der Kassa (`PosViewModel`, „Rechnungsempfänger“).
- `GET /api/locations/{id}/closures/{closureId}` und `…/room-closures/{closureId}`: Einzelabruf im Formular der Seite „Schließzeiten“.
- `POST /api/pos/registers/{id}/day-closings` und `…/day-closings/{closingId}/pdf`: Tagesabschluss und sein PDF an der Kassa.
