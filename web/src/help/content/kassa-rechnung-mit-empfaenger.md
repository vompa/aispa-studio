---
art: ablauf
bereich: Kassa
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: kassa
stichwoerter: Firmenrechnung, Rechnung mit Empfänger, Rechnung auf Firma, UID, Umsatzsteuer-ID, VIES, Rechnungsadresse, Firmenkunde, Gutschein für Mitarbeiter, Kleinbetragsrechnung, invoice, company invoice, VAT ID, Rechnung per Mail, Rechnung schicken, Rechnung als PDF, Rechnung speichern, Kopie, email invoice, invoice PDF
---
# Rechnung mit Empfänger

Ein Beleg wird zur Rechnung an eine Firma, wenn man Name, Anschrift und gegebenenfalls UID-Nummer des Empfängers ergänzt. Das geht nach dem Bezahlen oder später unter „Belege“, einmal je Beleg.

## Schritte {#schritte}

1. Nach dem Bezahlen steht unter dem Beleg „Rechnung mit Empfänger“. Später: oben **Belege** wählen und links den Beleg anklicken. Dort steht derselbe Block.
2. Auf **Empfänger erfassen** klicken. Rechts öffnet sich die Seitenleiste „Rechnung mit Empfänger“, im Kopf steht die Belegnummer.
3. „Name oder Firma“, „Straße und Nr.“, „PLZ“ und „Ort“ ausfüllen. „Zusatz“ (z. B. Abteilung oder Stiege) und „Land“ sind frei; bleibt „Land“ leer, gilt Inland. Bei Bedarf die „UID-Nummer“ eintragen, z. B. ATU12345678.
4. Optional auf **UID prüfen** klicken. VIES ist der Prüfdienst der EU für UID-Nummern. Die Kassa fragt dort ab und zeigt z. B. „UID gültig: … · Abfrage …“; leere Felder für Name und Anschrift füllt sie aus der Antwort. Die Abfragenummer ist der Nachweis der Prüfung, den das Finanzamt sehen will. Schlägt die Prüfung fehl (etwa wegen einer ungültigen Form der Nummer), steht der Grund direkt unter dem Feld „UID-Nummer“.
5. Unten in der Leiste auf **Empfänger übernehmen** klicken (oder Strg+S). Die Knöpfe stehen fest am Fuß der Leiste und bleiben sichtbar, auch wenn die Felder rollen.
6. Die Kassa fragt „Empfänger übernehmen?“ und zeigt Name, Anschrift mit Land und UID. **Übernehmen** schließt ab, **Zurück** führt mit allen Eingaben zur Leiste zurück. Ist eine UID eingetragen, aber nicht gültig geprüft, steht dazu „Die UID ist nicht geprüft.“, und die Knöpfe heißen **Trotzdem übernehmen** und **Zurück und prüfen**; der zweite führt zu **UID prüfen**.
7. Der Titel wechselt auf „Rechnung Nr. <Kassa>-<Nummer>“, und die Meldung „Rechnung Nr. … ausgestellt an …“ ersetzt den Einstieg. Mit **Rechnung drucken** druckt die Kassa die Rechnung; gedruckt wird nur auf Klick.
8. Die Rechnung als PDF speichern oder dem Gast per Mail schicken, siehe [Rechnung als PDF](hilfe:kassa-rechnung-mit-empfaenger#pdf). Der Bondrucker druckt sie wie jeden Beleg, siehe [Belege drucken](hilfe:kassa-beleg-drucken).

![Seitenleiste „Rechnung mit Empfänger“ neben dem Beleg, mit Belegnummer im Kopf, getrennten Anschriftfeldern und den Knöpfen Empfänger übernehmen und Abbrechen am Fuß](images/app/kassa-rechnung-leiste-belegnummer.png)

Mit **Abbrechen**, dem Kreuz oder Esc schließt die Leiste, ohne etwas zu speichern. Steht der Cursor in einem Feld, nimmt Esc zuerst nur die Eingabe in diesem Feld zurück; zum Schließen mit Esc zuerst per Tab aus dem Feld gehen. Der Fokus geht zurück auf **Empfänger erfassen**. Hat man etwas getippt oder geändert, fragt die Kassa vorher „Eingaben verwerfen?“: **Verwerfen** schließt die Leiste, **Weiter bearbeiten** lässt sie offen. Dieselbe Frage kommt, wenn man bei offener Leiste einen anderen Beleg anklickt, den Beleg schließt, den Reiter wechselt, im Reiter „Belege“ den Tag davor oder danach wählt oder von außen einen Beleg oder eine Rechnung öffnet (zum Beispiel „Beleg anzeigen“ im Verlauf oder „Kassieren“ im Kalender); bei **Weiter bearbeiten** bleibt alles, wie es war. Ohne Änderung schließt die Leiste still. Eine Ausnahme: Beim Wechsel der Kassa oder des Standorts endet die Erfassung ohne Frage.

![Rückfrage „Empfänger übernehmen?“ mit Name, Anschrift, dem Hinweis „Die UID ist nicht geprüft.“ und den Knöpfen Trotzdem übernehmen und Zurück und prüfen](images/app/kassa-rechnung-rueckfrage.png)

![Rechnung mit Empfänger und UID](images/app/kassa-rechnung.png)

## Empfänger bei der Kundin merken {#merken}

Hat der Beleg einen Gast, belegt die Kassa die Felder mit dem Rechnungsempfänger aus seiner Kundenkartei vor; „Land“ bleibt im Inland leer; liegt die Kundenanschrift in einem anderen Land, steht dort dessen Name, z. B. „Schweiz“. Ist das Land unbekannt, steht der Ländercode, z. B. „NO“. Das Feld lässt sich ändern. Der Haken „Bei … als Rechnungsempfänger merken“ (vorausgewählt) speichert neue oder geänderte Angaben dort, damit sie beim nächsten Mal schon dastehen. Siehe [Kundin bearbeiten](hilfe:kunden-bearbeiten#rechnungsempfaenger).

## Rechnung als PDF {#pdf}

Sobald der Beleg einen Empfänger hat, erzeugen **A4 drucken**, **PDF speichern** und **Per Mail senden** unter dem Beleg eine Rechnung statt des Belegs. Der Knopfblock ist derselbe wie beim Beleg: [Belege ansehen und drucken](hilfe:kassa-beleg-drucken#pdf).

![Beleg mit Empfänger und den Zeilen „UID geprüft am … (VIES): gültig“ und „Abfragenummer“ unter der UID](images/app/kassa-rechnung-uid-nachweis.png)

![Rechnung als PDF mit Rechnung an, Leistungsdatum, Positionen, Steuersatz, Zahlung und QR-Code](images/app/rechnung-als-pdf.png)

- Der Titel heißt „Rechnung Nr. <Kassa>-<Nummer>“, die Datei `Rechnung-<Kassa>-<Nummer>.pdf`.
- „Rechnung an“ nennt Firma, Anschrift und UID des Empfängers, dazu stehen „Rechnungs- und Leistungsdatum“, die Positionen mit Steuersatz und der QR-Code „Signierter Belegcode (RKSV)“.
- Hat der Empfänger eine UID und war die VIES-Prüfung gültig, stehen unter der UID die Zeilen „UID geprüft am TT.MM.JJJJ (VIES): gültig“ und, wenn vorhanden, „Abfragenummer: …“. Das gilt für Rechnung, Bon, A4, PDF und den Mailanhang. Ohne gültigen Nachweis steht keine Zeile auf dem Ausdruck.
- Ein Nachdruck aus dem Reiter „Belege“ trägt den Vermerk „Kopie“. Auch Nachdrucke früherer Rechnungen tragen die Nachweiszeilen, sobald zu ihnen ein gültiger Nachweis gehört.
- Beim Senden lautet der Betreff „Ihre Rechnung Nr. … von <Spa>“. Der Vermerk „Per Mail gesendet an … am … von …“ steht unter dem Beleg und bleibt auch beim späteren Öffnen der Rechnung sichtbar.
- Zu Stornobelegen und stornierten Belegen gibt es keine Rechnung; der Stornobeleg selbst lässt sich als PDF speichern.

## Gut zu wissen {#hinweise}

- Über der Grenze für Kleinbetragsrechnungen (Österreich 400 €, Deutschland 250 €, Schweiz 400 CHF) zeigt die Kassa gelb (als Warnung): „Über …: Für ein Unternehmen braucht die Rechnung Name und Anschrift des Empfängers.“
- Über 10.000 € ist die UID-Nummer Pflicht.
- Eine gültige VIES-Abfrage wird als Nachweis an die Rechnung gehängt, wenn die UID gleich geblieben ist. Fehlt der Nachweis, steht unter dem Belegpapier „UID nicht geprüft“; auf dem Ausdruck erscheint dazu nichts. Die Abfragenummer gibt es nur, wenn in den [Firmendaten](hilfe:firmendaten#uid) die eigene UID hinterlegt ist. Antwortet VIES nicht, steht „VIES hat nicht geantwortet; später nochmals prüfen.“; die Rechnung geht trotzdem.
- Der Empfänger lässt sich nur einmal ergänzen; die Leiste warnt „Nach dem Übernehmen nicht mehr änderbar.“ Bei einem Fehler den Beleg [stornieren](hilfe:kassa-beleg-stornieren) und neu kassieren.
- Zu Stornobelegen und stornierten Belegen gibt es keine Rechnung.
- Die Unternehmensangaben des Spas (Firmenwortlaut, UID, Firmenbuch) kommen aus den [Firmendaten](hilfe:firmendaten#unternehmen).
