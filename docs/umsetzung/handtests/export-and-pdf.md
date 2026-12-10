# Handtests: Export, Import und PDF-Ausgaben

Start: `dotnet run --project src/AispaStudio.AppHost` mit Beispieldaten; im Aspire-Dashboard die Ressource `windows-app` starten und als Inhaberin anmelden, Standort der Beispieldaten. Mails landen im Postfach Mailpit. Abweichungen (Rolle, Drucker, Handy) stehen am Abschnitt. Listen und Dokumente stehen heute in den Masken im Menü **Ausgabe** (Kassa, Wochenplan, Zeiten, Berichte) oder im Knopf **Exportieren** (Kunden, Lager); die Schritte nennen den heutigen Weg.

## Kunden: Export

Start für diesen Abschnitt: **Kunden** öffnen, als Inhaberin.

1. Im Suchfeld „hu“ eingeben, im Kopf **Exportieren** › **Excel** wählen und speichern.
Expected: Der Speicherdialog schlägt `Kunden_<Datum>.xlsx` vor; unten steht kurz „Gespeichert: Kunden_<Datum>.xlsx“. In Excel stehen nur die Treffer der Suche, Kopfzeile fett mit Filter, Geburtstag als Datum; es gibt die Spalte „Vermerk“, aber keine Wünsche, Gesundheit, Rabatt oder Rechnung.
Quelle: #056.1 (Export/Import B) · Stand: nicht bestanden: nach einem Seitenwechsel öffnet kein Speicherdialog, ohne Meldung (08.12.2026)

2. **Exportieren** › **CSV** speichern und die Datei in Excel per Doppelklick öffnen.
Expected: Umlaute sind richtig, die Spalten sind getrennt (Strichpunkt), das Datum steht als TT.MM.JJJJ.
Quelle: #056.2 (Export/Import B) · Stand: offen

3. **Exportieren** › **vCard** speichern und die Datei in Outlook (oder Kontakte) importieren. Dann einen Gast wählen, im Menü **…** › **Kontakt als vCard** wählen und die Datei öffnen.
Expected: Je Gast ein Kontakt mit Name, Telefon, E-Mail, Geburtstag und Anschrift. Beim einzelnen Gast zeigt Outlook den einen Kontakt; der Dateiname ist `Kontakt_<Nachname>.vcf`.
Quelle: #056.3, #056.4 (Export/Import B) · Stand: offen

4. In der Karte im Abschnitt **Werbung per Mail** den Stift klicken, **Ja** wählen, **Speichern** klicken und in der Rückfrage „Hat der Gast zugestimmt?“ **Erfassen** wählen.
Expected: Die Rückfrage nennt die Newsletter-Liste und „mündlich oder schriftlich zugestimmt“; danach zeigt der Abschnitt „Ja, am Empfang erfasst am <heute> von <Name>“, unten steht kurz „Werbe-Einwilligung gespeichert“; unter **Änderungen** steht „Werbe-Einwilligung: ja von <Name>“.
Quelle: #056.5 (Export/Import B) · Stand: offen

5. Die Suche leeren und **Exportieren** › **Newsletter-Liste** speichern.
Expected: Die Datei enthält nur Gäste mit „Ja“, Spalten E-Mail, Vorname, Nachname, Sprache, Anrede.
Quelle: #056.6 (Export/Import B) · Stand: offen

6. **Exportieren** › **Portal-CSV** speichern und im Editor öffnen.
Expected: Erste Zeile `First name,Last name,Email,Mobile,Date of birth,Notes,Marketing consent`, getrennt mit Komma, Geburtstag als JJJJ-MM-TT.
Quelle: #056.7 (Export/Import B) · Stand: offen

## Kunden: Import

Start für diesen Abschnitt: **Kunden** öffnen, als Inhaberin; die Beispieldatei `docs/beispiele/kunden-import-beispiel.xlsx` bereithalten.

7. In der Kopfzeile **…** › **Kunden importieren …** wählen und die Beispieldatei öffnen.
Expected: Schritt 2 „Spalten zuordnen“: links die neun Spalten der Datei mit Beispielwerten, rechts vorgeschlagen Vorname, Nachname, E-Mail, Telefon, Geburtstag, Straße, PLZ, Ort, Werbe-Einwilligung; Datumsformat vorbelegt (bei der Beispieldatei JJJJ-MM-TT).
Quelle: #059.1 (Export/Import E) · Stand: gesehen 08.12.2026

8. Bei „Nachname“ „nicht importieren“ wählen und **Weiter** klicken.
Expected: **Weiter** ist gesperrt; am Feld „Zuordnung“ steht „Nachname fehlt. Bitte die Spalte mit dem Nachnamen zuordnen.“ Wieder „Nachname“ wählen.
Quelle: #059.2 (Export/Import E) · Stand: gesehen 08.12.2026

9. **Weiter** klicken, dann **Fehlerzeilen als Excel …** speichern und öffnen.
Expected: Schritt 3 zeigt „4 neu, 1 Dublette, 2 fehlerhaft“; die Dublette „Lena Beispiel“ mit „doppelt in der Datei (Zeile 2)“ und der Wahl **Überspringen** oder **Ergänzen**; fehlerhaft „Mia Demo“ (Geburtstag kein Datum) und Zeile 8 (Nachname fehlt). Die Excel-Datei hat die Spalten Zeile, Grund und die Spalten der Datei, zwei Zeilen.
Quelle: #059.3, #059.4 (Export/Import E) · Stand: gesehen 08.12.2026

10. Bei der Dublette **Ergänzen** wählen, **Weiter** und **Probelauf starten** klicken.
Expected: Im Dialog „Probelauf: 4 neu, 1 ergänzt, 0 übersprungen, 2 fehlerhaft. Es wurde nichts gespeichert.“; in der Kundenliste ist noch niemand neu.
Quelle: #059.5 (Export/Import E) · Stand: gesehen 08.12.2026

