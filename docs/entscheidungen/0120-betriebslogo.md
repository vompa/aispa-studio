# 0120. Betriebslogo: Speicherung, Varianten und Bildbibliothek

- **Status:** angenommen
- **Datum:** 13.12.2026
- **Entschieden von:** Auftraggeber (Formate, Größe, Standortlogo), Einzelheiten Claude, autonom nach ADR 0019

## Kontext

Der Auftraggeber hat am 13.12.2026 entschieden, mit dem Betriebslogo weiterzumachen. Das Logo steht in Mails und Gutschein-PDF, auf dem A4-Beleg und in den Berichten, zuletzt auf dem Bon (ADR 0052 ließ das Logo offen, ADR 0092 und 0102 bauen die PDFs, ADR 0114 druckt Bons per ePOS). Jede dieser Stellen braucht dasselbe Bild in einer anderen Form: Farbe für Mail und PDF, Graustufen für den Schwarzweißdruck, ein Schwarzweiß-Raster in Druckerbreite für den Bon. Nach ADR 0084 und der Regel „Alles über die API“ rechnet die API die Formen aus; die App zeigt nur an.

Festgelegt hat der Auftraggeber (13.12.2026):

- Formate PNG und JPEG, kein SVG.
- Höchstgröße der hochgeladenen Datei 2 MB.
- Je Standort optional ein eigenes Logo; leer bedeutet Logo des Betriebs.

## Optionen

| Option | Bewertung |
| --- | --- |
| SkiaSharp (MIT, Microsoft und .NET Foundation) | Gewählt. Dieselbe Bibliothek steckt über Avalonia schon in der Windows-App und ist in `THIRD-PARTY-NOTICES.md` geführt. Dekodieren, Verkleinern und Pixelzugriff genügen. |
| ImageSharp | Verworfen. Die Lizenz ist an eine Umsatzgrenze des Anwenders gebunden. |
| `System.Drawing.Common` | Verworfen. Nur Windows. |
| Bild unverändert speichern, Anpassung in jeder Oberfläche | Verworfen. Jede Stelle bräuchte eine eigene Bildverarbeitung, die App würde rechnen. |
| Varianten bei jedem Abruf rechnen | Verworfen. Rechenzeit bei jedem Bon und jeder Mail, ohne Nutzen: Das Logo ändert sich selten. |
| Varianten beim Hochladen rechnen und speichern | Gewählt. |

## Entscheidung

