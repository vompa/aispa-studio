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
- Eine Kartenzahlung am Terminal geht als Gutschrift an das Terminal. Dafür braucht es die Karte des Gastes.
- Ohne angebundenes Terminal schreibt das Team die Kartenzahlung selbst am Kartenterminal gut. Die Meldung sagt das und bleibt stehen.

## Bei einer Absage wegen einer Schließzeit {#automatisch}

Sagt der Betrieb Termine einer Schließzeit ab, gelten die Absageregeln als eingehalten. Die Anzahlung ist dann mit der Absage **automatisch retourniert**. Die Nachricht an den Gast nennt die Rückzahlung. Im Protokoll der Schließzeit steht der Betrag mit dem Storno-Beleg.

Von Hand ist nichts zu tun. Ging der Storno nicht, meldet die App das, zum Beispiel bei einer Kassa außer Betrieb. Dann die Anzahlung wie unten beschrieben retournieren. Ausnahme: [Wenn noch anderes auf dem Beleg steht](hilfe:kassa-anzahlung-retournieren#anderes). Mehr: [Termine absagen](hilfe:schliesszeiten-termine-absagen#anzahlung).

## Bei „Spa sagt ab“ am Termin {#spa-sagt-ab}

Das Team storniert einen einzelnen Termin und wählt **Spa sagt ab**. Eine online bezahlte Anzahlung geht dann selbst über den Storno-Beleg zurück. Der Beleg nennt „Vom Betrieb abgesagt; Anzahlung wird erstattet“. Eine an der Kassa bezahlte Anzahlung bleibt offen und geht von Hand zurück. Mehr: [Termin stornieren](hilfe:kalender-termin-stornieren).

## Gleich beim Stornieren {#beim-stornieren}

Ist die Absage rechtzeitig, bietet die Storno-Rückfrage **Anzahlung zurückgeben** an. Das Kästchen ist nicht angehakt. Mit Haken entsteht nach dem Storno derselbe Storno-Beleg wie unten. Mehr: [Anzahlung gleich zurückgeben](hilfe:kalender-termin-stornieren#zurueckgeben).

## In allen anderen Fällen {#von-hand}

In diesen Fällen retourniert ein Manager oder der Inhaber die Anzahlung von Hand:

- Der Gast hat nach der Frist abgesagt.
- Der Gast ist nicht erschienen.
- Der Gast soll aus Kulanz sein Geld zurückbekommen.
- Das Spa sagt ab und der Gast hat an der Kassa angezahlt. Bei kurzfristiger Buchung ist dem Gast die Rückgabe zugesagt.
- Beim Stornieren war **Anzahlung zurückgeben** nicht angehakt.
- Die Rückgabe beim Stornieren ist gescheitert.
- Die Absage kam von selbst an, zum Beispiel über Treatwell.

So geht es:

1. Im Kalender den Termin öffnen. Im Terminfenster steht der Abschnitt **Anzahlung** mit Betrag, Zahlungsweg und Beleg. Der Abschnitt steht dort nur, solange die Anzahlung offen ist: nicht beim Kassieren der Behandlung verrechnet und der Anzahlungsbeleg nicht storniert.
2. Auf **Anzahlung retournieren …** klicken.
3. In der Rückfrage steht, welcher Betrag auf welchem Zahlungsweg zurückgeht. Im Feld **Grund (Pflicht)** den Grund eintragen, zum Beispiel „Kulanz wegen Krankheit“. Ohne Grund fragt der Dialog noch einmal.
4. Auf **Retournieren** klicken. **Abbrechen** oder **Esc** lässt alles, wie es ist. Der Fokus steht anfangs auf **Abbrechen**.
5. Es erscheint „Anzahlung retourniert (Storno-Beleg K1 Nr. 13)“. Der Grund steht auf dem Storno-Beleg als „Anzahlung retourniert: …“. Der Grund steht auch im Hinweis am Termin. Die Rechnung ist danach abgeschlossen, außer es stehen noch andere Positionen offen.

![Termin mit dem Abschnitt Anzahlung und dem Knopf Anzahlung retournieren](images/app/termin-anzahlung-retournieren.png)

## Wenn noch anderes auf dem Beleg steht {#anderes}

Auf dem Anzahlungsbeleg steht vielleicht auch ein Produkt, eine zweite Anzahlung oder Trinkgeld. Dann lehnt AISPA Studio das Retournieren ab. Es entsteht kein Beleg. So geht es dann:

1. An der Kassa den Anzahlungsbeleg mit **Stornieren** aufheben.
2. Auf der offenen Rechnung die Zeile der Anzahlung entfernen, die zurückgeht.
3. Den Rest neu kassieren.

Kommt nur Trinkgeld dazu, endet der Ablauf nach dem zweiten Schritt. Trinkgeld allein lässt sich nicht kassieren.

## Stand der Anzahlung {#stand}

Bei einer Anzahlung über den Zahlungsanbieter lesen alle mit Kalender den Stand am Termin. Ein Beispiel: „Bezahlt, Anzahlungsbeleg erstellt“ mit Betrag und Prozent. Ab 100 % heißt der Abschnitt **Vorauszahlung**.

Eine Anzahlung entsteht auf drei Wegen:

- bei der Online-Buchung,
- mit **Anzahlung per Link** aus dem Terminfenster, siehe [Verlauf eines Termins](hilfe:kalender-termin-verlauf#ausfallgebuehr),
- an der Kassa mit **Anzahlung kassieren …** aus dem Terminfenster.

## Anzahlung an der Kassa kassieren {#kassieren}

1. Im Kalender den Termin öffnen und **Anzahlung kassieren …** wählen.
2. Den Betrag prüfen oder eingeben. Er darf den Preis nicht übersteigen.
3. **Rechnung anlegen** wählen. Die Kassa zeigt eine Rechnung nur mit der Anzahlung.
4. Die Rechnung wie gewohnt kassieren.

Vorgeschlagen ist der Prozentsatz der Behandlung, sonst der des Standorts. Ohne Prozentsatz bleibt das Feld leer.

Der Knopf steht nur bei künftigen, gebuchten Terminen und nur mit Verbindung. Er fehlt bei vorhandener Anzahlung, bei angeforderter oder hinterlegter Karte und bei Treatwell-Vorauszahlung. Eine Anzahlung nicht als Gutschein und nicht als Einlage buchen.

Nach dem Storno des Anzahlungsbelegs mit **Stornieren** zuerst die offene Anzahlungszeile entfernen. Erst dann erscheint der Knopf wieder.

Danach steht am Termin „Anzahlung bezahlt“ mit Betrag, Zeitpunkt und Beleg. Das sehen alle, die buchen dürfen. Manager und Inhaber sehen stattdessen Betrag, Zahlungsweg und Beleg.

## Im Einzelplatz {#einzelplatz}

Der Knopf **Anzahlung retournieren …** steht auch ohne das Modul Online-Buchung am Termin. Das Geld geht auf demselben Weg zurück. Nur die Erstattung einer Online-Zahlung gehört zum Modul.

## Wer darf das {#rechte}

Eine Anzahlung retournieren nur **Manager und Inhaber**.

- Die Standortleitung und die Rezeption sehen den Knopf nicht. AISPA Studio lehnt den Aufruf ab mit „Eine Anzahlung retournieren nur Inhaber und Manager“.
- Dasselbe gilt für das **Storno des Anzahlungsbelegs** an der Kassa. Den Anzahlungsbeleg hebt nur die Leitung auf.
- Bei Standortleitung und Rezeption ist „Stornieren“ gesperrt. Der Hinweis am Knopf sagt „Anzahlungsbelege storniert nur die Leitung.“ Mehr dazu unter [Beleg stornieren](hilfe:kassa-beleg-stornieren#rechte).
- Die automatische Rückzahlung bei einer Absage wegen einer Schließzeit läuft weiter. Das gilt auch, wenn die Standortleitung die Absage auslöst.
- **Spa sagt ab** dürfen alle wählen, die stornieren dürfen, also auch Rezeption und Standortleitung. Dann geht die online bezahlte Anzahlung zurück.

## Gut zu wissen {#hinweise}

- Eine **verrechnete** Anzahlung ist beim Beleg der Behandlung schon abgezogen. Retournieren geht dann nicht. Zuerst den Beleg der Behandlung stornieren, dann steht die Anzahlung wieder bereit.
- **Vorauszahlungen bei Treatwell** (Buchungsportal im Internet) erstattet die Rezeption dort. Die Kassa kennt sie nicht als Anzahlung.
- Jede Rückzahlung hat genau einen Storno-Beleg. Ein zweites Mal geht die Rückzahlung nicht.
- Hat der Gast **bar** angezahlt, geht das Geld bar zurück.
- Bei Barzahlung sagt die Absage wegen einer Schließzeit dem Gast in seiner Sprache: „Sie erhalten den Betrag von 30,00 € bar an der Rezeption zurück“. Bei anderen Zahlungswegen steht dort „auf dem Zahlungsweg der Einzahlung“.
- Der Zahlungsweg steht im Hinweis am Termin, zum Beispiel „Storno-Beleg K1 Nr. 13 vom …, zurück: Bar“. Er steht auch im Protokoll der Schließzeit.
