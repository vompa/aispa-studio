---
art: ablauf
bereich: Kassa
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: kassa
stichwoerter: bezahlen, Zahlung, bar, Bargeld, Karte, Bankomat, EC-Karte, Kreditkarte, Kartenterminal, Terminal, Überweisung, Sofortüberweisung, geteilt zahlen, Split, aufteilen, Rückgeld, Wechselgeld, Trinkgeld, stimmt so, aufrunden, tip, pay, cash, card payment, split payment, change
---
# Bezahlen

Rechts in der Kassa unter „Bezahlen“ steht für jede Zahlungsart der Kassa ein Betragsfeld. Ein Beleg entsteht erst mit **Bezahlen und Beleg erstellen**.

Der Beleg bekommt dann eine Signatur (der vorgeschriebene Prüfcode auf jedem Beleg). AISPA Studio speichert den Beleg im Kassenjournal.

## Bar {#bar}

1. Bei **Bar gegeben** den Betrag eintragen, den der Gast hinlegt, zum Beispiel `100`. Ein Klick in ein leeres Betragsfeld trägt schon den offenen Betrag ein und markiert ihn. Tippen ersetzt den markierten Betrag.
   Anderer Weg: **Rest** trägt genau den offenen Betrag ein, auch in ein befülltes Feld.
2. Unten erscheint das Rückgeld, zum Beispiel „Rückgeld: 11,00 €“.
3. Auf **Bezahlen und Beleg erstellen** klicken. Danach steht rechts „Bezahlt · Beleg Nr. …“ mit Zahlungsart, Betrag und Rückgeld. In der Mitte steht der Beleg.