1. **Bibliothek.** `SkiaSharp` 3.119.4 und `SkiaSharp.NativeAssets.Linux.NoDependencies` 3.119.4, Version nur in `Directory.Packages.props`. Es ist dieselbe Version, die Avalonia in der Windows-App nutzt: Das Repository pinnt auch transitive Pakete (`CentralPackageTransitivePinningEnabled`), eine 4er-Version hätte die App mitgezogen. Lizenz MIT. `dotnet list package --vulnerable` meldet für das API-Projekt nichts. Die Variante „NoDependencies“ bringt Freetype und Co. statisch mit und braucht im Container weder `fontconfig` noch weitere Pakete.
2. **Native Größe.** `libSkiaSharp.so` für `linux-x64` ist in 3.119.4 11 155 176 Byte groß (10,6 MiB). Das Paket enthält die Bibliothek für mehrere Linux-Plattformen. `docker/api.Dockerfile` löscht nach dem Veröffentlichen alle außer der der gebauten Architektur (`linux-x64` oder `linux-arm64`, glibc); das Image wächst damit um rund 11 MB, weit unter der Warnschwelle von 200 MB. Geprüft (mit der zuerst gewählten Version 4.159.0, für 3.119.4 nicht wiederholt): Ein Probeprogramm mit denselben Paketen dekodiert und kodiert ein PNG im Laufzeit-Image `mcr.microsoft.com/dotnet/runtime:11.0-resolute-chiseled-extra`, der Basis des API-Images, ohne weitere Pakete.
3. **Prüfung beim Hochladen.** Höchstens 2 MB. Die Art folgt aus der Signatur der Bytes (PNG oder JPEG), nicht aus Dateiname oder `Content-Type`; zusätzlich muss die Datei sich vollständig dekodieren lassen und ihre Art muss zur Signatur passen. Höchstens 4000 × 4000 Punkte (Schutz vor Dekompressionsbomben, geprüft vor dem Dekodieren). Jeder Verstoß ist eine Antwort 400 mit deutscher Meldung am Feld `file`.
4. **Varianten.** Die API speichert die Originaldatei unverändert und erzeugt beim Hochladen:
   - `color`: PNG mit Transparenz, höchstens 600 Punkte breit, Seitenverhältnis erhalten, nie vergrößert;
   - `grayscale`: PNG, Transparenz auf weißem Grund, Helligkeit nach Rec. 601;
   - `mono384` und `mono576`: 1-Bit-PNG (Bittiefe 1, Graustufen) für Bondrucker mit 384 bzw. 576 Punkten Breite. Das Bild wird auf die Druckerbreite verkleinert (nie darüber, nie vergrößert), Transparenz liegt auf Weiß. Die Rasterung ist Floyd-Steinberg statt fester Schwelle: Eine Schwelle macht helle Markenfarben zu Weiß und Verläufe zu schwarzen Flächen, die Fehlerverteilung erhält sie als Muster; ein reines Schwarzweiß-Logo bleibt dabei unverändert scharf. Die Bibliothek schreibt kein 1-Bit-PNG; das übernimmt die kleine Klasse `OneBitPng`.
5. **Speicherung.** Tabelle `BusinessLogos` im `AispaDbContext`, mandantengetrennt über das `TenantModel`. Eine Zeile je Betrieb (`LocationId` leer) und je Standort mit eigenem Logo, eindeutig je Mandant und Standort (Index mit `AreNullsDistinct(false)`). Original und Varianten stehen als `bytea` in der Zeile, dazu die SHA-256 des Originals als `Version` (ETag und Cache-Schlüssel). Beim Löschen eines Standorts verschwindet sein Logo mit.
6. **Wirksames Logo.** Für einen Standort gilt sein eigenes Logo, sonst das des Betriebs, sonst keines (404). Die Antwort sagt mit `Inherited`, ob das Bild vom Betrieb stammt.
7. **Schnittstelle.** Unter `/api/tenant/logo` und `/api/locations/{locationId}/logo` je `GET` (Maße und Version), `PUT` (Formular, Feld `file`) und `DELETE`; `GET …/logo/{variant}` liefert die Variante als `image/png` mit ETag und `Cache-Control: private, no-cache`, `GET /api/locations/{locationId}/effective-logo` und `…/effective-logo/{variant}` das wirksame Logo. Varianten heißen `color`, `grayscale`, `mono384`, `mono576`.
8. **Rechte.** Lesen wie die Firmendaten (`ViewCalendar`), Hochladen und Entfernen wie das Ändern der Firmendaten (`ManageOrganization`). Der Server setzt das durch; die Oberfläche blendet nur aus.
9. **Aufbau.** Die Bildverarbeitung ist die Systemgrenze und steht hinter `ILogoImageProcessor` (Umsetzung `SkiaLogoImageProcessor`), der Datenzugriff hinter `IBusinessLogoRepository`; die Endpunkte enthalten keine Abfrage und keine Bildlogik.
10. **Was die App nur anzeigt.** Vorschau, Hochladen und Entfernen rufen diese Endpunkte auf. Kein Skalieren, Rastern oder Prüfen in der App, kein Zwischenspeichern von Bildern ohne die `Version`.

## Begründung

SkiaSharp ist schon im Einsatz, frei lizenziert und kann alles, was gebraucht wird; eine zweite Bildbibliothek wäre eine zweite Lizenz- und Sicherheitsfläche. Die Varianten beim Hochladen zu rechnen hält die Abrufe billig und gibt allen Stellen (Mail, PDF, Beleg, Bon) dasselbe Bild. Die Prüfung nach Inhalt statt nach Dateiendung schützt vor umbenannten Dateien und beschädigten Bildern.

