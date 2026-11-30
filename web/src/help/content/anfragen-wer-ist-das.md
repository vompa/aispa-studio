---
art: ablauf
bereich: Anfragen
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: anfragen
stichwoerter: Wer ist das, Kunde zuordnen, Absender zuordnen, Kundenzuordnung, Vorschlag übernehmen, neu anlegen, Zuordnung lösen, Adresse merken, Nummer merken, doppelter Kunde, Dublette, unbekannter Absender, assign customer, match sender, duplicate
betrieb: server
---
# Wer ist das? Absender einem Kunden zuordnen

Nur bei sicher erkanntem Absender bucht die KI-Terminannahme und antwortet mit Daten aus der Kundenkarte. In allen anderen Fällen schlägt die Terminannahme bis zu drei Kunden vor. Die Rezeption entscheidet.

Sicher kennt die Terminannahme den Absender, wenn Mailadresse oder Telefonnummer mit einem Kunden übereinstimmen. Als Mailadresse zählt die Hauptadresse oder eine weitere Adresse.

Bis zur Entscheidung bucht die Terminannahme nichts und legt niemanden an. Im Antwortentwurf steht bis dahin nichts aus der Kundenkarte: keine Termine, Guthaben, Pakete, Vorlieben oder Kennzeichen.

![Anfrage mit Vorschlägen unter „Wer ist das?“](images/app/posteingang-wer-ist-das.png)

![Kundenübersicht zu einem Vorschlag](images/app/posteingang-wer-ist-das-kundenuebersicht.png)

## Vorschlag übernehmen {#zuordnen}

1. In der Navigation **Anfragen** öffnen und die Nachricht mit Status „Prüfen“ anklicken.
   In der Nachricht steht der Abschnitt **Wer ist das?** mit bis zu drei Kunden. Der Abschnitt sagt auch, dass eine Buchung erst nach der Entscheidung kommt.
2. Zu jedem Vorschlag steht, warum er passt, zum Beispiel „gleicher Name, Telefon endet auf 4567, letzter Besuch 14.09.2026“.
   Darunter steht, wie sicher der Vorschlag ist, zum Beispiel „Name und ein weiteres Merkmal passen“. Die besten Vorschläge stehen oben.
   Ein Klick auf den Namen zeigt die [Kundenübersicht](hilfe:seite-anfragen#kundenuebersicht) wie im Kalender. Die Kundenübersicht zeigt Telefon, Mailadresse, Besuche, nächste Termine und Kennzeichen.
3. Bei Bedarf das Häkchen **Beim Zuordnen Adresse/Nummer merken** setzen. Das Häkchen gilt nur für **Zuordnen**, nicht für **Neu anlegen**.
   - Mit dem Häkchen merkt sich die Kundenkarte die Mailadresse oder Nummer des Absenders. Die nächste Nachricht von dort ist dann sicher zugeordnet.
   - Hat die Karte noch keine Mailadresse, ist die gemerkte Adresse die Hauptadresse. Sonst ist sie eine weitere Adresse.
   - Eine Nummer kommt nur in die Karte, wenn die Karte noch keine Nummer hat.
4. Beim richtigen Kunden auf **Zuordnen** klicken. Es erscheint „Zugeordnet: …“.
5. Danach geht alles wie sonst. Aus „Freie Zeiten“ buchen, siehe [Anfrage annehmen](hilfe:anfragen-annehmen).
   Bei einer Absage den Termin stornieren, siehe [Absage stornieren](hilfe:anfragen-absage-stornieren).
   Die Antwort senden, siehe [Antwort freigeben](hilfe:anfragen-antwort-freigeben).

## Niemand passt: neu anlegen {#neu-anlegen}

Auf **Neu anlegen** klicken. Die App legt einen Kunden mit Name, Telefon und Mailadresse aus der Nachricht an. Dann ordnet die App die Nachricht diesem Kunden zu.

Die Kundenkarte vermerkt „Aus Mail angelegt, bitte Angaben prüfen“. Bei Bedarf die Angaben dort mit **Bearbeiten** korrigieren.

## Zuordnung lösen {#loesen}

War es doch ein anderer Kunde, steht in der geöffneten Nachricht **Zuordnung lösen**. Nach dem Lösen erscheint dieser Kunde nicht mehr als Vorschlag. Die Suche nach Vorschlägen läuft dann ohne ihn neu.

Die Nachricht wartet danach wieder auf die Entscheidung. Das Lösen geht nur, solange kein Termin gebucht oder storniert ist.

## Gut zu wissen {#hinweise}

- Wann die Terminannahme selbst zuordnet und wann sie Vorschläge macht: [Wann die Terminannahme einen Absender selbst zuordnet](hilfe:anfragen-wann-die-ki-zuordnet).
- Treatwell ist ein Buchungsportal im Internet. Treatwell-Buchungen gehen anders: Der Termin steht sofort im Kalender und belegt die Zeit. Das gilt auch, wenn der Gast noch nicht sicher zugeordnet ist.
- Der Gast ist dann vorläufig angelegt, mit dem Hinweis „Zuordnung offen“. Mit **Zuordnen** gehört der Termin dann zum gewählten Kunden.
- Nach dem **Zuordnen** gilt: Hat der vorläufige Gast keine weiteren Termine, Rechnungen oder Belege, entfernt AISPA Studio ihn. Sonst bleibt er stehen. Die Nachricht sagt dann, dass der Gast bleibt.
- **Als neuen Kunden bestätigen** macht den vorläufigen Gast zum Kunden. Siehe [Treatwell-Buchung im Posteingang](hilfe:anfragen-treatwell-buchung).
- „Freie Zeiten“ sind schon vorgeschlagen. Eine Buchung gibt es aber erst nach der Zuordnung. Wer vorher eine Zeit anklickt, bekommt „Wer ist das?“ als Meldung.
- Zuordnen, Neu anlegen und Lösen gehen nur mit Verbindung. Ohne Verbindung steht „Ohne Verbindung nicht möglich …“.
- Hat die Rezeption einen Vorschlag zugeordnet, gilt die Zuordnung auch für die Antwort des Gastes.
- Passen Name, Telefon oder Adresse zu einem vorhandenen Kunden, zeigt die App beim Anlegen „Gibt es schon?“. Mehr dazu: [Neue Kundin oder neuen Kunden anlegen](hilfe:kunden-anlegen).
