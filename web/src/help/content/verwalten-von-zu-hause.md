---
art: ablauf
bereich: Betrieb
oberflaeche: windows-app
rollen: inhaber, manager, leitung
seite: netz
stichwoerter: von zu Hause, Homeoffice, Verwaltung zu Hause, remote, VPN, Portweiterleitung, Port öffnen, Server verbinden, verlorenes Gerät, Laptop weg, Zugang sperren, Laufwerksverschlüsselung, BitLocker, work from home, lost device
betrieb: server
---
# Verwalten von zu Hause

Von zu Hause verwaltet die Leitung mit derselben Windows-App und derselben Anmeldung wie im Spa. Es gibt keine eigene Heimversion und keine Verwaltung im Browser.

## Voraussetzungen {#voraussetzungen}

- Die App ist auf dem Heim-PC installiert.
- Das Spa betreibt einen Server mit gültigem Zertifikat. Oder das Spa hat ein VPN zum Haupt-PC (der PC im Spa mit den Daten), siehe unten.
- Ein Zugang mit dem Recht für die Arbeit zu Hause. Beispiele sind Inhaber, Manager und Standortleitung.

## Mit einem Server verbinden {#server}

![Startbildschirm Keine Verbindung mit Mit Server verbinden](images/app/verwalten-von-zu-hause.png)

1. Die App am Heim-PC starten. Findet sie keinen Server, zeigt der Startbildschirm „Keine Verbindung“.
2. Unter **Mit Server verbinden** die Serveradresse eintragen, zum Beispiel `https://spa.example.at`.
   Dann auf **Server verbinden** klicken.
3. Die App prüft die Verbindung und das Zertifikat. Dann merkt sie sich die Adresse und startet neu.
4. Wie im Spa mit Benutzername und Passwort anmelden.

Unter **Netz** in der Seitenleiste steht danach, mit welchem Server die App arbeitet. **Verbindung lösen** trägt die Adresse wieder aus. Mehr zu den Feldern unter [Im Netz](hilfe:im-netz#verbinden-server).

## Haupt-PC im Spa: VPN statt Portweiterleitung {#vpn}

Arbeitet das Spa ohne Server, läuft AISPA Studio auf dem Haupt-PC. Mehr dazu unter [Im Netz](hilfe:im-netz). Dieser PC lauscht im Netz des Spas auf allen Netzwerkkarten. Das Programm öffnet aber nichts nach außen. Das soll so bleiben.

- Von zu Hause geht es nur über ein VPN. Das VPN richtet das Spa oder sein IT-Betreuer ein.
- Mit dem VPN ist der Heim-PC wie im Spa-Netz. Er verbindet sich mit „Mit Haupt-PC im Netz verbinden“.
- Keine Portweiterleitung im Router einrichten. Sonst steht der Haupt-PC mit Kundendaten im offenen Internet.

So verbindet sich der Heim-PC mit dem Haupt-PC:

1. Die App am Heim-PC starten. Findet sie keine Verbindung, zeigt der Startbildschirm „Mit Haupt-PC im Netz verbinden“.
2. Bei **Adresse** die Adresse des Haupt-PCs mit Port eintragen, zum Beispiel `https://empfang-pc:55443`.
3. Bei **Verbindungscode** den Code eintragen. Er steht am Haupt-PC unter „Im Netz“.
4. Auf **Verbinden** klicken.

> Achtung: Eine Portweiterleitung auf den Haupt-PC macht Kundendaten aus dem Internet erreichbar. Dafür gibt es VPN oder einen Server.

## Verlorenes oder gestohlenes Gerät {#verlorenes-geraet}

Auf jedem PC bleibt der zuletzt geladene Stand (Kalender, Kundenkarten) verschlüsselt im Windows-Konto. So arbeitet die App ohne Verbindung weiter. Dieser Schutz hängt am Windows-Konto. Deshalb:

1. Den Zugang der betroffenen Person sperren, wie unter [Zugänge sperren](hilfe:zugaenge-sperren) beschrieben.
   Das beendet die Anmeldung. Danach kommen keine neuen Daten mehr auf das Gerät.
2. Das Windows-Konto am Gerät durch ein Kennwort schützen und einen Bildschirmschoner mit Sperre einstellen.
3. Die Laufwerksverschlüsselung von Windows (BitLocker oder „Geräteverschlüsselung“) einschalten.
   Ohne diese Verschlüsselung kann jemand den Offline-Stand eines gestohlenen Geräts mit etwas Aufwand auslesen.

> Hinweis: „Zugang sperren“ löscht den Stand auf dem Gerät nicht. Mit gesperrtem Zugang ist dort auch kein Abmelden mehr möglich. Der Stand bleibt, bis das Gerät sich mit gültigem Zugang wieder an- und abmeldet. Wer ein Gerät aus der Hand gibt, meldet sich vorher ab. Abmelden löscht den lokal gespeicherten Stand.
