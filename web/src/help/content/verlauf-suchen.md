---
art: ablauf
bereich: Verlauf
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: verlauf
stichwoerter: Verlauf durchsuchen, wer hat storniert, Stornos heute, bezahlt bar, bezahlt Karte, Beleg finden, Storno zurücknehmen, Stornierung zurücknehmen, wiederherstellen, Rückruf, Journal, Protokoll, Historie, search history, undo cancellation
---
# Im Verlauf suchen

Mit der Seite [Verlauf](hilfe:seite-verlauf) findet man heraus, wer was wann getan hat, und springt von dort direkt zum Gast, zum Termin oder zum Beleg.

## Suchen {#suchen}

1. In der Navigation auf **Verlauf** klicken. Die Seite zeigt den heutigen Tag.
2. Den **Zeitraum** wählen, zum Beispiel **7 Tage**. Für bestimmte Tage **Zeitraum** wählen und Von und Bis eintragen.
3. Die Art eingrenzen: etwa **Stornos** für alle Absagen oder **Zahlungen** für die Kassa. Mehrere Chips lassen sich zugleich wählen; die Zahl dahinter nennt die Treffer im Zeitraum, also genau die Zeilen, die ein Klick auf den Chip zeigt (ein stornierter Beleg zählt bei „Zahlungen“, nicht bei „Stornos“). Weitere Arten stehen unter **Alle Arten**.
4. Bei Bedarf die **Uhrzeit** einschränken, zum Beispiel 08:00 bis 12:00; die Zeiten gelten an jedem Tag des Zeitraums.
5. Bei Bedarf **Person** oder **Kanal** wählen, zum Beispiel „Online“ für alles, was Gäste selbst gebucht oder abgesagt haben. **Ich** ganz oben in der Personenliste zeigt, was man selbst getan hat. Bei mehreren Standorten wählt das Feld **Standort** in der Kopfzeile den Standort, mit Zugang zu allen auch **Alle Standorte**; dann nennt jede Zeile ihren Standort.
6. Ins Suchfeld einen Namen, eine Behandlung, einen Storno-Grund oder eine Belegnummer tippen. Die Liste lädt nach einem kurzen Moment neu.

Beispiele:

- „Wer hat den Termin von Frau Müller abgesagt?“ **30 Tage**, **Stornos**, „Müller“ suchen. Die Zeile nennt Person und Grund.
- „Wer hat heute den Gutschein verkauft?“ **Heute**, **Zahlungen**, „Gutschein“ suchen. Ein Verkauf ohne Termin nennt die Ware („Bezahlt Karte: 50,00 € von Lena für Gutschein 50 € (Beleg …)“); die Suche findet auch die weiteren Zeilen des Belegs.
- „Was wurde heute bar bezahlt?“ **Heute**, **Zahlungen**, „bar“ suchen. Die Suche prüft bei Zahlungen die Zahlart, findet aber auch jeden anderen Treffer mit „bar“ im Namen. Jede Zeile nennt Betrag und Beleg („Bezahlt bar: 85,00 € von Lena (Beleg …)“).
- „Wer hat die Anfrage von Frau Huber erledigt?“ **Anfragen**, „Huber“ suchen. Die Suche findet Gast, Absender und Betreff der Anfrage; die Zeile nennt, wer sie gebucht, als erledigt markiert oder die Antwort freigegeben hat.
- „Welche Absagen kamen online?“ **Stornos**, Kanal **Online**. Kurzfristige Absagen tragen die Pille **Kurzfristig**.

Findet die Suche nichts, steht „Nichts gefunden.“ da, mit dem Knopf **Filter zurücksetzen**. Der Knopf leert alle Filter, lässt aber den Zeitraum stehen.

## Eintrag öffnen und springen {#springen}

