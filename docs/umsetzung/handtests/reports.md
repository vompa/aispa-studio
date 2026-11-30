# Handtests: Zahlen und Berichte

Start: `dotnet run --project src/AispaStudio.AppHost` mit Beispieldaten, im Aspire-Dashboard die Ressource `windows-app` starten, als Inhaberin anmelden, Standort Graz Zentrum, **Verwaltung** › **Zahlen** › **Berichte** öffnen. Abweichungen stehen am Abschnitt (Claude-Schlüssel für die KI-Abschnitte: `dotnet user-secrets set "Ai:Claude:ApiKey" "<schlüssel>" --project src/AispaStudio.Api`, danach neu starten).

## Kopf des Berichts

1. **Zahlen** öffnen, den Reiter **Berichte** wählen und den Kopf ansehen.
Expected: **Zahlen** hat die Reiter Berichte, Tagesstart, Mein Tag, Hygiene und Betriebsinfo; unter ihnen steht keine zweite Schiene. Der Abschnitt „Management“ zeigt rechts in einer Linie **Ausgabe**, **Mit KI auswerten** (Pille „KI“) und das Fragezeichen; es gibt keinen Knopf „Exportieren“ und keine eigene Knopfreihe für Drucken, PDF und Mail. Zeitraum, **Von**, **Bis** und **Vergleichen mit** stehen in einer Zeile; „Mit anderen Spas vergleichen“ ist der Reiter „Vergleich mit anderen Spas“ im Bericht. Im Kopf der Maske steht nur **Standort**.
Quelle: #084.1 (T-063), #134.1 (T-104) · Stand: gesehen 30.11.2026

2. **Ausgabe** öffnen.
Expected: Das Menü zeigt **Drucken …**, **Als PDF speichern**, **Per Mail senden …**, einen Trenner, **Bericht (Excel)**, **Bericht (Word)**, **Kennzahlen (CSV)**, einen Trenner und das Kästchen **Wochen- und Monatsbericht per Mail**. Es liegt über der Seite und schiebt nichts.
Quelle: #134.2 (T-104), #132.1 (T-095) · Stand: gesehen 30.11.2026

3. Im Feld **Zeitraum** nacheinander **Dieser Monat**, **Letzter Monat**, **Dieses Quartal**, **Dieses Jahr** und **Letzte 12 Monate** wählen.
Expected: Von und Bis ändern sich passend (Letzter Monat ist der ganze Vormonat, Letzte 12 Monate endet heute); der Bericht lädt jedes Mal neu. Reicht Bis bis heute, steht „Heute läuft noch, die Zahlen können sich ändern.“, beim Letzten Monat nicht (Erwartung überholt: früher „Heute ist noch nicht abgeschlossen …“). Bei **Dieser Monat** steht rechts neben den Reitern „Vergleichszeitraum …“ und der Hinweis „Heute läuft noch …“, nicht unter dem Zeitraum (Erwartung überholt?).
Quelle: #128.1 (T-093), #134.5 (T-104) · Stand: gesehen 30.11.2026 (Letzter Monat 01.10.–31.10. ohne „Heute läuft noch“, Dieses Quartal 01.10.–30.11., Dieses Jahr 01.01.–30.11., Letzte 12 Monate 01.12.2025–30.11.2026, jeweils mit „Heute läuft noch, die Zahlen können sich ändern.“; „Vergleichszeitraum …“ und Hinweis stehen rechts neben den Reitern)

4. **Zeitraum** auf **Letzter Monat** stellen, dann **Bis** (oder **Von**) von Hand um einen Tag ändern.
Expected: Zeitraum, Von und Bis stehen in einer Zeile. Nach der Änderung von Hand zeigt **Zeitraum** „Eigener Zeitraum“, nie ein leeres Feld (Erwartung überholt: früher Platzhalter „Schnellwahl“).
Quelle: #128.2 (T-093), #134.4 (T-104) · Stand: gesehen 30.11.2026

5. **Vergleichen mit** nacheinander auf **Zeitraum davor**, **Vormonat** und **Vorjahr** stellen.
Expected: Rechts neben den Reitern nennt „Vergleichszeitraum …“ den Zeitraum (Vormonat: derselbe Abschnitt, bei einem ganzen Monat der ganze Vormonat; Vorjahr: derselbe Zeitraum im Vorjahr). Die Kacheln schreiben „Vorperiode“, „Vormonat“ bzw. „Vorjahr“ und die Werte ändern sich.
Quelle: #128.3 (T-093) · Stand: gesehen 30.11.2026

6. **Vergleichen mit** auf **Vorjahr** stellen (die Beispieldaten beginnen am 30.09.2026).
Expected: Der Hinweis „Vergleich reicht vor den Beginn der Aufzeichnung am 30.09.2026: Die Vorperiode ist unvollständig.“ erscheint.
Quelle: #127.5 (T-092) · Stand: gesehen 30.11.2026

