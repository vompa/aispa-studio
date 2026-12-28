---
art: seite
bereich: Kalender
oberflaeche: windows-app
rollen: rezeption, therapeut, leitung, inhaber, manager
seite: kalender
stichwoerter: Geburtstag, Geschenk-Symbol, Geburtstag heute, Kalender, Tageskalender, Terminkalender, Terminbuch, Tagesansicht, Planer, Übersicht, Termine, Spalten, Team, Räume, Tagesüberblick, Auslastung, als Nächstes, calendar, schedule, appointment book, day view
---
# Kalender

Der Kalender zeigt einen Tag an einem Standort: je Person eine Spalte (oder je Raum), darin die Termine mit Uhrzeit, Gast und Behandlung. Der Kalender dient zum Buchen, Verschieben, Einchecken und Übergeben an die Kassa.

![Kalender mit geöffnetem Termin](images/app/kalender.png)

## Wer die Seite sieht {#wer}

- Alle Rollen mit Kalender sehen den ganzen Tag des Standorts, auch Therapeut:innen. Das Backoffice hat keinen Kalender.
- Das Recht zu buchen haben Rezeption, Standortleitung, Manager und Inhaber. Nur mit diesem Recht gibt es Buchen, Verschieben, Stornieren, Pausen, Sperrzeiten und Notizen. Ohne dieses Recht fehlen **Termin**, die Einträge im Rechtsklick-Menü und die Tasten dafür.
- Therapeut:innen setzen den Status nur bei ihren eigenen Terminen (**Einchecken**, **Erledigt**, **Nicht erschienen**).
- **Umsatz laut Kalender** im Tagesüberblick sieht nur, wer „Berichte mit Beträgen“ sehen darf. Inhaber und Manager dürfen das immer. Standortleitung und Rezeption dürfen es nur mit dem Recht.
- Krank melden darf nur, wer den Standort verwaltet (Standortleitung, Manager, Inhaber).

## Kopfzeile {#kopfzeile}

Die Kopfzeile hat **zwei Zeilen**, nie eine dritte. Alle Knöpfe außer **Termin** haben dieselbe Form: eine Kapsel mit Symbol und Text (ein **Chip**). Zustände zeigen nur die weiche Fläche: blaugrün für „eingeschaltet“, orange für Warnungen, rot für Fehler.

### Zeile 1 {#zeile-1}

- Ganz links **Heute**, Pfeil links (**Vortag**) und Pfeil rechts (**Nächster Tag**). Diese Knöpfe stehen immer an derselben Stelle, auch wenn der Tagestitel daneben wechselt.
- **Tag und Datum** stehen danach (zuerst „Heute“ oder der Wochentag, darunter das Datum).
- Bei mehreren Standorten steht der Name dahinter. Bei Platzmangel kürzt der Kalender den Namen. Der volle Name steht im Hinweis beim Daraufzeigen.
- Ein Klick auf **Tag und Datum** öffnet den Datumswähler. Gibt es mehrere Standorte, steht darüber **Standort** zur Auswahl.
- Ohne Verbindung steht darunter „Ohne Verbindung · Stand …“.
- Rechts stehen das Suchfeld **Suchen (Strg+F)** und der Pfeilkreis **Aktualisieren (F5)**. Dazu kommen der Chip **Meldungen**, **Freie Zeit suchen** und **Termin**. Zum Suchfeld siehe [Termin finden](hilfe:kalender-termin-finden).
- Ist das Fenster schmal, bleibt der Kopf zweizeilig und kein Knopf fällt weg. **Heute** ist schmaler. Die Suche zeigt nur die Lupe und wird beim Klicken breiter. Unter dem Titel steht das Datum kurz, zum Beispiel „Mo. 19.10.“. Der volle Text steht im Hinweis.
- **Termin** ist ein normaler Knopf und öffnet sofort **Neuer Termin**. Der Pfeil daneben öffnet ein Menü mit **Freie Zeit suchen**, **Termin** und **Wunsch eintippen (KI)**. Durch einen Trenner abgesetzt folgen **Paar oder Spa-Tag**, **Sauna-Eintritt**, **Warteliste ansehen**, **Lücken schließen** und **Tagesnotiz**.
- **Freie Zeit suchen** ist der Knopf direkt vor **Termin**. Das Symbol zeigt einen Kalender mit Lupe, die Taste ist Strg+N. Der Knopf öffnet die [Suche nach freier Zeit](hilfe:kalender-freie-zeit-suchen).

### Zeile 2 {#zeile-2}

