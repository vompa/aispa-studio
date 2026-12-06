# Handtests: Team und Wochenplan

Start: `dotnet run --project src/AispaStudio.AppHost` mit Beispieldaten, im Aspire-Dashboard die Ressource `windows-app` starten, als Inhaberin anmelden, Standort Graz Zentrum, **Verwaltung** › **Team** öffnen. Abweichungen: Schritt 35 mit Druckdialog von Windows, Schritt 37 mit anderen Konten (Standortleitung, Rezeption), Schritte 38 und 39 am Handy bzw. im Browser.

## Ansichten

1. Die Leiste über der Fläche ansehen.
Expected: Sie zeigt fünf Ansichten in einer Zeile: Personen, Wochenplan, Zeiten, Lohn, Rechte und Zuständigkeiten. „Anträge“, „Wer darf was?“ und „Zuständigkeiten“ stehen dort nicht mehr.
Quelle: #093.1 (T-066) · Stand: gesehen 29.11.2026

## Personenkarte

2. **Personen** wählen und eine Person mit Zugang öffnen (z. B. Lena Huber). Nacheinander **Profil**, **Arbeitszeit** und **Lohn und Akte** anklicken.
Expected: Die Karte beginnt beim Bereich „Profil“. Über den Bereichen stehen fünf Kacheln: Nächster Dienst, Diese Woche, Resturlaub, Offene Anträge, Zertifikate. Die Schiene zeigt drei Bereiche: Profil, Arbeitszeit, Lohn und Akte (einen Bereich „Übersicht“ gibt es seit T-109 nicht mehr, siehe `src/AispaStudio.Desktop/Views/PersonCardView.axaml`). Rechts im Kopf steht **Verlauf**. **Profil** zeigt Stammdaten, Zugang und Rolle, Qualifikationen und Zuständigkeiten. **Arbeitszeit** zeigt Dienstplan und Abwesenheit mit Urlaubskonto und Kalenderdatei, darunter die Zeiten. **Lohn und Akte** zeigt Lohn, Personalakte, Regelungen und Vollmachten. Mit den Pfeiltasten lässt sich zwischen den Bereichen wechseln.
Quelle: #081.1, #081.2 (T-065) · Stand: gesehen 30.11.2026 (Daniel Url: fünf Kacheln, drei Bereiche Profil, Arbeitszeit, Lohn und Akte, „Verlauf“ rechts im Kopf; Profil, Arbeitszeit mit Urlaubskonto, Kalenderdatei und Regelarbeitszeit/Zeiten, Lohn und Akte mit Lohn, Personalakte, Regelungen und Vollmachten; Pfeiltasten bewegen nur den Fokus in der Schiene, gewechselt wird erst mit Enter)

3. Die Kachel **Resturlaub** anklicken, danach die Kachel **Zertifikate**.
Expected: Resturlaub wechselt zu **Arbeitszeit** und zeigt das Urlaubskonto. Zertifikate wechselt zu **Profil** und rollt zu den Zuständigkeiten.
Quelle: #081.3, #081.4 (T-065) · Stand: gesehen 30.11.2026

4. Die Kachel **Offene Anträge** anklicken.
Expected: Der Wochenplan öffnet sich mit der Seitenleiste **Anträge** (für eine Person mit offenem Antrag noch nicht gesehen).
Quelle: #081.5 (T-065) · Stand: gesehen 30.11.2026

5. Zur Person zurückkehren und **Verlauf** im Kopf der Karte klicken. **Esc** drücken, die Leiste ein zweites Mal öffnen und mit dem Kreuz schließen.
Expected: Rechts öffnet sich eine Seitenleiste über der Karte mit den Verläufen von Zugang, Dienstplan, Personalakte, Regelungen und Zuständigkeiten. Nach **Esc** schließt die Leiste und der Fokus kehrt zur Schaltfläche **Verlauf** zurück.
Quelle: #081.6 (T-065) · Stand: gesehen 30.11.2026

6. Aus einer anderen Stelle der App (z. B. aus der Kassa oder der Shell) einen Sprung in die Personalakte einer Person auslösen, wo es einen solchen Sprung gibt.
Expected: Die Karte öffnet im Bereich **Lohn und Akte** und rollt zum Abschnitt **Personalakte**.
Quelle: #081.7 (T-065) · Stand: offen

