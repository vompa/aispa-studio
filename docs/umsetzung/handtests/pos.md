# Handtests: Kassa

Start: `dotnet run --project src/AispaStudio.AppHost` mit Beispieldaten, im Aspire-Dashboard die Ressource `windows-app` starten, als Inhaberin anmelden, Standort Graz Zentrum. Abweichungen stehen am Abschnitt.

Der Auftraggeber hat am 30.11.2026 mitgeteilt, dass die Kassa in einem eigenen Lauf vollständig geprüft ist. Ein Beleg je Schritt liegt dafür nicht vor; die Schritte bleiben deshalb `offen`, werden aber nicht erneut durchgegangen. Ausnahme auf Wunsch des Auftraggebers: die Abschnitte zu Trinkgeld und Tagesabschluss.

## Buchhaltung: Konto für das Trinkgeld

Start-Abweichung: **Verwaltung** › **Buchhaltung** öffnen.

1. Die Zuordnung der Konten ansehen.
Expected: Unter „Kontenzuordnung“ steht neben „Kassenüberschuss“ das eigene Feld „Trinkgeld für das Team“ mit 3790 und dem Hinweis „Verbindlichkeit gegenüber dem Team“.
Quelle: #071.1 · Stand: gesehen 30.11.2026 (Erwartung an die heutige Maske angepasst)

2. Den Wert auf 3795 ändern, speichern und die Seite neu öffnen.
Expected: 3795 bleibt stehen. Das Feld **Trinkgeld** beim Bezahlen kommt mit den Schritten im Abschnitt „Bezahlen mit Trinkgeld“.
Quelle: #071.2 · Stand: gesehen 30.11.2026

## Gutschein verkaufen und Ablaufdatum

Start-Abweichung: **Kassa** öffnen, Reiter **Kassieren**, die Leiste „Artikel und Gutscheine“ aufklappen (Kasse in Österreich).

3. Unter „Gutschein verkaufen“ das Feld **Einzulösen bis** ansehen.
Expected: Das Feld ist leer; darunter steht „In Österreich ohne Ablaufdatum; leer lassen.“
Quelle: #068.1 · Stand: gesehen 08.12.2026

4. Ein Datum eintragen, z. B. `31.12.2028`, und das Feld verlassen.
Expected: Unter dem Feld steht „In Österreich sind Fristen unter 5 Jahren ohne Auszahlungsmöglichkeit unwirksam.“; **Wertgutschein verkaufen** bleibt möglich.
Quelle: #068.2 · Stand: gesehen 08.12.2026

5. Wert `50` eintragen, **Wertgutschein verkaufen**, bar bezahlen.
Expected: Der Beleg zeigt unter „Gutschein …“ die Zeile „Einzulösen bis 31.12.2028“; der gedruckte Beleg ebenso.
Quelle: #068.3 · Stand: offen

6. Das Feld leeren, einen Behandlungsgutschein verkaufen und bezahlen.
Expected: Auf dem Beleg steht keine Zeile „Einzulösen bis“ (unbefristet).
Quelle: #068.4 · Stand: gesehen 08.12.2026

7. Eine Kasse in Deutschland (Test-TSE) einrichten und die **Kassa** dieses Standorts öffnen.
Expected: Das Feld ist mit dem 31.12. des dritten Jahres nach heute vorbelegt (Beispiel: im Jahr 2026 der 31.12.2029); ein früheres Datum zeigt „Kürzer als die übliche Frist bis …“.
Quelle: #068.5 · Stand: Sonderumgebung: Kasse mit TSE

8. Einen Gutschein mit abgelaufenem Datum einlösen (z. B. ein Testgutschein mit Datum von gestern).
Expected: Beim Bezahlen erscheint „Gutschein … ist am … abgelaufen.“
Quelle: #068.6 · Stand: offen

## Bezahlen mit Trinkgeld

Start-Abweichung: **Kassa** öffnen, einen Termin unter „Heute abzurechnen“ wählen (z. B. 89,00 €).

