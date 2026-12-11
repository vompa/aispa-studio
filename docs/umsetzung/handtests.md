# Handtests

Die Handtests stehen seit dem 30.11.2026 nach Themen geordnet im Ordner [handtests/](handtests/README.md): je Maske ein Prüfgang, dazu die Prüfungen mit eigener Umgebung. Die Blöcke je Aufgabe bis T-155 stehen unverändert im [Archiv](handtests/archive-2026-11.md), die Blöcke bis Slice 147 in der Manuellen Testliste der jeweiligen Rundenakte unter [work/rounds/](../../work/rounds/).

Diese Datei ist der Eingang: Jede Aufgabe trägt beim Abschluss ihren Block hier ein ([arbeitsweise.md](../arbeitsweise.md) Abschnitt 9):

- Überschrift `### T-NNN – Titel`
- eine Zeile `Start:` (wie die App gestartet und wohin navigiert wird)
- nummerierte Schritte, nach jedem Schritt eine Zeile `Expected:`
- `Closes: Ä…` mit den erledigten Befunden
- `Result: ☐`, nach dem Handtest `Result: ☑` oder `Result: ☒` mit kurzer Notiz

Beim Rundenabschluss wird geprüft, dass jede Aufgabe der Runde einen vollständigen Block hat. Danach wandern die Schritte in die passende Themendatei, mit der Aufgabe als Quelle; der Block kommt ins Archiv der Runde.

## Eingang

### T-295 – Anzahlung retournieren lehnt gemischte Belege ab
Start: Beispiel-Spa in der Windows-App neu einspielen, als Inhaberin anmelden, Standort Wien, ohne Netzfreigabe; im Kalender einen künftigen, gebuchten Termin ohne Anzahlung öffnen.
1. **Anzahlung kassieren …** wählen, die Rechnung anlegen, an der Kassa ein Produkt dazulegen und alles bar kassieren.
Expected: Am Termin steht der Abschnitt **Anzahlung** mit Betrag, Zahlungsweg und Beleg.
2. **Anzahlung retournieren …** wählen, einen Grund eintragen und **Retournieren** wählen.
Expected: Die Meldung sagt „Auf dem Anzahlungsbeleg steht noch anderes. Den Beleg an der Kassa mit „Stornieren“ aufheben und den Rest neu kassieren.“ Es entsteht kein Storno-Beleg, die Anzahlung steht weiter am Termin.
3. An der Kassa den Anzahlungsbeleg mit **Stornieren** aufheben.
Expected: Die Rechnung ist wieder offen, mit Anzahlung und Produkt.
4. Die Zeile der Anzahlung entfernen und den Rest kassieren.
Expected: Der neue Beleg enthält nur das Produkt.
Closes: Aufgabe T-295
Result: ☐

### T-294 – Anzahlung retournieren schließt die Rechnung
Start: Beispiel-Spa in der Windows-App neu einspielen, als Inhaberin anmelden, Standort Wien, ohne Netzfreigabe; im Kalender einen künftigen, gebuchten Termin ohne Anzahlung öffnen.
1. **Anzahlung kassieren …** wählen, die Rechnung anlegen und bar kassieren.
Expected: Am Termin steht der Abschnitt **Anzahlung** mit Betrag, Zahlungsweg und Beleg.
2. **Anzahlung retournieren …** wählen, einen Grund eintragen und **Retournieren** wählen.
Expected: Die Meldung nennt den Storno-Beleg.
3. Die Kassa öffnen und die geparkten Rechnungen ansehen.
Expected: Die Rechnung der Anzahlung steht nicht darin.
4. Denselben Termin öffnen.
Expected: **Anzahlung kassieren …** ist wieder da und lässt sich kassieren.
Closes: Aufgabe T-294
Result: ☐

### T-293 – Beispieldaten mit Sonderfällen
Start: Beispiel-Spa in der Windows-App neu einspielen, als Inhaberin anmelden, Standort Wien, ohne Netzfreigabe.
1. Im Kalender nach „Ohnename“ suchen und die Gruppe von heute öffnen.
Expected: Der zweite Gast steht ohne Namen da und zeigt keine Angaben der buchenden Person.
2. An der Kassa die Belege von heute öffnen.
Expected: Unter anderem Belege mit Trinkgeld, 10 %, Storno und Nullbeleg.
3. Im Lager nach „Beispiel:“ suchen.
Expected: Die Materialien aus der Tabelle in testdaten.md, das Peelingsalz im Minus.
4. An der Kassa „Online-Zahlungen“ öffnen.
Expected: Die Gutscheinbestellungen der Beispiel-Fälle stehen in der Liste.
Closes: Aufgabe T-293
Result: ☐

### T-286 – Listen schneiden nichts mehr still ab
Start: Windows-App mit Beispieldaten, als Inhaberin; Verwaltung, Lager, Standort Wien, Bewegungen, Zeitraum 30 Tage.
1. Den Zeitraum unverändert lassen.
Expected: Unter der Liste steht „1.000 von … Bewegungen. Zeitraum enger wählen.“
2. Als Lagerort „Schrank Raum Lavendel“ wählen.
Expected: Die Bewegungen dieses Lagerorts erscheinen; die Liste ist nicht leer.
Closes: Aufgabe T-286
Result: ☑

### T-284 – Gutschein suchen an der Kassa
Start: Windows-App mit Beispieldaten, als Inhaberin; Kassa, eine offene Rechnung eines Gastes mit Gutscheinen, Zahlungszeile „Gutschein“.
1. In der Zahlungszeile **Gutschein suchen** wählen.
Expected: Die Leiste öffnet rechts, der Fokus steht im Suchfeld; die Gutscheine des Gastes der Rechnung stehen oben.
2. Drei Zeichen eines Codes, danach den Namen der Käuferin eingeben.
Expected: Treffer mit nur vier sichtbaren Zeichen des Codes, Zähler „n von m“; abgelaufene tragen ein Kennzeichen.
3. Einen Treffer mit **Übernehmen** wählen.
Expected: Die Leiste schließt, der vollständige Code steht ungekürzt im Feld, Restwert und Betrag erscheinen.
4. Die Leiste erneut öffnen und Esc drücken.
Expected: Die Leiste schließt, der Fokus kehrt zurück.
Closes: Aufgabe T-284
Result: ☑ 09.12.2026 per Computersteuerung, Schrift „Groß“ und „Sehr groß“. Nicht gesehen: Treffer des Rechnungsgastes, abgelaufener Treffer, mehr als 25 Treffer, Fehlerfall.

Ohne Block, weil die Aufgabe nichts Sichtbares ändert: Antwortvorschläge auf Fragen kennen Anreise, Schließtage, Hinweise der Behandlungen und den Gutscheinkauf (19.11.2026); Erinnerung vor Ablauf der Frist für Karte oder Anzahlung (Mail an den Gast nach Stunden Wartezeit; durch Tests gedeckt), Obergrenze von 2 Erinnerungen je Gast und Tag (greift nur bei nachgebuchten Terminen; durch Test gedeckt), Entscheidung zur Mindestlücke (nur Doku), Kopfzeile `List-Unsubscribe` in der Erinnerung an die nächste Behandlung, Lückenvorschläge mit Treatwell-Hinweis und Einwirkzeit (ein Treatwell-Termin lässt sich ohne echtes Postfach nicht von Hand erzeugen; durch Ansichtstest gedeckt), Erinnerung nach 48 Stunden mit Verbindung (derselbe Satz wie im Block „Hinweis nach 48 Stunden“, nur unter „Beim Abgleich nicht übernommen“), Kassa ohne Verbindung Schritt 1 (nur Schnittstelle; der Block kommt mit Schritt 2), T-013 (Entscheidung, nur Doku), T-014 (Entscheidung, keine Änderung), T-016 (Sichtung der zurückgestellten Kleinigkeiten), T-030 (CI-Zeitlimits), T-033 (Beispieldaten und Test), T-034 (Werkzeug knip, unbenutztes Paket entfernt), T-035 (Skill und Doku), T-040 (ADR und Konzept, nur Doku), Export/Import Aufgabe A (Export-Dienst, Knopf ohne Seite; der Knopf ist im Block „Export/Import B“ geprüft), Verwaltungsmasken Schritt 1 (T-060: Regeln und zwei Bausteine, noch in keiner Maske verwendet), T-085 (Bildskript der Handbuchbilder, nur Werkzeug), T-089 und T-090 (Beispieldaten nur für die Vorschau im Designer), T-134a (API der Ersteinrichtung: feinere Schritte und Bereitschaftsprüfung, die App zeigt sie erst mit T-135), T-134b (API des Startkatalogs, die App zeigt ihn erst mit T-135b), T-137 (Befund zum Kassa-Assistenten, nur ein Dokument), T-164 (Hilfe in Einfacher Sprache mit Bildern: nur Texte, Bilder und Bildtests der Hilfe), T-167 (Hilfebilder neu erzeugt, keine Änderung an der App), T-168 (nur Ansichtstest und ein Hilfebild), T-169 (CI: Linter und knip, kein sichtbarer Unterschied), T-170 (CI: ein veralteter Test, Entfernen-Knöpfe der Behandlung 2 px breiter), T-171 (Testregel und Ansichtstests: nur Tests und Doku), T-178 (Port-Suche für die Freigabe im Netz ohne Listener auf allen Netzwerkkarten, durch Test gedeckt), T-177 (API-Image und Healthcheck im Mehrinstanz-Compose; per Compose-Lauf geprüft), T-157 (Windows-Code gekennzeichnet, ADR 0111; nur Attribute, Analyzer-Regel und ein Quelltext-Test, unter Windows unverändert), T-175 (Images von API und Web in ghcr.io: Workflow, Compose-Datei und Doku; der echte Lauf entsteht erst beim ersten Versions-Tag nach Freigabe), T-188 (Anonymisieren behält die Vermerke „Kein Ersatz gewünscht“; durch Test gedeckt), T-190 (keine Auskunft als PDF für anonymisierte Gäste; durch Test gedeckt), T-191 (Absagen zur Warteliste stehen in der Auskunft; durch Test gedeckt), T-195 (zwei gleichzeitige erste Registrierungen auf leerer Datenbank ergeben nur ein Spa; von Hand nicht treffsicher auszulösen, durch Test gedeckt), T-200 (Avalonia 12.2.1; keine gewollte sichtbare Änderung; Build und Desktop-Suite, Ergebnis im PR-Protokoll), T-199 (Sperre gegen neue feste Oberflächentexte; nur Tests und Doku), T-202 (Schriftwerte nur auf dem Oberflächen-Thread; unter Windows unverändert, durch Test gedeckt), T-220 (Doku nachgezogen, ADR 0116; nur Doku), T-225 (Berechtigungsprüfung am Standort; durch Test gedeckt), T-226 (Sperren in der PIN-Sitzung am Empfangsgerät; durch Test gedeckt), T-246 (Personalverwaltung und Empfangsgerät in der PIN-Sitzung gesperrt; durch Test gedeckt), T-229 (Prüfung der PostgreSQL-Hauptversion im Paketbau und beim Start; eine abweichende Version lässt sich ohne zweites Paket nicht von Hand herstellen, durch Test gedeckt), T-230 (Wiederherstellen legt eine nicht startende Datenbank beiseite; ein beschädigter Datenordner lässt sich nicht gezielt von Hand herstellen, durch Test gedeckt), T-231 (Stand vor dem Update im Einzelplatz; ein echtes Update mit neuer Fassung lässt sich von Hand nicht auslösen, durch Test gedeckt), T-232 (ältere App an neuerer Datenbank startet nicht; eine neuere Datenbank lässt sich nur mit einem zweiten App-Stand von Hand herstellen, durch Test gedeckt), T-234 (Sicherungen: 14 Tage plus erste Sicherung jedes Monats; eine Aufbewahrung über Monate lässt sich von Hand nicht herstellen, durch Test gedeckt), T-233 (Hilfe nennt die Zugänge, die nach dem Wiederherstellen neu einzutragen sind; nur Texte). Assistent findet freie Wörter in den Betriebsinformationen (T-238, 06.12.2026), von den API-Tests abgedeckt; freie Suche findet auch Material (T-243, 06.12.2026), von den API-Tests abgedeckt (nur der Abbruch bei „Kosmetik“ im laufenden Programm bleibt zu beobachten). T-247 (Antworten des Assistenten zur Anamnese gehen nicht mehr zum Umformulieren an die KI, 08.12.2026; nur mit Claude-Schlüssel sichtbar, durch Test gedeckt). T-248 (drei veraltete Ansichtstests an T-242 und T-245 angepasst, 08.12.2026; nur Tests und Doku). T-250 (Krankenstand geht nicht mehr an die KI, 08.12.2026; nur mit Claude-Schlüssel sichtbar, durch Test gedeckt).

### T-252 – Export und Import nach einem Seitenwechsel
Start: Windows-App mit Beispieldaten, echtes Fenster, als Inhaberin.
1. **Kunden** öffnen, zu **Kalender** wechseln, zurück zu **Kunden**, **Exportieren** wählen.
Expected: Der Speicherdialog erscheint; nach dem Speichern nennt eine Meldung die Datei.
2. Ebenso **Kunden importieren …**, im Kalender **Terminliste exportieren …** und auf der Kundenkarte **Daten als Datei (JSON)**.
Expected: Jedes Mal erscheint der Dateidialog.
3. Nach einem Seitenwechsel in einem Termin-Panel die Telefonnummer des Gasts kopieren.
Expected: Die Nummer liegt in der Zwischenablage.
4. Beim Import bis Schritt 3 gehen und **Esc** drücken.
Expected: Der Dialog schließt.
Closes: Aufgabe T-252 (E1, C3, E2)
Result: ☑ teils — Schritte 1, 2, 4 gesehen (Speicherdialog, Dateidialog, Esc im Import); Schritt 3 nicht geprüft

### T-254 – PDFs und Management-Bericht
Start: Windows-App mit Beispieldaten, als Inhaberin; ein Gast heißt „Marić“.
1. Einen Beleg mit diesem Gast als Rechnung mit Empfänger über einen Gutschein als PDF speichern.
Expected: Der Name steht mit ć da, die Befristung „Einzulösen bis …“ steht beim Gutschein, Beträge ab 1.000 tragen den Punkt.
2. **Berichte**, Management-Bericht ohne das Häkchen **Mit anderen Spas vergleichen** als PDF speichern, dann mit Häkchen.
Expected: Ohne Häkchen kein Vergleich, mit Häkchen schon. „Das fällt auf“ steht nach Titel und Zeitraum, „Letzter Besuch“ ist gefüllt, kein Wort ist mitten umbrochen.
3. Beim Speichern einen eigenen Dateinamen vergeben.
Expected: Die Meldung „Gespeichert: …“ nennt genau diesen Namen.
4. Einen Tagesabschluss als PDF speichern und mit einem Beleg derselben Kassa vergleichen.
Expected: Beide nennen dieselbe Firmenanschrift.
Closes: Aufgabe T-254 (T1, P3, B1, B2, B3, B4 zum Teil, C4, P14)
Result: ☑ teils — Schritte 2, 3, 4 gesehen; Schritt 1 (Beleg Gast mit Empfänger) mit Rechnung GRAZ-1-683 an „Marić Test GmbH“ gespeichert; Meldung schneidet sehr langen Dateinamen rechts ab

### T-255 – Kassa ohne Verbindung und Abzug neben Anzahlung
Start: Windows-App mit Beispieldaten, als Inhaberin; Kassa. Für Schritt 2 und 3 den Server anhalten.
1. Einen Beleg stornieren.
Expected: Tagesliste und geparkte Rechnungen zeigen den neuen Stand ohne „Aktualisieren“.
2. Ohne Verbindung bei einem Termin **Einchecken und kassieren** wählen, dann einen zweiten Termin dazulegen.
Expected: Die Leiste nennt, welches Einchecken vorgemerkt ist, und behält den Hinweis.
3. Den Ersatzbeleg ausgeben.
Expected: Die Termine stehen sofort unter „Erledigt“.
4. Termin mit Anzahlung und eine weitere Position kassieren, mit einem Behandlungsgutschein über den vollen Preis.
Expected: Die Kassa lehnt ab und nennt, zuerst die Anzahlung zurückzugeben.
Closes: Aufgaben T-255 (P4, P12, P13; P11 offen) und T-236
Result: ☑ teils — Schritte 1 bis 3 gesehen; Schritt 4 nicht geprüft; rechte Kassa-Seite zeigt nach Storno noch „Bezahlt · Beleg Nr. 680“

