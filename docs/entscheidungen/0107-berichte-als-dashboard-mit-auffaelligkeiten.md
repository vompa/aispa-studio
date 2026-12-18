# 0107. Berichte als Dashboard: Auffälligkeiten zuerst, Details in Reitern

- **Status:** angenommen
- **Datum:** 28.11.2026
- **Entschieden von:** Auftraggeber (Umfang, Leitkennzahlen, Grenzwerte, Vergleich); Aufbau und Einzelheiten Claude nach Durchsicht durch drei Rollen (Inhaberin, Backoffice, Rezeption)

## Kontext

Die Maske Verwaltung › Zahlen › Berichte zeigte 13 Abschnitte untereinander: 28 gleich große Kacheln, drei Diagramme, eine Heatmap und acht Tabellen. Auf dem ersten Bildschirm standen Filter, eine Warnung, der Vergleich mit anderen Spas und drei Kacheln. Wer den Betrieb führt, sah nicht auf einen Blick, wo etwas schiefläuft.

Der Auftraggeber verlangt ein Dashboard, das vor allem Fehler im Betrieb zeigt (Umsatz, Auslastung, Personal, No-Shows und Stornos), nach den Grundlagen der Power-BI-Designtipps von Microsoft: das Publikum zuerst, eine Geschichte auf einem Bildschirm, das Wichtigste groß und oben links, Balken für Vergleiche, gleiche Skalen und Farben, sortiert nach dem Messwert, keine Kreis- und Tachodiagramme.

## Optionen

| Option | Bewertung |
| --- | --- |
| Die lange Seite straffen | Verworfen; die Reihenfolge bleibt eine Liste, das Wichtigste steht weiter zwischen 28 gleich großen Kacheln. |
| Überblick mit Auffälligkeiten und Leitkennzahlen, Details in Reitern | Gewählt; ein Bildschirm beantwortet „wo läuft etwas schief“, und jede heutige Zahl bleibt auffindbar. |
| Leitkennzahlen je Person wählbar | Verworfen; braucht eine gespeicherte Einstellung, und das Dashboard sähe bei jeder Person anders aus. |
| Grenzwerte je Standort einstellbar | Zurückgestellt; erst wenn sich die festen Werte im Betrieb bewährt haben. |
| Diagramm-Bibliothek einführen | Verworfen; die selbst gezeichneten Bausteine folgen den Token des Briefs und sind schon barrierefrei geprüft. |

## Entscheidung

**Zwei Ebenen in einer Maske.**

1. *Überblick*, bei 1440 × 900 ohne Rollen: Kopf in einer Zeile (Zeitraum, Vergleich, Ausgabe, KI), darunter „Das fällt auf“, die Leitkennzahlen, der Umsatz im Verlauf neben der Vorschau, dann Personal, Behandlungen und die Standorte.
2. *Details* als Reiter: Umsatz, Auslastung, Personal, Gäste, No-Shows und Stornos, Vergleich mit anderen Spas. Dort stehen alle 28 Kennzahlen und alle Tabellen.

**„Das fällt auf“.** Die API rechnet höchstens fünf Auffälligkeiten, die schwerste zuerst. Jede nennt Wert, Grenzwert und den Reiter, in dem die Einzelheiten stehen. Die Grenzwerte sind fest:

| Auffälligkeit | Grenzwert |
| --- | --- |
| No-Show-Quote | ab 5 % |
| Storno-Quote (ohne Absagen durch den Betrieb) | ab 10 % |
| Auslastung Personal | unter 55 % oder über 90 % |
| Auslastung Räume | unter 35 % |
| Deckungsbeitrag | unter 30 % oder 3 Prozentpunkte unter dem Vergleichszeitraum |
| Umsatz ohne Gutscheinverkauf | 10 % oder mehr unter dem Vergleichszeitraum |
| Auslastung einer Person | mehr als 20 Punkte unter dem Mittel, ab 20 Dienststunden |
| Behandlung | Deckungsbeitrag je Termin negativ |

Dazu kommen die Hinweise ohne Grenzwert, die der Bericht schon kannte (nicht kassierte Termine, Kassendifferenz, Übungskassa). Die Vergleichswerte anderer Spas fließen nie ein; die Rechnung bekommt sie nicht. Ist der Vergleichszeitraum unvollständig, entsteht kein Fund zum Umsatz.