9. Bei **Karte** `100` eintragen.
Expected: Unter den Feldern steht „Zu viel: 11,00 € über dem offenen Betrag“ und der Verweis **Als Trinkgeld eintragen**; **Bezahlen und Beleg erstellen** ist gesperrt.
Quelle: #072.1 · Stand: gesehen 30.11.2026

10. Auf **Als Trinkgeld eintragen** klicken.
Expected: Bei **Trinkgeld** steht `11,00`, darunter „Alles gedeckt, davon 11,00 € Trinkgeld“; der Verweis ist weg.
Quelle: #072.2 · Stand: gesehen 30.11.2026

11. **Bezahlen und Beleg erstellen**.
Expected: Der Beleg zeigt Summe 89,00 €, darunter „Trinkgeld (kein Umsatz) 11,00 €“ und „Karte 100,00 €“. Das Feld **Trinkgeld** ist wieder leer.
Quelle: #072.3 · Stand: gesehen 30.11.2026

12. Einen zweiten Termin wählen, bei **Trinkgeld** `5` eintragen, bei **Bar gegeben** auf **Rest** klicken, dann einen glatten höheren Betrag eintragen und bezahlen.
Expected: **Rest** trägt den offenen Betrag plus 5,00 ein; das Rückgeld rechnet das Trinkgeld ab. Der Beleg zeigt „Trinkgeld (kein Umsatz)“.
Quelle: #072.4 · Stand: gesehen 30.11.2026

13. **Kassenlade & Abschluss** öffnen.
Expected: Unter „Zahlungsarten“ steht als letzte Zeile „davon Trinkgeld (kein Umsatz) 16,00 €“; der Umsatz enthält das Trinkgeld nicht.
Quelle: #072.5 · Stand: gesehen 30.11.2026

14. Den ersten Beleg unter **Belege** stornieren und den Bericht neu ansehen.
Expected: Das Trinkgeld im Bericht sinkt um 11,00 €.
Quelle: #072.6 · Stand: gesehen 30.11.2026

15. Nur einen Artikel mit `2,00` Trinkgeld kassieren (ohne Termin), dann **Kassenlade & Abschluss** öffnen.
Expected: Der Beleg zeigt „Trinkgeld (kein Umsatz)“. Unter „Zahlungsarten“ steht „davon Trinkgeld (kein Umsatz) 7,00 €“, darunter „Trinkgeld <Name der behandelnden Person> 5,00 €“ und „Trinkgeld Team 2,00 €“.
Quelle: #079.1, #079.2 · Stand: gesehen 30.11.2026

16. Den Tagesabschluss als PDF speichern.
Expected: Das PDF nennt dieselben beiden Zeilen.
Quelle: #079.3 · Stand: Sonderumgebung: Windows-Speicherdialog und PDF-Betrachter

## Tagesabschluss mit Rückfrage

Start-Abweichung: **Kassa** › **Kassenlade & Abschluss**.

17. Bei „Gezählter Bestand“ einen Betrag eintragen, der vom Soll abweicht (z. B. 800,00), auf **Tagesabschluss durchführen** klicken.
Expected: Rückfrage „Tagesabschluss durchführen?“, Text „Der Abschluss wird unveränderlich gespeichert. Differenz zum Soll: …“, Fokus auf **Abbrechen**.
Quelle: #038.1 · Stand: gesehen 30.11.2026

18. **Abbrechen** (oder Esc).
Expected: Nichts gespeichert, der Bericht links heißt weiter „Zwischenbericht seit dem letzten Abschluss“, der Zählbestand steht noch im Feld.
Quelle: #038.2 · Stand: gesehen 30.11.2026

19. In einem zweiten Fenster einen Beleg bar kassieren, dann im ersten erneut **Tagesabschluss durchführen**.
Expected: Die Differenz in der Rückfrage rechnet den neuen Beleg schon ein.
Quelle: #038.3 · Stand: Sonderumgebung: zweites Fenster

20. **Abschließen**.
Expected: „Tagesabschluss gespeichert“ mit der Differenz aus der Rückfrage.
Quelle: #038.4 · Stand: gesehen 30.11.2026

## Anfangsbestand in Zahlen

