---
art: einstellung
bereich: Einzelplatz
oberflaeche: windows-app
rollen: inhaber, manager, leitung
seite: im-netz
---
# Im Netz

Mit „Im Netz“ arbeiten mehrere PCs im Spa mit derselben Datenbank. Einen Server braucht es dafür nicht.

Ein PC im Einzelplatz-Betrieb (AISPA Studio läuft nur auf einem PC, ohne Server) ist der Haupt-PC (der PC im Spa mit den Daten). Auf ihm liegt die Datenbank. Weitere PCs verbinden sich über das Netzwerk des Spas mit dem Haupt-PC. Solche PCs stehen zum Beispiel in den Behandlungsräumen oder an einer zweiten Kassa.

- Die Verbindung ist verschlüsselt (HTTPS). Die Datenbank selbst bleibt nur auf dem Haupt-PC erreichbar. Die anderen PCs verbinden sich nur mit AISPA Studio auf dem Haupt-PC.
- Der Haupt-PC muss an sein und die App offen haben. Ist der Haupt-PC aus, zeigen die anderen PCs ihren zuletzt geladenen Stand. Bis er wieder erreichbar ist, können sie Termine vormerken.
- Rechte, Kalender und Kassa gelten an allen PCs gleich, weil alle dieselbe Datenbank benutzen.

## Freigabe {#freigabe}

Die Seite „Im Netz“ gibt es nur am Haupt-PC im Einzelplatz-Betrieb. Den Stand sehen alle, die angemeldet sind. Freigeben und zurücknehmen darf nur, wer den Standort verwalten darf: Inhaber, Manager, Standortleitung.

Die Voreinstellung ist: nicht freigegeben. AISPA Studio läuft dann nur auf diesem PC.

### Im Netz freigeben {#freigeben}

Schaltet die Freigabe ein. Beim ersten Mal erstellt der PC ein eigenes Zertifikat. Das Zertifikat ist zehn Jahre gültig.

Als Port wählt der PC bevorzugt 55443 aus. Ist 55443 belegt, wählt er einen freien Port. Danach startet AISPA Studio auf diesem PC kurz neu. Die Datenbank läuft dabei weiter.

Fragt Windows danach nach der Firewall, **private Netzwerke** erlauben. Ohne diese Erlaubnis erreichen die anderen PCs den Haupt-PC nicht. Erscheint „Gespeichert. Gilt ab dem nächsten Start der App.“, gilt die Freigabe erst nach einem Neustart der App.

### Adressen {#adresse}

Unter diesen Adressen erreichen die anderen PCs den Haupt-PC:

- der Name des PCs mit Port, zum Beispiel `https://empfang-pc:55443/`
- jede IPv4-Adresse im Netz mit Port, zum Beispiel `https://192.168.1.20:55443/`

Am anderen PC reicht eine davon. Der PC-Name ist bequemer. Klappt der PC-Name nicht, eine IP-Adresse (die Adresse eines Geräts im Netz) nehmen.

Dem Haupt-PC im Router eine feste Adresse geben. Dann ändert sich seine IP-Adresse nicht.

### Verbindungscode {#verbindungscode}

Der Verbindungscode hat 20 Zeichen in Vierergruppen, zum Beispiel `3F9A-12C4-77B0-E1D2-9A0B`. Die Zeichen sind Ziffern und die Buchstaben A bis F.

Der Code ist der Fingerabdruck des Zertifikats dieses PCs. Die anderen PCs nehmen nur ein Zertifikat mit genau diesem Code an. So kann sich kein anderes Gerät im Netz als Haupt-PC ausgeben.

Der Code bleibt gleich, solange das Zertifikat bleibt. Das gilt auch nach dem Zurücknehmen und erneuten Freigeben.

Nach dem Wiederherstellen aus einer Sicherung fehlt das Zertifikat. Erneutes Freigeben erzeugt dann ein neues Zertifikat mit neuem Code. Die anderen PCs müssen sich dann neu verbinden.

Der Browser eines anderen PCs warnt einmal vor dem eigenen Zertifikat. Der Browser kennt den Code nämlich nicht.

### Freigabe zurücknehmen {#zuruecknehmen}

Schaltet die Freigabe ab und startet AISPA Studio auf diesem PC kurz neu. Die anderen PCs sind danach getrennt.