11. **Importieren** klicken.
Expected: Der Dialog schließt, Hinweis „Import: 4 neu, 1 ergänzt, 0 übersprungen, 2 fehlerhaft“; die Kundenliste zeigt Lena Beispiel, Paul Probe, Sophie Muster und Jonas Erfunden. In der Karte von Lena Beispiel steht im Verlauf „Angelegt beim Import von …“ und unter „Werbung per Mail“ eine Einwilligung aus dem Import; bei Paul Probe keine.
Quelle: #059.6 (Export/Import E) · Stand: gesehen 08.12.2026 (Einwilligung bei Paul Probe nicht angesehen)

12. Dieselbe Datei noch einmal importieren bis Schritt 3 („Weiter“), dann abbrechen.
Expected: Die vier Gäste sind jetzt Dubletten im Bestand („gleicher Nachname und gleiche Telefonnummer wie …“ bzw. „… E-Mail-Adresse wie …“).
Quelle: #059.7 (Export/Import E) · Stand: gesehen 08.12.2026

## Kunden: Auskunft und Stammblatt

Start für diesen Abschnitt: als Rezeption anmelden; ein Gast mit Terminen, Zahlungen, Anamnese-Bogen, Adresse, Wünschen und ein paar erledigten Besuchen.

13. **Kunden** öffnen, einen Gast mit Terminen, Zahlungen und (wenn vorhanden) Anamnese wählen, im Menü **…** **Auskunft als PDF** klicken, **PDF speichern**.
Expected: Unter dem Kopf der Karte erscheint „Auskunft über gespeicherte Daten“ mit „Drucken“ und „PDF speichern“ (ohne „Per Mail senden“), darunter nach dem Speichern „Gespeichert: Auskunft-….pdf“. Das PDF zeigt Stammdaten, Kontakt, Wünsche und Vermerke, Termine mit Status, Zahlungen, Gutscheine auf den Namen, Online-Konto, Gesundheitsangaben (mit Recht die Antworten des Bogens) und den Verlauf der Änderungen; Seitenumbruch mit wiederholter Kopfzeile, „Seite n von m“. Wählt man einen anderen Gast, schließt die Karte.
Quelle: #062.5 (PDF-Ausgaben C) · Stand: offen

14. Bei einer Kundin im Menü **…** **Stammblatt als PDF** wählen und speichern.
Expected: Die Karte „Stammblatt“ mit „Drucken“ und „PDF speichern“ erscheint (ohne Senden); ein Wechsel der Kundin schließt sie. PDF `Stammblatt-<Name>.pdf`: Kontakt mit Anschrift, Wünsche und Vermerke, „Nächste Termine“ (höchstens 5, nicht stornierte), „Letzte Besuche“ (die letzten 5 erledigten); keine Anamnese-Antworten, bei vorhandenem Bogen nur „Gesundheitsangaben: vorhanden, Auskunft durch die Leitung“.
Quelle: #064.4 (PDF-Ausgaben E) · Stand: offen

## Kalender: Terminliste und Kalenderdateien

Start für diesen Abschnitt: als Inhaberin, **Kalender** in der Wochenansicht.

15. Am Knopf **Termin** den Pfeil klicken und **Terminliste exportieren …** wählen. Dann „Bis“ auf einen Tag vor „Von“ setzen und **Exportieren** klicken.
Expected: Der Dialog „Terminliste exportieren?“ zeigt Von und Bis mit Montag und Sonntag der gezeigten Woche, Excel ist gewählt, der Fokus liegt auf **Exportieren**. Mit „Bis“ vor „Von“ bleibt der Dialog offen, unter „Bis“ steht „Bis liegt vor Von.“.
Quelle: #057.1, #057.2 (Export/Import C) · Stand: gesehen 08.12.2026

16. „Bis“ wieder auf Sonntag setzen, **Exportieren** klicken und die Datei speichern.
Expected: Der Speicherdialog schlägt `Termine_<Montag>.xlsx` vor; unten steht kurz „Gespeichert: …“. In Excel: Tag als Datum, Beginn und Ende als Uhrzeit, Preis als Betrag, Status deutsch (Gebucht, Erledigt …), dazu die Spalte „Notiz“.
Quelle: #057.3 (Export/Import C) · Stand: nicht bestanden: nach einem Seitenwechsel schließt der Dialog, kein Speicherdialog, keine Meldung (08.12.2026)

17. Einen Termin öffnen, im Panel **Mehr** aufklappen und **Kalenderdatei …** wählen; die Datei speichern und in Outlook (oder Apple Kalender, Google Kalender) öffnen, danach dieselbe Datei ein zweites Mal öffnen.
Expected: Ein Termin mit Behandlung als Titel und dem Standort als Ort, zur richtigen Ortszeit, mit Erinnerung einen Tag vorher; kein Name der Person. Bei einer Buchung für einen Spa-Tag stehen alle Teile des Gastes als einzelne Termine darin. Beim zweiten Öffnen ersetzt der Kalender den Termin, statt ihn doppelt einzutragen.
Quelle: #057.4, #057.5 (Export/Import C) · Stand: offen

## Kalender: Bestätigung, Tagesplan und Warteliste

Start für diesen Abschnitt: als Rezeption anmelden; im Standort Anschrift, Stornofrist und Hinweistext eingetragen, bei einer Behandlung der Gästehinweis „Bitte Badekleidung mitbringen.“, ein Gast mit Mailadresse und einem Termin; im Kalender für heute Termine bei mindestens zwei Personen und eine Pause, auf der Warteliste zwei Wünsche (einer mit Telefonnummer).

18. Den Termin im Kalender anklicken, im Seitenpanel **Mehr** aufklappen und **Bestätigung …** klicken; dann **PDF speichern** klicken, speichern und die Datei öffnen.
Expected: Unter „Mehr“ erscheint die Karte „Terminbestätigung“ mit „Drucken“, „PDF speichern“ und „Per Mail senden“; ein zweiter Klick auf „Bestätigung …“ schließt sie. Bei einem stornierten Termin fehlt der Knopf. Vorschlag `Terminbestätigung-<TT-MM-JJJJ>.pdf`; Titel „Terminbestätigung“, Gast, Tag mit Wochentag, Tabelle mit Zeit, Behandlung, Dauer, nur dem Vornamen der Person und Preis, „Wo“ mit Standort und Anschrift, „Absagen“ mit Datum und Uhrzeit der Stornofrist und dem Hinweistext, „Was mitbringen“ mit dem Gästehinweis; unten „Erstellt am … von <Vorname>“.
Quelle: #062.1, #062.2 (PDF-Ausgaben C) · Stand: offen