7. Im Bereich **Profil** bei **Vollständiger Name** einen Buchstaben anhängen und unten **Speichern** klicken oder Strg+S drücken. Danach im Bereich **Lohn und Akte** einen Eintrag der Personalakte ändern.
Expected: „Gespeichert.“ erscheint, der Name steht in der Liste. Wechselt man ohne Speichern zu einer anderen Person, fragt die App „Änderungen speichern?“. Bei einer Änderung in Lohn und Akte ist die Speichern-Leiste unten aktiv und gilt für Lohn und Akte zusammen.
Quelle: #081.8, #081.9 (T-065) · Stand: offen (Daniel Url: Name um „x“ ergänzt, Strg+S: „Gespeichert“, Name „Daniel Urlx“ in der Liste; beim Wechsel zu einer anderen Person fragt die App „Änderungen speichern?“ mit Speichern, Verwerfen, Abbrechen; danach Name zurückgestellt; eine Änderung in Lohn und Akte nicht geprüft)

8. Bei der Person den Bereich **Arbeitszeit** öffnen und die Tabelle des Wochenplans ansehen.
Expected: Dieselben Chips auf der Kartenfläche ohne zweite Karte; die Tabelle lässt sich waagrecht verschieben. Der Streifen für heute liegt unter dem Kopf von heute.
Quelle: #126.5 (T-100) · Stand: gesehen 29.11.2026

## Urlaubskonto (Karte der Person, Bereich Arbeitszeit)

9. Eine Person wählen und den Bereich **Arbeitszeit** öffnen.
Expected: Unter der Woche steht „Urlaubskonto“ mit dem laufenden Jahr; ohne Anspruch steht bei „Rest“ ein Strich, und die Zeile darunter sagt, dass kein Anspruch eingetragen ist.
Quelle: #080.1 (Urlaubskonto) · Stand: gesehen 30.11.2026 (Urlaubskonto 2026 unter der Woche; bei „Rest“ ein Strich, darunter „Für 2026 ist kein Anspruch eingetragen, darum steht kein Rest da.“)

10. Bei **Anspruch (Tage)** 25 und bei **Übertrag aus dem Vorjahr** 2,5 eintragen, **Urlaubskonto speichern** klicken.
Expected: „Gespeichert.“ erscheint, bei „Rest“ steht 27,5 Tage abzüglich der schon eingetragenen Urlaubstage.
Quelle: #080.2 (Urlaubskonto) · Stand: gesehen 30.11.2026 (Anspruch 25, Übertrag 2,5: „Gespeichert“, Rest 27,5 Tage; danach wieder geleert und gespeichert)

11. In der Woche darüber einen künftigen Arbeitstag der Person anklicken, **Urlaub** wählen, **Sofort gültig, ohne Veröffentlichen** anhaken und speichern. Dasselbe an einem Wochentag, an dem die Person laut Stammdaten nicht arbeitet.
Expected: Am Arbeitstag steigt „Geplant“ um 1 Tag und „Rest“ sinkt um 1 Tag. Am freien Wochentag bleiben „Geplant“ und „Rest“; die Zeile darunter nennt „1 Urlaubseintrag an einem anderen Wochentag zählt nicht.“
Quelle: #080.3, #080.4 (Urlaubskonto) · Stand: gesehen 30.11.2026 (Daniel Url: Urlaub am Di 1.12. mit „Sofort gültig“: Geplant 1 Tag, Rest 26,5; Urlaub am So 6.12.: Zeile „1 Urlaubseintrag an einem anderen Wochentag zählt nicht.“; beide Einträge danach auf Wochenarbeitszeit zurückgestellt)

12. Mit dem Pfeil **Vorheriges Jahr** blättern und wieder zurück.
Expected: Das Konto zeigt das Vorjahr mit leerem Anspruch; zurückgeblättert stehen 25 und 2,5 wieder da.
Quelle: #080.5 (Urlaubskonto) · Stand: gesehen 30.11.2026 (Vorheriges Jahr: Urlaubskonto 2025 mit leerem Anspruch, zurück: 25 und 2,5)

## Zeiten

