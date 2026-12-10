# Handtests: Handy-Apps, Kundenbereich und Mails

Start: `dotnet run --project src/AispaStudio.AppHost` mit Beispieldaten; im Aspire-Dashboard die Ressource `windows-app` starten und als Inhaberin anmelden, Standort der Beispieldaten. Der Kundenbereich und „Mein Tag“ laufen im Browser (Handy-Ansicht), Mails im Postfach des Gastes (Mailpit). Abweichungen (Rolle, Schlüssel, echtes Handy) stehen am Abschnitt.

## Kundenbereich und Online-Buchung

Start für diesen Abschnitt: Windows-App als Inhaberin, dazu der Kundenbereich im Browser.

1. In der Windows-App unter **Verwaltung** › **Kontakt** › **Erinnerungen** die Wiederbuchungs-Hinweise einschalten und für eine Behandlung einen Abstand eintragen.
Expected: Die Einstellung ist gespeichert.
Quelle: #087.1 (Online-Buchung, Einwilligung in die Erinnerung) · Stand: offen

2. Im Kundenbereich eine Behandlung und eine Zeit wählen und bis zu den Angaben gehen. Dann das Häkchen setzen und buchen.
Expected: Unter dem Datenschutzhinweis steht das Häkchen „Ich möchte per E-Mail an meine nächste Behandlung erinnert werden (freiwillig) …“; es ist nicht gesetzt. Nach dem Buchen wird die Buchung bestätigt. Im Postfach des Gastes liegt zusätzlich eine Mail zum Bestätigen der Erinnerungen.
Quelle: #087.2, #087.3 (Online-Buchung, Einwilligung in die Erinnerung) · Stand: gesehen 08.12.2026

3. In der Windows-App den Termin im Kalender öffnen.
Expected: Auf der Karte „Wiederbuchungs-Hinweis“ steht die Einwilligung als angefragt.
Quelle: #087.4 (Online-Buchung, Einwilligung in die Erinnerung) · Stand: offen

4. Die Wiederbuchungs-Hinweise ausschalten und im Kundenbereich erneut bis zu den Angaben gehen.
Expected: Das Häkchen fehlt.
Quelle: #087.5 (Online-Buchung, Einwilligung in die Erinnerung) · Stand: offen

5. Im Team ist bei einer Person „Therapeutin“ und bei einer anderen „Therapeut“ eingetragen, beide mit derselben Behandlung und denselben Arbeitszeiten. Eine freie Zeit der Therapeutin im Kalender der Windows-App buchen. Dann im Kundenbereich die Behandlung wählen, zum Schritt „Zeit“ gehen und „Therapeutin“ wählen.
Expected: Über den Tagen steht „Behandlung durch (freiwillig)“ mit Egal, Therapeutin, Therapeut. Mit „Therapeutin“ fehlt die gebuchte Zeit in der Liste; mit „Therapeut“ oder „Egal“ ist sie da.
Quelle: #098.1, #098.2 (Online-Buchung, Wunsch Therapeutin/Therapeut) · Stand: offen

6. „Therapeut“ wählen, eine Zeit nehmen und buchen.
Expected: Im Kalender steht der Termin beim Therapeuten; in der Notiz steht „Wunsch bei der Online-Buchung: Therapeut.“
Quelle: #098.3 (Online-Buchung, Wunsch Therapeutin/Therapeut) · Stand: offen

7. Einen online gebuchten Termin haben, der in etwa einer Stunde beginnt, die Windows-App mit offenem Kalender daneben. Den Link „Termin ansehen“ aus der Bestätigungsmail des Gastes öffnen.
Expected: Unter dem Termin steht „Ich komme später“ mit 5, 10, 15, 20 und 30 Minuten.
Quelle: #095.1 (Kundenbereich, „Ich komme später“) · Stand: offen

8. Auf **15 Minuten** tippen.
Expected: „Sie haben gemeldet, dass Sie 15 Minuten später kommen.“ Im Kalender der Windows-App steht am Termin ohne Neuladen „kommt …“ mit der späteren Zeit.
Quelle: #095.2 (Kundenbereich, „Ich komme später“) · Stand: offen

9. Auf **Doch pünktlich** tippen.
Expected: Der Hinweis verschwindet auf der Seite und im Kalender.
Quelle: #095.3 (Kundenbereich, „Ich komme später“) · Stand: offen

