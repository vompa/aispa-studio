# 0122. KI-Suche mit festen Bausteinen, KI-Anbindung ohne festen Anbieter

- **Status:** angenommen
- **Datum:** 15.12.2026
- **Entschieden von:** Auftraggeber (Mischform mit Bausteinen, Texte unverändert an die KI, Anbieter offen, Wegfall der Regel-Erkennung), Ausgestaltung Claude, autonom nach ADR 0019

## Kontext

Die Leiste „KI und Hilfe“ antwortete auf manche Fragen sinnlos, etwa mit allen Behandlungen als Fließtext. Die gleiche Frage lieferte nicht immer dieselbe Form. Der Auftraggeber schlug vor, dass die KI die Struktur der Ausgabe vorgibt und AISPA die Daten ergänzt. Anfragen wie „Klassisch morgen gegen 12 Uhr“ sollen über die KI laufen, weil sich nicht alle Formulierungen vorhersehen lassen. Feste Regeln zur Erkennung neben der KI bedeuten zwei Wege, die man pflegen muss.

## Optionen

| Option | Bewertung |
| --- | --- |
| Die KI antwortet in freiem Markdown | flexibel, aber Zahlen und Sätze können falsch sein, die Form wechselt, Rechte sind kaum prüfbar |
| Die KI ruft Werkzeuge auf (MCP) | für die Seitenleiste zu viel: mehr Aufrufe, höhere Kosten, Form wieder offen; höchstens später als Schnittstelle nach außen |
| Feste Regeln erkennen die Frage, KI nur als Ersatz | ohne Schlüssel nutzbar, aber zwei Wege und viele unverstandene Formulierungen |
| Die KI wählt und ordnet vorgegebene Bausteine, der Server füllt sie | gewählt |

## Entscheidung

- **Bausteine.** Die KI liefert nach einem festen Schema eine geordnete Liste von Bausteinen aus einem Katalog: Art, Name, Zeitraum oder Datum. Arten sind Info, Person, Termine, freie Zeiten, Lager und Auswertung; Aufträge sind eigene Arten im Schema.
- **Der Server schreibt die Sätze.** Er prüft die Rechte, füllt jeden Baustein aus den Daten des Spas und formuliert jeden Satz. In der Oberfläche steht kein freier Text der KI. Die App zeichnet je Baustein eine feste Vorlage.
- **Ohne KI** bleiben Namenssuche, Tagesüberblick und Handbuch. Sie hängen nicht am Modul „Assistent“. Freie Fragen brauchen die KI. Ein bloßer Name zeigt die Person mit und ohne KI.
- **Tagesüberblick** statt Beispielfragen: Handlungsbedarf, Tag in Zahlen, nächste Gäste.
- **Keine Regel-Erkennung mehr.** Die Erkennung von Themen, Aufträgen und Nachrichten durch Regeln entfällt samt ihren Tests. Die Beispielsätze bleiben als Prüfsatz für die KI. Feste Antworttexte, Datumshelfer und der Treatwell-Leser bleiben.
- **Texte an die KI.** Nachrichten und Fragen gehen unverändert an die KI, ohne Anonymisieren ([ADR 0008](0008-ki-schlaegt-vor-mensch-bestaetigt.md), Nachtrag).
- **Anbieter offen.** Die Anbindung läuft über `IAiJson` mit flachem Schema. Der Schlüssel je Spa trägt den Anbieter ([ADR 0103](0103-claude-schluessel-je-betrieb-in-der-app.md), Nachtrag). Weitere Anbieter erst bei Bedarf.

## Begründung

Bausteine geben gleiche Antworten auf gleiche Fragen, halten die Kosten klein und lassen Zahlen und Rechte beim Server. Die KI ist dort, wo Regeln versagen: beim Verstehen der Frage. Eine einzige Art der Erkennung ist wartbarer als zwei.

## Folgen und Stand

- **Gebaut:** Antworten als `blocks` mit `aiConfigured`, `GET /api/assistant/overview`, Leiste der Windows-App mit Überblick und Suche ohne KI, Terminannahme über `IAiJson`, Anbieter am Schlüssel.
- **Offen:** Der Regelcode ist noch da und läuft bei Fragen vor der KI; er entfällt als nächster Schritt (T-341, Paket 6). Kosten und Wartezeit mit echtem Schlüssel sind nicht gemessen.
- Code: `src/AispaStudio.Api/Assistant` (`RoleAssistant`, `RoleAssistant.Blocks.cs`, `AssistantOverviews`).

## Quellen

- [ADR 0057](0057-lokale-ki-optional-mit-ollama.md), [ADR 0072](0072-assistent-beantwortet-betriebsfragen.md), [ADR 0009](0009-terminannahme-alle-kanaele.md)
