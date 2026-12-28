---
art: ablauf
bereich: Lager
oberflaeche: handy, verwaltung
rollen: therapeut, rezeption, leitung, inhaber, manager
seite: myday
stichwoerter: Lieferschein, Lieferschein fotografieren, Lieferung buchen, Lieferschein-Foto, delivery note, Inventur am Handy, Zählung vom Handy, Lager zählen, Handy zählen, Barcode scannen, Kamera, Wareneingang scannen, Zählung abschließen, Zählung übernehmen, count on phone, scan barcode
betrieb: server
---
# Inventur am Handy zählen

Im Spa das Material mit dem Handy am Regal zählen. Die Leitung schließt die Zählung danach in der Windows-App ab. Erst dann ändert sich der Bestand.

## Am Handy zählen {#zaehlen}

![Reiter Inventur mit Lagerort und Zählung starten](images/web/myday-count.png)

1. In **Mein Tag** den Reiter **Inventur** öffnen.
2. Den Lagerort wählen, zum Beispiel den Schrank eines Raums, und auf **Zählung starten** tippen.
   Hat jemand an diesem Lagerort schon begonnen, setzt **Zählung starten** dessen Zählung fort.
3. Bei jedem Material die Menge im Feld eintragen.
   Die Seite zeigt das Soll nicht, damit die Person zählt und nicht abschreibt.
4. Warten, bis neben dem Feld „Gespeichert“ steht.
   Jede Eingabe ist ein Zwischenstand. Ein zweites Handy sieht den Zwischenstand.
   Die Zählung geht beim Neuladen der Seite nicht verloren.
5. Auf **Abschicken** tippen und mit **Jetzt abschicken** bestätigen.
   Danach steht „Die Leitung schließt die Zählung ab.“ Die Felder sind gesperrt.

### Ohne Netz im Lagerraum {#ohne-netz}

Fällt die Verbindung beim Zählen aus, zählt die Person weiter. Das Handy merkt sich die Mengen. Es zeigt „N Mengen warten auf Verbindung.“ Sobald das Handy wieder Netz hat, sendet es die Mengen von selbst. Mit **Jetzt senden** geht das sofort.

- **Zählung starten** und **Abschicken** brauchen eine Verbindung. Abschicken geht erst, wenn keine Menge mehr wartet.
- Die gemerkten Mengen bleiben auch nach dem Schließen der Seite stehen. Wer die Zählung am selben Handy wieder öffnet, sieht die Mengen im Feld. Die Mengen gehen dann gleich hinaus.
- **Abmelden** löscht gemerkte Mengen. Meldet sich eine andere Person an diesem Handy an, sind die Mengen ebenfalls weg. Darum vor dem Abmelden warten, bis „Gespeichert“ dasteht.
- Neues Material per Scan hinzufügen geht nur mit Verbindung.

## Mit der Kamera scannen {#scan}

Statt in der Liste zu suchen, ist der Code auf der Verpackung zu scannen. Die Seite springt zur Zeile des Materials.

1. Auf **Kamera starten** tippen und die Freigabe der Kamera erlauben.
2. Den Barcode vor die Kamera halten.
   Das Handy springt in das Feld des Materials.
   Die Kamera bleibt an, bis die Person sie mit **Kamera beenden** ausschaltet.
   So ist gleich das nächste Material zu scannen.
3. Menge eintragen.

Liest das Handy keine Codes oder ist die Kamera nicht freigegeben, bleibt das Feld **Code eingeben**. Dort die Nummer unter dem Barcode tippen. Die Seite springt genauso zur Zeile. Gehört der Code zu keinem Material, meldet die Seite das.

## Wareneingang am Handy {#wareneingang}

Rezeption und Leitung buchen im Reiter **Wareneingang** gelieferte Ware. Dafür den Code scannen oder eintippen und auf **Suchen** tippen. Dann die Menge eintragen, bei Bedarf **Charge (optional)** und das Ablaufdatum. Zum Schluss auf **Wareneingang buchen** tippen. Therapeut:innen sehen diesen Reiter nicht.

## Lieferung zu einer Bestellung, mit Lieferschein-Foto {#lieferung}

Die Leitung bucht im Reiter **Lieferung** eine Lieferung zu einer offenen Bestellung. Den Reiter sieht nur, wer Standorte verwalten darf.