### T-279 – Rückfrage, Bereiche, Marge, Verbindung, offene Gutscheine
Start: Windows-App mit Beispieldaten, als Inhaberin.
1. Kassa → Rechnung übernehmen mit einer nicht geprüften Kennung.
Expected: Die Rückfrage hebt „Zurück und prüfen“ hervor.
2. Bereiche → einen anderen Tag wählen.
Expected: Die Belegung steht als „höchstens x / y“.
3. Verwaltung → Kosten ansehen.
Expected: Die Spalte heißt „Marge zum Listenpreis“ und ist nicht abgeschnitten.
4. Offline gehen, im Hinweis „Verbindung prüfen“ klicken.
Expected: Ein kurzer Hinweis „Noch keine Verbindung“ erscheint; nach dem Wiederverbinden „Verbunden“.
5. Berichte → Offene Gutscheine mit mehr als zehn Einträgen.
Expected: Zehn Zeilen und der Knopf „Alle zeigen“; danach alle geladenen Zeilen, „Weniger zeigen“ stellt zehn wieder her und der Knopf bleibt sichtbar.
Closes: Aufgabe T-279
Result: ☑ teils — Schritte 1 bis 5 gesehen; Schritt 4 „Verbunden“ nicht direkt gesehen

### V9 – Allergie-Kennzeichen wird protokolliert
Start: Windows-App mit Beispieldaten, als Therapeutin mit eigenem Tagesplan; ein Gast hat einen Bogen mit Allergie-Angabe.
1. Eigenen Tagesplan öffnen und das Allergie-Kennzeichen am Termin ansehen, den Plan danach noch einmal öffnen.
Expected: Das Kennzeichen erscheint wie bisher.
2. Als Leitung bei diesem Gast die Abrufliste der Anamnese öffnen.
Expected: Ein Eintrag „Allergie-Kennzeichen im Tagesplan“ mit Datum und Name der Therapeutin; nach dem zweiten Öffnen am selben Tag kein zweiter.
Closes: Vorschlag V9
Result: ☑ — Schritt 2: genau ein Eintrag „Allergie-Kennzeichen im Tagesplan“ trotz zweimaligem Laden

### T-278 – Kassa ohne Rechnung, Warteliste, Paar-Etikett, Meldungen
Start: Windows-App mit Beispieldaten, als Inhaberin.
1. Kassa öffnen, ohne eine Rechnung zu wählen.
Expected: Es steht kein „Alles gedeckt“, „Bezahlen“ ist gesperrt.
2. In der Warteliste einen noch nicht eingecheckten Termin ansehen.
Expected: Die Zeile zeigt „nicht eingecheckt“, aber kein „fertig seit …“.
3. Im Kalender einen Paar-Termin mit einem Gast ohne Namen ansehen.
Expected: Die Beschriftung lautet „Paar …“, nicht „Spa-Tag“.
4. Einen Termin verschieben, sodass die Person nicht im Dienst ist.
Expected: Die Meldung lautet „Name ist …“ ohne Doppelpunkt nach dem Namen.
5. Hilfe öffnen und die Gliederung ansehen.
Expected: „Erste Schritte“ erscheint nur einmal.
Closes: Aufgabe T-278
Result: ☑ teils — Schritte 1, 2, 5 gesehen; 3 und 4 nicht geprüft

### T-257 – Paar-Panel-Datum, Verlauf, Zahlenformat, Mail
Start: Windows-App mit Beispieldaten, als Inhaberin.
1. Im Kalender eine Paar-Buchung beginnen und ein anderes Datum wählen.
Expected: Kopf, Knopf und Kalender zeigen den neuen Tag.
2. Eine Rechnung bar bezahlen und den Verlauf der Rechnung öffnen.
Expected: Der Eintrag lautet „… kassiert von …“ und „Beleg K1 Nr. …“ steht nur einmal mit „Nr.“.
3. Berichte → Pflichtberichte öffnen, eine Arbeitszeit über der Grenze ansehen.
Expected: Die Stundenangabe steht mit Komma, nicht mit Punkt.
4. Kunden importieren, Schritt zum Datumsformat.
Expected: Am Feld steht ein Satz, dass andere eindeutige Schreibweisen trotzdem gelesen werden.
Closes: Aufgaben T-257, T-268
Result: ☑ teils — Schritte 2 (ohne „kassiert von“), 3, 4 gesehen; 1 nicht geprüft

### T-256 – Beleg, Lager, Berichte-Kacheln, KI-Knopf
Start: Windows-App mit Beispieldaten, als Inhaberin; Fenster 1280 × 720.
1. In der Kassa eine Rechnung bezahlen.
Expected: Der Beleg zeigt alle Beträge und den Gutscheincode ganz, nichts ist abgeschnitten.
2. Das Lager öffnen, einen Artikel wählen.
Expected: Der Materialname steht ausgeschrieben; die Detailleiste steht erst bei breitem Fenster neben der Liste.
3. Einstellungen → Schrift **Groß**, dann Berichte öffnen.
Expected: Kachelüberschriften brechen an Wortgrenzen um, keine Kachel ist angeschnitten.
4. Den Knopf unten rechts ansehen und anklicken.
Expected: Er zeigt nur das Zeichen, kein Wort; ein Klick öffnet die Leiste, die sich erklärt.
Closes: Aufgabe T-256
Result: ☑ teils — Schritte 1 bis 4 gesehen; Lager-Kachel „Nachbestellen“ brach bei Schrift „Groß“ mitten im Wort um, behoben (TileMinWidth), Nachprüfung steht aus

### T-259 – Gast ohne Namen: Besuche, Kalender, Tagesstart
Start: Windows-App mit Beispieldaten, als Inhaberin; ein Termin „Gast ohne Namen“ (Gruppe mit einer Person ohne Namen) in der Zukunft.
1. Im Kalender den Termin des Gastes anklicken und Strg+Enter drücken.
Expected: Es öffnet keine Kundenkarte; ein Hinweis nennt „Gast n · Name folgt“.
2. Mit der rechten Maustaste auf den Termin klicken, **Folgetermin** wählen.
Expected: Der Hinweis nennt „Kein Folgetermin ohne Namen“; es entsteht kein Termin.
3. Die Kundenkarte der buchenden Person öffnen.
Expected: Die Besuche zählen den Termin des Gastes nicht mit; der Umsatz bleibt.
4. Den Tagesstart öffnen.
Expected: Beim Gast steht „Name fehlt, Bogen erst danach“, nicht der Name der buchenden Person.
Closes: Aufgaben T-259, T-260, T-261, T-262, T-264
Result: ☑ teils (10.12.2026, .NET 11) — Schritte 1 bis 3 gesehen; Schritt 4 nicht geprüft (der Tagesstart zeigt nur den laufenden Tag, der Gast-Termin lag in der Zukunft)

### T-265 – Anzahlung kassieren, Absage fragt
Start: Windows-App mit Beispieldaten, als Inhaberin; ein gebuchter Termin in der Zukunft mit Behandlung zu einem Preis über 50 €.
1. Termin öffnen, **Anzahlung kassieren …** wählen, den Vorschlag bestätigen, bar bezahlen.
Expected: Die Kassa öffnet mit einer Zeile „Anzahlung …“; nach dem Bezahlen steht im Terminfenster „Anzahlung bezahlt“ mit Betrag.
2. Den Termin erneut öffnen.
Expected: Der Knopf **Anzahlung kassieren …** fehlt; die Rezeption sieht den Betrag.
3. Den Termin stornieren.
Expected: Die Rückfrage nennt die an der Kassa bezahlte Anzahlung und fragt danach „Wer sagt ab?“ mit **Gast sagt ab** und **Spa sagt ab**.
4. Einen online bezahlten Termin (Beispieldaten) mit **Spa sagt ab** stornieren.
Expected: Die Anzahlung geht mit einem Storno-Beleg zurück; der Verlauf nennt „Vom Betrieb abgesagt“.
Closes: Aufgaben T-265, T-266, T-267, T-269, T-270, T-272
Result: ☑ teils — Schritte 1 bis 3 gesehen (Anzahlung 32,70 € bar, Beleg Nr. 683; Absage fragt Gast/Spa); Schritt 4 nicht geprüft

### T-251 – Nach Anzahlung an der Kassa keine zweite Anzahlung
Start: Windows-App mit Beispieldaten, als Inhaberin; Standort Graz, der kommende Termin mit dem Abschnitt **Anzahlung** (in den Beispieldaten bar an der Rezeption angezahlt).
1. Den Termin öffnen.
Expected: Weder **Anzahlung per Link** noch **Link erneut senden** erscheint.
2. Als Rezeption denselben Termin öffnen.
Expected: Kein Abschnitt **Anzahlung** und kein Knopf zum Anfordern.
Closes: P1 (Arbeitsanweisung 08.12.2026)
Result: ☑ teils — Schritt 1 gesehen (Termin mit Anzahlung ohne Link-Knöpfe); Schritt 2 nicht geprüft

### T-253 – Kurzfristige Buchung nennt die abgelaufene Frist
Start: `dotnet run --project src/AispaStudio.AppHost` mit Beispieldaten; am Standort Anzahlung (Zahlungskonto im Testbetrieb), 48 Stunden Stornofrist und eine Telefonnummer hinterlegt; Kundenbereich unter `/buchen/`.
1. Eine Zeit morgen wählen und bis zum letzten Schritt gehen.
Expected: Statt einer Erstattungsfrist steht „Die Frist für eine kostenlose Absage ist für diesen Termin schon abgelaufen.“ mit dem Betrag, der beim Spa bleibt.
2. Buchen und die Bestätigung in Mailpit öffnen.
Expected: Derselbe Satz; kein Datum in der Vergangenheit und kein „online bis“.
3. Den Termin über den Link öffnen und auf die Telefonnummer tippen oder zeigen.
Expected: Die Nummer steht beim Hinweis zum Anrufen und ist ein Link zum Anrufen.
4. In der Windows-App die Terminbestätigung dieses Termins als PDF speichern.
Expected: „Die Frist für eine kostenlose Absage oder Verschiebung ist abgelaufen.“
5. Schritt 1 mit einer Zeit in zwei Wochen wiederholen.
Expected: Die bisherigen Texte mit der Erstattung bis 48 Stunden vorher.
Closes: W1, W2 (Arbeitsanweisung 08.12.2026)
Result: ☐

### T-249 – Gast ohne Namen zeigt nichts von der buchenden Person
Start: Windows-App mit Beispieldaten, als Inhaberin; Kalender, **P**: Gast 1 ein Gast mit Anamnesebogen und Werbe-Einwilligung, Gast 2 **Name folgt**, buchen.
1. Den Termin von Gast 2 öffnen.
Expected: Statt der Karten **Anamnese** und Einwilligung steht „Anamnese und Einwilligung erst nach dem Nachtragen des Namens.“; oben steht kein Anamnese-Kennzeichen.
2. **Mein Tag** der behandelnden Person öffnen (Windows-App und Handy).
Expected: Die Karte heißt „Gast 2 · Name folgt“, ohne Besuchsangabe, Vorlieben, Verlauf und Gesundheitshinweise; Stand „Fragebogen erst nach dem Nachtragen des Namens“.
3. Kundenkarte der buchenden Person öffnen, dann die Auskunft als PDF.
Expected: Der Gast-Termin steht mit „für Gast 2“ dort; seine Termin- und Behandlungsnotiz fehlen in der Auskunft.
4. Im Termin von Gast 2 den Assistenten fragen: „schick den Bogen“.
Expected: „Erst den Namen nachtragen.“, kein Vorschlag mit dem Namen der buchenden Person.
5. Den Namen nachtragen.
Expected: Die Karten für Einwilligung und Anamnese erscheinen für den nachgetragenen Gast.
Closes: K1 (Arbeitsanweisung 08.12.2026)
Result: ☒ (10.12.2026, .NET 11) — Schritte 1 und 3 bestanden; Schritt 4 fällt durch: Der Assistent fragt „Welcher Gast ist gemeint?“, weil das Öffnen des Assistenten im Kalender die Terminauswahl aufhebt (`ShowAssistant` → `ClosePanels`); den Namen der buchenden Person nennt er nicht. Schritte 2 und 5 nicht geprüft

### T-258 – Aushang ohne Gründe, Auskunft ohne Angaben zu Gästen
Start: Windows-App mit Beispieldaten, als Inhaberin; **Dienstplan**, Wochenansicht, Woche mit Urlaub oder Krankenstand und einer Tagesnotiz, veröffentlicht.
1. **Ausgabe** → Aushang **Als PDF speichern**.
Expected: Bei jeder Abwesenheit steht nur „abwesend“; die Tagesnotiz fehlt.
2. **Ausgabe** → **Mit Notizen** ankreuzen, das Menü erneut öffnen, **Als PDF speichern**.
Expected: Die Notiz steht im PDF, die Abwesenheit heißt weiter „abwesend“.
3. Einen Termin von „Gast 2 · Name folgt“ mit Grund absagen, dann die Auskunft der buchenden Person als PDF öffnen.
Expected: Der Termin steht mit „für Gast 2“ dort, ohne den Stornogrund.
Closes: A6, T2 (Arbeitsanweisung 08.12.2026)
Result: ☑ teils (10.12.2026, .NET 11) — Schritt 3 gesehen (Auskunft als PDF: „für Gast 2“, ohne Stornogrund und Notiz); Schritte 1 und 2 (Aushang) nicht geprüft

### T-227 – Abrufe von Gesundheitsdaten vollständig protokollieren
Start: Windows-App mit Beispieldaten, als Inhaberin; Kalender, Termin eines Gastes mit ausgefülltem Anamnesebogen.
1. Den KI-Assistenten fragen: „Hat Frau … die Anamnese ausgefüllt?“ (Name des Gastes).
Expected: Die Antwort ist wie bisher: Stand des Fragebogens und Hinweise als Stichwort.
2. Im Terminfenster in der Karte **Anamnese** auf **Abrufe ansehen** klicken.
Expected: Zuoberst steht der eigene Name mit **KI-Assistent**, ohne Termin.
3. **Foto hochladen** (Foto eines Papierbogens), im Dialog **Papierbogen prüfen** warten, die Angaben ausfüllen und **Übernehmen**.
Expected: Der Dialog zeigt Foto und Vorschlag wie bisher, die Übernahme gelingt.
4. Die Abrufe schließen und erneut **Abrufe ansehen**.
Expected: Oben steht **Bogen im Termin** (Übernehmen), darunter mehrere Einträge **Fotografierter Bogen**, je mit Behandlung und Datum des Termins.
Closes: Aufgabe T-227
Result: ☐

### T-242 – Lager: Code vor der Bezeichnung
Start: Windows-App mit Beispieldaten, echtes Fenster, als Inhaberin; Verwaltung › Lager. Einem Material (z. B. „Massageöl“) über **Ändern** einen Barcode geben (z. B. 9001234567890), einem anderen nicht.
1. Reiter **Bestand**, Ansicht „Material“ öffnen.
Expected: Links steht die Spalte **Code** vor **Material**, in derselben Schriftgröße wie die übrigen Spalten (nichts unter 13 px). Das Material mit Code zeigt ihn, das ohne Code lässt das Feld leer; ein langer Code wird mit Auslassungspunkten gekürzt.
2. Reiter **Bestellen** öffnen: die Bedarfsprüfung und den Bestellvorschlag ansehen.
Expected: In der Bedarfsprüfung steht **Code** als erste Spalte, im Bestellvorschlag steht der Code links vor der Bezeichnung; ohne Code bleibt das Feld leer, die Zeilen sind sonst unverändert ausgerichtet.
3. Ansicht **Chargen** öffnen (Material mit bald ablaufender und mit abgelaufener Charge).
Expected: Bei **Bald ablaufend** und **Abgelaufen** steht **Code** als erste Spalte, **Ausbuchen** bleibt in der letzten Spalte.
4. Mit dem Screenreader (Erzähler) eine Zeile mit Code und eine ohne wählen; Mindestfenster (1100 × 680).
Expected: Der Name der Zeile beginnt bei vorhandenem Code mit „Code …“, sonst ohne; im Mindestfenster wird nichts abgeschnitten (die Bedarfsprüfung rollt seitwärts).
Closes: Aufgabe T-242
Result: ☑ teils (10.12.2026, .NET 11) — Schritte 1 bis 3 gesehen, Mindestfenster ohne Abschnitt; Screenreader (Erzähler) nicht geprüft. Befunde: Ein 13-stelliger EAN wird in der Ansicht „Material“ und im Bestellvorschlag gekürzt; eine neu gebuchte, früher ablaufende Charge fehlt in der Ablaufliste, wenn am Lagerort ältere Eingänge mit späterem Ablauf liegen

