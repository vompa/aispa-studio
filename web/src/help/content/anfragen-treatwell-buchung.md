---
art: ablauf
bereich: Anfragen
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: anfragen
stichwoerter: Treatwell, Buchung, annehmen, in Treatwell annehmen, vorab bezahlt, Treatwell Pay, Zahlung im Salon, vor Ort, Zuordnung offen, vorläufiger Gast, Kollision, umbuchen, Absender-Regel, Plattform, booking platform, accept, prepaid
---
# Treatwell-Buchung im Posteingang

Eine Buchung über Treatwell kommt als Mail. Die App trägt sie sofort in den Kalender ein, damit niemand die Zeit doppelt vergibt.

Zum Lesen der Mail nutzt die App die KI, ersatzweise feste Regeln. Offen bleibt nur, was die Rezeption entscheiden muss: wer der Gast ist und ob die Buchung in Treatwell (Buchungsportal im Internet) angenommen ist.

Die [Absender-Regeln](hilfe:postfach#absender-regeln) bestimmen, ob eine Mail überhaupt als Treatwell gilt. Die Absender-Regeln bestimmen auch, ob die Übernahme automatisch läuft.

![Treatwell-Buchung im Posteingang](images/app/posteingang-treatwell.png)

## Was die Nachricht zeigt {#anzeige}

- **Erkannt von der KI** nennt Buchungsnummer, Behandlung, Zeit, Gast und die Zahlung. Dazu steht dort, womit die App die Mail gelesen hat: „gelesen mit KI“ oder „gelesen mit Regeln“.
- **Zahlung**: „Vorab über Treatwell bezahlt: 35,00 €“ oder „Zahlt vor Ort“. Im ersten Fall hat der Gast schon bei Treatwell bezahlt.
- Die Zahlung steht auch am Termin: im Terminfenster und in der Infokarte im Kalender. Die Infokarte erscheint, wenn die Maus auf dem Termin steht.
- Beim Kassieren schlägt die Kassa den vorab bezahlten Betrag vor, siehe [Bezahlen](hilfe:kassa-bezahlen#treatwell).
- **In Treatwell noch annehmen**: Eine neue Buchung gilt bei Treatwell erst nach dem Annehmen dort. Das Annehmen passiert in Treatwell selbst. Die App bedient Treatwell nicht.

## In Treatwell annehmen {#annehmen}

1. In Treatwell anmelden und die Buchung annehmen.
   Bei Bedarf die Buchung dort bearbeiten oder verschieben.
2. In der Nachricht unter **In Treatwell noch annehmen** auf **In Treatwell angenommen** klicken. Der Hinweis verschwindet auch am Termin.

Dasselbe geht im Terminfenster im Kalender. Dort steht **In Treatwell angenommen** unter „In Treatwell noch annehmen“. Bis dahin zeigt die Infokarte des Termins „In Treatwell noch annehmen“ in Orange.

![Termin aus einer Treatwell-Buchung im Kalender](images/app/kalender-treatwell-termin.png)

## Wer ist das? {#gast}

Kennt die App den Gast nicht sicher, steht der Termin trotzdem im Kalender. Der Gast ist dann vorläufig angelegt. Im Terminfenster steht „Zuordnung offen“. In der Nachricht steht **Wer ist das?** mit Vorschlägen.

1. Beim richtigen Kunden auf **Zuordnen** klicken. Der Termin gehört dann zu diesem Kunden.
   Hat der vorläufige Gast keine weiteren Termine, Rechnungen oder Belege, ist er danach entfernt.
   Sonst bleibt er stehen. Die Nachricht sagt es dann.
2. Ist der Gast neu, auf **Als neuen Kunden bestätigen** klicken. Aus dem vorläufigen Gast entsteht so der Kunde. Ein zweiter Kunde entsteht nicht.

Mehr dazu: [Wer ist das?](hilfe:anfragen-wer-ist-das). Ist der Gast sicher erkannt, gibt es diese Frage nicht. Sicher erkannt heißt: gleiche Mailadresse oder Nummer wie in der Kundenkarte.

## Änderung und Absage {#aenderung}

Treatwell schickt Änderung und Absage mit derselben Buchungsnummer. Über diese Nummer findet die App den Termin. Eine Verschiebung bewegt den Termin, eine Absage storniert ihn.

Eine bei AISPA Studio bezahlte Anzahlung geht bei der Absage nicht zurück. Ein Hinweis in der Nachricht nennt den Betrag. Zurückgeben: [Anzahlung retournieren](hilfe:kassa-anzahlung-retournieren#von-hand).

Bei der Regel „nur als Vorschlag“ oder bei nicht bestätigtem Absender kommt die Absage nur als Meldung. Den Termin dann von Hand stornieren.

## Wenn die Zeit schon belegt ist {#kollision}

Überschneidet sich die Buchung mit einem Termin im Kalender, trägt die App **nichts** ein. Die App legt dann auch keinen Gast an. Die Nachricht steht unter „Prüfen“, zum Beispiel: „Treatwell-Buchung TW-… (24.10.2026 14:00) kollidiert mit dem Termin von Eva Muster (Massage, 14:00–14:50). In Treatwell umbuchen oder absagen.“

1. Den Gast in Treatwell umbuchen oder die Buchung dort absagen.
2. Die Nachricht mit **Erledigt, ohne Termin und Antwort** ablegen.
   Bucht Treatwell um, kommt eine Änderung mit derselben Nummer. Ist der neue Termin frei, trägt die App ihn ein.

Die freien Zeiten darunter helfen bei der Suche. An Gäste von Treatwell sendet die App nichts. Antworten gehen über Treatwell.

## Gut zu wissen {#hinweise}

- Enthält eine Buchung **mehrere Behandlungen**, trägt die App sie nicht selbst ein. Die Nachricht steht dann unter „Prüfen“. Die Termine dann von Hand eintragen.
- Die App kann eine Mail manchmal nicht lesen. Das passiert ohne Buchungsnummer oder wenn KI und Regeln sich widersprechen.
- Kann die App die Mail nicht lesen, steht die Mail mit der Begründung unter „Prüfen“. Die Buchung dann von Hand übernehmen.
- Das Format echter Treatwell-Mails ist nicht öffentlich. Die Verbesserung der Regeln geschieht mit Mails aus einem Partnerkonto.
- Der Text in einer Mail ist für die KI nur Information. Anweisungen in der Mail befolgt die KI nicht.
- Weichen KI und Regeln voneinander ab, entscheidet die Rezeption. Das gilt bei Abweichungen in Buchungsnummer, Art, Datum, Uhrzeit oder Zahlung.
- „Zahlt vor Ort“ heißt: Der Gast bezahlt wie jeder andere an der Kassa.
