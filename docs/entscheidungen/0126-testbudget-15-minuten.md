# 0126. Testbudget: die ganze Prüfkette in 15 Minuten

- **Status:** angenommen
- **Datum:** 18.12.2026
- **Entschieden von:** Auftraggeber

## Kontext

Die automatischen Tests liefen mehrere Stunden: die API-Tests 51 Minuten, die Ansichtstests der Windows-App 1 Stunde 43 Minuten in einem Prozess. Die Zeit steckte weniger in der Zahl der Tests als in ihrem Aufbau (Serverstart je Test, Wartezeiten, wiederholtes Einspielen der Beispieldaten). Der Auftraggeber will eine einzige Prüfkette, die lokal in höchstens 15 Minuten durchläuft, ohne Handtests und Live-Tests.

## Optionen

| Option | Bewertung |
| --- | --- |
| Schnelle Kette für den Alltag, voller Langlauf am Rundenende | zwei Wahrheiten; der Langlauf wird übersprungen, sobald er stört |
| Eine Kette mit festem Budget; was nicht passt, wird beschleunigt, zusammengelegt oder gestrichen | gewählt |

## Entscheidung

1. **Eine Kette, ein Budget:** `pwsh scripts/check.ps1` fährt Release-Build, Format, Web-Kette, API-Tests, die Tests der Windows-App und die Ansichtstests. Das Budget ist 15 Minuten auf dem Entwicklungsrechner. Das Skript meldet die Zeit je Schritt und endet mit Exitcode 3, wenn die Kette grün, aber über dem Budget ist.
2. **Erst den Aufbau beschleunigen, dann streichen.** Ohne Verlust an Prüfung gelten:
   - Die API übersetzt ihre Endpunkte beim Bauen (`EnableRequestDelegateGenerator`), nicht bei jedem Serverstart. Das ist die einzige Änderung am Produktivcode; die OpenAPI-Beschreibung ist unverändert.
   - Das PostgreSQL der Tests läuft ohne Plattensicherheit (`fsync=off`).
   - Ansichtstests warten nicht mehr pauschal. Wer echte Zeit braucht (Tooltip, Übergang), wartet mit `PumpRealTime()`.
   - Ansichtstests laufen in zwölf Prozessen, verteilt nach gemessener Laufzeit.
   - Ein Test, dessen Dienst über alle Spas der Datenbank läuft, bekommt eine eigene Datenbank (`OwnApi`).
3. **Die Tests der Beispieldaten bleiben, wie sie waren** (Auftraggeber, 19.12.2026): alle Uhrzeit-Reihen, alle Situationen und je Test die eigene Einspielung. Ein Versuch mit gemeinsamen Ständen und gekürzten Reihen brachte im Gesamtlauf rund eine Minute und wurde zurückgenommen.
4. **Regeln fürs Streichen und Zusammenlegen:**
   - Ein Ansichtstest ohne Prüfung an der Oberfläche entfällt, wenn ein ViewModel- oder API-Test die Aussage trägt.
   - Feldprüfungen je Feld und Variante weichen ein bis zwei Abläufen je Feldart.
   - Datenreihen behalten Grenzfälle und einen Normalfall.
   - Der Dunkel-Fall bleibt nur, wo Farbe oder Kontrast geprüft wird.
   - Je Maske ein realistischer Ablauf als Inhaberin statt Einzeltests je Knopf.
5. **Ohne Abstriche bleiben:** Kassa und Steuer, Mandantentrennung und Rechte, Gesundheitsdaten, Belegungslogik und je Fachbereich der Ablauf buchen, kassieren, Bericht. Jeder Test, der ein Handbuchbild erzeugt, bleibt.
6. **Neue Tests zahlen ins Budget ein.** Wer die Kette über 15 Minuten hebt, beschleunigt oder ersetzt im selben Schritt einen vorhandenen Test.

## Begründung

Eine Kette, die in einer Viertelstunde läuft, wird vor jeder Übernahme ganz gefahren. Ein Langlauf von Stunden wurde in der Praxis gezielt umgangen, und Fehler fielen erst am Rundenende auf.

## Folgen und Stand

- Weniger Abdeckung an zwei Stellen: Ausfall-Szenarien und Nachprüfungen einzelner Befunde aus Durchsichten.
- Gestrichene Ansichtstests liefern im Bildlauf kein Bild mehr; die Handbuchbilder sind vollständig.
- Die Liste der gestrichenen und zusammengelegten Tests mit Begründung und die gemessenen Zeiten stehen im PR-Protokoll.
- Nachtrag zu [ADR 0110](0110-welcher-test-wohin.md): Dunkel-Fälle ohne Farbprüfung entfallen auf Entscheidung des Auftraggebers vom 18.12.2026.
