---
art: seite
bereich: Kassa
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: kassa
stichwoerter: Kassa, Kasse, Kassieren, Rechnung, Beleg, Bon, abrechnen, bezahlen, Zahlung, Registrierkasse, RKSV, TSE, Tagesabschluss, Z-Bericht, Kassenlade, POS, Export, Excel, CSV, Belegliste exportieren, Umsatz exportieren, Gutscheinbestand, checkout, cash register, till, receipt
---
# Seite „Kassa“ in der Windows-App

Auf der Seite „Kassa“ rechnet die Rezeption Termine, Eintritte, Artikel und Gutscheine ab. Dort sieht sie auch die Belege des Tages.

Auch den Tagesabschluss macht die Rezeption hier. AISPA Studio berechnet Steuern und Signatur (der vorgeschriebene Prüfcode auf jedem Beleg) und erstellt den Beleg. Die App zeigt an, was AISPA Studio zurückgibt.

Die Seite sehen alle, die Termine buchen dürfen: Inhaber, Manager, Standortleitung und Rezeption. Therapeut:innen haben die Seite nicht in der Navigation.

![Kassa mit offener Rechnung](images/app/kassa.png)

## Kopfzeile {#kopfzeile}

- Drei Reiter zum Umschalten: **Kassieren**, **Belege** und **Kassenlade & Abschluss**.
- Die Auswahl der Kassa, zum Beispiel „Kassa WIEN-1“. Beim Wechsel aus dem Kalender ist die Kassa vom Standort des Termins gewählt.
- Der Knopf **Aktualisieren** mit den Pfeilen lädt die offenen Termine und Rechnungen neu.
- Das Menü **Ausgabe**, beschrieben im nächsten Abschnitt.
- Rote Hinweise nennen Fehler, gelbe Hinweise Warnungen der Kassa, zum Beispiel „Signatureinrichtung ausgefallen …“ oder „Kassa außer Betrieb (Schlussbeleg erstellt).“ Die Signatureinrichtung erzeugt die Signatur für jeden Beleg.

### Menü Ausgabe {#ausgabe}

Im Menü **Ausgabe** gibt es zwei Gruppen.

Die Gruppe „Listen · Belegtag“ speichert Listen der gewählten Kassa als Excel oder CSV (Textdatei mit einer Tabelle):

- Belegliste
- Umsatz je Tag
- Umsatz je Zahlart
- Umsatz je Behandlung und Person
- Tagesabschlüsse

Diese Listen gelten jeweils für den Belegtag. Der Belegtag ist der Tag, den der Reiter **Belege** zeigt. Außerdem speichert die Gruppe den Gutscheinbestand. Die Gruppe „Listen · Belegtag“ sehen nur Inhaber und Manager. Jeder Export steht im Verlauf.

