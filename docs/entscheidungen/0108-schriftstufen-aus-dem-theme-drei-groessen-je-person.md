# 0108. Schriftstufen aus dem Theme: drei Größen je Person

- **Status:** angenommen
- **Datum:** 29.11.2026
- **Entschieden von:** Auftraggeber (app-weit, drei Größen, je Person, Vorgabe „Wie Windows“, Mehrsprachigkeit vorbereiten); Einzelheiten Claude, autonom nach ADR 0019

## Kontext

Der Auftraggeber meldete wiederholt, die Schrift im unteren Bereich der Windows-App sei zu klein. Die Mindestgröße vom 17.11.2026 im Brief (12 px für Beschriftungen und Hinweise) war zu niedrig, und viele Ansichten nannten ihre Schriftgröße selbst. Wer eine größere Schrift brauchte, konnte sie nicht einstellen.

Der Auftraggeber hat entschieden: Die Änderung gilt app-weit. Schriftgrößen und Schriftstil kommen aus dem Theme. Es gibt drei Schriftgrößen zur Wahl, und die Wahl gilt je Person. Die Vorgabe heißt „Wie Windows“. Die Mehrsprachigkeit wird dabei vorbereitet.

## Optionen

| Option | Bewertung |
| --- | --- |
| Nur die Mindestgrößen anheben | Verworfen; löst die Meldung für heute, lässt aber keine Wahl und gibt jeder Person dieselbe Größe. |
| Windows-Textgröße als Faktor direkt anwenden | Verworfen; ein Faktor wie 1,37 ergäbe Zwischenwerte, die niemand geprüft hat, und sprengt Leisten und Kalender. |
| Wahl je Arbeitsplatz speichern | Verworfen; wer an einem anderen Rechner anmeldet, fände die Vorgabe statt der eigenen Wahl. |
| Drei Stufen im Theme, Wahl je Person | Gewählt. |

## Entscheidung

**Mindestgröße.** Nichts Lesbares steht unter 13 px. 12 px bleiben nur für Pillen, Kennzeichen und die Tasten der Kürzel-Leiste (Stufe „Mini“). Text und Werte stehen mindestens in 14 px. Die Festlegung ersetzt die Mindestgröße vom 17.11.2026 im Brief (design.md Abschnitt 3).

**Schrift aus dem Theme.** `Themes/Type.axaml` führt alle Schriftgrößen, Zeilenhöhen, die Schriftfamilie (`FontFamilyText`) und die mitwachsenden Maße als Ressourcen. Ansichten nennen keine Schriftgröße mehr, nur Ressourcen oder Klassen. Ausgenommen sind das Anmelde- und das Startbild; ein Test (`DesignTokenTests.Type.cs`) hält das fest. Die Werte aller drei Stufen stehen in `Services/TypeScale.cs`.

**Drei Stufen.** Größe/Zeilenhöhe in Normal | Groß | Sehr groß:

| Stufe | Normal | Groß | Sehr groß |
| --- | --- | --- | --- |
| Titel | 22/28 | 24/30 | 28/34 |
| Überschrift | 18/24 | 20/26 | 22/28 |
| Zwischentitel | 16/22 | 18/24 | 20/26 |
| Text | 14/20 | 16/22 | 18/24 |
| Klein | 13/18 | 14/20 | 16/22 |
| Beschriftung (halbfett) | 14/20 | 16/22 | 18/24 |
| Mini | 12/14 | 13/16 | 14/18 |

Mit der Stufe wachsen auch die Mindesthöhen (Zeile 36 | 40 | 44, Bedienelement 34 | 38 | 42), die Navigationsleiste (100 | 108 | 120), das Suchfeld im Verlauf (300 | 340 | 380) und die Geometrie des Kalenders (Faktor 1 | 1,15 | 1,3).

**Wahl je Person.** In der Navigationsleiste bietet „Aa Schrift“ vier Möglichkeiten an: Wie Windows, Normal, Groß, Sehr groß. Die Wahl steht am Konto (`AispaUser.TextSize`, leer heißt „Wie Windows“), kommt im Feld `textSize` von `CurrentUser` zur App und wandert so mit der Anmeldung. `PUT /api/auth/me/text-size` speichert sie; der Endpunkt ändert nur die eigene Person und hat kein `AccessRight`. Scheitert das Speichern, gilt die Größe bis zum Abmelden, und die App meldet es.

**„Wie Windows“.** Die App liest die Windows-Textgröße (Barrierefreiheit): bis 110 % Normal, bis 130 % Groß, darüber Sehr groß. Der Wert bestimmt nur die Stufe, er wird nicht zusätzlich angewendet. Nie kleiner als Normal. Vor der Anmeldung und nach dem Abmelden gilt die Windows-Stufe.

**Tabellen.** Köpfe stehen in der Beschriftung, dunkel und einzeilig; Zeilen haben eine Linie und eine Mindesthöhe (`TextBlock.tablehead`, `Border.tablerow`).

**Web.** Keine Schrift unter 13 px außer einer benannten Liste (Prüfung in `web/src/cssRules.test.ts`); `--label-size` ist 14.

**Berichte im kleinsten Fenster.** Bei 1100 × 680 steht der Hinweis der Kennzahl-Karten im Überblick auf zwei Zeilen gekürzt; der volle Text steht im Tooltip.

**Mehrsprachigkeit vorbereitet.** Die Schriftfamilie steht an einer Stelle. Beschriftete Elemente haben keine feste Breite und Höhe, nur Mindestmaße; Text kürzt mit Tooltip oder bricht um. Die Stufe ist am Server ein Enum. Nicht Teil dieser Entscheidung: Sprachdateien, Sprachwahl und Übersetzungen.

## Begründung

Drei Stufen sind prüfbar: Jede Maske lässt sich in allen drei ansehen. Ein freier Faktor wäre es nicht. Die Wahl am Konto folgt der Person, nicht dem Gerät; im Spa teilen sich mehrere Personen einen Empfangsrechner. „Wie Windows“ nimmt die Einstellung ernst, die jemand schon getroffen hat, ohne sie zu vervielfachen. Schrift aus dem Theme macht die Größe an einer Stelle änderbar und verhindert, dass neue Ansichten die Regel unterlaufen.

## Folgen

- Alle Ansichten, Tests und Hilfebilder zeigen die Stufe „Normal“; die Werte sind seit T-155 größer als vorher (Klein 13 statt 12, Text und Beschriftung 14).
- Eine neue Maske wird in „Sehr groß“ bei 1440 × 900 angesehen (masken.md, Kurz-Checkliste); das dient zugleich als Probe für längere Texte anderer Sprachen.
- „Sehr groß“ ist ab 1440 × 900 geprüft; bei 1100 × 680 sind nur „Normal“ und „Groß“ geprüft. In „Sehr groß“ rollt der Kalender bei sechs Spalten waagrecht, und „Tag einpassen“ passt in „Groß“ und „Sehr groß“ nicht mehr ohne Rollen.
- Handy-Apps und Dashboard folgen wie bisher der Einstellung des Geräts. Die Hilfe im eingebetteten Browser zoomt mit der Stufe (1,0 / 1,15 / 1,3, auch zur Laufzeit; im echten WebView2 noch nicht von Hand geprüft).
- Neue Spalte am Konto (Migration `UserTextSize`).

## Offen

Mehrsprachigkeit als eigene Aufgabe (Sprachdateien, Sprachwahl, Übersetzungen); die Raumkosten-Tabelle in der Kostenmaske auf das Tabellenmuster umstellen; verwaiste Regeln der alten Team-Oberfläche in `web/src/index.css` prüfen und entfernen.
