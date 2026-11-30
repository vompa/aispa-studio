# 0106. Web-Teil: Formatierung mit Prettier, knip gegen eine Baseline

- **Status:** angenommen
- **Datum:** 28.11.2026
- **Entschieden von:** Auftraggeber (beides einführen, mit Baseline für den Altbestand); Werkzeug und Einzelheiten Claude, autonom nach ADR 0019

## Kontext

Eine Messung am 28.11.2026 zeigte im Web-Teil zwei Lücken. Die Formatierung prüfte nichts: Es gab weder Werkzeug noch Skript, und `src/help` war anders geschrieben als der Rest (Semikolons, doppelte Anführungszeichen). knip war installiert, lief aber nicht in der CI und meldete 241 Funde (28 unbenutzte Exporte, 213 unbenutzte exportierte Typen, davon 199 in `src/api/client.ts`). Ein einfacher CI-Schritt wäre vom ersten Tag an rot gewesen.

## Optionen

| Option | Bewertung |
| --- | --- |
| Prettier | Gewählt; liest die `.editorconfig`, ist verbreitet und in anderen Projekten des Auftraggebers schon die Formatprüfung. |
| oxfmt | Passt zu oxlint, der Reifegrad wurde aber nicht geprüft. |
| knip-Regeln abschalten, bis der Altbestand weg ist | Verworfen; versteckt auch neue Funde. |
| Erst alle 241 Funde beheben | Verworfen; eigener Auftrag, und bis dahin bliebe die CI ohne Prüfung. |
| knip gegen eine eingecheckte Baseline vergleichen | Gewählt; neue Funde sind sofort rot, der Altbestand bleibt stehen. |

## Entscheidung

**Formatierung.** `npm run format` schreibt, `npm run format:check` prüft; die CI ruft die Prüfung vor dem Lint auf. Geprüft werden `src/**/*.{ts,tsx,css}`, `scripts/*.mjs` und `vite.config.ts`. Die Einstellungen in `web/.prettierrc.json` folgen dem Stil, den der größte Teil des Codes schon hatte: ohne Semikolon, einfache Anführungszeichen, 140 Zeichen, zwei Leerzeichen. Ausgenommen ist die erzeugte `src/api/schema.d.ts`. Hilfetexte, JSON und HTML formatiert Prettier nicht.

**knip.** `npm run knip:check` (`web/scripts/check-knip.mjs`) vergleicht den Bericht von knip mit `web/knip-baseline.json`. Ein Fund, der dort nicht steht, ist ein Fehler. Ein Eintrag, den knip nicht mehr findet, ist ebenfalls ein Fehler, bis `npm run knip:baseline` die Datei verkleinert hat. Die Liste kann so nur schrumpfen. Ein Fund ist als Art, Datei und Name gespeichert, ohne Zeile, damit verschobener Code kein neuer Fund ist.

## Begründung

Formatierer kennen keine Baseline, deshalb gab es einen einmaligen reinen Format-Commit (87 Dateien). Er steht in `.git-blame-ignore-revs`, damit `git blame` ihn überspringt. Der Zeitpunkt war günstig: Nur drei offene Branches änderten je zwei Web-Dateien.

## Folgen und Stand

- Neue Web-Änderungen laufen vor dem Commit durch `npm run format`.
- Wer unbenutzten Code aus der Baseline entfernt, committet die verkleinerte `knip-baseline.json` mit.
- Offen: der Abbau der 241 Funde, vor allem der Typen in `src/api/client.ts`.
- Lokal einmalig: `git config blame.ignoreRevsFile .git-blame-ignore-revs`.

## Quellen

- `.github/workflows/ci.yml`, Job „Web“
- [Arbeitsweise, Abschnitt 3](../arbeitsweise.md)
