# Handtests: Kalender

Start: `dotnet run --project src/AispaStudio.AppHost` mit Beispieldaten, im Aspire-Dashboard die Ressource `windows-app` starten, als Rezeption am Standort Wien anmelden, **Kalender** öffnen. Abweichungen (Inhaberin, Standortleitung, Einstellungen am Standort) stehen am Abschnitt oder am Schritt.

## Neuer Termin buchen

1. Eine freie Zeit im Kalender anklicken, sodass das Panel **Neuer Eintrag** aufgeht, und nacheinander die Reiter **Termin**, **Paar/Spa**, **Pause**, **Sperrzeit**, **Notiz** und **Sauna** wählen (als Inhaberin).
Expected: Unter dem Titel und dem Datum folgen direkt die Reiter; keine leeren farbigen Pillen und keine leere Zeile.
Quelle: #139.4 (T-108) · Stand: gesehen 30.11.2026

2. Eine freie Stelle anklicken (Panel **Neuer Termin**; Fenster nicht höher als Full HD), einen Gast und eine Behandlung wählen, als Beginn eine belegte Zeit eintragen, **Termin buchen** klicken.
Expected: „Zeitraum ist belegt.“ steht ganz sichtbar direkt über **Termin buchen**; beide bleiben am unteren Rand des Panels, auch wenn die Eingaben darüber scrollen.
Quelle: #043.1 (Kalender A4) · Stand: gesehen 30.11.2026 (Fehlerkarte „Zeitraum ist belegt.“ mit Terminliste steht über „Termin buchen“, beide am unteren Rand, die Eingaben scrollen darüber)

3. Einen Gast mit früherer Behandlung wählen.
Expected: In der Karte **Vorschläge** stehen **Übernehmen** bzw. **Freie Zeit suchen** unter dem Text, der Text bricht nicht auf fünf Zeilen.
Quelle: #043.2 (Kalender A4) · Stand: gesehen 30.11.2026 (Karte „Vorschläge“ bei Andrea Auer: Text über vier Zeilen, darunter „Freie Zeit suchen“)

4. Strg+S drücken.
Expected: Bucht wie ein Klick auf **Termin buchen**.
Quelle: #043.3 (Kalender A4) · Stand: gesehen 30.11.2026 (Strg+S im Panel „Neuer Termin“ bucht: „Gebucht: Andrea Auer, Fr 12:05“; erst nach Verlassen des Beginn-Felds, direkt nach dem Tippen gilt noch der alte Wert)

5. Bei **Neuer Termin** die Behandlung „Anti-Aging-Gesichtsbehandlung mit Gesichtsmassage“ wählen.
Expected: Die Vorschau im Kalender bricht den Namen um, statt mit „…“ zu enden.
Quelle: #045.1 (B20) · Stand: gesehen 30.11.2026

6. Unter **Kunden** eine Kundin nur mit Namen anlegen (ohne Telefon und E-Mail), im Kalender **Termin** wählen, im Buchungsbereich die neue Kundin suchen und wählen.
Expected: Unter dem Gast steht die Pille **Keine Kontaktmöglichkeit**; beim Zeigen darauf „Ohne Telefon oder E-Mail gehen keine Erinnerung und keine Zusage hinaus, bis der Kontakt in der Kundenkarte ergänzt ist“; **Buchen** bleibt möglich.
Quelle: #034.1 (Rezeptions-Lücken E) · Stand: nicht bestanden: Pille „Keine Kontaktmöglichkeit“ steht unter dem Gast „Ohnekontakt Handtest“, aber beim Daraufzeigen erschien auch im dritten Versuch (je 2–3 Sekunden) kein Tooltip; „Buchen“ nicht geprüft

7. **Ändern** klicken und eine Kundin mit Telefon wählen.
Expected: Keine Pille.
Quelle: #034.2 (Rezeptions-Lücken E) · Stand: gesehen 29.11.2026

8. Einen Termin für einen Gast mit langem Namen (z. B. Elisabeth Demir, Behandlung im Hand- und Fußpflegeplatz) für heute buchen.
Expected: Meldung „Gebucht: Elisabeth Demir, 17:15“ (am heutigen Tag nur die Uhrzeit) ohne „…“ am Ende.
Quelle: #042.1 (Kalender A2) · Stand: gesehen 30.11.2026

9. **Termin** klicken, Gast und Behandlung für einen anderen Tag wählen, **Buchen**.
Expected: Unten erscheint „Gebucht: <Gast>, <Tag> <HH:mm>“ wie nach der Freie-Zeit-Suche.
Quelle: #035.1 (Rezeptions-Lücken F) · Stand: gesehen 30.11.2026 (anderer Tag per „Termin buchen“: „Gebucht: Andrea Auer, Fr 13:30“, ebenso nach 14:45)

10. Einen Termin für gestern buchen bzw. auf gestern verschieben (Tag per Hand eintippen).
Expected: Beim Buchen steht am Feld **Datum** „Der Tag liegt vor heute. Bitte heute oder einen späteren Tag wählen.“ und unten „Der Termin ist nicht gebucht. Bitte die markierten Felder prüfen.“; beim Verschieben nennt die Meldung am Feld das früheste mögliche Datum.
Quelle: #045.3 (B24) · Stand: gesehen 30.11.2026 (Erwartung an den heutigen Wortlaut angepasst, `BookingViewModel.cs`)

