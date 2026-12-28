---
art: einstellung
bereich: Schließzeiten
oberflaeche: verwaltung
rollen: leitung, inhaber, manager
seite: verwaltung
stichwoerter: Schließzeit, Schließzeiten, Betriebsurlaub, Betriebsferien, Sonderschließung, Feiertag geschlossen, Brückentag, Ausfall, Wasserschaden, Schaden, Krankheit, Behörde, geschlossen, zugesperrt, Termine absagen, halber Tag, closure, holiday closure, outage, vacation
---
# Schließzeiten

Eine Schließzeit sagt, dass ein Standort in einem Zeitraum zu ist. Das ist der Betriebsurlaub, ein Feiertag oder eine Sonderschließung (zum Beispiel ein Brückentag). Es ist auch ein Ausfall durch einen Schaden (Wasser), Krankheit oder eine Behörde. Eine Schließzeit gilt für den ganzen Standort, nicht für eine Person oder einen Raum. Dafür gibt es die Sperrzeit im Kalender, den Dienstplan und die Raumsperre. Zur Sperrzeit: [Pausen, Sperrzeiten und Notizen](hilfe:kalender-pausen-und-notizen). Die [Raumsperre](hilfe:raumsperren) sperrt einen einzelnen Raum für Tage oder Wochen.

Inhaber, Manager und Standortleitung dürfen Schließzeiten verwalten. Dafür gilt das Recht „Standorte verwalten“. Die Standortleitung darf das nur für ihre Standorte. Alle mit Zugang zum Kalender können Schließzeiten lesen. Der Grund: Kalender, Meldungen und Assistent zeigen die Schließzeiten. Wer buchen darf, darf zusätzlich **Termine absagen**.

## Was eine Schließzeit bewirkt {#wirkung}

- **Keine freien Zeiten für Gäste:** Online-Buchung, „Freie Zeit suchen“, Warteliste und Assistent bieten in der Zeit nichts an. Bei einem halben Tag bleibt der Rest des Tages buchbar. Ein Termin muss aber vor der Schließung enden.
- **Die Rezeption trägt trotzdem ein:** Das gilt an einem Schließtag und an einem Tag ohne Dienst. Dort kann die Rezeption Termine, Pausen, Notizen, Sperrzeiten und Sauna-Eintritte ganz normal eintragen. Das Fenster **Neuer Termin** und die Antwort nennen nur den Hinweis „Der Standort hat an diesem Tag geschlossen.“ **Termin buchen** bleibt aktiv. Person, Raum und Gerät müssen wie sonst frei sein. Ein halber Tag Schließzeit gilt weiter: Ein Termin muss vor der Schließung enden. Paar und Spa-Tag sind an einem Schließtag noch nicht buchbar.
- **Kalender:** Über allen Spalten liegt ein **Schließband** in der Farbe der Art mit dem Text. In der Kopfzeile steht am Tag der Chip **Geschlossen · Betriebsurlaub**.
- **Bestehende Termine bleiben gebucht.** AISPA Studio sagt nichts von selbst ab und benachrichtigt niemanden. Die Seitenleiste **Meldungen** zeigt „n Termine in der Schließzeit“ mit dem Knopf **Termine absagen …**. Das gilt auch für „n Einträge der Warteliste“. Das gilt, wie fern die Schließzeit auch liegt. Die Meldung ist eine Warnung, solange die Schließzeit erst in mehr als 14 Tagen beginnt. Die Meldung ist ein Fehler, wenn die Schließzeit läuft oder innerhalb von 14 Tagen beginnt. Derselbe Knopf steht hier im Formular: [Termine absagen](hilfe:schliesszeiten-termine-absagen).
![Kalender am Tag eines Betriebsurlaubs: Schließband über allen Spalten und der Chip Geschlossen](images/app/kalender-schliessband.png)

- **Kundenbereich:** Gäste sehen bei der Buchung „Vom … bis … geschlossen“ mit dem Text für Gäste.
- **Assistent:** Auf die Fragen „Ist am Montag offen?“, „Sind wir im Jänner geschlossen?“ und „Wann ist der nächste Feiertag?“ nennt der Assistent die Schließzeit. Mehr unter [KI-Assistent fragen](hilfe:ki-assistent-fragen).

