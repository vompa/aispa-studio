---
art: ablauf
bereich: Buchhaltung
oberflaeche: verwaltung
rollen: leitung, inhaber, manager
seite: verwaltung
stichwoerter: Export, Buchhaltungsexport, Steuerberatung, Steuerberater, Monatsabschluss, DATEV, Buchungsstapel, BMD, NTCS, RZL, Abacus, bexio, CSV, Datei herunterladen, Buchungen, BU-Schlüssel fehlt, export, accountant, download
---
# Export für die Buchhaltung erstellen

Auf der Seite „Buchhaltung“ entsteht aus den Kassenbelegen eines Zeitraums eine Datei für die Steuerberatung. Die Datei gibt es für DATEV, BMD, RZL oder die Schweiz (Abacus, bexio).

## Datei erstellen {#datei}

1. In der Windows-App unter „Verwaltung“ **Buchhaltung** öffnen.
2. Unter **Export für die Buchhaltung** **Von** und **Bis** setzen. Ein Beispiel ist der erste und letzte Tag des Vormonats. Vorbelegt sind der Monatserste und heute.
3. Auf die Datei für die Buchhaltung der Steuerberatung klicken: **DATEV-Buchungsstapel**, **BMD-Import**, **RZL-Import** oder **Schweiz (Abacus, bexio)**.
4. Sobald die Datei fertig ist, fragt die App, wo sie die Datei speichern soll. Die Datei an die Steuerberatung schicken.
   Schlägt der Export fehl, steht eine Meldung da und es entsteht keine Datei. In diesem Fall die Verbindung prüfen und es noch einmal versuchen.

![Export für die Buchhaltung mit Vorschau](images/app/verwaltung-buchhaltung.png)

## Vorher am Bildschirm prüfen {#vorschau}

1. **Von** und **Bis** setzen.
2. **Buchungen anzeigen** anklicken.
3. Die Tabelle zeigt je Buchung Datum, Beleg, Soll, Haben, Betrag, USt (Umsatzsteuer), Kostenstelle und Text. Ohne Belege steht dort „Keine Buchungen im Zeitraum.“

## DATEV: wenn ein BU-Schlüssel fehlt {#bu-schluessel}

Vor dem DATEV-Download prüft das Programm, ob jeder Steuersatz einen BU-Schlüssel (Buchungsschlüssel für die Steuer im Programm der Steuerberatung) hat. Fehlt einer, gibt es keine Datei. Stattdessen erscheint eine Meldung, zum Beispiel „Für 20 % (Kassen in Österreich) fehlt der DATEV-BU-Schlüssel.“

1. Unter **Kontenzuordnung** bei **Gilt für** das genannte Land wählen.
2. Im Feld **DATEV-BU-Schlüssel je Steuersatz (z. B. 19=3;7=2)** die Schlüssel der Steuerberatung ergänzen, zum Beispiel `20=…`. Für ein Automatikkonto `20=` ohne Schlüssel eintragen. Ein Automatikkonto rechnet die Steuer selbst. Die Steuerberatung sagt, welche Konten das sind.
3. **Speichern** anklicken und den Export noch einmal starten. Speichern dürfen nur Inhaber und Manager.

Für Österreich passen meist BMD oder RZL. Diese Dateien brauchen keinen BU-Schlüssel.

## Gut zu wissen {#hinweise}

- Den Export erstellt, wer das Recht „Berichte mit Beträgen“ hat ([Berichte mit Beträgen](hilfe:zugaenge#berichte-mit-betraegen)). Die Standortleitung bekommt nur die Kassen ihrer Standorte.
- Der Zeitraum darf höchstens ein Jahr lang sein. Beide Tage gehören dazu.
- Die Dateien für DATEV, BMD und RZL enthalten die Kassen in Euro. Die Schweizer Datei enthält die Kassen in CHF.
- Bei RZL, Abacus und bexio die Spalten beim ersten Import einmal zuordnen.
- Was in den Dateien steht und wie der Export bucht: [Buchhaltung, Export](hilfe:buchhaltung#export) und [Wie gebucht wird](hilfe:buchhaltung#buchungslogik).
- Konten anpassen: [Kontenzuordnung anpassen](hilfe:buchhaltung-kontenzuordnung-anpassen).
