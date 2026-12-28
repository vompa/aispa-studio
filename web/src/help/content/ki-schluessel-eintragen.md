---
art: ablauf
bereich: Stammdaten
oberflaeche: verwaltung
rollen: inhaber
seite: verwaltung
stichwoerter: Claude-Schlüssel, API-Schlüssel, API Key, KI-Anbieter, Schlüssel eintragen, Schlüssel prüfen, Schlüssel entfernen, Claude einschalten, Claude Console, Guthaben, enter api key, claude key
---
# Claude-Schlüssel eintragen

Claude braucht einen API-Schlüssel von Anthropic. Inhaber und Manager tragen ihn in der Windows-App ein.

Der Schlüssel gilt sofort und nur für diesen Betrieb, ohne Neustart. AISPA Studio speichert ihn verschlüsselt. Danach zeigt AISPA Studio nur noch den Anfang und die letzten vier Zeichen. Ein Beispiel ist „sk-ant-…a1b2“.

## Anbieter {#anbieter}

Das Feld **Anbieter** legt fest, von welchem KI-Anbieter der Schlüssel stammt. Zur Wahl steht „Anthropic (Claude)“. Weitere Anbieter kommen erst dazu, wenn AISPA Studio sie unterstützt.

## Schlüssel eintragen {#eintragen}

![KI-Seite mit API-Schlüssel, Feld Neuer Schlüssel und Knöpfen Speichern, Prüfen](images/app/verwaltung-ki.png)

1. In der Claude Console (`console.anthropic.com`) unter **API Keys** einen Schlüssel erstellen und kopieren. Er beginnt mit „sk-ant-“.
2. In der Verwaltung **Kontakt** › **KI** öffnen.
3. Bei **Anbieter** „Anthropic (Claude)“ wählen.
4. Den Schlüssel bei **Neuer Schlüssel** einfügen.
5. Auf **Speichern** klicken. Die Seite zeigt „Eingetragen: sk-ant-…“. Bei Claude steht „Eingeschaltet.“
6. Auf **Prüfen** klicken. AISPA Studio schickt eine kurze Testanfrage an Claude und meldet das Ergebnis.

Ein neuer Schlüssel ersetzt den alten. Dazu den neuen Schlüssel wieder bei **Neuer Schlüssel** einfügen und speichern.

## Ergebnis der Prüfung {#pruefen}

- **Gültig:** Claude hat geantwortet. Alles ist bereit.
- **Ungültig:** Anthropic lehnt den Schlüssel ab, zum Beispiel nach dem Löschen des Schlüssels. In der Claude Console einen neuen Schlüssel erstellen und eintragen.
- **Kein Guthaben oder Limit erreicht:** Der Schlüssel stimmt. Aber das Konto hat kein Guthaben mehr, oder ein Limit ist erreicht. In der Claude Console unter **Billing** prüfen.
- **Nicht erreichbar:** Claude antwortet gerade nicht, meist fehlt die Internetverbindung. Später noch einmal prüfen.

## Schlüssel entfernen {#entfernen}

1. Auf **Entfernen** klicken.
2. Die Rückfrage mit **Entfernen** bestätigen.

Claude ist danach aus. Antworten an Gäste kommen dann wieder aus den festen Textbausteinen. Terminwünsche liest dann das lokale Modell. Ohne Modell warten sie im Posteingang. Mehr dazu: [KI](hilfe:ki#claude).

## Vertrag und Datenschutz {#vertrag}

- Jedes Spa schließt mit dem eigenen Konto selbst einen Vertrag ab.
- Vertragspartner für Österreich, Deutschland und die Schweiz ist Anthropic Ireland, Limited.
- Der Vertrag entsteht durch Zustimmung zu den Geschäftsbedingungen oder die erste Nutzung.
- Der Vertrag zur Auftragsverarbeitung ist Teil dieser Geschäftsbedingungen.
- Ein privates Claude-Abo genügt nicht. Nötig ist ein Konto in der Claude Console.
- Anthropic speichert die Daten in den USA. Die Verarbeitung kann weltweit erfolgen.
- Anthropic bewahrt die Daten in der Regel 30 Tage auf.
- Bei Verstößen gegen die Nutzungsregeln kann es länger sein.
- Anthropic trainiert keine Modelle mit den Daten.
- Offen: Der Vertrag führt bei besonderen Arten von Daten „None“ an. Gesundheitsangaben sind dort also nicht genannt.

Das tut das Spa selbst:

1. Die eigene Datenschutzerklärung um den KI-Dienst ergänzen.
2. Das Verzeichnis der Verarbeitungen um den KI-Dienst ergänzen.
3. Die Adresse der Datenschutzerklärung in den Firmendaten eintragen: [Firmendaten](hilfe:firmendaten#datenschutzerklaerung).

### Muster für die Datenschutzerklärung {#muster}

Der Text ist ein Muster. Das Spa passt ihn an den eigenen Betrieb an.

„**KI-Dienst.** Wir nutzen Claude von Anthropic. Vertragspartner ist Anthropic Ireland, Limited.

**Daten:** Nachrichten an uns per E-Mail, SMS, WhatsApp und Telefon samt Absender und Inhalt. Außerdem Fragen in der Online-Buchung, Angaben zu Terminen und fotografierte Anamnesebögen.

**Zweck:** Terminwünsche lesen, Antworten vorschlagen, übersetzen, Bögen übertragen und an Behandlungen erinnern.

**Empfänger:** Anthropic und die Unterauftragnehmer von Anthropic.

**USA:** Anthropic speichert die Daten in den USA und kann sie weltweit verarbeiten. Grundlage sind die Standardvertragsklauseln der EU-Kommission. Eine Kopie gibt es bei uns auf Anfrage.

**Rechtsgrundlage:** Anfrage und Vertrag (Art. 6 Abs. 1 lit. b DSGVO). Bei Erinnerungen und Anamnesebögen die Einwilligung (Art. 6 Abs. 1 lit. a, Art. 9 Abs. 2 lit. a DSGVO).“

## Schlüssel in der Konfiguration {#konfiguration}

Der Betreiber des Servers kann den Schlüssel in der Konfiguration eintragen (`Ai:Claude:ApiKey`). Ein solcher Schlüssel gilt für alle Betriebe des Servers.

Die Zeile zeigt dann „Aus der Konfiguration gesetzt: sk-ant-…“. Feld, **Speichern** und **Entfernen** sind dann gesperrt. **Prüfen** geht trotzdem. Eine Änderung dieses Schlüssels geht nur am Server, siehe „Server-Einstellungen“, Abschnitt KI.

Betreibt jemand den Server für mehrere Spas und setzt dort den Schlüssel, gilt:

- Der Betreiber ist Vertragspartner von Anthropic.
- Er braucht mit jedem Spa einen eigenen Vertrag zur Auftragsverarbeitung.
- Dieser Vertrag nennt Anthropic als weiteren Dienstleister.
