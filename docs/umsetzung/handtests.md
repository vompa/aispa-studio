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
