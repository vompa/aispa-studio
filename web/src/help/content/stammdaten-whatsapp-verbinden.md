---
art: ablauf
bereich: Stammdaten
oberflaeche: verwaltung
rollen: inhaber, manager
seite: verwaltung
stichwoerter: WhatsApp verbinden, WhatsApp-Nummer, Meta, Cloud API, Twilio, Webhook, Verify Token, Prüfschlüssel, Terminannahme per WhatsApp, connect whatsapp
betrieb: server
---
# WhatsApp verbinden

Eine WhatsApp-Nummer des Spas mit der KI-Terminannahme verbinden. Nachrichten an diese Nummer landen im Posteingang. Einrichten dürfen das nur Inhaber und Manager. Bei Meta gelingt das am besten mit der IT-Betreuung.

## Voraussetzungen {#voraussetzungen}

- Ein Business-Konto bei Meta oder ein Konto bei Twilio mit einem WhatsApp-Absender.
- Der Server von AISPA Studio ist aus dem Internet über HTTPS erreichbar.
- Für Terminerinnerungen: eine vom Anbieter freigegebene Vorlage, siehe [Terminerinnerungen einstellen](hilfe:stammdaten-erinnerungen-einstellen).

> Hinweis: Vorschau: noch nicht mit echten Konten bei Meta und Twilio erprobt.

## Was vorher bei Meta eingerichtet sein muss {#vorher-bei-meta}

Die Einrichtung bei Meta gelingt am besten mit der IT-Betreuung.

- Eine Entwickler-App bei Meta mit dem Produkt WhatsApp.
- Eine Nummer, die in dieser App registriert ist.
- Ein dauerhaftes Token mit Zugriff auf WhatsApp.

> Achtung: Offen ist, ob die Nummer danach in der Handy-App nutzbar bleibt. Das vor dem Umstellen beim Anbieter klären.

## Schritte in AISPA Studio {#schritte}

1. In der Verwaltung **Kontakt** › **Postfach & Nummern** öffnen.
2. Unter **WhatsApp** auf **WhatsApp verbinden** klicken.
3. Eine **Bezeichnung** eintragen und bei **Standort** einen Standort oder „Alle Standorte“ wählen.
4. Den **Anbieter** wählen und die **Nummer** mit Landesvorwahl eintragen.
5. Bei Meta **Phone-Number-ID**, **Zugangstoken** und **App-Geheimnis** eintragen.
   Bei Twilio **Account SID** und **Auth-Token** eintragen.
6. Auf **Speichern** klicken. Darunter erscheint „Beim Anbieter eintragen“.
7. Die Werte beim Anbieter eintragen, wie unten beschrieben.
8. Auf der Karte auf **Prüfen** klicken. Die Verbindung muss geprüft sein.
9. Von einem anderen Telefon eine Nachricht an die Nummer senden. Sie erscheint im Posteingang.

Der Schalter **Beantworten** auf der Karte ist danach eingeschaltet. Ausgeschaltet kommen Nachrichten weiter an und stehen unter „Prüfen“, ohne KI und ohne Antwort.

![Seitenleiste einer WhatsApp-Verbindung mit Webhook-Adresse und Prüfschlüssel zum Kopieren](images/app/verwaltung-postfach-whatsapp.png)

## Bei Meta eintragen {#meta}

Die Werte stehen in den Einstellungen der App bei Meta, im Bereich für WhatsApp. Stand Dezember 2026, nicht an einem echten Konto geprüft.

- **Phone-Number-ID**: bei der WhatsApp-Nummer.
- Mehrere Nummern einer App: jede Nummer in AISPA Studio verbinden. Bei Meta genügt die Webhook-Adresse einer dieser Verbindungen, mit deren **Prüfschlüssel**. Alle tragen dasselbe **App-Geheimnis**.
- **Zugangstoken**: ein dauerhaftes Token mit Zugriff auf WhatsApp. Das vorläufige Token der Testansicht läuft ab.
- **App-Geheimnis**: in den Grundeinstellungen der App.