13. Oben **Zeiten** wählen, Standort und Woche wählen und in der Zeile einer Person die Zelle eines Tages anklicken.
Expected: Die Zeiten des Tages öffnen sich mit „Soll … · Ist … · Pause …“ und dem Abschnitt „Zeit nachtragen“ mit Beginn, Ende und „Grund (wird protokolliert)“. Bei einem Tag ohne Zeiten steht das Formular gleich offen (Erwartung am 30.11.2026 angepasst; der Knopf „Zeit nachtragen“ ist bei vorhandenen Zeiten einzeln da).
Quelle: #001.3 (T-015) · Stand: gesehen 30.11.2026

14. **Zeit nachtragen** wählen, Beginn und Ende eintragen, bei **Grund (wird protokolliert)** „laut Stundenzettel“ eintragen und mit **Speichern** sichern; zuvor einmal ohne Grund speichern.
Expected: Der Abschnitt steht im Tag. Ohne Grund erscheint „Grund angeben.“ am Feld, der Fokus steht im Feld und nichts wird gespeichert (so am 30.11.2026 gesehen). Das Speichern mit Grund ist noch nicht ausgeführt.
Quelle: #001.4 (T-015) · Stand: offen („Speichern“ ohne Grund: „Grund angeben.“ am Feld, nichts gespeichert; Speichern mit Grund „laut Stundenzettel“ nicht ausgeführt, weil ein protokollierter Zeiteintrag sich nicht zurücknehmen lässt)

## Wochenplan: Kopfzeile und Aufbau

15. **Wochenplan** wählen. Mit **›** vier Wochen vorblättern (auch über einen Wechsel von einstelligen zu zweistelligen Tagen), danach mit **‹** zurück; dabei einmal eine Datei über **Ausgabe** speichern.
Expected: **Standort**, **Anträge** (liegen offene Anträge vor, steht ihre Zahl daneben; sonst fehlt die Zahl), **Ausgabe** und das Fragezeichen stehen in einer Zeile und bleiben an derselben Stelle; die Oberkante der Tabelle springt nicht. Die Meldung „Gespeichert: …“ erscheint unten und verschiebt nichts. Bei 1100 × 680 ist die Zeile mit Standort, ‹, „Diese Woche“, ›, Wochenangabe, „Anträge“, „Ausgabe“ und Fragezeichen vollständig sichtbar (so am 30.11.2026 gesehen).
Quelle: #093.2, #129.1 (T-066, T-101) · Stand: offen (vier Wochen mit › vor und mit ‹ zurück: Zeile mit Standort, Anträge, Ausgabe und Fragezeichen bleibt an derselben Stelle, die Oberkante der Tabelle springt nicht; Datei über „Ausgabe“ speichern nicht, weil der Windows-Speicherdialog nicht bedient wird; 1100 × 680 nicht geprüft)

16. Das Fenster auf die Mindestgröße 1100 × 680 ziehen, eine Woche mit mehreren Diensten ansehen (auch bei einer Person mit Dienst an einem anderen Standort mit langem Namen) und die Leiste **Anträge** öffnen.
Expected: Alle sieben Tage und die Zeile „Besetzung“ sind ohne waagrechten Rollbalken zu sehen; nichts ist abgeschnitten, ein gekürzter Standort endet mit „…“. Die Zeit eines geplanten (fetten) Dienstes darf in zwei Zeilen umbrechen. Die Leiste liegt rechts über dem Raster, das Raster behält seine Breite und lässt sich unter der geschlossenen Leiste weiter bedienen; beide Knöpfe jedes Antrags stehen vollständig in der Leiste.
Quelle: #126.1 (T-100), #093.6 (T-066) · Stand: offen

17. In der Woche von heute den Kopf der Spalte von heute und die Fläche dahinter ansehen, im dunklen Farbschema ebenso. In einer anderen Woche nachsehen.
Expected: Der Kopf heißt „Heute · <Wochentag Datum>“ (mit dem Datum von heute), die helle Fläche reicht durchgehend vom Kopf bis zur Zeile „Besetzung“ ohne Lücke; der Chip in dieser Spalte hebt sich von der Fläche ab und ist auch im dunklen Schema als Chip erkennbar. In einer anderen Woche ist nichts hervorgehoben.
Quelle: #126.2 (T-100), #018.2 (T-039) · Stand: gesehen 30.11.2026

18. Einen Dienst an einem anderen Standort ansehen und den Mauszeiger auf den Standort halten.
Expected: Der Dienst hat keine graue Fläche, in der zweiten Zeile stehen Ortssymbol und Standort; der Tooltip nennt den vollen Namen.
Quelle: #126.3 (T-100) · Stand: gesehen 29.11.2026

