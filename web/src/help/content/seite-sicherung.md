---
art: seite
bereich: Einzelplatz
oberflaeche: windows-app
seite: sicherung
stichwoerter: Sicherung, Backup, Datensicherung, sichern, Wiederherstellungsschlüssel, USB-Laufwerk, Netzordner, Aufbewahrung, backup, restore key, data protection
---
# Seite „Sicherung“ in der Windows-App

Die App sichert die Datenbank einmal am Tag in einen Ordner. Die App behält die letzten 14 Tage und die erste Sicherung jedes Monats.

Die Seite „Sicherung“ gibt es nur im Einzelplatz-Betrieb, wenn die Datenbank auf diesem PC liegt. Fehlt eine Sicherung oder ist sie älter als sieben Tage, erinnert ein gelber Hinweis. Der Hinweis steht oben auf jeder anderen Seite. Auf der Seite „Sicherung“ zeigt „Stand“ den Zustand selbst.

Den Stand sehen alle Angemeldeten. Den Ordner wählen und einen neuen Wiederherstellungsschlüssel erzeugen dürfen nur Inhaber, Manager und Standortleitung.

![Sicherung mit neuem Wiederherstellungsschlüssel](images/app/sicherung.png)

## Aufbau {#aufbau}

- **Stand**: die letzte Sicherung, mit **Jetzt sichern**.
- **Ordner**: das Feld für den Sicherungsordner. Dort stehen **Speichern und sichern** und **Neuen Wiederherstellungsschlüssel erzeugen**.
- Nach dem Erzeugen erscheint über „Stand“ die Warnung „Wiederherstellungsschlüssel notieren“. Die Warnung zeigt den Schlüssel und **Verstanden**. Die App zeigt den Schlüssel nur dieses eine Mal.
- Gibt es schon einen Schlüssel, fragt **Neuen Wiederherstellungsschlüssel erzeugen** vor dem Ersetzen nach.
- Wurde der Schlüssel nie als notiert bestätigt, steht über „Stand“ eine Warnung mit **Ist notiert**.

Alle Felder erklärt die Einstellungshilfe [Sicherung](hilfe:sicherung). Wiederherstellen ist beim Start der App möglich: [Aus einer Sicherung wiederherstellen](hilfe:einzelplatz#wiederherstellen).
