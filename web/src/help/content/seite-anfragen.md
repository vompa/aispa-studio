---
art: seite
bereich: Anfragen
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: anfragen
stichwoerter: Anfragen, Posteingang, Inbox, Mails, Nachrichten, SMS, WhatsApp, Anruf, Treatwell, KI-Terminannahme, Terminanfrage, Buchungsanfrage, inbox, messages, booking requests
---
# Seite „Anfragen“ in der Windows-App

Die Seite „Anfragen“ ist der Posteingang der KI-Terminannahme. Dort stehen Anfragen per Mail, SMS, WhatsApp, Anruf und Treatwell.

Die KI liest jede Nachricht, erkennt den Wunsch, sucht freie Zeiten und entwirft eine Antwort. Ab Werk trägt die Rezeption die Zeit ein. AISPA Studio sendet die Antwort erst, wenn die Rezeption freigibt.

Eine Anfrage bekommt sofort eine Eingangsbestätigung: „Ihre Anfrage wird bearbeitet. Noch ist nichts gebucht.“ Jeder Absender bekommt sie höchstens einmal in 24 Stunden. Spam, Werbung und automatische Mails bekommen keine, ebenso wenig Nachrichten, die schon gebucht sind. Siehe [Postfach & Nummern](hilfe:postfach#einstufung).

Die Seite sehen alle, die Termine buchen dürfen (Inhaber, Manager, Standortleitung, Rezeption). Sie erscheint nur, wenn die Terminannahme eingeschaltet ist. Im Einzelplatz-Betrieb (AISPA Studio läuft nur auf einem PC, ohne Server) kommen Anfragen nur per Mail. Mehr dazu: [Im Einzelplatz](hilfe:postfach#einzelplatz). Die Zahl am Symbol in der Navigation nennt die [offenen Nachrichten](hilfe:seite-anfragen#liste).

![Posteingang mit geöffneter Anfrage](images/app/posteingang.png)

## Kopfzeile {#kopfzeile}

- **Nur offene** zeigt nur die [offenen Nachrichten](hilfe:seite-anfragen#liste).
- „Live“ oder „Nicht live“ sagt, ob neue Nachrichten sofort erscheinen oder die App regelmäßig nachfragt.
- Der Knopf mit den Pfeilen (**Aktualisieren**) lädt die Liste neu.

## Liste {#liste}

Links stehen die Nachrichten. Diese Nachrichten sind offen:

- Status **Prüfen**, **Vorschlag**, **Fehler** oder **Wartet auf KI**
- Status **Eingetragen** oder **Storniert**, wenn der Antwortentwurf nicht gesendet ist

Im zweiten Fall trägt die Zeile zusätzlich **Antwort offen**. **Erledigt** und **Aussortiert** sind nie offen.

Offene Nachrichten stehen immer in der Liste. Von den übrigen zeigt die App die 100 neuesten. Sind 100 erreicht, sagt die App das unter der Liste.

Jede Nachricht zeigt Status, Absender, Kanal, Uhrzeit, Betreff und das, was die KI erkannt hat. Es gibt diese Status:

- **In Arbeit**: Die KI verarbeitet die Nachricht noch.
- **Prüfen**: Die Rezeption muss entscheiden.
- **Vorschlag**: Die KI hat freie Zeiten vorgeschlagen. Nimmt der Gast eine gesendete Zeit an, steht nur diese Zeit zum Eintragen da.
- **Eingetragen**: Der Termin steht im Kalender.
- **Storniert**: Der Termin ist auf Wunsch storniert.
- **Erledigt**: Die Nachricht ist ohne Termin und Antwort abgeschlossen. **Wieder öffnen** macht daraus **Prüfen**.
- **Fehler**: Die Verarbeitung ist fehlgeschlagen.
- **Wartet auf KI**: Die KI war nicht erreichbar oder am Limit. Das Programm versucht es alle fünf Minuten erneut.
- **Aussortiert**: Die KI hat die Nachricht als Spam, Werbung oder auffällig eingestuft. **Zurückholen** lässt die Terminannahme sie normal bearbeiten. Hier stehen auch Mails, die der Postfach-Anbieter als Spam markiert. Die KI liest diese Mails erst nach **Zurückholen**.

## Aufbewahrung {#aufbewahrung}

Abgeschlossene Nachrichten ohne zugeordneten Gast verlieren nach zwölf Monaten ihren Inhalt. Absender, Betreff, Text und Gastangaben werden leer. Status, Zeit, Kanal und Termin bleiben. Die App zeigt dann **Inhalt gelöscht**. Eine solche Nachricht lässt sich nicht mehr bearbeiten.

Als abgeschlossen gelten **Erledigt** und **Aussortiert**. **Eingetragen** und **Storniert** gelten ohne offene Antwort als abgeschlossen. Offene Nachrichten verfallen nicht.

Nachrichten mit zugeordnetem Gast bleiben, bis der Gast [anonymisiert](hilfe:kunden-anonymisieren) wird.

## Einzelheiten {#einzelheiten}

Rechts steht die gewählte Nachricht.

### Nachricht und Absender {#einzelheiten-nachricht}

- Absender und Status, darunter gleich die Nachricht selbst. Bei fremder Sprache gibt es dort **DE**. Beim erkannten Kunden stehen Initialen, siehe [Kundenübersicht](hilfe:seite-anfragen#kundenuebersicht).
- Unter der Nachricht stehen bei Bedarf Hinweise:
  - **Absender nicht bestätigt**: Das Postfach konnte nicht bestätigen, dass die Mail wirklich von dieser Adresse kommt.
  - **Anhang nicht übernommen**: Anzahl und Namen der Anhänge. AISPA Studio speichert die Dateien nicht. Sie bleiben im Postfach.
  - **Ursprünglich von …**: Jemand hat eine Mail als Anhang weitergeleitet. Die Antwort geht an die Person, die weitergeleitet hat.
- Das, was die KI erkannt hat.
- Bei SMS und WhatsApp liest die KI frühere Nachrichten desselben Gasts mit. Das gilt für die letzten zwei Stunden. Eine offene Rückfrage des Spas zählt 14 Tage. So gehören „Hallo“, „eine Massage bitte“ und „Freitag um 15 Uhr“ zusammen.
- Nennt eine Anfrage mehrere Personen oder Behandlungen, bucht die Terminannahme nichts von selbst. Die Nachricht steht unter „Prüfen“ mit einem Hinweis. Die Rezeption trägt die Termine selbst ein.
- Gibt es im selben Gespräch schon einen Termin, bucht die Terminannahme keinen zweiten von selbst. Ein Hinweis nennt den Grund.
- Ein Anruf ohne verständliche Aufnahme steht unter „Prüfen“. Die KI liest ihn nicht. Der Hinweis nennt den Link zur Aufnahme.
- Bei unbekanntem Absender steht dort „Wer ist das?“ mit Vorschlägen. Dazu gehören **Zuordnen**, **Neu anlegen** und **Beim Zuordnen Adresse/Nummer merken**. Nach der Entscheidung steht dort „Zugeordnet: …“ mit **Zuordnung lösen**.

### Termin und Antwort {#einzelheiten-termin}

- Eine vorgemerkte Zeit mit **Bestätigen** und **Freigeben**.
- Bei einer Absage steht dort **Termin stornieren**.
- Bei abweichender Antwortadresse, etwa im Kontaktformular, steht oben „Antwort geht an …“. Der Kunde ist dann nur ein Vorschlag. Nichts wird von selbst gebucht, gesendet oder bestätigt.
- Der Antwortentwurf mit **Entwurf speichern**, **Senden** und den Knöpfen zum Überarbeiten mit KI. Bei einer eingetragenen oder stornierten Anfrage steht daneben **Keine Antwort nötig**.
- Geht eine Antwort nicht hinaus, ist sie wieder ein Entwurf. Darüber steht „Nicht gesendet“ mit dem Grund, zum Beispiel wenn kein Versandweg eingerichtet ist.
- Eine Antwort per WhatsApp geht nur 24 Stunden nach der letzten Nachricht des Gasts. Danach bleibt ein Anruf oder eine Mail.
- Neben einer Terminanfrage steht rechts **Freie Zeit** mit **Vormerken und vorschlagen**.

### Abschluss und Treatwell {#einzelheiten-abschluss}

- Ein Fehler einer Aktion steht oben, direkt unter dem Absender. Eine Bestätigung wie „Als erledigt markiert“ erscheint kurz am unteren Rand. Nennt die Bestätigung den nächsten Schritt, steht sie ebenfalls oben.
- Ganz unten stehen **Erneut verarbeiten** und **Erledigt, ohne Termin und Antwort**. **Erneut verarbeiten** gibt es bei einem Fehler. Bei Status **Erledigt** steht dort **Wieder öffnen**.
- **Als Anfrage bearbeiten** steht bei einer Mail, die wie eine Portal-Buchung aussieht.
- **Erneut lesen** liest eine Portal-Mail noch einmal, nachdem die [Absender-Regel](hilfe:postfach#absender-regeln) angelegt ist.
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