Die Gruppe „Gutscheinliste · alle Gutscheine“ öffnet die Karte zum Drucken der Gutscheinliste. Diese Gruppe sieht nur, wer das Recht dafür hat. Mehr dazu unter [Gutscheinliste drucken](hilfe:kassa-gutschein-verkaufen#gutscheinliste).

Fehlen beide Gruppen, fehlt der Knopf **Ausgabe**.

## Kassieren {#kassieren}

Vier Spalten stehen nebeneinander:

- **„Heute abzurechnen“**: die Hauptliste ganz links
- **Die offene Rechnung** daneben
- **„Artikel und Gutscheine“** neben der Rechnung
- **„Bezahlen“** ganz rechts

![Kassa mit der Liste Heute abzurechnen](images/app/kassa-heute-abzurechnen.png)

### Liste „Heute abzurechnen“ {#liste-heute}

- Oben steht das Suchfeld „Gast, Code oder Artikel“.
- Darunter steht die Gruppe „Wartet auf Abrechnung“ mit fertigen Terminen, die noch auf keiner Rechnung stehen. Diese Termine tragen „fertig seit …“.
- Dann folgt die Gruppe „Später heute“ mit den übrigen Terminen und Eintritten des Tages.
- Ein Termin mit Status „Nicht erschienen“ fehlt in beiden Gruppen.
- Jede Zeile nennt Uhrzeit, Gast, Behandlung, Person, Raum und Preis, ohne Kürzung.
- „Erledigt“ mit der Zahl der heute bezahlten Termine und Eintritte ist zugeklappt. Ein Klick klappt die Gruppe auf. Die Einträge dort sind nur zum Nachsehen.
- Am Ende stehen die „Geparkten Rechnungen“. Die Suche filtert sie mit: Es bleiben die Rechnungen, deren Gast den Text enthält.
- Die Liste hat eine eigene Bildlaufleiste. Sie bleibt mindestens 380 Pixel breit, auch mit offener Leiste „KI und Hilfe“.

### Offene Rechnung {#offene-rechnung}

Die offene Rechnung zeigt:

- den Gast. Ohne Gast steht dort „Laufkundschaft“.
- die Positionen (Zeilen der Rechnung) mit Steuersatz und Rabatt
- je Position den Knopf für Rabatt mit dem Prozentzeichen
- je Position den Knopf **Position entfernen** mit dem ×
- oben **Parken** und **Verwerfen**
- unten **Summe**

„davon offen“ steht nur bei einer Teilzahlung dabei.

Passt eine laufende Aktion zu Positionen der Rechnung, steht darüber der Vorschlag „Aktion „…“ …“ mit **Anwenden**. Mehr dazu unter [Aktion anwenden](hilfe:kassa-aktion-anwenden).

Ohne Rechnung steht hier nur der Hinweis „Keine offene Rechnung. In „Heute abzurechnen“ einen Gast wählen oder einen Code scannen.“

Nach dem Bezahlen steht hier der Beleg mit „Bezahlt“. Die Spalte **Bezahlen** zeigt dann nur den Stand „Bezahlt · Beleg Nr. …“, bis die nächste Rechnung beginnt.

### Artikel und Gutscheine {#artikel-und-gutscheine}

- Der Reiter „Artikel“ hat ein Suchfeld und eine Übersicht mit „Häufig verkauft“, Warengruppen und „Alle Artikel von A bis Z“. Bei bis zu 12 Artikeln steht eine einfache Liste. Mehr dazu: [Artikel verkaufen](hilfe:kassa-artikel-verkaufen).
- Der Reiter „Gutscheine und Pakete“ bietet unter „Gutschein verkaufen“ Wertgutschein, Behandlungsgutschein und Paket.

Zu Beginn ist die Spalte „Artikel und Gutscheine“ zugeklappt, als schmale Leiste mit ihrem Namen. Ein Klick auf die Leiste klappt die Spalte auf. Der Pfeil im Kopf klappt die Spalte wieder zu. Die Kassa merkt sich den Zustand an diesem Arbeitsplatz, auch nach einem Neustart.

### Bezahlen {#bezahlen}

Die Spalte „Bezahlen“ zeigt:

- je Zahlungsart der Kassa ein Betragsfeld mit **Rest**. Ein Klick in ein leeres Feld trägt den offenen Betrag ein.
- bei angebundenem Kartenterminal **Am Terminal zahlen**
- beim Gutschein das Feld „Gutschein-Code“. Es zeigt beim Verlassen Restwert und Gültigkeit.
- daneben **Gutschein suchen**, wenn der Code fehlt, siehe [Gutschein suchen](hilfe:kassa-gutschein-einloesen#suchen)

Darunter stehen „Noch offen“ oder „Alles gedeckt“ und das Rückgeld. Am Ende steht der Knopf **Bezahlen und Beleg erstellen**.

Nach dem Bezahlen steht hier der Stand „Bezahlt · Beleg Nr. …“. Der Stand nennt die Zahlungsarten und Beträge wie auf dem Beleg. Bei Barzahlung mit Wechselgeld nennt er auch das Rückgeld.

Die Eingabefelder kommen zurück, sobald die nächste Rechnung mit einem Termin oder Artikel beginnt. Der Cursor steht dann wieder im Suchfeld.

Reicht die Breite nicht für alle vier Spalten nebeneinander, steht „Bezahlen“ unter der Rechnung. Dann hat die ganze Seite eine gemeinsame Bildlaufleiste. Ein Beispiel: ein Bildschirm mit 1280 Pixeln und offener Leiste „KI und Hilfe“ oder aufgeklappter Spalte „Artikel und Gutscheine“.

### Suchfeld „Gast, Code oder Artikel“ {#suche}

- Beim Öffnen der Kassa steht der Cursor im Suchfeld. Er steht auch dort, wenn jemand von „Belege“ oder „Kassenlade & Abschluss“ auf den Reiter „Kassieren“ zurückwechselt.
- Tippen filtert die Liste nach Gast, Behandlung, Person oder Raum. Ab zwei Buchstaben stehen passende Artikel darunter unter „Artikel“.

Tasten im Suchfeld und in der Liste:

- **Pfeil nach unten** wählt die erste Zeile der Liste. Passt keine Zeile, führt **Pfeil nach unten** zu den Artikeln.
- Die Pfeiltasten wählen in der Liste und bei den Artikeln weiter.
- **Enter** setzt die gewählte Zeile oder den gewählten Artikel auf die Rechnung.
- **Esc** oder **Pfeil nach oben** auf der ersten Zeile führt zurück ins Suchfeld.
- **Enter** im Suchfeld nimmt nur einen genauen Barcode. Bei anderem Text weist die Kassa darauf hin, dass **Pfeil nach unten** und **Enter** wählen. Ein unbekannter Code lässt die Rechnung unverändert.
- Eine passende Zeile oder ein passender Artikel kommt erst nach der Wahl auf die Rechnung. Die Wahl geht per Klick. Sie geht auch mit **Pfeil nach unten** oder **Tab** und danach **Enter**.

Ein Handscanner tippt den Code wie eine Tastatur und schließt mit Enter ab. Der Artikel kommt dann mit Menge 1 auf die Rechnung. Derselbe Artikel noch einmal erhöht die Menge dieser Zeile.

## Belege {#belege}

Links stehen die „Belege heute“ dieser Kassa, neueste zuerst, mit Uhrzeit, Nummer, Zahlungsarten und Betrag. Mit den Pfeilen daneben zeigt die Liste den Tag davor oder danach. Im Datumsfeld darunter springt die Liste direkt zu einem Tag.

Das Suchfeld daneben findet einen Beleg über alle Tage dieser Kassa. Eingeben lassen sich die Belegnummer, der Name des Gastes oder der Name des Rechnungsempfängers. Die Liste zeigt dann „Suchergebnis“, höchstens die ersten 50 Treffer. Über der Liste steht die Anzahl, zum Beispiel „7 von 2.914 Belegen“. Jeder Treffer nennt seinen Tag vor der Zahlungsart. Wer das Suchfeld leert oder einen Tag wählt, sieht wieder die Liste des Tages. Gefundene Belege lassen sich wie alle anderen öffnen, drucken und stornieren.

Stornobelege tragen „Stornobeleg“. Ein Stornobeleg ist ein Gegenbeleg, der einen Beleg aufhebt. Stornierte Belege tragen „storniert“.

Die Kassa stellt auch Startbeleg, Monatsbeleg, Jahresbeleg, Nullbeleg und Schlussbeleg selbst aus. Sie stehen in der Liste mit ihrer Bezeichnung statt der Zahlungsart. Sie lassen sich wie jeder Beleg öffnen und drucken. Die Rezeption stellt sie nicht aus.

Rechts steht der gewählte Beleg mit diesen Möglichkeiten:

- **Drucken**
- der Knopfblock **A4 drucken**, **PDF speichern** und **Per Mail senden**, siehe [Belege als PDF](hilfe:kassa-beleg-drucken#pdf)
- „Rechnung mit Empfänger“
- „Beleg stornieren“

Bei einem online bezahlten Beleg steht darüber eine Karte. Die Karte zeigt den Weg des Geldes und den Stand der Erstattung. Mehr dazu unter [Beleg stornieren](hilfe:kassa-beleg-stornieren#online).

## Kassenlade und Abschluss {#abschluss}

Links steht der „Zwischenbericht seit dem letzten Abschluss“ mit:

- Umsatz
- Zahlungsarten
- Steuern
- Erlöskonten
- Bargeld in der Lade
- Soll-Bestand

Rechts steht „Tagesabschluss“ mit dem gezählten Bestand und „Einlage oder Entnahme“.

## Was hier nicht geht {#grenzen}

- Ohne Verbindung ist Kassieren nicht möglich. Die App sagt das oben im gelben Hinweis.
- Kassen, Artikel, Rabattgrenze und Barzahlungsrabatt richtet die Leitung unter „Verwaltung“ ein, siehe [Kassa-Einstellungen](hilfe:kassa).
- Die Kassa teilt eine Rechnung nicht nach einzelnen Positionen auf. Solche Teilbeträge gibt es nicht. Stattdessen die Positionen auf getrennte Rechnungen setzen.
- Das Datenerfassungsprotokoll (DEP) ist die vorgeschriebene Liste aller Belege der Kassa. Das DEP gibt es unter **Verwaltung** › **Zahlen** › **Berichte** › **Pflichtberichte**.
- Die Belegliste beginnt beim heutigen Tag. Die Pfeile gehen zu früheren Tagen und zurück bis heute.

## Rechte und Eingaben {#rechte}

- **Entnahme** sehen nur Standortleitung, Manager und Inhaber. Für die Rezeption heißt der Kasten „Einlage“ und zeigt keine Reiter, nur die Einlage.
- Standortleitung, Manager und Inhaber dürfen jeden Beleg stornieren. Die Ausnahme: Anzahlungsbelege stornieren nur Inhaber und Manager. Die Rezeption darf nur eigene Belege stornieren, bis 15 Minuten nach dem Kassieren.
- Hat das Spa je eine Vollmacht „Kassa-Storno“ erteilt, gilt eine Zusatzregel. Jede Person außer Inhaber und Manager braucht dann eine heute gültige Vollmacht. Mehr dazu unter [Beleg stornieren](hilfe:kassa-beleg-stornieren#hinweise). Eine Vollmacht erlaubt einer Person eine bestimmte Aufgabe für eine bestimmte Zeit.
- Ist noch keine Kassa eingerichtet, führt der Weg über **Verwaltung** › **Kassa & Geld** › **Kassen**. Dort öffnet **Kassa anlegen** den Assistenten. Mehr dazu unter [Kassa einrichten](hilfe:kassa-einrichten).

### Beträge eingeben {#betraege}

Beträge mit Komma oder Punkt eingeben, zum Beispiel „12,50“ oder „12.50“. Das Feld zeigt beim Verlassen einen Hinweis, wenn der Betrag:

- nicht gültig ist
- mehr als zwei Nachkommastellen hat

Die Kassa übernimmt einen gültigen Betrag schon beim Tippen. Ein Knopf wie **Wertgutschein verkaufen** geht dann sofort, ohne das Feld zu verlassen. Solange ein Betrag ungültig ist, ist **Bezahlen und Beleg erstellen** gesperrt.

Die anderen Knöpfe, die einen Betrag brauchen, bleiben aktiv:

- Einlage
- Entnahme
- Gutschein verkaufen
- Tagesabschluss

Ein Klick bei ungültigem Betrag bucht nichts. Die Kassa markiert dann das Feld rot und nennt, was fehlt.

## Abläufe {#ablaeufe}

- [Termin kassieren](hilfe:kassa-termin-kassieren)
- [Artikel verkaufen](hilfe:kassa-artikel-verkaufen)
- [Eintritt abrechnen](hilfe:kassa-eintritt-verkaufen)
- [Gutschein verkaufen](hilfe:kassa-gutschein-verkaufen)
- [Gutschein einlösen](hilfe:kassa-gutschein-einloesen)
- [Rabatt geben](hilfe:kassa-rabatt-geben)
- [Bezahlen: bar, Karte, Terminal, Überweisung, geteilt](hilfe:kassa-bezahlen)
- [Rechnung parken](hilfe:kassa-rechnung-parken)
- [Rechnung mit Empfänger (Firmenrechnung)](hilfe:kassa-rechnung-mit-empfaenger)
- [Belege ansehen und drucken](hilfe:kassa-beleg-drucken)
- [Dokumente drucken, als PDF speichern und per Mail senden](hilfe:dokumente-drucken-speichern-senden)
- [Gutscheinliste drucken](hilfe:kassa-gutschein-verkaufen#gutscheinliste)
- [Beleg stornieren](hilfe:kassa-beleg-stornieren)
- [Einlage oder Entnahme buchen](hilfe:kassa-einlage-entnahme)
- [Tagesabschluss](hilfe:kassa-tagesabschluss)
