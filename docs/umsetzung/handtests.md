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

Ohne Block, weil die Aufgabe nichts Sichtbares ändert: Antwortvorschläge auf Fragen kennen Anreise, Schließtage, Hinweise der Behandlungen und den Gutscheinkauf (19.11.2026); Erinnerung vor Ablauf der Frist für Karte oder Anzahlung (Mail an den Gast nach Stunden Wartezeit; durch Tests gedeckt), Obergrenze von 2 Erinnerungen je Gast und Tag (greift nur bei nachgebuchten Terminen; durch Test gedeckt), Entscheidung zur Mindestlücke (nur Doku), Kopfzeile `List-Unsubscribe` in der Erinnerung an die nächste Behandlung, Lückenvorschläge mit Treatwell-Hinweis und Einwirkzeit (ein Treatwell-Termin lässt sich ohne echtes Postfach nicht von Hand erzeugen; durch Ansichtstest gedeckt), Erinnerung nach 48 Stunden mit Verbindung (derselbe Satz wie im Block „Hinweis nach 48 Stunden“, nur unter „Beim Abgleich nicht übernommen“), Kassa ohne Verbindung Schritt 1 (nur Schnittstelle; der Block kommt mit Schritt 2), T-013 (Entscheidung, nur Doku), T-014 (Entscheidung, keine Änderung), T-016 (Sichtung der zurückgestellten Kleinigkeiten), T-030 (CI-Zeitlimits), T-033 (Beispieldaten und Test), T-034 (Werkzeug knip, unbenutztes Paket entfernt), T-035 (Skill und Doku), T-040 (ADR und Konzept, nur Doku), Export/Import Aufgabe A (Export-Dienst, Knopf ohne Seite; der Knopf ist im Block „Export/Import B“ geprüft), Verwaltungsmasken Schritt 1 (T-060: Regeln und zwei Bausteine, noch in keiner Maske verwendet), T-085 (Bildskript der Handbuchbilder, nur Werkzeug), T-089 und T-090 (Beispieldaten nur für die Vorschau im Designer), T-134a (API der Ersteinrichtung: feinere Schritte und Bereitschaftsprüfung, die App zeigt sie erst mit T-135), T-134b (API des Startkatalogs, die App zeigt ihn erst mit T-135b), T-137 (Befund zum Kassa-Assistenten, nur ein Dokument).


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
8. Wochen- oder Mehrtagesansicht suchen; nebeneinander liegende Termine in einer Spalte ansehen (Raumansicht, „Ritual-Suite mit Dusche“, 12:45).
Expected: Halbe Karten bleiben lesbar.
Ergebnis: Eine Wochen- oder Mehrtagesansicht gibt es nicht (nur Team, Räume und die Kalender-Abos). Halbe Karten: nicht bestanden. Maximiert (Spalte 240, Karte rund 116) zeigt die halbe Karte „● 12:45–… ♀ ★“, bei 1440 × 900 „● 12:… ♀ ★“, bei 1100 × 680 nur „● … ♀ ★“; ein Gastname ist in keiner Größe zu lesen.
Beobachtung am Rand (nicht Spaltenbreite): In der Teamansicht laufen bei Terminen mit Band in der Karte (zum Beispiel „Gesichtsbehandlung Klassik“, 09:45–10:45 und 11:15–12:15, und der Termin 14:00–14:45) waagrechte Linien durch den Text, Behandlung oder Uhrzeit wirken durchgestrichen; in der Raumansicht nicht.
Closes: –
Result: ☒ Breiten, Bündigkeit, „Alle zeigen“ und Seitenpanel bestanden; nicht bestanden: Bildlaufleisten in der Teamansicht, obwohl alle Spalten passen (Schritte 3 und 7), und unlesbare halbe Karten (Schritt 8). Fragen an den Auftraggeber: Zählweise von „+N“ bei angeschnittener Spalte (Schritt 2), Spaltenbreite mit „Alle zeigen“ bei 1 Person im Dienst (Schritt 5), abgeschnittene Texte bei Mindestbreite 160 (Schritt 4).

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
