---
art: ablauf
bereich: Lager
oberflaeche: verwaltung
rollen: rezeption, leitung, inhaber, manager
seite: verwaltung
stichwoerter: Korrektur, Bruch, Schwund, kaputt, abgelaufen, ausbuchen, Abschreibung, Verlust, Ablaufdatum überschritten, write off, breakage, shrinkage, expired
---
# Bruch, Schwund oder Abgelaufenes ausbuchen

Eine Korrektur ändert den Bestand um eine Menge mit Vorzeichen und braucht immer einen Grund.

## Korrektur buchen {#korrektur}

![Bewegung buchen mit gewählter Art Korrektur, Menge −2 und Grund](images/app/verwaltung-lager-korrektur.png)

1. In der Verwaltung **Lager** öffnen und den Standort wählen.
2. Auf **Bewegung buchen** klicken und in der Seitenleiste die Art **Korrektur** wählen.
3. Bei **Material** das Material wählen.
4. Gibt es mehrere Lagerorte, bei **Lagerort** den Ort wählen.
   Es ist der Ort, an dem die Menge fehlt oder jemand sie gefunden hat.
5. Bei **Menge mit Vorzeichen** die Menge eintragen: negativ für Abgänge, positiv für Funde.
   Zum Beispiel −2 für Bruch.
6. Bei **Grund** den Grund eintragen, zum Beispiel „Bruch“.
7. Auf **Buchen** klicken. Unten erscheint kurz die Bestätigung mit Menge, Material und Lagerort.
   Ein Beispiel ist „Gebucht: 2 Stück Massageöl abgezogen, Hauptlager“. Bei Funden steht dort „hinzugefügt“.

## Abgelaufene Charge ausbuchen {#abgelaufen}

1. Im Reiter **Bestand** die Ansicht **Chargen** wählen und dort unter **Abgelaufen** die Zeile suchen. Die Zeile nennt den Lagerort der Charge (Lieferpartie mit eigener Nummer).
2. Auf **Ausbuchen** klicken. Das gibt es für Standortleitung, Manager und Inhaber.

AISPA Studio bucht den Rest der Charge als Korrektur aus. Nur diese Charge wird kleiner. Die Korrektur gilt am Lagerort der Charge mit dem Grund „Abgelaufen, Charge …“.

## Gut zu wissen {#hinweise}

- Die Seitenleiste bleibt nach dem Buchen offen und leer. Schließen mit Eingaben fragt „Bewegung noch buchen?“.
- Ohne Grund geht keine Korrektur. Die Menge darf nicht 0 sein.
- **Ablaufende Chargen** zeigt Chargen je Lagerort. Das sind Chargen, die abgelaufen sind oder innerhalb der Ablaufwarnung des Materials ablaufen. Ohne Angabe gelten 30 Tage.
- Eine Korrektur mit Minus geht von der Charge ab, die zuerst abläuft.
- AISPA Studio bucht den Verbrauch durch Behandlungen und Verkäufe selbst. Dafür keine Korrektur buchen.