Start-Abweichung: **Zahlen** öffnen, Reiter **Tagesstart**.

21. In der **Kassa** den Tagesabschluss mit einem gezählten Betrag über 1.000 € durchführen (z. B. 1.250,50 €), den Betrag merken, dann zu **Zahlen** wechseln.
Expected: Unter **Kassa** steht „Kassa <Kürzel>: Anfangsbestand“ mit genau diesem Betrag, mit Tausenderpunkt: „1.250,50 €“. (Beispieldaten zeigen schon Werte, z. B. Graz „711,90 €“; ein eigener Abschluss ist damit noch nicht gesehen.)
Quelle: #017.1, #017.3 · Stand: gesehen 08.12.2026

22. Eine Kassa ohne Abschluss ansehen (neue Kassa anlegen oder eine ohne Tagesabschluss wählen).
Expected: Bei dieser Kassa steht „kein Abschluss“.
Quelle: #017.2 · Stand: offen (in den Beispieldaten hat jede Kassa einen Abschluss; braucht eine neu angelegte Kassa)

23. Eine Kassa in der Schweiz (Land CH) mit Abschluss ansehen.
Expected: Der Betrag steht als „CHF 250.00“.
Quelle: #017.4 · Stand: offen

24. Eine Kassa mit Warnung (z. B. Signatureinheit nicht erreichbar) ansehen.
Expected: Die Warnung steht weiter als Warnband „Kassa <Kürzel>: …“ unter den Werten.
Quelle: #017.5 · Stand: gesehen 08.12.2026

## Online-Zahlungen nachsehen

Start-Abweichung: Zahlungsanbieter im Testbetrieb; im Kundenbereich (Browser) einen Gutschein kaufen und mit „Zahlung simulieren“ bezahlen; in der App **Kassa** öffnen.

25. In der Kassa oben auf das Weltkugel-Symbol **Online-Zahlungen** klicken.
Expected: Die Karte zeigt unter „Online gekaufte Gutscheine“ den Gutschein mit Betrag, Zeit, „Ausgestellt“ und Beleg; unter „Erstattungen“ steht „Noch keine.“
Quelle: #111.1 · Stand: Sonderumgebung: Browser

26. Als Kassenaufsicht unter „Belege“ den Gutscheinbeleg stornieren und die Karte neu öffnen.
Expected: Der Gutschein steht als „Storniert und erstattet“; unter „Erstattungen“ steht er mit Beleg, Stornobeleg und „Erstattet am …“.
Quelle: #111.2 · Stand: Sonderumgebung: Browser

## Rechnung mit Empfänger und UID-Nachweis

Start-Abweichung: Windows-App mit isoliertem Test-Spa, Übungskassa mit hinterlegter eigener UID im Standort, angeschlossenem Bondrucker, einem A4-Drucker (oder PDF-Drucker) und einem Postfach für Testmails (in der Entwicklung Mailpit). Nur Übungsdaten verwenden. Ein Verkauf über der Kleinbetragsgrenze ist bezahlt.

27. Unter dem Beleg **Empfänger erfassen** wählen, Name, Straße und Nr., PLZ und Ort eintragen, eine gültige UID mit **UID prüfen** abfragen und mit **Empfänger übernehmen** abschließen. Die Rückfrage mit **Zurück** verlassen, die Eingaben kontrollieren, dann erneut übernehmen.
Expected: Die Leiste zeigt die Belegnummer im Kopf und die Knöpfe fest am Fuß. Nach **Zurück** sind alle Eingaben noch da. Danach steht „Rechnung Nr. … ausgestellt an …“ mit **Rechnung drucken**, und der Fokus liegt auf diesem Knopf.
Quelle: #158.1 · Stand: offen

28. Mit **Rechnung drucken** auf den Bondrucker ausgeben, dann **A4 drucken** über den Windows-Druckdialog.
Expected: Auf Bon und A4 stehen unter der UID die Zeilen „UID geprüft am TT.MM.JJJJ (VIES): gültig“ und „Abfragenummer: …“ (die Abfragenummer nur mit hinterlegter eigener UID). Nichts davon ist abgeschnitten.
Quelle: #158.2 · Stand: Sonderumgebung: Drucker