19. **Per Mail senden** klicken, Adresse und Betreff ansehen, **Senden**; danach im Panel **Verlauf** aufklappen.
Expected: Die Adresse aus der Kundenkarte ist vorbelegt, Betreff „Ihre Terminbestätigung: <Behandlung> am <TT.MM.JJJJ>“; Toast „Gesendet an …“; im Verlauf steht oben „Bestätigung per Mail an … gesendet von <Vorname>“ (ein schon geöffneter Verlauf lädt von selbst neu). Im Postfach (Mailpit) liegt die Mail mit dem PDF im Anhang.
Quelle: #062.3 (PDF-Ausgaben C) · Stand: offen

20. Ein Paar oder einen Spa-Tag mit zwei Teilen buchen und die Bestätigung eines Teils speichern.
Expected: Beide Teile stehen in der Tabelle, mit Spalte „Gast“ und einer Zeile „Summe“.
Quelle: #062.4 (PDF-Ausgaben C) · Stand: offen

21. Im Kalender **+ Termin ▾** öffnen und **Tagesplan drucken …** wählen; **PDF speichern** (Team), die Datei öffnen; danach „Räume“ wählen und noch einmal speichern.
Expected: Unter dem Knopf erscheint die Karte „Tagesplan drucken“ mit dem Tag, der Wahl „Team“ und „Räume“ (die Ansicht des Kalenders ist vorgewählt) und den Knöpfen „Drucken“ und „PDF speichern“ (ohne „Per Mail senden“). Ein zweiter Klick auf den Menüpunkt oder das Kreuz schließt sie; ein Wechsel des Tages schließt sie ebenfalls. Vorschlag `Tagesplan-<Standort>-<JJJJ-MM-TT>.pdf`; A4 quer, Titel „Tagesplan <Wochentag>, <Datum>“, „Nach Team · n Termine“; je Person eine Spalte, Zeilen nach Beginn, in der Zelle Zeit, Gast, Behandlung und Status; Pausen und Sperrzeiten grau hinterlegt; stornierte Termine fehlen; unten „n Personen auf der Warteliste“ („1 Person“, „Niemand“). Die Raumansicht hat eine Spalte je Raum und nennt die Person hinter der Behandlung. Toast „Gespeichert: …“.
Quelle: #064.1, #064.2 (PDF-Ausgaben E) · Stand: offen

22. **Warteliste ansehen** öffnen.
Expected: Oben in der Leiste steht „Druckt die offenen Wünsche, die am <Tag> gelten.“ mit „Drucken“ und „PDF speichern“. Gespeichert: `Warteliste-<Standort>-<JJJJ-MM-TT>.pdf` mit Gast, Telefon, Wunsch, Zeitraum (darunter die Tageszeit) und Stand („Wartet“ oder „n× freien Termin gemeldet“); nur Wünsche, deren Zeitraum den Tag einschließt; ohne solche „Keine offenen Wünsche an diesem Tag.“.
Quelle: #064.3 (PDF-Ausgaben E) · Stand: offen

## Kassa: Listen, Belege und Tagesabschluss

Start für diesen Abschnitt: als Inhaberin, **Kassa** öffnen und eine Kasse wählen; einen Gast mit Mailadresse in der Kundenkarte abrechnen und bar bezahlen; einige Verkäufe (bar und Karte) und je eine Einlage und Entnahme mit Grund gebucht.

23. Im Bereich **Belege** einen Tag mit Belegen wählen, in der Kopfzeile **Ausgabe** › **Belegliste als Excel** wählen und speichern.
Expected: Der Speicherdialog schlägt `Belege_<Tag>.xlsx` vor; daneben steht „Gespeichert: …“. In Excel: Kasse, Nummer, Tag als Datum, Zeit als Uhrzeit, Zahlarten, Betrag als Betrag, Storno („storniert“ bzw. „Storno zu Nr. …“), Gast; Autofilter in der Kopfzeile.
Quelle: #058.1 (Export/Import D) · Stand: offen

24. **Ausgabe** › **Umsatz je Tag als CSV** speichern und in Excel öffnen; dann **Ausgabe** › **Gutscheinbestand als Excel** und **Ausgabe** › **Tagesabschlüsse als Excel** speichern.
Expected: CSV: Umlaute richtig, Spalten durch Strichpunkt getrennt, Beträge mit Komma. Gutscheine mit Code, Art, Wert, Rest, Gültig bis, Status und Käufer; Tagesabschlüsse mit Soll, Gezählt und Differenz.
Quelle: #058.2, #058.3 (Export/Import D) · Stand: offen

25. Unter dem Beleg in der Mitte die Knöpfe ansehen, **PDF speichern** klicken, speichern und die Datei öffnen; dann am Pfeil **PDF im Bon-Format speichern** wählen und auch diese Datei öffnen.
Expected: Zuerst „Drucken“ (Bondrucker, ohne Bondrucker gesperrt mit Hinweis auf „Geräte“), darunter „A4 drucken“, „PDF speichern“ mit Pfeil und „Per Mail senden“; alle Knöpfe weiß mit Rahmen. Vorschlag `Beleg-<Kasse>-<Nr>.pdf`; A4 mit Belegkopf, Positionen, Summe, Steuerzeile, Zahlung mit Rückgeld und QR-Code „Signierter Belegcode (RKSV)“; das Bon-Format ist 80 mm schmal mit demselben Inhalt. Unten erscheint kurz „Gespeichert: Beleg-….pdf“.
Quelle: #061.1, #061.2 (PDF-Ausgaben B) · Stand: offen

