---
art: ablauf
bereich: Daten
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: verwaltung
stichwoerter: exportieren, Export, Excel, CSV, Liste herunterladen, Datei speichern, Auswertung in Excel, Daten weitergeben, Umstieg, Datenschutz, export, download, spreadsheet
---
# Listen exportieren

Fast jede Liste der App lässt sich als Datei speichern: als **Excel** zum Weiterrechnen oder als **CSV** für andere Programme. Die Datei zeigt dieselben Daten wie die Seite, mit den Filtern, die gerade gelten.

## Schritte {#schritte}

1. Die Seite mit der Liste öffnen und, wo es geht, filtern (Suche, Zeitraum, Standort).
2. Auf **Exportieren** klicken und die Liste mit dem Format wählen, z. B. **Belegliste (Excel)**.
3. Im Speicherdialog den Ort wählen. Der Dateiname ist schon vorgeschlagen, z. B. `Belege_2026-11-09.xlsx`. Danach steht kurz „Gespeichert: …“ mit dem Dateinamen.

## Wo es einen Knopf gibt {#orte}

- **Kunden**: Kundenliste, Portal-CSV, Kontakte als vCard, für die Leitung die Newsletter-Liste. Mehr dazu: [Kunden exportieren](hilfe:kunden-exportieren).
- **Kalender**: am Knopf **Termin** die Terminliste eines Zeitraums; im Termin und in der Personenkarte die Kalenderdatei. Mehr dazu: [Kalenderdatei für Outlook, Apple und Google](hilfe:kalender-kalenderdatei).
- **Verlauf**: Knopf **Ausgabe** in der Kopfzeile, nur für Inhaberin und Geschäftsführung: der Verlauf als Excel oder CSV mit den Filtern der Liste (Zeitraum, Uhrzeit, Arten, Person, Kanal, Suche, Termin), auch für alle Standorte; höchstens 366 Tage, Spalten siehe [Seite „Verlauf“](hilfe:seite-verlauf#ausgabe). Für das Steuerbüro ist die Belegliste der Kassa gedacht (nächster Punkt).
- **Kassa**: Belegliste, Umsatz je Tag, je Zahlart und je Behandlung und Person, Tagesabschlüsse und Gutscheinbestand, siehe [Seite „Kassa“](hilfe:seite-kassa#kopfzeile).
- **Lager**: ein Dialog mit Inhalt (Bestand je Lagerort, Inventur, Lagerbewegungen, Bestellungen, Ablaufliste), Format und Zeitraum, siehe [Seite „Lager“](hilfe:seite-stock#aufbau).
- **Zeiten** und **Wochenplan**: Stundenliste, Abwesenheiten und Dienstplan der Woche, siehe [Seite „Zeiten“](hilfe:seite-time#aufbau) und [Seite „Dienstplan“](hilfe:seite-roster#aufbau).
- **Berichte** › **Management**: der Bericht des Zeitraums als Excel, Word, PDF oder CSV, siehe [Bericht als Dokument ausgeben](hilfe:berichte-als-dokument-ausgeben).

Kunden, Terminliste und Kennzahlen exportiert, wer die Seite sieht. Kassa, Lager, Zeiten, Dienstplan, Verlauf und die Newsletter-Liste exportieren nur Inhaberin und Geschäftsführung.

## Formate {#formate}

- **Excel** (`.xlsx`): eine Tabelle mit fetter Kopfzeile und Filter; Datum, Uhrzeit und Beträge sind echte Zahlen, mit denen Excel rechnen kann.
- **CSV** (`.csv`): Spalten durch Strichpunkt getrennt, Datum als TT.MM.JJJJ, Beträge mit Komma. Excel in Österreich und Deutschland öffnet die Datei mit Doppelklick richtig, Umlaute inklusive.
- Eine Datei hat höchstens 50.000 Zeilen; beim Verlauf darf der Zeitraum außerdem höchstens 366 Tage lang sein. Ist die Liste länger, meldet die App das; dann den Zeitraum oder die Suche enger fassen.

## Was nie in einer Datei steht {#nie}

- Gesundheitsdaten und Anamnese (im Verlauf fehlen auch die Zeilen dazu), Wünsche zur Behandlung, Rabatte und interne Hinweise.
- Ausnahme: Die Spalte „Vermerk“ der Kundenliste bekommen nur Inhaberin und Geschäftsführung.

## Protokoll und Datenschutz {#protokoll}

- Jeder Export wird festgehalten, mit Person, Zeit, Liste, Format und Zeilenzahl, z. B. „Export Kundenliste (Excel, 312 Zeilen) von Lena“. Die Leitung sieht so, wer welche Daten herausgeholt hat. Importe stehen im selben Protokoll.
- Eine gespeicherte Datei ist eine Kopie außerhalb von AISPA. Für sie gilt der Datenschutz beim Empfänger: nur so lange aufheben, wie man sie braucht, nicht per unverschlüsselter Mail weitergeben und danach löschen.
