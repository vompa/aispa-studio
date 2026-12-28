---
art: ablauf
bereich: Kassa
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: kassa
stichwoerter: Artikel verkaufen, Produkt verkaufen, Ware, Creme, Öl, Getränk, Verkauf ohne Termin, Laufkundschaft, Kachel, Shop, Artikel suchen, Warengruppe, Häufig verkauft, Menge ändern, Barcode, Strg+F, sell product, retail, item, search
---
# Artikel verkaufen

Artikel stehen in der Spalte „Artikel und Gutscheine“ in der Mitte der Kassa, zwischen Rechnung und „Bezahlen“. Ein Klick auf einen Artikel setzt ihn auf die offene Rechnung. Ein zweiter Klick auf denselben Artikel erhöht dessen Menge.

Die Spalte hat zwei Reiter: **Artikel** und **Gutscheine und Pakete**. Unter **Artikel** stehen das Suchfeld und die Übersicht. Gutscheine und Pakete stehen im zweiten Reiter: [Gutschein verkaufen](hilfe:kassa-gutschein-verkaufen), [Paket verkaufen](hilfe:kassa-paket).

## Schritte {#schritte}

1. In der Navigation **Kassa** öffnen und oben **Kassieren** wählen.
2. Die Spalte „Artikel und Gutscheine“ ist zu Beginn aufgeklappt. Ist nur die schmale Leiste zu sehen, die Leiste anklicken. **Strg+F** klappt die Spalte ebenfalls auf.
3. Im Reiter **Artikel** den Artikel anklicken. Oder seinen Namen im Suchfeld „Name oder Barcode“ tippen und den Treffer anklicken. Für zwei Stück den Artikel zweimal anklicken.
4. Ist noch keine Rechnung offen, legt die Kassa eine für „Laufkundschaft“ an.
5. [Bezahlen](hilfe:kassa-bezahlen).

![Kassa mit Artikel auf der Rechnung](images/app/kassa.png)

## Artikel finden {#finden}

Bei bis zu 12 Artikeln steht eine einfache Liste. Bei mehr Artikeln zeigt die Übersicht drei Teile:

- **Häufig verkauft**: bis zu acht Artikel als Kacheln, höchstens drei in einer Zeile. Ein langer Name ist gekürzt. Bleibt der Mauszeiger auf der Kachel, zeigt die Kassa ihn ganz. Es sind die häufigsten Verkäufe des Standorts in den letzten 90 Tagen. Stornierte Verkäufe zählen nicht mit. Gibt es noch keine Verkäufe, fehlt dieser Teil.
- **Warengruppen** mit der Zahl ihrer Artikel. Ein Klick öffnet die Gruppe. Die Artikel stehen dort nach dem Alphabet. **Warengruppen** (der Pfeil im Kopf) führt zurück. Artikel ohne Gruppe stehen unter „Ohne Warengruppe“, aber nur, wenn es solche gibt.
- **Alle Artikel von A bis Z** mit den Anfangsbuchstaben als Überschriften.

![Übersicht der Artikel mit Häufig verkauft und Warengruppen](images/app/kassa-artikel-54.png)

Zur Suche das Feld „Name oder Barcode“ anklicken oder **Strg+F** drücken. Über den Treffern steht ihre Zahl, zum Beispiel „4 von 120 Artikeln“. Die Suche folgt diesen Regeln:

- Alle getippten Wörter müssen passen. Die Reihenfolge ist egal, und Wortteile genügen.
- „oel“ findet „Öl“, und „ss“ findet „ß“. Ebenso stehen „ae“, „oe“ und „ue“ für „ä“, „ö“ und „ü“.
- Der Name zählt zuerst: erst Treffer am Namensanfang, dann am Wortanfang, dann in der Wortmitte. Danach folgt die Warengruppe, ab drei getippten Zeichen.
- Der passende Teil des Namens ist halbfett. Die zweite Zeile nennt die Warengruppe.

![Suche nach „oel“ mit zwölf Treffern](images/app/kassa-artikel-suche.png)

![Artikel der Warengruppe „Düfte und Kerzen“](images/app/kassa-artikel-gruppe.png)

Neben dem Namen kann ein Zeichen zum Bestand stehen:

- **Bestand 0**: am Verkaufsort ist nichts mehr da, oder der Bestand ist negativ.
- **noch n**: der Bestand liegt unter dem Mindestbestand des Materials.

Artikel ohne Material haben kein Zeichen. Verkaufen geht trotzdem immer, auch bei „Bestand 0“.

Die Warengruppe pflegt die Leitung beim Material: [Material anlegen](hilfe:lager-material-anlegen).

## Mit dem Handscanner {#scannen}

Beim Öffnen der Kassa steht der Cursor im Suchfeld „Gast, Code oder Artikel“. Dann die Verpackung scannen. Der Artikel kommt mit Menge 1 auf die Rechnung. Ein zweiter Scan desselben Artikels erhöht die Menge der Zeile. Es entsteht keine zweite Zeile. Ein Handscanner tippt den Code wie eine Tastatur und schließt mit Enter ab.

