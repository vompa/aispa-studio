---
art: einstellung
bereich: Stammdaten
oberflaeche: verwaltung
rollen: inhaber, manager, leitung
seite: verwaltung
---
# Behandlungen

Hier stehen die Einstellungen zu den Behandlungen:

- was das Spa anbietet
- wie lange es dauert
- was es kostet
- was das Spa dafür braucht

Die Einstellungen stehen in der Windows-App unter „Verwaltung“ › „Behandlungen“. Alles zu einer Behandlung steht an dieser einen Stelle.

Links steht die Liste:

- Oben steht der Knopf **Neue Behandlung**.
- Darunter steht die Suche.
- Dann stehen die Behandlungen nach Kategorie.

Ein Klick auf eine Kategorie klappt sie ein und wieder aus. Rechts neben jeder Behandlung stehen Dauer und Preis, zum Beispiel „60 Min. · 115 €“. Wer eine Behandlung sucht, tippt einen Teil von Name oder Kategorie in die Suche. Über der Liste steht die Anzahl, mit Suche zum Beispiel „3 von 48 Behandlungen“.

Oben stehen vier Kacheln:

- der Preis
- die Dauer
- wie viele Personen die Behandlung geben dürfen
- in wie vielen Räumen die Behandlung stattfindet

Die Kacheln bleiben in jedem Bereich sichtbar. Ein Klick auf eine Kachel springt zur passenden Stelle. Eine neue Behandlung hat noch keine Kacheln. Im kleinen Fenster stehen sie als schmale Leiste da.

Darunter hat die Karte drei Bereiche:

- **Grunddaten und Preis**: Name und Kategorie, Dauer und Preis, Hinweis für Gäste, „Anamnese prüfen“ und „Passt dazu“ (Produkte, die zur Behandlung passen und die Kassa vorschlägt). Darunter steht eingeklappt die Gruppe **Weitere Angaben**. Die Anamnese ist der Gesundheitsfragebogen des Gastes.
- **Durchführung**: Hier steht, was vor und nach dem Termin geschieht, in Gruppen untereinander. Die Gruppen sind „Vor- und Nachbereitung“ (Minuten und Einwirkzeit), „Vorbereitungsschritte“, „Material je Termin“ und „Zum Termin bereitstellen“. „Material je Termin“ sehen nur Personen mit dem Recht auf Berichte mit Beträgen.
- **Qualifikationen und Räume**: Hier stehen „Nötige Qualifikationen“ mit „Wer kann das?“ daneben. Darunter stehen die Räume und Geräte je Standort.

Vorbereitung und Nachbereitung sind die Zeit vor und nach der Behandlung. In dieser Zeit sind Person und Raum gebunden.

In der Gruppe **Weitere Angaben** stehen:

- „Preis je Standort“ (nur bei mehreren Standorten)
- „Preise nach Wochentag und Uhrzeit“
- Ausfallgebühr
- Anzahlung

Die Gruppe ist von selbst offen, wenn die Behandlung dort schon einen Wert hat.

Eine neue Behandlung zeigt zuerst Grunddaten und Preis, Durchführung sowie Qualifikationen und Räume. In Durchführung steht nur „Vor- und Nachbereitung“. Material, Bereitstellung, „Passt dazu“, Vorbereitungsschritte und Preisregeln kommen nach dem Anlegen dazu.

Im Kopf der Karte stehen rechts neben dem Namen:

- **Speichern** und **Verwerfen**
- der Knopf **Verlauf**, siehe [Verlauf einer Behandlung](hilfe:behandlungen-verlauf)
- das Menü **⋯** mit **Nicht mehr anbieten …**

Inhaber, Manager und Standortleitung dürfen ändern. Eine Standortleitung ändert Räume, Geräte, Preise und Preisregeln nur an ihren eigenen Standorten. Einträge an anderen Standorten bleiben beim Speichern unverändert.