7. Beim Feld **Vergleichen mit** auf das Fragezeichen klicken.
Expected: Die Hilfe öffnet sich beim Abschnitt „Vergleichen mit“ des Themas „Kennzahlen im Management ansehen“ und nennt Zeitraum davor, Vormonat, Vorjahr und die Prozentpunkte. Das Fragezeichen steht in einer Linie mit dem Feld und verdeckt nichts.
Quelle: #135.1 (T-097) · Stand: gesehen 29.11.2026

8. Das Fenster auf die kleinste Größe ziehen und „KI und Hilfe“ öffnen.
Expected: Die fünf Reiter stehen in einer Zeile; der Standort rutscht rechtsbündig darunter.
Quelle: #084.6 (T-063) · Stand: gesehen 30.11.2026 (Mindestgröße des Fensters 1100 × 680 mit „KI und Hilfe“ offen: fünf Reiter in einer Zeile, Standort rechtsbündig darunter; Abweichung dabei: der Text „Vergleichszeitraum … / Vergleich reicht vor den Beginn …“ wird in eine so schmale Spalte gequetscht, dass er mit einem Wort je Zeile umbricht und die Zeile „Management“ weit nach unten schiebt)

9. Im Kopf der Maske den **Standort** wechseln (zum Beispiel auf Wien Innere Stadt).
Expected: Beide Abschnitte zeigen den neuen Standort: das Management die Zahlen des Standorts, die Pflichtberichte „Kassa WIEN-1 (AT)“ und die Arbeitszeitliste des Standorts.
Quelle: #084.4 (T-063) · Stand: gesehen 30.11.2026

## Überblick und Kacheln

10. Das Fenster zwischen 1100 und 2000 Pixel Breite ziehen und den Überblick und den Reiter Umsatz betrachten.
Expected: Die Karten und Kacheln füllen die Breite in gleich breiten Spalten, nichts ist abgeschnitten, kein Wert ist gekürzt (nur lange Behandlungsnamen in den Balken enden mit „…“, der Wert daneben ist vollständig). Die Karte „Standorte“ erscheint nur, wenn mindestens zwei Standorte einen Bericht haben.
Quelle: #159.1 (T-152) · Stand: gesehen 30.11.2026

11. Die Kacheln ansehen.
Expected: Jede Kachel mit Vergleichswert zeigt unter dem Wert die Veränderung als Pille mit Pfeil („↓ 33 %“, bei Quoten „↑ 1,6 Prozentpunkte“, gleiche Werte „→ unverändert“): ungünstig orange, günstig grün, ohne Richtung grau (mehr Umsatz und weniger No-Shows sind besser). Darunter steht klein der gewählte Vergleich („Vormonat …“, bei „Zeitraum davor“ „Vorperiode …“). Keine Kachel ist grün gefüllt, es gibt kein einzelnes Warnzeichen (Erwartung „Haken und grüne Fläche, Warnzeichen“ überholt). „Offene Gutscheine“ und „Offene Anfragen“ haben keinen Vergleich. Pfeil und Text sagen dasselbe wie die Farbe. Erlöskonto und Zahlungsart stehen nebeneinander.
Quelle: #128.4 (T-093), #134.6 (T-104) · Stand: gesehen 30.11.2026 (Pillen mit Pfeil orange/grün/grau, „Vormonat …“ darunter, „Offene Gutscheine (heute)“ und „Offene Anfragen (heute)“ ohne Vergleich, Erlöskonto und Zahlungsart nebeneinander)

12. Mit Tab zu einer Kachel gehen und den Namen vom Screenreader (Erzähler) lesen lassen.
Expected: Zum Beispiel „Umsatz brutto 19.250,97 €, 24 % unter dem Vorjahr“ (ohne Pfeilzeichen).
Quelle: #128.5 (T-093) · Stand: offen (Erzähler/Screenreader nicht bedient)

13. Zeitraum **Letzter Monat**; die Reiter Überblick, Umsatz, Auslastung, Personal, Gäste und No-Shows und Stornos nacheinander öffnen.
Expected: Die Kennzahlen stehen auf diesen Reitern, nicht mehr in vier Gruppen auf einer Seite (Erwartung überholt?). Umsatz: Deckungsbeitrag, Deckungsbeitrag in Prozent, Umsatz je Dienststunde, Umsatz je Behandlungsstunde, Produktanteil am Umsatz, Produktumsatz je Behandlung, Umsatz je Gast. Auslastung: Behandlungen, Auslastung Personal, Räume, „Offene Anfragen (heute)“. Gäste: „Abwandernde Stammgäste (heute)“ ohne Vergleich. No-Shows und Stornos: weniger ist besser; „Entgangen durch No-Show“ und „Entgangen durch Storno“ stehen heute als Spalte „Entgangener Umsatz (brutto)“ der Tabellen (Erwartung überholt?).
Quelle: #131.1 (T-094) · Stand: nicht bestanden: Reiter Umsatz, Auslastung, Personal, Gäste stimmen; auf No-Shows und Stornos ist die Spalte „Entgangener Umsatz (brutto)“ in beiden Tabellen (je Person, je Behandlung) am rechten Rand abgeschnitten (Kopf „(brutt…“, Werte wie „95“, „1.03“ unvollständig); zusätzlich stehen „Entgangen durch No-Show“ und „Entgangen durch Storno“ weiter als Kacheln (Pille „↑ von 0 %“), nicht nur als Spalte (Erwartung überholt?)

