---
art: ablauf
bereich: Berichte
oberflaeche: verwaltung
rollen: leitung, inhaber, manager
seite: verwaltung
stichwoerter: Ausgabe, Menü Ausgabe, Bericht drucken, Bericht als PDF, PDF speichern, per Mail senden, Bericht senden, Excel, Arbeitsmappe, Word, Word-Datei, Anmerkungen, CSV, Kennzahlen exportieren, Bericht für die Bank, Bericht für die Mappe, Bericht weitergeben, Datenbalken, Pivot, Export-Protokoll, Wochenbericht, Monatsbericht, report, export, print, pdf, docx, xlsx
---
# Bericht als Dokument ausgeben

Den Management-Bericht gibt es als PDF, als Word-Datei und als Excel-Arbeitsmappe. Alle drei entstehen aus denselben Zahlen wie die Seite.

Zeitraum, Vergleich und Standort sind die, die gerade gewählt sind.

## Das Menü Ausgabe {#menue}

![Management im Reiter Berichte mit dem Knopf Ausgabe in der Kopfzeile](images/app/verwaltung-berichte-management.png)

1. In der Windows-App unter „Verwaltung“ **Zahlen** öffnen und den Reiter **Berichte** wählen.
2. Im Abschnitt **Management** Standort, Zeitraum und **Vergleichen mit** einstellen ([Kennzahlen im Management ansehen](hilfe:berichte-kennzahlen-ansehen)).
3. In der Kopfzeile auf **Ausgabe** klicken.

Das Menü hat drei Gruppen:

