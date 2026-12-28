---
art: einstellung
bereich: Betrieb
rollen: inhaber, manager
stichwoerter: Mindestanforderungen, Hardware, PC, Computer, Arbeitsspeicher, RAM, Windows 10, Windows 11, Festplatte, WebView2, Docker, requirements
---
# Systemanforderungen

Dieses Thema nennt, was ein Windows-PC für AISPA Studio braucht. Die schlanke Ausstattung reicht für die Windows-App am Empfang, die mit einem Server arbeitet.

Für alles, was auf dem PC selbst läuft, kommen die Zusatzpakete dazu. Das sind Einzelplatz (AISPA Studio läuft nur auf einem PC, ohne Server), Haupt-PC (der PC im Spa mit den Daten) für weitere PCs, lokale KI und Docker. Die Werte der Zusatzpakete kommen zur schlanken Ausstattung dazu.

Die Zahlen gelten für den Stand vom 19.10.2026 von AISPA Studio. Wo „gemessen“ steht, stammt die Zahl aus einer Messung mit dem Testdatensatz. Der Testdatensatz hat drei Standorte und 260 Kunden. Dazu kommen rund 2.300 Termine und 2.200 Belege über drei Monate. Zahlen ohne Messung stehen als Schätzung da.

## Schlank: Windows-App am Empfang {#schlank}

Die App verbindet sich mit dem Haupt-PC im eigenen Netz oder dem Server des Spas. Datenbank und AISPA Studio laufen dort, nicht auf diesem PC.

| | Mindestens | Empfohlen |
| --- | --- | --- |
| Windows | Windows 10 22H2, 64 Bit | Windows 11, 64 Bit |
| Prozessor | 2 Kerne, x64 (Intel oder AMD, ab etwa 2017) | 4 Kerne |
| Arbeitsspeicher | 4 GB | 8 GB |
| Speicherplatz | 1 GB frei | 2 GB frei |
| Bildschirm | 1280 × 720 | 1920 × 1080 |
| Netzwerk | dauerhaft zum Server, LAN oder WLAN | LAN-Kabel am Empfang |

- **Download:** 56 MB, entpackt 122 MB (gemessen). Den übrigen freien Platz braucht die App für den Zwischenspeicher. Mit dem Zwischenspeicher zeigt die App bei Netzausfall weiter Termine und merkt Buchungen vor.
- **.NET:** keine eigene Installation nötig. Die App bringt ihre Laufzeit mit.
- **WebView2:** nur für die Hilfe in der App nötig. Auf Windows 11 ist WebView2 dabei. Auf Windows 10 kommt WebView2 mit Microsoft Edge.
- Fehlt WebView2, bleibt die Hilfe leer. Dann die „WebView2 Runtime“ (Evergreen) kostenlos bei Microsoft laden.
- **Windows 10:** läuft. Seit Oktober 2025 liefert Microsoft Sicherheitsupdates aber nur noch mit erweitertem Support (ESU). Für einen PC mit Kassa ist Windows 11 die bessere Wahl.
- **Arbeitsspeicher der App:** geschätzt 200 bis 300 MB, mit offener Hilfe etwa 200 MB mehr. Unter Windows nicht gemessen.
- **Prozessoren mit ARM** (zum Beispiel Snapdragon): nicht geprüft. Windows 11 führt die x64-App dort in Emulation aus.
- **Netzwerk:** Die App braucht pro Kalendertag rund 15 bis 20 kB (gemessen). Eine normale Büroleitung reicht. Wichtiger als Bandbreite ist eine stabile Verbindung.

## Startprüfung {#startpruefung}

Die Windows-App prüft bei jedem Start, ob der PC die Voraussetzungen erfüllt. Diese Prüfung kommt, bevor die App sich verbindet oder den Einzelplatz startet. Die App installiert dabei nichts.

Diese Funde verhindern den Start. Statt der Anmeldung erscheint die Karte „AISPA Studio kann auf diesem PC nicht starten“ mit allen Funden und dem Knopf **Beenden**:

- Das Windows ist keine 64-Bit-Fassung.
- Das Windows ist älter als Windows 10 22H2.
- Im Einzelplatz sind auf dem Laufwerk der Daten weniger als 1 GB frei.

Diese Funde halten den Start nicht auf. Die Funde stehen als schließbare Warnung über der Anmeldung:

- Der PC hat weniger als 4 GB Arbeitsspeicher.
- Die WebView2-Runtime fehlt. Dann geht die Hilfe in der App nicht auf. In diesem Fall die „WebView2 Runtime“ (Evergreen) bei Microsoft kostenlos laden.
- Der PC hat Windows 10. Dafür gibt es Sicherheitsupdates nur noch mit erweitertem Support. Für einen PC mit Kassa ist Windows 11 besser.

Antwortet der Server unter `localhost` oder `127.0.0.1` nicht, nennt die Karte „Keine Verbindung“ zusätzlich den Weg. Das gilt, wenn die App mit Server läuft. Ohne Docker auf dem PC steht dort, dass auf diesem PC kein Server läuft. Außerdem verweist der Satz auf die Karten darunter: mit dem Haupt-PC im Spa verbinden oder die Adresse eines Servers eintragen. Mit Docker steht dort der Befehl „docker compose up -d“. Bei einer anderen Adresse fehlt der Satz.

## Zusatzpaket: Einzelplatz und Haupt-PC {#einzelplatz}

Im Einzelplatz-Betrieb läuft auf dem PC zusätzlich die Datenbank (PostgreSQL). Dazu kommt der Server von AISPA Studio. Mehr dazu steht unter „Einzelplatz“. Als Haupt-PC bedient der PC auch die anderen PCs im Spa. Mehr dazu steht unter „Im Netz“.

| | Zusätzlich |
| --- | --- |
| Prozessor | 4 Kerne empfohlen |
| Arbeitsspeicher | 1 GB im Betrieb, 8 GB gesamt empfohlen |
| Speicherplatz | 1 GB für Programm, dazu Daten und Sicherungen |

- **Download:** das ganze Windows-Paket mit Datenbank rund 185 MB, aus gemessenen Teilen. Entpackt rund 0,6 GB. Davon hat der Server 174 MB (gemessen), der Wert der Datenbank ist geschätzt.
- **Arbeitsspeicher:** Server im Betrieb 300 MB, Datenbank 100 MB (gemessen).
- Beim ersten Laden großer Datenmengen sind es kurzzeitig bis 1,3 GB Arbeitsspeicher. Ein Beispiel ist eine Übernahme aus einem anderen Programm. Diesen Wert zeigte die Messung beim Anlegen des Testdatensatzes.
- **Start:** Server bereit nach rund 8 Sekunden. Gemessen auf einem Linux-Rechner mit 4 Kernen. Unter Windows ist es ähnlich.
- **Antwortzeiten:** ein Kalendertag in 30 bis 60 Millisekunden. Der erste Kalendertag nach dem Start kommt in 0,4 Sekunden. Beide Werte sind gemessen.
- **Daten:** der Testdatensatz belegt 48 MB (gemessen). Geschätzt 100 bis 200 MB je Standort und Jahr.
- Die tägliche Sicherung braucht zusätzlich Platz, am besten auf einem zweiten Laufwerk oder USB-Stick. Mehr dazu steht unter „Sicherung“.
- **Betrieb:** Der Haupt-PC muss laufen, solange im Spa jemand arbeitet. Der Haupt-PC braucht im Router eine feste IP-Adresse (die Adresse eines Geräts im Netz).
- Beim Freigeben fragt Windows nach der Firewall. Dann für private Netzwerke erlauben.
- **Energie:** Energiesparmodus und Ruhezustand während der Öffnungszeiten ausschalten. Eine kleine USV schützt die Datenbank bei Stromausfall.

## Zusatzpaket: Lokale KI {#lokale-ki}