## Schließzeiten verwalten {#schliesszeiten}

1. In der Windows-App **Verwaltung** › **Betrieb** › **Schließzeiten** öffnen. Gibt es mehrere Standorte, oben den **Standort** wählen. Aus dem Kalender führt der Chip **Geschlossen · Betriebsurlaub** in der Kopfzeile gleich hierher.
2. Die Liste zeigt Schließzeiten und [Raumsperren](hilfe:raumsperren) **zusammen**. Die kommenden stehen zuerst, in der Reihenfolge ihres Beginns. Das Kennzeichen vor der Zeile sagt, was die Zeile ist. **Standort** steht für eine Schließzeit des ganzen Standorts. **Raum** steht für eine Raumsperre. Rechts stehen der Zustand und die Zahl der noch offenen Termine. Der Filter **Standort geschlossen** oder **Raum gesperrt** über der Liste zeigt nur eine Art. **Vergangene** unter der Liste klappt die beendeten auf.
3. Eine Zeile wählen oder auf **Neue Schließzeit** klicken: Das Formular öffnet sich rechts in einer Seitenleiste. Bei einem neuen Eintrag steht oben **Gilt für**. Dort sind **Ganzer Standort** (eine Schließzeit) oder **Einzelner Raum** (eine Raumsperre) wählbar. Das Formular ausfüllen und auf **Speichern** klicken. Auch **Strg+S** speichert. Neben den Knöpfen erscheint kurz „Schließzeit gespeichert“.

![Schließzeiten und Raumsperren in einer Liste, rechts das Formular der gewählten Schließzeit](images/app/verwaltung-schliesszeiten-formular.png)

In der Windows-App gilt zusätzlich:

- **Verwerfen** neben **Speichern** holt den gespeicherten Stand zurück.
- Bei ungespeicherten Änderungen kommt die Frage „Änderungen speichern?“ mit **Speichern**, **Verwerfen** und **Abbrechen**. Die Frage kommt beim Wählen einer anderen Zeile, eines anderen Standorts oder Bereichs. Die Frage kommt auch beim Schließen der Seitenleiste.
- Ein Fehler steht am Feld. Der Cursor springt ins erste Feld mit einem Fehler.
- Datum und Uhrzeit sind in Kurzform möglich, zum Beispiel „24.12.“. Dabei ergibt „9“ die Uhrzeit 09:00 und „1430“ die Uhrzeit 14:30.
- **Löschen** steht unten in der Seitenleiste und fragt vorher nach: „Schließzeit löschen?“. Danach erscheint kurz „Schließzeit gelöscht“.
- Hat der Standort weder Schließzeit noch Raumsperre, zeigt die Seite keine Liste. Statt der Liste stehen dort die ersten Schritte: **Schließzeit anlegen** und **Raum sperren**.

AISPA Studio rechnet den Zustand aus:

- **Geplant**: Die Schließzeit beginnt später.
- **Läuft**: Die Schließzeit läuft gerade.
- **Beendet**: Die Schließzeit ist vorbei.

Zwei Schließzeiten desselben Standorts dürfen sich nicht überschneiden. **Löschen** ist nur möglich, solange niemand wegen der Schließzeit Termine abgesagt hat. Danach bleibt die Schließzeit als Verlauf stehen.

## Zeitraum {#zeitraum}

**Von** und **Bis** sind Kalendertage am Standort, und beide Tage zählen mit. Das Ende darf nicht vor dem Beginn liegen. Der Zeitraum darf höchstens 366 Tage lang sein. Mit **Nur ein Teil der Tage (mit Uhrzeit)** kommen **Ab Uhrzeit** (am ersten Tag) und **Bis Uhrzeit** (am letzten Tag) dazu. So entsteht ein halber Tag, zum Beispiel „ab 13:00 Uhr“, wenn ein Schaden mittags auffällt. Ohne Uhrzeit gilt der erste Tag ab 0:00 Uhr. Der letzte Tag gilt bis zum Ende des Tages.

## Art {#art}

