---
art: ablauf
bereich: Lager
oberflaeche: verwaltung
rollen: rezeption, leitung, inhaber, manager
seite: verwaltung
stichwoerter: nachfüllen, Raum nachfüllen, Schrank auffüllen, Hauptlager, Material in den Raum, Verkaufsregal auffüllen, refill, restock, replenish
---
# Aus dem Hauptlager nachfüllen

Beim Nachfüllen kommt Material vom Hauptlager in einen anderen Lagerort desselben Standorts. Das ist zum Beispiel der Schrank eines Behandlungsraums oder das Verkaufsregal. Der Bestand des Standorts ändert sich dadurch nicht.

## Schritte {#schritte}

![Bewegung buchen, Art Nachfüllen: Von Lagerort, Nach Lagerort, Menge](images/app/verwaltung-lager-nachfuellen.png)

1. In der Verwaltung **Lager** öffnen. Bei mehreren Standorten oben den **Standort** wählen.
2. Bei **Lagerort** den Ort wählen, der Material braucht. Die Zeile des Materials doppelklicken und in der Seitenleiste auf **Nachfüllen** klicken.
  Anderer Weg: Auf **Bewegung buchen** klicken und in der Seitenleiste die Art **Nachfüllen** wählen.
3. Bei **Material** das Material wählen. Beim Weg über die Zeile ist das Material vorbelegt.
4. Bei **Von Lagerort** den Ausgang wählen. Vorbelegt ist das Hauptlager. Bei **Nach Lagerort** das Ziel wählen.
5. **Menge** in der Einheit des Materials eintragen. Nach Wunsch einen **Grund** eintragen.
6. Auf **Buchen** klicken. Unten erscheint kurz die Bestätigung mit Menge, Material und beiden Lagerorten.
  Ein Beispiel ist „Gebucht: 2 Stück Massageöl, Hauptlager → Schrank Lotus“.

## Gut zu wissen {#hinweise}

- Die Seitenleiste bleibt nach dem Buchen offen und leer. Schließen mit Eingaben fragt „Bewegung noch buchen?“.
- Das Programm bucht zwei Bewegungen: negativ am Ausgang, positiv am Ziel. Charge und Ablaufdatum gehen mit. Zuerst ablaufende Chargen kommen zuerst.
- Die Menge muss größer als 0 sein. Ausgang und Ziel müssen verschiedene Lagerorte desselben Standorts sein.
- Das Nachfüllen gibt es erst, wenn der Standort mehr als einen Lagerort hat: [Lagerorte](hilfe:lager-lagerorte).
- Zwischen Standorten umbuchen: [An einen anderen Standort umbuchen](hilfe:lager-umbuchen).
- Nach einer Behandlung bucht der Knopf **Aufgefüllt** im Raumcheck dasselbe vom Hauptlager in den Raumschrank. Dabei tippt im Lager niemand etwas ein: [Raum nach der Behandlung prüfen](hilfe:kalender-raumcheck). Der Grund der Bewegung lautet „Raumcheck nach Termin“.
- Wie viel im Schrank liegen soll, steht bei den [Mindestmengen](hilfe:lager-lagerorte#mindestmengen) des Lagerorts.