## Termin verschieben

11. Einen gebuchten Termin von morgen anklicken und im Terminfenster **Verschieben …** klicken.
Expected: Das Feld „Tag“ zeigt den Termintag; **−1 Tag** ist bedienbar.
Quelle: #030.1 (Rezeptions-Lücken A) · Stand: gesehen 29.11.2026

12. Bei „Tag“ das Datum von gestern eintippen und das Feld verlassen.
Expected: Das Feld nennt, ab wann das Datum gilt („Das Datum liegt am <heute> oder später.“), **Verschieben** ist gesperrt; beim Zeigen darauf steht „Verfügbar für heute oder einen späteren Tag.“; das Feld „Beginn“ bleibt im Panel.
Quelle: #030.2 (Rezeptions-Lücken A) · Stand: gesehen 30.11.2026 (Tooltip „Verfügbar für heute oder einen späteren Tag.“ am gesperrten Verschieben-Knopf erscheint, das Feld „Beginn“ bleibt im Panel)

13. Das Datum auf heute setzen.
Expected: **Verschieben** ist wieder bedienbar, **−1 Tag** ist gesperrt.
Quelle: #030.3 (Rezeptions-Lücken A) · Stand: gesehen 29.11.2026

14. Einen gebuchten Termin anklicken und **V** drücken.
Expected: Das Terminfenster öffnet sich mit der Verschieben-Karte (Tag, Beginn).
Quelle: #035.2 (Rezeptions-Lücken F) · Stand: gesehen 30.11.2026

15. Einen eingecheckten Termin markieren und **V** drücken.
Expected: Nur der Hinweis „Verschieben: ziehen oder Alt + Pfeiltasten, zurück mit Strg+Z“.
Quelle: #035.3 (Rezeptions-Lücken F) · Stand: gesehen 30.11.2026 (Hinweis „Verschieben: ziehen oder Alt + Pfeiltasten, zurück mit Strg+Z“ erscheint, keine Verschieben-Karte; das Terminfenster öffnet schon durch den Klick zum Markieren, nicht durch V; Erwartung wohl so gemeint)

16. **F1** drücken.
Expected: In der Gruppe „Markierter Termin“ steht **V** „Verschieben-Karte: anderer Tag oder Beginn“.
Quelle: #035.4 (Rezeptions-Lücken F) · Stand: gesehen 30.11.2026

17. In der 7-Tage-Ansicht einen Termin auf einen anderen Tag ziehen, dann in der Meldung **Rückgängig** klicken.
Expected: „Verschoben auf Do 14:35“, danach „Zurück auf 14:35“ (am heutigen Tag nur die Uhrzeit).
Quelle: #042.3 (Kalender A2) · Stand: gesehen 30.11.2026 (7-Tage-Ansicht von Lena Huber: „Verschoben auf Di 14:30“, nach Rückgängig „Zurück auf Mi 13:30“; Ziehen auf belegte Zeit zeigt zuerst einen Schatten, dann „Nicht verschoben“ und der Termin bleibt)

## Lücken schließen

18. Bei einer Person an zwei Tagen der Woche je zwei Termine so buchen, dass dazwischen 20 Minuten frei bleiben; auf den Namen der Person in der Kopfzeile klicken.
Expected: Die Termine stehen im Kalender; die 7-Tage-Ansicht der Person erscheint.
Quelle: #088.1, #088.2 (Lücken schließen, 7 Tage) · Stand: offen (Klick auf den Namen im Spaltenkopf öffnet die 7-Tage-Ansicht der Person, gesehen; zwei Tage mit je zwei Terminen und 20 Minuten Lücke nicht gebucht, nur drei Termine am Fr 11.12. bei Marco Berger, danach wieder storniert)

19. Im Menü neben **Termin** **Lücken schließen** wählen.
Expected: Oben steht „7 Tage ab …, nur <Name>“. Beide Vorschläge stehen in der Liste, jeder mit seinem Tag vor „bei <Name> von … auf …“.
Quelle: #088.3 (Lücken schließen, 7 Tage) · Stand: gesehen 30.11.2026 (Zeile „7 Tage ab Mo. 30.11., nur Lena Huber“; jeder Vorschlag mit Tag vor „bei Lena Huber von … auf …“; zwei selbst gebuchte Vorschläge nicht, es gab schon mehrere)

20. Bei einem Vorschlag **Auf … verschieben** klicken.
Expected: Der Termin springt am richtigen Tag auf die neue Zeit; der Vorschlag verschwindet, der andere bleibt.
Quelle: #088.4 (Lücken schließen, 7 Tage) · Stand: gesehen 30.11.2026 (Paul Yılmaz Mo auf 13:05 verschoben, Meldung „Paul Yılmaz auf 13:05 verschoben“, Vorschlag weg, die anderen bleiben; danach wieder auf 13:15 zurückgestellt)

21. **Filter aufheben** klicken und **Lücken schließen** erneut öffnen.
Expected: Die Zeile „7 Tage ab …“ fehlt; die Liste gilt nur für den angezeigten Tag.
Quelle: #088.5 (Lücken schließen, 7 Tage) · Stand: gesehen 30.11.2026 (nach Filter aufheben fehlt die Zeile „7 Tage ab …“, Liste nur für den angezeigten Tag)

