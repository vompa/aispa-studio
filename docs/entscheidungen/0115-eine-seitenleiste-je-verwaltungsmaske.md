# 0115. Details und Formulare der Verwaltung bleiben sichtbar: eine Seitenleiste je Maske

- **Status:** angenommen
- **Datum:** 04.12.2026
- **Entschieden von:** Auftraggeber (Öffnen wie im Verlauf, alle Fundstellen; 03.12.2026), Einzelheiten Claude, autonom nach ADR 0019

## Kontext

Die Einzelheiten eines Materials standen als Karte im Rollbereich der ganzen Maske „Lager“. Beim Scrollen verschwanden sie. Denselben Fehler hatten „Bewegung buchen“, das Materialformular, Lagerorte, Lieferanten, die Tageskorrektur unter **Team** › **Zeiten** und drei Formulare der Personenkarte. Der Auftraggeber hat verlangt, die Artikeldetails wieder in einer Seitenleiste zu öffnen, wie im Verlauf, und die anderen Verwaltungsmasken mit anzusehen.

## Optionen

| Option | Bewertung |
| --- | --- |
| A: Karten im Rollbereich lassen und beim Öffnen hinscrollen | wenig Umbau, aber beim weiteren Scrollen verschwindet das Formular wieder |
| B: Fenster oder Dialoge je Formular | bleibt sichtbar, verdeckt aber die Liste und weicht von den anderen Verwaltungsmasken ab |
| C: Rechte Seitenleiste außerhalb des Rollbereichs; Lagerorte und Lieferanten mit stehendem Formular neben der Liste | gewählt |

## Entscheidung

**1. Eine Leiste rechts je Maske.** Der Baustein ist `SidePanel`. Eine neue Leiste ersetzt die offene. Eine Reiterschiene unten gibt es hier nicht ([design.md](../design.md) 5.12 Punkt 12).

- **Lager:** Einzelheiten eines Materials, „Bewegung buchen“ und Materialformular teilen sich einen Platz.
- **Team › Zeiten:** die Zeiten des geöffneten Tages.
- **Personenkarte:** der Tag der Zeiten, der Verlauf und die Formulare von „Zuständigkeiten“, „Personalakte“ und „Regelungen und Vollmachten“. Sichtbar ist höchstens eine Leiste. Ein Formular oder Tag ist in anderen Bereichen der Karte ausgeblendet und behält seine Eingaben.

**2. Rückfrage vor dem Verwerfen.** Verdrängt eine neue Leiste eine mit eigenen Eingaben, fragt die App zuerst. Das gilt auch für Kreuz und Esc.

- Materialformular, Tag und Formulare der Personenkarte: „Änderungen speichern?“ mit **Speichern**, **Verwerfen** und **Abbrechen**.
- „Bewegung buchen“, neu mit Rückfrage: „Bewegung noch buchen?“ mit **Buchen**, **Verwerfen** und **Abbrechen**. Den Anfangsfokus hat **Abbrechen**, damit ein gewohnheitsmäßiges Enter nie bucht.
- Eine bloße Vorbelegung aus Zeile, „Nachfüllen“ oder Scan zählt nicht als Eingabe.

**3. Daneben oder darüber.** Der Baustein `SidePanelHost` stellt die Leiste neben den Inhalt, wenn dieser dabei seine Mindestbreite behält, sonst rechtsbündig darüber. Die Mindestbreite ist im Lager 750 und unter **Team** › **Zeiten** 1024. Auf der Personenkarte liegen die Leisten immer rechtsbündig über der Karte.

**4. Lagerdetails öffnen wie im Verlauf.** Ein Klick wählt die Zeile. Doppelklick oder Enter öffnet die Leiste. Offen folgt sie der Auswahl. Esc oder das Kreuz schließt sie. Ein Wechsel von Reiter, Ansicht oder Standort schließt sie ebenfalls; filtert die Suche die gewählte Zeile weg, auch. Ein Sprung aus Kalender oder Assistent öffnet sie direkt, ein Scan ohne Recht zu buchen auch.

**5. Lagerorte und Lieferanten ohne Leiste.** Liste (bis 300) und Formular (bis 720) passen nicht in 360 ([design.md](../design.md) 6, „Kopf des Lagers“). In „Einrichtung“ rollt deshalb nicht die Seite: Der Abschnitt füllt die Resthöhe, Liste und Formular rollen getrennt, Kopf und Fuß der Formularkarte stehen fest. Reicht die Höhe nicht (unter 260 für den Abschnitt), rollt wieder die ganze Seite.

