---
art: ablauf
bereich: Dienstplan
oberflaeche: verwaltung
rollen: inhaber, manager, leitung, rezeption, therapeut
seite: verwaltung
stichwoerter: Dienstplan exportieren, Dienstplan senden, Dienstplan per Mail, persönlicher Dienstplan, Mein Dienstplan, Dienstplan an Mitarbeitende, Dienstplan drucken, Aushang, Aushang A3, Dienste am Tag, Dienstplan als PDF, Dienstplan als Excel, Dienstplan CSV, Kalenderdatei, Vorschau, Plan schicken, export roster, send roster, email schedule, print schedule
---
# Dienstplan exportieren und senden

Der Dialog **Dienstplan exportieren** gibt den Wochenplan in vier Arten aus: Aushang, persönlicher Plan, Dienste am Tag und Tabelle. Eine Vorschau zeigt das Dokument vor dem Drucken oder Senden.

## Voraussetzungen {#voraussetzungen}

- Die Windows-App ist mit dem Server verbunden, weil der Server die Dokumente erstellt.
- **Aushang** und **Persönlich** für alle Personen gibt es nur für Inhaber, Manager und Standortleitung.
- **Mein Dienstplan** gibt es für jede Person mit Mitarbeitendenprofil. Sie sieht nur ihre eigenen Dienste.
- **Dienste am Tag** sieht, wer den Kalender sieht.
- **Tabelle** gibt es nur für Inhaber und Manager.
- Was jemand nicht darf, fehlt in der Liste der Arten.

## Dialog öffnen {#oeffnen}

1. In der Windows-App **Verwaltung** › **Team** öffnen und **Wochenplan** wählen.
2. Standort und Woche wählen.
3. Auf **Exportieren** klicken. Der Dialog nennt Standort und Woche unter dem Titel.
4. Links die Art wählen. Rechts zeigt die Vorschau sofort das Dokument.

Beim Wechsel der Art bleibt die alte Vorschau stehen, bis die neue da ist. Dauert es länger, zeigt ein Ladebalken den Stand. **Esc** oder das Kreuz schließt den Dialog. Ein Klick daneben schließt ihn nicht.

Mehrseitige Dokumente zeigen „Seite 1 von 5“. **‹** und **›** blättern.

## Aushang {#aushang}

Die Woche für alle, zum Aufhängen. Nur der veröffentlichte Stand steht darauf.

1. Die Art **Aushang** wählen.
2. Bei **Papier** **A4 quer** oder **A3 quer** wählen.
3. Bei Bedarf **Mit Notizen** ankreuzen. Ohne Haken fehlen die Notizen auf dem Aushang.
4. Auf **Drucken …** klicken, um den Druckdialog von Windows zu öffnen. Dort die Ausrichtung **Querformat** wählen.
5. Oder auf **Als PDF speichern** klicken und den Ort wählen.

Abwesenheiten stehen auf dem Aushang nur als „abwesend“. Der Grund erscheint nicht. Mehr zum Druckdialog: [Dokumente drucken, speichern und senden](hilfe:dokumente-drucken-speichern-senden).

## Persönlich {#persoenlich}

Eine Seite je Person: wer wann arbeitet. Die Leitung wählt die Person und den Zeitraum. Alle anderen sehen die Art als **Mein Dienstplan**.

1. Die Art **Persönlich** (bzw. **Mein Dienstplan**) wählen.
2. Bei **Person** eine Person oder **Alle Personen** wählen.
3. Bei **Zeitraum** **Diese Woche** oder **4 Wochen** wählen. **Diese Woche** ist die Woche, die der Wochenplan gerade zeigt.
4. Auf **Drucken …** oder **Als PDF speichern** klicken.
5. Bei genau einer Person auf **Kalenderdatei speichern** klicken. Die Datei trägt die Dienste in Outlook, Apple oder Google Kalender ein.

Sind alle gewählt, steht je Person eine Seite im Dokument.

## Per E-Mail senden {#senden}

Die Leitung sendet die persönlichen Pläne direkt aus dem Dialog. Der Weg gilt für eine Person und für alle.

1. Die Art **Persönlich** wählen. Person und Zeitraum einstellen.
2. Im Hinweis „Ohne Mailadresse: …“ prüfen, wer keinen Plan bekommt. Fehlt der Hinweis, haben alle eine Adresse.
3. Auf **Per E-Mail senden …** klicken.
4. Die Rückfrage lesen, zum Beispiel „5 Pläne senden?“. Sie nennt noch einmal, wer keinen Plan bekommt.
5. Auf **Senden** klicken. **Abbrechen** sendet nichts.