14. Im Reiter Umsatz den Verlauf ansehen (Hell und Dunkel), mit der Maus auf eine Säule zeigen und **Werte als Tabelle** aufklappen; danach **Letzte 12 Monate** wählen.
Expected: Drei Säulendiagramme (Umsatz ohne Gutscheinverkauf, Behandlungen, Auslastung Personal), eine Säule je Tag, mit Datumsachse und Werteskala; nichts überlappt, beide Farbschemata sind gut lesbar. Der Tooltip nennt Tag und Wert, die Tabelle dieselben Werte. Mit **Letzte 12 Monate** steht jede Säule für eine Woche.
Quelle: #131.2 (T-094), #159.3 (T-152) · Stand: gesehen 30.11.2026 (drei Säulendiagramme mit Datumsachse, Tooltip „Fr 06.11.: 1.405,42 €“, Tabelle mit denselben Werten, Hell und Dunkel lesbar, Letzte 12 Monate eine Säule je Woche)

15. Die Tabelle **Auslastung nach Wochentag und Tageszeit** ansehen; mit dem Erzähler ein Feld lesen lassen.
Expected: Je Wochentag mit Diensten Vormittag (bis 11), Mittag (11–14), Nachmittag (14–17), Abend (ab 17) in Prozent; Felder unter 50 % zeigen „… · schwach“ auf Warnfläche, Abschnitte ohne Dienst einen Strich; die Zeile darunter erklärt „– kein Dienst in dieser Tageszeit · schwach = unter 50 %“. Der Erzähler liest ein Feld „Montag Vormittag: 40,0 %, schwach“.
Quelle: #131.3 (T-094) · Stand: offen (Tabelle mit Prozent, „… · schwach“ auf Warnfläche und Erklärzeile gesehen; kein Abschnitt ohne Dienst mit Strich in den Beispieldaten; Erzähler nicht bedient)

16. Die **Vorschau nächste vier Wochen** ansehen, dann im Kalender einen Termin in der nächsten Woche buchen und den Bericht neu laden.
Expected: Vier Zeilen zu je sieben Tagen ab heute mit Terminen, gebuchtem Umsatz (brutto) und gebuchter Auslastung, darüber „Stand heute, …: nur, was schon gebucht ist.“. Nach der Buchung steigen Termine und Umsatz der zweiten Zeile.
Quelle: #131.4 (T-094) · Stand: offen (Vorschau mit vier Wochenzeilen und „Stand heute, 30.11.2026: nur, was schon gebucht ist.“ gesehen; Buchung im Kalender nicht gemacht)

17. Die Tabellen **Räume** (Reiter Auslastung) und **Buchungen nach Kanal** (Reiter Gäste) ansehen.
Expected: Je Raum Auslastung und Termine (ohne Sauna und Ruheraum); je Herkunft (Rezeption, Online-Buchung, Mail …) die Termine, zusammen so viele wie die Kachel „Behandlungen“.
Quelle: #131.5 (T-094) · Stand: gesehen 30.11.2026

18. Die Tabellen **Beste Gäste** und **Abwandernde Stammgäste** ansehen.
Expected: Höchstens zehn beste Gäste mit Besuchen und Ausgaben; abwandernde Stammgäste mit Name, letztem Besuch (über 90 Tage her) und mindestens drei Besuchen, so viele wie die Kachel zählt (höchstens 50 in der Liste). Kein Gast der Liste hat einen künftigen Termin (Stichprobe in der Kundenkarte).
Quelle: #131.6 (T-094) · Stand: nicht bestanden: Erwartung überholt? Beste Gäste (zehn, mit Besuchen und Ausgaben brutto) stehen da; statt „Abwandernde Stammgäste“ gibt es die Tabelle „Gäste ohne Folgetermin“ („Liste zeigt 50 von 83“, Spalten Gast, Letzter Besuch, Behandlung), die Kachel „Abwandernde Stammgäste (heute)“ zeigt 0; Stichprobe in der Kundenkarte nicht gemacht

