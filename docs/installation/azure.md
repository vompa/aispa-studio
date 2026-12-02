# Server auf Azure Container Apps

Diese Anleitung beschreibt den Betrieb in Azure: API, Web-Oberfläche und Worker als Container Apps, PostgreSQL als
Flexible Server, Redis-Protokoll für die Live-Meldungen. Alles steht als Code in [`infra/azure/`](../../infra/azure/)
(Bicep). Die Gründe stehen in [ADR 0016](../entscheidungen/0016-hosting-azure-portabel.md) und
[ADR 0087](../entscheidungen/0087-mehrinstanz-betrieb.md).

> [!WARNING]
> **Die Infrastruktur ist beschrieben, aber noch nie in Azure ausgeführt worden.** Die Dateien bauen und bestehen den
> Lint-Lauf von Bicep; ein echter Lauf in Azure steht aus (Stand 02.12.2026). Der Aufruf legt Ressourcen an, die Geld kosten.
> Das führt der Auftraggeber selbst aus. Die Warnung zum Prototyp aus der [Installation](README.md) gilt weiter.

## Was angelegt wird

| Ressource | Zweck |
| --- | --- |
| Log Analytics und Container Apps Environment | Umgebung und Protokolle aller Apps |
| App `<präfix>-app` | zwei Container in einer Instanz: **API** (Rolle `Api`) und **Web** (nginx). Öffentlicher HTTPS-Zugang, Sticky Sessions, Health-Proben |
| App `<präfix>-worker` | die API in der Rolle `Worker`: Hintergrunddienste und Mail-Queue. Immer genau eine Instanz |
| App `<präfix>-redis` | Valkey 8 (Redis-Protokoll) für die Live-Meldungen, nur im Netz der Umgebung erreichbar |
| Job `<präfix>-migrate` | Datenbank-Migration (`dotnet AispaStudio.Api.dll migrate`), startet von Hand |
| PostgreSQL Flexible Server 17 | Datenbank `aispadb`, Erweiterung `btree_gist` freigegeben |

