# Handtests: Verlauf und Anfragen

Start: `dotnet run --project src/AispaStudio.AppHost` mit Beispieldaten, im Aspire-Dashboard die Ressource `windows-app` starten, als Inhaberin mit mindestens zwei Standorten anmelden, Navigation **Verlauf** (nach „Kunden“). Fenster 1440 breit, bei Schritt 3 vorübergehend 1100. Vorher heute mindestens zwei Termine stornieren, einen davon an der Kassa bezahlen und einen weiteren kassieren. Abweichungen stehen am Abschnitt.

## Seite öffnen und filtern

1. Die Seite **Verlauf** öffnen.
Expected: Suchfeld, Zeitraum „Heute“ gewählt, Art-Chips „Buchungen … Zugänge“, Auswahl „Alle Kanäle“; die Liste zeigt den heutigen Tag mit Uhrzeit, Symbol, Satz und Gast/Person je Zeile.
Quelle: #050.1 (Verlauf B) · Stand: gesehen 30.11.2026

2. Strg+F drücken, einen Gastnamen tippen, eine Sekunde warten.
Expected: Der Fokus steht im Suchfeld; nach etwa 300 ms lädt die Liste nur Einträge zu diesem Gast; Esc leert die Suche.
Quelle: #050.4 (Verlauf B) · Stand: gesehen 30.11.2026 (nach einem Klick in die Seite fokussiert Strg+F das Suchfeld, „Hackl“ liefert nach kurzer Zeit nur Einträge zu diesem Gast, Esc leert die Suche; ohne vorherigen Klick in die Seite war das früher nicht der Fall)

3. **Heute** wählen, in der Suche „bar“ eintragen, dann das Fenster auf 1100 Breite ziehen.
Expected: Bei 1440 steht rechts in der Leiste „Filter zurücksetzen“ mit Kreuz-Symbol und Text, bei 1100 nur das Kreuz (Tooltip „Filter zurücksetzen“, kein Rückgängig-Pfeil); die Leiste hat höchstens zwei Zeilen. Ein Klick leert die Suche, der Zeitraum bleibt.
Quelle: #160.1 (T-154) · Stand: gesehen 30.11.2026

4. Einen Suchtext ohne Treffer eingeben.
Expected: „Nichts gefunden. Filter zurücksetzen?“ mit Knopf, der alles zurücksetzt.
Quelle: #050.5 (Verlauf B) · Stand: gesehen 30.11.2026

5. „30 Tage“ wählen und bis ans Ende scrollen.
Expected: Weitere Tagesgruppen laden nach, ohne doppelte Einträge; am Fuß steht „Weitere laden“, solange es mehr gibt.
Quelle: #050.2 (Verlauf B) · Stand: gesehen 30.11.2026

6. **7 Tage** wählen und die Zahlen hinter den vier Chips ansehen. Die Chips „Stornos“ und danach „Zahlungen“ anklicken. **Alle Arten** öffnen und „Terminstatus“ ankreuzen.
Expected: Jeder Chip nennt seine Trefferzahl, ein Chip ohne Treffer ist gedämpft; ein Klick auf einen Chip zeigt genau so viele Zeilen, wie die Zahl nennt („Beleg storniert“ zählt bei „Zahlungen“). Nach „Stornos“ stehen nur Stornos, nach „Zahlungen“ Stornos und Zahlungen; der Chip „Zurücksetzen“ erscheint; Stornos innerhalb der Stornofrist tragen die Pille „Kurzfristig“. Auf dem Knopf steht „Alle Arten · 1 gewählt“ (die Art heißt heute „Terminstatus“, nicht „Status“: `ActivityViewModel.StatusTitle`).
Quelle: #160.2 (T-154), #050.3 (Verlauf B) · Stand: gesehen 30.11.2026

7. Die Uhrzeit 08:00 bis 12:00 und **7 Tage** wählen.
Expected: Die Liste zeigt an jedem der Tage nur Einträge zwischen 08:00 und 12:00; der Knopf zeigt „08:00–12:00“.
Quelle: #160.6 (T-154) · Stand: gesehen 30.11.2026

