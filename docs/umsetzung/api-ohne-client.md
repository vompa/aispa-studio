# API ohne Client: Operationen, die weder Web noch Windows-App aufrufen

Stand: 06.12.2026, erstellt zu [ADR 0113](../entscheidungen/0113-api-vertrag-und-geschwindigkeit-der-windows-app.md) Punkt 7. Gelöscht wird nichts: Ob eine Operation wegfällt, entscheidet der Auftraggeber (Produktentscheidung). Diese Liste sammelt die Belege dafür.

## Wie geprüft

- Grundlage: `web/openapi/aispa-api.json` (649 Operationen) gegen `src/AispaStudio.Desktop`, `src/AispaStudio.Client`, `web/src` (ohne `web/src/api/schema.d.ts`) und `web/public`; Tests getrennt davon (`tests/`, `*.test.ts(x)`).
- Ein Skript suchte je Operation den Pfad als Text, mit Platzhaltern für interpolierte Teile, und die Methode in derselben oder der Zeile davor. Es fand 202 Operationen ohne Treffer. Die meisten davon sind Fehlalarme: Die Windows-App setzt viele Pfade aus Variablen zusammen (zum Beispiel `$"{path}/batches"` im Lager, Dateien über `GetFileAsync(path)`), das sieht eine Textsuche nicht.
- Die Einträge unten sind darum einzeln nachgeprüft: Suche nach dem kennzeichnenden Pfadteil (zum Beispiel `repropose`, `unbilled-`, `calendar-feeds`) in allen Clients, dazu die Methode an jeder Fundstelle. „Tests“ nennt die Zahl der Testdateien, die die Operation aufrufen.
- Ein automatischer Test „Operationen ohne Client“ mit einer Ausnahmeliste, die nur kürzer werden darf, ist **nicht** gebaut: Er bräuchte für die Windows-App dieselbe Auflösung zusammengesetzter Pfade wie `DesktopApiPathTests` in umgekehrter Richtung und für das Web die Aufrufe von `openapi-fetch`. Die Liste hier ist von Hand geführt und veraltet, sobald ein Client eine der Operationen aufnimmt.

## Behalten (bewusst ohne eigene Oberfläche oder für Dritte)

| Operation | Tests | Beleg und Grund |
| --- | --- | --- |
| `GET`, `POST /api/locations/{id}/calendar-feeds`, `DELETE /api/calendar-feeds/{id}` | 0, 1, 1 | ICS-Feed für fremde Kalender ([features.md](../features.md) „ICS-Feed“). `GET /ics/{token}.ics` ruft der fremde Kalender ab, nicht ein Client von AISPA. Eine Oberfläche zum Anlegen fehlt. |
| `GET`, `POST /api/channels/{channel}/mappings`, `DELETE …/mappings/{id}` | 0, 1, 0 | Zuordnung der Behandlungen für Treatwell; features.md nennt `POST /api/channels/Treatwell/mappings` als Weg der Einrichtung. |
| `GET /api/operator/queue-health` | 1 | Fehlerablage der Queue für den Betreiber (features.md, „PaymentRecovery“); [stand-und-offene-punkte.md](../stand-und-offene-punkte.md) führt die fehlende Anzeige als offen. |
| `GET /api/operator/routes` | 2 | Die Betreiberseite (`web/src/operator/OperatorApp.tsx`) legt Routen an (`POST`) und löscht sie (`DELETE`), liest die Liste aber nicht über diesen Endpunkt. |
| `GET /api/exports/history` | 13 | Export-Protokoll der Leitung ([ADR 0091](../entscheidungen/0091-exporte-ueber-einen-gemeinsamen-dienst.md)). Die Verlauf-Seite zeigt dieselben Zeilen über den Verlauf; der eigene Endpunkt hat keinen Aufrufer. |
| `POST /api/inbox/{id}/repropose` | 1 | **Lücke zu klären:** features.md („Neu vorschlagen“, Windows-App) beschreibt die Funktion als fertig, die Windows-App ruft den Endpunkt nirgends auf (`InboxViewModel` kennt kein „Neu vorschlagen“). |
| `DELETE /api/qualifications/{id}`, `GET /api/qualifications/{id}/deletion-check` | 1, 1 | **Lücke in der Oberfläche:** Die Windows-App benennt Qualifikationen um (`PersonQualificationsViewModel`, `PUT`), löscht sie aber nicht. |

## Nur von Tests genutzt

| Operation | Tests | Beleg |
| --- | --- | --- |
| `POST /api/system/ping` | 1 | Probe aus dem Grundgerüst (PR #1: Ping über die Queue, Antwort per SignalR); `SystemEndpointTests`. |
| `POST /api/inbox/{id}/accept` | 3 | Der Posteingang der Windows-App (`InboxViewModel`) arbeitet mit `hold`, `move-appointment`, `cancel-appointment` und `platform-accepted`, nicht mit `accept`. |
| `GET /api/promotions/active` | 1 | `PromotionTests`; die Kassa holt passende Aktionen je Rechnung über `GET /api/pos/bills/{id}/promotions` (`PosViewModel.Promotions`). |
| `GET /api/retention/reminders` | 1 | `RetentionTests`; keine Oberfläche zeigt die Liste der Erinnerungen an die nächste Behandlung. |

## Kandidaten zum Entfernen

| Operation | Tests | Beleg |
| --- | --- | --- |
| `GET /api/time/me`, `POST /api/time/me/clock-in`, `POST /api/time/me/clock-out` | 2, 2, 2 | Die Stempeluhr in „Mein Tag“ ist seit T-015 entfernt ([stand-und-offene-punkte.md](../stand-und-offene-punkte.md), Zeile „Mein Tag“). [ADR 0031](../entscheidungen/0031-zeiterfassung-abschnitte-mit-protokoll.md) beschreibt im Hauptteil noch die Stempeluhr; sein Nachtrag vom 05.11.2026 lässt die Endpunkte „für den Arbeitsplatz-Kanal“ ohne Oberfläche bestehen. Vor dem Entfernen ist dieser Nachtrag zu ändern. |
| `GET /api/pos/locations/{id}/unbilled-appointments`, `…/unbilled-visits` | 1, 1 | Ersetzt durch die Tagesliste `GET /api/pos/locations/{id}/day-list` (`PosViewModel`). features.md nennt bei den Eintritten noch `unbilled-visits` und ist dort veraltet. |
| `GET /api/reports/appointments/{id}/card` | 6 | Behandlungskarte; „Mein Tag“ und der Tagesplan der Windows-App nutzen nur `preparation`, `follow-up`, `equipment-prepared` und `health` unter demselben Pfad. |
| `GET /api/promotions/{id}` | 4 | Die Windows-App ändert Aktionen (`PUT`, `archive`, `unarchive`), liest sie aber aus der Liste. |
| `GET /api/stock/orders/{id}` | 4 | Die Bestellungen des Lagers kommen aus `…/locations/{id}/orders`; einzeln werden sie nur geändert, gesendet, geschlossen und beliefert. |
| `PUT /api/equipment/{id}` | 0 | Geräte werden angelegt, gelöscht und zurückgeholt; Umbenennen bietet die Oberfläche nicht an, und kein Test ruft den Endpunkt. |

## Geprüft und benutzt (kein Eintrag)

- `POST /api/pos/vat-checks` und `GET /api/pos/vat-checks/{id}`: UID-Prüfung an der Kassa (`PosViewModel`, „Rechnungsempfänger“). Nur die Liste `GET /api/pos/vat-checks` hat keinen Aufrufer.
