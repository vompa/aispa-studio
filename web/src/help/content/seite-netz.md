---
art: seite
bereich: Betrieb
oberflaeche: windows-app
seite: netz
stichwoerter: Netz, Server, Serveradresse, Verbindung lösen, von zu Hause, Homeoffice, VPN, AISPA_API_URL, remote, server address
betrieb: server
---
# Seite „Netz“ in der Windows-App

Die Seite „Netz“ zeigt, womit die App verbunden ist: mit einem Server, mit einem Haupt-PC im Spa oder über die Umgebungsvariable `AISPA_API_URL`.

Die Seite gibt es nur, wenn die App mit einem Server arbeitet. Im Einzelplatz-Betrieb (AISPA Studio läuft nur auf einem PC, ohne Server) gibt es sie nicht. Dort heißt die Seite [Im Netz](hilfe:seite-im-netz).

## Aufbau {#aufbau}

![Seite Netz mit Adresse und Knopf Verbindung lösen](images/app/seite-netz.png)

- **Verbindung**: Ein Satz nennt die Adresse, mit der die App arbeitet.
- **Verbindung lösen**: Der Knopf löscht die eingetragene Adresse auf diesem PC und startet die App neu. Danach fragt der Startbildschirm wieder nach einem Server.
- **Verbindung lösen** ist gesperrt, wenn nichts eingetragen ist oder wenn `AISPA_API_URL` gilt. Diese Variable hat Vorrang. Die Variable steht in den Einstellungen von Windows, nicht auf dieser Seite.

Das Verbinden und das Arbeiten von zu Hause beschreibt [Verwalten von zu Hause](hilfe:verwalten-von-zu-hause). Die Einstellungshilfe [Im Netz](hilfe:im-netz#verbinden-server) erklärt die Felder der Eingabe.