26. **Per Mail senden** klicken, Adresse und Betreff ansehen, **Senden**.
Expected: Die Adresse aus der Kundenkarte ist vorbelegt, Betreff „Ihr Beleg Nr. … von <Spa>“; danach Toast „Gesendet an …“ und unter dem Beleg „Per Mail gesendet an … am <Datum Uhrzeit> von <Vorname>“. Im Postfach (Mailpit) liegt die Mail mit dem PDF im Anhang.
Quelle: #061.3 (PDF-Ausgaben B) · Stand: offen

27. Reiter **Belege**, denselben Beleg wählen, **Empfänger erfassen** (Firma, Anschrift, UID), dann **PDF speichern**.
Expected: Vorschlag `Rechnung-<Kasse>-<Nr>.pdf`; Titel „Rechnung Nr. <Kasse>-<Nr>“, „Rechnung an“ mit Firma, Anschrift und UID, „Rechnungs- und Leistungsdatum“, darunter „Kopie“; der Vermerk der Mail aus Schritt 26 steht auch hier.
Quelle: #061.4 (PDF-Ausgaben B) · Stand: offen

28. Einen Beleg stornieren und den Stornobeleg als PDF speichern.
Expected: „Stornobeleg Nr. …“ mit dem Grund und negativen Beträgen.
Quelle: #061.5 (PDF-Ausgaben B) · Stand: offen

29. **Kassa** › Reiter **Kassenlade & Abschluss**: bei „Gezählter Bestand“ einen Betrag eintragen, der um einige Euro vom Soll abweicht, eine Notiz eintragen, **Tagesabschluss durchführen** bestätigen; dann **PDF speichern** klicken, speichern und die Datei öffnen.
Expected: Die Karte „Tagesabschluss gespeichert“ erscheint, rechts oben die Karte „Tagesabschluss als PDF“ mit „Drucken“ und „PDF speichern“ (ohne „Per Mail senden“). Vor dem Abschluss (Zwischenbericht) fehlt die Karte. Vorschlag `Tagesabschluss-<Kasse>-<JJJJ-MM-TT>.pdf`; Titel „Tagesabschluss <Kasse>“, Zeitraum, Belege von–bis mit Anzahl Verkäufe und Stornos, Summen je Zahlart mit „Umsatz gesamt“, Steuern, Kassenlade mit Soll-Bestand, gezähltem Bestand und Differenz, die Notiz, die Einlage und die Entnahme mit Grund, unten „Gezählt von“ und „Geprüft von“ als Unterschriftenzeilen; Fuß „Erstellt am … von <Vorname>“. Toast: „Gespeichert: Tagesabschluss-….pdf“.
Quelle: #063.1, #063.2 (PDF-Ausgaben D) · Stand: offen

30. Beim Tagesabschluss **Drucken** klicken.
Expected: Das PDF geht an den Standarddrucker von Windows (nicht an den Bondrucker); Toast „Gedruckt“.
Quelle: #063.3 (PDF-Ausgaben D) · Stand: Sonderumgebung: Drucker

31. In der **Kassa** einen Gutschein verkaufen (Wert 50,00 € bar), nach dem Bezahlen unter dem Beleg **Gutschein <Code> als Geschenk** ansehen und **PDF speichern**.
Expected: Unter dem Beleg ein eigener Knopfblock je Gutschein mit „Drucken“, „PDF speichern“, „Per Mail senden“. PDF `Gutschein-<Code>.pdf`: A4, Spa-Name groß, „Geschenkgutschein“, „50,00 €“, der Code mit QR-Code, „Gültig bis: ohne Befristung“, „Einlösbar in <Standorte>“, „Ausgestellt am“. Ein Behandlungsgutschein zeigt statt des Betrags die Behandlung.
Quelle: #064.5 (PDF-Ausgaben E) · Stand: offen

32. **Per Mail senden** beim Gutschein: die Adresse der Käuferin ist vorbelegt (leer, wenn der Beleg keinen Gast hat); eine eigene Adresse eintippen und bestätigen; zum Vergleich eine ungültige Adresse eintippen.
Expected: Rückfrage mit Adresse, Betreff „Ihr Gutschein von <Spa>“ und Text; nach dem Senden Toast „Gesendet an …“, die Mail kommt mit dem PDF im Anhang an; eine ungültige Adresse wird abgelehnt.
Quelle: #064.6 (PDF-Ausgaben E) · Stand: offen

33. Den verkauften Beleg stornieren und den Gutschein noch einmal als PDF speichern.
Expected: Auf dem PDF steht „Dieser Gutschein ist storniert und nicht mehr einlösbar.“.
Quelle: #064.7 (PDF-Ausgaben E) · Stand: offen

34. Mehrere Gutscheine verkauft haben (ein Wertgutschein, ein Behandlungsgutschein, ein Paket; einer eingelöst, einer storniert, einer mit Ablaufdatum in 10 Tagen, einer mit Ablaufdatum in der Vergangenheit; einer online gekauft mit Empfänger). In der Kassa **Ausgabe** › **Drucken oder als PDF speichern …** (Gruppe „Gutscheinliste · alle Gutscheine“) wählen, ohne Filter **PDF speichern** klicken, die Datei öffnen.
Expected: Die Karte „Gutscheinliste“ mit „Ausgestellt von“ und „bis“, „Status“ (Alle, aktiv, aufgebraucht, abgelaufen, storniert), „läuft in 30 Tagen ab“, „noch nicht versendet“ und „Drucken“ und „PDF speichern“ (ohne „Per Mail senden“); ein zweiter Klick auf den Menüpunkt oder das Kreuz schließt sie. `Gutscheinliste-<Standort>-<Datum>.pdf`, A4 quer: eine Zeile je Gutschein mit Code, Art, Ausgestellt, Ausgangswert, Restwert, Gültig bis („–“ ohne Ablaufdatum), Status, Käufer, Empfänger („–“ bei Kassa-Verkäufen, beim Online-Gutschein der Name), Kanal (Kassa oder Online) und Versand; unten „Offene Restwerte (Verbindlichkeit)“ mit Betrag und Zahl der aktiven Gutscheine, „Abgelaufen, noch nicht ausgebucht“ mit dem Rest des abgelaufenen, und ein Satz zur Berechnung. Bei vielen Gutscheinen läuft die Tabelle über mehrere Seiten mit wiederholtem Kopf.
Quelle: #066.1 (PDF-Ausgaben Zusatz, Gutscheinliste) · Stand: offen