![Behandlungen in der Windows-App: Liste, Kacheln und Grunddaten](images/app/verwaltung-behandlungen.png)

In der Windows-App speichert **Speichern** im Kopf der Karte alles zur offenen Behandlung. Das gilt gemeinsam für alle Bereiche:

- **Strg+S** speichert wie der Knopf „Speichern“.
- **Verwerfen** holt den gespeicherten Stand zurück.
- Wählt jemand mit ungespeicherten Änderungen eine andere Behandlung, fragt AISPA Studio „Änderungen speichern?“. Das gilt auch beim Verlassen der Seite.
- Zur Wahl stehen „Speichern“, „Verwerfen“ und „Abbrechen“. „Abbrechen“ bleibt bei der Behandlung.
- Fehlt der Name oder der Preis, steht der Fehler am Feld. AISPA Studio speichert dann nichts.
- Aus dem Kalender führt „Behandlungszeiten bearbeiten …“ am Termin direkt in den Bereich „Durchführung“ der Behandlung. Der Weg endet bei der Gruppe „Vor- und Nachbereitung“.

Änderungen gelten für neue Buchungen. Gebuchte Termine behalten Zeiten und Preis.

## Grunddaten und Preis {#behandlung}

![Grunddaten und Preis einer Behandlung](images/app/verwaltung-behandlungen-grunddaten.png)

### Name {#name}

Hier steht der Name der Behandlung, zum Beispiel „Hot-Stone-Massage“. Pflichtfeld. Der Name erscheint im Kalender und im Kundenbereich.

### Dauer (min) {#dauer}

Hier steht, wie lange die Behandlung beim Gast dauert. Erlaubt sind 1 bis 600 Minuten. Der Standard ist 60. Der Termin im Kalender und im Kundenbereich hat genau diese Länge.

Die Behandlung muss ganz in der Öffnungszeit des Standorts liegen. Die Rezeption bucht mit **Trotzdem buchen** auch außerhalb. Ein nötiges Gerät ist genau in dieser Zeit belegt.

### Preis {#preis}

Hier steht der Grundpreis in der Währung des Standorts, inklusive Umsatzsteuer. Erlaubt ist ab 0, mit Komma oder Punkt und höchstens zwei Nachkommastellen, zum Beispiel „89,90“. Der Standard ist 0,00.

Ein Preis, der fehlt oder nicht gültig ist, bekommt beim Verlassen des Feldes einen Hinweis. **Speichern** markiert das Feld rot und nennt, was fehlt. **Speichern** speichert dann nichts.

- Der Grundpreis gilt, wenn weder ein Preis je Standort noch eine Preisregel passt.
- Der Termin übernimmt den Preis beim Buchen. Spätere Änderungen betreffen nur neue Buchungen.
- Gutscheine für eine Behandlung rechnen mit diesem Preis oder dem Preis je Standort. Die Vollkosten (alle Kosten einer Behandlung) rechnen ebenso. Preisregeln zählen dabei nicht.

### Kategorie {#kategorie}

Die Kategorie ist die Gruppe im Angebot, zum Beispiel „Massagen“ oder „Gesicht“. Sie ist ein freier Text mit höchstens 60 Zeichen. AISPA Studio schlägt bereits vergebene Kategorien zur Auswahl vor.

Gleich geschriebene Kategorien bilden eine Gruppe. Ist das Feld leer, steht die Behandlung unter „Ohne Kategorie“. Die Kategorie gliedert die Liste hier und das Angebot im Kundenbereich.

### Ausfallgebühr (% des Preises) {#ausfallgebuehr}

Hier steht eine eigene Ausfallgebühr nur für diese Behandlung, in Prozent des Terminpreises. Erlaubt sind 0 bis 100.

