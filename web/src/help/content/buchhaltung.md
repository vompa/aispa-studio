---
art: einstellung
bereich: Buchhaltung
oberflaeche: verwaltung
rollen: inhaber, manager
seite: verwaltung
---
# Buchhaltung

Die Seite „Buchhaltung“ bereitet die Kassenbelege für die Steuerberatung auf: Export als Datei, eigene Erlöskonten und die Zuordnung der Konten.

Die Seite sehen Personen mit dem Recht „Berichte mit Beträgen“ ([Berichte mit Beträgen](hilfe:zugaenge#berichte-mit-betraegen)). Inhaber, Manager und Backoffice sehen sie immer. Standortleitung und Rezeption sehen sie nur, wenn das Recht vergeben ist.

Jeder Beleg ist voll versteuert und signiert. Der Export lässt nichts weg. Getrennte Erlöskonten trennen nur die Auswertung.

## Export für die Buchhaltung {#export}

Der Export erzeugt die Buchungen eines Zeitraums aus den Kassenbelegen. Die Standortleitung bekommt nur die Kassen ihrer eigenen Standorte. Inhaber, Manager und Backoffice bekommen alle Kassen.

### Von und Bis {#zeitraum}

„Von“ ist der erste Tag des Zeitraums, „Bis“ der letzte. Beide Tage gehören dazu. Es gilt die Ortszeit des jeweiligen Standorts. Vorbelegt sind der Monatserste und heute.

Der Zeitraum darf höchstens ein Jahr lang sein. „Bis“ darf nicht vor „Von“ liegen.

### Buchungen anzeigen {#vorschau}

Der Knopf zeigt die Buchungen am Bildschirm, ohne Datei. Die Vorschau enthält alle Kassen mit ihrer Währung, auch Schweizer Kassen in CHF.

### Dateien {#dateien}

- **DATEV-Buchungsstapel**: CSV (Textdatei mit einer Tabelle) im DATEV-Format „Buchungsstapel“ mit Kopfzeile. Die Datei enthält die Kassen in Euro. Jeder Steuersatz braucht einen BU-Schlüssel im Land der Kassa, siehe „DATEV-BU-Schlüssel je Steuersatz“ weiter unten.
- **BMD-Import**: CSV für den Buchungsimport von BMD NTCS, mit Steuersatz, Steuerbetrag und Kostenstelle. Die Datei enthält die Kassen in Euro.
- **RZL-Import**: CSV für den Buchungsimport von RZL, mit Soll/Haben-Kennzeichen. Die Spalten beim ersten Import in RZL einmal einer Importvorlage zuordnen. Die Datei enthält die Kassen in Euro.
- **Schweiz (Abacus, bexio)**: CSV mit Soll, Haben, Betrag, Währung und MWST. Die Datei enthält nur die Kassen in CHF. Die Spalten beim ersten Import in Abacus oder bexio einmal zuordnen.

AISPA schreibt die Dateien für DATEV, BMD und RZL im Windows-Zeichensatz (ANSI). Die Schweizer Datei schreibt AISPA in UTF-8.

### Wie gebucht wird {#buchungslogik}

- Je Beleg: die Erlöse je Erlöskonto und Steuersatz vom **Verrechnungskonto Kassa** an das Erlöskonto. Die Buchung trägt Steuersatz und Kostenstelle des Erlöskontos.
- Je Beleg und Zahlungsart: vom Geldkonto der Zahlungsart (Bar, Karte, Sofortüberweisung, digitaler Euro, Gutschein) an das Verrechnungskonto. Danach ist das Verrechnungskonto je Beleg ausgeglichen.
- Ein Storno erscheint als Gegenbuchung mit dem Text „Storno Kassa …“.
- Einlagen in die Kassenlade: Kassa bar an Geldtransit. Bei Entnahmen ist es umgekehrt.
- Eine Differenz im Tagesabschluss: Fehlbetrag an Kassa bar, Überschuss von Kassa bar an das Überschusskonto.
- Die Belegnummer besteht aus Kassen-ID und Nummer, zum Beispiel „482913-123“. In Deutschland steht vorn der Kurzname mit acht Zeichen der langen Kennung. Bei älteren Kassen steht vorn der Kurzname.

## Erlöskonten {#erloeskonten}

Hier steht die Liste der Erlöskonten des Unternehmens. Darüber steht das Formular zum Anlegen. Drei Erlöskonten gibt es immer:

- 4000 „Erlöse Behandlungen“
- 4100 „Erlöse Produkte“
- 3600 „Mehrzweckgutscheine (nicht steuerbar)“

Weitere Konten trennen Geschäftsbereiche, zum Beispiel Shop oder Hotelgäste. Jeder Umsatz darauf ist ganz normal versteuert und signiert.

Anlegen dürfen Inhaber, Manager und Standortleitung. Ist ein Konto angelegt, kann es auf dieser Seite niemand mehr ändern oder löschen.

### Kontonummer {#kontonummer}

Die Nummer des Erlöskontos, wie die Buchhaltung sie führt. Das Feld ist Pflicht und hat höchstens 20 Zeichen. Jede Nummer gibt es nur einmal.

Die Kontonummer steht im Export als Habenkonto. Ausnahme: Ein Eintrag unter „Erlöskonten umschlüsseln“ schreibt sie um.

### Bezeichnung {#bezeichnung}

Die Bezeichnung ist der Name des Kontos, zum Beispiel „Erlöse Shop“. Das Feld ist Pflicht und hat höchstens 200 Zeichen.

Der Name erscheint in dieser Liste. Mit der Kontonummer erscheint er auch im Bericht „Management“ unter „Umsatz nach Erlöskonto“. In den Export geht nur die Kontonummer.

### Kostenstelle {#kostenstelle}

Die Kostenstelle ist freiwillig und hat höchstens 50 Zeichen. Die Kostenstelle steht bei jeder Erlösbuchung auf dieses Konto in der Spalte Kostenstelle (DATEV: KOST1). Im Bericht „Management“ steht sie unter „Umsatz nach Erlöskonto“ neben dem Umsatz.

## Kontenzuordnung {#kontenzuordnung}

Hier steht, welche Konten der Export für Geld, Verrechnung und Differenzen verwendet. Dazu kommen die Angaben für DATEV und die Schweiz.

Sehen dürfen die Zuordnung alle, die die Seite öffnen können. Speichern und zurücksetzen dürfen nur Inhaber und Manager. Der Grund: Die Zuordnung gilt für alle Standorte eines Landes. Alle Kontonummern bestehen nur aus Ziffern, höchstens 20 Ziffern.

Die Vorgaben entsprechen SKR03, dem deutschen Kontenrahmen. Für Österreich oder die Schweiz die Vorgaben mit der Steuerberatung abstimmen und anpassen.

### Gilt für {#gilt-fuer}

- **Standard (alle Länder)**: gilt für alle Kassen, deren Land keine eigene Zuordnung hat.
- **Österreich**, **Deutschland**, **Schweiz**: eine eigene Zuordnung für die Kassen dieses Landes. Solange keine gespeichert ist, zeigt die Seite den Standard. Erst „Speichern“ legt die eigene an.
- „Auf Standard zurücksetzen“ löscht die eigene Zuordnung eines Landes. Danach gilt dort wieder der Standard.
- Der Export bucht jede Kassa mit der Zuordnung ihres Landes.

### Verrechnungskonto Kassa {#verrechnungskonto}

Zwischenkonto für jeden Beleg. Erlöse gehen von hier ab, Zahlungen gehen hier zu. Die Vorgabe ist 1360.

### Kassa bar {#kassa-bar}

Geldkonto für Barzahlungen. Es ist auch Gegenkonto bei Einlagen, Entnahmen und Kassendifferenzen. Die Vorgabe ist 1000.

### Karte {#karte}

Geldkonto für Kartenzahlungen, bis der Zahlungsanbieter auszahlt. Die Vorgabe ist 1361.

### Bank {#sofortueberweisung}

Geldkonto für Zahlungen per Sofortüberweisung. Die Vorgabe ist 1200.

### Gutscheine {#gutscheine}

Konto für Zahlungen mit einem Gutschein. Dorthin geht auch jede Zahlungsart, die keinem anderen Konto zugeordnet ist. Die Vorgabe ist 3600.

### Geldtransit {#geldtransit}

Gegenkonto für Einlagen in die Kassenlade und Entnahmen aus der Kassenlade. Ein Beispiel ist Bargeld, das zur Bank geht. Die Vorgabe ist 1460.

### Digitaler Euro {#digitaler-euro}

Geldkonto für Zahlungen mit dem digitalen Euro, bis der Zahlungsdienstleister sie dem Bankkonto gutschreibt. Die Vorgabe ist 1362.

### Treatwell {#treatwell}

Konto für Termine, die der Gast vorab über Treatwell (Buchungsportal im Internet) bezahlt hat. An der Kassa sind diese Termine mit der Zahlungsart „Über Treatwell bezahlt“ verrechnet.

Das Konto ist eine Forderung des Spas an Treatwell, bis Treatwell sie auszahlt. Der Umsatz selbst läuft über das Erlöskonto der Behandlung. Die Vorgabe ist 1400.

### Kassenfehlbetrag {#kassenfehlbetrag}

Aufwandskonto, wenn die Zählung beim Tagesabschluss weniger Bargeld ergibt als laut Kassa. Die Vorgabe ist 4900.

### Kassenüberschuss {#kassenueberschuss}

Ertragskonto, wenn die Zählung beim Tagesabschluss mehr Bargeld ergibt als laut Kassa. Die Vorgabe ist 2700.

### Trinkgeld für das Team {#trinkgeld}

Konto für Trinkgeld, das Gäste über die Kassa geben, zum Beispiel mit der Karte. Das Trinkgeld gehört dem Team. Es ist kein Umsatz des Spas.

Die Kassa bucht das Trinkgeld ohne Steuer vom Geldtransit auf dieses Konto. Dort bleibt es, bis es ausbezahlt ist. Die Vorgabe ist 3790.

Welches Konto im eigenen Kontenrahmen passt, mit der Steuerberatung klären.

### DATEV-Beraternummer {#datev-beraternummer}

Nummer der Steuerberatung bei DATEV, bis zu 7 Ziffern. Ein leeres Feld ist erlaubt. Die Nummer steht in der Kopfzeile des DATEV-Buchungsstapels.

### DATEV-Mandantennummer {#datev-mandantennummer}

Nummer des Unternehmens bei der Steuerberatung, bis zu 5 Ziffern. Ein leeres Feld ist erlaubt. Die Nummer steht in der Kopfzeile des DATEV-Buchungsstapels.

### Sachkontenlänge {#sachkontenlaenge}

Hier steht, wie viele Stellen die Sachkonten in DATEV haben: 4 bis 8 Stellen. Die Vorgabe sind 4 Stellen. Der Wert steht in der Kopfzeile des DATEV-Buchungsstapels. Er muss zum Kontenrahmen der Steuerberatung passen.

### Beginn Wirtschaftsjahr (Monat) {#wirtschaftsjahr}

Hier steht der Monat, in dem das Wirtschaftsjahr beginnt. Erlaubt sind die Werte 1 bis 12, die Vorgabe ist 1 (Jänner).

Daraus setzt die DATEV-Datei den Beginn des Wirtschaftsjahrs in die Kopfzeile.

### DATEV-BU-Schlüssel je Steuersatz {#datev-bu-schluessel}

Im Feld „DATEV-BU-Schlüssel je Steuersatz (z. B. 19=3;7=2)“ steht, welchen BU-Schlüssel DATEV für welchen Steuersatz bekommt. Das Format ist `19=3;7=2`: Steuersatz, Gleichheitszeichen, Schlüssel. Mehrere Paare stehen mit Strichpunkt getrennt. Ein Schlüssel hat höchstens 4 Zeichen. Die Vorgabe ist `19=3;7=2` (deutsche Sätze, SKR03/SKR04 ohne Automatikkonten).

- Jede Kassa bekommt den Schlüssel aus der Zuordnung ihres Landes. Ohne eigene Zuordnung des Landes kommt er aus dem Standard. Eine österreichische Kassa mit 20 % braucht also einen Eintrag `20=…`.
- Der Eintrag `20=…` gehört in die Zuordnung für Österreich oder in den Standard. Das gilt auch, wenn die Datei für eine deutsche Steuerberatung ist.
- Die Schlüssel nennt die Steuerberatung. AISPA erfindet keine Schlüssel.
- `20=` ohne Schlüssel heißt: Das Erlöskonto ist ein Automatikkonto. DATEV rechnet die Steuer dann selbst. Das Feld BU-Schlüssel bleibt leer.
- Fehlt für einen Steuersatz einer Euro-Kassa der Eintrag ganz, gibt es keine DATEV-Datei. Stattdessen sagt AISPA, welche Sätze in welchem Land fehlen, auch schon unter „Buchungen anzeigen“. So landet kein Erlös ohne Umsatzsteuer in DATEV.
- Für Österreich passen meist BMD oder RZL. Diese Dateien geben den Steuersatz selbst mit. Diese Dateien brauchen keinen Schlüssel.

Die Kopfdaten der DATEV-Datei (Beraternummer, Mandantennummer, Sachkontenlänge, Wirtschaftsjahr) kommen aus der Zuordnung für Deutschland. Hat Deutschland keine eigene Zuordnung, kommen sie aus dem Standard.

### MWST-Codes Schweiz je Satz {#mwst-codes}

Im Feld „MWST-Codes Schweiz je Satz (z. B. 8.1=UN81)“ steht, welchen MWST-Code Abacus oder bexio für welchen Satz bekommt. Das Format ist `8.1=UN81;2.6=UR26`. Ein Code hat höchstens 10 Zeichen. Die Vorgabe ist leer.

- Ohne Eintrag bleibt die Spalte MWST-Code leer. Satz und MWST-Betrag stehen trotzdem in der Datei.
- Die Schweizer Datei nimmt die Codes aus der Zuordnung für die Schweiz. Hat die Schweiz keine eigene Zuordnung, gelten die Codes aus dem Standard.

### Erlöskonten umschlüsseln {#umschluesseln}

Das Feld „Erlöskonten umschlüsseln (z. B. 4000=3400)“ schreibt im Export ein Erlöskonto auf ein anderes Konto um. Das Format ist `4000=3400;4800=3200`. Also: Erlöskonto im Programm, Gleichheitszeichen, Konto in der Buchhaltung. Beide Seiten bestehen nur aus Ziffern. Die Vorgabe ist leer.

- Das Feld ist für einen anderen Kontenrahmen in einem Land gedacht. Ein Beispiel sind die Schweizer Kassen mit eigenen Erlöskonten.
- Nicht genannte Erlöskonten gehen mit ihrer eigenen Nummer in den Export. Kostenstelle und die Trennung der Bereiche bleiben gleich.
