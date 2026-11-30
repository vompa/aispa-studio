# Handtests: Leiste, Farbschema, Schrift, Start und Beenden

Start: `dotnet run --project src/AispaStudio.AppHost` mit Beispieldaten, im Aspire-Dashboard die Ressource `windows-app` starten (Server-Betrieb), als Inhaberin anmelden, Standort Wien, Fenster 1440 × 900. Der Abschnitt „Einzelplatz“ und die technischen Schritte brauchen die App im Einzelplatz-Betrieb mit eigenem lokalem Server (`--standalone`, lokale Datenbank, kein `Mail:Smtp:Host`).

## Begriffe in den Masken

1. Die **Kassa** öffnen und die Auswahl oben ansehen.
Expected: Dort steht „Kassa WIEN-1“, nicht „Kasse WIEN-1“.
Quelle: #122.1 (T-088) · Stand: gesehen 30.11.2026

2. Einen Termin kassieren und den Beleg ansehen; danach den Tagesabschluss als PDF öffnen.
Expected: Auf Beleg und Tagesabschluss steht „Kassa“ vor der Kassen-ID. „Kassenlade“ und „Kassenjournal“ heißen wie bisher.
Quelle: #122.2 (T-088) · Stand: offen (nicht bedient: erzeugt fiskalische Belege)

3. Im **Kalender** die **Warteliste** öffnen.
Expected: Der Hinweis lautet „Wird etwas frei, schreibt AISPA Studio den Wartenden selbst.“
Quelle: #122.4 (T-088) · Stand: gesehen 30.11.2026

4. Die Hilfe öffnen und nach „Kasse“ suchen.
Expected: Die Seiten zur Kassa erscheinen (Suchwort bleibt), im Text steht „Kassa“.
Quelle: #122.5 (T-088) · Stand: gesehen 30.11.2026

## Zahlen und Online-Funktionen im Server-Betrieb

5. **Verwaltung** › **Zahlen** öffnen.
Expected: Die Reiter stehen in der Reihenfolge **Berichte**, **Tagesstart**, **Mein Tag**, **Hygiene**, **Betriebsinfo**; **Berichte** ist gewählt und zeigt Management und Pflichtberichte. Ein Sprung aus dem Assistenten („Im Bericht öffnen“) oder auf die Pflichtberichte führt weiter dorthin.
Quelle: #144.1 (T-110) · Stand: gesehen 30.11.2026

6. Unter dem Zeitraum auf **Mit anderen Spas vergleichen** achten und im Menü **Ausgabe** nachsehen; unten links in der Leiste die Pille ansehen.
Expected: Das Kästchen **Mit anderen Spas vergleichen** steht da (Erwartung überholt?: im Management gibt es auch den Reiter **Vergleich mit anderen Spas**; das Kästchen erscheint nur mit dem Modul Vergleich); im Menü **Ausgabe** steht **Wochen- und Monatsbericht per Mail**. Unten links in der Leiste steht die Pille **Online**.
Quelle: #144.2 (T-110) · Stand: nicht bestanden: Erwartung überholt? In Zahlen › Berichte gibt es kein Kästchen „Mit anderen Spas vergleichen“, sondern den Reiter „Vergleich mit anderen Spas“ im Management; im Menü Ausgabe steht „Wochen- und Monatsbericht per Mail“, unten links in der Leiste die Pille „Online“

7. **Hilfe** öffnen und nach „Online-Buchung“ und „Anfrage annehmen“ suchen.
Expected: Beide Themen erscheinen.
Quelle: #144.3 (T-110) · Stand: gesehen 30.11.2026

## Leiste und Netz im Server-Betrieb

8. Die linke Leiste von unten ansehen.
Expected: **Netz** steht an derselben Stelle direkt über dem Farbschema, nach **Hilfe**; darunter Verbindungspille und Konto.
Quelle: #136.3 (T-106) · Stand: gesehen 30.11.2026

9. **Netz** klicken, danach mit der Tabulatortaste in die Leiste und mit den Pfeiltasten wechseln.
Expected: Die aktive Markierung (orange Strich) steht links an **Netz** (im Einzelplatz **Im Netz**). Die Pfeiltasten gehen in der Reihenfolge der Leiste von **Hilfe** zu **Netz** und zurück.
Quelle: #136.2 (T-106) · Stand: gesehen 30.11.2026 (orange Strich links an „Netz“; Tab von Netz geht zum Farbschema, mit Pfeil nach oben zu „Hilfe“, nach unten zurück zu „Netz“)