## Wochenplan: Farbschema

19. Den Farbschema-Knopf in der Leiste so oft drücken, bis Dunkel gewählt ist (die Reihenfolge ist System, Hell, Dunkel). Den Wochenplan ansehen, danach mit **Tab** durch eine Zeile gehen.
Expected: Die Dienst-Chips sind dunkel getönt, die Zeit steht klar lesbar in heller Schrift; Entwurf (gestrichelter Rand) und Abwesenheitsbalken sehen aus wie zuvor. Chips, Balken, „Frei“ und „Besetzung“ sind gut lesbar. Die Chips tragen keine Personenfarbe mehr, die steht als Punkt vor dem Namen (`RosterPlanView.axaml`, Erwartung „in der Farbe der Person“ überholt). In der Zelle mit Standort gibt es nur einen Tab-Stopp (die Zelle), keinen zweiten für den Standort.
Quelle: #018.1 (T-039), #126.6 (T-100) · Stand: gesehen 30.11.2026 (Dunkel: Chips dunkel getönt, Zeit klar lesbar, Personenfarbe als Punkt vor dem Namen; Tab geht durch eine Zeile mit einem Stopp je Zelle, auch bei den Zellen mit Standort; Entwurf und Abwesenheit waren in der Woche nicht vorhanden)

20. Den Knopf weiter drücken, bis System gewählt ist, dann das Windows-Schema auf Hell stellen und danach wieder auf Dunkel.
Expected: Die Chips folgen dem Windows-Schema ohne Neustart (hell bei Hell, dunkel bei Dunkel), die Zeit bleibt lesbar. Der alte Wortlaut „Personenfarbe zu Weiß aufgehellt“ entfällt, weil die Chips keine Personenfarbe tragen.
Quelle: #018.3, #018.4 (T-039) · Stand: offen (Knopf auf „System“ gestellt, Windows-Schema nicht umgestellt, weil das eine Einstellung des Rechners ändert)

## Wochenplan: Tag planen

21. Auf die Zelle einer Person in der oberen Hälfte der Tabelle klicken, danach eine Zelle in der Spalte Sonntag, danach ohne zu schließen auf eine andere Zelle.
Expected: Der Tag öffnet sich als Feld direkt unter der Zelle (nicht unter der Tabelle), mit Schatten, höchstens etwa 560 breit und ganz im sichtbaren Bereich. In der Spalte Sonntag rutscht das Feld nach links, sodass es nicht über den Rand der Karte hinausragt. Bei der anderen Zelle wechselt das Feld zum neuen Tag und steht unter der neuen Zelle.
Quelle: #002.1, #002.2, #002.3 (T-017) · Stand: gesehen 29.11.2026

22. Einen Dienst ändern und Strg+S drücken.
Expected: Die Meldung „Gespeichert“ bzw. „Als Entwurf gespeichert“ erscheint als Toast unten, nicht als Text unter den Knöpfen (Erwartung am 29.11.2026 angepasst); das Feld bleibt innerhalb der Karte.
Quelle: #002.4 (T-017) · Stand: gesehen 30.11.2026 (Dienst von Daniel Url Di 1.12. auf 19:30 geändert: Strg+S zeigt zuerst die Sonderregelung „Keine Ersthelferin im Dienst“, nach „Trotzdem speichern“ erscheint „Als Entwurf gespeichert“ als Toast unten; danach verworfen)

23. Eine Zelle in der ersten und in der letzten Spalte anklicken, das Feld mit **Schließen** schließen, danach erneut öffnen und mit **Esc** schließen.
Expected: Das Feld zum Planen öffnet sich direkt unter der Zelle und ist vollständig sichtbar. **Schließen** lässt das Feld verschwinden, die Zeilen darunter sind wieder frei. Mit **Esc** schließt es ebenfalls und der Fokus kehrt zur Zelle zurück.
Quelle: #126.4 (T-100), #002.5 (T-017) · Stand: gesehen 30.11.2026 (Esc schließt den Tag, die Zelle trägt den Fokusrahmen; am 29.11.2026 noch nicht bestanden)

## Wochenplan: Anträge

