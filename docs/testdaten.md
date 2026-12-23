# Testdatensatz (Beispiel-Spa)

In einer leeren Datenbank legt die API in der Entwicklungsumgebung (`Database:SeedDemoData`) oder mit `Demo:Enabled` ein vollständiges Beispiel-Spa an. Mit `Demo:Enabled` (Docker-Testbetrieb `AISPA_DEMO`, Windows-App `--demo`, [ADR 0100](entscheidungen/0100-beispiel-spa-in-eigener-datenbank.md)) liegt es in einer eigenen Datenbank `aispademo`, die echte Datenbank `aispadb` bleibt unberührt; die Leiste „Sie sehen Beispieldaten.“ in der Windows-App löscht es wieder. Alle Namen, Adressen und Nummern sind erfunden. Code: `src/AispaStudio.Api/Demo`, Stammdaten in `Scheduling/DemoData.cs`.

Der erste Start dauert dadurch rund 20 bis 30 Sekunden (Release-Build; mit Debug-Build und Debugger entsprechend länger). Der Verlauf (Termine, Belege, Gutscheine, Abschlüsse, Lagerbewegungen) entsteht dabei im Speicher mit derselben Fachlogik wie im Betrieb (Planer, Kassa mit Signatur und Belegkette, Lager) und wird mit einem binären `COPY` je Tabelle in einer Transaktion in die Datenbank geschrieben; bricht das Schreiben ab, bleibt vom Verlauf nichts zurück. Stammdaten, Konten und Posteingang legen weiterhin die Dienste an. Die Option `DemoData:Mode` wählt den Weg: `Bulk` (Standard) oder `Services` (jeder Schritt über `BookingService` und `PosService` gegen die Datenbank wie früher, rund 12 Minuten; nur zum Vergleichen, `DemoBulkTests` prüft beide Wege gegeneinander). Einen JSON-Zwischenspeicher gibt es bewusst nicht: Das Erzeugen im Speicher dauert nur rund 6 Sekunden, ein Zwischenspeicher würde bei jeder Änderung des Datenmodells veralten. Messung und Aufruf des Benchmarks: umsetzung/demo-daten-messung.md.

Das Einspielen läuft im Hintergrund: die API antwortet schon, meldet aber „startet noch“ (Health-Check `startup`, `GET /api/system/status`), bis alles da ist; die Testkonten erscheinen erst dann. Das Protokoll der API meldet den Fortschritt je Woche. Übersprungen wird das Einspielen nur, wenn es vollständig war (Endmerkmal: die zwei Lagerbestellungen des Verlaufs, die als allerletzter Schritt entstehen, nach den Beispiel-Fällen und dem Einreihen von Online-Gutscheinen und Posteingang); bei einem abgebrochenen Einspielen meldet die API „Beispieldaten unvollständig“ und löscht nichts. Neu laden: `docker compose down -v` und wieder `docker compose up -d --build` (mit Aspire die Datenbank löschen).

## Anmelden

Im Beispiel-Spa mit `Demo:Enabled` haben alle Konten das Passwort `demo` (Benutzername ist die Mailadresse, z. B. `inhaberin@demo.aispa.test`); damit geht die Anmeldung im Einzelplatz (`POST /api/auth/standalone/login`) und die Anmeldemaske der Windows-App nennt es. In der Entwicklungsumgebung und in den Tests haben die Konten kein Passwort.

Auf der Anmeldeseite gibt es in der Entwicklungsumgebung die Auswahl „Testkonto des Beispiel-Spas“ und „Als Testkonto anmelden“. Die Konten haben keinen Passkey; einer lässt sich nach der Anmeldung wie gewohnt hinzufügen. Die Anmeldung ohne Passkey gibt es nur in der Entwicklungsumgebung und nur für Adressen unter `@demo.aispa.test`.

| Konto | Person | Rolle | Standorte |
| --- | --- | --- | --- |
| `inhaberin@demo.aispa.test` | Katrin Aigner | Inhaber | alle |
| `manager@demo.aispa.test` | Susanne Leeb | Manager | alle |
| `backoffice@demo.aispa.test` | Gerhard Zehetner | Backoffice | alle |
| `leitung.wien@demo.aispa.test` | Markus Steiner | Standortleitung | Wien |
| `leitung.salzburg@demo.aispa.test` | Birgit Rainer | Standortleitung | Salzburg, Graz |
| `empfang.wien@demo.aispa.test` | Nina Kovač | Rezeption | Wien |
| `empfang.salzburg@demo.aispa.test` | Paul Brunner | Rezeption | Salzburg |
| `empfang.graz@demo.aispa.test` | Sarah Pölzl | Rezeption | Graz |
| `aushilfe.wien@demo.aispa.test` | Lisa Hofer | Rezeption, befristet (60 Tage ab Anlegen der Demo-Daten) | Wien |
| `aushilfe.sommer@demo.aispa.test` | Timo Sommeraushilfe | Rezeption, Zugang seit 5 Tagen abgelaufen (Beispiel-Fall) | Wien |
| `lena.huber@demo.aispa.test` | Lena Huber | Therapeut:in | Wien |
| `marco.berger@demo.aispa.test` | Marco Berger | Therapeut:in | Wien |
| `sophie.gruber@demo.aispa.test` | Sophie Gruber | Therapeut:in (Kosmetik) | Wien |
| `malee.chaiyasit@demo.aispa.test` | Malee Chaiyasit | Therapeut:in (Thai) | Wien |
| `siriporn.kaewdee@demo.aispa.test` | Siriporn Kaewdee | Therapeut:in (Thai) | Wien |
| `elif.demir@demo.aispa.test` | Elif Demir | Therapeut:in (Körper, Hand und Fuß) | Wien |
| `jana.wolf@demo.aispa.test` | Jana Wolf | Therapeut:in | Salzburg, samstags Wien |
| `theresa.lechner@demo.aispa.test` | Theresa Lechner | Therapeut:in | Salzburg |
| `katharina.kern@demo.aispa.test` | Katharina Kern | Therapeut:in | Graz |
| `daniel.url@demo.aispa.test` | Daniel Url | Therapeut:in | Graz |
| `ivana.maric@demo.aispa.test` | Ivana Marić | Therapeut:in (Kosmetik) | Graz |

