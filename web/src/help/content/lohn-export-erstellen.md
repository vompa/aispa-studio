---
art: ablauf
bereich: Lohn
oberflaeche: verwaltung
rollen: inhaber, manager
seite: verwaltung
stichwoerter: Lohnexport, Lohnverrechnung, Monatsabschluss, Stunden übergeben, Lohndatei, BMD Lohn, DATEV LODAS, DATEV Lohn und Gehalt, Monatswerte, Sonntagsstunden, Feiertagsstunden, Nachtstunden, Urlaubstage, Krankenstandstage, payroll export, wages
---
# Lohnexport für den Monat erstellen

In der Ansicht „Lohn“ des Bereichs „Team“ entsteht für einen Monat eine Datei. Die Datei enthält Stunden und Abwesenheiten jeder Person. Die Datei geht an die Lohnverrechnung.

## Monatswerte prüfen {#pruefen}

![Team Lohn mit Monat, Monatswerte anzeigen, BMD Lohn und DATEV Lodas](images/app/verwaltung-team-lohn.png)

1. **Lohn** öffnen: In der Windows-App **Verwaltung**, dann **Team**, oben die Ansicht **Lohn**.
2. Im Feld **Monat** den Abrechnungsmonat wählen. Vorbelegt ist der Vormonat.
3. **Monatswerte anzeigen** anklicken.
4. Die Hinweise über der Tabelle lesen. Beispiele sind eine Person ohne Personalnummer, Diensttage ohne Stempelung oder ein noch nicht abgeschlossener Monat.
5. Die Tabelle prüfen: je Person die Positionen (Stunden gesamt, davon Sonntag, davon Feiertag, davon Nacht, Urlaub, Krankenstand, Schulung) mit Menge und Lohnart.

## Datei herunterladen {#datei}

1. Den Monat wählen.
2. Auf das Programm der Lohnverrechnung klicken: **BMD Lohn**, **DATEV Lodas** oder **DATEV Lohn und Gehalt**.
3. Im Speicherdialog von Windows den Ort wählen und speichern. Die Meldung „… gespeichert.“ nennt den Dateinamen, zum Beispiel „lohn-BmdLohn-2026-10.csv“. **Ordner öffnen** zeigt die Datei im Explorer.
  Die Datei an die Lohnverrechnung schicken und dort wie bisher einlesen. Zum Ansehen die Datei zum Beispiel in Excel öffnen.

Vorher holt das Programm die Monatswerte und zeigt sie an. Hat keine Position zugleich Personalnummer und Lohnart, gibt es nichts zu übergeben. Dasselbe gilt für einen leeren Monat. Dann entsteht keine Datei, sondern eine Meldung, was fehlt.

Fehlt es nur bei einzelnen Personen oder Positionen, kommen sie nicht in die Datei. Die Hinweise über der Tabelle der Monatswerte nennen sie. Dann die fehlenden Angaben eintragen:

- Die Nummer eintragen: auf der Karte der Person im Bereich **Lohn und Akte**.
- Die Lohnart eintragen: unter **Einstellungen der Lohnverrechnung**.

Danach den Export erneut starten. Schlägt der Export aus anderem Grund fehl, steht ebenfalls eine Meldung da. Dann die Verbindung prüfen und noch einmal versuchen.

## Gut zu wissen {#hinweise}

- Inhaber, Manager und Backoffice.
- In die Datei kommen nur Personen mit Personalnummer und nur Positionen mit Lohnart. Fehlt eine Nummer: [Personalnummern eintragen](hilfe:lohn-personalnummern-eintragen).
- An Tagen mit erfassten Zeiten zählt die erfasste Zeit, sonst die geplante laut Dienstplan. Fehlende Zeiten vorher in **Verwaltung** › **Team** › **Zeiten** nachtragen lassen.
- Lohnarten, Nachtzeit und Feiertage unter **Einstellungen** einstellen: [Lohn, Einstellungen](hilfe:lohn#einstellungen). Die richtigen Lohnarten nennt die Lohnverrechnung.
- Wie die Werte entstehen: [Lohn, Monatswerte anzeigen](hilfe:lohn#monatswerte). Die Dateiformate: [Lohn, Dateien](hilfe:lohn#dateien).