24. In der Werkzeugleiste **Anträge** klicken, danach **Esc** drücken, die Leiste ein zweites Mal öffnen und mit dem Kreuz schließen.
Expected: Rechts öffnet sich eine Seitenleiste „Anträge“ über dem Wochenraster, mit Fragezeichen und Kreuz im Kopf. Jeder Antrag zeigt Person, Art, Zeitraum, Anmerkung und darunter **Ablehnen** und **Genehmigen**; ohne Anträge steht „Es gibt keine offenen Anträge.“ (so gesehen). Der Fokus steht in der Leiste; F6 erreicht sie als eigenen Bereich. Nach **Esc** schließt die Leiste und der Fokus steht wieder auf **Anträge**.
Quelle: #093.3, #093.4 (T-066) · Stand: offen (Graz: Leiste „Anträge“ rechts mit Fragezeichen und Kreuz, „Es gibt keine offenen Anträge.“; Esc schließt und der Fokus steht wieder auf „Anträge“, Kreuz schließt; ein Antrag mit Ablehnen/Genehmigen und F6 nicht gesehen)

25. Die Leiste öffnen und einen Antrag mit **Genehmigen** bestätigen.
Expected: Die Meldung nennt die genehmigte Abwesenheit, der Antrag verschwindet, die Zahl am Knopf sinkt um eins, und der Wochenplan zeigt die Abwesenheit.
Quelle: #093.5 (T-066) · Stand: offen (in Graz gibt es keine offenen Anträge; Genehmigen nicht möglich)

## Wochenplan: Besetzung über den Tag

26. Unter der Zeile **Besetzung** den Abschnitt **Besetzung über den Tag** ansehen; die Spalten mit denen des Plans darüber vergleichen.
Expected: Je Tag eine Spalte, genau unter den Tagen des Plans; eine Zeile je volle Stunde von der frühesten Öffnung bis zum spätesten Schluss der Woche (Beschriftung „10–11“). Die Spalte von heute läuft als helle Fläche bis ans Ende der Matrix durch. Die Seite rollt senkrecht, wenn sie höher ist als das Fenster; die Matrix hat keinen eigenen Rollbalken.
Quelle: #130.1 (T-102) · Stand: gesehen 30.11.2026

27. Eine Stunde suchen, in der eine Person Dienst hat, und eine, in der der Standort geöffnet ist, aber niemand Dienst hat. Einen Dienst von 10:00 bis 10:20 Uhr (unter 30 Minuten) planen, einen Dienst an einem anderen Standort und einen Urlaubstag eintragen, dann den Entwurf eines Dienstes planen.
Expected: Die erste Zelle zeigt die Zahl der Personen am Standort. Die zweite trägt eine gelbe Fläche, ein Warndreieck und „0“ (nicht nur Farbe). Der Dienst unter 30 Minuten in der Stunde ändert die Zahl nicht. Dienst an einem anderen Standort und Abwesenheit ändern die Zahlen nicht; der Entwurf zählt mit, solange der Plan ihn zeigt. Am 30.11.2026 gab es in Graz keine Stunde mit Öffnung ohne Dienst; gesehen wurden 2 bis 4 Personen je Stunde, ein Dienst am anderen Standort zählte nicht mit.
Quelle: #130.2, #130.4 (T-102) · Stand: offen (Besetzung über den Tag: je Stunde 1 bis 4 Personen in Graz, keine Stunde mit Öffnung ohne Dienst; die Pläne mit Dienst unter 30 Minuten, anderem Standort, Urlaub und Entwurf nicht angelegt, um den Dienstplan nicht zu verändern)

28. Einen Tag ohne Öffnungszeit (Ruhetag) und einen Tag mit Schließzeit (Betriebsurlaub oder Feiertag) ansehen.
Expected: Die Zellen sind grau ohne Zahl und ohne Warndreieck; es gibt dort keine Lücke. (Am 30.11.2026 teilweise gesehen: Montag und Sonntag ohne Zahl und Warndreieck, ob Montag Ruhetag ist, blieb offen; die Montagszellen haben in Dunkel eine dunkle Fläche mit Rahmen und sehen anders aus als die Sonntagszellen.)
Quelle: #130.3 (T-102) · Stand: offen (Montag und Sonntag zeigen in der Matrix keine Zahl und kein Warndreieck; ob Montag Ruhetag ist und ein Feiertag, nicht geprüft)