### T-241 – Lagerdetail wie das Seitenpanel eines Termins
Start: Windows-App mit Beispiel-Spa, echtes Fenster, als Inhaberin; Verwaltung › Lager › Bestand, Ansicht „Material“, „Alle Lagerorte“.
1. „Aromaöl, Mischung nach Wahl“ (oder ein Material mit Bestand an mehreren Lagerorten) doppelklicken.
Expected: Rechts steht der Name im Kopf. Die erste Karte zeigt „Gesamtbestand“, den Bestand groß mit Einheit und die Zeilen Einheit, Mindestbestand, Verbrauch geplant, Läuft ab, Wert mit Beschriftung links und Wert rechts. Die zweite Karte „Lagerorte“ zeigt je Lagerort eine Zeile mit dem Namen links und der Menge rechtsbündig, mit Trennlinien wie in der Liste. Keine Schrift ist kleiner als in der Terminleiste.
2. Ein Material unter dem Mindestbestand wählen, dann eines darüber.
Expected: Beim ersten steht rechts neben „Gesamtbestand“ eine Pille („nachbestellen“, bei Ablauf „abgelaufen“), beim zweiten keine.
3. Oben einen einzelnen Lagerort wählen und dasselbe Material öffnen.
Expected: Die Beschriftung heißt „Bestand am Lagerort“, die Karte „Lagerorte“ fehlt.
4. **Buchen**, **Nachfüllen** (nur bei Lagerort außer Hauptlager) und **Ändern** im Fuß; Mindestfenster (1100 × 680) und Schrift „Sehr groß“.
Expected: Die Knöpfe tun wie bisher; die Karten rollen, der Fuß bleibt stehen, nichts wird abgeschnitten.
Closes: Aufgabe T-241
Result: ☑ (10.12.2026, .NET 11) — Schritte 1 bis 4 gesehen, an „Aromaöl“ und „Einweg-Kosmetiktücher“; Mindestfenster mit Schrift „Sehr groß“: Karten rollen, Fuß bleibt stehen

### T-179 – Weitere Spas registrieren nur mit Schalter (Server-Betrieb)
Start: Server aus dem Repository mit `docker compose up -d --build`, in `.env` die Zeile `AISPA_ALLOW_SIGNUP=false` (das Beispiel-Spa ist eingespielt); Browser, nicht angemeldet, Seite http://localhost:5173/anmelden/.
1. **Neues Spa registrieren** klicken, Name des Spas, Land, eigenen Namen und eine neue E-Mail eintragen, **Spa registrieren und Passkey anlegen**.
Expected: Unter dem Formular steht „Auf diesem Server lassen sich keine weiteren Spas registrieren. Bitte an den Betreiber wenden.“; es kommt keine Passkey-Abfrage, niemand ist angemeldet.
2. Die Zeile aus `.env` entfernen, `docker compose up -d` wiederholen, Schritt 1 noch einmal.
Expected: Das Spa wird angelegt, die Passkey-Abfrage erscheint, danach ist die Person angemeldet.
3. Nur wenn die lokalen Daten weg dürfen: `docker compose down -v`, in `.env` `AISPA_ALLOW_SIGNUP=false` und `AISPA_DEMO=false`, `docker compose up -d`, zweimal hintereinander (dazwischen abmelden) ein Spa registrieren.
Expected: Das erste Spa wird angelegt, beim zweiten steht die Absage aus Schritt 1.
Closes: Auftrag T-179 (Befund aus T-174)
Result: ☐

### T-149 – Offene Gutscheine, Stornos unter 24 Stunden und Krankenstand in den Berichten
Start: Windows-App mit Demo-Daten, als Inhaberin angemeldet, Standort Graz Zentrum, **Verwaltung** › **Zahlen** › **Berichte**, Zeitraum **Letzter Monat**.
1. Den Reiter **Umsatz** öffnen und zur Tabelle **Offene Gutscheine** rollen.
Expected: Je Gutschein stehen vom Code nur „••••“ und vier Zeichen, die Art, Verkaufstag, Ablaufdatum oder „unbefristet“ und der Restwert; frühestes Ablaufdatum zuerst. Keine Namen. Die Summe darunter entspricht der Kennzahl **Offene Gutscheine (heute)**.
2. Im **Kalender** einen heutigen Termin stornieren (nicht „durch Betrieb“), dann im Bericht **Dieser Monat** den Reiter **No-Shows und Stornos** öffnen.
Expected: In **Stornos unter 24 Stunden** zählt der Termin unter „Unter 24 Stunden vor Beginn“, nach Beginn storniert unter „Erst nach Beginn eingetragen“. Automatisch freigegebene Termine (Anzahlung oder Karte fehlte) stehen als eigene Zeile „Nicht in der Summe“.
3. Im **Dienstplan** für eine Person gestern **Krankenstand** eintragen, dann den Reiter **Personal** öffnen.
Expected: Die Tabelle **Krankenstand** nennt die Tage im Zeitraum und im Vergleichszeitraum, ohne Namen.
4. **Ausgabe** › **Als PDF speichern**, danach **Per Mail senden** an die eigene Adresse.
Expected: Das gespeicherte PDF enthält die drei Tabellen. Das PDF aus der Mail enthält **Offene Gutscheine** und **Stornos unter 24 Stunden**, aber keinen **Krankenstand**.
5. Der Rezeption „Berichte mit Beträgen“ geben und als Rezeption den Bericht öffnen.
Expected: Kein **Krankenstand**. **Offene Gutscheine** mit gekürzten Codes.
6. Als Standortleitung ohne „Berichte mit Beträgen“ den Bericht öffnen.
Expected: Keine **Offene Gutscheine**; **Krankenstand** und **Stornos unter 24 Stunden** stehen da.
Closes: – (T-149; ADR 0107 „Offen“)

### T-182 – Stundensätze je Person nur für Leitung und Backoffice
Start: Windows-App mit Demo-Daten. Als Inhaberin unter **Verwaltung** › **Team** der Rezeption und der Standortleitung den Schalter „Berichte mit Beträgen“ geben; Navigation **Verwaltung** › **Kassa & Geld** › **Kosten**.
1. Als Rezeption mit „Berichte mit Beträgen“ anmelden, **Kosten** öffnen und zum Abschnitt **Personal** rollen.
Expected: Die Seite lädt ohne roten Fehler; Vollkosten, Kostensätze und Räume stehen da. Unter **Personal** steht nur grau „Stundensätze je Person sind für dich nicht freigegeben.“, ohne Namen und Felder.
2. Oben den **Standort** wechseln (falls der Zugang mehrere hat) oder den **Monat**.
Expected: Weiter kein roter Fehler, der Hinweis bleibt.
3. Als Standortleitung mit „Berichte mit Beträgen“ **Kosten** öffnen, bei einer Person einen Stundensatz ändern und speichern.
Expected: Die Liste unter **Personal** steht da, der Satz ist gespeichert („Gespeichert“).
4. Als Backoffice **Kosten** öffnen.
Expected: Die Liste steht da, nur lesbar.
Closes: – (T-182; Befund aus T-148 „Beim Schreiben festgestellt“)
Result: ☐

### T-148 – Kassendifferenz je Tag, Umsatzsteuer je Satz und Lohnkosten in den Berichten
Start: Windows-App mit Demo-Daten, als Inhaberin angemeldet, Standort Graz Zentrum, **Verwaltung** › **Zahlen** › **Berichte**, Zeitraum **Letzter Monat**.
1. Den Reiter **Umsatz** öffnen und zur Tabelle **Umsatzsteuer je Satz** rollen.
Expected: Je Steuersatz stehen Netto, Umsatzsteuer und Brutto, darunter **Summe**. Verkaufte Wertgutscheine stehen nicht als 0 % in der Tabelle, sondern im Satz darüber („nicht steuerbar“); Summe Brutto plus dieser Betrag ergibt **Umsatz brutto** oben.
2. Darunter **Kassendifferenz je Tag** ansehen. Wenn dort „Kein Tagesabschluss im Zeitraum.“ steht, an der **Kassa** einen Tagesabschluss mit einem um 3 € zu niedrigen Bestand machen und den Zeitraum **Dieser Monat** wählen.
Expected: Eine Zeile je Tag mit Zahl der Abschlüsse, Überschuss, Fehlbetrag (-3,00 €), Saldo und Summe.
3. Unter **Verwaltung** › **Team** › **Zeiten** für eine Person gestern vier Stunden nachtragen, dann im Bericht **Dieser Monat** den Reiter **Personal** öffnen.
Expected: Die Tabelle **Lohnkosten** zeigt die Person mit den Stunden, dem Satz aus „Kosten“ (ohne eigenen Satz mit „(Standard)“) und dem Produkt; darunter die Summe.
4. **Ausgabe** › **Als PDF speichern**.
Expected: Das PDF enthält die drei Tabellen mit denselben Zahlen.
5. Als Standortleitung ohne „Berichte mit Beträgen“ den Bericht öffnen.
Expected: Keine der drei Tabellen steht da.
6. Als Backoffice den Bericht öffnen.
Expected: Alle drei Tabellen stehen da.
Closes: – (T-148; ADR 0107 „Offen“)
Result: ☑ teils (10.12.2026, .NET 11) — Schritte 1 und 2 gesehen, Zeitraum „Dieser Monat“ (6.996,30 € + 550,00 € Wertgutscheine = 7.546,30 €); Schritte 3 bis 6 nicht geprüft

### T-147 – Grenzwerte von „Das fällt auf“ je Standort
Start: Windows-App mit Demo-Daten, als Inhaberin angemeldet, Standort Graz Zentrum, **Verwaltung** › **Zahlen** › **Berichte**.
1. Bei **Das fällt auf** auf **Grenzwerte** klicken.
Expected: Rechts geht die Leiste „Grenzwerte“ mit dem Namen des Standorts auf; zehn Felder mit den Vorgaben (5, 10, 55, 90, 35, 30, 3, 10, 20, 20); **Speichern** und **Abbrechen** stehen fest im Fuß und werden vom runden Knopf nicht verdeckt.
2. Ein Feld leeren und **Speichern** klicken; dann bei **Auslastung Personal unter** 95 eintragen und wieder speichern.
Expected: Die Leiste bleibt offen, das Feld nennt den Fehler und hat den Fokus; beim zweiten Mal „Die Untergrenze muss unter der Obergrenze liegen.“
3. Eine Meldung der Liste abschalten oder verschieben (zum Beispiel **No-Show-Quote ab** 100) und **Speichern** klicken (Strg+S geht auch).
Expected: Die Leiste schließt, Meldung „Grenzwerte gespeichert.“, der Bericht lädt neu, der Fund fehlt; eine andere Zeile nennt bei geändertem Wert den neuen Grenzwert. **Als PDF speichern** zeigt dieselbe Liste.
4. Den Standort wechseln und **Grenzwerte** öffnen.
Expected: Dort stehen die Vorgaben.
5. **Grenzwerte** öffnen, **Mit KI auswerten** wählen (mit Claude-Schlüssel) und umgekehrt.
Expected: Es ist immer nur eine der beiden Leisten offen.
6. **Standardwerte einsetzen** wählen, dann **Abbrechen**; Leiste erneut öffnen.
Expected: Die gespeicherten Werte stehen unverändert da.
7. Das Fenster auf 1100 × 680 ziehen und die Leiste öffnen.
Expected: Die Felder lassen sich rollen, der Fuß bleibt sichtbar.
8. Als Backoffice den Bericht öffnen.
Expected: Bei **Das fällt auf** fehlt **Grenzwerte**.
Closes: Auftrag T-147
Result: ☑ teils (10.12.2026, .NET 11) — Schritte 1 bis 4 und 6 gesehen; Schritte 5 (KI-Schlüssel), 7 (Mindestfenster) und 8 (Backoffice) nicht geprüft. In Graz steht die Untergrenze der Auslastung Personal jetzt auf 40

### T-176 – Azure: Infrastruktur als Code (nur mit echtem Azure-Abonnement, kostet Geld)
Start: Azure CLI mit Bicep angemeldet, eine leere Ressourcengruppe, die Images `ghcr.io/vompa/aispa-studio-api` und `-web` liegen mit einer Versionsnummer vor (siehe T-175), zwei Passwörter nur aus Buchstaben und Ziffern in `AISPA_POSTGRES_PASSWORD` und `AISPA_REDIS_PASSWORD`. Ablauf nach [docs/installation/azure.md](../installation/azure.md); `imageVersion` in `infra/azure/main.bicepparam` anpassen. Zeitaufwand rund 30 Minuten; die Ressourcen kosten, danach die Gruppe löschen.
1. Schritt 1 der Anleitung ausführen (`deployApps=false`).
Expected: Der Aufruf endet ohne Fehler. In der Gruppe stehen Log Analytics, Umgebung, PostgreSQL-Server, App `<präfix>-redis` und Job `<präfix>-migrate`; die Apps `-app` und `-worker` fehlen noch.
2. Den Job starten und die Ausführungen auflisten (Schritt 2 und 3).
Expected: Die Ausführung endet mit `Succeeded`. In der Datenbank `aispadb` gibt es das Schema `aispa` und die Erweiterung `btree_gist`.
3. Schritt 4 ausführen (`deployApps=true`).
Expected: Der Aufruf endet ohne Fehler und nennt `appUrl`. Beide Apps haben eine laufende Revision, API und Web sind bereit, der Worker läuft mit einer Instanz.
4. `<appUrl>/anmelden/` im Browser öffnen, `<appUrl>/health` und `<appUrl>/alive` aufrufen.
Expected: Die Anmeldeseite lädt über HTTPS ohne Warnung; `/health` und `/alive` antworten mit 404.
5. **Neues Spa registrieren**, Passkey anlegen, die Windows-App mit `<appUrl>` verbinden und ein Kalender öffnen.
Expected: Die Registrierung gelingt, die App verbindet sich, der Kalender lädt. Ein Termin, den ein zweites Gerät ändert, erscheint ohne Neuladen (Live-Meldung über Redis).
6. Im Portal die Instanzen der App ansehen und das Protokoll von API und Worker in Log Analytics lesen.
Expected: Der Worker meldet „Rolle Worker“ mit Hintergrunddiensten, die API-Instanzen „Rolle Api; Hintergrunddienste: keine“, keine Fehler zu Redis oder zur Datenbank.
7. `minReplicas` auf `0` setzen, Schritt 4 wiederholen, zehn Minuten nichts aufrufen, dann `<appUrl>/anmelden/` öffnen.
Expected: Die Seite lädt nach einer Wartezeit (Kaltstart, Dauer notieren); der Worker läuft weiter.
Closes: –
Result: ☐