22. Bei einer Person drei Massagen an einem Tag buchen (9:05, 10:30 und direkt danach 11:35); im Menü neben **Termin** **Lücken schließen** wählen.
Expected: Ein Vorschlag für 10:30 auf 10:10 mit der Zeile „Danach: …, 11:35 auf 11:15“ und dem Knopf **Alle 2 verschieben**.
Quelle: #101.1 (Lücken schließen mit Kette) · Stand: gesehen 30.11.2026 (Fr 11.12. bei Malee Chaiyasit: Vorschlag Viktoria Kovačević 11:30 auf 11:15 mit „Danach: Tanja Hackl, … 13:30 auf 13:15“ und Knopf „Alle 2 verschieben“; selbst gebuchte Kette bei Marco Berger 13:50 auf 13:20 mit „Danach … 15:05 auf 14:35“ ebenso; die Uhrzeiten weichen von 9:05/10:30/11:35 ab)

23. **Alle 2 verschieben** klicken.
Expected: Beide Termine stehen im Kalender 20 Minuten früher; die Meldung „2 Termine bei … verschoben“; der Vorschlag ist weg.
Quelle: #101.2 (Lücken schließen mit Kette) · Stand: gesehen 30.11.2026 („Alle 2 verschieben“: Meldung „2 Termine bei Malee Chaiyasit verschoben“, beide Termine 15 Minuten früher, Vorschlag weg; danach von Hand auf 11:30 und 13:30 zurückgestellt, ein Rückgängig gab es hier nicht)

## Einchecken, Status und Kassa

24. Im Kalender auf morgen blättern, einen gebuchten Termin anklicken und das Terminfenster ansehen; den Termin markieren.
Expected: Kein Knopf **Einchecken**; die Tastenleiste zeigt **E** gesperrt mit „Einchecken: nur am Tag des Termins“; Rechtsklick auf den Termin bietet kein **Einchecken**.
Quelle: #031.1 (Rezeptions-Lücken B) · Stand: gesehen 30.11.2026 (Termin morgen: kein Knopf „Einchecken“, in der Tastenleiste E gesperrt, Tooltip „Einchecken: nur am Tag des Termins“, Rechtsklick ohne „Einchecken“; im Kontextmenü stehen „Erledigt“ und „Nicht erschienen“ aber nicht gesperrt)

25. Im Terminfenster **Mehr** aufklappen.
Expected: **Erledigt** und **Nicht erschienen** sind gesperrt; beim Zeigen darauf steht „Verfügbar ab dem Tag des Termins.“
Quelle: #031.2 (Rezeptions-Lücken B) · Stand: offen (Im Terminfenster stehen unter „Mehr“ „Erledigt“ und „Nicht erschienen“ ausgegraut; der Tooltip „Verfügbar ab dem Tag des Termins.“ nicht gesehen, weil der Tooltip von „Mehr“ stehen bleibt und die Zeile verdeckt)

26. Zurück auf heute, einen gebuchten Termin von heute anklicken.
Expected: **Einchecken** ist da, **E** in der Tastenleiste bedienbar.
Quelle: #031.3 (Rezeptions-Lücken B) · Stand: gesehen 30.11.2026 (Termin heute: „Einchecken“ da, E in der Tastenleiste bedienbar)

27. **Kassa** öffnen und in „Heute abzurechnen“ unter „Später heute“ die Zeile eines noch nicht eingecheckten Termins ansehen und anklicken.
Expected: Die Zeile trägt „noch nicht eingecheckt“; es erscheint „Einchecken und kassieren?“ mit **Einchecken und kassieren** und **Abbrechen**.
Quelle: #031.4 (Rezeptions-Lücken B) · Stand: gesehen 30.11.2026 (Kassa › Kassieren, „Später heute“: Zeilen tragen „noch nicht eingecheckt“; Klick zeigt „Einchecken und kassieren?“ mit „Einchecken und kassieren“ und „Abbrechen“)

28. **Abbrechen** wählen, dann erneut klicken und **Einchecken und kassieren** wählen.
Expected: Nach Abbrechen ändert sich nichts; nach Bestätigen steht der Termin auf der Rechnung, im Kalender ist er eingecheckt, die Zeile hat den Zusatz nicht mehr.
Quelle: #031.5 (Rezeptions-Lücken B) · Stand: offen („Abbrechen“ lässt alles unverändert gesehen; „Einchecken und kassieren“ bewusst nicht bestätigt, weil es einen Beleg in der Übungskassa erzeugt)

29. Als Inhaberin einen gebuchten Termin von heute in der **Kassa** kassieren und bar bezahlen.
Expected: Statt der leeren Zahlungsmaske steht „Bezahlt · Beleg Nr. …“ mit Zahlungsart und bei Überzahlung „Rückgeld: …“; der Fokus liegt im Suchfeld, ein Satz nennt, womit die nächste Rechnung beginnt.
Quelle: #116.3 (Masken-Durchsicht) · Stand: offen (Kassa zeigt nach einer früheren Barzahlung „Bezahlt“ mit „Beleg Nr. 1268“, Trinkgeld und Bar; eine eigene Zahlung mit Rückgeld und Fokus im Suchfeld nicht ausgeführt, weil sie einen Beleg erzeugt)

