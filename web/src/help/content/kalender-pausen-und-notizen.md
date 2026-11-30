---
art: ablauf
bereich: Kalender
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: kalender
stichwoerter: Pause, Mittagspause, gesetzliche Pause, Ruhepause, Sperrzeit, sperren, blockieren, Blocker, Arzttermin, Besprechung, Wartung, Notiz, Zettel, Rückruf, Tagesnotiz, Notizen heute, Terminnotiz, Notiz zum Termin, Abwesenheit, Urlaub, abwesend, abhaken, break, block time, note, reminder, day note
---
# Pausen, Sperrzeiten und Notizen

Pausen und Sperrzeiten belegen eine Person oder einen Raum. Dort kann niemand etwas buchen.

Für den ganzen Standort, zum Beispiel bei Betriebsurlaub oder Schaden, eine [Schließzeit](hilfe:schliesszeiten) anlegen. Notizen belegen nichts. Sie erinnern an etwas, und Abhaken geht auch. Alles eintragen im Seitenfenster rechts. Das Seitenfenster öffnet sich per Rechtsklick oder Taste an der passenden Stelle.

## Art wechseln {#art-wechseln}

Termin, Paar oder Spa-Tag, Pause, Sperrzeit, Notiz und Sauna-Eintritt teilen sich ein Seitenfenster. Oben im Seitenfenster steht eine Leiste **Termin · Paar/Spa · Pause · Sperrzeit · Notiz · Sauna**. Ein Klick darauf wechselt die Art, auch mitten im Tippen. Das tun auch **Alt+1** bis **Alt+6** in dieser Reihenfolge.