29. Die Rechnung als PDF speichern und per Mail senden, den Anhang öffnen.
Expected: PDF und Mailanhang tragen dieselben Zeilen unter der UID.
Quelle: #158.3 · Stand: offen

30. Eine zweite Rechnung mit UID erfassen, ohne zu prüfen. Papier und Ausdruck ansehen.
Expected: In der App steht unter dem Belegpapier „UID nicht geprüft“, auf keinem Ausdruck steht dazu eine Zeile.
Quelle: #158.4 · Stand: Sonderumgebung: Drucker

31. Eine frühere Rechnung mit Nachweis im Reiter „Belege“ als Kopie nachdrucken.
Expected: Der Nachdruck trägt „Kopie“ und die Nachweiszeilen.
Quelle: #158.5 · Stand: Sonderumgebung: Drucker

32. In „Belege“ **Empfänger erfassen** öffnen, mit Esc schließen, erneut öffnen und einen anderen Beleg wählen, dann den Reiter wechseln.
Expected: Esc schließt die Leiste ohne Speichern, der Fokus kehrt zu **Empfänger erfassen** zurück. Beim Wechsel von Beleg oder Reiter endet die Erfassung ohne Rückfrage, solange nichts getippt wurde (mit Eingaben siehe Schritt 35).
Quelle: #158.6 · Stand: offen

33. Das Fenster auf 1100 × 680 verkleinern und die Leiste öffnen.
Expected: Das Belegpapier bleibt breit, das Datum im Kopf ist ganz zu lesen, beide Fußknöpfe sind sichtbar.
Quelle: #158.7 · Stand: offen

34. Die Leiste für einen Gast aus dem Inland (Anschrift in Österreich, auch mit Präfix „A-“ in der gespeicherten Rechnungsanschrift) und für einen Gast aus dem Ausland (z. B. Schweiz) öffnen.
Expected: Beim Inlandsgast bleibt „Land“ leer. Beim Gast aus dem Ausland steht der Ländername („Schweiz“) vorbelegt; ein Land außerhalb der festen Liste erscheint als Ländercode. Das Feld lässt sich ändern.
Quelle: #158.8 · Stand: offen

35. Die Leiste öffnen, etwas in „Name oder Firma“ tippen und dann nacheinander **Abbrechen**, **Tab** aus dem Feld und dann Esc (Esc im Feld nimmt zuerst nur die Eingabe des Feldes zurück), einen anderen Beleg in der Liste, **Tag davor**, einen anderen Reiter und im Reiter „Kassieren“ **Beleg schließen** wählen; außerdem aus dem Verlauf „Beleg anzeigen“ oder aus dem Kalender „Kassieren“ wählen. Danach ohne Eingaben noch einmal öffnen und schließen.
Expected: Mit getippten Eingaben fragt die Kassa „Eingaben verwerfen?“ mit **Verwerfen** und **Weiter bearbeiten**. Bei **Weiter bearbeiten** bleiben Leiste, Eingaben, Beleg, Tag und Reiter wie vorher, die Belegliste zeigt weiter den Beleg der Erfassung und ein erneuter Klick auf den anderen Beleg fragt wieder; bei **Verwerfen** wechselt die Kassa. Ohne Eingaben schließt die Leiste ohne Rückfrage.
Quelle: #158.9 · Stand: offen

36. Eine UID eintragen, ohne **UID prüfen** zu klicken, und **Empfänger übernehmen** wählen. In der Rückfrage **Zurück und prüfen** wählen.
Expected: Die Rückfrage zeigt Anschrift mit Land und „Die UID ist nicht geprüft.“, die Knöpfe heißen **Trotzdem übernehmen** und **Zurück und prüfen**. Nach **Zurück und prüfen** liegt der Fokus auf **UID prüfen**, alle Eingaben sind noch da.
Quelle: #158.10 · Stand: gesehen 08.12.2026 (Länderzeile fehlt bei leerem Feld „Land“)

