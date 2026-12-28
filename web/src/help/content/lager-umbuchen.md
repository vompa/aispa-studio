---
art: ablauf
bereich: Lager
oberflaeche: verwaltung
rollen: rezeption, leitung, inhaber, manager
seite: verwaltung
stichwoerter: umbuchen, Umbuchung, anderer Standort, Ware verschieben, Filiale beliefern, Material weitergeben, transfer, move stock, between locations
---
# An einen anderen Standort umbuchen

Eine Umbuchung nimmt Material von einem Lagerort des gewählten Standorts weg. Dasselbe Material bucht sie am Ziel zu.

Das Ziel ist das Hauptlager des Zielstandorts oder ein anderer Lagerort desselben Standorts. Für Lagerorte desselben Standorts ist [Nachfüllen](hilfe:lager-nachfuellen) der kürzere Weg.

## Schritte {#schritte}

![Bewegung buchen, Art Umbuchen: Von Lagerort, Ziel, Menge, Grund](images/app/verwaltung-lager-umbuchen.png)

1. In der Verwaltung **Lager** öffnen. Oben den Standort wählen, von dem das Material kommt.
2. Auf **Bewegung buchen** klicken. In der Seitenleiste die Art **Umbuchen** wählen.
3. Bei **Material** das Material wählen.
4. Bei mehreren Lagerorten bei **Von Lagerort** den Ausgang wählen.
5. Bei **Ziel** den Zielstandort oder einen Lagerort dieses Standorts wählen.
  Ein anderer Standort trägt den Zusatz „(ins Hauptlager)“. Das Material kommt dort ins Hauptlager.
6. **Menge** eintragen. Nach Wunsch einen **Grund** eintragen. Ohne Grund steht „Umbuchung“ in den Bewegungen.
7. Auf **Buchen** klicken. Unten erscheint kurz die Bestätigung mit Menge, Material, Ausgang und Ziel.

## Gut zu wissen {#hinweise}

- Die Seitenleiste bleibt nach dem Buchen offen und leer. Schließen mit Eingaben fragt „Bewegung noch buchen?“.
- Umbuchen geht nur, wenn es mehr als einen Standort oder Lagerort gibt. Die Menge muss größer als 0 sein.
- Charge und Ablaufdatum wandern mit. Zuerst geht die Ware weg, die zuerst abläuft.
- Die Umbuchung steht in den Bewegungen beider Seiten. Am Ausgang steht sie mit negativer Menge.