- Beginn und Spalte (Person oder Raum) bleiben stehen.
- Die [Vorschau](hilfe:kalender-termin-buchen#vorschau) in der Spalte wechselt mit. Bei **Pause** und **Sperrzeit** reicht sie von Beginn bis Ende. Bei **Notiz** sind es 15 Minuten oder bis **Bis**.
- Die Vorschau zeigt bei einer Pause „Pause“. Bei einer Sperrzeit zeigt sie den Grund, bei einer Notiz den Notiztext.
- Eine Pause oder Sperrzeit über belegter Zeit steht in Warnfarbe. Eine Notiz belegt nichts.
- In der [7-Tage-Ansicht](hilfe:kalender-sieben-tage#buchen) gehört der Eintrag zum Tag der angeklickten Spalte.
- Was die neue Art als Feld hat, nimmt sie mit. Die nächsten Punkte nennen, was mitkommt.
- Von **Termin** zu **Paar/Spa**: Der Gast ist Gast 1 mit der gewählten Behandlung. Dazu kommen Datum, Beginn und Notiz. Als Beginn ist unter den gemeinsamen Zeiten diese Uhrzeit gewählt, wenn es sie gibt.
- Zu **Sauna**: Gast, Datum, Beginn als **Von** und Notiz, eine Person.
- Zu **Pause** oder **Sperrzeit**: Beginn und, sobald ein Gast gewählt ist, die Länge der Behandlung.
- Zu **Notiz**: Beginn und Notiztext.
- Von **Paar/Spa** zu **Termin**: Gast 1 mit seiner Behandlung, Datum, Beginn und Notiz.
- Wechselt jemand zurück zu einer Art, steht sie so da, wie sie war. Das gilt, solange das Seitenfenster offen ist.
- Ein getippter Text bleibt zwischen **Notiz** und **Sperrzeit** erhalten. Eine Pause braucht keinen Text. Er ist danach wieder da.
- Beim Wechsel zu **Sperrzeit** übernimmt AISPA Studio die Notiz eines Termins nicht als Grund.
- In der Raumansicht fehlt **Pause**. Ohne Bereiche am Standort fehlt **Sauna**.
- Die Tasten **N**, **P**, **B**, **Umschalt+B**, **,** und **S** öffnen dasselbe Seitenfenster. Jede Taste öffnet das Seitenfenster mit der jeweiligen Art. Ist das Seitenfenster schon offen, wechseln die Tasten nur die Art.

![Wechsel von Notiz zu Sperrzeit: der Text bleibt stehen](images/app/kalender-eintrag-umschalten.png)

## Pause eintragen {#pause}

1. In der Ansicht **Team** mit der rechten Maustaste klicken. Der Klick gilt der gewünschten Uhrzeit in der Spalte der Person. Dann **Pause hier** wählen, zum Beispiel „Pause hier (30 Min.)“.
   Anderer Weg: Den Mauszeiger auf die Stelle halten und **Umschalt+B** drücken.
2. Im Fenster **Pause** **Beginn** und **Ende** prüfen.
3. Auf **Pause eintragen** klicken. Die Pause steht sofort im Kalender. Unten erscheint „Pause eingetragen.“

- Die Länge ist die gesetzliche Pause dieses Tages, sonst 30 Minuten. Sie ist höchstens so lang wie die freie Zeit bis zum nächsten Eintrag. Die Pause beginnt an der Viertelstunde unter dem Mauszeiger.
- Ein Klick auf eine kurze Lücke öffnet **Pause** von selbst. Die Pause hat dann die ganze Länge der Lücke. Siehe [Vorschlag nach freier Zeit](hilfe:kalender-termin-buchen#vorschlag).
- Verlangt das Arbeitszeitrecht an dem Tag eine Pause, heißt sie im Kalender „Pause, gesetzlich“.
- Bleibt für die gesetzliche Pause keine Zeit, steht ein Warnsymbol im Spaltenkopf. Außerdem steht in den [Meldungen](hilfe:kalender-meldungen) eine Warnung mit **Pause eintragen**.
- Ist die Zeit schon belegt, steht eine [Konfliktmeldung](hilfe:kalender-termin-buchen#konflikt) im Seitenfenster.

## Sperrzeit eintragen {#sperrzeit}

Eine Sperrzeit ist für alles, was eine Person oder einen Raum blockiert. Beispiele sind Arzt, Besprechung und Wartung.

1. Rechtsklick an der Stelle, dann **Sperrzeit hier** wählen.
   Anderer Weg: Den Mauszeiger auf die Stelle halten und **B** drücken. Ohne Mauszeiger über dem Kalender gilt: ab jetzt in der ersten Spalte.
2. Im Fenster **Sperrzeit** **Beginn** und **Ende** prüfen. Vorbelegt ist eine Stunde, bei weniger freier Zeit bis zum nächsten Eintrag.
3. Unter **Grund** eintragen, zum Beispiel „Arzt“.
4. Auf **Sperren** klicken.

- Liegen in der Zeit schon Termine oder Sperrzeiten, lehnt AISPA Studio ab.
- Das Seitenfenster zeigt dann „Zeitraum ist belegt.“ mit einer Zeile je Belegung in Ortszeit des Standorts. Ein Beispiel ist „Termin · 09:40–10:50 · Clara Fischer“ oder „Sperrzeit · 10:50–12:10 · Mittagspause“. Ein Klick auf eine Terminzeile markiert den Termin im Kalender.
- Die belegenden Termine zuerst verschieben oder einen anderen Zeitraum wählen.
- Ein Grund, der mit „Pause“ beginnt, zählt als Pause.
- Sperrzeiten gehen in Personen- und in Raumspalten.

## Pause oder Notiz länger oder kürzer ziehen {#ziehen}

Die Höhe einer Pause und einer Notiz mit Uhrzeit direkt im Kalender ändern. Das geht wie das Verschieben eines Termins.

1. Den Mauszeiger an den oberen oder unteren Rand der Pause oder des Zettels führen. Der Zeiger ist dann ein Doppelpfeil.
2. Den Rand nach oben oder unten ziehen. Eine Vorschau zeigt die neue Zeit, zum Beispiel „14:00–15:00 · Notiz“. Die Vorschau rastet auf 5 Minuten ein.
3. Loslassen. Unten erscheint „Pause geändert“ oder „Notiz geändert“.

- Am oberen Rand ändert sich der Beginn. Am unteren Rand ändert sich das Ende, bei der Notiz **Bis**. Der andere Rand bleibt dabei stehen.
- Der Balken ist mindestens 5 Minuten lang.
- Überschneidet die neue Zeit der Pause einen Termin oder eine Sperrzeit, lehnt AISPA Studio ab. Die Pause bleibt, wie sie war. Über dem Kalender steht „Nicht geändert“ mit der Belegung.
- Eine Notiz belegt nichts. Die Maus zieht eine Notiz überall hin.
- **Esc** oder Hinausfahren aus dem Kalender bricht das Ziehen ab.
- Ein Klick in die Mitte eines Zettels öffnet ihn weiter zum Bearbeiten.
- Andere Sperrzeiten, zum Beispiel „Arzt“, haben keine Ränder zum Ziehen. Für ihre Zeit die Sperrzeit löschen und neu eintragen.

## Pause oder Sperrzeit löschen {#loeschen}

Rechtsklick auf die Pause oder Sperrzeit, dann **Pause löschen** oder **Sperrzeit löschen** wählen. Eine Rückfrage „Pause löschen?“ oder „Sperrzeit löschen?“ nennt die Zeit.

- **Löschen** bestätigt.
- **Abbrechen** lässt alles, wie es ist.

## Notiz an einer Uhrzeit {#notiz}

1. Rechtsklick an der Stelle, dann **Notiz hier** wählen.
   Anderer Weg: Den Mauszeiger auf die Stelle halten und **,** (Komma) drücken.
2. Im Fenster **Notiz** den **Beginn** prüfen und den Text eintragen, zum Beispiel „Herr Lang ruft zurück“. Unter **Ende** schlägt AISPA Studio ein Ende 15 Minuten später vor. Das Ende ändern oder leeren ist möglich.
3. Auf **Notiz speichern** klicken.

- Die Notiz steht als kleiner Zettel mit Uhrzeit in der Spalte.
- Mit **Ende** reicht der gelbe Zettel von Beginn bis Ende. Er zeigt „10:00–10:30 Herr Lang ruft zurück“.
- Der Text steht oben im Zettel. Der Zettel ist mindestens 18 Pixel hoch.
- Ohne Ende steht der Zettel nur zu seiner Uhrzeit.
- Das Ende muss nach dem Beginn liegen. Auch mit Ende belegt die Notiz nichts.
- Der Zettel steht **neben** Terminen und Sperrzeiten, nie darüber.
- Überschneidet sich der Zettel zeitlich mit einem Termin, bekommt er eine schmale Bahn rechts. Der Termin bekommt den Rest.
- Die Bahn ist ein Drittel der Spalte breit, mindestens 72 Pixel.
- Längerer Text endet mit „…“. Der volle Text steht im Hinweis.
- Ohne Überschneidung hat der Zettel die volle Breite.
- Ein Klick auf den Zettel öffnet ihn zum Bearbeiten, wie bei einem Termin. Beim Bearbeiten stehen Beginn, Ende, Text und das Kästchen **Erledigt** da. **Speichern** übernimmt alles.
- Ein erledigter Zettel bleibt blass stehen.
- Rechtsklick bietet **Details öffnen**, **Erledigt** oder **Wieder offen** und **Notiz löschen**.

![Termin links, Notiz mit Ende rechts daneben](images/app/kalender-notiz-neben-termin.png)

![Pause, Notiz und krank gemeldete Person](images/app/kalender-tagesleiste.png)

## Tagesnotiz {#tagesnotiz}

Eine Tagesnotiz ist eine Notiz für den ganzen Tag am Standort, zum Beispiel „Lieferung Öle um 11“. Sie steht in der Seitenleiste **Meldungen** ganz oben in der Gruppe **Notizen heute**.

1. Die Taste **.** (Punkt) drücken.
   Anderer Weg: Im Menü neben **Termin** **Tagesnotiz** wählen.
   Anderer Weg: Rechtsklick auf eine freie Stelle und **Tagesnotiz** wählen.
   Anderer Weg: In **Meldungen** bei **Notizen heute** auf **+ Notiz** klicken.
   Die Seitenleiste geht auf. Das Notizfeld hat den Fokus.
2. Den Text eintragen, höchstens 500 Zeichen. Der Zähler unter dem Feld zählt mit. Dann **Notiz speichern** klicken oder **Strg+Enter** drücken.

- Im offenen Notizfeld stellt **Esc** den Text zurück. Ein zweites **Esc** schließt das Feld.
- Alle am Standort sehen die Notiz.
- Das Kästchen davor hakt die Notiz ab. Der Text steht dann durchgestrichen und blass.
- Der Stift ändert die Notiz. Der Papierkorb löscht sie nach einer Rückfrage.
- Ändern und Löschen sind gesperrt, solange ein Notizfeld offen ist.
- Ohne Notizen zeigt die Gruppe nur **+ Notiz**. Wer nur ansehen darf, sieht die Gruppe nur, wenn es Notizen gibt.
- Notizen an einer Uhrzeit stehen als Zettel in der Spalte, nicht in dieser Gruppe.

## Notizen heute und Meldungen {#tagesleiste}

Über dem Kalender steht kein Band **Heute** mehr. Stattdessen:

- **Notizen heute** steht ganz oben in der Seitenleiste [Meldungen](hilfe:kalender-meldungen#notizen).
- Gibt es Tagesnotizen, trägt der Knopf **Meldungen** in der Kopfzeile einen kleinen Notiz-Punkt. Der Punkt steht neben der Zahl.
- Die Zahl zählt weiter nur Meldungen. Notizen sind keine Meldungen.
- Ein Filter auf eine Person oder einen Raum blendet die Gruppe aus.
- Die Spalten zeigen, wer heute nicht da ist, mit **Alle Mitarbeitenden** samt Grund. Hat eine abwesende Person offene Termine, steht zusätzlich die Meldung **Abwesenheit** in den Meldungen.
- Die **Meldung „Pause“** steht in der Seitenleiste [Meldungen](hilfe:kalender-meldungen), wenn für die gesetzliche Pause keine Zeit bleibt.
- Abhaken geht bei dieser Meldung nicht. Sie verschwindet, wenn die Pause eingetragen ist.
- **Ausblenden** blendet die Meldung bis zum nächsten Auslöser aus.
- **Pause eintragen** an der Karte öffnet das Fenster für die Pause.
- Siehe [Meldungen und Notizen](hilfe:seite-kalender#tagesleiste).

## Notiz zu einem Termin {#termin-notiz}

Eine Notiz gehört zu genau einem Termin, zum Beispiel „Lavendelöl, wenig Gespräch, Fokus Nacken“. Sie ist nicht die Notiz in den Kundendaten.

1. Den Termin anklicken. Unter den Terminangaben im Terminfenster steht **Notiz hinzufügen**.
2. Den Text in das Feld **Notiz zum Termin** schreiben, höchstens 500 Zeichen. Dann **Notiz speichern** klicken oder **Strg+Enter** drücken.

![Notiz im Seitenfenster des Termins](images/app/termin-notiz-hinweis.png)

- Im offenen Notizfeld stellt **Esc** den Text zurück. Ein zweites **Esc** bricht ab.
- Hat der Termin eine Notiz, steht sie als gelbe Fläche unter den Terminangaben. Der **Stift** daneben ändert die Notiz. Ein leeres Feld entfernt die Notiz beim Speichern.
- Die Infokarte des Termins erscheint, wenn die Maus auf dem Termin steht. Die Notiz steht auch dort.
- Nachtragen geht bei jedem Status, auch nach dem Einchecken oder Erledigen.
- Schreiben dürfen Rezeption, Standortleitung, Manager und Inhaber mit dem Recht zu buchen. Therapeut:innen sehen die Notiz.
- Notiz und **Zeiten dieses Termins ändern** schließen sich aus. Solange eines offen ist, ist das andere gesperrt.

## Abwesenheiten {#abwesenheiten}

Urlaub, Schulung und freie Tage kommen aus dem Dienstplan der Verwaltung. Der Kalender zeigt sie nur an. Die Spalte ist getönt. Der Kopf zeigt zum Beispiel „Urlaub bis 23.10.“.

Hat eine abwesende Person trotzdem Termine, steht „… Termine umbuchen“ im Kopf. Eintragen geht im Kalender selbst nur bei einer Krankmeldung. Siehe [Krank melden und Ausfall-Assistent](hilfe:kalender-krankmeldung).

## Gut zu wissen {#hinweise}

- Eintragen, abhaken und löschen dürfen Rezeption, Standortleitung, Manager und Inhaber. Therapeut:innen sehen Pausen, Notizen, die **Notizen heute** und die Meldungen.
- Pausen, Sperrzeiten und Notizen brauchen eine Verbindung. Ohne Verbindung kommt eine Fehlermeldung.
