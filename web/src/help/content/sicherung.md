---
art: einstellung
bereich: Einzelplatz
oberflaeche: windows-app
rollen: inhaber, manager, leitung
seite: sicherung
---
# Sicherung

Die Seite „Sicherung“ gibt es nur im Einzelplatz-Betrieb der Windows-App. Im Einzelplatz-Betrieb liegt die Datenbank auf diesem PC.

Im Einzelplatz (AISPA Studio läuft nur auf einem PC, ohne Server) ist das Einrichten der Sicherung Sache der Leitung oder der IT-Betreuung.

Ohne zentrale Datenbank für den Abgleich ist dieser PC die einzige Kopie aller Daten. Das gilt auch für die Kassa-Daten. Kassa-Daten müssen mindestens sieben Jahre (Österreich) oder zehn Jahre (Deutschland, Schweiz) aufbewahrt werden. Deshalb sichert die App jeden Tag in einen Ordner. Den Ordner legt die Leitung fest.

Den Stand sehen alle, die angemeldet sind. Den Ordner wählt nur, wer den Standort verwalten darf. Das sind Inhaber, Manager und Standortleitung. Nur diese Personen erzeugen auch einen neuen Wiederherstellungsschlüssel.

## Wie die Sicherung arbeitet {#ablauf}

- Solange die App offen ist, prüft sie laufend das Alter der letzten Sicherung. Ist die letzte Sicherung 24 Stunden oder älter, sichert die App selbst. Schlägt eine Sicherung fehl, versucht die App es frühestens nach 30 Minuten wieder.
- Unter Windows legt die App zusätzlich eine Windows-Aufgabe „AISPA Studio Sicherung“ an. Die Aufgabe startet jeden Abend um 23:00 Uhr, auch bei geschlossener App. Die Aufgabe sichert, wenn die letzte Sicherung mindestens 12 Stunden zurückliegt.
- Die App lässt sich während der Sicherung schließen. Die Sicherung läuft zu Ende und beendet danach die Datenbank.
- War der PC um 23:00 Uhr aus, holt Windows die Sicherung beim nächsten Start nach. Die Windows-Aufgabe läuft im angemeldeten Windows-Konto. Nur dieses Konto kann die geschützten Zugangsdaten der Datenbank lesen.
- Wird AISPA Studio in den Windows-Einstellungen deinstalliert, verschwindet auch die Windows-Aufgabe. Die Daten und die Sicherungen bleiben. Nach einer neuen Installation legt die App die Aufgabe wieder an.
- Im Ordner bleibt je Tag die jüngste Sicherung der letzten 14 Tage. Dazu bleibt die erste Sicherung jedes Monats, ein Jahr lang. Mehrmaliges „Jetzt sichern“ am selben Tag verdrängt keinen älteren Tag. Alles andere löscht die App. Andere Dateien im Ordner fasst die App nicht an.
- Vor jedem Update legt der Einzelplatz selbst einen Stand ab. Die letzten zwei bleiben liegen. Sie ersetzen die Sicherung im Ordner nicht.
- Die App sichert erst mit einem gewählten Ordner und einem erzeugten Wiederherstellungsschlüssel. „Speichern und sichern“ merkt sich den Ordner und erzeugt den Schlüssel, falls es noch keinen gibt.

## Stand {#stand}

Der Stand zeigt:

- wohin die Sicherung geht: „Sicherung täglich nach …“ oder „Noch kein Ordner für die Sicherung gewählt.“
- wann die letzte Sicherung gelang,
- ob Windows auch bei geschlossener App sichert.

Konnte die App die Windows-Aufgabe nicht anlegen, steht hier der Grund. Die App sichert dann weiter, solange sie läuft.

Ist die letzte Sicherung fehlgeschlagen, steht die Fehlermeldung darunter. Das passiert zum Beispiel, wenn der Ordner nicht erreichbar ist.

### Jetzt sichern {#jetzt-sichern}

Dieser Knopf sichert sofort, unabhängig vom Zeitplan. Der Knopf ist bedienbar, sobald ein Ordner eingetragen ist. Alle, die die Seite sehen, können den Knopf benutzen. Danach steht daneben der Name der neuen Datei, zum Beispiel „Gesichert: aispa-20261019-080000.dump“.

### Erinnerung {#erinnerung}

Über allen Seiten der App außer „Sicherung“ erscheint ein gelber Hinweis, solange

- noch kein Ordner gewählt ist,
- noch keine Sicherung gelungen ist,
- die letzte gelungene Sicherung älter als sieben Tage ist,
- die letzte Sicherung der offenen App fehlgeschlagen ist, oder
- der Wiederherstellungsschlüssel nicht als notiert bestätigt ist.

Der Hinweis zur Sicherung verschwindet von selbst nach der nächsten gelungenen Sicherung. Den Hinweis zum Schlüssel sehen nur Inhaber, Manager und Standortleitung. Er erscheint, wenn der Schlüssel nicht mehr angezeigt wird, etwa nach einem Neustart. **Ist notiert** auf der Seite „Sicherung“ beendet ihn.

