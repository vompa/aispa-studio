---
art: ablauf
bereich: Kunden
oberflaeche: windows-app
rollen: leitung, inhaber, manager
seite: kunden
stichwoerter: Kunden importieren, Import, Kundenliste übernehmen, Umstieg, Wechsel, Treatwell, Shore, Excel, CSV, Dubletten, Probelauf, Gäste übernehmen, import customers, migration
---
# Kunden importieren

Beim Umstieg von einem anderen Programm übernimmt der Import Gäste aus einer Excel- oder CSV-Datei. Importieren dürfen nur Inhaber und Manager.

## Schritte {#schritte}

1. **Kunden** öffnen, neben **Exportieren** auf **…** klicken und **Kunden importieren …** wählen.
2. **Schritt 1 von 4 · Datei wählen**: **Datei wählen …** klicken und die Excel- (`.xlsx`) oder CSV-Datei (Textdatei mit einer Tabelle) öffnen.
  In der ersten Zeile müssen die Spaltenköpfe stehen.
3. **Schritt 2 von 4 · Spalten zuordnen**: Die App schlägt zu jeder Spalte ein Feld vor.
  Die Felder sind Vorname, Nachname, E-Mail, Telefon, Geburtstag, Anrede, Straße, PLZ, Ort, Land und Werbe-Einwilligung.
  Dazu zeigt die App drei Beispielwerte.
  Vorschläge prüfen und Spalten ohne Gegenstück auf **nicht importieren** lassen.
  Den Nachnamen zuordnen ist Pflicht.
  Beim **Datumsformat** passt meist **Automatisch**. Sonst das Format der Datei wählen, zum Beispiel **TT.MM.JJJJ**.
  Der Import liest auch andere eindeutige Schreibweisen.
4. **Schritt 3 von 4 · Vorschau und Prüfung**: Oben steht, wie viele Zeilen neu, Dubletten und fehlerhaft sind.
  Jede Dublette steht auf **Überspringen**. Dann bleibt der Gast im Bestand unverändert.
  Mit **Ergänzen** füllt der Import beim vorhandenen Gast nur leere Felder. Der Import überschreibt nichts.
  Fehlerhafte Zeilen stehen darunter mit Grund.
5. **Schritt 4 von 4 · Probelauf und Import**: Zuerst **Probelauf starten** klicken.
  Der Probelauf zählt nur, zum Beispiel „Probelauf: 240 neu, 0 ergänzt, 12 übersprungen. Es wurde nichts gespeichert.“
  Eine Dublette steht im Ergebnis als „ergänzt“ oder „übersprungen“, je nach Wahl in Schritt 3.
  Passt das Ergebnis, auf **Importieren** klicken.
  Mit **Zurück** zu jedem Schritt gehen und ihn ändern.

Danach schließt der Dialog, und die Kundenliste lädt neu. Kurz steht dann zum Beispiel „Import: 240 neu, 0 ergänzt, 12 übersprungen“. Waren Zeilen fehlerhaft, bleibt das Ergebnis als Hinweis über der Kundenliste stehen.

![Dialog Kunden importieren, Schritt 2: Spalten der Datei mit Beispielwerten und dem zugeordneten Feld](images/app/kunden-import-2-zuordnung.png)

![Dialog Kunden importieren, Schritt 3: Zähler, Dubletten mit Überspringen oder Ergänzen und fehlerhafte Zeilen](images/app/kunden-import-3-vorschau.png)

## Beispieldateien {#beispiele}

Zum Ausprobieren liegen im Repository unter `docs/beispiele/` die Dateien `kunden-import-beispiel.xlsx` und `kunden-import-beispiel.csv`. Die Dateien haben sieben Zeilen: vier neue Gäste, eine Dublette in der Datei und zwei fehlerhafte Zeilen.

## Dubletten {#dubletten}

Eine Zeile ist eine Dublette in diesen Fällen:

- Ein Gast mit gleichem Nachnamen und gleicher Telefonnummer oder E-Mail-Adresse steht schon in der Kundenliste.
- Ein solcher Gast steht weiter oben in derselben Datei.

Die Vorschau nennt den Grund, zum Beispiel „gleicher Nachname und gleiche E-Mail-Adresse wie Lena Beispiel“ oder „doppelt in der Datei (Zeile 2)“.

## Typische Fehler {#fehler}

| Meldung in der Vorschau | Was tun |
|---|---|
| Nachname fehlt | In der Datei den Nachnamen ergänzen oder die richtige Spalte zuordnen. |
| Geburtstag kein Datum | Datum berichtigen (zum Beispiel 31.02.) oder in Schritt 2 das Datumsformat wählen. |
| Telefon unleserlich | Nummer mit Vorwahl schreiben, zum Beispiel +43 660 1234567. |

Der Import übernimmt fehlerhafte Zeilen nicht. In Schritt 3 speichert **Fehlerzeilen als Excel …** diese Zeilen als Datei. Die Datei enthält Zeile, Grund und alle Spalten der Datei. Diese Zeilen berichtigen und nur sie erneut importieren.

## Gut zu wissen {#hinweise}

- Eine Datei darf höchstens 10 MB und 20 000 Zeilen haben. Größere Bestände in mehrere Dateien teilen.
- CSV-Dateien dürfen mit Strichpunkt, Komma oder Tabulator getrennt sein. Umlaute stimmen auch bei CSV-Dateien, die Excel ohne UTF-8 gespeichert hat.
- Die App erkennt Spaltenköpfe aus Shore-Exporten (zum Beispiel `first_name`, `mobile`, `birthday`) und gängige englische Köpfe wie „First name“ von selbst. Bei Exporten anderer Programme wie Treatwell in Schritt 2 die Spalten von Hand zuordnen.
- Der Import übernimmt die Werbe-Einwilligung nur, wenn die Spalte zugeordnet ist und dort „Ja“ steht. In der Kundenkarte steht sie dann als „aus einem Import übernommen“.
- Vermerke, Gesundheitsangaben und Anamnese übernimmt der Import nicht. Die Anamnese ist der Gesundheitsfragebogen des Gastes.
- Jeder Import steht im Protokoll, zum Beispiel „Import Kunden: 240 neu, 0 ergänzt, 12 übersprungen (kunden.xlsx, 252 Zeilen) von Lena“. Mehr dazu: [Listen exportieren](hilfe:daten-exportieren#protokoll).
