---
art: einstellung
bereich: Stammdaten
oberflaeche: verwaltung
rollen: inhaber, manager
seite: verwaltung
betrieb: server
---
# Erinnerungen

Die Erinnerungen regeln zwei Arten von Nachrichten: die Terminerinnerung vor einem gebuchten Termin und den Wiederbuchungs-Hinweis nach einem Besuch. Die Einstellungen stehen in der Windows-App unter „Verwaltung“ › „Kontakt“ › „Erinnerungen“.

Ein Wiederbuchungs-Hinweis ist eine Werbe-Mail einige Wochen nach der letzten Behandlung. Die Mail lädt den Gast zum erneuten Buchen ein. Der Hinweis braucht die Einwilligung des Gastes. Im Terminfenster des Kalenders heißen die beiden Karten „Terminerinnerungen“ und „Wiederbuchungs-Hinweis“. Beide Einstellungen gelten für alle Standorte des Spas. Sehen und ändern darf die Einstellungen nur, wer die Firmendaten pflegen darf (Inhaber und Manager).

![Erinnerungen in der Windows-App](images/app/verwaltung-erinnerungen.png)

## Terminerinnerungen {#terminerinnerungen}

Gäste bekommen vor einem gebuchten Termin eine Nachricht. Die Nachricht nennt Behandlung, Datum und Uhrzeit und Standort. Die Nachricht enthält einen Link, über den Gäste zusagen („Ich komme“) oder absagen können. Hat die Behandlung einen Hinweis für Gäste, steht er in der Mail. Eine Terminerinnerung ist keine Werbung und braucht keine Einwilligung des Gastes.