35. Den Zeitraum auf heute und gestern stellen, den Status auf „aktiv“ stellen, speichern; dann „läuft in 30 Tagen ab“ ankreuzen, speichern; zuletzt ein Ende vor den Beginn setzen.
Expected: Der Pfad der Karte ändert sich mit jeder Wahl; die Kopfzeile des PDFs nennt die Auswahl („Ausgestellt 08.11.2026 bis 09.11.2026 · Status: aktiv“, „läuft in 30 Tagen ab“); mit „läuft in 30 Tagen ab“ steht nur der Gutschein mit dem Ablaufdatum in 10 Tagen darauf. Ein Ende vor dem Beginn sperrt „Drucken“ und „PDF speichern“ mit dem Hinweis „Das Ende darf nicht vor dem Beginn liegen.“.
Quelle: #066.2 (PDF-Ausgaben Zusatz, Gutscheinliste) · Stand: offen

36. Einen frisch verkauften Gutschein unter dem Beleg **Per Mail senden**, einen zweiten **Drucken** (Drucker oder PDF-Drucker), einen dritten **Übergeben** klicken; danach die Liste mit „noch nicht versendet“ drucken und die Liste ohne Filter ansehen.
Expected: Toasts „Gesendet an …“, „Druckdialog geöffnet“ und „Gutschein … als übergeben vermerkt“; mit „noch nicht versendet“ fehlen diese drei, der Rest steht darauf. In der Liste ohne Filter steht beim ersten „Mail am <Datum>“ mit „an <Adresse>“, beim zweiten „Zum Drucken geöffnet am <Datum>“, beim dritten „Übergeben am <Datum>“; beim online gekauften Gutschein „Mail am …“ an die Adresse des Käufers. Lässt sich der Druckdialog nicht öffnen, bleibt kein Vermerk.
Quelle: #066.3 (PDF-Ausgaben Zusatz, Gutscheinliste) · Stand: offen

## Lager: Listen, Inventur, Bestellung und Ablaufliste

Start für diesen Abschnitt: als Inhaberin, **Verwaltung** › **Lager**; Material mit Lieferant (Mailadresse und Lieferzeit eingetragen), eine Bestellung als Entwurf, Chargen mit Ablaufdatum in den nächsten Wochen.

37. **Verwaltung** › **Lager** öffnen, **Exportieren** klicken, im Dialog „Lager exportieren“ die Liste „Bestand je Lagerort“ mit Excel wählen und speichern; dann die Liste „Lagerbewegungen“ (Zeitraum mit den letzten 30 Tagen vorbelegt) mit Excel speichern.
Expected: Bestand je Material und Lagerort; Bewegungen der letzten 30 Tage bis heute.
Quelle: #058.4 (Export/Import D) · Stand: offen

38. **Verwaltung › Lager › Inventur**: **Zählliste drucken …** klicken (vor der Zählung), speichern und öffnen; dann **Zählung starten** und den Knopf noch einmal prüfen.
Expected: Die Karte „Zählliste drucken …“ mit „Drucken“ und „PDF speichern“; `Zählliste-<Lagerort>-<Datum>.pdf`: alle aktiven Materialien mit Einheit und Soll, eine leere Spalte „Gezählt“ (zwei Zeilen hoch zum Hinschreiben) und Unterschriftenzeilen „Gezählt von“ und „Geprüft von“; ein Wechsel des Lagerorts passt den Pfad an.
Quelle: #065.3 (PDF-Ausgaben F) · Stand: offen

39. Eine **Zählung vom Handy** übernehmen („Übernehmen“ bei den wartenden Zählungen), den Knopf **Inventurliste drucken …** klicken und speichern.
Expected: `Inventurliste-<Lagerort>-<Datum>.pdf` mit Material, Einheit, Soll, Gezählt, Differenz (mit Vorzeichen), Wert und „Summe der Differenzen (n Positionen)“; nur gezähltes Material, Kopfzeile nennt „gezählt von <Name>“.
Quelle: #065.4 (PDF-Ausgaben F) · Stand: Sonderumgebung: Handy

40. **Verwaltung › Lager › Bestellen**: unter einer Bestellung die Knöpfe ansehen, **PDF speichern**, dann **Per Mail senden**.
Expected: Unter den Knöpfen der Bestellung steht der Block „Drucken · PDF speichern · Per Mail senden“. `Bestellung-<Nr>-<Lieferant>.pdf`: Lieferant, Ansprechperson, Bestelldatum, „Lieferung an“ (der Standort), „Erwartete Lieferung“ (nur mit Lieferzeit beim Lieferanten), Positionen mit Menge, Einheit, Artikelnr., Bezeichnung, Einzelpreis und Summe, „Gesamtsumme netto“ und der Hinweis. Die Rückfrage zeigt die Mailadresse des Lieferanten (leer, wenn keine eingetragen ist), den Betreff „Bestellung <Nr> vom <Datum>“ und einen Text mit Gruß; nach „Senden“ Toast „Gesendet an …“, die Mail kommt mit dem PDF im Anhang an, der Stand der Bestellung bleibt (Entwurf), und unter den Knöpfen steht „Gesendet am <Datum> <Uhrzeit> an <Adresse> von <Vorname>“; ein zweites Senden fügt eine zweite Zeile hinzu. Eine ungültige Adresse wird abgelehnt.
Quelle: #065.5 (PDF-Ausgaben F) · Stand: offen

41. **Verwaltung › Lager › Chargen**, oben bei „Ablaufliste“ **Ablaufliste als PDF** klicken, den Zeitraum auf 60 Tage stellen, speichern.
Expected: Unter „Ablaufliste“ erscheint die Wahl „Zeitraum“ (7, 14, 30, 60, 90 Tage; 30 vorgewählt) mit „Drucken“ und „PDF speichern“. `Ablaufliste-<Standort>-<Datum>.pdf`: „Ablaufliste: nächste 60 Tage“, Material, Charge, Lagerort, Ablaufdatum, Frist („heute“, „noch 5 Tage“) und Menge, zuerst ablaufend zuerst; Abgelaufenes steht nicht darauf; ohne Charge im Zeitraum „In diesem Zeitraum läuft keine Charge ab.“.
Quelle: #065.7 (PDF-Ausgaben F) · Stand: offen