- **Team** (Symbol Personen) schaltet auf Spalten je Person um. **Räume** (Symbol Tür) schaltet auf Spalten je Raum um. Zur Raumansicht siehe [Raumansicht](hilfe:kalender-raumansicht).
- Es sind zwei Chips nebeneinander. Der gewählte Chip hat einen blaugrünen Hintergrund und ist fett.
- **Jetzt** steht nur am heutigen Tag und öffnet die [Leiste „Jetzt“](hilfe:seite-kalender#jetzt).
- **Tagesüberblick** (nur an anderen Tagen, Chip zum Beispiel mit „17 Termine · 2 da · 1 offen“) öffnet die Zahlen **Termine**, **Eingecheckt**, **Noch erwartet** und **Auslastung Team**.
- Sobald Gäste über den Link zusagen, kommt **Noch nicht zugesagt** dazu. Bei begonnenen, nicht eingecheckten Terminen kommt **Überfällig** dazu. **Überfällig** ist orange und steht nur, wenn es solche Termine gibt.
- Der Tagesüberblick zeigt außerdem **Als Nächstes** mit den nächsten Gästen.
- Hat ein Gast mit Termin am Tag Geburtstag, steht über **Als Nächstes** die Zeile „Geburtstag heute: Brigitte Müller (10:30)“ ([Geburtstag](hilfe:seite-kalender#geburtstag)).
- Ein Klick auf eine Zahl hebt die passenden Termine im Kalender hervor. Ein Klick auf **Auslastung Team** öffnet [Freie Zeit suchen](hilfe:kalender-freie-zeit-suchen).
- Der Bereichs-Chip, zum Beispiel „Sauna 10 / 12“, steht nur an Standorten mit Sauna oder Ruheraum. Er öffnet [Sauna und Ruheraum](hilfe:kalender-sauna-eintritt).
- **Warteliste** mit Anzahl steht nur, wenn jemand wartet. Der Chip ist orange und öffnet die [Warteliste](hilfe:kalender-warteliste).
- **Storniert** mit Anzahl steht nur, wenn am angezeigten Tag Termine storniert sind. Im schmalen Fenster steht nur die Zahl. Der Chip öffnet die Seite [Verlauf](hilfe:seite-verlauf) für diesen Tag mit dem Filter „Stornos“. Der Verlauf zeigt die Stornos der Termine dieses Tages, auch an einem künftigen Tag.
- Das Etikett **Lena Huber · 7 Tage** mit **Filter aufheben** erscheint nur in der [7-Tage-Ansicht](hilfe:kalender-sieben-tage).
- **Tag einpassen** erscheint, sobald der Kalender gezoomt ist. Der Knopf zeigt den ganzen Tag wieder auf einmal, ohne Scrollen. Zoomen geht mit Strg + Mausrad oder Strg + / −.
- Rechts auf derselben Linie steht **Ganzes Team**, nur in der Teamansicht. Der Chip zeigt zusätzlich Mitarbeitende ohne Dienst an diesem Standort.
- Nach dem Klick heißt der Chip **Nur im Dienst** und hat einen farbigen Hintergrund.
- Gibt es an diesem Tag keine Mitarbeitenden ohne Dienst, erscheint der Chip nicht. In der Raumansicht steht rechts nichts. Siehe [Alle Mitarbeitenden](hilfe:seite-kalender#alle-mitarbeitende). Jeder Arbeitsplatz merkt sich die Einstellung für sich.

**Wird es schmal**, zeigen die Chips nur Symbol und Zahl („24“, „10 / 12“, „4“). Schmal heißt: Der Kalender ist weniger als 1100 Pixel breit, zum Beispiel mit geöffneter Seitenleiste. Der Text steht im Hinweis beim Daraufzeigen. Reicht auch das nicht, scrollt die zweite Zeile waagrecht. Es bricht nie etwas in eine dritte Zeile um.

![Nur die noch erwarteten Gäste hervorgehoben](images/app/kalender-noch-erwartet.png)

## Leiste „Jetzt“ {#jetzt}

Die Leiste zeigt rechts, was gerade im Haus läuft. Es gibt sie nur für den heutigen Tag. Der Knopf **Jetzt** in Zeile 2 und die Taste **J** öffnen und schließen sie. Der Knopf zählt, wer in Behandlung ist, wer wartet und wer überfällig ist.

Heute ersetzt der Knopf den Zähler mit dem Tagesüberblick. An anderen Tagen bleibt der Zähler.

- **Überfällig**: Ein gebuchter Gast ist nicht da. Oder eine Behandlung ist über der Zeit. Oder ein eingecheckter Gast wartet über den Termin hinaus. Die Terminkarte zeigt dasselbe in Orange.
- **In Behandlung**: Wer zuerst frei wird, steht oben. Jeder Eintrag nennt Gast, Behandlung, Person, Raum und Ende.
- **Läuft** heißt: Die Person hat in der Handy-App „begonnen“ gemeldet. Die Zeit zählt ab diesem Beginn. Bei spätem Beginn steht „bis ca.“.
- **Laut Plan** heißt: Der Gast ist eingecheckt und die Zeit läuft. Ein Beginn ist nicht gemeldet.
- **Einwirkzeit** heißt: Die Person ist frei, der Raum bleibt belegt. Das Band im Kalender zeigt die Einwirkzeit nach Plan. Bei spätem Beginn weicht die Leiste davon ab.
- **Wartet eingecheckt** zeigt, wer schon da ist.
- **Kommt in 45 Min.** und **Räume** sind zugeklappt. Unter **Später** öffnet ein Klick den Termin.
- **Tag** enthält die Zahlen **Termine**, **Eingecheckt**, **Noch erwartet** und **Auslastung Team**. Dort stehen auch die Ferien, der Geburtstag und der Umsatz. Ein Klick auf eine Zahl hebt die Termine hervor.

Ein Klick auf einen Eintrag öffnet den Termin. **Einchecken** steht nur mit dem Recht, den Termin zu ändern. Ein Filter auf Gast, Person oder Raum gilt auch hier. Die Leiste zeigt dann nur die passenden Termine von heute. Oben steht dann „Gefiltert auf“. Die Zahlen darunter gelten für die angezeigten 7 Tage.

Die Leiste rechnet jede Minute neu, auch ohne Verbindung aus dem zuletzt geladenen Stand.

## Meldungen und Notizen {#tagesleiste}

![Kopfzeile mit dem Knopf Meldungen und dem Notiz-Punkt](images/app/kalender-meldungen.png)

Über den Spalten gibt es keine gelben oder roten Bänder mehr. Was Aufmerksamkeit braucht, steht in der Seitenleiste **Meldungen**:

- Der Chip **Meldungen** steht in der ersten Zeile der Kopfzeile links neben **Termin**. Er zeigt die Zahl der offenen Meldungen („Meldungen 2“). Er ist orange bei Warnungen, rot bei Fehlern, sonst wie die anderen Chips.
- Gibt es Tagesnotizen, trägt der Chip daneben einen kleinen Notiz-Punkt. Die Zahl zählt nur Meldungen.
- Ein Klick oder die Taste **M** öffnet die Seitenleiste.
- Im Kopf einer Person oder eines Raums steht höchstens ein kleines Symbol: ein Dreieck bei Warnungen, ein Kreis bei Fehlern. Der Hinweis dazu sagt kurz, worum es geht. Ein Klick öffnet die Meldungen nur für diese Spalte.
- Bei einer Krankmeldung steht „Umbuchen (3)“ weiter im Spaltenkopf.
- **Notizen heute**: Die Tagesnotizen stehen ganz oben in der Seitenleiste **Meldungen**. Jede Notiz hat ein Kästchen zum Abhaken. Für eine neue Notiz gibt es **+ Notiz** und die Taste **.**.
- Die Spalten mit **Alle Mitarbeitenden** zeigen, wer heute nicht da ist. Mehr unter [Pausen, Sperrzeiten und Notizen](hilfe:kalender-pausen-und-notizen).

Gruppen, Karten, **Ausblenden**, die Detailansicht und **Was tun?** beschreibt [Meldungen](hilfe:kalender-meldungen). Tagesstart und Raumpflege stehen unter [Betrieb im Kalender](hilfe:kalender-betrieb).

Unten im Kalender bestätigt eine kurze Meldung, was eben geschehen ist („Termin verschoben auf …“). Sie hat eine Zeile und verschwindet nach fünf Sekunden. **Rückgängig** nimmt eine Verschiebung zurück. Dann bleibt die Meldung acht Sekunden. Fehler bleiben stehen, bis sie geschlossen sind.

## Spalten und Termine {#spalten}

### Spaltenkopf {#spaltenkopf}

- Der Spaltenkopf hat bei Personen und Räumen genau **zwei Zeilen**. Oben steht der Name. Ein zu langer Name endet mit „…“. Der volle Name steht im Hinweis.
- Darunter steht bei Personen die Dienstzeit. Bei Abwesenden steht dort zum Beispiel „krank gemeldet“ oder „Urlaub bis 23.10.“ Bei Räumen steht dort „Raumpflege 10 Min. · 13 Behandlungen“.
- Bei Krankmeldung steht in der zweiten Zeile stattdessen „Umbuchen (3)“.
- Ein Paarraum trägt das Symbol zweier Personen statt der Tür. Ein Etikett gibt es nicht.
- Rechts im Kopf steht höchstens ein Warn-Symbol (Dreieck oder Kreis). Ein Klick auf den Kopf zeigt die Termine der Person [über sieben Tage](hilfe:kalender-sieben-tage).
- **Hinweis am Kopf:** Bleibt die Maus kurz auf dem Kopf, erscheint ein Hinweis. Er hat höchstens fünf kurze Zeilen mit je einem Symbol.
- Bei Räumen steht dort die Art („Einzelraum“, „Paarraum · 2 Plätze“) und die Raumpflege. Dazu kommen die Zahl der Termine heute und die Warnung.
- Bei Personen steht dort die Dienstzeit. Bei Dienst an einem anderen Standort steht dort auch der Ort. Die Sprachen stehen nur, wenn sie eingetragen sind. Dazu kommt die Warnung.
- Die letzte Zeile sagt, was ein Klick tut. Eine Aufzählung der Behandlungen gibt es dort nicht. Die Aufzählung steht in den [Raum-Infos](hilfe:kalender-raumansicht#raum-infos).
- Außerhalb der Dienstzeit oder Öffnungszeit ist die Spalte schraffiert. Mitarbeitende ohne Dienst zeigt der Kalender nur mit [Ganzes Team](hilfe:seite-kalender#alle-mitarbeitende).
- Die rote Linie mit Uhrzeit zeigt am heutigen Tag, wie spät es ist.

### Termine in der Spalte {#termin-in-spalte}

Ein Termin zeigt Gast, Uhrzeit und Behandlung. In der dritten Zeile steht zuerst, was zu tun ist:

- „überfällig 10 Min.“
- „Umbuchen“, vor der Uhrzeit und nie gekürzt
- der Status, wenn er nicht mehr „gebucht“ ist (zum Beispiel „Eingecheckt“)
- „kommt 10:15“
- „✓ zugesagt“, „Vorgemerkt“ oder „vorgemerkt“

Danach steht die Uhrzeit. Schmale Termine kürzen die Zeile von hinten, das Wichtige bleibt lesbar. Begonnene, aber nicht eingecheckte Termine sind orange. Die Fläche des Termins zeigt den Status. Der Rand links hat die [Farbe der Person](hilfe:team#farbe), die behandelt. Klein geschrieben heißt „vorgemerkt“: ohne Verbindung eingetragen. AISPA Studio hat es noch nicht bestätigt. Groß geschrieben heißt „Vorgemerkt“: Die Zeit ist für die Anfrage eines Gastes reserviert. Die Anfrage steht im Posteingang.

Diese Kennzeichen stehen am Termin:

- **!** Hinweis aus der Kundenkarte oder mehrmals nicht erschienen
- **N** Erstbesuch
- **★** Stammgast ab drei Besuchen in zwölf Monaten

Aus den [Kennzeichen der Kundenkarte](hilfe:kunden-kennzeichen) kommen drei weitere:

- **+10** braucht mehr Zeit
- **L** Leitung informieren
- **STOP** nicht mehr buchen

Ein Sprachkürzel wie **IT** oder **EN** zeigt die [Sprache des Gastes](hilfe:sprachen-und-quelle). Es steht nur, wenn die Sprache nicht Deutsch ist.

- Hat nicht das Team gebucht, steht die Quelle in der dritten Zeile. Beispiele sind „Online“, „per Mail“ oder „Treatwell“. Treatwell ist ein Buchungsportal im Internet.
- Bei Treatwell-Terminen nennt die Infokarte auch die Zahlung („Vorab über Treatwell bezahlt: 35,00 €“ oder „Zahlt vor Ort“). Die Infokarte erscheint, wenn die Maus auf dem Termin steht.
- Solange es etwas zu tun gibt, nennt die Infokarte außerdem orange „In Treatwell noch annehmen“ oder „Zuordnung offen“. Siehe [Treatwell-Buchung im Posteingang](hilfe:anfragen-treatwell-buchung).
- Hinter dem Namen steht klein **♀** oder **♂**. Das gilt, wenn die [Anrede](hilfe:kunden-name-und-anrede#anrede) in der Kundenkarte Frau oder Herr ist.
- Das Zeichen hat in der Karte einen festen Platz vor den Kennzeichen. Es bleibt auch dann stehen, wenn der Kalender einen langen Namen kürzt. Der Name ist der [Rufname im Haus](hilfe:kunden-name-und-anrede#rufname), wenn einer eingetragen ist.
- Paar und Spa-Tag tragen ein farbiges Etikett, zum Beispiel „Paar mit Jakob Weiss“ oder „Spa-Tag 1/3“.

### Streifen und Einwirkzeit {#streifen-und-einwirkzeit}

- Streifen über und unter einem Termin zeigen Vor- und Nachbereitung. Vorbereitung und Nachbereitung sind die Zeit vor und nach der Behandlung. In dieser Zeit sind Person und Raum gebunden.
- In der Raumansicht kommt die Raumpflege dazu. Sie teilt sich mit der Nachbereitung einen Streifen.
- Die Streifen haben einen grauen Hintergrund mit Rand. Sie sind mindestens 6 Pixel hoch, auch wenn der Kalender klein gezoomt ist.
- Ab genügend Höhe steht der Text im Streifen („Vorb. 5 Min.“, „Nachb. 10 Min.“). Bei der Vorbereitung steht ab etwas mehr Höhe auch der Schritt („Vorb. 5 · Steine heizen“). Reicht der Platz nicht, zeigt der Hinweis den Text vollständig.
- Hat der Gast das Kennzeichen „Braucht mehr Zeit“, steht der Puffer (zusätzliche Zeit nach der Nachbereitung) getrennt dabei. Beispiel: „Nachb. 10 · Puffer 10 Min.“
- Im Terminfenster steht unter der Uhrzeit die gebundene Zeit („Gebunden 09:55–11:10 · Vorb. 5 · Nachb. 10 · Puffer 10 Min.“). Ohne Vor- und Nachbereitung steht dort „Keine Vor- und Nachbereitung“. Weichen Vorbereitung oder Nachbereitung von der Behandlung ab, steht „(geändert)“ dahinter.
- Ein Rechtsklick auf den Streifen bietet **Zeiten dieses Termins ändern …** und **Behandlungszeiten bearbeiten …**. **Zeiten dieses Termins ändern …** gilt nur für diesen Termin, siehe [Vor-/Nachbereitung je Termin ändern](hilfe:kalender-termin-verschieben#zeiten-je-termin). **Behandlungszeiten bearbeiten …** ändert die Behandlung.
- Der Raumpflege-Streifen hat drei Farben: Grau heißt offen, grün heißt erledigt, orange heißt überfällig. Er trägt kein Kästchen, nur Text und Farbe.
- Ein Klick auf den Raumpflege-Streifen hakt ab. Der Hinweis endet mit „Klick: Raumpflege abhaken“ oder „… zurücknehmen“, siehe [Betrieb im Kalender](hilfe:kalender-betrieb#raumpflege).
- Hat die Behandlung eine **Einwirkzeit**, liegt im Termin der Person ein flaches Band. Das gilt zum Beispiel für Packung oder Maske. Mehr dazu unter [Behandlungen](hilfe:behandlungen#einwirkzeit).
- Das Band zeigt „Einwirkzeit 20 Min. · frei“ in der Farbe der Vor- und Nachbereitung. Es hat feine Linien oben und unten. Ab dem Band liegt der Gast allein im Raum, und die Person ist frei.
- Der Text steht im Band nur, wenn er die Zeilen der Karte nicht überdeckt. Sonst nennt ihn die Infokarte.
- Liegt in der Einwirkzeit ein zweiter Termin derselben Person, hat die Spalte zwei Bahnen. Die Bahnen sind je halb so breit. Der später gebuchte Termin steht rechts.
- Anklicken und Ziehen geht bei beiden Terminen wie sonst.
- Die Bahnen gelten für alles, was sich zeitlich überschneidet. In einer Spalte steht nichts übereinander, sondern in Bahnen nebeneinander. Termine stehen immer links.
- Sperrzeiten, Pausen und Zettel neben einem Termin stehen in einer schmalen Bahn rechts. Die Bahn ist ein Drittel der Spalte breit, mindestens aber 72 Pixel. Der Termin bekommt den Rest.
- Ohne Überschneidung hat jedes Element die volle Breite. Auch den Zettel mit **Bis** zeichnet der Kalender so neben den Termin, siehe [Notiz an einer Uhrzeit](hilfe:kalender-pausen-und-notizen#notiz).

![Einwirkzeit im Termin und zweiter Termin in der zweiten Bahn](images/app/kalender-einwirkzeit.png)

- In der Raumansicht gibt es kein Band, weil der Raum belegt bleibt.
- Ein Klick in die Einwirkzeit öffnet kein neues Seitenfenster. In der Einwirkzeit buchen geht über [Freie Zeit suchen](hilfe:kalender-freie-zeit-suchen), das solche Zeiten findet.
- Pausen- und Lückenprüfung rechnen vorerst mit der ganzen Bindung der Person.

Wer kurz mit der Maus auf einem Termin bleibt, sieht eine Karte, siehe [Infokarte](hilfe:seite-kalender#hover-karte).

## Alle Mitarbeitenden {#alle-mitarbeitende}

![Alle Mitarbeitenden: Spalten ohne Dienst sind schraffiert und nennen den Grund](images/app/kalender-alle-mitarbeitende.png)

Normalerweise zeigt der Tag nur Mitarbeitende mit Dienst an diesem Standort. Der Chip **Ganzes Team** steht rechts in der zweiten Zeile der Kopfzeile. Er blendet zusätzlich alle aus dem Team des Standorts ein. Das sind alle, die an dem Tag nicht hier arbeiten. Den Chip gibt es nur, wenn es solche Personen gibt.

Die Spalten dieser Personen sind ganz schraffiert. Der Kopf nennt den Grund: „frei“, „Urlaub bis 23.10.“ oder „krank gemeldet“. Bei Dienst an einem anderen Standort steht der Grund in einer Zeile. Sie zeigt die Stecknadel, den Ort und die Uhrzeit („Salzburg · 10:00–18:00“). Ein weiterer Klick (**Nur im Dienst**) nimmt diese Spalten wieder weg.

- Wer in so eine Spalte buchen will, bekommt zuerst eine Frage. Oben erscheint „… hat an diesem Tag keinen Dienst hier. Trotzdem einen Termin eintragen?“ mit **Trotzdem buchen**. Erst danach geht **Neuer Termin** auf.
- Ohne Dienst lehnt die Belegungsprüfung den Termin zuerst ab und nennt den Grund. **Trotzdem buchen** im Fenster bucht ihn dann doch, siehe [Außerhalb der Öffnungszeit](hilfe:kalender-termin-buchen#ausserhalb).
- Die Spalten der übrigen Personen behalten beim Zuschalten ihre Breite. Die zusätzlichen Spalten haben dieselbe Breite. Der Kalender hat eine waagrechte Bildlaufleiste.
- Bei verdeckten Spalten stehen ganz rechts in der zweiten Zeile der Kopfzeile zwei Pfeilknöpfe. Sie zeigen die Zahl der verdeckten Spalten („+2“).
- Ein Klick blättert eine Fensterbreite zurück oder weiter. Der Hinweis nennt die Namen der Spalten.
- Der Chip gilt nur in der Teamansicht, nicht in der [Raumansicht](hilfe:kalender-raumansicht). Jeder Arbeitsplatz merkt sich die Einstellung für sich, auch nach dem Neustart.
- Die Spalten kommen aus dem Team des Standorts. Das sind Personen mit Arbeitszeit oder Dienstplan dort. Wer nie an diesem Standort eingeteilt war, erscheint nicht.

## Infokarte {#hover-karte}

![Infokarte eines Termins](images/app/kalender-hoverkarte-karte.png)

### Kopf der Karte {#infokarte-kopf}

Oben stehen drei Zeilen. Die Hauptangaben stehen in Grundschrift und **fett**:

- Die erste Zeile zeigt den Namen mit ♀/♂ und dem Etikett **Stammgast** oder **Erstbesuch**. Rechts steht der Status, wenn der Termin nicht mehr nur gebucht ist.
- Die zweite Zeile zeigt die **Behandlung**.
- Die dritte Zeile zeigt **Tag und Uhrzeit** und den **Raum**. Dazwischen stehen in Grundschrift Dauer und Person („Mo. 12.4. · 12:30–13:30 · 60 Min. · Elif Demir · Kosmetikkabine“). In der Raumansicht steht die Person fett.

Darunter steht **orange** alles, was Handeln verlangt:

- überfällig
- kommt später
- umbuchen
- verkürzt
- der Hinweis aus der Kundenkarte
- nicht erschienen, ab dem ersten Mal als „1× nicht erschienen“
- „Nicht mehr buchen“
- „Leitung informieren“
- feste Therapeut:in bei jemand anderem
- Wunsch Therapeutin/Therapeut abweichend
- Zuordnung offen
- in Treatwell annehmen

Die Zusage über den Link steht grün.

### Weitere Angaben {#infokarte-weitere}

- Seltene Angaben zum Termin stehen nur da, wenn es sie gibt: Buchung (Paar, Spa-Tag), Bereiche, Serie, Quelle, Paket, Zahlung.
- **Geburtstag**: „Geburtstag heute · 42“ am Tag selbst. Das Alter steht nur bei bekanntem Geburtsjahr. Drei Tage davor und danach steht dort „Geburtstag am 25.10.“ Beide Texte haben ein kleines Geschenk-Symbol, siehe [Geburtstag](hilfe:seite-kalender#geburtstag).
- **Kennzeichen** gibt es nur noch für die übrigen Zeichen mit Erklärung: **+10**, Sprache, Paket.
- **Gast**: Die Besuche stehen als „2 in 12 Monaten · zuletzt 19.10.2026“. Das gilt nur bei Gästen ohne Etikett Stammgast oder Erstbesuch. Das Etikett sagt es schon.
- Wünsche und Vorlieben des Gastes stehen je in einer Zeile. Zu lange Texte enden mit „…“. Der volle Text steht in der Kundenkarte.
- **Ablauf**: Er steht nur bei Einwirkzeit oder bei Zeiten, die von der Behandlung abweichen. Der übliche Ablauf steht in den Streifen im Kalender und im Terminfenster.
- Der Ablauf steht in einer Zeile: „Vorb. 5 · Nachb. 5 · Puffer 10 · Raumpflege 5 Min.“ Mit Einwirkzeit steht dort „Vorb. 5 · Hände 20 · Einwirken 20 · Ausarbeiten 20 · Nachb. 10 Min.“ Weichen die Zeiten dieses Termins von der Behandlung ab, steht „(geändert)“ dabei.
- Darunter steht der Vorbereitungshinweis der Behandlung. Zuletzt steht die Notiz zum Termin.
- Stornierte Termine stehen nicht mehr im Kalender.

## Geburtstag {#geburtstag}

Hat ein Gast am Tag des Termins Geburtstag, trägt der Eintrag ein kleines **Geschenk-Symbol**. Es steht rechts im Kopf, neben Stern und Hinweis. Das Symbol hat keinen Text. Der Hinweis darauf und der Bildschirmleser sagen „Geburtstag heute“. Das Symbol erscheint nur am Tag selbst und nur bei Gästen mit Geburtsdatum.

![Eintrag mit Geschenk-Symbol bei einem Gast, der heute Geburtstag hat](images/app/kalender-geburtstag.png)

- Die [Infokarte](hilfe:seite-kalender#hover-karte) und das Terminfenster nennen den Geburtstag in einer Zeile: „Geburtstag heute · 42“. Das Alter steht nur dort und nur, wenn das Geburtsjahr bekannt ist.
- Drei Tage davor und danach steht dort ein dezenter Hinweis „Geburtstag am 25.10.“ Am Eintrag steht dann nichts.
- Der **Tagesüberblick** nennt oberhalb von „Als Nächstes“ die Zeile „Geburtstag heute: Brigitte Müller (10:30)“. Mehrere Geburtstage stehen mit „ · “ getrennt da. Die Zeile steht nur, wenn es einen Geburtstag gibt.
- Wer am 29. Februar geboren ist, feiert in Jahren ohne Schalttag am 28. Februar. Der Kalender rechnet in der Zeitzone des Standorts.
- Der [KI-Assistent](hilfe:ki-assistent-fragen#betrieb) beantwortet „Wer hat heute Geburtstag?“ und „Wer hat diese Woche Geburtstag?“. Er nennt nur Gäste mit Termin im Zeitraum. Alter und nächsten Geburtstag zeigt die [Kundenkarte](hilfe:kunden-kundenkarte).

![Seitenfenster eines Termins mit der Zeile Geburtstag heute und dem Alter](images/app/termin-geburtstag.png)

## Maus {#maus}

- Ein Klick auf einen Termin öffnet ihn rechts im Seitenfenster. Die Pfeiltasten markieren Termine, ohne sie zu öffnen.
- Der markierte oder geöffnete Termin trägt einen kräftigen türkisen Rahmen. Die Fläche zeigt weiter den Status (zum Beispiel orange bei überfällig). Der Rand links zeigt die Farbe der Person, die behandelt.
- Ein Klick auf eine freie Stelle öffnet **Neuer Termin** zu dieser Viertelstunde. Die Viertelstunde unter dem Mauszeiger ist vorher hell markiert.
- Einen Termin ziehen verschiebt ihn. Der Beginn geht in 5-Minuten-Schritten.
- Darf die angemeldete Person einen Termin verschieben, ist der Mauszeiger darüber eine Hand. **Esc** während des Ziehens bricht ab.
- Rechtsklick auf Termin, freie Stelle, Pause, Notiz oder Spaltenkopf zeigt die passenden Schritte.
- Ein Klick auf eine freie Stelle öffnet rechts das Seitenfenster für neue Einträge. Eine Leiste oben wechselt zwischen Termin, Paar/Spa, Pause, Sperrzeit, Notiz und Sauna, siehe [Art wechseln](hilfe:kalender-pausen-und-notizen#art-wechseln). Bei kurzer freier Zeit ist **Pause** vorgewählt, siehe [Termin buchen](hilfe:kalender-termin-buchen#vorschlag).

## Seitenfenster {#seitenpanel}

Rechts öffnet sich je nach Schritt eine dieser Seiten:

- der geöffnete Termin
- **Neuer Termin**
- **Paar oder Spa-Tag**
- **Sauna und Ruheraum**
- **Warteliste**
- **Freie Zeit suchen**
- **Wunsch eintippen**
- **Sperrzeit**
- **Notiz**
- die **Meldungen**
- der Ausfall-Assistent
- **KI und Hilfe**

### Aufbau der Leisten {#leisten-aufbau}

- Alle Leisten sind gleich gebaut und mindestens 360 Pixel breit. Der Reiter **Kunde** ist breiter.
- Die Trennlinie am Rand ändert die Breite, siehe [Breite der Leisten](hilfe:seite-kalender#leisten-breite).
- Oben stehen fest Titel und Untertitel mit dem Kreuz rechts. Darunter hat der Inhalt eine eigene Bildlaufleiste.
- Das Kreuz schließt die Leiste, ebenso **Esc**.
- Es steht nie mehr als eine Leiste da. Öffnet sich eine neue Leiste, steht die vorige als **Reiter** am unteren Rand der Leiste. Mehr dazu steht weiter unten.
- Leisten zum Eingeben (Freie Zeit, Wunsch, Neuer Eintrag …) setzen den Fokus ins erste Feld. Beim Ansehen eines Termins bleibt der Fokus im Kalender, damit die Pfeiltasten weiter wirken. Der Fokus ist die Stelle, auf der die Tastatur gerade wirkt.
- Mit der Maus blendet eine Leiste in 200 Millisekunden ein, beim Schließen schneller. Bei Tastenkürzeln und bei abgeschalteten Windows-Animationen blendet sie ohne Bewegung ein.

### Breite der Leisten {#leisten-breite}

- Die Trennlinie am Rand der Leiste mit der Maus ziehen.
- Anderer Weg: Die Trennlinie mit **Tab** wählen. **←** und **→** ändern die Breite schrittweise.
- **Pos1** wählt die kleinste, **Ende** die größte Breite.
- Alle rechten Leisten teilen sich eine Breite. Der Arbeitsplatz merkt sie sich.
- **Breit anzeigen** neben dem Kreuz macht die Leiste breiter. Sie steht dann neben dem Kalender, solange dem Kalender genug Platz bleibt.
- Neben anderen Seiten braucht sie mehr Platz. Die Kassa und die Formulare brauchen viel Breite.
- Ist das Fenster zu schmal, deckt die breite Leiste die Seite ganz ab. Das gilt auch für Anträge und Zeiten im Team und für den Behandlungseditor. Dort liegt die Leiste immer über dem Inhalt.
- **Normale Breite** führt zurück. Es öffnet sich kein eigenes Fenster.
- Ein Termin steht in einer breiten Leiste in zwei Spalten. Links stehen Zeit, Notiz, Aktionen, Anamnese und Serie. Rechts stehen Kunde, Verlauf, Zahlung und die weiteren Angaben.
- Zieht man die normale Leiste weit auf, zeigt sie ebenfalls zwei Spalten.
- In einer schmalen Leiste steht alles untereinander in derselben Reihenfolge.
- **Tab** geht in zwei Spalten erst durch die linke, dann durch die rechte Spalte.

### KI und Hilfe {#leisten-ki-hilfe}

„KI und Hilfe“ ist eine dieser Seiten und hat wie die anderen einen Reiter (mit dem AISPA-Zeichen). Der runde Knopf am Seitenrand und **Strg+Leertaste** wählen den Reiter. Dafür öffnen sie die Seitenleiste, falls sie zu ist. Das Kreuz und **Esc** schließen nur diesen Reiter. Die übrigen bleiben stehen (siehe [Den KI-Assistenten fragen](hilfe:ki-assistent-fragen)).

### Reiter unten {#reiter-unten}

- **Reiter unten:** Am unteren Rand der Seitenleiste steht je offener Seite ein Reiter. Er hat Symbol und kurzen Text („Termin“, „Warteliste“, „Freie Zeit“, „KI und Hilfe“ …). Der gewählte Reiter hat eine helle Fläche und blaugrüne Schrift.
- Die zuletzt geöffnete Seite steht **ganz links**. Es sind **mindestens zwei Reiter mit Text** zu sehen: der gewählte und der davor benutzte. In einer breiten Leiste sind es mehr, so viele wie mit Text hineinpassen, höchstens fünf. Auch eine weit gezogene Leiste zeigt mehr Reiter mit Text.
- In der schmalen Leiste zeigen die Reiter ab der dritten offenen Seite nur ihr Symbol. Der Name steht im Hinweis. Dann sind bis zu **fünf** Reiter zugleich zu sehen.
- Sind mehr als fünf Seiten offen, steht rechts der Chip **⋯ 1**. Die Zahl nennt die übrigen Seiten. Ein Klick darauf öffnet eine Liste aller offenen Seiten mit Symbol und Text. Ein Klick auf einen Eintrag wählt die Seite.
- Daneben blättern zwei Pfeile (links und rechts) durch die Reihe der offenen Seiten. Am Ende beginnt die Reihe von vorn.
- Ein Klick auf einen Reiter wechselt zur Seite. **Strg+Tab** wechselt zum nächsten Reiter und **Strg+Umschalt+Tab** zum vorigen.
- Das Kreuz im Kopf der Leiste und **Esc** schließen nur die gewählte Seite. Danach ist der nächste Reiter gewählt. Ohne weitere Seite geht die Leiste zu.
- Es gibt höchstens sechs offene Seiten, je Art von Seite eine. Ein zweiter Termin ersetzt den ersten. Öffnet sich eine siebte, fällt die älteste nicht gewählte weg.
- Reiter verschieben und als Fenster lösen geht nicht. Die Schiene hat keine Bildlaufleiste.
- Der Reiter von **Neuer Termin** nennt den gewählten Gast („Neuer Termin · Brigitte Müller“). Am Symbol steht ein Punkt. Er bedeutet: Der Termin ist in Bearbeitung und noch nicht gebucht.
- Beim Wechsel des Standorts schließen alle Seiten samt Reitern.

### Kopf des Termins {#termin-kopf}

Oben im Terminfenster steht fest der Kopf:

- links die **Initialen** des Gastes
- daneben der **Name** groß mit **♀**/**♂** und dem Stift
- ganz rechts die Knöpfe, zuletzt das Kreuz
- unter dem Namen die **Behandlung**, halbfett und in größerer Schrift
- darunter **Status** und **Dauer** als Pillen

Der Kopf sieht in der schmalen und der breiten Leiste gleich aus. Ein langer Name läuft über zwei Zeilen, eine lange Behandlung ebenso. Der Name steht nie unter den Knöpfen.

Der Stift öffnet die [Kundendaten zum Ergänzen](hilfe:kunden-bearbeiten#aus-dem-kalender) direkt im Seitenfenster, ohne die Kundenkarte zu öffnen. Das Formular steht im eigenen Reiter **Kunde** neben **Termin**. Speichern oder Abbrechen führt zurück auf **Termin**. Ein Klick auf Initialen oder Namen zeigt die [Kundenübersicht](hilfe:seite-kalender#kundenuebersicht). Ein Klick auf den Raum zeigt die [Raum-Infos](hilfe:kalender-raumansicht#raum-infos). Bei Paar und Spa-Tag stehen darunter [alle Teile der Buchung](hilfe:kalender-paar-und-spa-tag#aendern).

Unter den Terminangaben (Mitarbeiter:in, Raum, Preis) steht **Notiz hinzufügen**. Hat der Termin eine Notiz, steht dort die gelbe Fläche mit einem Stift zum Ändern. Siehe [Notiz zu einem Termin](hilfe:kalender-pausen-und-notizen#termin-notiz). Darunter steht der zugeklappte Abschnitt **Kunde** mit vier Kennzahlen, siehe [Kunde im Termin](hilfe:seite-kalender#kunde-im-termin).

### Zeitbalken {#zeitbalken}

Der **Zeitbalken** steht unter der Uhrzeit im Terminfenster. Er zeigt, wie die gebundene Zeit aufgeteilt ist:

- Vorbereitung: schraffiert
- die Behandlung in der Farbe des Status wie die Terminkarte. Mit Einwirkzeit ist sie in Hände, Einwirken und Ausarbeiten geteilt. Das Einwirken ist blasser.
- Nachbereitung: grau
- der Puffer: orange
- in der Raumansicht die Raumpflege: grau, erledigt grün, überfällig orange

Jeder Abschnitt ist so breit wie seine Minuten. Die Minuten stehen darüber. Beginn und Ende der Bindung stehen links und rechts darunter. Ein Klick auf Vorbereitung oder Nachbereitung öffnet die Zahlenfelder, siehe [Vor-/Nachbereitung je Termin ändern](hilfe:kalender-termin-verschieben#zeiten-je-termin).

### Knöpfe im Seitenfenster {#termin-knoepfe}

- Im Terminfenster steht oben ein Hauptknopf je Status. Bei „Gebucht“ steht dort **Einchecken**. Bei „Eingecheckt“ und „Erledigt“ steht dort **Kassieren**, solange der Termin nicht bezahlt ist.
- Bei „Storniert“ steht **Stornierung zurücknehmen** als Hauptknopf.
- Darunter stehen die weiteren Aktionen in fester Reihenfolge. Zuerst kommt die Karte **Bereitstellen**, wenn die Behandlung eine hat. Bei betroffenen Terminen folgt **Umbuchen …**. Betroffen heißt: Die Person fällt aus oder der Raum ist gesperrt. Bei „Gebucht“ steht dann **Verschieben …** über die volle Breite. Bei „Eingecheckt“ steht **Einchecken zurücknehmen**.
- **Termin stornieren …** (rot) steht hinter **Mehr**. Stornieren geht auch ohne vorheriges Einchecken.
- Zur Kundenkarte führt **Kundenkarte öffnen** in der [Kundenübersicht](hilfe:seite-kalender#kundenuebersicht).
- Alles Seltenere liegt hinter **Mehr**. **Mehr** ist zunächst zugeklappt. Der Pfeil daneben zeigt nach unten, aufgeklappt nach oben.
- Dort stehen **Erledigt**, **Nicht erschienen**, **Wiederholen …**, **Zeiten dieses Termins ändern …**, **Bestätigung …**, **Kalenderdatei …** und **Termin stornieren …**. Jeder Eintrag ist eine schlichte Zeile mit Symbol.
- Rückfrage zum Stornieren und Karte zum Verschieben öffnen sich auch ohne **Mehr**. Sie öffnen sich zusätzlich über die Tasten (**Entf** für die Rückfrage, **V** für die Karte). **Alt** + Pfeile verschieben den Termin sofort, ohne Karte.

## Kunde im Termin {#kunde-im-termin}

![Abschnitt Kunde im Seitenfenster des Termins, aufgeklappt](images/app/termin-kunde-auf.png)

Der Abschnitt **Kunde** im Terminfenster gibt den Überblick über den Gast. Dafür ist es nicht nötig, die Kundenkarte zu öffnen. Der Abschnitt ist zu, bis ein Klick, **Enter** oder **Leertaste** auf der Kopfzeile ihn öffnet. Er lädt beim ersten Zeigen. Schaltet man auf **Breit anzeigen**, klappen **Kunde** und **Verlauf** auf. Schaltet man auf **Normale Breite**, klappen beide zu. Danach klappt man selbst. Ein anderer Termin öffnet in der breiten Leiste mit beiden offen. Bei demselben Termin bleibt der Zustand.

- Die **Kopfzeile** ist immer zu sehen. Sie zeigt vier Kennzahlen in zwei Spalten: **Besuche gesamt** (erledigte Termine), **Letzter Besuch**, **Nicht erschienen** und **Nächster Termin**. **Nicht erschienen** ist orange, wenn es welche gibt.
- In der Kopfzeile steht das Datum kurz („3.10.“). Das volle Datum steht im Hinweis. Mit dem Recht „Berichte mit Beträgen“ folgt eine Zeile wie „Offen 45,00 € · Paket Massage: 7 von 10 offen“, wenn es etwas Offenes gibt.
- **Aufgeklappt**: die **Kundennotiz** aus den Kundendaten („Weitere Angaben“) auf zwei Zeilen gekürzt. Der volle Text steht im Hinweis.
- Dazu kommt der Stand der **Anamnese** (der Gesundheitsfragebogen des Gastes): „vorhanden“ oder „fehlt“. Die Antworten stehen für Rollen mit Leserecht in der Karte [Anamnese](hilfe:kalender-termin-anamnese).
- Dazu kommt die Liste **Zuletzt** mit den letzten bis zu fünf Behandlungen (Datum, Behandlung, Person). Ein Klick öffnet den Termin, auch an einem anderen Tag. Danach folgt **Kontakt**.
- **Kontakt**: Die Telefonnummer ist ein Link, der die Anruf-App des Rechners öffnet. **Per WhatsApp schreiben** öffnet den Chat, nur mit Telefonnummer. Eine Nummer mit Null davor bekommt die Vorwahl des Standorts.
- Die E-Mail-Adresse öffnet das Mailprogramm mit dem Namen des Gastes im Betreff. Neben Telefon und E-Mail kopiert ein Knopf den Wert. Die Meldung unten sagt „Kopiert“.
- **Kundenkarte öffnen** öffnet die [Kundenkarte](hilfe:kunden-kundenkarte). Auch **Strg+Enter** öffnet sie, solange der Fokus im Abschnitt ist.

Bei einem Gast ohne Namen gibt es den Abschnitt nicht. Die [Kundenübersicht](hilfe:seite-kalender#kundenuebersicht) hinter Initialen und Namen bleibt daneben bestehen.

## Kundenübersicht {#kundenuebersicht}

![Kundenübersicht des Gastes neben dem Termin](images/app/kalender-kundenuebersicht.png)

Ein Klick auf Initialen oder Namen im Kopf des Termins öffnet die Übersicht des Gastes. Die Übersicht erscheint links neben dem Seitenfenster, so wie die Raum-Infos beim Raum. Sie lädt bei jedem Öffnen neu und zeigt:

- den Namen im Haus mit ♀/♂ und Pronomen
- darunter die Adresszeile mit Anrede und Titeln („Frau Mag. Brigitte Müller“) und den Rufnamen
- Telefon und E-Mail-Adresse, je mit einem Knopf zum Kopieren. Daneben steht kurz „Kopiert.“
- die Postanschrift
- Besuche in zwölf Monaten, den letzten Besuch und die nächsten drei Termine
- Kennzeichen („Braucht mehr Zeit“, „Nicht bei …“), die Notiz, die Wünsche des Gastes in einer Zeile und offene Pakete
- die Knöpfe **Kundenkarte öffnen** und **Bearbeiten**. **Bearbeiten** öffnet die Kundendaten im Seitenfenster.

Gesundheitsdaten stehen hier nie. Offene Gutscheine zeigt die Übersicht noch nicht. Bei einem Gast ohne Namen („Gast 3 · Name folgt“) gibt es keine Übersicht.

## Unterleiste {#unterleiste}

Unten stehen die wichtigsten Tasten für die aktuelle Lage. Mit markiertem Termin sind das zum Beispiel **Enter** Details, **E** Einchecken und **Entf** Stornieren. **?** oder F1 zeigt alle Tasten, siehe [Tastenkürzel im Kalender](hilfe:kalender-tastenkuerzel).

## Abläufe {#ablaeufe}

- [Termin buchen](hilfe:kalender-termin-buchen)
- [Termin verschieben](hilfe:kalender-termin-verschieben)
- [Termin stornieren oder „Nicht erschienen“](hilfe:kalender-termin-stornieren)
- [Status setzen: einchecken, erledigt](hilfe:kalender-status-setzen)
- [Termin kassieren](hilfe:kalender-kassieren)
- [Paar oder Spa-Tag buchen](hilfe:kalender-paar-und-spa-tag)
- [Sauna- und Ruheraum-Eintritt](hilfe:kalender-sauna-eintritt)
- [Freie Zeit suchen](hilfe:kalender-freie-zeit-suchen)
- [Wunsch eintippen (KI-Anfrage)](hilfe:kalender-ki-anfrage)
- [Warteliste ansehen](hilfe:kalender-warteliste)
- [Terminbestätigung als PDF drucken oder senden](hilfe:kalender-terminbestaetigung)
- [Tagesplan drucken](hilfe:kalender-tagesplan-drucken)
- [Lücken schließen](hilfe:kalender-luecken-schliessen)
- [Pausen, Sperrzeiten und Notizen](hilfe:kalender-pausen-und-notizen)
- [Krank melden und Ausfall-Assistent](hilfe:kalender-krankmeldung)
- [Raumansicht](hilfe:kalender-raumansicht)
- [Meldungen: Warnungen und Hinweise des Tages](hilfe:kalender-meldungen)
- [Betrieb im Kalender: Tagesstart, Raumpflege, Bereitstellen](hilfe:kalender-betrieb)
- [Termin finden, Tag und Standort wechseln](hilfe:kalender-termin-finden)
- [Arbeiten ohne Verbindung](hilfe:kalender-offline)
- [Tastenkürzel im Kalender](hilfe:kalender-tastenkuerzel)
