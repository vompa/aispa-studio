---
art: einstellung
bereich: Kosten
oberflaeche: verwaltung
rollen: inhaber, manager, leitung
seite: verwaltung
---
# Kosten

Die Seite „Kosten“ zeigt, was eine Behandlung an einem Standort wirklich kostet. Darunter stehen die Kostensätze, aus denen sich diese Vollkosten ergeben.

Die Seite sehen nur Personen mit dem Recht „Berichte mit Beträgen“ ([Berichte mit Beträgen](hilfe:zugaenge#berichte-mit-betraegen)). Der Grund: Beträge und Stundensätze sind vertraulich. Inhaber, Manager und Backoffice haben das Recht immer. Standortleitung und Rezeption haben es nur, wenn es ihnen vergeben ist. Ändern dürfen Inhaber, Manager und Standortleitung. Alle anderen lesen nur. Alle Beträge sind netto, ohne Umsatzsteuer.

Einen Teil der Beträge sieht nur, wer zusätzlich den Standort verwaltet. Das sind Materialkosten, Vollkosten, Marge und Deckungsbeitrag. Der Grund: Daraus ließe sich der Einkaufspreis errechnen. Den Standort verwalten Inhaber, Manager und Standortleitung. Das Backoffice und die Rezeption sehen dort einen Strich und einen Hinweis. Die Mengen, die übrigen Kosten und die Termine bleiben sichtbar.

Fehlt einem Material der Preis in der Währung des Standorts, fehlen dieselben Beträge. Die Behandlung nennt dann das Material.

## Vollkosten pro Behandlung {#berechnung}

Oben **Standort** und **Monat** wählen. Die Tabelle zeigt jede aktive Behandlung des Standorts. Voraussetzung ist: Die Behandlung kann am Standort in mindestens einem aktiven Raum stattfinden. Ein Klick auf den Namen der Behandlung klappt die Rechnung auf. Sie zeigt je Zeile Kostenart, Betrag und Rechenweg. Darunter führt **Material pflegen** zum Material in den Stammdaten (die festen Angaben des Betriebs).

Wie sich die Vollkosten (alle Kosten einer Behandlung) je Termin zusammensetzen und wie die Sätze entstehen: [Wie die Vollkosten gerechnet werden](hilfe:kosten-wie-gerechnet).

Die übrigen Spalten:

- **Preis netto**: der Preis der Behandlung an diesem Standort ohne Umsatzsteuer. Das Land für den Steuersatz kommt von der ersten aktiven Kassa des Standorts. Ohne Kassa gilt Österreich.
- **Marge zum Listenpreis**: Preis netto minus Vollkosten, dahinter in Prozent vom Nettopreis. AISPA Studio hebt einen negativen Wert hervor.
- **Termine**: Termine dieser Behandlung im gewählten Monat, ohne stornierte und nicht erschienene. Auch noch kommende Termine des Monats zählen mit.
- **Deckungsbeitrag**: für jeden dieser Termine der tatsächlich gebuchte Nettopreis minus Vollkosten, zusammengezählt.

Fehlt eine Angabe, steht unter dem Namen der Behandlung ein Hinweis. Beispiele sind:

- „Kein Material erfasst.“
- „Kein Stundensatz für das Personal.“
- „Keine Öffnungszeiten im Monat.“
- „Mietanteil fehlt für: …“
- „Kein Stundensatz für die Raumpflege.“

Mit 0 rechnet AISPA Studio dann den Teil, dem die Angabe fehlt. Über der Tabelle steht dann ein Hinweis, wie vielen Behandlungen Angaben fehlen.

Die Vollkostenrechnung ist eine Auswertung für die Leitung. Sie ändert keine Preise, keine Belege und keine Buchhaltung.

## Kostensätze des Standorts {#kostensaetze}

Diese Sätze gelten nur für den oben gewählten Standort. Die Sätze wirken sofort auf die Vollkosten aller Behandlungen dort. **Speichern** (Strg+S) sichert die Sätze. Beträge stehen netto in der Währung des Standorts, ab 0 und mit höchstens zwei Nachkommastellen. Ein leeres Feld zählt als 0.

### Raumpflege pro Stunde (€) {#raumpflege-pro-stunde}

Hier steht, was eine Stunde Reinigung kostet. Das sind die Arbeitgeberkosten der Person, die den Raum zwischen zwei Terminen herrichtet. Standard ist 0.

- AISPA Studio rechnet mit der Raumpflege-Zeit des Raums. Die Zeit steht bei „Raumpflege in Minuten“ unter „Verwaltung“ › „Betrieb“ › „Standorte & Räume“.
- Bleibt der Satz 0, obwohl Räume eine Raumpflege-Zeit haben, erscheint der Hinweis „Kein Stundensatz für die Raumpflege.“.

### Standard-Stundensatz Personal (€) {#standard-stundensatz}

Arbeitgeberkosten pro bezahlter Stunde für alle Personen, die unter „Personal“ keinen eigenen Satz haben. Standard ist 0.

- Ist weder ein eigener noch ein Standardsatz da, erscheint „Kein Stundensatz für das Personal.“.

### Gemeinkosten pro Monat (€) {#gemeinkosten}

Alle monatlichen Kosten, die keinem Raum direkt gehören, zum Beispiel Rezeption, Energie, Versicherung oder Software. Standard ist 0.

- AISPA Studio verteilt die Gemeinkosten wie die Miete auf die nutzbaren Raumminuten. Hier gilt das für alle aktiven Räume des Standorts zusammen.
- Eine Behandlung trägt also umso mehr Gemeinkosten, je länger sie einen Raum belegt.

### Geplante Raumauslastung (%) {#raumauslastung}

Das ist der Anteil der Öffnungszeit, in dem ein Raum im Schnitt wirklich belegt ist. Erlaubt sind 1 bis 100. Standard ist 70.

- Je niedriger die Auslastung, desto weniger Minuten tragen Miete und Gemeinkosten. Dann ist der Raum- und Gemeinkostenanteil je Termin höher.
- Die Zahl ist eine Planannahme. Die Software misst sie hier nicht nach.

### Produktive Arbeitszeit (%) {#produktive-arbeitszeit}

Das ist der Anteil der bezahlten Arbeitszeit, den Behandlungen nutzen. Der Rest sind Pausen ohne Gast, Leerlauf, Besprechungen und Ähnliches. Erlaubt sind 1 bis 100. Standard ist 75.

- AISPA Studio teilt die Personalkosten einer Behandlung durch diesen Anteil. Bei 75 % kostet eine Stunde Behandlung also so viel wie 1,33 bezahlte Stunden.

## Räume {#raeume}

Eine Zeile je aktivem Raum des Standorts. Jede Zeile hat ihr eigenes „Speichern“. Beträge netto in der Währung des Standorts, ab 0, höchstens zwei Nachkommastellen.

### Miete und Nebenkosten pro Monat (€) {#miete}

Der Anteil an Miete und Betriebskosten, der auf diesen Raum entfällt, pro Monat. Standard ist 0.

- Daraus rechnet AISPA Studio den Mietanteil je Minute, siehe „Vollkosten pro Behandlung“. Bleibt der Betrag 0, nennt die Tabelle den Raum unter „Mietanteil fehlt für:“.

### Pflegematerial je Reinigung (€) {#pflegematerial}

Das ist, was eine Reinigung des Raums an Material kostet. Beispiele sind frische Wäsche, Reinigungsmittel und Einwegauflagen. Standard ist 0.

- Der Betrag kommt bei jeder Behandlung in diesem Raum einmal zur Raumpflege dazu.

## Personal {#personal}

Eine Zeile je aktiver Person mit Arbeitszeiten an diesem Standort. In die Zeile kommen die Arbeitgeberkosten pro bezahlter Stunde, also Bruttolohn samt Lohnnebenkosten. Es gilt die Währung des Standorts. Erlaubt sind höchstens zwei Nachkommastellen.

Die Liste braucht „Berichte mit Beträgen“. Dazu muss man den Standort verwalten oder Personalunterlagen lesen dürfen. Das sind Inhaber, Manager, Backoffice und die Standortleitung mit diesem Recht. Die Rezeption sieht auch mit diesem Recht statt der Liste den Hinweis „Stundensätze je Person sind für dich nicht freigegeben.“

### Stundensatz einer Person {#stundensatz-person}

- Ein eigener Satz gilt für diese Person an allen Standorten.
- Ein leeres Feld mit „Speichern“ entfernt den eigenen Satz. Dann gilt der „Standard-Stundensatz Personal“ des jeweiligen Standorts.
- Die Sätze stehen nur hier. Die Sätze gehen in die Vollkosten ein, aber nicht in die Lohnverrechnung.

## Material je Behandlung {#material}

Das Material je Termin einer Behandlung steht nicht hier, sondern bei der Behandlung: **Verwaltung** › **Behandlungen**, Bereich **Material**. In der Windows-App ist das der Bereich **Durchführung** mit der Gruppe **Material je Termin**. In der Tabelle öffnet **Material pflegen** diese Stelle. Die Vollkosten rechnen mit dieser Liste. Alle Angaben dazu stehen unter [Behandlungen, Material](hilfe:behandlungen#material).
