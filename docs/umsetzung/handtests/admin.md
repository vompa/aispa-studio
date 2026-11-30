# Handtests: Verwaltung

Start: `dotnet run --project src/AispaStudio.AppHost` mit Beispieldaten, im Aspire-Dashboard die Ressource `windows-app` starten, als Inhaberin anmelden, Standort Graz Zentrum. Abweichungen: Schritt 13 als Standortleitung ohne das Recht auf Berichte mit Beträgen, Schritte 20 und 21 am Handy und mit anderen Konten (siehe dort).

## Betrieb

1. **Verwaltung** › **Betrieb** › **Firmendaten** öffnen, oben rechts neben „Firmendaten“ auf **Verlauf** klicken, danach **Esc** drücken.
Expected: Rechts öffnet die Seitenleiste „Verlauf“ mit dem Untertitel „Firmendaten“ und den Änderungen, die neueste oben; am Ende des Formulars steht kein Abschnitt „Verlauf“ mehr. Nach **Esc** schließt die Leiste und der Fokus steht wieder auf **Verlauf**.
Quelle: #086.1, #086.2 (Firmendaten) · Stand: gesehen 30.11.2026

2. Bei den Firmendaten ein Feld ändern und **Speichern** klicken.
Expected: Unten mittig im Seitenbereich erscheint für 5 Sekunden „Gespeichert“ (ohne Punkt); neben **Speichern** steht kein Text mehr. Der Mauszeiger auf der Meldung hält sie an, das Kreuz schließt sie.
Quelle: #118.1 (Toast „Gespeichert“) · Stand: gesehen 30.11.2026 (Anhalten durch den Mauszeiger nicht geprüft; Telefon geändert und zurückgestellt)

3. Nacheinander **Standorte & Räume**, **Schließzeiten**, **Kalender-Abos** und **Handbuch** öffnen.
Expected: Die Liste links ist in allen vier Masken gleich breit.
Quelle: #086.3 (Firmendaten) · Stand: offen (am 30.11.2026 gesehen: Standorte & Räume, Kalender-Abos und Handbuch haben gleich breite Listen; Schließzeiten zeigt in Graz Zentrum keine Liste, weil der Standort durchgehend offen ist, dafür einen Standort mit Schließzeit wählen)

## Kontakt

4. **Kontakt** › **Erinnerungen** öffnen und bei den Wiederbuchungs-Hinweisen auf **Versandprotokoll** klicken.
Expected: Rechts öffnet die Seitenleiste „Versandprotokoll“ mit den Wiederbuchungs-Hinweisen, die Karten links bleiben sichtbar. „Alle“, „Erinnerung“, „Wiederbuchung“ und „Fehlgeschlagen“ wechseln die Auswahl, ein Klick auf eine Zeile klappt Text oder Grund auf, „Exportieren“ speichert die Liste.
Quelle: #086.4 (Firmendaten) · Stand: gesehen 30.11.2026 (Versandprotokoll liegt bei „Terminerinnerungen“ und öffnet mit „Erinnerung“; „Exportieren“ nicht geklickt)

5. **Kontakt** › **Postfach & Nummern** öffnen, nachdem ein Versand aus dem Postfach fehlgeschlagen ist.
Expected: „Letzter Versand fehlgeschlagen: …“ steht oben beim Stand des letzten Abrufs.
Quelle: #086.7 (Firmendaten) · Stand: Sonderumgebung: Postfach mit Zugang und fehlgeschlagenem Versand

## Kassa & Geld

6. **Kassa & Geld** › **Zahlungen** mit hinterlegtem Testschlüssel (`sk_test_…`) öffnen.
Expected: Die Warnung „Testschlüssel hinterlegt“ steht oben unter dem Stand des Kontos, vor der Wahl der Zahlungsart.
Quelle: #086.5 (Firmendaten) · Stand: Sonderumgebung: Zahlungsanbieter mit Testschlüssel

