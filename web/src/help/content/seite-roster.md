---
art: seite
bereich: Dienstplan
oberflaeche: verwaltung
rollen: inhaber, manager, leitung, rezeption, therapeut
seite: verwaltung
stichwoerter: Dienstplan, Schichtplan, Wochenplan, Einsatzplan, wer arbeitet wann, Schichten, Urlaub, Krankenstand, freie Tage, Anträge, Export, Excel, CSV, Dienstplan exportieren, Dienstplan drucken, Zeitachse, Besetzung, Lücke, Balken, Jetzt-Linie, Aushang, persönlicher Dienstplan, Dienstplan per Mail, roster, shift plan, schedule, rota
---
# Seite „Dienstplan“

Der Dienstplan zeigt für einen Standort und eine Woche, wer wann arbeitet. Grundlage ist die Wochenarbeitszeit aus dem Team.

Jeder Dienst ist ein Balken auf der Zeitachse des Tages. Einzelne Tage abweichend zu planen ist möglich, auch als Entwurf. Ein Entwurf gilt erst mit dem Veröffentlichen. Kalender und Buchung richten sich nach dem veröffentlichten Stand.

In der Windows-App gibt es keinen eigenen Bereich „Dienstplan“ mehr. Er steht in **Verwaltung** › **Team**:

- Die Ansicht **Wochenplan** zeigt alle Mitarbeitenden einer Woche.
- Die Personenkarte zeigt im Bereich **Arbeitszeit** unter **Dienstplan und Abwesenheit** die Woche einer Person.
- Der Knopf **Anträge** im Wochenplan öffnet die offenen Abwesenheitsanträge als Seitenleiste.

Über der Fläche schaltet eine Leiste zwischen **Personen**, **Wochenplan**, **Zeiten**, **Lohn** und **Rechte und Zuständigkeiten** um. Die Leiste zeigt nur, was die eigene Rolle darf. Die Rezeption und Therapeut:innen sehen nur den **Wochenplan**, ohne Personenliste.

Alle Rollen dürfen den Plan sehen, auch das Backoffice. Nur Inhaber, Manager und Standortleitung dürfen planen, veröffentlichen, verwerfen und Anträge entscheiden. Die Standortleitung darf das an ihren eigenen Standorten. Wer nur sehen darf, kann keine Zelle anklicken.

## Aufbau {#aufbau}

### Kopf {#kopf}

- Links steht die Auswahl des Standorts. Daneben stehen **‹** (vorherige Woche), **Diese Woche** und **›** (nächste Woche). Danach folgt der Titel „Woche ab …“.
- Unter dem Titel steht der Stand der Woche, zum Beispiel „KW 51 · Veröffentlicht am 12.12., 16:20“.
- Gibt es Entwürfe, steht dort „KW 51 · 3 Entwürfe, noch nicht veröffentlicht“, in Akzentfarbe. Ist die Zeile zu schmal, kürzt AISPA Studio den Stand. Der ganze Stand steht im Hinweis am Text.
- Rechts stehen die Knöpfe. Mit Entwürfen kommen **Verwerfen** und **Veröffentlichen** dazu. Es folgen **Anträge** mit der Zahl der offenen Anträge, **Exportieren** und das Fragezeichen.
- Unter 1500 Pixel Fensterbreite zeigen **Anträge** und **Exportieren** nur ihr Symbol. Der Name steht im Hinweis.
- Die Karte einer Person zeigt weder Stand noch **Veröffentlichen**.

### Zeitachse {#zeitachse}

- Jeder Tag ist eine Zeitachse. Sie reicht von der frühesten Öffnung bis zum spätesten Schluss der Woche. Dienste am Standort erweitern sie. Ohne Öffnungszeiten gelten die Dienste, ohne beides 8 bis 20 Uhr.
- Alle Tage haben dieselbe Achse. Eine Uhrzeit steht im Kopf, in den Zeilen und in der Besetzung an derselben Stelle.
- Im Kopf eines Tages stehen Wochentag, Datum und darunter die Uhrzeiten der Achse.
- Ein Tag ohne Öffnung und ohne Eintrag ist schmal. In der Besetzung steht dort „geschlossen“.
- Die Spalte von heute ist hell. Der Kopf zeigt „Heute · Di. 15.12.“. In schmalen Spalten steht nur „Heute“.
- Eine dunkle **Jetzt-Linie** zeigt die Uhrzeit. Die Linie steht nur heute und liegt hinter den Balken. Sie springt zur vollen Minute. Im Kopf steht dazu die Uhrzeit.

### Zeilen und Dienste {#zeilen}

- Eine Zeile je Person mit Initialenkreis in der Farbe der Person und dem Namen.
- Beim Namen stehen die geplanten Stunden der Woche gegen die Wochenarbeitszeit, zum Beispiel „8 / 40 h“. Ohne Wochenarbeitszeit stehen nur die Stunden.
- **Dienste** sind Balken. Ein Balken liegt an seiner Uhrzeit auf der Achse. Er zeigt die Zeit, zum Beispiel „9–17“ oder „9:30–17“.
- Ein fett gesetzter Balken ist für genau diesen Tag geplant. Ein normaler Balken folgt der Wochenarbeitszeit. Der Balken von heute hat die volle Akzentfarbe.
- Ein geteilter Dienst sind zwei Balken in einer Zeile. Ist die Spalte zu schmal, teilen sich die Balken die Breite.
- Ein Dienst an einem anderen Standort nennt dessen Namen mit einem Ortssymbol.
- Eine leere Zelle bleibt leer. Steht die Maus darauf, erscheint ein „+“. Ein Klick öffnet das Feld zum Planen.
- **Abwesenheiten** sind ein Balken über die Tage, zum Beispiel „Urlaub“. Ebenso gibt es „Krank“, „Frei“ und „Schulung“. Jeder Tag unter dem Balken bleibt einzeln anklickbar.
- Ein **Entwurf** trägt einen gestrichelten Rand um den Balken.
- Eine Warnung bei einer Zelle oder bei den Stunden weist auf Arbeitszeitgrenzen hin. Beispiele sind eine zu kurze Ruhezeit, eine zu kurze Pause oder zu viele Stunden. Die Grenzen richten sich nach dem Land des Spas.
- Liegt ein Dienst in einer Schließzeit seines Standorts, warnt die Zelle ebenfalls. Der Text lautet zum Beispiel „Salzburg geschlossen: Betriebsurlaub bis 2.1.“ Der übliche Ruhetag löst keine Warnung aus.
- Ein Klick auf eine Zelle öffnet das Feld zum Planen des Tages. Das Feld steht direkt an der Zelle. Für eine Person weiter unten zuerst **Schließen**.
- Ein Klick auf den Namen einer Person wechselt zu **Personen**. Dort öffnet AISPA Studio ihre Karte im Bereich **Arbeitszeit**, beim Dienstplan. Das geht nur mit dem Recht, Personen zu sehen.