8. Im Feld Person den ersten Eintrag „Ich (Name)“ wählen.
Expected: Nur Einträge der eigenen Person; die Leiste bleibt zweizeilig.
Quelle: #160.7 (T-154) · Stand: gesehen 30.11.2026

9. Im Feld Standort **Alle Standorte** wählen.
Expected: Bei einem Storno mit belasteter Ausfallgebühr nennt die zweite Zeile „Ausfallgebühr … von der Karte belastet“, in der Betragsspalte steht dazu nichts. Jede Zeile nennt ihren Standort, die Zeiten gelten in dessen Ortszeit. Haben die Standorte verschiedene Währungen, stehen keine Tagessummen; bei gleicher Währung steht rechts im Tageskopf „Zahlungen … (gefiltert)“ bei gesetztem Filter.
Quelle: #160.8 (T-154) · Stand: offen (Alle Standorte: jede Zeile nennt ihren Standort, auch „Beleg storniert“ („· Wien Innere Stadt“, früher fehlend), „Zahlungen … (gefiltert)“ im Tageskopf; Storno mit belasteter Ausfallgebühr und Standorte mit verschiedener Währung in den Beispieldaten nicht vorhanden)

10. Das dunkle Farbschema wählen und die Seite ansehen.
Expected: Chips, Pillen und Symbole lesbar, keine hellen Flächen.
Quelle: #050.7 (Verlauf B) · Stand: gesehen 30.11.2026

## Zeilen, Termin und Beleg

11. Eine Zeile mit „+ n weitere“ anklicken, dann auf „+ n weitere“ klicken.
Expected: Die Zeile klappt auf und zeigt alle Behandlungen oder Änderungen, „Weniger zeigen“ klappt sie zu. Die Zeile bleibt gewählt. Die zweite Zeile (Person, Kanal, Grund, „alt → neu“) ist so groß wie die erste Zeile Text, „+ n weitere“ ist unterstrichen.
Quelle: #160.3 (T-154) · Stand: offen (in den heutigen Einträgen keine Zeile mit „+ n weitere“ gefunden; im Verlauf nach Verschiebungen steht „Raum Raum Lavendel → Raum Zeder“ mit doppeltem „Raum“)

12. Eine Zeile mit Termin wählen, dann im Panel **Alles zu diesem Termin** klicken.
Expected: Alle anderen Zeilen desselben Termins sind hervorgehoben, nichts wird umsortiert. Nach dem Klick zeigt die Liste nur diesen Termin, in der Leiste steht der Chip mit Kalendersymbol und „Mo 19.10., 09:00 · Name“ (Datum vorn; ist der Chip zu schmal, wird der Name gekürzt); der Tooltip nennt „Termin: …“ ganz, ein Klick auf den Chip hebt ihn auf. Das Panel nennt unter dem Gast Behandlung und Zeit des Termins, auch bei einem Storno.
Quelle: #160.5 (T-154) · Stand: gesehen 30.11.2026 (Zeile gewählt, „Alles zu diesem Termin“: Liste nur dieser Termin, Chip mit Kalendersymbol „Fr 11.12., 13:45 · And…“, Tooltip „Termin: Fr 11.12., 13:45 · Andrea Auer entfernen“, Klick hebt den Chip auf; im Panel steht die Zeile mit Behandlung und Zeit rechts abgeschnitten)

13. Einen Storno-Beleg wählen und „zu Beleg Nr. …“ anklicken.
Expected: Die Kassa öffnet sich im Reiter Belege auf dem Originalbeleg. „zu Beleg Nr. …“ ist unterstrichen; als Rezeption ohne Recht für die Kassa steht dort nur Text, nicht unterstrichen.
Quelle: #160.4 (T-154) · Stand: offen (als Inhaberin: „zu Beleg WIEN-1 Nr. 1265“ in der Zeile „Beleg storniert“ ist unterstrichen und öffnet die Kassa, Reiter Belege, auf dem Originalbeleg; die Rezeption ohne Kassenrecht nicht geprüft)

## Seitenpanel und Zurücknehmen

