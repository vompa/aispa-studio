---
art: erklaerung
bereich: Berichte
oberflaeche: verwaltung
rollen: leitung, inhaber, manager
seite: verwaltung
stichwoerter: wie gerechnet, Berechnung, Formel, Definition, Kennzahl erklärt, Umsatz netto, Durchschnittsbon, Deckungsbeitrag, Auslastung, Stammgäste-Anteil, No-Show-Quote, Storno-Quote, entgangen, how figures are calculated, definition, calculation
---
# Wie die Kennzahlen gerechnet werden

Hier steht, wie AISPA Studio die Kennzahlen im Management rechnet. Die Bedienung beschreibt [Kennzahlen im Management ansehen](hilfe:berichte-kennzahlen-ansehen).

## So wird gerechnet {#rechnung}

Alle Kennzahlen gelten für den gewählten Standort und Zeitraum. AISPA Studio rechnet den Vergleichszeitraum genauso. Ein **Termin** zählt in dem Zeitraum, in dem er beginnt.

Umsätze kommen aus den Kassenbelegen des Standorts. Stunden kommen aus Kalender und Dienstplan. Netto heißt ohne Umsatzsteuer.

### Umsatz und Ertrag {#ertrag}

- **Umsatz brutto:** Summe aller Belegzeilen der Kassen des Standorts mit Belegdatum im Zeitraum. Die Summe enthält die Umsatzsteuer. Ein Storno zieht den Betrag wieder ab.
- **Umsatz netto:** dieselbe Summe ohne Umsatzsteuer. AISPA Studio rechnet die Umsatzsteuer je Steuersatz heraus.
- **Durchschnittsbon netto:** Umsatz netto geteilt durch die Zahl der Bons. Die Zahl der Bons ist die Zahl der Verkaufsbelege minus die Zahl der Stornobelege. Ein Stornobeleg ist ein Gegenbeleg, der einen Beleg aufhebt.
- **Umsatz ohne Gutscheinverkauf (netto):** Umsatz netto ohne die Zeilen, die Wertgutscheine verkaufen.
- **Durchschnittsbon ohne Gutscheinverkauf (netto):** dieser Umsatz geteilt durch die Bons, die nicht nur Wertgutscheine enthalten.
- **Gutscheine verkauft** und **Gutscheine eingelöst:** siehe [Gutscheine in den Kennzahlen](hilfe:berichte-kennzahlen-ansehen#gutscheine).
- **Deckungsbeitrag:** je Termin der kassierte Betrag netto minus die Vollkosten der Behandlung in seinem Monat. Termine ohne gerechnete Vollkosten zählen nicht mit. AISPA Studio zählt die Ergebnisse der übrigen Termine zusammen. Die Vollkosten sind alle Kosten einer Behandlung.
- **Deckungsbeitrag in Prozent**: Der Deckungsbeitrag im Verhältnis zum Umsatz derselben Termine.
- Beide Werte sieht nur, wer Beträge sehen und den Standort verwalten darf. Mehr dazu unter [Marge und Deckungsbeitrag](hilfe:berichte-kennzahlen-ansehen#marge-recht).
- **Umsatz je Dienststunde:** Umsatz ohne Gutscheinverkauf (netto) geteilt durch die geplanten Dienststunden am Standort.
- **Umsatz je Behandlungsstunde:** derselbe Umsatz geteilt durch die Stunden der Behandlungen.
- **Produktanteil am Umsatz:** Anteil der verkauften Artikel am Umsatz ohne Gutscheinverkauf.
- **Produktumsatz je Behandlung:** Artikelumsatz netto geteilt durch die Behandlungen.
- **Umsatz je Gast:** Umsatz ohne Gutscheinverkauf geteilt durch die Gäste.
- **Offene Gutscheine (heute):** Restwert aller aktiven Gutscheine, nicht je Standort. Die Kachel zeigt den Stand von heute und hat keinen Vergleich. Haben Gutschein und gewählter Standort verschiedene Währungen, gibt es keine Summe. Dann steht „Keine Summe: Standorte mit verschiedenen Währungen“.
- Hat der Betrieb mehr als einen Standort, steht auf dieser Kachel „ganzer Betrieb“. Das gilt auch im Bericht eines einzelnen Standorts. In PDF, Word und Excel steht der Zusatz in Klammern hinter dem Namen.

### Auslastung {#auslastung}

- **Behandlungen:** Zahl der Termine im Zeitraum ohne Termine mit „Nicht erschienen“ und ohne stornierte Termine.
- **Auslastung Personal:** Minuten dieser Termine geteilt durch die geplanten Dienstminuten am Standort, in Prozent.
- **Auslastung Räume:** belegte Raumminuten dieser Termine geteilt durch die Öffnungsminuten mal die Zahl der aktiven Räume. Das Ergebnis steht in Prozent.
- Die Raumminuten der Auslastung Räume enthalten Vorbereitung und Nachbereitung. Vorbereitung und Nachbereitung sind die Zeit vor und nach der Behandlung. In dieser Zeit sind Person und Raum gebunden.
- **Offene Anfragen (heute):** alle [offenen Nachrichten](hilfe:seite-anfragen#liste) der Terminannahme für den Standort, auch aus früheren Tagen. Nachrichten ohne erkannten Standort zählen mit. Stand von heute, ohne Vergleich.

### Gäste {#gaeste-rechnung}

- **Gäste:** Zahl der verschiedenen Gäste mit mindestens einem Termin, der stattfindet oder stattfand.
- **Neue Gäste:** Gäste, deren erster Termin überhaupt im Zeitraum liegt. Dabei zählen nur Termine, die weder storniert sind noch „Nicht erschienen“ tragen.
- **Stammgäste-Anteil:** Gäste ohne die neuen Gäste, geteilt durch alle Gäste, in Prozent.
- **Folgetermin gebucht:** Anteil der Gäste mit abgeschlossener Behandlung im Zeitraum, die einen späteren Termin haben. Der Termin liegt nach dem Zeitraum. Es zählt jeder spätere Termin, der weder storniert ist noch „Nicht erschienen“ trägt. Das gilt auch, wenn er inzwischen stattgefunden hat.
- **Abwandernde Stammgäste (heute):** siehe [Gäste](hilfe:berichte-kennzahlen-ansehen#gaeste). Stand von heute, ohne Vergleich.

### Ausfälle {#ausfaelle}

- **No-Show-Quote:** Termine mit „Nicht erschienen“ geteilt durch alle Termine des Zeitraums, in Prozent. Alle Termine sind die stattfindenden, die nicht erschienenen und die stornierten.
- **Storno-Quote:** stornierte Termine, auf dieselbe Weise gerechnet.
- **Entgangen durch No-Show**: Summe der Terminpreise (brutto) der Termine, zu denen der Gast nicht kam.
- **Entgangen durch Storno:** Summe der Terminpreise (brutto) der stornierten Termine.
- Weniger ist bei beiden besser. AISPA Studio zieht keine Ausfallgebühr ab.
