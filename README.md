<div align="center">

<img src="docs/bilder/aispa-mark.svg" width="72" height="72" alt="">

# AISPA Studio

**Eine Konzeptstudie zur KI-nativen Softwareentwicklung**: eine vollständige Software für Day-Spas,<br>
entworfen, gebaut und geprüft mit KI-Agenten.

[![CI](https://github.com/vompa/aispa-studio/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/vompa/aispa-studio/actions/workflows/ci.yml)
[![Lizenz: AGPL-3.0](https://img.shields.io/badge/Lizenz-AGPL--3.0-0d5c63.svg)](LICENSE)

[Installation](docs/installation/README.md) ·
[Funktionen](#funktionen) ·
[KI-native Entwicklung](#ki-native-entwicklung) ·
[Dokumentation](#dokumentation) ·
[Sicherheit](SECURITY.md)

</div>

> [!NOTE]
> AISPA Studio ist ein **Prototyp** zum Ansehen, Ausprobieren und Weiterbauen. Die Kassa signiert nur mit einer
> Test-Signatur, und der Server-Betrieb ist noch nicht für den Echtbetrieb freigegeben.

![Kalender der Windows-App: Termine des Teams an einem Tag, rechts die Details zum gewählten Termin](docs/bilder/windows-app/kalender.png)

## Worum es geht

AISPA Studio zeigt an einem echten Fachgebiet, wie Software KI-nativ entsteht: Ein Mensch gibt Ziele und Entscheidungen
vor, KI-Agenten planen, programmieren, testen und dokumentieren. Das Ergebnis ist kein Spielzeug,
sondern eine durchgehende Anwendung für Day-Spas mit bis zu 50 Mitarbeitenden in Österreich, Deutschland und der
Schweiz: Ressourcen-Kalender, Kassa nach RKSV und TSE, Online-Buchung, KI-Terminannahme über alle Kanäle, Vollkosten
je Behandlung und Berichte je Rolle.

Dieses Repository enthält das Programm, seine Tests und die Anleitungen. Die Arbeitsunterlagen (Anforderungen,
Entscheidungen, Design) werden getrennt geführt.

## Funktionen

| Bereich | Was es kann | Windows-App | Web | Handy |
| --- | --- | :---: | :---: | :---: |
| Kalender | Räume, Geräte und Therapeut:innen zugleich planen, ohne Doppelbuchung; Paare, Serien, Warteliste | ✓ | | |
| Kassa | Belege, Gutscheine, Tagesabschluss, Bondrucker und Kartenterminal; RKSV und TSE (im Prototyp Test-Signatur) | ✓ | | |
| Kunden | Kundenkarte, Vorlieben, Anamnese verschlüsselt, auch am Tablet | ✓ | | ✓ |
| Online-Buchung | Kundenbereich mit Konto, Gutscheinkauf und Terminverwaltung | | ✓ | ✓ |
| KI-Terminannahme | Anfragen per Mail, SMS, WhatsApp und Telefon lesen und als Termin vorschlagen; jede KI-Nachricht ist gekennzeichnet | ✓ | | |
| KI-Assistent | Fragen je Rolle beantworten; Pflichtzahlen rechnet nie die KI | ✓ | | |
| Team | Personenkarte, Dienstplan, Abwesenheit, Zeiten und Lohn an einer Stelle | ✓ | | |
| Mein Tag | Plan, nächster Termin, Beginn und Ende melden, Abwesenheit beantragen | | | ✓ |
| Lager und Kosten | Bestände, Verbrauch je Behandlung, Vollkosten pro Behandlung | ✓ | | |
| Berichte | Kennzahlen je Rolle, Exporte für Buchhaltung und Lohn | ✓ | | |
| Dashboard | Tagesüberblick für den Pausenraum, nur lesend, ohne Gesundheitsdaten | | ✓ | |

<p align="center">
  <img src="docs/bilder/windows-app/kassa.png" width="62%" alt="Kassa der Windows-App: offene Rechnung mit Bar, Karte und Gutschein bezahlt">
  &nbsp;
  <img src="web/src/help/images/web/myday-heute.png" width="20%" alt="Handy-App „Mein Tag“ mit den Terminen einer Therapeutin">
</p>

Alle Funktionen mit Einstellungen und Schnittstellen: [Funktionen im Detail](docs/features.md). Für Laien erklärt die
Seite [„Über AISPA Studio“](web/ueber/index.html) (im laufenden Programm unter `/ueber/`) Betriebsarten und
angebundene Dienste.

## Installation

| Betriebsart | Für wen | Anleitung |
| --- | --- | --- |
| **Einzelplatz** | ein Windows-PC, ohne Server und ohne Internet | [Einzelplatz](docs/installation/standalone.md) |
| **Mehrere PCs im Spa** | ein Haupt-PC, weitere PCs im selben Netz | [Weitere PCs verbinden](docs/installation/standalone.md#weitere-pcs-im-spa-verbinden) |
| **Eigener Server** | mehrere Standorte, Online-Buchung, Handy-Apps; mit Docker | [Server](docs/installation/server.md) |

Was ein PC oder Server dafür braucht: [Systemvoraussetzungen](docs/installation/README.md#systemvoraussetzungen).
Die Windows-App gibt es als Setup mit Updates (rund 200 MB) im Release
[„Windows-Setup“](https://github.com/vompa/aispa-studio/releases/tag/windows-setup) und nach jedem geprüften Stand als
ZIP-Datei im Release [„Windows-App“](https://github.com/vompa/aispa-studio/releases/tag/windows-app).

Ausprobieren mit Beispiel-Spa, nur mit Docker:

```bash
git clone https://github.com/vompa/aispa-studio.git
cd aispa-studio
docker compose up -d --build
```

Danach `http://localhost:5173/anmelden/` öffnen und unter „Testkonto des Beispiel-Spas“ ein Konto wählen.

## KI-native Entwicklung

So entsteht AISPA Studio:

- **Mensch entscheidet, Agenten bauen.** Der Auftraggeber legt Ziele, Prioritäten und fachliche Entscheidungen fest;
  die Agenten planen, schreiben Code und Tests, prüfen und dokumentieren.
- **Feste Regeln für die Agenten.** Eine Anleitung legt Sprache, Muster, Grenzen und die Prüfkette fest.
- **Jede Grundsatzentscheidung ist festgehalten.** Über 80 Entscheidungen mit Kontext, Optionen und Begründung geben
  Mensch und Agent dieselbe Grundlage.
- **Prüfen statt glauben.** Über 5.600 automatische Tests (API gegen echtes PostgreSQL, Ansichtstests der Windows-App,
  Web), Formatierung, Linter und Bundle-Grenzen laufen in der CI; gemergt wird nur grün.
- **KI im Produkt mit klaren Grenzen.** Die KI nimmt Termine an und beantwortet Fragen, aber rechnet nie Kasse,
  Steuer oder Berichte für Behörden; Nachrichten nach außen tragen immer einen Hinweis auf die KI.

## Aufbau

| Ordner | Inhalt |
| --- | --- |
| `src/AispaStudio.Api` | Backend: ASP.NET Core 10, OpenAPI 3.1, SignalR, Nachrichten-Queue (Wolverine, dauerhaft in PostgreSQL), Anmeldung per Passkey (ASP.NET Core Identity) |
| `src/AispaStudio.Contracts` | Gemeinsame Datentypen für API, Windows-App und Tests |
| `src/AispaStudio.ServiceDefaults` | Gemeinsame Einstellungen: Health-Checks, OpenTelemetry, Resilienz |
| `src/AispaStudio.AppHost` | .NET Aspire: startet PostgreSQL, API und Web zusammen |
| `src/AispaStudio.Desktop` | Windows-App für die Rezeption (Avalonia) |
| `web` | Web-Apps (Anmelden, Dashboard, Mein Tag, Online-Buchung, Hilfe): React, TypeScript, Vite; API-Typen werden aus dem OpenAPI-Dokument erzeugt |
| `tests` | Integrationstests der API (gegen echtes PostgreSQL im Container) und Tests der Windows-App |

## Entwicklung

Voraussetzungen: .NET SDK 11, Node.js 22, Docker.

```bash
cd web && npm install && cd ..
dotnet run --project src/AispaStudio.AppHost
```

Prüfen: `dotnet test --solution AispaStudio.slnx -c Release` (startet PostgreSQL in Docker) und `npm test` im Ordner `web`.

## Dokumentation

| Thema | Wo |
| --- | --- |
| Installation und Systemvoraussetzungen | [docs/installation/](docs/installation/README.md) |
| Funktionen und Einstellungen | [docs/features.md](docs/features.md) |
| Betriebsarten und Module (Referenz) | [docs/installation/operating-modes.md](docs/installation/operating-modes.md) |
| Handbuch der App | [web/src/help/content/](web/src/help/content/) |

## Lizenz

Copyright (C) 2026 vompa. AISPA Studio ist Open Source unter der [GNU Affero General Public License, Version 3](LICENSE)
(`AGPL-3.0-only`). Sie dürfen den Code und die App nutzen, ändern und weitergeben, auch im eigenen Betrieb. Wer eine
Fassung weitergibt oder eine geänderte Fassung anderen über ein Netz anbietet, muss den vollständigen Quellcode dieser
Fassung unter derselben Lizenz bereitstellen. Stände bis zum 27.12.2026 stehen weiter unter der MIT-Lizenz.

Fremde Bausteine behalten ihre eigenen Lizenzen (unter anderem PostgreSQL License, Apache-2.0, BSD, SIL Open Font License für die
Schrift Inter).