1. Bei **Bestellung** die Bestellung wählen.
   Zur Wahl stehen bestellte und teilweise gelieferte Bestellungen des Standorts.
2. Auf **Lieferschein fotografieren (optional)** tippen und den Lieferschein aufnehmen.
   Die KI liest den Lieferschein. Die KI trägt je Position Menge, Charge und Ablaufdatum ein.
   Dazu trägt die KI die Lieferscheinnummer ein.
3. Alle Mengen mit dem Lieferschein vergleichen.
   Steht bei einer Position „Bitte prüfen: …“, war die KI unsicher.
   Oder die Lieferung ist größer als die noch offene Menge.
4. Auf **Lieferung buchen** tippen. Erst dann ändert sich der Bestand.

- Die KI schlägt nur vor. Ohne den Knopf bucht AISPA Studio nichts.
- Die KI liest das Foto nur. AISPA Studio speichert das Foto nicht. Das Foto geht dazu an den KI-Dienst (Anthropic).
- Was auf dem Lieferschein steht, aber nicht zur Bestellung gehört, listet die Seite unter „Auf dem Lieferschein, aber nicht in dieser Bestellung“. Solche Ware ist im Reiter **Wareneingang** zu buchen.
- Ohne Foto geht es genauso: Mengen von Hand eintragen und buchen. Ist die KI nicht eingerichtet oder das Foto unlesbar, meldet die Seite das.
- Eine Position ohne Menge gilt als nicht geliefert. Die Bestellung bleibt dafür offen.
- In der Windows-App bucht jemand Lieferungen wie bisher unter **Verwaltung** › **Lager** bei der Bestellung. Dort gibt es kein Foto.

## Zählung in der Windows-App abschließen {#abschliessen}

1. In der Verwaltung **Lager** öffnen und den Reiter **Inventur** wählen.
   Über dem Lagerort steht „N Zählungen vom Handy warten“ mit Lagerort, zählender Person und Zeit.
2. In der gewünschten Zeile auf **Übernehmen** klicken.
   Die Zählliste zeigt das Gezählte, das Soll beim Zählen, die Differenz und den Wert.
3. Auf **Inventur buchen** klicken und mit **Inventur buchen** bestätigen.
   Das Lager bucht jede Abweichung als Inventur. Das Lager nimmt die Zählung aus der Liste.

- **Verwerfen** nimmt eine Zählung aus der Liste, ohne zu buchen. Ein Beispiel ist eine Zählung am falschen Lagerort.
- **Zurück** verlässt die übernommene Zählung. Die Zählung bleibt in der Liste.

Abschließen und verwerfen dürfen nur Personen mit dem Recht für den Standort.

## Gut zu wissen {#hinweise}

- Das Lager bucht den Unterschied zum Bestand beim Zählen. Lieferung, Verkauf und Verbrauch nach dem Zählen bleiben erhalten. Beispiel: 8 gezählt, danach 5 geliefert, neuer Bestand 13.
- Ein Hinweis über der übernommenen Zählung nennt, was seit dem Zählen gebucht wurde. War die Ware beim Zählen schon im Regal, die Zählung verwerfen und neu zählen.
- Hat jemand ein Material danach schon am Rechner neu gezählt, gilt die neuere Zählung. Der Hinweis nennt das Material, und das Lager bucht dafür nichts.
- Stimmt die Zählung am Rechner genau mit dem Soll überein, bucht das Lager nichts. Diese Zählung erkennt das Lager später nicht. Dann die Zählung vom Handy verwerfen.
- Am besten zählen, wenn keine Behandlung läuft. Den Verbrauch bucht das Lager erst zum Ende des Termins. Im Regal fehlt die Ware schon vorher.
- Beim Zählen ohne Verbindung merkt sich das Handy auch den Zeitpunkt.
- Die Windows-Inventur am Rechner bleibt: [Inventur buchen](hilfe:lager-inventur).
- Mit einem Handscanner am Rechner geht es schneller: [Lager, Mit dem Handscanner arbeiten](hilfe:lager#scanner).
- Das Rezept nennt, wie viel Material die Behandlungen brauchen. Die Inventuren zeigen, wie viel fehlt: [Lager, Verbrauch](hilfe:lager#verbrauch).