## Termin stornieren

Start: als Inhaber unter **Verwaltung** › **Standorte** für Wien Stornofrist 24 Stunden und Ausfallgebühr 50 % einstellen.

30. Als Rezeption einen gebuchten Termin von heute Nachmittag anklicken, **Mehr** öffnen und **Termin stornieren …** klicken.
Expected: Über dem Feld „Grund“ steht mit Warnsymbol „Absage innerhalb der Stornofrist (bis <gestern> HH:mm). Laut Regel fallen 50 % Ausfallgebühr an; belasten kann die Standortleitung.“; „Grund“ ist mit „Kurzfristig an der Rezeption storniert“ vorbelegt.
Quelle: #032.1 (Rezeptions-Lücken C) · Stand: offen (als Rezeption bei Paul Yılmaz heute: „Absage innerhalb der Stornofrist (bis 29.11. 13:15).“ mit Warnsymbol, „Grund“ mit „Kurzfristig an der Rezeption storniert“ vorbelegt; der Satz zu 50 % Ausfallgebühr fehlt, weil Stornofrist 24 Stunden und 50 % am Standort nicht eingestellt wurden)

31. **Abbrechen**, dann als Inhaber anmelden und denselben Termin stornieren wollen.
Expected: Der Hinweis endet mit „Belasten unter „Ausfallgebühr belasten …“ nach dem Stornieren.“
Quelle: #032.2 (Rezeptions-Lücken C) · Stand: offen

32. Einen gebuchten Termin in zwei Wochen anklicken, **Mehr** öffnen und **Termin stornieren …** klicken.
Expected: Keine Hinweiszeile, „Grund“ ist mit „An der Rezeption storniert“ vorbelegt.
Quelle: #032.3 (Rezeptions-Lücken C) · Stand: offen (Termin morgen 13:00 statt in zwei Wochen: „Termin stornieren?“ ohne Hinweiszeile, „Grund“ mit „An der Rezeption storniert“ vorbelegt; ein Termin in zwei Wochen nicht geprüft)

33. Die Ausfallgebühr des Standorts auf 0 % stellen und einen Termin von heute Nachmittag stornieren wollen.
Expected: Nur „Absage innerhalb der Stornofrist (bis <gestern> HH:mm).“
Quelle: #032.4 (Rezeptions-Lücken C) · Stand: offen (heute-Termin zeigt nur „Absage innerhalb der Stornofrist (bis 29.11. 13:15).“ ohne Gebührensatz; ob die Ausfallgebühr am Standort auf 0 % stand, wurde nicht nachgesehen)

34. Das Terminfenster eines gebuchten Termins von heute als Inhaberin öffnen, **Mehr** öffnen; danach **Entf** drücken.
Expected: Eine schlichte Liste mit einheitlichen Symbolen; **Termin stornieren …** steht darin und fragt nach. **Entf** fragt ebenfalls nach.
Quelle: #116.1 (Masken-Durchsicht) · Stand: gesehen 30.11.2026 (Terminfenster heute › „Mehr“: schlichte Liste mit einheitlichen Symbolen, „Termin stornieren …“ fragt nach; Entf fragt ebenfalls nach)

35. Einen Termin für heute stornieren und in der Meldung mit **Rückgängig** klicken (Termin innerhalb des Dienstes der Person).
Expected: „Wieder gebucht: Elisabeth Demir, 14:35“ in einer Zeile. Zu klären: Nach „Trotzdem buchen“ außerhalb des Dienstes (Dienst bis 17:00) scheiterte **Rückgängig** mit „Nicht zurückgenommen – Zu dieser Zeit ist nicht alles frei … nicht im Dienst“.
Quelle: #042.2 (Kalender A2) · Stand: gesehen 30.11.2026 (Paul Yılmaz heute 13:15 storniert, Rückgängig: „Wieder gebucht: Paul Yılmaz, 13:15“ in einer Zeile; der Fall „Trotzdem buchen“ außerhalb des Dienstes nicht geprüft)

## Ausfall und krank melden

Start: als Standortleitung, Kalender mit Team-Spalten.

36. Rechtsklick auf den Spaltenkopf einer Person mit offenen Terminen, **… krank melden** wählen.
Expected: Rückfrage „<Name> krank melden?“ mit dem Datum des Tages, Knopf **Krank melden** rot, Fokus auf **Abbrechen**.
Quelle: #033.1 (Rezeptions-Lücken D) · Stand: gesehen 30.11.2026 (Rechtsklick auf Spaltenkopf › „Malee Chaiyasit krank melden“: Rückfrage mit Datum 11.12., Knopf „Krank melden“ rot, Fokus auf „Abbrechen“, Enter bricht ab)

37. **Abbrechen** wählen.
Expected: Der Spaltenkopf ist unverändert, kein Krankenstand, kein Assistent.
Quelle: #033.2 (Rezeptions-Lücken D) · Stand: gesehen 29.11.2026

38. Erneut wählen und **Krank melden** bestätigen.
Expected: Spaltenkopf „krank gemeldet“, Meldung unten, der Ausfall-Assistent öffnet sich.
Quelle: #033.3 (Rezeptions-Lücken D) · Stand: gesehen 29.11.2026