### T-174 – Server: HTTPS-Variante mit Caddy (nur mit echtem Server)
Start: Cloud-Server oder Linux-Server im Haus mit Docker Compose 2.24 oder neuer, ein DNS-Name zeigt auf den Server, die Ports 80 und 443 sind offen; `.env` mit `AISPA_DOMAIN` und `AISPA_ACME_EMAIL`; `docker compose -f compose.yaml -f compose.https.yaml up -d --build`. Zeitaufwand rund 10 Minuten.
1. Im Browser `https://<Name>/anmelden/` öffnen.
Expected: Die Seite lädt ohne Zertifikatswarnung, das Schloss zeigt ein gültiges Zertifikat von Let's Encrypt.
2. `http://<Name>/` öffnen.
Expected: Der Browser landet auf `https://<Name>/anmelden/`.
3. `https://<Name>/health` und `https://<Name>/alive` öffnen.
Expected: Beide zeigen „404“.
4. Von einem anderen Rechner `http://<Server>:5173` und `http://<Server>:5086` aufrufen.
Expected: Keine Verbindung.
5. Im Browser `https://<Name>/anmelden/` **Neues Spa registrieren** wählen, den Passkey anlegen und den Code für die Windows-App holen. Die App ohne `--standalone` mit `https://<Name>` verbinden und den Code eingeben.
Expected: Die App verbindet sich ohne Zertifikatswarnung; es gibt keine Testkonten und kein Beispiel-Spa.
6. Auf dem Server `docker compose logs caddy` ansehen.
Expected: Eine Zeile „certificate obtained successfully“ für den Namen, keine Fehler.
Closes: –
Result: ☐

### T-160 – Tooltips verdecken keinen aufgeklappten Inhalt
Start: Windows-App mit Demo-Daten, als Inhaberin angemeldet; Fenster 1100 × 680.
1. Verwaltung › Behandlungen: eine Behandlung öffnen, den Zeiger auf **Verlauf** ruhen lassen, bis der Hinweis steht, dann klicken. Zeiger still halten.
Expected: Die Seitenleiste „Verlauf“ öffnet; kein Hinweis liegt über „Änderungen“ oder dem ersten Eintrag (T-160).
2. Im Kalender einen Termin öffnen, im Panel **Mehr** aufklappen, den Zeiger vom Knopf weg und wieder darauf bewegen und 3 Sekunden warten.
Expected: Kein Hinweis über „Erledigt“ und „Nicht erschienen“; nach dem Zuklappen erscheint der Hinweis am Knopf wieder (T-160).
3. Eine Kundenkarte öffnen, **Änderungen** aufklappen, Zeiger weg und wieder darauf, 3 Sekunden warten.
Expected: Kein Hinweis über „Angelegt von …“ (T-160).
4. Mit Tab auf einen Knopf mit Hinweis gehen (etwa Verlauf in der Kopfzeile der Behandlung).
Expected: Der Hinweis erscheint nach rund 250 ms wie bisher (T-160).
Closes: Ä… T-160 (Hinweise über aufgeklapptem Inhalt; gesperrte Knöpfe und die Pille „Keine Kontaktmöglichkeit“ bleiben offen)
Result: ☐

### T-166 – Lager: Reiter „Korrektur“ bei mehreren Lagerorten erreichbar
Start: Windows-App, als Inhaberin angemeldet, Standort mit mindestens zwei Lagerorten (z. B. Wien Innere Stadt mit Hauptlager und Verkaufsregal); Navigation **Verwaltung** › **Lager**, Reiter **Bestand**.
1. Auf **Bewegung buchen** klicken und die Reiter oben in der Seitenleiste ansehen.
Expected: Gleich beim ersten Öffnen stehen alle vier Reiter „Wareneingang“, „Nachfüllen“, „Umbuchen“ und „Korrektur“ nebeneinander (oder untereinander umgebrochen) und vollständig in der Leiste, bei Platzmangel in zwei Zeilen; keiner ist abgeschnitten.
2. Den Reiter **Korrektur** anklicken, Material, Menge „-2“ und Grund eintragen.
Expected: Die Felder „Lagerort“, „Menge mit Vorzeichen“ und „Grund“ erscheinen; **Buchen** ist bedienbar.

### T-158 – Team › Personen: Kennzahlen bei Personen anderer Standorte
Start: Windows-App mit Demo-Daten, als Standortleitung Wien angemeldet; Navigation **Team**, Bereich **Personen**.
1. Eine Person aus Graz in der Liste wählen.
Expected: Statt des roten Balkens „Kennzahlen nicht geladen“ steht ein grauer Hinweis „Kennzahlen zu dieser Person sind für dich nicht freigegeben.“; kein Knopf „Erneut laden“.
2. Eine Person aus Wien wählen.
Expected: Die Kennzahl-Kacheln erscheinen wie bisher, kein Hinweis.
3. Zurück zur Person aus Graz wählen.
Expected: Wieder der graue Hinweis, kein Balken.
Closes: –
Result: ☐

### T-173 – Hilfe: Texte und Struktur besser lesbar
Start: Windows-App, als Inhaberin angemeldet, Schrift „Normal“; Navigation **Hilfe**, Thema **Tagesabschluss**.
1. Die Navigation links ansehen.
Expected: Gruppentitel („Erste Schritte“, „Kalender“) stehen halbfett und dunkel, die Themen darunter kleiner und heller; das gewählte Thema ist halbfett auf grüner Fläche. Lange Titel brechen höchstens auf zwei Zeilen um.
2. Den Artikel lesen.
Expected: Der Text ist größer als vorher (16 px) und läuft nicht über die ganze Breite; die Bilder sind unverändert so breit wie die Spalte.
3. „Auf dieser Seite“ rechts ansehen, einen Eintrag anklicken.
Expected: Die Einträge sind kleiner als der Artikeltext, der gewählte ist halbfett mit Leiste; der Klick springt zum Abschnitt.
4. Schrift auf „Groß“ und „Sehr groß“ stellen, dazu dunkles Design.
Expected: Die Hilfe wächst mit, nichts wird abgeschnitten, alles bleibt lesbar.
Closes: –
Result: ☑ (08.12.2026)

### Kalender: Spaltenbreiten im echten Fenster (30.11.2026)
Start: laufende Windows-App (Release-Build, Demo-Daten), als Inhaberin angemeldet; Kalender, Standort Wien Innere Stadt, Dienstag 01.12.2026 (6 Personen im Dienst, 1 weitere ohne Dienst, 10 Räume), Schrift „Normal“, wenn nichts anderes dasteht. Reine Prüfung ohne Änderung am Code; gemessen über UI Automation in Pixeln der App (Anzeige 150 %), dazu Bildschirmfotos. Fenstergrößen: maximiert 1707 × 996, „1440 × 900“ (Inhalt 1425 × 863), Mindestgröße 1100 × 680.
1. Teamansicht im maximierten Fenster frisch öffnen.
Expected: Die Spalten füllen die Breite ohne Rest und ohne waagrechte Bildlaufleiste, sind gleich breit, Kopf und Spalte liegen bündig.
Ergebnis: bestanden. 6 Spalten zu je 240 (eine 239,3), zusammen 1480 im Ausschnitt von 1512; keine Bildlaufleiste, Kopf und Spalte beginnen an derselben Stelle. Rechts bleiben 24 frei, links 8 (Rand laut Ansicht: 8 links, 24 rechts, davon 16 für die senkrechte Bildlaufleiste). Am Standort Graz Zentrum (3 Personen) 3 Spalten zu je 488.
2. In die Raumansicht wechseln, bis ans Ende rollen, den Knopf „+N“ lesen.
Expected: Die Spalten sind so breit wie in der Teamansicht; der Kalender rollt waagrecht, die letzte Spalte ist ganz erreichbar; die Zahl am Knopf stimmt.
Ergebnis: bestanden mit Beobachtungen. 10 Spalten zu je 240 wie im Team, Inhalt 2472, rollt waagrecht; „+4 ›“ nennt im Hinweis genau die 4 nicht sichtbaren Räume (Ritual-Suite mit Dusche, Thai-Raum mit Bodenmatte, Finnische Sauna, Ruheraum). Am Ende ist „Ruheraum“ ganz sichtbar und bündig. Beobachtungen: (a) Am Ende zeigt der Knopf „‹ +5“, obwohl nur 4 Spalten ganz verborgen sind; die fünfte („Raum Lotus“) ist links um 8 angeschnitten, während rechts 24 leer bleiben. (b) Mit der waagrechten Bildlaufleiste erscheint auch eine senkrechte (die waagrechte nimmt 16 Höhe, „20:00“ ist angeschnitten). (c) Im Kopf lugt über der senkrechten Bildlaufleiste 16 breit das Symbol der nächsten Spalte hervor, weil der Kopf 16 breiter ist als der sichtbare Körper.
3. Zurück in die Teamansicht wechseln (maximiert); danach das Fenster in der Teamansicht auf 1440 × 900 verkleinern.
Expected: Wie Schritt 1: keine Bildlaufleiste, solange alle Spalten passen.
Ergebnis: nicht bestanden. Obwohl alle 6 Spalten passen (maximiert 6 × 240, bei 1440 × 900 6 × 193,3 = 1198 im Ausschnitt von 1230,7), bleiben eine waagrechte und eine senkrechte Bildlaufleiste stehen; der Kalender rollt waagrecht um rund 16, die erste Spalte kann um 16 angeschnitten sein, am Rand steht „‹ +1“. Entsteht nach Team → Räume → Team und beim Verkleinern des Fensters; bleibt nach „Aktualisieren“ und nach einem Tageswechsel; verschwindet beim Vergrößern des Fensters, beim Öffnen und Schließen des Seitenpanels und beim Wechsel der Schriftstufe. Deutung (nicht bewiesen): Die beiden Leisten halten sich gegenseitig (die waagrechte nimmt 16 Höhe, dadurch wird die senkrechte nötig, die nimmt 16 Breite, dadurch bleibt die waagrechte nötig), weil die Spaltenbreite aus der vollen Breite des Rollbereichs gerechnet wird und nicht aus der sichtbaren.
Nacharbeit (30.11.2026): behoben. Die Ränder um die Spalten sind rechts und unten 8 statt 24, die Spaltenbreite lässt immer 16 für die Rollleiste frei; dadurch macht keine Leiste die andere nötig. Geprüft mit dem neuen Test „Teamansicht rollt nicht waagrecht, wenn alle Spalten passen, auch mit senkrechter Rollleiste“ (vorher rot: Inhalt 1242 bei 1230 sichtbar) und allen 290 Kalendertests; im echten Fenster noch nicht nachgeprüft. Gilt auch für Schritt 7.
Nachprüfung im echten Fenster (30.11.2026): bestanden, am neu gebauten Stand mit denselben Daten. Team maximiert frisch: 6 × 240 (eine 239,3), Inhalt 1480 im Ausschnitt von 1512, keine Bildlaufleiste. Räume maximiert: 10 × 240, Inhalt 2472, rollt waagrecht, jetzt ohne senkrechte Leiste („20:00“ ganz sichtbar). Zurück im Team: 6 × 240, keine Leiste, kein „‹ +1“, erste Spalte ganz sichtbar. In der Teamansicht auf 1440 × 900 verkleinert: 6 × 193,3, Inhalt 1198 im Ausschnitt von 1230,7, keine Leiste. Gegenproben: Räume am rechten Ende: „Ruheraum“ endet bei 1681,3, sichtbar bis 1689,3 (8 Rand), Kopf und Spalte an derselben Stelle, „Raum Lotus“ links ganz sichtbar, der Knopf zeigt „‹ +4“ statt „‹ +5“ (Beobachtung (a) aus Schritt 2 entfällt). Mindestgröße 1100 × 680, Team am rechten Ende: 6 × 160, Inhalt 1000, letzte Spalte endet bei 1092,7, sichtbar bis 1100,7 (8 Rand), Kopf und Spalte an derselben Stelle. Seitenpanel offen 6 × 180 (Inhalt 1120 im Ausschnitt von 1152), geschlossen wieder 6 × 240, beides ohne Leiste. Vergrößert (Strg + Plus zweimal): 6 × 240, nur die senkrechte Leiste, Stundenbeschriftung und Linien auf gleicher Höhe, am unteren Ende „20:00“ ganz sichtbar; nach Strg 0 keine Leiste, „20:00“ ganz sichtbar. Zwei Abweichungen bleiben: (1) Bei „Tag einpassen“ steht die Stundenbeschriftung links rund 8 tiefer als ihre Linie im Raster (gemessen: Linie und Kartenoberkante 18:00 bei 655, Mitte der Beschriftung bei 661 im Bildschirmfoto; oben bei 09:00 derselbe Versatz); vergrößert liegen beide auf gleicher Höhe, im Stand vor der Nacharbeit ebenfalls. (2) Beobachtung (c) aus Schritt 2 besteht weiter: Mit senkrechter Leiste ist der Kopf 16 breiter als der sichtbare Körper, über der Leiste lugt das Symbol oder der Namensanfang der nächsten Spalte hervor (Räume „Groß“ maximiert, Team „Sehr groß“ bei 1440 × 900, Team bei 1100 × 680); ohne senkrechte Leiste nicht.
Nacharbeit (30.11.2026) zu Abweichung (1): behoben. Die Zeitleiste rutschte in die Mitte, weil unter ihr jetzt Platz für die Rollleiste frei bleibt; sie ist oben verankert. Geprüft mit dem erweiterten Test zur Teamansicht (vorher rot: „09:00“ bei 199, Linie bei 190) und allen 290 Kalendertests; im echten Fenster noch nicht nachgeprüft.
4. Team und Räume bei 1440 × 900 und bei 1100 × 680 ansehen.
Expected: Bei 1440 × 900 passen die 6 Personen; bei 1100 × 680 gilt die Mindestbreite 160, der Kalender rollt, nichts überlappt, die Karten bleiben lesbar.
Ergebnis: Breiten bestanden, Lesbarkeit bei 1100 × 680 mit Befunden. 1440 × 900: Team 6 × 193,3 (mit den Leisten aus Schritt 3), Räume 10 × 193,3, rollt, Zahlen an den Knöpfen stimmen; die Karten zeigen wegen der Höhe keine Behandlungszeile mehr. 1100 × 680: Team 6 × 160, Inhalt 1000 im sichtbaren Ausschnitt von 889, rollt berechtigt, „+1 ›“ nennt Sophie Gruber, am Ende ist die letzte Spalte ganz sichtbar; Räume 10 × 160, „Ruheraum“ ganz erreichbar, die Rollposition bleibt beim Wechsel der Ansicht erhalten. Nichts überlappt. Abgeschnitten: einzeilige Karten (25 bis 30 Minuten) zeigen nur die Uhrzeit ohne Namen („12:45–13:15 …“), in der Raumansicht ist auch die Uhrzeit abgeschnitten („13:00–13:4…“, „10:45–11:1…“); Raumnamen („Hand- und F…“, „Kosmetikka…“, „Raum Laven…“); die zweite Kopfzeile der Räume verliert die Zahl der Behandlungen („Pflege 10 Min. · …“).
5. Teamansicht maximiert: **Alle zeigen (1)** einschalten und wieder ausschalten.
Expected: Die Spalten behalten ihre Breite; mit der zusätzlichen Person rollt der Kalender.
Ergebnis: bestanden. Eingeschaltet 7 Spalten zu je 240 (Inhalt 1728), der Kalender rollt, „+1 ›“ nennt die angeschnittene Spalte; ausgeschaltet wieder 6 × 240. Beobachtung am Standort Graz Zentrum am 30.11. (1 Person im Dienst, 3 ohne): Mit „Alle zeigen“ ist jede der 4 Spalten 1480 breit, also eine Bildschirmbreite je Person, und der Kalender rollt über vier Bildschirmbreiten („+3 ›“).
6. Einen Termin anklicken (Seitenpanel öffnet), mit Esc wieder schließen.
Expected: Die Spalten passen sich der schmaleren Fläche an und danach wieder der vollen; rechts keine Lücke, kein Überstand.
Ergebnis: bestanden. Mit Panel 6 × 180 (Inhalt 1120 im Ausschnitt von 1152), ohne Panel wieder 6 × 240; der Knopf „Alle zeigen“ wandert bei offenem Panel in das Menü „…“. Am Termin wurde nichts geändert.
7. Schrift **Groß** und **Sehr groß**: Schritte 1 und 2 maximiert und bei 1440 × 900.
Expected: Wie Schritte 1 und 2; die Mindestbreite wächst mit der Schrift.
Ergebnis: Raumansicht bestanden, Teamansicht nicht bestanden. Mit größerer Schrift wird das Stundenraster höher, die senkrechte Bildlaufleiste ist dann berechtigt da; sie nimmt 16 Breite, die Spalten sind aber für die volle Breite gerechnet, darum steht in der Teamansicht immer auch eine waagrechte Bildlaufleiste, und der Kalender rollt um rund 12. „Groß“ maximiert: 6 × 238, Inhalt samt Rändern 1500 bei 1488 sichtbar. „Groß“ 1440 × 900: 6 × 191,3, Inhalt 1218 bei 1206,7 sichtbar. „Sehr groß“ maximiert: 6 × 236, Inhalt 1488 bei 1476 sichtbar. „Sehr groß“ 1440 × 900: Mindestbreite 208 (160 × 1,3), 6 × 208 = 1288, rollt berechtigt, „+1 ›“ nennt Sophie Gruber. Räume: 10 Spalten, jeweils so breit wie im Team (238, 191,3, 236, 208), rollen, Zahlen an den Knöpfen stimmen („+4 ›“, bei „Sehr groß“ 1440 × 900 „+5 ›“ mit 5 genannten Räumen). Abgeschnitten bei 1440 × 900: „Groß“ Team „14:00–14:45 L…“ (Luca Schneider), Räume „Hand- und Fu…“ und „Pflege 20 Min. · 2 B…“; „Sehr groß“ zusätzlich die Fußleiste („Ansicht zurückse…“ läuft unter den Knopf „KI und Hilfe“). Danach Schrift wieder „Normal“.
Nachprüfung im echten Fenster (30.11.2026): bestanden. Teamansicht mit senkrechter, aber ohne waagrechte Bildlaufleiste: „Groß“ maximiert 6 × 238, Inhalt 1468 im Ausschnitt von 1504; „Groß“ 1440 × 900 6 × 191,3, Inhalt 1186 im Ausschnitt von 1222,7; „Sehr groß“ maximiert 6 × 236, Inhalt 1456 im Ausschnitt von 1492. „Sehr groß“ 1440 × 900: Mindestbreite 208, 6 × 208 = 1288 bei 1210,7 sichtbar, rollt berechtigt, „+1 ›“ nennt Sophie Gruber. Die Spalten sind so breit wie vor der Nacharbeit. Räume „Groß“ maximiert am rechten Ende: „Ruheraum“ endet bei 1665,3, sichtbar bis 1673,3 (8 Rand), Kopf und Spalte an derselben Stelle, „‹ +4“. Danach Schrift wieder „Normal“.
8. Wochen- oder Mehrtagesansicht suchen; nebeneinander liegende Termine in einer Spalte ansehen (Raumansicht, „Ritual-Suite mit Dusche“, 12:45).
Expected: Halbe Karten bleiben lesbar.
Ergebnis: Eine Wochen- oder Mehrtagesansicht gibt es nicht (nur Team, Räume und die Kalender-Abos). Halbe Karten: nicht bestanden. Maximiert (Spalte 240, Karte rund 116) zeigt die halbe Karte „● 12:45–… ♀ ★“, bei 1440 × 900 „● 12:… ♀ ★“, bei 1100 × 680 nur „● … ♀ ★“; ein Gastname ist in keiner Größe zu lesen.
Nacharbeit (30.11.2026): behoben. In halber Spaltenbreite zeigt die einzeilige Karte den Gastnamen ohne Uhrzeit; die Uhrzeit ergibt sich aus der Lage im Raster und steht in der Hover-Karte und im Namen für Screenreader. Geprüft mit dem neuen Test „Kurze Karte in halber Breite zeigt den Namen ohne Uhrzeit, in voller Breite mit Uhrzeit“ und 551 Kalender- und Termintests; im echten Fenster noch nicht nachgeprüft.
Beobachtung am Rand (nicht Spaltenbreite): In der Teamansicht laufen bei Terminen mit Band in der Karte (zum Beispiel „Gesichtsbehandlung Klassik“, 09:45–10:45 und 11:15–12:15, und der Termin 14:00–14:45) waagrechte Linien durch den Text, Behandlung oder Uhrzeit wirken durchgestrichen; in der Raumansicht nicht.
Graz Zentrum mit zwei Personen im Dienst (30.11.2026): bestanden mit Auffälligkeiten. Standort Graz Zentrum, heute, 2 Personen im Dienst (je 10:00–18:00), 2 ohne Dienst, 3 Räume, 2 Termine in einer Spalte; nach „Aktualisieren“ gemessen wie oben.
Graz Zentrum mit zwei Personen im Dienst (30.11.2026): Team maximiert 2 × 736, Inhalt 1480 im Ausschnitt von 1512; bei 1440 × 900 2 × 595,3, Inhalt 1198 im Ausschnitt von 1230,7; bei 1100 × 680 Spalten 431,3 und 432,7, Inhalt 872 im Ausschnitt von 905,3. In allen drei Größen keine Bildlaufleiste, Kopf und Spalte an derselben Stelle. Räume maximiert: 3 × 736 wie im Team (eine 735,3), Inhalt 2224, rollt waagrecht ohne senkrechte Leiste; „+1 ›“ nennt „Raum Schloßberg“, am Ende „‹ +1“, die letzte Spalte endet bei 1681,3, sichtbar bis 1689,3. „Alle zeigen“ ein: 4 × 736 (eine 735,3), Inhalt 2968, rollt, „+2 ›“ nennt Jana Wolf und Katharina Kern; aus: wieder 2 × 736. Jede Spalte ist damit eine halbe Bildschirmbreite breit (mit einer Person im Dienst war es eine ganze). Seitenpanel offen: 2 × 556, Inhalt 1120 im Ausschnitt von 1152, keine Leiste; nach Esc wieder 2 × 736 (ein zweites Esc hebt die Markierung auf). „Groß“ maximiert: 2 × 732, Inhalt 1472 im Ausschnitt von 1504; „Sehr groß“ maximiert: 2 × 726, Inhalt 1460 im Ausschnitt von 1492; beide nur mit senkrechter Leiste. Danach Schrift wieder „Normal“; an Terminen und Diensten wurde nichts geändert.
Graz Zentrum mit zwei Personen im Dienst (30.11.2026), Auffälligkeiten: (1) Karten in 736 breiten Spalten sind lesbar, nutzen die Breite aber nicht: Der Text steht links, das Kennzeichen „N“ rund 560 weiter rechts am Kartenrand, dazwischen ist die Karte leer. (2) Die kurze Karte (15:00–15:25) zeigt nur Uhrzeit und Namen; die Behandlung „Rückenmassage Express“ fehlt, obwohl in der Zeile Platz für sie wäre. (3) Bei 1100 × 680 sind die beiden Spalten nicht gleich breit (431,3 und 432,7). (4) Der Versatz der Stundenbeschriftung bei „Tag einpassen“ (siehe Nachprüfung zu Schritt 3) zeigt sich auch hier: Die Beschriftung „15:00“ steht rund 8 unter der Oberkante der Karte von 15:00; mit waagrechter Leiste (Räume, „Alle zeigen“) liegen beide auf gleicher Höhe. (5) Mit „Alle zeigen“ braucht es für 4 Personen zwei Bildschirmbreiten, obwohl 4 Spalten zu je 370 ohne Rollen Platz hätten; Frage an den Auftraggeber wie in Schritt 5.
Closes: –
Result: ☒ Breiten, Bündigkeit, „Alle zeigen“ und Seitenpanel bestanden; die Bildlaufleisten in der Teamansicht (Schritte 3 und 7) sind behoben und im echten Fenster nachgeprüft. Offen: Kopf ragt über die senkrechte Bildlaufleiste (Beobachtung (c) aus Schritt 2). Fragen an den Auftraggeber: Zählweise von „+N“ bei angeschnittener Spalte (Schritt 2), Spaltenbreite mit „Alle zeigen“ bei 1 Person im Dienst (Schritt 5), abgeschnittene Texte bei Mindestbreite 160 (Schritt 4).

