# 0114. Bondrucker über Epson ePOS-Print (HTTPS)

- **Status:** angenommen
- **Datum:** 03.12.2026
- **Entschieden von:** Auftraggeber (Auswahlfeld „Anschluss“, Zertifikat nur für die Druckeradresse, Logo als eigene Aufgabe T-211; 03.12.2026), Einzelheiten Claude, autonom nach [ADR 0019](0019-autonomes-arbeiten-bis-zum-prototyp.md)

## Kontext

Die Windows-App schickt den Beleg als ESC/POS roh über TCP an Port 9100 (`NetworkReceiptPrinter`). Den Beleg samt QR-Code und Schnitt erzeugt der Server (`ReceiptPrinter.EscPos`).

Epson liefert TM-Bondrucker in der EU seit August 2025 mit „Secure Printing“ aus (Funkanlagenrichtlinie, EU-RED). Dann druckt Port 9100 nicht. Am Testgerät des Auftraggebers (TM-T20IV) wurde das dreimal gemessen: Nach Daten an Port 9100 nahm das Druckwerk bis zum Aus- und Einschalten gar nichts mehr an. Port 9143 (RAW über TLS) ist an diesem Gerät zu. Über ePOS-Print per HTTPS druckte derselbe Beleg einwandfrei, mit Umlauten, €-Zeichen, QR-Code und Teilschnitt.

## Optionen

| Option | Bewertung |
| --- | --- |
| Den Kunden „Secure Printing“ abschalten lassen | Verlangt Zugang zur Web-Konfiguration des Druckers und schwächt dessen Schutz; jeder Neukauf stünde vor demselben Problem |
| RAW über TLS (Port 9143) | Am Testgerät nicht offen |
| Windows-Druckertreiber | Widerspricht dem Grundsatz „kein Treiber nötig“ und kann QR-Code und Schnitt nicht aus dem Server-Beleg übernehmen |
| Epson ePOS-Print per HTTPS, wählbar je PC | gewählt |

## Entscheidung

1. **Auswahl „Anschluss“.** Unter „Geräte › Bondrucker“ wählt jeder PC „Netzwerk (Standard)“ (Port 9100; bestehende PCs bleiben unverändert) oder „Epson ePOS (verschlüsselt)“ (HTTPS). Port und Protokoll stehen nur unter „Technische Angaben“, wie es die Regel für Fachbegriffe der Oberfläche verlangt. Gespeichert wird in den Einstellungen dieses PCs (`DesktopSettings.PrinterConnection`).
2. **Dieselben Bytes.** `EposReceiptPrinter` schickt die unveränderten ESC/POS-Bytes des Servers als Hex im Element `command` an `https://<adresse>/cgi-bin/epos/service.cgi?devid=local_printer&timeout=10000`. Der Server bleibt unverändert.
3. **Rückmeldung des Druckers.** Anders als Port 9100 meldet ePOS, ob gedruckt wurde. `EX_TIMEOUT` ergibt „antwortet nicht“ mit Abhilfe, ein anderer Code „hat nicht gedruckt (Code …)“, keine Verbindung „nicht erreichbar“.
4. **Zertifikat.** Der Drucker hat ein selbst signiertes Zertifikat. Die App nimmt es nur für die eingetragene Druckeradresse an, nirgends sonst. Die Verbindung ist verschlüsselt, ihre Echtheit wird nicht geprüft.

## Begründung

- Der Kunde muss am Drucker nichts umstellen; neue Epson-Geräte drucken ab Werk.
- Ein Auswahlfeld statt Erkennung: Die Erkennung bräuchte einen Versuch an Port 9100, und genau der legt das Druckwerk des Testgeräts lahm.
- Die Ausnahme vom Zertifikat gilt nur für eine Adresse, die die Leitung selbst eingetragen hat; ein Angreifer im lokalen Netz könnte höchstens Belege mitlesen, die ohnehin auf Papier stehen.

## Folgen

- Star, Bixolon und ältere Epson-Geräte laufen weiter über Port 9100.
- Das Logo des Spas auf dem Beleg ist eine eigene Aufgabe (T-211).
- Offen: warum das Testgerät nach Daten an Port 9100 ganz stehen bleibt; das hängt an der Firmware des Druckers, nicht an der App.