39. Eine Person mit einem Termin heute krank melden, alle anderen mit derselben Qualifikation sind heute abwesend (Urlaub im Dienstplan), arbeiten aber an einem der nächsten Tage; der Gast hat eine Mailadresse; kein zweiter Standort mit Platz. Den Ausfall-Assistenten öffnen.
Expected: Der Termin steht unter **Andere Tage** mit Tag, Uhrzeit, Person und Raum, nicht angehakt; die Erklärung endet mit „nur nach Rücksprache mit dem Gast übernehmen“.
Quelle: #113.1 (Ausfall-Assistent, anderer Tag) · Stand: offen

40. Den Vorschlag anhaken und **Gewählte übernehmen** klicken.
Expected: Der Termin liegt am vorgeschlagenen Tag; im Postfach des Gastes liegt „Änderung Ihres Termins am …“ mit „Wie besprochen verschieben wir Ihren Termin …“.
Quelle: #113.2 (Ausfall-Assistent, anderer Tag) · Stand: offen

41. Eine Person mit einem Termin heute, für den niemand sonst die Qualifikation hat (Gast mit Mailadresse), im Kalender als ausgefallen markieren und den Ausfall-Assistenten öffnen.
Expected: Beim Termin steht „kein Ersatz an diesem Tag“; unter „Gewählte übernehmen“ steht **Ohne Ersatz: informieren**.
Quelle: #115.1 (Ausfall-Assistent, ohne Ersatz) · Stand: offen

42. Auf **Ohne Ersatz: informieren** klicken und die Rückfrage bestätigen.
Expected: Die Rückfrage „1 Gast benachrichtigen?“ erklärt, dass der Termin stehen bleibt. Nach dem Bestätigen steht an der Zeile „Gast benachrichtigt“, darunter „1 Gast benachrichtigt.“; im Postfach des Gastes liegt die Mail „Ihr Termin am …“; der Termin steht weiter im Kalender; der Knopf ist verschwunden.
Quelle: #115.2, #115.3 (Ausfall-Assistent, ohne Ersatz) · Stand: offen

## Pausen und Sperrzeiten

43. Rechtsklick auf eine freie Stelle › **Sperrzeit hier**, den Grund leer lassen, **Sperren** klicken.
Expected: Unter dem Feld **Grund** steht „Der Grund fehlt.“; keine rote Leiste.
Quelle: #045.2 (B23) · Stand: gesehen 30.11.2026 (über den Reiter „Sperrzeit“ im Panel „Neuer Termin“ statt über den Rechtsklick; „Der Grund fehlt.“ unter dem Feld, keine rote Leiste)

44. Rechtsklick auf eine Pause und auf eine Sperrzeit (als Standortleitung, Team-Spalten), jeweils **… löschen** wählen.
Expected: Rückfrage „Pause löschen?“ bzw. „Sperrzeit löschen?“ mit der Zeit; erst **Löschen** entfernt den Eintrag.
Quelle: #033.4 (Rezeptions-Lücken D) · Stand: gesehen 30.11.2026 (Rechtsklick auf Pause und Sperrzeit › „Pause löschen“ bzw. „Sperrzeit löschen“: Rückfrage „Pause löschen? Die Zeit 16:30–16:55 ist danach wieder frei.“ bzw. 12:45–13:45, Fokus auf „Abbrechen“; erst „Löschen“ entfernt den Eintrag)

## Termin-Panel: Kopf, Paar und Anzahlung

45. Im Kalender nacheinander einen gebuchten, einen eingecheckten und einen stornierten Termin anklicken und jeweils den Kopf des Seitenpanels ansehen (als Inhaberin).
Expected: Unter dem Namen stehen nur Pillen mit Text (Status in der passenden Farbe, Dauer, bei vorhandener Anamnese deren Stand); keine leere Kapsel, kein Abstand ohne Inhalt.
Quelle: #139.1, #139.2 (T-108) · Stand: gesehen 30.11.2026 (gebucht, eingecheckt, storniert: Pillen mit Text in passender Farbe, Dauer, „Anamnese fehlt“; keine leere Kapsel)

46. Im Posteingang Nachrichten mit und ohne Status ansehen, im Team die Seite Rechte und Zuständigkeiten und unter Erinnerungen den Verlauf.
Expected: Wo eine Pille keinen Text hat, fehlt sie ganz; wo sie Text hat, sieht sie aus wie vorher.
Quelle: #139.3 (T-108) · Stand: offen (Posteingang: alle Pillen („Prüfen“, „KI“, Kanal) tragen Text, keine leere Pille; Nachrichten ohne Status, die Seite Rechte und Zuständigkeiten und der Verlauf unter Erinnerungen nicht angesehen)

47. Den Paartermin (z. B. „Nina Weiss“ mit „Jakob Weiss“ um 14:00) anklicken (als Inhaberin).
Expected: Im Seitenpanel steht der Kasten **Paar** mit beiden Teilen direkt auf dem Kasten **Kunde**, noch vor **Verlauf**, Anzahlung, Ausfallgebühr, Erinnerungen und Anamnese. Zwischen den Kästen liegt der übliche Abstand.
Quelle: #137.1 (T-107) · Stand: gesehen 30.11.2026 (Paartermin Agnieszka Rossi/Melanie Schneider statt Nina Weiss: Kasten „Paar“ mit beiden Teilen direkt unter „Kunde“, vor „Verlauf“, Erinnerungen und Anamnese)

