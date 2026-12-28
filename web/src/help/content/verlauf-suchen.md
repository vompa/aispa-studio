---
art: ablauf
bereich: Verlauf
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: verlauf
stichwoerter: Verlauf durchsuchen, wer hat storniert, Stornos heute, bezahlt bar, bezahlt Karte, Beleg finden, Storno zurücknehmen, Stornierung zurücknehmen, wiederherstellen, Rückruf, Journal, Protokoll, Historie, search history, undo cancellation
---
# Im Verlauf suchen

Die Seite [Verlauf](hilfe:seite-verlauf) zeigt, wer was wann getan hat. Von dort geht es direkt zum Gast, zum Termin oder zum Beleg.

## Suchen {#suchen}

1. In der Navigation auf **Verlauf** klicken. Die Seite zeigt den heutigen Tag.
2. Den **Zeitraum** wählen, zum Beispiel **7 Tage**. Für bestimmte Tage **Zeitraum** wählen und Von und Bis eintragen.
3. Die Art eingrenzen, zum Beispiel mit **Stornos** für alle Absagen oder **Zahlungen** für die Kassa. Mehrere Chips zugleich zu wählen ist möglich. Die Zahl hinter einem Chip nennt die Treffer im Zeitraum. Die Treffer sind genau die Zeilen, die ein Klick auf den Chip zeigt. Die Zahl rechnet einen stornierten Beleg zu „Zahlungen“, nicht zu „Stornos“. Weitere Arten stehen unter **Alle Arten**.
4. Bei Bedarf die **Uhrzeit** einschränken. Zum Beispiel 08:00 bis 12:00 gilt an jedem Tag des Zeitraums.
5. Bei Bedarf **Person** oder **Kanal** wählen. „Online“ zeigt zum Beispiel alles, was Gäste selbst gebucht oder abgesagt haben. **Ich** ganz oben in der Personenliste zeigt, was die angemeldete Person selbst getan hat. Bei mehreren Standorten wählt das Feld **Standort** in der Kopfzeile den Standort. Mit Zugang zu allen Standorten gibt es auch **Alle Standorte**. Dann nennt jede Zeile ihren Standort.
6. Ins Suchfeld einen Namen, eine Behandlung, einen Storno-Grund oder eine Belegnummer tippen. Die Liste lädt nach einem kurzen Moment neu. Über der Liste steht die Anzahl, zum Beispiel „12 von 340 Einträgen“ im gewählten Zeitraum.

Beispiele:

- „Wer hat den Termin von Frau Müller abgesagt?“ **30 Tage**, **Stornos**, „Müller“ suchen. Die Zeile nennt Person und Grund.
- „Wer hat heute den Gutschein verkauft?“ **Heute**, **Zahlungen**, „Gutschein“ suchen. Ein Verkauf ohne Termin nennt die Ware, zum Beispiel „Bezahlt Karte: 50,00 € von Lena für Gutschein 50 € (Beleg …)“. Die Suche findet auch die weiteren Zeilen des Belegs.
- „Was wurde heute bar bezahlt?“ **Heute**, **Zahlungen**, „bar“ suchen. Bei Zahlungen prüft die Suche die Zahlart. Die Suche findet aber auch jeden anderen Treffer mit „bar“ im Namen. Jede Zeile nennt Betrag und Beleg, zum Beispiel „Bezahlt bar: 85,00 € von Lena (Beleg …)“.
- „Wer hat die Anfrage von Frau Huber erledigt?“ **Anfragen**, „Huber“ suchen. Die Suche findet Gast, Absender und Betreff der Anfrage. Die Zeile nennt, wer sie gebucht, als erledigt markiert oder die Antwort freigegeben hat.
- „Welche Absagen kamen online?“ **Stornos**, Kanal **Online**. Kurzfristige Absagen tragen die Pille **Kurzfristig**.

Findet die Suche nichts, steht „Nichts gefunden.“ da, mit dem Knopf **Filter zurücksetzen**. Der Knopf leert alle Filter, lässt aber den Zeitraum stehen.

## Eintrag öffnen und springen {#springen}