- Ist ein [Barzahlungsrabatt](hilfe:kassa#barzahlungsrabatt) eingestellt, steht unter der Summe zum Beispiel „Bar 4,16 € günstiger (3 % Barzahlungsrabatt)“.
- Der Barzahlungsrabatt gilt nur, wenn der Gast alles bar bezahlt. **Rest** bei „Bar gegeben“ zieht ihn dann schon ab.

## Karte am eigenständigen Gerät {#karte}

Ohne angebundenes Kartenterminal den Betrag am Kartengerät selbst eintippen. Danach die Zahlung in der Kassa erfassen.

1. Den Betrag am Kartengerät kassieren und die Genehmigung abwarten.
2. In der Kassa bei **Karte** auf **Rest** klicken oder den Betrag eintragen.
3. Auf **Bezahlen und Beleg erstellen** klicken.

## Am angebundenen Kartenterminal {#kartenterminal}

Hat der Standort der Kassa ein eingerichtetes Kartenterminal, steht unter **Karte** der Knopf **Am Terminal zahlen**.

1. Bei **Karte** nichts eintragen. Dann geht der offene Rest ans Terminal.
   Anderer Weg: Bei **Karte** einen Teilbetrag eintragen.
2. Auf **Am Terminal zahlen** klicken. Es erscheint „Bitte Karte am Terminal …“.
3. Der Gast zahlt am Terminal. Die Kassa zeigt dann zum Beispiel „Genehmigt · Mastercard •••• 4711“ oder „Nicht genehmigt: …“.
4. Ist die Zahlung genehmigt, auf **Bezahlen und Beleg erstellen** klicken.

![Genehmigte Zahlung am Terminal](images/app/kassa-terminal.png)

- Solange das Terminal wartet, bricht **Abbrechen** die Zahlung ab.
- Manchmal genehmigt das Terminal eine abgebrochene Zahlung trotzdem. Ist die Rechnung dann schon verworfen oder bezahlt, storniert die Kassa die Zahlung am Terminal. Scheitert das, steht die Zahlung beim [Tagesabschluss](hilfe:kassa-tagesabschluss).
- **Kartenzahlung stornieren** hebt eine genehmigte, noch nicht kassierte Zahlung am Terminal auf.
- Das Betragsfeld der Karte bleibt gesperrt, solange die Zahlung läuft oder genehmigt ist. Der Hinweis am Feld nennt den Grund.
- Jede genehmigte Kartenzahlung braucht einen Beleg. Erst nach dem Bezahlen oder dem Storno am Terminal geht Folgendes: Parken, Verwerfen, eine andere Rechnung öffnen.
- Das Terminal unter „Geräte“ an dem PC wählen, neben dem es steht: [Kartenterminal einrichten](hilfe:geraete-kartenterminal-einrichten).

## Sofortüberweisung {#sofortueberweisung}

1. Bei **Sofortüberweisung** auf **Zahlungsdaten anzeigen** klicken. Die Kassa trägt den Betrag ein: den Betrag des Felds, sonst den offenen Rest. Die Kassa zeigt dann Empfänger, IBAN, Betrag und einen QR-Code.
2. Der Gast scannt den QR-Code mit seiner Banking-App und überweist an diese Daten. Ist das Geld da, auf **Bezahlen und Beleg erstellen** klicken.

- Der QR-Code enthält genau die Daten der Kassa. Nach einer Änderung des Betrags verschwindet der QR-Code. Dann erneut auf **Zahlungsdaten anzeigen** klicken.
- Der Zahlungstext (EPC, die Überweisungsdaten als Text) steht zum Kopieren im Feld darunter.
- Fehlt dem Konto der Kassa die Bankverbindung, nennt die Kassa den Grund. Das Feld bleibt dann leer.

## Über Treatwell bezahlt {#treatwell}

Hat der Gast eine Treatwell-Buchung vorab über Treatwell (Buchungsportal im Internet) bezahlt, zeigt die Kassa einen grünen Hinweis. Der Hinweis steht beim Kassieren dieses Termins: „Vorab über Treatwell bezahlt: 35,00 € (Buchung TW-…)“. Dazu erscheint das Feld **Über Treatwell bezahlt** mit dem vorab bezahlten Betrag. Das Feld erscheint nur bei solchen Terminen.

1. Den Termin wie gewohnt kassieren, siehe [Termin kassieren](hilfe:kalender-kassieren). Das Feld **Über Treatwell bezahlt** ist schon ausgefüllt. Der Betrag ist höchstens der Preis des Termins.
2. Kostet die Behandlung mehr als vorab bezahlt, zahlt der Gast den Rest mit anderer Zahlungsart. Ein Beispiel: bar bei **Bar gegeben**.
3. Auf **Bezahlen und Beleg erstellen** klicken.

- Die Kassa verlangt den Betrag **nicht noch einmal vom Gast**. Die Kassa bucht den Umsatz trotzdem wie jeden anderen.
- Der Beleg nennt die volle Leistung mit Steuer und Erlöskonto. Der Beleg zeigt auch die Zahlungsart „Über Treatwell bezahlt“ mit der Buchungsnummer.
- Treatwell rechnet mit dem Spa ab. In der Buchhaltung steht der Betrag auf dem Konto „Treatwell (Forderung, vorab bezahlt)“, siehe [Kontenzuordnung](hilfe:buchhaltung#treatwell).
- Die Zahlungsart gilt nur für Termine mit Vorauszahlung und nur bis zu diesem Betrag. Sonst meldet die Kassa „… keine Vorauszahlung über Treatwell“.
- Je Termin geht die Zahlungsart nur einmal. Nach einem Storno des Belegs geht sie wieder.
- Weicht der Treatwell-Preis vom Preis der Behandlung ab, rechnet die Kassa mit dem Behandlungspreis. Der vorab bezahlte Betrag ist auf diesen Preis begrenzt. Eine Differenz beim Kassieren klären.

## Geteilt mit mehreren Zahlungsarten {#geteilt}

Ein Beleg geht auch mit mehreren Zahlungsarten. Ein Beispiel: ein Teil mit Gutschein, ein Teil mit Karte und der Rest bar.

1. Bei der ersten Zahlungsart den Teilbetrag eintragen, zum Beispiel bei **Gutschein** `50` und den Code.
2. Bei der nächsten Zahlungsart auf **Rest** klicken oder einen weiteren Teilbetrag eintragen.
3. Unter den Feldern steht „Noch offen: …“, bis alles gedeckt ist. Dann steht dort „Alles gedeckt“.
4. Auf **Bezahlen und Beleg erstellen** klicken.

![Beleg Nr. 1842 mit Gutschein, Bar und Rückgeld 11,20 €](images/app/kassa-beleg.png)

- Rückgeld gibt es nur bar. Mit Karte, Sofortüberweisung oder Gutschein zusammen nicht mehr als den offenen Betrag eintragen. Ausnahme: Der Rest ist [Trinkgeld](#trinkgeld).
- Die Kassa teilt eine Rechnung nicht nach Positionen (Zeilen der Rechnung) oder Personen auf. Für getrennte Zahlungen die Positionen auf getrennte Rechnungen setzen.

## Trinkgeld {#trinkgeld}

Trinkgeld über die Kassa bei **Trinkgeld** eintragen. Ein Beispiel: Der Gast sagt bei 89,00 € „100, stimmt so“ und zahlt mit der Karte. Das Trinkgeld ist kein Umsatz des Spas. Es gilt der behandelnden Person oder dem Team, siehe unten.

1. Bei **Karte** den ganzen Betrag eintragen, den der Gast zahlt, zum Beispiel `100`.
2. Unter den Feldern steht „Zu viel: 11,00 € über dem offenen Betrag“. Auf **Als Trinkgeld eintragen** klicken. Bei **Trinkgeld** steht dann `11,00`.
3. Auf **Bezahlen und Beleg erstellen** klicken.

![Kassa mit 100,00 € auf der Karte und 11,00 € Trinkgeld](images/app/kassa-trinkgeld.png)

- Anderer Weg: Das Trinkgeld zuerst bei **Trinkgeld** eintragen. **Rest** rechnet es dann mit.
- Bar: Bei **Bar gegeben** steht, was der Gast hinlegt. Das Rückgeld rechnet die Kassa nach Abzug des Trinkgelds.
- Der Beleg nennt „Trinkgeld (kein Umsatz)“ bei den Zahlungen. Summe, Steuer und Erlöskonten bleiben ohne Trinkgeld.
- Das Trinkgeld gilt der Person, die die Termine des Belegs behandelt hat. Stehen Termine mehrerer Personen oder nur Artikel auf dem Beleg, gilt es dem Team.
- Im Tagesabschluss steht unter den Zahlungsarten „davon Trinkgeld (kein Umsatz)“. Darunter stehen je Person „Trinkgeld <Name>“ und „Trinkgeld Team“. So zeigt der Tagesabschluss, wem wie viel auszuzahlen ist.
- Bares Trinkgeld liegt in der Lade, bis jemand es als Entnahme auszahlt, siehe [Kassenlade](hilfe:kassa-tagesabschluss).
- Die Buchhaltung führt das Trinkgeld auf einem eigenen Konto, siehe [Trinkgeld für das Team](hilfe:buchhaltung#trinkgeld).

## Nach dem Bezahlen {#nach-dem-bezahlen}

Die Mitte zeigt „Bezahlt“ mit dem Beleg, der Signatur und ausgestellten Gutscheinen. Bei der Signatur steht „Signiert nach RKSV“, in Deutschland „Signiert (TSE)“. Die RKSV ist die Vorschrift für Registrierkassen in Österreich. Die TSE ist das Pflichtgerät für Kassen in Deutschland.

Ist unter „Geräte“ automatisches Drucken eingeschaltet, druckt der Bondrucker sofort. Sonst auf **Drucken** klicken. Ohne eingerichteten Bondrucker ist der Knopf grau. Daneben steht dann der Hinweis auf „Geräte“.

Ist ein Empfänger erfasst, druckt der Bondrucker die Rechnung mit Empfänger. Für eine Firmenrechnung siehe [Rechnung mit Empfänger](hilfe:kassa-rechnung-mit-empfaenger). Das × im Kopf des Belegs schließt den Beleg.

## Gut zu wissen {#hinweise}

- **Bezahlen und Beleg erstellen** bleibt grau, solange etwas offen ist.
- Steht unter den Feldern „Nichts mehr offen“, hat eine Anzahlung schon alles gedeckt. Der Beleg entsteht dann ohne Zahlung. Trinkgeld geht in diesem Fall nicht über die Kassa.
- **Bezahlen und Beleg erstellen** bleibt auch grau, wenn ein Betrag nicht gültig ist. Die Meldung lautet dann „Betrag nicht lesbar“.
- **Bezahlen und Beleg erstellen** bleibt auch grau, wenn ein Gutschein-Code fehlt oder das Terminal noch wartet.
- Steht oben „Unklar, ob gebucht“, kam zur Zahlung keine Antwort. Die Zahlung nicht neu erfassen. Ist eine andere Rechnung offen, führt der Knopf darunter (**Rechnung von … öffnen**) zurück.
- Zuerst den Stand prüfen: oben **Aktualisieren** wählen. Danach an derselben Rechnung noch einmal buchen; schon erhaltenes Geld nicht noch einmal nehmen. Eine schon bezahlte Rechnung wird kein zweites Mal kassiert.
- Ist die Zahlung gebucht, nennt eine grüne Leiste Betrag, Belegnummer und Rückgeld.
- Ist eine Karte zur Rechnung offen, steht sie beim Öffnen wieder in der Kartenzeile. Erst mit ihr kassieren, sie abbrechen oder stornieren. Sonst geht keine andere Zahlung. Antwortet das Terminal beim Storno nicht, hilft der Vermerk unter **Kassenlade & Abschluss**. Ihn darf nur die Kassenaufsicht setzen.
- Beträge mit dem Dezimalzeichen von Windows eingeben, zum Beispiel `12,50`. Mit Deutsch (Österreich) gilt auch `12.50`.
- Steht „Sicherheitseinrichtung ausgefallen“ auf dem Beleg, ist die Signatur gerade nicht erreichbar. Der Beleg gilt trotzdem und trägt den vorgeschriebenen Hinweis.
- Siehe auch [Gutschein einlösen](hilfe:kassa-gutschein-einloesen) und [Beleg stornieren](hilfe:kassa-beleg-stornieren).