7. **Kassa & Geld** › **Kosten** öffnen (bei einer Behandlung fehlt das Material) und danach von einer Behandlung zu ihrem Material springen.
Expected: Über der Tabelle steht ein Hinweis, bei wie vielen Behandlungen Angaben für die Vollkosten fehlen; die Zeile der Behandlung nennt weiter, was fehlt. Der Sprung öffnet die Behandlung im Bereich „Durchführung“ bei der Gruppe „Material je Termin“.
Quelle: #086.6 (Firmendaten), #083.8 (Behandlung) · Stand: offen (in den Beispieldaten hat jede Behandlung Material; vorher bei einer Behandlung das Material entfernen)

## Behandlungen

8. **Verwaltung** › **Behandlungen** öffnen, eine gespeicherte Behandlung wählen und das Fenster auf die kleinste Größe ziehen (1100 × 680).
Expected: Unter dem Namen und den Kennzahl-Kacheln steht eine Schiene mit genau drei Bereichen auf einer Zeile: „Grunddaten und Preis“, „Durchführung“, „Qualifikationen und Räume“ (Erwartung an `TreatmentEditorViewModel` angepasst: vier Bereiche mit „Preise und Verkauf“ gibt es nicht mehr).
Quelle: #083.1 (Behandlung) · Stand: gesehen 30.11.2026 (bei 1440 Breite; 1100 × 680 nicht geprüft)

9. **Durchführung** wählen.
Expected: „Vor- und Nachbereitung“, „Vorbereitungsschritte“, „Material je Termin“ und „Zum Termin bereitstellen“ stehen als Gruppen untereinander.
Quelle: #083.2 (Behandlung) · Stand: gesehen 30.11.2026

10. **Grunddaten und Preis** wählen. „Passt dazu“ ansehen und **Weitere Angaben** aufklappen, bei **Ausfallgebühr** 50 eintragen, speichern, eine andere Behandlung und dann wieder diese wählen.
Expected: „Passt dazu“ steht in der Gruppe der Grunddaten. In „Weitere Angaben“ stehen „Preise nach Wochentag und Uhrzeit“, die Ausfallgebühr und bei mehreren Standorten darüber „Preis je Standort“ (diese Angaben standen früher im Bereich „Preise und Verkauf“). Die Gruppe ist bei dieser Behandlung von selbst offen und zeigt 50; bei einer Behandlung ohne eigene Regel ist sie zu.
Quelle: #083.3, #083.4 (Behandlung) · Stand: gesehen 30.11.2026 (Ausfallgebühr 50 gespeichert und danach geleert)

11. Im Kopf der Karte **Verlauf** wählen, danach **Esc** drücken.
Expected: Rechts öffnet die Seitenleiste „Verlauf“ mit den Änderungen, die neueste oben; der Fokus steht in der Leiste. Unter der Maske gibt es keinen Abschnitt „Verlauf“ mehr. Nach **Esc** schließt die Leiste, der Fokus steht wieder auf **Verlauf**, die Verwaltung bleibt offen.
Quelle: #083.5, #083.6 (Behandlung) · Stand: gesehen 30.11.2026

12. **Neue Behandlung** wählen (früher „Behandlung anlegen“).
Expected: Die Schiene zeigt „Grunddaten und Preis“, „Durchführung“ (nur „Vor- und Nachbereitung“) und „Qualifikationen und Räume“; die Schaltfläche „Verlauf“ fehlt (Erwartung nach der Hilfe `web/src/help/content/behandlungen.md` angepasst).
Quelle: #083.9 (Behandlung) · Stand: gesehen 30.11.2026

13. Als Standortleitung ohne das Recht auf Berichte mit Beträgen anmelden und eine Behandlung unter **Durchführung** öffnen.
Expected: Die Gruppe „Material je Termin“ fehlt, alles andere steht da.
Quelle: #083.10 (Behandlung) · Stand: Sonderumgebung: Rollenwechsel

## Sprung aus dem Kalender

14. Im **Kalender** einen Termin mit der rechten Maustaste anklicken und **Behandlungszeiten bearbeiten …** wählen.
Expected: Die Behandlung öffnet im Bereich „Durchführung“, der Fokus steht im Feld „Vorbereitung (min)“.
Quelle: #083.7 (Behandlung) · Stand: gesehen 30.11.2026

## Meldungen unten (Toast)

