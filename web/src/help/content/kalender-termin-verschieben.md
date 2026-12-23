---
art: ablauf
aufbau: schritte
bereich: Kalender
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: kalender
stichwoerter: verschieben, verlegen, umbuchen, umlegen, später, früher, andere Uhrzeit, andere Person, anderer Raum, anderer Tag, ziehen, Drag and Drop, Pfeiltasten, rückgängig, Strg+Z, passt nicht, Vorbereitung ändern, Nachbereitung ändern, Zeiten je Termin, Puffer, Verspätung, kommt später, zu spät, verspätet, late, move, reschedule, drag, undo
---
# Termin verschieben

Einen Termin im Kalender ziehen oder mit Alt + Pfeiltasten verschieben. Für einen anderen Tag den Termin über das Terminfenster verschieben oder in der [7-Tage-Ansicht](hilfe:kalender-sieben-tage) ziehen.

Der Termin steht sofort an der neuen Stelle. AISPA Studio prüft im Hintergrund, ob Person, Raum und Gerät frei sind.

## Voraussetzungen {#voraussetzungen}

- Rezeption, Standortleitung, Manager oder Inhaber.
- Der Termin ist gebucht oder eingecheckt. AISPA Studio verschiebt keine erledigten, nicht erschienenen oder stornierten Termine.
- Für einen anderen Tag, die Tastatur oder eine ganze Buchung: siehe die Abschnitte weiter unten.

## Schritte {#schritte}

### 1. Termin fassen

Den Termin mit der Maus fassen. Ist das Verschieben erlaubt, zeigt der Mauszeiger über dem Termin eine Hand.

![Kalender mit markiertem Termin von Brigitte Müller](images/app/termin-verschieben-1.png)

### 2. An die neue Zeit ziehen

Den Termin an die neue Uhrzeit oder in die Spalte einer anderen Person ziehen.

Eine Vorschau zeigt Uhrzeit und Spalte. Darüber und darunter zeigt sie in Grau die gebundene Zeit mit Vorbereitung und Nachbereitung. Vorbereitung und Nachbereitung sind die Zeit vor und nach der Behandlung. In dieser Zeit sind Person und Raum gebunden.

Beim Ziehen und in der Buchungsvorschau springt der Beginn in Schritten von 5 Minuten. Alt + Pfeil nach oben oder unten verschiebt in Schritten von 15 Minuten.

Abbrechen: Vor dem Loslassen **Esc** drücken oder mit der Maus aus dem Kalender hinausfahren. Hinausfahren geht über die Zeitleiste, die Kopfzeile oder an den Rand des Fensters. Das Ziehen bricht dann ab, der Termin bleibt an seinem Platz.

![Kalender mit markierter Vorschau des Termins an der neuen Stelle](images/app/termin-verschieben-2.png)

### 3. Loslassen

Die Maustaste loslassen. Unten erscheint eine Meldung mit **Rückgängig**, zum Beispiel „Verschoben auf 10:00“. An einem anderen Tag nennt die Meldung den Wochentag, zum Beispiel „Verschoben auf Do 10:00“.

Person und Raum stehen nicht in der Meldung, sondern sind im Kalender zu sehen. Die Meldung verschwindet nach 8 Sekunden, solange die Maus nicht darüber steht.

![Meldung unten in der App mit dem Knopf Rückgängig](images/app/termin-verschieben-3.png)

## Was danach {#was-danach}

Die alte Zeit gilt als frei. AISPA Studio schreibt dann passenden Gästen auf der [Warteliste](hilfe:kalender-warteliste).

