---
art: ablauf
bereich: Schließzeiten
oberflaeche: verwaltung, windows-app
rollen: leitung, inhaber, manager
seite: verwaltung
stichwoerter: Termine absagen, Schließzeit, Betriebsurlaub Termine, Wasserschaden Termine absagen, Gäste benachrichtigen, Absage Mail, Absage SMS, storniert durch Betrieb, Umbuchung anbieten, Meldung Termine in der Schließzeit, Sprache der Absage, Englisch Französisch Italienisch, Warteliste Schließzeit, Anzahlung zurück, Anzahlung retourniert, cancel appointments, notify guests, waiting list, deposit refund
---
# Termine einer Schließzeit absagen

Bestehende Termine bleiben nach dem Anlegen einer Schließzeit gebucht. Das Absagen geht in einer Rückfrage.

Die Rückfrage öffnet sich aus der Meldung im Kalender oder aus dem Formular der Schließzeit. Ohne Klick sagt AISPA Studio nichts ab und sendet nichts. Dafür braucht es die Rechte „Standorte verwalten“ und „Buchen“ (Inhaber, Manager, Standortleitung).

Die Meldung „n Termine in der Schließzeit“ steht in der Seitenleiste **Meldungen**. Die Meldung erscheint, sobald eine Schließzeit offene Termine oder Einträge der Warteliste hat. Die Meldung erscheint unabhängig davon, wie weit die Schließzeit entfernt ist. Die Meldung ist eine **Warnung**, solange die Schließzeit erst in mehr als 14 Tagen beginnt. Die Meldung ist ein **Fehler**, wenn die Schließzeit läuft oder innerhalb von 14 Tagen beginnt.

## Absagen {#absagen}

1. Im Kalender in der Seitenleiste **Meldungen** bei „n Termine in der Schließzeit“ auf **Termine absagen …** klicken.
   Anderer Weg: In der Windows-App unter **Verwaltung** › **Betrieb** › **Schließzeiten** die Zeile der Schließzeit wählen. Im Formular rechts auf **Termine absagen …** klicken. Die Rückfrage ist dieselbe wie im Kalender.
2. In der Rückfrage stehen alle offenen Termine der Schließzeit.
   Jeder Termin zeigt Gast, Zeit, Behandlung, den Weg der Nachricht und das **Kürzel der Sprache**. Der Weg der Nachricht ist Mail, SMS oder „keine Nachricht“. Das Kürzel ist DE, EN, FR oder IT. Alle Termine sind gewählt. Mit den Häkchen einzelne Termine abwählen, **Alle auswählen** schaltet alle um.
3. Gibt es **Einträge der Warteliste**, deren Wunsch in die Schließzeit fällt, stehen sie darunter.
   - Der Abschnitt heißt **Warteliste (n)**, und die Einträge haben ebenfalls Häkchen.
   - Maßgeblich ist die **Tageszeit des Wunsches**. Ist nur der Vormittag geschlossen, fällt ein Wunsch „nachmittags“ oder „abends“ nicht in die Schließzeit. Ein Wunsch ohne Tageszeit zählt den ganzen Tag.
   - Der Vormittag geht bis 12 Uhr, der Nachmittag von 12 bis 17 Uhr. Der Abend beginnt um 17 Uhr. Alle diese Zeiten gelten in Ortszeit des Standorts.
   - Meldung und Zahl in der Liste rechnen genauso.
   - Die Einträge bekommen eine kurze Nachricht in ihrer Sprache. Die Einträge **bleiben auf der Liste**, solange der Gast nicht absagt.
   - Ohne Termine genügt es, nur Einträge zu wählen. Dann gibt es kein Textfeld.
4. **Betreff** und **Nachricht** prüfen. Die Vorlage passt zur Art der Schließzeit und ist frei bearbeitbar.
   AISPA Studio ersetzt je Gast die Platzhalter `{Anrede}`, `{Behandlung}` und `{Zeit}`. Der Text ist die **deutsche Vorlage**. Gäste mit einer anderen Sprache bekommen die Standardvorlage ihrer Sprache (siehe unten).
