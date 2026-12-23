---
art: einstellung
bereich: Lager
oberflaeche: verwaltung
rollen: rezeption, leitung, inhaber, manager
seite: verwaltung
---

# Lager

Das Lager führt den Bestand an Verbrauchsmaterial und Verkaufsprodukten je Standort und je Lagerort. Lagerorte sind zum Beispiel Hauptlager, Schrank eines Raums und Verkaufsregal, siehe [Lagerorte](hilfe:lager-lagerorte).

AISPA Studio bucht den Verbrauch durch Behandlungen und Verkäufe an der Kassa selbst. Von Hand buchen Personen Wareneingang, Nachfüllen, Inventur, Korrektur und Umbuchung.

## Kacheln und „Zu tun“ {#uebersicht}

Oben im Lager stehen Kennzahl-Kacheln. Die Kacheln bleiben in jedem Reiter sichtbar. Der erste Reiter **Zu tun** öffnet das Lager und zeigt „Was ist zu tun“. Jeder Punkt hat einen Link zu der Stelle, an der der Punkt zu erledigen ist. Im kleinen Fenster stehen die Kacheln als schmale Leiste da. Der Hinweis einer Kachel erscheint dann beim Zeigen mit der Maus.

**Exportieren** und **Importieren** liegen im Menü **⋯** neben dem Fragezeichen. Im kleinen Fenster liegt dort auch **Einrichtung**.

Die Leitung kann den Artikelstamm als Datei **exportieren** und aus Excel **importieren**. Das hilft bei der Erstbefüllung. Mehr dazu: [Lagerartikel aus Excel importieren](hilfe:lager-import-export).

![Das Lager mit den Kennzahl-Kacheln, dem Reiter „Zu tun“ und dem Verbrauch](images/app/verwaltung-lager-uebersicht.png)

Die Kacheln oben:

- **Lagerwert:** der Wert des Bestands am Standort. Diese Kachel ist nur eine Anzeige. Den Lagerwert und die Einstandspreise sehen nur Personen mit dem Recht für den Standort.
- **Nachbestellen:** so viele Positionen stehen im Bestellvorschlag. Ein Klick führt in den Reiter **Bestellen**. Die Kachel sehen nur Personen mit dem Recht für den Standort.
- **Unter Minimum:** ein Klick öffnet den **Bestand** mit **Nur unter Minimum**.
- **Chargen laufen ab:** mit dem Recht für den Standort öffnet ein Klick im **Bestand** die Ansicht **Chargen**. Ohne das Recht zeigt der Klick den Punkt „Chargen laufen bald ab“ im Reiter **Zu tun**.
- **Mehrverbrauch:** der Betrag im gewählten Zeitraum. Ein Klick springt im Reiter **Zu tun** zum Abschnitt **Verbrauch**. Die Kachel erscheint nur mit zwei Rechten. Das eine Recht ist, Kennzahlen des Betriebs zu sehen. Das andere Recht ist „Berichte mit Beträgen“.

Ein Klick auf eine Kachel mit Zahl führt dorthin, wo die Zahl zu bearbeiten ist.

Das offene Lager zeigt auch Buchungen vom Handy oder von anderen Arbeitsplätzen. Das dauert etwa eine Sekunde. Das gilt für den Standort, der im Kalender gewählt ist. Für andere Standorte lädt das Lager den Stand beim Öffnen. Während einer Zählung oder mit einem angefangenen Formular ändert sich nichts von selbst. Der neue Stand kommt danach.

Im Reiter **Zu tun** steht „Was ist zu tun“:

- **Positionen nachbestellen:** so viele Positionen stehen im Bestellvorschlag. Der Link **Bestellen öffnen** führt in den Reiter **Bestellen**.
- Zwei Punkte führen in den **Bestand**: **Material unter dem Mindestbestand** und **Material, das nur noch für wenige Behandlungen reicht** (höchstens 5).
- **Chargen, die bald ablaufen** oder abgelaufen sind: Jede Charge steht in einer eigenen Zeile mit Material, Chargennummer, Ablaufdatum und Lagerort (höchstens 5, danach „und n weitere“). Der Link **Chargen öffnen** führt im Reiter **Bestand** zur Ansicht **Chargen**.

Zwei Dinge sehen nur Personen mit dem Recht für den Standort: den Punkt „nachbestellen“ und die Links zu **Bestellen** und **Chargen**. Die Rezeption sieht diese Teile des Lagers:

- die Kacheln
- den Reiter **Zu tun**
- den Bestand mit den Ansichten **Material** und **Bewegungen**
- im Reiter **Bestellen** nur die Bedarfsprüfung