**6. Fuß der neuen Leisten.** Felder rollen, Fehler und Knöpfe stehen fest unter einem Trenner. Innenabstand 20/12 (Einzelheiten eines Materials: 16/4), unten 60 wegen der runden KI-Schaltfläche.

| Leiste | Knöpfe im Fuß |
| --- | --- |
| Einzelheiten eines Materials | Aktionsblock nach design.md 5.12 Punkt 6: **Buchen** (primär), **Nachfüllen**, **Ändern**, je in voller Breite, ohne Trenner |
| Bewegung buchen | **Buchen** (primär, volle Breite) |
| Material anlegen und ändern | **Material anlegen** bzw. **Speichern** (primär), **Abbrechen** (Ghost) |
| Zuständigkeiten, Personalakte, Regelungen | primär mit Gegenstand („Zertifikat speichern“ usw.), **Verwerfen** (Ghost); es schließt die Leiste ohne Rückfrage |
| Tag der Zeiten | **Speichern** / **Verwerfen** (`SaveBar`), dazu **Entfernen** beim Ändern; **Verwerfen** schließt nur die Eingabe, die Leiste bleibt |

**7. Fokus.** Beim Öffnen geht der Fokus in die Leiste. Setzt ein Formular ihn selbst auf ein Feld, bleibt er dort. Öffnet die Leiste nach Kreuz, Esc oder „Abbrechen“ wieder, um zu fragen, liegt der Fokus im Dialog; nach „Abbrechen“ im Dialog kehrt er an die frühere Stelle in der Leiste zurück. Beim Schließen geht er auf den Auslöser zurück, außer er steht schon woanders. Im Lager führt das Schließen der Detailleiste auf die gewählte Zeile.

## Offen: Widerspruch im Design-Brief zum Fuß

- [design.md](../design.md) 5.1 (und 6 Punkt 5) verlangt in Seitenleiste und Dialog „Speichern“ und daneben „Abbrechen“ (Ghost, schließt). Der Fuß hat eine Trennlinie oben und den Innenabstand 12/16.
- design.md 6, Punkt 9 „Formular als Seitenleiste“ (Schließzeiten), beschreibt den Fuß dagegen als „Speichern / Verwerfen“, rechts „Löschen“, mit 60 Abstand nach unten.

Die neuen Leisten folgen keiner der beiden Stellen durchgehend (Tabelle oben). Ältere Leisten und die `SaveBar` bleiben unverändert. Eine Vereinheitlichung ist nicht Teil dieser Entscheidung.

## Begründung

Eine Leiste außerhalb des Rollbereichs bleibt bei jeder Listenlänge sichtbar, und das Verhalten kennt die Rezeption aus dem Verlauf. Zwei Leisten übereinander verbietet design.md 5.12. Beim Mindestfenster bliebe der Materialliste neben der Leiste praktisch kein Platz, darum darf sie darüber liegen.

## Folgen und Stand

Gegenüber früher entfällt:

- Ein einfacher Klick auf ein Material öffnet die Einzelheiten nicht mehr.
- Das ständig sichtbare leere Formular „Material anlegen“ unter der Materialliste. Es öffnet als Leiste über **Material anlegen**, **Ändern** oder nach einem unbekannten Scan-Code. Damit weicht diese Entscheidung von [ADR 0099](0099-anlegen-entfernen-und-leerer-betrieb.md) ab, soweit dort „Neu“ ein stehendes Materialformular voraussetzt. „Neu“ fest über der Liste bleibt. Das Menü „⋯“ steht im Kopf der Leiste.
- Einzelheiten, „Bewegung buchen“ und Materialformular stehen nicht mehr gleichzeitig offen.
- Auf der Personenkarte sind Formulare in „Personalakte“ und „Regelungen und Vollmachten“ nicht mehr gleichzeitig offen.

Unverändert bleibt der Tageseditor im Wochenplan (Fenster unter der Zelle, design.md 6 Punkt 8).

Code: `Controls/SidePanel.cs`, `Controls/SidePanelHost.cs`, `ViewModels/StockViewModel.cs` (`StockSidePanel`), `ViewModels/CardFormViewModel.cs`, `Views/StockView.axaml`, `Views/TeamView.axaml`.

## Quellen

- Aufgabe T-212
- [ADR 0098](0098-verwaltungsmasken-eine-schiene-uebersicht-seitenleiste.md), [ADR 0099](0099-anlegen-entfernen-und-leerer-betrieb.md)
- [Design-Brief](../design.md) 5.1, 5.12 und 6