## Team: Personalakte, Dienstplan, Zeiten

Start für diesen Abschnitt: als Inhaberin; im Wochenplan sind für die aktuelle Woche Dienste, ein Urlaub, eine Schulung und eine Notiz eingetragen (dazu ein unveröffentlichter Entwurf), eine Person hat Zeiten gestempelt oder nachgetragen.

42. **Verwaltung › Personen**, eine Person mit Einträgen in der Personalakte öffnen, Reiter **Personalakte**, **Als PDF speichern** klicken, im Speicherdialog den vorgeschlagenen Namen ansehen, speichern und die Datei öffnen; den Fuß der Seite ansehen.
Expected: Der vorgeschlagene Name ist `personalakte-<Name>.pdf`; unten erscheint „Gespeichert: …“. Oben links steht der Spa-Name groß, darunter nichts (kein Standort), rechts klein in Grau die Firmendaten (Firmenwortlaut, Anschrift, UID), darunter eine Linie; dann „Personalakte: <Name>“, der Satz „Auskunft nach Art. 15 DSGVO, erstellt am …“ in Grau und die Einträge wie bisher (Überschrift je Eintrag, Vereinbarungen mit `[x]`/`[ ]`). Im Fuß links „Erstellt am <Datum> <Uhrzeit> von <Vorname der angemeldeten Person>“, rechts „Seite 1 von 1“; Umlaute, „€“ und „–“ in den Texten sind richtig gesetzt; nur Schwarz und Grau, keine Farben. Der Knopf heißt heute **Als PDF speichern** (früher „Als PDF exportieren“).
Quelle: #060.1, #060.2 (PDF-Ausgaben A) · Stand: offen

43. In den Firmendaten (Verwaltung › Firmendaten) die UID ändern und den Export der Personalakte wiederholen.
Expected: Die neue UID steht rechts oben im Kopf.
Quelle: #060.3 (PDF-Ausgaben A) · Stand: offen

44. **Team** öffnen, eine Person wählen, Reiter **Dienstplan** und unten **Kalenderdatei …** speichern; die Datei in einem Kalender öffnen.
Expected: Neben dem Knopf steht „Gespeichert: Kalender_<Name>.ics“. Im Kalender stehen die Dienste der nächsten 90 Tage als „Dienst <Standort>“ und die Termine als „<Behandlung> (<Raum>)“, ohne Namen der Gäste und ohne Erinnerung.
Quelle: #057.6 (Export/Import C) · Stand: offen

45. **Team** › **Zeiten** öffnen, **Ausgabe** › **Stundenliste als Excel** speichern.
Expected: `Stundenliste_<Monatserster>.xlsx` mit Person, Tag, Soll, Ist, Pause und Differenz für den Monat, in dem die gezeigte Woche beginnt.
Quelle: #058.5 (Export/Import D) · Stand: offen

46. **Verwaltung › Team › Personen** › eine Person › Reiter **Zeiten**, **Ausgabe** › Gruppe „Stundenliste · Monat der Woche“ › **Als PDF speichern**, speichern und öffnen. Danach in der Übersicht **Zeiten** nachsehen.
Expected: Die Gruppe nennt den Monat der gezeigten Woche (ein Wechsel der Woche über den Monatswechsel ändert ihn). `Stundenliste-<Name>-<JJJJ-MM>.pdf`, A4 hoch: je Tag mit Dienst oder Zeiten Kommen, Gehen, Pause, Ist, Soll und Saldo, unten „Monatssumme“, der Satz „Tage ohne Dienst und ohne Zeiten sind nicht aufgeführt.“ und zwei Unterschriftenzeilen („Unterschrift <Name>“, „Unterschrift Leitung“). Die Zahlen stimmen mit der Zeiten-Maske überein. In der Übersicht aller Zeiten gibt es die Gruppe „Stundenliste“ nicht. (Erwartung überholt?: früher eine Karte „Stundenliste“ mit „Drucken“ und „PDF speichern“, seit T-122 Menüpunkte.)
Quelle: #065.2 (PDF-Ausgaben F) · Stand: offen

47. **Team** › **Wochenplan** öffnen, **Ausgabe** › **Dienstplan der Woche als Excel** speichern.
Expected: Personen als Zeilen, Montag bis Sonntag als Spalten („Mo 1.3.“), Dienste als „9:00–17:00“, Abwesenheiten als „Urlaub“ usw., ganz rechts die Stunden.
Quelle: #058.6 (Export/Import D) · Stand: offen

48. **Verwaltung › Team › Wochenplan** öffnen, **Ausgabe** › Gruppe „Aushang · veröffentlichter Stand“ › **Als PDF speichern**, speichern, die Datei öffnen; ein Wechsel der Woche oder des Standorts passt den Pfad an.
Expected: Vorschlag `Dienstplan-<Standort>-<Montag>.pdf`; A4 quer, Titel „Dienstplan 01.03. – 07.03.2027“, darunter Standort und „Veröffentlicht am …“; eine Zeile je Person, eine Spalte je Tag, in den Zellen die Zeit (Dienste an einem anderen Standort mit dessen Namen), Urlaub, Krank, Frei und Schulung grau hinterlegt, die Notiz des Tages darunter, rechts die Stunden der Woche. Der Entwurf steht nicht darauf, erst nach dem Veröffentlichen. (Erwartung überholt?: früher eine Karte „Dienstplan-Aushang“ mit „Drucken“ und „PDF speichern“ unter der Wochenwahl, seit T-101 Menüpunkte „Drucken …“ und „Als PDF speichern“.)
Quelle: #065.1 (PDF-Ausgaben F) · Stand: offen

## Berichte

Start für diesen Abschnitt: als Inhaberin.

