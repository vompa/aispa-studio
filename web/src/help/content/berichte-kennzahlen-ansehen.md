---
art: ablauf
bereich: Berichte
oberflaeche: verwaltung
rollen: leitung, inhaber, manager
seite: verwaltung
stichwoerter: Management, Cockpit, Kennzahlen, KPI, Umsatz, Umsatzsteuer, Mehrwertsteuer, Steuersatz, Gutscheinliste, Ablaufdatum, abgelaufene Gutscheine, Stornos unter 24 Stunden, kurzfristige Absagen, Krankenstand, Krankentage, sick leave, Kassendifferenz, Fehlbetrag, Lohnkosten, Personalkosten, VAT, labor cost, Auslastung, No-Show, Storno-Quote, Durchschnittsbon, Stammgäste, neue Gäste, Folgetermin, Marge, Vollkosten, Deckungsbeitrag, Umsatz je Dienststunde, Produktanteil, Umsatz je Gast, entgangener Umsatz, Verlauf, Diagramm, Datumsachse, Werteskala, Arbeitszeit laut Dienstplan, Grenzwerte einstellen, Schwellwerte, offene Pakete, Wochentag, Tageszeit, schwache Zeiten, Räume, Kanal, Online-Buchung, beste Gäste, abwandernde Stammgäste, Vorschau, gebuchter Umsatz, Erlöskonto, Kostenstelle, Personal, Alarme, Vorperiode, Vormonat, Vorjahr, Vergleich, Schnellwahl, Eigener Zeitraum, Veränderung, Pfeil, Export, Ausgabe, Excel, Arbeitsmappe, Word, Bericht exportieren, Anmerkungen, Datenbalken, Pivot, CSV, PDF, Drucken, Bericht drucken, per Mail senden, Bericht senden, Kennzahlen exportieren, wie läuft das Geschäft, revenue, utilization, dashboard, figures
---
# Kennzahlen im Management ansehen

Der Abschnitt „Management“ im Reiter „Berichte“ zeigt auf einem Bildschirm, wo im Betrieb etwas auffällt. Er zeigt Umsatz, Auslastung, Personal, No-Shows und Stornos eines Standorts für einen Zeitraum.

Jede dieser Zahlen steht neben einem Vergleichszeitraum. Die Einzelheiten stehen in Reitern darunter.

## Zeitraum wählen {#zeitraum}

