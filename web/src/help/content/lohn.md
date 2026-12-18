---
art: einstellung
bereich: Lohn
oberflaeche: verwaltung
rollen: inhaber, manager
seite: verwaltung
---
# Lohn

Die Ansicht **Lohn** übergibt die Monatswerte jeder Person an die Lohnverrechnung. In der Windows-App liegt sie im Bereich **Verwaltung** › **Team**.

Die Monatswerte sind Stunden, davon Sonntags-, Feiertags- und Nachtstunden, dazu Urlaubs-, Krankenstands- und Schulungstage. Die Personalnummer jeder Person steht auf ihrer Karte im Bereich **Lohn und Akte**, Abschnitt **Lohn**. Die Ansicht und alle Einstellungen darin gelten für das ganze Unternehmen. Deshalb ändern nur Inhaber und Manager sie. Das Backoffice sieht die Ansicht und exportiert, ändert aber nichts.

Die Ansicht übergibt nur Mengen. Die Lohnverrechnung rechnet Löhne, Zuschläge und Abgaben selbst, über die Lohnart.

## Export für die Lohnverrechnung {#export}

### Monat {#monat}

Im Feld **Monat** den Abrechnungsmonat wählen. Zur Wahl stehen die letzten 24 Monate. Vorbelegt ist der Vormonat.

### Monatswerte anzeigen {#monatswerte}

Je Person stehen dann die Positionen mit Menge und Lohnart da, dazu Hinweise. So entstehen die Werte:

- **Stunden gesamt**: an Tagen mit erfassten Zeiten die erfasste Zeit. Sonst die geplante Zeit laut Dienstplan, ohne Dienstplan die Wochenarbeitszeit der Person.
- **davon Feiertag**: Stunden an einem gesetzlichen Feiertag am Standort des Dienstes, nach Bundesland oder Kanton des Standorts.
- **davon Sonntag**: Stunden an einem Sonntag, der kein Feiertag ist. Ein Feiertag am Sonntag zählt nur als Feiertag.
- **davon Nacht**: der Teil eines Dienstes, der in die Nachtzeit fällt. Die Nachtzeit steht bei „Nacht ab“ und „Nacht bis“. Nachtstunden zählen zusätzlich zu Sonntag oder Feiertag.
- **Urlaub**, **Krankenstand**, **Schulung**: Tage laut Dienstplan, je Tag einmal, auch wenn am selben Tag ein kurzer Dienst steht.
- Auch Personen, die inzwischen ausgeschieden sind, erscheinen, wenn sie im Monat eingeteilt waren.

Mögliche Hinweise sind:

- eine Person ohne Personalnummer
- ein Standort ohne Bundesland oder Kanton: Dann zählen nur die landesweiten Feiertage.
- ein noch nicht abgeschlossener Monat: Die restlichen Tage kommen aus dem Plan.
- Diensttage ohne Stempelung
- Positionen ohne Lohnart

### Dateien {#dateien}

- **BMD Lohn**: CSV (Textdatei mit einer Tabelle) mit Dienstnehmernummer, Lohnart, Menge, Einheit und Abrechnungsmonat. In BMD einmal die Feldzuordnung als Importvorlage anlegen.
- **DATEV Lodas**: Textdatei für den ASCII-Import der Bewegungsdaten, mit Berater- und Mandantennummer im Kopf.
- **DATEV Lohn und Gehalt**: Textdatei mit Berater- und Mandantennummer und Monat in der ersten Zeile. Danach folgt je Zeile Personalnummer, Lohnart und Wert.

In die Dateien kommen nur Personen mit Personalnummer und nur Positionen mit Lohnart. Beim Klick auf einen Dateinamen fragt Windows, wo die Datei liegen soll. Die Datei ist dieselbe, die der bisherige Export im Browser geladen hat.

## Personalnummern {#personalnummern}

Das ist die Nummer jeder Person bei der Lohnverrechnung. Die Nummer steht auf der Karte der Person im Bereich **Lohn und Akte**. **Speichern** der Karte (Strg+S) sichert sie, zusammen mit den übrigen Änderungen der Karte.

- Höchstens 20 Zeichen. Jede Nummer darf nur einmal vergeben sein.
- Ein leeres Feld entfernt die Nummer. Ohne Nummer übergibt AISPA Studio für die Person nichts.
- Unter der Nummer stehen die Monatswerte der Person für den gewählten Monat.
- Ausgeschiedene Personen stehen unter **Ausgeschiedene** und sind nur lesbar.

## Einstellungen {#einstellungen}

Unter den Einstellungen sichert **Speichern** (Strg+S) die Änderungen. Die Einstellungen gelten für das ganze Unternehmen.

### Feiertage {#feiertage}

Österreich oder Deutschland. Vorgabe Österreich.

- AISPA Studio nutzt das Land nur für Standorte ohne Bundesland oder Kanton und ohne Kassa. Das Bundesland oder der Kanton steht im Feld „Bundesland / Kanton“ unter „Verwaltung“ › „Betrieb“ › „Standorte & Räume“. Sonst bestimmt das Bundesland oder der Kanton oder das Land der Kassa die Feiertage.
- Das Land wirkt auf die Feiertagsstunden hier. Es wirkt auch auf die Feiertage, die das Programm für solche Standorte anzeigt.

### Nacht ab und Nacht bis {#nachtzeit}

Beginn und Ende der Nachtzeit für die Position „davon Nacht“, als Uhrzeit. Vorgabe 22:00 bis 06:00. Beginn und Ende müssen sich unterscheiden. Eine Nachtzeit über Mitternacht ist möglich.

Welche Nachtzeit für Zuschläge gilt, regeln Gesetz und Kollektivvertrag. Die Nachtzeit mit der Lohnverrechnung abstimmen.

### DATEV-Beraternummer {#datev-beraternummer}

Bis zu 7 Ziffern, leer ist erlaubt. Die Nummer steht im Kopf der Dateien für DATEV LODAS und DATEV Lohn und Gehalt.

### DATEV-Mandantennummer {#datev-mandantennummer}

Bis zu 5 Ziffern, leer ist erlaubt. Die Nummer steht im Kopf der Dateien für DATEV LODAS und DATEV Lohn und Gehalt.

### Lohnarten {#lohnarten}

Je Position die Lohnart, unter der die Lohnverrechnung die Menge abrechnet: „Lohnart Stunden“, „Lohnart Sonntag“, „Lohnart Feiertag“, „Lohnart Nacht“, „Lohnart Urlaub“, „Lohnart Krankenstand“ und „Lohnart Schulung“.

- Bis zu 10 Ziffern oder Buchstaben.
- Leer heißt: AISPA Studio übergibt diese Position nicht.
- Vorbelegt sind Platzhalter: 100 (Stunden), 110 (Sonntag), 120 (Feiertag), 130 (Nacht), 200 (Urlaub), 210 (Krankenstand), 220 (Schulung).
- Die richtigen Lohnarten legt die Lohnverrechnung oder Steuerberatung fest.
- Stunden gehen in Stunden hinaus, Urlaub, Krankenstand und Schulung in Tagen.