49. **Zahlen** › **Berichte** › **Management** öffnen, **Ausgabe** › **Bericht (Excel)** speichern.
Expected: Das erste Blatt „Übersicht“ hat als erste vier Spalten Kennzahl, Wert, Vorperiode und Einheit mit denselben Zahlen wie auf der Seite.
Quelle: #058.7 (Export/Import D) · Stand: offen

## Hilfe

Start für diesen Abschnitt: als Inhaberin; die Hilfe über das Fragezeichen oder **Hilfe** in der Seitenleiste öffnen.

50. In der Suche **PDF** eintippen, danach **Rechnung schicken**, **drucken** und **per Mail** (jeweils einzeln).
Expected: Der Ablauf „Dokumente drucken, als PDF speichern und per Mail senden“ steht jedes Mal unter den Treffern, bei „Rechnung schicken“ auch „Belege ansehen und drucken“ und „Rechnung mit Empfänger“.
Quelle: #067.1 (PDF-Ausgaben G) · Stand: offen

51. Den Ablauf „Dokumente drucken, als PDF speichern und per Mail senden“ öffnen und lesen.
Expected: Es gibt „Der Knopfblock“ (mit dem Bild der Kassa), „Drucken“, „PDF speichern“, „Per Mail senden“ (mit dem Bild der Rückfrage), „Wenn ein Knopf grau ist“ und „Gut zu wissen“; die Knopfnamen und Hinweistexte stimmen wörtlich mit der App überein; alle Verweise unter „Der Knopfblock“ öffnen das richtige Thema und den richtigen Abschnitt. Unter „Auf dieser Seite“ stehen die sechs Abschnitte, unter „Verwandte Themen“ die verlinkten Seiten.
Quelle: #067.2 (PDF-Ausgaben G) · Stand: offen

52. Die Themen „Belege ansehen und drucken“ (Abschnitt „Als PDF speichern oder per Mail senden“), „Rechnung mit Empfänger“ (Abschnitt „Rechnung als PDF“, mit dem Bild der Rechnung) und „Tagesabschluss“ (Abschnitt „Tagesabschluss als PDF“) lesen und mit der Kassa vergleichen.
Expected: Die Knöpfe „Drucken“ (Bondrucker), „A4 drucken“, „PDF speichern“ (Pfeil: „PDF im Bon-Format speichern“) und „Per Mail senden“, die Dateinamen und die Vermerke „Per Mail gesendet an …“ stimmen mit der Kassa überein; das Bild der Rechnung zeigt Beispieldaten (Day-Spa Wien, Muster GmbH), keine echten Namen.
Quelle: #067.3 (PDF-Ausgaben G) · Stand: offen

53. Die Themen „Terminbestätigung als PDF drucken oder per Mail senden“, „Tagesplan drucken oder als PDF speichern“, „Warteliste ansehen“ (Abschnitt „Tagesliste drucken“) und „Kundenkarte ansehen“ (Abschnitt „Auskunft und Stammblatt als PDF“) lesen und im Kalender und in der Kundenkarte nachvollziehen.
Expected: Die Wege (Panel › **Mehr** › **Bestätigung …**, Menü neben **Termin** › **Tagesplan drucken …**, Menü **…** an der Kundenkarte) führen zu den beschriebenen Karten; die Hilfe nennt für die Auskunft die Gesundheitsangaben nur mit dem Recht für die Anamnese, sonst den Satz „Gesundheitsangaben: vorhanden, Auskunft durch die Leitung“.
Quelle: #067.4 (PDF-Ausgaben G) · Stand: offen

54. Die Themen „Gutschein verkaufen“ (Abschnitte „Gutschein als PDF übergeben“ und „Gutscheinliste drucken“, mit dem Bild der Karte), „Dienstplan veröffentlichen“ (Abschnitt „Aushang drucken“), „Arbeitszeit korrigieren“ (Abschnitt „Stundenliste drucken“), „Inventur buchen“, „Bestellen und Lieferung buchen“ und „Bald ablaufende Chargen abarbeiten“ (je mit dem Abschnitt zum PDF) lesen und mit der Verwaltung vergleichen.
Expected: Knopfnamen („Gutscheinliste …“, „Aushang als PDF“, „Stundenliste als PDF“, „Zählliste drucken …“, „Inventurliste drucken …“, „Ablaufliste als PDF“), Filter, Dateinamen und die Hinweise bei fehlendem Recht stimmen mit den Masken überein. (Erwartung überholt?: Gutscheinliste, Aushang und Stundenliste stehen seit T-101, T-122 und T-125 im Menü **Ausgabe**; die Hilfetexte müssen das nennen.)
Quelle: #067.5 (PDF-Ausgaben G) · Stand: offen

55. In der Kassa am Fragezeichen neben einer Maske die Seitenerklärung „Kassa“ öffnen; im Kalender und bei den Kunden ebenso.
Expected: Die Listen der Abläufe nennen „Dokumente drucken, als PDF speichern und per Mail senden“, „Gutscheinliste drucken“ (Kassa), „Terminbestätigung als PDF drucken oder senden“ und „Tagesplan drucken“ (Kalender) und „Auskunft und Stammblatt als PDF“ (Kunden).
Quelle: #067.6 (PDF-Ausgaben G) · Stand: offen

## Rechte je Rolle

Start für diesen Abschnitt: abmelden und mit der jeweiligen Rolle anmelden (Rezeption, Manager eines Standorts, Therapeutin).

56. Als Rezeption anmelden, **Kunden** › **Exportieren** öffnen.
Expected: Excel, CSV, Portal-CSV und vCard stehen da, die Newsletter-Liste nicht; im Excel fehlt die Spalte „Vermerk“.
Quelle: #056.8 (Export/Import B) · Stand: Sonderumgebung: Rollenwechsel

57. Als Rezeption **Team** › eine andere Person › **Dienstplan** öffnen, danach im Kalender die Terminliste exportieren.
Expected: Der Knopf **Kalenderdatei …** fehlt; im Kalender exportiert die Terminliste ohne Spalte „Notiz“.
Quelle: #057.7 (Export/Import C) · Stand: Sonderumgebung: Rollenwechsel