Mehrere Artikel lassen sich ohne Pause nacheinander scannen. Sie kommen der Reihe nach auf die Rechnung. **Bezahlen und Beleg erstellen** ist frei, sobald alle verarbeitet sind und der Betrag gedeckt ist.

Auch im Feld „Name oder Barcode“ lassen sich Artikel nacheinander scannen.

Steht noch Suchtext im Feld, bleibt er beim Scan stehen. Der Code zählt für sich. Das klappt bei Barcodes ab 8 Zeichen, die zu einem Artikel im Feld „Name oder Barcode“ gehören. Die Kassa sucht zuerst den ganzen Text als Code. Bei Suchtext aus Ziffern oder mit Bindestrich am Ende trennt sie nicht. Dann das Feld leeren und noch einmal scannen.

Ein Scan während **Bezahlen und Beleg erstellen** wartet auf das Ergebnis. Gelingt die Zahlung, kommt der Artikel nicht auf den Beleg. Beleg und Rückgeld bleiben stehen. Scheitert sie, kommt er auf dieselbe Rechnung. Der Grund der Zahlung steht zuerst.

## Nicht auf der Rechnung {#nicht-gebucht}

Kommt ein Artikel nicht auf die Rechnung, nennt ihn die Kassa unter **Nicht auf der Rechnung**. Das passiert ohne Verbindung oder während einer Zahlung. Fehlen mehrere Stück, steht davor die Anzahl, etwa „2 ×“. Jedes Nachbuchen zieht eins ab.

Bleibt nach dem Buchen die Antwort aus, heißt der Hinweis **Nicht sicher gebucht**. Sobald der Server antwortet, prüft die Kassa die Rechnung selbst.

Während einer Zahlung gilt das auch für Termin, Eintritt, Gutschein, Paket und Anzahlung. Nach einer gelungenen Zahlung beginnt keines davon die nächste Rechnung.

Bei **Einchecken und kassieren** bleibt der Gast eingecheckt. Der Hinweis nennt ihn.

Wer während der Zahlung eine andere Rechnung öffnet, sieht zuerst den Beleg. Die Rechnung danach noch einmal öffnen.

Wer während der Zahlung die Kassa wechselt, bekommt Belegnummer und Rückgeld gemeldet.

Die Rechnung prüfen und den Eintrag noch einmal erfassen. Jeder gebuchte Eintrag verschwindet aus dem Hinweis. Das Kreuz schließt den Hinweis. Ein Wechsel der Kassa schließt ihn auch.

Manchmal steht beim Scan Text vor dem Code. Antwortet der Server dann nicht, nennt der Hinweis alles.

**Enter** nimmt nur einen genauen Barcode. Tippt jemand einen Namen und drückt Enter, ändert sich die Rechnung nicht. Die Kassa weist darauf hin, dass **↓** und **Enter** einen Treffer wählen.