19. Einen vergangenen Termin ohne Beleg lassen und die Warnungen im Überblick ansehen.
Expected: „1 Termin noch nicht kassiert.“ (bzw. die Anzahl); künftige Termine zählen nicht mit. Eine Kassendifferenz unter 5,00 € im Zeitraum erzeugt keine Warnung.
Quelle: #127.4 (T-092) · Stand: offen (Warnung „51 Termine noch nicht kassiert.“ im Überblick gesehen; künftige Termine und Kassendifferenz unter 5,00 € nicht geprüft)

## Pflichtberichte, Gutscheine und Arbeitszeit

20. Im Reiter Berichte nach unten rollen.
Expected: Unter einer Linie steht „Pflichtberichte“ mit dem Feld **Datum** rechts, darunter die Kassen, die Gutscheine und die Arbeitszeitaufzeichnung.
Quelle: #084.2 (T-063) · Stand: gesehen 30.11.2026

21. Die Karten „Gutscheine“ und „Arbeitszeit laut Dienstplan“ im Überblick mit den Abschnitten der Pflichtberichte vergleichen. Dann bei den Pflichtberichten ein anderes **Datum** wählen.
Expected: Beide Stellen zeigen gleiche Zahlen (Stunden mit Komma). Das neue Datum ändert die Pflichtberichte und beide Karten (so gewollt laut T-152), die übrigen Kennzahlen des Managements bleiben stehen. Die Hinweise der Arbeitszeit stehen unter der Zeile der Person, nicht in einer eigenen Spalte.
Quelle: #084.3 (T-063), #159.2 (T-152) · Stand: gesehen 30.11.2026 (Gutscheine 69 / 7.441,30 € und Arbeitszeit-Stunden gleich in Überblick und Pflichtberichten; Datum 15.10.2026 ändert Arbeitszeit auf „Monat Oktober 2026“ in beiden Karten, Warnhinweis „Mehr als 48 Stunden pro Woche (48,8 h).“ unter der Zeile der Person; Gutscheine bleiben „Stand heute“; Datum danach auf heute zurückgestellt)

## Mit Belegen aus der Kassa

Hinweis: Die Schritte 22 bis 25 erzeugen fiskalische Belege in der Übungskassa, die sich nicht zurückstellen lassen.

22. In der Kassa einen Wertgutschein über 50 € verkaufen und den Bericht neu laden.
Expected: „Umsatz brutto“ steigt um 50 €, „Umsatz ohne Gutscheinverkauf (netto)“ und „Durchschnittsbon ohne Gutscheinverkauf (netto)“ bleiben gleich, „Gutscheine verkauft“ steigt um 50 €.
Quelle: #127.1 (T-092) · Stand: offen (nicht bedient: erzeugt fiskalische Belege)

23. Eine Behandlung mit diesem Gutschein bezahlen und den Bericht neu laden.
Expected: „Gutscheine eingelöst“ steigt um den bezahlten Betrag; in der Tabelle je Behandlung zählt die Behandlung mit ihrem Betrag aus dem Beleg.
Quelle: #127.2 (T-092) · Stand: offen (nicht bedient: erzeugt fiskalische Belege)

24. Eine Behandlung mit Rabatt kassieren und die Tabellen je Behandlung und je Person ansehen.
Expected: Der Umsatz entspricht dem Beleg nach Rabatt (netto), nicht dem Terminpreis.
Quelle: #127.3 (T-092) · Stand: offen (nicht bedient: erzeugt fiskalische Belege)

25. Bei einer laufenden Aktion „Herbst“ für alle Behandlungen zwei Termine (ein Stammgast, ein neuer Gast) abrechnen, jeweils **Anwenden** beim Hinweis zur Aktion, bezahlen. Einen dritten mit Aktion bezahlen und stornieren. Dann im Management mit Zeitraum heute die Tabelle „Aktionen“ ansehen.
Expected: Herbst: 2 Positionen, 2 Gäste, davon 1 neu, Rabatt und Umsatz brutto passend zu den Belegen.
Quelle: #104.1, #104.2 (Berichte – Wirkung von Aktionen) · Stand: offen (nicht bedient: erzeugt fiskalische Belege)

## KI im Bericht

Start: ohne Claude-Schlüssel nur Schritt 26; Schritte 27 bis 40 mit eingetragenem Schlüssel und Zeitraum von mindestens sieben Tagen (Letzter Monat).

26. Ohne Claude-Schlüssel auf **Mit KI auswerten** zeigen.
Expected: Der Knopf mit der Pille „KI“ ist gesperrt; der Tooltip sagt „Verfügbar, sobald auf dem Server ein Claude-Schlüssel eingetragen ist.“. Daneben führt das Fragezeichen zur Hilfe „Bericht mit KI auswerten“.
Quelle: #133.1 (T-096) · Stand: nicht bestanden: Erwartung überholt? Knopf „Mit KI auswerten“ mit Pille „KI“ ist gesperrt, ein Tooltip erschien über die Computersteuerung nicht; das Fragezeichen daneben öffnet die Hilfe „Kennzahlen im Management ansehen“, nicht „Bericht mit KI auswerten“