58. Als Rezeption ohne das Recht „Berichte mit Beträgen“ einen Tagesabschluss durchführen.
Expected: Die Knöpfe „Drucken“ und „PDF speichern“ sind gesperrt, der Hinweis nennt das Recht „Berichte mit Beträgen“.
Quelle: #063.4 (PDF-Ausgaben D), UI-Teil · Stand: Sonderumgebung: Rollenwechsel

59. Als Rezeption ohne das Recht „Berichte mit Beträgen“ die Kassa öffnen und im Menü **Ausgabe** nachsehen.
Expected: Die Gruppe „Gutscheinliste · alle Gutscheine“ fehlt; ohne Listenrecht fehlt das Menü **Ausgabe** ganz. Mit Standortleitung oder Backoffice geht es. (Erwartung überholt?: früher ließ sich die Karte öffnen, „Drucken“ und „PDF speichern“ waren gesperrt mit dem Hinweis auf Kassenaufsicht oder „Berichte mit Beträgen“.)
Quelle: #066.4 (PDF-Ausgaben Zusatz, Gutscheinliste), UI-Teil · Stand: Sonderumgebung: Rollenwechsel

60. Als Rezeption (ohne das Recht zu planen) **Team** › **Wochenplan** öffnen und im Menü **Ausgabe** nachsehen.
Expected: Der Aushang lässt sich nicht drucken: Die Gruppe „Aushang“ fehlt oder „Drucken …“ und „Als PDF speichern“ sind gesperrt mit dem Hinweis „Den Aushang druckt nur die Standortleitung.“. (Erwartung überholt?: früher beide Knöpfe der Karte gesperrt.)
Quelle: Rezeptions-Teil zu Schritt 48 · Stand: Sonderumgebung: Rollenwechsel

61. Als Manager eines Standorts anmelden, **Kassa**, **Lager**, **Zeiten** und **Wochenplan** öffnen, danach den Bericht „Management“.
Expected: In Kassa, Lager und Zeiten gibt es keine Export-Liste (im Lager fehlt **Exportieren**; in Kassa, Zeiten und Wochenplan zeigt **Ausgabe** höchstens die Dokumente, nicht die Listen); im Bericht „Management“ ist **Ausgabe** mit dem Export da. (Erwartung überholt?: früher fehlte der Knopf **Exportieren** überall außer im Bericht.)
Quelle: #058.8 (Export/Import D) · Stand: Sonderumgebung: Rollenwechsel

62. Als Manager anmelden, **Kunden** öffnen.
Expected: Unter **…** fehlt „Kunden importieren …“.
Quelle: #059.8 (Export/Import E) · Stand: Sonderumgebung: Rollenwechsel

63. Mit einer Standortleitung, deren Vollmacht „Bestellungen auslösen“ abgelaufen ist (Team › Regelungen und Vollmachten), das Senden der Bestellung versuchen.
Expected: Die App meldet den Grund wie bei „Bestellen und senden“ („Bestellungen auslösen“); es geht keine Mail hinaus, es entsteht kein Vermerk.
Quelle: #065.6 (PDF-Ausgaben F) · Stand: Sonderumgebung: Rollenwechsel

64. Als Therapeutin (ohne „Kassieren“ und „Belege ansehen“) anmelden, die Kassa suchen und die Kundenkarte öffnen.
Expected: Belege und ihre PDFs sind in der Kassa nicht zu sehen. In der Kundenkarte fehlt das Menü „…“ (kein Recht „Buchen“).
Quelle: #061.6, #062.6 (PDF-Ausgaben B, C), UI-Teil · Stand: Sonderumgebung: Rollenwechsel

## Technische Prüfschritte

Start für diesen Abschnitt: Adressen der API im Browser oder mit einem Werkzeug aufrufen (`…` steht für die Basisadresse der API); jeweils als die genannte Rolle angemeldet.

65. Als Therapeutin die API aufrufen: `…/pdf` und `…/send` eines Belegs; das Lesen der Terminbestätigung und der Auskunft.
Expected: Belegaufrufe `…/pdf` und `…/send` antworten mit 403; das Lesen der Bestätigung und der Auskunft ist erlaubt wie das Lesen des Termins bzw. der Kundenkarte.
Quelle: API-Teil zu Schritt 64 · Stand: Sonderumgebung: Rollenwechsel

66. Als Rezeption die Adressen aufrufen: `…/api/locations/<id>/roster/pdf?week=<Tag>`, `…/api/purchase-orders/<id>/pdf`, `…/day-closings/<id>/pdf` (ohne das Recht „Berichte mit Beträgen“) und `…/api/pos/locations/<id>/vouchers/pdf`.
Expected: Alle antworten mit 403.
Quelle: #065.8 (PDF-Ausgaben F); dazu der API-Teil zu den Schritten 58 und 59 · Stand: Sonderumgebung: Rollenwechsel

67. Als Backoffice (ohne Kalender) die Adresse `…/api/locations/<id>/day-plan/pdf?date=<Tag>` aufrufen, als Therapeut `…/api/pos/vouchers/<id>/pdf`; als Backoffice außerdem `…/api/employees/<id>/timesheet/pdf?month=2026-06`.
Expected: Die ersten beiden antworten mit 403; ein Therapeut darf Tagesplan, Stammblatt und Warteliste drucken, das Backoffice nur Gutschein und Beleg. Das Backoffice darf die Stundenliste drucken (wie die Zeiten lesen), nicht den Aushang, die Inventur-, Bestell- und Ablaufliste.
Quelle: #064.8 (PDF-Ausgaben E) · Stand: Sonderumgebung: Rollenwechsel

## Gestrichen

Nichts gestrichen: alle 76 Schlüssel stehen in den Schritten oben. Geändert wurden nur Wege und Namen an heutige Masken (Menü **Ausgabe**, Dialog „Lager exportieren“, **Als PDF speichern** an der Personalakte), mit „Erwartung überholt?“ gekennzeichnet, wo der Inhalt nicht belegt ist.

Result: ☒ (08.12.2026: Schritte 1 und 16 nicht bestanden)
