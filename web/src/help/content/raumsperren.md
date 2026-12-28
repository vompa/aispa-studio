---
art: einstellung
bereich: Raumsperren
oberflaeche: verwaltung
rollen: leitung, inhaber, manager
seite: verwaltung
stichwoerter: Raumsperre, Raum sperren, Raum gesperrt, Wartung, Schaden, Wasserschaden, Umbau, Renovierung, Raum nicht buchbar, Raum außer Betrieb, Raum Urlaub, Zimmer gesperrt, Raum zu, halber Tag, room closure, block room, maintenance, renovation, room out of service
---
# Raumsperren

Eine Raumsperre sagt, dass ein einzelner Raum in einem Zeitraum nicht benutzbar ist. Gründe sind Wartung, ein Schaden (zum Beispiel ein Wasserschaden), ein Umbau oder etwas anderes. Die Raumsperre wirkt wie der Urlaub einer Person. Der Raum bleibt im Kalender, ist aber in der Zeit nicht buchbar. Für den ganzen Standort gibt es die [Schließzeit](hilfe:schliesszeiten). Für ein paar Stunden genügt die [Sperrzeit](hilfe:kalender-pausen-und-notizen#sperrzeit) im Kalender.

Verwalten dürfen Inhaber, Manager und Standortleitung (Recht „Standorte verwalten“, wie beim Anlegen von Räumen). Die Standortleitung darf nur ihre Standorte verwalten. Lesen können alle mit Zugang zum Kalender. Der Grund: Kalender und Meldungen zeigen die Raumsperren.

## Was eine Raumsperre bewirkt {#wirkung}

- **Der Raum wird nicht gebucht:** Online-Buchung, „Freie Zeit suchen“ und Warteliste wählen den Raum in der Zeit nie. Im Kalender gilt das für Buchen, Verschieben und Serien. Das Gleiche gilt für die KI-Terminannahme und für Paar- oder Spa-Tag-Buchungen.
- Es gibt andere freie Zeiten in anderen Räumen.
- Wer den gesperrten Raum ausdrücklich wählt, bekommt die Antwort „ist gesperrt (Wartung)“.
- Bei einem halben Tag bleibt der Rest des Tages buchbar. Ein Termin muss aber vor der Sperre enden.
- Bei Sauna und Ruheraum gilt das Gleiche. AISPA Studio lehnt einen Eintritt in der Sperre ab.
- **Kalender, Raumansicht:** Die Spalte des Raums zeigt die gesperrte Zeit schraffiert. Das Muster ist dasselbe wie bei einer Person ohne Dienst. Dazu zeigt die Spalte eine Kapsel für Art und Grund. Im Kopf steht „gesperrt: Wartung bis 3.12.“, im Hinweis steht der Grund.
- Termine im gesperrten Raum tragen in der Raumansicht den roten Rand „Umbuchen“.
- **Kalender, Teamansicht:** Termine, deren Raum gesperrt ist, tragen denselben Rand. Die Infokarte des Termins sagt „Raum Lotus ist gesperrt: bitte umbuchen“. Die Infokarte erscheint, wenn die Maus auf dem Termin steht.
- **Bestehende Termine bleiben gebucht.** AISPA Studio bucht nichts von selbst um und sagt nichts ab. Niemand bekommt eine Benachrichtigung.
- Die Seitenleiste **Meldungen** zeigt „Raum Lotus ist gesperrt (…): 4 Termine umbuchen“ mit dem Knopf **Umbuchen …**. Das gilt, gleich wie fern die Sperre liegt. Die Meldung ist eine Warnung, solange die Sperre erst in mehr als 14 Tagen beginnt.
- Die Meldung ist ein Fehler, wenn die Sperre läuft oder innerhalb von 14 Tagen beginnt. Wie es weitergeht, steht unter [Termine im gesperrten Raum umbuchen](hilfe:raumsperren-termine-umbuchen).

![Raumansicht mit gesperrtem Raum Lotus: schraffiert, mit Kapsel und dem Weg zum Umbuchen im Kopf](images/app/kalender-raumsperre.png)

## Raumsperren verwalten {#raumsperren}

1. In der Windows-App **Verwaltung** › **Betrieb** › **Schließzeiten** öffnen. Raumsperren und [Schließzeiten](hilfe:schliesszeiten) stehen in **einer** Liste. Das Kennzeichen **Raum** vor der Zeile zeigt eine Raumsperre. Gibt es mehrere Standorte, oben den **Standort** wählen.
   Anderer Weg: Im Kalender mit einem Rechtsklick auf den Kopf eines Raums **Raum sperren …** wählen. Das führt gleich dorthin, in ein neues Formular mit dem Raum schon gewählt.
2. Der Filter **Raum gesperrt** über der Liste zeigt nur die Raumsperren. **Vergangene** unter der Liste klappt die beendeten Raumsperren auf. Rechts neben jeder Zeile steht die Zahl der noch offenen Termine im gesperrten Raum.
3. Eine Raumsperre wählen oder auf **Neue Schließzeit** klicken und oben in der Seitenleiste **Einzelner Raum** wählen.
   Das Formular ausfüllen und auf **Speichern** klicken (auch **Strg+S**). Neben den Knöpfen erscheint kurz „Raumsperre gespeichert“. **Raum sperren** im Leerzustand der Seite öffnet gleich dieses Formular.

![Raumsperre in der Liste, rechts ihr Formular mit Raum, Zeitraum, Art und Grund](images/app/verwaltung-raumsperren.png)

In der Windows-App gilt zusätzlich:

- **Verwerfen** neben **Speichern** holt den gespeicherten Stand zurück.
- Bei ungespeicherten Änderungen erscheint die Frage „Änderungen speichern?“ mit **Speichern**, **Verwerfen** und **Abbrechen**. Das gilt beim Wählen einer anderen Zeile, eines anderen Standorts oder Bereichs. Das gilt auch beim Schließen der Seitenleiste.
- Ein Fehler steht am Feld. Der Cursor springt ins erste Feld mit einem Fehler.
- Datum und Uhrzeit sind kurz eintippbar. „24.12.“ ist ein Datum. „9“ ergibt 09:00 Uhr, „1430“ ergibt 14:30 Uhr.
- **Löschen** steht unten in der Seitenleiste. **Löschen** fragt vorher nach: „Raumsperre löschen?“. Danach erscheint kurz „Raumsperre gelöscht“.

AISPA Studio rechnet den Zustand:

- **Geplant**: Die Raumsperre beginnt später.
- **Läuft**: Die Raumsperre läuft gerade.
- **Beendet**: Die Raumsperre ist vorbei.

Zwei Sperren desselben Raums dürfen sich nicht überschneiden. Für verschiedene Räume gibt es keine Grenze. **Löschen** hebt die Sperre auf. Der Raum ist dann sofort wieder buchbar.

## Raum {#raum}

Der Raum ist der Raum, den die Sperre sperrt. Zur Wahl stehen die Räume des gewählten Standorts (auch Sauna und Ruheraum). Den Raum einer bestehenden Sperre kann niemand ändern. Ist der falsche Raum gesperrt, die Sperre löschen und eine neue Sperre anlegen.

## Zeitraum {#zeitraum}

**Von** und **Bis** sind Kalendertage am Standort. Beide Tage zählen mit. Das Ende darf nicht vor dem Beginn liegen. Der Zeitraum umfasst höchstens 366 Tage.

Mit **Nur ein Teil der Tage (mit Uhrzeit)** kommen **Ab Uhrzeit** (am ersten Tag) und **Bis Uhrzeit** (am letzten Tag) dazu. So entsteht ein halber Tag, zum Beispiel „ab 13:00 Uhr“, wenn mittags ein Schaden auffällt. Ohne Uhrzeit gilt der erste Tag ab 0:00 Uhr. Der letzte Tag gilt bis zum Ende des Tages.

## Art und Grund {#art}

- **Wartung**: Die Raumsperre ist geplant, zum Beispiel für die Lüftung oder das Dampfbad.
- **Schaden (zum Beispiel Wasserschaden)**: Die Raumsperre ist ungeplant. Im Kalender ist die Kapsel rot.
- **Umbau oder Renovierung**: Im Kalender ist die Kapsel orange.
- **Sonstiges**: Das gilt für alles übrige.

Die Art bestimmt die Farbe der Kapsel im Kalender. Die Art bestimmt auch das Wort in Meldung und Kopf. Der **Grund für das Team** (höchstens 200 Zeichen, zum Beispiel „Wasserschaden, Trocknung bis Freitag“) steht in der Kapsel und im Hinweis am Kopf des Raums. Gäste sehen den Grund nie. Unter den Feldern steht, wer die Sperre wann angelegt hat.