### Besetzung {#besetzung-zeile}

Die Besetzung ist die letzte Zeile der Karte. Sie hat einen eigenen Abschnitt weiter unten: [Besetzung über den Tag](#besetzung).

### Exportieren {#exportieren}

**Exportieren** steht in der Kopfzeile neben **Anträge** und dem Fragezeichen. Der Knopf öffnet einen Dialog mit Vorschau.

- Der Dialog bietet vier Arten: Aushang, Persönlich, Dienste am Tag und Tabelle. Was jemand nicht darf, fehlt in der Liste.
- Rechts zeigt die Vorschau das echte Dokument, bevor es gedruckt oder gesendet wird.
- Gedruckt und gesendet wird nur der veröffentlichte Stand. Fehlen Entwürfe, nennt der Dialog ihre Zahl.
- Nur die Tabelle enthält auch Entwürfe.
- Der Ablauf steht in [Dienstplan exportieren und senden](hilfe:dienstplan-exportieren).
- Die Bestätigung „Gespeichert: …“ erscheint als kurze Meldung und verschiebt nichts.
- Wer keine Art exportieren darf, sieht den Knopf nicht.
- Auf der Karte einer Person gibt es **Exportieren** nur für Inhaber und Manager. Dort steht nur die Art „Tabelle“, ohne Spalte „Besetzung“.

![Wochenplan in der Windows-App](images/app/verwaltung-team-wochenplan.png)

## Besetzung über den Tag {#besetzung}

Die Besetzung zeigt, wann ein Standort dünn besetzt ist. Je Tag steht ein Profil mit Stufen. Ein Beispiel sind zwei Dienste: von 10 bis 18 Uhr und von 11 bis 19 Uhr. Von 10 bis 11 Uhr ist nur eine Person da. Das Profil zeigt dort eine niedrigere Stufe. Den Abschnitt gibt es nur im Wochenplan, nicht auf der Karte einer Person.

- Über dem Profil steht die Zahl der Personen, zum Beispiel „5 Personen“.
- Gleiche Nachbarstunden bilden eine Stufe.
- Eine Person zählt in einer Stunde, wenn sie dort mindestens 30 Minuten Dienst hat.
- Entwürfe zählen mit, wenn der Plan sie zeigt. Abwesenheiten und Dienste an einem anderen Standort zählen nicht.
- Eine **Lücke** hat eine gelbe Fläche mit Warndreieck und dem Text „19–20 Uhr niemand“. Der Standort ist dann geöffnet, aber niemand hat Dienst.
- Ohne Lücke steht dort die dünnste Zeit, falls nur eine Person da ist. Beispiel: „17–20 Uhr nur 1“.
- Außerhalb der Öffnungszeit meldet die Besetzung keine Lücke. Das gilt auch an Tagen mit einer Schließzeit.
- Ein Tag ohne Öffnung und ohne Eintrag zeigt „geschlossen“.
- Ist der Standort in der ganzen Woche nie geöffnet, steht unter der Besetzung ein Satz. Er nennt den Weg zu den Öffnungszeiten. Dazu: [Öffnungszeiten ändern](hilfe:stammdaten-oeffnungszeiten-aendern). Ohne Personen im Plan fehlt der Abschnitt.

### Eine Stunde lesen {#stunde-lesen}

Mit der Maus oder den Pfeiltasten liest man eine einzelne Stunde:

- Die Maus auf eine Stunde der Besetzung stellen. Oder ein Profil mit Tab anwählen und **←** oder **→** drücken.
- AISPA Studio hebt diese Stunde in der ganzen Spalte hervor. Personen, die dann nicht im Dienst sind, erscheinen blass.
- Unter „Besetzung“ steht die Auswertung, zum Beispiel „Di. 15.12., 11–12 Uhr: 4 Personen“.
- Verlassen des Profils oder **Esc** hebt die Hervorhebung auf.
- Ein Screenreader liest je Tag „Besetzung Di. 15.12.: 5 Personen“ und nennt die Lücke. Beim Wandern mit den Pfeiltasten sagt er die Stunde an.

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
- [Dienstplan exportieren und senden](hilfe:dienstplan-exportieren)
- [Ersatz für die Termine einer ausgefallenen Person finden](hilfe:dienstplan-ersatz-vorschlagen)
- [Abwesenheitsantrag genehmigen oder ablehnen](hilfe:dienstplan-antrag-entscheiden)
- [Verlauf des Dienstplans einer Person ansehen](hilfe:dienstplan-verlauf) (Inhaber und Manager)

Eine KI, die Dienstpläne vorschlägt, gibt es derzeit nicht.