Für den Schnellwechsel am Empfangsgerät haben alle Testkonten die PIN `1234`, die Inhaberin und die Managerin `123456` (Inhaber und Manager brauchen sechs Ziffern). Das Recht „Berichte mit Beträgen“ hat kein Testkonto einzeln; zum Ausprobieren vergibt es die Inhaberin unter „Zugänge“ an eine Standortleitung oder Rezeption. Das Gerät meldet die Inhaberin oder eine Standortleitung unter „Zugänge“ an.

Ohne Oberfläche, z. B. für Skripte oder die Windows-App: `POST /api/auth/dev/login` mit `{"email": "empfang.wien@demo.aispa.test", "persistent": true}` setzt das Anmelde-Cookie; `GET /api/auth/dev/accounts` listet die Konten. Beide stehen nicht im OpenAPI-Dokument. Die Windows-App zeigt gegen eine API in der Entwicklungsumgebung dieselbe Auswahl unter dem Code-Feld („Als Testkonto anmelden“, voreingestellt die Inhaberin, dazu die Schnellknöpfe „Als Inhaberin“ und „Als Rezeption“ für die Anmeldung mit einem Klick); sonst wie bisher im Web anmelden, „Windows-App verbinden“ und den Code in der App eingeben.

**Kundenbereich** (http://localhost:5173/buchen/): `anna.bauer@example.at`, `thomas.leitner@example.at` und `julia.novak@example.at` haben ein Kundenkonto mit Terminen. Der Anmeldecode kommt im Test-Postfach an (Mailpit, http://localhost:8025).

## Was drin ist

- **Unternehmen** „AISPA Day Spa GmbH“ mit drei Standorten und gemeinsamem Kundenstamm: Wien Innere Stadt (Mo–Sa 9–20, 10 Räume, davon zwei Massageräume mit je zwei Liegen und die Ritual-Suite für zwei Gäste), Salzburg Altstadt (Mo–Sa 10–19, 3 Räume), Graz Zentrum (Di–Sa 10–19, 3 Räume, kleiner und schwächer ausgelastet).
- **Katalog** mit 30 Behandlungen nach Wiener Day-Spas, mit Material, Vorbereitungsschritten, Raumkosten und Stundensätzen; fünf Artikel an der Kassa (Öl, Creme, Peeling, Zirbenkissen, Saunaeintritt mit 13 %; der Saunaeintritt ist der Eintrittsartikel der Finnischen Sauna). „Passt dazu“: die beiden Lava-Hot-Stone-Massagen und die Klassische Massage empfehlen das Massageöl, Gesichtsbehandlung Klassik und Hydrafacial die Gesichtscreme.
- **Lager** mit den Materialien der Rezepturen (Lieferant „Großhandel Wellnessbedarf“ im Lieferantenstamm, ein Öl in Flasche und Karton) und den Verkaufsprodukten („Kosmetikvertrieb Alpen“, beide erfunden; jeder Lagerartikel trägt einen Code zum Ausprobieren des Handscanners: Material und Verkaufsprodukte einen hauseigenen Code der Form 20 + Klasse + Laufnummer + Prüfziffer, zwei Verkaufsprodukte einen Herstellercode im Beispielbereich 952; der Zähler steht danach so, dass neue Artikel den nächsten freien Code bekommen); in Wien eine gelieferte und eine offene Bestellung, in Graz ein Bestellvorschlag für Aromaöl. Alle Wareneingänge tragen Charge und Ablaufdatum; in Wien läuft das erste Verkaufsprodukt in drei Wochen ab. Lagerorte ([ADR 0068](entscheidungen/0068-lagerorte-je-standort.md)): je Standort das Hauptlager (nimmt die Wareneingänge), ein „Verkaufsregal Rezeption“ und je Behandlungsraum ein „Schrank <Raumname>“ mit Mindestmengen für das Material der Behandlungen im Raum; am ersten Tag des Verlaufs füllt das Hauptlager Regal und Schränke nach, der Verbrauch kommt aus dem Schrank, solange dort genug liegt, sonst aus dem Hauptlager.
- **Aktionen** ([ADR 0071](entscheidungen/0071-aktionen-und-rabatte.md)): „Herbstzauber“ läuft gerade (10 % auf Klassische Massage, Lava-Hot-Stone, Thai-Massage 60 Min. und Rückenmassage Express, alle Standorte, seit zehn Tagen bis in 20 Tage) und „Sommerfrische“ ist seit drei Tagen vorbei (5 € auf die Gesichtsbehandlung Klassik, nur Wien, vor 40 bis vor 3 Tagen). Die Tage rechnen sich vom Einspielzeitpunkt aus. Die Kassa des Verlaufs wendet die passende laufende Aktion an jedem Termin an, dessen Kassatag in der Laufzeit liegt (ohne Zufall, nur ohne Kundenrabatt oder Rabatt von Hand); die Belege nennen sie als „Aktion Herbstzauber 10 %“ bzw. „Aktion Sommerfrische 5,3 %“. Beide Wege des Einspielens legen sie gleich an (`DemoBulkTests`). Dazu kommen „Kurzfristig frei“ (15 % auf Termine, die höchstens 24 Stunden vorher gebucht werden) und „Ruhige Vormittage“ (10 % auf Termine am Vormittag, Montag bis Mittwoch), beide an allen Standorten und für alle Behandlungen (Nachtrag zu ADR 0071); der Verlauf wendet nur befristete Aktionen an, die Kassa schlägt die beiden am passenden Termin vor.
- **Angaben für den Assistenten** ([ADR 0072](entscheidungen/0072-assistent-beantwortet-betriebsfragen.md)): Bundesland je Standort für die Feiertage (Wien AT-9, Salzburg AT-5, Graz AT-6), eine erfundene Anreise in Wien und Salzburg (Graz hat keine, die Antwort sagt dort „Dazu ist nichts hinterlegt“), eine Stornoregel als Freitext in Salzburg und Graz (Wien hat keine eigenen Buchungsregeln und keinen Text: dort ist „Was ist unsere Stornoregel?“ nicht hinterlegt). Zum Ausprobieren: „Wie lange haben wir heute offen?“, „Wer arbeitet morgen?“, „Top-Behandlungen diesen Monat“, „Welche Rabatte oder Aktionen laufen gerade?“, „Wie kommt der Gast zu uns, Parkplätze?“.
- **Kalender-Abos** ([ADR 0075](entscheidungen/0075-kalender-abos-fuer-feiertage-und-ferien.md)): die drei Voreinstellungen (Feiertage Österreich, Deutschland, Schweiz; nur Österreich ist eingeschaltet und noch nicht abgerufen), dazu je Standort ein Abo „Feiertage Wien“, „Feiertage Salzburg“ und „Feiertage Graz“ mit **lokal gespeicherter Kopie** (die Feiertagsregeln des Bundeslands für das laufende Jahr und die zwei folgenden, als käme sie vom Abruf; ohne Widersprüche zu den Regeln: die Widerspruchsliste ist in der Vorführung leer, bleibt aber als Funktion) und „Schulferien Wien“ mit den Ferien 2026 bis 2028 (Stand 22.10.2026, openholidaysapi.org). Beim Einspielen geht nichts ins Netz; der Hintergrundjob ruft die Abos beim ersten Lauf nach dem Ablauf von `NextCheckAt` ab (am Tag danach), die Voreinstellung für Österreich gleich beim ersten Lauf.
- **Betriebsinformationen** ([ADR 0074](entscheidungen/0074-betriebsinformationen-und-kontakte.md)): zehn erfundene Einträge, Firmen und Namen frei erfunden, Nummern im Beispielformat „+43 1 234 56 NN“. Versicherung: Betriebshaftpflicht (nur Leitung, mit Polizze, Deckung und Schadenshotline) und Inventar- und Einbruchversicherung (Team); Handwerker und Technik: Installateur „Haustechnik Sommer GmbH“ (Wasserschaden, Heizung, Warmwasser, alle Standorte) und Saunatechniker (nur Salzburg); Lieferant: Wäscherei; Buchhaltung, Lohnverrechnung und Steuerberatung (je nur Leitung); Notfall: Wasser-Notdienst (Team); Vertrauensperson (nur Leitung). Fünf Einträge sind für die Leitung, fünf fürs Team; Behörden und Elektriker fehlen mit Absicht, damit „Wer ist unser Elektriker?“ „Dazu ist nichts hinterlegt“ zeigt. Zum Ausprobieren: „Wer ist unser Installateur?“, „Nummer der Versicherung“, „Wer ist für die Heizung zuständig?“, „Kontakt der Lohnverrechnung“, „Wen rufe ich bei Wasserschaden an?“; als Rezeption (`empfang.wien@demo.aispa.test`) antwortet der Assistent auf die Lohnverrechnung mit „Dafür fehlt die Berechtigung“ und nennt bei „Nummer der Versicherung“ nur die Inventarversicherung, das Backoffice (`backoffice@demo.aispa.test`) liest alles. Beide Wege des Einspielens legen sie gleich an (`DemoBulkTests`).
- **Schließzeiten** ([ADR 0073](entscheidungen/0073-schliesszeiten-und-terminabsage.md)): ein **Betriebsurlaub in Salzburg** (fünf Tage, beginnend in 16 Tagen, Text „Wegen Betriebsurlaub geschlossen. Ab … sind wir wieder für Sie da.“, angelegt von Birgit Rainer), in dem schon gebuchte Termine liegen; in der Meldung „n Termine in der Schließzeit“ stehen sie, abgesagt ist nichts. Der Betrieb beginnt **später als in 14 Tagen**, die Meldung ist also eine **Warnung** und wird zwei Tage nach dem Einspielen (14 Tage vor Beginn) zum **Fehler** (Block L2, Ä49). In der Rückfrage zeigen die Gäste mit Adresse auf „.com“ das Kürzel EN (Englisch), die übrigen DE, und ein **Eintrag der Warteliste** in Salzburg (Zirben-Ritual, Wunschzeitraum bis in 24 Tage) fällt in den Betriebsurlaub und steht im Abschnitt „Warteliste“. Anzahlungen liegen in der Schließzeit keine, die Beispieldaten sind dafür unverändert; eine Anzahlung an der Rezeption gibt es in Graz. Dazu ein **beendeter Ausfall in Wien** (Wasserschaden im Behandlungsbereich, zwei Tage, vor zwölf Tagen beginnend, angelegt von Markus Steiner). Beide entstehen nach dem Verlauf, damit der Verlauf in beiden Wegen des Einspielens unverändert bleibt; die Termine des Ausfalls in Wien bleiben, wie sie waren (erledigt). Beide Wege legen sie gleich an (`DemoBulkTests`). Dazu eine **Raumsperre** ([ADR 0076](entscheidungen/0076-raumsperren.md)): der **Raum Lotus in Wien** ist ab übermorgen drei Tage wegen Wartung gesperrt („Wartung der Lüftung, neue Beleuchtung“, angelegt von Markus Steiner); gebuchte Termine darin stehen in der Meldung „n Termine im gesperrten Raum“, umgebucht ist nichts. Sie entsteht ebenfalls nach dem Verlauf und wird in beiden Wegen gleich angelegt (`DemoBulkTests`, auch die Zahl der offenen Termine darin).
- **Betrieb im Haus:** „Zum Termin bereitstellen“ bei Klassischer Massage, Sportmassage, Lava-Hot-Stone (60 Min.) und Ayurveda Abhyanga (Wasser bei Ankunft, Früchteteller vor Ende, Tee danach; Lagerartikel „Mineralwasser“, „Teebeutel“ und „Früchteteller“ vom „Getränke- und Obsthandel“, erfunden), fünf Einträge im Rezeptionshandbuch (zwei davon mit Erinnerung am Tagesstart, einer nur montags). Checklisten für den Tagesstart in Hamam, Finnischer Sauna, Ritual-Suite, Raum Lavendel und Zirbenstube; die letzten 14 Tage sind abgehakt und von Markus Steiner abgenommen, heute fehlt im Raum je der letzte Punkt. Die Raumpflege nach vergangenen Terminen ist abgehakt, nur die der letzten zwei Stunden steht noch offen.
- **Team** aus 11 Behandelnden mit Qualifikationen und Wochenarbeitszeit, Personalnummern für den Lohnexport (dazu vier Personen der Beispiel-Fälle in Wien, mittwochs eingeteilt, ohne Konto und Personalnummer; eine davon ausgeschieden); Lena Huber spricht Englisch und Italienisch, Marco Berger Englisch. Gäste mit Adresse auf „.com“ haben Englisch als Sprache.
- **Dienstplan:** Urlaub (Marco Berger vor gut drei Wochen, Lena Huber in zwei Wochen), Krankenstand (Elif Demir letzte Woche, Daniel Url heute), Schulung, Zeitausgleich und ein Aushilfsdienst von Jana Wolf in Graz.
- **600 Kundinnen und Kunden**, teils mit Geburtstag, Notiz und Vorlieben (**Geburtstag am Demo-Tag**: der Gast mit dem ersten Termin des Tages in Wien wird heute 42, damit Kalender, Hover-Karte, Tagesüberblick und „Wer hat heute Geburtstag?“ gleich etwas zeigen; gesetzt in `DemoExtras`, nach dem Verlauf); Katharina Moser hat in der Kundenkartei 10 % Rabatt auf alles, Stefan Egger 15 % auf Produkte; 70 Anamnesebögen über Link, Tablet und Papier, einige mit Angaben wie Allergien oder Schwangerschaft. **Verteilung der Termine** wie im echten Day-Spa: ein Gast hat höchstens einen Termin je Woche (der Verlauf würfelt neu, wenn die Woche belegt ist), die Last liegt auf drei Gruppen (12 % Stammgäste, 33 % regelmäßige, 55 % seltene Gäste). In den 12 Wochen kommen rund 580 verschiedene Gäste, der Meistbesuchte hat 12 Termine, der Median liegt bei 4, rund 90 Gäste kommen nur einmal (`DemoSeederTests`). **Anrede, Rufname, Titel:** fast alle Gäste haben Frau oder Herr passend zum Vornamen, zwei keine Angabe, einer divers; einige haben einen Rufnamen (z. B. Katharina Moser „Kathi“, „Leni“, „Sissi“, „Max“), rund 10 % tragen Titel (Mag., Dr., DI, ein „Mag. Dr.“, einzelne mit BA oder MSc dahinter, darunter die Stammgäste Thomas Leitner „Mag.“, Eva Steiner „Dr.“, David Horvath „DI“); die Stammgäste und etwa jeder vierte weitere Gast haben eine erfundene Postanschrift in Österreich.
- **Personalakte** (`DemoExtras`, nur mit eingerichtetem Schlüssel für vertrauliche Daten): Die erste Person nach Name hat ein Gespräch mit Folgetermin heute, eine Anmerkung und eine Verwarnung, damit Reiter und Erinnerung im Kalender gleich etwas zeigen.
- **Regelungen und Vollmachten** (`DemoExtras`): Lena Huber hat die Sonderregelung „keine Termine nach 16 Uhr“ bis Jahresende, einen Hinweis für das Team mit Symbol, die Vollmacht Schlüssel und die abgelaufene Vollmacht Tresor. Kassa-Storno und Bestellungen auslösen vergibt das Demo-Spa nicht, sonst griffe die Prüfung dort für alle.
- **Zuständigkeiten und Zertifikate** (`DemoExtras`, R05 Slice 117): die sieben Vorgaben der Liste (Ersthelfer verlangt „Erste-Hilfe-Kurs“, Mindestzahl 1). Lena Huber ist Ersthelferin, ihr Erste-Hilfe-Kurs läuft 40 Tage nach dem Einspielen ab (Erinnerung im Kalender, Kennzeichen „Erste-Hilfe-Kurs bis …“); Marco Berger ist Ersthelfer mit einem vor 20 Tagen abgelaufenen Kurs (Warnung am Kennzeichen, Eintrag in „Was läuft bald ab?“); Elif Demir hat Hygiene mit Vertretung Jana Wolf und eine unbefristete Hygieneschulung. Wird im Dienstplan ein Tag eines Standorts gespeichert, an dem keine Ersthelferin mit gültigem Kurs Dienst hat, warnt die API. Die Zuständigkeit Lager vergibt das Demo-Spa nicht, sonst gingen Bestellvorschlag und Ablaufaufgaben nicht mehr an die Leitung.
- **Termine** der letzten 8 und der nächsten 4 Wochen (`DemoData:WeeksBack`, `DemoData:WeeksAhead`), zusammen rund 2.400, immer über den Planer gebucht: vergangene erledigt, rund 6 % abgesagt und 2–3 % nicht erschienen; heute laufende eingecheckt; die Zukunft füllt sich zum Heute hin. Etwa ein Fünftel ist als Online-Buchung markiert, jeder zehnte erledigte Termin hat eine Nachbereitungsnotiz. **Paare und Spa-Tage:** an jedem Öffnungstag jedes Standorts stehen zwei bis vier Paarbuchungen (zwei verschiedene Gäste gleichzeitig, gemeinsame Gruppe, über `BookGroupAsync` und den Gruppenplaner gebucht), in Wien nach Möglichkeit in einem Raum mit zwei Plätzen: Massagen in „Raum Jasmin (2 Liegen)“ und „Raum Mandel (2 Liegen)“, Körperbehandlungen in der „Ritual-Suite mit Dusche“. Die zwei Massageräume nehmen auch einzelne Gäste, wenn die Räume mit einer Liege belegt sind; passt dieselbe Behandlung nicht für beide, bekommen die zwei verschiedene. Eine Kombination ohne gemeinsame freie Zeit wird an dem Tag nicht erneut gezogen; bleiben es trotzdem unter zwei Paare, geht der Tag die Kombinationen der Reihe nach durch (unabhängig von der Uhrzeit des Einspielens; `DemoSeederTests` prüft acht Uhrzeiten). Das gilt bis 14 Tage voraus; weiter voraus sind es höchstens ein Paar und selten (10 %) ein Spa-Tag. An rund jedem zweiten bis dritten Tag und Standort kommt ein Spa-Tag dazu (ein Gast, zwei bis drei Behandlungen nacheinander mit 15 Minuten Pause). Paare und Spa-Tage werden nie einzeln abgesagt; Voraussetzung ist, dass zwei Personen im Dienst sind (Salzburg montags und samstags nur eine, dort gibt es an diesen Tagen kein Paar). Für beide Gäste zählt die Wochenregel (`DemoSeederTests`).
- **Kassa** je Standort mit Startbeleg am ersten Tag und Monatsbelegen, signiert mit der Test-Signatureinrichtung: rund 2.200 Belege mit Karte, bar (mit Rückgeld), QR-Überweisung, geteilten Zahlungen, Stammkundenrabatt, Aktionsrabatt und Zusatzverkäufen; Gutscheine (Wert und Einzweck) verkauft und später teils eingelöst; einzelne Stornos mit neuem Beleg; morgens Wechselgeld bzw. Abschöpfung zur Bank, abends Tagesabschluss, gelegentlich mit Kassendifferenz. Der Verlauf kassiert nur bis zum Einspielzeitpunkt: Der Reiter „Belege“ der Kassa zeigt heute die Belege bis jetzt (vor der Öffnung noch keine) und mit den Pfeilen neben der Überschrift jeden Tag davor; `DemoReceiptsTests` prüft, dass die Kasse WIEN-1 für heute und gestern Verkäufe liefert.
- **Online:** sechs Einträge auf der Warteliste, zwei online gekaufte Gutscheine (die Kasse stellt sie beim Start über die Queue aus). Salzburg verlangt online von neuen Gästen 50 % Ausfallgebühr (Stammgäste mit abgeschlossener Behandlung nicht); wer dort online bucht, hinterlegt im Testbetrieb per Knopf eine Karte, sonst wird der Termin nach 24 Stunden freigegeben. Die AISPA Signaturmassage verlangt an jedem Standort und von allen Gästen 100 %. Graz nimmt online 30 % Anzahlung (Freigabe nach 24 Stunden ohne Zahlung, Stornofrist 48 Stunden), das Hamam-Ritual ist überall voraus zu bezahlen (in Salzburg nur von neuen Gästen); im Testbetrieb bezahlt man per Knopf, der Anzahlungsbeleg entsteht an der Kassa des Standorts. Für den nächsten größeren Termin in Graz hat die Rezeption 30 % bar angezahlt; beim Abrechnen zeigt die Kassa „Anzahlung abgezogen“. Für dort im Kalender gebuchte Termine gibt es im Termin „Karte per Link anfordern“; der Link kommt in Mailpit an. Zum Ausprobieren der Rückerstattung den Beleg eines der beiden Online-Gutscheine an der Kassa stornieren.
- **Posteingang:** acht Anfragen per Mail (Deutsch und Englisch, eine Absage, eine Frage), Treatwell, SMS, WhatsApp und Anruf. Die Ergebnisse stehen fest (Art, Kurzfassung, freie Zeiten, Antwortentwurf), auch ohne Schlüssel für die KI; nur die Treatwell-Buchung geht durch die Verarbeitung.

Berichte, Kosten, Buchhaltungs- und Lohnexport und der Vergleich mit anderen Spas haben damit Werte für den laufenden und den vergangenen Monat.

## Beispiel-Fälle

Sonderfälle zum Nachsehen und Ausprobieren. Sie entstehen am Ende des Einspielens (`Demo/Cases`, vor Online-Gutscheinen und Posteingang) über dieselben Dienste wie im Betrieb. Jeder Fall hat eine eigene Person, deren Notiz mit „Beispiel-Fall:“ beginnt, ohne Mailadresse und Telefon, wenn die Tabelle nichts anderes sagt: im Kalender oder in der Kundensuche nach dem Namen suchen. Die Kassafälle laufen an der Kasse WIEN-1; ihre Belege tragen die Zeit des Einspielens. Die Tage zählen vom Einspielen an; ist das Spa an dem Tag geschlossen oder nichts frei, ist es der nächste passende Tag im eingespielten Zeitraum. Lässt sich ein Fall nicht anlegen, steht er als Warnung „Beispiel-Fall … übersprungen“ im Protokoll der API, das übrige Beispiel-Spa entsteht trotzdem. Die Fälle zu Lager und Einkauf stehen in einer eigenen Tabelle darunter: sie findet man im Lager über den Materialnamen „Beispiel: …“, Bestellungen auch über ihre Anmerkung.

Die Spalte „Termin“ nennt den Normalfall. Ist die Woche beim Einspielen voll, liegt ein Termin bis zu drei Wochen später oder früher; wo am Datum etwas hängt (Aktion, Frist, „heute“), endet die Suche früher.

| Fall | Suchbegriff (Kundenname) | Standort | Tag |
| --- | --- | --- | --- |
| Gruppe mit einem Gast ohne Namen, beide mit Behandlung | Olivia Ohnename-Heute | Wien | heute (spät am Tag schon eingecheckt oder abgeschlossen); sind in diesen Tagen nirgends zwei Personen zugleich frei, haben Malee Chaiyasit und Marco Berger an dem Tag den ganzen Tag Dienst |
| Gast ohne Namen, der nur die Sauna nutzt | Sandra Ohnename-Sauna | Wien | in 3 Tagen |
| Gruppe mit Gast ohne Namen, abgeschlossen und kassiert (Beleg von heute an der Kasse WIEN-1) | Karl Ohnename-Kassiert | Wien | vor 2 Tagen; in einer vollen Woche mit Ganztagsdienst wie oben |
| Paar im Paarraum, eine Person ohne Namen | Paula Ohnename-Paar | Wien | in 4 Tagen; ist der Paarraum in dieser Woche voll, am nächsten Samstag (sonst Montag), an dem Elif Demir und Siriporn Kaewdee dafür den ganzen Tag Dienst haben |
| Name der Begleitung nachträglich eingetragen (im Änderungsverlauf sichtbar) | Nora Ohnename-Benannt, Begleitung Felix Nachgetragen | Wien | in 2 Tagen; in einer vollen Woche später oder mit Ganztagsdienst wie oben |
| Kunde nur mit Vornamen | Ronja-Nurvorname | alle (Kundenstamm) | ohne Termin |
| Kunde nur mit Nachnamen | Nurnachname | alle | ohne Termin |
| Kunde mit Mailadresse, aber ohne Telefon | Tanja Ohnetelefon | alle | ohne Termin |
| Kunde ohne Mailadresse und Telefon, mit künftigem Termin | Konrad Ohnekontakt | Wien | morgen |
| Mögliche Dublette: zweimal derselbe Name, einmal mit Mailadresse, einmal mit Telefon. Beim Neuanlegen von „Dora Doppelt“ zeigt die App beide | Dora Doppelt | alle | ohne Termin |
| Minderjähriger Gast (15 Jahre) | Mia Minderjährig | alle | ohne Termin |
| Anonymisierter Gast: ein kassierter Besuch bleibt, Name, Notiz und Kontakt sind weg. Nicht in der Kundensuche, nur im Kalender | Gelöschter Gast | Wien | vor 3 Tagen |
| Kennzeichen „Nicht mehr buchen“ mit Grund | Boris Nichtbuchen | alle | ohne Termin |
| Kennzeichen „Braucht mehr Zeit“ | Zita Mehrzeit | alle | ohne Termin |
| Kennzeichen „Leitung informieren“ | Ingo Leitungsinfo | alle | ohne Termin |
| Kennzeichen „Nicht bei mir“ (Lena Huber) | Nils Nichtbeimir | alle | ohne Termin |
| Rechnungen gehen an eine Firma (abweichender Rechnungsempfänger mit UID) | Rita Firmenrechnung | alle | ohne Termin |
| Vier Personen als zwei Paarbuchungen (gebucht werden nur Einzel- und Paarbuchungen), jede Person mit eigener Behandlung, das zweite Paar möglichst zur selben Zeit (nötigenfalls haben Elif Demir, Lena Huber, Malee Chaiyasit, Marco Berger und Sophie Gruber an dem Tag den ganzen Tag Dienst) | Gudrun Vierergruppe | Wien | in 3 Tagen; in einer vollen Woche später (bis zu 3 Wochen) |
| Nur Sauna, ohne Behandlung | Selma Nursauna | Wien | morgen |
| Terminserie, jede Woche (vergangene Termine abgeschlossen) | Serena Serientermin | Wien | ab vor ein bis zwei Wochen bis zum Ende des Zeitraums |
| Reservierung aus dem Posteingang, noch offen | Olga Reserviert-Offen | Wien | in 2 Tagen |
| Reservierung bestätigt | Berta Reserviert-Bestätigt | Wien | in 2 Tagen |
| Reservierung freigegeben (Termin storniert, Anfrage wieder auf „Prüfen“) | Frieda Reserviert-Freigegeben | Wien | in 2 Tagen |
| Gast meldet 20 Minuten Verspätung | Vera Verspätet | Wien | heute; nach Ladenschluss der nächste Öffnungstag |
| Behandlung begonnen, noch nicht fertig gemeldet | Bettina Begonnen | Wien | heute; läuft zur Uhrzeit des Einspielens nichts, ein früherer Termin von heute oder vom letzten Öffnungstag |
| Behandlung begonnen und fertig gemeldet | Franz Fertig | Wien | heute oder der letzte Tag davor |
| Vom Spa abgesagt | Hugo Spaabsage | Wien | in 2 Tagen |
| Absage zurückgenommen (im Änderungsverlauf sichtbar) | Resi Absagezurück | Wien | in 3 Tagen |
| Späte Absage, drei Stunden vor Beginn (Frist 24 Stunden) | Sven Spätabsage | Wien | gestern |
| Termin nach der Öffnungszeit („Trotzdem buchen“) | Nadja Nachöffnung | Wien | in 2 Tagen |
| Warteliste, inzwischen gebucht | Wanda Warteliste-Gebucht | Wien | Termin morgen |
| Warteliste, vom Gast ausgetragen | Willi Warteliste-Storniert | Wien | ohne Termin |
| Warteliste, Zeitraum abgelaufen (steht nicht mehr in der offenen Liste, nur beim Gast) | Wilma Warteliste-Abgelaufen | Wien | bis vor 2 Tagen |
| Tagesnotiz und Zettel in einer Raumspalte (Text beginnt mit „Beispiel-Fall:“) | ohne Kunde | Wien | heute |
| Sperrzeit „Wartung der Behandlungsliege“ in einem Raum | ohne Kunde | Wien | in 5 Tagen |
| Geteilter Dienst (9–12 und 15–19 Uhr) | Person Petra Teildienst | Wien | in 2 Tagen |
| Abwesenheit: ein Antrag offen, einer genehmigt (steht im Dienstplan), einer abgelehnt | Person Anna Antrag | Wien | genehmigt in 8 bis 10, abgelehnt in 15, offen in 30 bis 34 Tagen |
| Krank gemeldet, die Termine des Tages sind noch umzubuchen | Person Kerstin Krankgemeldet, Gäste Karin Umbuchen-Eins und (wenn noch Platz war) Lukas Umbuchen-Zwei | Wien | heute; nach Ladenschluss der nächste Öffnungstag |
| Ausgeschiedene Person mit einem vergangenen Termin (künftige kann sie nicht haben: das Ausscheiden ist erst ohne offene Termine möglich) | Person Emma Ehemalig, Gast Gerda Stammgast-Ehemalig | Wien | vor 3 Tagen |
| Befristetes Konto, abgelaufen | `aushilfe.sommer@demo.aispa.test` | Wien | seit 5 Tagen |
| Karte mit 8 € Trinkgeld | Tina Trinkgeld | Wien | Beleg von heute |
| Teilzahlung: Behandlung bezahlt, Produkt noch offen | Theo Teilzahlung | Wien | Rechnung offen |
| Offene Rechnung, noch nichts bezahlt | Oskar Offenerechnung | Wien | Rechnung offen |
| Zwei Besuche auf einer Rechnung, aus zwei Wochen (reicht der Verlauf nicht, aus derselben) | Sabine Sammelrechnung | Wien | Beleg von heute |
| Freie Zeile „Leihbademantel“ | Frida Freiezeile | Wien | Beleg von heute |
| Position mit 10 % Umsatzsteuer | Zehra Zehnprozent | Wien | Beleg von heute |
| Paket mit 5 Behandlungen, eine eingelöst | Pia Paket-Angebrochen | Wien | Beleg von heute |
| Paket mit 2 Behandlungen, beide eingelöst | Paul Paket-Aufgebraucht | Wien | Beleg von heute |
| Gutschein teilweise eingelöst, Rest mit Karte; Guthaben übrig | Greta Gutschein-Restwert | Wien | Beleg von heute |
| Gutschein (300 €) höher als die Rechnung | Hanno Gutschein-Höher | Wien | Beleg von heute |
| Gutscheinverkauf storniert | Stefan Storno-Gutscheinverkauf | Wien | Beleg von heute |
| Gutschein-Einlösung storniert, Gutschein hat wieder den vollen Wert | Erwin Storno-Einlösung | Wien | Beleg von heute |
| Produktverkauf storniert | Peter Storno-Produkt | Wien | Beleg von heute |
| Die Rezeption storniert ihren eigenen Beleg (innerhalb von 15 Minuten) und kassiert neu | Rosa Storno-Rezeption | Wien | Beleg von heute |
| 30 % Rabatt, von der Inhaberin mit PIN freigegeben | Petra Pinrabatt | Wien | Beleg von heute |
| 3 % Barzahlungsrabatt (die Einstellung ist danach wieder aus) | Barbara Barzahlerin | Wien | Beleg von heute |
| Aktion „Kurzfristig frei“, drei Stunden vorher gebucht | Kurt Kurzentschlossen | Wien | Beleg von heute |
| Rechnung an eine Firma zum Beleg | Franziska Firmenbeleg | Wien | Beleg von heute |
| Anzahlung beim Kassieren abgezogen (beide Belege von heute, der Termin liegt zurück) | Anja Anzahlung-Verrechnet | Wien | Beleg von heute |
| Anzahlung zurückgegeben, Termin bleibt gebucht | Anke Anzahlung-Retour | Wien | Termin in 3 Tagen |
| Nullbeleg | ohne Kunde | Wien | Beleg von heute |
| Ersatzbeleg nach einem Ausfall, nacherfasst | Ernst Ersatzbeleg | Wien | Beleg von heute, Ersatzbeleg zwei Stunden früher |
| Gast ohne Namen mit Anzahlung, die Gruppe sagt ab: Anzahlung noch offen | Gabi Anzahlung-Gastabsage | Wien | Termin in 4 Tagen; in einer vollen Woche später oder mit Ganztagsdienst wie oben |
| Gast ohne Namen mit Anzahlung, das Spa sagt ab und gibt sie zurück | Simone Anzahlung-Spaabsage | Wien | Termin in 4 Tagen; in einer vollen Woche später oder mit Ganztagsdienst wie oben |
| Nachgetragener Gast, Gutschein eingelöst, Beleg storniert | Nico Nachgetragen-Storno (gebucht von Nadine Begleitung-Gutschein) | Wien | Besuch vor 2 Tagen |
| Kundenrabatt auf das Produkt, Aktion „Herbstzauber“ auf die Behandlung, Teil mit Gutschein | Doris Dreifachrabatt | Wien | Beleg von heute; in einer vollen Woche ein Termin bis zu 10 Tage zurück (so lange gilt die Aktion schon) |
| Anzahlung und Behandlungsgutschein über den vollen Preis: erst Anzahlung zurück, dann einlösen | Gisela Anzahlung-Gutschein | Wien | Beleg von heute |
| Beleg von gestern (Tag schon abgeschlossen) heute storniert | ohne eigene Person: in der Belegliste der Storno mit Grund „Beispiel-Fall: gestern doppelt kassiert“ | Wien | letzter abgeschlossener Tag |
| Gutschein (35 €), seit 3 Tagen abgelaufen | Elke Gutschein-Abgelaufen | Wien | verkauft am ersten Tag des Verlaufs |
| Gutschein (45 €), läuft in 10 Tagen ab | Bernd Gutschein-Baldablauf | Wien | verkauft am ersten Tag des Verlaufs |

### Lager und Einkauf

Jeder Fall hat ein eigenes Material ohne Lieferant, am Standort Wien. Die Bestellungen gehen an den Großhandel Wellnessbedarf.

| Material | Lagerort | Was man sieht |
| --- | --- | --- |
| Beispiel: Massagekerze | Hauptlager | Inventur mit Differenz: 17 statt 20 gezählt |
| Beispiel: Teelicht | Verkaufsregal Rezeption | Zählung vom Handy, noch offen (8 statt 10) |
| Beispiel: Duftsäckchen | erster Raumschrank | Zählung vom Handy, eingereicht und noch abzuschließen (8 statt 10) |
| Beispiel: Badekugel | zweiter Raumschrank | Zählung vom Handy, verworfen; der Bestand blieb bei 10 |
| Beispiel: Ölflakon | Hauptlager | Abschreibung von 2 Stück mit Grund „Bruch beim Auspacken“ |
| Beispiel: Kräuterstempel | Hauptlager, erster Raumschrank, Hauptlager Graz | 6 Stück in den Raumschrank umgelagert, 10 nach Graz |
| Beispiel: Gesichtsmaske | Hauptlager | Charge „BSP-ALT“, seit 3 Tagen abgelaufen (Ablaufliste) |
| Beispiel: Badezusatz | Hauptlager | zweiter Wareneingang zu 5,20 € statt 4 €; Einstandspreis jetzt 4,60 € |
| Beispiel: Peelingsalz | Hauptlager | Fehlbestand: eine Behandlung von Fiona Fehlbestand verbraucht 50 g, da waren 20 g. Das Material bleibt im Rezept dieser Behandlung und zählt zu ihrem geplanten Verbrauch und ihren Kosten |
| Beispiel: Einwegslipper | Bestellung | Entwurf über 100 Stück |
| Beispiel: Waschhandschuh | Bestellung, Hauptlager | teilweise geliefert: 30 von 50 |
| Beispiel: Haarband | Bestellung, Hauptlager | überliefert: 48 statt 40, abgeschlossen |
| Beispiel: Zierkiesel | Bestellung | storniert, ohne Lieferung |

### Online und Treatwell

Diese Fälle entstehen nur, wenn die Testzahlung eingeschaltet ist (`OnlineVouchers:PaymentProvider` = `Test`: in der Entwicklung und im Beispiel-Spa der Windows-App, nie im echten Betrieb). Sonst fehlen alle zusammen, und das Protokoll nennt das in einer Zeile. Sie laufen nach allen anderen Fällen; ihre Belege entstehen an der Kasse des Standorts mit der Uhr des Rechners. Die Käufer der Online-Gutscheine und Paula Treatwell-Bezahlt haben eine erfundene Mailadresse. Die Windows-App schaltet im Beispiel-Spa dazu das Online-Modul ein, damit man die Fälle sieht. Ist der PC im Netz freigegeben, bleibt es aus, sonst könnten andere Geräte dort ohne Anmeldung buchen. Der Posteingang bleibt in der Windows-App ausgeblendet (eigenes Modul): Treatwell- und Reservierungsanfragen sieht man nur in der Entwicklung und im Server-Betrieb.

| Fall | Suchbegriff (Kundenname) | Standort | Tag |
| --- | --- | --- | --- |
| Anzahlung per Link angefordert, noch offen (verfällt nicht) | Olga Anzahlung-Offen | Graz | Termin in 4 Tagen |
| Anzahlung online bezahlt, Anzahlungsbeleg an der Kasse | Bruno Anzahlung-Bezahlt | Graz | Termin in 4 Tagen |
| Anzahlung nicht bezahlt: Termin automatisch freigegeben | Vera Anzahlung-Verfallen | Graz | abgesagter Termin in 4 Tagen |
| Anzahlung bezahlt, abgesagt, Beleg storniert und erstattet | Erich Anzahlung-Erstattet | Graz | abgesagter Termin in 4 Tagen |
| Karte für die Ausfallgebühr hinterlegt (die Karte wird einige Zeit nach dem Termin automatisch gelöscht) | Karin Karte-Hinterlegt | Salzburg | Termin in 4 Tagen |
| Nicht erschienen, Ausfallgebühr eingezogen | Armin Ausfallgebühr | Salzburg | Termin in den letzten Tagen |
| Gutschein online bestellt, Zahlung offen | Otto Onlinegutschein-Offen | Wien | Bestellung von heute |
| Gutscheinbestellung abgebrochen | Agnes Onlinegutschein-Abgebrochen | Wien | Bestellung von heute |
| Gutschein bezahlt, aber nicht ausgestellt. Bleibt so, weil die Nachholung nur zwei Tage zurückreicht; der Betriebsstatus der Warteschlange meldet ihn dauerhaft. Bekannt offen: in der App lässt er sich nicht abschließen | Hubert Onlinegutschein-Hängt | Wien | bezahlt vor 3 Tagen |
| Gutschein online gekauft, storniert und erstattet | Elsa Onlinegutschein-Erstattet | Wien | Beleg von heute |
| Treatwell-Buchung, dort schon bezahlt | Paula Treatwell-Bezahlt | Wien | Termin in 4 Tagen |
| Treatwell-Buchung mit offener Zuordnung (im Posteingang entscheiden) | Theresia Treatwell-Zuordnung (zweimal: bestehende Kundin und vorläufiger Gast) | Wien | Termin in 4 Tagen |
| Treatwell-Buchung kollidiert mit einem Termin und steht nur im Posteingang | Konstanze Kollision-Belegt | Wien | Termin in 4 Tagen |

Nicht dabei ist ein Gast ohne Namen, der nicht erschienen ist und eine Ausfallgebühr zahlt: Weder in Salzburg noch in Wien (mit der Signaturmassage) gab es zu jedem Zeitpunkt des Einspielens eine freie vergangene Zeit für beide Gäste.

## Grenzen

- Die Zahlen sind plausibel, nicht repräsentativ; die Auslastung liegt bewusst unter dem Median der Vergleichsgruppe, damit der Vergleich etwas zu zeigen hat.
- Der Datensatz kommt nur in eine leere Datenbank. Wer ihn nach einer Änderung neu sehen will, leert die Datenbank.
- Weil „heute“ der Tag des ersten Starts ist, liegen die Termine nach einigen Wochen alle in der Vergangenheit. Liegt der späteste Termin weniger als 14 Tage voraus, spielt die API die Daten beim Start im Debug-Build und im Beispiel-Spa selbst neu ein; sonst meldet sie es im Log und auf der Anmeldung der Windows-App, und man lädt von Hand neu (Befehl „Beispiel-Spa neu einspielen …“ an `postgres` im Aspire-Dashboard). Regeln und Schutz für eingespielte Sicherungen: [development.md](development.md).
