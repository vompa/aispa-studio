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


### T-160 bis T-163 – Befunde aus den Handtests behoben
Start: Windows-App mit Demo-Daten, als Inhaberin angemeldet; Fenster 1440 × 900.
1. In der Kopfzeile des Kalenders den Bereichs-Knopf der Sauna öffnen (einen Eintritt mit Gast vorher buchen), an der Zeile des Gastes auf **⋯** klicken und **Stornieren …** wählen.
Expected: Rückfrage „Eintritt stornieren?“; nach der Bestätigung ist der Eintritt storniert (T-162).
2. Einen Termin öffnen, im Panel den Reiter **Sperrzeit** wählen (vorher **Termin** offen).
Expected: Der Fuß mit **Termin buchen** verschwindet (T-162).
3. Einen Termin an einem künftigen Tag markieren und mit der rechten Maustaste das Menü öffnen, dann **Mehr** wählen.
Expected: Weder **Erledigt** noch **Nicht erschienen** stehen im Menü; heute oder an einem früheren Tag stehen beide dort (T-162).
4. Einen Termin auf eine belegte Zeit verschieben (Meldung „Nicht verschoben“), dann auf eine freie Zeit verschieben.
Expected: Nach dem erfolgreichen Verschieben steht die Meldung „Nicht verschoben“ nicht mehr da (T-162).
5. Einen Termin mit Rechtsklick oder **Entf** stornieren, wenn der Gast eine Ausfallgebühr hat (späte Absage).
Expected: Die Rückfrage öffnet erst nach dem Laden des Panels und nennt den Satz zur Ausfallgebühr (T-162).
6. Die Meldung „Kein Dienst“ auslösen (in der Spalte einer Person ohne Dienst an diesem Tag eine freie Zeit anklicken) und dabei die Zeilen des Gitters im Blick behalten.
Expected: Die Meldung liegt über dem oberen Rand der Kalenderkarte; das Gitter rutscht nicht nach unten. Solange die Meldung steht, verdeckt sie die Spaltenköpfe (T-162).
7. Im Panel **Neuer Termin** in das Feld für den Beginn klicken und sofort „1430“ tippen.
Expected: Das Feld zeigt „14:30“; die erste Eingabe nach dem Klick ersetzt die ganze Zeit, die alte bleibt nicht stehen (T-162).
8. Einen Termin kassieren und bezahlen, zurück zum Kalender, den Termin öffnen.
Expected: Weder im Panel noch im Rechtsklick-Menü steht **Kassieren**; die Taste **K** tut nichts (T-163).
9. Im Kalender an einem Tag mit stornierten Terminen (auch an einem künftigen Tag) auf den Chip **Storniert n** klicken.
Expected: Der Verlauf öffnet mit dem Chip „Termine am …“ und zeigt genau diese Stornos, nicht „Stornos 0“. Ein Klick auf den Chip nimmt den Filter weg (T-163).
10. Im Verlauf eine Zeile „Verschoben“ mit Raumwechsel ansehen, dann einen Eintrag **Buchung** öffnen (Panel).
Expected: Die Zeile lautet „Raum Lavendel → Raum Zeder“ ohne doppeltes „Raum“. Im Panel brechen Gast, Termin und Grund um, nichts ist rechts abgeschnitten (T-163).
11. Team › Wochenplan: einen Tag einer Person im Tag-Editor öffnen, **Sofort gültig, ohne Veröffentlichen** an- und abhaken.
Expected: Die Leiste mit **Speichern** bleibt an derselben Stelle; der Entwurfshinweis wird nur unsichtbar (T-163).
12. Kunden: eine Kundenkarte öffnen, im Kalender für diesen Gast einen Termin buchen, zur Seite **Kunden** zurückkehren. Danach einen Gast anonymisieren.
Expected: Die Karte zeigt den neuen Termin ohne „Noch keine Termine.“. Nach dem Anonymisieren steht die Zeile „Gast, Gelöschter“ nicht in der Liste (T-161).
Closes: Ä… T-160 (Tooltips: nicht nachstellbar, Prüfung im echten Fenster offen: Hinweis an **Verlauf** und **Mehr** schließt nach dem Aufklappen), T-161, T-162, T-163
Result: ☐
