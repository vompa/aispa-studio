---
art: ablauf
bereich: Stammdaten
oberflaeche: verwaltung
rollen: inhaber
seite: verwaltung
stichwoerter: Claude-Schlüssel, API-Schlüssel, API Key, Schlüssel eintragen, Schlüssel prüfen, Schlüssel entfernen, Claude einschalten, Claude Console, Guthaben, enter api key, claude key
---
# Claude-Schlüssel eintragen

Claude braucht einen API-Schlüssel von Anthropic. Inhaber und Manager tragen ihn in der Windows-App ein.

Der Schlüssel gilt sofort und nur für diesen Betrieb, ohne Neustart. AISPA Studio speichert ihn verschlüsselt. Danach zeigt AISPA Studio nur noch den Anfang und die letzten vier Zeichen. Ein Beispiel ist „sk-ant-…a1b2“.

## Schlüssel eintragen {#eintragen}

![KI-Seite mit API-Schlüssel, Feld Neuer Schlüssel und Knöpfen Speichern, Prüfen](images/app/verwaltung-ki.png)

1. In der Claude Console (`console.anthropic.com`) unter **API Keys** einen Schlüssel erstellen und kopieren. Er beginnt mit „sk-ant-“.
2. In der Verwaltung **Kontakt** › **KI** öffnen.
3. Den Schlüssel bei **Neuer Schlüssel** einfügen.
4. Auf **Speichern** klicken. Die Zeile darüber zeigt „Eingetragen: sk-ant-…“. Bei Claude steht „Eingeschaltet.“
5. Auf **Prüfen** klicken. AISPA Studio schickt eine kurze Testanfrage an Claude und meldet das Ergebnis.

Ein neuer Schlüssel ersetzt den alten. Dazu den neuen Schlüssel wieder bei **Neuer Schlüssel** einfügen und speichern.

## Ergebnis der Prüfung {#pruefen}

- **Gültig:** Claude hat geantwortet. Alles ist bereit.
- **Ungültig:** Anthropic lehnt den Schlüssel ab, zum Beispiel nach dem Löschen des Schlüssels. In der Claude Console einen neuen Schlüssel erstellen und eintragen.
- **Kein Guthaben oder Limit erreicht:** Der Schlüssel stimmt. Aber das Konto hat kein Guthaben mehr, oder ein Limit ist erreicht. In der Claude Console unter **Billing** prüfen.
- **Nicht erreichbar:** Claude antwortet gerade nicht, meist fehlt die Internetverbindung. Später noch einmal prüfen.

## Schlüssel entfernen {#entfernen}

1. Auf **Entfernen** klicken.
2. Die Rückfrage mit **Entfernen** bestätigen.

Claude ist danach aus. Antworten an Gäste kommen dann wieder aus den festen Textbausteinen. Terminwünsche liest dann das lokale Modell oder die festen Regeln. Mehr dazu: [KI](hilfe:ki#claude).

## Schlüssel in der Konfiguration {#konfiguration}

Der Betreiber des Servers kann den Schlüssel in der Konfiguration eintragen (`Ai:Claude:ApiKey`). Ein solcher Schlüssel gilt für alle Betriebe des Servers.

Die Zeile zeigt dann „Aus der Konfiguration gesetzt: sk-ant-…“. Feld, **Speichern** und **Entfernen** sind dann gesperrt. **Prüfen** geht trotzdem. Eine Änderung dieses Schlüssels geht nur am Server, siehe „Server-Einstellungen“, Abschnitt KI.