Danach steht kurz „5 Pläne gesendet“. Fehlt jemandem die Adresse, steht dahinter die Zahl: „, 1 übersprungen“. Der Dialog bleibt offen.

- Jede Person bekommt nur ihre eigene Seite als PDF und die Kalenderdatei.
- Die Mail geht an die Adresse des Anmeldekontos der Person. AISPA Studio kennt keine zweite Adresse.
- Wer kein Anmeldekonto mit Mailadresse hat, bekommt nichts. Die Person steht vor dem Senden namentlich im Hinweis.
- Haben alle gewählten Personen keine Adresse, steht dort „Niemand hier hat ein Anmeldekonto mit Mailadresse.“. Dann ist **Per E-Mail senden …** grau.
- AISPA Studio sendet immer erst nach der Rückfrage. Die Mails gehen im Hintergrund hinaus.
- Mehr zum Mailversand: [Dokumente drucken, speichern und senden](hilfe:dokumente-drucken-speichern-senden#per-mail).

## Dienste am Tag {#dienste-am-tag}

Wer an einem Tag von wann bis wann da ist. Das ist nicht der Tagesplan des Kalenders. Der Tagesplan zeigt die Termine.

1. Die Art **Dienste am Tag** wählen.
2. Bei **Tag** den Tag der Woche wählen. Geschlossene Tage fehlen in der Liste. Heute steht als „Heute, …“ da.
3. Auf **Drucken …** oder **Als PDF speichern** klicken.

Abwesende stehen ohne Grund auf der Liste.

## Tabelle {#tabelle}

Der Dienstplan oder die Abwesenheiten als Excel oder CSV.

1. Die Art **Tabelle** wählen.
2. Bei **Inhalt** **Dienstplan** oder **Abwesenheiten** wählen.
3. Bei **Dateityp** **Excel** oder **CSV** wählen.
4. Auf **Speichern** klicken und den Ort wählen.

Die Vorschau zeigt den Inhalt der Tabelle. Sie steht nicht im Protokoll. Erst **Speichern** protokolliert den Export ([Listen exportieren](hilfe:daten-exportieren#protokoll)).

Im Dienstplan sind die Tage Zeilen und die Personen Spalten. Rechts steht die Besetzung je Tag, unten stehen die Stunden je Person. Die Tabelle von der Karte einer Person hat keine Besetzung. Gibt es Entwürfe, steht dort „Die Tabelle enthält auch die 2 Entwürfe.“. Die Abwesenheiten enthalten keine Entwürfe.

## Was danach {#was-danach}

- Der Dialog bleibt nach jeder Aktion offen. Die Meldung unten bestätigt sie, zum Beispiel „Gespeichert: …“.
- Während eine Aktion läuft, sind die Knöpfe grau.
- Rechts im Fuß steht der Dateiname, zum Beispiel „Dienste-Wien-2026-12-15.pdf“.
- Zum Veröffentlichen von Entwürfen: [Dienstplan veröffentlichen](hilfe:dienstplan-veroeffentlichen).

## Wenn etwas schiefgeht {#wenn-etwas-schiefgeht}

- „Die Vorschau lässt sich nicht laden.“ Auf **Erneut versuchen** klicken. Hilft das nicht, die Verbindung zum Server prüfen.
- „AISPA Studio antwortet nicht.“ Der Server braucht zu lange. Auf **Erneut versuchen** klicken.
- „Die Vorschau lässt sich nicht zeichnen.“ Die App kann das PDF nicht anzeigen. Auf **Erneut versuchen** klicken. Ohne Vorschau sind **Drucken …** und **Als PDF speichern** grau.
- „2 Entwürfe fehlen hier.“ Aushang, Persönlich und Dienste am Tag zeigen nur den veröffentlichten Stand. Die Entwürfe zuerst veröffentlichen. Bei **4 Wochen** steht der Satz ohne Zahl. Die Tabelle „Dienstplan“ enthält sie schon.
- „In dieser Woche gibt es keine Einträge.“ Die gewählte Tabelle ist leer. Eine andere Woche oder einen anderen Inhalt wählen.
- Öffnet sich der Druckdialog nicht, das PDF speichern und aus einem anderen Programm drucken.

## Gut zu wissen {#hinweise}

- Gedruckt und gesendet wird nur der veröffentlichte Stand. Nur die Tabelle „Dienstplan“ enthält Entwürfe.
- Die Vorschau zeigt genau das Dokument, das AISPA Studio druckt oder sendet.
- Auf der Karte einer Person gibt es **Exportieren** nur für Inhaber und Manager. Dort steht nur die Art **Tabelle**.
- Zum Planen eines Tages: [Dienst für einen Tag planen](hilfe:dienstplan-tag-planen).