**Leitkennzahlen**, für alle Rollen dieselben: Umsatz ohne Gutscheinverkauf (netto, darunter brutto und netto gesamt), Auslastung Personal, No-Shows und Stornos (Quote und Anzahl), Umsatz je Dienststunde, offene Gutscheine (ganzer Betrieb, ohne Veränderung). Ohne das Recht auf Beträge stehen dort Auslastung Personal, Auslastung Räume, No-Shows und Stornos, offene Anfragen und abwandernde Stammgäste. Beträge stehen genau, nicht gekürzt.

**Vergleich.** Die Maske vergleicht beim Öffnen mit demselben Abschnitt des Vormonats und nennt den Vergleichszeitraum immer ausgeschrieben. Die Vorgabe der API bleibt der Zeitraum davor; der Bericht per Mail und „Heute im Spa“ der Mitarbeiter-App ändern sich nicht.

**Neue Auswertungen.** No-Shows und Stornos je Person und je Behandlung, Listen der betroffenen Gäste und der Gäste ohne Folgetermin (nur mit dem Recht, den Kalender zu sehen, ohne Telefonnummer), Wartezeit der ältesten offenen Anfrage, Auslastung der Räume je Tag für die nächsten 14 Tage, die Standorte nebeneinander.

## Begründung

Die Auffälligkeiten stehen oben links, weil dort der Blick beginnt und die Frage des Betreibers „wo muss ich hin“ lautet, nicht „wie hoch ist Kennzahl 17“. Fünf Leitkennzahlen sind die Schnittmenge der drei Rollen: Die Inhaberin will den Umsatz ohne Gutscheinverkauf, das Backoffice brutto und netto zum Abgleich mit der Kassa, die Rezeption Anzahlen statt Quoten. Der Deckungsbeitrag steht nicht in der Reihe, weil er nur Termine mit gerechneten Vollkosten zählt; rutscht er ab, erscheint er unter „Das fällt auf“.

Feste Grenzwerte, die jeder Fund im Text nennt, sind nachvollziehbar und brauchen keine Einstellung. Die Rechnung liegt in der API, damit sie sich ohne Oberfläche prüfen lässt und Maske, PDF, Excel und Word dasselbe zeigen.

## Folgen

- Der Standard-Vergleich der Maske ändert sich; Veränderungen weichen beim ersten Öffnen von den gewohnten Werten ab.
- Die gelben Hinweisbalken über dem Bericht entfallen, ihr Inhalt steht unter „Das fällt auf“.
- In der Maske gelten strengere Grenzwerte als im Bericht per Mail (No-Show 5 % statt 10 %, Personal 55 % statt 50 %).
- Zwei neue Bausteine im Brief: Liste der Auffälligkeiten und Rangbalken (design.md 5.33 und 5.34).
- „Freie Zeiten“ gibt es nur als Auslastung der Räume je Tag. Buchbare Zeitfenster lassen sich aus Terminen allein nicht ehrlich rechnen (Sperrzeiten, Personal und Behandlungsdauer fehlen).

## Offen

Buchbare freie Zeitfenster: Sie hängen an Behandlung, Person, Raum und Gerät; welche Behandlung als Bezug gilt, ist nicht entschieden. Die Liste einzelner Gutscheine, die Stornos unter 24 Stunden und der Krankenstand sind gebaut, siehe Nachtrag T-149. Die Rezeption bekommt die Berichte nicht (Auftraggeber, 02.12.2026). Einstellbare Grenzwerte sind gebaut, siehe Nachtrag T-147. Kassendifferenz je Tag, Umsatzsteuer je Satz und Lohnkosten sind gebaut, siehe Nachtrag T-148. Gestempelte Stunden entfallen: Es gibt keine Stempeluhr, die Leitung trägt die Zeiten ein (T-015; Auftraggeber, 02.12.2026).

## Nachtrag 29.11.2026 (T-152): Gutscheine und Arbeitszeit als Karten, Achsen im Verlauf

Der Auftraggeber hat entschieden: Gutscheine und Arbeitszeit zusätzlich oben als Karten; die Pflichtberichte bleiben.