## Kassa ohne Verbindung: Termin nicht eingecheckt

Start-Abweichung: **Kassa** öffnen, in „Später heute“ einen noch nicht eingecheckten Termin suchen. Den API-Dienst im Aspire-Dashboard anhalten (Verbindung kappen).

37. Den Termin anklicken und **Einchecken und kassieren** wählen.
Expected: Rückfrage „Der Termin wird eingecheckt und auf die Rechnung gelegt.“; während des Wartens läuft ein Fortschrittsbalken; danach „Keine Verbindung. Verbindung prüfen und erneut versuchen.“ ohne „Zielcomputer“, Host oder Port.
Quelle: #039.1 · Stand: offen

38. Den Termin noch einmal anklicken, dann die Leisten oben ansehen.
Expected: Es kommt wieder die Rückfrage, mit dem Zusatz „Ohne Verbindung wird das Einchecken vorgemerkt.“ Oben stehen höchstens zwei Leisten (Offline-Banner und diese Meldung); die Signatur-Warnung der Kasse fehlt.
Quelle: #039.2, #039.3 · Stand: offen

39. Den API-Dienst wieder starten, kurz warten.
Expected: Das Banner verschwindet, die Warnung der Kasse steht wieder da (falls sie bestand); der Termin lässt sich einchecken und kassieren; im Protokoll `protokolle\app.log` steht die technische Ursache einmal.
Quelle: #039.4 · Stand: nicht bestanden: App zeigt „Online“, die offline entstandene Rechnung bleibt offline und Bezahlen gibt einen Ersatzbeleg aus (08.12.2026)

## Kassa ohne Verbindung: Ersatzbeleg und Nacherfassung

Start-Abweichung: Server mit `docker compose up -d --build`, Windows-App mit diesem Server verbunden (nicht Einzelplatz), als Rezeption anmelden, **Kassa** einmal öffnen. Vor dem Anhalten muss unter „Heute abzurechnen“ ein Eintritt in die Sauna mit Preis stehen. Dann den Server anhalten (`docker compose stop api`) und warten, bis unten „Offline“ steht.

40. Im Kalender einen eingecheckten Termin von heute öffnen und **Kassieren** wählen.
Expected: Die Kassa zeigt die Rechnung mit „inkl. USt“ an der Position; unter „Bezahlen“ steht der Hinweis „Ersatzbeleg“.
Quelle: #073.1 · Stand: Sonderumgebung: Compose

41. Bei **Bar gegeben** einen glatten höheren Betrag eintragen und **Bezahlen und Beleg erstellen** wählen.
Expected: „Bezahlt“ mit „Ersatzbeleg E-<Kasse>-<Datum>-<Uhrzeit>-…“, Summe, „Bar“, „Rückgeld“ und dem Vermerk „Ersatzbeleg, der signierte Beleg folgt“; keine Knöpfe für PDF und Mail. Mit eingerichtetem Bondrucker druckt **Drucken** den Bon mit „ERSATZBELEG“.
Quelle: #073.2 · Stand: Sonderumgebung: Compose

42. Denselben Termin noch einmal kassieren wollen.
Expected: „Für diesen Termin gibt es schon einen Ersatzbeleg.“
Quelle: #073.3 · Stand: Sonderumgebung: Compose

43. Einen Artikel auf eine neue Rechnung legen, bei **Gutschein** einen Betrag und Code eintragen und bezahlen wollen; danach **Parken**.
Expected: „Ohne Verbindung nur bar oder mit Karte am eigenständigen Gerät.“ und „Ohne Verbindung lässt sich die Rechnung nicht parken. Bezahlen oder verwerfen.“
Quelle: #073.4 · Stand: Sonderumgebung: Compose

44. Den Eintritt unter „Heute abzurechnen“ anklicken und mit Karte bezahlen.
Expected: Die Rechnung zeigt den Eintritt mit Personenzahl und dem Preis der Liste; unter „Bezahlen“ steht der Hinweis „Ersatzbeleg“. Der Ersatzbeleg nennt den Eintritt und die Summe.
Quelle: #076.1, #076.2 · Stand: Sonderumgebung: Compose

