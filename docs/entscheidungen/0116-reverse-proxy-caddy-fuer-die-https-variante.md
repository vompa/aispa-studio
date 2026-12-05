# 0116. Reverse Proxy Caddy für die HTTPS-Variante

- **Status:** angenommen
- **Datum:** 05.12.2026 (Niederschrift; im Code seit T-174, 02.12.2026)
- **Entschieden von:** Claude, autonom nach ADR 0019

## Kontext

Unterstützt werden genau drei Hosting-Wege: Azure, Cloud-Server und Linux-Server im Haus (Auftraggeber, 01.12.2026). Für die beiden letzten braucht Docker Compose eine Produktions-Konfiguration, die die Web-Apps und `/api/` nur über HTTPS ausliefert. Caddy ist eine neue Technik; die Begründung stand bisher nur im [PR-Protokoll](../umsetzung/pr-protokoll.md), Aufgabe T-174.

## Optionen

| Option | Bewertung |
| --- | --- |
| nginx mit certbot | nicht gewählt |
| Traefik | nicht gewählt |
| Caddy | gewählt: Zertifikat holen und erneuern ist eingebaut, die Konfiguration kurz, das Image 58,6 MB (gemessen, unter der Warnschwelle von 200 MB) |

## Entscheidung

- `compose.https.yaml` ergänzt `compose.yaml` oder `compose.images.yaml` um den Dienst `caddy` (Image `caddy:2.10-alpine`). Caddy beendet TLS; nginx im Dienst `web` bleibt dahinter.
- Die Konfiguration von Caddy steht in der Compose-Datei. Mit fertigen Images braucht der Server keinen Quellcode; dafür ist Docker Compose 2.24 oder neuer nötig.
- `AISPA_TLS_MODE` wählt das Zertifikat: `acme` (Standard, Let’s Encrypt), `internal` (eigene Zertifizierungsstelle von Caddy) oder `files` (eigenes Zertifikat).
- Nach außen sind nur die Ports 80 und 443 von Caddy offen. `/health` und `/alive` antworten dort mit 404.
- Die API läuft in der Umgebung Production. Vor ihr stehen zwei Proxys mit `ForwardLimit` 2 und zwei festen, vertrauten Adressen ([ADR 0087](0087-mehrinstanz-betrieb.md)).
- Kein HSTS-Header und kein HTTP/3. Die Variante ist nicht für `compose.scale.yaml` vorgesehen.

## Begründung

Caddy holt und erneuert das Zertifikat selbst, und die Konfiguration passt in die Compose-Datei.

## Folgen und Stand

- Anleitung: [Server-Betrieb](../installation/server.md), Abschnitt „Mit HTTPS im Netz“.
- Test mit eigener Domain am 02.12.2026 bestanden: Zertifikat von Let’s Encrypt über Port 443, öffentlicher Zugriff, Anmeldung mit Passkey am Handy, Windows-App gegen HTTPS.
- Nicht geprüft: Umleitung von Port 80 aus dem Internet, Erneuerung des Zertifikats, IP-Wechsel mit DynDNS, ein Linux-Server, die fertigen Images aus der Registry, der Weg `files` mit echten Dateien.
- Bei `acme` ist die Mailadresse Pflicht. Fällt Caddy auf ZeroSSL zurück, erhält auch dieser Dienst die Adresse.

## Quellen

- [ADR 0016](0016-hosting-azure-portabel.md), [ADR 0087](0087-mehrinstanz-betrieb.md)
- [PR-Protokoll](../umsetzung/pr-protokoll.md): „HTTPS-Variante für Docker Compose mit Caddy“ und „Test der HTTPS-Variante mit eigener Domain“ (T-174)
- [Caddy](https://caddyserver.com/)
