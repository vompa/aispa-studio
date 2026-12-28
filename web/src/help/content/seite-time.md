---
art: seite
bereich: Zeiten
oberflaeche: verwaltung
rollen: inhaber, manager, leitung
seite: verwaltung
stichwoerter: Zeiten, Zeiterfassung, Arbeitszeit, Stundenliste, Soll Ist, Stempelzeiten, Überstunden, Pausen, Arbeitszeitaufzeichnung, Export, Excel, CSV, Stundenliste exportieren, timesheet, time tracking, hours worked, clock in
---
# Seite „Zeiten“

Die Seite „Zeiten“ zeigt je Standort und Woche die Stunden jeder Person. Soll ist die Zeit laut Dienstplan, Ist die Zeit laut Zeiterfassung.

Hier trägt die Leitung die Arbeitszeiten ein und korrigiert sie mit Grund. Die Seite sehen Inhaber, Manager und Standortleitung. Das Backoffice sieht die Seite nur lesend.

In der Windows-App gibt es keinen eigenen Bereich „Zeiten“ mehr. Die Zeiten stehen in **Verwaltung** › **Team**:

- Die Ansicht **Zeiten** zeigt alle Mitarbeitenden einer Woche.
- Die Personenkarte zeigt im Bereich **Arbeitszeit** unter **Zeiten** die Woche einer Person.

Die Leiste über der Fläche zeigt **Zeiten** nur in einem von zwei Fällen:

- Mit dem Recht, Standorte zu verwalten.
- Mit Zugriff auf Personalunterlagen.

Das Backoffice liest nur. Es sieht die Zeiten, die Abschnitte und ihren Verlauf. Für das Backoffice gibt es kein **Ändern** und kein **Zeit nachtragen**.

## Aufbau {#aufbau}

- Oben steht die Auswahl des Standorts. Daneben stehen **‹**, **Diese Woche** und **›** und die Überschrift „Zeiten ab …“. Die Woche beginnt am Montag in der Zeitzone des gewählten Standorts.
- Darunter steht der Hinweis „Soll / Ist in Stunden · Hinweise nach …“. Er nennt das Land, nach dessen Arbeitszeitregeln AISPA Studio prüft.
- **Die Tabelle**: eine Zeile je Person, eine Spalte je Tag, ganz rechts die **Woche**. In jeder Zelle steht „Soll / Ist“, zum Beispiel „8 / 7,5“. **▶** heißt, dass bei der Person gerade ein Abschnitt ohne Ende läuft.
- Eine Warnung in der Zelle weist auf Arbeitszeitgrenzen hin. Beispiele sind eine zu kurze Pause, eine zu kurze Ruhezeit oder „Seit über 12 Stunden eingestempelt: Gehen vergessen?“.
- Ein Klick auf eine Zelle öffnet die Seitenleiste mit den Zeiten des Tages. Dort stehen Soll, Ist, Pause, die einzelnen Abschnitte und **Zeit nachtragen**.
- Ein Klick auf den Namen einer Person wechselt zu **Personen**. Dort öffnet AISPA Studio ihre Karte im Bereich **Arbeitszeit**, bei den Zeiten.
- Im Menü **Ausgabe** am rechten Rand der Kopfzeile stehen zwei Gruppen.
- Die Gruppe „Liste · Monat der Woche“ speichert die Stundenliste und die Abwesenheiten des Monats als Excel oder CSV (Textdatei mit einer Tabelle). Die Stundenliste zeigt Soll, Ist, Pause und Differenz je Person und Tag. Der Monat ist der, in dem die angezeigte Woche beginnt.
- Auf der Karte einer Person speichert die Gruppe „Liste · Monat der Woche“ nur die Daten dieser Person.
- Die Gruppe „Liste · Monat der Woche“ sehen nur Inhaber und Manager.
- Die Gruppe „Stundenliste · Monat der Woche“ druckt die Stundenliste einer Person oder speichert sie als PDF. Mehr dazu: [Arbeitszeit korrigieren](hilfe:zeiten-korrigieren#stundenliste). Die Gruppe steht nur auf der Karte einer Person.

![Zeiten einer Woche in der Windows-App](images/app/verwaltung-team-zeiten.png)

In der Tabelle stehen alle Personen mit einem dieser drei Merkmale am Standort:

- Die Person hat dort eine Wochenarbeitszeit.
- Die Person steht dort im Dienstplan.
- Die Person hat dort schon Zeiten.

Auf der Karte steht immer nur die eine Person.

Beim Wechsel von Woche, Standort oder Ansicht mit einem angefangenen Abschnitt fragt AISPA Studio: „Änderungen speichern?“ Die Antworten sind **Speichern**, **Verwerfen** und **Abbrechen**.

## Woher die Zeiten kommen {#herkunft}

- Niemand stempelt, auch nicht am Handy. Die Leitung trägt die Arbeitszeiten ein: [Arbeitszeit nachtragen](hilfe:zeiten-nachtragen). Pausen sind die Lücken zwischen zwei Abschnitten.
- Abschnitte, die jemand von Hand nachträgt, tragen den Zusatz „nachgetragen“. Korrigierte Abschnitte tragen den Zusatz „korrigiert“. AISPA Studio protokolliert jede Änderung mit Grund.
- Die Ist-Stunden gehen in den Monatsexport für die Lohnverrechnung. Mehr dazu: [Lohn](hilfe:lohn).

## Abläufe {#ablaeufe}

- [Arbeitszeit nachtragen](hilfe:zeiten-nachtragen)
- [Arbeitszeit korrigieren oder entfernen](hilfe:zeiten-korrigieren)