14. Den Storno wählen, Enter drücken.
Expected: Rechts öffnet das Panel „Storno“ mit Satz, Gast, Person, Kanal, Grund und Werten; der Fokus steht auf „Stornierung zurücknehmen“.
Quelle: #051.1 (Verlauf C) · Stand: gesehen 30.11.2026 (Storno-Zeile gewählt, Enter: Panel „Storno“ mit Satz, Gast, Behandlung und Zeit, Kanal, Werten; Fokus auf „Stornierung zurücknehmen“)

15. Esc drücken.
Expected: Das Panel schließt, der Fokus steht wieder in der Liste.
Quelle: #051.4 (Verlauf C) · Stand: gesehen 30.11.2026

16. Mit den Pfeiltasten auf die Zahlung wechseln. Bei einem Storno **Termin öffnen**, bei einer Zahlung **Beleg anzeigen**, bei einer Behandlungsänderung **Behandlung öffnen** wählen.
Expected: Bei der Zahlung zeigt das Panel „Zahlung“ mit „Beleg anzeigen“ als primärem Knopf; der Klick öffnet die Kassa, Reiter Belege, am Tag des Belegs mit gewähltem Beleg. „Termin öffnen“ zeigt den Kalender mit dem Panel des stornierten Termins, „Behandlung öffnen“ die Verwaltung mit der Behandlung.
Quelle: #051.2 (Verlauf C), #052.6 (Verlauf E) · Stand: offen (Zahlung: Panel „Zahlung“ mit „Beleg anzeigen“ primär, Enter öffnet die Kassa, Belege, Beleg 1266; Storno: „Termin öffnen“ zeigt den Kalender mit dem Panel des stornierten Termins; „Behandlung öffnen“ bei einer Behandlungsänderung nicht gesehen)

17. Den ersten Storno öffnen, **Stornierung zurücknehmen** wählen, die Rückfrage bestätigen.
Expected: Rückfrage „Stornierung zurücknehmen?“; nach **Zurücknehmen** Toast „Termin wiederhergestellt: <Gast>, <Zeit>“; die Liste lädt neu und zeigt oben „Storno zurückgenommen“ mit „Status Storniert → Gebucht“; der Satz „Wiederhergestellt von …“ steht nur im Seitenpanel dieses Eintrags.
Quelle: #051.3 (Verlauf C), #052.1 (Verlauf E) · Stand: offen (Erwartung am 30.11.2026 berichtigt; Hinweis des früheren Laufs: Rückfrage „Stornierung zurücknehmen?“ und Toast „Termin wiederhergestellt: Andrea Auer, Fr 15:05“ wie erwartet; die Liste zeigt oben aber „Storno zurückgenommen · … Status Storniert → Gebucht“ statt „Wiederhergestellt von …“)

18. Bei einem zweiten Storno, dessen Zeit inzwischen belegt ist, **Stornierung zurücknehmen** wählen, dann **Neue Zeit wählen**.
Expected: Rückfrage „Zu neuer Zeit zurücknehmen?“ mit „Die Zeit ist inzwischen belegt: …“ und **Neue Zeit wählen**. Danach springt der Kalender auf den Tag des ersten freien Vorschlags; rechts steht das Panel des stornierten Termins mit offener Verschieben-Karte, darunter „Freie Zeiten“ für Gast, Behandlung und Person.
Quelle: #052.2, #052.3 (Verlauf E) · Stand: gesehen 30.11.2026 (Storno 13:50 zurücknehmen bei belegter Zeit: „Zu neuer Zeit zurücknehmen?“ mit „Die Zeit ist inzwischen belegt: …“ und „Neue Zeit wählen“; der Kalender springt auf Sa 12.12., rechts das Panel des stornierten Termins mit offener Verschieben-Karte und darunter „Freie Zeiten“; die rote Meldung „Zeitraum ist belegt.“ steht dort schon vor dem ersten Verschieben)