- **Betriebsurlaub**: Die Schließung ist geplant, meist lange im Voraus.
- **Feiertag oder Sonderschließung**: Das ist ein Tag, an dem das Spa zu hat, obwohl laut Wochenplan geöffnet ist (Brückentag, Betriebsfeier). Gesetzliche Feiertage schließen den Standort nicht von selbst. Wer an einem Feiertag zusperrt, legt hier eine Schließzeit an.
- **Ausfall (Schaden, Krankheit, Behörde)**: Das ist ungeplant, zum Beispiel durch einen Wasserschaden oder eine Anordnung der Behörde.

Die Art bestimmt die Farbe des Schließbands und den Standardtext für Gäste. Die Art bestimmt auch die Vorlage der Absage.

## Texte {#texte}

- **Grund für das Team** hat höchstens 200 Zeichen, zum Beispiel „Wasserschaden im Keller, Trocknung“. Nur Mitarbeitende sehen den Grund, nie Gäste.
- **Text für Gäste** ist ein kurzer Satz mit höchstens 200 Zeichen, zum Beispiel „Wegen eines Wasserschadens vorübergehend geschlossen.“ Der Text steht im Kundenbereich, beim Assistenten und als Grund in der Absage. Bleibt das Feld leer, steht ein Standardsatz je Art („Wegen Betriebsurlaub geschlossen.“).

Unter den Feldern steht, wer die Schließzeit wann angelegt hat.

## Protokoll der Absagen {#protokoll}

Hat jemand wegen der Schließzeit Termine abgesagt, zeigt das Formular unten das **Protokoll der Absagen**. In der Windows-App ist das eine Zeile zum Aufklappen. Das Protokoll nennt je Termin und je benachrichtigtem Eintrag der Warteliste:

- den Gast
- die Zeit
- den Kanal (Mail, SMS oder „kein Kontakt“) mit dem Kürzel der Sprache
- eine retournierte Anzahlung
- den Zustand (gesendet, wird gesendet, nicht gesendet, zurückgenommen, fehlgeschlagen)
- wer abgesagt hat und wann

„KI“ steht dabei, wenn eine KI den Text umformuliert hat. Wartet eine Nachricht noch auf ihre Wartezeit, zeigt das Protokoll „Nachricht an den Gast geht um 14:32 raus.“ Daneben stehen die Knöpfe **Sofort senden** und **Nicht senden**. Mehr dazu steht unten.

## Wartezeit vor der Nachricht an den Gast {#wartezeit}

Sagt das Team Termine ab, geht die Nachricht an den Gast nicht sofort raus. Die Nachricht geht erst nach einer **Wartezeit** raus. Damit bleibt Zeit, ein Versehen zurückzunehmen, bevor der Gast etwas erfährt. Die Wartezeit gilt je Standort. Selten muss jemand die Wartezeit ändern. Deshalb steht sie hinter dem Knopf **Einrichtung** oben auf der Seite. Der Knopf öffnet eine Seitenleiste mit dem Feld **Senden nach (Minuten)**. Erlaubt sind 0 bis 60 Minuten. Vorgegeben sind 10 Minuten. **Wartezeit speichern** übernimmt den Wert. Unten erscheint kurz „Wartezeit gespeichert“. Bei 0 geht jede Nachricht sofort.

![Seitenleiste Einrichtung mit der Wartezeit vor der Nachricht an den Gast](images/app/verwaltung-schliesszeiten-einrichtung.png)

- **Beginnt der Termin in weniger als 2 Stunden,** geht die Nachricht sofort raus, denn dann hilft dem Gast kein Warten mehr.
- **Gäste, die selbst absagen oder umbuchen,** bekommen ihre Nachricht immer sofort. Die Wartezeit gilt nur für Absagen, die das Team auslöst.
- Der **Termin ist sofort abgesagt** und eine Anzahlung geht sofort zurück. Nur die Nachricht wartet.
- Bei einer wartenden Nachricht steht im Protokoll der Absagen: **„Nachricht an den Gast geht um 14:32 raus.“** Mit **Sofort senden** geht die Nachricht gleich raus, mit **Nicht senden** nie. Danach zeigt der Zustand „gesendet“ oder „nicht gesendet (zurückgenommen)“. Niemand kann eine gesendete Nachricht mehr zurücknehmen.

> Hinweis: **Nicht senden** nimmt nur die Nachricht zurück. Der Termin bleibt abgesagt, und der Gast erfährt nichts davon. In diesem Fall den Gast anrufen.