Unter „Was ist zu tun“ folgt der Abschnitt **Verbrauch**. Mehr dazu: [Verbrauch (Soll und Ist)](hilfe:lager#verbrauch).

## Bestand lesen {#bestand}

Der Reiter **Bestand** hat oben die Auswahl **Ansicht**. Zur Auswahl stehen **Material**, **Chargen** und **Bewegungen**. Die Ansicht **Chargen** zeigt die Zahl offener Chargen (Lieferpartien mit eigener Nummer), zum Beispiel „Chargen (2)“. Die Ansicht **Chargen** gibt es nur mit dem Recht für den Standort.

Das Feld **Lagerort** rechts daneben gilt für Material und Bewegungen. Die Ansicht **Bewegungen** zeigt höchstens 1.000 Einträge im gewählten Zeitraum. Gibt es mehr, nennt sie die Gesamtzahl. Dann den Zeitraum enger wählen. Die Ansicht **Material** zeigt bis zu fünf Spalten. Mengen stehen immer mit ihrer Einheit:

- **Code**: der Barcode des Materials, links vor der Bezeichnung. Die Spalte steht nur da, wenn mindestens ein Material der Liste einen Code hat. Den Code legt das Feld **Barcode** im Formular fest. Dieselbe Spalte steht in der Bedarfsprüfung und im Bestellvorschlag. Auch die Listen **Bald ablaufend** und **Abgelaufen** der Ansicht **Chargen** haben sie.
- **Material**
- **Bestand** mit einem Balken gegen den Mindestbestand. Der Balken ist voll beim Doppelten des Mindestbestands.
- **Reicht für**: die Zahl der Behandlungen laut Richtwert des Materials. Bei gewähltem Lagerort steht dort die Menge an diesem Ort. Steht die Seitenleiste neben einer schmalen Liste, fehlt die Spalte. Die Seitenleiste nennt den Wert dann selbst.
- **Status**

Unter der Überschrift steht klein der Lagerwert. Ihn sehen nur Personen mit dem Recht für den Standort.

![Der Bestand mit vier Spalten und der Seitenleiste eines Materials](images/app/verwaltung-lager-bestand.png)

- Ein Klick wählt eine Zeile. Doppelklick oder **Enter** öffnet die Seitenleiste des Materials. Offen folgt die Seitenleiste der Auswahl. **Esc** oder das Kreuz schließt die Seitenleiste.
- Ist das Fenster zu schmal für beides, steht die Seitenleiste statt der Lagerseite da. **Zurück** führt an den Ort davor. Das gilt auch für **Bewegung buchen** und das Materialformular.
- Die Seitenleiste nennt zuerst Bestand und Status. Fehlt etwas zur Mindestmenge, nennt ein Hinweis die fehlende Menge. Darunter stehen Mindestbestand, Verbrauch geplant und Bestellt. Es folgen Bestellvorschlag, „Läuft ab“ und Wert. Die Mengen je Lagerort stehen in einer eigenen Karte „Lagerorte“. Leere Werte fehlen.
- Unten in der Seitenleiste stehen fest die Knöpfe **Nachfüllen**, **Buchen** und **Ändern**. **Nachfüllen** gibt es nur bei einem gewählten Lagerort außer dem Hauptlager.
- Bei **Alle Lagerorte** ist der Bestand die Summe des Standorts. Mit einem gewählten **Lagerort** zeigt der Bestand nur dessen Bestand, Mindestmenge und Wert. „Verbrauch geplant“, „Bestellt“ und „Bestellvorschlag“ gelten nur für den ganzen Standort und entfallen dort.
- Der Chip **nachbestellen** steht bei zwei Bedingungen: Der Bestand liegt unter der Mindestmenge, oder er reicht nur noch für wenige Behandlungen. Der Chip **abgelaufen** steht, wenn eine Charge abgelaufen ist. **Nur unter Minimum** zeigt nur Zeilen unter der Mindestmenge.
- Das Feld **Material suchen oder scannen** oben im Lager filtert den Bestand beim Tippen nach dem Namen. Über der Liste steht die Anzahl, mit Suche oder Filter „5 von 54 Materialien“. **Zurücksetzen** daneben leert Suche und **Nur unter Minimum**. Beim Tippen im Reiter **Zu tun** wechselt das Lager zum Bestand.

## Material anlegen {#material-anlegen}

**Material anlegen** über der Liste öffnet das Formular als Seitenleiste. Das Material gilt für alle Standorte. Das Lager führt den Bestand je Standort. Anlegen dürfen Inhaber, Manager und Standortleitung. Nur sie sehen den Knopf. **Ändern** in der Seitenleiste eines Materials öffnet dasselbe Formular. **Abbrechen**, **Esc** oder das Kreuz schließt das Formular. Bei eigenen Eingaben fragt AISPA Studio vorher „Änderungen speichern?“.

### Nicht mehr verwenden {#material-nicht-mehr-verwenden}

Im Kopf der Seitenleiste steht beim Ändern das Menü **⋯** mit **Nicht mehr verwenden**. Das Material bleibt gespeichert. Bestand und Bewegungen bleiben erhalten, aber das Material erscheint nicht mehr in Auswahl und Rezeptur.

Der Eintrag fragt nichts nach und ist umkehrbar. Bei einem nicht mehr verwendeten Material heißt der Eintrag **Wieder verwenden**. Material löschen geht nie, denn Bewegungen und Rezepturen verweisen darauf. Der Eintrag ändert nur diesen Zustand. Danach schließt die Seitenleiste. Ungespeicherte Eingaben im Formular speichert er nicht, sie gehen verloren.

### Bezeichnung {#bezeichnung}

Hier steht der Name des Materials, zum Beispiel „Massageöl Lavendel“. Das Feld ist Pflicht und hat höchstens 200 Zeichen. Unter diesem Namen erscheint das Material im Bestand und in Bestellungen. Der Name steht auch in der Rezeptur einer Behandlung.

### Einheit {#einheit}

Hier steht die Einheit zum Zählen, zum Beispiel ml, g oder Stück. Das Feld ist Pflicht und hat höchstens 20 Zeichen. Vorbelegt ist „Stück“. Alle Mengen dieses Materials gelten in dieser Einheit, auch in der Rezeptur einer Behandlung.

### Einstandspreis je Einheit (netto) {#einstandspreis}

Hier steht, was eine Einheit im Einkauf kostet, ohne Umsatzsteuer. Erlaubt ist ein Wert ab 0 mit höchstens vier Nachkommastellen. Als 0 zählt ein leeres Feld.

- Daraus rechnet das Lager den Lagerwert. Daraus rechnet die Seite „Kosten“ die Materialkosten einer Behandlung.
- Gibt jemand beim Wareneingang einen Preis an, aktualisiert das Lager den Einstandspreis. Es rechnet den Durchschnitt aus altem und neuem Preis, nach Menge gewichtet. Dabei gilt der Bestand aller Standorte.

### Mindestbestand je Standort {#mindestbestand}

Hier steht die Menge, die jeder Standort mindestens vorrätig haben soll. Die Menge steht in der Einheit des Materials. Erlaubt ist ein Wert ab 0. Als 0 zählt ein leeres Feld. Der Wert gilt für jeden Standort gleich und für die Summe aller seiner Lagerorte. Mindestmengen je Lagerort stehen bei den [Lagerorten](hilfe:lager-lagerorte#mindestmengen).

- Liegt der Bestand darunter, ist die Zeile im Bestand hervorgehoben („unter Mindestbestand“).
- Fällt der erwartete Stand bis zur Lieferung darunter, schlägt das Lager eine Bestellung vor: [So rechnet der Vorschlag](hilfe:lager-bestellen#rechnung).

### Verkaufsprodukt der Kassa {#verkaufsprodukt}

Dieses Feld verknüpft das Material mit einem Artikel der Kassa. Vorbelegt ist „keines“.

- Jeder Verkauf dieses Artikels bucht die verkaufte Stückzahl ab. Das Lager zählt sie als Einheiten des Materials am Standort der Kassa. Es bucht sie vom ersten aktiven Verkaufsregal des Standorts ab, ohne Verkaufsregal vom Hauptlager.
- Ein Storno bucht an denselben Lagerort zurück.
- Ein Artikel ist nur mit einem Material verknüpft.

### Lieferant {#lieferant}

Das Feld nennt den Lieferanten für die Bestellung des Materials. Das Feld ist freiwillig. Zur Auswahl stehen die aktiven Lieferanten aus **Einrichtung** › **Lieferanten**: [Lieferanten pflegen](hilfe:lager-lieferanten).

- **Bestellung anlegen** legt je Lieferant eine Bestellung mit allen vorgeschlagenen Mengen an. Material ohne Lieferant kommt dort nicht hinein.

### Artikelnummer beim Lieferanten {#artikelnummer}

Das Feld ist freiwillig und hat höchstens 50 Zeichen. Die Nummer steht im Bestelltext vor der Bezeichnung. So erkennt der Lieferant das Material eindeutig.

### Barcode {#barcode}

Das Feld ist freiwillig. Es hat 3 bis 50 Zeichen ohne Leerzeichen. Im eigenen Spa gilt ein Barcode nur für ein Material. Das ist der Code auf der Verpackung, meist eine EAN (europäische Artikelnummer). Mit dem Code finden Handscanner das Material im Lager und an der Kassa: [Mit dem Handscanner arbeiten](hilfe:lager#scanner). AISPA Studio prüft die Prüfziffer (eine Ziffer zur Kontrolle der Zahl) nicht, denn auch Lieferantencodes sind erlaubt.

### Packung und Gebinde {#packung}

Das Feld nennt die Lieferform des Materials. Ein Beispiel ist eine Flasche mit 500 ml im Karton mit 4 Flaschen. Das Feld ist freiwillig. Packung und Menge je Packung gehören zusammen. Gebinde und Packungen je Gebinde gehören ebenso zusammen. Ein Gebinde braucht eine Packung.

- Den Wareneingang erfasst dann jemand in Packungen oder Gebinden. Das Lager bucht immer in der Einheit des Materials: [Wareneingang buchen](hilfe:lager-wareneingang-buchen#gebinde).

### Menge je Behandlung {#behandlung}

Das Feld nennt einen Richtwert in der Einheit des Materials, zum Beispiel 15 ml. Das Feld ist freiwillig. Erlaubt sind nur Werte, die größer als 0 sind. Der Bestand nennt dann, für wie viele Behandlungen er reicht. Das Lager bucht weiter nach der Rezeptur der Behandlung ab.

### Ablaufwarnung in Tagen {#ablaufwarnung}

Hier steht die Zahl der Tage vor dem Ablauf. Ab dann steht eine Charge dieses Materials in der Ansicht **Chargen**. Erlaubt sind 1 bis 365 Tage. Bei einem leeren Feld gelten 30 Tage. Mehr dazu: [Bald ablaufende Chargen abarbeiten](hilfe:lager-ablauf-aufgaben).

## Mit dem Handscanner arbeiten {#scanner}

Ein USB-Handscanner tippt den Code wie eine Tastatur und schließt mit Enter ab. Dafür ist keine Einstellung nötig. In das Feld **Material suchen oder scannen** oben im Lager klicken und scannen. Dasselbe Feld filtert den Bestand beim Tippen ohne Enter.

- Die Zeile des Materials ist im Bestand gewählt. Mit dem Recht zu buchen öffnet sich die Seitenleiste mit **Wareneingang**. Der Cursor steht im Feld **Menge**. Ohne dieses Recht öffnet sich die Seitenleiste des Materials.
- In der laufenden **Inventur** springt der Cursor in das Feld **Gezählt** der Zeile. Ohne gestartete Inventur erscheint ein Hinweis.
- Gehört der Code zu keinem Material, fragt das Lager nach. Zur Wahl stehen **anlegen** und **zuordnen**. Beim Anlegen steht der Code schon im Feld **Barcode**.
- Beim Zuordnen die Zeile des Materials doppelklicken und in der Seitenleiste auf **Ändern** klicken. Der Code steht danach im Formular. Dann speichern.

Scannen an der Kassa: [Artikel verkaufen](hilfe:kassa-artikel-verkaufen#scannen).

## Bedarfsprüfung {#bedarfspruefung}

Die Bedarfsprüfung rechnet zwei Dinge gegeneinander. Das eine ist der Verbrauch der gebuchten, noch offenen Termine eines Zeitraums. Das andere ist der Bestand am gewählten Standort. Die Bedarfsprüfung zählt das Material im Rezept der Behandlungen (Kosten). Dazu zählt sie die Mengen bei „Zum Termin bereitstellen“. Die Prüfung bucht nichts. AISPA Studio bucht weiter erst ab, wenn eine Behandlung abgeschlossen ist. Sehen dürfen die Prüfung alle, die buchen dürfen.

Die Bedarfsprüfung steht im Reiter **Bestellen**. Bei **Zeitraum** stehen heute, die nächsten 7 Tage und die nächsten 14 Tage zur Wahl. Darunter steht, wie viele Hinweise es gibt. Die Tabelle zeigt Bestand, Bedarf, „Fehlt“, Termine, „Danach noch für“ und die Spalte **Hinweis**. „Danach noch für“ zeigt, für wie viele weitere Behandlungen der Rest reicht. Die Spalte „Hinweis“ nennt kurz, was bei dem Material los ist:

- „Fehlt ab …“: Der Bestand reicht nicht für alle gebuchten Termine, mit der Zeit, ab der es fehlt.
- „Unter Mindestmenge (…)“: Nach den gebuchten Terminen bleibt weniger als die Mindestmenge.
- „Reicht nur für wenige Behandlungen“: Der Rest reicht nur noch für höchstens drei weitere Behandlungen.

Dieselbe Warnung erscheint beim Buchen eines Termins, wenn der Termin eine dieser Grenzen nicht einhält. Es ist nur ein Hinweis. Die Buchung bleibt gültig. Dabei prüft AISPA Studio die nächsten 14 Tage. Was weiter entfernt liegt, meldet AISPA Studio nicht, weil bis dahin eine Nachbestellung möglich ist. Bestellte, noch nicht gelieferte Ware zählt nicht mit.

## Verbrauch (Soll und Ist) {#verbrauch}

Der Abschnitt **Verbrauch** zeigt je Material zwei Mengen. Die eine Menge ist der Verbrauch laut Rezept. Die andere ist der Verbrauch, den die Inventuren tatsächlich ergeben haben. So zeigt sich Schwund (Ware, die ohne Buchung fehlt). Der Abschnitt steht im Reiter **Zu tun** unter „Was ist zu tun“. Er erscheint für Personen mit dem Recht, Kennzahlen des Betriebs zu sehen.

![Der Abschnitt Verbrauch mit Soll, Ist, Abweichung und Mehrverbrauch](images/app/verwaltung-lager-verbrauch.png)

Bei **Zeitraum** stehen die letzten 7, 30 und 90 Tage bis heute zur Wahl. Die Tabelle ist höchstens 900 Pixel breit. Der größte Mehrverbrauch steht zuerst. Je Material nennt die Tabelle:

- **Soll:** der Verbrauch, der laut Rezept der gebuchten Behandlungen entstanden ist.
- **Ist:** das Soll plus die Abweichung.
- **Abweichung:** was die Inventuren im Zeitraum darüber hinaus als Schwund gefunden haben. Die Abweichung steht in Menge und in Prozent vom Soll, zum Beispiel „+120 ml · 18 %“. Eine positive Zahl steht in Warnfarbe. Eine negative Zahl heißt, die Inventuren fanden mehr als erwartet.
- **Mehrverbrauch:** die Abweichung zum Einstandspreis. Ein negativer Betrag steht in Rot. Er heißt: Die Inventuren fanden mehr Ware als erwartet.
- Den Wert des Mehrverbrauchs zeigt der Bericht nur mit dem Recht „Berichte mit Beträgen“. Ohne das Recht steht ein Hinweis. Die Tabelle ist dann nach dem Anteil statt nach dem Wert geordnet.

Als Standard zeigt die Tabelle nur Materialien mit Abweichung. Unter der Tabelle steht, bei wie vielen weiteren Materialien der Verbrauch genau dem Rezept entspricht. **Alle zeigen** oder der Schalter **Nur Abweichungen** nimmt diese Materialien in die Tabelle auf.

Ein Klick auf den Namen oder den Pfeil davor klappt die Behandlungen eines Materials auf. Das sind die Behandlungen, die das Material verbrauchen. Dazu stehen ihr Soll und die Zahl der Termine. Die Summe über alle Materialien steht nur in der Kachel **Mehrverbrauch** oben im Lager. Korrekturen mit Grund, zum Beispiel Bruch, und Verkäufe an der Kassa zählen nicht mit. Ohne Inventur im Zeitraum gibt es keinen Mehrverbrauch. Der Bericht bucht nichts.

## Charge zurückverfolgen {#rueckverfolgung}

Bei einem Rückruf (der Hersteller holt Ware zurück) zeigt diese Liste über alle Standorte, wer Material einer Charge bekommen hat. Gemeint sind Behandlung und Kauf. Verbrauch und Verkauf buchen zuerst die Charge, die zuerst abläuft. Die Liste steht im Reiter **Bestand** in der Ansicht **Bewegungen**. Die App zeigt die Liste Inhabern, Managern und der Standortleitung.

1. Bei **Material der Charge** das Material wählen.
2. Bei **Chargennummer** die Nummer eintragen.
3. Auf **Zurückverfolgen** klicken.

Oben stehen die erhaltene und die verwendete Menge. Oben steht auch, wie viele Kundinnen und Kunden betroffen sind. Darunter steht jede Buchung mit Zeit, Standort, Art, Menge, Kunde und Behandlung oder Beleg. Steht „Zu dieser Charge ist nichts gebucht.“, stimmen Material oder Nummer nicht. Oder niemand hat die Charge je erfasst. Die Liste findet nur Chargen mit Eintrag beim Wareneingang.