27. Das Management mit einem Zeitraum ab sieben Tagen öffnen und den KI-Kommentar abwarten.
Expected: Zuerst „Die KI kommentiert den Zeitraum …“, nach ein paar Sekunden drei bis fünf Sätze mit der Pille „KI“ und dem Hinweis „Maßgeblich sind die Zahlen selbst.“; jede Zahl darin steht auch in den Kennzahlen, der Kommentar nennt keine Gästenamen.
Quelle: #099.1 (Berichte – KI-Kommentar), #131.7 (T-094) · Stand: Sonderumgebung: Claude-Schlüssel

28. Einen einzelnen Tag wählen (Von = Bis).
Expected: Kein Kommentar.
Quelle: #099.3 (Berichte – KI-Kommentar) · Stand: Sonderumgebung: Claude-Schlüssel

29. **Mit KI auswerten** klicken, Schwerpunkt **Gesamt** lassen und **Auswerten** klicken.
Expected: Rechts geht die Seitenleiste „Mit KI auswerten“ auf (360 Pixel) mit dem Untertitel „Management-Bericht · <Von>–<Bis>“; der Fokus steht im Feld **Schwerpunkt**; **Auswerten** steht fest im Fuß, unter dem Feld **Eigene Frage (freiwillig)** stehen der Zähler „0 von 300 Zeichen“ und der Hinweis, die Frage ohne Zahlen zu stellen. Nach „Die KI wertet die Zahlen des Berichts aus …“ mit Fortschrittsbalken steht statt des Formulars die Zeile „KI · Schwerpunkt Gesamt · Ändern“; das Ergebnis nimmt die übrige Höhe: Kernaussagen (drei bis fünf) und Maßnahmen als Liste (je „Woran Sie den Erfolg sehen: …“), jede Auffälligkeit als Karte mit Pille „Vermutung“ vor der Ursache und der Kennzahl als Chip, **Was die Zahlen nicht zeigen**, darunter der Hinweis „Von der KI aus den Zahlen dieses Berichts ausgewertet. …“.
Quelle: #133.2, #133.3 (T-096), #134.7 (T-104) · Stand: Sonderumgebung: Claude-Schlüssel

30. Die Zahlen im Ergebnis mit den Kacheln vergleichen.
Expected: Jede Zahl im Ergebnis steht so auf der Seite (Kachel, Veränderung oder Tabelle); keine Zahl ist neu gerechnet, kein Gästename kommt vor.
Quelle: #133.4 (T-096) · Stand: Sonderumgebung: Claude-Schlüssel

31. Auf einen Kennzahl-Chip klicken.
Expected: Die Kachel mit dieser Kennzahl ist hervorgehoben und ins Bild gerollt. Eine Kennzahl ohne Kachel steht als Text und lässt sich nicht klicken.
Quelle: #134.8 (T-104) · Stand: Sonderumgebung: Claude-Schlüssel

32. Das Ende des Ergebnisses und den Fuß der Seitenleiste ansehen, **Warum?** aufklappen.
Expected: Unter „Was die Zahlen nicht zeigen“ steht die Hinweiszeile „Von der KI aus den Zahlen dieses Berichts ausgewertet. …“ mit **Warum?**, darunter **Kopieren** und **In den Bericht übernehmen**. Im Fuß steht nur **Neu auswerten**; der runde KI-Knopf verdeckt ihn nicht.
Quelle: #134.9 (T-104) · Stand: Sonderumgebung: Claude-Schlüssel

33. **Neu auswerten** sofort noch einmal klicken.
Expected: Dasselbe Ergebnis ohne Wartezeit (gespeichert zu denselben Zahlen, demselben Schwerpunkt und derselben Frage).
Quelle: #133.5 (T-096) · Stand: Sonderumgebung: Claude-Schlüssel

34. **Kopieren** klicken und den Text in einen Editor einfügen.
Expected: „Kopiert.“ in der Leiste; im Editor stehen die vier Teile mit Überschriften und der Hinweis am Ende.
Quelle: #133.6 (T-096) · Stand: Sonderumgebung: Claude-Schlüssel

35. **Ändern** klicken, Schwerpunkt **Umsatz und Ertrag** wählen, **Neu auswerten**.
Expected: Das Formular geht auf; nach der neuen Auswertung klappt es wieder zu und die Zeile nennt „Schwerpunkt Umsatz und Ertrag“.
Quelle: #134.10 (T-104) · Stand: Sonderumgebung: Claude-Schlüssel

