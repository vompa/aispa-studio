---
art: ablauf
bereich: Kassa
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: kassa
stichwoerter: Firmenrechnung, Rechnung mit Empfänger, Rechnung auf Firma, UID, Umsatzsteuer-ID, VIES, Rechnungsadresse, Firmenkunde, Gutschein für Mitarbeiter, Kleinbetragsrechnung, invoice, company invoice, VAT ID, Rechnung per Mail, Rechnung schicken, Rechnung als PDF, Rechnung speichern, Kopie, email invoice, invoice PDF
---
# Rechnung mit Empfänger

Aus einem Beleg entsteht eine Rechnung an eine Firma. Dazu Name, Anschrift und bei Bedarf die UID-Nummer des Empfängers ergänzen.

Das geht nach dem Bezahlen oder später unter „Belege“, einmal je Beleg.

## Schritte {#schritte}

1. Nach dem Bezahlen steht unter dem Beleg „Rechnung mit Empfänger“.
   Später: Oben **Belege** wählen und links den Beleg anklicken. Dort steht derselbe Block.
2. Auf **Empfänger erfassen** klicken. Rechts öffnet sich die Seitenleiste „Rechnung mit Empfänger“. Im Kopf steht die Belegnummer.
3. „Name oder Firma“, „Straße und Nr.“, „PLZ“ und „Ort“ ausfüllen. „Zusatz“ (zum Beispiel Abteilung oder Stiege) und „Land“ sind frei. Bleibt „Land“ leer, gilt Inland.
   Bei Bedarf die „UID-Nummer“ eintragen, zum Beispiel ATU12345678. Die UID-Nummer ist die Umsatzsteuer-Identifikationsnummer.
4. Wenn gewünscht, auf **UID prüfen** klicken. VIES ist der Prüfdienst der EU für UID-Nummern. Die Kassa fragt dort ab und zeigt zum Beispiel „UID gültig: … · Abfrage …“.
   Leere Felder für Name und Anschrift füllt die Kassa aus der Antwort. Die Abfragenummer ist der Nachweis der Prüfung, den das Finanzamt sehen will.
   Schlägt die Prüfung fehl, steht der Grund direkt unter dem Feld „UID-Nummer“. Ein Beispiel für einen Grund: eine ungültige Form der Nummer.
5. Unten in der Leiste auf **Empfänger übernehmen** klicken oder Strg+S drücken. Die Knöpfe stehen fest am Fuß der Leiste und bleiben sichtbar. Reicht der Platz nicht, bekommen die Felder darüber eine eigene Bildlaufleiste.
6. Die Kassa fragt „Empfänger übernehmen?“ und zeigt Name, Anschrift mit Land und UID. **Übernehmen** schließt ab. **Zurück** führt mit allen Eingaben zur Leiste zurück.
   Ist eine UID eingetragen, aber nicht gültig geprüft, steht dazu „Die UID ist nicht geprüft.“ Die Knöpfe heißen dann **Trotzdem übernehmen** und **Zurück und prüfen**. **Zurück und prüfen** führt zu **UID prüfen**.
7. Der Titel wechselt auf „Rechnung Nr. <Kassa>-<Nummer>“. Die Meldung „Rechnung Nr. … ausgestellt an …“ ersetzt den Einstieg.
   Mit **Rechnung drucken** druckt die Kassa die Rechnung. Die Kassa druckt nur auf Klick.