## Folgen und Stand

- Paket L1 (diese Entscheidung): API, Migration `BusinessLogo`, Tests (`BusinessLogoTests`).
- Paket L2 (T-336, 13.12.2026): Feld „Logo“ mit Vorschau in Firmendaten und Standort der Windows-App (`LogoField`), Hilfetext und Handbuch-Ablauf; Hochladen und Entfernen wirken sofort, nicht über die Leiste „Speichern“.
- Paket L3 (T-336, 13.12.2026): Das wirksame Logo (Variante `color`) steht im Kopf der Mails an Gäste als eingebettetes Bild mit Content-Id (kein Bild im Netz, der Einzelplatz hat keine öffentliche Adresse; Alternativtext ist der Name des Spas) und oben im Gutschein-PDF. Geladen wird im Versand der Queue (`MailLogos`) bzw. beim Bau des PDF (`DocumentHeaders`), über dasselbe Repository wie die Endpunkte.
- Paket L4 (T-336, 13.12.2026): Das wirksame Logo (Variante `color`, höchstens 60 × 25 mm, nie vergrößert) steht oben im A4-Beleg und in der A4-Rechnung als PDF (auch Kopie, Storno, Anzahlungsbeleg: alle laufen über `ReceiptDocument`) und im Management-Bericht als PDF (Abruf und Versand, auch der Berichtsversand per Mail). Der Beleg im Bon-Format 80 mm bleibt ohne Logo (Paket L5). Berichte gelten je Standort (ihr Kopf lädt das wirksame Logo des Standorts, also sein eigenes oder das des Betriebs); ohne Standort liefert `DocumentHeaders` das Logo des Betriebs. Die Windows-App zeigt die PDFs der API an und rendert sie nicht selbst; sie braucht keine Änderung. Weitere A4-Dokumente zeigten es in L4 noch nicht (Paket L7).
- Paket L5 (T-336, 13.12.2026): Das wirksame Logo der Kasse (Standort, sonst Betrieb) steht ganz oben auf dem Bon, über dem Belegkopf. Der Server baut die ESC/POS-Bytes (ADR 0114: ePOS überträgt sie unverändert als Hex), also setzt er auch das Logo ein: `GET /api/pos/receipts/{id}/print?format=EscPos` enthält das Raster als `GS v 0` (zentriert, Bänder zu höchstens 256 Zeilen, danach ein Vorschub); es gibt kein ePOS-XML-Bild, die App rechnet nichts. Die Variante folgt den Zeichen je Zeile der Kasse: ab 40 (80 mm) `mono576`, sonst `mono384` (58 mm). Das 1-Bit-PNG wird in `ReceiptLogoRaster` gelesen und als 1 Bit je Punkt (Schwarz = 1, höchstes Bit zuerst, Zeilen auf volle Bytes) ausgegeben; ohne Logo sind die Bytes unverändert. Nicht abgedeckt: der Textauszug (`format=Text`) und der Beleg im Bon-Format als PDF.
- Paket L6 (T-337, 13.12.2026): Der Probedruck unter „Geräte“ und der Ersatzbeleg zeigen das wirksame Logo ganz oben. Beide Bons baut die Windows-App selbst; sie rechnet das Logo aber nicht. `GET /api/locations/{locationId}/receipt-logo?width=<Zeichen je Zeile>` (Recht wie das Lesen des Logos, `ViewCalendar`; Breite 32 bis 64) liefert den fertigen ESC/POS-Block aus `ReceiptLogoRaster` (dieselben Bytes wie im Bon aus L5, Variante nach Papierbreite) oder 204 ohne Logo; `GET /api/tenant/receipt-logo?width=` liefert dasselbe für den Betrieb (Rechner ohne Standort). Die App setzt den Block unverändert hinter die Initialisierung (`ReceiptLogo`). Der Probedruck nimmt den Standort des Empfangsgeräts, sonst das Logo des Betriebs (die App kennt keinen festen Standort je PC), und die noch nicht gespeicherte Breite der Maske. Der Ersatzbeleg nimmt den Standort der gewählten Kassa. Gewählt wurde der Block-Endpunkt statt Probedruck und Ersatzbeleg ganz in die API zu verlegen: Der Probedruck braucht keinen Server und der Ersatzbeleg entsteht gerade, weil der Server fehlt; nur das Raster ist neu, der Text bleibt dort, wo er ohne Verbindung entstehen kann. Ohne Verbindung (die App meldet „offline“), bei 204, Fehler, unbekanntem Standort oder ohne Antwort nach 3 Sekunden druckt die App wie vorher ohne Logo, ohne Fehlermeldung; das Logo wird nicht auf dem PC zwischengespeichert (Entscheidung 10). Folge: Ein Ersatzbeleg, der wegen eines Serverausfalls entsteht, druckt in der Regel ohne Logo; ein späterer Nachdruck mit Verbindung zeigt es.
- Paket L7 (T-338, 13.12.2026): Das Logo steht nun auf jedem A4-Dokument der API, an einer Stelle: `DocumentBuilder.Build` setzt das Logo aus `DocumentHeader.LogoPng` (höchstens 60 × 25 mm, nie vergrößert, zentriert) als erstes Element auf Seite 1, jedes A4-Format (hoch und quer); das Bon-Format 80 mm zeichnet keins. `DocumentHeaders.ForAsync` lädt das wirksame Logo jetzt standardmäßig (Standort des Dokuments, sonst Betrieb; standortlose Dokumente das Logo des Betriebs); `withLogo: false` nur dort, wo kein PDF entsteht (Excel-Export des Berichts, Bon-Format). Damit sind Tagesabschluss, Dienstplan, Tagesplan, Bestellung, Inventur und Zählliste, Verfallsliste, Wartelisten- und Gutscheinliste, Zeitnachweis, Personalakte, Kundenkarte, Auskunft nach DSGVO und Terminbestätigung abgedeckt; die Einzeldokumente (Beleg, Gutschein, Bericht) zeichnen das Logo nicht mehr selbst. Die Word-Fassung des Berichts trägt das Logo als Bild im Seitenkopf (Open XML, kein neues Paket). Der Tagesabschluss verdrängt nichts: das Logo ist ein eigener Block vor dem Titel, RKSV-Angaben stehen unverändert darunter.
- Nicht ausgewertet wird die EXIF-Ausrichtung von JPEG; ein gedrehtes Foto erscheint wie gespeichert. Das Logo ist eine Grafik, kein Foto.
- Gegenprobe der Größe bei einem Wechsel der Version: `libSkiaSharp.so` im Image messen (Abschnitt 2).
- Nachtrag 15.12.2026 (Auftraggeber, nach dem Druck auf Papier): Auf dem Bon ist das Logo höchstens 25 mm hoch (200 Punkte bei 203 dpi), und dunkle Flächen sind voll schwarz. Vorher füllte ein quadratisches Logo die ganze Papierbreite, und das Muster in dunklen Farben wirkte körnig. In `mono384` und `mono576` wird deshalb jeder Punkt mit einer Helligkeit unter 128 schwarz und gibt keinen Rasterfehler weiter; nur hellere Punkte rastert Floyd-Steinberg wie bisher. Ein schon hochgeladenes Logo behält seine alte Fassung, bis es neu hochgeladen wird.

## Quellen

- Design-Brief ([docs/design.md](../design.md)) Abschnitt 14 Teil 6 (Logo-Satz)
- ADR 0052 (Firmendaten), 0084 (Masken nativ), 0092 (PDF-Dokumente), 0102 (Berichte), 0114 (Bondrucker ePOS)
- SkiaSharp: https://github.com/mono/SkiaSharp (MIT)
