---
art: seite
bereich: Verlauf
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: verlauf
stichwoerter: Verlauf, Protokoll, Historie, Journal, Aktivitäten, wer hat was gemacht, wer hat storniert, Stornos heute, bezahlt bar, bezahlt Karte, Zahlungen, Änderungen, activity, history, log, audit trail
---
# Seite „Verlauf“ in der Windows-App

Die Seite „Verlauf“ zeigt, was im Betrieb des Standorts oder, mit dem nötigen Zugang, aller Standorte passiert ist: Buchungen, Verschiebungen, Stornos, Statuswechsel, Zahlungen, neue Kunden und geänderte Stammdaten, neueste zuerst. Sie beantwortet Fragen wie „Wer hat den Termin von Frau Müller storniert?“ oder „Was wurde heute bar bezahlt?“.

Die Seite steht in der Navigation nach **Kunden** und ist für alle da, die den Kalender sehen.

![Seite Verlauf mit Suchfeld, Zeitraum und Art-Chips](images/app/verlauf-seite.png)

## Aufbau {#aufbau}

- **Kopfzeile**: Bei mehreren Standorten steht rechts das Feld **Standort**. Wer Zugang zu allen Standorten hat, wählt dort auch **Alle Standorte**; dann steht der Standort in jeder Zeile, und die Zeiten gelten in der Ortszeit des jeweiligen Standorts. Für Inhaberin und Geschäftsführung steht daneben **Ausgabe**, siehe [Ausgabe als Excel oder CSV](#ausgabe).
- **Suchfeld** „Gast, Behandlung, Person oder Grund“: sucht im ganzen gewählten Zeitraum, auch in Storno-Gründen, Belegnummern und bei Zahlungen in der Zahlart und den Posten des Belegs. **Strg+F** setzt den Fokus hinein, **Esc** leert es.
- **Zeitraum**: **Heute**, **Gestern**, **7 Tage**, **30 Tage** oder **Zeitraum** mit Von und Bis. „Heute“ ist der Tag in der Ortszeit des Standorts.
- **Uhrzeit**: ein Von und Bis, zum Beispiel „08:00–12:00“. Die Zeiten gelten an jedem Tag des Zeitraums, nicht nur am ersten.
- **Chips für die Art**, mehrfach wählbar: **Buchungen**, **Verschoben**, **Stornos** (mit Rücknahmen) und **Zahlungen**. Hinter jedem Chip steht, wie viele Einträge es im gewählten Zeitraum gibt, mit den übrigen Filtern; ein Chip ohne Treffer ist gedämpft. Die Zahl nennt genau die Zeilen, die ein Klick auf diesen Chip zeigt: **Stornos** zählt Absagen und Rücknahmen, **Zahlungen** zählt Zahlungen, Anzahlungen und stornierte Belege (ein stornierter Beleg zählt bei „Zahlungen“, nicht bei „Stornos“). Alle anderen Arten (Terminstatus, Anfragen, Neue Kunden, Kundendaten, Behandlungen, Dienstplan, Benutzer-Zugänge) wählt der Knopf **Alle Arten** mit Häkchen unter den Überschriften Termine, Geld, Kunden und Betrieb. Sind dort Arten gewählt, die kein Chip zeigt, steht „Alle Arten · 2 gewählt“ darauf. Ohne gewählte Art stehen alle Arten da.
- **Person**: Der erste Eintrag ist **Ich** mit dem eigenen Namen, „Ich (Lena)“, darunter die Personen, die im gewählten Zeitraum etwas getan haben.
- **Kanal**: „Alle Kanäle“, Rezeption, Online, Terminannahme und Automatisch (Aufgaben des Programms ohne Person).
- **Filter zurücksetzen** erscheint, sobald ein Filter gesetzt ist: bei breitem Fenster mit Text, bei schmalem nur als Symbol mit dem Namen im Hinweis. Der Knopf leert Suche, Arten, Person, Kanal, Uhrzeit und Termin-Filter; der **Zeitraum bleibt stehen**.
- **Termin-Chip**: Ist der Verlauf auf einen Termin eingegrenzt, steht „Termin: Mo 19.10., 09:00 · Brigitte Müller“ als Chip in der Leiste, mit Kalendersymbol statt des Worts „Termin“. Das Datum steht vorn: Ist der Chip zu schmal, kürzt die App den Namen, nicht das Datum. Der volle Text steht im Hinweis am Chip. Ein Klick darauf hebt die Eingrenzung auf.
- **Tag-Chip**: Der Sprung vom Chip **Storniert n** im Kalender zeigt die Stornos der Termine dieses Tages, auch an einem künftigen Tag. Der Chip „Termine am Mo 19.10.“ benennt den Tag; ein Klick darauf nimmt den Filter weg, ebenso die Wahl eines Zeitraums.
- Die **Liste** gruppiert nach Tagen („Heute, Montag, 9. November“). Rechts im Tageskopf steht die Summe der Zahlungen und Stornos des Tages, nur für Personen mit dem Recht „Berichte mit Beträgen“ (wie bei den Tagesabschlüssen der Kassa), mit „(gefiltert)“, wenn ein Filter gilt. Bei „Alle Standorte“ mit verschiedenen Währungen (etwa Euro und Franken) steht keine Tagessumme, weil sie nicht stimmen könnte. Am Ende lädt die Liste beim Scrollen nach, oder über **Weitere laden**.

## Eine Zeile lesen {#zeile}

Jede Zeile hat zwei Zeilen Text:

- **Erste Zeile**: Uhrzeit, Symbol der Art, dann die Art in Fettschrift („Storno“, „Zahlung“, „Terminstatus“) mit Gast, Behandlung und dem Termin („Mo 30.11., 15:00“). Bei einer Verschiebung steht der Termin als „alt → neu“ in der Zeile, bei Zahlungen die Behandlung des Belegs; ganz rechts steht der **Betrag**, nur bei gebuchtem Geld: bei einer Zahlung oder Anzahlung der Betrag, bei einem stornierten Beleg ein Minusbetrag.
- **Zweite Zeile**: die Person, die den Eintrag gemacht hat, dahinter Kanal, Grund einer Absage, die Änderungen als „alt → neu“ („Raum Zeder → Lotus“), bei Zahlungen Zahlart und Beleg und bei „Alle Standorte“ der Standort. Die Zeile ist in normaler Schriftgröße; hier steht, wer es war und warum.
- **Verweise** sind unterstrichen: **+ n weitere** und **zu Beleg Nr. …** sind Links im Satz. **+ n weitere**: Hat der Eintrag mehr Behandlungen oder mehr geänderte Werte, als in die Zeile passen, klappt der Verweis die Zeile auf (bei Änderungen mit **Weniger zeigen** wieder zu); bei mehreren Behandlungen öffnet er das Panel.
- **zu Beleg Nr. …**: An einem Storno-Beleg führt der Verweis zum Originalbeleg in der **Kassa**, Reiter **Belege**. Er ist nur ein Verweis, wenn die Person die Kassa sehen darf (Recht „Termine buchen“), sonst steht dort nur Text. Gehört der Beleg zu einem anderen Standort, wechselt die App dorthin.
- **Ausfallgebühr** und **Anzahlung … nicht erstattet**: Bei Storno oder Nichterscheinen steht in der zweiten Zeile „Ausfallgebühr 30,00 € von der Karte belastet“, wenn die Gebühr tatsächlich von der hinterlegten Karte abgebucht wurde (nicht, wenn sie nur laut Regel anfiele). Der Betrag steht nie rechts in der Spalte, denn die Spalte zeigt nur gebuchtes Geld; die abgebuchte Gebühr hat ihre eigene Zeile „Ausfallgebühr“ mit Betrag. „Anzahlung 30,00 € nicht erstattet“ nennt eine kassierte Anzahlung, die weder storniert noch erstattet noch angerechnet ist.
- **Hervorhebung**: Wählt man eine Zeile mit Termin, sind alle anderen Einträge desselben Termins mit hellem Grund und Linie links hervorgehoben (auch für den Screenreader: „gehört zum gewählten Termin“). Die Zeilen bleiben, wo sie sind; es wird nichts umgruppiert.

## Pillen in der Zeile {#pillen}

- **Kurzfristig**: ein Storno innerhalb der Stornofrist des Standorts.
- **Online**: der Gast selbst im Kundenbereich, oder eine Online-Anzahlung.
- **Terminannahme**: die KI-Terminannahme aus einer Nachricht.
- **Automatisch**: eine Aufgabe des Programms ohne Person, etwa das Einchecken beim Kassieren.

## Seitenpanel {#panel}

**Enter** oder ein Doppelklick auf eine Zeile öffnet rechts das Panel des Eintrags: Satz, Gast mit Telefon, bei Einträgen mit Termin die Behandlung und die Zeit des Termins (bei einem Storno der stornierte Termin), Person, Kanal, bei Stornos der Grund und darunter die Werte vorher und nachher. Nur im Panel stehen das Telefon des Gastes, die Zeilen „Person:“, „Kanal:“ und „Grund:“ mit Beschriftung und bei einem Storno innerhalb der Frist der Hinweis „Kurzfristig abgesagt: …“. Ist das Panel offen, folgt es der Auswahl in der Liste. **Esc** oder das Kreuz schließen es.

Je nach Eintrag stehen dort **Stornierung zurücknehmen**, **Beleg anzeigen**, **Originalbeleg öffnen**, **Anfrage öffnen**, **Termin öffnen**, **Kundenkarte öffnen**, **Behandlung öffnen**, **Dienstplan öffnen** oder **Zugang öffnen**. Bei Einträgen mit Termin kommt **Alles zu diesem Termin** dazu: Der Verlauf zeigt dann nur diesen Termin (30 Tage, alle anderen Filter aus), der Chip „Termin: …“ in der Leiste benennt ihn. Wie das geht, steht unter [Im Verlauf suchen](hilfe:verlauf-suchen).

## Ausgabe als Excel oder CSV {#ausgabe}

Nur Inhaberin und Geschäftsführung dürfen den Verlauf ausgeben; nur sie sehen in der Kopfzeile den Knopf **Ausgabe** mit **Als Excel speichern** und **Als CSV speichern**. Der Server prüft das ebenfalls, der Knopf ist also kein bloßer Anzeigeschutz.

Die Datei enthält den Verlauf mit denselben Filtern wie die Liste (Zeitraum, Uhrzeit, Arten, Person, Kanal, Suche, Termin) und bei „Alle Standorte“ alle Standorte mit Zugang. Je geändertem Wert steht eine Zeile. Die Spalten sind Datum, Uhrzeit, Standort, Art, Text, Gast, Person, Kanal, Feld, Alt, Neu, Betrag, Zahlart, Beleg und Originalbeleg.

Der Zeitraum darf höchstens 366 Tage und die Datei höchstens 50.000 Zeilen haben; ist es mehr, meldet die App das. **Zeilen zu Gesundheitsdaten stehen nicht in der Datei.** Jede Ausgabe steht im Protokoll, siehe [Listen exportieren](hilfe:daten-exportieren).

Für das Steuerbüro ist nicht der Verlauf, sondern die **Belegliste der Kassa** die Liste der Belege, siehe [Seite „Kassa“](hilfe:seite-kassa#kopfzeile).

## Was die Rezeption sieht {#rechte}

- Buchungen, Verschiebungen, Stornos, Status, Kunden und Behandlungen sieht, wer den Kalender sieht.
- **Zahlungen** (zum Termin, Anzahlungen und Verkäufe ohne Termin wie Gutscheine oder Artikel) sieht, wer die Kassa sieht (Recht „Termine buchen“).
- **Anfragen** (Eingang über Mail, SMS, WhatsApp, Anruf oder Treatwell; gebucht, Zeiten vorgeschlagen, als erledigt markiert, Termin storniert, Antwort freigegeben) sieht, wer die Seite **Anfragen** sieht (Recht „Termine buchen“). Text, Notiz und Antwort der Nachricht stehen nicht im Verlauf, nur in der Anfrage selbst.
- **Dienstplan**, **Benutzer-Zugänge** und Firmendaten sehen nur Inhaberin und Geschäftsführung.
- Inhalte von Gesundheitsdaten und der Personalakte stehen nie im Verlauf.
- **Alle Standorte** gibt es nur mit dem Zugang zu allen Standorten, **Ausgabe** nur für Inhaberin und Geschäftsführung.

## Gut zu wissen {#gut-zu-wissen}

- Der Verlauf eines einzelnen Termins steht auch im Termin-Panel, siehe [Verlauf eines Termins](hilfe:kalender-termin-verlauf).
- Der Chip **Storniert n** in der Kopfzeile des Kalenders öffnet den Verlauf des angezeigten Tages mit dem Filter „Stornos“, siehe [Kopfzeile](hilfe:seite-kalender#kopfzeile).
- Der Verlauf bleibt 3 Jahre und wird mit dem Gast gelöscht.

![Kopfzeile des Kalenders mit dem Chip Storniert 2](images/app/kalender-storniert-zaehler.png)
