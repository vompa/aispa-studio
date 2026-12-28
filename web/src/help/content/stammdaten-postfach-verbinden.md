---
art: ablauf
bereich: Stammdaten
oberflaeche: verwaltung
rollen: inhaber, manager
seite: verwaltung
stichwoerter: Postfach verbinden, Mailpostfach, E-Mail-Anfragen, IMAP, Microsoft 365, Outlook, Gmail, Terminannahme per Mail, Nummern, SMS, WhatsApp-Nummer, mailbox, email intake, connect inbox
---
# Eigenes Postfach verbinden

Ein Mailpostfach des Spas mit der KI-Terminannahme verbinden. Anfragen an dieses Postfach landen im Posteingang. Ein Spa kann mehrere Postfächer verbinden. Einrichten dürfen das nur Inhaber und Manager.

## Schritte {#schritte}

![Kontakt, Postfach & Nummern mit zwei Postfächern und dem Abschnitt WhatsApp](images/app/verwaltung-postfach.png)

1. In der Verwaltung **Kontakt** › **Postfach & Nummern** öffnen.
2. Auf **Postfach hinzufügen** klicken.
3. Eine **Bezeichnung** eintragen und bei **Standort** einen Standort oder „Alle Standorte“ wählen.
4. Unter **Empfang** die **Art** „IMAP“ oder „Microsoft 365“ wählen.
5. Steht der Mailanbieter unter **Anbieter**, ihn wählen. Server, Port und Verschlüsselung sind dann ausgefüllt.
6. **Adresse des Postfachs** eintragen.
7. Bei IMAP **Server**, **Port**, **Verschlüsselung**, **Benutzername**, gegebenenfalls **Ordner** und **Passwort** eintragen. Der Benutzername ist mit der Adresse vorbelegt.
   Bei Microsoft 365 **Verzeichnis-ID (Tenant)**, **Anwendungs-ID (Client)** und **Client-Geheimnis** eintragen. Woher die Werte kommen, steht unter [Microsoft-365-Postfach einrichten](hilfe:stammdaten-postfach-microsoft-365).
8. Sollen Antworten aus diesem Postfach gehen, **Aus diesem Postfach senden** anhaken. Bei IMAP die SMTP-Angaben ergänzen.
9. Auf **Speichern** klicken. Oben in der Seitenleiste steht die Karte „Noch zwei Schritte“.
10. In der Karte auf **Postfach prüfen** klicken. „Server“, „Anmeldung“ und „Ordner“ müssen in Ordnung sein.
11. In der Karte, jetzt „Noch ein Schritt“, auf **Testmail senden** klicken.
12. Warten, bis die Testmail angekommen ist. Die Karte verschwindet dann.

Die „Absenderprüfung“ steht bis dahin auf „offen“. Sie wird erst mit der Testmail in Ordnung. Sendet das Postfach selbst, muss auch „Versand“ in Ordnung sein.

Erst nach der angekommenen Testmail bucht das Postfach automatisch. Bestätigt der Anbieter keine Absender, bleibt das automatische Buchen aus.

![Seitenleiste eines neuen Postfachs mit der Karte Noch ein Schritt und Testmail senden](images/app/verwaltung-postfach-einrichtung-offen.png)

## Pausieren oder entfernen {#entfernen}

Der Schalter **Abrufen und senden** in der Zeile pausiert das Postfach. **Bearbeiten** und dann **Entfernen** trennt es wieder. Die Mails bleiben im Postfach.

## Gut zu wissen {#hinweise}

- AISPA Studio markiert verarbeitete Mails nur. Sie bleiben im Postfach.
- Ohne **Aus diesem Postfach senden** gehen Antworten über den gemeinsamen Versand, mit dem Namen des Spas als Absender.
- Unter **Nummern** stehen die Nummern für SMS und Anrufe. Diese Nummern ordnet der Betreiber zu.
- Im Einzelplatz geht nur Mail. Das Programm holt Mails, solange es läuft. Mehr dazu: [Im Einzelplatz](hilfe:postfach#einzelplatz).
- WhatsApp verbindet das Spa selbst, siehe [WhatsApp verbinden](hilfe:stammdaten-whatsapp-verbinden).
- Die Auswahl unter **Erkennung** ist kein Pflichtschritt. Mehr dazu: [Erkennung](hilfe:postfach#erkennung).
- Ein gespeichertes Passwort bleibt erhalten, wenn das Feld leer bleibt.

Felder im Einzelnen: [Postfach & Nummern](hilfe:postfach).