- **Drucken …**, **Als PDF speichern** und **Per Mail senden …**: der Bericht als PDF. Die Einträge stehen erst, wenn der Bericht geladen ist.
- **Bericht (Excel)**, **Bericht (Word)** und **Kennzahlen (CSV)** (Textdatei mit einer Tabelle).
- Das Kästchen **Wochen- und Monatsbericht per Mail** bestellt den Bericht ab oder wieder an, nur für die eigene Person. Es steht nur für Inhaber, Manager und Standortleitung. Im Einzelplatz (AISPA Studio läuft nur auf einem PC, ohne Server) steht es nur mit eingerichtetem Mailversand (`Mail:Smtp:Host`). Mehr dazu unter [Bericht per Mail](hilfe:berichte-kennzahlen-ansehen#bericht-per-mail).

Zuletzt den Eintrag wählen. Nach dem Speichern einer Datei steht „Gespeichert: …“. Daneben öffnet **Ordner öffnen** den Ordner. Drucken, PDF und Mail melden sich mit einer kurzen Meldung.

Das Menü speichert, druckt oder sendet immer den ganzen Bericht. Der Bericht gilt für Standort, Zeitraum und Vergleich, die gerade gewählt sind. Es ist gleich, welcher Reiter offen ist. Nach einer Änderung von Standort, Zeitraum oder Vergleich den Eintrag neu wählen.

## Was in welcher Datei steht {#inhalt}

Alle Formate zeigen dasselbe:

- Titel mit Betrieb und Standort.
- Zeitraum und Vergleichszeitraum.
- „Erstellt am … von …“.
- Der Abschnitt „Das fällt auf“ mit den Auffälligkeiten und ihren Grenzwerten. Es gelten die [Grenzwerte des Standorts](hilfe:berichte-kennzahlen-ansehen#grenzwerte).
- Die Kennzahlen in ihren vier Gruppen. Dazu gehören Kennzahl, Einheit, Wert, Vergleichswert, Veränderung und Veränderung in Prozent.
- Der Verlauf.
- Die Tabellen: Wochentag und Tageszeit, Vorschau, Räume, Erlöskonten, Zahlungsarten, Personal, Behandlungen, Aktionen, Kanäle und Gäste.

Dazu kommen:

- No-Shows und Stornos je Person und je Behandlung.
- Die [Stornos unter 24 Stunden](hilfe:berichte-kennzahlen-ansehen#kurzfristig), wenn Gäste im Zeitraum storniert haben.
- Die Auslastung der Räume für die nächsten 14 Tage.
- Mit dem Recht auf die Kundenliste die Gäste mit No-Show oder Storno.
- Mit dem Recht auf die Kundenliste die Gäste ohne Folgetermin.
- Mit „Berichte mit Beträgen“ die [Umsatzsteuer je Satz](hilfe:berichte-kennzahlen-ansehen#umsatzsteuer) und die [Kassendifferenz je Tag](hilfe:berichte-kennzahlen-ansehen#kassendifferenz).
- Mit dem passenden Recht die [Lohnkosten](hilfe:berichte-kennzahlen-ansehen#lohnkosten).
- Mit dem passenden Recht die Tage im [Krankenstand](hilfe:berichte-kennzahlen-ansehen#krankenstand). Das PDF aus **Per Mail senden** enthält sie nicht.
- Mit „Berichte mit Beträgen“ die [offenen Gutscheine](hilfe:berichte-kennzahlen-ansehen#gutscheinliste) mit gekürztem Code. Das PDF aus **Per Mail senden** enthält die Liste nicht.

Bei Quoten steht die Veränderung in Prozentpunkten. Die Ausgabe enthält immer den ganzen Bericht, gleich welcher Reiter auf der Seite offen ist. In PDF und Word stehen lange Listen am Ende: Gäste und offene Gutscheine. Der Wochen- und Monatsbericht per Mail hat weiter den bisherigen Aufbau mit den Alarmen.

**PDF:** A4 hoch, zum Beispiel `Management-Bericht-Wien-2026-11-01-bis-2026-11-26.pdf`.

- Der Verlauf steht als graue Balken mit dem Wert daneben. Umsatz und Auslastung haben Prozent, die Balken sind von 0 bis 100 % lang.
- Ein Abschnitt ohne Zeilen nennt „Keine Einträge im Zeitraum.“
- Das PDF ist schwarz-weiß und druckt auf jedem Drucker sauber.

**Excel:** eine Arbeitsmappe, zum Beispiel `Bericht_2026-11-01_bis_2026-11-26.xlsx`, mit einem Blatt je Abschnitt:

- **Übersicht**
- **Verlauf**
- **Erlöskonten**
- **Zahlungsarten**
- **Personal**
- **Behandlungen**
- **Aktionen**
- **Räume**
- **Wochentage**
- **Kanäle**
- **Vorschau**
- **Gäste**
- **No-Shows, Stornos je Person**
- **No-Shows, Stornos je Behandlung**
- Mit Einträgen: **Stornos unter 24 Stunden**
- **Räume, nächste 14 Tage**
- Mit dem Recht dazu und mit Einträgen: **Kassendifferenz je Tag**, **Umsatzsteuer je Satz**, **Nicht steuerbar**, **Lohnkosten**, **Offene Gutscheine** und **Krankenstand**
- Mit dem Recht auf die Kundenliste: **Gäste mit No-Show oder Storno** und **Gäste ohne Folgetermin**
- **Hinweise**, mit eingeschaltetem Vergleich davor **Vergleich mit Spas**

Weitere Angaben zur Mappe:

- Rechts neben der Übersicht stehen Betrieb, Standort, Zeitraum und Vergleich. Dort steht auch, wer die Datei wann erstellt hat.
- Jedes Blatt hat eine fixierte Kopfzeile mit Filter. Beträge sind echte Zahlen. Anteile stehen im Prozentformat.
- Auslastung und Umsatz haben graue Datenbalken. Die Veränderung hat graue Pfeile.
- Der Verlauf eignet sich als Grundlage für eigene Pivot-Tabellen.
- Der Ausdruck ist A4 quer, mit der Kopfzeile auf jeder Seite.

**Word:** ein Dokument auf A4 hoch zum Weiterarbeiten, zum Beispiel `Management-Bericht-Wien-2026-11-01-bis-2026-11-26.docx`.

- Der Inhalt ist der des PDFs. Der Verlauf steht aber als Tabelle, und es gibt keine Diagramme.
- Nach jeder Kennzahlen-Gruppe steht „Anmerkungen:“ mit einem leeren Absatz für eigene Notizen.
- Kopf und Fuß tragen Betrieb, Standort und „Seite 1 von 3“.
- Die Schrift ist Arial. Word füllt die Seitenzahl beim Öffnen.

**Kennzahlen (CSV):** nur die Kennzahlen mit Wert, Vergleichswert und Einheit, für andere Programme.

- Die CSV-Datei hat keine Auffälligkeiten, keine Tabellen und keinen Verlauf.

Der **Vergleich mit anderen Spas** steht in Excel, PDF, Word und **Per Mail senden**. Das gilt nur mit dem Häkchen **Mit anderen Spas vergleichen** auf der Seite ([Mit anderen Spas vergleichen](hilfe:berichte-mit-anderen-spas-vergleichen)).

## Drucken, speichern und senden {#pdf}

**Drucken …**, **Als PDF speichern** und **Per Mail senden …** arbeiten wie bei jedem anderen Dokument der App. Dazu gehören Druckdialog, Speicherdialog und Rückfrage vor dem Senden. Die Schritte stehen unter [Dokumente drucken, als PDF speichern und per Mail senden](hilfe:dokumente-drucken-speichern-senden). Beim Bericht gilt zusätzlich:

- Die Mail an eine Person geht nur an die Adresse, die im Feld **An** steht. Das Feld enthält schon die eigene Mailadresse, nie die einer anderen Person.
- Betreff mit Standort und Zeitraum und ein kurzer Text mit Gruß sind schon eingetragen.
- Mit dem Anhang darf die Mail höchstens 5 MB groß sein.

## Wer was sieht {#rechte}

Jede Datei zeigt nur, was die Person auf der Seite auch sieht:

- **Beträge:** Ohne das Recht „Berichte mit Beträgen“ fehlen alle Beträge und die Anteile daraus. In Excel fehlen auch die Blätter **Erlöskonten** und **Zahlungsarten**. Mehr zum Recht: [Berichte mit Beträgen](hilfe:zugaenge#berichte-mit-betraegen). Anzahlen, Auslastung und Quoten bleiben.
- **Gäste:** **Beste Gäste** und **Abwandernde Stammgäste** stehen mit Namen nur, wenn die Person die Kundenliste sehen darf. Sonst fehlt in Excel das Blatt **Gäste**.
- **Gesundheitsdaten** stehen in keiner Datei.

## KI-Text in der Datei {#ki}

Zwei Texte der KI können im Bericht stehen. Jeder Text hat den Hinweis, dass er von der KI stammt:

- **Kommentar der KI:** Er steht in PDF und Word, wenn die Seite ihn zeigt ([Kommentar der KI](hilfe:berichte-kennzahlen-ansehen#ki-kommentar)).
- **Übernommene Auswertung:** Wer in der Seitenleiste **In den Bericht übernehmen** gewählt hat, hat die Auswertung im Bericht. Das gilt für **Drucken …**, **Als PDF speichern**, **Per Mail senden …**, **Bericht (Excel)** und **Bericht (Word)**. In Excel steht sie auf dem Blatt **Hinweise**. In **Kennzahlen (CSV)** steht sie nicht. Ändern sich Standort, Zeitraum oder Vergleich, gilt die Übernahme nicht mehr ([Bericht mit KI auswerten](hilfe:berichte-mit-ki-auswerten#uebernehmen)).

Der Bericht per Mail kommt montags und am Monatsersten. Er hat das PDF im Anhang, aber keine Auswertung der KI.

## Export-Protokoll {#protokoll}

Das Export-Protokoll nennt jede gespeicherte, gedruckte oder gesendete Datei. Es nennt Format, Zeitraum und Person. Bei einer Sendung steht auch die Adresse dort. Das gilt für PDF, Word, Excel und CSV. Wer das Speichern abbricht, hinterlässt keinen Eintrag.

Inhaber und Manager sehen das Protokoll im **Verlauf**: bei **Alle Arten** **Exporte und Importe** ankreuzen, siehe [Seite „Verlauf“](hilfe:seite-verlauf).

## Wenn etwas schiefgeht {#wenn-etwas-schiefgeht}

- **Drucken …**, **Als PDF speichern** und **Per Mail senden …** fehlen im Menü: Der Bericht ist noch nicht geladen. Kurz warten oder den Zeitraum prüfen.
- „Nicht gespeichert: …“ oder „Das Dokument kam nicht an.“ steht als rote Meldung in der Kopfzeile des Berichts. Das Kreuz schließt die Meldung. Danach noch einmal wählen.
- Die Word-Datei zeigt „Seite 1 von 1“ statt der echten Zahl: Word füllt die Seitenzahl beim Öffnen oder Drucken. Ein Betrachter ohne Word zeigt „Seite 1 von 1“.