Beim Webhook für WhatsApp eintragen:

1. Die **Webhook-Adresse** als Callback-URL.
2. Den **Prüfschlüssel** als Verify Token.
3. Das Feld „messages“ abonnieren.

## Bei Twilio eintragen {#twilio}

- **Account SID** und **Auth-Token** stehen in der Konsole von Twilio.
- Die **Webhook-Adresse** beim WhatsApp-Absender unter „When a message comes in“ eintragen.

## Wenn nichts ankommt {#nichts-kommt-an}

1. In der Verwaltung **Kontakt** › **Postfach & Nummern** öffnen.
2. An der Karte die Marke, die letzte Nachricht und die roten Leisten lesen.
3. Den Weg zum Satz aus der Tabelle gehen.
4. Auf der Karte auf **Prüfen** klicken.
5. Eine Nachricht von einem anderen Telefon senden.

**Verbindung geprüft** heißt: Der Anbieter nimmt den Zugang an. Ob Nachrichten ankommen, zeigt **Letzte Nachricht empfangen**.

![Karte einer WhatsApp-Verbindung mit Marke „Fehler“ und zwei roten Leisten](images/app/verwaltung-postfach-whatsapp-fehler.png)

| Satz an der Karte | Weg |
| --- | --- |
| „Meta lehnt das Zugangstoken ab. Neues Token eintragen.“ | Ein dauerhaftes Token unter **Bearbeiten** eintragen. |
| „Dem Zugangstoken fehlt die Berechtigung für diese Nummer. Die Berechtigungen bei Meta prüfen.“ | Bei Meta die Berechtigungen des Tokens prüfen. |
| „Meta kennt die Phone-Number-ID nicht. Die ID prüfen.“ | Die **Phone-Number-ID** mit den Angaben bei Meta vergleichen. |
| „Die Nummer ist bei Meta nicht registriert. Die Registrierung im WhatsApp-Manager abschließen.“ | Die Registrierung bei Meta abschließen. |
| „Meta hat die Anfrage abgelehnt. Die Angaben prüfen.“ | ID, Token und Nummer prüfen. |
| „Twilio lehnt die Anmeldung ab. Account SID und Auth-Token prüfen.“ | Beide Werte mit der Twilio-Konsole vergleichen. |
| „Die Nummer ist bei Twilio kein WhatsApp-Absender. Den Absender in der Twilio-Konsole prüfen.“ | Bei Twilio den WhatsApp-Absender einrichten. |
| „Twilio hat die Anfrage abgelehnt. Die Angaben prüfen.“ | Zugangsdaten und Nummer prüfen. |
| „Meta ist nicht erreichbar. Später erneut versuchen.“ oder dasselbe mit Twilio | Später erneut **Prüfen**. |
| „Der Versand über Meta ist gescheitert. Die Verbindung prüfen.“ oder dasselbe mit Twilio | **Prüfen** und die Angaben vergleichen. |

**Nachricht abgewiesen** heißt: Die Signatur des Anbieters passt nicht.

- Bei Meta das **App-Geheimnis** neu eintragen.
- Bei Twilio das **Auth-Token** und die Webhook-Adresse prüfen.

**Dieser Server hat keine öffentliche Adresse** heißt: Meta und Twilio erreichen den Server nicht. Der Betreiber richtet eine öffentliche HTTPS-Adresse ein.

Kommt weiterhin nichts an, die Webhook-Adresse beim Anbieter vergleichen. Bei Meta muss das Feld „messages“ abonniert sein.

## Gut zu wissen {#hinweise}

- Ohne eigene Verbindung kann der Betreiber eine Nummer zuordnen, siehe [Nummern](hilfe:postfach#nummern).
- SMS und Anrufe richtet weiter der Betreiber ein.

Felder im Einzelnen: [WhatsApp](hilfe:postfach#whatsapp).