19. Einen Vorschlag anklicken, **Verschieben**.
Expected: Der Termin steht zur neuen Zeit wieder gebucht im Kalender.
Quelle: #052.4 (Verlauf E) · Stand: gesehen 30.11.2026 (Vorschlag Sa 12.12. 16:15 und „Verschieben“: Meldung „Stornierung zurückgenommen“, Termin „Gebucht“; danach wieder storniert)

20. Einen Storno von gestern (Zeitraum **Gestern**) zurücknehmen und bei **Neue Zeit wählen** abbrechen.
Expected: Grund „Der Termin liegt in der Vergangenheit.“; nach Abbrechen bleibt der Termin storniert und steht weiter im Verlauf.
Quelle: #052.5 (Verlauf E) · Stand: offen (kein Storno von gestern in den Beispieldaten; Zeitraum „Gestern“ zeigt nur einen neuen Kunden)

21. Den Kalender öffnen, einen weiteren Termin heute stornieren.
Expected: In der Kopfzeile nach „Warteliste“ steht „Storniert 1“; ein Klick öffnet den Verlauf für heute mit dem Chip „Stornos“.
Quelle: #051.5 (Verlauf C) · Stand: offen (Chip „Storniert 1“ bei einem Tag in der Zukunft geklickt: der Verlauf öffnet mit Zeitraum 12.12.2026 und Chip „Stornos 0“, „Nichts gefunden“, obwohl dort ein Storno steht (das Ereignis liegt heute); Fall „heute“ nicht geprüft)

22. Im Kalender einen kassierten Termin öffnen, Abschnitt „Verlauf“ aufklappen.
Expected: „Bezahlt … (Beleg … Nr. …)“ steht zwischen den übrigen Einträgen an der richtigen Stelle.
Quelle: #049.6 (Verlauf A) · Stand: gesehen 30.11.2026 (Sissi Huber heute 12:30, Abschnitt „Verlauf“ aufgeklappt: „Bezahlt bar: 49,00 € von … (Beleg WIEN-1 Nr. 1266)“ steht oberhalb von „Eingecheckt“ und „Angelegt“; im selben Terminfenster steht trotzdem noch der Knopf „Kassieren“)

## Verkäufe ohne Termin und Anfragen im Verlauf

23. In der **Kassa** einen Gutschein oder Artikel ohne Termin bar verkaufen, dann den **Verlauf** unter **Heute**, **Zahlungen** ansehen.
Expected: Es steht „Bezahlt bar: … für <Ware> (Beleg …)“ ohne Sprung „Termin öffnen“; im Panel steht nur „Beleg anzeigen“.
Quelle: #054.1 (Verlauf F) · Stand: gesehen 30.11.2026

24. Im Verlauf nach dem Namen der Ware suchen, danach den Verkauf in der Kassa stornieren und erneut suchen.
Expected: Der Verkauf (und ein Storno dazu) steht in den Treffern.
Quelle: #054.2 (Verlauf F) · Stand: offen (Verkauf ohne Termin würde einen Beleg erzeugen, nicht ausgeführt)

25. Eine Test-Anfrage einspielen (Beispieldaten oder `/api/dev/mails`), dann in **Anfragen** eine Anfrage als erledigt markieren. Im **Verlauf** den Chip **Anfragen** wählen.
Expected: Es stehen „… eingegangen (Mail)“ und „Anfrage als erledigt markiert von <Person>“, ohne Text der Mail.
Quelle: #055.1 (Verlauf H) · Stand: offen (Test-Anfrage nicht eingespielt, kein Aufruf von /api/dev/mails)

26. Die Zeile öffnen (Enter) und **Anfrage öffnen** wählen.
Expected: Die Seite **Anfragen** zeigt die Anfrage.
Quelle: #055.2 (Verlauf H) · Stand: offen (Test-Anfrage und Mail-Eingang nicht möglich, ohne Mail zu versenden)

## Ausgabe und Tagessumme

