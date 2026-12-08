---
art: seite
bereich: Dienstplan
oberflaeche: verwaltung
rollen: inhaber, manager, leitung, rezeption, therapeut
seite: verwaltung
stichwoerter: Dienstplan, Schichtplan, Wochenplan, Einsatzplan, wer arbeitet wann, Schichten, Urlaub, Krankenstand, freie Tage, Anträge, Export, Excel, CSV, Dienstplan exportieren, Dienstplan drucken, roster, shift plan, schedule, rota
---
# Seite „Dienstplan“

Der Dienstplan zeigt für einen Standort und eine Woche, wer wann arbeitet. Grundlage ist die Wochenarbeitszeit aus dem Team.

Einzelne Tage abweichend zu planen ist möglich, auch als Entwurf. Ein Entwurf gilt erst mit dem Veröffentlichen. Kalender und Buchung richten sich nach dem veröffentlichten Stand.

In der Windows-App gibt es keinen eigenen Bereich „Dienstplan“ mehr. Er steht in **Verwaltung** › **Team**:

- Die Ansicht **Wochenplan** zeigt alle Mitarbeitenden einer Woche.
- Die Personenkarte zeigt im Bereich **Arbeitszeit** unter **Dienstplan und Abwesenheit** die Woche einer Person.
- Der Knopf **Anträge** im Wochenplan öffnet die offenen Abwesenheitsanträge als Seitenleiste.

Über der Fläche schaltet eine Leiste zwischen **Personen**, **Wochenplan**, **Zeiten**, **Lohn** und **Rechte und Zuständigkeiten** um. Die Leiste zeigt nur, was die eigene Rolle darf. Die Rezeption und Therapeut:innen sehen nur den **Wochenplan**, ohne Personenliste.

Alle Rollen dürfen den Plan sehen, auch das Backoffice. Nur Inhaber, Manager und Standortleitung dürfen planen, veröffentlichen, verwerfen und Anträge entscheiden. Die Standortleitung darf das an ihren eigenen Standorten. Wer nur sehen darf, kann keine Zelle anklicken.

## Aufbau {#aufbau}

### Kopf {#kopf}

- Oben steht die Auswahl des Standorts.
- Daneben stehen **‹** (vorherige Woche), **Diese Woche** und **›** (nächste Woche), dazu die Überschrift „Woche ab …“.
- Gibt es Entwürfe in der angezeigten Woche, steht oben ein Band mit **Veröffentlichen** und **Verwerfen**. Das Band zeigt „Entwurf: 2 Änderungen nicht veröffentlicht“ und darunter „Zuletzt veröffentlicht …“. Die Karte einer Person zeigt das Band nicht.

### Tabelle {#tabelle}