5. Auf Wunsch **Umbuchung anbieten (Link in den Kundenbereich)** ankreuzen.
   Die Nachricht endet dann mit dem Link, unter dem der Gast neu bucht.
6. Unten steht, wie viele Nachrichten hinausgehen („3 Nachrichten werden gesendet (2 Mail, 1 SMS)“).
   Dort steht auch, wie sich die Nachrichten auf die Sprachen verteilen („Nachrichten nach Sprache: 2 Deutsch, 1 Englisch“). Außerdem steht dort, wer ohne Kontakt keine Benachrichtigung bekommt. Dazu steht dort, welche **Anzahlungen über die Kassa zurückgehen**.
7. Auf **n Termine absagen** klicken (mit Warteliste: „n Termine absagen, m benachrichtigen“).
   **Abbrechen** (oder Esc) lässt alles, wie es ist. Der Fokus steht anfangs auf **Abbrechen**. Der Fokus ist die Stelle, auf der die Tastatur gerade wirkt.

Danach erscheint „n Termine abgesagt, n Nachrichten werden gesendet“. In der Windows-App erscheint die Meldung kurz unten. Gab es Probleme, steht oben im Formular eine Warnung. Bei Warteliste und Rückzahlung folgt dazu „m Wartelisten-Einträge benachrichtigt, k Anzahlungen retourniert“.

Die Termine haben den Status „storniert“ mit dem Grund „Schließzeit (Betriebsurlaub): …“. Der Betrieb hat die Termine abgesagt, dafür gibt es nie eine Ausfallgebühr. Bei Terminen mit Vorauszahlung bei Treatwell (Buchungsportal im Internet) kümmert sich die Rezeption um die Erstattung dort.

![Rückfrage Termine absagen in der Windows-App: Sprache je Gast und der Abschnitt Warteliste](images/app/schliesszeit-absage-dialog.png)

## Anzahlung {#anzahlung}

AISPA Studio retourniert eine geleistete **Anzahlung** mit der Absage automatisch. Das macht AISPA Studio selbst, auch wenn die Standortleitung absagt. Das geschieht als Storno-Beleg über die Kassa, mit Signatur und im Tagesabschluss. Die Rückzahlung läuft auf dem **Zahlungsweg der Einzahlung** (Karte, bar, Gutschein). Ein Storno-Beleg ist ein Gegenbeleg, der einen Beleg aufhebt. Die Signatur ist der vorgeschriebene Prüfcode auf jedem Beleg. Eine Online-Zahlung erstattet danach der Zahlungsanbieter.

Die Nachricht an den Gast nennt die Rückzahlung („Ihre Anzahlung von 30,00 € wird auf dem Zahlungsweg der Einzahlung retourniert“). Hat der Gast **bar** angezahlt, heißt es „Sie erhalten den Betrag von 30,00 € bar an der Rezeption zurück“. Im Protokoll steht der Betrag mit Zahlungsweg und Storno-Beleg. Am Termin steht der Hinweis „Storno-Beleg …, zurück: Bar“.