10. Den Link eines Termins öffnen, der erst in einigen Tagen ist.
Expected: „Ich komme später“ wird nicht angeboten.
Quelle: #095.4 (Kundenbereich, „Ich komme später“) · Stand: gesehen 08.12.2026 (Termin am Folgetag)

## „Mein Tag“ am Handy

Start für diesen Abschnitt: „Mein Tag“ im Browser als Therapeut:in.

11. Eine Therapeut:in hat heute einen Termin „Körperpackung“ und eine Massage. „Mein Tag“ als diese Person öffnen und den Tagesplan ansehen.
Expected: Auf der Karte der Körperpackung steht unter Zeit und Raum „Einwirkzeit HH:MM–HH:MM (20 Min.): In dieser Zeit sind Sie frei.“ Die Zeiten passen zum Band im Kalender der Windows-App. Auf der Karte der Massage (ohne Einwirkzeit) steht keine Zeile „Einwirkzeit“.
Quelle: #089.1, #089.2 („Mein Tag“, Einwirkzeit) · Stand: offen

12. In der Windows-App bei einer Person Anspruch 25 und Übertrag 2,5 für das laufende Jahr eintragen und einen Urlaubstag an einem ihrer Arbeitstage veröffentlichen. „Mein Tag“ als diese Person öffnen, Reiter **Abwesenheit**.
Expected: Über dem Formular steht „Urlaubskonto <Jahr>“ mit „Rest 26,5 Tage von 27,5 Tage (genommen …, geplant …)“; die Zahlen stimmen mit der Karte der Person in der Windows-App überein.
Quelle: #094.1 („Mein Tag“, Urlaubskonto) · Stand: offen

13. „Mein Tag“ als Person ohne eingetragenen Anspruch öffnen, Reiter **Abwesenheit**.
Expected: „Genommen …, geplant …. Ein Anspruch ist für dieses Jahr noch nicht eingetragen.“
Quelle: #094.2 („Mein Tag“, Urlaubskonto) · Stand: gesehen 08.12.2026 (als Therapeutin)

14. Eine Behandlung mit dem Häkchen „Anamnese prüfen“ (Verwaltung › Behandlungen) haben; ein Gast mit ausgefülltem Fragebogen, in dem mindestens ein „Ja“ steht, hat heute einen Termin damit und einen weiteren mit einer Behandlung ohne das Häkchen. „Mein Tag“ als die Therapeutin des Gastes öffnen und den Tagesplan ansehen.
Expected: Auf der Karte des Termins mit dem Häkchen steht „Anamnese prüfen: Der Fragebogen enthält Angaben, die für diese Behandlung wichtig sein können.“ (oder „Allergie angegeben …“, wenn das Ja bei den Allergien steht); der Inhalt des Bogens steht nicht da. Auf der Karte der Behandlung ohne das Häkchen steht kein Hinweis „Anamnese prüfen“.
Quelle: #097.1, #097.2 („Mein Tag“, Anamnese prüfen) · Stand: offen

## Lager am Handy

Start für diesen Abschnitt: „Mein Tag“ am Handy als Therapeut:in, Reiter **Inventur**, eine Zählung an einem Lagerort gestartet.

15. Am Handy den Flugmodus einschalten und bei zwei Materialien eine Menge eintragen. Danach den Flugmodus ausschalten.
Expected: Bei Flugmodus steht unter der Liste „2 Mengen warten auf Verbindung.“; **Abschicken** ist gesperrt; es erscheint kein „Nicht gespeichert“. Nach dem Ausschalten steht nach wenigen Sekunden „Gespeichert“, der Hinweis verschwindet, **Abschicken** geht wieder.
Quelle: #091.1, #091.2 (Inventur am Handy, Funkloch) · Stand: Sonderumgebung: Handy

16. Erneut Flugmodus einschalten, eine Menge ändern, die Seite schließen, den Flugmodus ausschalten, „Mein Tag“ öffnen und die Zählung am selben Lagerort fortsetzen.
Expected: Die geänderte Menge steht im Feld und wird gleich gespeichert.
Quelle: #091.3 (Inventur am Handy, Funkloch) · Stand: Sonderumgebung: Handy