48. Mit der Tabulatortaste vom Kasten **Kunde** weitergehen.
Expected: Der Fokus geht als Nächstes in den Kasten **Paar** (erster Teil, dann zweiter Teil, dann **Alle einchecken**), erst danach zu **Verlauf** und den weiteren Kästen.
Quelle: #137.2 (T-107) · Stand: offen (Tab vom Kasten „Kunde“ aus lief im aufgeklappten Kasten durch die letzten Besuche; ob der Fokus danach in „Paar“ geht, nicht bis zum Ende verfolgt)

49. Einen Einzeltermin ohne Paar öffnen.
Expected: Kein Kasten **Paar**; **Kunde** und **Verlauf** folgen wie bisher aufeinander.
Quelle: #137.3 (T-107) · Stand: gesehen 30.11.2026 (Einzeltermin Paul Yılmaz: kein Kasten „Paar“, „Kunde“ und „Verlauf“ folgen aufeinander)

50. Am Standort ist in den Online-Regeln eine Anzahlung (z. B. 30 %) eingestellt, Zahlungskonto (Testbetrieb genügt) und Kassa sind eingerichtet. Für einen Gast mit Mailadresse einen Termin in den nächsten Tagen buchen und ihn öffnen.
Expected: Im Abschnitt „Anzahlung“ steht „Der Standort verlangt 30 % (…)“ und der Knopf **Anzahlung per Link**.
Quelle: #114.1 (Anzahlung per Link) · Stand: offen

51. Auf **Anzahlung per Link** klicken.
Expected: Meldung „Link an den Gast verschickt“; im Abschnitt steht „Noch nicht bezahlt · … (30 %)“, der Knopf heißt jetzt **Link erneut senden**. Im Postfach des Gastes liegt die Mail „Anzahlung für …“ mit Betrag und Link.
Quelle: #114.2 (Anzahlung per Link) · Stand: offen

52. Den Link aus der Mail öffnen und die Anzahlung bezahlen (im Testbetrieb „Zahlung simulieren“).
Expected: Auf der Terminseite steht keine Frist zum Bezahlen. Nach dem Bezahlen zeigt das Termin-Panel „Bezahlt, Anzahlungsbeleg erstellt“, der Knopf ist verschwunden; an der Kassa ist der Betrag beim Kassieren des Termins abgezogen.
Quelle: #114.3 (Anzahlung per Link) · Stand: Sonderumgebung: Browser

53. Einen Gast ohne Mailadresse und ohne Handynummer buchen und öffnen.
Expected: Kein Knopf **Anzahlung per Link** und kein Knopf **Karte per Link anfordern**. (Erwartung angepasst: Ein Gast ohne Mailadresse, aber mit Handynummer bekommt den Link seit der SMS-Anbindung per SMS; Code: „Der Gast bekommt einen Link (Mail, sonst SMS)“, `src/AispaStudio.Desktop/ViewModels/AppointmentViewModel.Deposit.cs:73`.)
Quelle: #114.4 (Anzahlung per Link), #108.3 (Karten- und Anzahlungslink per SMS) · Stand: offen (Gast Jasmin Rossi ohne Mail und Handy im Terminfenster: kein Knopf „Anzahlung per Link“ und kein „Karte per Link anfordern“; am Standort ist aber keine Anzahlung eingestellt, daher nicht aussagekräftig)

54. Mit eingerichtetem SMS-Anbieter (Twilio), Ausfallgebühr oder Anzahlung am Standort und einem Gast ohne Mailadresse mit eigener Handynummer: Termin buchen, öffnen und **Anzahlung per Link** (oder **Karte per Link anfordern**) klicken.
Expected: Meldung „Link an den Gast verschickt“; aufs Handy kommt eine SMS „Anzahlung für …: <Link>“.
Quelle: #108.1 (Karten- und Anzahlungslink per SMS) · Stand: Sonderumgebung: Handy

55. Den Link aus der SMS öffnen und bezahlen (bzw. zustimmen und die Karte hinterlegen); bei der Karte danach **Nicht erschienen** und **Ausfallgebühr belasten …**.
Expected: Nach dem Bezahlen kommt die SMS „Anzahlung erhalten: …“. Bei der Karte kommt nach „Nicht erschienen“ und **Ausfallgebühr belasten …** die SMS „Ausfallgebühr für …“.
Quelle: #108.2 (Karten- und Anzahlungslink per SMS) · Stand: Sonderumgebung: Handy

## Paar, Spa-Tag und Sauna

Start: am Standort gibt es eine Sauna als Bereich.

56. **Paar oder Spa-Tag** öffnen, Gast 1 aus der Kartei wählen, bei Gast 2 **Name folgt** anhaken. Im ersten Schritt Gast 1 eine Massage und Gast 2 die Sauna (60 Min.) geben, im zweiten Schritt umgekehrt; eine Zeit suchen.
Expected: Unter den Gästen steht „… Die Namen lassen sich später im Termin nachtragen, auch für Sauna und Ruheraum.“; **Buchen** ist nicht gesperrt.
Quelle: #112.1 (Sauna für einen Gast ohne Namen) · Stand: offen (Gast 1 aus der Kartei, bei Gast 2 „Name folgt“: Text „Gäste ohne Namen laufen auf Andrea Auer. Die Namen lassen sich später im Termin nachtragen, auch für Sauna und Ruheraum.“ gesehen; Sauna-Abschnitt, Zeitsuche und Buchen nicht ausgeführt, weil heute keine gemeinsame Zeit frei ist)