8. Die Rechnung als PDF speichern oder dem Gast per Mail schicken, siehe [Rechnung als PDF](hilfe:kassa-rechnung-mit-empfaenger#pdf). Der Bondrucker druckt die Rechnung wie jeden Beleg, siehe [Belege drucken](hilfe:kassa-beleg-drucken).

![Seitenleiste „Rechnung mit Empfänger“ neben dem Beleg, mit Belegnummer im Kopf, getrennten Anschriftfeldern und den Knöpfen Empfänger übernehmen und Abbrechen am Fuß](images/app/kassa-rechnung-leiste-belegnummer.png)

Mit **Abbrechen**, dem Kreuz oder Esc schließt die Leiste, ohne etwas zu speichern. Steht der Cursor in einem Feld, nimmt Esc zuerst nur die Eingabe dort zurück. Zum Schließen mit Esc zuerst mit Tab aus dem Feld gehen. Nach dem Schließen geht der Fokus zurück auf **Empfänger erfassen**.

Nach einer Eingabe oder Änderung fragt die Kassa vorher „Eingaben verwerfen?“. **Verwerfen** schließt die Leiste. **Weiter bearbeiten** lässt die Leiste offen. Dieselbe Frage kommt bei offener Leiste auch in diesen Fällen:

- einen anderen Beleg anklicken,
- den Beleg schließen,
- den Reiter wechseln,
- im Reiter „Belege“ den Tag davor oder danach wählen,
- von außen einen Beleg oder eine Rechnung öffnen. Beispiele: „Beleg anzeigen“ im Verlauf, „Kassieren“ im Kalender.

Bei **Weiter bearbeiten** bleibt alles, wie es war. Ohne Änderung schließt die Leiste ohne Frage. Eine Ausnahme: Beim Wechsel der Kassa oder des Standorts endet die Erfassung ohne Frage.

![Rückfrage „Empfänger übernehmen?“ mit Name, Anschrift, dem Hinweis „Die UID ist nicht geprüft.“ und den Knöpfen Trotzdem übernehmen und Zurück und prüfen](images/app/kassa-rechnung-rueckfrage.png)

![Rechnung mit Empfänger und UID](images/app/kassa-rechnung.png)

## Empfänger bei der Kundin merken {#merken}

Hat der Beleg einen Gast, belegt die Kassa die Felder vor. Die Werte kommen vom Rechnungsempfänger in der Kundenkartei des Gastes.

- Im Inland bleibt „Land“ leer.
- Liegt die Kundenanschrift in einem anderen Land, steht bei „Land“ dessen Name, zum Beispiel „Schweiz“.
- Ist das Land unbekannt, steht der Ländercode, zum Beispiel „NO“.

Das Feld „Land“ ist änderbar. Der Haken „Bei … als Rechnungsempfänger merken“ ist vorausgewählt. Der Haken speichert neue oder geänderte Angaben in der Kundenkartei. Beim nächsten Mal stehen die Angaben dann schon da. Siehe [Kundin bearbeiten](hilfe:kunden-bearbeiten#rechnungsempfaenger).

## Rechnung als PDF {#pdf}

Unter dem Beleg stehen die Knöpfe **A4 drucken**, **PDF speichern** und **Per Mail senden**. Hat der Beleg einen Empfänger, erzeugen diese Knöpfe eine Rechnung statt des Belegs. Der Knopfblock ist derselbe wie beim Beleg: [Belege ansehen und drucken](hilfe:kassa-beleg-drucken#pdf).

![Beleg mit Empfänger und den Zeilen „UID geprüft am … (VIES): gültig“ und „Abfragenummer“ unter der UID](images/app/kassa-rechnung-uid-nachweis.png)

![Rechnung als PDF mit Rechnung an, Leistungsdatum, Positionen, Steuersatz, Zahlung und QR-Code](images/app/rechnung-als-pdf.png)

- Der Titel heißt „Rechnung Nr. <Kassa>-<Nummer>“. <Kassa> ist die Kassen-ID, in Deutschland gekürzt. Die Datei heißt `Rechnung-<Kassa>-<Nummer>.pdf`.
- „Rechnung an“ nennt Firma, Anschrift und UID des Empfängers. Dazu stehen „Rechnungs- und Leistungsdatum“ und jede Position (eine Zeile der Rechnung) mit Steuersatz.
- Die Rechnung zeigt auch den QR-Code „Signierter Belegcode (RKSV)“. Die RKSV ist die Vorschrift für Registrierkassen in Österreich.
- Hat der Empfänger eine UID mit gültiger VIES-Prüfung, steht unter der UID „UID geprüft am TT.MM.JJJJ (VIES): gültig“. Gibt es eine Abfragenummer, steht dort auch „Abfragenummer: …“. Das gilt für Rechnung, Bon, A4, PDF und den Mailanhang.
- Ohne gültigen Nachweis steht keine Zeile auf dem Ausdruck.
- Ein Nachdruck aus dem Reiter „Belege“ trägt den Vermerk „Kopie“. Auch Nachdrucke früherer Rechnungen tragen die Nachweiszeilen, sobald zu ihnen ein gültiger Nachweis gehört.
- Beim Senden lautet der Betreff „Ihre Rechnung Nr. … von <Spa>“. Unter dem Beleg steht dann der Vermerk „Per Mail gesendet an … am … von …“. Der Vermerk bleibt auch beim späteren Öffnen der Rechnung sichtbar.
- Zu Stornobelegen und stornierten Belegen gibt es keine Rechnung. Ein Stornobeleg ist ein Gegenbeleg, der einen Beleg aufhebt. Für den Stornobeleg selbst gibt es **PDF speichern**.

## Gut zu wissen {#hinweise}

- Über der Grenze für Kleinbetragsrechnungen zeigt die Kassa eine gelbe Warnung. Die Grenze: Österreich 400 €, Deutschland 250 €, Schweiz 400 CHF. Die Warnung lautet „Über …: Für ein Unternehmen braucht die Rechnung Name und Anschrift des Empfängers.“
- Über 10.000 € ist die UID-Nummer Pflicht.
- Bei unveränderter UID hängt AISPA Studio eine gültige VIES-Abfrage als Nachweis an die Rechnung.
- Fehlt der Nachweis, steht unter dem Belegpapier „UID nicht geprüft“. Auf dem Ausdruck erscheint dazu nichts.
- Die Abfragenummer gibt es nur, wenn in den [Firmendaten](hilfe:firmendaten#uid) die eigene UID eingetragen ist.
- Antwortet VIES nicht, steht „VIES hat nicht geantwortet; später nochmals prüfen.“ Die Rechnung geht trotzdem.
- Das Ergänzen des Empfängers geht nur einmal. Die Leiste warnt „Nach dem Übernehmen nicht mehr änderbar.“ Bei einem Fehler den Beleg [stornieren](hilfe:kassa-beleg-stornieren) und neu kassieren.
- Zu Stornobelegen und stornierten Belegen gibt es keine Rechnung.
- Die Unternehmensangaben des Spas kommen aus den [Firmendaten](hilfe:firmendaten#unternehmen): Firmenwortlaut, UID und Firmenbuch.