10. Die Fensterhöhe auf etwa 720 px verkleinern.
Expected: Alle Einträge sind weiter erreichbar (die Liste scrollt); Farbschema, Pille und Konto bleiben sichtbar.
Quelle: #136.4 (T-106) · Stand: gesehen 30.11.2026 (bei 1100 × 680, dem Mindestmaß des Fensters: Leiste scrollt, Farbschema, Schrift, Pille Online und Konto bleiben sichtbar; Fensterhöhe 720 px nicht eigens eingestellt)

## Schrift, Farbschema und Tastatur

11. In der Navigationsleiste unten **Aa Schrift** öffnen.
Expected: Vier Möglichkeiten: Wie Windows, Normal, Groß, Sehr groß; die gewählte ist erkennbar. Bei einem Konto ohne Wahl gilt „Wie Windows“.
Quelle: #161.1 (T-155) · Stand: gesehen 30.11.2026 (Schriftgröße-Menü mit Wie Windows (derzeit Normal), Normal, Groß, Sehr groß; Haken an der gewählten Größe; Konto hatte die Wahl „Normal“, ein Konto ohne Wahl nicht geprüft)

12. Nacheinander **Groß** und **Sehr groß** wählen, danach den Kalender, die Kassa und Verwaltung › Zahlen › Berichte › Pflichtberichte ansehen.
Expected: Schrift und Navigationsleiste wachsen sofort (Leiste 100, 108, 120 breit), kein Titel in der Leiste ist gekürzt. Tabellenköpfe stehen dunkel und einzeilig, die Zeilen haben eine Linie. Nichts ist abgeschnitten oder überlappt. In „Sehr groß“ rollt der Kalender bei sechs Spalten waagrecht.
Quelle: #161.2 (T-155) · Stand: nicht bestanden: Schrift und Leiste wachsen sofort, Kalender, Verwaltung › Berichte (Pflichtberichte: Tabellenköpfe einzeilig, Zeilen mit Linie) und Hilfe sehen in Groß und Sehr groß gut aus; in Sehr groß ist in der Kassa der Platzhalter im Feld „Einzulösen bis“ abgeschnitten („z.B. 15.05.2…“) und die Überschrift „Artikel und Gutsch…“ gekürzt, in Berichte › Überblick verdeckt der runde KI-Knopf den Wert „35,3 %“ der Vorschau; Kalender mit sechs Spalten nicht geprüft (vier Personen in den Beispieldaten); Größe danach auf Normal zurückgestellt

13. Mit **Groß** abmelden und wieder anmelden; danach mit einer anderen Person anmelden und zurück.
Expected: Die App startet in „Groß“; die Wahl gilt je Person (eine andere Person behält ihre eigene Größe).
Quelle: #161.3 (T-155) · Stand: gesehen 30.11.2026

14. Verwaltung › Zahlen › Berichte öffnen, das Fenster auf 1100 × 680 verkleinern, erst **Normal**, dann **Groß** wählen.
Expected: Die Leitkennzahlen sind kompakt, der Hinweis der Karten steht auf zwei Zeilen, der Tooltip zeigt den vollen Text. Nichts ist abgeschnitten.
Quelle: #161.4 (T-155) · Stand: nicht bestanden: bei 1100 × 680 in Groß ist in der Kachel „Auslastung Personal“ die Pille abgeschnitten („↑ 42,3 Prozentpunkt“ statt „Prozentpunkte“); die Kachel „Offene Gutscheine (heute)“ ist in Groß vom runden KI-Knopf überdeckt („ganzer Betrieb, Sta…“); in Normal nichts abgeschnitten; Tooltip der Karten nicht geprüft; Größe danach auf Normal

15. Auf einem zweiten Rechner mit derselben Person anmelden.
Expected: Die Wahl gilt auch dort, ohne erneut zu wählen.
Quelle: #161.5 (T-155) · Stand: Sonderumgebung: zweiter PC

16. **Wie Windows** wählen. In Windows die Textgröße auf 100 %, 120 % und 150 % stellen (Barrierefreiheit › Textgröße) und die App jeweils neu starten.
Expected: 100 % ergibt Normal, 120 % Groß, 150 % Sehr groß. Vor der Anmeldung und nach dem Abmelden gilt dieselbe Windows-Stufe. Die Windows-Größe wird nicht zusätzlich vergrößert.
Quelle: #161.6 (T-155) · Stand: offen

17. Die Verbindung zur API trennen und im Menü **Aa Schrift** eine andere Größe wählen.
Expected: Die Größe gilt sofort und bis zum Abmelden; die App meldet, dass die Wahl nicht gespeichert werden konnte.
Quelle: #161.7 (T-155) · Stand: offen