1. Die Zeile wählen und **Enter** drücken oder doppelklicken. Rechts öffnet sich das Seitenfenster des Eintrags. Alle Einträge desselben Termins hebt die Liste hervor, mit hellem Grund und einer Linie links. Das Seitenfenster nennt bei Einträgen mit Termin auch die Behandlung und die Zeit des Termins.
2. Den passenden Knopf wählen:
   - **Kundenkarte öffnen** wechselt zu **Kunden** und wählt den Gast.
   - **Termin öffnen** wechselt in den Kalender auf den Tag des Termins und wählt ihn. Bei einem stornierten Termin öffnet sich das Terminfenster des stornierten Termins.
   - **Beleg anzeigen** wechselt in die **Kassa**, Reiter **Belege**, auf den Tag des Belegs und wählt ihn.
   - An einem Storno-Beleg öffnet **Originalbeleg öffnen** den stornierten Beleg. Der Verweis „zu Beleg Nr. …“ in der Zeile tut dasselbe, ohne das Seitenfenster zu öffnen. Beides braucht das Recht für die Kassa.
   - **Alles zu diesem Termin** zeigt Buchung, Änderungen, Zahlungen und Storno, also den ganzen Weg eines Termins. Der Chip „Termin: Mo 19.10., 09:00 · Brigitte Müller“ in der Leiste benennt ihn mit dem Datum vorn. Ein Klick darauf hebt die Eingrenzung auf.
   - **Anfrage öffnen** wechselt zu **Anfragen** und zeigt die Nachricht mit Antwort.
   - **Behandlung öffnen**, **Dienstplan öffnen** und **Zugang öffnen** führen in die Verwaltung. **Dienstplan öffnen** öffnet den Dienstplan auf der Woche.

Passen nicht alle Behandlungen oder Änderungen eines Eintrags in die Zeile, klappt **+ n weitere** sie auf.

Ein gesperrter Knopf nennt im Hinweis das fehlende Recht. Einträge zu Kunden ohne Termin haben nur **Kundenkarte öffnen**.

![Seitenfenster eines Stornos im Verlauf](images/app/verlauf-panel-storno.png)

## Aus dem Verlauf zurücknehmen {#zuruecknehmen}

Das Zurücknehmen eines Stornos geht direkt im Verlauf, zum Beispiel wenn der Gast zurückruft.

1. Den Storno öffnen. Das geht zum Beispiel über den Chip **Storniert n** im Kalender oder mit dem Chip **Stornos**.
2. Auf **Stornierung zurücknehmen** klicken.
3. Sind Zeit, Person und Raum noch frei, fragt die Rückfrage „Stornierung zurücknehmen?“. Die Rückfrage hat dieselben Hinweise wie das Terminfenster: Absage-Nachricht und Anzahlung. Mit **Zurücknehmen** bestätigen. Unten steht „Termin wiederhergestellt: <Gast>, <Tag> <Zeit>“. Der Verlauf lädt neu.
4. Ist die Zeit inzwischen belegt, fragt die Rückfrage „Zu neuer Zeit zurücknehmen?“ und nennt den Grund. Das Gleiche geschieht, wenn der Termin in der Vergangenheit liegt. **Neue Zeit wählen** wechselt in den Kalender auf den nächsten freien Tag. Dort öffnet es den stornierten Termin mit der Karte **Verschieben**. Darunter stehen freie Zeiten für Gast, Behandlung und Person. Der erste Vorschlag ist schon eingetragen. Einen anderen anklicken oder Tag und Beginn ändern, dann mit **Verschieben** bestätigen. Der Termin ist danach zu dieser Zeit wieder gebucht. Hat der Gast die Absage schon bekommen, erhält er eine Korrektur mit der neuen Zeit.

![Rückfrage Zu neuer Zeit zurücknehmen mit dem Grund](images/app/verlauf-rueckfrage-neue-zeit.png)

Wer abbricht, lässt den Termin storniert. Der Termin steht weiter im Verlauf. Zurücknehmen darf, wer Termine buchen darf. Mehr zum Zurücknehmen im Kalender steht unter [Stornierung zurücknehmen](hilfe:kalender-termin-stornieren#zuruecknehmen).

## Als Datei speichern {#ausgabe}

Inhaber und Manager speichern den gefilterten Verlauf mit **Ausgabe** in der Kopfzeile. Zur Wahl stehen Excel oder CSV (Textdatei mit einer Tabelle). Die Datei hat dieselben Filter wie die Liste. Die Datei umfasst höchstens 366 Tage und 50.000 Zeilen. Zeilen zu Gesundheitsdaten stehen nicht darin. Die Spalten stehen unter [Seite „Verlauf“](hilfe:seite-verlauf#ausgabe). Mehr steht unter [Listen exportieren](hilfe:daten-exportieren). Für das Steuerbüro gibt es die Belegliste der Kassa, siehe [Seite „Kassa“](hilfe:seite-kassa#kopfzeile).