29. Mit dem Screenreader (Sprachausgabe von Windows) eine Zelle der Matrix anwählen.
Expected: Die Ansage nennt Tag, Stunde und Besetzung, z. B. „Mi. 25.11., 18 bis 19 Uhr: 1 Person im Dienst“, bei einer Lücke „niemand im Dienst“, außerhalb der Öffnung „geschlossen“. Die Zellen sind nicht anklickbar.
Quelle: #130.5 (T-102) · Stand: offen (Sprachausgabe nicht gestartet)

30. Bei einem Standort ohne eingetragene Öffnungszeiten den Wochenplan öffnen, dann eine Person öffnen (Bereich **Arbeitszeit**, **Dienstplan und Abwesenheit**) und das Fragezeichen am Zwischentitel anklicken.
Expected: Im Wochenplan steht statt der Matrix ein Satz mit dem Weg zu den Öffnungszeiten. Der Satz lautet im Code „… Stammdaten › Standorte & Räume.“ (`RosterPlanViewModel.Staffing.cs:26`); die Maske liegt heute unter **Verwaltung** › **Betrieb** › **Standorte & Räume** (Wortlaut prüfen). Auf der Karte der Person fehlt der Abschnitt. Das Fragezeichen öffnet die Hilfe „Besetzung über den Tag“.
Quelle: #130.6 (T-102) · Stand: offen

## Wochenplan: Ausgabe

31. **Ausgabe** mit der Maus öffnen, mit **Esc** schließen. Danach den Knopf per **Tab** anwählen, mit **Enter** öffnen, mit den Pfeiltasten alle Einträge durchgehen und mit **Esc** schließen.
Expected: Das Menü liegt über dem Plan, rechtsbündig unter dem Knopf (auch bei 1100 px ganz im Fenster), und schiebt die Tabelle nicht. Es hat die Gruppen „Aushang · veröffentlichter Stand“ (**Drucken …**, **Als PDF speichern**) und „Liste · mit Entwürfen“ (Dienstplan und Abwesenheiten je als Excel und CSV). Die Pfeile überspringen die Überschriften; nach **Esc** liegt der Fokus wieder auf **Ausgabe**.
Quelle: #129.2 (T-101) · Stand: offen (Maus: Menü rechtsbündig unter „Ausgabe“, Gruppen „Aushang“ und „Liste“; Enter öffnet es, Pfeile überspringen die Überschriften, nach Esc kehrt der Fokus auf „Ausgabe“ zurück; bei 1100 px Fensterbreite nicht geprüft)

32. Bei der Person im Bereich **Arbeitszeit** **Ausgabe** ansehen.
Expected: Der Knopf steht am rechten Rand der Wochenzeile; das Menü hat nur die Gruppe „Liste · mit Entwürfen“, keinen Aushang.
Quelle: #129.6 (T-101) · Stand: gesehen 30.11.2026

33. Nacheinander **Als PDF speichern**, den Dienstplan als Excel, als CSV und die Abwesenheiten als Excel speichern, jeweils im Speicherdialog bestätigen und die Datei öffnen.
Expected: Nach jedem Speichern erscheint die Meldung „Gespeichert: <Dateiname>“, die Kopfzeile bleibt unverändert. Das PDF (Aushang) enthält nur veröffentlichte Dienste und hat die Personen als Zeilen und die Tage als Spalten; die Listen enthalten auch Entwürfe. Im Dienstplan als Excel trägt die erste Spalte die Überschrift „Tag“ mit sieben Zeilen „Mo. …“ bis „So. …“, rechts davon steht je Person eine Spalte mit dem Namen im Kopf in der Reihenfolge des Wochenplans, ganz rechts „Besetzung“, ganz unten die Zeile „Stunden“. Als CSV derselbe Aufbau, die Umlaute stimmen. Gilt für eine Woche mit Diensten in mindestens zwei Wochen; Speicherdialog, Excel und PDF-Betrachter waren am 30.11.2026 nicht bedienbar.
Quelle: #129.4 (T-101), #125.1, #125.3, #125.4 (T-103) · Stand: offen

34. In der exportierten Liste einen Dienst an einem anderen Standort und einen Urlaub in der Woche prüfen.
Expected: Der Dienst am anderen Standort trägt den Standortnamen in der Zelle und zählt nicht in „Besetzung“; Urlaub steht als Text in der Zelle und zählt ebenfalls nicht.
Quelle: #125.2 (T-103) · Stand: offen