Solange die Meldung steht, nimmt [Rückgängig](hilfe:kalender-termin-verschieben#rueckgaengig) die Verschiebung zurück.

Ändert sich nur die Vor- oder Nachbereitung, siehe [Zeiten je Termin](hilfe:kalender-termin-verschieben#zeiten-je-termin).

## Wenn etwas schiefgeht {#wenn-etwas-schiefgeht}

- Lehnt AISPA Studio ab, kehrt der Termin an die alte Stelle zurück. Das passiert zum Beispiel, wenn Person, Raum oder Gerät belegt sind.
  - Dazu steht unten „Nicht verschoben: …“ mit der Begründung. Belegte Zeiträume nennt die Meldung in Ortszeit des Standorts, zum Beispiel „Zeitraum ist belegt. Termin · 11:00–11:50 · Clara Fischer“.
- AISPA Studio verschiebt keine erledigten, nicht erschienenen oder stornierten Termine, eingecheckte aber schon.
- Auf einen vergangenen Tag verschiebt AISPA Studio keinen Termin, auch keine ganze Buchung. Im Tageskalender geht das Ziehen und das Verschieben mit Alt + Pfeiltasten nur innerhalb des angezeigten Tages. In der [7-Tage-Ansicht](hilfe:kalender-sieben-tage) geht es auch auf einen anderen Tag.
- Das Feld „Tag“ im Terminfenster nimmt nur heute oder einen späteren Tag an. Bei einem vergangenen Tag sind **−1 Tag** und **Verschieben** gesperrt, mit dem Hinweis „Verfügbar für heute oder einen späteren Tag.“
- Hat jemand den Termin inzwischen an einem anderen Arbeitsplatz geändert, verschiebt AISPA Studio nicht. Oben steht dann „Nicht verschoben“ mit „Der Termin wurde inzwischen an einem anderen Arbeitsplatz geändert. Bitte den aktuellen Stand prüfen.“ Der Kalender zeigt den Termin so, wie ihn der andere Arbeitsplatz gespeichert hat.
- Die Regel zum anderen Arbeitsplatz gilt auch im Terminfenster. Sie betrifft dort Zeiten, Notiz, Stornieren, Status und Zurücknehmen. Die Meldung steht dann oben im Terminfenster.
- Nach einer Änderung an einem anderen Arbeitsplatz die eigene Änderung bei Bedarf neu eingeben.
- Fehlermeldungen bleiben stehen, bis jemand sie mit dem Kreuz schließt.
- **V** auf einem markierten, gebuchten Termin öffnet die Verschieben-Karte im Terminfenster, siehe [anderer Tag](hilfe:kalender-termin-verschieben#anderer-tag). Bei eingecheckten Terminen und gemeinsamen Buchungen zeigt die Taste nur einen Hinweis zum Verschieben.
- Ohne Verbindung merkt AISPA Studio die Verschiebung vor, siehe [Arbeiten ohne Verbindung](hilfe:kalender-offline).

## Mit der Tastatur {#tastatur}

1. Den Termin anklicken, um ihn zu markieren.
2. **Alt+↑** verschiebt ihn um eine Viertelstunde früher, **Alt+↓** um eine Viertelstunde später.
3. **Alt+←** oder **Alt+→** verschiebt ihn in die Nachbarspalte (andere Person oder anderer Raum).

## Andere Person oder anderer Raum {#andere-person}

- In der Ansicht **Team** ändert das Ziehen in eine andere Spalte die Person. Der Raum bleibt, wenn er zur neuen Zeit frei ist. Sonst wählt AISPA Studio einen passenden anderen Raum.
- In der Ansicht **Räume** ändert das Ziehen den Raum, nicht die Person. Mehr dazu unter [Raumansicht](hilfe:kalender-raumansicht).

## Rückgängig {#rueckgaengig}

Die Meldung steht 8 Sekunden unten. In dieser Zeit **Rückgängig** anklicken oder **Strg+Z** drücken. Meldungen ohne den Knopf **Rückgängig** stehen nur 5 Sekunden. Nach **Rückgängig** geht der Termin an die alte Stelle zurück.

Ist die alte Stelle inzwischen belegt, steht oben im Kalender „Nicht zurückgenommen“. Die Meldung nennt den Grund und hat den Knopf **Erneut versuchen**.

Hat jemand den Termin inzwischen an einem anderen Arbeitsplatz geändert, steht dort „Nicht zurückgenommen“ ohne **Erneut versuchen**. Der Kalender zeigt den Termin dann so, wie ihn der andere Arbeitsplatz gespeichert hat.

![Meldung nach dem Verschieben mit Rückgängig](images/app/kalender-verschoben.png)

## An einen anderen Tag {#anderer-tag}

Im Tageskalender geht das Ziehen und das Verschieben mit Alt + Pfeiltasten nur innerhalb des angezeigten Tages. In der [7-Tage-Ansicht](hilfe:kalender-sieben-tage) geht es auch auf einen anderen Tag. Für einen anderen Tag im Tageskalender:

1. Den Termin anklicken. Rechts öffnet sich das Terminfenster.
2. Auf **Verschieben …** klicken, den Knopf über die volle Breite unter dem Hauptknopf.
   Anderer Weg: Bei markiertem Termin **V** drücken.
3. Bei „Tag“ das Datum eintippen, zum Beispiel `21.10.2026`, kurz auch `21102026` oder `21.10.`.
   Anderer Weg: Mit **+1 Tag**, **+1 Woche** oder **−1 Tag** weiterzählen, im Feld auch mit **↑ ↓**.
   Bei „Beginn“ die Uhrzeit eintippen, zum Beispiel `14:00` oder `1400`. Ungültiges meldet das Feld, siehe [Felder ausfüllen](hilfe:kalender-tastenkuerzel#felder).
4. Auf **Verschieben** klicken. Der Kalender springt auf den neuen Tag und markiert den Termin. Unten steht die Meldung mit **Rückgängig**.

![Termin auf einen anderen Tag verschieben](images/app/kalender-anderer-tag.png)

- Person und Raum bleiben, wenn sie zur neuen Zeit frei sind. Sonst wählt AISPA Studio passende. Die Meldung nennt die neue Person und den neuen Raum.
- Das Verschieben auf einen anderen Tag gibt es nur für gebuchte Einzeltermine. Eine gemeinsame Buchung verschiebt AISPA Studio nur als Ganzes, siehe unten. Ein eingecheckter Termin bleibt an seinem Tag.

## Paar oder Spa-Tag {#gemeinsam}

Einzelne Termine einer gemeinsamen Buchung mit der Maus ziehen wie jeden Termin. Die ganze Buchung auf einmal verschieben:

1. Einen Termin der Buchung anklicken.
2. Im Kasten der Buchung den neuen Beginn eintippen, zum Beispiel `15:00`. Der Kasten hat die Überschrift **Paar**, **Spa-Tag** oder **Gruppe · n Gäste**.
3. Auf **Ganze Buchung verschieben** klicken. Alle Termine der Buchung verschieben sich um dieselbe Zeit, am selben Tag.

- Das geht nur, solange noch niemand der Gruppe eingecheckt ist.

## Gast kommt später {#verspaetung}

Ruft ein Gast an, dass er später kommt:

1. Rechtsklick auf den Termin › zum Beispiel **Kommt 15 Min. später**. Es gibt 5, 10 und 15 Minuten.
   Kommt der Gast noch später, den Termin [auf eine andere Zeit verschieben](hilfe:kalender-termin-verschieben#tastatur).
2. Der Termin bleibt an seiner Zeit stehen, auch wenn der Beginn schon vorbei ist. Die Karte zeigt „kommt 10:45“. Bei einem kurzen Termin steht das anstelle der Uhrzeit. Als überfällig gilt der Termin erst ab dieser Zeit.

Die Meldung unten bestätigt die Verspätung, zum Beispiel „Brigitte Müller kommt 15 Min. später (10:45)“.

![Gast kommt später: Meldung unten, „kommt 10:45“ am Termin](images/app/kalender-verspaetung.png)

- AISPA Studio verkürzt und verschiebt den Termin nicht. Der Preis bleibt.
- **Doch pünktlich** im selben Menü nimmt die Verspätung zurück.
- Nach dem Verschieben des Termins ist die Verspätung erledigt.
- Der Gast kann die Verspätung auch selbst melden: auf seiner Terminseite und im Kundenbereich unter „Meine Termine“. Die Terminseite erreicht er über den Link aus der Bestätigung oder Erinnerung.
- Auf der Terminseite und unter „Meine Termine“ steht der Knopf **Ich komme später**. Er bietet 5, 10, 15, 20 und 30 Minuten. Er steht dort ab drei Stunden vor dem Termin bis 15 Minuten nach Beginn.
- Eine Meldung des Gastes zeigt der Kalender sofort wie eine Meldung der Rezeption.

## Vor-/Nachbereitung je Termin ändern {#zeiten-je-termin}

Jeder Termin trägt seine eigene Vorbereitung und Nachbereitung. Beim Buchen kommen sie von der Behandlung.

Ein Gast mit dem Kennzeichen „Braucht mehr Zeit“ bekommt dazu 10 Minuten **Puffer** (zusätzliche Zeit nach der Nachbereitung). Der Puffer steht getrennt im Streifen, in der Infokarte und im Terminfenster, zum Beispiel „Nachb. 10 · Puffer 10 Min.“. Die Infokarte erscheint, wenn die Maus auf dem Termin steht.

So bindet ein einzelner Termin mehr oder weniger Zeit davor oder danach:

1. Den Termin anklicken. Rechts öffnet sich das Terminfenster.
2. Im **Zeitbalken** unter der Uhrzeit auf den Abschnitt **Vorbereitung** oder **Nachbereitung** klicken. Der Zeiger zeigt dort eine Hand.
   Anderer Weg: Auf **Mehr** und dann auf **Zeiten dieses Termins ändern …** klicken.
   Anderer Weg: Rechtsklick auf den Termin oder einen Streifen, dann **Zeiten dieses Termins ändern …**.
3. Bei **Vorbereitung (min)** und **Nachbereitung (min)** die Minuten eintippen oder mit den Pfeilen in 5er-Schritten ändern. Erlaubt sind 0 bis 120. Die Felder zeigen zuerst die Werte des Termins.
4. Auf **Übernehmen** klicken. **Abbrechen** oder **Esc** lässt alles, wie es war.

![Vor- und Nachbereitung eines Termins ändern](images/app/kalender-panel-zeiten.png)

- AISPA Studio prüft mit den neuen Minuten, ob Person, Raum und Gerät frei sind. Person, Raum, Gerät und Startzeit bleiben dabei gleich.
- Passen die neuen Minuten nicht, bleibt der Termin unverändert. Unten steht dann „Zeiten nicht geändert: …“ mit der Begründung. Ein Beispiel: Die längere Vorbereitung überschneidet sich mit dem Termin davor.
- Der Puffer bleibt, wie er ist.
- Weichen die Minuten von der Behandlung ab, zeigen Terminfenster und Infokarte „(geändert)“ dahinter.
- Das Verschieben rechnet mit den Minuten des Termins. Eine spätere Änderung der Behandlung im Katalog gilt nur für neue Buchungen.
- Die Änderung der Zeiten gilt für gebuchte und eingecheckte Termine. Ändern dürfen alle, die buchen dürfen: Rezeption, Standortleitung, Manager, Inhaber.
- Bei Paar und Spa-Tag gelten geänderte Zeiten je Termin, nicht für die ganze Buchung.

## Gut zu wissen {#hinweise}

- Verschieben dürfen Rezeption, Standortleitung, Manager und Inhaber.
- Ohne Verbindung merkt AISPA Studio die Verschiebung vor. Am Termin steht dann „vorgemerkt“.
- Ohne Verbindung prüft AISPA Studio die Verschiebung erst beim Abgleich. **Rückgängig** gibt es dann nicht. Mehr dazu unter [Arbeiten ohne Verbindung](hilfe:kalender-offline).
- Nach dem Verschieben eines Termins gilt die alte Zeit als frei. AISPA Studio schreibt dann passenden Gästen auf der [Warteliste](hilfe:kalender-warteliste).
- Der Gast bekommt keine Nachricht über die neue Zeit. Die Terminerinnerung nennt später den neuen Beginn, wenn das Spa sie eingeschaltet hat. Die Zusage des Gastes über den Link („Ich komme“) gilt dann nicht mehr.
- Fällt eine Person aus, verschiebt der [Ausfall-Assistent](hilfe:kalender-krankmeldung) alle ihre Termine auf einmal.
