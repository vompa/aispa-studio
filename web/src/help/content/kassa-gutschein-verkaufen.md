---
art: ablauf
aufbau: schritte
bereich: Kassa
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: kassa
stichwoerter: Gutschein verkaufen, Wertgutschein, Behandlungsgutschein, Einzweckgutschein, Mehrzweckgutschein, Geschenk, Geschenkgutschein, Gutscheincode, voucher, gift card, gift certificate, Gutschein drucken, Gutschein als PDF, Gutschein per Mail, Gutschein übergeben, Geschenkgutschein PDF, Gutscheinliste, Gutscheinliste drucken, offene Gutscheine, Restwerte, Verbindlichkeit, voucher list, voucher PDF
---
# Gutschein verkaufen

Die Kassa verkauft zwei Arten von Gutscheinen: einen **Wertgutschein** über einen frei gewählten Betrag und einen Gutschein für eine bestimmte **Behandlung**. AISPA Studio stellt den Code beim Bezahlen aus. Der Code steht auf dem Beleg.

## Voraussetzungen {#voraussetzungen}

- Rezeption, Standortleitung, Manager oder Inhaber.
- Ohne Verbindung geht der Verkauf nicht.
- Die Kassa ist offen, bei Bedarf mit einer offenen Rechnung. Ohne offene Rechnung legt die Kassa eine Rechnung für „Laufkundschaft“ an.

## Schritte {#schritte}

### 1. Wert eintragen

In der Kassa in der Spalte „Artikel und Gutscheine“ den Reiter „Gutscheine und Pakete“ wählen. Ist nur die schmale Leiste zu sehen, die Spalte zuerst aufklappen. Unter „Gutschein verkaufen“ den Wert eintragen, zum Beispiel `50`.