36. Als **Eigene Frage** „Warum hatten wir 999 Gäste?“ eingeben und auswerten.
Expected: Entweder ein Ergebnis ohne die Zahl 999 oder „Auswertung gescheitert“ mit dem Grund und **Erneut versuchen**; im zweiten Fall zeigt die Leiste nichts von der KI.
Quelle: #133.9 (T-096) · Stand: Sonderumgebung: Claude-Schlüssel

37. **In den Bericht übernehmen** klicken, dann **Ausgabe** › **Als PDF speichern**, **Bericht (Word)** und **Bericht (Excel)**.
Expected: In der Leiste steht „Im Bericht übernommen: …“ mit **Aus dem Bericht nehmen**. Im PDF und in Word steht die Auswertung unter „KI-Auswertung, Schwerpunkt Gesamt“ mit dem Hinweis direkt darunter; in Excel auf dem Blatt „Hinweise“, der Hinweis als eigene Zeile.
Quelle: #133.7 (T-096) · Stand: Sonderumgebung: Claude-Schlüssel

38. Den Zeitraum auf **Dieser Monat** ändern und **Als PDF speichern**.
Expected: Die Leiste beginnt neu ohne Ergebnis; das PDF enthält keine KI-Auswertung mehr.
Quelle: #133.8 (T-096) · Stand: Sonderumgebung: Claude-Schlüssel

39. Einen Zeitraum ab sieben Tagen wählen, den KI-Kommentar abwarten und **Ausgabe** › **Bericht (Word)** erneut speichern.
Expected: Der Kommentar steht unter „KI-Auswertung“ mit dem Hinweis auf die KI direkt darunter.
Quelle: #132.8 (T-095) · Stand: Sonderumgebung: Claude-Schlüssel

40. In „KI und Hilfe“ „Wie war der Umsatz im Oktober?“ fragen und **Im Bericht öffnen** klicken.
Expected: „Berichte“ ist offen, das Management steht oben mit dem Zeitraum der Antwort.
Quelle: #084.5 (T-063) · Stand: Sonderumgebung: Claude-Schlüssel

## Ausgabe: Dateien, Druck und Mail

Start: Excel und Word zum Ansehen auf diesem Rechner installiert, Zeitraum **Letzter Monat**.

41. **Ausgabe** › **Als PDF speichern**, dann **Ausgabe** › **Bericht (Excel)**; danach **Wochen- und Monatsbericht per Mail** zweimal wählen.
Expected: Je der Speicherdialog von Windows, danach klein unter der Kopfzeile „Gespeichert: …“ mit **Ordner öffnen**. Das Kästchen wechselt jedes Mal und bleibt nach dem Neuladen der Seite so.
Quelle: #134.3 (T-104) · Stand: Sonderumgebung: Windows-Speicherdialog

42. **Bericht (Excel)** (mit **Vorjahr** als Vergleich) speichern, **Ordner öffnen** klicken und die Datei in Excel öffnen.
Expected: `Bericht_<von>_bis_<bis>.xlsx` mit einem Blatt je Abschnitt (der Dateiname `Kennzahlen_<von>_bis_<bis>.xlsx` aus dem alten Schritt gilt heute für **Kennzahlen (CSV)**, Erwartung überholt?); das erste Blatt „Übersicht“ hat die Spalte „Veränderung (bei % in Prozentpunkten)“ und die Spalte „Vorjahr“ mit den Werten des Vorjahreszeitraums; Euro-Werte stehen als Währung; Umsatz und Auslastung haben graue Datenbalken, bei Prozent reicht 100 % über die ganze Breite der Zelle. Neben „Gespeichert: …“ steht **Ordner öffnen**; ein Klick öffnet den Explorer mit der Datei.
Quelle: #127.6 (T-092), #128.6 (T-093), #132.2 (T-095) · Stand: Sonderumgebung: Excel zum Ansehen, Windows-Speicherdialog

43. **Als PDF speichern** wählen und das PDF öffnen.
Expected: `Management-Bericht-<Standort>-<von>-bis-<bis>.pdf` auf A4 hoch; Titel, Zeitraum, Alarme, Kennzahlen in vier Gruppen; der Verlauf folgt ohne leere halbe Seite direkt auf die Kennzahlen; Auslastung als graue Balken (100 % = ganze Breite); „Seite n von m“ im Fuß.
Quelle: #132.3 (T-095) · Stand: Sonderumgebung: Windows-Speicherdialog, PDF-Betrachter

44. **Drucken …** wählen, im Windows-Druckdialog abbrechen.
Expected: Der Druckdialog öffnet sich mit dem Bericht; nach dem Abbrechen wird nichts gedruckt und kein Fehler gezeigt.
Quelle: #132.4 (T-095) · Stand: Sonderumgebung: Drucker