17. In der Windows-App unter **Verwaltung** › **Lager** › **Inventur** die Zählung übernehmen.
Expected: Die Mengen vom Handy stehen in der Zählliste.
Quelle: #091.4 (Inventur am Handy, Funkloch) · Stand: offen

18. Mit eingerichtetem Schlüssel (`Ai:Claude:ApiKey`) in der API: In der Windows-App eine Bestellung mit zwei Positionen als bestellt markieren, den Lieferschein dazu auf Papier bereithalten. In „Mein Tag“ als Standortleitung den Reiter **Lieferung** öffnen, auf **Lieferschein fotografieren (optional)** tippen und den Lieferschein aufnehmen.
Expected: Die Bestellung steht zur Wahl, darunter je offener Position die Felder Geliefert, Charge und Ablaufdatum. Nach einigen Sekunden steht „Von der KI gelesen.“; Mengen, Chargen, Ablaufdaten und die Lieferscheinnummer sind eingetragen und stimmen mit dem Papier überein. Unsichere Positionen tragen „Bitte prüfen: …“.
Quelle: #092.1, #092.2 (Lager, Lieferung am Handy) · Stand: Sonderumgebung: Claude-Schlüssel

19. Eine Menge ändern und auf **Lieferung buchen** tippen.
Expected: „Lieferung zu Bestellung … gebucht“. In der Windows-App zeigt die Bestellung die gelieferten Mengen, der Bestand ist gestiegen.
Quelle: #092.3 (Lager, Lieferung am Handy) · Stand: offen

20. Dasselbe ohne Schlüssel (oder mit `Ai:Provider=RuleBased`): ein Foto wählen.
Expected: Der Hinweis „Das Lesen von Lieferscheinen ist nicht eingerichtet. Bitte die Mengen von Hand eintragen.“; von Hand eintragen und buchen geht.
Quelle: #092.4 (Lager, Lieferung am Handy) · Stand: offen

21. Als Rezeption „Mein Tag“ öffnen.
Expected: Den Reiter **Lieferung** gibt es nicht.
Quelle: #092.5 (Lager, Lieferung am Handy) · Stand: Sonderumgebung: Rollenwechsel

## Mails an Gäste

Start für diesen Abschnitt: Windows-App als Rezeption; ein Gast mit Mailadresse.

22. Für den Gast am selben Tag zwei Termine buchen, z. B. 10:00 und 13:00 Uhr, so dass die erste Erinnerung bald fällig ist (Verwaltung › Kontakt › Erinnerungen: Stunden passend einstellen).
Expected: Beide Termine stehen im Kalender.
Quelle: #090.1 (Terminerinnerung, mehrere Termine am Tag) · Stand: offen

23. Etwa fünf Minuten warten und das Postfach des Gastes ansehen.
Expected: Eine Mail „Erinnerung: Ihre 2 Termine am …“ mit beiden Uhrzeiten; unter jedem Termin steht ein eigener Link „Bestätigen oder absagen“.
Quelle: #090.2 (Terminerinnerung, mehrere Termine am Tag) · Stand: offen

24. Den zweiten Termin im Kalender öffnen und die Erinnerungen ansehen.
Expected: Dort steht „Zusammen mit dem Termin um 10:00 Uhr erinnert.“; eine eigene Mail zum zweiten Termin kommt nicht.
Quelle: #090.3 (Terminerinnerung, mehrere Termine am Tag) · Stand: offen

25. Testbetrieb mit echtem Mailversand an ein eigenes Gmail- oder Outlook-Postfach; ein Gast mit bestätigter Einwilligung, dessen letzte Behandlung lange genug her ist. Den Wiederbuchungs-Hinweis an das Postfach gehen lassen, die Mail öffnen und im Mailprogramm **Abmelden** klicken.
Expected: Neben dem Absender bietet das Mailprogramm **Abmelden** an (Gmail: „Abmelden“ oben; Outlook: Hinweisleiste). Nach dem Klick öffnet sich keine Seite; in der Windows-App zeigt die Kundenkarte die Einwilligung als widerrufen.
Quelle: #107.1, #107.2 (Wiederbuchungs-Hinweis, Abmelden mit einem Klick) · Stand: offen

## Gestrichen

Nichts gestrichen: alle 32 Schlüssel stehen in den Schritten oben.

Result: ☐