Ging der Storno nicht, ist der Termin trotzdem abgesagt. Das gilt zum Beispiel, wenn die Kassa außer Betrieb ist. Es gilt auch, wenn [noch anderes auf dem Anzahlungsbeleg steht](hilfe:kassa-anzahlung-retournieren#anderes). Die Nachricht nennt dann keine Rückzahlung, und die App meldet „Anzahlung nicht retourniert“. Die Anzahlung an der Kassa erstatten: [Anzahlung retournieren](hilfe:kassa-anzahlung-retournieren).

![Unten in der Rückfrage: Nachrichten nach Sprache und die Anzahlungen, die über die Kassa zurückgehen](images/app/schliesszeit-absage-dialog-unten.png)

## Sprache der Nachricht {#sprache}

Die Sprache kommt aus den Kundendaten (**Sprache** im Formular der Kundendaten). Es gibt die Absage in **Deutsch, Englisch, Französisch und Italienisch**, je Art der Schließzeit. Die Anrede und die Zeit stehen in der Schreibweise der Sprache.

Hat ein Gast keine Sprache oder eine Sprache ohne Vorlage, geht die Absage auf Deutsch. Eine Sprache ohne Vorlage ist zum Beispiel Spanisch. Dasselbe gilt für alle anderen Nachrichten an Gäste (Erinnerungen, Bestätigungen, Rückzahlungen, Antworten der Terminannahme). Bei einem Eintrag der Warteliste gilt die Sprache, in der sich der Gast eingetragen hat.

In der Rückfrage ist die deutsche Vorlage bearbeitbar. Die Vorlagen der anderen Sprachen sind Standard und nicht bearbeitbar. Der eigene **Text für Gäste** der Schließzeit gilt nur in der deutschen Nachricht. Der Hinweis auf die KI steht nur in deutschen Nachrichten. Der Grund ist, dass nur dort die KI den Text umformuliert hat.

## Text mit KI umformulieren {#ki}

Mit **Freundlicher formulieren (KI)**, **Mit Entschuldigung (KI)** oder **Förmlicher formulieren (KI)** formuliert die KI den Text um, nur auf Knopfdruck. Die KI behält die Sprache des Textes (Deutsch). Die KI darf keine neuen Zahlen einbauen und die Platzhalter nicht entfernen. Hält sich die KI nicht daran, bleibt der Text, wie er war. Ein Hinweis erklärt es.

Hat die KI den Text umformuliert, steht neben **Nachricht** die Pille „KI“. Die Nachricht trägt dann beim Senden den Hinweis, dass die KI sie erstellt hat. Ohne KI-Schlüssel fehlen die Knöpfe. Der Text der Vorlage braucht keine KI.

## Was beim Gast ankommt {#gast}

- Die Absage geht per **Mail** an Gäste mit Mailadresse. Sonst geht sie per **SMS** an die Telefonnummer, wenn der Anbieter eingerichtet ist. Ist bei den Erinnerungen SMS bevorzugt, geht die Absage zuerst per SMS.
- Für jeden Termin geht eine eigene Nachricht hinaus. Ein Gast mit mehreren Terminen bekommt also mehrere Nachrichten. Die Gäste erkennen die Absage am Betreff. Der Text nennt ihre Behandlung und Zeit in ihrer Sprache.
- Die Einträge der Warteliste bekommen eine eigene kurze Nachricht („Ihr Wartelisten-Wunsch fällt in eine Schließzeit …“), je Eintrag einmal. Die Einträge bleiben auf der Liste.
- Gäste ohne Mailadresse und Telefonnummer bekommen keine Nachricht. Die Termine dieser Gäste sind trotzdem abgesagt. Die Rückfrage zeigt bei ihnen „keine Nachricht“. Dasselbe gilt für Gäste mit Mailadresse, wenn Mailversand und SMS fehlen. Das Protokoll nennt jeweils den Grund. Die Rezeption ruft die Gäste an.
- Ohne eingerichteten Mailversand wählt AISPA Studio nie Mail. Gäste mit Telefonnummer bekommen eine SMS, wenn der Anbieter eingerichtet ist.
- Ist auch keine SMS möglich, geht nichts hinaus. Das Protokoll nennt den Grund. Die Rezeption erreicht diese Gäste selbst.

## Protokoll {#protokoll}

Jede Absage und jede Nachricht an die Warteliste steht im **Protokoll der Absagen** der Schließzeit. Das Protokoll nennt:

- Gast
- Termin (bei der Warteliste der Wunsch)
- Kanal mit Sprache
- retournierte Anzahlung mit Zahlungsweg
- Zustand
- wer abgesagt hat und wann

Schlägt der Versand fehl, wiederholt ihn AISPA Studio. Der Zustand „fehlgeschlagen“ steht, bis der Versand gelingt. Mehr zur Seite: [Schließzeiten](hilfe:schliesszeiten#protokoll).
