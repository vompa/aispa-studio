# Eigener Server mit Docker

Mit einem Server arbeiten mehrere Standorte, die Online-Buchung, die Handy-Apps und die KI-Terminannahme zusammen.
Die Windows-App am Empfang verbindet sich dann mit diesem Server.

Voraussetzungen: [Server](README.md#server) und [Windows-PC am Empfang](README.md#windows-pc-am-empfang).

> [!NOTE]
> `compose.yaml` und `compose.scale.yaml` allein sind zum Ausprobieren auf einem Rechner da: Entwicklungsumgebung mit
> Testkonten ohne Passkey, Beispiel-Spa, Test-Postfach und Test-Signatur der Kassa. Ein Server, der im Netz
> erreichbar sein soll, läuft mit [HTTPS und Zertifikat](#mit-https-im-netz). Auch dann fehlen vor dem Echtbetrieb noch
> einige Punkte, siehe [Vor dem Echtbetrieb](#vor-dem-echtbetrieb).

## Zum Ausprobieren: ein Server auf einem Rechner

Nur Docker ist nötig, kein .NET und kein Node.js.

```bash
git clone https://github.com/vompa/aispa-studio.git
cd aispa-studio
docker compose up -d --build
```

Beim ersten Start legt der Server ein Beispiel-Spa mit Testdaten an (rund eine halbe Minute, Fortschritt mit
`docker compose logs -f api`). Es liegt in einer eigenen Datenbank `aispademo` im selben PostgreSQL; die Datenbank
`aispadb` bleibt leer. Alle Ports hören nur auf diesem Rechner (127.0.0.1).

Das Beispiel-Spa steuert die Einstellung `AISPA_DEMO` (Umgebung oder `.env` neben `compose.yaml`; Standard `true`).
Mit `AISPA_DEMO=false` startet der Server ohne Beispieldaten und nutzt die leere Datenbank `aispadb`.
Löschen: in der Windows-App, verbunden mit diesem Server, steht über allen Seiten die Leiste **„Sie sehen
Beispieldaten.“** mit **„Beispieldaten löschen …“** (nur mit dem Recht, den Standort zu verwalten). Der Server löscht
dann die Datenbank `aispademo` und beendet sich. Vor dem Neustart `AISPA_DEMO` entfernen (bei Docker Compose auf
`false` setzen, weil dort `true` der Standard ist); sonst legt der Server neue Beispieldaten an.

| Dienst | Adresse |
| --- | --- |
| Anmelden (auch Code für die Windows-App, Einladung) | http://localhost:5173/anmelden/ |
| Online-Buchung | http://localhost:5173/buchen/ |
| Mein Tag (Handy der Mitarbeitenden) | http://localhost:5173/mein-tag/ |
| Über AISPA Studio | http://localhost:5173/ueber/ |
| API, für die Windows-App | http://localhost:5086 |
| Test-Postfach (Mailpit) | http://localhost:8025 |

Alle Testkonten des Beispiel-Spas haben das Passwort `demo`, zum Beispiel `inhaberin@demo.aispa.test`.

**Windows-App verbinden:** die App aus dem Release [„Windows-App“](https://github.com/vompa/aispa-studio/releases/tag/windows-app)
entpacken und **ohne** `--standalone` starten. Sie verbindet sich ohne weitere Einstellung mit `http://localhost:5086`.
Antwortet beim allerersten Start noch kein Server, zeigt die App die Startauswahl: dort **Mit einem vorhandenen Spa verbinden**
wählen oder zuerst den Server starten.
Angemeldet wird direkt in der App mit einem Testkonto oder im Web über „Als Testkonto anmelden“ › „Code für die
Windows-App“.

**Optional:**

- **KI mit Claude** (Assistent, Terminannahme): eine Datei `.env` neben `compose.yaml` mit
  `AISPA_CLAUDE_API_KEY=<schlüssel>` anlegen. Die Datei steht in `.gitignore`. Ohne diese Zeile trägt jede Inhaberin den
  Schlüssel ihres Betriebs in der App unter Stammdaten › KI ein (verschlüsselt gespeichert, gilt sofort, ADR 0103); ein Schlüssel
  hier gilt für alle Betriebe und sperrt das Feld in der App.
- **Vertrag mit Anthropic:** Mit einem Schlüssel aus der App schließt jedes Spa den Vertrag selbst. Wer den Server für mehrere
  Spas betreibt und `Ai__Claude__ApiKey` setzt, ist selbst Vertragspartner von Anthropic. Er braucht mit jedem Spa einen eigenen
  Vertrag zur Auftragsverarbeitung, der Anthropic als weiteren Dienstleister nennt.
- **Lokale KI ohne Internet:** in `.env` zusätzlich `COMPOSE_PROFILES=ki-lokal` und
  `AISPA_LOCAL_AI_URL=http://ollama:11434`, dann `docker compose up -d` und in der App unter Stammdaten › KI das Modell
  laden. Achtung Größe: [lokale KI](README.md#optional-lokale-ki-ohne-internet).

**Neuer Stand:** `git pull` und noch einmal `docker compose up -d --build`. **Von vorn mit leerer Datenbank:**
`docker compose down -v` (löscht alle Daten).

### Zwei Wege: selbst bauen oder fertige Images

| Weg | Braucht | Aufruf |
| --- | --- | --- |
| **Bauen auf dem Server** (bisher) | das geklonte Repository | `docker compose up -d --build` |
| **Fertige Images ziehen** | nur `compose.yaml` und `compose.images.yaml`, kein Quellcode | `AISPA_VERSION=1.2.3 docker compose -f compose.yaml -f compose.images.yaml up -d` |

Bei einem Versions-Tag (`v1.2.3`) legt die CI beide Images in ghcr.io ab: `ghcr.io/vompa/aispa-studio-api` und
`ghcr.io/vompa/aispa-studio-web`, je mit der Versionsnummer als Tag (ohne `v`); endgültige Versionen tragen zusätzlich
`latest`. `AISPA_VERSION` ist Pflicht (Umgebung oder `.env`): eine feste Nummer, damit ein Neustart nie still
aktualisiert. **Neuer Stand mit Images:** neue Nummer setzen, `docker compose -f compose.yaml -f compose.images.yaml pull`
und noch einmal `up -d`. Größen: API 259 MB, Web 82 MB (das Ziehen lädt bis zu 341 MB). Die beiden Dateien liegen im
Repository und lassen sich einzeln herunterladen. Wer Azure nutzt, kann dieselben Images in eine eigene Azure Container
Registry kopieren (ADR 0016).

Die Umgebung (Development oder Production) legt die Compose-Datei fest, nicht das Image: `compose.yaml` mit den Images läuft
wie der Bau in der Entwicklungsumgebung, mit `compose.https.yaml` dazu in Production. Für `compose.scale.yaml` gibt es noch
keine Fassung mit Images.

## Mit HTTPS im Netz

Für einen Server, der im Netz erreichbar ist, liefert `compose.https.yaml` die Web-Apps und `/api/` nur über HTTPS aus.
Davor steht [Caddy](https://caddyserver.com/) als Reverse Proxy (Image `caddy:2.10-alpine`, 59 MB): Er beendet TLS, holt und
erneuert das Zertifikat selbst und leitet Port 80 auf HTTPS um. nginx im Dienst `web` bleibt dahinter, die API dahinter.

**Voraussetzungen**

- Ein DNS-Name, der auf den Server zeigt, zum Beispiel `spa.example.org`.
- Port 443 des Servers ist aus dem Internet erreichbar (Firewall und Router); Let's Encrypt prüft darüber. Port 80 braucht es nur, damit
  `http://` auf HTTPS umleitet.
- Docker Compose 2.24 oder neuer.
- Eine Mailadresse für Let's Encrypt (Warnung vor Ablauf des Zertifikats).

**Aufruf**, mit den Einstellungen in einer Datei `.env` neben `compose.yaml` (Mailadresse und Name nicht in eine Datei im Repository schreiben):

```bash
# .env
AISPA_DOMAIN=spa.example.org
AISPA_ACME_EMAIL=<mailadresse-des-betreibers>
```

```bash
docker compose -f compose.yaml -f compose.https.yaml up -d --build
# mit fertigen Images (nur mit Images, die aus diesem Stand gebaut sind):
AISPA_VERSION=1.2.3 docker compose -f compose.yaml -f compose.images.yaml -f compose.https.yaml up -d
```

`compose.https.yaml` ist in sich vollständig, auch die Konfiguration von Caddy steht darin. Die bisherigen Dateien bleiben
unverändert lauffähig. Mit `compose.scale.yaml` zusammen ist die Datei nicht vorgesehen. `docker compose down` und alle anderen
Befehle brauchen `AISPA_DOMAIN` ebenfalls, deshalb gehört es in `.env`.

| Einstellung | Standard | Wozu |
| --- | --- | --- |
| `AISPA_DOMAIN` | Pflicht | öffentlicher Name des Servers |
| `AISPA_TLS_MODE` | `acme` | Woher das Zertifikat kommt: `acme` (Let's Encrypt), `internal` oder `files` |
| `AISPA_ACME_EMAIL` | Pflicht bei `acme` | Mailadresse für Let's Encrypt |
| `AISPA_CERTS` | – | bei `files`: absoluter Ordner auf dem Host mit `fullchain.pem` und `privkey.pem` |
| `AISPA_HTTP_PORT`, `AISPA_HTTPS_PORT` | 80, 443 | Ports auf dem Host |
| `AISPA_PUBLIC_URL` | `https://<AISPA_DOMAIN>` | nur bei einem anderen Port als 443, für Links in Mails |

**Drei Wege zum Zertifikat**

- **Cloud-Server mit öffentlichem Namen:** `acme`. Caddy holt das Zertifikat von Let's Encrypt (bei einem Fehler von ZeroSSL) und
  erneuert es selbst. Die Zertifikate liegen im Volume `caddy-data`; es nicht löschen, Let's Encrypt begrenzt neue Zertifikate je Name.
- **Linux-Server im Haus ohne öffentlichen Namen:** `internal`. Caddy stellt das Zertifikat mit einer eigenen Zertifizierungsstelle
  aus. `AISPA_DOMAIN` ist hier ein Name, den das Netz im Haus auflöst (DNS im Router oder Hosts-Datei), nie eine IP-Adresse: Passkeys
  gelten nur für einen Namen. Jedes Gerät (Windows-PC am Empfang, Handys) muss das Stammzertifikat annehmen. Ohne es lehnt die
  Windows-App die Verbindung ab, und der Browser erlaubt keinen Passkey; es gibt dann keine Anmeldung. Die Datei holt man
  mit `docker compose cp caddy:/data/caddy/pki/authorities/local/root.crt .` aus dem laufenden Dienst.
- **Eigenes Zertifikat** (zum Beispiel von der Firma): `files`, mit `AISPA_CERTS` auf den Ordner. Erneuern und neu starten macht
  der Betreiber selbst.

**Was die Variante ändert**

- Nach außen hören nur die Ports 80 und 443 von Caddy. Die Ports von Web (5173) und API (5086) sind zu. Das Test-Postfach Mailpit
  bleibt nur auf diesem Rechner (127.0.0.1:8025) erreichbar.
- Die API läuft in der Umgebung Production: ohne Testkonten, ohne Anmeldung ohne Passkey, ohne Beispiel-Spa. Sie migriert die leere
  Datenbank `aispadb` beim Start (`Database__MigrateOnStartup`); das ist mit einer einzigen Instanz richtig.
- `OnlineBooking__PublicUrl` und `Passkeys__ServerDomain` kommen aus `AISPA_DOMAIN`.
- Zwei Proxys stehen vor der API (Caddy, nginx). Die Variante gibt dem Netz feste Adressen (`10.201.0.0/24`) und setzt
  `Hosting__ForwardedHeaders` mit `ForwardLimit` 2 und genau diesen beiden Adressen als vertrauten Proxys. nginx übernimmt
  `X-Forwarded-Proto` nur von Caddy.
- `/health` und `/alive` bleiben von außen nicht erreichbar: Caddy und nginx antworten dort mit 404.
- HTTP/3 ist aus (UDP 443 ist nicht freigegeben). Einen `Strict-Transport-Security`-Header setzt die Variante nicht: Er sperrt
  den Browser für ein Jahr auf HTTPS, auch bei einem falschen oder abgelaufenen Zertifikat. Wer ihn nach einem geprüften Betrieb
  will, ergänzt ihn im Caddyfile der Datei (`header Strict-Transport-Security "max-age=31536000"`).

**Erste Anmeldung:** Die Datenbank ist leer, es gibt keine Testkonten. Im Browser `https://<AISPA_DOMAIN>/anmelden/` öffnen,
**Neues Spa registrieren** wählen und den Passkey anlegen. Die Inhaberin holt dort auch den Code für die Windows-App.
Das gleich nach dem Start tun: Auf der leeren Datenbank gewinnt, wer zuerst registriert.

**Weitere Spas:** Sobald ein Spa angelegt ist, lehnt der Server jede weitere Registrierung ab. Wer auf demselben Server ein
weiteres Spa anlegen will, setzt in `.env` `AISPA_ALLOW_SIGNUP=true`, wiederholt den Aufruf `docker compose … up -d`, registriert
das Spa, entfernt die Zeile wieder und wiederholt den Aufruf. Solange der Schalter an ist, kann jede Person, die die Seite
erreicht, ein Spa anlegen. `compose.yaml` ohne `compose.https.yaml` läuft in der Entwicklung; dort ist der Schalter an.

**Windows-App verbinden:** an `https://<AISPA_DOMAIN>` (ohne Port), nicht an `:5086`.

**Prüfen:** `https://<AISPA_DOMAIN>/anmelden/` öffnet ohne Warnung des Browsers, `http://<AISPA_DOMAIN>/` leitet auf HTTPS um,
`https://<AISPA_DOMAIN>/health` antwortet mit 404. Beim ersten Start braucht das Zertifikat einige Sekunden (`docker compose logs caddy`).

### Server im Haus mit DynDNS und Portweiterleitung

Ein Server hinter dem Router des Spas braucht drei Dinge, bevor `acme` funktioniert:

1. **Eine eigene öffentliche IPv4-Adresse.** Die WAN-Adresse im Router muss dieselbe sein, mit der der Server ins Internet
   geht. Weichen sie ab (häufig bei Kabelanschlüssen), greift keine Portweiterleitung; dann beim Internetanbieter eine öffentliche
   IPv4-Adresse anfragen. Eine Abfrage „wie ist meine IP“ am Handy taugt nicht: Mobilnetz und Relay-Dienste zeigen eine fremde Adresse.
2. **Eine Portweiterleitung:** TCP 443 auf die Adresse des Servers im eigenen Netz. Diese Adresse im Router fest reservieren.
   Datenbank und andere Ports nie weiterleiten.
3. **DynDNS**, wenn die öffentliche Adresse wechselt. Der Router oder ein kleiner Dienst auf dem Server (zum Beispiel der
   Container `qmcgaw/ddns-updater`) meldet jede neue Adresse an den DNS-Anbieter. Hält der DynDNS-Zugang einen neutralen Namen
   wie `home.example.org`, zeigt der Name des Spas mit einem CNAME-Eintrag darauf. Nur den neuen Eintrag anlegen; die Einträge
   für Webseite und E-Mail bleiben unverändert.

Den Zugriff von außen mit einem Handy im Mobilnetz prüfen. Manche Router leiten die eigene öffentliche Adresse aus dem WLAN
nicht zurück.

## Mehrere Server-Instanzen

So läuft es später in der Cloud: ein Migrationslauf, zwei API-Instanzen, genau ein Worker für Hintergrundarbeit,
Redis für Live-Meldungen und nginx davor. Zum Ausprobieren auf einem Rechner (Docker Compose 2.24 oder neuer):

```bash
docker compose -f compose.yaml -f compose.scale.yaml up -d --build
```

Web und Test-Postfach liegen an denselben Adressen wie oben; die API hat keinen eigenen Port, die Windows-App meldet
sich an `http://localhost:5173` an. Einzelheiten zu Rollen, Redis, Proxy und Healthchecks:
[Betriebsarten und Module: Referenz](operating-modes.md#betriebsart-und-webmodule) und Hilfethema
[Server-Einstellungen](../../web/src/help/content/server.md) (Abschnitt „Mehrere Instanzen mit Docker Compose“).

## Bausteine eines Servers

| Baustein | Image | Port im Container | Aufgabe |
| --- | --- | --- | --- |
| Datenbank | `postgres:17-alpine` | 5432 | alle Daten aller Spas, getrennt je Mandant |
| API | aus `docker/api.Dockerfile` (.NET 11) | 8080 | Geschäftslogik, Anmeldung, Live-Meldungen, Hintergrundläufe |
| Web | aus `docker/web.Dockerfile` (nginx 1.29) | 80 | Web-Apps ausliefern, `/api/` und `/hubs/` an die API weiterleiten |
| Caddy | `caddy:2.10-alpine` | 80, 443 | nur mit `compose.https.yaml`: HTTPS und Zertifikat, einziger Dienst nach außen |
| Redis-Protokoll (Valkey) | `valkey/valkey:8-alpine` | 6379 | nur bei mehreren API-Instanzen: Live-Meldungen verteilen |
| Mailpit | `axllent/mailpit` | 8025 | nur zum Testen: fängt alle Mails ab |
| Ollama | `ollama/ollama:0.40.6` | 11434 | optional: KI ohne Internet |

Die API wird über Umgebungsvariablen eingestellt: Aus dem Schlüssel `Abschnitt:Name` wird `Abschnitt__Name`.

## Wichtige Einstellungen

| Einstellung | Pflicht | Wozu |
| --- | --- | --- |
| `ConnectionStrings__aispadb` | ja | Verbindung zur Datenbank; die Datenbank `aispadb` muss vorher existieren |
| `ASPNETCORE_ENVIRONMENT` | – | ohne Angabe `Production`; nur `Development` erlaubt Testkonten ohne Passkey |
| `Demo__Enabled` (Compose: `AISPA_DEMO`) | – | `true` nutzt die eigene Datenbank `aispademo` mit Beispiel-Spa; `aispadb` bleibt unberührt |
| `Database__MigrateOnStartup` | – | `true` bringt die Datenbank beim Start auf den neuesten Stand; sonst Befehl `migrate` |
| `HealthData__CurrentKeyId`, `HealthData__Keys__<id>` | für Echtbetrieb | Schlüssel für Gesundheitsdaten (32 Byte, Base64); ohne ihn lassen sich keine Anamnesen speichern |
| `OnlineBooking__PublicUrl`, `Passkeys__ServerDomain` | für Echtbetrieb | öffentliche Adresse für Online-Buchung und Anmeldung mit Passkey |
| `Mail__Smtp__Host`, `Mail__FromAddress` | für Echtbetrieb | Mailversand |
| `Ai__Claude__ApiKey` | – | KI mit Claude für alle Betriebe; hat Vorrang vor dem Schlüssel aus der App (ADR 0103). Ohne beide sind Assistent und Terminannahme aus |
| `Ai__Claude__Model` | – | Claude-Modell für Texte (Antworten, Übersetzungen, Zusammenfassungen, Auswertungen), Standard `claude-opus-5-5` |
| `Ai__Claude__ModelExtract` | – | kleineres Claude-Modell für das Auslesen (Terminwünsche, Treatwell, Lieferscheine, Anamnesebögen, Absicht im Assistenten), Standard `claude-haiku-5-5` |
| `Tenancy__AllowSignup` (mit `compose.https.yaml`: `AISPA_ALLOW_SIGNUP`) | – | `true` erlaubt, neben dem vorhandenen Spa weitere zu registrieren; Standard `false` |
| `Modules__<Name>` | – | Webmodule einzeln ein- oder ausschalten |
| `Hosting__Role` | – | `All` (Standard), `Api` oder `Worker` für mehrere Instanzen |

Anmeldung mit Apple (`OnlineBooking__Apple__*`): Gäste können bei Apple ihre E-Mail-Adresse verbergen. AISPA Studio
schickt alle Mails dann an eine Weiterleitungsadresse von Apple. Apple stellt sie nur von registrierten Absendern zu:

- Im Apple-Developer-Konto die Absender für den privaten E-Mail-Dienst registrieren (Domain oder einzelne Adresse): die
  Adresse aus `Mail__FromAddress` und, bei genau einem Spa, auch die Adresse des Spa-Postfachs.
- Registrierte Domains mit SPF, DKIM oder beidem ausweisen, am besten mit beidem.
- Je Weiterleitungsadresse stellt Apple höchstens 100 Mails am Tag zu. Schaltet der Gast die Weiterleitung ab, lehnt Apple
  weitere Mails ab.

Quellen (gelesen am 27.12.2026):
[Configuring your environment for Sign in with Apple](https://developer.apple.com/documentation/signinwithapple/configuring-your-environment-for-sign-in-with-apple),
[Communicating using the private email relay service](https://developer.apple.com/documentation/signinwithapple/communicating-using-the-private-email-relay-service).
Mit einem echten Apple-Konto ist das noch nicht ausprobiert.

Geheimnisse (Passwörter, Schlüssel) nur als Umgebungsvariable oder aus einem Geheimnisspeicher, nie in einer Datei
im Repository. Alle Einstellungen mit Beschreibung: Hilfethema
[Server-Einstellungen](../../web/src/help/content/server.md).

## Datenbank migrieren

```bash
docker compose run --rm api migrate
```

Der Befehl bringt die Datenbank auf den neuesten Stand und endet (Exitcode 0 bei Erfolg, 1 bei einem Fehler der
Migration). Mit mehreren Instanzen migriert ein eigener Lauf je Update; die Instanzen laufen dann ohne
`Database__MigrateOnStartup`.

## Datensicherung

Die Datenbank mit `pg_dump` sichern, mit dem Aufbau aus `compose.yaml` zum Beispiel:

```bash
docker compose exec db pg_dump -U postgres -Fc aispadb > aispa-$(date +%Y%m%d).dump
```

Mit gesichert gehören der Schlüsselring (Volume `api-keys`, oder mit `DataProtection__Store=Database` schon in der
Datenbank) und die Schlüssel für Gesundheitsdaten aus dem Geheimnisspeicher. Ohne diese Schlüssel sind Anmeldungen
und Anamnesen aus einer Sicherung nicht mehr lesbar.

## Vor dem Echtbetrieb

Die HTTPS-Variante (`compose.https.yaml`) und die Umgebung Production sind da. Bevor der Server echte Daten bekommt, fehlt noch:

- eine echte Signatur für die Kassa (RKSV, TSE) statt der Test-Signatur,
- die Schlüssel für Gesundheitsdaten (`HealthData__CurrentKeyId`, `HealthData__Keys__<id>`) im Geheimnisspeicher,
- echter Mailversand (`Mail__Smtp__Host`, `Mail__FromAddress`) statt Mailpit, das in `compose.https.yaml` weiter alle Mails abfängt,
- Datenbankpasswort und Datensicherung für den Betrieb (`compose.yaml` setzt ein festes Passwort für den Testbetrieb),
- die Checkliste „Vor dem Echtbetrieb prüfen“ im Hilfethema [Server-Einstellungen](../../web/src/help/content/server.md).

Die Zielarchitektur in der Cloud (Azure Container Apps, PostgreSQL, Redis) steht als Code im Repository und ist in der
[Azure-Anleitung](azure.md) beschrieben, dazu ADR 0087; sie ist noch nicht in Azure ausgeführt.