Meldet die Kassa einen unbekannten Code, bleibt die Rechnung unverändert. Dann fehlt beim Material etwas: der Barcode oder das Verkaufsprodukt der Kassa. Beides stellt die Leitung im Lager ein: [Mit dem Handscanner arbeiten](hilfe:lager#scanner).

## Menge ändern {#menge}

Jede Artikelzeile der Rechnung hat die Knöpfe **−** und **+**. Dazwischen steht die Menge.

- **+** erhöht die Menge, **−** senkt sie. Bei Menge 1 ist **−** gesperrt. Zum Entfernen dient das Kreuz am Zeilenende.
- Die Menge geht von 1 bis 999.
- Ein Klick oder Scan auf denselben, unveränderten Artikel wirkt wie **+**. Das gilt auch für „Passt dazu“.
- Die zuletzt geänderte Zeile ist hervorgehoben. In der Liste der Artikel steht die Menge der Rechnung als „2 ×“ am Artikel.

![Rechnung mit Menge 2 und hervorgehobener Zeile, Artikel mit „2 ×“](images/app/kassa-artikel-tasten.png)

Die Knöpfe sind gesperrt, wenn die Zeile nicht zusammenpasst. Der Tooltip nennt den Grund:

- Die Zeile hat einen Rabatt von Hand.
- Die Zeile ist schon ganz oder teilweise bezahlt.

In diesen Fällen legt ein weiterer Klick auf den Artikel eine neue Zeile an. Dieselben Regeln gelten im Ersatzbeleg ohne Verbindung zum Server.

Ein Kundenrabatt des Gastes zählt nicht als Rabatt von Hand. Die Kassa rechnet ihn bei jeder Mengenänderung neu. Schon offene Rechnungen ändern sich nicht, wenn sich der Rabatt in der Kundenkartei ändert.

## Mit der Tastatur {#tastatur}

- **Strg+F** setzt den Cursor ins Suchfeld der Spalte. Ist die Spalte zu, klappt sie auf.
- **↓** springt vom Suchfeld in die Liste. **↓** und **↑** gehen durch Liste und Kacheln. **←** und **→** gehen bei den Kacheln zur Kachel davor und danach. Die Liste ist ein einziger Tab-Stopp.
- **Enter** setzt den Artikel auf die Rechnung. Die Auswahl bleibt stehen, so geht der nächste Klick auf denselben Artikel schnell.
- **Esc** geht eine Stufe zurück: erst die Suche leeren, dann die Gruppe verlassen.

## Zusammen mit einem Termin {#mit-termin}

Zuerst den Termin auf die Rechnung setzen, siehe [Termin kassieren](hilfe:kassa-termin-kassieren). Dann den Artikel anklicken. Der Artikel kommt auf dieselbe Rechnung. Gilt der [Kundenrabatt](hilfe:kunden-rabatt) des Gastes für Produkte, zieht die Kassa ihn auch hier ab.

## Vorschlag „Passt dazu“ {#passt-dazu}

Steht ein Termin auf der Rechnung, schlägt die Kassa unter der Rechnung Produkte vor. Die Produkte passen zur Behandlung und liegen am Verkaufsregal. Ein Beispiel: „Passt dazu: Massageöl Lavendel 100 ml“ mit Preis und Bestand.

**Dazugeben** setzt den Artikel auf die Rechnung. Das Bezahlen geht wie immer. Beim Bezahlen bucht das Lager den Artikel vom Verkaufsregal ab.

Welche Produkte passen, legt die Leitung bei der Behandlung fest: [Passt dazu](hilfe:behandlungen#passt-dazu).

![Vorschlag Passt dazu an der Kassa](images/app/kassa-passt-dazu.png)

## Artikel anlegen {#artikel-anlegen}

Die Leitung legt neue Artikel direkt an der Kassa an. Ohne das Recht auf den Katalog fehlt der Knopf.

1. In der Spalte „Artikel und Gutscheine“ unten **Artikel anlegen** wählen.
2. Die Felder ausfüllen und **Speichern** wählen. Der Artikel steht sofort in der Spalte.

Die Felder bedeuten:

- **Name**: so steht der Artikel in der Spalte und auf dem Beleg.
- **Warengruppe**: freiwillig. Sie ordnet den Artikel in der Übersicht ein.
- **Bruttopreis**: Preis mit Umsatzsteuer, größer als 0, höchstens zwei Nachkommastellen.
- **Steuersatz**: die Gruppe des Artikels. Den Prozentsatz bestimmt das Land der Kassa. Zur Wahl stehen nur Sätze, die es dort gibt.
- **Erlöskonto**: das Konto für den Umsatz. Vorgewählt ist 4100.

## Artikel bearbeiten {#artikel-bearbeiten}

Die Leitung ändert Artikel direkt an der Kassa. Ohne das Recht auf den Katalog fehlt der Knopf.

1. In der Spalte „Artikel und Gutscheine“ unten **Artikel bearbeiten** wählen.
2. Unter **Artikel** den Namen tippen oder aus der Liste wählen. Die Liste enthält auch Artikel, die nicht mehr verkauft werden.
3. **Name**, **Bruttopreis** oder **Steuersatz** ändern und **Speichern** wählen. Das **Erlöskonto** steht zur Ansicht da und lässt sich hier nicht ändern.

Die Änderung gilt für alles, was danach auf eine Rechnung kommt. Ausgestellte Belege bleiben, wie sie sind. Auch Zeilen auf offenen und geparkten Rechnungen behalten Name, Preis und Steuersatz. Ein weiterer Klick auf den geänderten Artikel legt dort eine neue Zeile an.

Ein Artikel wird nicht gelöscht. **Nicht mehr verkaufen** ankreuzen und speichern nimmt ihn aus der Spalte und der Suche. Zum Zurückholen den Artikel wieder unter **Artikel bearbeiten** wählen, das Häkchen entfernen und speichern.

## Ohne Verbindung zum Server {#offline}

Suche, Warengruppen und Hinzufügen gehen weiter, auch wenn die App den Server nicht erreicht. Der Katalog liegt dann im Vorrat der App. „Häufig verkauft“ und der Bestand zeigen den Stand vom letzten Laden.

## Gut zu wissen {#hinweise}

- Neue Artikel mit Preis und Steuersatz legt die Leitung hier an: [Artikel anlegen](#artikel-anlegen).
- Ein Gast kommt auf eine Rechnung für Laufkundschaft erst mit seinem Termin oder Eintritt. Dann gilt sein Kundenrabatt auch für die schon erfassten Positionen.
- Einen Gast ohne Termin oder Eintritt zuordnen geht in der Windows-App nicht.
- Einen Artikel zu oft angeklickt: **−** senkt die Menge, das Kreuz entfernt die Zeile.
- Siehe auch [Rabatt geben](hilfe:kassa-rabatt-geben).