- Ist das Feld leer, zeigt es „Regel des Standorts“. Dann gilt die Ausfallgebühr aus der Online-Buchung des Standorts.
- Bei 0 gibt es nie eine Ausfallgebühr für diese Behandlung. Das gilt auch, wenn der Standort eine verlangt.
- Ein Wert über 0 gilt statt des Werts des Standorts. Ein Beispiel ist 100 für eine aufwendige Behandlung mit frischen Zutaten.
- Die Ausfallgebühr wirkt nur mit eingerichtetem Zahlungsanbieter. Ist am Standort „Ausfallgebühr nur von neuen Gästen verlangen“ gesetzt, gilt das auch für diese Behandlung.

### Anzahlung (% des Preises) {#anzahlung}

Hier steht eine eigene Anzahlung nur für diese Behandlung, in Prozent des Terminpreises. Erlaubt sind 0 bis 100. Der Wert 100 heißt Vorauszahlung.

- Ist das Feld leer, gilt die Anzahlung aus der Online-Buchung des Standorts. Bei 0 gibt es für diese Behandlung nie eine Anzahlung.
- Ein Wert über 0 gilt statt des Werts des Standorts. Ein Beispiel ist 100 für ein Ritual, das jemand vorbereiten muss.
- Beginnt der Termin schon in der Stornofrist, sagt die Buchung das vorher. Näheres steht unter [Anzahlung des Standorts](hilfe:standorte#anzahlung).
- Verlangt die Behandlung eine Anzahlung, braucht sie keine Karte für die Ausfallgebühr. Die Anzahlung wirkt nur mit eingerichtetem Zahlungsanbieter und aktiver Kassa am Standort.

### Hinweis für Gäste {#hinweis-fuer-gaeste}

Ein freier Text für Gäste, die diese Behandlung gebucht haben, zum Beispiel „Bitte 15 Minuten früher kommen, Badekleidung mitbringen“ oder „Bitte vorher keine Sonnencreme“. Er hat höchstens 300 Zeichen. Ist das Feld leer, erscheint kein Hinweis.

- Der Hinweis steht in der Bestätigungsmail der Online-Buchung.
- Er steht auch in der Erinnerungsmail und auf der Terminseite im Kundenbereich.
- In SMS und WhatsApp steht er nicht, damit die Nachricht kurz bleibt.
- Für Hinweise zu allen Behandlungen eines Standorts gibt es den „Hinweis für Gäste“ der Online-Buchung.

### Anamnese prüfen {#anamnese-pruefen}

Die Einstellung „Anamnese prüfen“ ist für Behandlungen, bei denen Angaben aus dem Anamnesebogen wichtig sind. Beispiele sind Hot Stone, Peeling oder Sauna-Ritual. Der Standard ist aus.

- Bucht die Rezeption diese Behandlung für einen Gast: Enthält sein letzter Bogen Angaben, zeigt das Seitenfenster **Neuer Termin** „Anamnese prüfen“. Angaben sind ein „Ja“ oder Text unter „Sonstiges“.
- Der Hinweis nennt nie, was im Bogen steht. Er sperrt die Buchung nicht. Den Bogen liest, wer ihn öffnet.
- Ohne Bogen oder ohne Angaben erscheint nichts.

### Steuersatz und Erlöskonto {#steuersatz-und-erloeskonto}

So verbucht die Kassa die Behandlung. Änderungen gelten für neue Rechnungen.

- **Steuersatz**: die Gruppe der Umsatzsteuer. Den Prozentsatz bestimmt das Land der Kassa. Zur Wahl stehen nur Sätze, die es in den Ländern aller Kassen gibt. Ein schon gespeicherter anderer Satz bleibt wählbar.
- **Erlöskonto**: das Konto für den Umsatz.

Ohne eigene Wahl gelten **Normalsatz** und das Konto 4000.

## Ablauf {#ablauf}

Hier steht alles, was vor und nach dem Termin geschieht:

- die Zeiten davor und danach
- die Schritte, die vor jedem Termin zu tun sind

„Speichern“ im Kopf der Karte speichert die Zeiten und die Schritte. Die Schritte haben keinen eigenen Speicherknopf. In der Windows-App steht das im Bereich „Durchführung“. Die Zeiten stehen in der Gruppe „Vor- und Nachbereitung“. Die Schritte stehen in der Gruppe „Vorbereitungsschritte“.

![Bereich Durchführung einer Behandlung](images/app/verwaltung-behandlungen-durchfuehrung.png)

### Vorbereitung (min) {#vorbereitung}

Hier steht die Zeit vor dem Termin, zum Beispiel zum Vorwärmen der Steine. In dieser Zeit sind die Person und der Raum schon gebunden. Erlaubt sind 0 bis 120 Minuten. Der Standard ist 5.

Die Person muss auch in dieser Zeit im Dienst und frei sein. Die Öffnungszeit gilt dafür nicht.

### Nachbereitung (min) {#nachbereitung}

Hier steht die Zeit nach dem Termin, zum Beispiel für Notizen oder Aufräumen. In dieser Zeit sind Person und Raum noch gebunden. Erlaubt sind 0 bis 120 Minuten. Der Standard ist 10.

Danach bleibt der Raum zusätzlich für die Raumpflege des Raums gesperrt, siehe „Standorte & Räume“.

Vorbereitung, Dauer und Nachbereitung zusammen ergeben die Personalzeit in den Vollkosten je Behandlung. Eine Einwirkzeit (siehe unten) zählt dabei nicht mit.

### Arbeit vor der Einwirkzeit (min) {#am-gast}

Dieses Feld gilt nur für Behandlungen mit Einwirkzeit, zum Beispiel Körperpackung oder Gesichtsmaske. Hier stehen die Minuten, die die Person am Gast arbeitet, bevor die Einwirkzeit beginnt. Ein Beispiel ist Auftragen oder Einpacken. Erlaubt sind 0 bis 120 Minuten. Der Standard ist 0 (keine Einwirkzeit).

- Mit Einwirkzeit muss hier mehr als 0 stehen. Ohne Minuten am Gast gibt es keine Einwirkzeit.
- „Arbeit vor der Einwirkzeit“ und „Einwirkzeit“ zusammen dürfen die **Dauer** nicht übersteigen.
- Der Rest der Dauer ist die Ausarbeitung danach, zum Beispiel mit Abnehmen und Pflegen. Sie darf 0 sein.
- Ein Beispiel: 60 Minuten Dauer, 20 am Gast und 20 Einwirkzeit. Dann sind es 20 Minuten Ausarbeitung.
- Wie bei allen Zeiten gilt die Einstellung für neue Buchungen. Gebuchte Termine behalten ihre Minuten.

### Einwirkzeit (min) {#einwirkzeit}

Hier steht die Zeit, in der der Gast allein im Raum liegt. Die Person ist in dieser Zeit frei. Ein Beispiel sind 20 Minuten Reismilch-Packung unter der Wärmefolie. Erlaubt sind 0 bis 120 Minuten. Der Standard ist 0 (keine Einwirkzeit).

- Die Person ist in dieser Zeit frei. Sie kann einen anderen Gast behandeln, ist am Ende der Einwirkzeit aber wieder da.
- Buchen und Zeitsuche zählen die Einwirkzeit als freie Zeit der Person. Dort darf die Person einen anderen Gast behandeln.
- Der **Raum** bleibt die ganze Zeit belegt. Ein nötiges Gerät ist wie bisher für die Dauer belegt.
- Im Kalender der Windows-App liegt in der Spalte der Person ein flaches Band „Einwirkzeit 20 Min. · frei“. Das Band hat feine Linien oben und unten.
- Liegt im Band ein zweiter Termin, teilt sich die Spalte in zwei Bahnen.
- In der Raumansicht gibt es kein Band, weil der Raum belegt ist.
- Die Vollkosten rechnen die Personalzeit ohne die Einwirkzeit. Die Raumzeit rechnen sie mit der Einwirkzeit.
- Die Pausenprüfung und die Lückenvorschläge zählen die Einwirkzeit nicht als frei. Sie rechnen mit der ganzen Bindung der Person.

### Vorbereitungsschritte {#vorbereitungsschritte}

Das Behandlungsrezept sagt, was vor jeder Behandlung dieser Art vorzubereiten ist. Aus diesen Schritten entsteht die Vorbereitungsliste auf jeder Behandlungskarte, zum Beispiel unter „Mein Tag“.

Inhaber, Manager und Standortleitung dürfen die Schritte ändern. Das ganze Team kann die Schritte auf den Karten sehen und abhaken. Die Gruppe erscheint bei einer gespeicherten Behandlung.

- „Schritt hinzufügen“ legt eine Zeile an.
- „Entfernen“ löscht die Zeile.
- „Speichern“ der Behandlung speichert die ganze Liste in der angezeigten Reihenfolge.

Die Schritte gelten an allen Standorten.

#### Schritt {#schritt}

Hier steht, was zu tun ist, zum Beispiel „Steine auf 55 °C aufheizen“. Pflichtfeld mit höchstens 300 Zeichen. Eine Behandlung hat höchstens 30 Schritte.

#### Minuten vorher {#minuten-vorher}

Hier steht, wie viele Minuten vor Beginn des Termins der Schritt fällig ist. Erlaubt sind 0 bis 240. Leer heißt: Der Schritt hat keine Uhrzeit.

- Die Karte zeigt dann „ab“ mit der Uhrzeit. Ein Beispiel: Bei 30 Minuten und einem Termin um 10:00 steht dort „ab 09:30“.

#### Material aus dem Lager {#schritt-material}

Hier steht nach Wunsch der Lagerartikel, den der Schritt braucht, zum Beispiel „Lavendelöl“. Der Artikel muss unter [Material](hilfe:behandlungen#material) oder bei „Zum Termin bereitstellen“ stehen. Die Menge je Termin kommt von dort, und auch die Abbuchung geschieht dort. Der Schritt bucht nichts.

Auf der Behandlungskarte steht das Material hinter dem Schritt, zum Beispiel „Öl bereitstellen (Lavendelöl, 3 ml)“. Steht der Artikel nicht beim Material, lehnt AISPA Studio ihn beim Speichern ab.

#### Abgehakte Schritte {#abgehakt}

Ein Schritt bleibt beim Speichern gleich, wenn Text, Minuten und Material gleich sind. Dann bleibt er auf den Karten abgehakt, auf denen er schon abgehakt war. Ein geänderter Schritt gilt als neu und ist überall wieder offen.

## Material {#material}

Hier steht, welches Material ein Termin dieser Behandlung verbraucht (die Rezeptur). In der Windows-App ist das die Gruppe „Material je Termin“ im Bereich „Durchführung“. Die Gruppe sehen nur Personen mit dem Recht auf Berichte mit Beträgen. Den Preis je Einheit sehen nur Personen mit dem Recht für den Standort.

Die Gruppe erscheint bei einer gespeicherten Behandlung. „Speichern“ der Behandlung speichert die Gruppe. Die Vollkosten auf der Seite „Kosten“ rechnen damit.

- „Material hinzufügen“ legt eine Zeile an.
- „Entfernen“ löscht die Zeile.
- „Speichern“ ersetzt die ganze bisherige Liste.

Höchstens 50 Zeilen.

### Aus dem Lager {#aus-dem-lager}

Gibt es im Lager aktives Material, ist es hier wählbar. Dann kommen Bezeichnung, Einheit und Preis je Einheit aus dem Lager. Nur die **Menge** trägt jemand ein.

- Die Vollkosten rechnen immer mit dem aktuellen Einkaufspreis aus dem Lager.
- Jede Behandlung, die jemand auf „Erledigt“ setzt, bucht diese Menge am Standort des Termins ab. Nimmt jemand den Status wieder zurück, bucht AISPA Studio die Menge zurück.
- Das Lager zeigt die Mengen der gebuchten Termine der nächsten 14 Tage als „Verbrauch geplant“. Der Bestellvorschlag rechnet die Termine bis zur Lieferung ein.
- Die Menge muss größer als 0 sein, mit höchstens drei Nachkommastellen.

### Frei erfasst {#frei-erfasst}

Wer „frei erfasst“ wählt, trägt selbst ein:

- **Material**: die Bezeichnung, zum Beispiel „Massageöl“. Pflichtfeld mit höchstens 200 Zeichen.
- **Einheit**: zum Beispiel ml oder Stück. Pflichtfeld mit höchstens 20 Zeichen.
- **Preis je Einheit**: Einkaufspreis netto, nicht negativ.
- **Menge**: Verbrauch je Termin, größer als 0.

Frei erfasstes Material zählt nur für die Vollkosten. Es bucht nichts im Lager ab.

## Zum Termin bereitstellen {#zum-termin-bereitstellen}

Hier stehen Getränke, Früchteteller und Extras, die zu jedem Termin dieser Behandlung gehören. In der Windows-App ist das die Gruppe „Zum Termin bereitstellen“ im Bereich „Durchführung“. Die Gruppe erscheint bei einer gespeicherten Behandlung. Sie gilt an allen Standorten.

Je Termin entsteht daraus ein Eintrag mit Uhrzeit. Das Team hakt den Eintrag ab. Der Tagesstart zählt die Summen des Tages, zum Beispiel „6 × Früchteteller“. „Speichern“ der Behandlung speichert immer die ganze Liste mit höchstens 20 Einträgen.

### Bezeichnung {#extra-bezeichnung}

Hier steht, was zum Termin bereitsteht, zum Beispiel „Früchteteller“ oder „Tee“. Pflichtfeld mit höchstens 200 Zeichen. Der Tagesstart zählt gleich geschriebene Bezeichnungen verschiedener Behandlungen zusammen.

### Zeitpunkt {#extra-zeitpunkt}

Hier steht, wann es bereitstehen soll. Zur Wahl stehen drei Möglichkeiten:

- **Bei Ankunft**: Beginn des Termins.
- **Minuten vor Ende**: dann die Minuten angeben, 0 bis 240.
- **Nach der Behandlung**: Ende des Termins.

### Lagerartikel und Menge je Termin {#extra-lager}

Kein Pflichtfeld. Jede abgeschlossene Behandlung bucht die Menge im Lager ab. Das gilt mit einem Lagerartikel und einer Menge je Termin.

- Die Abbuchung geschieht zusammen mit dem [Material](hilfe:behandlungen#material) der Behandlung. Beides ergibt eine einzige Abbuchung.
- Ohne Lagerartikel gibt es keine Menge.
- Das Abhaken am Termin bucht nichts.
- Die Bedarfsprüfung des Lagers rechnet die Mengen mit.

## Passt dazu {#passt-dazu}

Hier stehen Produkte aus der Kassa, die zu dieser Behandlung passen. Ein Beispiel ist das Massageöl zur Hot-Stone-Massage. In der Windows-App steht die Gruppe „Passt dazu“ im Bereich „Grunddaten und Preis“. Die Gruppe erscheint bei einer gespeicherten Behandlung.

Einen Artikel auswählen und auf **Artikel hinzufügen** klicken. Höchstens 5 Artikel, jeder einmal. Die Reihenfolge der Liste ist die Reihenfolge der Vorschläge. „Speichern“ der Behandlung speichert die Gruppe mit.

Nach dem Abschließen des Termins schlagen Terminfenster und Kassa diese Artikel vor. Terminfenster und Kassa schlagen nur Artikel vor, die am Verkaufsregal des Standorts liegen. Gibt es kein Verkaufsregal, zählt das Hauptlager, wie beim Abbuchen an der Kassa. Einen Artikel ohne Material im Lager schlagen Terminfenster und Kassa nie vor. Der Grund ist, dass sein Bestand unbekannt ist. Eine Provision auf den Verkauf gibt es nicht.

Inhaber, Manager und Standortleitung dürfen ändern.

![Passt dazu im Bereich Grunddaten und Preis einer Behandlung](images/app/verwaltung-behandlungen-verkauf.png)

## Nötige Qualifikationen {#noetige-qualifikationen}

Ein Häkchen setzen bei allen Qualifikationen, die eine Person für diese Behandlung braucht. Buchbar ist nur eine Person, die alle gewählten Qualifikationen hat. Ohne Häkchen kann jede Person im Dienst die Behandlung geben.

Die Qualifikationen selbst unter „Verwaltung“ › „Team“, Bereich „Profil“, Abschnitt „Qualifikationen“ anlegen. Unter „Team“ die Qualifikationen den Personen geben.

In der Windows-App fragt das erste „Speichern“ ohne Häkchen nach. Über den Qualifikationen steht dann der Hinweis „Keine Qualifikation gewählt: Jede Person im Team kann diese Behandlung übernehmen.“ mit dem Knopf **Trotzdem speichern**. **Trotzdem speichern** speichert ohne Qualifikation, ein zweites „Speichern“ ebenso. Ein Beispiel ist ein Fußbad, das alle geben dürfen.

### Wer kann das? {#wer-kann-das}

In der Windows-App stehen unter den Qualifikationen die Personen, die alle gewählten Qualifikationen haben. Ein Klick auf einen Namen öffnet die Person im Bereich „Team“. Dort die Qualifikationen der Person ändern.

Steht unter den Qualifikationen „Niemand im Team hat alle gewählten Qualifikationen.“, ist die Behandlung nicht buchbar. Das gilt, bis jemand alle gewählten Qualifikationen bekommt.

## Räume und Geräte je Standort {#raeume-und-geraete}

Je Standort gibt es einen Kasten mit dem Namen des Standorts.

- **Geeignete Räume**: Hier steht, in welchen Räumen die Behandlung stattfinden kann. Beim Buchen belegt AISPA Studio einen davon, der zu dieser Zeit frei ist. Bereiche wie Sauna oder Ruheraum sind hier nicht wählbar.
- Bei **Geeignete Räume** muss mindestens ein Raum gewählt sein. Sonst ist Speichern nicht möglich.
- **Braucht eines dieser Geräte**: Dieses Feld erscheint nur, wenn der Standort Geräte hat. Sind Geräte angehakt, braucht die Behandlung eines davon. Es muss während der Behandlung frei sein. Ohne Häkchen bei den Geräten braucht die Behandlung kein Gerät.

Die Behandlung gibt es an allen Standorten, an denen ein geeigneter Raum gewählt ist. Online buchbar ist sie dort zusätzlich nur mit einer Bedingung: Mindestens eine Person mit Wochenarbeitszeit an diesem Standort hat alle nötigen Qualifikationen.

## Preis je Standort {#preis-je-standort}

Der Preis je Standort steht im Bereich „Grunddaten und Preis“ unter „Weitere Angaben“. Er erscheint nur bei mehr als einem Standort. Je Standort kann ein abweichender Preis stehen, zum Beispiel höher in der Innenstadt. Erlaubt ist ab 0, mit höchstens zwei Nachkommastellen.

- Ist das Feld leer, gilt der Grundpreis. AISPA Studio speichert einen Preis gleich dem Grundpreis nicht als Abweichung.
- Gebuchte Termine behalten ihren Preis.

## Preise nach Wochentag und Uhrzeit {#preise-nach-zeit}

Die Preise nach Wochentag und Uhrzeit stehen im Bereich „Grunddaten und Preis“ unter „Weitere Angaben“. Das gilt, sobald die Behandlung angelegt ist. Hier sind Preise für bestimmte Zeiten möglich. Das kann günstiger am Vormittag oder teurer am Wochenende sein. Eine Behandlung hat höchstens 20 Regeln.

Wichtig: „Speichern“ der Behandlung speichert die Preisregeln mit. Einen eigenen Knopf gibt es nicht.

So bestimmt AISPA Studio den Preis eines Termins:

1. Maßgeblich ist der Beginn des Termins in der Ortszeit des Standorts.
2. Zuerst gelten passende Regeln dieses Standorts, dann passende Regeln für „Alle Standorte“.
   Beides gilt jeweils in der Reihenfolge der Liste. Die erste passende Regel gilt.
3. Passt keine Regel, gilt der Preis je Standort oder der Grundpreis.

Im Kundenbereich steht ein abweichender Preis neben der Uhrzeit. Ein Satz darüber nennt den Preis, der sonst gilt. Ein gebuchter Termin behält seinen Preis, auch wenn jemand ihn später verschiebt.

„Preisregel hinzufügen“ fügt eine Regel mit dem Grundpreis hinzu. Sie gilt für Montag bis Freitag, 09:00 bis 12:00 Uhr. „Entfernen“ löscht eine Regel. Das gilt erst mit „Speichern“.

### Bezeichnung {#preisregel-bezeichnung}

Hier steht der Name der Regel, zum Beispiel „Vormittag“ oder „Wochenende“. Pflichtfeld mit höchstens 100 Zeichen.

### Von und Bis {#preisregel-zeit}

Die Regel gilt für Termine, die ab „Von“ und vor „Bis“ beginnen. Ein Termin, der genau zur Bis-Zeit beginnt, fällt nicht mehr darunter. „Von“ muss vor „Bis“ liegen.

### Preis {#preisregel-preis}

Hier steht der Preis für Termine, auf die die Regel passt. Erlaubt ist ab 0 und unter 100.000, mit Komma oder Punkt und höchstens zwei Nachkommastellen.

Ein Preis, der fehlt oder nicht gültig ist, bekommt beim Verlassen des Feldes einen Hinweis. **Speichern** markiert das Feld rot und nennt, was fehlt. **Speichern** speichert dann nichts.

### Standort {#preisregel-standort}

Das Feld erscheint nur bei mehr als einem Standort. Zur Wahl stehen „Alle Standorte“ (Standard) oder ein bestimmter Standort. Regeln eines Standorts gehen Regeln für alle Standorte vor.

### Wochentage {#preisregel-wochentage}

Hier stehen die Kästchen Mo bis So. Mindestens ein Tag muss gewählt sein.

## Nicht mehr anbieten {#nicht-mehr-anbieten}

Nicht mehr anbieten nimmt die Behandlung aus dem Angebot. Die Behandlung ist dann nicht mehr neu buchbar und verschwindet aus dem Kundenbereich. Bereits gebuchte Termine bleiben bestehen. In der Windows-App steht **Nicht mehr anbieten …** im Menü **⋯** im Kopf der Karte. Es fragt vorher nach.

Eine nicht mehr angebotene Behandlung verschwindet aus der Liste. Der Schalter **Nicht mehr angebotene zeigen** unter der Liste zeigt sie wieder, ausgegraut und mit dem Vermerk „Nicht angeboten“. Die Karte zeigt die Behandlung nur zum Ansehen. Ändern ist dort nicht möglich.

**Wieder anbieten** im Kopf der Karte holt die Behandlung zurück. Der Verlauf zeigt, wer sie wann herausgenommen hat.

## Verlauf {#verlauf}

Der Knopf **Verlauf** im Kopf einer bestehenden Behandlung öffnet rechts eine Seitenleiste. Die Seitenleiste zeigt, wer die Behandlung und ihre Preise wann geändert hat. Mehr dazu: [Verlauf einer Behandlung](hilfe:behandlungen-verlauf).
