---
art: ablauf
aufbau: schritte
bereich: Kassa
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: kassa
stichwoerter: Tagesabschluss, Kassenabschluss, Z-Bericht, X-Bericht, Zwischenbericht, Kassensturz, Bargeld zählen, Kassa zählen, Differenz, Fehlbetrag, Überschuss, Soll-Bestand, end of day, cash count, Z report, closing, Tagesabschluss als PDF, Tagesabschluss drucken, Abschluss abheften, Kassenabschluss PDF, closing as PDF, frühere Abschlüsse, alter Tagesabschluss, alten Abschluss drucken, Abschluss nachdrucken, past closings
---
# Tagesabschluss

Am Ende des Tages das Bargeld in der Lade zählen und den Tagesabschluss speichern. AISPA Studio speichert den Tagesabschluss unveränderlich.

Der Tagesabschluss heißt auch Z-Bericht. Er schließt den Zeitraum seit dem letzten Abschluss dieser Kassa ab.

## Voraussetzungen {#voraussetzungen}

- Jede Person, die kassieren darf, auch die Rezeption.
- Alle Zahlungen sind einem Beleg zugeordnet. Ist am Kartenterminal eine Zahlung genehmigt, aber keinem Beleg zugeordnet, geht kein Abschluss.
- Die richtige Kassa ist gewählt.

## Schritte {#schritte}

### 1. Kassenlade öffnen

In der Kassa oben **Kassenlade & Abschluss** wählen. Dabei prüfen, ob die richtige Kassa gewählt ist.

![Kassa mit markiertem Reiter Kassenlade und Abschluss](images/app/tagesabschluss-1.png)

### 2. Zwischenbericht ansehen

Links steht der „Zwischenbericht seit dem letzten Abschluss“. Der Bericht zeigt:

- den Zeitraum mit Zahl der Belege und Stornos und den Umsatz
- „Zahlungsarten“
- „Steuern“
- „Erlöskonten“
- „Bargeld in der Lade“ mit dem **Soll-Bestand**

„Bargeld in der Lade“ nennt Anfangsbestand, Bar eingenommen, Einlagen und Entnahmen.

Das Bargeld in der Lade zählen.

Der Soll-Bestand ist das Bargeld, das laut Kassa in der Lade sein muss. Er ist der Anfangsbestand plus Bar eingenommen plus Einlagen minus Entnahmen. „Erlöskonten“ teilen den Umsatz auf die Konten der Buchhaltung auf.

![Kassa mit markiertem Zwischenbericht seit dem letzten Abschluss](images/app/tagesabschluss-2.png)

### 3. Gezählten Bestand eintragen

Rechts unter „Tagesabschluss“ bei „Gezählter Bestand“ den gezählten Betrag eintragen. Darunter erscheint „Stimmt mit dem Soll überein“ oder zum Beispiel „Differenz −1,50 €“. Bei einer Differenz in „Notiz, z. B. Grund einer Differenz“ den Grund eintragen. Beim Wechsel der Kassa werden beide Felder leer, denn jede Kassa hat ihre eigene Lade.

![Kassa mit markiertem Feld Gezählter Bestand und angezeigter Differenz](images/app/tagesabschluss-3.png)

### 4. Tagesabschluss durchführen

Auf **Tagesabschluss durchführen** klicken. Die Kassa lädt den Bericht noch einmal neu und fragt „Tagesabschluss durchführen?“. Der Text nennt die Folge: Der Abschluss ist danach unveränderlich gespeichert.

Weicht der gezählte Bestand vom Soll ab, steht dort die aktuelle Differenz. Ein Beispiel: „Differenz zum Soll: −174,20 €“.

Auf **Abschließen** klicken. Das geht auch bei einer Differenz. Eine Notiz ist dafür nicht nötig. **Abbrechen** oder Esc speichert nichts. Der gezählte Bestand bleibt dann stehen.

![Kassa mit markiertem Knopf Tagesabschluss durchführen](images/app/tagesabschluss-4.png)

## Was danach {#was-danach}

Links steht nun „Tagesabschluss gespeichert“ mit „Keine Differenz“ oder der gespeicherten Differenz.