- Der Text ist fest vorgegeben. Die KI schreibt ihn nicht.
- Der Text kommt auf Deutsch, Englisch, Französisch oder Italienisch. Er kommt in der Sprache, in der der Gast online gebucht hat. Sonst kommt er in der Sprache aus den Kundendaten.
- Ist keine Sprache bekannt, kommt der Text auf Deutsch. Das gilt für alle Nachrichten an Gäste, auch im Kundenbereich.
- Erinnerungen gehen nur an Termine mit dem Status „gebucht“. Ein stornierter Termin bekommt keine Erinnerung mehr. Ein verschobener Termin bekommt die Erinnerung für den neuen Beginn.
- Mehrere Termine eines Gastes am selben Tag und Standort bekommen je Stufe eine gemeinsame Nachricht. Es geht keine Nachricht je Termin hinaus. Die Nachricht kommt, wenn der erste Termin fällig ist.
- Die gemeinsame Nachricht nennt alle Termine mit Uhrzeit. In der Mail hat jeder Termin seinen eigenen Link. Die SMS führt zum ersten Termin.
- Bei den späteren Terminen steht im Kalender „Zusammen mit dem Termin um … Uhr erinnert.“
- Ein Gast bekommt zu den Terminen eines Tages höchstens 2 Erinnerungen. Das gilt über beide Stufen und alle Standorte. Eine weitere entfällt.
- Beim Termin steht dann „Höchstens 2 Erinnerungen je Gast und Tag.“ Der Wert ist fest. Einstellbar ist er noch nicht.
- Das Programm sucht etwa alle fünf Minuten nach fälligen Erinnerungen. Eine Erinnerung kommt also nicht auf die Minute genau.
- Beim Termin im Kalender steht, ob, wann und über welchen Kanal eine Erinnerung ging.
- Die Zusage des Gastes steht am Termin im Kalender: „✓ zugesagt“. In der Infokarte steht sie mit Datum und Uhrzeit. Die Infokarte erscheint, wenn die Maus auf dem Termin steht.
- Der Tagesüberblick zählt, wer noch nicht zugesagt hat. Mehr dazu unter [Termin finden](hilfe:kalender-termin-finden#unbestaetigt).
- Ein auf eine andere Zeit verschobener Termin verliert die Zusage. Die nächste Erinnerung fragt wieder.
- Terminerinnerungen gehören zur Abo-Stufe „Start“ und allen höheren Stufen.

### Erinnerungen verschicken {#verschicken}

Die Einstellung schaltet die Terminerinnerungen für das ganze Spa ein oder aus. Standard ist eingeschaltet. Ist sie ausgeschaltet, geht keine Erinnerung mehr hinaus, auch nicht für schon gebuchte Termine.

### Erste Erinnerung (Stunden) {#erste-erinnerung}

So viele Stunden vor Beginn des Termins geht die erste Erinnerung. Erlaubt sind ganze Zahlen von 0 bis 168 (eine Woche). 0 schaltet die erste Erinnerung ab. Standard sind 48 Stunden.

### Zweite Erinnerung (Stunden) {#zweite-erinnerung}

So viele Stunden vor Beginn geht die zweite Erinnerung. Erlaubt sind 0 bis 168. 0 schaltet die zweite Erinnerung ab. Standard sind 2 Stunden.

- Sind beide Erinnerungen eingeschaltet, muss die zweite näher am Termin liegen als die erste (also weniger Stunden haben). Sonst ist Speichern nicht möglich.
- Ein Gast bekommt nie beide auf einmal. Wer kurzfristig bucht, bekommt nur die Erinnerung, die zu diesem Zeitpunkt noch passt.
- Beispiel: Bei 48 und 2 Stunden bucht ein Gast 30 Stunden vorher. Er bekommt nur die Erinnerung 2 Stunden vorher.

### Kanal {#kanal}

Der Kanal ist der Weg, über den die Erinnerung bevorzugt geht. Standard ist „Mail“.

- **Mail**: an die Mailadresse in der Kundenkartei.
- **SMS**: an die Telefonnummer in der Kundenkartei. Die Nachricht geht von der eigenen SMS-Nummer des Spas, wenn es eine hat. Sonst geht sie von der gemeinsamen Nummer. Mehr dazu unter „Postfach & Nummern“.
- **WhatsApp (freigegebene Vorlage)**: an die Telefonnummer per WhatsApp. WhatsApp erlaubt solche Nachrichten nur mit einer Vorlage. Die Vorlage braucht vorher die Freigabe beim Anbieter.

Fehlt beim Gast die Angabe für den gewählten Kanal, nimmt das Programm einen anderen:

- Bei WhatsApp ohne Vorlage oder ohne WhatsApp-Anschluss geht die Erinnerung per SMS.
- Ohne SMS-Anschluss oder Telefonnummer geht die Erinnerung per Mail.
- Bei Mail ohne Mailadresse geht die Erinnerung per SMS, wenn es eine Nummer gibt.
- Ist kein Mailversand eingerichtet, geht die Erinnerung per SMS, wenn es eine Nummer gibt.
- Ohne Mailversand und ohne SMS steht die Erinnerung als fehlgeschlagen da. Der Grund steht beim Termin.
- Hat der Gast weder Mailadresse noch Telefonnummer, entfällt die Erinnerung. Beim Termin steht dann „Keine Mailadresse und keine Telefonnummer“.

Mails gehen aus dem eigenen Postfach des Spas, wenn dort „Aus diesem Postfach senden“ eingeschaltet ist. Sonst gehen Mails über den gemeinsamen Versand mit dem Namen des Spas als Absender.

### WhatsApp-Vorlage {#whatsapp-vorlage}

Das Feld erscheint nur beim Kanal WhatsApp und ist dann Pflicht. Hier steht die Kennung der freigegebenen Vorlage, höchstens 200 Zeichen:

- Bei WhatsApp über Meta: der Name der Vorlage, wie er bei Meta angelegt ist.
- Bei WhatsApp über Twilio: die Content-SID der Vorlage (beginnt mit „HX“).

Die Vorlage legt das Spa oder der Betreiber beim Anbieter an. Das Programm füllt diese Platzhalter:

1. `{{1}}` Vorname des Gastes
2. `{{2}}` Behandlung
3. `{{3}}` Datum und Uhrzeit
4. `{{4}}` Standort
5. `{{5}}` Link zum Termin (ansehen oder absagen)

### Sprache der Vorlage {#vorlagensprache}

Hier steht die Sprache, in der die Vorlage beim Anbieter angelegt ist, genau so geschrieben. Beispiele: `de` oder `de_AT`. Das Feld ist Pflicht und hat höchstens 16 Zeichen. Standard ist `de`.

## Wiederbuchungs-Hinweise {#naechste-behandlung}

Nach einer abgeschlossenen Behandlung bekommt der Gast einen Wiederbuchungs-Hinweis. Das ist eine Mail mit einem Link zum Buchen. Die Mail geht hinaus, wenn der eingestellte Abstand vorbei ist. Der Gast darf noch keinen neuen Termin gebucht haben. Der Wiederbuchungs-Hinweis ist Werbung. Deshalb gilt:

- Einen Hinweis bekommen nur Gäste, die ihre Einwilligung per Mail bestätigt haben (Double-Opt-in).
- Das Team schickt die Anfrage im Kalender beim Termin des Gastes. Dazu dient „Einwilligung anfragen“ auf der Karte „Wiederbuchungs-Hinweis“. Dort wählt das Team auch die Sprache der Mail.
- Der Gast bestätigt die Einwilligung über den Link in der Mail mit der Anfrage. Erst danach gehen Hinweise.
- Jeder Hinweis enthält einen Link zum Abmelden. Sagt der Gast am Empfang, er möchte keine Hinweise mehr, klickt das Team auf „Widerrufen“. „Widerrufen“ steht an derselben Stelle beim Termin.
- Beim Online-Buchen kann der Gast die Erinnerung selbst ankreuzen. Das Häkchen ist freiwillig, nicht vorausgewählt und erscheint nur, wenn die Wiederbuchungs-Hinweise eingeschaltet sind. Auch dann gilt die Einwilligung erst nach der Bestätigung. Der Gast bestätigt über den Link in der Mail.
- Bei einer neuen Mailadresse des Gastes gilt die alte Einwilligung nicht mehr.
- Wiederbuchungs-Hinweise gehören zur Abo-Stufe „Spa“ und höher.

So entsteht ein Hinweis:

- Maßgeblich ist die letzte abgeschlossene Behandlung des Gastes. Ist der eingestellte Abstand seit ihrem Ende vorbei, ist der Hinweis fällig.
- Kein Hinweis, wenn der Gast schon einen künftigen Termin gebucht hat.
- Kein Hinweis, wenn nach diesem Termin schon ein Hinweis ging.
- Kein Hinweis, wenn der Gast in den letzten 30 Tagen schon einen Hinweis bekommen hat.
- Höchstens ein Hinweis je Gast auf einmal.
- Ist ein Hinweis länger als 14 Tage überfällig, holt das Programm ihn nicht mehr nach. Das passiert zum Beispiel, wenn die Funktion ausgeschaltet war.
- Das Programm sucht etwa einmal pro Stunde nach fälligen Hinweisen.

Der persönliche Teil der Mail hat zwei bis drei Sätze. Die KI schreibt ihn aus Vorname, Behandlung und Name des Spas. Die KI nennt keine Preise, Rabatte, Angebote, Daten oder Zahlen. Enthält der Text der KI trotzdem Zahlen, Links oder Preiszeichen, gilt ein fester Text. Das Gleiche gilt, wenn kein brauchbarer Text kommt. Mails mit Text der KI tragen den Hinweis „Dieser Text wurde mit KI verfasst.“ Die Mail kommt in der Sprache, in der der Gast eingewilligt hat. Der Link zum Buchen öffnet die Online-Buchung beim selben Standort und derselben Behandlung.

### Wiederbuchungs-Hinweise verschicken {#naechste-behandlung-verschicken}

Die Einstellung schaltet diese Hinweise für das ganze Spa ein oder aus. Standard ist ausgeschaltet. Ohne Standardabstand und ohne eine Ausnahme mit Tagen geht trotzdem nichts hinaus.

### Hinweis nach … Tagen ohne neuen Termin {#abstand-standard}

Der Standardabstand: Die Zahl sagt, wie viele Tage nach dem Ende einer Behandlung der Hinweis geht. Das gilt, wenn es für die Behandlung keine Ausnahme gibt. Erlaubt sind 7 bis 730 Tage. Leer heißt: Es gibt keinen Standard. Dann bekommen nur die Behandlungen und Kategorien einen Hinweis, die unter „Ausnahmen“ Tage haben. Standard ist leer.

### Ausnahmen {#abstand-ausnahmen}

Die Liste enthält Behandlungen und Kategorien, die einen anderen Abstand brauchen als der Standard. Beispiel: „Kategorie Gesicht: 35 Tage“. Mit „+ Ausnahme“ eine Kategorie oder eine einzelne Behandlung auswählen. Die Auswahl zeigt nur, wofür es noch keine Ausnahme gibt. Mit dem Kreuz in der Zeile fällt die Ausnahme weg. Dann gilt wieder der Standard.

- Die Tage dürfen von 7 bis 730 reichen.
- Leer heißt für diese Zeile **kein Hinweis**. Eine neue Ausnahme beginnt so. Die Zeile sagt es neben dem Feld.
- Eine Ausnahme für eine Behandlung geht vor der Ausnahme ihrer Kategorie. Die Ausnahme der Kategorie geht vor dem Standard.
- Das Programm rechnet beim Suchen nach fälligen Hinweisen, welcher Abstand für eine Behandlung gilt. Die Seite zeigt nur, was eingestellt ist.

„Speichern“ speichert die ganze Seite. Dieselbe Wirkung hat Strg+S.

### Versandprotokoll {#versandprotokoll}

![Versandprotokoll als Seitenleiste neben den Erinnerungen](images/app/verwaltung-versandprotokoll.png)

Unter jeder Karte steht eine Zeile mit den Zahlen der letzten 30 Tage („34 verschickt, 0 fehlgeschlagen“). „Versandprotokoll“ daneben öffnet die Seitenleiste. Die Seitenleiste zeigt alle verschickten Nachrichten, Terminerinnerungen und Wiederbuchungs-Hinweise in einer Liste, die neuesten zuerst. Zu jedem Eintrag steht: wann, an wen, was und mit welchem Ergebnis. Die Leiste zeigt, was zu der Karte gehört, neben der „Versandprotokoll“ steht. „Alle“, „Erinnerung“, „Wiederbuchung“ und „Fehlgeschlagen“ wechseln die Auswahl.

- Den Zeitraum auf die letzten 30 oder 90 Tage oder auf das letzte Jahr stellen. Die Liste zeigt höchstens 500 Einträge. Gibt es mehr, nennt die Leiste die Gesamtzahl. Dann den Filter oder den Zeitraum enger wählen. Der Export enthält alle Einträge, solange es höchstens 50.000 sind.
- Ein Klick auf eine Zeile klappt bei einem Wiederbuchungs-Hinweis den verschickten Text auf. Bei einer Nachricht, die nicht ankam oder nicht nötig war, klappt er den Grund auf.
- „Exportieren“ speichert die Liste mit denselben Filtern als Excel oder CSV (Textdatei mit einer Tabelle).
- **Gesendet**: Die Nachricht ist hinausgegangen.
- **Wird geschrieben**: Die Nachricht ist angelegt. Das Programm schreibt und versendet sie gerade.
- **Entfallen**: Vor dem Versand hat sich etwas geändert. Der Grund steht in der aufgeklappten Zeile.
- Gründe für **Entfallen** sind zum Beispiel: Der Termin ist abgesagt, ein neuer Termin ist gebucht oder die Einwilligung gilt nicht mehr. Bei einer Terminerinnerung fehlen Mailadresse und Telefonnummer.
- **Fehlgeschlagen**: Der Versand hat nicht geklappt. Der Fehler steht in der aufgeklappten Zeile. Das Programm versucht es erneut.
- Mehrere Termine eines Gastes am selben Tag bekommen eine gemeinsame Terminerinnerung. Die Terminerinnerung steht einmal in der Liste.
- Die Nachrichten eines einzelnen Gastes zeigt die Kundenkarte noch nicht. Das Versandprotokoll ist die Liste für das ganze Spa.
