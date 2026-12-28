---
art: ablauf
bereich: Stammdaten
oberflaeche: verwaltung
rollen: inhaber, manager
seite: verwaltung
stichwoerter: Microsoft 365, Exchange Online, Outlook, Entra, App registrieren, Verzeichnis-ID, Tenant, Anwendungs-ID, Client-Geheimnis, Mail.ReadWrite, Mail.Send, IT-Betreuung, Administratorzustimmung, app registration, client secret
---
# Microsoft-365-Postfach einrichten

Ein Postfach in Microsoft 365 richtet die IT-Betreuung des Spas ein. Diese Seite lässt sich an die IT-Betreuung weitergeben.

> Hinweis: Die Menüwege bei Microsoft sind allgemein beschrieben. Stand Dezember 2026, nicht an einem echten Konto geprüft.

## Voraussetzungen {#voraussetzungen}

- Ein Postfach des Spas in Microsoft 365.
- Ein Administrator-Zugang zu Microsoft Entra des Spas.

## Schritte in Microsoft Entra {#entra}

1. In Microsoft Entra eine neue App registrieren.
2. Die **Verzeichnis-ID (Tenant)** und die **Anwendungs-ID (Client)** der App notieren. Beide stehen in der Übersicht der App.
3. Für die App ein Client-Geheimnis erzeugen und ein Ablaufdatum wählen. Den Wert gleich kopieren.
4. Der App die Microsoft-Graph-Anwendungsberechtigung `Mail.ReadWrite` geben.
5. Soll AISPA Studio aus diesem Postfach senden, zusätzlich `Mail.Send` geben.
6. Als Administrator die Zustimmung für die Berechtigungen erteilen.
7. Die App am besten auf dieses eine Postfach beschränken. Das geht mit einer Application Access Policy.

> Achtung: Das Ablaufdatum des Client-Geheimnisses im Kalender vermerken. Vorher ein neues Geheimnis erzeugen und eintragen.

## Werte in AISPA Studio eintragen {#werte}

In der Verwaltung unter **Kontakt** › **Postfach & Nummern** das Postfach anlegen. Als **Art** „Microsoft 365“ wählen.

| Wert bei Microsoft | Feld in AISPA Studio |
| --- | --- |
| Mailadresse des Postfachs | **Adresse des Postfachs** |
| Verzeichnis-ID (Tenant) | **Verzeichnis-ID (Tenant)** |
| Anwendungs-ID (Client) | **Anwendungs-ID (Client)** |
| Wert des Client-Geheimnisses | **Client-Geheimnis** |

Danach speichern, prüfen und die Testmail senden. Die Schritte stehen unter [Eigenes Postfach verbinden](hilfe:stammdaten-postfach-verbinden).

## Wenn etwas schiefgeht {#wenn-etwas-schiefgeht}

- „Die Anmeldung wurde abgelehnt.“: Verzeichnis-ID, Anwendungs-ID und Client-Geheimnis prüfen.
- „Microsoft 365 verweigert den Zugriff.“: Der App fehlt die Berechtigung `Mail.ReadWrite` für dieses Postfach.
- „Microsoft 365 lehnt den Versand ab“: Der App fehlt die Berechtigung `Mail.Send`.

## Gut zu wissen {#hinweise}

- AISPA Studio liest den Posteingang des Postfachs.
- Verarbeitete Mails bekommen die Kategorie „AISPA verarbeitet“ und bleiben im Postfach.
- Mit **Aus diesem Postfach senden** liegen gesendete Mails unter „Gesendete Elemente“.

Felder im Einzelnen: [Postfach & Nummern](hilfe:postfach#art).