15. Gleich nach Schritt 2 in **Team** eine Person öffnen, die Rolle ändern und speichern.
Expected: Es steht wieder nur eine Meldung „Gespeichert“; sie ersetzt die vorige.
Quelle: #118.2 (Toast „Gespeichert“) · Stand: offen

16. Im **Kalender** einen Termin auf eine andere Zeit ziehen.
Expected: Dieselbe Meldung unten mittig zeigt „Verschoben auf …“ mit **Rückgängig** und bleibt 8 Sekunden; sie steht über der Tastenleiste am unteren Rand, die Leiste bleibt ganz lesbar. **Rückgängig** und Strg+Z setzen den Termin zurück.
Quelle: #118.3 (Toast „Gespeichert“), #119.1 (Toast über der Leiste) · Stand: gesehen 30.11.2026 (Verschieben per Alt+Pfeil statt Mausziehen, das Ziehen löste hier nichts aus; „Verschoben auf 13:30“ mit Rückgängig über der Tastenleiste, Strg+Z „Zurück auf 13:15“; 8 Sekunden nicht gemessen)

17. Im **Lager** **Exportieren** wählen und eine Datei speichern.
Expected: Die Meldung „Gespeichert: …“ trägt den Knopf **Ordner öffnen**.
Quelle: #118.4 (Toast „Gespeichert“) · Stand: Sonderumgebung: Windows-Speicherdialog

18. Im **Team** **Person hinzufügen**, mit Zugang anlegen.
Expected: Der Hinweis zur Anmeldung mit dem Startpasswort steht als Hinweisleiste auf der Karte und bleibt, bis man ihn schließt.
Quelle: #118.5 (Toast „Gespeichert“) · Stand: offen

19. Das Fenster auf etwa 1100 Pixel Breite ziehen, **Verwaltung** › **Aktionen** öffnen, eine Aktion ändern und **Speichern** klicken.
Expected: „Gespeichert“ steht über der Leiste mit **Speichern** und **Verwerfen**; beide Knöpfe bleiben frei.
Quelle: #119.2 (Toast über der Leiste) · Stand: gesehen 30.11.2026 (bei 1440 Breite, nicht 1100; „Ruhige Vormittage“ umbenannt und zurückgestellt)

20. In der **Kassa** einen verkauften Gutschein als übergeben vermerken.
Expected: Die Meldung „Gutschein … als übergeben vermerkt“ steht über der Zeile **Summe**; die Summe bleibt frei.
Quelle: #119.3 (Toast über der Leiste) · Stand: offen

## Gesundheitshinweise mit Protokoll (Handy und zweites Konto)

Voraussetzung: ein Gast mit ausgefülltem Fragebogen (z. B. „Medikamente: Ja, Blutverdünner“) und einem Termin bei Lena heute.

21. Als Lena „Mein Tag“ am Handy öffnen. Danach als Rezeption denselben Termin über die Behandlungskarte öffnen und als andere Therapeutin ohne diesen Termin versuchen.
Expected: Auf der Karte des Gastes steht **Gesundheitshinweise ansehen**; nach dem Antippen „Medikamente: Blutverdünner“ und „Ihr Abruf wird protokolliert.“ Die Rezeption sieht die Hinweise; die andere Therapeutin bekommt keinen Knopf (und der Aufruf wird abgelehnt).
Quelle: #102.1, #102.2 (Behandlungskarte) · Stand: Sonderumgebung: Handy

22. In der Windows-App als Inhaberin den Termin öffnen, Karte **Anamnese**, **Abrufe ansehen**.
Expected: Lenas Abruf als „Behandlungskarte (Behandlung am Datum)“ mit Uhrzeit; ein **Ansehen** in der Karte erscheint danach als „Bogen im Termin“. Als Rezeption gibt es den Knopf **Abrufe ansehen** nicht.
Quelle: #102.3 (Behandlungskarte) · Stand: Sonderumgebung: Handy

## Gestrichen

- #085 alle Schritte (T-064, Betrieb: Schließzeiten und Raumsperren): abgeschlossen ☑
- #120 alle Schritte (T-086, „Speichern“ bleibt aktiv und prüft): abgeschlossen ☑

Result: ☐