27. **Ausgabe** › **Als Excel speichern** und **Als CSV speichern** wählen, mit den Filtern aus den Schritten 7 bis 9; danach als Rezeption anmelden.
Expected: Die Dateien enthalten dieselben Einträge wie die Liste, je geändertem Wert eine Zeile, keine Zeilen zu Gesundheitsdaten; „Gespeichert: …“ erscheint. Als Rezeption fehlt der Knopf **Ausgabe**.
Quelle: #160.9 (T-154) · Stand: offen (Ausgabe und Rollenwechsel zur Rezeption nicht ausgeführt: Speicherdialog und Zugangsdaten fehlen)

28. Als Inhaberin Standort Wien und **Heute** wählen und die Tagessumme mit der Kassa vergleichen.
Expected: Die Tagessumme im Tageskopf (dunkle Schrift, mindestens 14) stimmt mit den Zahlungen des Tages in der Kassa überein; ein Beleg mit mehreren Anzahlungen nennt in Zeile und Tagessumme die Summe der Anzahlungen. Als Rezeption ohne „Berichte mit Beträgen“ stehen die Zahlungszeilen, aber keine Tagessumme. Bei „Alle Standorte“ steht „· Wien Innere Stadt“ nie allein am Anfang einer Zeile, und „Alles zu diesem Termin“ zeigt bei gesetzter Uhrzeit alle Einträge des Termins.
Quelle: #160.10 (T-154) · Stand: offen (Heute, Wien: Tagessumme „Zahlungen 171,00 €“ passt zu den Belegen der Kassa (39 + 49 + 49 + 34, der Storno −49 zählt nicht mit); Rezeption, Anzahlungen und Zeilenumbruch bei „Alle Standorte“ nicht geprüft)

## Anfragen (Posteingang)

Start: Windows-App als Rezeption; ein Gast mit Mailadresse und zwei gebuchten Terminen an verschiedenen Tagen; Mails des Gastes über das Test-Postfach.

29. Eine Mail des Gastes „den zweiten Termin muss ich absagen“ einspielen, **Anfragen** öffnen und die Nachricht anklicken.
Expected: Über „Termin stornieren“ steht **Welcher Termin?** mit beiden Terminen; gewählt ist der frühere mit „(nächster Termin)“.
Quelle: #096.1 (Anfragen: späteren Termin absagen) · Stand: offen (Mails des Gastes nicht einspielbar, ohne Mail zu versenden)

30. Den späteren Termin wählen, **Termin stornieren** klicken und die Rückfrage bestätigen.
Expected: Die Rückfrage nennt Tag, Uhrzeit und Behandlung des späteren Termins. Nach dem Bestätigen steht „Termin storniert. Die Antwort wird neu entworfen.“; im Kalender ist der spätere Termin storniert, der frühere steht noch; der Antwortentwurf nennt den späteren Termin.
Quelle: #096.2, #096.3 (Anfragen: späteren Termin absagen) · Stand: offen

31. Vom Gast (Termin in den nächsten Tagen) eine Mail an das Test-Postfach schicken: „Hallo, ich muss meinen Termin leider verschieben, geht Dienstag nachmittags?“
Expected: In **Anfragen** steht die Nachricht mit „Prüfen“; der Hinweis nennt den Termin, darunter **Freie Zeiten zum Verschieben** mit bis zu drei Knöpfen „Auf … verschieben“, möglichst am Dienstagnachmittag.
Quelle: #106.1 (Posteingang: Verschiebungswunsch) · Stand: offen (Mails des Gastes nicht einspielbar, ohne Mail zu versenden)

32. Eine Zeit anklicken und in der Rückfrage **Verschieben** wählen.
Expected: „Termin auf … verschoben. Die Antwort wird neu entworfen.“; im Kalender liegt der Termin auf der neuen Zeit; der Entwurf an den Gast nennt die neue Zeit.
Quelle: #106.2 (Posteingang: Verschiebungswunsch) · Stand: offen

## Mit anderer Rolle

33. Als Rezeption anmelden und **Verlauf** öffnen.
Expected: Keine Chips „Dienstplan“ und „Zugänge“; Zahlungen sind sichtbar. Das Feld „Person“ steht, sobald außer „Ich“ noch jemand etwas getan hat, und nennt die Personen, die im Zeitraum etwas getan haben (Erwartung überholt: früher „kein Feld Person“, heute `HasPersonChoice`). „Dienstplan öffnen“ und „Zugang öffnen“ gibt es nicht.
Quelle: #050.6 (Verlauf B), #052.7 (Verlauf E) · Stand: offen (Rollenwechsel nicht ausgeführt: Zugangsdaten der Demo-Konten fehlen)