18. Die Hilfe öffnen, in **Sehr groß** das Fenster verkleinern und vergrößern.
Expected: Die Hilfe bleibt vergrößert (Zoom 1,3), auch nach einem Stufenwechsel (1,0 / 1,15 / 1,3).
Quelle: #161.8 (T-155) · Stand: gesehen 30.11.2026 (Hilfe in Sehr groß bleibt nach Verkleinern auf das Mindestmaß und Maximieren vergrößert; der Stufenwechsel wirkt sofort; danach auf Normal zurückgestellt)

19. Bei offener Hilfe den Farbschalter links unten nacheinander auf **Hell**, **Dunkel** und **System** stellen; danach in **Hell** zum Kalender wechseln und die Hilfe über die Navigation neu öffnen.
Expected: Die Hilfe-Seite wechselt ohne Neuladen und ohne Flackern mit dem Schalter, auch nach dem Neuöffnen über die Navigation; vor dem Laden steht die Fläche in der gewählten Farbe (hell: Karte „Wird geladen …“, kein Schwarz). Das Panel „KI und Hilfe“ folgt dem Schalter.
Quelle: #161 (Nachprüfungen 30.11.2026 zu Hilfe und Farbschema) · Stand: gesehen 30.11.2026

20. Im **Verlauf** Strg+F drücken (mit frischem Seitenaufruf und bei offenem Panel).
Expected: Der Fokus geht ins Suchfeld des Verlaufs.
Quelle: #161 (Nachprüfung 30.11.2026, Punkt 6, Strg+F) · Stand: gesehen 30.11.2026 (Strg+F setzt den Fokus ins Suchfeld des Verlaufs, ein getipptes Zeichen landet im Feld, auch bei offenem Panel „KI und Hilfe“; der frühere Fehler zeigt sich nach dem Neustart der App nicht mehr)

## Einzelplatz (eigener lokaler Server der App)

21. Die linke Leiste von oben nach unten ansehen.
Expected: Die Reihenfolge ist Kalender, Kunden, Verlauf, Anfragen (nur mit Modul Terminannahme), Kassa, Geräte, Abgleich, Sicherung, Verwaltung, Hilfe, **Im Netz**; darunter, getrennt, das Farbschema („System“), „Schrift“, die Verbindungspille und das Konto. **Im Netz** steht nicht mehr zwischen **Sicherung** und **Verwaltung**. „Abgleich“, „Sicherung“, „Im Netz“ und das Ausblenden der Pille gibt es nur mit eigenem lokalem Server.
Quelle: #136.1 (T-106) · Stand: Sonderumgebung: Einzelplatz

22. **Verwaltung** › **Zahlen** öffnen.
Expected: **Berichte** ist der erste Reiter und gewählt. Das Kästchen **Mit anderen Spas vergleichen** fehlt; im Menü **Ausgabe** fehlt **Wochen- und Monatsbericht per Mail**. Unten links in der Leiste steht keine Pille **Online**.
Quelle: #144.4 (T-110) · Stand: Sonderumgebung: Einzelplatz

23. **Hilfe** öffnen und nach „Online-Buchung“, „Anfrage annehmen“, „Pausenraum“ und „Mein Tag aufs Handy holen“ suchen; danach nach „Abgleich“, „Sicherung“, „KI“ und „Kalender-Abos“.
Expected: Die Themen der ersten Suche fehlen in Liste und Suche (es erscheinen nur unscharfe Treffer anderer Themen); „Abgleich“, „Sicherung“, „KI“ und „Kalender-Abos“ erscheinen.
Quelle: #144.6 (T-110) · Stand: gesehen 30.11.2026

24. In der Hilfe das Thema „Team“ öffnen und den Satz mit „Person einladen“ suchen; bis zum Ende der Seite blättern.
Expected: „Person einladen“ steht als normaler Text da, ohne Link; unter „Verwandte Themen“ fehlt es. (Das Thema „Person im Team anlegen oder ändern“ enthält keinen Satz mit „Person einladen“; die Schritte heißen „Person hinzufügen“.)
Quelle: #144.6a (T-110) · Stand: offen

25. **Verwaltung** › **Betrieb** › **Kalender-Abos** öffnen und **Verwaltung** › **Team** › **Zugang anlegen** ansehen.
Expected: Die Kalender-Abos sind da (sie holen Feiertage aus dem Internet). Im Team heißt der Knopf **Zugang anlegen**, nicht „Person einladen“.
Quelle: #144.7 (T-110) · Stand: gesehen 30.11.2026

