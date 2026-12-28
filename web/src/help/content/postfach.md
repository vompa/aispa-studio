---
art: einstellung
bereich: Stammdaten
oberflaeche: verwaltung
rollen: inhaber, manager
seite: verwaltung
---
# Postfach & Nummern

Hier verbindet das Spa seine eigenen Mailpostfächer mit der KI-Terminannahme. Der Ort in der Windows-App ist „Verwaltung“ › „Kontakt“ › „Postfach & Nummern“.

Hier verbindet das Spa auch seine [WhatsApp-Nummern](hilfe:postfach#whatsapp). Hier legt das Spa die Absender-Regeln für Buchungsplattformen wie Treatwell fest. Hier sieht das Spa auch seine Nummern. Darüber erreichen Gäste das Spa per SMS, WhatsApp oder Anruf. Ein Postfach gilt für alle Standorte oder für einen [Standort](hilfe:postfach#standort). Die Absender-Regeln und Nummern gelten für das ganze Spa. Sehen und ändern darf die Einstellungen nur, wer die Firmendaten pflegen darf: Inhaber und Manager.

Die Schritte zum ersten Postfach stehen unter [Eigenes Postfach verbinden](hilfe:stammdaten-postfach-verbinden).

So arbeitet die Terminannahme mit Postfach und Nummern:

- Neue Mails im Postfach landen im „Posteingang“ dieses Spas. SMS, WhatsApp-Nachrichten und Anrufe an die Nummern des Spas landen dort auch.
- Den Posteingang sieht, wer Termine buchen darf: Inhaber, Manager, Standortleitung und Rezeption.
- Die KI liest die Anfrage und sucht freie Zeiten im Kalender. Sie schlägt Zeiten vor und entwirft die Antwort. Ab Werk trägt erst die Rezeption den Termin ein.
- Standardmäßig prüft die Rezeption den Entwurf im Posteingang und sendet ihn erst dann. Jede Antwort trägt den Hinweis, dass die KI sie erstellt hat.
- Die [Absender-Regeln](hilfe:postfach#absender-regeln) erkennen Buchungen von Treatwell, die in diesem Postfach ankommen. Die Terminannahme liest sie. Bei Absender-Regel „automatisch“ trägt sie die Buchung sofort als Termin in den Kalender ein. Siehe [Treatwell-Buchung im Posteingang](hilfe:anfragen-treatwell-buchung).
- Die KI-Terminannahme gehört zur Abo-Stufe „Spa Plus“. In kleineren Stufen ruft das Programm das Postfach nicht ab.

## Im Einzelplatz {#einzelplatz}

Im Einzelplatz läuft AISPA Studio nur auf einem PC, ohne Server. Dort geht die Terminannahme per Mail:

- Der PC holt die Mails selbst aus dem Postfach. Er braucht dafür Internet.
- Das geht nur, solange AISPA Studio läuft. Nach einer Pause holt das Programm die Mails der letzten sieben Tage nach.
- Ältere unverarbeitete Mails bleiben nur im Postfach. Das Mailprogramm zeigt sie.
- Bei einem neuen Postfach ist **Aus diesem Postfach senden** angehakt. Im Einzelplatz gibt es ab Werk keinen gemeinsamen Versand.
- Sendet kein Postfach selbst, bleiben Antworten als Entwurf im Posteingang.
- Ohne [KI](hilfe:ki) stehen Anfragen unter „Prüfen“. Die Rezeption trägt den Termin dann selbst ein.

Diese Wege gehen im Einzelplatz nicht:

- WhatsApp
- SMS
- Anrufe

Die Anbieter brauchen eine Adresse im Internet und erreichen den PC im Spa nicht. Dafür ist der Betrieb mit Server nötig.

Ist eine zentrale Datenbank eingetragen, ist die Terminannahme auf diesem PC aus. Sonst holt jeder verbundene PC dieselben Mails. „Postfach & Nummern“ und der Posteingang fehlen dann.

## Was mit neuen Nachrichten geschieht {#einstufung}

Die KI stuft jede neue Nachricht ein: Anfrage, Spam, Werbung oder auffällig. Treatwell-Mails und Mails mit einer Absender-Regel stuft die KI nicht ein.

- Spam, Werbung und Auffälliges stehen im Posteingang als „Aussortiert“. Die Terminannahme bucht nichts und antwortet nicht. Nichts wird gelöscht.
- **Zurückholen** an einer aussortierten Nachricht lässt die Terminannahme die Nachricht normal bearbeiten.
- Ist die KI nicht erreichbar oder am Limit, steht die Nachricht auf „Wartet auf KI“. Das Programm versucht es von selbst erneut, alle fünf Minuten.
- Nach 48 Stunden ohne KI steht die Nachricht unter „Prüfen“. Unter „Prüfen“ steht auch eine Antwort, die die KI nicht auswerten konnte.
- Jede Anfrage bekommt eine Eingangsbestätigung: „Ihre Anfrage wird bearbeitet. Noch ist nichts gebucht.“ Ein Absender bekommt sie höchstens einmal in 24 Stunden. Sie geht nicht an Spam, Werbung und automatische Mails. Sie geht auch nicht an Nachrichten, die schon gebucht sind oder deren Antwort gleich hinausgeht.
- Die „Meldungen“ im Kalender zeigen wartende Nachrichten mit ihrer Anzahl. Offene Absagen und Wünsche für heute oder morgen stehen dort als „Dringend“.

## Eigenes Postfach {#eigenes-postfach}

Hier stehen die Postfächer, in die Gäste ihre Anfragen schreiben. Ein Beispiel ist eine Adresse wie termine@ beim eigenen Mailanbieter. Das Programm ruft jedes eingeschaltete Postfach in kurzen Abständen ab, standardmäßig alle 30 Sekunden.

Ein Spa kann mehrere Postfächer haben. Die Maske zeigt jedes Postfach als eine Zeile, sortiert nach Bezeichnung:

- Die Zeile nennt Bezeichnung, die ganze Adresse, Art und Standort.
- Die Marke nennt den Stand: „Eingeschaltet“, „Ausgeschaltet“, „Fehler beim Abruf“, „Fehler beim Versand“ oder „Lange keine Mail“.
- **Zuletzt erfolgreich abgerufen** nennt den letzten erfolgreichen Abruf. Darunter steht, ob das Postfach selbst sendet.
- Unter **Heute** stehen die empfangenen und gebuchten Mails. Darunter steht, wie viele davon noch [offen](hilfe:seite-anfragen#liste) sind. Eine gebuchte Mail mit ungesendeter Antwort zählt in beiden Zahlen. **Zeigen** öffnet den Posteingang für dieses Postfach mit allen offenen Nachrichten, auch von früheren Tagen. Den Filter „Postfach: …“ entfernt das Kreuz daneben.
- Bei einem Fehler oder bei langer Stille steht unter der Zeile der ganze Satz dazu. Daneben steht **Bearbeiten**.
- Scheitert der Schalter oder **Postfach prüfen**, steht die Meldung unter den Knöpfen.
- „Lange keine Mail“ erscheint, wenn länger als gewohnt nichts ankommt: mindestens drei Tage und mehr als das Dreifache des größten üblichen Abstands.
- Die Marke „Bucht noch nicht automatisch“ verschwindet, sobald eine [Testmail](hilfe:postfach#testmail) angekommen ist. Bei ausgeschaltetem oder gestörtem Abruf steht sie nicht da.

Über der Liste stehen die Summen von heute und der Link **Posteingang öffnen**. **Bearbeiten** öffnet die Seitenleiste mit dem Formular. **Postfach hinzufügen** öffnet sie leer. In der Seitenleiste stellt **Breit anzeigen** das Formular in zwei Spalten dar. Bei ungespeicherten Änderungen fragt das Programm vor dem Schließen oder Wechseln nach.

Fehler und lange Stille stehen für Inhaber und Manager auch im Kalender unter „Meldungen“. **Postfach öffnen** führt von dort zum Postfach. „Wird nicht abgerufen“ meldet das Programm erst nach zwei Fehlschlägen hintereinander und zehn Minuten ohne Abruf. Eine abgelehnte Anmeldung meldet es sofort. Das Programm meldet auch, wenn der Server ein Postfach zehn Minuten nicht abruft. Bei einem gesperrten Spa ruht der Abruf, die Mails bleiben ungelesen im Postfach.

- Verarbeitete Mails bleiben im Postfach. Das Programm markiert sie nicht als gelesen.
- Stattdessen bekommen verarbeitete Mails eine Markierung: bei IMAP das Schlagwort „$AispaVerarbeitet“, bei Microsoft 365 die Kategorie „AISPA verarbeitet“. So sieht das Team im Mailprogramm weiter, was neu ist.
- Kennt ein IMAP-Server keine eigenen Schlagwörter, markiert das Programm verarbeitete Mails als gelesen.
- Das Programm liest Mails der letzten sieben Tage, die noch nicht verarbeitet sind.
- Mails, die vor dem Anlegen des Postfachs angekommen sind, stehen unter „Prüfen“. Sie werden nicht bearbeitet und nicht bestätigt.
- Bei Microsoft 365 liest das Programm sehr volle Ordner in mehreren Abrufen. Neue Mails kommen dann etwas später an.
- Ist ein Ordner bei Microsoft 365 zu voll, zeigt das Postfach einen Hinweis. Ältere Mails gehören dann in einen anderen Ordner.
- Eine nicht lesbare Mail steht mit Absender und Betreff unter „Prüfen“. Den Inhalt zeigt dann das Mailprogramm.
- Nach dem Speichern setzt das Programm den Fehler zurück und prüft beim nächsten Abruf neu.

### Bezeichnung {#bezeichnung}

Hier steht der Name des Postfachs in der Liste, zum Beispiel „Empfang“. Das Feld ist ein Pflichtfeld, höchstens 80 Zeichen. Jede Bezeichnung gibt es nur einmal.

### Standort {#standort}

Anfragen aus diesem Postfach gelten für diesen Standort, wenn die Nachricht keinen nennt. Standard ist „Alle Standorte“.

### Abrufen und senden ein- und ausschalten {#abrufen}

Der Schalter **Abrufen und senden** in der Zeile schaltet Abruf und Versand dieses Postfachs ein oder aus. Er wirkt sofort, ohne „Speichern“. Bei einem neuen Postfach ist der Abruf eingeschaltet. Ist der Abruf ausgeschaltet, bleiben alle Angaben gespeichert. Das Programm liest dann nichts und sendet nichts aus diesem Postfach. **Postfach prüfen** und **Testmail senden** gehen trotzdem.

### Art {#art}

**Anbieter** füllt Server, Port und Verschlüsselung aus, zum Beispiel für GMX oder Gmail. Bei manchen Anbietern steht darunter ein Hinweis, zum Beispiel zum App-Passwort. „Eigener Server“ ändert nichts. Beim Öffnen erkennt die Maske den Anbieter am Server. Bei Microsoft 365 fehlt das Feld.

Hier steht, wie das Programm auf das Postfach zugreift:

- **IMAP**: das übliche Verfahren, mit dem ein Programm Mails aus einem Postfach liest. Es passt für die meisten Mailanbieter. Dazu gehören Server, Port, Verschlüsselung, Benutzername, Ordner und Passwort. Das ist der Standard.
- **Microsoft 365**: für Postfächer in Microsoft 365 (Exchange Online). Dazu gehören Verzeichnis-ID, Anwendungs-ID und Client-Geheimnis einer App.
- Bei Microsoft 365 ist die App in Microsoft Entra für das Spa angelegt. Die App braucht die Anwendungsberechtigung `Mail.ReadWrite`. Für das Senden aus dem Postfach braucht sie zusätzlich `Mail.Send`.
- Am besten beschränkt die IT des Spas die App auf dieses eine Postfach.
- Die Schritte für die IT-Betreuung stehen unter [Microsoft-365-Postfach einrichten](hilfe:stammdaten-postfach-microsoft-365).

Wer die Art wechselt, muss das Passwort oder Client-Geheimnis neu eingeben.

### Adresse des Postfachs {#adresse}

Hier steht die Mailadresse des Postfachs, zum Beispiel termine@ und die Domain des Spas. Das Feld ist ein Pflichtfeld und braucht eine gültige Mailadresse. Jede Adresse gibt es nur einmal. Bei Microsoft 365 liest das Programm zugleich aus diesem Postfach.

Sendet kein Postfach selbst, steht eine Postfach-Adresse als Antwortadresse in der Mail. So kommen Antworten der Gäste beim Spa an. Welche Adresse das ist, steht unter [Antworten und Erinnerungen](hilfe:postfach#antworten-und-erinnerungen).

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

Nur bei IMAP, unter „Weitere Angaben“. Der Bereich ist offen, wenn dort etwas Abweichendes steht. Hier steht der Ordner, aus dem das Programm Anfragen liest. Leer heißt „INBOX“, also der normale Posteingang. Ein anderer Ordner ist sinnvoll, wenn eine Regel im Mailprogramm Anfragen dorthin verschiebt.

### Verzeichnis-ID (Tenant) {#verzeichnis-id}

Nur bei Microsoft 365. Hier steht die Verzeichnis-ID (Tenant-ID) des Microsoft-365-Kontos des Spas. Das Feld ist ein Pflichtfeld. Die ID steht in Microsoft Entra in der Übersicht der App.

### Anwendungs-ID (Client) {#anwendungs-id}

Nur bei Microsoft 365. Hier steht die Anwendungs-ID (Client-ID) der App in Microsoft Entra. Das Feld ist ein Pflichtfeld.

### Passwort oder Client-Geheimnis {#passwort}

Hier steht bei IMAP das Passwort des Postfachs. Bei manchen Anbietern ist das ein eigenes App-Passwort. Bei Microsoft 365 steht hier das Client-Geheimnis der App.

- Das Programm speichert den Wert und zeigt ihn nie wieder an. Beim Tippen erscheinen nur Punkte.
- Der Wert liegt verschlüsselt in der Datenbank.
- Ist schon ein Passwort oder Client-Geheimnis gespeichert, steht unter dem Feld „Leer behält den Wert.“ Eine neue Eingabe ersetzt den Wert.
- Beim ersten Einrichten und nach einem Wechsel der Art ist das Feld Pflicht.

### Ordner für Verarbeitetes {#ordner-verarbeitet}

Unter „Weitere Angaben“. Hier steht ein Ordner, in den das Programm verarbeitete Mails verschiebt. Leer heißt: Die Mails bleiben, wo sie sind.

### Speichern und Entfernen {#knoepfe}

- **Speichern**: übernimmt die Angaben des Postfachs, in der Windows-App auch mit Strg+S. Das Programm liest ab dem nächsten Abruf.
- **Verwerfen** setzt die Felder auf den gespeicherten Stand zurück.
- **Entfernen**: löscht das Postfach samt Passwort, nach einer Rückfrage. Bei einem eingeschalteten Postfach bietet die Rückfrage auch **Stattdessen ausschalten** an. Schon eingegangene Anfragen bleiben im Posteingang. Welchen Weg Mails danach nehmen, steht unter [Antworten und Erinnerungen](hilfe:postfach#antworten-und-erinnerungen).

### Postfach prüfen {#pruefen}

**Postfach prüfen** ruft das gespeicherte Postfach sofort ab. Die Seitenleiste zeigt danach jeden Schritt: „Server“, „Anmeldung“, „Ordner“, „Versand“ und „Absenderprüfung“. Jeder Schritt ist in Ordnung, fehlgeschlagen mit einem Satz zur Ursache oder übersprungen. Die „Absenderprüfung“ steht bis zur ersten Testmail auf „offen“; das ist kein Fehler. Das Ergebnis erscheint von selbst. Kommt in 60 Sekunden keines, sagt eine Meldung das.

### Testmail senden {#testmail}

**Testmail senden** schickt eine Mail an das Postfach. Die Seitenleiste zeigt, wann sie gesendet wurde und wann sie angekommen ist. An der Testmail erkennt das Programm, welcher Server die Absender prüft. Danach steht unter „Erkennung“ der Satz „Absender werden geprüft“. Der Server wird einmal gemerkt, wenn die Testmail innerhalb einer Stunde ankommt. Nach einem Wechsel von Art, Server, Adresse oder Benutzer ist eine neue Testmail nötig.

Bis eine Testmail angekommen ist, bucht das Postfach nichts automatisch. Buchungen der Portale gehen dann auf „Prüfen“. Bestätigt der Anbieter keine Absender, bleibt das automatische Buchen aus.

## Erkennung {#erkennung}

**Portal-Mails erkennen** legt je Postfach fest, wer die Mails der Buchungsportale liest:

- **Regeln und KI: KI liest mit**: Die KI liest, das Programm prüft das Ergebnis gegen die Muster. Ohne KI lesen die Muster allein. Das ist der Standard.
- **Nur Regeln: ohne KI**: Das Programm liest nach festen Mustern. Die KI sieht die Mail nicht.
- **Aus: an die Rezeption**: Das Programm liest keine Portal-Mails. Die Rezeption übernimmt die Buchung selbst.

**Modell** erscheint nur bei „Regeln und KI“:

- **Vorgabe**: das Modell, das für die ganze Anlage eingerichtet ist.
- **Claude**: nur Claude.
- **Lokal**: nur das lokale Modell.

Fehlt das gewählte Modell, lesen die Muster.

## Antworten und Erinnerungen {#antworten-und-erinnerungen}

Hier steht, über welchen Weg Mails des Spas an Gäste gehen: Antworten der Terminannahme, Terminerinnerungen und Wiederbuchungs-Hinweise.

Bei mehreren Postfächern wählt das Programm den Weg so:

- Eine Antwort geht aus dem Postfach, in dem die Anfrage ankam. Dafür muss dieses Postfach selbst senden.
- Sonst nimmt das Programm das erste Postfach nach Bezeichnung, das selbst sendet. Das gilt auch für Erinnerungen und Wiederbuchungs-Hinweise.
- Sendet kein Postfach selbst, geht die Mail über den gemeinsamen Versand von AISPA Studio. Der Absender trägt den Namen des Spas.
- Beim gemeinsamen Versand ist die Antwortadresse das Postfach der Anfrage. Ohne Anfrage ist es das erste eingeschaltete Postfach nach Bezeichnung.

Ausgeschaltete Postfächer senden nie und sind nie Antwortadresse.

### Aus diesem Postfach senden {#aus-postfach-senden}

Ist das Häkchen gesetzt, gehen die Mails direkt aus dem Postfach des Spas. Der Absender ist dann die Adresse des Postfachs. Standard ist ausgeschaltet.

- Bei IMAP sendet das Programm über den SMTP-Server des Mailanbieters. Es nimmt denselben Benutzernamen und dasselbe Passwort wie beim Abruf.
- Bei Microsoft 365 braucht die App zusätzlich die Berechtigung `Mail.Send`. Gesendete Mails liegen dann im Postfach unter „Gesendete Elemente“.
- Klappt der Versand nicht, zeigt die Zeile „Fehler beim Versand“ und darunter den Satz dazu. Das Programm versucht es erneut.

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

## WhatsApp {#whatsapp}

WhatsApp geht nur mit Server, [nicht im Einzelplatz](hilfe:postfach#einzelplatz).

Hier verbindet das Spa eigene WhatsApp-Nummern. Ein Spa kann mehrere Nummern verbinden, je Standort eine oder mehrere. Als Anbieter gehen Meta (WhatsApp Cloud API) und Twilio. Die Schritte stehen unter [WhatsApp verbinden](hilfe:stammdaten-whatsapp-verbinden). Die Marke „Vorschau“ heißt: noch nicht mit echten Konten erprobt.

- Nachrichten an eine verbundene Nummer landen im „Posteingang“ dieses Spas.
- Die Antwort geht von der Nummer, an die der Gast geschrieben hat.
- Mehrere Nummern derselben Meta-App dürfen eine gemeinsame Webhook-Adresse nutzen, wenn sie zum selben Spa gehören. Eine Nachricht an eine nicht verbundene Nummer steht unter „Prüfen“, ohne Antwort.
- Terminerinnerungen gehen von der Verbindung am Standort des Termins. Gibt es dort keine, gehen sie von der ältesten eingeschalteten.
- Bilder, Sprachnachrichten und Dateien übernimmt das Programm nicht. Die Nachricht trägt den Hinweis „Anhang nicht übernommen“.
- Kommt eine Datei ohne Begleittext, steht die Nachricht unter „Prüfen“.
- Eine Antwort per Schaltfläche kommt als Text an.

Jede Verbindung steht als eigene Karte da: Nummer, Bezeichnung, Standort und Anbieter. Daneben stehen die Marke, die letzte empfangene Nachricht und der Stand der Prüfung. **Bearbeiten** öffnet die Seitenleiste. Ohne Verbindung steht hier nur **WhatsApp verbinden**.

- **Beantworten** legt fest, ob die Terminannahme auf dieser Nummer arbeitet. Der Schalter wirkt sofort, ohne „Speichern“. Bei einer neuen Verbindung ist er eingeschaltet.
- Ausgeschaltet nimmt die Verbindung Nachrichten weiter an. Sie stehen im Posteingang unter „Prüfen“. Die KI liest sie nicht, und über die Verbindung geht nichts hinaus.
- **Prüfen** meldet sich mit den gespeicherten Zugangsdaten beim Anbieter an. Das Ergebnis erscheint von selbst.
- Bei Meta vergleicht die Prüfung auch die Nummer mit der Phone-Number-ID.
- Bei Twilio bestätigt die Prüfung nur das Konto, nicht die Nummer.
- Ohne Prüfung steht „Noch nicht geprüft.“ da. Nach dem Speichern ist eine neue Prüfung nötig.
- **Speichern** übernimmt die Angaben, in der Windows-App auch mit Strg+S. **Verwerfen** stellt den gespeicherten Stand wieder her.
- **Entfernen** löscht die Verbindung samt Zugangsdaten, nach einer Rückfrage. Eingegangene Nachrichten bleiben im Posteingang.

### Wenn nichts ankommt {#whatsapp-stoerung}

Die Marke an der Karte fasst den Stand zusammen:

- **Eingeschaltet**: Eine Nachricht kam an, und kein Fehler steht an.
- **Noch keine Nachricht**: Bisher kam über diese Nummer nichts an.
- **Fehler**: Prüfung oder Versand scheiterte, oder eine Nachricht wurde abgewiesen.
- **Ausgeschaltet**: Der Schalter **Beantworten** ist aus.

Darunter steht **Letzte Nachricht empfangen** mit Datum und Uhrzeit. Rote Leisten nennen den Fehler. Bei Versand und Abweisung steht der Zeitpunkt dabei. Derselbe Stand steht oben in der Seitenleiste, mit **Prüfen**. Die Fehlersätze und ihr Weg stehen unter [Wenn nichts ankommt](hilfe:stammdaten-whatsapp-verbinden#nichts-kommt-an).

Der Hinweis auf eine abgewiesene Nachricht verschwindet, sobald später eine ankommt. Eine gestörte Verbindung steht auch in den „Meldungen“ im Kalender. Ohne das Recht zum Verwalten steht dort nur ein Satz.

### Bezeichnung, Standort, Anbieter und Nummer {#whatsapp-verbindung}

- **Bezeichnung**: Name der Verbindung, zum Beispiel „Empfang“. Pflichtfeld, höchstens 80 Zeichen.
- **Standort**: Anfragen über diese Nummer gelten für diesen Standort, wenn sie keinen nennen. Standard ist „Alle Standorte“.
- **Anbieter**: „Meta (WhatsApp Cloud API)“ oder „Twilio“. Nach einem Wechsel sind die Zugangsdaten neu einzugeben.
- **Nummer**: die WhatsApp-Nummer mit Landesvorwahl, zum Beispiel +43 660 1234567. Jede Nummer gibt es nur einmal.

### Zugang beim Anbieter {#whatsapp-zugang}

- **Phone-Number-ID** (nur Meta): Kennung der Nummer bei Meta.
- **Zugangstoken** (nur Meta): Schlüssel, mit dem das Programm sendet. Ein dauerhaftes Token verwenden, ein vorläufiges läuft ab.
- **App-Geheimnis** (nur Meta): Damit erkennt das Programm, dass eine Nachricht wirklich von Meta kommt.
- **Account SID** (nur Twilio): Kennung des Kontos bei Twilio.
- **Auth-Token** (nur Twilio): Schlüssel des Kontos bei Twilio.

Das Programm speichert Token und Geheimnisse verschlüsselt und zeigt sie nie wieder an. Leer („Unverändert lassen“) behält den gespeicherten Wert.

### Beim Anbieter eintragen {#whatsapp-webhook}

Nach dem ersten Speichern zeigt die Seitenleiste, was beim Anbieter einzutragen ist. **Kopieren** legt den Wert in die Zwischenablage.

- **Webhook-Adresse**: Dorthin schickt der Anbieter die Nachrichten. Ohne öffentliche Adresse des Servers steht stattdessen ein Hinweis.
- **Prüfschlüssel** (nur Meta): Damit bestätigt Meta die Adresse.

Nach einem Wechsel des Anbieters gilt eine neue Webhook-Adresse.

## Absender-Regeln {#absender-regeln}

Die Regeln legen fest, welche Absender Buchungsplattformen sind und was mit deren Mails geschieht. Jedes Spa hat die Regeln für sich. Für Treatwell sind die Domains `treatwell.de`, `treatwell.at`, `treatwell.ch`, `treatwell.com` und `treatwell.co.uk` vorbelegt, jeweils mit „Buchung automatisch übernehmen“. Damit gelten die Regeln auch für `partner.treatwell.com` und andere Unterdomains. Was das Spa ändert oder löscht, bleibt so. Die Vorbelegung kommt nicht wieder.

Mails von Absendern ohne Regel bearbeitet die Terminannahme wie jede Anfrage. Zwei Ausnahmen gehen ohne Buchung und ohne Antwort auf „Prüfen“:

- Mails von Treatwell ohne Regel.
- Mails, die nach der Buchung eines Portals aussehen, mit einer Buchungsnummer.

Legt das Spa danach eine Regel an, liest **Erneut lesen** im Posteingang die Mail noch einmal. War die Mail doch eine Anfrage eines Gastes, hilft **Als Anfrage bearbeiten**.

Die vorbelegten Treatwell-Regeln gehen einem eigenen, weiteren Muster vor. Wer Treatwell-Buchungen nur vormerken will, ändert deshalb die Verarbeitung dieser Regeln.

### Adresse oder Domain {#absender-muster}

- Eine genaue Mailadresse wie `buchungen@plattform.example` gilt nur für diese Adresse.
- Eine Domain wie `plattform.example` gilt für alle Adressen dieser Domain und ihrer Unterdomains. Die Domain gilt nicht für ähnliche Namen wie `plattform.example.betrug.net`.
- Groß- und Kleinschreibung sind egal.
- Ein `*` steht für beliebige Zeichen, zum Beispiel `buchung*@plattform.example`. In der Domain reicht ein `*` nie über einen Punkt. Ein `*.` am Anfang steht für beliebige Unterdomains. Ein `*` am Ende steht für eine Endung wie `de` oder `co.uk`. Eine Endung allein ist keine Domain. Muster wie `info@*.eu` oder `co.at` sind ungültig.
- Bei Anbietern wie gmail.com, web.de, gmx, outlook oder yahoo (mit jeder Länderendung) gilt nur die genaue Adresse.
- Passen mehrere Regeln, gilt die genauere. Die genaue Adresse gilt vor der Domain, die längere Domain vor der kürzeren.
- Das Feld ist ein Pflichtfeld. Es gibt jedes Muster nur einmal.

### Plattform {#absender-plattform}

- **Treatwell**: Die App liest die Mail als Treatwell-Buchung: Neubuchung, Änderung oder Absage. Das Format von Treatwell ist nicht öffentlich. Die App liest die Mail mit der KI und ersatzweise nach festen Regeln.
- **Andere Plattform**: Die App liest die Mail als Buchung eines Buchungsportals, mit Buchungsnummer. Die App antwortet nie an die Plattform. Es gibt keinen Antwortentwurf.

### Verarbeitung {#absender-verarbeitung}

Steht in der Domain ein `*`, ist automatisches Übernehmen nicht möglich. Wählbar sind dann Vormerken, Vorschlag und „Nicht bearbeiten“. Ein `*` nur vor dem `@` ist davon nicht betroffen.

- **Buchung automatisch übernehmen**: Eine gültige Treatwell-Buchung kommt sofort in den Kalender. Das gilt nur, wenn das Postfach den Absender bestätigt hat (SPF/DKIM). Sonst bleibt die Buchung als Vorschlag im Posteingang mit dem Hinweis „Absender nicht bestätigt“.
- Das gilt für Treatwell und für andere Buchungsportale. Eingetragen wird nur eine eindeutig gelesene Buchung zu einer freien Zeit.
- **Im Kalender vormerken**: nur bei einem Buchungsportal wählbar. Die Buchung steht als Vormerkung im Kalender und blockiert die Zeit. **Freigeben** nimmt sie wieder heraus. An das Portal geht dabei nichts. Die Absage geschieht dort von Hand. Auch hier muss das Postfach den Absender bestätigt haben.
- **Als Vorschlag in den Posteingang**: Das Programm trägt nichts selbst ein. Die Nachricht steht unter „Prüfen“. Die gewünschte Zeit liegt unter **Freie Zeiten** als Knopf bereit.
- Bei **Als Vorschlag in den Posteingang** trägt ein Klick auf diese Zeit den Termin ein. Eine Absage des Portals meldet das Programm nur. Das Stornieren geschieht von Hand.
- **Nicht bearbeiten**: Die Mail bleibt im Posteingang sichtbar. Sie hat den Stand „Erledigt“ mit einem Hinweis auf die Regel. Die KI bearbeitet die Mail nicht. Es gibt keinen Antwortentwurf.
- **Nicht bearbeiten** ist gut für Newsletter und Rechnungsmails der Plattform.

### Aktiv {#absender-aktiv}

Eine Regel mit ausgeschaltetem Häkchen gilt nicht, bleibt aber gespeichert.

### Notiz {#absender-notiz}

Hier steht freier Text für das Team, bis 200 Zeichen, zum Beispiel „Newsletter“. Der Text erscheint im Hinweis zur Mail.

### Hinzufügen, ändern und löschen {#absender-aendern}

Änderungen an Plattform, Verarbeitung, Aktiv und Notiz gelten sofort, auch ohne „Speichern“. Das Programm speichert die Notiz beim Verlassen des Feldes. Das Formular **Regel hinzufügen** steht über der Liste und legt eine neue Regel an. **Löschen** entfernt die Regel nach einer Rückfrage. Schon eingegangene Mails ändern sich dadurch nicht.

## Nummern {#nummern}

SMS und Anrufe gehen nur mit Server, [nicht im Einzelplatz](hilfe:postfach#einzelplatz).

Die Liste zeigt die Nummern, die der Betreiber dem Spa zugeordnet hat, zum Beispiel „SMS: +43…“. Sind keine eingetragen, kommen SMS und Anrufe über die gemeinsame Nummer. Eigene WhatsApp-Nummern verbindet das Spa selbst unter [WhatsApp](hilfe:postfach#whatsapp).

- Der Betreiber von AISPA Studio richtet SMS- und Telefonnummern ein. Die Nummern liegen in seinem Konto beim Telefonanbieter. Das Spa kann sie hier nur ansehen.
- Jede Nummer gehört genau einem Spa. Nachrichten und Anrufe an diese Nummer landen im Posteingang dieses Spas.
- Antworten an Gäste und Terminerinnerungen per SMS oder WhatsApp gehen von dieser Nummer. So landet auch eine Antwort des Gastes wieder beim richtigen Spa.
- Eine eigene Nummer gibt es nur mit der Abo-Stufe „Spa Plus“.
