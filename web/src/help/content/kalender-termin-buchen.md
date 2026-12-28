---
art: ablauf
aufbau: schritte
bereich: Kalender
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: kalender
stichwoerter: Termin buchen, Termin anlegen, Termin eintragen, neuer Termin, buchen, reservieren, Termin vergeben, Walk-in, Laufkundschaft, neue Kundin, neuer Kunde, Kunde anlegen, Folgetermin, nächster Termin, Wiederholungstermin, Anamnese prüfen, Gesundheitsfragebogen, Kontraindikation, Kalenderdatei, iCal, ics, Outlook, Terminliste exportieren, Termine als Excel, book, new appointment, booking, follow-up, calendar file
---
# Termin buchen

Ein Termin entsteht im Fenster **Neuer Termin**: Gast, Behandlung, Tag und Beginn wählen, dann **Termin buchen** klicken. AISPA Studio prüft beim Buchen, ob Person, Raum und Gerät frei sind.

## Voraussetzungen {#voraussetzungen}

- Buchen dürfen Rezeption, Standortleitung, Manager oder Inhaber. Therapeut:innen sehen den Kalender, buchen aber nicht.
- Der Kalender zeigt den Tag, an dem der Termin stattfinden soll.
- Der Gast steht in der Kundenkartei. Sonst zuerst den Gast [neu anlegen](hilfe:kalender-termin-buchen#neuer-gast).
- Ohne Verbindung merkt AISPA Studio den Termin nur vor, siehe [Arbeiten ohne Verbindung](hilfe:kalender-offline).

## Schritte {#schritte}

### 1. Freie Stelle anklicken

Im Kalender auf die freie Stelle in der Spalte der gewünschten Person klicken. Die Viertelstunde unter dem Mauszeiger ist vorher hell markiert. Rechts öffnet sich ein Fenster mit der Art, die zur freien Zeit passt. Siehe [Vorschlag nach freier Zeit](hilfe:kalender-termin-buchen#vorschlag).

![Kalender mit markierter freier Stelle in der Spalte von Lena Huber](images/app/termin-buchen-1.png)

### 2. Gast wählen

Unter **Kundin oder Kunde** Name, Telefon oder E-Mail eintippen (ab zwei Zeichen). Den Gast in der Liste anklicken. Sein Name steht danach im Suchfeld. Darunter zeigt eine Zeile den gewählten Gast. **Ändern** beginnt die Suche neu.

Unter **Vorschläge** schlägt der Kalender dann die zuletzt gebuchte Behandlung vor. Er nennt die gewohnte Person und zeigt Wünsche aus der Kundenkarte (Druck, Duft, Musik …). **Übernehmen** setzt die Behandlung oder hängt den Wunsch an die **Notiz**. Ohne Klick übernimmt der Kalender nichts davon.

Kann die angeklickte Person die zuletzt gebuchte Behandlung nicht, sagt der Vorschlag das („Bei Lena Huber nicht möglich.“). Dann bietet er **Freie Zeit suchen** statt **Übernehmen**.

Nach Wunsch unter **Notiz** einen Wunsch oder Hinweis eintragen. Das Feld hat mehrere Zeilen: **Enter** beginnt eine neue Zeile. Das Feld wächst mit dem Text, bis es eine eigene Bildlaufleiste hat.

![Seitenfenster Neuer Termin mit markierter Gastsuche und gewähltem Gast](images/app/termin-buchen-3.png)

### 3. Behandlung, Tag und Beginn wählen

Im Fenster **Neuer Termin** unter **Behandlung** die Behandlung wählen. Die Liste enthält nur, was die angeklickte Person kann. Bei einem angeklickten Raum enthält sie nur, was dort möglich ist. Was in die freie Zeit passt, steht zuerst. Darunter steht zum Beispiel „Nur Behandlungen, die Lena Huber kann.“.

Für eine andere Behandlung auf **Freie Zeit suchen** klicken, siehe [Person oder Raum steht fest](hilfe:kalender-termin-buchen#frei-waehlen).

Neben **Beginn** steht **Datum**. Mit einem anderen Tag (zum Beispiel `02.03.2027`) springt der Kalender auf diesen Tag. Dort steht die Vorschau.

**Beginn** prüfen und bei Bedarf überschreiben (zum Beispiel `14:30`). Auch `1430`, `14.30` oder `14` gelten. Eine Uhrzeit, die es nicht gibt, meldet das Feld unter sich. Siehe [Felder ausfüllen](hilfe:kalender-tastenkuerzel#felder).

![Seitenfenster Neuer Termin mit markiertem Feld Behandlung](images/app/termin-buchen-2.png)

### 4. Termin buchen

Auf **Termin buchen** klicken. Der Knopf steht fest am unteren Rand des Fensters. Das gilt auch, wenn die Eingaben darüber eine eigene Bildlaufleiste haben. Eine Meldung dazu (zum Beispiel „Zeitraum ist belegt.“) erscheint direkt über dem Knopf.

![Seitenfenster Neuer Termin mit markiertem Knopf Termin buchen](images/app/termin-buchen-4.png)

## Was danach {#was-danach}

Der Termin steht sofort im Kalender. Person und Raum sind für die Zeit samt Vor- und Nachbereitung belegt. Ein Gerät ist nur während der Behandlung selbst belegt. Vorbereitung und Nachbereitung sind die Zeit vor und nach der Behandlung. In dieser Zeit sind Person und Raum gebunden.

Kommt der Gast, den Termin [einchecken](hilfe:kalender-status-setzen#einchecken). Wiederholt sich der Besuch, hilft der [Folgetermin](hilfe:kalender-termin-buchen#folgetermin). Ändert sich die Zeit, den Termin [verschieben](hilfe:kalender-termin-verschieben).

## Wenn etwas schiefgeht {#wenn-etwas-schiefgeht}

- Fehlen Behandlung, Gast, ein gültiges Datum oder eine gültige Uhrzeit, bucht AISPA Studio nichts. **Termin buchen** markiert dann das erste betroffene Feld rot und nennt, was fehlt. Der Cursor springt dorthin.
- Ein Klick auf eine andere freie Stelle im Kalender schließt das offene Fenster nicht. Der angefangene Termin gilt dann für diese Stelle (Spalte, Tag und Beginn). Alle Eingaben bleiben. Nur das Kreuz, **Esc** oder **Strg+W** verwirft den Termin. Dabei fragt AISPA Studio nach, wenn schon etwas eingetragen ist.
- Ist die Person, der Raum oder ein Gerät belegt, erscheint rot im Fenster eine Konfliktmeldung. Dann bucht AISPA Studio nichts. Eine andere Zeit wählen oder in der Meldung auf **Freie Zeit suchen** klicken. Siehe [Wenn die Zeit belegt ist](hilfe:kalender-termin-buchen#konflikt).
- Liegt die Zeit außerhalb der Öffnungszeit oder nach dem Dienst der Person: Über dem Knopf steht eine gelbe Warnung mit **Trotzdem buchen**. Siehe [Außerhalb der Öffnungszeit](hilfe:kalender-termin-buchen#ausserhalb).
- Wer nicht weiß, wann etwas frei ist: [Freie Zeit suchen](hilfe:kalender-freie-zeit-suchen). Aus **Neuer Termin** heraus nimmt die Suche Behandlung, Gast und Notiz mit. Die Notiz steht danach im gebuchten Termin.

## Außerhalb der Öffnungszeit {#ausserhalb}

Liegt der Termin ganz oder teilweise außerhalb der Öffnungszeit oder in einer Schließzeit: Schon beim Tippen der Uhrzeit steht die Warnung „Der Standort hat zu dieser Zeit geschlossen.“. Hat die gewählte Person zu dieser Zeit keinen Dienst, lehnt AISPA Studio zuerst ab. Dann hilft **Trotzdem buchen**. Die Warnung nennt dann den Grund, zum Beispiel „Lena Huber ist zu dieser Zeit nicht im Dienst.“. Für einen ganz geschlossenen Tag gilt eine eigene Regel, siehe [Vorschlag nach freier Zeit](hilfe:kalender-termin-buchen#vorschlag).

1. Prüfen, ob der Termin wirklich zu dieser Zeit stattfinden soll.
2. In der Warnung auf **Trotzdem buchen** klicken.

AISPA Studio speichert den Termin, solange Person, Raum und Gerät frei sind. Eine Doppelbelegung bleibt ausgeschlossen.

- Dieselbe Warnung erscheint, wenn der Termin gegen eine Sonderregelung der Person verstößt. Nur **Trotzdem buchen** bucht in diesem Fall. Eine Sonderregelung ist eine Regel zur Arbeitszeit einer Person, zum Beispiel feste freie Wochentage.
- Gäste bekommen solche Zeiten online nie.
- Auch **Freie Zeit suchen** und die KI-Terminannahme schlagen solche Zeiten nicht vor.
- Paar oder Spa-Tag, Sauna-Eintritt und das Verschieben im Kalender bieten **Trotzdem buchen** noch nicht an.

## Vorschau beim Planen {#vorschau}

Solange das Fenster **Neuer Termin** offen ist, zeigt die Spalte den geplanten Eintrag als gestrichelte Karte. Die Karte steht bei der Person oder im Raum. Sie steht zum **Beginn** und ist so lang wie die gewählte **Behandlung**. Vorbereitung und Nachbereitung stehen in Grau darüber und darunter. Der Text der Karte ist die Behandlung.

Die Vorschau folgt jeder Änderung: andere Behandlung, anderer Beginn oder ein Wechsel der Art. Bei einem Wechsel der Art zeigt die Karte „Pause“, den Grund oder den Notiztext. Die Arten sind **Pause**, **Sperrzeit** und **Notiz**. Die Vorschau verschwindet beim Schließen des Fensters.

- Ist die Zeit belegt oder zu kurz für die Behandlung, steht die Karte in **Warnfarbe**. Belegt ist die Zeit durch einen Termin samt Vor- und Nachbereitung, eine Pause oder Sperrzeit. Der Hinweis „länger als die freie Zeit“ in der Liste der Behandlungen hat dieselbe Farbe.
- Buchen geht trotzdem. Ob es klappt, entscheidet AISPA Studio beim Buchen.
- **Paar/Spa** sucht seine Zeit selbst. Die Vorschau steht an der angeklickten Stelle. Sie ist so lang wie die längste Behandlung des ersten Abschnitts. Die Vorschau zeigt die gefundene Zeit nicht.
- Solange die Vorschau steht, zeigt die Maus keine eigene Viertelstunde mehr.
- Die Vorschau eines Termins mit der Maus an eine andere Stelle ziehen. Mögliche Ziele: eine andere Uhrzeit, die Spalte einer anderen Person oder in der [7-Tage-Ansicht](hilfe:kalender-sieben-tage) ein anderer Tag.
- Beim Loslassen übernimmt das Fenster Person, Datum und Beginn (auf 5 Minuten gerundet). Gast, Behandlung und Notiz bleiben stehen.
- Abbrechen: **Esc** drücken oder mit der Maus aus dem Kalender hinausfahren.

![Vorschau des geplanten Termins in der Spalte](images/app/termin-vorschau.png)

Steht unter dem Gast **Anamnese prüfen**, gilt beides: Die Behandlung trägt dieses Merkmal, und der Anamnesebogen des Gastes enthält Angaben. Die Anamnese ist der Gesundheitsfragebogen des Gastes. Was darin steht, zeigt das Fenster nicht. Buchen geht trotzdem. Vor der Behandlung liest die Therapeut:in den Bogen. Welche Behandlungen das Merkmal tragen, steht unter [Behandlungen](hilfe:behandlungen#anamnese-pruefen).

Steht unter dem Gast **Keine Kontaktmöglichkeit**, hat er weder Telefon noch E-Mail in der Kundenkarte. Dann gehen Erinnerung und Zusage per Link nicht hinaus. Buchen geht trotzdem. Den Kontakt in der [Kundenkarte](hilfe:seite-kunden) ergänzen.

Beim Buchen geht keine Nachricht an den Gast. Die Rezeption schickt die Bestätigung selbst: [Terminbestätigung](hilfe:kalender-terminbestaetigung). Die Terminerinnerung geht später von selbst hinaus, wenn das Spa sie eingeschaltet hat.

## Vorschlag nach freier Zeit {#vorschlag}

Der Hinweis „Der Standort hat an diesem Tag geschlossen.“ steht oben im Fenster. Er erscheint, wenn der ganze Tag geschlossen ist oder am Standort niemand Dienst hat. Dann braucht es kein **Trotzdem buchen**: **Termin buchen** bleibt aktiv, und AISPA Studio speichert den Termin. Gäste bekommen an solchen Tagen online keine Zeiten ([Schließzeiten](hilfe:schliesszeiten)). **Trotzdem buchen** braucht es in drei anderen Fällen:

- bei einem halben Schließtag,
- bei einer Zeit außerhalb der Öffnungszeit,
- bei einer Person ohne Dienst, wenn an diesem Tag andere Personen Dienst haben.

Beim Klick auf eine freie Stelle prüft der Kalender die Lücke in dieser Spalte. Dasselbe geschieht mit der Taste **N**. Die Lücke beginnt am Ende des vorigen Termins, der Pause oder Sperrzeit. Ohne Vorgänger beginnt sie am Dienstbeginn. Sie endet am Beginn des nächsten Termins, der nächsten Pause oder Sperrzeit. Ohne Nachfolger endet sie am Dienstende oder bei der Schließung. Vor- und Nachbereitung zählen mit.

- Ist die Lücke kürzer als jede Behandlung, die diese Person kann, öffnet **Pause**. **Pause** hat die Länge der Lücke (auf 5 Minuten abgerundet).
- In der Raumansicht öffnet dann **Sperrzeit**. Pausen gehören zu Personen. Den Grund eintragen.
- Sonst öffnet **Neuer Termin**.
- Notiz, Paar oder Spa-Tag und Sauna-Eintritt schlägt der Kalender nie selbst vor.

Der Vorschlag ist nur eine Vorauswahl. Mit der Leiste oben im Fenster die Art jederzeit wechseln, siehe [Art wechseln](hilfe:kalender-pausen-und-notizen#art-wechseln).

![Kurze Lücke: Pause vorgeschlagen](images/app/kalender-eintrag-pause.png)

### Behandlungen nach Passung {#passung}

In **Neuer Termin** stehen die Behandlungen oben, die mit Vor- und Nachbereitung in die Lücke passen. Die mit dem geringsten Rest stehen zuerst. Darunter steht ein kleiner Hinweis:

- „passt genau“ oder „passt (50 von 55 Min.)“: Belegung und die Zeit von der Vorbereitung bis zum Ende der Lücke.
- „Vorbereitung passt nicht davor“: Nach der Behandlung ist genug Zeit frei. Die Vorbereitung ragt aber in den Termin davor. Einen Beginn etwas später wählen.
- „Raumpflege davor läuft noch“: Der Beginn liegt in der Raumpflege nach dem Termin davor. Einen Beginn nach der Raumpflege wählen.
- „länger als die freie Zeit“: Die Behandlung ist trotzdem wählbar. Ob es geht, entscheidet AISPA Studio beim Buchen.

In der Raumansicht zählt die Raumpflege des Raums mit. In der Spalte einer Person braucht „passt genau“ auch einen freien Raum samt Raumpflege. Puffer aus den Kennzeichen des Gastes zählen dabei noch nicht.

![Lange Lücke: Termin mit passenden Behandlungen zuerst](images/app/kalender-eintrag-termin.png)

## Mit Taste oder Knopf {#taste}

- **N** öffnet das Fenster an der Stelle unter dem Mauszeiger mit der vorgeschlagenen Art. Steht die Maus nicht über dem Kalender, öffnet **N** wie der Knopf **Termin**.
- **Termin** im Kalenderkopf oder im Menü daneben öffnet das Fenster. Vorbelegt ist die früheste freie Zeit einer Person im Dienst. Heute gilt das ab jetzt, an anderen Tagen ab Tagesbeginn. Ohne freie Zeit, in der Raumansicht und in der 7-Tage-Ansicht gilt die erste Spalte. Das ist gut für Gäste, die spontan hereinkommen.
- Rechtsklick auf eine freie Stelle, dann **Termin hier (…)**. Dieser Weg öffnet immer **Neuer Termin**, ohne Vorschlag.

## Person oder Raum steht fest {#frei-waehlen}

Der Termin entsteht immer in der angeklickten Spalte. Unter dem Titel **Neuer Termin** steht zum Beispiel „bei Lena Huber“ oder in der Raumansicht „Raum Lotus“. Ein Klick auf eine freie Stelle in einer anderen Spalte verlegt den angefangenen Termin dorthin. Die Liste **Behandlung** zeigt dann, was diese Person kann. Ist die gewählte Behandlung dort nicht möglich, ist danach keine gewählt.

Wünscht der Gast eine Behandlung, die die Person nicht kann, auf **Freie Zeit suchen** klicken. Die Suche nimmt Behandlung und Gast mit. Sie zeigt alle Zeiten, zu denen eine qualifizierte Person und ein passender Raum frei sind. Siehe [Freie Zeit suchen](hilfe:kalender-freie-zeit-suchen).

## Neue Kundin oder neuer Kunde {#neuer-gast}

1. Im Fenster auf **Neue Kundin / neuer Kunde** klicken. Passen die Angaben zu einem vorhandenen Gast, erscheint **Gibt es schon?** mit **Übernehmen**.
2. **Vorname**, **Nachname**, dazu **Telefon** und/oder **E-Mail** eintragen.
3. Auf **Anlegen** klicken. Der neue Gast ist sofort gewählt.
4. Weiter wie oben mit **Termin buchen**.

## Folgetermin {#folgetermin}

Für denselben Gast mit derselben Behandlung in vier Wochen:

1. Den bisherigen Termin anklicken (markieren).
2. **F** drücken oder per Rechtsklick **Folgetermin** wählen.
3. Der Kalender springt auf den Tag in vier Wochen. Er öffnet **Neuer Termin** mit Gast, Behandlung, Person oder Raum, gleicher Uhrzeit und der Notiz „Folgetermin“.
   Kann die Person an diesem Tag die Behandlung nicht, öffnet stattdessen **Freie Zeit suchen**. Das gilt zum Beispiel ohne Dienst. Gast und Behandlung sind dort schon eingetragen.
4. Bei Bedarf die Uhrzeit ändern und **Termin buchen** klicken.

## Wenn die Zeit belegt ist {#konflikt}

Die Konfliktmeldung ist eine rote Meldung mit dem Titel „Zeitraum ist belegt.“.

### Was die Meldung zeigt {#konflikt-meldung}

- Darunter nennt die Meldung, was zu tun ist: „Zuerst verschieben oder einen anderen Zeitraum wählen.“
- Es folgt je Belegung eine Zeile mit Symbol und Uhrzeit **in Ortszeit des Standorts**. Beispiele: „Termin · 09:40–10:50 · Clara Fischer“ (Symbol Kalender), „Sperrzeit · 10:50–12:10 · Mittagspause“ (Schloss). Dazu kommen Zeilen für Räume (Tür) und Geräte (Werkzeug).
- Liegt die Belegung an einem anderen Tag als dem angezeigten, steht der Tag davor („Do. 22.10. 09:40–10:50“).
- Bei einem belegten Termin nennt die Zeile zusätzlich Raum oder Person („Termin · 09:40–10:50 · Clara Fischer · Raum Zeder“).
- Ein Klick auf eine Terminzeile markiert diesen Termin im Kalender. Bei einem anderen Tag wechselt der Kalender dorthin. Das Fenster bleibt offen.
### Knöpfe der Meldung {#konflikt-knoepfe}

- In **Neuer Termin** heißt der Knopf der Meldung **Freie Zeit suchen**. Er öffnet die Suche mit Behandlung und Gast. Jede Zeit dort ist buchbar.
- Bei den anderen Meldungen zeigt der Knopf **Zum Konflikt** die Woche der Person. Bei einem belegten Raum zeigt er die Woche des Raums. Die Woche beginnt am Tag des belegenden Termins. Dieser Termin ist markiert.
- Der Knopf **Zum Konflikt** fehlt, wenn nur Sperrzeiten oder Geräte im Weg stehen.
- Ist gar kein passender Raum frei, nennt die Meldung die belegten Räume. Dazu nennt sie die nächste freie Zeit („Räume: Kein geeigneter Raum ist zu dieser Zeit frei. Ein Raum ist frei ab 12:20“).
- Die Meldung steht im Fenster immer direkt über dem Knopf der Aktion. Beim Verschieben im Terminfenster steht sie in der Karte „Verschieben“.
- Das Kreuz blendet die Meldung aus.
- Dieselbe Meldung erscheint bei Sperrzeit, Pause, Paar oder Spa-Tag und beim Ändern von Terminzeiten. Beim Verschieben per Ziehen steht dieselbe Liste in der Meldung über dem Kalender. Dort steht auch der Knopf **Zum Konflikt**.

![Konfliktmeldung mit Belegungen in Ortszeit](images/app/kalender-konflikt.png)

- Wer nicht weiß, wann etwas frei ist: [Freie Zeit suchen](hilfe:kalender-freie-zeit-suchen) oder [Wunsch eintippen (KI)](hilfe:kalender-ki-anfrage). Beide öffnen am Ende dasselbe Fenster **Neuer Termin**, schon ausgefüllt.

## Gut zu wissen {#hinweise}

- Im Terminfenster speichert **Mehr** › **Kalenderdatei …** den Termin als Datei für Outlook, Apple oder Google. Die Datei hat eine Erinnerung einen Tag vorher und keinen Namen der Therapeut:in. Bei einem Spa-Tag stehen alle Termine des Gastes darin.
- Am Knopf **Termin** speichert der Pfeil › **Terminliste exportieren …** die Termine eines Zeitraums als Excel oder CSV (Textdatei mit einer Tabelle). Jeder Export steht im Verlauf.
  - Spalten: Datum, Beginn, Dauer (Minuten), Ende, Gast und Behandlung.
  - Danach: die behandelnde Person, Raum, Status, Preis und Buchungsweg.
  - „Bezahlt mit“ und „Belegnummer“ sieht, wer buchen darf. „offen“ heißt: noch nicht bezahlt.
  - Die Spalte „Notiz“ sehen nur Leitung, Manager und Inhaber.
  - Beim Status stehen Stornogrund oder „abwesend“.
  - Excel färbt Storno grau, „abwesend“ gelb und „Nicht erschienen“ rot.
  - Die Summe in Excel zählt ohne Storno und „Nicht erschienen“. Ein Filter ändert sie nicht.
- Buchen dürfen Rezeption, Standortleitung, Manager und Inhaber. Therapeut:innen sehen den Kalender, buchen aber nicht.
- Ohne Verbindung merkt AISPA Studio den Termin vor. Erst beim Abgleich prüft AISPA Studio ihn, siehe [Arbeiten ohne Verbindung](hilfe:kalender-offline).
- Mehrere Gäste oder mehrere Behandlungen hintereinander: [Paar oder Spa-Tag](hilfe:kalender-paar-und-spa-tag).
- Vor- und Nachbereitung der Behandlung hält der Kalender automatisch frei, siehe [Behandlungen](hilfe:behandlungen#vorbereitung).
- Während der Einwirkzeit einer Packung oder Maske ist die Person frei (der Raum nicht). Ein Klick dorthin im Kalender bucht nichts. [Freie Zeit suchen](hilfe:kalender-freie-zeit-suchen) und die Terminannahme finden diese Zeiten, weil sie über denselben Planer gehen. Der neue Termin steht dann neben dem ersten in einer eigenen Bahn.