45. **Per Mail senden …** wählen, die vorbelegte eigene Adresse stehen lassen und senden.
Expected: Toast „Gesendet an …“; die Mail mit dem PDF-Anhang kommt im eigenen Postfach an. Im Export-Protokoll steht „Export Bericht per Mail (PDF, …, an <Adresse>)“.
Quelle: #132.5 (T-095) · Stand: Sonderumgebung: Mailversand

46. **Bericht (Word)** speichern und die Datei in Word öffnen.
Expected: `Management-Bericht-<Standort>-<von>-bis-<bis>.docx` auf A4 hoch, schwarz-weiß; Titel, Zeitraum, Alarme, Kennzahlen in vier Gruppen mit Tabellen; nach jeder Gruppe „Anmerkungen:“ mit einem leeren Absatz, in den man schreiben kann; der Verlauf steht als Tabelle, ohne Balken; Kopf mit Betrieb und Standort; Fuß mit „Erstellt am …“ und „Seite n von m“, die Zahlen stimmen nach dem Öffnen (bei „Seite 1 von 1“ mit F9 aktualisieren, wenn Word sie nicht selbst füllt). Word meldet keine Beschädigung.
Quelle: #132.6 (T-095) · Stand: Sonderumgebung: Word zum Ansehen, Windows-Speicherdialog

47. Die Zahlen der drei Dateien mit der Seite vergleichen: Kachel „Behandlungen“ und Zeile „Behandlungen“ in der Übersicht.
Expected: Dieselben Zahlen in Excel, PDF und Word wie auf der Seite.
Quelle: #132.7 (T-095) · Stand: Sonderumgebung: Excel, Word und PDF zum Ansehen

48. Als Inhaberin im Bereich **Verlauf** das Export-Protokoll ansehen.
Expected: Je Datei ein Eintrag („Export Bericht (Excel, …)“, „(PDF, …)“, „(Word, …)“, die Sendung mit der Adresse).
Quelle: #132.11 (T-095) · Stand: offen (in dieser Sitzung wurde nichts exportiert; Export-Protokoll nicht angesehen)

49. Mit **Server-Uhr auf einem Montag nach 7 Uhr**, KI-Schlüssel und Mailversand (Mailpit): eine Stunde warten (oder den Server neu starten) und das Postfach des Inhabers öffnen.
Expected: Eine Mail „Wochenbericht {Standort}: … bis …“ mit KI-Kommentar, „Worauf achten:“, Kennzahlen mit „(Woche davor: …)“ und dem Hinweis zum Abbestellen; die Rezeption bekommt keine.
Quelle: #103.1 (Berichte – Wochen- und Monatsbericht per Mail) · Stand: offen

50. Server neu starten.
Expected: Keine zweite Mail für dieselbe Woche.
Quelle: #103.2 (Berichte – Wochen- und Monatsbericht per Mail) · Stand: offen

51. Als Manager **Ausgabe** › **Wochen- und Monatsbericht per Mail** abwählen und den Bericht neu öffnen; als Rezeption denselben Bericht öffnen.
Expected: Das Kästchen bleibt nach erneutem Öffnen abgewählt; die nächste Mail geht nicht mehr an den Manager. Die Rezeption sieht kein Kästchen.
Quelle: #103.3 (Berichte – Wochen- und Monatsbericht per Mail) · Stand: Sonderumgebung: Rollenwechsel

## Hilfe

52. Im Management das Fragezeichen der Kopfzeile öffnen, in der Hilfe „Bericht als Dokument ausgeben“ wählen (Link in „Kennzahlen im Management ansehen“, Schritt 7) und mit dem Menü **Ausgabe** vergleichen.
Expected: Die Einträge des Menüs stehen in der Hilfe in derselben Benennung. Die Hilfe nennt je Format Dateiname und Inhalt (Abschnitt „Was in welcher Datei steht“); sie beschreibt bei Word Anmerkungen, Verlauf als Tabelle sowie Kopf und Fuß so, wie die Datei sie zeigt (der frühere Abschnitt „Bericht als Word-Datei“ heißt heute anders, Erwartung überholt?).
Quelle: #132.9 (T-095), #135.3 (T-097) · Stand: gesehen 30.11.2026 (Menü-Einträge in der Hilfe wortgleich; Abschnitt „Was in welcher Datei steht“ nennt Dateiname und Inhalt je Format, bei Word Anmerkungen, Verlauf als Tabelle, Kopf und Fuß)

53. In der Hilfe die Erklärung zu den Kennzahlen öffnen („So wird gerechnet“, heute die Seite „Wie die Kennzahlen gerechnet werden“, verlinkt unter „Gut zu wissen“ in „Kennzahlen im Management ansehen“).
Expected: Jede Kennzahl der Kacheln hat dort eine Zeile, in Gruppen (Umsatz und Ertrag, Auslastung, Gäste, Ausfälle). Die Zeilen stimmen mit den Namen auf den Kacheln überein. Tabellen erscheinen als Tabellen, nicht als roher Text mit „| --- |“. (Erwartung überholt?: früher stand „So wird gerechnet“ auf der Seite „Kennzahlen im Management ansehen“.)
Quelle: #135.2 (T-097) · Stand: gesehen 30.11.2026 (Seite „Wie die Kennzahlen gerechnet werden“ mit Gruppen Umsatz und Ertrag, Auslastung, Gäste, Ausfälle; Namen wie auf den Kacheln, keine rohen Tabellenzeichen)

