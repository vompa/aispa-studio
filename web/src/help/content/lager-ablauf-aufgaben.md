---
art: ablauf
bereich: Lager
oberflaeche: verwaltung
rollen: inhaber, manager, leitung
seite: verwaltung
stichwoerter: bald ablaufend, Ablauf, MHD, Haltbarkeit, Aufgaben, Abverkauf, Abverkaufsliste, Ablaufwarnung, abgelaufen, expiry, sell off, expiring batches, Ablaufliste, Ablaufliste drucken, Ablaufliste als PDF, MHD-Liste, print expiry list
---
# Bald ablaufende Chargen abarbeiten

Die Ansicht **Chargen** im Reiter **Bestand** zeigt, welche Chargen bald ablaufen. Die Ansicht zeigt außerdem, was davon noch zu verkaufen ist und was schon abgelaufen ist.

## Schritte {#schritte}

![Der Bestand des Lagers in der Ansicht „Chargen“](images/app/verwaltung-lager-chargen.png)

1. In der Windows-App unter „Verwaltung“ **Lager** öffnen.
   Den Reiter **Bestand** wählen und bei **Ansicht** die Option **Chargen** wählen.
   Die Zahl in Klammern, zum Beispiel „Chargen (2)“, nennt die offenen Chargen.
2. Unter **Bald ablaufend** stehen Material, Charge, Lagerort, Ablaufdatum und Menge. Der Code steht klein unter dem Material, wenn es einen hat.
   Was zuerst abläuft, steht zuerst.
3. Unter **Abverkaufsliste** stehen die bald ablaufenden Chargen mit Produkt und Preis.
   Die Kassa kann diese Chargen verkaufen.
4. Unter **Abgelaufen** auf **Ausbuchen** klicken, sobald die Charge entsorgt ist.

## Ablaufliste drucken {#pdf}

In der Ansicht **Chargen** steht ganz oben die Karte „Ablaufliste“ mit dem Knopf **Ablaufliste als PDF**.

1. Auf **Ablaufliste als PDF** klicken. Darunter erscheint die Wahl **Zeitraum**.
   Zur Wahl stehen 7, 14, 30, 60 und 90 Tage. Vorgewählt sind 30 Tage.
2. Den Zeitraum wählen und auf **Drucken** oder **PDF speichern** klicken.
   **Per Mail senden** gibt es hier nicht.

Das PDF `Ablaufliste-<Standort>-<Datum>.pdf` trägt den Titel „Ablaufliste: nächste 60 Tage“ oder den gewählten Zeitraum. Das PDF zeigt Material, Charge, Lagerort, Ablaufdatum, Frist und Menge. Die Frist steht als „heute“ oder „noch 5 Tage“. Was zuerst abläuft, steht zuerst. Abgelaufenes steht nicht darauf.

Läuft in dem Zeitraum keine Charge ab, steht „In diesem Zeitraum läuft keine Charge ab.“. Die Ablaufliste drucken nur Standortleitung, Manager und Inhaber. Wie die Knöpfe arbeiten: [Dokumente drucken, speichern und senden](hilfe:dokumente-drucken-speichern-senden).

## Gut zu wissen {#hinweise}

- Hat jemand im Team die Zuständigkeit Lager, meldet der Kalender dieser Person bald ablaufende Chargen. Die Leitung bekommt diese Meldung dann nicht. Siehe [Zuständigkeiten und Zertifikate](hilfe:zustaendigkeiten-zertifikate#lager).
- Eine Aufgabe verschwindet, sobald die Charge verbraucht oder ausgebucht ist. Einen Haken zum Abhaken gibt es nicht.
- Wann eine Charge als bald ablaufend gilt, legt die **Ablaufwarnung in Tagen** am Material fest. Ohne Angabe sind es 30 Tage.
- Jeder gebuchte Abgang geht von der Charge ab, die zuerst abläuft. Verbrauch und Verkauf merken sich die Charge. Die Liste zeigt je Charge den Rest.
- Abgelaufenes steht nie auf der Abverkaufsliste.
- Die Aufgaben sehen Standortleitung, Manager und Inhaber.
