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

Einstellbare Grenzwerte, Kassendifferenz und Umsatzsteuer je Satz, Lohnkosten und gestempelte Stunden, Liste einzelner Gutscheine mit Ablauf, Stornos unter 24 Stunden, Krankenstand, das Recht der Rezeption, die Berichte zu öffnen.
