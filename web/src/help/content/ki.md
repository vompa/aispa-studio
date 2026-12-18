---
art: einstellung
bereich: Stammdaten
oberflaeche: verwaltung
rollen: inhaber, manager
seite: verwaltung
stichwoerter: künstliche Intelligenz, Claude, offline, ohne Internet, Ollama, lokales Modell, Modell herunterladen, AI, Verbrauch, Tokens, Kosten
---
# KI

AISPA Studio arbeitet mit zwei KI-Arten: Claude und einem lokalen Modell. Beide sind freiwillig.

Claude läuft über das Internet und kann mehr Aufgaben lösen. Das lokale Modell läuft im eigenen Netz, auch ohne Internet. Es übernimmt nur einfache Aufgaben. Ohne beide warten neue Nachrichten im Posteingang auf eine KI. Namenssuche, Tagesüberblick und Hilfe antworten weiter. Pflichtzahlen wie Kassa, Steuer und Berichte für Behörden rechnet nie eine KI. Freie Zeiten rechnet immer der Kalender.

Den Stand beider sieht die Leitung in der Windows-App unter „Verwaltung“ › „Kontakt“ › „KI“. Die Seite zeigt den Stand und den Verbrauch von Claude. Die Seite nimmt außerdem den Claude-Schlüssel auf und lädt das lokale Modell herunter.

## Claude {#claude}

Claude erledigt diese Aufgaben:

- Antwortvorschläge an Gäste schreiben
- Nachrichten übersetzen
- den Tag zusammenfassen
- Anamnesebögen auf Papier lesen
- Terminwünsche aus Mails, SMS und Anrufen verstehen

Die Anamnese ist der Gesundheitsfragebogen des Gastes.

Eingeschaltet ist Claude, sobald ein API-Schlüssel (der Zugangscode für Claude) gilt. Inhaber und Manager tragen den Schlüssel in der Windows-App unter **KI** ein: [Claude-Schlüssel eintragen](hilfe:ki-schluessel-eintragen).

Ein Schlüssel in der Konfiguration des Servers gilt vor dem Eintrag in der App. Diesen Schlüssel trägt der Betreiber des Servers ein, siehe „Server-Einstellungen“, Abschnitt KI.

Claude arbeitet mit zwei Modellen:

- Ein großes Modell schreibt Texte für Menschen.
- Ein kleineres und günstigeres Modell liest feste Angaben aus Mails, Lieferscheinen und Bögen.

Die Seite **KI** zeigt beide Modelle unter „Modelle“. Eine Änderung der Modelle geht nur in der Konfiguration des Servers.

Jede Nachricht, die eine KI an Gäste schreibt, trägt einen Hinweis darauf. Den Hinweis fügt AISPA Studio selbst an. Den Hinweis kann niemand weglassen.

## Verbrauch {#verbrauch}

Der Abschnitt „Verbrauch (letzte 30 Tage)“ zeigt, wie oft Claude für den Betrieb gearbeitet hat. Der Abschnitt zeigt auch, wie viele Tokens das waren. Tokens sind Wortteile. Nach Tokens rechnet Anthropic ab. Geldbeträge zeigt die Seite nicht, denn der Preis hängt vom Vertrag mit Anthropic ab.

Eine Zeile steht für eine Aufgabe mit einem Modell, zum Beispiel „Terminwunsch lesen“ oder „Lieferschein lesen“:

- **Aufrufe:** wie oft Claude diese Aufgabe erledigt hat.
- **Tokens Eingang:** Tokens, die AISPA Studio an Claude geschickt hat. Das sind Anweisung, Nachricht und Angaben des Spas.
- **Tokens Ausgang:** Tokens der Antwort von Claude.
- **Cache gelesen:** Tokens im Eingang, die Claude aus einem Zwischenspeicher wiederverwendet hat. Diese Tokens kosten deutlich weniger als der übrige Eingang.

AISPA Studio zählt jeden Aufruf mit Antwort, auch wenn Claude die Anfrage ablehnt. Arbeitet das lokale Modell, zählt AISPA Studio nichts.

Die Meldung „Noch keine Aufrufe gemessen.“ hat zwei mögliche Gründe:

- Claude hat in den letzten 30 Tagen nicht gearbeitet.
- Die Messung lief noch nicht.

Die Tage zählen nach Weltzeit (UTC). Ein Aufruf kurz nach Mitternacht kann also zum Vortag gehören.

## Kostenlimit {#kostenlimit}

Das Kostenlimit begrenzt, wie viel Claude an einem Tag arbeitet. Der Abschnitt zeigt das Limit und den Stand von heute. Ab 80 % des Limits erscheint ein Hinweis.

- **Tokens je Tag:** Vorgabe 2.000.000. Alle Tokens zählen, auch die aus dem Zwischenspeicher. Ist die Zahl erreicht, ruft AISPA Studio Claude nicht mehr auf. Eingehende Nachrichten warten und werden später verarbeitet. Dauert das länger als 48 Stunden, prüft die Rezeption selbst.
- **Fragen aus der Online-Buchung je Tag:** Vorgabe 100. Gäste stellen diese Fragen ohne Anmeldung, deshalb haben sie ein eigenes Limit. Danach bittet der Assistent, Behandlung und Zeit direkt in der Online-Buchung zu wählen. Ohne KI-Anbindung zeigt die Online-Buchung das Freitextfeld nicht.

Das Limit ändern:

1. „Verwaltung“ und dann „KI“ öffnen.
2. Die neuen Zahlen eintragen.
3. „Limit speichern“ wählen.

Der Tag zählt nach Weltzeit (UTC).

## Lokales Modell {#lokales-modell}

Ein kleines Sprachmodell läuft auf dem eigenen PC oder Server. Es braucht keine Grafikkarte und kein Internet. Standard ist Gemma 3 mit 4 Milliarden Parametern. Das Modell macht zwei Dinge:

- Das Modell liest Terminwünsche aus Mails und Nachrichten. Es zerlegt sie in Behandlung, Standort, Person und Wunschzeit, zum Beispiel „morgen 17 Uhr Massage, nicht bei Marco“. Welche Zeiten frei sind, rechnet danach der Kalender.
- Das Modell versteht Fragen ans Team im Assistenten („Was steht morgen an?“, „Wie lief letzte Woche?“, „Wie storniere ich einen Beleg?“). Die Zahlen dazu rechnet AISPA Studio. Die Antwort auf Hilfefragen kommt aus dem Handbuch.

Antworten an Gäste, Übersetzungen und Zusammenfassungen schreibt das lokale Modell nicht. Kleine Modelle formulieren vor allem auf Französisch und Italienisch zu unsicher. Ohne Claude kommen Antworten deshalb aus den festen Textbausteinen.

Ist Claude eingeschaltet, übernimmt das lokale Modell nur, wenn Claude nicht antwortet. Ein Beispiel: Das Internet ist ausgefallen. Ist Claude aus, liest immer das lokale Modell. Antwortet auch das lokale Modell nicht, warten neue Nachrichten im Posteingang. Der Empfang sieht sie dort und bearbeitet sie selbst.

Die Anfragen verlassen das eigene Netz nicht.

### Zustand {#zustand}

Die Zeile „Modell: gemma3:4b“ nennt das eingestellte Modell. Das ist ein kleines Sprachmodell, das auf dem eigenen Rechner läuft. Es heißt Gemma 3 und hat 4 Milliarden Parameter. Ollama ist das Programm, das das Modell ausführt.

- **Nicht eingerichtet:** Auf dem Server ist kein lokales Modell eingetragen. Das ist die Grundeinstellung.
- **Dienst antwortet nicht:** Das Modell ist eingetragen, aber der Dienst Ollama läuft nicht. Prüfen, ob der Container oder das Programm gestartet ist.
- **Noch nicht geladen:** Der Dienst läuft, aber das Modell fehlt. Das Modell mit „Modell herunterladen“ laden.
- **Wird heruntergeladen:** Die Seite zeigt den Fortschritt in Prozent und fragt alle zwei Sekunden nach. Der Download läuft im Hintergrund weiter, auch wenn jemand die Seite verlässt.
- **Bereit.**

### Modell herunterladen {#herunterladen}

Das Modell ist etwa 3,3 GB groß. Der Download aus dem Internet ist nur einmal nötig. Danach liegt das Modell dauerhaft auf dem PC oder Server. Je nach Geschwindigkeit des Internets dauert der Download einige Minuten. Ein abgebrochener Download setzt beim nächsten Mal fort.

### Einrichten {#einrichten}

Das lokale Modell braucht den kostenlosen Dienst Ollama. Ollama läuft auf dem Server oder auf dem Haupt-PC (der PC im Spa mit den Daten). Diese Einrichtung ist eine Aufgabe für die IT-Betreuung.

- **Mit Docker:** In der Datei `.env` neben `compose.yaml` die Zeilen `COMPOSE_PROFILES=ki-lokal` und `AISPA_LOCAL_AI_URL=http://ollama:11434` eintragen. Dann `docker compose up -d` ausführen. Danach unter „Verwaltung“ › „Kontakt“ › „KI“ das Modell herunterladen.
- **Ohne Docker, zum Beispiel beim Einzelplatz (AISPA Studio läuft nur auf einem PC, ohne Server):** Ollama für Windows installieren und die Windows-Umgebungsvariable `Ai__Local__Url` auf `http://localhost:11434` setzen. Die Variable steht in der Systemsteuerung unter „Umgebungsvariablen für dieses Konto bearbeiten“. Danach AISPA Studio neu starten und das Modell herunterladen.
- Für das Einrichten ohne Docker ist ein eigener Schalter in der Windows-App geplant.

Die nötige Hardware steht unter „Systemanforderungen“, Abschnitt „Lokale KI“.

### Einstellungen am Server {#einstellungen}

- `Ai:Local:Url`: Adresse des Ollama-Dienstes. Leer heißt aus.
- `Ai:Local:Model`: das Modell, Standard ist `gemma3:4b`. Andere kleine Modelle wie `qwen3:4b` gehen auch. Nach dem Ändern das neue Modell herunterladen.
- `Ai:Local:TimeoutSeconds`: die längste erlaubte Dauer einer Antwort, Standard `120`.
- `Ai:Local:KeepAlive`: so lange bleibt das Modell nach der letzten Anfrage im Arbeitsspeicher, Standard `10m`. Danach gibt das Modell den Speicher frei. Beim nächsten Mal braucht es einige Sekunden zum Laden.
- `Ai:Local:CheckSeconds`: wie oft der Server nachsieht, ob der Dienst läuft, Standard `60`.
- `Ai:Provider` = `RuleBased` schaltet auch das lokale Modell ab.