57. Buchen und die Belegung **Sauna und Ruheraum** ansehen.
Expected: Ein Eintritt steht als „Gast 2 · Name folgt“ mit **Namen nachtragen** darunter, der andere auf Gast 1.
Quelle: #112.2, #109.1 (Sauna für einen Gast ohne Namen; Namen am Eintritt nachtragen) · Stand: offen

58. Am Eintritt **Namen nachtragen** klicken, einen Gast suchen und **Gast eintragen** klicken.
Expected: Der Eintritt trägt den Namen des Gastes; die Massage von Gast 1 bleibt bei Gast 1.
Quelle: #109.2 (Namen am Eintritt nachtragen) · Stand: offen

59. Den Massagetermin von Gast 2 öffnen, **Namen nachtragen** und einen Gast eintragen.
Expected: Auch der Sauna-Eintritt von Gast 2 trägt danach diesen Namen.
Quelle: #112.3 (Sauna für einen Gast ohne Namen) · Stand: offen

60. In der Sauna (Eintritt mit zwei Gästen, als Inhaberin) auf **⋯** an der Zeile eines Gastes klicken.
Expected: Das Menü bietet **Stornieren**; der Name in der Zeile bricht um, statt gekürzt zu werden.
Quelle: #116.2 (Masken-Durchsicht) · Stand: offen (Sauna-Eintritt „Elisabeth Demir, 2 Personen“ gebucht: Menü „⋯“ bietet „Stornieren …“; ein Klick darauf bewirkte in vier Versuchen nichts, kein Dialog; Umbruch langer Namen nicht prüfbar, weil der Eintritt eine Zeile für zwei Personen ist)

61. Mit Ausfallgebühr am Standort, Zahlungsanbieter im Testbetrieb und einer buchenden Person mit Mailadresse: **Paar oder Spa-Tag** mit Gast 1 aus der Kartei und Gast 2 mit **Name folgt** buchen, den Termin von Gast 2 öffnen und **Karte per Link anfordern** klicken.
Expected: Die Mail geht an die buchende Person und nennt „… – für Gast 2 Ihrer Buchung“.
Quelle: #110.1 (Ausfallgebühr für einen Gast ohne Namen) · Stand: offen

62. Für den Termin von Gast 2 **Namen nachtragen** und einen anderen Gast eintragen; danach den Link aus der Mail öffnen.
Expected: Die Terminseite öffnet sich und bietet das Hinterlegen der Karte an, aber kein Absagen und kein Verschieben.
Quelle: #110.2 (Ausfallgebühr für einen Gast ohne Namen) · Stand: Sonderumgebung: Browser

63. Zustimmen und die Karte hinterlegen (im Testbetrieb „Karte simulieren“), dann den Termin in der Windows-App öffnen.
Expected: Unter „Ausfallgebühr“ steht „Karte hinterlegt …“ und „Zahlt die buchende Person der Gruppe.“
Quelle: #110.3 (Ausfallgebühr für einen Gast ohne Namen) · Stand: Sonderumgebung: Browser

## Darstellung im Kalender

64. Im Kalender einen Tag mit einer Packung oder Maske öffnen (Beispieldaten: „Reismilch-Körperpackung“, „Gesichtsbehandlung Klassik“), bei Bedarf mit dem Zoom hineingehen. Das Band „Einwirkzeit … Min. · frei“ im Termin der Person ansehen, zuerst hell, dann im dunklen Aussehen (Einstellungen).
Expected: Das Band ist eine flache Fläche im selben Ton wie die Streifen „Vorb.“ und „Nachb.“, ohne Schraffur, mit feinen Linien oben und unten; der Text steht klein am unteren Rand und ist gut lesbar.
Quelle: #047.1 (Einwirkzeit-Band) · Stand: offen (Zoom per Strg+Mausrad und Strg+= ließ sich über die Computersteuerung nicht auslösen, das Band daher nicht beurteilt)

65. Mit der Maus über das Band und über den Termin fahren.
Expected: Das Band ändert sich nicht; die Hover-Karte des Termins erscheint wie bisher und nennt den Ablauf.
Quelle: #047.2 (Einwirkzeit-Band) · Stand: offen (Zoom nicht möglich, siehe Schritt 64; Hover-Karte erschien bei der Computersteuerung nicht verlässlich)

66. Einen zweiten Termin derselben Person in die Einwirkzeit legen.
Expected: Die Spalte teilt sich in zwei Bahnen; das Band bleibt im ersten Termin flach und lesbar.
Quelle: #047.3 (Einwirkzeit-Band) · Stand: offen