Zertifikat, Port und Verbindungscode bleiben gespeichert. So ist beim erneuten Freigeben an den anderen PCs nichts neu einzutragen.

## Mit Haupt-PC im Netz verbinden {#verbinden}

So verbindet sich ein weiterer PC. Die App am weiteren PC **ohne** `--standalone` starten. Das ist der Server-Betrieb.

Kommt keine Verbindung zustande, zeigt die App „Keine Verbindung“. Darunter steht „Mit Haupt-PC im Netz verbinden“.

Lief die App auf diesem PC früher als Einzelplatz, sie einmal mit `--server` starten. Die App merkt sich das.

### Adresse {#verbinden-adresse}

Eine der Adressen, die am Haupt-PC unter „Im Netz“ steht. Erlaubt sind `empfang-pc`, `192.168.1.20:55443` oder die volle Form `https://empfang-pc:55443`. Ohne Port nimmt die App den Port 55443 an. Unverschlüsselte Adressen mit `http://` lehnt die App ab.

### Verbindungscode {#verbinden-code}

Der Verbindungscode vom Haupt-PC. Groß- oder Kleinschreibung, Leerzeichen und Bindestriche sind egal. Es müssen aber genau 20 Zeichen sein.

„Verbinden“ geht, sobald beide Felder ausgefüllt sind. Die App prüft, ob der Haupt-PC antwortet und der Code zu seinem Zertifikat passt. Erst dann merkt sich die App Adresse und Code auf diesem PC und startet neu.

Die Anmeldung geht danach wie am Haupt-PC mit Benutzername und Passwort.

### Eintrag vergessen {#vergessen}

Erscheint, wenn schon ein Haupt-PC eingetragen ist. Es steht dann „Eingetragen: …“.

Löscht Adresse und Code auf diesem PC und startet die App neu. Danach verbindet sich die App wieder mit dem voreingestellten Server. Das hilft zum Beispiel nach einem Umzug auf einen echten Server.

## Mit Server verbinden {#verbinden-server}

Läuft AISPA Studio auf einem Server, die Adresse des Servers eintragen. Ein Server dient zum Beispiel der Verwaltung von zu Hause.

Die Karte „Mit Server verbinden“ erscheint auf dem Startbildschirm unter „Keine Verbindung“, direkt unter „Mit Haupt-PC im Netz verbinden“. Der ganze Ablauf steht unter [Verwalten von zu Hause](hilfe:verwalten-von-zu-hause).

### Serveradresse {#verbinden-server-adresse}

Die Adresse des Servers, zum Beispiel `https://spa.example.at`. Ohne `https://` ergänzt die App es. Unverschlüsselte Adressen mit `http://` lehnt die App ab. Einen Port nur eintragen, wenn der Server nicht auf dem üblichen Port 443 läuft.

„Server verbinden“ geht, sobald das Feld ausgefüllt ist. Die App prüft, ob der Server antwortet und sein Zertifikat gültig ist. Die App prüft dabei so wie ein Browser.

Erst dann merkt sich die App die Adresse auf diesem PC und startet neu. Klappt die Prüfung nicht, steht die Meldung unter dem Feld. Die App merkt sich dann nichts.

Einen Verbindungscode braucht es hier nicht. Der Verbindungscode gehört nur zum Haupt-PC im Spa.

Die Umgebungsvariable `AISPA_API_URL` hat Vorrang vor einer eingetragenen Adresse. Die Umgebungsvariable ist für Entwicklung und Tests gedacht.

## Wenn etwas nicht geht {#probleme}

- „… ist nicht erreichbar“: Prüfen, ob der Haupt-PC an ist und die App dort offen ist. Auch prüfen, ob dort „Im Netz freigeben“ eingeschaltet ist.
- Bei „… ist nicht erreichbar“ auch prüfen, ob Windows am Haupt-PC die Firewall für private Netzwerke erlaubt hat. Prüfen, ob beide PCs im selben Netz sind, nicht im Gäste-WLAN.
- „Der Verbindungscode passt nicht zu …“: Den Code am Haupt-PC unter „Im Netz“ neu ablesen. Nach einer Wiederherstellung hat der Haupt-PC einen neuen Code.
- Die Einrichtung eines Spas geht nur direkt am Haupt-PC, nicht über das Netz. Dasselbe gilt für „Passwort vergessen“ mit dem Wiederherstellungsschlüssel.
