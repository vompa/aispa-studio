---
art: seite
bereich: Anfragen
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: anfragen
stichwoerter: Anfragen, Posteingang, Inbox, Mails, Nachrichten, SMS, WhatsApp, Anruf, Treatwell, KI-Terminannahme, Terminanfrage, Buchungsanfrage, inbox, messages, booking requests
betrieb: server
---
# Seite „Anfragen“ in der Windows-App

Die Seite „Anfragen“ ist der Posteingang der KI-Terminannahme. Dort stehen Anfragen per Mail, SMS, WhatsApp, Anruf und Treatwell.

Die KI liest jede Nachricht, erkennt den Wunsch, sucht freie Zeiten und entwirft eine Antwort. Ab Werk trägt die Rezeption die Zeit ein. AISPA Studio sendet die Antwort erst, wenn die Rezeption freigibt.

Eine Anfrage bekommt sofort eine Eingangsbestätigung: „Ihre Anfrage wird bearbeitet. Noch ist nichts gebucht.“ Jeder Absender bekommt sie höchstens einmal in 24 Stunden. Spam, Werbung und automatische Mails bekommen keine, ebenso wenig Nachrichten, die schon gebucht sind. Siehe [Postfach & Nummern](hilfe:postfach#einstufung).

Die Seite sehen alle, die Termine buchen dürfen (Inhaber, Manager, Standortleitung, Rezeption). Sie erscheint nur, wenn die Terminannahme eingeschaltet ist. Im Einzelplatz-Betrieb (AISPA Studio läuft nur auf einem PC, ohne Server) ist die Terminannahme meist aus. Die Zahl am Symbol in der Navigation nennt die Nachrichten, die auf eine Entscheidung warten.

![Posteingang mit geöffneter Anfrage](images/app/posteingang.png)

## Kopfzeile {#kopfzeile}

- **nur „Prüfen“** zeigt nur Nachrichten, bei denen die Rezeption entscheiden muss.
- „Live“ oder „Nicht live“ sagt, ob neue Nachrichten sofort erscheinen oder die App regelmäßig nachfragt.
- Der Knopf mit den Pfeilen (**Aktualisieren**) lädt die Liste neu.

## Liste {#liste}

Links stehen die Nachrichten. Offene Nachrichten (**Prüfen**, **Vorschlag**, **Fehler**) stehen immer in der Liste. Von den übrigen zeigt die App die 100 neuesten. Sind 100 erreicht, sagt die App das unter der Liste.

Jede Nachricht zeigt Status, Absender, Kanal, Uhrzeit, Betreff und das, was die KI erkannt hat. Es gibt diese Status:

- **In Arbeit**: Die KI verarbeitet die Nachricht noch.
- **Prüfen**: Die Rezeption muss entscheiden.
- **Vorschlag**: Die KI hat freie Zeiten vorgeschlagen.
- **Eingetragen**: Der Termin steht im Kalender.
- **Storniert**: Der Termin ist auf Wunsch storniert.
- **Erledigt**: Die Nachricht ist ohne Termin und Antwort abgeschlossen.
- **Fehler**: Die Verarbeitung ist fehlgeschlagen.
- **Wartet auf KI**: Die KI war nicht erreichbar oder am Limit. Das Programm versucht es alle fünf Minuten erneut.
- **Aussortiert**: Die KI hat die Nachricht als Spam, Werbung oder auffällig eingestuft. **Zurückholen** lässt die Terminannahme sie normal bearbeiten.

## Einzelheiten {#einzelheiten}

Rechts steht die gewählte Nachricht.

### Nachricht und Absender {#einzelheiten-nachricht}

- Absender und Status, darunter gleich die Nachricht selbst. Bei fremder Sprache gibt es dort **DE**. Beim erkannten Kunden stehen Initialen, siehe [Kundenübersicht](hilfe:seite-anfragen#kundenuebersicht).
- Das, was die KI erkannt hat.
- Bei unbekanntem Absender steht dort „Wer ist das?“ mit Vorschlägen. Dazu gehören **Zuordnen**, **Neu anlegen** und **Beim Zuordnen Adresse/Nummer merken**. Nach der Entscheidung steht dort „Zugeordnet: …“ mit **Zuordnung lösen**.

### Termin und Antwort {#einzelheiten-termin}

- Eine vorgemerkte Zeit mit **Bestätigen** und **Freigeben**.
- Bei einer Absage steht dort **Termin stornieren**.
- Der Antwortentwurf mit **Entwurf speichern**, **Senden** und den Knöpfen zum Überarbeiten mit KI.
- Neben einer Terminanfrage steht rechts **Freie Zeit** mit **Vormerken und vorschlagen**.

### Abschluss und Treatwell {#einzelheiten-abschluss}

- Ganz unten stehen **Erneut verarbeiten** und **Erledigt, ohne Termin und Antwort**. **Erneut verarbeiten** gibt es bei einem Fehler.
- Bei einer Treatwell-Buchung stehen dazu „Vorab über Treatwell bezahlt: …“ oder „Zahlt vor Ort“. Dazu kommt der Abschnitt „In Treatwell noch annehmen“ mit **In Treatwell angenommen**. Mehr dazu unter [Treatwell-Buchung im Posteingang](hilfe:anfragen-treatwell-buchung).

## Kundenübersicht {#kundenuebersicht}

Bei einem zugeordneten Absender stehen oben die **Initialen** und der Name aus der Kundenkarte. Darunter steht der Absender, wie er geschrieben hat.

Ein Klick auf Initialen oder Namen zeigt die Kundenübersicht. Sie ist dieselbe wie im [Kalender](hilfe:seite-kalender#kundenuebersicht). Die Übersicht zeigt:

- Anrede
- Telefon und Mailadresse zum Kopieren. Daneben steht kurz „Kopiert.“
- Besuche in zwölf Monaten
- nächste Termine
- Kennzeichen
- Notiz
- Wünsche
- offene Pakete

**Kundenkarte öffnen** wechselt zu den Kunden. **Bearbeiten** öffnet dort gleich die Kundendaten. Unter „Wer ist das?“ zeigt ein Klick auf den Namen eines Vorschlags dieselbe Übersicht.

![Erkannter Absender mit geöffneter Kundenübersicht](images/app/posteingang-kundenuebersicht.png)

Bei einem unbekannten Absender stehen nur Name und Mailadresse oder Nummer. Initialen und Übersicht gibt es erst nach dem [Zuordnen](hilfe:anfragen-wer-ist-das#zuordnen).

## Tastenkürzel {#tasten}

Diese Tasten gelten außerhalb von Eingabefeldern:

- **O** wechselt bei übersetzten Nachrichten zwischen Original und Deutsch. Die Taste wirkt wie **DE**.
- **Strg+Z** holt die Fassung des Entwurfs vor der letzten KI-Überarbeitung zurück.

## Abläufe {#ablaeufe}

- [Absender einem Kunden zuordnen („Wer ist das?“)](hilfe:anfragen-wer-ist-das)
- [Anfrage annehmen (vorgeschlagene Zeit buchen)](hilfe:anfragen-annehmen)
- [Antwort prüfen, überarbeiten und senden](hilfe:anfragen-antwort-freigeben)
- [Fremdsprachige Nachricht übersetzen](hilfe:anfragen-uebersetzen)
- [Absage eines Gasts stornieren](hilfe:anfragen-absage-stornieren)
- [Verschiebungswunsch eines Gasts übernehmen](hilfe:anfragen-verschiebung)
- [Anfrage ohne Termin erledigen](hilfe:anfragen-erledigen)