- Der Überblick bekommt zwei Karten, **Gutscheine** (offene Gutscheine und Pakete, Stand heute) und **Arbeitszeit laut Dienstplan** (je Person Stunden, Arbeitstage, Urlaub, Krank und Hinweise im Monat). Beide erscheinen nur mit dem Recht auf die Pflichtberichte (`ViewFinance`); die Summe der Gutscheine steht zusätzlich nur mit „Berichte mit Beträgen“ (der Server lässt sie sonst weg). Sie zeigen dieselben Zahlen wie dort; sie folgen dem Datum der Pflichtberichte, nicht dem Zeitraum des Berichts. Die Pflichtberichte bleiben unverändert. Beide Stellen teilen sich die Tabelle der Arbeitszeit (`WorkingTimeTable`).
- Die Karten des Überblicks liegen in `CardColumns`: gleich breite Spalten, jede Karte so hoch wie ihr Inhalt, nichts abgeschnitten (design.md 5.5). Die Rangbalken kürzen nur den Namen, nie den Wert; „Standorte“ nennt die Standorte mit Namen.
- Die Verlaufsdiagramme bekommen eine Datumsachse (erster und letzter Tag und jeder Montag, eine Marke ohne Platz entfällt) und links eine Werteskala (Höchstwert, Mitte, 0, mit Einheit); im Überblick steht kompakt nur der Höchstwert (design.md 5.35).

## Nachtrag 02.12.2026 (T-147): Grenzwerte je Standort

Der Auftraggeber hat mit der Planfreigabe vom 28.11.2026 verlangt, die Grenzwerte je Standort einstellbar zu machen. Das ersetzt „Die Grenzwerte sind fest“ und die zurückgestellte Option oben.

- Einstellbar sind die zehn Werte der Tabelle unter „Das fällt auf“ (außer der Behandlung mit Verlust), alle als ganze Zahlen. Die bisherigen Werte sind die Vorgaben; ohne gespeicherte Zeile ändert sich nichts.
- Fest bleiben die Kassendifferenz (sie speist auch die Hinweise des Berichts per Mail), die Zahl der Funde (fünf, je zwei Personen und Behandlungen) und die eigenen Grenzen des Berichts per Mail.
- Lesen und Ändern nur mit dem Recht, den Standort zu verwalten (`ManageLocation`): Inhaber, Manager, Standortleitung (eigene Standorte). Nicht über „Berichte mit Beträgen“, weil sich dieses Recht auch der Rezeption geben lässt.
- Die Maske ist die Seitenleiste „Grenzwerte“ neben dem Bericht, erreichbar bei „Das fällt auf“, keine neue Verwaltungsseite.

## Nachtrag 02.12.2026 (T-148): Kassendifferenz, Umsatzsteuer, Lohnkosten

- **Kassendifferenz je Tag** (Reiter Umsatz) liest die festgeschriebenen Tagesabschlüsse; Überschuss und Fehlbetrag stehen getrennt.
- **Umsatzsteuer je Satz** (Reiter Umsatz) rechnet je Beleg mit der Steuerlogik der Kassa und addiert je Satz. Verkaufte Wertgutscheine und die Rappenrundung sind nicht steuerbar und stehen getrennt.
- **Lohnkosten** (Reiter Personal) sind die eingetragenen Zeiten mal die Arbeitgeberkosten je Stunde aus „Kosten“. Sie brauchen „Berichte mit Beträgen“ und zusätzlich `ManageLocation` oder `ViewStaffRecords`, weil sie den Satz je Person zeigen; die Rezeption sieht sie damit nie.
- Alle drei stehen in der Maske und in PDF, Excel und Word, nicht im Bericht per Mail und nicht bei der KI.

## Nachtrag 02.12.2026 (T-149): offene Gutscheine, Stornos unter 24 Stunden, Krankenstand

- **Offene Gutscheine** (Reiter Umsatz): einzeln für den ganzen Betrieb, Stand heute, frühestes Ablaufdatum zuerst, höchstens 100 Zeilen. Vom Code nur die letzten vier Zeichen, keine Gästedaten. Nur mit „Berichte mit Beträgen“.
- **Stornos unter 24 Stunden** (Reiter No-Shows und Stornos): nur Stornos durch Gäste; der Zeitpunkt kommt aus dem Verlauf (`sync.history`). Die Grenze ist fest und nicht die Stornofrist des Standorts. Keine Auffälligkeit und keine Kennzahl.
- **Krankenstand** (Reiter Personal) ist ein Gesundheitsdatum: nur die Summe der Tage im Zeitraum und im Vergleichszeitraum, ohne Namen. Nur mit `ManageLocation` oder `ViewStaffRecords`. Nicht im PDF, das aus der Maske per Mail verschickt wird, nicht im Wochen- oder Monatsbericht, nicht bei KI und Assistent.
- Alle drei stehen in der Maske und in PDF, Excel und Word.