### T-165 – Befunde aus Berichten, Leiste und Hilfe behoben
Start: Windows-App mit Demo-Daten, als Inhaberin angemeldet; Fenster 1100 × 680, Schrift „Normal“.
1. Berichte › **Management** › Reiter **No-Shows und Stornos** öffnen.
Expected: Die letzte Spalte „Entgangener Umsatz (brutto)“ liegt ganz in der Karte; die drei langen Spaltenköpfe stehen zweizeilig.
Ergebnis: erster Teil bestanden (die letzte Spalte liegt in beiden Tabellen ganz in der Karte). Zweiter Teil weicht ab: Die drei langen Spaltenköpfe stehen dreizeilig, „Stornos / durch / Gäste“, „Absagen / durch den / Betrieb“ und „Entgangen / er Umsatz / (brutto)“; „Entgangener“ bricht mitten im Wort. Nacharbeit vom 30.11.2026: Die Köpfe dürfen 110 statt 80 Pixel breit sein und stehen damit zweizeilig; unter 1000 Pixel Breite des Berichts stehen die beiden Tabellen untereinander. Nachprüfung nach `a257f71d` (30.11.2026, echtes Fenster, Schrift „Normal“): bestanden. Bei 1100 × 680 stehen die Tabellen „je Person“ und „je Behandlung“ untereinander, im maximierten Fenster (1707 × 996) nebeneinander; bei beiden Breiten stehen die Köpfe zweizeilig („Stornos durch / Gäste“, „Absagen durch / den Betrieb“, „Entgangener / Umsatz (brutto)“), kein Wort bricht um, und die letzte Spalte liegt ganz in der Karte.
2. Reiter **Gäste** öffnen.
Expected: Die Karte „Buchungen nach Kanal“ endet unter ihrer letzten Zeile und ist nicht auf die Höhe der Nachbarkarte gezogen.
Ergebnis: bestanden (die Karte endet unter „Rezeption“, die Nachbarkarte „Beste Gäste“ ist deutlich höher).
3. Auf das Fragezeichen neben **Mit KI auswerten** klicken.
Expected: Das Thema „Bericht mit KI auswerten“ öffnet.
Ergebnis: bestanden (das Panel öffnet mit „Hilfe: Bericht mit KI auswerten“).
4. Die Berichte (Überblick und Gäste) durchrollen und den Knopf „KI und Hilfe“ im Blick behalten.
Expected: Der Knopf liegt über keinem Wert und keinem Text.
Ergebnis: bestanden (der Knopf steht unten rechts neben dem rechten Rand der Karten, in beiden Reitern über keinem Wert).
5. Schrift **Groß** wählen (Fenster 1100 × 680) und die Kachel „Auslastung Personal“ ansehen.
Expected: Der Text der Pille steht vollständig da.
Ergebnis: bestanden („↑ 1,7 Prozentpunkte“ steht zweizeilig und vollständig da).
6. Schrift **Sehr groß** wählen, Kassa öffnen, im Feld **Einzulösen bis** den Platzhalter ansehen.
Expected: Der Platzhalter ist ganz zu sehen.
Ergebnis: bestanden („z.B. 15.05.2027“ ist ganz zu sehen).
7. In der Kassa in „Sehr groß“ die Überschrift „Artikel und Gutscheine“ ansehen.
Expected: Die Überschrift bricht in zwei Zeilen um und ist vollständig; die Spalte bleibt gleich breit.
Ergebnis: bestanden („Artikel und / Gutscheine“).
8. Einstellungen › KI: einen falschen Schlüssel speichern, dann ein Zeichen im Feld ändern.
Expected: Nach dem Speichern steht die rote Meldung da; mit der nächsten Eingabe verschwindet sie.
Ergebnis: bestanden (rote Meldung „Das sieht nicht nach einem Claude-Schlüssel aus …“; nach einem getippten Zeichen ist sie weg).
9. Einen Termin im Panel offen lassen, ihn in der Kassa kassieren, zurück zum Kalender gehen; danach **Aktualisieren (F5)** drücken.
Expected: Im Panel steht kein **Kassieren** mehr, auch nach **Aktualisieren (F5)**.
Ergebnis: bestanden (eingecheckter Termin von heute, bar bezahlt in der Übungskassa; das noch offene Panel zeigt weder **Kassieren** noch den Hinweis „K Kassieren“, auch nach **Aktualisieren (F5)**; **K** tut nichts).
10. Kunden: einen Gast öffnen und **Endgültig anonymisieren** bestätigen.
Expected: Zeile und Karte des Gastes verschwinden sofort, ohne neue Suche.
Ergebnis: bestanden (Testgast aus den Handtests; im ersten Bild direkt nach der Bestätigung sind Zeile und Karte weg, die Suche blieb unverändert stehen).
Closes: Ä… T-165, Nacharbeit zu T-161 und T-163
Result: ☑ Geprüft am 30.11.2026 im echten Fenster per Computersteuerung (1100 × 680, Standort Graz Zentrum). Schritt 1, zweiter Teil wich zuerst ab (Spaltenköpfe dreizeilig, „Entgangener“ bricht im Wort) und ist nach der Nacharbeit `a257f71d` am selben Tag bestanden (Schrift „Normal“, 1100 × 680 und maximiert mit 1707 × 996). Alle anderen Schritte bestanden. Bei der Nachprüfung gesehen, nicht Teil des Blocks: In Schrift **Groß** stehen im Reiter **No-Shows und Stornos** bei beiden Breiten zwei Köpfe dreizeilig („Absagen / durch den / Betrieb“, „Entgangener / Umsatz / (brutto)“), ohne Umbruch im Wort; in **Sehr groß** bricht bei beiden Breiten „Entgangener“ im Wort („Entgangene / r Umsatz / (brutto)“), „Absagen / durch den / Betrieb“ steht dreizeilig; die letzte Spalte liegt in beiden Stufen ganz in der Karte, die Tabellen stehen bei 1100 × 680 untereinander und maximiert nebeneinander. Überblick, maximiert (1707 × 996): Der Knopf „KI und Hilfe“ steht in jeder Rollstellung im Rand rechts neben den Karten; die Zeilen A und B liegen ganz im Bild, bis zum unteren Rand von „Umsatz je Behandlung“ sind rund 45 Pixel zu rollen (ein Schritt am Mausrad), bis zum unteren Rand der Karte „Gutscheine“ rund 140 Pixel. Reiter **Umsatz**, maximiert: Die 15 Kacheln stehen in fünf Spalten, nichts ist abgeschnitten, im Verlauf überlappt keine Datumsmarke; im ersten Diagramm („Umsatz ohne Gutscheinverkauf“) fehlt die Marke „Mo 23.11.“, die beiden anderen Diagramme zeigen sie. Beim ersten Prüfen gesehen, nicht Teil des Blocks: Im Reiter **No-Shows und Stornos** ist die Erklärzeile rechts abgeschnitten („… zählt Absagen durch den Betr“). Mit offenem Panel „KI und Hilfe“ sind bei 1100 px im Reiter **Gäste** die Kacheln links abgeschnitten und überlappen, die Reiterleiste ist abgeschnitten. Schrift **Groß**, Überblick: Die Kachel „Umsatz ohne Gutscheinverkauf“ bricht im Wort, am Wert fehlt das Eurozeichen. Schrift **Sehr groß**: Im Überblick sind zwei Werte ohne Eurozeichen abgeschnitten, ebenso der Vergleichszeitraum und der Reiter **Vergleich mit anderen Spas**; in der Kassa ist der Knopf „Behandlung verkaufen“ abgeschnitten. Kassa bei 1100 px: Vom Gastnamen im Rechnungskopf steht nur „…“, die Belegvorschau ist seitlich abgeschnitten. Kalender mit offenem Terminpanel: Der Titel mit dem Datum fehlt in der Kopfzeile.