Die Images kommen aus ghcr.io ([fertige Images](server.md#zwei-wege-selbst-bauen-oder-fertige-images)). Größen: API 259 MB
(über der Warnschwelle von 200 MB, akzeptiert), Web 82 MB, Valkey 42 MB. Das Web-Image muss aus einem Stand ab T-174 stammen,
denn der Start der Web-App liest `conf.d/ingress` aus der `nginx.conf` dieses Stands.

## Voraussetzungen

- Ein Azure-Abonnement und die [Azure CLI](https://learn.microsoft.com/cli/azure/) mit Bicep (`az bicep version`).
- Eine Ressourcengruppe, zum Beispiel in Deutschland (`germanywestcentral`).
- Die Images mit der gewünschten Versionsnummer in ghcr.io. Sind sie privat, braucht der Aufruf `registryUsername` und `registryPassword`.
- Zwei Passwörter, nur Buchstaben und Ziffern (sie stehen in Verbindungszeichenfolgen): eines für PostgreSQL, eines für Valkey.

## Einstellungen

Die Datei [`infra/azure/main.bicepparam`](../../infra/azure/main.bicepparam) enthält Beispielwerte ohne Geheimnisse.
Die Passwörter liest sie aus Umgebungsvariablen.

| Parameter | Standard | Wozu |
| --- | --- | --- |
| `imageVersion` | Pflicht | Versionsnummer der Images ohne `v`, kein `latest` |
| `deployApps` | `false` | `false`: nur Infrastruktur und Job; `true`: auch die Apps. Siehe Ablauf unten |
| `minReplicas` | `1` | Mindestzahl der Instanzen von API und Web. `0` erlaubt Scale-to-zero, siehe [Folgen](#scale-to-zero) |
| `maxReplicas` | `3` | Höchstzahl der Instanzen von API und Web |
| `postgresSkuName`, `postgresSkuTier` | `Standard_B1ms`, `Burstable` | Größe der Datenbank (1 vCore, 2 GiB) |
| `postgresStorageGb` | `32` | Speicher der Datenbank |
| `postgresAdminPassword` | Pflicht | Passwort der Datenbank, aus `AISPA_POSTGRES_PASSWORD` |
| `redisPassword` | Pflicht | Passwort des Valkey-Containers, aus `AISPA_REDIS_PASSWORD` |
| `externalRedisConnection` | leer | Verbindung zu einem vorhandenen Redis, dann entfällt der Valkey-Container |
| `publicUrl` | Adresse von Azure | eigene Adresse mit `https://`, siehe [Eigener Name](#eigener-name) |
| `ingressNetworks` | leer | Netze (CIDR) des Azure-Ingress, siehe [Grenzen](#grenzen-und-offene-punkte) |
| `registryUsername`, `registryPassword` | leer | nur für private Images |
| `extraSettings`, `extraSecrets` | leer | weitere Einstellungen der API als Umgebungsvariablen, geheime in `extraSecrets` |
| `imageRegistry` | `ghcr.io/vompa` | andere Registry, zum Beispiel eine eigene Azure Container Registry |

Die API bekommt aus dem Code diese Einstellungen: `Hosting__Role` (`Api` bzw. `Worker`), `ConnectionStrings__aispadb`,
`ConnectionStrings__redis`, `Live__Backplane=Redis`, `DataProtection__Store=Database`, `Database__MigrateOnStartup=false`,
`Hosting__HealthEndpoints=true`, `Hosting__ForwardedHeaders__Enabled=true` mit `ForwardLimit` 2, `OnlineBooking__PublicUrl`,
`Passkeys__ServerDomain` und `Demo__Enabled=false`. Alle Schlüssel stehen in den
[Server-Einstellungen](../../web/src/help/content/server.md).

**Für den Echtbetrieb zusätzlich nötig** (über `extraSettings` und `extraSecrets`): die Schlüssel für Gesundheitsdaten
(`HealthData__CurrentKeyId`, `HealthData__Keys__<id>`) und der Mailversand (`Mail__Smtp__Host`, `Mail__FromAddress`, `Mail__Smtp__Password`).
Ohne Mailversand kommen keine Anmeldecodes an. Die Liste „Vor dem Echtbetrieb“ in der [Server-Anleitung](server.md#vor-dem-echtbetrieb) gilt auch hier.

## Ablauf: anlegen und aktualisieren

Der Job `<präfix>-migrate` startet nicht von selbst, und Bicep kann ihn nicht starten. Damit die Apps nie auf eine leere oder alte
Datenbank treffen, sind es **vier Schritte**, beim ersten Anlegen wie bei jedem Update (neue `imageVersion`). Immer im Modus
Incremental (Standard); **nie `--mode Complete`**, das löschte die Apps im ersten Schritt.

Die Befehle führt der Auftraggeber selbst aus. Die Platzhalter ersetzen: `<gruppe>` (Ressourcengruppe), `<präfix>` (`namePrefix`).

```bash
export AISPA_POSTGRES_PASSWORD='<passwort-nur-buchstaben-und-ziffern>'
export AISPA_REDIS_PASSWORD='<anderes-passwort-nur-buchstaben-und-ziffern>'
```

1. **Infrastruktur und Job anlegen** (ohne Apps):

   ```bash
   az deployment group create --resource-group <gruppe> --parameters infra/azure/main.bicepparam deployApps=false
   ```

2. **Migration starten und abwarten:**

   ```bash
   az containerapp job start --name <präfix>-migrate --resource-group <gruppe>
   az containerapp job execution list --name <präfix>-migrate --resource-group <gruppe> --output table
   ```

3. **Prüfen:** die Ausführung steht auf `Succeeded`. Bei `Failed` das Protokoll im Log Analytics Workspace lesen
   (`ContainerAppConsoleLogs_CL`), den Fehler beheben und Schritt 2 wiederholen. Die Migration lässt sich wiederholen.

4. **Apps anlegen oder aktualisieren:**

   ```bash
   az deployment group create --resource-group <gruppe> --parameters infra/azure/main.bicepparam deployApps=true
   ```

Die Ausgabe nennt die Adresse (`appUrl`). Bei einem Update wechseln die Apps im Modus „Single“ schrittweise auf die neue Revision.
**Der Worker überlappt dabei kurz mit dem alten:** Container Apps startet den neuen, bevor es den alten beendet. ADR 0087 verlangt
„erst den alten Worker beenden“; für wenige Sekunden laufen Hintergrunddienste doppelt (Wolverine wählt einen Leader). Wer das nicht will,
setzt vor dem Update die Revision des Workers von Hand auf null und startet sie danach neu; das steht nicht im Code.

**Erste Anmeldung:** Die Datenbank ist leer. Im Browser `<appUrl>/anmelden/` öffnen und **Neues Spa registrieren** wählen
(wie in der [Server-Anleitung](server.md#mit-https-im-netz)). Zuerst den Namen festlegen (nächster Abschnitt), dann ohne
Umweg registrieren: Auf der leeren Datenbank gewinnt, wer zuerst registriert.

**Weitere Spas:** Danach lehnt die API jede weitere Registrierung ab (`Tenancy:AllowSignup`, Standard aus; das Bicep setzt den
Wert nicht). Zum Anlegen eines weiteren Spas in `main.bicepparam` vorübergehend
`param extraSettings = { Tenancy__AllowSignup: 'true' }` ergänzen (vorhandene Einträge behalten), Schritt 4 wiederholen, das Spa
registrieren, den Eintrag entfernen und Schritt 4 noch einmal ausführen. Dieser Weg ist nicht in Azure ausprobiert.

## Eigener Name

Passkeys gelten nur für genau einen Domain-Namen. Ohne `publicUrl` ist es der Name von Azure
(`<präfix>-app.<umgebung>.<region>.azurecontainerapps.io`). Wer später auf einen eigenen Namen wechselt, macht jeden Passkey unbrauchbar.

**Deshalb vor dem ersten „Neues Spa registrieren“** den Namen festlegen:

1. Im DNS des eigenen Namens einen CNAME auf den Azure-Namen anlegen und den Namen an die App binden
   (`az containerapp hostname add` und `az containerapp hostname bind` mit einem von Azure verwalteten Zertifikat; das steht nicht im Bicep).
2. `publicUrl` in `main.bicepparam` auf `https://<eigener-name>` setzen und Schritt 4 wiederholen.

## Scale-to-zero: der Kunde entscheidet {#scale-to-zero}

`minReplicas` ist ein Parameter. Standard ist `1`: Die Seite antwortet immer sofort. Mit `0` fährt Azure die App bei Leerlauf herunter
und spart die Kosten für die Zeit ohne Anfragen. **Die Folgen:**

- **Kaltstart.** Die erste Anfrage nach dem Leerlauf wartet, bis API und Web gestartet sind (im Bereich von einigen Sekunden bis
  Dutzenden Sekunden, nicht gemessen). Die Windows-App und die Handys zeigen in dieser Zeit eine Verzögerung oder einen Fehler.
- **Live-Verbindungen** (Kalender, Tafel, Posteingang) enden, wenn die letzte Instanz verschwindet. Die Clients verbinden sich neu.
- **Der Worker bleibt immer an** (`minReplicas` 1, im Code fest). Mails abrufen, Erinnerungen, Zahlungsabgleich und Mail-Queue laufen
  auch ohne Anfragen. Scale-to-zero spart deshalb nur die Kosten von API und Web, nicht die des Workers, von Valkey und der Datenbank.
- **Die Datenbank** läuft immer; sie hat kein Scale-to-zero in dieser Stufe.
- Online-Buchung für Gäste ist die Seite, bei der ein Kaltstart am meisten stört.

## Redis: Valkey im Container oder verwalteter Dienst

Standard ist ein **Valkey-Container** in der Umgebung (`docker.io/valkey/valkey:8-alpine`, [ADR 0089](../entscheidungen/0089-valkey-statt-redis-8.md)):
immer eine Instanz, ohne Speicher auf der Platte, mit Passwort, nur unter dem Namen `<präfix>-redis` und Port 6379 im Netz der Umgebung erreichbar
(interner TCP-Ingress; Microsoft beschreibt: erreichbar über den App-Namen und den Port, externer TCP-Ingress braucht ein virtuelles Netz, interner nicht).
Das reicht, weil Redis nur Live-Meldungen verteilt; ein Ausfall kostet nur diese ([Redis-Ausfall](../../web/src/help/content/server.md#redis-ausfall)).
Docker Hub kann das Ziehen begrenzen: bei Fehlern `redisImage` auf ein Image in der eigenen Registry setzen.

**Verwalteter Dienst als Alternative:** Azure Cache for Redis (Basic, Standard, Premium) endet am 30.09.2028; Microsoft nennt Azure Managed Redis
als Nachfolger ([Quelle](https://learn.microsoft.com/azure/azure-cache-for-redis/retirement-faq), Stand 02.12.2026). Den Dienst legt der Betreiber selbst an.
Dann `externalRedisConnection` setzen, zum Beispiel `<name>.<region>.redis.azure.net:10000,password=<schlüssel>,ssl=true,connectTimeout=4000,asyncTimeout=6000`
(Port 10000 und TLS laut Azure-Dokumentation, mit AISPA Studio nicht ausprobiert; die höheren Zeitlimits nennt das Hilfethema
[Zeitlimits und Präfix](../../web/src/help/content/server.md#redis-zeitlimits)). Der Valkey-Container entfällt dann. Welche Stufe von Azure Managed Redis die
günstigste ist und was sie kostet, ist nicht geprüft; der Preisrechner von Azure zeigt es.

## Kosten

Nur zwei Preise sind belegt (Azure Retail Prices API, Region `germanywestcentral`, Euro, abgerufen am 02.12.2026): PostgreSQL-Speicher
0,1249 € je GB und Monat und 0,3646 € je Million Anfragen bei Container Apps. Dazu gelten je Abonnement und Monat gratis:
180.000 vCPU-Sekunden, 360.000 GiB-Sekunden und 2 Millionen Anfragen ([Quelle](https://azure.microsoft.com/pricing/details/container-apps/)).
Preise für die Rechenzeit von Container Apps und für PostgreSQL B1ms konnten nicht abgerufen werden.

**Ausdrückliche Schätzung, nicht belegt:** Mit `minReplicas` 1 laufen API plus Web (0,75 vCPU, 1,5 GiB), Worker (0,5 vCPU, 1 GiB) und Valkey
(0,25 vCPU, 0,5 GiB) rund um die Uhr: zusammen 1,5 vCPU und 3 GiB. Das liegt deutlich über den Gratismengen (rund 0,07 vCPU bzw. 0,14 GiB im
Dauerbetrieb). Dazu kommen Datenbank, Log Analytics und Speicher. Als Größenordnung für einen kleinen Betrieb gelten **mehrere Dutzend Euro im Monat**
(Annahme, nicht gemessen). Den genauen Betrag liefert der [Preisrechner von Azure](https://azure.microsoft.com/pricing/calculator/) mit diesen Größen.
Die Kosten einer Größe, die nicht gebraucht wird, lassen sich mit `postgresSkuName` und `minReplicas` begrenzen.

## Grenzen und offene Punkte

- **Datenbank im öffentlichen Netz.** Die Firewall-Regel `AllowAzureServices` (0.0.0.0) lässt jeden Dienst in Azure an den Server, auch fremde
  Abonnements. Geschützt ist er nur durch TLS und das Passwort. Ein privates Netz (Virtual Network, Private Endpoint) ist ein Folgeschritt, nicht im Code.
- **Die Apps melden sich als Datenbank-Administrator an.** Ein eigener Benutzer mit Rechten nur auf `aispadb` ist offen. Wolverine braucht
  das Recht `CREATE` auf der Datenbank (siehe [Server-Einstellungen](../../web/src/help/content/server.md)).
- **Adresse der Besucher.** Das Ingress von Azure reicht nur die eigene Adresse als Absender durch. Ohne `ingressNetworks` sieht die API
  die Adresse des Ingress; dann zählt das Rate Limit alle Besucher zusammen. Das Netz des Ingress hängt von der Umgebung ab: ermitteln und
  als Liste eintragen (`ingressNetworks = ['<netz-des-ingress>']`; welches Netz es ist, ist nicht geprüft).
- **nginx vertraut `X-Forwarded-Proto` von jedem Absender.** Das ist nur richtig, weil das Ingress der einzige Weg zu Port 80 der Instanz ist
  und Azure den Wert überschreibt. Andere Apps in der Umgebung dürfen die Web-App nicht ansprechen.
- **Ein Container für API und Web.** Die Web-App skaliert mit der API. Der Grund: Das Ingress von Container Apps verteilt nach dem Namen (Host);
  zwei getrennte Apps verlangten, dass nginx den Host ersetzt, und die Passkeys brauchen den ursprünglichen.
- **Alles, was nur ein echter Lauf zeigt** ist nicht geprüft; die Liste steht im [PR-Protokoll](../umsetzung/pr-protokoll.md) (Aufgabe T-176).

## Aufräumen

Die Ressourcengruppe löschen, wenn nichts mehr gebraucht wird. **Das löscht die Datenbank und alle Daten unwiderruflich.** Vorher sichern:
`pg_dump` gegen den Server (Adresse in der Ausgabe `postgresServer`) und die Schlüssel für Gesundheitsdaten aus dem Geheimnisspeicher
(siehe [Datensicherung](server.md#datensicherung)). Der Benutzer führt den Befehl selbst aus:

```bash
az group delete --name <gruppe>
```
