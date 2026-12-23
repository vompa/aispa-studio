---
art: ablauf
bereich: Lager
oberflaeche: verwaltung
rollen: inhaber, manager, leitung
seite: verwaltung
stichwoerter: Inventur, Bestand zählen, Zählung, Ist-Bestand, Bestand korrigieren, Jahresinventur, stocktake, inventory count, physical count, Zählliste, Zählliste drucken, Inventurliste, Inventurliste drucken, Zettel zum Zählen, count sheet, print stocktake
---

# Inventur buchen

Bei der Inventur den gezählten Bestand eines Lagerorts eintragen. Das Lager bucht den Unterschied zum bisherigen Bestand selbst. Es bucht nur an diesem Lagerort.

Standortleitung, Manager und Inhaber buchen die Inventur. Sie buchen in der Windows-App unter „Verwaltung“ › „Lager“ im Reiter **Inventur**. Vor dem Buchen fragt die Seite nach.

## Schritte {#schritte}

![Lager, Reiter Inventur mit Zählliste: Soll, Gezählt, Differenz, Wert](images/app/verwaltung-lager-inventur.png)

1. In der Verwaltung **Lager** öffnen, den Standort wählen und den Reiter **Inventur** öffnen.
2. Bei **Lagerort** den Ort wählen, der zu zählen ist.
   Das Feld ist Pflicht. Es gibt kein „Alle Lagerorte“.
3. Auf **Zählung starten** klicken. Die Zählliste zeigt je Material das **Soll**, ein Feld **Gezählt**, die **Differenz** und ihren **Wert**.
   AISPA Studio rechnet Differenz und Wert beim Eintippen aus.
4. Bei jedem gezählten Material die Menge unter **Gezählt** eintragen.
   Leere Felder bleiben unberührt.
   Mit **Soll ausblenden** sieht die zählende Person den Sollbestand nicht.
5. Auf **Inventur buchen** klicken und die Rückfrage mit **Inventur buchen** bestätigen.

Danach erscheint unten kurz „Inventur gebucht: N Positionen“. Passt die Zählung zum Bestand, erscheint stattdessen „Bestand stimmt, nichts zu buchen.“

## Zählliste und Inventurliste drucken {#pdf}

Zum Zählen mit Zettel gibt es die Zählliste. Nach dem Übernehmen einer Zählung gibt es die Inventurliste. Die Knöpfe **Zählliste drucken …** und **Inventurliste drucken …** öffnen jeweils eine Karte mit **Drucken** und **PDF speichern**. **Per Mail senden** gibt es dort nicht.

1. Im Reiter **Inventur** den Lagerort wählen.
   Vor der Zählung neben **Zählung starten** auf **Zählliste drucken …** klicken.
   `Zählliste-<Lagerort>-<Datum>.pdf` zeigt alle aktiven Materialien mit Einheit und Soll.
   Die Datei hat eine leere Spalte „Gezählt“ zum Hinschreiben.
   Dazu kommen die Unterschriftenzeilen „Gezählt von“ und „Geprüft von“.
2. Bei den wartenden Zählungen vom Handy auf **Übernehmen** klicken.
   Der Knopf **Inventurliste drucken …** steht dann unter der Überschrift der Zählung.
   - `Inventurliste-<Lagerort>-<Datum>.pdf` zeigt Material, Einheit, Soll, Gezählt, Differenz mit Vorzeichen und Wert.
   - Die Datei zeigt auch „Summe der Differenzen (n Positionen)“.
   - Die Datei zeigt nur gezähltes Material.
   - In der Kopfzeile steht „gezählt von <Name>“.

Die Zählliste gibt es auch als Datei mit Code. Im Lager das Menü **⋯** öffnen, **Exportieren** wählen und im Dialog **Zählliste** wählen. Die Datei lässt sich in Excel ausfüllen. Die ausgefüllte Datei lässt sich noch nicht einlesen. Die Zahlen trägt man in **Gezählt** ein. Mehr dazu: [Lagerartikel aus Excel importieren](hilfe:lager-import-export).

Ein Wechsel des Lagerorts ändert den Dateinamen. Nur Standortleitung, Manager und Inhaber drucken Zählliste und Inventurliste. Ohne das Recht steht am grauen Knopf „Die Inventur druckt nur die Standortleitung.“. Wie die Knöpfe arbeiten: [Dokumente drucken, speichern und senden](hilfe:dokumente-drucken-speichern-senden).

## Gut zu wissen {#hinweise}

- Die Zeile mit einem Handscanner schneller finden: [Mit dem Handscanner arbeiten](hilfe:lager#scanner).
- Das Lager bucht je Material, bei dem die Zahl vom Soll abweicht, eine Bewegung „Inventur“. Die Bewegung gilt am gewählten Lagerort. Die anderen Lagerorte bleiben unberührt.
- Der gezählte Bestand darf nicht negativ sein.
- Wer während der Zählung selbst eine Bewegung oder Lieferung bucht, verliert die Zählung nicht. Das Lager rechnet die Menge bei **Soll** und **Gezählt** ein. Ein Hinweis über der Liste nennt Material und Menge. War die Ware schon mitgezählt, die Menge unter **Gezählt** berichtigen.
- Kommt auf eine eigene Buchung keine Antwort, warnt die Zählung. Dann unter **Bewegungen** prüfen, ob die Buchung da ist.
- Buchungen anderer Personen während der Zählung rechnet das Lager nicht ein.
- Zählen geht auch am Handy. Die Leitung schließt die Zählung hier ab: [Inventur am Handy zählen](hilfe:lager-inventur-handy).
- Mehr zu Lagerorten: [Lagerorte](hilfe:lager-lagerorte).
- Die Inventur ist auch der einfachste Weg, den Anfangsbestand eines neuen Materials zu erfassen.
- Für einzelne Abgänge mit Grund, zum Beispiel Bruch, ist die Korrektur der passende Weg: [Korrektur buchen](hilfe:lager-korrektur-buchen).