26. Die Seite zum Netz öffnen (heute **Netz** bzw. **Im Netz** in der Leiste), in einer App ohne feste Serveradresse.
Expected: „Mit Server verbinden“ und „Haupt-PC“ stehen dort wie bisher (Erwartung überholt?: mit der Umgebungsvariable `AISPA_API_URL` zeigt die Seite „Verbindung“ und „Verbindung lösen“ statt dessen).
Quelle: #122.6 (T-088) · Stand: Sonderumgebung: Einzelplatz

## Technische Prüfschritte

27. Eine Weile normal arbeiten (Kalender, Kassa, Kunden öffnen) und die App beenden; den Protokollordner `%LOCALAPPDATA%\AispaStudio\daten\protokolle` im Explorer ansehen (Einzelplatz-Betrieb).
Expected: Die Datei `app.log` gibt es nicht oder sie ist unverändert; im Normalbetrieb schreibt die App nichts hinein.
Quelle: #028.1 (T-052) · Stand: Sonderumgebung: Einzelplatz

28. Einen Fehler auslösen, den die App nicht abfängt (es gibt in der Oberfläche bewusst keinen Auslöser: z. B. mit einer Debug-Build-Änderung, die in einem Klick-Handler `throw new InvalidOperationException("Test")` wirft), den Knopf klicken.
Expected: Die App bleibt offen und bedienbar; in `app.log` steht ein Eintrag mit Zeit, „UI-Thread“ und „InvalidOperationException: Test“ samt Stapel.
Quelle: #028.2 (T-052) · Stand: Sonderumgebung: Einzelplatz

29. Im Einzelplatz-Betrieb den Kalender öffnen, das Fenster mit dem Kreuz schließen, im Task-Manager beobachten und beim Schließen noch einmal auf das Kreuz klicken, falls das Fenster noch da ist.
Expected: Das Fenster hängt nicht; es lässt sich bewegen und bleibt bedienbar oder verschwindet sofort. Der Prozess der App und die lokale API und Datenbank (`AispaStudio.Api`, `postgres`) laufen noch kurz und enden dann von selbst. Der zweite Klick bewirkt nichts Neues, es gibt keine zweite Beendigung und keinen Fehler.
Quelle: #029.1, #029.2 (T-053) · Stand: Sonderumgebung: Einzelplatz

30. Die App neu starten und anmelden.
Expected: Die Daten sind da; die Datenbank wurde geordnet gestoppt (kein Wiederherstellungshinweis von PostgreSQL in `protokolle\datenbank.log`).
Quelle: #029.3 (T-053) · Stand: Sonderumgebung: Einzelplatz

31. Im Task-Manager den Prozess der lokalen API (`AispaStudio.Api`) beenden, die App danach schließen.
Expected: Die App endet trotzdem, spätestens nach etwa 20 Sekunden, ohne eingefrorenes Fenster.
Quelle: #029.4 (T-053) · Stand: Sonderumgebung: Einzelplatz

32. In `src/AispaStudio.Api/appsettings.Development.json` `"DemoData": { "WeeksAhead": 1 }` eintragen, den AppHost starten (Visual Studio, Startprojekt `AispaStudio.AppHost`, Debug), an `postgres` im Aspire-Dashboard „Beispiel-Spa neu einspielen …“ ausführen und warten, bis die API bereit ist.
Expected: Der Kalender reicht nur rund eine Woche voraus.
Quelle: #123.1 (T-091) · Stand: offen

33. Den Eintrag aus Schritt 32 wieder entfernen und den AppHost neu starten.
Expected: Im Log der API steht „Beispieldaten veraltet (letzter Termin …): Datenbank aispadb neu angelegt“. Nach etwa einer halben Minute reicht der Kalender wieder vier Wochen voraus.
Quelle: #123.2 (T-091) · Stand: offen

34. Den AppHost ein zweites Mal neu starten.
Expected: Keine solche Logzeile; die Daten bleiben, wie sie sind.
Quelle: #123.3 (T-091) · Stand: offen

35. Die API des Einzelplatzes beenden (Prozess `AispaStudio.Api` im Task-Manager) und warten.
Expected: Oben erscheint das Banner „Keine Verbindung …“, obwohl die Pille fehlt.
Quelle: #144.5 (T-110) · Stand: Sonderumgebung: Einzelplatz

36. Die API anhalten (im Aspire-Dashboard den Dienst stoppen) und in der App **Verbindung prüfen** klicken.
Expected: Die Warnung beginnt mit „Keine Verbindung.“ und nennt keinen Server.
Quelle: #122.3 (T-088) · Stand: offen

## Gestrichen

Nichts gestrichen: alle 35 Schlüssel stehen in Schritten (die doppelte Schrittliste von #161 in der Eingabe gilt als Nachprüfungsnummerierung; die Schritte sind #161.1 bis #161.8).

Result: ☐