1. In der Windows-App unter „Verwaltung“ **Zahlen** öffnen und den Reiter **Berichte** wählen. Der Abschnitt **Management** steht oben.
2. **Standort** wählen.
3. **Von** und **Bis** setzen. Zuerst stehen dort der Monatserste und heute. Der Zeitraum darf höchstens ein Jahr lang sein.
4. Schneller geht es mit **Zeitraum** links neben Von und Bis. Zur Wahl stehen **Dieser Monat**, **Letzter Monat**, **Dieses Quartal**, **Dieses Jahr** oder **Letzte 12 Monate**. Die Auswahl setzt Von und Bis. Dieser Monat, Dieses Quartal und Dieses Jahr reichen bis heute. Letzter Monat ist der ganze Vormonat. Passen Von und Bis zu keiner Auswahl, steht dort **Eigener Zeitraum**. Das passiert zum Beispiel nach einer Änderung von Hand.
5. Reicht **Bis** bis heute oder darüber, steht „Heute läuft noch, die Zahlen können sich ändern.“ Umsatz und Termine von heute können noch wachsen.
6. **Vergleichen mit** wählt, wogegen die Kacheln rechnen. Mehr dazu unter [Vergleichen mit](#vergleich).
7. Wer die Zahlen weitergeben will, öffnet in der Kopfzeile das Menü **Ausgabe**. Dort stehen Drucken, PDF, Mail, Excel, Word und CSV (Textdatei mit einer Tabelle). Mehr dazu unter [Bericht als Dokument ausgeben](hilfe:berichte-als-dokument-ausgeben).

![Management mit Kennzahlen](images/app/verwaltung-berichte-management.png)

## Vergleichen mit {#vergleich}

**Vergleichen mit** steht neben dem Zeitraum und hat ein Fragezeichen. Das Feld wählt, wogegen die Kacheln rechnen. Rechts neben der Reiterleiste steht der Vergleichszeitraum ausgeschrieben, etwa „Vergleichszeitraum 01.09. bis 19.9.2026“.

- **Vormonat** (Standard): derselbe Abschnitt im Vormonat, also 1. bis 26. gegen 1. bis 26. des Vormonats. Endet der gewählte Zeitraum am Monatsletzten, zählt der ganze Vormonat.
- **Zeitraum davor**: der gleich lange Zeitraum direkt davor.
- **Vorjahr**: derselbe Zeitraum im Vorjahr.

Prozentpunkte sind der Unterschied der beiden Prozentwerte. Von 40 % auf 45 % sind 5 Prozentpunkte, nicht 5 Prozent. Mehr dazu unter [Veränderung auf den Kacheln lesen](#veraenderung).

Der Kommentar der KI und die Auswertung der KI per Knopf nehmen den gewählten Vergleich. Der Bericht per Mail vergleicht immer mit dem Zeitraum davor.

Beginnt der Vergleichszeitraum vor dem ersten Termin des Standorts, steht unter dem Vergleichszeitraum „Vergleich reicht vor den Beginn der Aufzeichnung“. Der Vergleichszeitraum ist dann unvollständig. Vor allem Neue Gäste und Stammgäste-Anteil sind nicht vergleichbar.

## Was angezeigt wird {#inhalt}

Unter der Kopfzeile steht eine Leiste mit sieben Reitern. Offen ist zuerst der **Überblick**. Bei einem Fenster von 1440 × 900 passen drei Teile auf einen Bildschirm: „Das fällt auf“, die Leitkennzahlen und die ersten Karten. Die übrigen Karten stehen darunter.

### Das zeigt der Überblick {#ueberblick}

- **Das fällt auf:** höchstens fünf Auffälligkeiten, die schwerste zuerst. Mehr dazu unter [Das fällt auf](#auffaelligkeiten). Ein Klick auf den Verweis am Zeilenende öffnet den Reiter und springt zur passenden Tabelle.
- Daneben steht der **Umsatz im Verlauf** als Säulen, netto und ohne Gutscheinverkauf. Darüber stehen der höchste Tag und die Summe. Zum Diagramm: [Verlauf](#verlauf).

### Die fünf Leitkennzahlen {#leitkennzahlen}

**Fünf Leitkennzahlen** stehen im Überblick, jeweils mit Veränderung:

- **Umsatz ohne Gutscheinverkauf** (netto). Darunter stehen klein „brutto gesamt“ und „netto gesamt“, beide mit Gutscheinverkauf.
- **Auslastung Personal**.
- **No-Shows und Stornos**: Groß steht die No-Show-Quote. Darunter stehen ihr Vergleichswert und die Basis, etwa „14 von 236 Terminen · 9 Stornos · 1 Absage Betrieb“. Die Quoten rechnen mit allen gebuchten Terminen des Zeitraums, also Behandlungen, No-Shows und Stornos zusammen. Die Storno-Quote zählt Absagen durch den Betrieb mit. Die Auffälligkeit zur Storno-Quote rechnet ohne sie.
- **Umsatz je Dienststunde**.
- **Offene Gutscheine** für den ganzen Betrieb, Stand heute, ohne Veränderung. Ist ein offener Gutschein in einer fremden Währung verkauft, steht statt der Zahl ein Strich. Darunter steht „Keine Summe: Standorte mit verschiedenen Währungen“. AISPA Studio rechnet nicht um.

Ohne das Recht „Berichte mit Beträgen“ stehen dort diese Kennzahlen:

- Auslastung Personal
- Auslastung Räume
- No-Shows und Stornos
- Offene Anfragen, mit der Wartezeit der ältesten
- Abwandernde Stammgäste

### Weitere Karten im Überblick {#ueberblick-karten}

- **Auslastung je Person** und **Umsatz je Behandlung (netto, ohne Waren)** als Balken. Der höchste Wert steht oben. Es gibt höchstens acht Zeilen.
- Eine Zeile mit Warnzeichen gehört zu einer Auffälligkeit. Der Link darunter öffnet den Reiter mit allen Zeilen.
- Der Name und der Wert bleiben ganz lesbar. Ist der Name zu lang, kürzt ihn die App. Der volle Name steht im Tooltip (Hinweis, wenn die Maus darauf steht).
- Dazu kommt die **Vorschau** der nächsten vier Wochen. Dazu kommt die Auslastung der Räume für die nächsten 14 Tage. Diese Karten stehen in so vielen gleich breiten Spalten, wie ins Fenster passen. Jede Karte ist so hoch wie ihr Inhalt. AISPA Studio schneidet nichts ab.
- **Standorte** stehen dort bei mehreren Standorten. Dazu muss von mindestens zwei ein Bericht vorliegen. Je Standort stehen sein Name, Auslastung Personal, No-Shows und Stornos und der Umsatz ohne Gutscheinverkauf. Offene Gutscheine stehen dort nicht, weil sie für den ganzen Betrieb gelten.
- **Gutscheine** und **Arbeitszeit laut Dienstplan** stehen mit dem Recht auf die Pflichtberichte. Das Recht haben Inhaber, Manager, Standortleitung und Backoffice. Die Summe der Gutscheine steht nur zusätzlich mit „Berichte mit Beträgen“.
- Beide Karten zeigen dieselben Zahlen wie die [Pflichtberichte](hilfe:berichte-pflichtberichte-abrufen#weitere). Die Pflichtberichte bleiben unverändert. Beide Karten folgen nicht dem Zeitraum oben, sondern dem Datum der Pflichtberichte.
- **Gutscheine:** **Offene Gutscheine** mit der Zahl. Mit „Berichte mit Beträgen“ steht auch die Summe als Verbindlichkeit. **Offene Pakete** mit den offenen Behandlungen. Die Karte nennt „Stand heute, ganzer Betrieb“. Gibt es keine offenen Gutscheine oder Pakete, steht „Keine offenen Gutscheine oder Pakete.“ Bei verschiedenen Währungen steht statt der Summe „Keine Summe: Standorte mit verschiedenen Währungen“.
- **Arbeitszeit laut Dienstplan:** je Person Stunden (h), Arbeitstage, Urlaub (Tage), Krank (Tage) und Hinweise nach dem Arbeitszeitrecht. Die Zahlen gelten für den Monat des Datums. Der Monat steht auf der Karte. Ohne Dienste im Monat steht „Keine Dienste im Zeitraum.“ Die Spalte **Krank (Tage)** sehen nur Inhaber, Manager, Standortleitung und Backoffice. Der Rezeption fehlt sie, auch mit „Berichte mit Beträgen“.
- Ganz unten steht der **Kommentar der KI**. Mehr dazu unter [Kommentar der KI](#ki-kommentar).

### Die sechs weiteren Reiter {#weitere-reiter}

Die sechs weiteren Reiter zeigen alle Kennzahlen und alle Tabellen. Jede Kennzahl hat den Vergleichswert: „Vorperiode“, „Vormonat“ oder „Vorjahr“.

**Umsatz:** Der Reiter zeigt diese Kennzahlen:

- Umsatz brutto
- Umsatz netto
- Durchschnittsbon netto
- Umsatz ohne Gutscheinverkauf (netto)
- Durchschnittsbon ohne Gutscheinverkauf (netto)
- Deckungsbeitrag
- Deckungsbeitrag in Prozent
- Umsatz je Dienststunde
- Umsatz je Behandlungsstunde
- Produktanteil am Umsatz
- Produktumsatz je Behandlung
- Umsatz je Gast
- Gutscheine verkauft
- Gutscheine eingelöst
- Offene Gutscheine (heute, ohne Veränderung)

Darunter stehen der Verlauf, Umsatz nach Erlöskonto und Umsatz nach Zahlungsart. Erlöskonto zeigt brutto und netto. Erlöskonto und Zahlungsart haben je eine Zeile **Summe**. Mit „Berichte mit Beträgen“ folgen [Umsatzsteuer je Satz](#umsatzsteuer) und [Kassendifferenz je Tag](#kassendifferenz). Dazu kommen die [offenen Gutscheine](#gutscheinliste). Danach folgen Behandlungen und Aktionen.

- **Auslastung:** Behandlungen, Auslastung Personal, Auslastung Räume und Offene Anfragen (heute). Darunter stehen die Auslastung nach Wochentag und Tageszeit und die Vorschau. Dazu kommen die Räume und die Auslastung der Räume für die nächsten 14 Tage.
- **Personal:** je Person Dienststunden, Behandlungsstunden, Auslastung und Umsatz je Behandlungsstunde (netto). Die Tabelle hat eine Zeile **Summe**. Stunden mal Umsatz je Behandlungsstunde ergibt den Behandlungsumsatz netto der Person. Darunter stehen mit dem passenden Recht die [Lohnkosten](#lohnkosten).
- **Gäste:** Gäste, Neue Gäste, Stammgäste-Anteil, Folgetermin gebucht und Abwandernde Stammgäste (heute, ohne Vergleich). Darunter stehen Buchungen nach Kanal und die Gästelisten. Mehr dazu unter [Gäste](#gaeste).
- **No-Shows und Stornos:** die Anzahl der No-Shows, der Stornos durch Gäste und der Absagen durch den Betrieb. Dann folgen No-Show-Quote, Storno-Quote, Entgangen durch No-Show und Entgangen durch Storno. Darunter stehen die Aufteilung je Person und je Behandlung und die betroffenen Gäste. Mehr dazu unter [No-Shows und Stornos](#no-shows-und-stornos).
- **Vergleich mit anderen Spas:** Mehr dazu unter [Mit anderen Spas vergleichen](hilfe:berichte-mit-anderen-spas-vergleichen).

Das Menü **Ausgabe** gibt immer den ganzen Bericht aus, gleich welcher Reiter offen ist.

## Verlauf lesen {#verlauf}

Der **Verlauf** im Reiter **Umsatz** hat drei Säulendiagramme. Die Diagramme zeigen Umsatz ohne Gutscheinverkauf (netto), Behandlungen und Auslastung Personal. Bis 62 Tage steht jede Säule für einen Tag. Bei längeren Zeiträumen steht jede Säule für eine Woche von Montag bis Sonntag.

- **Datumsachse:** Unter den Säulen stehen der erste und der letzte Tag. Dazu kommt jeder Montag, etwa „Mo 19.10.“. Bei Wochen gilt der Tag, mit dem die Woche beginnt. Ist für eine Marke kein Platz mehr, entfällt sie. Der erste und der letzte Tag bleiben.
- **Werteskala:** Links stehen der Höchstwert, die Mitte und 0. Dazu steht die Einheit des Diagramms: „€“ oder „%“. Bei Anzahlen steht keine Einheit.
- Im Überblick ist das Diagramm kompakt. Links steht nur der Höchstwert. Die Tabelle fehlt.
- Mit der Maus auf eine Säule zeigen, um ihren Wert zu sehen. **Werte als Tabelle** unter jedem Diagramm klappt dieselben Werte als Liste auf.
- Die Auslastung der Räume für die nächsten 14 Tage im Reiter **Auslastung** hat dieselben Achsen.

## Umsatzsteuer je Satz {#umsatzsteuer}

Die Tabelle im Reiter **Umsatz** zeigt je Steuersatz Netto, Umsatzsteuer und Brutto. Grundlage sind die Verkaufs- und Stornobelege im Zeitraum.

- Die Steuer ist je Beleg gerechnet wie auf dem Beleg. AISPA Studio zählt die Belege je Satz zusammen. Die KI rechnet hier nichts.
- **Umsatz netto** oben und die Tagesabschlüsse runden erst über die Summe. Dort können einzelne Cent anders stehen.
- Nicht steuerbare Beträge stehen in keinem Steuersatz. Das sind verkaufte Wertgutscheine und in der Schweiz die Rundung auf 5 Rappen.
- Diese Beträge nennt der Satz über der Tabelle. In PDF, Excel und Word stehen sie unter **Nicht steuerbar**.
- Ein Wertgutschein wird erst beim Einlösen versteuert. Auch Übungskassen zählen mit.
- Die Tabelle steht auch im PDF, in Excel und in Word. Für die Meldung an das Finanzamt gilt die [Buchhaltung](hilfe:buchhaltung).

## Kassendifferenz je Tag {#kassendifferenz}

Die Tabelle im Reiter **Umsatz** zeigt, an welchen Tagen die gezählte Lade vom Sollbestand abwich. Die Zahlen stehen so in den Tagesabschlüssen der Kassen des Standorts.

- Eine Zeile je Tag mit Tagesabschluss, mit der Zahl der Abschlüsse. Maßgeblich ist der Tag, an dem abgeschlossen wurde. Auch Übungskassen zählen mit.
- **Überschuss:** in der Lade war mehr als im Soll. **Fehlbetrag:** es war weniger. **Saldo** zählt beides zusammen. Zwei Kassen heben sich in den ersten beiden Spalten nicht auf.
- Die Auffälligkeit „Kassendifferenzen“ rechnet Überschuss und Fehlbetrag als Beträge zusammen, nicht den Saldo.
- Tage ohne Tagesabschluss fehlen. Die Tabelle steht auch im PDF, in Excel und in Word.

## Lohnkosten {#lohnkosten}

Die Tabelle im Reiter **Personal** zeigt je Person die eingetragenen Stunden. Dazu stehen die Arbeitgeberkosten je Stunde und beides multipliziert.

- Es zählen die Zeiten, die in [Zeiten](hilfe:zeiten-nachtragen) für den Standort eingetragen sind. Geplante Dienste zählen nicht.
- Urlaub, Krankenstand, Feiertage und Zuschläge fehlen. Die Tabelle ist keine Lohnabrechnung.
- Der Satz kommt aus [Kosten](hilfe:kosten-kostensaetze-pflegen#personal). Es gilt der heutige Satz, auch für frühere Zeiträume. Ohne eigenen Satz steht der Standardsatz des Standorts mit „(Standard)“.
- Hat auch der Standort keinen Satz, steht „kein Satz“. Die Summe nennt, wie viele Personen darin fehlen.
- Die Tabelle sieht, wer „Berichte mit Beträgen“ hat und den Standort verwaltet oder Personalunterlagen lesen darf: Inhaber, Manager, Backoffice und die Standortleitung mit diesem Recht. Die Rezeption sieht die Tabelle nie.
- Die Tabelle steht auch im PDF, in Excel und in Word, mit denselben Rechten. Der Wochen- und Monatsbericht per Mail und die KI bekommen sie nicht.

## Offene Gutscheine einzeln {#gutscheinliste}

Die Tabelle **Offene Gutscheine** im Reiter **Umsatz** zeigt, welche Gutscheine und Pakete noch offen sind. Sie braucht „Berichte mit Beträgen“.

- Je Zeile stehen der gekürzte Code, die Art, der Verkaufstag, das Ablaufdatum und der Restwert. Vom Code stehen nur die letzten Zeichen da. Ein Gutscheincode ist so gut wie Bargeld.
- Die Liste gilt für den ganzen Betrieb und zeigt den Stand von heute. Der Zeitraum des Berichts ändert sie nicht.
- Oben stehen die Gutscheine, die zuerst ablaufen. Abgelaufene tragen „abgelaufen“. Gutscheine ohne Ablaufdatum stehen unten, die ältesten zuerst.
- Die Tabelle zeigt zuerst zehn Zeilen. Mit **Alle zeigen** stehen bis zu 100 Zeilen da, mit **Weniger zeigen** wieder zehn. Die Summe darunter zählt alle offenen Gutscheine.
- Namen von Gästen stehen nicht in der Liste. Den ganzen Code und die Käufer zeigt mit dem Recht dazu die [Gutscheinliste der Kassa](hilfe:kassa-gutschein-verkaufen). Diese Liste gilt je Standort.
- Die Tabelle steht auch im gespeicherten PDF, in Excel und in Word.
- Das PDF aus **Per Mail senden** lässt die Liste immer weg. Es geht an eine eingetippte Adresse. Der Wochen- und Monatsbericht per Mail und die KI bekommen sie nicht.

## Krankenstand {#krankenstand}

Die Tabelle **Krankenstand** im Reiter **Personal** zeigt die Tage im Zeitraum und im Vergleichszeitraum.

- Gezählt sind die Kalendertage mit „Krankenstand“ im Dienstplan, über alle Personen des Standorts addiert. Wer an zwei Standorten arbeitet, zählt an beiden.
- Namen, Notizen und Gründe stehen nicht da. Krankenstand ist ein Gesundheitsdatum.
- Die Tabelle sieht, wer den Standort verwaltet oder Personalunterlagen lesen darf: Inhaber, Manager, Standortleitung und Backoffice. Die Rezeption sieht sie nie.
- Die Tabelle steht mit denselben Rechten im PDF, in Excel und in Word.
- Das PDF aus **Per Mail senden** lässt sie immer weg. Der Wochen- und Monatsbericht per Mail, die KI und der Assistent bekommen sie nicht.

## Das fällt auf {#auffaelligkeiten}

Die Liste oben im Überblick nennt, was im Zeitraum auffällt. Jede Zeile nennt den Wert und den Grenzwert, etwa „No-Show-Quote 5,9 % (Grenzwert: ab 5 %).“ Der Link am Ende öffnet den Reiter mit den Einzelheiten. Fällt nichts auf, steht dort ein Satz mit grünem Haken.

| Auffälligkeit | Grenzwert (Vorgabe) |
| --- | --- |
| No-Show-Quote | ab 5 % |
| Storno-Quote (ohne Absagen durch den Betrieb) | ab 10 % |
| Auslastung Personal | unter 55 % oder über 90 % |
| Auslastung Räume | unter 35 % |
| Deckungsbeitrag | unter 30 % oder 3 Prozentpunkte unter dem Vergleichszeitraum |
| Umsatz ohne Gutscheinverkauf | 10 % oder mehr unter dem Vergleichszeitraum |
| Auslastung einer Person | mehr als 20 Punkte unter dem Mittel, ab 20 Dienststunden |
| Behandlung | Verlust je Termin (Vollkosten) |
| Kassendifferenzen | zusammen mindestens 5,00 € (Überschuss und Fehlbetrag zählen beide) |

Dazu kommen bereits vergangene Termine im Zeitraum, die noch nicht kassiert sind, zum Beispiel „3 Termine noch nicht kassiert“. Dazu kommt der Hinweis auf Umsätze von Übungskassen.

- Die Grenzwerte gelten je Standort. Ohne eigene Einstellung gelten die Vorgaben der Tabelle. Mehr dazu unter [Grenzwerte einstellen](#grenzwerte).
- Fest bleiben Kassendifferenzen, nicht kassierte Termine, Verlust je Behandlung und Übungskassen.
- Die Liste zeigt höchstens fünf Zeilen, je höchstens zwei Personen und zwei Behandlungen.
- Ist der Vergleichszeitraum unvollständig, gibt es keine Auffälligkeit zum Umsatz.
- Ohne das Recht „Berichte mit Beträgen“ fehlen die Zeilen mit Beträgen.
- Die Werte anderer Spas zählen nie mit.
- Der Bericht per Mail hat eigene, etwas weitere Grenzen. Dort gelten No-Show ab 10 % und Personal unter 50 %. Die Einstellung je Standort ändert diese Grenzen nicht.

## Grenzwerte einstellen {#grenzwerte}

Inhaber, Manager und Standortleitung stellen ein, ab welchen Werten „Das fällt auf“ etwas meldet. Die Standortleitung ändert nur ihre Standorte.

1. Im Abschnitt **Management** den **Standort** wählen.
2. Bei **Das fällt auf** auf **Grenzwerte** klicken. Rechts geht die Leiste mit zehn Feldern auf.
3. Die Werte ändern. Erlaubt sind ganze Zahlen. Die Untergrenze der Auslastung Personal muss unter der Obergrenze liegen.
4. **Speichern** wählen. Der Bericht lädt neu. **Abbrechen** verwirft die Änderungen.

- **Standardwerte einsetzen** füllt die Felder mit den Vorgaben. Gespeichert wird erst mit **Speichern**.
- Die gespeicherten Werte gelten in der Maske, in PDF, Excel und Word.
- **Auslastung Personal unter** mit 0 und **Auslastung Räume unter** mit 0 schalten die jeweilige Meldung ab.

![Seitenleiste Grenzwerte neben dem Bericht](images/app/verwaltung-berichte-grenzwerte.png)

## No-Shows und Stornos {#no-shows-und-stornos}

- **Je Person** und **je Behandlung:** No-Shows, Stornos durch Gäste und Absagen durch den Betrieb. Mit dem Recht „Berichte mit Beträgen“ steht auch der entgangene Umsatz (Terminpreise brutto). Absagen durch den Betrieb zählen nicht zum entgangenen Umsatz. Es stehen nur Zeilen mit mindestens einem Fall dort, die meisten zuerst.
- **Gäste mit No-Show oder Storno:** je Termin Gast, Datum und Behandlung. Die neuesten stehen zuerst, höchstens 50. Absagen durch den Betrieb fehlen. Die Liste sieht nur, wer auch die Kundenliste sehen darf.

### Stornos unter 24 Stunden {#kurzfristig}

Die Tabelle **Stornos unter 24 Stunden** im selben Reiter ordnet die Gast-Stornos nach Zeitpunkt.

- Es zählen die stornierten Termine mit Beginn im Zeitraum. Absagen durch den Betrieb zählen nicht.
- Fehlt Anzahlung oder Karte, storniert AISPA Studio den Termin selbst. Das Team kann eine Vormerkung (eine für den Gast freigehaltene Zeit) freigeben.
- Beide Fälle stehen in der Zeile **automatisch storniert oder Vormerkung freigegeben**. Sie zählen nicht in die Summe.
- Bereinigte doppelte Buchungen aus Treatwell zählen gar nicht.
- Die Tabellen **je Person** und **je Behandlung** und die Storno-Quote zählen diese Fälle weiter mit.
- **Unter 24 Stunden vor Beginn:** Zwischen Absage und Termin lagen weniger als 24 Stunden. Diese Grenze ist fest. Die Stornofrist des Standorts ändert sie nicht.
- **24 Stunden oder früher** und **Erst nach Beginn eingetragen** stehen in eigenen Zeilen.
- Den Zeitpunkt liefert der Verlauf des Termins. Fehlt er, etwa bei übernommenen Altdaten, steht der Termin unter **Zeitpunkt unbekannt**.
- Wird eine Absage nachträglich eingetragen, zählt der Zeitpunkt der Eingabe.
- Die Tabelle steht auch im PDF, in Excel und in Word.

## Auslastung, Räume, Kanäle und Vorschau {#muster}

- **Auslastung nach Wochentag und Tageszeit:** je Wochentag mit Diensten die Auslastung Personal. Die Tageszeiten sind Vormittag (bis 11 Uhr), Mittag (11 bis 14 Uhr), Nachmittag (14 bis 17 Uhr) und Abend (ab 17 Uhr).
- Die Auslastung nach Wochentag und Tageszeit rechnet wie die Kachel: Behandlungsminuten geteilt durch Dienstminuten in diesem Abschnitt. Eine Behandlung über eine Grenze zählt in beiden Abschnitten anteilig.
- Ein Feld unter 50 % zeigt das Wort „schwach“ und ist hervorgehoben. Das sind die Lücken, die sich für Aktionen eignen. Ein Strich heißt, in dieser Tageszeit hatte niemand Dienst.
- **Vorschau nächste vier Wochen:** je sieben Tage ab heute die gebuchten Termine. Dazu stehen ihr Terminpreis brutto (**Gebuchter Umsatz**) und die **Gebuchte Auslastung**. Die Gebuchte Auslastung ist Behandlungsminuten geteilt durch die geplanten Dienstminuten.
- Die Vorschau zählt nur, was heute gebucht ist. Stornierte Termine fehlen. Die Vorschau hängt nicht vom gewählten Zeitraum ab. Die Vorschau kommt nicht von der KI.
- **Räume:** je Raum die Auslastung im Zeitraum und die Termine. Die Auslastung ist belegte Minuten mit Vorbereitung und Nachbereitung geteilt durch die Öffnungsminuten. Bereiche wie Sauna oder Ruheraum fehlen. Vorbereitung und Nachbereitung sind die Zeit vor und nach der Behandlung. In dieser Zeit sind Person und Raum gebunden.
- **Auslastung der Räume, nächste 14 Tage:** je Tag ab heute dieselbe Rechnung über alle Räume zusammen. Grundlage ist, was heute gebucht ist. Ein geschlossener Tag hat 0 %. Niedrige Säulen zeigen die Tage, an denen noch viel frei ist.
- **Buchungen nach Kanal:** die stattfindenden Termine des Zeitraums nach ihrer Herkunft. **Rezeption** heißt, das Team hat den Termin eingetragen, auch nach einem Anruf. **Online-Buchung**, **Mail**, **SMS**, **WhatsApp**, **Telefon (Terminannahme)** und **Treatwell** kommen über die jeweilige Terminannahme.

## Gäste {#gaeste}

Die Gästelisten sieht nur, wer auch die Kundenliste sehen darf. Sonst steht statt der Namen ein Hinweis darauf. Die Namen gehen nie an die KI. Die Namen stehen nicht im Wochen- und Monatsbericht per Mail. Im PDF und in der Arbeitsmappe stehen die Namen nur mit diesem Recht.

- **Beste Gäste:** die zehn Gäste mit den höchsten Ausgaben im Zeitraum, mit Besuchen (abgeschlossene Termine) und Ausgaben. Ohne das Recht „Berichte mit Beträgen“ sind es die zehn mit den meisten Besuchen, ohne Ausgaben.
- **Abwandernde Stammgäste:** Gäste mit mindestens drei Besuchen an diesem Standort. Der letzte Besuch liegt über 90 Tage zurück. Diese Gäste haben keinen Termin geplant.
- Die Liste der Abwandernden Stammgäste zeigt Name, letzten Besuch und Besuche. Die Liste zeigt höchstens 50 Gäste. Gäste mit den meisten Besuchen stehen zuerst. Die Kachel **Abwandernde Stammgäste (heute)** zählt alle. Beide zeigen den Stand von heute, unabhängig vom gewählten Zeitraum.
- **Gäste ohne Folgetermin:** Gäste, die im Zeitraum da waren und an keinem Standort einen künftigen Termin haben. Dazu stehen letzter Besuch und Behandlung. Die zuletzt Besuchten stehen zuerst.
- Die Liste der Gäste ohne Folgetermin zeigt höchstens 50 Gäste. Sind es mehr, steht die Gesamtzahl darüber. Telefonnummern stehen aus Datensparsamkeit nicht in der Liste. Die Telefonnummern stehen beim Gast in der Kundenliste.

## Veränderung auf den Kacheln lesen {#veraenderung}

Unter dem Wert zeigt jede Kachel mit Vergleichswert in einer Pille die Veränderung:

- **Pfeil und Zahl:** „↓ 24 %“ heißt 24 Prozent weniger als im Vergleichszeitraum. Bei Quoten wie Auslastung oder No-Show-Quote steht die Veränderung in Prozentpunkten, zum Beispiel „↓ 3,0 Prozentpunkte“. War der Vergleichswert 0, steht „↑ von 0“. Bleibt der Wert gleich, steht „→ unverändert“.
- **Farbe der Pille:** Grün heißt, die Veränderung ist gut (mehr Umsatz, weniger No-Shows). Orange heißt, sie ist schlecht (weniger Umsatz, mehr No-Shows). Kennzahlen ohne klare Richtung, etwa „Offene Gutscheine“, zeigen eine graue Pille.
- Darunter steht klein der Wert des Vergleichszeitraums, etwa „Vorperiode 25.330,22 €“. Ein Screenreader liest den ganzen Satz, zum Beispiel „Umsatz brutto 19.250,97 €, 24 % unter der Vorperiode“.
- Kennzahlen, die nur den Stand von heute zeigen („Offene Gutscheine“, „Offene Anfragen“), haben keinen Vergleich.

## Gutscheine in den Kennzahlen {#gutscheine}

- **Umsatz brutto**, **Umsatz netto** und **Durchschnittsbon netto** enthalten den Verkauf von Wertgutscheinen. Der Verkauf steht dort so, wie er in der Kassa steht.
- **Umsatz ohne Gutscheinverkauf (netto)** und **Durchschnittsbon ohne Gutscheinverkauf (netto)** lassen verkaufte Wertgutscheine weg. Ein Wertgutschein ist beim Verkauf noch kein Umsatz. Er ist erst Umsatz, wenn der Gast damit bezahlt. Ein Beleg, auf dem nur Wertgutscheine stehen, zählt nicht als Bon.
- Gutscheine für eine bestimmte Behandlung und Pakete sind schon beim Verkauf versteuerter Umsatz. Diese Gutscheine und Pakete zählen deshalb auch im Umsatz ohne Gutscheinverkauf.
- **Gutscheine verkauft**: Wert aller Gutscheine und Pakete, die der Betrieb im Zeitraum verkauft hat, brutto.
- **Gutscheine eingelöst**: Wert der Zahlungen mit Gutscheinen und Paketen im Zeitraum, brutto. Ein Storno zieht den Betrag wieder ab.
- Der [Vergleich mit anderen Spas](hilfe:berichte-mit-anderen-spas-vergleichen) nimmt den Durchschnittsbon ohne Gutscheinverkauf.
- **Umsatz nach Erlöskonto**: je Erlöskonto mit Kostenstelle brutto und netto, daneben der Umsatz je Zahlungsart. In einem schmalen Fenster stehen beide Listen untereinander.
- **Personal**: je Person Dienststunden, Behandlungsstunden, Auslastung und Umsatz je Behandlungsstunde (netto).
- **Behandlungen**: je Behandlung Termine, Umsatz netto und **Marge aus Belegen** je Termin: kassierter Betrag minus Vollkosten. Eine negative Marge ist hervorgehoben. „–“ heißt, für die Behandlung sind keine Vollkosten gerechnet. Einen Strich sieht auch, wer [die Marge nicht sehen darf](#marge-recht).
- Umsatz je Behandlung und je Person ist der kassierte Betrag für den Termin im Zeitraum. Der Betrag gilt netto und nach Rabatt. Ein Barzahlungsrabatt verteilt sich anteilig auf die Positionen (jeweils eine Zeile der Rechnung) des Belegs. Ein Storno zieht den Betrag wieder ab.
- Ein Termin, der noch nicht kassiert ist, zählt mit 0 €.
- Ein Termin zählt auch mit 0 €, wenn der Gast mit einem Gutschein bezahlt hat. Gemeint sind ein Gutschein für die Behandlung und ein Paket. Der Umsatz entstand schon beim Verkauf des Gutscheins.
- Eine Anzahlung zählt beim Termin, wenn die Kassa sie im selben Zeitraum kassiert hat.
- Die Marge aus Belegen rechnet jeden Termin mit den Vollkosten (alle Kosten einer Behandlung) seines Monats. Die Marge zum Listenpreis unter [Kosten](hilfe:kosten) rechnet dagegen mit dem Listenpreis.

## Kommentar der KI {#ki-kommentar}

Bei einem Zeitraum ab sieben Tagen schreibt die KI im Überblick drei bis fünf Sätze. Die KI nennt, was gut lief und was schlechter war als im Vergleichszeitraum. Dazu kommen höchstens drei Empfehlungen.

Ein Klick auf eine Kennzahl unter dem Text öffnet den Reiter, in dem sie steht. Erst steht „Die KI kommentiert den Zeitraum …“. Nach ein paar Sekunden steht der Text mit der Pille „KI“.

- Die KI rechnet nichts. Jede Zahl im Kommentar muss so in den Kennzahlen des Berichts stehen. Sonst verwirft AISPA Studio den Kommentar, und es gibt keinen.
- Ohne das Recht „Berichte mit Beträgen“ bekommt auch die KI keine Beträge. Der Kommentar nennt dann keine.
- Wer Marge und Deckungsbeitrag nicht sehen darf, bekommt einen eigenen Kommentar. Die KI kennt dafür beide Werte nicht. Dasselbe gilt für die Auswertung per Knopf.
- Beim Personal bekommt die KI den Namen im Haus, ersatzweise den Namen der Person. Dazu bekommt die KI die Zahlen je Person. Gästenamen und Gesundheitsdaten bekommt die KI nie.
- Ändern sich die Zahlen des Zeitraums, schreibt die KI beim nächsten Öffnen neu. Ohne KI-Schlüssel gibt es keinen Kommentar.
- Eine ausführlichere Auswertung mit Auffälligkeiten und Maßnahmen gibt es auf Knopfdruck: [Bericht mit KI auswerten](hilfe:berichte-mit-ki-auswerten).

![Management mit dem Kommentar der KI](images/app/verwaltung-berichte-management-ki.png)

## Aktionen {#aktionen}

Im Reiter **Umsatz** steht die Tabelle **Aktionen**. Die Tabelle erscheint nur, wenn die Kassa im Zeitraum Positionen mit einer [Aktion](hilfe:kassa-aktion-anwenden) kassiert hat. Die Tabelle hat je Aktion diese Angaben:

- **Positionen:** wie oft die Kassa die Aktion kassiert hat. Ein Storno hebt eine Position wieder auf.
- **Gäste** und **davon neu:** wie viele Gäste die Aktion bekommen haben. Dazu steht, wie viele davon zum ersten Mal im Spa waren.
- **Rabatt** und **Umsatz brutto** (nach Rabatt): nur mit dem Recht „Berichte mit Beträgen“.

Hat jemand den Rabatt einer Position von Hand geändert, zählt sie nicht mehr zur Aktion. Was die Kassa vor dem 19.11.2026 mit Aktion kassiert hat, fehlt in der Tabelle.

![Management mit der Tabelle Aktionen](images/app/verwaltung-berichte-management-aktionen.png)

## Bericht per Mail {#bericht-per-mail}

Inhaber, Manager und Standortleitung bekommen den Bericht auch per Mail, je Standort, den sie sehen. Im Einzelplatz (AISPA Studio läuft nur auf einem PC, ohne Server) geht das nur mit eingerichtetem Mailversand (`Mail:Smtp:Host`). Ohne Mailversand fehlt das Kästchen im Menü **Ausgabe**.

- **Wochenbericht** montags ab 7 Uhr, für Montag bis Sonntag der Vorwoche.
- **Monatsbericht** am Monatsersten ab 7 Uhr, für den Vormonat.

In der Mail stehen:

- der Kommentar der KI,
- was zu beachten ist,
- die Kennzahlen mit dem Zeitraum davor,
- die Aktionen.

Beträge stehen nur mit dem Recht „Berichte mit Beträgen“ in der Mail. Dazu hängt der Bericht als PDF an. Das PDF passt zu dem, was die Person sehen darf. Es hat den Vergleich zum Zeitraum davor und keine Gästelisten. Ist das PDF größer als 5 MB, geht die Mail ohne Anhang hinaus.

Abbestellen: beim Management im Menü **Ausgabe** das Kästchen **Wochen- und Monatsbericht per Mail** abwählen. Wieder wählen bestellt den Bericht wieder. Das Kästchen gilt nur für die eigene Person. Ohne Mailadresse im Konto kommt keine Mail.

## Gut zu wissen {#hinweise}

- Zugriff haben Inhaber, Manager, Standortleitung und Backoffice. Die Standortleitung sieht nur ihre Standorte.

Diese Beträge sieht nur, wer das Recht „Berichte mit Beträgen“ hat:

- Umsatz
- Durchschnittsbon
- Umsatz je Behandlung und Person
- entgangener Umsatz
- Umsatz im Verlauf
- gebuchter Umsatz der Vorschau
- Ausgaben der besten Gäste

Dasselbe gilt für den Produktanteil. Das Recht haben Inhaber, Manager und Backoffice immer. Standortleitung und Rezeption haben das Recht nur, wenn sie es bekommen haben ([Berichte mit Beträgen](hilfe:zugaenge#berichte-mit-betraegen)). Ohne das Recht fehlen die Beträge und die Anteile, und es steht „Beträge nur mit Berechtigung“. Auslastung, Anzahlen und Quoten bleiben.

### Marge und Deckungsbeitrag {#marge-recht}

Marge und Deckungsbeitrag sieht nur, wer beide Rechte hat: „Berichte mit Beträgen“ und das Recht, den Standort zu verwalten. Der Grund: Daraus ließe sich der Einkaufspreis des Materials errechnen.

- Inhaber und Manager sehen beide Werte immer.
- Die Standortleitung sieht sie mit dem Recht „Berichte mit Beträgen“.
- Das Backoffice und die Rezeption sehen sie nie.

Ohne diese Rechte fehlen:

- **Deckungsbeitrag** und **Deckungsbeitrag in Prozent**
- die Werte in der Spalte **Marge aus Belegen je Termin**
- die Hinweise auf Verluste nach Vollkosten

Das gilt auch für PDF, Word, Excel, CSV und den Bericht per Mail.

### Mehr dazu {#mehr-dazu}

- Die Marge braucht die Vollkosten unter „Kosten“. Mehr dazu unter [Kosten](hilfe:kosten).
- Eigene Erlöskonten (zum Beispiel Shop) unter „Buchhaltung“ anlegen: [Erlöskonto anlegen](hilfe:buchhaltung-erloeskonto-anlegen).
- Vergleich mit anderen Day-Spas: [Mit anderen Spas vergleichen](hilfe:berichte-mit-anderen-spas-vergleichen).
- Kurze Zahlen liefert auch der [KI-Assistent](hilfe:ki-assistent-fragen) auf eine Frage, zum Beispiel „Wie war der Umsatz letzte Woche?“.
- Rechenwege der Kennzahlen: [Wie AISPA Studio die Kennzahlen rechnet](hilfe:berichte-kennzahlen-gerechnet).