### T-160 bis T-163 – Befunde aus den Handtests behoben
Start: Windows-App mit Demo-Daten, als Inhaberin angemeldet; Fenster 1440 × 900.
1. In der Kopfzeile des Kalenders den Bereichs-Knopf der Sauna öffnen (einen Eintritt mit Gast vorher buchen), an der Zeile des Gastes auf **⋯** klicken und **Stornieren …** wählen.
Expected: Rückfrage „Eintritt stornieren?“; nach der Bestätigung ist der Eintritt storniert (T-162).
Ergebnis: bestanden (Standort Wien Innere Stadt, Finnische Sauna; Graz Zentrum hat keinen Bereich). Die Zeile steht danach grau mit „storniert“ da.
2. Einen Termin öffnen, im Panel den Reiter **Sperrzeit** wählen (vorher **Termin** offen).
Expected: Der Fuß mit **Termin buchen** verschwindet (T-162).
Ergebnis: bestanden.
3. Einen Termin an einem künftigen Tag markieren und mit der rechten Maustaste das Menü öffnen, dann **Mehr** wählen.
Expected: Weder **Erledigt** noch **Nicht erschienen** stehen im Menü; heute oder an einem früheren Tag stehen beide dort (T-162).
Ergebnis: erster Teil bestanden (künftiger Tag: das Menü hat keinen Eintrag **Mehr**, weder **Erledigt** noch **Nicht erschienen**). Die Gegenprobe ist nur an einem eingecheckten Termin von heute gesehen: dort steht **Erledigt** direkt im Menü, **Nicht erschienen** nicht.
4. Einen Termin auf eine belegte Zeit verschieben (Meldung „Nicht verschoben“), dann auf eine freie Zeit verschieben.
Expected: Nach dem erfolgreichen Verschieben steht die Meldung „Nicht verschoben“ nicht mehr da (T-162).
Ergebnis: bestanden. Der Konflikttext nennt denselben Termin zweimal mit verschiedener Endzeit („14:45–16:45 · … ; 14:45–16:55 · …“).
5. Einen Termin mit Rechtsklick oder **Entf** stornieren, wenn der Gast eine Ausfallgebühr hat (späte Absage).
Expected: Die Rückfrage öffnet erst nach dem Laden des Panels und nennt den Satz zur Ausfallgebühr (T-162).
Ergebnis: erster Teil bestanden (Rechtsklick und **Entf**: das Panel ist geladen, dann erst steht die Rückfrage da). Der Satz zur Ausfallgebühr war nicht zu sehen: Bei drei kurzfristigen Absagen in Graz und Wien steht nur „Absage innerhalb der Stornofrist (bis …)“; in den Demo-Daten greift offenbar keine Regel mit Ausfallgebühr.
6. Die Meldung „Kein Dienst“ auslösen (in der Spalte einer Person ohne Dienst an diesem Tag eine freie Zeit anklicken) und dabei die Zeilen des Gitters im Blick behalten.
Expected: Die Meldung liegt über dem oberen Rand der Kalenderkarte; das Gitter rutscht nicht nach unten. Solange die Meldung steht, verdeckt sie die Spaltenköpfe (T-162).
Ergebnis: bestanden. Die Meldung liegt als Band über der Kopfzeile der Kalenderkarte, die Zeile 08:00 bleibt an ihrer Stelle. Verdeckt sind Namen und Dienstzeiten aller Spalten; der Text der Meldung nennt die betroffene Person, sonst fehlt nichts. „Nicht verschoben“ liegt genauso.
7. Im Panel **Neuer Termin** in das Feld für den Beginn klicken und sofort „1430“ tippen.
Expected: Das Feld zeigt „14:30“; die erste Eingabe nach dem Klick ersetzt die ganze Zeit, die alte bleibt nicht stehen (T-162).
Ergebnis: bestanden („1430“ ergibt 14:30, danach Klick ins gefüllte Feld und „1330“ ergibt 13:30).
8. Einen Termin kassieren und bezahlen, zurück zum Kalender, den Termin öffnen.
Expected: Weder im Panel noch im Rechtsklick-Menü steht **Kassieren**; die Taste **K** tut nichts (T-163).
Ergebnis: weicht ab. Nach dem Schließen und erneuten Öffnen des Panels fehlt **Kassieren** im Panel und im Rechtsklick-Menü, **K** tut nichts. Bleibt das Panel während der Zahlung offen, zeigt es nach der Rückkehr weiter **Kassieren** und den Hinweis „K Kassieren“, auch nach **Aktualisieren (F5)**; **K** springt dann in die Kassa mit „Dieser Termin steht schon auf einer Rechnung.“ Nachprüfung nach `9f917fba` (30.11.2026, echtes Fenster): bestanden, das offene Panel zeigt nach der Zahlung kein **Kassieren** mehr, siehe Block T-165, Schritt 9.
9. Im Kalender an einem Tag mit stornierten Terminen (auch an einem künftigen Tag) auf den Chip **Storniert n** klicken.
Expected: Der Verlauf öffnet mit dem Chip „Termine am …“ und zeigt genau diese Stornos, nicht „Stornos 0“. Ein Klick auf den Chip nimmt den Filter weg (T-163).
Ergebnis: bestanden (künftiger Tag, „Storniert 1“: Chip „Termine am Di 01.12.“, „Stornos 1“ mit genau diesem Storno; der Klick auf den Chip nimmt den Filter weg). Nicht geklärt: Mit dem Chip stand „Verschoben 2“ im Zähler, die Liste zeigte nach dem Zuschalten von **Verschoben** aber nur das Storno.
10. Im Verlauf eine Zeile „Verschoben“ mit Raumwechsel ansehen, dann einen Eintrag **Buchung** öffnen (Panel).
Expected: Die Zeile lautet „Raum Lavendel → Raum Zeder“ ohne doppeltes „Raum“. Im Panel brechen Gast, Termin und Grund um, nichts ist rechts abgeschnitten (T-163).
Ergebnis: bestanden („Raum Mur → Raum Schloßberg“; im Panel **Buchung** ist nichts abgeschnitten, geprüft nur mit kurzen Texten ohne Grund). Öffnet das Panel über **Enter**, steht der Hinweis „Zeigt den Termin im Kalender.“ ohne Maus über dem zweiten Knopf und verdeckt ihn.
11. Team › Wochenplan: einen Tag einer Person im Tag-Editor öffnen, **Sofort gültig, ohne Veröffentlichen** an- und abhaken.
Expected: Die Leiste mit **Speichern** bleibt an derselben Stelle; der Entwurfshinweis wird nur unsichtbar (T-163).
Ergebnis: bestanden.
12. Kunden: eine Kundenkarte öffnen, im Kalender für diesen Gast einen Termin buchen, zur Seite **Kunden** zurückkehren. Danach einen Gast anonymisieren.
Expected: Die Karte zeigt den neuen Termin ohne „Noch keine Termine.“. Nach dem Anonymisieren steht die Zeile „Gast, Gelöschter“ nicht in der Liste (T-161).
Ergebnis: erster Teil bestanden (die offene Karte zeigt „Nächster Termin“ und „Alle Termine (1)“). Zweiter Teil weicht ab: Nach **Endgültig anonymisieren** stehen Zeile und Karte des Gastes noch mindestens 3 Sekunden unverändert da; erst nach einer neuen Suche ist die Zeile weg, „Gast, Gelöschter“ steht nicht in der Liste. Nachprüfung nach `9f917fba` (30.11.2026, echtes Fenster): bestanden, Zeile und Karte sind sofort weg, siehe Block T-165, Schritt 10.
Closes: Ä… T-160 (Tooltips: nicht nachstellbar, Prüfung im echten Fenster offen: Hinweis an **Verlauf** und **Mehr** schließt nach dem Aufklappen), T-161, T-162, T-163
Result: ☒ Geprüft am 30.11.2026 im echten Fenster per Computersteuerung. Abweichungen: Schritt 8 (offenes Panel lädt nach der Zahlung nicht neu), Schritt 12 (Liste lädt nach dem Anonymisieren nicht sofort neu), Schritt 5 (Satz zur Ausfallgebühr nicht zu sehen) und T-160: Nach dem Klick auf **Mehr** im Terminpanel und auf **Änderungen** in der Kundenkarte bleibt der Hinweis stehen, bis der Zeiger den Knopf verlässt, und verdeckt die erste aufgeklappte Zeile; **Verlauf** im Terminpanel zeigt nach dem Klick keinen Hinweis. Am gesperrten Knopf **Mit KI auswerten** erscheint kein Hinweis. Einschränkung: Reines Überfahren mit dem Zeiger löst unter der Computersteuerung keinen Hinweis aus, erst ein Klick; der Fall „Hinweis offen, dann Klick“ ist deshalb nicht genau nachgestellt. Nacharbeit zu Schritt 8 und 12 in `9f917fba`, erneut zu prüfen mit dem Block T-165; beide dort bestanden. Zweite Messung zu T-160 (30.11.2026, echtes Fenster, 1100 × 680), sie berichtigt die Einschränkung oben: Reines Überfahren löst den Hinweis aus. Ruht der Zeiger rund 1 bis 2 Sekunden auf **Mehr**, auf **Änderungen** oder auf dem gesperrten **Mit KI auswerten**, erscheint der Hinweis und bleibt stehen, solange der Zeiger ruht (gemessen 7 bis 12 Sekunden). Der Klick ohne Zeigerbewegung schließt ihn sofort; er kommt nicht wieder, solange der Zeiger danach still auf dem Knopf bleibt (10 Sekunden gemessen), die aufgeklappten Zeilen sind frei. Verdeckt wird die erste aufgeklappte Zeile nur so: Zeiger nach dem Aufklappen vom Knopf weg und wieder darauf, dann erscheint der Hinweis nach rund 2 Sekunden über „Erledigt“ und „Nicht erschienen“ (**Mehr**) und über „Angelegt von …“ (**Änderungen**). Am gesperrten **Mit KI auswerten** steht der Hinweis „Verfügbar, sobald auf dem Server ein Claude-Schlüssel eingetragen ist.“ Die Meldung über den Spaltenköpfen (Schritt 6) ist so gewollt (Auftraggeber, 30.11.2026).