35. **Ausgabe** › **Drucken …** wählen, im Druckdialog von Windows **Abbrechen** klicken.
Expected: Der Druckdialog von Windows öffnet sich nach ein bis zwei Sekunden (Ausrichtung **Querformat** wählbar), unten steht kurz „Druckdialog geöffnet“; nach **Abbrechen** ist nichts gedruckt und der Wochenplan unverändert.
Quelle: #129.3 (T-101) · Stand: Sonderumgebung: Drucker

## Rechte und Zuständigkeiten

36. **Rechte und Zuständigkeiten** wählen.
Expected: Die Seite zeigt einen gemeinsamen Abschnitt „Wer darf was, wer ist zuständig?“ mit Filtern (z. B. „Alle“, „Unbesetzt“, „Schaltet etwas frei“) und einer Tabelle mit Wirkung und Personen, mit Zwischentitel und Fragezeichen. Die Liste der Personen fehlt. (Erwartung am 29.11.2026 angepasst: zwei getrennte Abschnitte „Wer darf was?“ und „Zuständigkeiten“ gibt es nicht mehr, siehe `RightsTableViewModel.cs:66`; Zwischentitel und Fragezeichen noch nicht geprüft.)
Quelle: #093.8 (T-066) · Stand: gesehen 30.11.2026 (Seite „Wer darf was, wer ist zuständig?“ mit Fragezeichen, Filtern „Alle 15“, „Unbesetzt 12“, „Schaltet etwas frei 2“ und Tabelle mit Wirkung und Personen, keine Personenliste)

## Rollen

37. Als Rezeption und als Standortleitung (z. B. Wien) anmelden und **Team** öffnen. Die Karte derselben Person aufrufen. Als Inhaberin und Manager die Bereiche der Karte ansehen.
Expected: Die Rezeption sieht nur den Wochenplan, keine Personenkarte (den Bereich „Arbeitszeit“ gibt es für sie nicht), keine Reiter „Personen“ und „Zeiten“, keine Schaltfläche **Ausgabe**, keine Schaltfläche **Anträge** und kein **Rechte und Zuständigkeiten**; das Fragezeichen steht rechtsbündig. Die Standortleitung sieht Wochenplan und Zeiten, in **Ausgabe** nur die Gruppe „Aushang“, die Schaltfläche **Anträge**, aber nicht **Rechte und Zuständigkeiten**, und von der Karte nur die Bereiche, für die sie das Recht hat. Inhaberin und Manager sehen alle drei Bereiche der Karte. Es gibt keinen ausgegrauten Aushang für die Rezeption (so am 30.11.2026 gesehen).
Quelle: #129.5 (T-101), #093.9 (T-066), #081.10 (T-065), #080.6 (Urlaubskonto) · Stand: offen (Rollenwechsel nicht ausgeführt, weil die Zugangsdaten der Demo-Konten dem Test nicht vorliegen)

## Handy und technische Prüfung

38. Browser in Handybreite (z. B. 390 px), die Adresse des Spas mit `/mein-tag/` öffnen, als Mitarbeiterin (Therapeutin) anmelden und „Mein Tag“ ansehen (Kopf und Tagesliste).
Expected: Der Tag mit den Terminen ist zu sehen, aber keine Stempeluhr und kein Hinweis „Zeiterfassung braucht eine Verbindung.“ steht da.
Quelle: #001.1 (T-015) · Stand: Sonderumgebung: Handy

39. Technisch: In der Browser-Entwicklerleiste (Netzwerk) die Seite „Mein Tag“ neu laden.
Expected: Es gibt keinen Aufruf von `/api/v1/time/me` (im Web-Code `web/src/myday` gibt es keinen Aufruf; die Erwartung nannte `/api/time/me`). Seit 06.12.2026 gibt es die Stempel-Endpunkte nicht mehr ([ADR 0031](../../entscheidungen/0031-zeiterfassung-abschnitte-mit-protokoll.md), Nachtrag); ein Aufruf liefe ins Leere.
Quelle: #001.2 (T-015) · Stand: Sonderumgebung: Browser

## Gestrichen

- #093.7 (T-066): doppelt zu Schritt 4 (#081.5, gleiche Handlung: Kachel „Offene Anträge“ öffnet den Wochenplan mit der Seitenleiste „Anträge“)

Result: ☐
