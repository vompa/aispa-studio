---
art: seite
bereich: Betrieb
oberflaeche: windows-app
rollen: inhaber, manager
seite: protokolle
stichwoerter: Protokoll, Log, Logdatei, Fehlerprotokoll, Fehler suchen, Support, logs
---
# Protokolle

Die Seite „Protokolle“ zeigt die Einträge von App und Server auf diesem PC.

Die App schreibt jeden Fehler und wichtige Schritte in Protokolldateien. Im Einzelplatz schreibt auch der Server auf diesem PC mit. Im Server-Betrieb zeigt die Seite nur die Einträge der App. In der Navigation sehen die Seite nur Personen, die den Betrieb verwalten dürfen.

Die App schreibt Kennungen statt Namen in die Protokolle. Fehlertexte stammen aber auch von Windows und anderen Programmen. Darin können weitere Angaben stehen.

![Seite Protokolle mit der Liste und einem geöffneten Fehler](images/app/protokolle.png)

## Wenn der Einzelplatz nicht startet {#startfehler}

Die Startseite bietet dann **Protokoll ansehen** an. Dafür ist keine Anmeldung nötig. Die Protokolle liegen ohnehin auf diesem PC.

**Zurück** oder die Taste Esc führt wieder zur Startseite.

## Liste {#liste}

Jede Zeile zeigt Zeit, Stufe, Quelle und Meldung. Der neueste Eintrag steht zuerst.

- **Zeit**: Datum und Uhrzeit auf diesem PC.
- **Stufe**: Information, Warnung, Fehler oder Schwerer Fehler. Fehler sind zusätzlich rot, Warnungen gelb.
- **Quelle**: App oder Server.
- **Meldung**: was passiert ist.

Über der Liste steht die Zahl der gezeigten Einträge. Die Liste zeigt höchstens 2000 Einträge. Mit Filtern wird die Liste kürzer.

## Filter {#filter}

- **Suche**: findet Text in Meldung, Fehler und allen Feldern.
- **Zeitraum**: Letzte Stunde, Heute, 7 Tage oder 30 Tage. **Zeitraum wählen** zeigt zwei Datumsfelder für den ersten und letzten Tag. Fehler bleiben 90 Tage erhalten, alle übrigen Einträge 30 Tage. Bei sehr vielen Einträgen fallen die ältesten früher weg. Ältere Fehler zeigt die Mindeststufe **Nur Fehler**.
- **Mindeststufe**: zeigt nur Einträge ab dieser Stufe.
- **Quelle**: App, Server oder beide.

**Filter zurücksetzen** stellt alle Filter wieder auf den Anfang.

## Eintrag ansehen {#eintrag}

Ein Klick auf eine Zeile öffnet das Seitenpanel. Das Panel zeigt die ganze Meldung und den ganzen Fehlertext. Darunter stehen alle Felder des Eintrags.

**Nur diesen Wert** unter einem Feld zeigt nur Einträge mit genau diesem Wert. Das hilft etwa bei der `CorrelationId`. Antwortet der Server mit einem Fehler, trägt auch der Eintrag der App diese Kennung. So gehören bei Fehlern die Einträge von App und Server zusammen. Der Filter steht als Chip neben den anderen Filtern. Ein Klick auf den Chip entfernt ihn.

## Live-Anzeige {#live}

Der Schalter **Live** zeigt neue Einträge von selbst. Beim Öffnen der Seite ist er aus.

- Einträge der App erscheinen sofort.
- Einträge des Servers erscheinen nach höchstens 5 Sekunden.
- Filter, gewählter Eintrag und Seitenpanel bleiben.
- Endet der gewählte Zeitraum vor heute, ruht die Live-Anzeige.
- Beim Verlassen der Seite schaltet sich der Schalter aus.

## Aktualisieren und Exportieren {#exportieren}

- **Aktualisieren** liest die Dateien neu. Die Taste F5 macht dasselbe.
- **Exportieren** speichert alle Protokolldateien als ZIP-Datei. Den Ort wählt die Person selbst. Das geht auch, während App und Server weiter schreiben.

Die ZIP-Datei eignet sich für den Support. Sie enthält nur die Protokolle von App und Server. Vor dem Weitergeben die ZIP-Datei prüfen.

## Wenn etwas nicht lesbar ist {#nicht-lesbar}

- Ist eine Datei nicht lesbar, nennt ein gelber Hinweis ihren Namen. Die übrigen Einträge stehen trotzdem da.
- Ist gar nichts lesbar, erscheint ein roter Hinweis. Später auf **Aktualisieren** klicken.