45. Im Kalender unter „Sauna und Ruheraum“ einen neuen Eintritt buchen und kassieren wollen.
Expected: „Der Preis dieses Eintritts ist ohne Verbindung nicht bekannt. Den Betrag notieren und mit Verbindung kassieren.“
Quelle: #076.3 · Stand: Sonderumgebung: Compose

46. In der Kassa **Belege** wählen (zwei Ersatzbelege sind ausgegeben).
Expected: Über „Belege heute“ steht „Ersatzbelege, noch nicht nacherfasst (2)“ mit Nummer, Zeit, Betrag und „wartet auf Nacherfassung“.
Quelle: #075.1 · Stand: Sonderumgebung: Compose

47. Einen Ersatzbeleg anklicken und **Drucken** wählen.
Expected: Rechts steht der Ersatzbeleg mit „Ersatzbeleg, der signierte Beleg folgt“, ohne „Beleg stornieren“; mit Bondrucker kommt der Bon noch einmal.
Quelle: #075.2 · Stand: Sonderumgebung: Compose

48. Die App beenden und neu starten, dann den Server wieder starten (`docker compose start api`) und bis zu 15 Sekunden warten.
Expected: Unten steht wieder „Online“. Die Liste „Ersatzbelege“ verschwindet. Unter **Belege** (Belege heute) stehen neue signierte Belege mit „Nacherfassung zu Ersatzbeleg … vom …“, auch für den Eintritt; der Termin steht nicht mehr unter „Heute abzurechnen“.
Quelle: #073.5, #075.3, #076.4 · Stand: Sonderumgebung: Compose

49. Gegenprobe: ohne Verbindung einen Termin kassieren, den Termin am Server an einem zweiten Gerät ebenfalls kassieren, dann die Verbindung herstellen.
Expected: Oben steht „Beim Abgleich nicht übernommen“ mit dem Ersatzbeleg, dem Grund „Dieser Termin steht schon auf einer Rechnung.“ und **Erneut senden**, ohne **Erledigt**. Unter den Ersatzbelegen zeigt die Zeile „nicht übernommen: Dieser Termin steht schon auf einer Rechnung.“ und **Erneut senden**.
Quelle: #073.6, #075.4 · Stand: Sonderumgebung: zweiter PC

## Kassa ohne Verbindung: Hinweis nach 48 Stunden

Start-Abweichung: wie im Abschnitt davor; Server angehalten, ein Ersatzbeleg ist ausgegeben. Danach die Uhren zurückstellen.

50. Die Uhr des PCs um drei Tage vorstellen und in der App **Verbindung prüfen** wählen.
Expected: Der Hinweis „Keine Verbindung zum Server“ endet mit „Der älteste Ersatzbeleg ist vom … und seit mehr als 48 Stunden nicht nacherfasst: In Österreich den Ausfall der Kasse über FinanzOnline melden.“
Quelle: #074.1 · Stand: Sonderumgebung: Compose

51. Die Uhr des PCs vorgestellt lassen, die Uhr des Servers ebenfalls um drei Tage vorstellen und den Server starten (`docker compose start api`).
Expected: Nach der Nacherfassung zeigt die Kassa oben „Die Kasse war länger als 48 Stunden nicht erreichbar: Ersatzbeleg vom …, nacherfasst am …. Beginn und Ende des Ausfalls über FinanzOnline melden.“
Quelle: #074.2 · Stand: Sonderumgebung: Compose

## Gestrichen

- #012 alle Schritte (T-027): abgeschlossen ☑
- #016 alle Schritte (T-032): abgeschlossen ☑
- #036 alle Schritte (Rezeptions-Lücken G): abgeschlossen ☑
- #040 alle Schritte (Befunde Kassa A5): abgeschlossen ☑
- #041.1 (Befunde Kassa B19): doppelt zu #036.1 (abgeschlossen ☑)
- #041.2 (Befunde Kassa B19): doppelt zu #036.2 (abgeschlossen ☑)

Result: ☒ (08.12.2026: Schritt 39 nicht bestanden)