34. Als Rezeption ohne Buchungsrecht anmelden und einen Storno im **Verlauf** öffnen.
Expected: „Stornierung zurücknehmen“ ist gesperrt mit Hinweis auf das fehlende Recht.
Quelle: #051.6 (Verlauf C) · Stand: offen (Rollenwechsel nicht ausgeführt: Zugangsdaten der Demo-Konten fehlen)

35. Als Rezeption ohne Recht „Termine buchen“ anmelden und den **Verlauf** öffnen.
Expected: Der Chip **Zahlungen** und die Verkäufe fehlen.
Quelle: #054.3 (Verlauf F) · Stand: offen (Rollenwechsel nicht ausgeführt: Zugangsdaten der Demo-Konten fehlen)

36. Als Therapeutin ohne Recht „Termine buchen“ anmelden und den **Verlauf** öffnen.
Expected: Kein Chip **Anfragen**, keine Anfrage-Zeilen.
Quelle: #055.3 (Verlauf H) · Stand: offen (Rollenwechsel nicht ausgeführt: Zugangsdaten der Demo-Konten fehlen)

## Technische Prüfung (API)

Start: als Inhaberin angemeldet, Standort-Id aus `GET /api/v1/locations`; Aufrufe über die Scalar-Seite der API oder `curl` mit dem Sitzungs-Cookie.

37. `GET /api/v1/locations/{id}/history?take=20` aufrufen.
Expected: 20 Einträge, neueste zuerst, `nextBefore` gesetzt; Buchungen, Verschiebungen und Stornos tragen Gast, Behandlung und Person.
Quelle: #049.1 (Verlauf A) · Stand: offen (API-Aufruf ohne Sitzungs-Cookie nicht möglich, nicht ausgeführt)

38. Dieselbe Adresse mit `&before=<nextBefore>` wiederholen.
Expected: Die nächsten 20 Einträge ohne Doppelte und ohne Lücke.
Quelle: #049.2 (Verlauf A) · Stand: durch Test belegt: ActivityFeedTests.Seiten_mit_take_2_ueber_drei_Seiten_haben_weder_Luecke_noch_Doppelte

39. `?kinds=Paid&kinds=Deposit&kinds=ReceiptVoided` aufrufen.
Expected: Nur Zahlungen zum Termin („Bezahlt bar: … (Beleg … Nr. …)“, „Anzahlung …“, „Beleg … storniert …“), `seq` negativ.
Quelle: #049.3 (Verlauf A) · Stand: offen (API-Aufruf ohne Sitzungs-Cookie nicht möglich, nicht ausgeführt)

40. `?search=<Nachname eines Gastes>` und `?search=<Storno-Grund>` aufrufen.
Expected: Nur Einträge zu diesem Gast bzw. der Storno mit diesem Grund; Groß- und Kleinschreibung egal.
Quelle: #049.4 (Verlauf A) · Stand: durch Test belegt: ActivityFeedTests.Suche_trifft_Gast_Behandlung_Person_Storno_Grund_und_Belegnummer_ohne_Gross_und_Kleinschreibung

41. Als Rezeption anmelden und `?kinds=RosterChanged` aufrufen, danach ohne `kinds`.
Expected: 403 mit „… nur Inhaber und Manager.“; ohne `kinds` eine Seite ohne Dienstplan, Zugänge und Firmendaten.
Quelle: #049.5 (Verlauf A) · Stand: durch Test belegt: ActivityFeedTests.Rezeption_sieht_keinen_Dienstplan_bekommt_bei_gemischter_Anfrage_200_und_bei_nur_verbotenen_Arten_403

## Gestrichen

- #053 alle Schritte (Verlauf D, Hilfe zur Seite „Verlauf“): abgeschlossen ☑

Result: ☐