Das lokale KI-Modell läuft ohne Internet. Mehr dazu steht unter „KI“. Das Modell braucht den Dienst Ollama, als Windows-Programm oder als Docker-Container.

| | Mindestens | Empfohlen |
| --- | --- | --- |
| Prozessor | 4 Kerne mit AVX2 (Intel ab 2013, AMD ab 2015) | 8 Kerne |
| Arbeitsspeicher | 8 GB gesamt | 16 GB gesamt |
| Speicherplatz | 6 GB frei | 15 GB frei (mit Docker) |
| Grafikkarte | nicht nötig | nicht nötig |

- **Modell:** Gemma 3 mit 4 Milliarden Parametern. Der Download hat 3,3 GB, laut Angabe von Ollama. Danach bleibt das Modell dauerhaft auf dem PC.
- **Arbeitsspeicher:** etwa 4 bis 5 GB, solange das Modell geladen ist. Der Wert ist geschätzt aus Modellgröße und Textlänge, nicht gemessen. Nach zehn Minuten ohne Anfrage gibt das Modell den Arbeitsspeicher wieder frei.
- Der Dienst selbst braucht ohne Modell 76 MB Arbeitsspeicher (gemessen).
- **Antwortzeit:** auf einem Prozessor ohne Grafikkarte geschätzt 10 bis 60 Sekunden je Mail. Das stört nicht, weil AISPA Studio die Mails im Hintergrund liest.
- **Als Docker-Container:** Image 3,8 GB Download, 9,4 GB auf der Festplatte (gemessen, Ollama 0.40.6). Das Image enthält Teile für Grafikkarten, die ohne Grafikkarte ungenutzt bleiben. Dazu kommt das Zusatzpaket „Docker“.
- **Als Windows-Programm:** kleiner, ohne Docker. Für den Einzelplatz der einfachere Weg.

## Zusatzpaket: Docker {#docker}

Dieses Paket gilt für den Betrieb mit Docker auf einem Windows-PC. Beispiele sind ein eigener Server im Spa oder das Ausprobieren mit `docker compose up -d`.

| | Zusätzlich |
| --- | --- |
| Windows | Windows 11 oder Windows 10 22H2, 64 Bit, mit WSL 2 |
| Prozessor | Virtualisierung im BIOS eingeschaltet |
| Arbeitsspeicher | 4 GB für Docker Desktop, 8 GB gesamt empfohlen |
| Speicherplatz | 3 GB für Images ohne lokale KI |

- **Images:** Datenbank 424 MB (gemessen, `postgres:17-alpine`), dazu Server, Web-Oberfläche und Test-Postfach.
- Docker Desktop ist für Firmen ab 250 Mitarbeitenden oder 10 Millionen USD Umsatz kostenpflichtig. Day-Spas bis 50 Mitarbeitende fallen nicht darunter.

## Zusatzpaket: Kassa-Geräte {#kassa-geraete}

- **Bondrucker:** Thermodrucker mit ESC/POS über das Netzwerk (LAN). Papier 80 mm für 42 Zeichen oder 58 mm für 32 Zeichen. Die Einrichtung steht unter „Geräte“.
- **Kartenterminal:** Terminal mit ZVT oder OPI über das Netzwerk, vom Zahlungsanbieter des Spas. Die Einrichtung steht unter „Geräte“. ZVT und OPI sind Sprachen, in denen die Kassa mit dem Terminal spricht.
- **Signatur (Österreich, RKSV) und TSE (Deutschland):** Im Prototyp läuft eine Test-Signatur. Die Signatur ist der vorgeschriebene Prüfcode auf jedem Beleg.
- Die RKSV ist die Vorschrift für Registrierkassen in Österreich. Die TSE ist das Pflichtgerät für Kassen in Deutschland.
- Für den Echtbetrieb der Signatur kommt eine Signaturkarte mit Lesegerät oder ein Cloud-Dienst dazu. Die Auswahl ist noch offen.