Ein gespeicherter Abschluss ist nicht änderbar. Fehlt danach noch eine Buchung, gehört sie in den nächsten Abschluss. Der Buchhaltungsexport bucht die Differenz auf die Konten für [Kassenfehlbetrag und -überschuss](hilfe:buchhaltung#kassenfehlbetrag).

Wechselgeld für morgen: Der gezählte Bestand bleibt als Anfangsbestand in der Lade. Geld zur Bank als Entnahme buchen: [Einlage oder Entnahme](hilfe:kassa-einlage-entnahme). Die Entnahme sehen nur Standortleitung, Manager und Inhaber. Die Rezeption sieht nur die Einlage. Die Standortleitung bucht die Entnahme.

## Wenn etwas schiefgeht {#wenn-etwas-schiefgeht}

- „Kartenzahlung über … ist genehmigt, aber noch keinem Beleg zugeordnet: zuerst kassieren oder am Terminal stornieren.“ Erst den Beleg erstellen oder die Zahlung stornieren: [Offene Kartenzahlungen](#offene-kartenzahlungen). Dann erneut abschließen.
- Die Differenz in der Rückfrage weicht von der Anzeige links ab: Seit dem Öffnen kam ein Beleg dazu. Es gilt die Zahl der Rückfrage, denn sie rechnet mit dem frisch geladenen Bericht. Falls nötig, auf **Abbrechen** klicken und den Bestand neu zählen.
- Fehlt der gezählte Bestand oder ist er nicht gültig, markiert **Tagesabschluss durchführen** das Feld rot. Der Knopf nennt dann, was fehlt. Die Kassa schließt nichts ab.
- Eine falsche Buchung vor dem Abschluss: den Beleg [stornieren](hilfe:kassa-beleg-stornieren).

## Offene Kartenzahlungen {#offene-kartenzahlungen}

Ist bei einer Kartenzahlung noch etwas offen, steht beim Tagesabschluss die Karte „Offene Kartenzahlungen“. Jede Zeile zeigt Betrag, Uhrzeit und Terminal.

- „Genehmigt, nicht storniert“: **Erneut stornieren** schickt das Storno noch einmal an das Terminal.
- „Storno läuft am Terminal“: auf die Antwort des Geräts warten.
- „Am Terminal, noch ohne Ergebnis“: Die Verbindung oder die App wurde unterbrochen. Die Kassa schickt den Auftrag nicht noch einmal. Am Terminal den letzten Beleg prüfen.
- „Gutschrift läuft am Terminal“: auf die Antwort des Geräts warten.
- „Gutschrift fehlgeschlagen“: direkt am Terminal gutschreiben.

**Von Hand vermerken** sehen nur Personen mit Kassenaufsicht. Vorher am Gerät prüfen: Die Zahlung ist storniert, nicht belastet oder gutgeschrieben. Dann den Grund eintragen und **Vermerken** wählen. Die Kassa bucht dabei nichts am Terminal. Ist ein Storno oder eine Gutschrift ungewiss, zuerst am Terminal prüfen. Bei Bedarf dort ausführen. Erst danach vermerken.

Lehnt das Gerät nach dem Vermerk noch ab, zählt die Ablehnung. Die Zahlung steht dann wieder offen.

## Zwischenstand ohne Abschluss {#zwischenstand}

Der Bericht links ist jederzeit ein Zwischenstand. Der Zwischenstand heißt auch X-Bericht. Für den Zwischenstand **Kassenlade & Abschluss** öffnen und den Bericht ansehen, ohne etwas einzutragen. Ein erneuter Klick auf **Kassenlade & Abschluss** lädt den Stand neu.

## Frühere Abschlüsse {#fruehere-abschluesse}

Jeder gespeicherte Tagesabschluss bleibt abrufbar. Nötig ist das Recht „Berichte mit Beträgen“. Ohne das Recht ist der Knopf gesperrt und nennt es.

1. Unter **Kassenlade & Abschluss** auf **Frühere Abschlüsse** klicken. Rechts öffnet sich die Liste dieser Kassa, der neueste Abschluss steht oben. Jede Zeile zeigt Datum, Uhrzeit, Umsatz und Differenz.
2. Einen Abschluss wählen. Links steht dann „Tagesabschluss vom …“ mit allen Zahlen.
3. Unten in der Liste **Drucken** oder **PDF speichern** wählen.

Die Liste zeigt zuerst 60 Abschlüsse. **Ältere laden** holt die nächsten.

Das Kreuz oder Esc schließt die Liste. Links steht wieder der vorige Bericht. Ein eingetragener gezählter Bestand bleibt erhalten.

![Kassa mit der Liste Frühere Abschlüsse und einem gewählten Tagesabschluss](images/app/kassa-fruehere-abschluesse-1100.png)

## Tagesabschluss als PDF {#pdf}

Sobald der Abschluss gespeichert ist, steht rechts die Karte „Tagesabschluss als PDF“ mit **Drucken** und **PDF speichern**. Das PDF ist zum Abheften gedacht. Per Mail senden geht nicht. Ältere Abschlüsse stehen unter [Frühere Abschlüsse](#fruehere-abschluesse).

- Die Datei heißt `Tagesabschluss-<Kassa>-<JJJJ-MM-TT>.pdf`.
- **Drucken** öffnet den Druckdialog von Windows, nicht den Bondrucker. Danach steht kurz „Druckdialog geöffnet“.
- Das PDF zeigt den Zeitraum. Dazu zeigt es die Belege von … bis … mit Zahl der Verkäufe und Stornos.
- Das PDF zeigt auch die Summen je Zahlart mit dem Umsatz gesamt und die Steuern. Es zeigt die Kassenlade mit Soll-Bestand, gezähltem Bestand und Differenz.
- Notiz, Einlagen und Entnahmen mit Grund stehen darunter.
- Zum Schluss stehen zwei Unterschriftenzeilen, „Gezählt von“ und „Geprüft von“.
- Ohne das Recht „Berichte mit Beträgen“ ist der Block gesperrt. Der Hinweis am Knopf nennt das Recht.
- Das Recht haben Inhaber, Manager und Backoffice immer. Standortleitung und Rezeption haben es nur, wenn es ihnen gegeben ist: [Berichte mit Beträgen](hilfe:zugaenge#berichte-mit-betraegen).

Wie Drucken und Speichern im Einzelnen arbeiten, steht unter [Dokumente drucken, speichern und senden](hilfe:dokumente-drucken-speichern-senden).

## Gut zu wissen {#hinweise}

- Den Tagesabschluss darf jede Person machen, die kassieren darf, auch die Rezeption.