1. Die Zeile wählen und **Enter** drücken, oder doppelklicken. Rechts öffnet sich das Panel des Eintrags. Alle Einträge desselben Termins sind in der Liste hervorgehoben (heller Grund, Linie links). Das Panel nennt bei Einträgen mit Termin auch die Behandlung und die Zeit des Termins.
2. Den passenden Knopf wählen:
   - **Kundenkarte öffnen** wechselt zu **Kunden** und wählt den Gast.
   - **Termin öffnen** wechselt in den Kalender auf den Tag des Termins und wählt ihn. Bei einem stornierten Termin öffnet sich das Panel des stornierten Termins.
   - **Beleg anzeigen** wechselt in die **Kassa**, Reiter **Belege**, auf den Tag des Belegs und wählt ihn.
   - **Originalbeleg öffnen** (an einem Storno-Beleg) öffnet den Beleg, der storniert wurde. Der Verweis „zu Beleg Nr. …“ in der Zeile tut dasselbe, ohne das Panel zu öffnen. Beides braucht das Recht für die Kassa.
   - **Alle Einträge zu diesem Termin** zeigt den ganzen Weg eines Termins: Buchung, Änderungen, Zahlungen und Storno. Der Chip „Termin: Mo 19.10., 09:00 · Brigitte Müller“ in der Leiste benennt ihn, das Datum steht vorn; ein Klick darauf hebt die Eingrenzung auf.
   - **Anfrage öffnen** wechselt zu **Anfragen** und zeigt die Nachricht mit Antwort.
   - **Behandlung öffnen**, **Dienstplan öffnen** (auf der Woche) und **Zugang öffnen** führen in die Verwaltung.

Hat ein Eintrag mehr Behandlungen oder Änderungen, als in die Zeile passen, klappt **+ n weitere** sie auf.

Ein gesperrter Knopf nennt im Hinweis das fehlende Recht. Einträge zu Kunden ohne Termin haben nur **Kundenkarte öffnen**.

![Panel eines Stornos im Verlauf](images/app/verlauf-panel-storno.png)

## Aus dem Verlauf zurücknehmen {#zuruecknehmen}

Ein Storno lässt sich direkt aus dem Verlauf zurücknehmen, etwa wenn der Gast zurückruft.

1. Den Storno öffnen, zum Beispiel über den Chip **Storniert n** im Kalender oder mit dem Chip **Stornos**.
2. Auf **Stornierung zurücknehmen** klicken.
3. Sind Zeit, Person und Raum noch frei, fragt die Rückfrage „Stornierung zurücknehmen?“ mit denselben Hinweisen wie im Termin-Panel (Absage-Nachricht, Anzahlung). Mit **Zurücknehmen** bestätigen. Unten steht „Termin wiederhergestellt: <Gast>, <Tag> <Zeit>“, und der Verlauf lädt neu.
4. Ist die Zeit inzwischen belegt oder liegt der Termin in der Vergangenheit, fragt die Rückfrage „Zu neuer Zeit zurücknehmen?“ und nennt den Grund. **Neue Zeit wählen** wechselt in den Kalender auf den nächsten freien Tag und öffnet den stornierten Termin mit der Karte **Verschieben**. Darunter stehen freie Zeiten für Gast, Behandlung und Person. Der erste Vorschlag ist schon eingetragen; einen anderen anklicken oder Tag und Beginn ändern, dann mit **Verschieben** bestätigen. Der Termin ist danach zu dieser Zeit wieder gebucht. Hat der Gast die Absage schon bekommen, erhält er dabei eine Korrektur mit der neuen Zeit.

![Rückfrage Zu neuer Zeit zurücknehmen mit dem Grund](images/app/verlauf-rueckfrage-neue-zeit.png)

Wer abbricht, lässt den Termin storniert; er steht weiter im Verlauf. Zurücknehmen darf, wer Termine buchen darf. Mehr zum Zurücknehmen im Kalender steht unter [Stornierung zurücknehmen](hilfe:kalender-termin-stornieren#zuruecknehmen).

## Als Datei speichern {#ausgabe}

Inhaberin und Geschäftsführung speichern den gefilterten Verlauf mit **Ausgabe** in der Kopfzeile als Excel oder CSV; die Datei hat dieselben Filter wie die Liste, höchstens 366 Tage und 50.000 Zeilen. Zeilen zu Gesundheitsdaten stehen nicht darin. Die Spalten stehen unter [Seite „Verlauf“](hilfe:seite-verlauf#ausgabe), mehr unter [Listen exportieren](hilfe:daten-exportieren). Für das Steuerbüro gibt es die Belegliste der Kassa, siehe [Seite „Kassa“](hilfe:seite-kassa#kopfzeile).
