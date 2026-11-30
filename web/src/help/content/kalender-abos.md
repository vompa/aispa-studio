---
art: einstellung
bereich: Stammdaten
oberflaeche: verwaltung
rollen: inhaber, manager, leitung
seite: verwaltung
stichwoerter: Kalender-Abo, Abo, ICS, iCal, webcal, Feiertage, Schulferien, Ferien, Hinweise, Feiertagskalender, Quelle, Adresse, Datei importieren, CSV, Jetzt abrufen, Widerspruch, übernehmen, ignorieren, Google Kalender, OpenHolidays, feiertagskalender.ch, calendar subscription, public holidays, school holidays
---
# Kalender-Abos

Ein Abo holt Feiertage, Schulferien oder Hinweise aus einer öffentlichen Kalender-Adresse (ICS). Es zeigt sie im Kalender.

Die Einstellungen stehen in der Windows-App unter **Verwaltung** › **Betrieb** › **Kalender-Abos**.

Gesetzliche Feiertage erscheinen außerdem in den Auskünften des Assistenten und in der Feiertagsliste. Feiertage ändern nie eine Buchung. Mehr dazu unten.

Links steht die Liste der Abos mit dem Stand des Abrufs. Rechts stehen die Eingabefelder zum gewählten Abo.

Verwalten darf, wer die Standorte verwaltet. Das sind Inhaber, Manager und Standortleitung. Die Standortleitung verwaltet nur ihre Standorte. Alle mit Kalenderrecht sehen die Abos. Sie blenden die Abos für sich im Kalender ein oder aus.

## Kalender-Abos verwalten {#kalender-abos}

![Kalender-Abos in der Windows-App: Liste der Abos mit Stand des Abrufs](images/app/kalender-abos-liste.png)

Jedes Spa hat von Anfang an drei Abos für gesetzliche Feiertage. Es gibt je eines für Österreich, Deutschland und die Schweiz. Eingeschaltet ist nur das Abo des Landes, in dem das Spa liegt. Die anderen beiden stehen ausgeschaltet in der Liste. Ein Haken bei **Aktiv** schaltet sie ein.

Die Adressen der drei sind öffentliche Feiertagskalender von Google. **Das Programm prüft diese Quelle nicht:** Der Betrieb bestätigt die Quelle oder tauscht sie gegen eine andere Adresse. Ein Fehler beim Abruf erscheint als Meldung im Kalender.

AISPA Studio holt ein Abo im Hintergrund:

- einmal am Tag
- sofort nach dem Anlegen, Einschalten oder Ändern der Adresse

AISPA Studio ruft nur ab, was in der Adresse steht. Es schickt nichts nach außen. Ohne Internet oder bei einem Fehler gilt die zuletzt gespeicherte Kopie weiter.

Wer darf was:

- Inhaber, Manager und Standortleitung dürfen Abos anlegen, ändern, löschen, ein- und ausschalten, abrufen und importieren. Sie entscheiden auch über Widersprüche. Die Standortleitung darf das nur für Abos ihrer Standorte, nicht für alle.
- Im Kalender zeigen oder ausblenden darf jede Person für sich. Das geht im Kalender über den Chip **Kalender** in der Kopfzeile. Mehr dazu unter [Kalender-Abos im Kalender](hilfe:kalender-abos-anzeigen).

So geht die Bedienung in der Windows-App:

1. In der Liste links ein Abo wählen oder auf **Neues Abo** klicken. Die Liste nennt je Abo die Art, den Stand des Abrufs und wo es gilt. Darüber stehen „Aus“, „Fehler“ und die Zahl offener Widersprüche.
2. Rechts die Eingabefelder ausfüllen und auf **Speichern** klicken. Unten erscheint kurz „Gespeichert“. AISPA Studio ruft ein neues Abo mit Adresse danach gleich ab. Das Ergebnis steht als Meldung über den Eingabefeldern.
   Anderer Weg: **Strg+S** drücken.
3. **Verwerfen** neben **Speichern** holt den gespeicherten Stand zurück. Bei ungespeicherten Änderungen erscheint beim Wechsel zu einem anderen Abo oder Bereich die Frage „Änderungen speichern?“. Die Frage hat die Knöpfe **Speichern**, **Verwerfen** und **Abbrechen**.
4. Ein Fehler steht am Feld. Der Cursor springt ins erste Feld mit einem Fehler.
5. **Löschen** am Ende der Eingabefelder fragt vorher nach. Die Frage lautet „Abo löschen?“.

## Abo {#abo}

### Name {#name}

So heißt das Abo in der Liste, im Kalender und in den Meldungen. Der Name hat höchstens 120 Zeichen, zum Beispiel „Feiertage Salzburg“. Das Feld ist ein Pflichtfeld.

### Art {#art}

Was die Einträge sind:

**Gesetzliche Feiertage**: Die Tage sind reine Information, wie die Feiertagsregeln des Programms. Kalender (Titel des Tages), Feiertagsliste und Assistent kennen sie. Für gesetzliche Feiertage gilt:

- **Ein Feiertag hat keine Wirkung auf Öffnungszeiten, freie Zeiten, Serienvorschau und Online-Buchung, weder als Sperre noch als Warnung:** Feiertage sind für Spa-Betriebe die umsatzstärksten Tage. An einem Feiertag läuft Buchen wie an einem Werktag.
- Der Kundenbereich zeigt keinen Feiertagshinweis.
- Wer an einem Feiertag geschlossen hat, trägt dafür eine [Schließzeit](hilfe:schliesszeiten) ein.
- Die **Lohnverrechnung** rechnet weiter nur mit den Feiertagsregeln im Programm. Gesetzliche Feiertage zählen dort wie ein Sonntag. Tage nur im Abo ändern keine Lohnzahl.

**Schulferien**: Sie erscheinen im Kalender am Datum, im Tooltip (Hinweis, wenn die Maus darauf steht) des Datums und im Tagesüberblick. Der Assistent nennt sie auf die Frage „Wann sind Ferien?“. Die Buchung ändern sie nicht.

**Hinweise** und **Sonstiges**: Sie erscheinen im Kalender am Datum. Beispiele sind eine Messe oder eine Straßensperre. Die Buchung ändern sie nicht.

Die Art eines vorab eingetragenen Abos bleibt.

### Quelle {#quelle}

Das Feld bietet eine Auswahl von Vorschlägen je Land und Region:

- Feiertage Österreich, Deutschland und Schweiz (öffentliche Google-Kalender)
- Schulferien über die öffentliche Schnittstelle OpenHolidays. Bundesland oder Kanton in der Adresse anpassen.
- ein Hinweis auf feiertagskalender.ch für Schweizer Kantone

Ein Vorschlag füllt Adresse, Art und Region aus. Den Namen füllt er nur aus, wenn noch keiner steht. Alles bleibt änderbar. Bei jedem Vorschlag steht das Datum der letzten Prüfung der Adresse. **Der Betrieb bestätigt die Quelle**. Die Vorschläge sind keine Zusage des Anbieters.

Die Google-Kalender nennen bei jedem Tag die Art des Tages:

- gesetzlicher Feiertag
- regionaler Feiertag (nur in genannten Bundesländern oder Kantonen)
- nur ein Gedenktag (Muttertag, Silvester)

