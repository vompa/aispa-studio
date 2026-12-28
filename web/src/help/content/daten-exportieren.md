---
art: ablauf
bereich: Daten
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: verwaltung
stichwoerter: exportieren, Export, Excel, CSV, Liste herunterladen, Datei speichern, Auswertung in Excel, Daten weitergeben, Umstieg, Datenschutz, export, download, spreadsheet
---
# Listen exportieren

Fast jede Liste der App gibt es auch als Datei: als **Excel** zum Weiterrechnen oder als **CSV** für andere Programme. Die Datei zeigt dieselben Daten wie die Seite, mit den Filtern, die gerade gelten.

## Schritte {#schritte}

![Kundenliste mit dem Knopf Exportieren oben rechts in der Kopfzeile](images/app/kunden-export-menue-inhaberin.png)

1. Die Seite mit der Liste öffnen. Wo es geht, die Liste filtern (Suche, Zeitraum, Standort).
2. Auf **Exportieren** klicken und die Liste mit dem Format wählen, zum Beispiel **Stundenliste (Excel)**. Kassa und Lager öffnen dafür ein Fenster.
3. Im Speicherdialog den Ort wählen. Die App schlägt den Dateinamen schon vor, zum Beispiel `Belege_2026-11-09.xlsx`. Danach steht kurz „Gespeichert: …“ mit dem Dateinamen.

## Wo es einen Knopf gibt {#orte}

- **Kunden**: Kundenliste, Portal-CSV (Textdatei mit einer Tabelle), Kontakte als vCard, für die Leitung die Newsletter-Liste. Mehr dazu: [Kunden exportieren](hilfe:kunden-exportieren).
- **Kalender**: am Knopf **Termin** die Terminliste eines Zeitraums. Im Termin und in der Personenkarte gibt es die Kalenderdatei. Mehr dazu: [Kalenderdatei für Outlook, Apple und Google](hilfe:kalender-kalenderdatei).
- **Verlauf**: Knopf **Ausgabe** in der Kopfzeile, nur für Inhaber und Manager. Der Verlauf kommt als Excel oder CSV, auch für alle Standorte. Die Datei nutzt die Filter der Liste: Zeitraum, Uhrzeit, Arten, Person, Kanal, Suche, Termin.
- Beim Verlauf umfasst eine Datei höchstens 366 Tage. Die Spalten stehen unter [Seite „Verlauf“](hilfe:seite-verlauf#ausgabe). Für das Steuerbüro ist die Belegliste der Kassa gedacht, siehe nächster Punkt.
- **Kassa**: im Menü **Ausgabe** **Listen exportieren …**. Zur Wahl stehen Belegliste, Tagesabschlüsse und Gutscheinbestand. Dazu kommt der Umsatz je Tag, je Zahlart und je Behandlung und Person. Siehe [Seite „Kassa“](hilfe:seite-kassa#exportieren).
- **Lager**: ein Dialog mit Inhalt, Dateityp und Zeitraum, siehe [Seite „Lager“](hilfe:seite-stock#aufbau). Als Inhalt gibt es Bestand je Lagerort, Inventur, Lagerbewegungen, Bestellungen und Ablaufliste.
- **Zeiten**: Stundenliste und Abwesenheiten, siehe [Seite „Zeiten“](hilfe:seite-time#aufbau).
- **Wochenplan**: Der Knopf **Exportieren** gibt die Tabelle „Dienstplan“ oder „Abwesenheiten“ aus. Dazu gibt es PDFs: Aushang, persönliche Pläne und Dienste am Tag. Siehe [Dienstplan exportieren und senden](hilfe:dienstplan-exportieren).
- **Berichte** › **Management**: der Bericht des Zeitraums als Excel, Word, PDF oder CSV, siehe [Bericht als Dokument ausgeben](hilfe:berichte-als-dokument-ausgeben).

Kunden, Terminliste und Kennzahlen exportiert, wer die Seite sieht. Kassa, Lager, Zeiten, Dienstplan, Verlauf und die Newsletter-Liste exportieren nur Inhaber und Manager.

## Formate {#formate}

- **Excel** (`.xlsx`): eine Tabelle mit fetter Kopfzeile und Filter. Datum, Uhrzeit und Beträge sind echte Zahlen, mit denen Excel rechnen kann.
- **CSV** (`.csv`): Spalten durch Strichpunkt getrennt, Datum als TT.MM.JJJJ, Beträge mit Komma. Excel in Österreich und Deutschland öffnet die Datei mit Doppelklick richtig, auch mit Umlauten.
- Eine Datei hat höchstens 50.000 Zeilen. Beim Verlauf darf der Zeitraum außerdem höchstens 366 Tage lang sein.
- Ist die Liste länger, meldet die App das. Dann den Zeitraum oder die Suche enger fassen.

## Was nie in einer Datei steht {#nie}

- Gesundheitsdaten und Anamnese. Die Anamnese ist der Gesundheitsfragebogen des Gastes. Im Verlauf fehlen auch die Zeilen dazu.
- Wünsche zur Behandlung, Rabatte und interne Hinweise.
- Ausnahme: Die Spalte „Vermerk“ der Kundenliste bekommen nur Inhaber und Manager.

## Protokoll und Datenschutz {#protokoll}

- AISPA Studio hält jeden Export fest, mit Person, Zeit, Liste, Format und Zeilenzahl. Ein Beispiel: „Export Kundenliste (Excel, 312 Zeilen) von Lena“.
- Das Protokoll steht im [Verlauf](hilfe:seite-verlauf) unter **Alle Arten** › **Exporte und Importe**. Inhaber und Manager sehen dort, wer welche Daten herausgeholt hat.
- Eine gespeicherte Datei ist eine Kopie außerhalb von AISPA. Für die Datei gilt der Datenschutz beim Empfänger.
- Die Datei nur so lange aufheben, wie sie nötig ist. Die Datei nicht per unverschlüsselter Mail weitergeben und danach löschen.
