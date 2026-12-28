---
art: seite
bereich: Verlauf
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: verlauf
stichwoerter: Verlauf, Protokoll, Historie, Journal, Aktivitäten, wer hat was gemacht, wer hat storniert, Stornos heute, bezahlt bar, bezahlt Karte, Zahlungen, Änderungen, activity, history, log, audit trail
---
# Seite „Verlauf“ in der Windows-App

Die Seite „Verlauf“ zeigt, was im Betrieb des Standorts passiert ist. Mit dem nötigen Zugang zeigt die Seite das für alle Standorte.

Der Verlauf enthält Buchungen, Verschiebungen, Stornos, Statuswechsel, Zahlungen, neue Kunden und geänderte Stammdaten. Die neuesten Einträge stehen zuerst. Stammdaten sind die festen Angaben des Betriebs.

Die Seite beantwortet Fragen wie „Wer hat den Termin von Frau Müller storniert?“ oder „Was wurde heute bar bezahlt?“.

Die Seite steht in der Navigation nach **Kunden**. Die Seite ist für alle da, die den Kalender sehen.

![Seite Verlauf mit Suchfeld, Zeitraum und Art-Chips](images/app/verlauf-seite.png)

## Aufbau {#aufbau}

- **Kopfzeile**: Bei mehreren Standorten steht rechts das Feld **Standort**. Wer Zugang zu allen Standorten hat, wählt dort auch **Alle Standorte**. Dann steht der Standort in jeder Zeile. Die Zeiten gelten in der Ortszeit des jeweiligen Standorts.
- Bei Inhaber und Manager steht neben dem Feld **Standort** der Knopf **Ausgabe**. Mehr dazu: [Ausgabe als Excel oder CSV](#ausgabe).

### Suche und Zeit {#suche-zeit}

- **Suchfeld** „Gast, Behandlung, Person oder Grund“: Das Feld sucht im ganzen gewählten Zeitraum, auch in Storno-Gründen und Belegnummern. Bei Zahlungen sucht das Feld auch in der Zahlart und in den Posten des Belegs. **Strg+F** setzt den Fokus in das Feld, **Esc** leert es. Der Fokus ist die Stelle, auf der die Tastatur gerade wirkt.
- **Zeitraum**: **Heute**, **Gestern**, **7 Tage**, **30 Tage** oder **Zeitraum** mit Von und Bis. „Heute“ ist der Tag in der Ortszeit des Standorts.
- **Uhrzeit**: ein Von und Bis, zum Beispiel „08:00–12:00“. Die Zeiten gelten an jedem Tag des Zeitraums, nicht nur am ersten.

### Art, Person und Kanal {#art-person-kanal}

- **Chips für die Art**, mehrfach wählbar: **Buchungen**, **Verschoben**, **Stornos** (mit Rücknahmen) und **Zahlungen**.
- Hinter jedem Chip steht die Zahl der Einträge im gewählten Zeitraum, mit den übrigen Filtern. Ein Chip ohne Treffer ist grau.
- Die Zahl nennt genau die Zeilen, die ein Klick auf diesen Chip zeigt. **Stornos** zählt Absagen und Rücknahmen.
- **Zahlungen** zählt Zahlungen, Anzahlungen und stornierte Belege. Ein stornierter Beleg zählt bei „Zahlungen“, nicht bei „Stornos“.
- Die anderen Arten sind Terminstatus, Anfragen, Neue Kunden, Kundendaten, Behandlungen, Dienstplan und Benutzer-Zugänge. Dazu kommen **Exporte und Importe**. Der Knopf **Alle Arten** wählt diese Arten mit Häkchen. Die Häkchen stehen unter den Überschriften Termine, Geld, Kunden und Betrieb.
- Sind im Knopf **Alle Arten** Arten gewählt, die kein Chip zeigt, steht „Alle Arten · 2 gewählt“ auf dem Knopf. Ohne gewählte Art stehen alle Arten da.
- **Person**: Der erste Eintrag ist **Ich** mit dem eigenen Namen, zum Beispiel „Ich (Lena)“. Darunter stehen die Personen, die im gewählten Zeitraum etwas getan haben.
- **Kanal**: „Alle Kanäle“, Rezeption, Online, Terminannahme und Automatisch (Aufgaben des Programms ohne Person).

### Filter zurücksetzen und Chips {#filter-chips}

- **Filter zurücksetzen** erscheint, sobald ein Filter gesetzt ist. Bei breitem Fenster steht der Text im Knopf. Bei schmalem Fenster steht nur ein Symbol, der Name steht im Hinweis.
- Der Knopf **Filter zurücksetzen** leert Suche, Arten, Person, Kanal, Uhrzeit und Termin-Filter. Der **Zeitraum bleibt stehen**.
- **Termin-Chip**: Ist der Verlauf auf einen Termin eingegrenzt, steht „Termin: Mo 19.10., 09:00 · Brigitte Müller“ als Chip in der Leiste. Der Chip zeigt ein Kalendersymbol statt des Worts „Termin“.
- Das Datum steht im Termin-Chip vorn. Ist der Chip zu schmal, kürzt die App den Namen, nicht das Datum. Der volle Text steht im Hinweis am Chip.
- Ein Klick auf den Termin-Chip hebt die Eingrenzung auf.
- **Tag-Chip**: Ein Sprung vom Chip **Storniert n** im Kalender führt hierher. Der Verlauf zeigt dann die Stornos der Termine dieses Tages. Das gilt auch für einen künftigen Tag.
- Der Chip „Termine am Mo 19.10.“ benennt den Tag. Ein Klick auf diesen Chip nimmt den Filter weg. Die Wahl eines Zeitraums nimmt den Filter ebenfalls weg.

### Liste {#liste}

- Die **Liste** gruppiert nach Tagen („Heute, Montag, 9. November“).
- Rechts im Tageskopf steht die Summe der Zahlungen und Stornos des Tages. Die Summe sehen nur Personen mit dem Recht „Berichte mit Beträgen“, wie bei den Tagesabschlüssen der Kassa. Gilt ein Filter, steht dabei „(gefiltert)“.
- Bei „Alle Standorte“ mit verschiedenen Währungen (etwa Euro und Franken) haben manche Tage keine Tagessumme. Kamen an einem Tag Zahlungen in beiden Währungen, steht dort „Keine Summe: Standorte mit verschiedenen Währungen“. AISPA Studio rechnet nicht um.
- Am Ende lädt die Liste beim Scrollen nach. Das geht auch über **Weitere laden**.

## Eine Zeile lesen {#zeile}

Jeder Eintrag hat zwei Textzeilen:

- **Erste Zeile**: Uhrzeit, Symbol der Art, dann die Art in Fettschrift. Beispiele für die Art sind „Storno“, „Zahlung“ und „Terminstatus“. Danach folgen Gast, Behandlung und der Termin („Mo 30.11., 15:00“).
- Bei „Behandlung“ nennt die Zeile zuerst die geänderte Behandlung. Bei „Dienstplan“ und „Zugang“ nennt sie zuerst die betroffene Person.
- In der ersten Zeile steht bei einer Verschiebung der Termin als „alt → neu“. Bei Zahlungen steht dort die Behandlung des Belegs.
- Ganz rechts in der ersten Zeile steht der **Betrag**, nur bei gebuchtem Geld. Bei einer Zahlung oder Anzahlung ist das der Betrag, bei einem stornierten Beleg ein Minusbetrag.
- **Zweite Zeile**: die Person, die den Eintrag gemacht hat. Dahinter stehen Kanal, Grund einer Absage und die Änderungen als „alt → neu“ („Raum Zeder → Lotus“). Bei Zahlungen stehen Zahlart und Beleg, bei „Alle Standorte“ der Standort.
- Die zweite Zeile hat normale Schriftgröße. Hier steht, wer es war und warum.
- **Verweise** sind unterstrichen. **+ n weitere** und **zu Beleg Nr. …** sind Links im Satz.
- **+ n weitere** bei geänderten Werten: Der Verweis klappt die Zeile auf, wenn nicht alle geänderten Werte in die Zeile passen. **Weniger zeigen** klappt die Zeile wieder zu.
- **+ n weitere** bei mehreren Behandlungen einer Zahlung: Der Verweis öffnet das Seitenfenster des Eintrags.
- **zu Beleg Nr. …**: An einem Storno-Beleg führt der Verweis zum Originalbeleg in der **Kassa**, Reiter **Belege**. Gehört der Beleg zu einem anderen Standort, wechselt die App dorthin. Ein Storno-Beleg ist ein Gegenbeleg, der einen Beleg aufhebt.
- Der Verweis **zu Beleg Nr. …** gilt nur, wenn die Person die Kassa sehen darf. Dafür braucht die Person das Recht „Termine buchen“. Sonst steht dort nur Text.
- **Ausfallgebühr** und **Anzahlung … nicht erstattet**: Bei Storno oder nicht erschienenem Gast steht in der zweiten Zeile „Ausfallgebühr 30,00 € von der Karte belastet“. Das gilt nur, wenn AISPA Studio die Gebühr tatsächlich von der eingetragenen Karte abgebucht hat. Der Satz steht nicht, wenn die Gebühr nur laut Regel anfällt.
- Der Betrag der Ausfallgebühr steht nie rechts in der Spalte. Die Spalte zeigt nur gebuchtes Geld. Die abgebuchte Gebühr hat ihre eigene Zeile „Ausfallgebühr“ mit Betrag.
- „Anzahlung 30,00 € nicht erstattet“ nennt eine kassierte Anzahlung. Die Anzahlung ist weder storniert noch erstattet noch angerechnet.
- **Hervorhebung**: Wählt jemand eine Zeile mit Termin, sind alle anderen Einträge desselben Termins hervorgehoben. Die Einträge haben einen hellen Grund und links eine Linie.
- Für den Screenreader steht bei diesen Einträgen „gehört zum gewählten Termin“. Die Zeilen bleiben, wo sie sind. Die Liste gruppiert nichts um.

## Pillen in der Zeile {#pillen}

- **Kurzfristig**: ein zu später Storno. Bis zum Termin blieb weniger Zeit als die Stornofrist des Standorts.
- **Online**: der Gast selbst im Kundenbereich, oder eine Online-Anzahlung.
- **Terminannahme**: die KI-Terminannahme aus einer Nachricht.
- **Automatisch**: eine Aufgabe des Programms ohne Person, etwa das Einchecken beim Kassieren.

## Seitenfenster {#panel}

**Enter** oder ein Doppelklick auf eine Zeile öffnet rechts das Seitenfenster des Eintrags. Das Seitenfenster zeigt:

- Satz
- Gast mit Telefon
- Bei Einträgen mit Termin die Behandlung und die Zeit des Termins. Bei einem Storno ist das der stornierte Termin.
- Person und Kanal
- Bei Stornos den Grund und darunter die Werte vorher und nachher.

Nur im Seitenfenster stehen diese drei Angaben:

- Das Telefon des Gastes.
- Die Zeilen „Person:“, „Kanal:“ und „Grund:“ mit Beschriftung.
- Bei einem zu späten Storno der Hinweis „Kurzfristig abgesagt: …“.

Ist das Seitenfenster offen, folgt es der Auswahl in der Liste. **Esc** oder das Kreuz schließen es.

Je nach Eintrag stehen dort **Stornierung zurücknehmen**, **Beleg anzeigen**, **Originalbeleg öffnen**, **Anfrage öffnen**, **Termin öffnen**, **Kundenkarte öffnen**, **Behandlung öffnen**, **Dienstplan öffnen** oder **Zugang öffnen**. Bei Einträgen mit Termin kommt **Alles zu diesem Termin** dazu. Der Verlauf zeigt dann nur diesen Termin. Dabei gelten 30 Tage, und alle anderen Filter sind aus. Der Chip „Termin: …“ in der Leiste benennt den Termin. Mehr dazu: [Im Verlauf suchen](hilfe:verlauf-suchen).

## Ausgabe als Excel oder CSV {#ausgabe}

Nur Inhaber und Manager dürfen den Verlauf als Excel oder CSV (Textdatei mit einer Tabelle) ausgeben. Nur diese Rollen sehen in der Kopfzeile den Knopf **Ausgabe** mit **Als Excel speichern** und **Als CSV speichern**. Der Server prüft das ebenfalls. Auch AISPA Studio selbst lehnt die Ausgabe ohne dieses Recht ab.

Die Datei enthält den Verlauf mit denselben Filtern wie die Liste. Das sind Zeitraum, Uhrzeit, Arten, Person, Kanal, Suche und Termin. Bei „Alle Standorte“ enthält die Datei alle Standorte mit Zugang. Je geändertem Wert steht eine Zeile. Die Spalten sind Datum, Uhrzeit, Standort, Art, Text, Gast, Person und Kanal. Weitere Spalten sind Feld, Alt, Neu, Betrag, Zahlart, Beleg und Originalbeleg.

Der Zeitraum darf höchstens 366 Tage haben. Die Datei darf höchstens 50.000 Zeilen haben. Bei mehr Tagen oder Zeilen meldet die App das. **Zeilen zu Gesundheitsdaten stehen nicht in der Datei.** Jede Ausgabe steht im Protokoll. Mehr dazu: [Listen exportieren](hilfe:daten-exportieren).

Für das Steuerbüro ist die **Belegliste der Kassa** die Liste der Belege, nicht der Verlauf. Mehr dazu: [Seite „Kassa“](hilfe:seite-kassa#kopfzeile).

## Was die Rezeption sieht {#rechte}

- Wer den Kalender sieht, sieht Buchungen, Verschiebungen, Stornos, Status, Kunden und Behandlungen.
- **Zahlungen** sieht, wer die Kassa sieht. Dazu gehört das Recht „Termine buchen“. Zahlungen sind Zahlungen zum Termin, Anzahlungen und Verkäufe ohne Termin wie Gutscheine oder Artikel.
- **Anfragen** sieht, wer die Seite **Anfragen** sieht. Dazu gehört das Recht „Termine buchen“. Der Verlauf zeigt den Eingang über Mail, SMS, WhatsApp, Anruf oder Treatwell (Buchungsportal im Internet).
- Bei **Anfragen** zeigt der Verlauf auch diese Schritte: gebucht, Zeiten vorgeschlagen, als erledigt markiert, Termin storniert, Antwort freigegeben.
- Bei **Anfragen** enthält der Verlauf Text, Notiz und Antwort der Nachricht nicht. Diese Angaben stehen nur in der Anfrage selbst.
- **Dienstplan**, **Benutzer-Zugänge**, Firmendaten sowie **Exporte und Importe** sehen nur Inhaber und Manager.
- Inhalte von Gesundheitsdaten und der Personalakte stehen nie im Verlauf.
- **Alle Standorte** gibt es nur mit dem Zugang zu allen Standorten. **Ausgabe** gibt es nur für Inhaber und Manager.

## Gut zu wissen {#gut-zu-wissen}

- Der Verlauf eines einzelnen Termins steht auch im Terminfenster. Mehr dazu: [Verlauf eines Termins](hilfe:kalender-termin-verlauf).
- Der Chip **Storniert n** in der Kopfzeile des Kalenders öffnet den Verlauf. Der Verlauf zeigt den angezeigten Tag mit dem Filter „Stornos“. Mehr dazu: [Kopfzeile](hilfe:seite-kalender#kopfzeile).
- Der Verlauf bleibt 3 Jahre. Beim Anonymisieren eines Gastes bleiben seine Einträge. Sie verlieren dessen Werte, Notiz und Stornogrund.

![Kopfzeile des Kalenders mit dem Chip Storniert 2](images/app/kalender-storniert-zaehler.png)
