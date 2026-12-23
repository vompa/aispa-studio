# 0127. Eine Migration je Datenbankbereich, die die Datenbank anlegt

- **Status:** angenommen
- **Datum:** 23.12.2026
- **Entschieden von:** Auftraggeber

## Kontext

Die Hauptdatenbank entstand aus 157 Migrationen mit gut einer Million Zeilen, die Online-Buchung aus 12. Der größte Teil waren Zwischenstände und Datenübernahmen aus der Entwicklung. Vorgabe vom 22.12.2026: „ein sauberes Migration file, also nur eines, was die Datenbank anlegt“.

## Optionen

| Option | Bewertung |
| --- | --- |
| A: Alte Migrationen behalten | Alte Datenbanken laufen weiter; Bauen und Anlegen bleiben langsam, der Verlauf unübersichtlich |
| B: Zusammenfassen und den letzten alten Stand übernehmen | Kein Neuanfang für aktuelle Vorabversionen; Übergangscode, der später wieder heraus muss |
| C: Zusammenfassen und alte Datenbanken abweisen | gewählt |

## Entscheidung

- Hauptdaten (`Data/Migrations`) und Online-Buchung (`Online/Migrations`) haben je genau eine Migration `InitialCreate`. Der Schlüsselring (`System/KeyStoreMigrations`) hatte schon nur eine. Es sind drei, weil jeder Bereich eine eigene Versionstabelle hat.
- Regeln, die Entity Framework nicht aus dem Modell erzeugt, stehen in `Data/DatabaseRules.cs`: die Sperre gegen Doppelbuchungen und der Prüfstand der Kassa. `DatabaseRulesTests` prüft, dass sie da sind.
- Eine Datenbank aus einer früheren Vorabversion weist die App ab: beim Start (auch ohne `Database:MigrateOnStartup`), beim Befehl `migrate` und als zentrale Datenbank beim Abgleich. Sie nennt den Grund und ändert die Daten nicht. Eine alte Sicherung legt der Einzelplatz nach dem gescheiterten Start beiseite.
- Ausnahme: Das Beispiel-Spa legt sich neu an, wenn sein Stand zu alt ist. Es enthält nur Beispieldaten.
- Ab jetzt bekommt jede Änderung am Schema wieder eine eigene Migration. Vor Version 1.0 lässt sich der Schritt wiederholen, ab 1.0 nicht mehr.

## Begründung

Vor Version 1.0 gelten keine Übergänge und keine Datenübernahme (Auftraggeber, 15.12.2026). Der Vergleich beider Schemas aus dem Katalog von PostgreSQL ergab bei 2.871 Merkmalen nur erklärte Unterschiede:

- 68 Spaltenvorgaben, die frühere Migrationen beim Nachrüsten von Spalten hinterlassen hatten. Keine direkte Einfügung verlässt sich darauf.
- Der Trigger `legacy_register_fiscal_fields`. Er half nur älteren App-Ständen beim Abgleich, und deren Datenbanken gibt es mit diesem Stand nicht mehr.

## Folgen und Stand

- Der Quelltext der Migrationen schrumpft von gut einer Million auf rund 30.000 Zeilen. Ein voller Build der API dauert 20 statt 66 Sekunden, das Anlegen der Datenbank 5 statt 15 Sekunden (je einmal gemessen).
- Fünf Tests zu alten Übergängen sind entfallen. Einer davon prüfte nebenbei den Prüfstand der Kassa beim Einfügen und Löschen; das prüft jetzt `DatabaseRulesTests`. Neu sind Tests für die Regeln, das Abweisen und das vollständige Zurückrollen.
- Wer eine Vorabversion nutzt, fängt mit einer leeren Datenbank an. Eine Installation mit dem Setup aktualisiert sich selbst; wie der leere Datenordner entsteht, steht in der Hilfe zum Einzelplatz.

## Quellen

- [ADR 0041](0041-einzelplatz-standalone-und-zuschaltbare-webmodule.md): Einzelplatz und Abgleich
- [ADR 0087](0087-mehrinstanz-betrieb.md): Befehl `migrate`