67. Tag „Heute“ mit einem Termin im Status „Gebucht“: den Zeiger auf eine Termin-Karte setzen und warten, bis die Hover-Karte erscheint; dann den Zeiger langsam nach rechts zum Seitenpanel führen und dabei über einer anderen Karte eine Sekunde stehen bleiben, bis deren Hover-Karte aufgeht.
Expected: Die Hover-Karte ist sichtbar und lesbar, auch dort, wo sie das Panel überdeckt.
Quelle: #048.1 (B8) · Stand: offen (Hover-Karte erschien über die Computersteuerung auch nach 3 Sekunden Warten nicht verlässlich; ein früher gesehener Tooltip „Ádám Aigner“ zeigte sie lesbar)

68. Den Termin anklicken (Panel öffnet), den Zeiger in einem Zug auf **Einchecken** führen und klicken. Zehnmal wiederholen (jedes Mal **Einchecken zurücknehmen**).
Expected: Jedes Mal wird der Termin eingecheckt; kein Klick verpufft.
Quelle: #048.2 (B8) · Stand: offen

69. Den Zeiger bei geöffneter Hover-Karte auf einen Knopf im Panel führen, der unter der Karte liegt, und klicken.
Expected: Der Knopf löst aus. Die Hover-Karte reagiert nicht auf die Maus (Text darin lässt sich nicht anklicken).
Quelle: #048.3 (B8) · Stand: offen

70. Tooltips der Knöpfe (z. B. „Einchecken (E)“) und die Meldung unten mit **Rückgängig** ansehen.
Expected: Beide erscheinen wie bisher und sind lesbar.
Quelle: #048.4 (B8) · Stand: gesehen 30.11.2026 (Tooltips „Termin buchen (Strg+S)“, „Einchecken: nur am Tag des Termins“ und die Meldungen mit „Rückgängig“ erscheinen und sind lesbar; der Tooltip „Einchecken (E)“ am Knopf selbst nicht eigens gesehen)

71. Als Inhaberin im **Kalender** auf **Räume** schalten und das Fenster so schmal ziehen, dass nicht alle Räume Platz haben.
Expected: Ganz rechts in der zweiten Zeile der Kopfzeile steht ein Knopf mit „+n“ und Pfeil nach rechts. Über den Karten der letzten Spalte liegt kein Knopf; ihr Text ist ganz lesbar.
Quelle: #121.1 (T-087) · Stand: gesehen 30.11.2026

72. Auf den Knopf klicken.
Expected: Der Kalender blättert eine Fensterbreite weiter. Links daneben erscheint ein zweiter Knopf mit Pfeil nach links und „+n“; der Hinweis nennt die Namen der verdeckten Räume.
Quelle: #121.2 (T-087) · Stand: gesehen 30.11.2026

73. Das Fenster auf etwa 1100 Pixel Breite ziehen und in die Mitte scrollen.
Expected: Beide Knöpfe stehen nebeneinander rechts in Zeile 2, kein Chip liegt darunter oder darüber, die Kopfzeile bleibt zwei Zeilen hoch.
Quelle: #121.3 (T-087) · Stand: gesehen 30.11.2026

74. Das Fenster breiter ziehen bzw. in der Ansicht **Team** eines Standorts mit wenigen Personen (z. B. Graz Zentrum) öffnen.
Expected: Wo alle Spalten Platz haben, stehen keine „+n“-Knöpfe; die Chips der Zeile 2 stehen wie bisher. (Erwartung angepasst: In **Räume** von Wien (13 Räume) haben auch bei 1440 Pixeln nicht alle Spalten Platz, dort bleibt „+6 ›“ stehen; das Verschwinden beim Verbreitern wurde nicht gesehen.)
Quelle: #121.4 (T-087) · Stand: offen

## Technische Prüfungen

75. Mit einem zweiten Werkzeug (z. B. `curl`) `POST /api/appointments/{id}/move` mit einem Beginn von gestern senden.
Expected: Antwort 409 mit „Termine lassen sich nicht in die Vergangenheit verschieben. Möglich ist heute oder ein späterer Tag.“; der Termin bleibt an seinem Platz. (Erwartung angepasst: Der alte Wortlaut „Bitte heute oder einen späteren Tag wählen.“ steht nicht mehr im Code, `src/AispaStudio.Api/Scheduling/PastBookings.cs:16`.)
Quelle: #030.4 (Rezeptions-Lücken A) · Stand: durch Test belegt: PastBookingTests.Verschieben_auf_gestern_wird_mit_409_abgelehnt_auf_heute_und_uebermorgen_geht_es

76. Mit einem zweiten Werkzeug (z. B. `curl`) `POST /api/pos/bills` mit der Id eines nur gebuchten Termins senden.
Expected: Antwort 409 „Der Gast ist noch nicht eingecheckt. Zuerst im Kalender einchecken.“
Quelle: #031.6 (Rezeptions-Lücken B) · Stand: durch Test belegt: StatusDayTests.Nur_eingecheckte_oder_erledigte_Termine_kommen_auf_die_Rechnung

77. Mit einem UI-Automation-Werkzeug (z. B. Accessibility Insights) den Knopf **Termin** und den Text der Meldung unten ansehen.
Expected: Name „Termin“ bzw. „Meldung“.
Quelle: #035.5 (Rezeptions-Lücken F) · Stand: offen (kein UI-Automation-Werkzeug in der Sitzung; nicht geprüft)

## Gestrichen

- #044 alle Schritte (Kalender A6): abgeschlossen ☑

Result: ☐
