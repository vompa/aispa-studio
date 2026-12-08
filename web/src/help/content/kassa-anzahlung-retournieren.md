---
art: ablauf
bereich: Kassa
oberflaeche: windows-app, verwaltung
rollen: inhaber, manager
seite: kassa
stichwoerter: Anzahlung retournieren, Anzahlung zurückzahlen, Anzahlung erstatten, Vorauszahlung zurück, Storno Anzahlung, Kulanz, Geld zurück Anzahlung, Absage Anzahlung, deposit refund, return deposit
---
# Anzahlung retournieren

Eine geleistete Anzahlung geht nie an der Kassa vorbei zurück. Die Rückzahlung läuft immer über den **Storno-Beleg** des Anzahlungsbelegs.

Ein Storno-Beleg ist ein Gegenbeleg, der einen Beleg aufhebt. Der **Storno-Beleg** hat eine Signatur (der vorgeschriebene Prüfcode auf jedem Beleg) und steht im Tagesabschluss. Das Geld geht auf dem **Zahlungsweg der Einzahlung** zurück: Karte, bar oder Gutschein.

- Online bezahlte Anzahlungen erstattet danach der Zahlungsanbieter.
- Eine Kartenzahlung am Terminal geht als Gutschrift an das Terminal.

## Bei einer Absage wegen einer Schließzeit {#automatisch}

Sagt der Betrieb Termine einer Schließzeit ab, gelten die Absageregeln als eingehalten. Die Anzahlung ist dann mit der Absage **automatisch retourniert**. Die Nachricht an den Gast nennt die Rückzahlung. Im Protokoll der Schließzeit steht der Betrag mit dem Storno-Beleg.

Von Hand ist nichts zu tun. Ging der Storno nicht, meldet die App das, zum Beispiel bei einer Kassa außer Betrieb. Dann die Anzahlung wie unten beschrieben retournieren. Mehr: [Termine absagen](hilfe:schliesszeiten-termine-absagen#anzahlung).

## In allen anderen Fällen {#von-hand}

In diesen Fällen retourniert ein Manager oder der Inhaber die Anzahlung von Hand:

- Der Gast hat nach der Frist abgesagt.
- Der Gast ist nicht erschienen.
- Der Gast soll aus Kulanz sein Geld zurückbekommen.
- Das Spa sagt einen einzelnen Termin ab. Bei kurzfristiger Buchung ist dem Gast die Rückgabe zugesagt.

So geht es:

1. Im Kalender den Termin öffnen. Im Terminfenster steht der Abschnitt **Anzahlung** mit Betrag, Zahlungsweg und Beleg. Der Abschnitt steht dort nur, solange die Anzahlung offen ist: nicht beim Kassieren der Behandlung verrechnet und der Anzahlungsbeleg nicht storniert.
   Anderer Weg: In der Verwaltung steht derselbe Abschnitt im Termin.
   Anderer Weg: An der Kassa hat der Anzahlungsbeleg den Knopf in der Belegansicht.
2. Auf **Anzahlung retournieren …** klicken.
3. In der Rückfrage steht, welcher Betrag auf welchem Zahlungsweg zurückgeht. Im Feld **Grund (Pflicht)** den Grund eintragen, zum Beispiel „Kulanz wegen Krankheit“. Ohne Grund fragt der Dialog noch einmal.
4. Auf **Retournieren** klicken. **Abbrechen** oder **Esc** lässt alles, wie es ist. Der Fokus steht anfangs auf **Abbrechen**.
5. Es erscheint „Anzahlung retourniert (Storno-Beleg K1 Nr. 13)“. Der Grund steht auf dem Storno-Beleg als „Anzahlung retourniert: …“. Der Grund steht auch im Hinweis am Termin.

![Termin mit dem Abschnitt Anzahlung und dem Knopf Anzahlung retournieren](images/app/termin-anzahlung-retournieren.png)

## Stand der Anzahlung {#stand}

Bei einer Anzahlung über den Zahlungsanbieter lesen alle mit Kalender den Stand am Termin. Ein Beispiel: „Bezahlt, Anzahlungsbeleg erstellt“ mit Betrag und Prozent. Ab 100 % heißt der Abschnitt **Vorauszahlung**.

Eine Anzahlung entsteht auf zwei Wegen:

- bei der Online-Buchung,
- mit **Anzahlung per Link** aus dem Terminfenster, siehe [Verlauf eines Termins](hilfe:kalender-termin-verlauf#ausfallgebuehr).

An der Kassa der Windows-App lässt sich eine Anzahlung noch nicht erfassen. Dafür **Anzahlung per Link** verwenden. Eine Anzahlung nicht als Gutschein und nicht als Einlage buchen.

Bei einer Anzahlung an der Kassa sehen nur Manager und Inhaber den Abschnitt am Termin.

## Wer darf das {#rechte}

Eine Anzahlung retournieren nur **Manager und Inhaber**.

- Die Standortleitung und die Rezeption sehen den Knopf nicht. AISPA Studio lehnt den Aufruf ab mit „Eine Anzahlung retournieren nur Inhaber und Manager“.
- Dasselbe gilt für das **Storno des Anzahlungsbelegs** an der Kassa. Den Anzahlungsbeleg hebt nur die Leitung auf.
- Bei Standortleitung und Rezeption ist „Stornieren“ gesperrt. Der Hinweis am Knopf sagt „Anzahlungsbelege storniert nur die Leitung.“ Mehr dazu unter [Beleg stornieren](hilfe:kassa-beleg-stornieren#rechte).
- Die automatische Rückzahlung bei einer Absage wegen einer Schließzeit läuft weiter. Das gilt auch, wenn die Standortleitung die Absage auslöst.

## Gut zu wissen {#hinweise}

- Eine **verrechnete** Anzahlung ist beim Beleg der Behandlung schon abgezogen. Retournieren geht dann nicht. Zuerst den Beleg der Behandlung stornieren, dann steht die Anzahlung wieder bereit.
- **Vorauszahlungen bei Treatwell** (Buchungsportal im Internet) erstattet die Rezeption dort. Die Kassa kennt sie nicht als Anzahlung.
- Jede Rückzahlung hat genau einen Storno-Beleg. Ein zweites Mal geht die Rückzahlung nicht.
- Hat der Gast **bar** angezahlt, geht das Geld bar zurück.
- Bei Barzahlung sagt die Absage wegen einer Schließzeit dem Gast in seiner Sprache: „Sie erhalten den Betrag von 30,00 € bar an der Rezeption zurück“. Bei anderen Zahlungswegen steht dort „auf dem Zahlungsweg der Einzahlung“.
- Der Zahlungsweg steht im Hinweis am Termin, zum Beispiel „Storno-Beleg K1 Nr. 13 vom …, zurück: Bar“. Er steht auch im Protokoll der Schließzeit.
