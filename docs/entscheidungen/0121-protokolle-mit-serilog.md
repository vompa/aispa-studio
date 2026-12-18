# 0121. Protokolle mit Serilog auf diesem PC

- **Status:** angenommen
- **Datum:** 15.12.2026
- **Entschieden von:** Auftraggeber (Umfang: begrenzte Größe, Ansicht in der App, nur dieser PC, betriebsübergreifend vorgesehen, aber nicht eingebaut), Einzelheiten Claude, autonom nach ADR 0019

## Kontext

Die Windows-App schrieb nur Fehler als Fließtext in eine Datei, die unbegrenzt wuchs und weder Stufe noch Version noch Zusammenhang hatte. Die API protokolliert strukturiert, im Einzelplatz blieb davon aber nur die Konsolenausgabe. Verlangt waren begrenzte Größe, eine Ansicht in der App und ein später mögliches betriebsübergreifendes Logging.

## Optionen

| Option | Bewertung |
| --- | --- |
| Eigene Datei-Senke | Keine Abhängigkeit, aber Wechsel, Grenzen und JSON selbst bauen und pflegen |
| Serilog mit `AddSerilog` | Üblicher Weg, setzt für seinen Provider aber einen Filter auf Trace und hebelt `Logging:LogLevel` aus |
| Serilog als zusätzlicher `ILoggerProvider` | gewählt: Filter, Konsole und OpenTelemetry bleiben unverändert |
| Seq als Ansicht | Verworfen: nicht Open Source, eigener Dienst, Image rund 230 MB |

## Entscheidung

- Die vorhandenen Aufrufe hinter `ILogger` bleiben. In der API schreibt Serilog nur die Dateien, als zusätzlicher Logger (`SerilogLoggerProvider`), nicht über `AddSerilog`.
- Dateien sind JSON je Zeile im Ordner `protokolle`: `app-<Datum>.json`, `api-<Datum>.json` und für Fehler `errors-app-<Datum>.json` und `errors-api-<Datum>.json`. Die App schreibt immer, die API nur mit `Logs:Directory` (setzt nur der Einzelplatz).
- Grenzen je Quelle: neue Datei täglich und ab der Höchstgröße. Normale Dateien 5 MB, 30 Tage, höchstens 40; Fehlerdateien 2 MB, 90 Tage, höchstens 100 (je höchstens 200 MB). Die Dateizahl liegt über der Zahl der Tage, damit im Normalfall die Tagesgrenze greift. `datenbank.log`, `sicherung.log` und `vor-update.log` wechseln ab 10 MB und behalten drei alte Stände. Die API liest die Werte aus dem Abschnitt `Logs`, die App aus `LogLimits`.
- Keine Personendaten in den Einträgen, die AISPA selbst schreibt: nur Kennungen (`TenantId`, `UserId`, `CorrelationId`), statt des Rechnernamens eine zufällige Kennung je Installation (`Device`, 8 Hex-Zeichen, in `device-id.txt` im Protokollordner). Eine Prüfsumme des Namens ließe sich durch Ausprobieren auflösen. Die Dateien schreiben den rohen Anfragepfad nicht (`RequestPath`), denn öffentliche Links tragen dort ihr Token.
- Bei einem Verbindungsfehler und bei einer Antwort ab 500 schreibt die App einen Eintrag mit der `CorrelationId` der Anfrage. In Production protokolliert die API keine SQL-Befehle.
- Die Maske „Protokolle“ liest die Dateien dieses PCs, ebenso die Startseite, wenn der Einzelplatz nicht startet.

## Begründung

Serilog bringt Wechsel, Aufbewahrung und ein festes JSON-Format mit, ohne die Aufrufe im Code zu ändern. Ein Server für die Ansicht passt nicht zu einem Einzelplatz.

## Folgen und Stand

- Umgesetzt: `src/AispaStudio.Api/System/FileLogging.cs` und `RequestLog.cs`, `src/AispaStudio.Desktop/Services/AppLogFiles.cs`, `LogRotation.cs` und `LogFileReader.cs`, Maske `LogView`.
- Fehlertexte aus Windows, Datenbank oder anderen Programmen können weitere Angaben enthalten. Die Hilfe sagt das.
- Offen vor einem betriebsübergreifenden Logging (eigener ADR):
  - OpenTelemetry bekommt `RequestPath` weiterhin, also auch die Token öffentlicher Links.
  - Fehlertexte müssen vor dem Versenden gefiltert werden.
  - Der Betrieb muss zustimmen.
- Vorbereitet sind nur die festen Feldnamen (`LogFields`) und `TenantId`. Es gibt kein neues Ziel und keine neue Einstellung dafür.

## Quellen

- [ADR 0041](0041-einzelplatz-standalone-und-zuschaltbare-webmodule.md), [ADR 0098](0098-verwaltungsmasken-eine-schiene-uebersicht-seitenleiste.md)
- PR-Protokoll, Abschnitt „Protokolle mit Serilog“