- **Die Tabelle**: eine Zeile je Person mit Farbpunkt, eine Spalte je Tag.
- Beim Namen stehen die geplanten Stunden der Woche gegen die Wochenarbeitszeit. Ein Beispiel ist „8 / 40 h“. Ohne Wochenarbeitszeit stehen nur die Stunden.
- Die Spalte von heute trägt eine helle Fläche. Die Fläche reicht vom Kopf bis zum Ende der Besetzung über den Tag. Der Kopf der Spalte heißt „Heute · Do. 26.11.“.
- **Dienste** sind graue Chips mit der Zeit, zum Beispiel „09:00–17:00“. Die Farbe der Person steht nur als Punkt vor dem Namen.
- Ein Dienst an einem anderen Standort hat keine Fläche. Der Dienst nennt in einer zweiten Zeile mit Ortssymbol den Standort. Steht die Maus auf einem gekürzten langen Namen, erscheint der Name ganz.
- Ein fett gesetzter Chip ist für diesen Tag geplant. Ein normaler Chip folgt der Wochenarbeitszeit. Ein Tag ohne Dienst zeigt ein schwaches „frei“.
- **Abwesenheiten** sind ein Balken über die Tage, zum Beispiel „Urlaub Di–Fr“. Ebenso gibt es „Krank“, „Frei“ und „Schulung“. Jeder Tag unter dem Balken bleibt einzeln anklickbar.
- Ein **Entwurf** trägt einen gestrichelten Rand um die Zelle.
- Unter der Tabelle steht die Zeile **Besetzung**. Die Zeile zählt die Personen, die pro Tag am Standort im Dienst sind.
- Darunter zeigt **Besetzung über den Tag**, in welchen Stunden wie viele Personen da sind. Mehr dazu: [Besetzung über den Tag](#besetzung). Auf der Karte einer Person fehlt beides.
- Eine Warnung in einer Zelle oder bei den Stunden weist auf Arbeitszeitgrenzen hin. Beispiele sind eine zu kurze Ruhezeit, eine zu kurze Pause oder zu viele Stunden. Die Grenzen richten sich nach dem Land des Spas.
- Ein Klick auf eine Zelle öffnet das Feld zum Planen des Tages. Das Feld steht direkt an der Zelle. Für eine Person weiter unten zuerst **Schließen**.
- Ein Klick auf den Namen einer Person wechselt zu **Personen**. Dort öffnet AISPA Studio ihre Karte im Bereich **Arbeitszeit**, beim Dienstplan. Das geht nur mit dem Recht, Personen zu sehen.

### Menü Ausgabe {#ausgabe}

**Ausgabe** am rechten Rand der Kopfzeile, neben **Anträge** und dem Fragezeichen, ist ein Menü. Das Menü bleibt beim Blättern an seinem Platz.

- Die Gruppe „Liste · mit Entwürfen“ speichert zwei Listen als Excel oder CSV (Textdatei mit einer Tabelle). Die Listen sind der Dienstplan der angezeigten Woche und die Abwesenheiten dieser Woche. Im Dienstplan sind die Tage Zeilen und die Personen Spalten, mit Entwürfen. Rechts steht die Besetzung je Tag, unten stehen die Stunden je Person.
- Die Gruppe „Liste · mit Entwürfen“ sehen nur Inhaber und Manager.
- Die Gruppe „Aushang · veröffentlichter Stand“ druckt den Aushang oder speichert ihn als PDF. Abwesenheiten stehen dort nur als „abwesend“. Notizen erscheinen nur mit **Mit Notizen**. Mehr dazu: [Dienstplan veröffentlichen](hilfe:dienstplan-veroeffentlichen#aushang).
- Die Bestätigung „Gespeichert: …“ erscheint als kurze Meldung und verschiebt nichts.
- Wer keine der beiden Gruppen sehen darf, sieht den Knopf nicht.

![Wochenplan in der Windows-App](images/app/verwaltung-team-wochenplan.png)

## Besetzung über den Tag {#besetzung}

Die Zeile **Besetzung** nennt nur die Summe je Tag. Ein Beispiel sind zwei Dienste: von 10 bis 18 Uhr und von 11 bis 19 Uhr. Die Zeile zeigt dort „2“. Von 10 bis 11 Uhr ist aber nur eine Person da. Das Gleiche gilt von 18 bis 19 Uhr.

Der Abschnitt **Besetzung über den Tag** steht unter der Zeile **Besetzung**. Er zeigt, wann am Tag der Standort dünn besetzt ist. Den Abschnitt gibt es nur im Wochenplan, nicht auf der Karte einer Person.

- Die Matrix hat dieselben sieben Tagesspalten wie der Plan.
- Die Matrix hat eine Zeile je volle Stunde. Die Zeilen reichen von der frühesten Öffnung bis zum spätesten Schluss der Woche. „10–11“ steht für die Stunde von 10:00 bis 11:00 Uhr.
- Die Zahl in einer Zelle nennt die Personen im Dienst. Die Zahl gilt für diese Stunde am gewählten Standort. Eine Person zählt, wenn sie in der Stunde mindestens 30 Minuten Dienst hat.
- Entwürfe zählen mit, wenn der Plan sie zeigt. Abwesenheiten und Dienste an einem anderen Standort zählen nicht. Ein Dienst über Mitternacht zählt nicht mit.
- Ein Warndreieck mit „0“ auf gelber Fläche kennzeichnet eine **Lücke**. Bei einer Lücke ist der Standort in dieser Stunde geöffnet, aber niemand hat Dienst.
- Eine graue Zelle ohne Zahl liegt außerhalb der Öffnungszeit. Das gilt auch an Tagen mit einer Schließzeit wie Betriebsurlaub oder Feiertag. In einer grauen Zelle ist keine Lücke.
- Ist der Standort in der ganzen Woche nie geöffnet, steht statt der Matrix ein Satz. Der Satz nennt den Weg zu den Öffnungszeiten. Dazu: [Öffnungszeiten ändern](hilfe:stammdaten-oeffnungszeiten-aendern). Ohne Personen im Plan fehlt der Abschnitt.
- Die Zellen sind nicht anklickbar. Ein Screenreader liest je Zelle Tag, Stunde und Besetzung, zum Beispiel „Mi. 25.11., 18 bis 19 Uhr: 1 Person im Dienst“.

Hat ein Tag ungespeicherte Änderungen, fragt AISPA Studio beim Wechsel von Woche, Standort oder Ansicht: „Änderungen speichern?“ Die Antworten sind **Speichern**, **Verwerfen** und **Abbrechen**.

## Wer in der Tabelle steht {#personen}

Im Wochenplan stehen alle aktiven Personen, auf die eines von beiden zutrifft:

- Die Person hat am Standort eine Wochenarbeitszeit.
- Die Person ist am Standort im Dienstplan eingeteilt.

Wer am Standort noch nie eingeteilt war, erscheint erst nach einem von zwei Schritten:

- Die Person bekommt dort eine Wochenarbeitszeit: [Person im Team ändern](hilfe:stammdaten-person-anlegen#aendern).
- Jemand teilt die Person im Dienstplan eines anderen Standorts für diesen Standort ein.

Auf der Personenkarte steht immer nur diese Person, auch ohne Dienst am gewählten Standort. Damit ist dort der erste Dienst planbar. Dienste an anderen Standorten bleiben sichtbar.

## Abläufe {#ablaeufe}

- [Dienst für einen Tag planen oder ändern](hilfe:dienstplan-tag-planen)
- [Urlaub, Krankenstand oder freien Tag eintragen](hilfe:dienstplan-abwesenheit-eintragen)
- [Dienstplan veröffentlichen oder Entwürfe verwerfen](hilfe:dienstplan-veroeffentlichen)
- [Ersatz für die Termine einer ausgefallenen Person finden](hilfe:dienstplan-ersatz-vorschlagen)
- [Abwesenheitsantrag genehmigen oder ablehnen](hilfe:dienstplan-antrag-entscheiden)
- [Verlauf des Dienstplans einer Person ansehen](hilfe:dienstplan-verlauf) (Inhaber und Manager)

Eine KI, die Dienstpläne vorschlägt, gibt es derzeit nicht.