AISPA Studio übernimmt als Feiertag nur die ersten beiden Arten. Ein regionaler Feiertag gilt nur, wenn der Standort in einem genannten Bundesland oder Kanton liegt. Dafür das Bundesland oder den Kanton am Standort eintragen. Mehr dazu unter [Bundesland oder Kanton](hilfe:standorte#bundesland-kanton). Gedenktage zählen nicht.

- Die Seite feiertagskalender.ch verlangt eine Sicherheitsprüfung und ist für den automatischen Abruf nicht gedacht.
- Stattdessen die Kalenderdatei dort herunterladen und über **Datei importieren** einspielen. Anderer Weg: die Adresse eines anderen Anbieters eintragen.
- Der Zeitraum der Schulferien-Vorschläge steht in der Adresse. Er reicht von Jahresbeginn bis Ende des übernächsten Jahres. Den Zeitraum jährlich im November fortschreiben. Dazu gibt es unten eine Erinnerung.

### Adresse {#adresse}

Die Adresse des Kalenders beginnt mit **https://** oder **webcal://**. AISPA Studio speichert webcal als https. Die Adresse muss öffentlich sein. AISPA Studio lehnt diese Adressen ab:

- Adressen mit Benutzername und Passwort
- Adressen mit einem Zugangscode im Pfad oder in der Adresse (zum Beispiel `token=`)
- Adressen mit einem anderen Anschluss als 443
- Adressen auf interne Rechner (localhost, Netzadressen wie 192.168.x.x)

Die Adresse hat höchstens 500 Zeichen. Bleibt das Feld leer, gibt es nur den Datei-Import und keinen Abruf.

## Gilt für {#gilt-fuer}

### Standort {#standort}

Zur Wahl stehen **Alle Standorte** und ein einzelner Standort. Ein Abo für alle Standorte gilt dort, wo auch die Region passt. Ein Abo für alle Standorte legt nur an, wer alle Standorte verwaltet.

### Region {#region}

Hier steht ein Land (AT, DE, CH) oder ein Bundesland oder Kanton (AT-9, DE-BY, CH-ZH). Das Abo gilt nur an Standorten in diesem Land oder in dieser Region. Ist das Feld leer, gilt das Abo überall. Das Abo „Feiertage Deutschland“ mit Region DE gilt zum Beispiel nur an Standorten in Deutschland. Das gilt auch, wenn das Abo für alle Standorte eingetragen ist.

## Zustand {#zustand}

### Aktiv {#aktiv}

Der Haken **Aktiv** schaltet das Abo **für alle** ein oder aus. Ist das Abo ausgeschaltet, gibt es keinen Abruf. Es gilt dann nirgends: nicht im Kalender, nicht in der Feiertagsliste und nicht beim Assistenten. Die gespeicherte Kopie bleibt erhalten. Sie gilt sofort wieder, wenn jemand das Abo einschaltet.

Jede Person stellt das Ausblenden im Kalender für sich ein. Das Ausblenden ändert nichts an der Wirkung des Abos. Es betrifft nur, was diese Person im Kalender sieht.

Bei vorab eingetragenen Abos geht Ausschalten, Löschen geht nicht. Andere Abos löscht der Knopf **Löschen** nach einer Rückfrage.

### Abruf und Stand {#abruf}

Die Zeile unter **Aktiv** nennt:

- den Stand („Stand gestern · 136 Tage“)
- den Zeitraum der gespeicherten Tage
- bei einem Fehler den Grund

**Jetzt abrufen** stößt den Abruf im Hintergrund an. Das geht nur bei einem eingeschalteten Abo mit Adresse und ohne ungespeicherte Änderungen. Das Ergebnis erscheint nach wenigen Sekunden als Meldung über den Eingabefeldern. Die Meldung lautet „Abgerufen: Stand heute · 150 Tage“ oder nennt den Grund des Fehlers.

**Im Kalender zeigen** ist ein Haken unter dem Knopf:

- Er gilt nur für die eigene Person. Für die anderen Personen ändert er nichts.
- Er schaltet um, ob die Person das Abo im Kalender sieht.
- Er wirkt sofort.
- Er ist dasselbe wie der Schalter **Zeigen** im Chip **Kalender**. Mehr dazu unter [Kalender-Abos im Kalender](hilfe:kalender-abos-anzeigen).

Nach jedem Abruf vergleicht AISPA Studio die neue mit der alten Kopie. Ändert sich etwas, erscheint im Kalender unter **Meldungen** eine Meldung, zum Beispiel „Abo ‚Feiertage Salzburg‘: 2 neue Tage, 1 Tag entfernt“. Schlägt der Abruf fehl, steht unter **Meldungen** „Kalender-Abo nicht abgerufen“ mit **Erneut versuchen**. Ein Kalender ohne Einträge im Zeitraum ersetzt eine vorhandene Kopie nicht.

AISPA Studio speichert die Tage vom Jahresbeginn bis zum Ende des übernächsten Jahres. Wiederholungen stehen darin ausgeschrieben, zum Beispiel „jedes Jahr am 1. Mai“.

### Datei importieren {#import}

Der Import ist der Ersatz, wenn die Adresse nicht geht oder es keine gibt. **Datei importieren** öffnet den Dateidialog von Windows. Dort eine Datei wählen. Möglich sind zwei Arten:

- eine Datei im ICS-Format (iCalendar)
- eine CSV-Liste (Textdatei mit einer Tabelle) mit „Datum;Titel“ oder „Von;Bis;Titel“

Die CSV-Liste darf als Trenner Strichpunkt, Komma oder Tabulator haben. Das Datum steht als 26.10.2026 oder 2026-10-26. Eine Kopfzeile ist erlaubt. Die Datei hat höchstens 2 MB.

Es gilt derselbe Zeitraum wie beim Abruf. Der Import ersetzt die Einträge früherer Dateien dieses Abos. Was ein Abruf geholt hat, bleibt. Das Ergebnis steht als Meldung („5 Tage übernommen“). Eine Datei ohne lesbare Einträge im Zeitraum lehnt AISPA Studio ab. Die bisherige Kopie bleibt.

Im November erinnert einmal im Jahr eine Meldung an die **Feiertage für das übernächste Jahr** („Feiertage für 2028 prüfen“). Dann prüfen, ob Abos und Regeln für dieses Jahr stimmen. Bei den Schulferien-Adressen den Zeitraum fortschreiben.

## Widersprüche {#widersprueche}

Bei Abos für gesetzliche Feiertage vergleicht AISPA Studio die Tage mit den Feiertagsregeln des Programms. Es vergleicht für jeden Standort, an dem das Abo gilt. Dann listet es die Unterschiede ab heute auf:

- **Nur im Abo, nicht in den Feiertagsregeln** (zum Beispiel „Heiligabend, halber Tag“): Der Tag gilt als Feiertag, bis die Leitung ihn **ignoriert**.
- **Nur in den Feiertagsregeln, nicht im Abo**: Die Regel bleibt gültig. Sie ist die Grundlage der Lohnverrechnung. Die Zeile sagt nur, dass das Abo den Tag nicht kennt.

Zu jedem Tag hat die Leitung zwei Kontrollkästchen:

- **Übernehmen**: Der Tag gilt. Die Entscheidung ist festgehalten.
- **Ignorieren**: Das geht bei einem Tag nur im Abo. Der Tag gilt nicht. AISPA Studio meldet ihn nicht mehr.

Ein zweiter Klick auf dasselbe Kästchen nimmt die Entscheidung zurück. **Nichts wird stumm überschrieben**: AISPA Studio ändert weder die Feiertagsregeln noch die gespeicherte Kopie. Neben der Überschrift **Widersprüche** zählt die Liste die Tage ohne Entscheidung. Die Liste der Abos nennt die Zahl auch („2 Widersprüche“).