## Ordner {#ordner}

Nur für Inhaber, Manager und Standortleitung sichtbar.

### Ordner für die Sicherung {#ordner-feld}

Der vollständige Pfad des Ordners, zum Beispiel `D:\Sicherung` oder `\\server\freigabe\aispa`. AISPA Studio lehnt einen Pfad ohne Laufwerk oder Server ab, zum Beispiel nur `Sicherung`. Standard: leer, also keine Sicherung.

- Am besten ein zweites Laufwerk, ein USB-Laufwerk, das angesteckt bleibt, oder ein Netzordner (ein Ordner auf einem anderen Gerät im Netz).
- Nicht dieselbe Festplatte wie Windows nehmen. Fällt diese Festplatte aus, ist sonst auch die Sicherung weg.
- Das Windows-Konto, mit dem die App läuft, muss in den Ordner schreiben dürfen.

„Speichern und sichern“ hat diese Wirkung:

- Die App merkt sich den Ordner auf diesem PC.
- Gibt es noch keinen Wiederherstellungsschlüssel, erzeugt die App ihn.
- Die App richtet die Windows-Aufgabe ein oder erneuert sie.
- Die App sichert sofort.

Ein späterer Wechsel des Ordners erzeugt keinen neuen Schlüssel. Die bisherigen Sicherungen bleiben im alten Ordner liegen.

## Wiederherstellungsschlüssel {#wiederherstellungsschluessel}

Der Wiederherstellungsschlüssel ist ein Code aus 24 Zeichen in sechs Vierergruppen. Ein Beispiel: `K7QM-2XRT-H9PW-4CNE-YB3D-ZF6A`. Der Schlüssel entsteht nach „Spa einrichten“ mit **Schlüssel notieren** oder beim ersten „Speichern und sichern“. „Wiederherstellungsschlüssel notieren“ zeigt ihn genau einmal an. Die App speichert den Schlüssel nicht. Nach dem Bestätigen ist er nirgends mehr zu sehen.

Wozu der Schlüssel nötig ist:

- **Wiederherstellen**: Die Gesundheitsdaten (Anamnesen) in einer Sicherung sind verschlüsselt. Auf einem anderen PC sind sie nur mit diesem Schlüssel lesbar. Ohne den Schlüssel geht das Einspielen einer Sicherung nicht.
- **Passwort vergessen**: Am Haupt-PC (der PC im Spa mit den Daten) setzt der Schlüssel das Passwort jeder Person neu, auch das des Inhabers.

Den Schlüssel ausdrucken oder aufschreiben und bei der Leitung aufbewahren. Den Schlüssel getrennt vom PC aufbewahren, nicht am Empfang. Wer den Schlüssel hat, kann jedes Konto übernehmen.

### Neuen Wiederherstellungsschlüssel erzeugen {#neuer-schluessel}

Nur für Inhaber, Manager und Standortleitung. Einen neuen Schlüssel erzeugen, wenn der alte Schlüssel verloren ist. Dasselbe gilt, wenn jemand den alten Schlüssel gesehen hat, der ihn nicht kennen soll. Die App zeigt den neuen Schlüssel einmal an.

Gibt es schon einen Schlüssel, fragt die App vorher nach. Erst **Neu erzeugen** ersetzt den alten Schlüssel.

- Ab sofort gilt nur noch der neue Schlüssel für „Passwort vergessen“.
- Neue Sicherungen brauchen ab der nächsten Sicherung den neuen Schlüssel.
- Ältere Sicherungen brauchen weiter den alten Schlüssel. Wer den alten Schlüssel nicht mehr hat: gleich „Jetzt sichern“ wählen. Dann gibt es eine Sicherung mit dem neuen Schlüssel.

## Was im Ordner liegt {#dateien}

Jede Sicherung besteht aus zwei Dateien mit Datum und Uhrzeit im Namen:

- `aispa-JJJJMMTT-HHMMSS.dump`: die ganze Datenbank des Spas.
- `aispa-JJJJMMTT-HHMMSS.schluessel.json`: der Schlüssel für die Gesundheitsdaten, mit dem Wiederherstellungsschlüssel verschlüsselt. Ohne den Code ist diese Datei nutzlos.

Zum Wiederherstellen braucht es beide Dateien und den Wiederherstellungsschlüssel. Gespeicherte Zugänge (TSE, Zahlung, Mailkonto, KI-Schlüssel) liegen nicht in der Sicherung. Nach dem Wiederherstellen auf einem neuen PC sind sie neu einzutragen. Mehr dazu steht unter „Einzelplatz“, Abschnitt „Aus einer Sicherung wiederherstellen“. Ein Protokoll der Sicherungen bei geschlossener App steht in `%LOCALAPPDATA%\AispaStudio\daten\protokolle\sicherung.log`.