Für einen Behandlungsgutschein stattdessen in der Auswahl **Behandlung** die Behandlung aussuchen. Mehr dazu unter [Gutschein für eine Behandlung](hilfe:kassa-gutschein-verkaufen#behandlung).

![Kassa mit markiertem Feld Wert unter Gutschein verkaufen](images/app/gutschein-verkaufen-1.png)

### 2. Gutschein auf die Rechnung setzen

Auf **Wertgutschein verkaufen** klicken. Der Gutschein steht dann auf der offenen Rechnung.

![Kassa mit markiertem Knopf Wertgutschein verkaufen](images/app/gutschein-verkaufen-2.png)

### 3. Bezahlen

Die Zahlung eintragen und auf **Bezahlen und Beleg erstellen** klicken. Mehr dazu unter [Bezahlen](hilfe:kassa-bezahlen).

![Kassa mit markiertem Knopf Bezahlen und Beleg erstellen](images/app/gutschein-verkaufen-3.png)

## Was danach {#was-danach}

Auf dem Beleg steht unter „Ausgestellte Gutscheine“ der Code, zum Beispiel „Gutschein K7M3-Q9XA-B2CD“. Ein Code hat drei Blöcke zu vier Zeichen, ohne 0, O, 1, I und L. Hat der Gutschein ein Ablaufdatum, steht darunter „Einzulösen bis …“, siehe [Ablaufdatum](hilfe:kassa-gutschein-verkaufen#ablaufdatum).

Danach einen dieser Wege wählen:

- den Beleg drucken,
- den Gutschein als Geschenk-PDF drucken oder senden, siehe [Gutschein als PDF](hilfe:kassa-gutschein-verkaufen#pdf),
- den Code dem Gast mitgeben.

Zum Einlösen siehe [Gutschein einlösen](hilfe:kassa-gutschein-einloesen).

## Wenn etwas schiefgeht {#wenn-etwas-schiefgeht}

- Die Kassa verkauft Gutscheine immer zum vollen Wert: kein Rabatt, kein Kundenrabatt, kein Barzahlungsrabatt.
- Für einen Gutschein auf der Rechnung gibt es keine Teilzahlung.
- Ein Storno des Verkaufs geht nur, solange vom Gutschein nichts eingelöst ist: [Beleg stornieren](hilfe:kassa-beleg-stornieren).



## Gutschein für eine Behandlung {#behandlung}

1. Unter „Gutschein verkaufen“ in der Auswahl **Behandlung** die Behandlung aussuchen.
2. Auf **Behandlung verkaufen** klicken. Der Preis ist der Preis dieser Behandlung am Standort der Kassa.
3. [Bezahlen](hilfe:kassa-bezahlen). Auf dem Beleg steht unter „Ausgestellte Gutscheine“ „Gutschein … (Behandlung)“.

![Beleg mit Gutschein Klassische Massage als Position und Ausgestellte Gutscheine](images/app/kassa-beleg-gutschein.png)

## Ablaufdatum {#ablaufdatum}

Oben unter „Gutschein verkaufen“ steht das Feld **Einzulösen bis**. Das Feld gilt für Wertgutschein, Behandlungsgutschein und [Paket](hilfe:kassa-paket). Die Kassa belegt das Feld nach dem Land der Kassa vor:

- Deutschland: 31.12. des dritten Jahres nach dem Kauf. Ein Beispiel: Kauf am 09.11.2026 → 31.12.2029.
- Schweiz: fünf Jahre ab dem Kauf, zum Beispiel 09.11.2026 → 09.11.2031.
- Österreich: leer, also unbefristet.

Das Datum im Feld ist änderbar. Ein leeres Feld heißt unbefristet.

Liegt das Datum vor dieser Frist, steht unter dem Feld ein Hinweis. Ein Beispiel: „Kürzer als die übliche Frist bis 31.12.2029; eine kürzere Frist kann unwirksam sein.“ In Österreich steht bei jedem Datum „In Österreich sind Fristen unter 5 Jahren ohne Auszahlungsmöglichkeit unwirksam.“ Verkaufen geht in beiden Fällen.

Das Datum steht auf Beleg und Gutschein als „Einzulösen bis 31.12.2029“. Das Datum gilt beim [Einlösen](hilfe:kassa-gutschein-einloesen#fehler). Die Frist zählt ab dem Tag, an dem der Gutschein auf die Rechnung kommt. Online gekaufte Gutscheine bekommen dieselbe Frist. Die Mail mit dem Code nennt das Datum.

## Gutschein als PDF übergeben {#pdf}

Unter dem Beleg steht für jeden verkauften Gutschein eine eigene Zeile „Gutschein <Code> als Geschenk“. Die Zeile hat den Knopfblock **Drucken**, **PDF speichern** und **Per Mail senden** und den Knopf **Übergeben**.

- Das PDF `Gutschein-<Code>.pdf` ist eine A4-Seite zum Verschenken. Darauf stehen der Spa-Name groß, „Geschenkgutschein“ und der Wert oder die Behandlung.
- Das PDF zeigt den Code mit QR-Code, „Gültig bis“, „Einlösbar in“ mit den Standorten und „Ausgestellt am“. Ohne Ablaufdatum steht bei „Gültig bis“ „ohne Befristung“.
- **Per Mail senden** ist mit der Adresse der Käuferin vorbelegt. Hat der Beleg keinen Gast, bleibt das Feld leer. Dann die Adresse eintippen.
- Der Betreff der Mail lautet „Ihr Gutschein von <Spa>“.
- **Übergeben** vermerkt für die Gutscheinliste die persönliche Übergabe des Gutscheins. Danach steht „Gutschein … als übergeben vermerkt“.
- Nach einem Storno des Verkaufs steht auf dem PDF „Dieser Gutschein ist storniert und nicht mehr einlösbar.“.

Gutscheine drucken und senden darf, wer buchen oder Belege ansehen darf.

## Gutscheinliste drucken {#gutscheinliste}

Die Gutscheinliste zeigt alle Gutscheine des Standorts mit Werten, Status, Käufern und Versandvermerk. Am Ende steht die Summe der offenen Restwerte.

1. In der Kassa in der Kopfzeile das Menü **Ausgabe** öffnen. Auf **Gutscheinliste drucken oder als PDF speichern …** klicken. Es öffnet sich die Karte „Gutscheinliste“.
2. Bei Bedarf filtern: **Ausgestellt von** und **bis**, **Status** und die Haken **Läuft in 30 Tagen ab** und **Noch nicht versendet**. **Status** bietet Alle, aktiv, aufgebraucht, abgelaufen und storniert.
   „Noch nicht versendet“ zeigt Gutscheine ohne Versandvermerk, also weder per Mail gesendet noch gedruckt noch übergeben.
3. Auf **Drucken** oder **PDF speichern** klicken. **Per Mail senden** gibt es hier nicht.

![Kassa mit geöffneter Karte Gutscheinliste, Filtern und den Knöpfen Drucken und PDF speichern](images/app/kassa-gutscheinliste.png)

Das PDF `Gutscheinliste-<Standort>-<Datum>.pdf` ist A4 quer. Das PDF hat eine Zeile je Gutschein mit diesen Spalten: Code, Art, Ausgestellt, Ausgangswert, Restwert, Gültig bis, Status, Käufer, Empfänger, Kanal (Kassa oder Online) und Versand. Die Kopfzeile nennt die gewählten Filter.

Unten stehen „Offene Restwerte (Verbindlichkeit)“ mit Betrag und Zahl der aktiven Gutscheine. Unten stehen auch „Abgelaufen, noch nicht ausgebucht“ und ein Satz zur Berechnung. Bei vielen Gutscheinen geht die Tabelle über mehrere Seiten. Jede Seite wiederholt dann den Kopf der Tabelle.

Die Spalte „Versand“ zeigt, wie der Gutschein zum Gast kam:

- „Mail am <Datum>“ mit „an <Adresse>“
- „Zum Drucken geöffnet am <Datum>“
- „Übergeben am <Datum>“

Der Vermerk „Zum Drucken geöffnet“ entsteht, sobald der Druckdialog für den Gutschein aufgeht. Das gilt auch, wenn danach jemand auf **Abbrechen** klickt. Windows meldet nicht zurück, ob der Drucker den Gutschein gedruckt hat. Mit **noch nicht versendet** stehen nur Gutscheine ohne einen solchen Vermerk auf der Liste.

Die Gruppe im Menü sehen nur die Kassenaufsicht und Personen mit dem Recht „Berichte mit Beträgen“. „Kassenaufsicht“ heißt: jeden Beleg stornieren und Bargeld aus der Lade entnehmen. Für alle anderen fehlt der Eintrag im Menü. Drucken und Speichern sind gesperrt, wenn das Ende vor dem Beginn liegt. Die Meldung lautet dann „Das Ende darf nicht vor dem Beginn liegen.“ Wie die Knöpfe arbeiten, steht unter [Dokumente drucken, speichern und senden](hilfe:dokumente-drucken-speichern-senden).

## Gut zu wissen {#hinweise}

- Die Kassa verkauft Gutscheine immer zum vollen Wert: kein Rabatt, kein Kundenrabatt, kein Barzahlungsrabatt.
- Für einen Gutschein auf der Rechnung gibt es keine Teilzahlung.
- Der Wertgutschein ist beim Verkauf nicht steuerbar. Die Steuer auf die Leistung fällt erst beim Einlösen an.
- Beim Behandlungsgutschein fällt die Steuer schon beim Verkauf an.
- Ein Storno des Verkaufs geht nur, solange vom Gutschein nichts eingelöst ist.
- Einlösen: [Gutschein einlösen](hilfe:kassa-gutschein-einloesen).
