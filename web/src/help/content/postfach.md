---
art: einstellung
bereich: Stammdaten
oberflaeche: verwaltung
rollen: inhaber, manager
seite: verwaltung
betrieb: server
---
# Postfach & Nummern

Hier verbindet das Spa sein eigenes Mailpostfach mit der KI-Terminannahme. Der Ort in der Windows-App ist „Verwaltung“ › „Kontakt“ › „Postfach & Nummern“.

Hier legt das Spa die Absender-Regeln für Buchungsplattformen wie Treatwell fest. Hier sieht das Spa auch seine Nummern. Darüber erreichen Gäste das Spa per SMS, WhatsApp oder Anruf. Die Einstellungen gelten für alle Standorte des Spas. Sehen und ändern darf die Einstellungen nur, wer die Firmendaten pflegen darf: Inhaber und Manager.

So arbeitet die Terminannahme mit Postfach und Nummern:

- Neue Mails im Postfach landen im „Posteingang“ dieses Spas. SMS, WhatsApp-Nachrichten und Anrufe an die Nummern des Spas landen dort auch.
- Den Posteingang sieht, wer Termine buchen darf: Inhaber, Manager, Standortleitung und Rezeption.
- Die KI liest die Anfrage und sucht freie Zeiten im Kalender. Sie schlägt Zeiten vor und entwirft die Antwort. Ab Werk trägt erst die Rezeption den Termin ein.
- Standardmäßig prüft die Rezeption den Entwurf im Posteingang und sendet ihn erst dann. Jede Antwort trägt den Hinweis, dass die KI sie erstellt hat.
- Die [Absender-Regeln](hilfe:postfach#absender-regeln) erkennen Buchungen von Treatwell, die in diesem Postfach ankommen. Die Terminannahme liest sie. Bei Absender-Regel „automatisch“ trägt sie die Buchung sofort als Termin in den Kalender ein. Siehe [Treatwell-Buchung im Posteingang](hilfe:anfragen-treatwell-buchung).
- Die KI-Terminannahme gehört zur Abo-Stufe „Spa Plus“. In kleineren Stufen ruft das Programm das Postfach nicht ab.

## Was mit neuen Nachrichten geschieht {#einstufung}

Die KI stuft jede neue Nachricht ein: Anfrage, Spam, Werbung oder auffällig. Treatwell-Mails und Mails mit einer Absender-Regel stuft die KI nicht ein.

- Spam, Werbung und Auffälliges stehen im Posteingang als „Aussortiert“. Die Terminannahme bucht nichts und antwortet nicht. Nichts wird gelöscht.
- **Zurückholen** an einer aussortierten Nachricht lässt die Terminannahme die Nachricht normal bearbeiten.
- Ist die KI nicht erreichbar oder am Limit, steht die Nachricht auf „Wartet auf KI“. Das Programm versucht es von selbst erneut, alle fünf Minuten.
- Nach 48 Stunden ohne KI steht die Nachricht unter „Prüfen“. Unter „Prüfen“ steht auch eine Antwort, die die KI nicht auswerten konnte.
- Jede Anfrage bekommt eine Eingangsbestätigung: „Ihre Anfrage wird bearbeitet. Noch ist nichts gebucht.“ Ein Absender bekommt sie höchstens einmal in 24 Stunden. Sie geht nicht an Spam, Werbung und automatische Mails. Sie geht auch nicht an Nachrichten, die schon gebucht sind oder deren Antwort gleich hinausgeht.
- Die „Meldungen“ im Kalender zeigen wartende Nachrichten mit ihrer Anzahl. Offene Absagen und Wünsche für heute oder morgen stehen dort als „Dringend“.

## Eigenes Postfach {#eigenes-postfach}

Hier steht das Postfach, in das Gäste ihre Anfragen schreiben. Ein Beispiel ist eine Adresse wie termine@ beim eigenen Mailanbieter. Das Programm ruft es in kurzen Abständen ab, standardmäßig alle 30 Sekunden.

- Verarbeitete Mails bleiben im Postfach. Das Programm markiert sie nicht als gelesen.
- Stattdessen bekommen verarbeitete Mails eine Markierung: bei IMAP das Schlagwort „$AispaVerarbeitet“, bei Microsoft 365 die Kategorie „AISPA verarbeitet“. So sieht das Team im Mailprogramm weiter, was neu ist.
- Kennt ein IMAP-Server keine eigenen Schlagwörter, markiert das Programm verarbeitete Mails als gelesen.
- Das Programm liest Mails der letzten sieben Tage, die noch nicht verarbeitet sind.
- Über dem Formular steht der Zeitpunkt des letzten Abrufs oder der Fehler beim letzten Abruf. Ein Beispiel für einen Fehler ist ein falsches Passwort.
- Nach dem Speichern setzt das Programm den Fehler zurück und prüft beim nächsten Abruf neu.

### Postfach abrufen {#abrufen}

Dieses Häkchen schaltet den Abruf ein oder aus. Bei einem neuen Postfach ist der Abruf eingeschaltet. Ist der Abruf ausgeschaltet, bleiben alle Angaben gespeichert. Das Programm liest dann nichts und sendet nichts aus diesem Postfach. Mails gehen dann über den gemeinsamen Versand.

### Art {#art}

Hier steht, wie das Programm auf das Postfach zugreift:

- **IMAP (z. B. beim Hoster)**: das übliche Verfahren, mit dem ein Programm Mails aus einem Postfach liest. Es passt für die meisten Mailanbieter. Dazu gehören Server, Port, Verschlüsselung, Benutzername, Ordner und Passwort. Das ist der Standard.
- **Microsoft 365**: für Postfächer in Microsoft 365 (Exchange Online). Dazu gehören Verzeichnis-ID, Anwendungs-ID und Client-Geheimnis einer App.
- Bei Microsoft 365 ist die App in Microsoft Entra für das Spa angelegt. Die App braucht die Anwendungsberechtigung `Mail.ReadWrite`. Für das Senden aus dem Postfach braucht sie zusätzlich `Mail.Send`.
- Am besten beschränkt die IT des Spas die App auf dieses eine Postfach.

Wer die Art wechselt, muss das Passwort oder Client-Geheimnis neu eingeben.

### Adresse des Postfachs {#adresse}

Hier steht die Mailadresse des Postfachs, zum Beispiel termine@ und die Domain des Spas. Das Feld ist ein Pflichtfeld und braucht eine gültige Mailadresse. Bei Microsoft 365 liest das Programm zugleich aus diesem Postfach.

Sendet ein eingeschaltetes Postfach nicht selbst, steht seine Adresse als Antwortadresse in jeder Mail. So kommen Antworten der Gäste hier an.

### Server {#server}

Nur bei IMAP. Hier steht der IMAP-Server des Mailanbieters, zum Beispiel imap. und die Domain des Anbieters. Das Feld ist ein Pflichtfeld. Der Server steht in der Anleitung des Anbieters für Mailprogramme.

### Port {#port}

Nur bei IMAP. Hier steht der Port des IMAP-Servers. Er liegt zwischen 1 und 65535. Der Standard ist 993. Er passt zu SSL/TLS. Bei STARTTLS ist der Port meist 143.

### Verschlüsselung {#verschluesselung}

Nur bei IMAP. Hier steht, wie die Verbindung zum IMAP-Server geschützt ist:

- **SSL/TLS**: verschlüsselt von Anfang an. Das ist der Standard. Üblich ist der Port 993.
- **STARTTLS**: Die Verbindung beginnt unverschlüsselt und schaltet dann auf Verschlüsselung um. Üblich ist der Port 143.
- **Keine (nur Test)**: Die Verbindung ist unverschlüsselt. Sie ist nur für Testumgebungen da. Mit dieser Einstellung gehen Passwort und Mails lesbar übers Netz.

### Benutzername {#benutzername}

Nur bei IMAP. Hier steht der Anmeldename beim Mailanbieter. Das ist oft die Mailadresse selbst. Das Feld ist ein Pflichtfeld. Der Benutzername gilt auch für den Versand über SMTP.

### Ordner {#ordner}

Nur bei IMAP. Hier steht der Ordner, aus dem das Programm Anfragen liest. Leer heißt „INBOX“, also der normale Posteingang. Ein anderer Ordner ist sinnvoll, wenn eine Regel im Mailprogramm Anfragen dorthin verschiebt.

### Verzeichnis-ID (Tenant) {#verzeichnis-id}

Nur bei Microsoft 365. Hier steht die Verzeichnis-ID (Tenant-ID) des Microsoft-365-Kontos des Spas. Das Feld ist ein Pflichtfeld. Die ID steht in Microsoft Entra in der Übersicht der App.

### Anwendungs-ID (Client) {#anwendungs-id}

Nur bei Microsoft 365. Hier steht die Anwendungs-ID (Client-ID) der App in Microsoft Entra. Das Feld ist ein Pflichtfeld.

### Passwort oder Client-Geheimnis {#passwort}

Hier steht bei IMAP das Passwort des Postfachs. Bei manchen Anbietern ist das ein eigenes App-Passwort. Bei Microsoft 365 steht hier das Client-Geheimnis der App.

- Das Programm speichert den Wert und zeigt ihn nie wieder an. Beim Tippen erscheinen nur Punkte.
- Der Wert liegt verschlüsselt in der Datenbank.
- Ist schon ein Passwort oder Client-Geheimnis gespeichert, steht im Feld „gespeichert, leer lassen zum Behalten“. Ein leeres Feld behält den Wert, eine neue Eingabe ersetzt ihn.
- Beim ersten Einrichten und nach einem Wechsel der Art ist das Feld Pflicht.

### Speichern, Jetzt prüfen, Postfach entfernen {#knoepfe}

- **Speichern**: übernimmt die Angaben, in der Windows-App auch mit Strg+S. Das Programm liest ab dem nächsten Abruf.
- **Verwerfen** setzt die Felder auf den gespeicherten Stand zurück.
- **Jetzt prüfen**: Der Knopf ist aktiv, wenn ein eingeschaltetes Postfach gespeichert ist. Er ruft das Postfach sofort ab. Ist das Senden aus dem Postfach eingeschaltet, prüft er auch die Anmeldung zum Versand.
- Nach **Jetzt prüfen** steht das Ergebnis nach wenigen Sekunden über dem Formular oder unter „Antworten und Erinnerungen“. Kommt in etwa 15 Sekunden kein Ergebnis, sagt die Meldung das.
- **Postfach entfernen**: löscht die Angaben samt Passwort, nach einer Rückfrage. Schon eingegangene Anfragen bleiben im Posteingang. Danach gehen alle Mails wieder über den gemeinsamen Versand.

## Antworten und Erinnerungen {#antworten-und-erinnerungen}

Hier steht, über welchen Weg Mails des Spas an Gäste gehen: Antworten der Terminannahme, Terminerinnerungen und Wiederbuchungs-Hinweise.

Ohne eigenen Versand gehen die Mails über den gemeinsamen Versand von AISPA Studio. Der Absender trägt den Namen des Spas. Ist das Postfach eingeschaltet, steht seine Adresse als Antwortadresse in der Mail. Antworten der Gäste kommen so trotzdem in dieses Postfach.

### Aus diesem Postfach senden {#aus-postfach-senden}

Ist das Häkchen gesetzt, gehen die Mails direkt aus dem Postfach des Spas. Der Absender ist dann die Adresse des Postfachs. Standard ist ausgeschaltet.

- Bei IMAP sendet das Programm über den SMTP-Server des Mailanbieters. Es nimmt denselben Benutzernamen und dasselbe Passwort wie beim Abruf.
- Bei Microsoft 365 braucht die App zusätzlich die Berechtigung `Mail.Send`. Gesendete Mails liegen dann im Postfach unter „Gesendete Elemente“.
- Klappt der Versand nicht, steht oben auf der Seite „Letzter Versand fehlgeschlagen: …“. Der Fehler steht beim Stand des letzten Abrufs. Das Programm versucht es erneut.

### SMTP-Server {#smtp-server}

Nur bei IMAP und eingeschaltetem Senden. Hier steht der Server für ausgehende Mails, zum Beispiel smtp. und die Domain des Anbieters. Das Feld ist ein Pflichtfeld, sobald das Postfach sendet.

### SMTP-Port {#smtp-port}

Hier steht der Port des SMTP-Servers. Er liegt zwischen 1 und 65535. Der Standard ist 587. Er passt zu STARTTLS. Bei SSL/TLS ist der Port meist 465.

### Verschlüsselung beim Senden {#smtp-verschluesselung}

Hier steht, wie die Verbindung zum SMTP-Server geschützt ist:

- **STARTTLS**: Das ist der Standard, mit Port 587.
- **SSL/TLS**: mit Port 465.
- **Keine (nur Test)**: nur für Testumgebungen.

### Kopie im Ordner „Gesendet“ ablegen {#gesendet-kopie}

Nur bei IMAP und eingeschaltetem Senden. Dieses Häkchen legt jede gesendete Mail zusätzlich im Ordner „Gesendet“ des Postfachs ab. Das Team sieht sie dann im Mailprogramm. Standard ist eingeschaltet.

- Bei Gmail ausschalten. Gmail legt über SMTP gesendete Mails selbst unter „Gesendet“ ab. Bleibt das Häkchen gesetzt, liegt jede Mail bei Gmail doppelt unter „Gesendet“.
- Klappt nur die Ablage nicht, ist die Mail trotzdem beim Gast angekommen. Dann steht hier ein Hinweis, der mit „Gesendet,“ oder „Senden klappt,“ beginnt.

### Ordner für gesendete Mails {#gesendet-ordner}

Nur wenn „Kopie im Ordner „Gesendet“ ablegen“ eingeschaltet ist. Hier steht der Name des Ordners für die Kopie, höchstens 200 Zeichen. Leer („automatisch“) heißt: Das Programm nimmt den Ordner, den der Server als „Gesendet“ kennzeichnet. Oder es sucht einen üblichen Namen wie „Sent“, „Gesendet“ oder „Gesendete Elemente“.

## Absender-Regeln {#absender-regeln}

Die Regeln legen fest, welche Absender Buchungsplattformen sind und was mit deren Mails geschieht. Jedes Spa hat die Regeln für sich. Für Treatwell sind die Domains `treatwell.de`, `treatwell.at`, `treatwell.ch`, `treatwell.com` und `treatwell.co.uk` vorbelegt, jeweils mit „Buchung automatisch übernehmen“. Damit gelten die Regeln auch für `partner.treatwell.com` und andere Unterdomains. Was das Spa ändert oder löscht, bleibt so. Die Vorbelegung kommt nicht wieder.

Mails von Absendern ohne Regel bearbeitet die Terminannahme wie jede Anfrage.

### Adresse oder Domain {#absender-muster}

- Eine genaue Mailadresse wie `buchungen@plattform.example` gilt nur für diese Adresse.
- Eine Domain wie `plattform.example` gilt für alle Adressen dieser Domain und ihrer Unterdomains. Die Domain gilt nicht für ähnliche Namen wie `plattform.example.betrug.net`.
- Groß- und Kleinschreibung sind egal.
- Passen mehrere Regeln, gilt die genauere. Die genaue Adresse gilt vor der Domain, die längere Domain vor der kürzeren.
- Das Feld ist ein Pflichtfeld. Es gibt jedes Muster nur einmal.

### Plattform {#absender-plattform}

- **Treatwell**: Die App liest die Mail als Treatwell-Buchung: Neubuchung, Änderung oder Absage. Das Format von Treatwell ist nicht öffentlich. Die App liest die Mail mit der KI und ersatzweise nach festen Regeln.
- **Andere Plattform**: Die App liest die Mail wie eine Anfrage. Die App antwortet nie an die Plattform. Es gibt keinen Antwortentwurf.

### Verarbeitung {#absender-verarbeitung}

- **Buchung automatisch übernehmen**: Eine gültige Treatwell-Buchung kommt sofort in den Kalender. Das gilt nur, wenn das Postfach den Absender bestätigt hat (SPF/DKIM). Sonst bleibt die Buchung als Vorschlag im Posteingang mit dem Hinweis „Absender nicht bestätigt“.
- Bei **Buchung automatisch übernehmen** und einer anderen Plattform liest die Terminannahme die Mail. Sie trägt eine genau gewünschte, freie Zeit ein.
- **Nur als Vorschlag in den Posteingang**: Das Programm trägt nichts selbst ein. Die Nachricht steht unter „Prüfen“. Die gewünschte Zeit liegt unter **Freie Zeiten** als Knopf bereit.
- Bei **Nur als Vorschlag in den Posteingang** trägt ein Klick auf diese Zeit den Termin ein. Eine Absage von Treatwell meldet das Programm nur. Das Stornieren geschieht von Hand.
- **Ignorieren**: Die Mail bleibt im Posteingang sichtbar. Sie hat den Stand „Erledigt“ mit einem Hinweis auf die Regel. Die KI bearbeitet die Mail nicht. Es gibt keinen Antwortentwurf.
- **Ignorieren** ist gut für Newsletter und Rechnungsmails der Plattform.

### Aktiv {#absender-aktiv}

Eine Regel mit ausgeschaltetem Häkchen gilt nicht, bleibt aber gespeichert.

### Notiz {#absender-notiz}

Hier steht freier Text für das Team, bis 200 Zeichen, zum Beispiel „Newsletter“. Der Text erscheint im Hinweis zur Mail.

### Hinzufügen, ändern und löschen {#absender-aendern}

Änderungen an Plattform, Verarbeitung, Aktiv und Notiz gelten sofort, auch ohne „Speichern“ des Postfachs. Das Programm speichert die Notiz beim Verlassen des Feldes. Das Formular **Regel hinzufügen** steht über der Liste und legt eine neue Regel an. **Löschen** entfernt die Regel nach einer Rückfrage. Schon eingegangene Mails ändern sich dadurch nicht.

## Nummern {#nummern}

Die Liste zeigt die eigenen Nummern des Spas, je mit Kanal, zum Beispiel „SMS: +43…“. Sind keine eingetragen, kommen SMS, WhatsApp und Anrufe über die gemeinsame Nummer von AISPA Studio.

- Der Betreiber von AISPA Studio richtet die Nummern ein. Die Nummern liegen nämlich in seinem Konto beim Telefonanbieter. Das Spa kann die Nummern hier nur ansehen.
- Jede Nummer gehört genau einem Spa. Nachrichten und Anrufe an diese Nummer landen im Posteingang dieses Spas.
- Antworten an Gäste und Terminerinnerungen per SMS oder WhatsApp gehen von dieser Nummer. So landet auch eine Antwort des Gastes wieder beim richtigen Spa.
- Eine eigene Nummer gibt es nur mit der Abo-Stufe „Spa Plus“.