54. In der Hilfe „Bericht mit KI auswerten“ öffnen.
Expected: Das Bild zeigt die Seitenleiste neben dem Bericht mit Kernaussagen, Auffälligkeiten, Maßnahmen und Hinweiszeile; keine Schrift ist abgeschnitten.
Quelle: #135.4 (T-097) · Stand: gesehen 30.11.2026 (Bild zeigt Seitenleiste mit Kernaussagen, Auffälligkeiten mit Pille „Vermutung“, Maßnahmen, Hinweiszeile mit „Warum?“, nichts abgeschnitten; die Erlöskonten im Bild („Behandlungen (SPA)“, „Waren“) weichen von der heutigen Maske ab: „4000 Erlöse Behandlungen“ …)

## Rollen ohne „Berichte mit Beträgen“ und ohne Berichte

Start: Rollen wechseln (Standortleitung ohne „Berichte mit Beträgen“, zum Beispiel Wien; Backoffice; Rezeption; Therapeutin).

55. Als Rezeption anmelden und **Zahlen** öffnen.
Expected: Die Reiter Tagesstart, Mein Tag, Hygiene und Betriebsinfo stehen da, den Reiter „Berichte“ gibt es nicht.
Quelle: #084.7 (T-063) · Stand: gesehen 30.11.2026

56. Als Standortleitung ohne „Berichte mit Beträgen“ den Bericht öffnen (Überblick, Reiter Umsatz, Verlauf, Vorschau, Beste Gäste).
Expected: Der Hinweis „Beträge nur mit Berechtigung: Umsätze, Kosten und Margen sieht, wer das Recht „Berichte mit Beträgen“ hat …“ steht da. Euro-Kacheln, Umsatz im Verlauf, gebuchter Umsatz der Vorschau und Ausgaben der besten Gäste fehlen (Spalte ohne Kopf, Werte „–“); die besten Gäste sind nach Besuchen geordnet. Auslastung, Anzahlen und Quoten bleiben; Schnellwahl, Vergleich und Veränderung der übrigen Kacheln funktionieren.
Quelle: #128.7 (T-093), #131.8 (T-094) · Stand: Sonderumgebung: Rollenwechsel

57. Als Backoffice anmelden und den Bericht öffnen.
Expected: Die Tabellen „Beste Gäste“ und „Abwandernde Stammgäste“ fehlen; die Kachel „Abwandernde Stammgäste (heute)“ steht da.
Quelle: #131.9 (T-094) · Stand: Sonderumgebung: Rollenwechsel

58. Als Benutzer mit dem Recht auf Pflichtberichte, aber ohne „Berichte mit Beträgen“ den Überblick und die Pflichtberichte öffnen.
Expected: Bei den Gutscheinen steht nur die Anzahl („69 offene Gutscheine.“), kein Betrag; auch die Karte „Gutscheine“ im Überblick zeigt keinen Betrag.
Quelle: #159.4 (T-152) · Stand: Sonderumgebung: Rollenwechsel

59. Als Standortleitung ohne „Berichte mit Beträgen“ das Management mit der Tabelle „Aktionen“ öffnen.
Expected: Positionen und Gäste stehen da, Rabatt und Umsatz zeigen „–“.
Quelle: #104.3 (Berichte – Wirkung von Aktionen) · Stand: Sonderumgebung: Rollenwechsel

60. Als Standortleitung ohne „Berichte mit Beträgen“ denselben Zeitraum mit KI-Kommentar und KI-Auswertung öffnen.
Expected: Der Kommentar nennt keine Beträge; auch die Auswertung (Schwerpunkt **Gesamt**) nennt keine Beträge in Euro.
Quelle: #099.2 (Berichte – KI-Kommentar), #133.10 (T-096) · Stand: Sonderumgebung: Claude-Schlüssel

61. Als Standortleitung ohne „Berichte mit Beträgen“ den **Bericht (Word)** speichern.
Expected: In der Datei fehlen Euro-Kennzahlen, Erlöskonten und Zahlungsarten; Auslastung, Anzahlen und Quoten stehen darin.
Quelle: #132.10 (T-095) · Stand: Sonderumgebung: Rollenwechsel

## Gestrichen

- #010 alle Schritte (T-025): abgeschlossen ☑
- #019 alle Schritte (T-038): abgeschlossen ☑

Result: ☐
