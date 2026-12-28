---
art: einstellung
bereich: Lager
oberflaeche: verwaltung
rollen: leitung, inhaber, manager
seite: verwaltung
stichwoerter: Lagerort, Lagerorte, Hauptlager, Standardlager, Schrank, Raumschrank, Verkaufsregal, Regal, Wagen, Mindestmenge, Raum nachfüllen, storage location, shelf, cabinet, stock room
---
# Lagerorte

Ein Lagerort ist ein Platz, an dem Material liegt. Lagerorte sind:

- das Hauptlager
- der Schrank eines Behandlungsraums
- das Verkaufsregal an der Rezeption
- ein Wagen

Jeder Standort hat sein Hauptlager (das Standardlager). Dazu sind bis zu neun weitere Lagerorte möglich. Höchstens 10 Lagerorte sind es zusammen. Der Bestand eines Standorts ist die Summe seiner Lagerorte. Bedarfsprüfung, Bestellvorschlag und Lagerwert rechnen weiter mit dem ganzen Standort.

Lagerorte pflegen dürfen Inhaber, Manager und Standortleitung an ihren Standorten. Der Ort in der Windows-App ist „Verwaltung“ › „Lager“ › **Einrichtung** › **Lagerorte**. Links steht die Liste, rechts das Formular. **Neuer Lagerort** über der Liste legt einen weiteren Lagerort an.

![Die Seite „Einrichtung“ des Lagers mit den Lagerorten](images/app/verwaltung-lager-einrichtung.png)

## Lagerorte anlegen und ändern {#lagerorte}

1. In der Verwaltung **Lager** öffnen und bei mehreren Standorten den **Standort** wählen.
   Auf **Einrichtung** klicken und **Lagerorte** wählen.
2. In der Liste einen Lagerort wählen oder auf **Neuer Lagerort** klicken.
3. **Name**, **Art** und bei Bedarf **Raum**, **Beschreibung** und **Mindestmengen** eintragen.
4. Auf **Speichern** klicken. Neben den Knöpfen erscheint kurz „Gespeichert“.

Liste und Formular rollen getrennt. Der Knopf **Speichern** bleibt dabei sichtbar.

**Verwerfen** nimmt ungespeicherte Änderungen zurück. Der nächste Abschnitt zeigt das Entfernen eines Lagerorts.

## Lagerort entfernen {#entfernen}

Das Menü **⋯** im Kopf der Karte hat zwei Einträge: **Nicht mehr verwenden** und **Löschen …**. Das Hauptlager hat kein Menü. Es gehört zum Standort.

1. Den Lagerort in der Liste wählen und im Kopf der Karte auf **⋯** (Weitere Aktionen) klicken.
2. **Löschen …** wählen. AISPA Studio prüft, ob am Lagerort etwas hängt.
3. Hat der Lagerort keine Bewegungen, fragt AISPA Studio „„Name“ löschen?“.
   Mit **Löschen** ist der Lagerort weg.
4. Hat der Lagerort Bewegungen, steht im Dialog „„Name“ lässt sich nicht löschen“ mit der Zahl der Lagerbewegungen.
   Die Bewegungen bleiben für die Nachvollziehbarkeit erhalten.
   Mit **Nicht mehr verwenden** erscheint der Lagerort nicht mehr als Ziel beim Nachfüllen und Umbuchen.
   Der Bestand des Lagerorts bleibt sichtbar.

![Der Dialog „lässt sich nicht löschen“ mit der Zahl der Lagerbewegungen und dem Knopf „Nicht mehr verwenden“](images/app/verwaltung-lager-lagerort-loeschen-dialog.png)

**Nicht mehr verwenden** ist umkehrbar: Den Lagerort wählen, **Aktiv** einschalten und speichern.

### Name {#name}

Hier steht der Name des Lagerorts in Auswahllisten und im Bestand. Beispiele sind „Schrank Lotus“ und „Keller“. Das Feld ist Pflicht. Es hat höchstens 60 Zeichen. Je Standort ist jeder Name nur einmal erlaubt.

### Art {#art}

Die Art nennt, wofür der Lagerort da ist. Davon hängt ab, wohin AISPA Studio selbst bucht:

- **Hauptlager**: gibt es je Standort genau einmal. Es entsteht mit dem Standort.
- Das Hauptlager ist umbenennbar, aber weder löschbar noch ausschaltbar. Wareneingang und Lieferungen kommen ins Hauptlager.
- **Raum**: der Schrank eines Behandlungsraums. Ist eine Behandlung in diesem Raum abgeschlossen, bucht das Lager das Material von hier ab. Ist hier nicht genug da, bucht es vom Hauptlager ab.
- **Verkauf**: das Verkaufsregal. Verkäufe an der Kassa buchen vom ersten aktiven Verkaufsregal des Standorts ab. Ein Storno bucht dorthin zurück. Ohne Verkaufsregal gilt das Hauptlager.
- **Sonstiger Ort**: alles andere, zum Beispiel ein Wagen oder ein Keller. AISPA Studio bucht dort nichts selbst.

### Raum {#raum}

Das Feld gilt nur bei der Art „Raum“. Es nennt den Behandlungsraum des Standorts, zu dem der Schrank gehört. Pro Raum gibt es höchstens einen Lagerort. Ohne Raum bucht AISPA Studio von diesem Schrank nichts ab.

### Beschreibung {#beschreibung}

Hier steht eine kurze Notiz für das Team, zum Beispiel „Regal im Keller, Schlüssel bei der Rezeption“. Die Notiz hat höchstens 160 Zeichen. Das Feld ist freiwillig.

### Aktiv {#aktiv}

Ist der Lagerort ausgeschaltet, erscheint er nicht mehr als Ziel beim Nachfüllen und Umbuchen. Sein Bestand bleibt sichtbar. Inventur oder Korrektur bauen diesen Bestand ab. Das Hauptlager bleibt immer aktiv.

## Mindestmengen {#mindestmengen}

Je Lagerort ist zu jedem Material eine Mindestmenge möglich. Ein Beispiel ist „Massageöl 500 ml“ im Schrank eines Raums. Liegt der Bestand dort darunter, zeigt der Bestand des Lagerorts die Zeile mit „unter Minimum“. Dann aus dem Hauptlager nachfüllen: [Nachfüllen](hilfe:lager-nachfuellen).

- **Mindestmenge hinzufügen** fügt eine Zeile hinzu. Das Kreuz rechts entfernt die Zeile.
- Ohne Eintrag gilt am Lagerort kein Mindestwert.
- Der **Mindestbestand je Standort** beim Material bleibt davon unberührt und gilt für die Summe aller Lagerorte.
- Die **Höchstmenge** in derselben Zeile ist freiwillig. Die Höchstmenge ist nicht kleiner als die Mindestmenge. Die Höchstmengen aller Lagerorte zusammen sind das Ziel des [Bestellvorschlags](hilfe:lager-bestellen#rechnung).
- Die Mindestmenge darf leer bleiben. Als 0 zählt eine leere Mindestmenge.

### Raumausstattung {#raumausstattung}

Bei einem Lagerort der Art **Raum** sind die Mindestmengen die Raumausstattung. Die Raumausstattung ist das, was im Schrank des Raums liegen soll. Ein Beispiel: „Massageöl neutral 500 ml, Handtücher 6 Stück, Einweg-Liegenauflage 10 Stück“.

Nach jeder Behandlung zeigt die Raumpflege, was darunter liegt. Das Team füllt aus dem Hauptlager nach: [Raum nach der Behandlung prüfen](hilfe:kalender-raumcheck). Ohne Eintrag gibt es für den Raum keinen Raumcheck.

### Von Raum übernehmen {#uebernehmen}

Die Raumausstattung ist nicht für jeden Raum einzeln zu tippen. Dafür gibt es unter den Mindestmengen die Auswahl **Lagerort** und den Knopf **Von Raum … übernehmen**.

1. Den Lagerort wählen, der die gewünschten Mindestmengen schon hat.
   Zur Auswahl stehen nur Lagerorte mit Mindestmengen.
2. Auf **Von Raum … übernehmen** klicken. Unten erscheint kurz „Mindestmengen übernommen“.

Die Mindestmengen des gewählten Lagerorts ersetzen die vorhandenen Mindestmengen des aktuellen Lagerorts. Die Mindestmengen sind sofort gespeichert. Der Knopf ist erst aktiv, wenn keine ungespeicherten Änderungen offen sind. Einzelne Zeilen bleiben danach änderbar. Das dürfen Inhaber, Manager und Standortleitung.
