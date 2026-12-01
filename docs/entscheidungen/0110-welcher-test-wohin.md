# 0110. Welcher Test wohin

- **Status:** angenommen
- **Datum:** 01.12.2026
- **Entschieden von:** Auftraggeber (Dunkel-Läufe ohne Farbprüfung nur noch im Bildlauf); übrige Punkte Claude, autonom nach ADR 0019

## Kontext

Eine Auswertung vom 01.12.2026 zählt 5.596 C#-Testmethoden: 1.979 API-Tests gegen PostgreSQL, 2.369 ViewModel-Tests der Windows-App und 1.248 Ansichtstests (Avalonia Headless). Rund 90 % davon sind reine Funktionstests, rund 1 % reine Design-Tests, rund 7 % gemischt und gut 1 % global.

Die Auswertung fand vier Befunde:

- 151 Ansichtstests liefen je hell und dunkel, 113 davon ohne Farb- oder Kontrastprüfung. Alle 113 sind umgestellt; wer nur das Schema setzt, prüft keine Farbe. Die dunklen Bilder gehen nicht ins Handbuch. Sie werden aber für die Abnahme nach [docs/design.md](../design.md) Abschnitt 12 Punkt 9 gebraucht („Bild je Modus im PR“).
- Zwölf Namens-Scans je Verwaltungsbereich hatten je eine eigene Typliste. Der Bereich Kassen hatte keinen Scan.
- Einzelne Tests prüften nur feste Werte.
- Manche Ansichtstests prüften nichts, was erst die Oberfläche zeigt.

## Optionen

| Option | Bewertung |
| --- | --- |
| Dunkel-Fälle ganz streichen | Verworfen. Die dunklen Bilder für die Abnahme fielen weg. |
| Namens-Scans je Bereich durch einen globalen Test ersetzen | Verworfen. Die Scans laufen je bis zu 15 Zustände ab. Der globale Test sähe nur den Grundzustand. |
| Alle Ansichtstests ohne Oberflächen-Assert auf ViewModel-Ebene umziehen | Verworfen. Der Aufwand hat keinen Anlass. |
| Fünf Regeln für neue und geänderte Tests, dunkle Läufe ohne Farbprüfung nur im Bildlauf | Gewählt. |

## Entscheidung

Neue und geänderte Tests folgen den fünf Regeln aus [docs/arbeitsweise.md](../arbeitsweise.md) Abschnitt 3, „Welcher Test wohin“:

1. Ein Test liegt auf der tiefsten Ebene, die ihn prüfen kann: API-Test, ViewModel-Test, erst dann Ansichtstest.
2. Ein Ansichtstest hat mindestens ein Oberflächen-Assert an einem Steuerelement (Sichtbarkeit, Name, Fokus, Lage, Zustand).
3. Design gilt als Regel, nicht als Zahl. Feste Pixel-, Schrift- und Farbwerte prüfen die Token-Tests (`DesignTokenTests`) einmal. Ein fester Wert, der eine Entscheidung festhält und in keinem Token steht, hat genau einen Test am Stil. Masken prüfen Verhältnisse: bündig, nicht abgeschnitten, Kontrast mindestens 4,5 zu 1.
4. „Jede“, „alle“ und „keine“ prüft ein globaler Test, der seine Liste aus dem Produktivcode nimmt (zum Beispiel `shell.Pages`, `AdminPage.Groups`) und Ausnahmen mit Begründung führt. Zustands-Scans je Bereich nutzen den gemeinsamen Helfer `ScanNames`.
5. Zwei Farbschemata laufen nur bei einer Farb- oder Kontrastprüfung. Alle anderen Bildtests nehmen `ImageThemes`: hell im normalen Lauf, dunkel zusätzlich nur im Bildlauf (wenn `AISPA_SCREENSHOTS` gesetzt ist). Ein Quelltext-Test sichert das.

Bestehende Ansichtstests ohne Oberflächen-Assert ziehen nur um, wenn eine Aufgabe die Datei ohnehin anfasst.

## Begründung

Tiefe Tests sind schneller und zeigen die Ursache genauer. Ein Ansichtstest ohne Prüfung an einem Steuerelement prüft Logik auf dem teuersten Weg. Feste Werte je Maske ändern sich mit jeder Gestaltungsentscheidung und finden keinen Fehler. Eine Liste aus dem Produktivcode wächst mit der App, eine Liste im Test veraltet, wie der fehlende Scan für Kassen zeigt. Die dunklen Bilder bleiben für die Abnahme erhalten, weil der Bildlauf sie weiter erzeugt.

## Folgen und Stand

- In der CI entfällt für diese Masken der dunkle Durchlauf. Ein Fehler, der nur im dunklen Schema auftritt und keine Farbe betrifft, fiele dort erst im Bildlauf auf.
- Die Namens-Scans je Bereich bleiben bestehen und nutzen den gemeinsamen Helfer `ScanNames`. Die Schleife über die Gruppen der Verwaltung (`CheckGroupRails`) prüft zusätzlich jeden Bereich in dem Zustand, den ihr Test-Server liefert, und verlangt mindestens ein bedienbares Element im Inhalt. Neun Bereiche zeigen dort die Meldung „nicht geladen“, darunter Kassen; ihr geladener Zustand ist damit nur geprüft, wo ein eigener Scan des Bereichs besteht.
- Der Test, der nur die zwei Konstanten der Reiterbreiten wiederholte, ist entfernt. Der Test zum Listennamen bleibt, weil er eine Entscheidung des Auftraggebers festhält.
- Neun Bildtests mit einem zweiten Parameter neben dem Schema bleiben unverändert.
- Der Altbestand wird nicht gesammelt umgebaut.

## Quellen

- [docs/arbeitsweise.md](../arbeitsweise.md) Abschnitt 3, „Welcher Test wohin“
- [docs/design.md](../design.md) Abschnitt 12
- [ADR 0019](0019-autonomes-arbeiten-bis-zum-prototyp.md)