### T-156 – Ersatztermin fehlt nach gescheitertem Zurücknehmen
Start: Windows-App mit Demo-Daten, als Inhaberin angemeldet; ein Gast mit Mailadresse (Mailpit unter http://localhost:8025), Wartezeit vor der Nachricht an den Gast am Standort 0 Minuten; Navigation **Kalender**.
1. Für den Gast einen Termin in drei Tagen buchen. Unter **Verwaltung** › **Betrieb** › **Schließzeiten** für diesen Tag eine Schließzeit anlegen und den Termin mit **Termine absagen …** absagen.
Expected: Die Absage kommt in Mailpit an.
2. Zur selben Zeit bei derselben Person und demselben Raum einen anderen Gast buchen. Den stornierten Termin öffnen, **Stornierung zurücknehmen** klicken und in der Rückfrage „Zu neuer Zeit zurücknehmen?“ **Abbrechen** wählen.
Expected: Die Rückfrage nennt die Belegung; der Termin bleibt storniert; in Mailpit kommt keine Korrektur an.
3. Im Kalender auf **Heute** gehen und **Meldungen** öffnen.
Expected: In „Warnungen“ steht „Ersatztermin fehlt“ mit Gast, Behandlung und Zeit, Pille „Absage“ und dem Knopf **Ersatztermin suchen**; „Ausblenden“ fehlt. Auf einem anderen Tag fehlt die Warnung.
4. Auf einem zweiten Rechner (oder nach Neustart der App) den Kalender heute öffnen.
Expected: Die Warnung steht auch dort.
5. **Ersatztermin suchen** klicken, eine vorgeschlagene Zeit wählen und bestätigen.
Expected: Der Termin ist zur neuen Zeit wieder gebucht; erst jetzt kommt die Korrektur („Ihr Termin …“) in Mailpit an; die Warnung ist weg (spätestens nach dem nächsten Laden des Tages).
6. Schritte 1 und 2 mit einem anderen Gast wiederholen, dann für diesen Gast einen neuen Termin mit derselben Behandlung buchen und ihn danach stornieren.
Expected: Die Warnung zu diesem Gast verschwindet mit der Buchung und kommt nach dem Stornieren nicht zurück.
Closes: Auftrag T-156 (Handtest T-155, 30.11.2026)
Result: ☐

### T-180 – „Kein Ersatz gewünscht“ bei „Ersatztermin fehlt“
Start: wie Block T-156 (Windows-App mit Demo-Daten, als Inhaberin angemeldet, Wartezeit vor der Nachricht an den Gast 0 Minuten); die Schritte 1 bis 3 von T-156 ausführen, bis in **Meldungen** „Ersatztermin fehlt“ steht.
1. Die Karte ansehen.
Expected: Unter dem Text stehen **Ersatztermin suchen** und **Kein Ersatz gewünscht**; **Ausblenden** fehlt. Nichts ist abgeschnitten.
2. **Kein Ersatz gewünscht** klicken, in der Rückfrage **Abbrechen**.
Expected: Die Rückfrage „Kein Ersatz gewünscht?“ nennt den Gast und sagt, dass es sich nicht zurücknehmen lässt; die Warnung bleibt.
3. Noch einmal klicken und **Warnung schließen**.
Expected: Unten steht „Warnung ohne Ersatztermin geschlossen“; die Warnung ist weg; an den Gast geht keine Mail.
4. Auf einem zweiten Rechner (oder nach Neustart der App) den Kalender heute öffnen und **Meldungen** öffnen.
Expected: Die Warnung fehlt auch dort.
5. Den stornierten Termin an seinem Tag öffnen und **Verlauf** aufklappen.
Expected: „Kein Ersatz gewünscht, vermerkt von …“ mit dem Namen der angemeldeten Person und der Uhrzeit.
6. Im selben Termin **Stornierung zurücknehmen** klicken und die Rückfrage „Zu neuer Zeit zurücknehmen?“ mit **Abbrechen** schließen; auf **Heute** die Meldungen öffnen.
Expected: „Ersatztermin fehlt“ steht wieder da; der Vermerk im Verlauf bleibt.
Closes: Auftrag T-180 (offener Punkt 2 aus T-156)
Result: ☐

### T-183 – Stundensatz in der Rechnung der Vollkosten
Start: Windows-App mit Demo-Daten, als Inhaberin angemeldet; einer Person mit der Rolle Rezeption „Berichte mit Beträgen“ geben; Navigation **Verwaltung** › **Kassa & Geld** › **Kosten**.
1. Als Inhaberin auf den Namen einer Behandlung klicken.
Expected: Die Zeile „Personal“ nennt „… min zu … €/h, … % produktiv“.
2. Als diese Person an der Rezeption anmelden, dieselbe Behandlung aufklappen.
Expected: Die Zeile „Personal“ nennt „… min, … % produktiv“ ohne Stundensatz. Betrag, Vollkosten und Marge sind dieselben wie bei der Inhaberin.
Closes: Auftrag T-183 (offener Weg aus T-182)
Result: ☐

### T-184 – Offene Gutscheine nicht im PDF per Mail
Start: Windows-App mit Demo-Daten, als Inhaberin angemeldet; Mailversand eingerichtet (Mailpit unter http://localhost:8025); Navigation **Verwaltung** › **Berichte**, Reiter **Management**.
1. Im Reiter **Umsatz** die Tabelle **Offene Gutscheine** ansehen, dann **Ausgabe** › PDF speichern.
Expected: Das gespeicherte PDF enthält die Tabelle „Offene Gutscheine“ mit gekürzten Codes.
2. **Ausgabe** › Mail, an die eigene Adresse senden und den Anhang in Mailpit öffnen.
Expected: Der Anhang enthält die Tabelle „Offene Gutscheine“ und die Tabelle „Krankenstand“ nicht. Die Kennzahl „Offene Gutscheine (heute)“ steht weiter darin.
3. **Ausgabe** › Excel und Word speichern.
Expected: Beide Dateien enthalten die Gutscheinliste wie bisher.
Closes: Auftrag T-184 (offener Punkt aus dem Review zu T-149)
Result: ☐

### T-185 – Krankenstand in den Pflichtberichten nicht für die Rezeption
Start: Windows-App mit Demo-Daten, als Inhaberin angemeldet; im **Dienstplan** einer Person im laufenden Monat einen Tag **Krank** eintragen; einer Person mit der Rolle Rezeption „Berichte mit Beträgen“ geben.
1. Als Inhaberin **Verwaltung** › **Berichte** öffnen, im Reiter **Management** die Karte **Arbeitszeit laut Dienstplan** und den Abschnitt **Pflichtberichte** ansehen.
Expected: Beide Tabellen haben die Spalte „Krank (Tage)“ mit dem eingetragenen Tag.
2. Als diese Person an der Rezeption anmelden und beide Stellen ansehen.
Expected: Die Spalte „Krank (Tage)“ fehlt; Stunden, Arbeitstage, Urlaub und Hinweise stehen da; nichts ist verschoben.
3. Als diese Person **Dienstplan** und den Reiter **Tagesstart** am Krankheitstag ansehen.
Expected: Der Krankenstand steht wie bisher da.
Closes: Auftrag T-185 (offener Punkt aus T-149)
Result: ☐

### T-189 – Auskunft vollständig, Nachweis und Daten als Datei
Start: Windows-App mit Demo-Daten, als Inhaberin angemeldet; Bereich **Kunden**, einen Gast mit Terminen an zwei Standorten öffnen.
1. Im Kopf der Karte **…** öffnen.
Expected: Unter „Auskunft als PDF“ steht „Daten als Datei (JSON)“; nichts ist abgeschnitten.
2. **Auskunft als PDF** wählen, **PDF speichern** klicken und die Datei öffnen.
Expected: Die Termine beider Standorte stehen darin; es gibt die Abschnitte „Nachsorge“, „Terminserien“, „Nachrichten an Sie“, „Frühere Auskünfte“ und „Angaben zur Verarbeitung“. Der Einleitungssatz nennt Art. 15 DSGVO, die Speicherdauer § 132 BAO, die Beschwerde die österreichische Datenschutzbehörde.
3. Die Karte der Auskunft schließen, noch einmal **Auskunft als PDF** wählen, speichern und öffnen.
Expected: Unter „Frühere Auskünfte“ steht mindestens eine Zeile mit Zeit und dem Namen der angemeldeten Person.
4. In der Kundenkarte den **Verlauf** öffnen.
Expected: „Datenschutz-Auskunft erstellt von …“ steht mit Zeit oben im Verlauf.
5. **…** › **Daten als Datei (JSON)** wählen, speichern und die Datei in einem Texteditor öffnen.
Expected: Unten steht „Gespeichert: Daten-….json“. Die Datei nennt Name, Kontakt, Wünsche und Termine mit Umlauten lesbar; ein Vermerk des Teams oder eine Zahlung steht nicht darin. Im Verlauf steht danach „Datenexport erstellt von …“.
6. Mit einer Person anmelden, die nur einen Standort sieht, und Schritt 2 wiederholen.
Expected: Die Auskunft nennt weiter die Termine beider Standorte.
Closes: Auftrag T-189 (ADR 0113)
Result: ☒ (08.12.2026: Schritte 4 und 5 nicht bestanden)

### T-186 – Freigegebene Vormerkungen sind kein Storno durch Gäste
Start: Windows-App mit Demo-Daten, als Inhaberin angemeldet; im Posteingang eine Anfrage mit vorgemerkter Zeit (Anfrage annehmen, **Vormerken und vorschlagen**).
1. In der Anfrage **Freigeben** klicken. Danach **Verwaltung** › **Berichte**, Reiter **No-Shows und Stornos**, mit einem Zeitraum, der den Tag der Vormerkung enthält.
Expected: In „Stornos unter 24 Stunden“ steht die Zeile „Nicht in der Summe: automatisch oder durch das Team freigegeben“ mit dem Termin; „Summe durch Gäste“ zählt ihn nicht. Die Beschriftung ist ganz lesbar.
2. **Ausgabe** › PDF speichern.
Expected: Die Zeile heißt „Automatisch oder durch das Team freigegeben (kein Storno durch den Gast)“.
Closes: Auftrag T-186 (Grenze aus T-149)
Result: ☐

### T-187 – Personenkarte: Abschnitte bei Personen anderer Standorte
Start: Windows-App mit Demo-Daten, als Standortleitung Wien angemeldet; Navigation **Team**, Bereich **Personen**.
1. Eine Person aus Graz wählen und den Bereich **Arbeitszeit** öffnen.
Expected: Beim Urlaubskonto steht grau „Dieser Abschnitt ist bei dieser Person für dich nicht freigegeben.“; kein roter Balken, kein „Lade Urlaubskonto …“, keine Pfeile zum Jahreswechsel.
2. Eine Person aus Wien wählen.
Expected: Das Urlaubskonto erscheint wie bisher mit Jahr, Pfeilen und Zahlen, ohne Hinweis.
3. Als Inhaberin eine Geschäftsführung anlegen, die nur den Standort Wien hat, mit ihr anmelden, eine Person aus Graz wählen und die Bereiche **Profil** und **Lohn und Akte** öffnen.
Expected: Bei „Zuständigkeiten und Zertifikate“, „Personalakte“ und „Regelungen und Vollmachten“ steht derselbe graue Hinweis; keine Knöpfe zum Anlegen, kein „Als PDF speichern“, keine Zeile „Keine …“, kein roter Balken.
Closes: Auftrag T-187
Result: ☐

### T-192 – Karte der Auskunft nennt die Rechtsgrundlage nach dem Sitz
Start: Windows-App mit Demo-Daten, als Inhaberin angemeldet.
1. Bereich **Kunden**, einen Gast öffnen, **…** › **Auskunft als PDF** wählen.
Expected: Die Karte „Auskunft über gespeicherte Daten“ nennt „(Art. 15 DSGVO)“.
2. In der Verwaltung bei den Firmendaten das Land auf Schweiz stellen und speichern. Schritt 1 wiederholen.
Expected: Die Karte nennt „(Art. 25 DSG)“; der Satz ist ganz lesbar.
3. Das Land wieder auf Österreich stellen und speichern.
Expected: Die Karte nennt beim nächsten Öffnen wieder „(Art. 15 DSGVO)“.
Closes: Auftrag T-192
Result: ☐

### T-196 – Personenkarte: Verlauf und Kalenderdatei bei Personen anderer Standorte
Start: Windows-App mit Demo-Daten, als Inhaberin eine Geschäftsführung anlegen, die nur den Standort Wien hat, und mit ihr anmelden; Navigation **Team**, Bereich **Personen**.
1. Eine Person aus Graz wählen, oben **Verlauf** öffnen und „Dienstplan und Abwesenheiten“, „Personalakte“, „Regelungen und Vollmachten“ und „Zuständigkeiten und Zertifikate“ aufklappen.
Expected: In jedem der vier steht grau „Dieser Abschnitt ist bei dieser Person für dich nicht freigegeben.“; kein roter Balken, kein „Erneut laden“, keine Zeile „Noch keine Einträge.“.
2. Als Standortleitung Wien anmelden, eine Person aus Graz wählen, Bereich **Arbeitszeit**, **Kalenderdatei …** klicken.
Expected: Der Knopf verschwindet, an seiner Stelle steht grau „Die Kalenderdatei ist bei dieser Person für dich nicht freigegeben.“; kein roter Balken.
3. Eine Person aus Wien wählen und **Kalenderdatei …** klicken.
Expected: Der Speicherdialog erscheint wie bisher.
Closes: Auftrag T-196
Result: ☐

### T-197 – Tooltips beim Öffnen per Tastatur und an gesperrten Knöpfen
Start: Windows-App mit Demo-Daten, als Inhaberin angemeldet; Navigation **Verlauf**.
1. Mit den Pfeiltasten eine Zeile **Buchung** wählen und **Enter** drücken, die Maus nicht bewegen.
Expected: Das Panel öffnet, der erste Knopf hat den Fokusrahmen; auch nach 2 Sekunden steht kein Hinweis über dem zweiten Knopf.
2. **Tab** drücken, dann **Umschalt+Tab**.
Expected: Beim jeweils fokussierten Knopf erscheint sein Hinweis.
3. In der **Kassa** ohne eingerichteten Bondrucker einen Beleg öffnen und den Zeiger auf den gesperrten Knopf **Drucken** unter dem Bon legen.
Expected: Der Hinweis „Bondrucker unter „Geräte“ einrichten“ erscheint.
4. Im Kalender **Neuer Termin** öffnen, einen Gast ohne Telefon und E-Mail wählen und den Zeiger auf die Pille **Keine Kontaktmöglichkeit** legen.
Expected: Der Hinweis „Ohne Telefon oder E-Mail gehen keine Erinnerung und keine Zusage hinaus, …“ erscheint.
Closes: Auftrag T-197
Result: ☐

### T-198 – Anmeldemaske aus dem Textkatalog
Start: Windows-App im Einzelplatz mit leerer Datenbank (erster Start), echtes Fenster.
1. Die Anmeldemaske ansehen.
Expected: Links „Rezeption, Kalender und Kassa für Ihr Day-Spa.“ und die drei Zeilen mit Symbol, rechts „Willkommen“, „Rezeption“, „Spa einrichten“ und „Schritt 1 von 3“; kein Text fehlt, nirgends „⚠“ oder ein Schlüssel wie `login.welcome`.
2. Name des Spas eintragen, **Weiter**, Standort eintragen, **Weiter**.
Expected: „Schritt 2 von 3“, dann „Schritt 3 von 3“ mit den Feldern „Ihr Name“, „Benutzername“, „Passwort“, „Passwort wiederholen“; das Land zeigt „Österreich“.
3. Zwei verschiedene Passwörter eingeben und **Spa einrichten** drücken.
Expected: „Die beiden Passwörter stimmen nicht überein.“
4. Mit Windows-Sprachausgabe (Strg+Win+Eingabe) durch die Felder tabben.
Expected: Die Felder werden mit ihrer deutschen Beschriftung angesagt.
Closes: Auftrag T-198
Result: ☐

### T-203 – Start und Einrichtung aus dem Textkatalog
Start: Windows-App im Einzelplatz, echtes Fenster, als Inhaberin; für Schritt 1 ein PC ohne Einrichtung ohne erreichbaren Server.
1. Die App ohne „--standalone“ auf dem PC ohne Einrichtung starten.
Expected: „Willkommen bei AISPA Studio“ mit den vier Wegen; nirgends „⚠“ oder ein Schlüssel wie `startup.choice.title`.
2. Im Einzelplatz anmelden und auf der Karte **Betrieb einrichten** den Assistenten öffnen, mit **Weiter** oder **Überspringen** durch alle Schritte gehen.
Expected: „Schritt 1 von …“ zählt mit; alle Beschriftungen, Hinweise und Knöpfe sind deutsch wie bisher; im Schritt Behandlungen steht nach **Behandlungen anlegen** „… angelegt, … übersprungen.“ in richtiger Ein- oder Mehrzahl.
3. **Sicherung** öffnen, einen Ordner eintragen, **Speichern und sichern**.
Expected: „Sicherung täglich nach …“, „Letzte Sicherung: …“, „Gesichert: …“ mit Ordner, Zeitpunkt und Dateiname; unter Windows der Satz zur Abendsicherung mit Uhrzeit.
4. **Im Netz** öffnen.
Expected: „Nicht freigegeben. AISPA Studio läuft nur auf diesem PC.“ und die übrigen Texte vollständig.
5. Auf dem PC ohne Einrichtung (Schritt 1) **Mit einem vorhandenen Spa verbinden** wählen, in der Karte **Mit Server verbinden** als Serveradresse „http://spa.example.at“ eintragen und **Server verbinden** drücken.
Expected: Die Karten „Mit Haupt-PC im Netz verbinden“ und „Mit Server verbinden“ stehen vollständig deutsch da; es erscheint „http:// ist unverschlüsselt. Die Adresse beginnt mit https://, z. B. https://spa.example.at.“
Closes: Auftrag T-203
Result: ☐

### T-204 – Rest des Startbildschirms aus dem Textkatalog
Start: Windows-App im Einzelplatz, echtes Fenster; für die Schritte 1 und 2 ein PC mit leerer Datenbank.
1. Die App starten und den Startbildschirm bis zur Anmeldemaske beobachten.
Expected: Die Statuszeile ist durchgehend deutsch; nirgends „⚠“ oder ein Schlüssel wie `startup.status.connecting`.
2. **Aus einer Sicherung wiederherstellen …** öffnen und **Datei wählen** drücken, danach **Mit einem bestehenden Spa verbinden …** öffnen.
Expected: Beide Karten stehen vollständig deutsch da; der Datei-Dialog heißt „Sicherung wählen“ mit dem Dateityp „Sicherung von AISPA Studio“.
3. Als Inhaberin **Standorte & Räume** öffnen und die Öffnungszeiten ansehen, mit der Windows-Sprachausgabe durch die Zeitfelder tabben.
Expected: „Montag“ bis „Sonntag“; angesagt wird z. B. „Montag öffnet“ und „Montag schließt“.
4. An einem Empfangsgerät bis kurz vor die Leerlaufzeit warten.
Expected: „Ohne Eingabe wird in … Sekunden abgemeldet.“ mit **Weiter arbeiten**.
Closes: Auftrag T-204
Result: ☐

### T-205 – Programmhülle aus dem Textkatalog
Start: Windows-App im Einzelplatz mit Beispiel-Spa, echtes Fenster, als Inhaberin.
1. Anmelden und die Navigation links ansehen, jede Seite einmal öffnen.
Expected: „Kalender“, „Kunden“, „Verlauf“, „Anfragen“ (falls eingeschaltet), „Kassa“, „Geräte“, „Abgleich“, „Sicherung“, „Verwaltung“, „Hilfe“, „Im Netz“, darunter Farbschema, „Schrift“ und Konto; nirgends „⚠“ oder ein Schlüssel wie `shell.nav.pos`.
2. **Kassa** öffnen und mit Strg+Leertaste „KI und Hilfe“ öffnen, danach dasselbe auf **Geräte**.
Expected: Kopf „KI und Hilfe“; die Erklärung passt jeweils zur offenen Seite.
3. Das Konto-Menü und das Menü **Schrift** öffnen.
Expected: „PIN“ oder „Neue PIN“ mit „… bis 8 Ziffern.“, „Speichern“, die Erklärung zur PIN, „Abmelden“; im Menü „Wie Windows (derzeit …)“, „Normal“, „Groß“, „Sehr groß“.
4. Die Seite **Hilfe** öffnen; danach abmelden und auf der Anmeldemaske ein Fragezeichen anklicken.
Expected: Die Seite lädt; über ihr „Offene Fragen an die Hilfe (…)“; das eigene Fenster heißt „AISPA Studio · Hilfe“.
5. Im Kalender „Freie Zeit suchen“, „Warteliste“ und die Meldungen öffnen.
Expected: Köpfe und Reiter sind deutsch wie bisher.
Closes: Auftrag T-205
Result: ☐

### T-206 – Lagermasken aus dem Textkatalog
Start: Windows-App mit Beispiel-Spa, echtes Fenster, als Inhaberin; Seite **Verwaltung**, Lager.
1. Die Reiter **Zu tun**, **Bestand**, **Bestellen** und **Inventur** öffnen, im Bestand die Ansichten Material, Chargen und Bewegungen.
Expected: Alle Texte stehen deutsch wie bisher da; nirgends „⚠“, ein Schlüssel wie `stock.view.textBlock.text` oder „ReflectionBinding“.
2. **Einrichtung** (Lagerorte, Lieferanten) und **Bewegung buchen** öffnen, über Symbole und Knöpfe die Tooltips ansehen.
Expected: Beschriftungen, Platzhalter in Feldern und Tooltips sind deutsch und vollständig.
Closes: Auftrag T-206
Result: ☐

### T-207 – Alle Masken aus dem Textkatalog
Start: Windows-App mit Beispiel-Spa, echtes Fenster, als Inhaberin.
1. Kalender mit Termin-Panel, Kassa mit einem Warenkorb und den Bereich Kunden mit einer Kundenkarte öffnen.
Expected: Alle Texte, Tooltips und Platzhalter stehen deutsch wie bisher da; nirgends „⚠“, ein Schlüssel wie `calendar.view.textBlock.text` oder „ReflectionBinding“.
2. Verwaltung, Team (Personenkarte), Kosten, Berichte (Überblick), Posteingang, Handbuch und Geräte öffnen; bei Feldern die Hilfe-Fragezeichen und bei ausgegrauten Knöpfen den Hinweis „Verfügbar …“ ansehen.
Expected: Hilfetexte unter Feldern, Hinweise an ausgegrauten Knöpfen, Menüs („Weitere Aktionen“) und die Meldungsleisten sind deutsch und vollständig.
Closes: Auftrag T-207
Result: ☐

### T-208 Block 1 – C#-Texte der gemeinsamen Dialoge und kleinerer Masken aus dem Textkatalog
Start: Windows-App mit Beispiel-Spa, echtes Fenster, als Inhaberin.
1. Verwaltung, Firmendaten: einen Namen leeren und speichern, dann den Namen wieder eintragen und ein Feld ändern, die Maske wechseln und in der Rückfrage „Änderungen speichern?“ **Speichern**, **Verwerfen** und **Abbrechen** ansehen. Danach Handbuch: einen Eintrag anlegen und löschen („Eintrag löschen?“).
Expected: Fehler am Feld, Rückfrage, Knöpfe und Meldungen stehen deutsch wie bisher da; nirgends „⚠“ oder ein Schlüssel wie `company.error.nameMissing`.
2. Einstellungen, Abgleich (Netz): Stand und Zeilen zu wartenden Änderungen ansehen; bei einem Lagerort oder Lieferanten **Löschen** wählen und den Dialog „… löschen?“ prüfen; in der Kundenkarte den Kopierknopf neben einer Mailadresse anklicken.
Expected: Stand-Sätze, Löschdialog und „Kopiert.“ sind deutsch und vollständig.
Closes: Auftrag T-208 Block 1
Result: ☐

### T-209 – Lager-ViewModels mit Texten aus dem Textkatalog (Probelauf des Werkzeugs)
Start: Windows-App mit Beispiel-Spa, echtes Fenster, als Inhaberin.
1. Verwaltung, Lager: in „Bestand“ ein Material öffnen, die Bezeichnung leeren und speichern; „Material anlegen“ öffnen; in „Einrichtung“ einen neuen Lieferanten ohne Namen speichern.
Expected: Überschriften, Knöpfe und Fehlermeldungen stehen deutsch wie bisher da; nirgends „⚠“ oder ein Schlüssel wie `stock.itemForm.nameError`.
2. Lager: eine Buchung ohne Material speichern, in „Bestellungen“ eine Bestellung öffnen, in „Inventur“ die Knöpfe zum Drucken ansehen.
Expected: Die Meldung zur fehlenden Angabe, Hinweise und Knopftexte sind deutsch und vollständig, Platzhalter (Nummer, Name) mit Werten gefüllt.
Closes: Auftrag T-209
Result: ☐
### T-210 – Bondrucker über Epson ePOS (verschlüsselt)
Start: Windows-App mit Beispiel-Spa, echtes Fenster, als Inhaberin; Epson-Bondrucker mit „Secure Printing“ im Netz, vorher aus- und eingeschaltet, Startzettel gedruckt.
1. Geräte › Bondrucker: Adresse des Druckers eintragen, bei „Anschluss“ „Epson ePOS (verschlüsselt)“ wählen, **Probedruck**.
Expected: Der Zettel „AISPA Studio · Probedruck“ kommt aus dem Drucker, daneben steht „Probedruck geschickt.“
2. Im Abschnitt „Bondrucker“ **Speichern**; im Abschnitt „Kartenterminal“ steht ein eigenes **Speichern**. Dann in der Kassa einen Beleg kassieren und drucken.
Expected: Der Beleg kommt vollständig mit Umlauten, €-Zeichen, QR-Code und Schnitt.
3. Den Deckel des Druckers öffnen und **Probedruck** klicken.
Expected: Daneben steht „Der Bondrucker unter … antwortet nicht. …“ oder ein Code, die App hängt nicht.
Closes: Auftrag T-210
Result: ☐

### T-213 – Kundenkarte „Termine am liebsten“ behält die feste Therapeut:in
Start: Windows-App mit Beispieldaten, als Inhaberin; „Kunden“.
1. Bei einer Kundin unter „Termine am liebsten“ eine Person wählen, **fest (nur diese Person)** ankreuzen, **Speichern**. Diese Person unter „Verwaltung“ › „Team“ auf nicht mehr aktiv setzen. In der Kundenkarte den Stift klicken, nur die Wunschzeit ändern, **Speichern**.
Expected: Unter **Person** steht „Bisherige Person (nicht in der Auswahl)“; nach dem Speichern ist die Vorliebe samt „fest“ noch da.
2. Die App mit Server betreiben, den Server stoppen, bevor eine Kundenkarte zum ersten Mal den Stift bekommt, dann den Stift klicken.
Expected: Das Formular bleibt zu, die Karte zeigt eine Fehlermeldung. Nach dem Start des Servers öffnet der nächste Klick das Formular.
Closes: Aufgabe T-213
Result: ☐

### T-212 – Details und Formulare der Verwaltung als Seitenleiste
Start: Windows-App mit Beispiel-Spa, echtes Fenster, als Inhaberin; Verwaltung › Lager › Bestand, Ansicht „Material“.
1. Eine Materialzeile einmal anklicken, dann doppelklicken. Mit den Pfeiltasten eine andere Zeile wählen, die Liste ganz nach unten rollen, Esc drücken.
Expected: Der einfache Klick wählt nur. Der Doppelklick öffnet rechts die Seitenleiste mit Bestand und Status; sie folgt der Auswahl, bleibt beim Rollen vollständig stehen und schließt mit Esc.
2. **Bewegung buchen**, Material wählen, Menge eintragen, auf das Kreuz klicken, in der Rückfrage Enter drücken. Danach erneut das Kreuz und **Verwerfen**.
Expected: Es fragt „Bewegung noch buchen?“ mit **Buchen**, **Verwerfen** und **Abbrechen**. Enter bucht nicht, die Leiste bleibt mit den Eingaben, der Fokus liegt an der früheren Stelle in der Leiste. **Verwerfen** schließt die Leiste; notieren, wo danach der Fokus steht.
3. **Bewegung buchen**, eine Bewegung vollständig eintragen und **Buchen**; einmal im breiten Fenster, einmal im Mindestfenster (1100 × 680).
Expected: Unten steht „Gebucht: …“ mit Menge, Material und Lagerort, die Leiste bleibt offen und leer. Im Mindestfenster darf die Meldung **Buchen** nicht so verdecken, dass der Knopf unbedienbar ist.
4. Unter der Materialliste nach einem Formular suchen, dann **Material anlegen**, eine Bezeichnung tippen, Esc, **Abbrechen**, danach Strg+S.
Expected: Unter der Liste steht kein Formular. Die Leiste „Material anlegen“ öffnet sich; Esc fragt „Änderungen speichern?“; nach **Abbrechen** bleibt die Eingabe; Strg+S legt das Material an und schließt die Leiste.
5. Mindestfenster, **Einrichtung** › **Lagerorte**: „KI und Hilfe“ öffnen, einen Lagerort wählen, **Mindestmenge hinzufügen**, Liste und Formular rollen. Danach **Lieferanten** genauso rollen.
Expected: Liste und Formular rollen getrennt, **Speichern** bleibt sichtbar, die Zeile der Mindestmenge ist vollständig zu sehen und zu bedienen.
6. Verwaltung › Team › **Zeiten**: eine Zelle anklicken, **Ändern** oder **Zeit nachtragen**, **Verwerfen**, Esc.
Expected: Die Zeiten des Tages stehen in der Seitenleiste, die gewählte Zelle bleibt daneben im Bild, Grund, **Speichern** und **Verwerfen** sind sichtbar. **Verwerfen** schließt nur die Eingabe, Esc die Leiste.
7. Team › **Personen**, eine Person wählen: unter „Profil“ **Zertifikat hinzufügen** und **Verwerfen**. Unter „Lohn und Akte“ **Anmerkung anlegen**, Text tippen, dann bei den Regelungen **Hinweis anlegen**.
Expected: Jedes Formular öffnet als Seitenleiste; der Hauptknopf nennt den Gegenstand. Vor dem Wechsel von der Anmerkung zum Hinweis fragt die App „Änderungen speichern?“; es steht nie mehr als eine Leiste offen.
Closes: Auftrag T-212
Result: ☐

### T-219 – Kassa: Verwerfen nach Storno, Anzahlung mit Gutschein
Start: Windows-App mit Beispiel-Spa, echtes Fenster, als Inhaberin; „Kassa“.
1. Einen Termin kassieren, den Beleg unter **Belege** stornieren, die Rechnung unter „Geparkte Rechnungen“ öffnen, **Verwerfen** und bestätigen.
Expected: Die Rechnung verschwindet aus „Geparkte Rechnungen“, der Termin steht wieder unter „Heute abzurechnen“, Beleg und Stornobeleg bleiben unter **Belege**.
2. Am Standort Graz den kommenden Termin öffnen, dessen Terminfenster den Abschnitt **Anzahlung** zeigt (Beispieldaten: bar an der Rezeption angezahlt). Für seine Behandlung an der Kassa Graz einen Behandlungsgutschein zum vollen Preis verkaufen. Dann den Gast einchecken, den Termin kassieren, den Gutschein-Code eintragen, den vorbelegten offenen Betrag lassen, **Bezahlen und Beleg erstellen**.
Expected: Die Kassa lehnt mit „Auf dem Termin liegt eine Anzahlung von …; zuerst retournieren …“ ab, kein Beleg entsteht, der Restwert des Gutscheins bleibt.
Closes: Aufgabe T-219
Result: ☐

### T-208 – Kundenkarte: Personenliste und Vorschlag
Start: Windows-App mit Beispieldaten, als Inhaberin; „Kunden“.
1. Bei einem Gast unter „Termine am liebsten“ das Formular öffnen und **Abbrechen**. Unter „Verwaltung“ › „Team“ eine neue Person anlegen. Zurück zum selben Gast und das Formular wieder öffnen, ohne sich neu anzumelden.
Expected: Die neue Person steht unter **Person** zur Wahl.
2. Einen Gast mit Vorschlag „… Besuchen bei …“ wählen. Die genannte Person unter „Verwaltung“ › „Team“ auf nicht mehr aktiv setzen (vorher ihre künftigen Termine verschieben) und die Kundenkarte neu öffnen.
Expected: Der Vorschlag nennt diese Person nicht mehr; Wochentag und Tageszeit bleiben, wenn es dafür ein Muster gibt.
Closes: Aufgabe T-208
Result: ☐

### T-245 – KI und Hilfe: Kopf aufklappbar, Antwort auswählbar
Start: Windows-App mit Beispieldaten, echtes Fenster, als Inhaberin; Seite „Kalender“, „KI und Hilfe“ öffnen.
1. Oben im Panel die Überschrift der Seite ansehen, dann mit Tab auf sie gehen und Enter und danach Leertaste drücken.
Expected: Anfangs steht nur die Überschrift mit Pfeil nach unten, kein Text und kein Knopf „Ganze Beschreibung öffnen“. Enter öffnet (Pfeil nach oben, Text und Knopf erscheinen), Leertaste schließt wieder; der Fokusrahmen ist sichtbar.
2. Den Kopf aufklappen, zur Seite „Kassa“ wechseln.
Expected: Der Kopf bleibt aufgeklappt und zeigt die Erklärung der Kassa; nach dem Zuklappen bleibt er auch auf den weiteren Seiten zu. Nach einem Neustart der App steht er wieder zu.
3. Fragen „Unsere Kontaktdaten“ und in der Antwort einen Satz mit der Maus markieren, Strg+C, in ein anderes Programm einfügen.
Expected: Der markierte Text lässt sich kopieren; „Kopieren“ der Tabelle kopiert weiter die ganze Tabelle.
4. In der Antwort mit Tabelle die Kopfzeile und die Werte ansehen; Frage mit Kennzahlen („Wie viele Termine heute?“).
Expected: Über den Zeilen steht eine ruhige Kopfzeile mit den Spaltennamen; Zahlen stehen rechts untereinander, Ziffern gleich breit; nichts unter 13 px. Mit Screenreader nennt die Tabelle Zeilen und Spalten.
Closes: Aufgabe T-245
Result: ☐

### T-240 – Bedarfsprüfung: Hinweis als Spalte
Start: Windows-App mit Beispieldaten, als Inhaberin; „Lager“ › Reiter **Bestellen**.
1. Bei **Zeitraum** „Nächste 14 Tage“ wählen und die Tabelle der Bedarfsprüfung ansehen.
Expected: Über der Tabelle steht nur die Zeile mit der Zahl der Hinweise, kein Aufklappbereich. Die Spalte **Hinweis** steht rechts in Schrift und Zeilenhöhe der übrigen Spalten (nicht kleiner), in der Farbe wie „Fehlt“. Zeilen ohne Hinweis lassen sie leer.
2. Eine Zeile mit fehlendem Material, eine unter der Mindestmenge und eine mit knappem Rest vergleichen; das Fenster auf die Mindestgröße (1100 × 680) verkleinern.
Expected: Die Texte lauten „Fehlt ab TT.MM. hh:mm“, „Unter Mindestmenge (… )“ und „Reicht nur für wenige Behandlungen“. Im Mindestfenster rollt die Tabelle seitwärts, nichts wird abgeschnitten.
Closes: Aufgabe T-240
Result: ☐

### T-239 – Lager „Zu tun“: ablaufende Chargen einzeln, Kachel klickbar
Start: Windows-App mit Beispieldaten, echtes Fenster; „Lager“, Reiter „Zu tun“; Material mit mehreren Chargen, die in den nächsten Tagen ablaufen (Wareneingang mit Ablaufdatum).
1. Als Inhaberin zwei bald ablaufende Chargen anlegen und „Was ist zu tun“ ansehen.
Expected: Der Punkt „2 Chargen laufen bald ab“ zeigt jede Charge in einer eigenen Zeile mit Material, Charge, Ablaufdatum und Lagerort. Bei mehr als fünf Chargen stehen fünf Zeilen und „und n weitere“.
2. Die Kachel **Chargen laufen ab** anklicken.
Expected: Mit Verwaltungsrecht öffnet sich im Bestand die Ansicht **Chargen**.
3. Als Rezeption anmelden, Lager öffnen, die Kachel **Chargen laufen ab** anklicken.
Expected: Die Kachel ist klickbar, der Reiter **Zu tun** zeigt „Was ist zu tun“ im Bild, der Reiter **Chargen** bleibt gesperrt, der Link „Chargen öffnen“ fehlt.
Closes: Aufgabe T-239
Result: ☒ (08.12.2026: Schritt 1 nicht bestanden, nur eine der beiden Chargen erscheint)

### T-237 – Kunde im Terminpanel als Reiter
Start: Windows-App mit Beispieldaten, echtes Fenster, als Inhaberin; Kalender.
1. Einen Termin mit Gast anklicken und den **Stift** neben dem Namen wählen.
Expected: Das Panel wird breiter, oben stehen die Reiter **Termin** und **Kunde**, **Kunde** ist gewählt und zeigt das Formular mit fester Aktionsleiste; der Kopf mit dem Gast bleibt, die Chips sind nicht da.
2. Ein Feld ändern (z. B. Pronomen), auf **Termin** klicken, dann wieder auf **Kunde** (oder den Stift).
Expected: Auf **Termin** steht die normale Terminansicht in der schmalen Breite mit den Chips; zurück auf **Kunde** steht die Eingabe unverändert da.
3. **Abbrechen** klicken. Dann den Stift erneut wählen, etwas ändern und **Speichern**.
Expected: Beides führt auf den Reiter **Termin**, das Panel bleibt offen, die Reiterleiste ist weg; nach Speichern zeigt der Termin die neuen Daten (♀/♂, Rufname).
4. Mit der Tastatur: Tab zu den Reitern, Enter oder Leertaste auf **Kunde**; Strg+S im Formular.
Expected: Die Reiter sind fokussierbar mit sichtbarem Fokus; Strg+S speichert wie bisher und führt auf **Termin**.
Hinweis: Das Handbuchbild `kalender-kundendaten.png` ist veraltet (zeigt noch kein Reiterband), nicht neu erzeugt.
Closes: Aufgabe T-237
Result: ☐
