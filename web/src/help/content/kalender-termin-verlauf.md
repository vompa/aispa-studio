---
art: ablauf
bereich: Kalender
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: kalender
stichwoerter: Verlauf, Protokoll, Historie, wer hat geändert, wer hat storniert, wer hat verschoben, Änderungen, angelegt per SMS, history, log, audit
---
# Verlauf eines Termins

Im Terminfenster steht unter **Kunde** der Abschnitt **Verlauf**. Er zeigt, wer den Termin wann über welchen Weg angelegt, verschoben, geändert oder storniert hat.

## Verlauf ansehen {#ansehen}

1. Den Termin im Kalender anklicken. Rechts öffnet sich das Terminfenster.
2. Auf **Verlauf** klicken. Der Abschnitt klappt auf. Die neueste Änderung steht oben.

Jeder Eintrag sagt, was geschah. Darunter stehen Datum und Uhrzeit in der Ortszeit des Standorts. Beispiele:

- „Angelegt per SMS“: Die KI-Terminannahme hat den Termin aus einer SMS gebucht.
- „Online gebucht vom Gast“: Der Gast hat im Kundenbereich gebucht.
- „Verschoben von Lena: 14:00 → 15:30“: An einem anderen Tag steht das Datum dabei. Bei einer anderen Person oder einem anderen Raum stehen beide Namen dabei.
- „Storniert von Lena: Gast krank“: Dahinter steht der Grund aus der Rückfrage. Bei einer Schließzeit steht „Vom Betrieb abgesagt“.
- „Als nicht erschienen markiert von Lena“, „Eingecheckt von Lena“, „Notiz geändert von Lena“.
- „Bezahlt bar: 85,00 € kassiert von Lena (Beleg …)“, „Anzahlung …“ und „Beleg … storniert …“: Zahlungen zum Termin. Diese Zeilen sehen alle, die die Kassa sehen.

## Ausfallgebühr und Erinnerungen {#ausfallgebuehr}

Im Terminfenster stehen weitere Abschnitte, sobald es dazu etwas gibt:

- **Ausfallgebühr** zeigt, ob eine Karte eingetragen ist, mit Betrag und Prozent.
- Verlangt der Standort eine Gebühr und fehlt die Karte, schickt **Karte per Link anfordern** dem Gast einen Link. Der Link kommt per Mail, ohne Mailadresse per SMS an die Handynummer aus der Kundenkarte.
- Ist die Gebühr fällig, bucht **Ausfallgebühr belasten …** sie nach einer Rückfrage ab. Diesen Knopf sieht nur die Kassenaufsicht. „Kassenaufsicht“ heißt: jeden Beleg stornieren und Bargeld aus der Lade entnehmen.
- Antwortet der Zahlungsanbieter nicht, steht dort „Gebühr wird belastet …“. AISPA Studio versucht es bis zu 12 Stunden lang erneut. Dabei wird nicht doppelt belastet.
- Danach steht dort „Ausgang der Belastung unklar“. Dann beim Zahlungsanbieter prüfen, ob die Gebühr belastet wurde. AISPA Studio belastet jetzt nicht mehr von selbst.
- Danach **Ausfallgebühr belasten …** erneut auslösen. Kennt Stripe die Zahlung schon, wird sie nur verbucht.
- Wurde beim Anbieter ein Teil erstattet, lautet der Beleg über den Rest. Voll erstattet gibt es keinen Beleg.
- **Anzahlung** zeigt, ob der Gast angezahlt hat, mit Betrag und Prozent.
- Verlangt der Standort eine Anzahlung, schickt **Anzahlung per Link** dem Gast einen Link. Das gilt, wenn die Rezeption den Termin gebucht hat. Der Link kommt per Mail, ohne Mailadresse per SMS.
- Auf dem Link bezahlt der Gast. Der Anzahlungsbeleg entsteht an der Kassa. Beim Kassieren zieht die Kassa den Beleg ab.
- Bezahlt der Gast nicht, bleibt der Termin trotzdem stehen. Solange nichts bezahlt ist, schickt **Link erneut senden** einen neuen Link. Steht die Anzahlung schon auf einer Rechnung an der Kassa, lehnt AISPA Studio ab.
- Der Knopf **Link erneut senden** fehlt, wenn der Gast weder Mailadresse noch Handynummer hat (SMS nur, wenn ein SMS-Anbieter eingerichtet ist). Er fehlt auch, wenn für die Ausfallgebühr schon eine Karte eingetragen oder angefordert ist.
- Gibt es für den Termin schon eine Anzahlung an der Kassa, fehlt **Anzahlung per Link**. Das gilt schon, wenn sie auf einer offenen Rechnung steht.
- Ist die Anzahlung an der Kassa bezahlt, zum Beispiel bar, verlangt AISPA Studio nichts mehr. Erinnerung, automatischer Storno und erneutes Bezahlen entfallen. Auch die Seite des Gastes fordert keine Zahlung.
- Ein offener Online-Zahlauftrag wird dabei geschlossen. Die schon geöffnete Zahlungsseite gilt nicht mehr.
- Zahlt der Gast im selben Moment trotzdem online, steht am Termin „Bezahlt, aber der Anzahlungsbeleg konnte nicht erstellt werden.“ Dieses Geld erstattet AISPA Studio nicht. Die Erstattung beim Zahlungsanbieter prüfen.
- Wird die Barzahlung storniert, ist der Online-Zahlauftrag wieder offen. Der Gast kann über seinen Link erneut bezahlen. Die Zahlungsseite entsteht dabei neu und braucht einen Moment. Die offene Anzahlungszeile an der Kassa entfernen, sonst bekommt eine Online-Zahlung keinen Beleg.
- Die Zahlungsseite läuft nach einer Stunde ab. Der Gast liest dann „Die Anzahlung ist noch nicht bezahlt. Es wurde nichts abgebucht.“ Mit **Jetzt bezahlen** beginnt er neu.
- Wird die Barzahlung vor Ablauf der Zahlungsfrist storniert, gilt die Frist weiter. Nach Ablauf der Frist bleibt der Termin ohne Zahlungsfrist stehen.
- Ist an der Kassa eine Anzahlung bezahlt, fehlt auch **Karte per Link anfordern**.
- Kam der Link per SMS, kommen auch diese Nachrichten als kurze SMS: Anzahlungsbeleg, Belastung der Ausfallgebühr und Erstattung.

![Termin mit dem Abschnitt Anzahlung, nachdem der Link verschickt ist](images/app/termin-anzahlung-anfordern.png)

- **Terminerinnerungen** zeigt, welche Erinnerungen der Gast bekommen hat, mit Kanal, Zustand und Zeit.
- **Wiederbuchungs-Hinweis** ist eine Werbe-Mail einige Wochen nach der letzten Behandlung. Sie braucht die Einwilligung des Gastes. Die Karte zeigt, ob der Gast eingewilligt hat.
- **Einwilligung anfragen** schickt dem Gast eine Mail (Sprache wählbar). Er bestätigt per Link. Erst dann kommen Hinweise.
- Sagt der Gast am Empfang, er will keine Hinweise mehr, **Widerrufen** klicken.
- In der Mail selbst kann sich der Gast über den Link unten abmelden. Viele Mailprogramme bieten dafür auch einen Knopf **Abmelden** an, der ohne Rückfrage wirkt.
- Die Knöpfe **Einwilligung anfragen** und **Widerrufen** sehen nur Personen, die buchen dürfen.

## Gut zu wissen {#gut-zu-wissen}

- Den Verlauf sieht, wer den Termin sieht.
- Alles, was am Standort passiert ist, über alle Termine hinweg, zeigt die Seite [Verlauf](hilfe:seite-verlauf).
- Was ohne Person geschieht, nennt den Weg: „automatisch“ für Aufgaben im Hintergrund, „beim Abgleich“ für Änderungen von einem anderen PC.
- Der Verlauf bleibt 3 Jahre. AISPA Studio löscht ihn mit dem Gast. Inhalte von Gesundheitsdaten stehen nie darin.
- Termine aus der Zeit vor dem Verlauf zeigen „Noch keine Einträge.“
- Die Behandlung eines gebuchten Termins ist nicht änderbar. Dafür den Termin stornieren und neu buchen, siehe [Termin stornieren](hilfe:kalender-termin-stornieren) und [Termin verschieben](hilfe:kalender-termin-verschieben).
